using System.Text.Json;
using Clicky.Agent.Contracts;
using Clicky.Agent.Link;
using Clicky.Agent.State;

namespace Clicky.Agent.Modules.Dev;

/// <summary>
/// DEV : sessions Claude Code, file des autorisations, carte affichée, mascotte.
///
/// Règle non négociable : <see cref="Decision.Allow"/> ne sort d'ici que par <see cref="Answer"/>, pour la carte
/// affichée, après <see cref="ArmDelay"/>. Délai dépassé, connexion coupée, aucun écran : pas de décision (null),
/// et Claude Code repose la question dans le terminal.
/// </summary>
public sealed class DevModule : IHostedService
{
    /// <summary>Un appui arrivé juste après l'apparition de la carte visait sans doute l'écran précédent.</summary>
    public static readonly TimeSpan ArmDelay = TimeSpan.FromMilliseconds(700);
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(10);
    private const int FullMax = 2000;

    private sealed class Pending
    {
        public required string Id, Session, Project, Tool, Summary, Key;
        public required JsonElement Input;
        public required RiskClassifier.Assessment Risk;
        public string? Command;
        public long Expires;
        public DateTimeOffset? ShownAt;
        public bool Open;
        public ITimer? Timer;
        public readonly TaskCompletionSource<Decision?> Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly object _gate = new();
    private readonly BuddyState _state;
    private readonly Navigator _navigator;
    private readonly MascotController _mascot;
    private readonly InputRouter _input;
    private readonly TimeProvider _clock;
    private readonly SessionTracker _sessions;
    private readonly List<Pending> _queue = [];
    private readonly Dictionary<(string Session, string Command), int> _accepted = new();
    private (Mode Mode, string Screen)? _return;
    private bool _silent;
    private int _nextId;
    // Crans de défilement de la commande affichée. Lu par le Navigator sous son propre verrou : surtout pas _gate.
    private volatile int _scroll = 1;
    private Func<Mode, string, int>? _otherCounts;

    public DevModule(BuddyState state, Navigator navigator, MascotController mascot, InputRouter input, TimeProvider clock)
    {
        _state = state;
        _navigator = navigator;
        _mascot = mascot;
        _input = input;
        _clock = clock;
        _sessions = new SessionTracker(clock);
    }

    public TimeSpan Timeout { get; init; } = DefaultTimeout;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _input.KeyPressed += OnKey;
        _input.PermissionAnswered += Answer;
        _state.Changed += OnChanged;
        _otherCounts = _navigator.SelectableCount;
        _navigator.SelectableCount = (mode, screen) =>
            mode == Mode.Dev && screen == "perm" ? _scroll : _otherCounts?.Invoke(mode, screen) ?? 0;
        lock (_gate) Publish();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _input.KeyPressed -= OnKey;
        _input.PermissionAnswered -= Answer;
        _state.Changed -= OnChanged;
        lock (_gate)
            foreach (var p in _queue.ToList()) Resolve(p, null);
        return Task.CompletedTask;
    }

    public void HandleEvent(JsonElement e)
    {
        lock (_gate)
        {
            ReleaseSuperseded(e);
            if (e.Get("hook_event_name").Str() == "SessionEnd" && e.Get("session_id").Str() is { } ended)
                foreach (var key in _accepted.Keys.Where(k => k.Session == ended).ToList()) _accepted.Remove(key);
            var finished = _sessions.Apply(e);
            Publish();
            if (finished && _queue.Count == 0) _mascot.Celebrate();
        }
    }

    public void HandleStatus(JsonElement status)
    {
        lock (_gate)
        {
            _sessions.ApplyStatus(status);
            Publish();
        }
    }

    public async Task<Decision?> RequestPermissionAsync(JsonElement request, CancellationToken aborted)
    {
        Pending p;
        lock (_gate)
        {
            // En silence, ou sans aucun écran pour répondre, on ne retient pas Claude Code.
            if (_silent || _state.Screens == 0) return null;
            p = Create(request);
            _queue.Add(p);
            _sessions.SetWaiting(p.Input, true);
            p.Timer = _clock.CreateTimer(_ => Release(p), null, Timeout, System.Threading.Timeout.InfiniteTimeSpan);
            _mascot.Wake();
            if (_queue.Count == 1) ShowHead();
            Publish();
        }
        using var registration = aborted.Register(() => Release(p));
        return await p.Done.Task;
    }

    public void Answer(PermAnswer answer)
    {
        lock (_gate)
        {
            var head = _queue.FirstOrDefault();
            if (head is null || head.Id != answer.Id || head.ShownAt is not { } shown) return;
            if (_clock.GetUtcNow() - shown < ArmDelay) return;
            if (answer.Decision == Decision.Allow && head.Command is { } cmd)
            {
                var key = (head.Session, Json.Cut(cmd, 40));
                _accepted[key] = _accepted.GetValueOrDefault(key) + 1;
            }
            Resolve(head, answer.Decision);
        }
    }

    private void OnKey(Key key, View view)
    {
        if (view.Mode != Mode.Dev) return;
        lock (_gate)
        {
            switch (view.Screen, key.N)
            {
                // Sur la carte, les touches 1 et 2 ne décident rien : seul perm.answer, qui nomme la carte, le fait.
                case ("perm", 3) when _queue.Count > 0: _queue[0].Open = !_queue[0].Open; break;
                case ("perm", 4) when _queue.Count > 0: Resolve(_queue[0], null); return;
                case ("session", 3): _silent = !_silent; break;
                default: return;
            }
            Publish();
        }
    }

