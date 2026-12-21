using Clicky.Agent.Contracts;

namespace Clicky.Agent.State;

/// <summary>
/// L'état central de l'agent : une valeur par section du protocole. Chaque modification est publiée
/// par <see cref="Changed"/> sous forme de message prêt à envoyer aux écrans connectés.
/// </summary>
public sealed class BuddyState
{
    private readonly object _gate = new();
    private readonly TimeProvider _clock;

    private View _view;
    private Keys _keys;
    private Mascot _mascot = new(Anim.Mode, Bar.Off);
    private Power _power = new(true);
    private Home _home = new(null, [], [], false);
    private Focus _focus = new(FocusPhase.Off, 0, 0, 0, 0, 4, false);
    private Hw _hw = new(new CpuHw(), new GpuHw(), new RamHw());
    private Media? _media;
    private Game? _game;
    private Discord? _discord;
    private Sounds _sounds = new(0, 1, ["", "", "", ""]);
    private Dev _dev = new([]);
    private Perm? _perm;

    public BuddyState(Navigator navigator, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        (_view, _keys) = navigator.Current;
        navigator.Changed += (view, keys) =>
        {
            lock (_gate) (_view, _keys) = (view, keys);
            Publish(Envelope.Of(view));
            Publish(Envelope.Of(keys));
        };
    }

    /// <summary>Message à envoyer à tous les écrans connectés.</summary>
    public event Action<Envelope>? Changed;

    private int _screens;

    /// <summary>Nombre d'écrans connectés et authentifiés.</summary>
    public int Screens => Volatile.Read(ref _screens);
    public void AttachScreen() => Interlocked.Increment(ref _screens);
    public void DetachScreen() => Interlocked.Decrement(ref _screens);

    public Time Now()
    {
        var now = _clock.GetLocalNow();
        return new Time(now.ToUnixTimeSeconds(), (int)now.Offset.TotalMinutes);
    }

    public Snapshot GetSnapshot()
    {
        lock (_gate)
            return new Snapshot(
                Protocol.Version, Now(), _view, _keys, _mascot, _power, _home, _focus, _hw,
                _media, _game, _discord, _sounds, _dev, _perm);
    }

    public void PublishTime() => Publish(Envelope.Of(Now()));

    public void SetHw(Hw hw) { lock (_gate) _hw = hw; Publish(Envelope.Of(hw)); }
    public void SetMascot(Mascot m) { lock (_gate) _mascot = m; Publish(Envelope.Of(m)); }
    public void SetPower(Power p) { lock (_gate) _power = p; Publish(Envelope.Of(p)); }
    public void SetHome(Home h) { lock (_gate) _home = h; Publish(Envelope.Of(h)); }
    public void SetFocus(Focus f) { lock (_gate) _focus = f; Publish(Envelope.Of(f)); }
    public void SetSounds(Sounds s) { lock (_gate) _sounds = s; Publish(Envelope.Of(s)); }
    public void SetDev(Dev d) { lock (_gate) _dev = d; Publish(Envelope.Of(d)); }

    /// <summary>La pochette ne fait pas partie du snapshot : chaque nouvel écran la reçoit juste après.</summary>
    public Cover? Cover { get; private set; }
    public void SetCover(Cover c) { lock (_gate) Cover = c; Publish(Envelope.Of(c)); }

    public void SetMedia(Media? m) { lock (_gate) _media = m; Publish(m is null ? Envelope.Empty("media") : Envelope.Of(m)); }
    public void SetGame(Game? g) { lock (_gate) _game = g; Publish(g is null ? Envelope.Empty("game") : Envelope.Of(g)); }
    public void SetDiscord(Discord? d) { lock (_gate) _discord = d; Publish(d is null ? Envelope.Empty("discord") : Envelope.Of(d)); }
    public void SetPerm(Perm? p) { lock (_gate) _perm = p; Publish(p is null ? Envelope.Empty("perm") : Envelope.Of(p)); }

    // Un abonné peut publier à son tour (ChipsModule à chaque « view ») : ces messages-là partent après celui
    // en cours, sinon les derniers abonnés recevraient l'ancien après le nouveau.
    private readonly ThreadLocal<Queue<Envelope>?> _publishing = new();

    private void Publish(Envelope e)
    {
        if (_publishing.Value is { } queue)
        {
            queue.Enqueue(e);
            return;
        }
        queue = new Queue<Envelope>([e]);
        _publishing.Value = queue;
        try
        {
            while (queue.TryDequeue(out var next)) Changed?.Invoke(next);
        }
        finally
        {
            _publishing.Value = null;
        }
    }
}
