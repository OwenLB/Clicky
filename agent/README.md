# Agent Clicky (C# .NET 10)

L'agent est le seul point central : il collecte les données du PC, tient l'état et la navigation, et pilote les écrans (application web sur téléphone, simulateur, puis CrowPanel).

| Port | Écoute | Rôle |
| --- | --- | --- |
| 7891 | `127.0.0.1` | hooks Claude Code (`/hooks/*`), en-tête `X-Buddy-Token` obligatoire ; page du PC (`/pair`) |
| 7892 | `127.0.0.1` | TCP du simulateur LVGL, `hello.token` = `BUDDY_TOKEN` |
| 7893 | réseau local, HTTPS | application web, WebSocket `/ws`, appairage `/api/pair` |
| 7894 | réseau local, HTTP | guide d'installation du téléphone et certificat ; fermé, sauf 15 min après l'ouverture de la page du PC |

Protocole : [`docs/PROTOCOL.md`](../docs/PROTOCOL.md).

Installation, certificat, pare-feu et appairage : voir le [README principal](../README.fr.md#installation).

## Lister les sondes matérielles

```powershell
cd agent
dotnet run -- probes --out sondes-normal.txt          # terminal normal
# puis dans un terminal « Exécuter en tant qu'administrateur » :
dotnet run -- probes --out sondes-admin.txt
```

Le fichier donne, pour chaque composant, chaque sonde et sa valeur, avec en fin de rapport les trois points à regarder en priorité : température du CPU, vitesse des ventilateurs (carte mère Gigabyte B650 Eagle AX, pompe de l'AIO) et charge du GPU. Compare les deux fichiers : tout ce qui apparaît seulement avec les droits administrateur est à signaler, on décidera alors comment lancer l'agent (tâche planifiée avec privilèges, ou sonde en moins).

## Tester sans Windows

Sous Linux ou macOS, l'agent utilise des capteurs simulés et le port HTTPS reste fermé sans certificat. Les tests tournent partout :

```bash
cd agent-tests && dotnet test
```

Pour vérifier que la partie Windows (LibreHardwareMonitor) compile depuis un autre système : `dotnet build -p:WindowsHardware=true`.

## Configuration

`appsettings.json` (valeurs par défaut) ; ce qui est propre à ta machine va dans `appsettings.Local.json`, ignoré par git, ou dans `%LOCALAPPDATA%\Clicky\appsettings.json` pour la version installée. La ville et la langue se règlent sur la page du PC (`reglages.json`). Chaque clé de la section `Agent` peut aussi être donnée par variable d'environnement : `Agent__HttpsPort=7893`.

| Clé | Rôle |
| --- | --- |
| `HooksPort`, `TcpPort`, `HttpsPort` | ports (7891, 7892, 7893) |
| `CertFile`, `KeyFile` | ton propre certificat au format PEM (mkcert par exemple) ; sans eux, Clicky fabrique le sien sous Windows |
| `PublicHost` | adresse du PC dans le QR code (détectée si vide) |
| `WebRoot` | dossier de l'application web construite (`web/dist`), servi sur 7893 |
| `DataDir` | où garder `sessions.json` (empreintes des jetons de session) ; défaut `%LOCALAPPDATA%\Clicky` |
| `Demo` | agenda, tâches et météo inventés |
| `FakeGame` | partie de League of Legends inventée |
| `LeagueDir` | dossier de League of Legends, si le client n'est pas trouvé |
| `ClipKeys` | raccourci envoyé par la touche Clip ; défaut `Ctrl+Shift+S` |
| `SoundsDir`, `SoundDevice` | dossier des sons ; sortie audio, défaut `CABLE Input` |
| `Hardware` | `auto` (réel sous Windows) ou `fake` (valeurs simulées) |

## Discord (écran Vocal)

L'agent parle à l'application Discord ouverte sur ce PC. Discord réserve cette API aux applications approuvées
et à leurs testeurs : avec une application personnelle, rien ne garantit qu'elle soit acceptée.

Une seule fois :

1. Sur https://discord.com/developers/applications, **New Application** (nom : Clicky).
2. **OAuth2** : ajouter le redirect `http://localhost`, enregistrer, puis relever le **Client ID** et le **Client Secret**.
3. Si l'autorisation est refusée plus tard : **App Testers**, ajouter ton propre compte.
4. Dans `agent` : `dotnet run -- discord-login`, puis coller les deux valeurs.
5. Discord ouvert, relancer l'agent et accepter la fenêtre d'autorisation.

Les identifiants et jetons sont rangés dans le Gestionnaire d'identifiants Windows (entrées `Clicky:Discord:*`).
Tant que Clicky règle le micro, Discord peut réserver ces réglages à l'agent ; ils reviennent quand il s'arrête.

## Soundboard

Mets tes fichiers (mp3, wav, m4a, flac…) dans `%LOCALAPPDATA%\Clicky\sons`. Ils sont rangés par nom, 4 par page ;
le nom du fichier est le nom affiché. Un son ajouté apparaît en quelques secondes.

Pour que les autres les entendent, une seule fois :

1. Installer **VB-CABLE** (https://vb-audio.com/Cable/, en administrateur), puis redémarrer le PC.
2. Vérifier que ton casque est toujours la sortie par défaut de Windows.
3. Envoyer ton micro dans le câble : **Paramètres de son → Plus de paramètres audio → Enregistrement → ton micro →
   Propriétés → Écouter**, cocher « Écouter ce périphérique » et choisir **CABLE Input**.
4. Dans Discord : **Voix et vidéo → Périphérique d'entrée → CABLE Output**, et désactiver la suppression de bruit
   (elle effacerait les sons).

Autre sortie que « CABLE Input » : réglage `Agent:SoundDevice`. Autre dossier : `Agent:SoundsDir`.

## Températures et enregistrement

- Une bannière rouge s'affiche sur tous les écrans quand un composant reste 5 s au-dessus de son seuil
  (CPU 92 °C, GPU 95 °C, point chaud 105 °C, mémoire GPU 100 °C, SSD 75 °C). Une sonde illisible ne peut pas alerter.
- PC, touche 3 : enregistrement des performances dans `%LOCALAPPDATA%\Clicky\perfs` (un CSV, une ligne par seconde,
  puis un résumé .txt à l'arrêt).

## JEU (League of Legends)

Les écrans lisent l'API officielle « Live Client Data » du jeu (`127.0.0.1:2999`), disponible seulement en partie,
Outil d'entraînement compris. Aucune clé ni compte.

Touche 1 « Clip » : l'agent appuie sur le raccourci d'enregistrement de ton logiciel de capture, `Ctrl+Shift+S`
par défaut (réglage `Agent:ClipKeys`). Dans AMD Adrenalin, active la relecture instantanée et vérifie le raccourci.

La champ select vient de l'API locale du client League (LCU), lue seulement, sans aucun pseudo. Riot ne la prend pas
en charge officiellement et demande d'enregistrer les produits qui l'utilisent (developer.riotgames.com).
Client introuvable : régler `Agent:LeagueDir`.

Sans jouer : `Agent:FakeGame=true` fait défiler champ select, partie et bilan inventés.
