// Types du protocole agent ↔ écran. Voir docs/PROTOCOL.md.
// Miroir de web/src/protocol/messages.ts : les deux sont testés contre docs/protocol/examples.jsonl.
using System.Text.Json.Serialization;

namespace Clicky.Agent.Contracts;

public static class Protocol
{
    public const int Version = 1;
}

// ── Énumérations (sérialisées en camelCase : "orangePulse", "pc"…) ──────────

public enum Mode { Home, Deep, Dev, Discord, Game, Music, Pc }
public enum Anim { Mode, Idle, Think, Alert, Celebrate, Sleep }
public enum Bar { Off, White, OrangePulse, GreenFlash, Red }
public enum WeatherIcon { Clear, Partly, Cloud, Rain, Snow, Storm, Fog }
public enum FocusPhase { Work, Break, Off }
public enum SessionState { Idle, Thinking, Tool, Waiting, Done, Error }
public enum Risk { Low, Mid, High }
public enum Decision { Allow, Deny }
public enum ErrCode { Auth, Proto }
public enum ClientKind { Web, Firmware, Sim }

// ── Contenus ────────────────────────────────────────────────────────────────

public sealed record Time(long Ts, int Off);

/// <summary>Une puce du bandeau. <c>Go</c> : l'écran qu'elle ouvre quand on la touche.</summary>
public sealed record Chip(string Text, bool? Accent = null, bool? Pulse = null, Goto? Go = null);

public sealed record View(
    Mode Mode, string Screen, string Name, string Title,
    int I, int N, bool Auto, bool Locked, int Sel, IReadOnlyList<Chip> Chips);

public sealed record Keys(IReadOnlyList<string> Labels, int Primary, string? Hold = null);

public sealed record Mascot(Anim Anim, Bar Bar);

public sealed record Power(bool On);

public sealed record Weather(int Now, WeatherIcon Icon, int Min, int Max, string? Note = null);
public sealed record CalendarEvent(long Start, string Title);
public sealed record TaskItem(string Id, string Title, bool Done);
public sealed record Home(
    Weather? Weather, IReadOnlyList<CalendarEvent> Events, IReadOnlyList<TaskItem> Tasks, bool TasksOk);

public sealed record Focus(
    FocusPhase Phase, int Left, int Total, int Count, int Cycle, int Cycles, bool Paused,
    string? Task = null);

public sealed record CpuHw(int? Load = null, int? Temp = null);
public sealed record GpuHw(
    int? Load = null, int? Temp = null, int? Hot = null,
    int? Vram = null, int? VramMax = null, int? Clk = null);
public sealed record RamHw(int? Used = null, int? Max = null);
public sealed record Fan(string Id, string Name, int Rpm)
{
    public int? Pct { get; init; }
}
public sealed record Temp(string Name, int? C = null)
{
    /// <summary>Température d'alerte, en °C.</summary>
    public int? Limit { get; init; }
}
public sealed record Hw(CpuHw Cpu, GpuHw Gpu, RamHw Ram, IReadOnlyList<Fan>? Fans = null)
{
    public string? CpuName { get; init; }
    public string? GpuName { get; init; }
    /// <summary>Minutes depuis le démarrage de Windows.</summary>
    public int? Up { get; init; }
    /// <summary>Minutes couvertes par les courbes (1 ou 10), 60 points au plus, le plus récent en dernier.</summary>
    public int? Range { get; init; }
    public IReadOnlyList<int>? CpuHist { get; init; }
    public IReadOnlyList<int>? GpuHist { get; init; }
    public IReadOnlyList<Temp>? Temps { get; init; }
    /// <summary>Surchauffe en cours, à afficher par-dessus tous les écrans.</summary>
    public string? Alert { get; init; }
    /// <summary>Secondes enregistrées, null si on n'enregistre pas.</summary>
    public int? Rec { get; init; }
    public string? LastRecord { get; init; }
}

public sealed record Media(
    string Src, string Title, string Artist, string? Album, bool Playing, int Pos, int Dur,
    bool? Shuffle = null)
{
    public bool? CanPrev { get; init; }
    public bool? CanNext { get; init; }
    public bool? CanShuffle { get; init; }
    public bool? CanSeek { get; init; }
    public IReadOnlyList<string>? Sources { get; init; }
    public int? Source { get; init; }
}

public sealed record Cover(string Id, string Data);

public sealed record Game(string Name, long Since)
{
    public string? Champion { get; init; }
    public string? Position { get; init; }
    public int? Level { get; init; }
    public int? Kills { get; init; }
    public int? Deaths { get; init; }
    public int? Assists { get; init; }
    public int? Participation { get; init; }
    public int? TeamKills { get; init; }
    public int? EnemyKills { get; init; }
    public int? Cs { get; init; }
    public int? Gold { get; init; }
    public int? Vision { get; init; }
    /// <summary>Temps de jeu, en secondes.</summary>
    public int? Time { get; init; }
    public string? Event { get; init; }
    public int? EventAt { get; init; }
    /// <summary>« win », « lose » ou null.</summary>
    public string? Result { get; init; }
    /// <summary>La partie est finie : ces chiffres sont le bilan.</summary>
    public bool? Over { get; init; }
    /// <summary>La champ select (et le chargement qui la suit) ; null une fois en jeu.</summary>
    public Draft? Draft { get; init; }
}

