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
        [Mode.Game] = "JEU",
        [Mode.Music] = "MUSIQUE",
        [Mode.Pc] = "PC",
    };

    private static readonly string[] HomeKeys = ["✓ Fait", "▼ Suivante", "► Deep work", "☾ Veille"];
    private static readonly string[] DeepKeys = ["▌▌ Pause", "+5 min", "►► Passer", "■ Stop"];
    private static readonly string[] DevKeys = ["↗ Terminal", "Diff VS Code", "Silence", "Historique"];
    private static readonly string[] DevHistKeys = ["↗ Terminal", "Diff VS Code", "Silence", "Session"];
    private static readonly string[] PermKeys = ["✓ Autoriser", "✕ Refuser", "Détail", "↗ Terminal"];
    private static readonly string[] VoiceKeys = ["Micro", "Sourdine", "Rejoindre", "Quitter"];
    private static readonly string[] SoundKeys = ["Son 1", "Son 2", "Son 3", "Son 4"];
    private static readonly string[] GameKeys = ["Mute vocal", "Clip 30 s", "Musique", "Ne pas déranger"];
    private static readonly string[] MusicKeys = ["Précédent", "Lecture/Pause", "Suivant", "Aléatoire"];
    private static readonly string[] PcKeys = ["1 min / 10 min", "Gestionnaire", "Capture", "Verrouiller"];

    public static readonly IReadOnlyList<ScreenDef> All =
    [
        new(Mode.Home, "main", "Accueil", HomeKeys, 1, "Tâche ▲▼"),
        new(Mode.Home, "agenda", "Agenda", HomeKeys, 1, "Défiler ▲▼"),
        new(Mode.Home, "tasks", "Tâches", HomeKeys, 1, "Défiler ▲▼"),
        new(Mode.Deep, "timer", "Minuteur", DeepKeys, 1, "Durée ± 1 min"),
        new(Mode.Deep, "recap", "Bilan", DeepKeys, 1, "Défiler ▲▼"),
        new(Mode.Dev, "session", "Session", DevKeys, 0, "Fichier ▲▼"),
        new(Mode.Dev, "perm", "Autorisation", PermKeys, 1, "Commande ◄►"),
        new(Mode.Dev, "history", "Historique", DevHistKeys, 0, "Défiler ▲▼"),
        new(Mode.Discord, "voice", "Vocal", VoiceKeys, 0, "Salon ▲▼"),
        new(Mode.Discord, "sounds", "Soundboard", SoundKeys, 0, "Page ▲▼"),
        new(Mode.Game, "match", "Partie", GameKeys, 0, "Volume du jeu ▲▼"),
        new(Mode.Game, "end", "Fin de partie", GameKeys, 0, "Défiler ▲▼"),
        new(Mode.Music, "now", "Lecture", MusicKeys, 2, "Volume ▲▼"),
        new(Mode.Music, "next", "À suivre", MusicKeys, 2, "Défiler ▲▼"),
        new(Mode.Pc, "overview", "Vue d'ensemble", PcKeys, 0, "Composant ▲▼"),
        new(Mode.Pc, "cooling", "Refroidissement", PcKeys, 0, "Capteur ▲▼"),
    ];

    public static int CountIn(Mode mode) => All.Count(s => s.Mode == mode);

    public static int IndexIn(ScreenDef screen) =>
        All.Where(s => s.Mode == screen.Mode).ToList().IndexOf(screen);
}
