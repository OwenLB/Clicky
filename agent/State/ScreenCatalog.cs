using Clicky.Agent.Contracts;

namespace Clicky.Agent.State;

/// <summary>Un écran du carrousel : son titre, les libellés des 4 touches et le réglage de « maintenir + tourner ».</summary>
public sealed record ScreenDef(
    Mode Mode, string Id, string Title, string[] Keys, int Primary, string Hold);

/// <summary>
/// La liste des écrans, dans l'ordre du carrousel (cahier des charges, section « Modules, touches et molette »).
/// <c>Primary</c> (touche orange) est une première estimation à ajuster en comparant avec les maquettes.
/// </summary>
public static class ScreenCatalog
{
    public static readonly IReadOnlyDictionary<Mode, string> ModeNames = new Dictionary<Mode, string>
    {
        [Mode.Home] = "HOME",
        [Mode.Deep] = "DEEP WORK",
        [Mode.Dev] = "DEV",
        [Mode.Discord] = "DISCORD",
        [Mode.Game] = L.T("JEU", "GAME"),
        [Mode.Music] = L.T("MUSIQUE", "MUSIC"),
        [Mode.Pc] = "PC",
    };

    private static readonly string[] HomeKeys = [L.T("✓ Fait", "✓ Done"), L.T("▼ Suivante", "▼ Next"), "► Deep work", L.T("☾ Veille", "☾ Sleep")];
    private static readonly string[] DeepKeys = ["▌▌ Pause", "+5 min", L.T("►► Passer", "►► Skip"), "■ Stop"];
    private static readonly string[] DevKeys = ["—", "—", L.T("Silence", "Mute"), "—"];
    private static readonly string[] PermKeys = [L.T("✓ Autoriser", "✓ Allow"), L.T("✕ Refuser", "✕ Deny"), L.T("Détail", "Details"), "↗ Terminal"];
    private static readonly string[] VoiceKeys = [L.T("Micro", "Mic"), L.T("Sourdine", "Deafen"), L.T("Rejoindre", "Rejoin"), L.T("Quitter", "Leave")];
    private static readonly string[] SoundKeys = [L.T("Son 1", "Sound 1"), L.T("Son 2", "Sound 2"), L.T("Son 3", "Sound 3"), L.T("Son 4", "Sound 4")];
    private static readonly string[] GameKeys = ["Clip", "—", "—", "—"];
    private static readonly string[] MusicKeys = [L.T("Préc.", "Prev"), L.T("Lecture", "Play"), L.T("Suiv.", "Next"), L.T("Aléatoire", "Shuffle")];
    private static readonly string[] PcKeys = [L.T("Courbes 10 min", "10 min graph"), L.T("Gestionnaire", "Task Manager"), L.T("Enregistrer", "Record"), "—"];
    private static readonly string[] CoolingKeys = ["—", L.T("Gestionnaire", "Task Manager"), L.T("Enregistrer", "Record"), "—"];

    public static readonly IReadOnlyList<ScreenDef> All =
    [
        new(Mode.Home, "main", L.T("Accueil", "Home"), HomeKeys, 1, L.T("Tâche ▲▼", "Task ▲▼")),
        new(Mode.Home, "agenda", "Agenda", HomeKeys, 1, L.T("Défiler ▲▼", "Scroll ▲▼")),
        new(Mode.Home, "tasks", L.T("Tâches", "Tasks"), HomeKeys, 1, L.T("Défiler ▲▼", "Scroll ▲▼")),
        new(Mode.Deep, "timer", L.T("Minuteur", "Timer"), DeepKeys, 1, L.T("Durée ± 1 min", "Length ± 1 min")),
        new(Mode.Dev, "session", "Session", DevKeys, 0, L.T("Fichier ▲▼", "File ▲▼")),
        new(Mode.Dev, "perm", L.T("Autorisation", "Permission"), PermKeys, 1, L.T("Commande ▲▼", "Command ▲▼")),
        new(Mode.Discord, "voice", L.T("Vocal", "Voice"), VoiceKeys, 0, L.T("Défiler ▲▼", "Scroll ▲▼")),
        new(Mode.Discord, "sounds", "Soundboard", SoundKeys, 0, "Page ▲▼"),
        new(Mode.Game, "match", L.T("Partie", "Match"), GameKeys, 1, "—"),
        new(Mode.Music, "now", L.T("Lecture", "Now playing"), MusicKeys, 2, "—"),
        new(Mode.Pc, "overview", L.T("Vue d'ensemble", "Overview"), PcKeys, 0, "—"),
        new(Mode.Pc, "cooling", L.T("Refroidissement", "Cooling"), CoolingKeys, 0, "—"),
    ];

    public static int CountIn(Mode mode) => All.Count(s => s.Mode == mode);

    public static int IndexIn(ScreenDef screen) =>
        All.Where(s => s.Mode == screen.Mode).ToList().IndexOf(screen);
}
