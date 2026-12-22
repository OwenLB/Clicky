using System.Net;
using System.Net.WebSockets;
using System.Text;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Pairing;
using Clicky.Agent.Security;
using Clicky.Agent.Setup;
using Clicky.Agent.State;
using Clicky.Agent.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Clicky.Agent.Tests;

/// <summary>Les routes du téléphone sur un vrai serveur local.</summary>
public class PhoneTests
{
    [Fact]
    public async Task Oublier_les_telephones_coupe_les_liaisons_et_refuse_les_autres_sites()
    {
        var ct = new CancellationTokenSource(TimeSpan.FromSeconds(15)).Token;
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var store = new SessionTokenStore();
        builder.Services.AddSingleton(store);
        builder.Services.AddSingleton<PairingService>();
        builder.Services.AddSingleton(new BuddyToken(null));
        builder.Services.AddSingleton<LinkAuth>();
        builder.Services.AddSingleton<Navigator>();
        builder.Services.AddSingleton<BuddyState>();
        builder.Services.AddSingleton<MascotController>();
        builder.Services.AddSingleton<InputRouter>();
        builder.Services.AddSingleton(new PcPage(Path.GetTempPath()));
        builder.Services.AddHttpClient();
        await using var app = builder.Build();
        app.UseWebSockets();
        app.MapPhone();
        app.MapPcPage();
        await app.StartAsync(ct);
        var address = app.Urls.Single();
        var token = store.Issue("iPhone", DateTimeOffset.UtcNow);

        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(new Uri(address.Replace("http", "ws") + "/ws"), ct);
        await socket.SendAsync(Encoding.UTF8.GetBytes(Wire.Serialize(new Hello("test", Protocol.Version, ClientKind.Web, token))), WebSocketMessageType.Text, true, ct);
        var buffer = new byte[64 * 1024];
        Assert.True((await socket.ReceiveAsync(buffer, ct)).Count > 0); // snapshot

        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(address) };
        Assert.Contains("Oublier tous les téléphones", await http.GetStringAsync("/pair", ct));

        // Un site qui se ferait résoudre en 127.0.0.1 ne lit pas le code.
        using var rebound = new HttpRequestMessage(HttpMethod.Get, "/pair") { Headers = { Host = "ailleurs.example" } };
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(rebound, ct)).StatusCode);

        async Task<HttpStatusCode> Forget(string? origin)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/pair/forget");
            if (origin is not null) request.Headers.Add("Origin", origin);
            return (await http.SendAsync(request, ct)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.Forbidden, await Forget("https://ailleurs.example"));
        Assert.Equal(HttpStatusCode.Forbidden, await Forget(null));
        Assert.Equal(1, store.Count);

        Assert.Equal(HttpStatusCode.SeeOther, await Forget(address));
        Assert.False(store.IsValid(token));
        // La liaison ouverte se ferme, proprement ou non.
        try { while ((await socket.ReceiveAsync(buffer, ct)).MessageType != WebSocketMessageType.Close) { } }
        catch (WebSocketException) { }
        Assert.NotEqual(WebSocketState.Open, socket.State);
    }
}
