using System.Net;
using System.Security.Cryptography.X509Certificates;
using Clicky.Agent;
using Clicky.Agent.Link;
using Clicky.Agent.Modules;
using Clicky.Agent.Modules.DeepWork;
using Clicky.Agent.Modules.Dev;
using Clicky.Agent.Modules.Gaming;
using Clicky.Agent.Modules.Home;
using Clicky.Agent.Modules.Music;
using Clicky.Agent.Modules.Voice;
using Clicky.Agent.Modules.Hardware;
using Clicky.Agent.Pairing;
using Clicky.Agent.Security;
using Clicky.Agent.State;
using Clicky.Agent.Web;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

// dotnet run -- probes [--out fichier] : liste les sondes matérielles puis quitte.
if (args.FirstOrDefault() == "probes") return Probes.Run(args.Skip(1).ToArray());

// dotnet run -- discord-login : enregistre l'application Discord dans le coffre Windows puis quitte.
if (args.FirstOrDefault() == "discord-login") return DiscordLogin.Run(new WindowsCredentialStore());

var builder = WebApplication.CreateBuilder(args);
// Réglages propres à la machine (certificat, adresse…) : ignorés par git.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
var options = builder.Configuration.GetSection(AgentOptions.Section).Get<AgentOptions>() ?? new AgentOptions();
builder.Services.Configure<AgentOptions>(builder.Configuration.GetSection(AgentOptions.Section));

var dataDir = options.DataDir
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clicky");

builder.Services.AddSingleton(_ => BuddyToken.FromEnvironment());
builder.Services.AddSingleton(_ => new SessionTokenStore(Path.Combine(dataDir, "sessions.json")));
builder.Services.AddSingleton<PairingService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Navigator>();
builder.Services.AddSingleton<BuddyState>();
builder.Services.AddSingleton<MascotController>();
builder.Services.AddSingleton<Pomodoro>(sp => new Pomodoro(sp.GetRequiredService<TimeProvider>()));
if (options.Demo)
{
    builder.Services.AddSingleton<IHomeSource, DemoHomeSource>();
    builder.Services.AddSingleton<IWeatherSource, DemoWeatherSource>();
}
else
{
    builder.Services.AddSingleton<IHomeSource, EmptyHomeSource>();
    builder.Services.AddHttpClient<IWeatherSource, OpenMeteoWeatherSource>(c => c.Timeout = TimeSpan.FromSeconds(15));
}
builder.Services.AddSingleton<InputRouter>();
builder.Services.AddSingleton<LinkAuth>();
builder.Services.AddSingleton<IHardwareSource>(sp =>
    HardwareSourceFactory.Create(options, sp.GetRequiredService<ILoggerFactory>().CreateLogger("Clicky.Agent.Hardware")));
builder.Services.AddSingleton<HwHistory>();
builder.Services.AddSingleton<ThermalWatch>();
builder.Services.AddSingleton(sp => new PerfRecorder(Path.Combine(dataDir, "perfs"), log: sp.GetRequiredService<ILogger<PerfRecorder>>()));
builder.Services.AddSingleton<IPcActions, WindowsPcActions>();
builder.Services.AddHostedService<HardwareModule>();
builder.Services.AddHostedService<PcModule>();
if (options.FakeGame)
{
    builder.Services.AddSingleton<FakeLiveClient>(_ => new FakeLiveClient());
    builder.Services.AddSingleton<ILiveClient>(sp => sp.GetRequiredService<FakeLiveClient>());
    builder.Services.AddSingleton<ILolClient>(sp => sp.GetRequiredService<FakeLiveClient>());
}
else
{
    builder.Services.AddSingleton<ILiveClient>(_ => new RiotLiveClient());
    builder.Services.AddSingleton<ILolClient>(_ => new RiotLolClient(options.LeagueDir));
}
builder.Services.AddSingleton<IHotkey>(_ => new KeyboardHotkey(options.ClipKeys));
builder.Services.AddHostedService<GameModule>();
builder.Services.AddHostedService<AutoModule>();
builder.Services.AddSingleton<IPresence>(_ => OperatingSystem.IsWindows() ? new WindowsPresence() : new NoPresence());
builder.Services.AddHostedService<PresenceModule>();
builder.Services.AddHostedService<TimeBroadcaster>();
builder.Services.AddHostedService<FocusModule>();
builder.Services.AddSingleton<DevModule>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<DevModule>());
builder.Services.AddHostedService<HomeModule>();
builder.Services.AddHostedService<ChipsModule>();
builder.Services.AddSingleton<ISecretStore, WindowsCredentialStore>();
builder.Services.AddSingleton<IDiscordTokens>(_ => new DiscordTokens(new HttpClient { Timeout = TimeSpan.FromSeconds(15) }));
builder.Services.AddSingleton<DiscordConnector>(_ => DiscordModule.ConnectPipeAsync);
builder.Services.AddHostedService<DiscordModule>();
#if WINDOWS_HW
builder.Services.AddSingleton<IMediaSource, WindowsMediaSource>();
#else
builder.Services.AddSingleton<IMediaSource, NoMediaSource>();
#endif
builder.Services.AddHostedService<MusicModule>();
builder.Services.AddSingleton<ISoundPlayer>(_ => new WasapiSoundPlayer(options.SoundDevice));
builder.Services.AddHostedService(sp => ActivatorUtilities.CreateInstance<SoundboardModule>(sp, options.SoundsDir ?? Path.Combine(dataDir, "sons")));
builder.Services.AddHostedService<TcpLinkServer>();

