using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules.Gaming;

/// <summary>
/// JEU : suit League of Legends chaque seconde, de la champ select au bilan, sur un seul écran
/// (c'est AutoModule qui l'affiche). Touche 1 : clip.
/// </summary>
public sealed class GameModule(
    BuddyState state, Navigator navigator, InputRouter input, ILiveClient client, ILolClient lol, IHotkey clip, TimeProvider time, ILogger<GameModule> log)
    : BackgroundService
{
    private Game? _last;
    private bool _playing;
    private DateTimeOffset? _clippedAt;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed += OnKey;
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        input.KeyPressed -= OnKey;
        return base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            do
            {
                try { await TickAsync(stoppingToken); }
                catch (Exception ex) when (ex is not OperationCanceledException) { log.LogWarning("Jeu : {Message}", ex.Message); }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { }
    }

    public async Task TickAsync(CancellationToken ct = default)
    {
        var now = time.GetUtcNow();
        if (_clippedAt is { } at && now - at > TimeSpan.FromSeconds(3)) SetClipLabel(null);

        var json = await client.ReadAsync(ct);
        if (json is not null)
        {
            // Illisible pendant le chargement : on garde la champ select affichée.
            if (LolParser.Parse(json, now.ToUnixTimeSeconds()) is not { } game) return;
            // « Depuis » ne doit pas trembler d'une seconde à chaque lecture.
            if (_playing) game = game with { Since = _last!.Since };
            Publish(game);
            _playing = true; // après Publish : _last existe toujours quand _playing est vrai
            return;
        }

        var lobby = await lol.ReadClientAsync(ct);
        var starting = lobby?.Phase is "GameStart" or "InProgress" or "Reconnect";
        if (_playing)
        {
            if (starting) return; // l'API du jeu a sauté une lecture : la partie continue
            _playing = false;
            Publish(_last! with { Over = true });
        }
        else if (lobby is { Phase: "ChampSelect", Session: { } session })
        {
            if (ChampSelectParser.Parse(session, lobby.Champions, now.ToUnixTimeMilliseconds()) is not { } draft) return;
            var since = _last?.Draft is null ? now.ToUnixTimeSeconds() : _last.Since;
            Publish(new Game("League of Legends", since) { Draft = draft });
        }
        else if (_last?.Draft is { } last)
        {
            if (starting) Publish(_last with { Draft = last with { Phase = "load", Left = 0, YourTurn = null } });
            else
            {
                // Champ select annulée (dodge) : il n'y a plus rien à montrer.
                _last = null;
                state.SetGame(null);
            }
        }
    }

    private void Publish(Game game)
    {
        if (game == _last) return;
        _last = game;
        state.SetGame(game);
    }

    private void OnKey(Key key, View view)
    {
        if (view.Mode != Mode.Game || key.N != 1) return;
        clip.Send();
        SetClipLabel(L.T("Clip envoyé", "Clip sent"));
    }

    private void SetClipLabel(string? label)
    {
        _clippedAt = label is null ? null : time.GetUtcNow();
        navigator.SetLabel(Mode.Game, "match", 0, label);
    }
}