public sealed record Champ(int Id, string Name, string? Position = null, bool? Me = null, bool? Locked = null);

/// <summary>Phase : « plan », « ban », « pick », « final » ou « load ». Left en secondes.</summary>
public sealed record Draft(
    string Phase, int Left, IReadOnlyList<Champ> Allies, IReadOnlyList<Champ> Enemies,
    IReadOnlyList<Champ> Bans, IReadOnlyList<Champ> EnemyBans)
{
    public string? Position { get; init; }
    public bool? YourTurn { get; init; }
    // Ce que ce mode de jeu propose : l'écran ne montre que ça.
    public int? BanSlots { get; init; }
    public int? EnemyBanSlots { get; init; }
    /// <summary>ARAM : les champions du banc (null hors banc).</summary>
    public IReadOnlyList<Champ>? Bench { get; init; }
    public int? Rerolls { get; init; }
}

public sealed record DiscordMember(string Name, bool Speaking, bool Mute, bool Deaf, string? Avatar = null);
public sealed record Discord(bool Mute, bool Deaf, string? Channel, IReadOnlyList<DiscordMember> Members,
    string? Server = null, string? Icon = null);

public sealed record Sounds(int Page, int Pages, IReadOnlyList<string> Names, string? Playing = null, string? Note = null);

public sealed record DevSession(string Id, string Project, SessionState State, string? Tool = null);
public sealed record Quota(int Left, long Reset);
public sealed record DevEntry(long Ts, string Text);
public sealed record DevFile(string Name, int Add, int Del);
public sealed record DevStep(string Text, string Status);
public sealed record DevCurrent(
    string Project, SessionState State, long Since, int Actions,
    IReadOnlyList<DevEntry> History, IReadOnlyList<DevFile> Files, IReadOnlyList<DevStep> Plan,
    string? Action = null);
/// <summary>Une réponse terminée que tu n'as pas encore vue. Text : son début ; Error : Claude s'est arrêté sur une erreur.</summary>
public sealed record DevDone(string Project, long At, string? Text = null, bool? Error = null);
public sealed record Dev(
    IReadOnlyList<DevSession> Sessions, int? Ctx = null, Quota? R5 = null, Quota? R7 = null,
    string? Model = null, int? Add = null, int? Del = null, DevCurrent? Current = null, bool? Silent = null,
    long? CtxTok = null, long? CtxMax = null,
    long? CtxRead = null, long? CacheUntil = null,
    IReadOnlyList<DevDone>? Done = null);

public sealed record Accepted(string Text, int Count);

public sealed record Perm(
    string Id, string Project, string Tool, string Summary, long Expires,
    Risk Risk, IReadOnlyList<string> Impact, string? Cmd, int Q,
    IReadOnlyList<Accepted>? Accepted = null, bool? Open = null);

public sealed record AskOption(string Label, string? Desc = null);

/// <summary>
/// Une question de Claude (outil AskUserQuestion). I et N : question affichée sur le nombre de questions posées ensemble.
/// Terminal : elle ne peut recevoir sa réponse que dans le terminal (choix multiples).
/// </summary>
public sealed record Ask(
    string Id, string Project, string Question, IReadOnlyList<AskOption> Options, int I, int N, long Expires, int Q,
    string? Header = null, bool? Terminal = null);

public sealed record Err(ErrCode Code, string? Msg = null);

/// <summary>L'état complet, envoyé après <c>hello</c>. Les sections « rien à afficher » sont écrites <c>null</c>.</summary>
public sealed record Snapshot(
    int Proto, Time Time, View View, Keys Keys, Mascot Mascot, Power Power, Home Home, Focus Focus, Hw Hw,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Media? Media,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Game? Game,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Discord? Discord,
    Sounds Sounds, Dev Dev,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Perm? Perm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] Ask? Ask);

// ── Écran → agent ───────────────────────────────────────────────────────────

public sealed record Hello(string Fw, int Proto, ClientKind Kind, string? Token = null);
public sealed record Key(int N, bool? Long = null);
public sealed record Enc(int Delta, bool Hold);
public sealed record Click();
public sealed record PermAnswer(string Id, Decision Decision);
/// <summary>L'option choisie, de 1 à 4.</summary>
public sealed record AskAnswer(string Id, int N);
public sealed record Wake();
public sealed record Goto(Mode Mode, string Screen);
public sealed record MediaSeek(int Pos);
public sealed record MediaPick(int I);

// ── Les deux sens ───────────────────────────────────────────────────────────

public sealed record Ping(long Ts);
public sealed record Pong(long Ts);
