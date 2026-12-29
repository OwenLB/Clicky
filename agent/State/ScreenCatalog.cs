using Clicky.Agent.Contracts;

namespace Clicky.Agent.State;

/// <summary>
/// Un écran du carrousel : son titre, les libellés des 4 touches et le réglage de « maintenir + tourner ».
/// <c>Card</c> : il n'existe que le temps d'une demande ; le reste du temps, le carrousel passe par-dessus.
/// </summary>
public sealed record ScreenDef(
    Mode Mode, string Id, string Title, string[] Keys, int Primary, string Hold, bool Card = false);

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
    private static readonly string[] DevKeys = ["—", "—", "Silence", "—"];
    private static readonly string[] PermKeys = ["✓ Autoriser", "✕ Refuser", "Détail", "↗ Terminal"];
    private static readonly string[] AskKeys = ["—", "—", "—", "↗ Terminal"];
    private static readonly string[] VoiceKeys = ["Micro", "Sourdine", "Rejoindre", "Quitter"];
    private static readonly string[] SoundKeys = ["Son 1", "Son 2", "Son 3", "Son 4"];
    private static readonly string[] GameKeys = ["Clip", "—", "—", "—"];
    private static readonly string[] MusicKeys = ["Préc.", "Lecture", "Suiv.", "Aléatoire"];
    private static readonly string[] PcKeys = ["Courbes 10 min", "Gestionnaire", "Enregistrer", "—"];
    private static readonly string[] CoolingKeys = ["—", "Gestionnaire", "Enregistrer", "—"];

    public static readonly IReadOnlyList<ScreenDef> All =
    [
        new(Mode.Home, "main", "Accueil", HomeKeys, 1, "Tâche ▲▼"),
        new(Mode.Home, "agenda", "Agenda", HomeKeys, 1, "Défiler ▲▼"),
        new(Mode.Home, "tasks", "Tâches", HomeKeys, 1, "Défiler ▲▼"),
        new(Mode.Deep, "timer", "Minuteur", DeepKeys, 1, "Durée ± 1 min"),
        new(Mode.Dev, "session", "Session", DevKeys, 0, "Fichier ▲▼"),
        new(Mode.Dev, "perm", "Autorisation", PermKeys, 1, "Commande ▲▼", Card: true),
        new(Mode.Dev, "ask", "Question", AskKeys, 0, "—", Card: true),
        new(Mode.Discord, "voice", "Vocal", VoiceKeys, 0, "Défiler ▲▼"),
        new(Mode.Discord, "sounds", "Soundboard", SoundKeys, 0, "Page ▲▼"),
        new(Mode.Game, "match", "Partie", GameKeys, 1, "—"),
        new(Mode.Music, "now", "Lecture", MusicKeys, 2, "—"),
        new(Mode.Pc, "overview", "Vue d'ensemble", PcKeys, 0, "—"),
        new(Mode.Pc, "cooling", "Refroidissement", CoolingKeys, 0, "—"),
    ];

}
