using System.Text.Json;
using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Dev;

/// <summary>Les sessions Claude Code connues, déduites des hooks, et les chiffres de la barre de statut. Pas thread-safe.</summary>
public sealed class SessionTracker(TimeProvider clock)
{
    private static readonly TimeSpan Forget = TimeSpan.FromHours(2);
    private const int HistoryMax = 30;

    private sealed class Session
    {
        public required string Id;
        public string Project = "?";
        public SessionState State = SessionState.Idle;
        public string? Tool, Action, Prompt;
        public long Since;
        public DateTimeOffset Seen;
        public int Actions;
        public readonly List<DevEntry> History = [];
        public readonly Dictionary<string, DevFile> Files = new();
        public IReadOnlyList<DevStep> Plan = [];
        // Barre de statut
        public int? Ctx, Add, Del;
        public string? Model;
    }

    private readonly Dictionary<string, Session> _sessions = new();
    private Quota? _r5, _r7;

    public bool Working => _sessions.Values.Any(s => s.State is SessionState.Thinking or SessionState.Tool);
    public bool Failed => _sessions.Values.Any(s => s.State == SessionState.Error);

    private Session Touch(JsonElement input, string id)
    {
        if (!_sessions.TryGetValue(id, out var s))
            _sessions[id] = s = new Session { Id = id, Since = clock.GetUtcNow().ToUnixTimeSeconds() };
        if (input.Get("cwd").Str() is { } cwd) s.Project = Json.ProjectName(cwd);
        s.Seen = clock.GetUtcNow();
        return s;
    }

    /// <summary>Applique un événement. Rend vrai si une réponse vient de se terminer (petite fête).</summary>
    public bool Apply(JsonElement input)
    {
        if (input.Get("session_id").Str() is not { } id) return false;
        var name = input.Get("hook_event_name").Str();
        if (name == "SessionEnd")
        {
            _sessions.Remove(id);
            return false;
        }
        var s = Touch(input, id);
        switch (name)
        {
            case "UserPromptSubmit":
                s.State = SessionState.Thinking;
                s.Tool = s.Action = null;
                s.Prompt = input.Get("prompt").Str() is { } p ? Json.Cut(p.ReplaceLineEndings(" "), 160) : null;
                s.Since = clock.GetUtcNow().ToUnixTimeSeconds();
                s.Actions = 0;
                Log(s, "Nouvelle demande");
                break;
            case "PreToolUse":
                var tool = input.Get("tool_name").Str() ?? "?";
                s.State = SessionState.Tool;
                s.Tool = tool;
                s.Action = Describe(tool, input.Get("tool_input"));
                s.Actions++;
                Log(s, s.Action);
                if (tool == "TodoWrite") s.Plan = ReadPlan(input.Get("tool_input"));
                break;
            case "PostToolUse":
                s.State = SessionState.Thinking;
                CountLines(s, input.Get("tool_name").Str(), input.Get("tool_input"));
                break;
            case "Notification" when input.Get("notification_type").Str() == "idle_prompt":
                s.State = SessionState.Idle;
                s.Tool = null;
                break;
            case "Stop":
                s.State = SessionState.Done;
                s.Tool = null;
                Log(s, "Terminé");
                return true;
            case "StopFailure":
                s.State = SessionState.Error;
                s.Tool = null;
                Log(s, "Erreur : " + Json.Cut(input.Get("error").Str() ?? "inconnue", 60));
                break;
        }
        return false;
    }

    public void SetWaiting(JsonElement input, bool waiting)
    {
        if (input.Get("session_id").Str() is not { } id) return;
        if (waiting) Touch(input, id).State = SessionState.Waiting;
        else if (_sessions.TryGetValue(id, out var s) && s.State == SessionState.Waiting) s.State = SessionState.Thinking;
    }

