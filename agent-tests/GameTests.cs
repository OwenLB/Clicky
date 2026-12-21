using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.Modules.Gaming;
using Clicky.Agent.State;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Clicky.Agent.Tests;

public class GameTests
{
    private const string Json = """
        {
          "activePlayer": { "riotId": "Moi#EUW", "currentGold": 1240.6 },
          "allPlayers": [
            { "riotId": "Moi#EUW", "riotIdGameName": "Moi", "championName": "Ahri", "team": "ORDER", "position": "MIDDLE", "level": 14,
              "scores": { "kills": 6, "deaths": 2, "assists": 9, "creepScore": 182, "wardScore": 21.4 } },
            { "riotIdGameName": "Allié", "team": "ORDER", "scores": { "kills": 12 } },
            { "riotIdGameName": "Autre", "team": "CHAOS", "scores": { "kills": 12 } }
          ],
          "events": { "Events": [
            { "EventName": "ChampionKill", "EventTime": 1441.2, "KillerName": "Moi", "VictimName": "Autre" },
            { "EventName": "DragonKill", "EventTime": 1500, "KillerName": "Autre" }
          ] },
          "gameData": { "gameTime": 1453.7 }
        }
        """;

    private sealed class Client : ILiveClient
    {
        public string? Data;
        public Task<string?> ReadAsync(CancellationToken ct) => Task.FromResult(Data);
    }

    [Fact]
    public async Task Sans_jeu_lance_la_lecture_est_immediate()
    {
        using var client = new RiotLiveClient(() => false);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Assert.Null(await client.ReadAsync(CancellationToken.None));
        Assert.True(clock.ElapsedMilliseconds < 500);
    }

    private sealed class Lobby : ILolClient
    {
        public LolClientState? State;
        public Task<LolClientState?> ReadClientAsync(CancellationToken ct) => Task.FromResult(State);
        public Task<byte[]?> IconAsync(int champion, CancellationToken ct) => Task.FromResult<byte[]?>(null);
    }

    private const string Session = """
        {
          "localPlayerCellId": 0,
          "myTeam": [
            { "cellId": 0, "championId": 0, "championPickIntent": 103, "assignedPosition": "middle", "gameName": "Secret" },
            { "cellId": 1, "championId": 86, "assignedPosition": "top" }
          ],
          "theirTeam": [ { "cellId": 5, "championId": 99 } ],
          "actions": [
            [ { "actorCellId": 5, "championId": 157, "completed": true, "type": "ban", "isAllyAction": false } ],
            [ { "actorCellId": 1, "championId": 86, "completed": true, "type": "pick" },
              { "actorCellId": 0, "championId": 0, "completed": false, "type": "pick", "isInProgress": true } ]
          ],
          "timer": { "phase": "BAN_PICK", "adjustedTimeLeftInPhase": 27000, "internalNowInEpochMs": 100000 }
        }
        """;

    private static readonly Dictionary<int, string> Names = new() { [103] = "Ahri", [86] = "Garen", [99] = "Lux", [157] = "Yasuo" };

    [Fact]
    public void Lit_la_champ_select_sans_aucun_pseudo()
    {
        var d = ChampSelectParser.Parse(Session, Names, 105_000)!;
        Assert.Equal(("pick", 22, "Mid", true), (d.Phase, d.Left, d.Position, d.YourTurn == true));
        Assert.Equal(new Champ(103, "Ahri", "Mid", true), d.Allies[0]); // survolé, pas verrouillé
        Assert.Equal(new Champ(86, "Garen", "Top", null, true), d.Allies[1]);
        Assert.Equal(["Lux"], d.Enemies.Select(c => c.Name));
        Assert.Equal(["Yasuo"], d.EnemyBans.Select(c => c.Name));
        Assert.Empty(d.Bans);
        Assert.Equal((null, 1, null), (d.BanSlots, d.EnemyBanSlots, d.Bench));
    }