    private void OnChanged(Envelope e)
    {
        if (e.T != "view") return;
        lock (_gate) UpdateMascot();
    }

    private Pending Create(JsonElement request)
    {
        var input = request.Clone();
        var tool = input.Get("tool_name").Str() ?? "?";
        var args = input.Get("tool_input");
        var command = args.Get("command").Str() ?? args.Get("file_path").Str() ?? args.Get("url").Str()
            ?? (args is { } raw ? raw.GetRawText() : null);
        var summary = args.Get("description").Str() ?? (args.Get("file_path").Str() is { } f
            ? $"{(tool == "Read" ? L.T("Lire", "Read") : L.T("Modifier", "Edit"))} {Json.ProjectName(f)}"
            : L.T($"Utiliser {tool}", $"Use {tool}"));
        return new Pending
        {
            Id = $"p{++_nextId}-{Guid.NewGuid().ToString("N")[..8]}",
            Session = input.Get("session_id").Str() ?? "?",
            Project = _sessions.Project(input),
            Tool = tool,
            Summary = Json.Cut(summary.ReplaceLineEndings(" "), 100),
            Key = Fingerprint(input),
            Input = input,
            Risk = RiskClassifier.Assess(tool, command),
            Command = command,
            Expires = (_clock.GetUtcNow() + Timeout).ToUnixTimeSeconds(),
        };
    }

    private static string Fingerprint(JsonElement e) =>
        $"{e.Get("session_id").Str()}|{e.Get("tool_name").Str()}|{(e.Get("tool_input") is { } i ? i.GetRawText() : "")}";

    /// <summary>La demande a été tranchée ailleurs (terminal) : on retire la carte sans rien décider.</summary>
    private void ReleaseSuperseded(JsonElement e)
    {
        var name = e.Get("hook_event_name").Str();
        var session = e.Get("session_id").Str();
        var stale = name switch
        {
            "PostToolUse" => _queue.Where(p => p.Key == Fingerprint(e)).Take(1).ToList(),
            "Stop" or "StopFailure" or "UserPromptSubmit" or "SessionEnd" when e.Get("agent_id") is null =>
                _queue.Where(p => p.Session == session).ToList(),
            _ => [],
        };
        foreach (var p in stale) Resolve(p, null);
    }

    private void Release(Pending p)
    {
        lock (_gate) Resolve(p, null);
    }

    private void Resolve(Pending p, Decision? decision)
    {
        var wasHead = _queue.Count > 0 && _queue[0] == p;
        if (!_queue.Remove(p)) return;
        p.Timer?.Dispose();
        if (!_queue.Any(q => q.Session == p.Session)) _sessions.SetWaiting(p.Input, false);
        p.Done.TrySetResult(decision);

        if (_queue.Count == 0)
        {
            var view = _navigator.Current.View;
            if (_return is { } back && view is { Mode: Mode.Dev, Screen: "perm" }) _navigator.Show(back.Mode, back.Screen);
            _return = null;
        }
        else if (wasHead) ShowHead();
        Publish();
    }

    private void ShowHead()
    {
        var view = _navigator.Current.View;
        if (view is not { Mode: Mode.Dev, Screen: "perm" }) _return ??= (view.Mode, view.Screen);
        _queue[0].ShownAt = _clock.GetUtcNow();
        _navigator.Show(Mode.Dev, "perm");
    }

    private void Publish()
    {
        var card = Card();
        _scroll = card is null ? 1 : ScrollSteps(card);
        _state.SetPerm(card);
        _state.SetDev(_sessions.Snapshot(_silent));
        _navigator.SetLabel(Mode.Dev, "session", 2, _silent ? L.T("Réactiver", "Unmute") : null);
        UpdateMascot();
    }

    // L'écran montre 5 lignes (12 en détail) d'environ 70 caractères ; on compte large pour toujours atteindre la fin.
    private static int ScrollSteps(Perm card)
    {
        var rows = (card.Cmd ?? "").Split('\n').Sum(line => 1 + Math.Max(0, line.Length - 1) / 60);
        return Math.Max(1, rows - (card.Open == true ? 12 : 5) + 1);
    }

    private Perm? Card()
    {
        if (_queue.Count == 0) return null;
        var p = _queue[0];
        var accepted = _accepted.Where(a => a.Key.Session == p.Session)
            .Select(a => new Accepted(a.Key.Command, a.Value)).TakeLast(3).ToList();
        var full = p.Command is null ? null
            : p.Command.Length <= FullMax ? p.Command
            : p.Command[..FullMax] + L.T($"\n… TRONQUÉ ({p.Command.Length - FullMax} caractères de plus : voir le terminal)", $"\n… CUT ({p.Command.Length - FullMax} more characters: see the terminal)");
        return new Perm(p.Id, p.Project, p.Tool, p.Summary, p.Expires, p.Risk.Risk, p.Risk.Impact,
            full, _queue.Count, accepted, p.Open ? true : null);
    }

    private void UpdateMascot()
    {
        var onDev = _navigator.Current.View.Mode == Mode.Dev;
        _mascot.SetActivity(
            _queue.Count > 0 ? new Mascot(Anim.Alert, Bar.OrangePulse)
            : onDev && _sessions.Failed ? new Mascot(Anim.Idle, Bar.Red)
            : onDev && _sessions.Working ? new Mascot(Anim.Think, Bar.White)
            : new Mascot(Anim.Mode, _sessions.Working ? Bar.White : Bar.Off));
    }
}
