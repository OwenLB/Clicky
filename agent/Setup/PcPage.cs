using System.Net;
using Clicky.Agent.Modules.Home;
using Clicky.Agent.Pairing;
using Clicky.Agent.Security;
using Clicky.Agent.Web;
using Microsoft.Extensions.Options;

namespace Clicky.Agent.Setup;

/// <summary>
/// La page du PC (http://127.0.0.1:7891/pair) : relier un téléphone, choisir la ville et la langue, quitter.
/// Elle n'écoute que sur ce PC, vérifie le nom demandé (un site ne peut pas se faire passer pour elle) et l'origine des formulaires.
/// </summary>
public sealed class PcPage(string dataDir)
{
    public static bool IsLocalPath(PathString path) =>
        path.StartsWithSegments("/hooks") || path.StartsWithSegments("/pair") || path == "/settings" || path == "/quit" || path == "/alive";

    /// <summary>La demande vient de ce PC, et vise bien ce PC : sans cela, un site pourrait lire le code (« DNS rebinding »).</summary>
    internal static bool FromThisPc(HttpContext http) =>
        http.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip) && http.Request.Host.Host is "127.0.0.1" or "localhost";

    /// <summary>Un formulaire de cette page, pas celui d'un autre site.</summary>
    internal static bool FromOwnForm(HttpContext http) =>
        FromThisPc(http) && http.Request.Headers.Origin == $"{http.Request.Scheme}://{http.Request.Host}";

    private static IResult Html(string page) => Results.Content(page, "text/html; charset=utf-8");

    /// <summary>L'installation du téléphone, sur son propre port.</summary>
    public static async Task ServePhoneSetupAsync(HttpContext http, LocalAuthority authority, AgentOptions options)
    {
        http.Response.Headers.CacheControl = "no-store";
        if (!HttpMethods.IsGet(http.Request.Method)) { http.Response.StatusCode = StatusCodes.Status405MethodNotAllowed; return; }
        if (!http.RequestServices.GetRequiredService<SetupGate>().IsOpen)
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            await Html(Pages.Closed()).ExecuteAsync(http);
            return;
        }
        var android = http.Request.Headers.UserAgent.ToString().Contains("Android", StringComparison.OrdinalIgnoreCase);
        await ((string?)http.Request.Path switch
        {
            "/" => Html(Pages.Phone(android, authority, options.PublicHost ?? NetworkInfo.GuessLanAddress(), options.HttpsPort, options.SetupPort)),
            "/clicky.crt" => Results.Bytes(authority.Certificate, "application/x-x509-ca-cert", "clicky.crt"),
            "/alive" => Results.Text("Clicky"),
            _ => Results.NotFound(),
        }).ExecuteAsync(http);
    }

    internal IResult Show(HttpContext http, string? note = null)
    {
        var s = http.RequestServices;
        var options = s.GetRequiredService<IOptions<AgentOptions>>().Value;
        var offer = s.GetRequiredService<PairingService>().Begin();
        var authority = s.GetService<LocalAuthority>();
        var host = options.PublicHost ?? NetworkInfo.GuessLanAddress() ?? authority?.HostName ?? "localhost";
        if (authority is not null) s.GetRequiredService<SetupGate>().Open();
        var qr = authority is not null ? $"http://{host}:{options.SetupPort}/" : $"https://{host}:{options.HttpsPort}/?otp={offer.Otp}";
        http.Response.Headers.CacheControl = "no-store";
        return Html(Pages.Pc(qr, authority is not null, offer, s.GetRequiredService<SessionTokenStore>().Count, UserSettings.Load(dataDir),
            authority?.Fingerprint, http.Connection.LocalPort == options.HooksPort, s.GetService<IPcPosition>()?.Missing == true, note));
    }

    internal async Task<IResult> SaveAsync(HttpContext http, IHttpClientFactory clients)
    {
        var form = await http.Request.ReadFormAsync(http.RequestAborted);
        var lang = form["lang"].ToString() is "fr" or "en" ? form["lang"].ToString() : null;
        var name = form["city"].ToString().Trim();
        var before = UserSettings.Load(dataDir);
        var city = name.Length == 0 ? null : before.City;
        if (name.Length is > 0 and <= 80 && name != before.City?.Name)
        {
            using var client = clients.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);
            try { city = await CitySearch.FindAsync(client, name, http.RequestAborted); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                return Show(http, L.T("Le service météo ne répond pas : rien n’a été changé.", "The weather service is not answering: nothing was changed."));
            }
            if (city is null) return Show(http, L.T($"Ville introuvable : {name}. Rien n’a été changé.", $"City not found: {name}. Nothing was changed."));
        }
        new UserSettings(lang, city).Save(dataDir);
        var restarting = Windowless.Restart(http.RequestServices.GetRequiredService<IHostApplicationLifetime>());
        return Html(Pages.Message(L.T("C’est enregistré", "Saved"), restarting
            ? L.T("Clicky redémarre, le téléphone revient tout seul.", "Clicky is restarting, the phone will come back on its own.")
            : L.T("Relance l’agent pour appliquer les réglages.", "Restart the agent to apply the settings.")));
    }
}

public static class PcPageRoutes
{
    public static void MapPcPage(this WebApplication app)
    {
        app.MapGet("/alive", () => Results.Text("Clicky"));
        app.MapGet("/pair", (HttpContext http, PcPage page) => PcPage.FromThisPc(http) ? page.Show(http) : Results.NotFound());

        // Téléphone perdu : oublie tous les appairages.
        app.MapPost("/pair/forget", (HttpContext http, SessionTokenStore phones) => Guarded(http, () =>
        {
            phones.RevokeAll();
            http.Response.Headers.Location = "/pair";
            return Task.FromResult(Results.StatusCode(StatusCodes.Status303SeeOther));
        }));
        app.MapPost("/settings", (HttpContext http, PcPage page, IHttpClientFactory clients) => Guarded(http, () => page.SaveAsync(http, clients)));
        app.MapPost("/quit", (HttpContext http, IHostApplicationLifetime life) => Guarded(http, () =>
        {
            Windowless.StopSoon(life);
            return Task.FromResult(Results.Content(Pages.Bye(), "text/html; charset=utf-8"));
        }));
    }

    private static Task<IResult> Guarded(HttpContext http, Func<Task<IResult>> action) =>
        PcPage.FromOwnForm(http) ? action() : Task.FromResult(Results.StatusCode(StatusCodes.Status403Forbidden));
}
