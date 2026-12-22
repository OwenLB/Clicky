namespace Clicky.Agent;

/// <summary>Configuration de l'agent (section « Agent » de appsettings.json).</summary>
public sealed class AgentOptions
{
    public const string Section = "Agent";

    /// <summary>Hooks Claude Code, 127.0.0.1 uniquement.</summary>
    public int HooksPort { get; set; } = 7891;

    /// <summary>Simulateur LVGL, 127.0.0.1 uniquement.</summary>
    public int TcpPort { get; set; } = 7892;

    /// <summary>Application web et WebSocket, réseau local en HTTPS.</summary>
    public int HttpsPort { get; set; } = 7893;

    /// <summary>Page qui guide le téléphone vers le certificat (HTTP), ouverte un quart d'heure à la fois.</summary>
    public int SetupPort { get; set; } = 7894;

    /// <summary>Certificat à toi (PEM, mkcert par exemple). Vide : Clicky fabrique le sien, sous Windows.</summary>
    public string? CertFile { get; set; }
    public string? KeyFile { get; set; }

    /// <summary>Dossier de l'application web construite. Par défaut : web/ à côté du programme installé, sinon web/dist à côté de agent/.</summary>
    public string? WebRoot { get; set; }

    /// <summary>Adresse ou nom du PC tel que le téléphone le joint (dans le QR code). Détecté si vide.</summary>
    public string? PublicHost { get; set; }

    /// <summary>Où garder les jetons de session des téléphones appairés. Par défaut : %LOCALAPPDATA%\Clicky.</summary>
    public string? DataDir { get; set; }

    /// <summary>Dossier des sons du soundboard (par défaut %LOCALAPPDATA%\Clicky\sons).</summary>
    public string? SoundsDir { get; set; }

    /// <summary>Sortie audio dont les autres entendent le son : le câble virtuel (voir README).</summary>
    public string SoundDevice { get; set; } = "CABLE Input";

    /// <summary>Raccourci « enregistrer le clip » de ton logiciel de capture (AMD Adrenalin, Game Bar, ShadowPlay).</summary>
    public string ClipKeys { get; set; } = "Ctrl+Shift+S";

    /// <summary>Partie de League of Legends inventée, pour voir les écrans JEU sans lancer le jeu.</summary>
    public bool FakeGame { get; set; }

    /// <summary>Dossier de League of Legends, si le client n'est pas trouvé tout seul (champ select).</summary>
    public string LeagueDir { get; set; } = @"C:\Riot Games\League of Legends";

    /// <summary>Données fictives (agenda, tâches, météo) pour développer l'interface sans compte ni réseau.</summary>
    public bool Demo { get; set; }

    /// <summary>Source des capteurs : "auto" (LibreHardwareMonitor sous Windows), "fake" (valeurs simulées).</summary>
    public string Hardware { get; set; } = "auto";
}