    [Fact]
    public void En_ARAM_le_banc_remplace_les_bans_et_l_equipe_adverse()
    {
        const string aram = """
            {
              "localPlayerCellId": 0, "benchEnabled": true, "allowRerolling": true, "rerollsRemaining": 2,
              "benchChampions": [ { "championId": 99 } ],
              "myTeam": [ { "cellId": 0, "championId": 103, "assignedPosition": "" } ],
              "theirTeam": [ { "cellId": 5, "championId": 0 } ],
              "actions": [], "timer": { "phase": "FINALIZATION", "adjustedTimeLeftInPhase": 9000 }
            }
            """;
        var d = ChampSelectParser.Parse(aram, Names, 0)!;
        Assert.Equal(("final", 9, null, null), (d.Phase, d.Left, d.Position, d.BanSlots));
        Assert.Empty(d.Enemies);
        Assert.Equal(["Lux"], d.Bench!.Select(c => c.Name));
        Assert.Equal(2, d.Rerolls);
        Assert.True(d.Allies[0].Locked);
    }

    [Fact]
    public async Task Champ_select_puis_chargement_ou_annulation()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var client = new Client();
        var lobby = new Lobby { State = new LolClientState("ChampSelect", Session, Names) };
        var module = new GameModule(state, nav, input, client, lobby, new Clip(), new FakeTimeProvider(), NullLogger<GameModule>.Instance);

        await module.TickAsync();
        Assert.Equal("pick", state.GetSnapshot().Game!.Draft!.Phase);
        lobby.State = new LolClientState("GameStart", null, Names);
        await module.TickAsync();
        Assert.Equal("load", state.GetSnapshot().Game!.Draft!.Phase);
        client.Data = Json;
        await module.TickAsync();
        Assert.Null(state.GetSnapshot().Game!.Draft);

        // Partie finie, puis une nouvelle champ select annulée.
        client.Data = null;
        lobby.State = new LolClientState("EndOfGame", null, Names);
        await module.TickAsync();
        Assert.True(state.GetSnapshot().Game!.Over);
        lobby.State = new LolClientState("ChampSelect", Session, Names);
        await module.TickAsync();
        lobby.State = new LolClientState("Lobby", null, Names);
        await module.TickAsync();
        Assert.Null(state.GetSnapshot().Game);
    }

    private sealed class Clip : IHotkey
    {
        public int Sent;
        public void Send() => Sent++;
    }

    [Fact]
    public void Lit_le_joueur_et_son_equipe()
    {
        var g = LolParser.Parse(Json, 10_000)!;
        Assert.Equal(("Ahri", "Mid", 14), (g.Champion, g.Position, g.Level));
        Assert.Equal((6, 2, 9, 83), (g.Kills, g.Deaths, g.Assists, g.Participation));
        Assert.Equal((18, 12), (g.TeamKills, g.EnemyKills));
        Assert.Equal((182, 1240, 21, 1453), (g.Cs, g.Gold, g.Vision, g.Time));
        // Le dragon adverse n'est pas « ton » événement.
        Assert.Equal(("Tu as éliminé un adversaire", 1441), (g.Event, g.EventAt));
        Assert.Null(LolParser.Parse("{}", 0));
    }

    [Fact]
    public async Task Publie_la_partie_puis_le_bilan_et_envoie_le_clip()
    {
        var nav = new Navigator();
        var state = new BuddyState(nav);
        var input = new InputRouter(nav, new MascotController(state), NullLogger<InputRouter>.Instance);
        var client = new Client();
        var clip = new Clip();
        var module = new GameModule(state, nav, input, client, new Lobby(), clip, new FakeTimeProvider(), NullLogger<GameModule>.Instance);
        await module.StartAsync(CancellationToken.None);

        client.Data = Json;
        await module.TickAsync();
        Assert.Equal("Ahri", state.GetSnapshot().Game!.Champion);

        nav.Show(Mode.Game, "match");
        input.Handle(Envelope.Of(new Key(1)));
        Assert.Equal((1, "Clip envoyé"), (clip.Sent, nav.Current.Keys.Labels[0]));

        client.Data = null;
        await module.TickAsync();
        Assert.True(state.GetSnapshot().Game!.Over);
        await module.StopAsync(CancellationToken.None);
    }

    [Fact]
    public void Raccourci_clavier() =>
        Assert.Equal([0x11, 0x10, (byte)'S'], KeyboardHotkey.Parse("Ctrl+Shift+S"));
}
