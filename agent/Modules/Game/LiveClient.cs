using System.Diagnostics;
using System.Text.Json;

namespace Clicky.Agent.Modules.Gaming;

public interface ILiveClient
{
    /// <summary>Le JSON de <c>allgamedata</c>, ou null hors partie.</summary>
    Task<string?> ReadAsync(CancellationToken ct);
}

/// <summary>
/// L'API « Live Client Data » officielle de Riot, servie par le jeu lui-même pendant une partie
/// (et seulement là). Rien d'autre n'est lu : ni mémoire, ni fichiers du jeu.
/// </summary>
public sealed class RiotLiveClient(Func<bool>? running = null) : ILiveClient, IDisposable
{
    private const string Url = "https://127.0.0.1:2999/liveclientdata/allgamedata";

    private readonly Func<bool> _running = running ?? GameRunning;
    private readonly HttpClient _http = new(new HttpClientHandler
    {
        // Le jeu présente un certificat signé par Riot, inconnu de Windows : accepté pour cette seule adresse locale.
        ServerCertificateCustomValidationCallback = (request, _, _, _) =>
            request.RequestUri is { Host: "127.0.0.1", Port: 2999 },
        AllowAutoRedirect = false,
    })
    { Timeout = TimeSpan.FromSeconds(2) };

    private static bool GameRunning()
    {
        var found = Process.GetProcessesByName("League of Legends");
        foreach (var process in found) process.Dispose();
        return found.Length > 0;
    }

    public async Task<string?> ReadAsync(CancellationToken ct)
    {
        // Windows met 2 s à refuser une connexion locale : sans jeu lancé, on n'essaie même pas.
        if (!_running()) return null;
        try
        {
            using var response = await _http.GetAsync(Url, ct);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync(ct) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return null; // pas de partie en cours
        }
    }

    public void Dispose() => _http.Dispose();
}

/// <summary>Une partie inventée qui avance toute seule, pour voir l'écran sans lancer le jeu (<c>Agent:FakeGame</c>).</summary>
public sealed class FakeLiveClient(TimeProvider? clock = null) : ILiveClient, ILolClient
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private DateTimeOffset? _start;

    // 30 s de champ select, 5 s de chargement, 2 minutes de partie, 30 s de bilan, puis on recommence.
    private int Seconds()
    {
        _start ??= _clock.GetUtcNow();
        var s = (int)(_clock.GetUtcNow() - _start.Value).TotalSeconds;
        if (s <= 185) return s;
        _start = _clock.GetUtcNow();
        return 0;
    }

    public Task<LolClientState?> ReadClientAsync(CancellationToken ct)
    {
        var s = Seconds();
        var champions = new Dictionary<int, string> { [103] = "Ahri", [86] = "Garen", [99] = "Lux", [157] = "Yasuo", [64] = "Lee Sin" };
        var session = JsonSerializer.Serialize(new
        {
            localPlayerCellId = 0,
            myTeam = new object[]
            {
                new { cellId = 0, championId = s > 15 ? 103 : 0, championPickIntent = 103, assignedPosition = "middle" },
                new { cellId = 1, championId = 86, championPickIntent = 0, assignedPosition = "top" },
                new { cellId = 2, championId = 0, championPickIntent = 64, assignedPosition = "jungle" },
            },
            theirTeam = new object[] { new { cellId = 5, championId = s > 10 ? 99 : 0 }, new { cellId = 6, championId = 0 } },
            actions = new[]
            {
                new object[]
                {
                    new { actorCellId = 0, championId = 157, completed = true, type = "ban", isAllyAction = true, isInProgress = false },
                    new { actorCellId = 0, championId = 103, completed = s > 15, type = "pick", isAllyAction = true, isInProgress = s <= 15 },
                },
            },
            timer = new { adjustedTimeLeftInPhase = (30 - s % 30) * 1000, phase = "BAN_PICK" },
        });
        var phase = s < 30 ? "ChampSelect" : s < 150 ? "InProgress" : "EndOfGame";
        return Task.FromResult<LolClientState?>(new LolClientState(phase, s < 30 ? session : null, champions));
    }

    public Task<byte[]?> IconAsync(int champion, CancellationToken ct) => Task.FromResult<byte[]?>(null);

    public Task<string?> ReadAsync(CancellationToken ct)
    {
        var s = Seconds() - 35;
        if (s is < 0 or > 115) return Task.FromResult<string?>(null);

        object Player(string name, string team, string champion, int k, int d, int a) => new
        {
            riotIdGameName = name, championName = champion, team, position = "MIDDLE", level = 6 + s / 20,
            scores = new { kills = k, deaths = d, assists = a, creepScore = 80 + s, wardScore = 12.0 },
        };
        var events = new List<object> { new { EventName = "ChampionKill", EventTime = 800.0, KillerName = "Toi", VictimName = "Ennemi" } };
        if (s >= 112) events.Add(new { EventName = "GameEnd", EventTime = 960.0, Result = "Win" });

        return Task.FromResult<string?>(JsonSerializer.Serialize(new
        {
            activePlayer = new { riotIdGameName = "Toi", currentGold = 400 + s * 11, level = 6 + s / 20 },
            allPlayers = new[]
            {
                Player("Toi", "ORDER", "Ahri", 4 + s / 30, 2, 7), Player("Allié", "ORDER", "Garen", 5, 3, 4),
                Player("Ennemi", "CHAOS", "Lux", 3, 5, 2),
            },
            events = new { Events = events },
            gameData = new { gameTime = 840.0 + s },
        }));
    }
}