    public void ApplyStatus(JsonElement status)
    {
        var limits = status.Get("rate_limits");
        _r5 = ReadQuota(limits.Get("five_hour")) ?? _r5;
        _r7 = ReadQuota(limits.Get("seven_day")) ?? _r7;
        if (status.Get("session_id").Str() is not { } id) return;
        var s = Touch(status, id);
        if (status.Get("context_window").Get("used_percentage").Num() is { } used) s.Ctx = Percent(100 - used);
        s.Model = status.Get("model").Get("display_name").Str() ?? s.Model;
        if (status.Get("cost").Get("total_lines_added").Num() is { } a) s.Add = (int)a;
        if (status.Get("cost").Get("total_lines_removed").Num() is { } d) s.Del = (int)d;
    }

    public Contracts.Dev Snapshot(bool silent)
    {
        var limit = clock.GetUtcNow() - Forget;
        foreach (var old in _sessions.Values.Where(s => s.Seen < limit).ToList()) _sessions.Remove(old.Id);

        var ordered = _sessions.Values
            .OrderByDescending(s => s.State == SessionState.Waiting)
            .ThenByDescending(s => s.Seen)
            .ToList();
        var c = ordered.FirstOrDefault();
        var current = c is null ? null : new DevCurrent(
            c.Project, c.State, c.Since, c.Actions,
            c.History.AsEnumerable().Reverse().ToList(), c.Files.Values.ToList(), c.Plan.ToList(), c.Action, c.Prompt);

        return new Contracts.Dev(
            ordered.Select(s => new DevSession(s.Id, s.Project, s.State, s.Tool)).ToList(),
            c?.Ctx, _r5, _r7, c?.Model, c?.Add, c?.Del, current, silent ? true : null);
    }

    public string Project(JsonElement input) => Json.ProjectName(input.Get("cwd").Str());

    public static string Describe(string tool, JsonElement? input)
    {
        var file = input.Get("file_path").Str() is { } p ? Json.ProjectName(p) : null;
        return Json.Cut(tool switch
        {
            "Edit" or "MultiEdit" or "Write" => $"Modifie {file}",
            "Read" => $"Lit {file}",
            "Bash" or "PowerShell" => (input.Get("description").Str() ?? input.Get("command").Str() ?? tool).ReplaceLineEndings(" "),
            "Grep" or "Glob" => "Cherche dans le code",
            "WebFetch" or "WebSearch" => "Cherche sur le web",
            "TodoWrite" => "Met à jour le plan",
            _ => tool,
        }, 80);
    }

    private void Log(Session s, string text)
    {
        s.History.Add(new DevEntry(clock.GetUtcNow().ToUnixTimeSeconds(), text));
        if (s.History.Count > HistoryMax) s.History.RemoveAt(0);
    }

    // Estimation à partir des arguments de l'outil, pas un vrai diff.
    private static void CountLines(Session s, string? tool, JsonElement? input)
    {
        if (tool is not ("Edit" or "Write") || input.Get("file_path").Str() is not { } path) return;
        static int Lines(string? text) => string.IsNullOrEmpty(text) ? 0 : text.TrimEnd('\n').Split('\n').Length;
        var add = Lines(input.Get(tool == "Write" ? "content" : "new_string").Str());
        var del = tool == "Write" ? 0 : Lines(input.Get("old_string").Str());
        var name = Json.ProjectName(path);
        var before = s.Files.GetValueOrDefault(path) ?? new DevFile(name, 0, 0);
        s.Files[path] = before with { Add = before.Add + add, Del = before.Del + del };
    }

    private static IReadOnlyList<DevStep> ReadPlan(JsonElement? input) =>
        input.Get("todos") is { ValueKind: JsonValueKind.Array } todos
            ? todos.EnumerateArray()
                .Select(t => new DevStep(Json.Cut(((JsonElement?)t).Get("content").Str() ?? "", 60), ((JsonElement?)t).Get("status").Str() ?? "pending"))
                .Take(20).ToList()
            : [];

    private static int Percent(double v) => (int)Math.Round(Math.Clamp(v, 0, 100));

    private static Quota? ReadQuota(JsonElement? window) =>
        window.Get("used_percentage").Num() is { } used && window.Get("resets_at").Num() is { } reset
            ? new Quota(Percent(100 - used), (long)reset)
            : null;
}
