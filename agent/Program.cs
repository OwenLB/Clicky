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
using Clicky.Agent.Setup;
using Clicky.Agent.State;
using Clicky.Agent.Web;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

// dotnet run -- probes [--out fichier] : liste les sondes matérielles puis quitte.
if (args.FirstOrDefault() == "probes") return Probes.Run(args.Skip(1).ToArray());

// Menu Démarrer « Connecter Discord », ou dotnet run -- discord-login : enregistre l'application Discord dans le coffre Windows puis quitte.
if (args.FirstOrDefault() == "discord-login")
{
    L.Choose(UserSettings.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clicky")).Lang);
    var ownWindow = Windowless.OpenConsole();
    var code = DiscordLogin.Run(new WindowsCredentialStore());
    if (ownWindow) { Console.WriteLine(L.T("Appuie sur Entrée pour fermer.", "Press Enter to close.")); Console.ReadLine(); }
    return code;
}

// Redémarré par la page de réglages : attendre que l'ancien ait rendu ses ports.
if (args.FirstOrDefault() == "wait") { Windowless.WaitFor(args.ElementAtOrDefault(1)); args = args.Skip(2).ToArray(); }
// Raccourci du menu Démarrer : montrer la page du PC, en lançant l'agent s'il ne tourne pas encore.
var open = args.FirstOrDefault() == "open";
if (open) args = args.Skip(1).ToArray();

// Installé par Clicky-Setup.exe : l'application web est à côté du programme.
var installed = Directory.Exists(Path.Combine(AppContext.BaseDirectory, "web"));
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = installed ? AppContext.BaseDirectory : null });
// Réglages propres à la machine (certificat, adresse…) : ignorés par git.
var defaultData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clicky");
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
// Programme installé : ses réglages avancés vivent hors du dossier remplacé à chaque mise à jour.
if (installed) builder.Configuration.AddJsonFile(Path.Combine(defaultData, "appsettings.json"), optional: true, reloadOnChange: false);
var options = builder.Configuration.GetSection(AgentOptions.Section).Get<AgentOptions>() ?? new AgentOptions();
builder.Services.Configure<AgentOptions>(builder.Configuration.GetSection(AgentOptions.Section));

var pcPage = $"http://127.0.0.1:{options.HooksPort}/pair";
if (await Windowless.IsRunningAsync(options.HooksPort))
{
    if (open) Windowless.Browse(pcPage);
    else Console.Error.WriteLine("Clicky tourne déjà.");
    return open ? 0 : 1;
}

var dataDir = options.DataDir ?? defaultData;
var settings = UserSettings.Load(dataDir);
L.Choose(settings.Lang);

builder.Services.AddSingleton(settings);
builder.Services.AddSingleton<SetupGate>();
builder.Services.AddSingleton<IPcPosition>(sp => new PcPosition(sp.GetRequiredService<TimeProvider>(), PcPosition.FromWindowsAsync));
builder.Services.AddSingleton(new PcPage(dataDir));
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
// 7891 : hooks et page du PC, 127.0.0.1 seulement. 7893 : téléphone, réseau local, HTTPS obligatoire.
// 7894 : guide d'installation du téléphone, réseau local, fermé tant que la page du PC n'a pas été ouverte.
var cert = LoadCertificate(options);
LocalAuthority? authority = null;
if (cert is null && string.IsNullOrWhiteSpace(options.CertFile) && OperatingSystem.IsWindows())
    authority = LocalAuthority.Open(new WindowsCredentialStore(), Dns.GetHostName(), () => options.PublicHost ?? NetworkInfo.GuessLanAddress());
if (authority is not null) builder.Services.AddSingleton(authority);
var httpsEnabled = cert is not null || authority is not null;
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Listen(IPAddress.Loopback, options.HooksPort);
    if (!httpsEnabled) return;
    kestrel.Listen(IPAddress.Any, options.HttpsPort, listen =>
    {
        listen.Protocols = HttpProtocols.Http1AndHttp2;
        if (cert is not null) listen.UseHttps(cert);
        else listen.UseHttps(https => https.ServerCertificateSelector = (_, _) => authority!.Server());
    });
    if (authority is not null) kestrel.Listen(IPAddress.Any, options.SetupPort);
});

var app = builder.Build();
var log = app.Logger;

if (!app.Services.GetRequiredService<BuddyToken>().IsConfigured)
    log.LogWarning("La variable d'environnement {Var} est absente ou trop courte (16 caractères au moins) : hooks Claude Code et simulateur sont refusés.", BuddyToken.EnvironmentVariable);
if (!httpsEnabled)
    log.LogWarning("Pas de certificat : le port {Port} pour le téléphone reste fermé.", options.HttpsPort);

// Chaque port n'expose que ses propres routes.
app.Use(async (ctx, next) =>
{
    var port = ctx.Connection.LocalPort;
    if (port == options.SetupPort && authority is not null) { await PcPage.ServePhoneSetupAsync(ctx, authority, options); return; }
    if ((port == options.HooksPort) != PcPage.IsLocalPath(ctx.Request.Path) && !(port == options.HttpsPort && ctx.Request.Path.StartsWithSegments("/pair")))
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

app.UseWebSockets();
app.MapHooks();
app.MapPcPage();
if (httpsEnabled) app.MapPhone();
// Icônes des champions, relayées depuis le client League (images publiques du jeu).
app.MapGet("/lol/champion/{id:int}.png", async (int id, ILolClient lol, CancellationToken ct) =>
    await lol.IconAsync(id, ct) is { } png ? Results.Bytes(png, "image/png") : Results.NotFound());

app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStarted.Register(() =>
{
    log.LogInformation("Agent Clicky prêt. Hooks : http://127.0.0.1:{Hooks} · simulateur : tcp 127.0.0.1:{Tcp}{Https}",
        options.HooksPort, options.TcpPort,
        httpsEnabled ? $" · téléphone : https://*:{options.HttpsPort} (relier un téléphone : {pcPage})" : "");
    if (open) Windowless.Browse(pcPage);
});

try { app.Run(); }
catch (Exception ex) when (Windowless.Is)
{
    // Sans fenêtre, l'erreur serait perdue.
    Directory.CreateDirectory(dataDir);
    File.WriteAllText(Path.Combine(dataDir, "erreur.txt"), $"{DateTime.Now:s}\n{ex}");
    return 1;
}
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
