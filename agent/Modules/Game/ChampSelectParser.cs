using System.Text.Json;
using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Gaming;

/// <summary>La session de champ select telle qu'on la voit dans le client : champions, bans, temps. Jamais de pseudo.</summary>
public static class ChampSelectParser
{
    public static Draft? Parse(string json, IReadOnlyDictionary<int, string> names, long nowMs)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var me = Number(root, "localPlayerCellId");
            var actions = root.GetProperty("actions").EnumerateArray().SelectMany(g => g.EnumerateArray()).ToList();

            Champ Make(int id, string? position = null, bool isMe = false, bool locked = true) =>
                new(id, names.GetValueOrDefault(id, id > 0 ? "?" : ""), position, isMe ? true : null, locked ? true : null);

            var allies = root.GetProperty("myTeam").EnumerateArray().Select(p =>
            {
                var cell = Number(p, "cellId");
                var id = Number(p, "championId");
                var locked = actions.Any(a => Text(a, "type") == "pick" && Number(a, "actorCellId") == cell && Flag(a, "completed"))
                    || (id > 0 && !actions.Any(a => Text(a, "type") == "pick" && Number(a, "actorCellId") == cell));
                // Pas encore choisi : on montre le champion survolé.
                if (id == 0) id = Number(p, "championPickIntent");
                return Make(id, Position(Text(p, "assignedPosition")), cell == me, locked && id > 0);
            }).ToList();

            var enemies = root.GetProperty("theirTeam").EnumerateArray()
                .Select(p => Make(Number(p, "championId"), Position(Text(p, "assignedPosition")))).ToList();

            List<Champ> Bans(bool ally) => actions
                .Where(a => Text(a, "type") == "ban" && Flag(a, "completed") && Flag(a, "isAllyAction") == ally && Number(a, "championId") > 0)
                .Select(a => Make(Number(a, "championId"))).ToList();

            // ARAM : un banc remplace les bans, et il n'y a pas de postes.
            var bench = Flag(root, "benchEnabled") && root.TryGetProperty("benchChampions", out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Select(c => Make(Number(c, "championId"))).Where(c => c.Id > 0).ToList()
                : null;
            int Slots(bool ally) => actions.Count(a => Text(a, "type") == "ban" && Flag(a, "isAllyAction") == ally);
            var banSlots = Slots(true);
            var enemyBanSlots = Slots(false);
            // En aveugle ou en ARAM, l'équipe d'en face reste cachée : inutile d'afficher cinq cases vides.
            if (banSlots + enemyBanSlots == 0 && enemies.All(c => c.Id == 0)) enemies = [];

            var mine = actions.FirstOrDefault(a => Flag(a, "isInProgress") && Number(a, "actorCellId") == me);
            var current = actions.FirstOrDefault(a => Flag(a, "isInProgress"));
            var timer = root.GetProperty("timer");
            var phase = Text(timer, "phase") switch
            {
                "PLANNING" => "plan",
                "FINALIZATION" => "final",
                _ => current.ValueKind == JsonValueKind.Object && Text(current, "type") == "ban" ? "ban" : "pick",
            };
            // Le client donne le temps restant à un instant donné : on retire ce qui s'est écoulé depuis.
            var left = Number(timer, "adjustedTimeLeftInPhase")
                - (timer.TryGetProperty("internalNowInEpochMs", out var at) && at.ValueKind == JsonValueKind.Number ? nowMs - at.GetInt64() : 0);

            return new Draft(phase, (int)Math.Clamp(left / 1000, 0, 999), allies, enemies, Bans(true), Bans(false))
            {
                Position = allies.FirstOrDefault(a => a.Me == true)?.Position,
                YourTurn = mine.ValueKind == JsonValueKind.Object ? true : null,
                BanSlots = banSlots > 0 ? banSlots : null,
                EnemyBanSlots = enemyBanSlots > 0 ? enemyBanSlots : null,
                Bench = bench,
                Rerolls = bench is not null && Flag(root, "allowRerolling") ? Number(root, "rerollsRemaining") : null,
            };
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { return null; }
    }

    private static string? Position(string p) => p switch
    {
        "top" => "Top", "jungle" => "Jungle", "middle" => "Mid", "bottom" => "Bot", "utility" => "Support", _ => null,
    };

    private static string Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    private static int Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? (int)v.GetDouble() : 0;

    private static bool Flag(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
