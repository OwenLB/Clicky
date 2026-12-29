using System.Text.Json;
using System.Text.RegularExpressions;
using Clicky.Agent.Contracts;

namespace Clicky.Agent.Modules.Dev;

/// <summary>Les sessions Claude Code connues, déduites des hooks, et les chiffres de la barre de statut. Pas thread-safe.</summary>
public sealed class SessionTracker(TimeProvider clock)
{
    private static readonly TimeSpan Forget = TimeSpan.FromHours(2);
    // Une réponse pas encore vue garde sa session plus longtemps : le temps d'une vraie absence.
    private static readonly TimeSpan ForgetUnseen = TimeSpan.FromHours(12);
    private const int HistoryMax = 30;
    private const int DoneTextMax = 320;

    private sealed class Session
    {
        public required string Id;
        public string Project = "?";
        public SessionState State = SessionState.Idle;
        public string? Tool, Action;
        public long Since;
        public DateTimeOffset Seen;
        // Dernier événement de travail : la barre de statut d'une session inactive ne compte pas.
        public DateTimeOffset Active;
        public int Actions;
        public readonly List<DevEntry> History = [];
        public readonly Dictionary<string, DevFile> Files = new();
        public IReadOnlyList<DevStep> Plan = [];
        public DevDone? Done;
        // Barre de statut
        public int? Ctx, Add, Del;
        public long? CtxTok, CtxMax, CtxRead, CacheUntil;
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
        if (Folder(input) is not null) s.Project = Project(input);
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
        s.Active = s.Seen;
        // Nouvelle demande, ou Claude reprend tout seul : la réponse d'avant n'attend plus d'être vue.
        if (name is "UserPromptSubmit" or "PreToolUse") s.Done = null;
        switch (name)
        {
            case "UserPromptSubmit":
                s.State = SessionState.Thinking;
                s.Tool = s.Action = null;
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
                s.Done = new DevDone(s.Project, clock.GetUtcNow().ToUnixTimeSeconds(), Plain(input.Get("last_assistant_message").Str()));
                Log(s, "Terminé");
                return true;
            case "StopFailure":
                s.State = SessionState.Error;
                s.Tool = null;
                var error = input.Get("error").Str() ?? "inconnue";
                s.Done = new DevDone(s.Project, clock.GetUtcNow().ToUnixTimeSeconds(), Json.Cut(error, DoneTextMax), Error: true);
                Log(s, "Erreur : " + Json.Cut(error, 60));
                break;
        }
        return false;
    }

    public bool Unseen => _sessions.Values.Any(s => s.Done is not null);

    public void MarkSeen()
    {
        foreach (var s in _sessions.Values) s.Done = null;
    }

    public void SetWaiting(JsonElement input, bool waiting)
    {
        if (input.Get("session_id").Str() is not { } id) return;
        if (waiting)
        {
            var w = Touch(input, id);
            w.State = SessionState.Waiting;
            w.Active = w.Seen;
        }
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
        var window = status.Get("context_window");
        s.CtxMax = (long?)window.Get("context_window_size").Num() ?? s.CtxMax;
        var usage = window.Get("current_usage");
        if (usage.Get("input_tokens").Num() is { } input)
            s.CtxTok = (long)(input + (usage.Get("cache_creation_input_tokens").Num() ?? 0) + (usage.Get("cache_read_input_tokens").Num() ?? 0));
        s.CtxRead = (long?)usage.Get("cache_read_input_tokens").Num() ?? s.CtxRead;
        s.CacheUntil = (long?)status.Get("prompt_cache").Get("expires_at").Num() ?? s.CacheUntil;
        if (status.Get("context_window").Get("used_percentage").Num() is { } share && s is { CtxTok: { } tok, CtxMax: { } size })
            s.CtxMax = Window(tok, size, share);
        s.Model = status.Get("model").Get("display_name").Str() ?? s.Model;
        if (status.Get("cost").Get("total_lines_added").Num() is { } a) s.Add = (int)a;
        if (status.Get("cost").Get("total_lines_removed").Num() is { } d) s.Del = (int)d;
    }

