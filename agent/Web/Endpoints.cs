using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Clicky.Agent.Contracts;
using Clicky.Agent.Modules.Dev;
using Clicky.Agent.Link;
using Clicky.Agent.Pairing;
using Clicky.Agent.Security;
using Clicky.Agent.State;
using Microsoft.Extensions.Options;
using QRCoder;

namespace Clicky.Agent.Web;

public static class Endpoints
{
    /// <summary>Hooks Claude Code : 127.0.0.1:7891 seulement, jeton X-Buddy-Token obligatoire.</summary>
    public static void MapHooks(this WebApplication app)
    {
        var hooks = app.MapGroup("/hooks");
        hooks.AddEndpointFilter(async (ctx, next) =>
        {
            var token = ctx.HttpContext.Request.Headers[BuddyToken.HeaderName].ToString();
            return ctx.HttpContext.RequestServices.GetRequiredService<BuddyToken>().Matches(token)
                ? await next(ctx)
                : Results.Unauthorized();
        });

        hooks.MapPost("/event", (JsonElement body, DevModule dev) =>
        {
            dev.HandleEvent(body);
            return Results.Ok();
        });
        hooks.MapPost("/statusline", (JsonElement body, DevModule dev) =>
        {
            dev.HandleStatus(body);
            return Results.Ok();
        });
        // Bloquant : la réponse part quand l'écran a tranché. Corps vide = aucune décision, le terminal reprend la main.
        hooks.MapPost("/permission", async (JsonElement body, DevModule dev, HttpContext http) =>
        {
            // Claude Code fait passer les questions de Claude par le même hook : on y répond, on ne les « autorise » pas.
            if (body.Get("tool_name").Str() == Question.ToolName)
                return await dev.AskAsync(body, http.RequestAborted) is { } updatedInput
                    ? Results.Json(PermissionOutput(new { behavior = "allow", updatedInput }))
                    : Results.Ok();
            return await dev.RequestPermissionAsync(body, http.RequestAborted) switch
            {
                Decision.Allow => Results.Json(PermissionOutput(new { behavior = "allow" })),
                Decision.Deny => Results.Json(PermissionOutput(new { behavior = "deny", message = "Refusé depuis Clicky." })),
                _ => Results.Ok(),
            };
        });

        // Vérifie le jeton et la connexion.
        hooks.MapMethods("/ping", ["GET", "POST"], () => Results.Json(new { ok = true }));
    }

    private static object PermissionOutput(object decision) =>
        new { hookSpecificOutput = new { hookEventName = "PermissionRequest", decision } };

    /// <summary>Appairage, WebSocket et application web : port HTTPS, réseau local.</summary>
    public static void MapPhone(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<AgentOptions>>().Value;

        // Page d'appairage : uniquement depuis le PC lui-même.
        app.MapGet("/pair", (HttpContext http, PairingService pairing, SessionTokenStore phones) =>
        {
            if (!IsLoopback(http)) return Results.NotFound();

            var offer = pairing.Begin();
            var host = options.PublicHost ?? NetworkInfo.GuessLanAddress() ?? "localhost";
            var url = $"https://{host}:{options.HttpsPort}/?otp={offer.Otp}";
            return Results.Content(PairPage(url, offer, phones.Count), "text/html; charset=utf-8");
        });

        // Téléphone perdu : oublie tous les appairages. Depuis le PC, et seulement depuis la page ci-dessus (pas un autre site).
        app.MapPost("/pair/forget", (HttpContext http, SessionTokenStore phones) =>
        {
            if (!IsLoopback(http)) return Results.NotFound();
            if (http.Request.Headers.Origin != $"{http.Request.Scheme}://{http.Request.Host}") return Results.StatusCode(StatusCodes.Status403Forbidden);
            phones.RevokeAll();
            http.Response.Headers.Location = "/pair";
            return Results.StatusCode(StatusCodes.Status303SeeOther);
        });

        // Le téléphone échange le jeton du QR code (otp) ou le code à 6 chiffres contre un jeton de session.
        app.MapPost("/api/pair", (PairRequest body, HttpContext http, PairingService pairing) =>
        {
            if (pairing.IsLocked) return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            var token = pairing.Redeem(body.Otp ?? body.Code, DeviceLabel(http));
            return token is null ? Results.Unauthorized() : Results.Json(new { token });
        });

        app.Map("/ws", async (HttpContext http, BuddyState state, InputRouter input, LinkAuth auth, SessionTokenStore phones, ILoggerFactory loggers) =>
        {
            if (!http.WebSockets.IsWebSocketRequest) return Results.BadRequest();
            using var socket = await http.WebSockets.AcceptWebSocketAsync();
            var channel = new WebSocketLinkChannel(socket, $"ws {http.Connection.RemoteIpAddress}");
            var session = new ClientSession(channel, state, input, auth, LinkTimings.Phone, loggers.CreateLogger("Clicky.Agent.Link.ws"));
            using var end = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted, phones.Revoked);
            await session.RunAsync(end.Token);
            if (socket.State == WebSocketState.Open)
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
            return Results.Empty;
        });

        var root = options.WebRoot is { Length: > 0 } configured
            ? configured
            : Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "web", "dist"));
        if (Directory.Exists(root))
        {
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.GetFullPath(root)) });
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.GetFullPath(root)),
                // assets/ : le nom change avec le contenu, le téléphone n'a jamais à redemander. Le reste se vérifie à chaque fois.
                OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
                    c.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache",
            });
        }
        else
        {
            app.MapGet("/", () => Results.Text("Agent Clicky : l'application web n'est pas encore construite (web/dist).", "text/plain; charset=utf-8"));
        }
    }

    private static bool IsLoopback(HttpContext http) =>
        http.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip);

    private static string DeviceLabel(HttpContext http)
    {
        var ua = http.Request.Headers.UserAgent.ToString();
        var label = ua.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ? "iPhone" : ua.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android" : "appareil";
        return $"{label} ({http.Connection.RemoteIpAddress})";
    }

    private static string PairPage(string url, PairingOffer offer, int phones)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data).GetGraphic(8);
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"fr\"><meta charset=\"utf-8\"><title>Appairage Clicky</title><link rel=\"icon\" href=\"/favicon.png\">");
        sb.Append("<meta http-equiv=\"refresh\" content=\"110\">");
        sb.Append("<body style=\"background:#000;color:#F0E8D8;font-family:system-ui;text-align:center;padding:32px\">");
        sb.Append("<h1>Appairer un téléphone</h1>");
        sb.Append("<p>Scanne ce QR code avec l'appareil photo du téléphone.</p>");
        sb.Append($"<div style=\"background:#fff;display:inline-block;padding:16px;width:320px\">{svg}</div>");
        sb.Append($"<p>Ou saisis le code : <b style=\"font-size:2em;letter-spacing:.2em;color:#F87830\">{offer.Code}</b></p>");
        sb.Append("<p style=\"color:#A0A0A0\">Valable 2 minutes, une seule fois. La page se renouvelle toute seule.</p>");
        sb.Append($"<p style=\"color:#484848;font-size:12px\">{System.Net.WebUtility.HtmlEncode(url)}</p>");
        if (phones > 0)
        {
            sb.Append($"<form method=\"post\" action=\"/pair/forget\"><p>Téléphones appairés : {phones} ");
            sb.Append("<button style=\"margin-left:12px;padding:8px 14px\">Oublier tous les téléphones</button></p></form>");
        }
        sb.Append("</body></html>");
        return sb.ToString();
    }

    public sealed record PairRequest(
        [property: JsonPropertyName("otp")] string? Otp,
        [property: JsonPropertyName("code")] string? Code);
}