// ── Écoute ──────────────────────────────────────────────────────────────────
// 7891 : hooks, 127.0.0.1 seulement. 7893 : téléphone, réseau local, HTTPS obligatoire.
var httpsEnabled = false;
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Listen(IPAddress.Loopback, options.HooksPort);

    var cert = LoadCertificate(options);
    if (cert is null) return;
    httpsEnabled = true;
    kestrel.Listen(IPAddress.Any, options.HttpsPort, listen =>
    {
        listen.Protocols = HttpProtocols.Http1AndHttp2;
        listen.UseHttps(cert);
    });
});

var app = builder.Build();
var log = app.Logger;

if (!app.Services.GetRequiredService<BuddyToken>().IsConfigured)
    log.LogError("La variable d'environnement {Var} est absente ou trop courte (16 caractères au moins) : hooks et simulateur sont refusés.", BuddyToken.EnvironmentVariable);
if (!httpsEnabled)
    log.LogWarning("Pas de certificat (Agent:CertFile / Agent:KeyFile) : le port {Port} pour le téléphone reste fermé. Voir README.md, étape 3.", options.HttpsPort);

// Chaque port n'expose que ses propres routes.
app.Use(async (ctx, next) =>
{
    var port = ctx.Connection.LocalPort;
    var path = ctx.Request.Path;
    var onHooks = port == options.HooksPort;
    var isHookPath = path.StartsWithSegments("/hooks");
    if (onHooks != isHookPath) { ctx.Response.StatusCode = StatusCodes.Status404NotFound; return; }
    await next();
});

app.UseWebSockets();
app.MapHooks();
if (httpsEnabled) app.MapPhone();
// Icônes des champions, relayées depuis le client League (images publiques du jeu).
app.MapGet("/lol/champion/{id:int}.png", async (int id, ILolClient lol, CancellationToken ct) =>
    await lol.IconAsync(id, ct) is { } png ? Results.Bytes(png, "image/png") : Results.NotFound());

app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted.Register(() =>
    log.LogInformation("Agent Clicky prêt. Hooks : http://127.0.0.1:{Hooks} · simulateur : tcp 127.0.0.1:{Tcp}{Https}",
        options.HooksPort, options.TcpPort,
        httpsEnabled ? $" · téléphone : https://*:{options.HttpsPort} (appairage : https://127.0.0.1:{options.HttpsPort}/pair)" : ""));

app.Run();
return 0;

static X509Certificate2? LoadCertificate(AgentOptions o)
{
    if (string.IsNullOrWhiteSpace(o.CertFile) || string.IsNullOrWhiteSpace(o.KeyFile)) return null;
    if (!File.Exists(o.CertFile) || !File.Exists(o.KeyFile))
    {
        Console.Error.WriteLine($"Certificat introuvable : {o.CertFile} / {o.KeyFile}");
        return null;
    }
    // Windows (SChannel) refuse une clé privée chargée directement depuis un PEM : on la ré-exporte en PKCS#12.
    using var pem = X509Certificate2.CreateFromPemFile(o.CertFile, o.KeyFile);
    return X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pfx), null);
}