    public Contracts.Dev Snapshot(bool silent)
    {
        var now = clock.GetUtcNow();
        foreach (var old in _sessions.Values.Where(s => now - s.Seen > (s.Done is null ? Forget : ForgetUnseen)).ToList()) _sessions.Remove(old.Id);

        var ordered = _sessions.Values
            .OrderByDescending(s => s.State == SessionState.Waiting)
            .ThenByDescending(s => s.Active)
            .ThenByDescending(s => s.Seen)
            .ToList();
        var c = ordered.FirstOrDefault();
        var current = c is null ? null : new DevCurrent(
            c.Project, c.State, c.Since, c.Actions,
            c.History.AsEnumerable().Reverse().ToList(), c.Files.Values.ToList(), c.Plan.ToList(), c.Action);

        var done = _sessions.Values.Select(s => s.Done).OfType<DevDone>().OrderByDescending(d => d.At).ToList();

        return new Contracts.Dev(
            ordered.Select(s => new DevSession(s.Id, s.Project, s.State, s.Tool)).ToList(),
            c?.Ctx, _r5, _r7, c?.Model, c?.Add, c?.Del, current, silent ? true : null,
            c?.CtxTok, c?.CtxMax, c?.CtxRead, c?.CacheUntil, done.Count > 0 ? done : null);
    }

    /// <summary>
    /// Le nom du projet : la racine du dépôt git, pas le dossier courant (un « cd web » ne renomme pas la session).
    /// </summary>
    public string Project(JsonElement input)
    {
        var folder = Folder(input);
        for (var dir = folder; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
            if (Path.Exists(Path.Combine(dir, ".git"))) return Json.ProjectName(dir);
        return Json.ProjectName(folder);
    }

    // La barre de statut donne le dossier du projet ; les hooks ne donnent que le dossier courant.
    private static string? Folder(JsonElement input) =>
        input.Get("workspace").Get("project_dir").Str() ?? input.Get("cwd").Str();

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
            "AskUserQuestion" => "Te pose une question",
            _ => tool,
        }, 80);
    }

    /// <summary>Le début d'une réponse, sans sa mise en forme Markdown, sur une ligne.</summary>
    public static string? Plain(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return null;
        var text = Regex.Replace(markdown, @"```.*?(```|\z)", " ", RegexOptions.Singleline);
        text = Regex.Replace(text, @"!?\[([^\]]*)\]\([^)]*\)", "$1");
        text = Regex.Replace(text, @"^\s*(#{1,6}|>|[-*+])\s+", "", RegexOptions.Multiline);
        text = Regex.Replace(text, @"\*\*|`", "");
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text.Length == 0 ? null : Json.Cut(text, DoneTextMax);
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

    /// <summary>
    /// La fenêtre sur laquelle Claude Code calcule son pourcentage : elle peut être plus petite que la taille
    /// annoncée (compaction automatique à 400 k sur un modèle de 1 M). Le pourcentage est arrondi à l'entier :
    /// on garde la taille annoncée si elle colle, sinon le multiple de 100 k compatible, sinon l'estimation.
    /// </summary>
    private static long Window(long tokens, long size, double used)
    {
        if (tokens <= 0 || used < 1) return size;
        double low = tokens * 100 / (used + 0.5), high = tokens * 100 / (used - 0.5);
        if (size >= low && size <= high) return size;
        var estimate = tokens * 100 / used;
        var round = (long)Math.Round(estimate / 100_000) * 100_000;
        return round >= low && round <= high ? round : (long)estimate;
    }

    private static int Percent(double v) => (int)Math.Round(Math.Clamp(v, 0, 100));

    private static Quota? ReadQuota(JsonElement? window) =>
        window.Get("used_percentage").Num() is { } used && window.Get("resets_at").Num() is { } reset
            ? new Quota(Percent(100 - used), (long)reset)
            : null;
}
