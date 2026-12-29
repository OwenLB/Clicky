<div align="center">

<img src="firmware/assets/sprites/preview/mode_home.gif" width="112" alt="Clicky sur HOME">
<img src="firmware/assets/sprites/preview/mode_deep.gif" width="112" alt="Clicky concentré">
<img src="firmware/assets/sprites/preview/mode_dev.gif" width="112" alt="Clicky en terminal">
<img src="firmware/assets/sprites/preview/mode_discord.gif" width="112" alt="Clicky sur Discord">
<img src="firmware/assets/sprites/preview/mode_game.gif" width="112" alt="Clicky joue">
<img src="firmware/assets/sprites/preview/mode_music.gif" width="112" alt="Clicky écoute de la musique">

# Clicky

**Un compagnon de bureau pour ton PC Windows, affiché sur ton téléphone.**

[Voir la page de présentation et essayer la démo](https://clicky-companion.netlify.app/)

</div>

Pose ton téléphone à côté du clavier : Clicky montre ce qui compte en ce moment et te donne quatre touches pour agir. Tout tourne sur ton PC et ton réseau local, sans compte Clicky ni serveur externe.

| Module | Ce qu'il fait |
| --- | --- |
| **HOME** | Heure, date et météo |
| **DEEP WORK** | Minuteur Pomodoro : 25 min de travail, 5 min de pause |
| **DEV** | Claude Code en direct : action en cours, contexte, quotas, autorisations à accepter ou refuser, questions auxquelles répondre, et une marque quand il a fini |
| **DISCORD** | Salon vocal, micro, sourdine et soundboard |
| **JEU** | League of Legends : champ select, partie, bilan, et touche Clip |
| **MUSIQUE** | Titre, pochette et commandes, pour Spotify, YouTube et les autres lecteurs |
| **PC** | Charge, températures, alertes de surchauffe, enregistrement des performances |

En mode **AUTO**, l'écran change tout seul selon ton activité.

> **État du projet** : l'application pour téléphone fonctionne. Elle est utilisée sur iPhone ; sur Android, c'est la même, mais elle n'a pas encore été essayée. L'agenda et les tâches de HOME ne sont pas encore reliés à une vraie source, et la météo est réglée sur Bruz (Ille-et-Vilaine). L'objet physique, un écran CrowPanel 7", viendra ensuite.

## Sommaire

- [Installation](#installation)
- [Utilisation](#utilisation)
- [Modules en option](#modules-en-option)
- [Mettre à jour](#mettre-à-jour)
- [Dépannage](#dépannage)
- [Sécurité](#sécurité)
- [Développement](#développement)

## Installation

Il te faut un PC sous **Windows 10 ou 11** et un **téléphone** (iPhone ou Android), connectés au **même réseau**. Les commandes se tapent dans **PowerShell**.

### 1. Installer les outils

```powershell
winget install -e --id Git.Git
winget install -e --id Microsoft.DotNet.SDK.10
winget install -e --id OpenJS.NodeJS.LTS
winget install -e --id FiloSottile.mkcert
```

**Ferme puis rouvre PowerShell**, sinon les commandes ne seront pas trouvées.

### 2. Récupérer et construire Clicky

```powershell
git clone https://github.com/OwenLB/Clicky.git
cd Clicky\web
npm ci
npm run build
cd ..
```

La suite se fait depuis le dossier `Clicky`.

### 3. Créer le certificat HTTPS

Le téléphone exige une connexion HTTPS de confiance pour garder l'écran allumé. Ce bloc trouve l'adresse du PC, crée le certificat et écrit la configuration :

```powershell
$ip  = (Get-NetIPConfiguration | Where-Object IPv4DefaultGateway | Select-Object -First 1).IPv4Address.IPAddress
$dir = "$env:LOCALAPPDATA\Clicky"
New-Item -ItemType Directory -Force $dir | Out-Null

mkcert -install
mkcert -cert-file "$dir\cert.pem" -key-file "$dir\key.pem" $ip localhost 127.0.0.1

@{ Agent = @{ CertFile = "$dir\cert.pem"; KeyFile = "$dir\key.pem"; PublicHost = $ip } } |
    ConvertTo-Json | Set-Content agent\appsettings.Local.json -Encoding utf8

"Adresse de Clicky : https://${ip}:7893"
```

Accepte la fenêtre de Windows qui propose d'installer l'autorité, et **note l'adresse affichée**.

- Ce bloc **remplace** `agent\appsettings.Local.json` : si tu y as déjà mis des réglages, ajoute les trois clés à la main.
- L'adresse du PC ne doit plus changer : réserve-la dans ta box (« bail DHCP statique »).

### 4. Ouvrir le pare-feu

Ouvre PowerShell **en tant qu'administrateur**, va dans le dossier `Clicky`, puis :

```powershell
powershell -ExecutionPolicy Bypass -File agent\scripts\firewall.ps1
```

Seul le port 7893 s'ouvre, pour les appareils de ton réseau. Ton réseau doit être classé **Privé** dans **Paramètres → Réseau et Internet**.

### 5. Faire confiance au certificat sur le téléphone

Sur le PC, `mkcert -CAROOT` affiche un dossier. Envoie-toi le fichier **`rootCA.pem`**, par e-mail par exemple.

**Sur iPhone**

1. Ouvre ce fichier, puis **Réglages → Profil téléchargé → Installer**.
2. Dans **Réglages → Général → Informations → Réglages des certificats**, active **mkcert**.

**Sur Android**

1. Enregistre ce fichier sur le téléphone. S'il n'est pas reconnu, renomme-le en `rootCA.crt`.
2. Dans les **Paramètres**, cherche « certificat CA », choisis **Installer un certificat → Certificat CA**, puis ce fichier. Le chemin exact change selon la marque.

> ⚠️ N'envoie **jamais** `rootCA-key.pem`, qui est dans le même dossier : cette clé permettrait de se faire passer pour n'importe quel site auprès de tes appareils.

### 6. Lancer l'agent

```powershell
cd agent
dotnet run
```

Attends le message **« Agent Clicky prêt »** et laisse la fenêtre ouverte. Une erreur sur `BUDDY_TOKEN` est normale à ce stade : elle ne concerne que Claude Code.

### 7. Installer Clicky sur le téléphone

1. Dans **Safari** (iPhone) ou **Chrome** (Android), ouvre l'adresse notée à l'étape 3, par exemple `https://192.168.1.42:7893`.
2. Ajoute la page à l'écran d'accueil : **Partager → Sur l'écran d'accueil** sur iPhone, **⋮ → Ajouter à l'écran d'accueil** sur Android. Puis ouvre Clicky depuis sa nouvelle icône.
3. Sur le PC, ouvre <https://127.0.0.1:7893/pair> et saisis dans Clicky le **code à 6 chiffres** (valable 2 minutes).

Tourne le téléphone en paysage : c'est prêt. 🎉

> Sur iPhone, le QR code de cette page appaire **Safari**, pas l'icône de l'écran d'accueil : iOS sépare leurs données. Utilise le code.

### Lancer Clicky avec Windows (facultatif)

Depuis le dossier `Clicky` :

```powershell
powershell -ExecutionPolicy Bypass -File agent\scripts\autostart.ps1
```

L'agent se lance alors à chaque ouverture de session, sans fenêtre. S'il tourne déjà dans un terminal, il y reste jusqu'à ce que tu l'arrêtes.

- **L'arrêter** : Gestionnaire des tâches → **Clicky.Agent** → **Fin de tâche**.
- **Le retirer du démarrage** : la même commande, avec `-Remove` à la fin.

## Utilisation

| Geste | Effet |
| --- | --- |
| Toucher un module à droite | L'ouvrir ; le retoucher passe à son écran suivant |
| Balayer à gauche ou à droite | Écran suivant ou précédent |
| Balayer en haut ou en bas | Régler ou faire défiler |
| Toucher une des 4 touches du bas | Lancer l'action affichée |
| Toucher « Claude a fini », en haut | Lire le début de sa réponse |
| Toucher **AUTO** | Figer l'écran, ou relancer le mode AUTO |

**Ordre du mode AUTO** : autorisation ou question de Claude, jeu, minuteur en marche, arrivée dans un salon vocal, Claude au travail, salon vocal, musique, puis HOME. Après un geste, il attend 30 secondes avant de reprendre la main.

**Veille** : l'écran s'éteint après 5 minutes sans activité, ou dès que tu verrouilles le PC. Il se rallume quand tu reviens, et si Claude attend ta réponse.

## Modules en option

MUSIQUE et PC marchent tout de suite, ainsi que JEU si League of Legends est dans son dossier habituel.

### Claude Code

Depuis le dossier `Clicky` :

```powershell
powershell -ExecutionPolicy Bypass -File hooks\install.ps1
```

Le script crée le jeton `BUDDY_TOKEN`, sauvegarde ton `~/.claude/settings.json`, puis y ajoute les hooks sans retirer les tiens. Ensuite, **ferme et rouvre** tes terminaux et ton éditeur, relance l'agent et démarre une nouvelle session Claude.

Tu réponds depuis le téléphone aux autorisations et aux questions à choix. Une question où plusieurs réponses sont possibles se règle dans le terminal.

Installation à la main et détails : [`hooks/README.md`](hooks/README.md).

### Discord

Il faut créer une petite application Discord à ton nom. Discord réserve cette fonction aux applications approuvées et à leurs testeurs : elle peut être refusée.

1. Sur le [portail développeur Discord](https://discord.com/developers/applications), clique sur **New Application**.
2. Dans **OAuth2**, ajoute la redirection `http://localhost`, enregistre, puis relève le **Client ID** et le **Client Secret**.
3. Arrête l'agent (`Ctrl+C`), puis dans le dossier `agent` :

   ```powershell
   dotnet run -- discord-login
   ```

4. Ouvre Discord, relance l'agent avec `dotnet run` et accepte la demande d'autorisation.

En cas de refus, ajoute ton compte dans **App Testers** sur le portail, puis relance l'agent.

### Soundboard, clips et autres réglages

- **Soundboard** : dépose tes sons dans `%LOCALAPPDATA%\Clicky\sons`. Pour que les autres les entendent, il faut un câble audio virtuel : [guide](agent/README.md#soundboard).
- **Touche Clip** : elle envoie `Ctrl+Shift+S` à ton logiciel de capture : [réglage](agent/README.md#jeu-league-of-legends).
- **Tous les réglages** : [`agent/README.md`](agent/README.md#configuration).

## Mettre à jour

Arrête l'agent (`Ctrl+C`), puis depuis le dossier `Clicky` :

```powershell
git pull
cd web
npm ci
npm run build
cd ..\agent
dotnet run
```

Si Clicky se lance avec Windows, n'arrête rien et remplace les deux dernières lignes par :

```powershell
cd ..
powershell -ExecutionPolicy Bypass -File agent\scripts\autostart.ps1
```

Ferme ensuite Clicky sur le téléphone et rouvre-le. L'agent et l'application se mettent toujours à jour **ensemble**.

## Dépannage

| Problème | À vérifier |
| --- | --- |
| Le téléphone ne trouve pas la page | Agent lancé, même réseau, réseau **Privé**, étape 4 faite. Un Wi-Fi « invité » isole souvent les appareils. |
| « Connexion non privée » dans le navigateur | Étape 5 ; sur iPhone, surtout le point 2. Si l'adresse du PC a changé, refais l'étape 3, puis relance l'agent et réinstalle l'icône. |
| « Pas de certificat » au démarrage de l'agent | `agent\appsettings.Local.json` existe et ses chemins sont bons. |
| « L'application web n'est pas encore construite » | Refais `npm run build` dans `web`, puis relance l'agent. |
| « Code refusé ou expiré » | Recharge la page `/pair` pour un nouveau code. Après 5 erreurs, attends 5 minutes. |
| Clicky reste sur la connexion après une mise à jour | Relance l'agent, puis ferme et rouvre Clicky. |
| Rien ne remonte de Claude Code | Terminaux rouverts après `install.ps1`, agent relancé, **nouvelle** session Claude. |
| Température du processeur absente | Windows la réserve souvent aux administrateurs. Le reste fonctionne sans. |

## Sécurité

- **Autorisations Claude** : rien n'est accepté tout seul. Sans réponse de ta part, la demande retourne dans le terminal.
- **Questions de Claude** : seule l'option que tu touches est envoyée. Le terminal reste ouvert en même temps.
- **Réseau** : seul le port 7893 est joignable depuis ton réseau, en HTTPS et avec un téléphone appairé. Les hooks Claude Code n'écoutent que sur le PC.
- **Secrets** : les identifiants Discord sont dans le Gestionnaire d'identifiants Windows, jamais dans le dépôt.
- **Téléphone perdu** : ouvre <https://127.0.0.1:7893/pair> sur le PC et clique sur **Oublier tous les téléphones**.
- **Services contactés** : Open-Meteo pour la météo, et Discord si tu l'actives.

## Développement

```powershell
# Tests
dotnet test agent-tests
cd web; npm test

# Interface avec rechargement à chaud (l'agent doit tourner)
cd web; npm run dev

# Données inventées : agenda, tâches et partie de League of Legends
cd agent; dotnet run -- --Agent:Demo=true --Agent:FakeGame=true
```

Chaque ligne part du dossier `Clicky`. Pour les tests de l'agent, arrête-le d'abord : il verrouille ses fichiers.

| Dossier | Contenu |
| --- | --- |
| `agent/` | Agent Windows en C# .NET 10 : données, navigation, liaison avec l'écran |
| `agent-tests/` | Tests de l'agent |
| `web/` | Application pour téléphone en Vue 3, Vite et TypeScript |
| `site/` | Page de présentation ; `npm run demo` dans `web/` y reconstruit la démo, qui est la vraie application avec un faux agent (`web/demo/`) |
| `hooks/` | Branchement de Claude Code |
| `firmware/` | Sprites générés, et plus tard le firmware de l'objet physique |
| `tools/sprites/` | Générateur des sprites de Clicky |
| `tools/rendu/` | Captures et scène 3D de la page de présentation |
| `docs/` | [Cahier des charges](docs/cahier-des-charges.md), [protocole](docs/PROTOCOL.md) et maquettes |

Pour comprendre les choix du projet, commence par [`HANDOVER.md`](HANDOVER.md).

League of Legends et Riot Games sont des marques de Riot Games, Inc. Clicky n'est ni affilié à Riot Games, Discord ou Anthropic, ni approuvé par eux.
