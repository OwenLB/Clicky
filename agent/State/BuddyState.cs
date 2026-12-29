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
    private Ask? _ask;

    public BuddyState(Navigator navigator, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        (_view, _keys) = navigator.Current;
        navigator.Changed += (_, _) =>
        {
            Envelope view, keys;
            lock (_gate)
            {
                // Relu ici : si deux changements se croisent, le dernier l'emporte toujours.
                (_view, _keys) = navigator.Current;
                (view, keys) = (Number(Envelope.Of(_view)), Number(Envelope.Of(_keys)));
            }
            Publish(view);
            Publish(keys);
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
                _media, _game, _discord, _sounds, _dev, _perm, _ask);
    }

    public void PublishTime() => Set(() => { }, Envelope.Of(Now()));

    // La valeur et son numéro d'ordre vont ensemble : deux fils qui publient en même temps ne peuvent pas laisser
    // un écran sur l'ancienne valeur (voir ClientSession).
    private long _seq;
    private Envelope Number(Envelope e) => e with { Seq = ++_seq };

    private void Set(Action store, Envelope e)
    {
        lock (_gate)
        {
            store();
            e = Number(e);
        }
        Publish(e);
    }

    public void SetHw(Hw hw) => Set(() => _hw = hw, Envelope.Of(hw));
    public void SetMascot(Mascot m) => Set(() => _mascot = m, Envelope.Of(m));
    public void SetPower(Power p) => Set(() => _power = p, Envelope.Of(p));
    public void SetHome(Home h) => Set(() => _home = h, Envelope.Of(h));
    public void SetFocus(Focus f) => Set(() => _focus = f, Envelope.Of(f));
    public void SetSounds(Sounds s) => Set(() => _sounds = s, Envelope.Of(s));
    public void SetDev(Dev d) => Set(() => _dev = d, Envelope.Of(d));

    /// <summary>La pochette ne fait pas partie du snapshot : chaque nouvel écran la reçoit juste après.</summary>
    public Cover? Cover { get; private set; }
    public void SetCover(Cover c) => Set(() => Cover = c, Envelope.Of(c));

    public void SetMedia(Media? m) => Set(() => _media = m, m is null ? Envelope.Empty("media") : Envelope.Of(m));
    public void SetGame(Game? g) => Set(() => _game = g, g is null ? Envelope.Empty("game") : Envelope.Of(g));
    public void SetDiscord(Discord? d) => Set(() => _discord = d, d is null ? Envelope.Empty("discord") : Envelope.Of(d));
    public void SetPerm(Perm? p) => Set(() => _perm = p, p is null ? Envelope.Empty("perm") : Envelope.Of(p));
    public void SetAsk(Ask? a) => Set(() => _ask = a, a is null ? Envelope.Empty("ask") : Envelope.Of(a));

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
