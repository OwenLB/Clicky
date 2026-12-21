using System.Text.Json;
using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Gaming;

/// <summary>
/// Traduit <c>allgamedata</c> en ce que l'écran montre : le joueur, son équipe, et le score du tableau.
/// Rien sur les sorts, objets ou minuteurs adverses.
/// </summary>
public static class LolParser
{
    public static Game? Parse(string json, long now)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var me = root.GetProperty("activePlayer");
            var myNames = Names(me);
            var players = root.GetProperty("allPlayers").EnumerateArray().ToList();
            var mine = players.FirstOrDefault(p => Names(p).Overlaps(myNames));
            if (mine.ValueKind != JsonValueKind.Object) return null; // spectateur, ou écran de chargement

            // La fiche complète connaît tous ses noms : les événements n’en utilisent qu’un.
            myNames.UnionWith(Names(mine));
            var team = Text(mine, "team");
            int Kills(bool ally) => players.Where(p => (Text(p, "team") == team) == ally)
                .Sum(p => Number(p.GetProperty("scores"), "kills"));
            var scores = mine.GetProperty("scores");
            int k = Number(scores, "kills"), d = Number(scores, "deaths"), a = Number(scores, "assists");
            var cs = Number(scores, "creepScore");
            var time = Number(root.GetProperty("gameData"), "gameTime");
            var teamKills = Kills(true);

            var allies = players.Where(p => Text(p, "team") == team).SelectMany(Names).ToHashSet();
            string? last = null, result = null;
            int? lastAt = null;
            foreach (var e in root.GetProperty("events").GetProperty("Events").EnumerateArray())
            {
                if (Text(e, "EventName") == "GameEnd")
                {
                    result = Text(e, "Result") switch { "Win" => "win", "Lose" => "lose", _ => null };
                    continue;
                }
                if (Describe(e, myNames, allies) is { } text) (last, lastAt) = (text, Number(e, "EventTime"));
            }

            return new Game("League of Legends", now - time)
            {
                Champion = Text(mine, "championName"),
                Position = Text(mine, "position") switch
                {
                    "TOP" => "Top", "JUNGLE" => "Jungle", "MIDDLE" => "Mid", "BOTTOM" => "Bot", "UTILITY" => "Support", _ => null,
                },
                Level = Number(mine, "level"),
                Kills = k, Deaths = d, Assists = a,
                Participation = teamKills > 0 ? Math.Min(100, (int)Math.Round(100.0 * (k + a) / teamKills)) : null,
                TeamKills = teamKills, EnemyKills = Kills(false),
                Cs = cs, Gold = Number(me, "currentGold"), Vision = Number(scores, "wardScore"),
                Time = time, Event = last, EventAt = lastAt, Result = result,
            };
        }
        // Pendant le chargement, des champs manquent encore : on attend la lecture suivante.
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    private static string? Describe(JsonElement e, HashSet<string> me, HashSet<string> allies)
    {
        var killer = Text(e, "KillerName");
        var byMe = me.Contains(killer);
        var assisted = e.TryGetProperty("Assisters", out var list) && list.ValueKind == JsonValueKind.Array
            && list.EnumerateArray().Any(x => me.Contains(x.GetString() ?? ""));
        var byTeam = allies.Contains(killer);
        return Text(e, "EventName") switch
        {
            "ChampionKill" when me.Contains(Text(e, "VictimName")) => "Tu es mort",
            "ChampionKill" when byMe => "Tu as éliminé un adversaire",
            "ChampionKill" when assisted => "Tu as participé à une élimination",
            "Multikill" when byMe => Number(e, "KillStreak") switch { 2 => "Doublé !", 3 => "Triplé !", 4 => "Quadruplé !", _ => "Quintuplé !" },
            "DragonKill" when byTeam => "Dragon pour ton équipe",
            "BaronKill" when byTeam => "Baron pour ton équipe",
            "HeraldKill" when byTeam => "Héraut pour ton équipe",
            "TurretKilled" when byMe => "Tu as détruit une tourelle",
            _ => null,
        };
    }

    // Selon la version, les événements nomment un joueur par son Riot ID, son nom de jeu ou son nom d'invocateur.
    private static HashSet<string> Names(JsonElement player) =>
        new[] { "riotId", "riotIdGameName", "summonerName" }.Select(n => Text(player, n)).Where(n => n.Length > 0).ToHashSet();

    private static string Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    private static int Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? (int)v.GetDouble() : 0;
}
