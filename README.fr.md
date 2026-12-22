<div align="center">

<img src="firmware/assets/sprites/preview/mode_home.gif" width="112" alt="Clicky sur HOME">
<img src="firmware/assets/sprites/preview/mode_deep.gif" width="112" alt="Clicky concentré">
<img src="firmware/assets/sprites/preview/mode_dev.gif" width="112" alt="Clicky en terminal">
<img src="firmware/assets/sprites/preview/mode_discord.gif" width="112" alt="Clicky sur Discord">
<img src="firmware/assets/sprites/preview/mode_game.gif" width="112" alt="Clicky joue">
<img src="firmware/assets/sprites/preview/mode_music.gif" width="112" alt="Clicky écoute de la musique">

# Clicky

**Un compagnon de bureau pour ton PC Windows, affiché sur ton téléphone.**

[Télécharger](https://github.com/OwenLB/Clicky/releases/latest/download/Clicky-Setup.exe) · [Essayer la démo](https://clicky-companion.netlify.app/) · [English](README.md)

</div>

Pose ton téléphone à côté du clavier : Clicky montre ce qui compte en ce moment et te donne quatre touches pour agir. Tout tourne sur ton PC et ton réseau local, sans compte Clicky ni serveur externe.

| Module | Ce qu'il fait |
| --- | --- |
| **HOME** | Heure, date et météo |
| **DEEP WORK** | Minuteur Pomodoro : 25 min de travail, 5 min de pause |
| **DEV** | Claude Code en direct : action en cours, contexte, quotas, et autorisations à accepter ou refuser |
| **DISCORD** | Salon vocal, micro, sourdine et soundboard |
| **JEU** | League of Legends : champ select, partie, bilan, et touche Clip |
| **MUSIQUE** | Titre, pochette et commandes, pour Spotify, YouTube et les autres lecteurs |
| **PC** | Charge, températures, alertes de surchauffe, enregistrement des performances |

En mode **AUTO**, l'écran change tout seul selon ton activité.

> **État du projet** : l'application est utilisée sur iPhone ; sur Android, c'est la même, mais elle n'a pas encore été essayée. L'agenda et les tâches de HOME ne sont pas encore reliés à une vraie source. L'objet physique, un écran CrowPanel 7", viendra ensuite.

## Installation

Il te faut un PC sous **Windows 10 ou 11** et un **téléphone**, connectés au **même réseau**.

1. Télécharge et ouvre **[Clicky-Setup.exe](https://github.com/OwenLB/Clicky/releases/latest/download/Clicky-Setup.exe)**. Windows demande ton accord une fois, pour le pare-feu.
2. La page de Clicky s'ouvre. Scanne son QR code avec le téléphone et suis les étapes : elles installent un certificat, nécessaire pour garder l'écran allumé.
3. Ouvre Clicky depuis l'écran d'accueil du téléphone et saisis le code à 6 chiffres affiché sur le PC.

Tourne le téléphone en paysage : c'est prêt. 🎉

> « Windows a protégé votre ordinateur » : le programme n'est pas signé, car une signature est payante. **Informations complémentaires → Exécuter quand même**. Chaque version est construite par [GitHub Actions](.github/workflows/tests.yml) à partir de ce code.

Clicky démarre ensuite avec Windows, en arrière-plan. Ouvre-le depuis le menu Démarrer pour relier un autre téléphone, changer la langue ou la ville, ou le quitter. La météo suit la position du PC, si la localisation de Windows est activée.

**Mettre à jour** : relance la dernière version de Clicky-Setup.exe. Tes réglages et tes téléphones sont gardés.
**Désinstaller** : Paramètres → Applications. Les hooks Claude Code et la règle du pare-feu sont retirés aussi.

## Utilisation

| Geste | Effet |
| --- | --- |
| Toucher un module à droite | L'ouvrir ; le retoucher passe à son écran suivant |
| Balayer à gauche ou à droite | Écran suivant ou précédent |
| Balayer en haut ou en bas | Régler ou faire défiler |
| Toucher une des 4 touches du bas | Lancer l'action affichée |
| Toucher **AUTO** | Figer l'écran, ou relancer le mode AUTO |

**Ordre du mode AUTO** : autorisation Claude, jeu, minuteur en marche, arrivée dans un salon vocal, Claude au travail, salon vocal, musique, puis HOME. Après un geste, il attend 30 secondes avant de reprendre la main.

## Modules en option

MUSIQUE et PC marchent tout de suite, ainsi que JEU si League of Legends est dans son dossier habituel.

### Claude Code

Coche **Connecter Claude Code** à la fin de l'installation, ou lance ce raccourci plus tard depuis le menu Démarrer. Il sauvegarde ton `~/.claude/settings.json`, puis y ajoute les hooks sans retirer les tiens. Ensuite, **ferme et rouvre** tes terminaux et ton éditeur, et démarre une nouvelle session Claude.

Installation à la main et détails : [`hooks/README.md`](hooks/README.md).

### Discord

Il faut créer une petite application Discord à ton nom. Discord réserve cette fonction aux applications approuvées et à leurs testeurs : elle peut être refusée.

1. Sur le [portail développeur Discord](https://discord.com/developers/applications), clique sur **New Application**.
2. Dans **OAuth2**, ajoute la redirection `http://localhost`, enregistre, puis relève le **Client ID** et le **Client Secret**.
3. Menu Démarrer → **Connecter Discord** : colle les deux valeurs.
4. Discord ouvert, quitte Clicky, relance-le et accepte la demande d'autorisation.

En cas de refus, ajoute ton compte dans **App Testers** sur le portail, puis relance Clicky.

### Soundboard, clips et autres réglages

- **Soundboard** : dépose tes sons dans `%LOCALAPPDATA%\Clicky\sons`. Pour que les autres les entendent, il faut un câble audio virtuel : [guide](agent/README.md#soundboard).
- **Touche Clip** : elle envoie `Ctrl+Shift+S` à ton logiciel de capture : [réglage](agent/README.md#jeu-league-of-legends).
- **Tous les réglages** : [`agent/README.md`](agent/README.md#configuration).

## Dépannage

| Problème | À vérifier |
| --- | --- |
| Le téléphone ne trouve pas la page | Même réseau, et classé **Privé** dans Paramètres → Réseau et Internet. Un Wi-Fi « invité » isole souvent les appareils. |
| « Ouvre d'abord Clicky sur ton PC » | La page du téléphone se ferme après 15 minutes : rouvre Clicky depuis le menu Démarrer. |
| « Connexion non privée » dans le navigateur | Sur iPhone : Réglages → Général → Informations → **Réglages des certificats**, active Clicky. |
| « Code refusé ou expiré » | Recharge la page du PC pour un nouveau code. Après 5 erreurs, attends 5 minutes. |
| Clicky ne se connecte plus après un changement de box | Rouvre Clicky sur le PC et recommence avec le QR code : l'adresse a changé. |
| Rien ne remonte de Claude Code | Terminaux rouverts, et **nouvelle** session Claude. |
| Température du processeur absente | Windows la réserve souvent aux administrateurs. Le reste fonctionne sans. |
| Clicky ne démarre pas | Regarde `%LOCALAPPDATA%\Clicky\erreur.txt`. |

## Sécurité

- **Autorisations Claude** : rien n'est accepté tout seul. Sans réponse de ta part, la demande retourne dans le terminal.
- **Réseau** : l'application passe en HTTPS (port 7893) avec un téléphone appairé. Le port 7894 ne sert qu'à installer le téléphone et se ferme après 15 minutes. Les hooks et la page du PC n'écoutent que sur le PC.
- **Certificat** : il est propre à ton PC et ne vaut que pour les noms en `.local` et les adresses privées. Compare son empreinte sur les deux écrans avant de l'installer.
- **Secrets** : la clé du certificat et les identifiants Discord sont dans le Gestionnaire d'identifiants Windows.
- **Téléphone perdu** : ouvre Clicky sur le PC et clique sur **Oublier tous les téléphones**.
- **Services contactés** : Open-Meteo pour la météo, avec ta ville ou une position arrondie à un kilomètre environ, et Discord si tu l'actives.

## Développement

Il te faut [Git](https://git-scm.com), le [SDK .NET 10](https://dotnet.microsoft.com/download) et [Node](https://nodejs.org).

```powershell
git clone https://github.com/OwenLB/Clicky.git
cd Clicky\web
npm ci
npm run build
cd ..\agent
dotnet run          # puis ouvre http://127.0.0.1:7891/pair
```

Une seule fois, dans un PowerShell administrateur : `powershell -ExecutionPolicy Bypass -File agent\scripts\firewall.ps1`. Pour lancer cette version avec Windows : `agent\scripts\autostart.ps1` (`-Remove` pour l'enlever). Un certificat mkcert déjà réglé dans `agent\appsettings.Local.json` continue de servir.

```powershell
dotnet test agent-tests                              # arrête l'agent d'abord : il verrouille ses fichiers
cd web; npm test
cd web; npm run dev                                  # interface à chaud, l'agent doit tourner
cd agent; dotnet run -- --Agent:Demo=true --Agent:FakeGame=true   # données inventées
```

**Publier une version** : pousse un tag `v0.2.0`. GitHub Actions construit l'installateur, l'essaie sur un vrai Windows, puis crée la version.

| Dossier | Contenu |
| --- | --- |
| `agent/` | Agent Windows en C# .NET 10 : données, navigation, liaison avec l'écran |
| `agent-tests/` | Tests de l'agent |
| `web/` | Application pour téléphone en Vue 3, Vite et TypeScript |
| `site/` | Page de présentation ; `npm run demo` dans `web/` y reconstruit la démo, qui est la vraie application avec un faux agent (`web/demo/`) |
| `installer/` | Installateur Windows (Inno Setup) et son essai automatique |
| `hooks/` | Branchement de Claude Code |
| `firmware/` | Sprites générés, et plus tard le firmware de l'objet physique |
| `tools/sprites/` | Générateur des sprites de Clicky |
| `docs/` | [Cahier des charges](docs/cahier-des-charges.md), [protocole](docs/PROTOCOL.md) et maquettes |

Pour comprendre les choix du projet, commence par [`HANDOVER.md`](HANDOVER.md).

## Licence

[MIT](LICENSE). Composants inclus : [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

League of Legends et Riot Games sont des marques de Riot Games, Inc. Clicky n'est ni affilié à Riot Games, Discord ou Anthropic, ni approuvé par eux.
