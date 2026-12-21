using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Clicky.Agent.Modules.Gaming;

/// <summary>Où en est le client League : phase (« Lobby », « ChampSelect », « InProgress »…) et, en champ select, la session.</summary>
public sealed record LolClientState(string Phase, string? Session, IReadOnlyDictionary<int, string> Champions);

public interface ILolClient
{
    /// <summary>Null si le client League n'est pas ouvert.</summary>
    Task<LolClientState?> ReadClientAsync(CancellationToken ct);

    Task<byte[]?> IconAsync(int champion, CancellationToken ct);
}

/// <summary>
/// L'API locale du client League (LCU), pour la champ select. Elle n'est pas prise en charge officiellement par Riot
/// et peut changer. L'agent n'y fait que des lectures (GET) : rien n'est choisi, banni ni accepté à ta place.
/// Aucun pseudo n'est lu.
/// </summary>
public sealed class RiotLolClient(string installFolder) : ILolClient, IDisposable
{
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<int, byte[]> _icons = new();
    private HttpClient? _http;
    private string? _lockfile;
    private Dictionary<int, string> _champions = [];

    public async Task<LolClientState?> ReadClientAsync(CancellationToken ct)
    {
        if (Connect() is not { } http) return null;
        if (await TextAsync(http, "/lol-gameflow/v1/gameflow-phase", ct) is not { } raw) return null;
        var phase = raw.Trim().Trim('"');
        string? session = null;
        if (phase == "ChampSelect")
        {
            session = await TextAsync(http, "/lol-champ-select/v1/session", ct);
            if (_champions.Count == 0 && await TextAsync(http, "/lol-game-data/assets/v1/champion-summary.json", ct) is { } list)
                _champions = Champions(list);
        }
        return new LolClientState(phase, session, _champions);
    }

    public async Task<byte[]?> IconAsync(int champion, CancellationToken ct)
    {
        if (_icons.TryGetValue(champion, out var cached)) return cached;
        if (champion <= 0 || Connect() is not { } http) return null;
        try
        {
            var bytes = await http.GetByteArrayAsync($"/lol-game-data/assets/v1/champion-icons/{champion}.png", ct);
            return _icons[champion] = bytes;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { return null; }
    }

    private static Dictionary<int, string> Champions(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.EnumerateArray()
            .Select(c => (Id: c.GetProperty("id").GetInt32(), Name: c.GetProperty("name").GetString() ?? ""))
            .Where(c => c.Id > 0).ToDictionary(c => c.Id, c => c.Name);
    }

    private static async Task<string?> TextAsync(HttpClient http, string path, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(path, ct);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(ct) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested) { return null; }
    }

    /// <summary>Le fichier « lockfile » du client donne le port et le mot de passe local, différents à chaque lancement.</summary>
    private HttpClient? Connect()
    {
        lock (_gate)
        {
            var content = ReadLockfile();
            if (content is null) return null;
            if (content == _lockfile) return _http;

            var parts = content.Split(':');
            if (parts.Length < 5 || !int.TryParse(parts[2], out var port)) return null;
            var http = new HttpClient(new HttpClientHandler
            {
                // Certificat de Riot, inconnu de Windows : accepté pour cette seule adresse locale.
                ServerCertificateCustomValidationCallback = (request, _, _, _) =>
                    request.RequestUri is { Host: "127.0.0.1" } uri && uri.Port == port,
                AllowAutoRedirect = false,
            })
            { BaseAddress = new Uri($"https://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(2) };
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes("riot:" + parts[3])));
            _http?.Dispose();
            (_http, _lockfile) = (http, content);
            return http;
        }
    }

    private string? ReadLockfile()
    {
        var folder = installFolder;
        var clients = Process.GetProcessesByName("LeagueClient");
        // Un lockfile peut rester après un plantage : sans client ouvert, on ne s'y fie pas.
        if (clients.Length == 0) return null;
        foreach (var process in clients)
        {
            using (process)
            {
                try { folder = Path.GetDirectoryName(process.MainModule?.FileName) ?? folder; }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            }
        }
        try
        {
            var path = Path.Combine(folder, "lockfile");
            if (!File.Exists(path)) return null;
            using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return reader.ReadToEnd().Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    public void Dispose() => _http?.Dispose();
}
