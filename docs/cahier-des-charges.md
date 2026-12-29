# Desktop buddy — cahier des charges V1

Dec 20, 2026 · @Owen

## Contexte et périmètre

La V1 est un compagnon de bureau pixel art branché en USB sur le PC fixe : un écran ESP32 de 7 pouces, 4 touches mécaniques rétroéclairées, une molette cliquable et une pastille d’état lumineuse. Il affiche une mascotte et sept modules (HOME, DEEP WORK, DEV, DISCORD, JEU, MUSIQUE, PC) alimentés par un agent local sur le PC. Tout tourne en local, sans compte ni cloud, et sans soudure.

Le projet avance en deux phases : d’abord une application web sur l’iPhone 15 Pro d’Owen (voir Phase 1), puis l’objet physique sur le CrowPanel. Chaque décision tient compte des deux : même agent, même protocole, mêmes écrans, mêmes sprites.

**Matériel cible**

- PC fixe Windows : Ryzen 5 7600, Radeon RX 7800 XT, 32 Go DDR5.
- Écran : Elecrow CrowPanel ESP32 HMI 7" (ESP32-S3, 800×480, tactile), relié au PC par son USB-C.
- Périphériques sans soudure : Adafruit NeoKey 1x4 QT (4 touches RGB), M5Stack Encoder Unit (molette), M5Stack RGB LED Unit (pastille).
- Boîtier imprimé en 3D sur la Bambu Lab A1.

**Dans la V1**

- Agent PC en .NET qui collecte les données et dialogue avec l’écran par la liaison série USB.
- Firmware ESP32 (C++, LVGL) : interface pixel art, mascotte, touches, molette, pastille.
- Module HOME (écran par défaut) : heure, date, météo de Bruz, prochains événements du calendrier, tâches du jour.
- Module DEEP WORK : minuteur Pomodoro, mode concentration.
- Module DEV : état de Claude Code en direct et validation des autorisations avec les touches physiques.
- Module DISCORD : micro, sourdine, salon vocal en cours, et soundboard.
- Module JEU : détection du jeu lancé et stats GPU pendant la partie.
- Module MUSIQUE : titre en cours, pochette, commandes, volume à la molette.
- Module PC : charge, températures et fréquences CPU/GPU, VRAM, RAM.
- Mode AUTO avec verrouillage à la molette.
- Boîtier sobre : écran, 4 touches noires, molette, pastille.

**Hors V1**

- Interface web (Vue) : abandonnée au profit de l’écran ESP32.
- Compteur de FPS précis (PresentMon/RTSS).
- Bandeau LED d’ambiance, capteur de présence, buzzer.

## Phase 1 : application web sur iPhone

Le projet commence par une application web plein écran sur l’iPhone 15 Pro d’Owen, posé à côté du PC. L’objectif final reste l’objet physique : l’application web sert à valider l’agent, les modes, l’interface et Clicky sans attendre le matériel, et tout ce qui est commun aux deux phases est construit une seule fois.

| Élément | Phase 1 : iPhone | Phase 2 : CrowPanel |
| --- | --- | --- |
| Rendu | application web (PWA) en paysage, toile logique de 800 × 480 mise à l’échelle | firmware LVGL en 800 × 480 natif |
| Liaison avec l’agent | WebSocket chiffré (WSS) sur le réseau local | série USB (simulateur : TCP local) |
| 4 touches | keycaps de l’écran touchables | touches physiques sous l’écran |
| Molette | balayages et barre des modules à droite de l’écran | molette physique |
| Pastille | barre de statut de Clicky et puce du bandeau | pastille LED |
| Clicky | SVG animés ou planches PNG générés par `tools/sprites/` | tableaux C LVGL générés par `tools/sprites/` |
| Protocole, agent, modes, écrans | identiques | identiques |

**Écran et mise en page**

- iPhone 15 Pro en paysage : 852 × 393 points, dont environ 59 points de marge de chaque côté pour la Dynamic Island et 21 points en bas pour la barre d’accueil.
- La toile de 800 × 480 est mise à l’échelle pour tenir en hauteur (environ × 0,78, soit 620 × 372 points), pixel art net (`image-rendering: pixelated` pour Clicky).
- La place libre à droite, environ 110 points, accueille la barre des modules.
- Installation par « Sur l’écran d’accueil » : plein écran, sans barre Safari, sans zoom, paysage.

**Navigation tactile**

- Toucher une keycap de la rangée du bas = appui sur la touche correspondante. Retour visuel : la keycap s’enfonce, et Clicky joue l’animation Appui.
- Navigation au doigt (remplace la molette virtuelle) : balayer à gauche ou à droite = écran suivant ou précédent ; balayer vers le haut ou le bas = « maintenir + tourner » ; une barre à droite donne un bouton par module et le verrou de l’AUTO ; les points de l’en-tête sont touchables.
- L’écran DEV · Autorisation passe devant comme sur l’objet physique ; « Autoriser » reste un toucher volontaire, jamais automatique.

**Technique**

- L’agent sert l’application web et un WebSocket sur le réseau local (port 7893). Les hooks Claude Code restent sur `127.0.0.1:7891`.
- HTTPS obligatoire : le maintien de l’écran allumé (Screen Wake Lock) et l’installation en application ne marchent qu’en contexte sécurisé. Certificat local avec mkcert, dont l’autorité est installée sur l’iPhone ; alternative : Tailscale et son certificat HTTPS.
- Appairage : l’agent affiche un QR code qui contient l’adresse et un jeton à usage unique ; le téléphone le scanne, reçoit un jeton de session gardé dans le stockage local, et l’agent refuse toute connexion sans jeton.
- Écoute limitée au réseau privé : règle du pare-feu Windows sur le profil « Privé » seulement, adresses locales uniquement.
- L’agent a trois transports pour le même protocole `{ t, d }` : série, TCP (simulateur) et WebSocket (téléphone).

**Points à vérifier tôt (phase 1)**

- Screen Wake Lock dans une application web installée sur iOS ; sinon, régler le verrouillage automatique sur « Jamais » quand le téléphone est sur secteur.
- Verrouillage en paysage d’une application web installée sur iOS ; sinon, verrouiller la rotation depuis le Centre de contrôle.
- Pas de vibration possible depuis Safari : les retours restent visuels.

## Produit fini

Un bloc sombre et sobre : l’écran à gauche, les 4 touches juste dessous, la molette et la pastille dans la colonne de droite, la pastille alignée sur la rangée de touches.

*Diagram: Façade finie : l’écran dit ce que fait chaque touche (façade du produit fini · module HOME)*

HOME · date · HH:MM · météo du jour · Agenda · événement 1 · événement 2 · Tâches · tâche 1 · tâche 2 · Fait · Suivante · Deep work · Agenda\
Molette\
cliquable\
Pastille\
état Claude\
Écran 7 pouces 800×480, ici le module HOME\
4 touches noires rétroéclairées, fonction affichée juste au-dessus

Les libellés en bas de l’écran changent avec le module affiché ; la pastille ne s’allume que pour Claude.

## Architecture

L’agent .NET est le seul point central : il collecte tout sur le PC et envoie l’état à l’écran par la liaison série USB. Le CrowPanel affiche, gère les touches, la molette et la pastille, et renvoie les appuis à l’agent.

*Diagram: Tout passe par l’agent : l’écran affiche et renvoie les appuis (architecture · 4 sources, 1 agent, 1 écran)*

PC Windows\
Desktop buddy\
Claude Code · hooks http à chaque étape\
Capteurs PC · LibreHardwareMonitor\
Musique · API multimédia Windows\
Jeux · processus au premier plan\
Agent .NET · 127.0.0.1:7891 (hooks) · état central · jeton BUDDY\_TOKEN · file des autorisations · DeviceLink (série + TCP)\
USB · série\
CrowPanel 7" · ESP32-S3 · LVGL · écran 800×480 tactile\
Touches NeoKey · 4 LED RGB, I2C\
Molette · M5Stack, I2C\
Pastille · LED RGB, GPIO\_D

Les flèches doubles marquent les allers-retours : Claude Code attend la décision d’autorisation, la musique reçoit les commandes, l’écran renvoie touches et molette. Pendant le développement, le simulateur LVGL remplace le CrowPanel et se connecte à l’agent en TCP.

## Ce qu’on développe et avec quoi

Quatre briques logicielles, dans un seul dépôt Git : l’agent sur le PC, le firmware de l’écran, le petit pont des Rappels sur le Mac et le boîtier. Le protocole entre agent et écran est défini une fois et partagé des deux côtés.

| Brique | Langage et outils | Rôle |
| --- | --- | --- |
| Agent PC | C# .NET 10, ASP.NET Core (API minimale pour les hooks), `System.IO.Ports` pour la série | Collecte les données, reçoit les hooks Claude Code, pilote l’écran |
| Stats matériel | NuGet `LibreHardwareMonitorLib` | CPU, GPU Radeon, RAM, températures |
| Musique | API WinRT `Windows.Media.Control` | Titre, artiste, pochette, commandes, volume |
| Calendrier | client CalDAV en C# vers iCloud | Événements à venir |
| Pont Rappels | Swift sur le MacBook, framework EventKit, petit serveur HTTP local | Rappels iCloud du jour, marquer comme fait |
| Firmware écran | C++ avec PlatformIO (extension VS Code), framework Arduino pour ESP32-S3 | Tout ce qui tourne sur le CrowPanel |
| Affichage | LovyanGFX (pilote de l’écran) + LVGL 9 (interface) | Écrans, mascotte, onglets, tactile |
| Périphériques | bibliothèques Adafruit seesaw (NeoKey), M5Stack Unit Encoder, Adafruit NeoPixel (pastille), ArduinoJson | Touches, molette, LED, messages |
| Simulateur | LVGL PC simulator (SDL2, VS Code) | Développer l’interface sur le PC avant d’avoir le matériel |
| Pixel art | Aseprite ou Piskel, puis conversion en tableaux C pour LVGL | Mascotte, icônes |
| Boîtier | OpenSCAD (modélisation par le code), impression sur Bambu Lab A1 | Façade et coque |

```
desktop-buddy/
├── agent/                    # C# .NET
│   ├── Program.cs            # API minimale : endpoints /hooks/*
│   ├── State/BuddyState.cs   # état central
│   ├── Link/DeviceLink.cs    # série USB (écran) + TCP local (simulateur)
│   ├── Modules/              # Hardware, Media, Game, Dev
│   └── Contracts/Messages.cs
├── web/                      # application web (PWA) pour l'iPhone, phase 1
├── firmware/                 # PlatformIO, C++, phase 2
│   ├── platformio.ini        # env crowpanel7 + env simulateur
│   ├── src/
│   │   ├── main.cpp
│   │   ├── link/             # lecture/écriture des messages
│   │   ├── ui/               # écrans LVGL par module
│   │   ├── mascot/           # animations
│   │   └── input/            # NeoKey, molette, pastille
│   └── assets/               # sprites et polices convertis
├── mac-bridge/               # Swift, EventKit : Rappels iCloud en HTTP local
├── enclosure/                # OpenSCAD (.scad) + exports STL
├── hooks/                    # exemples de settings.json, statusline.ps1
├── tools/sprites/            # générateur des planches de Clicky
└── docs/                     # ce cahier des charges, PROTOCOL.md
```

## Agent PC (.NET)

L’agent est un seul processus Windows : il tient un état central, l’envoie à l’écran par le port série USB et reçoit en retour les appuis sur les touches et la molette. Il écoute aussi sur `127.0.0.1:7891` pour les hooks Claude Code.

| Module | Source | Fréquence | Données publiées |
| --- | --- | --- | --- |
| `HardwareModule` | LibreHardwareMonitorLib (CPU, GPU, mémoire activés) | toutes les 1 s | charge et température CPU, charge, température et hotspot GPU, VRAM, fréquence GPU, RAM |
| `MediaModule` | `GlobalSystemMediaTransportControlsSessionManager` | à chaque changement | source, titre, artiste, lecture, position, pochette |
| `GameModule` | fenêtre au premier plan + liste de jeux dans `appsettings.json` | toutes les 2 s | jeu en cours, durée de session |
| `DevModule` | endpoints `/hooks/*` appelés par Claude Code | à chaque événement | sessions, état par session, demande d’autorisation en attente |
| `HomeModule` | horloge du PC ; calendrier iCloud en CalDAV ; Rappels iCloud via le pont Mac ; météo Open-Meteo (sans clé) | heure à la connexion, calendrier et rappels toutes les 5 min, météo toutes les 30 min | heure, prochains événements, météo actuelle et du jour, rappels du jour |
| `FocusModule` | minuteur interne de l’agent | chaque seconde pendant une session | phase (travail ou pause), temps restant, séances du jour |
| `DiscordModule` | API RPC locale de Discord (événements vocaux et prise de parole), ou raccourcis clavier globaux en secours | à chaque changement | ton micro et ta sourdine, salon vocal, membres présents, qui parle, micro et casque coupés de chacun |
| `SoundboardModule` | fichiers audio locaux joués dans un câble audio virtuel mélangé au micro | à la demande | pages de 4 sons, son en cours |
| `DeviceLink` | port série USB de l’écran, et TCP `127.0.0.1:7892` pour le simulateur | en continu | envoie l’état, reçoit touches et molette |

**Intégrations à valider tôt**

- **Discord** : l’API RPC locale permet de lire l’état vocal (membres du salon, qui parle, micros coupés) et de changer ton micro, mais Discord la réserve officiellement aux applications approuvées. Des outils comme le plugin Discord de Macro Deck l’utilisent avec une application personnelle. Si ça ne passe pas, plan B : raccourcis clavier globaux pour le micro et la sourdine, mais sans liste des membres ni « qui parle ».
- **Soundboard** : le soundboard intégré de Discord n’est pas pilotable de l’extérieur. L’agent joue donc ses propres sons dans un câble audio virtuel (type VB-CABLE, mélangé au micro avec Voicemeeter), choisi comme micro dans Discord.
- **Calendrier iCloud** : lecture en CalDAV sur `caldav.icloud.com`, avec l’identifiant Apple et un mot de passe d’application créé sur le compte Apple. Ce mot de passe est stocké dans le Gestionnaire d’identification Windows, jamais dans le dépôt.
- **Rappels iCloud** : les Rappels « mis à niveau » ne passent plus par CalDAV. Un petit service Swift sur le MacBook (framework EventKit) lit les rappels du jour, les marque comme faits et les expose à l’agent en HTTP sur le réseau local, avec le même jeton. Si le Mac est éteint, HOME affiche le calendrier seul.
- **File d’attente musicale** : l’API média de Windows donne le titre en cours, pas les titres suivants. L’écran MUSIQUE · À suivre demande l’API Web de Spotify (connexion OAuth) ; sans elle, cet écran est retiré.
- **Vitesse des ventilateurs** : vérifier que LibreHardwareMonitor lit les tr/min sur la carte mère Gigabyte B650 Eagle AX et la pompe de l’AIO.

**Règles communes**

- `DeviceLink` détecte seul le port COM de l’écran (puce USB-série CH340, puis message `hello` du firmware) et se reconnecte après un débranchement.
- Au plus 4 envois par seconde vers l’écran ; un `snapshot` complet à chaque (re)connexion.
- La pochette est réduite côté agent en 64×64 pixels, palette limitée, avant envoi.
- Actions déclenchées par l’écran : commandes musique, volume système, réponses aux autorisations, raccourcis des touches.
- Configuration dans `appsettings.json` : port, liste des jeux, délai d’expiration des autorisations, raccourcis par module.
- Lancement au démarrage de Windows (tâche planifiée), journal dans un fichier.

**Point à vérifier au jalon 1** : certaines sondes (dont la température CPU) peuvent exiger les droits administrateur. Lister les sondes visibles avec et sans, puis décider.

## Protocole agent ↔ écran

Un message JSON par ligne (`{ "t": "…", "d": { … } }` suivi d’un retour à la ligne), sur la liaison série USB de l’écran à 115 200 bauds, ou sur le TCP `127.0.0.1:7892` pour le simulateur. Les types sont définis dans `docs/PROTOCOL.md`, puis en C# (`Contracts/Messages.cs`) et en C++ (`firmware/src/link/`). Les clés sont courtes pour limiter le volume.

| Sens | Type | Contenu de `d` |
| --- | --- | --- |
| Écran vers agent | `hello` | version du firmware, envoyé au démarrage |
| Agent vers écran | `snapshot` | l’état complet, envoyé après `hello` |
| Agent vers écran | `time` | heure locale, à la connexion puis toutes les heures (l’écran compte seul entre-temps) |
| Agent vers écran | `home` | `weather { now, icon, min, max }`, `events[] { start, title }` (3 prochains), `tasks[] { id, title, done }`, `tasksOk` (pont Mac joignable) |
| Agent vers écran | `focus` | `phase` (`work`, `break`, `off`), `left` (secondes), `count` (séances du jour) |
| Agent vers écran | `hw` | `cpu { load, temp }`, `gpu { load, temp, hot, vram, vramMax, clk }`, `ram { used, max }` |
| Agent vers écran | `media` | `src, title, artist, playing, pos, dur`, ou `null` |
| Agent vers écran | `cover` | pochette 64×64 en données compressées, une fois par morceau |
| Agent vers écran | `game` | `name, since`, ou `null` |
| Agent vers écran | `discord` | `mute, deaf, channel?, members[] { name, speaking, mute, deaf }` (8 max), ou `null` si Discord est fermé |
| Agent vers écran | `speak` | `name`, `on` : changement de prise de parole, envoyé seul pour rester réactif |
| Agent vers écran | `sounds` | `page`, `pages`, `names[4]`, `playing?` |
| Agent vers écran | `dev` | `sessions[] { id, project, state, tool? }` |
| Agent vers écran | `perm` | `id, project, tool, summary, expires`, ou `null` une fois résolue |
| Agent vers écran | `keys` | libellés des 4 touches pour le module affiché, s’ils viennent de la configuration |
| Écran vers agent | `key` | `n` (1 à 4), `module`, `long` (appui long) |
| Écran vers agent | `enc` | `delta` (crans), `module`, `locked` |
| Écran vers agent | `perm.answer` | `id`, `decision` : `allow` ou `deny` |
| Les deux | `ping` / `pong` | toutes les 5 s, pour détecter une coupure |

Valeurs de `state` pour une session Claude : `idle`, `thinking`, `tool`, `waiting` (autorisation demandée), `done`, `error`. Sans `ping` pendant 15 s, l’écran affiche « agent déconnecté » et la mascotte s’endort.

## Module DEV : hooks Claude Code

Claude Code envoie ses événements à l’agent par des hooks de type `http`, qui reçoivent le JSON de l’événement en POST. Si l’agent est éteint, l’appel échoue sans bloquer Claude Code : le buddy ne peut jamais casser une session. Référence : [documentation des hooks](https://code.claude.com/docs/en/hooks).

**Événements écoutés et état affiché**

| Hook | Endpoint agent | Effet sur la session |
| --- | --- | --- |
| `SessionStart` | `/hooks/event` | session créée, `idle` |
| `UserPromptSubmit` | `/hooks/event` | `thinking` |
| `PreToolUse` | `/hooks/event` | `tool` + nom de l’outil (Bash, Edit…) |
| `PostToolUse` | `/hooks/event` | retour à `thinking` |
| `PermissionRequest` | `/hooks/permission` (bloquant) | `waiting` + carte d’autorisation à l’écran, pastille orange |
| `Notification` (matcher `idle_prompt`) | `/hooks/event` | `idle`, la mascotte attend une consigne |
| `Stop` | `/hooks/event` | `done`, petite animation de fête |
| `StopFailure` | `/hooks/event` | `error` |
| `SessionEnd` | `/hooks/event` | session retirée |

Les sessions sont identifiées par `session_id` ; le nom du projet vient du dernier dossier de `cwd`.

**Validation d’une autorisation avec les touches**

1. Claude Code appelle `/hooks/permission` avec `tool_name` et `tool_input`.
2. L’agent garde la requête HTTP ouverte, envoie un message `perm` à l’écran et attend la réponse.
3. L’écran passe en DEV, affiche l’outil, le projet et un résumé (la commande pour Bash, 120 caractères max ; le chemin du fichier pour Edit et Write). La pastille pulse en orange.
4. La touche 1 (« Oui ») pulse en blanc doux, la touche 2 (« Non ») reste faiblement éclairée. Un appui renvoie `perm.answer`, et l’agent répond à Claude Code avec `hookSpecificOutput.decision.behavior` à `allow` ou `deny` (avec un `message` en cas de refus).
5. Sans réponse avant le délai (90 s par défaut), l’agent renvoie une réponse vide : pas de décision, et la demande habituelle de Claude Code reste à traiter dans le terminal.

Plusieurs demandes simultanées passent dans une file : une seule carte à la fois, avec un compteur.

**Questions de Claude et travail terminé** (ajout du 29 décembre 2026)

- `AskUserQuestion` passe par le même hook `PermissionRequest`. L’écran DEV · Question montre une option par touche ; l’agent répond avec l’option choisie. Le terminal reste utilisable en même temps, la première réponse gagne. Une question à plusieurs choix se règle dans le terminal.
- À la fin d’une réponse, la puce « Claude a fini » reste sur tous les écrans. La toucher ouvre DEV · Session, qui montre le début de la réponse. Elle s’efface une fois vue.

**Sécurité**

- L’agent n’écoute que sur `127.0.0.1`.
- Les hooks envoient un en-tête `X-Buddy-Token` lu dans la variable d’environnement `BUDDY_TOKEN` (champs `headers` et `allowedEnvVars` du hook). L’agent refuse toute requête sans ce jeton, TCP du simulateur compris.
- Aucune autorisation automatique : seul un appui volontaire sur la touche « Oui » vaut accord, jamais un état ou un interrupteur.

**Exemple de configuration (`~/.claude/settings.json`)**

```json
{
  "hooks": {
    "PermissionRequest": [
      {
        "hooks": [
          {
            "type": "http",
            "url": "http://127.0.0.1:7891/hooks/permission",
            "headers": { "X-Buddy-Token": "$BUDDY_TOKEN" },
            "allowedEnvVars": ["BUDDY_TOKEN"],
            "timeout": 100
          }
        ]
      }
    ],
    "PreToolUse": [
      {
        "hooks": [
          {
            "type": "http",
            "url": "http://127.0.0.1:7891/hooks/event",
            "headers": { "X-Buddy-Token": "$BUDDY_TOKEN" },
            "allowedEnvVars": ["BUDDY_TOKEN"],
            "timeout": 5
          }
        ]
      }
    ]
  }
}
```

Les autres événements reprennent le bloc de `PreToolUse`. Le `timeout` du hook de permission (100 s) doit rester supérieur au délai de l’agent (90 s).

**Point à vérifier au jalon 3** : confirmer qu’une réponse vide à `PermissionRequest` laisse bien la demande s’afficher dans le terminal.

**Quotas et contexte, via la barre de statut**

Claude Code relance la commande de barre de statut à chaque rafraîchissement et lui passe un JSON sur l’entrée standard. Un petit script `hooks/statusline.ps1` affiche une ligne courte dans le terminal et transmet le JSON à l’agent (`POST 127.0.0.1:7891/statusline`). L’agent l’envoie à l’écran dans le message `dev`.

| Champ du JSON | Affiché sur l’écran DEV |
| --- | --- |
| `context_window.used_percentage` | contexte libre (100 − valeur) |
| `rate_limits.five_hour.used_percentage`, `resets_at` | quota de la session 5 h restant, reset en compte à rebours |
| `rate_limits.seven_day.used_percentage`, `resets_at` | quota de la semaine restant, jour et heure du reset |
| `model.display_name` | puce du modèle dans le bandeau |
| `cost.total_lines_added`, `cost.total_lines_removed` | total +/− des fichiers modifiés |

- `rate_limits` n’existe que pour les abonnements Pro et Max, après la première réponse de la session, et a disparu du JSON dans certaines versions : chaque champ est facultatif, l’écran affiche « — » quand il manque.
- Owen ajoute lui-même la ligne `statusLine` dans `~/.claude/settings.json` ; Claude Code n’y touche pas.

**Niveau de risque d’une demande**

L’agent classe chaque demande à partir de l’outil et de la commande. C’est une aide à la lecture, jamais une validation automatique.

| Niveau | Exemples |
| --- | --- |
| Faible | lecture de fichiers, build, tests en local |
| Moyen | écriture ou modification de fichiers, installation d’un paquet |
| Élevé | suppression, accès réseau, `git push`, commande inconnue |

La phrase en tête de la carte vient du champ `description` de l’outil Bash quand il existe, sinon du nom de l’outil et du fichier visé. Les lignes d’impact (« reste sur ton PC », « ne supprime rien »…) sont déduites des mêmes règles.

## Firmware et interface de l’écran

L’écran affiche un module à la fois en paysage 800×480 : un bandeau en haut (module, heure, cadenas, état de l’agent), le contenu du module à gauche, la mascotte à droite, et en bas les libellés des 4 touches, chacun juste au-dessus de sa touche physique. Les touches et la molette pilotent tout ; le tactile sert d’appoint.

**Modules, touches et molette**

| Mode · écran | À l’écran | Touches 1 à 4 | Maintenir + tourner |
| --- | --- | --- | --- |
| HOME · Accueil (par défaut) | heure en grand, date, agenda du jour iCloud, Rappels, météo | Fait · Suivante · Deep work · Veille | tâche sélectionnée |
| HOME · Agenda, Tâches | semaine iCloud ; liste complète des rappels | Fait · Suivante · Deep work · Veille | défiler |
| DEEP WORK · Minuteur | anneau segmenté, temps restant, cycle (2/4), tâche, ce qui est coupé | Pause · +5 min · Passer · Stop | durée ± 1 min |
| DEEP WORK · Bilan | séances et temps de focus du jour | Pause · +5 min · Passer · Stop | défiler |
| DEV · Session | action en cours, ta demande, contexte libre, quotas 5 h et semaine, plan, fichiers modifiés (+/−) | Terminal · Diff VS Code · Silence · Historique | fichier |
| DEV · Autorisation | demande en une phrase, niveau de risque, impact, commande, déjà accepté cette session, quotas | Autoriser · Refuser · Détail · Terminal | défiler la commande |
| DEV · Question (ajout) | question de Claude, options numérotées | Option 1 · Option 2 · Option 3 · Option 4 ou Terminal | — |
| DEV · Historique | dernières actions de la session | Terminal · Diff VS Code · Silence · Session | défiler |
| DISCORD · Vocal | membres, qui parle, micro et casque de chacun, autres salons vocaux | Micro · Sourdine · Rejoindre · Quitter | choisir un salon |
| DISCORD · Soundboard | qui est en vocal, 4 sons de la page, son en cours | Son 1 · Son 2 · Son 3 · Son 4 | page de sons |
| JEU · Partie | champion, rôle, niveau, KDA, score des équipes, sbires, or, vision, dernier événement (tes données uniquement) | Mute vocal · Clip 30 s · Musique · Ne pas déranger | volume du jeu |
| JEU · Fin de partie | résultat, durée, KDA final | Mute vocal · Clip 30 s · Musique · Ne pas déranger | défiler |
| MUSIQUE · Lecture | pochette pixel, titre, artiste, album, progression | Précédent · Lecture/Pause · Suivant · Aléatoire | volume |
| MUSIQUE · À suivre | prochains titres | Précédent · Lecture/Pause · Suivant · Aléatoire | défiler |
| PC · Vue d’ensemble | CPU et GPU (charge, °C, courbe), RAM, VRAM, ventilateurs en tr/min | 1 min / 10 min · Gestionnaire · Capture · Verrouiller | composant |
| PC · Refroidissement | températures (CPU, GPU, point chaud GPU, SSD, carte mère), ventilateurs (radiateur AIO ×3, pompe, boîtier, GPU) en tr/min et % | 1 min / 10 min · Gestionnaire · Capture · Verrouiller | capteur |

En JEU, quand tu es aussi en vocal, un bandeau discret en haut de l’écran affiche qui parle, sans quitter le module.

**Deep work**

- Séance Pomodoro par défaut : 25 min de travail, 5 min de pause, une pause longue de 15 min toutes les 4 séances. Tout est réglable.
- Pendant le travail : mascotte concentrée, l’AUTO reste sur DEEP WORK, et l’agent active le mode « Ne pas déranger » de Windows (méthode à valider).
- À chaque fin de phase : les 4 touches s’allument doucement en blanc, la mascotte s’étire ; la phase suivante démarre sur un appui.
- Une demande d’autorisation Claude reste prioritaire et s’affiche par-dessus.

Les raccourcis (hors Oui/Non) sont des actions configurables dans `appsettings.json` de l’agent : l’écran envoie juste `key` avec le numéro et le module.

**Molette et mode AUTO**

- **Tourner** : fait défiler les écrans du mode, puis passe au premier écran du mode suivant (un seul carrousel continu). L’indicateur au centre du bandeau montre l’écran affiché.
- **Clic** : verrouille ou déverrouille l’AUTO. Verrouillé, l’AUTO ne change plus de mode et un cadenas s’affiche dans le bandeau ; un nouveau clic relance l’AUTO.
- **Maintenir + tourner** : règle le réglage de l’écran affiché (dernière colonne du tableau, rappelé dans la case en bas à droite de l’écran).
- En AUTO, après une navigation à la main, l’écran choisi par l’AUTO revient au bout de 30 s sans action.
- Une demande d’autorisation ou une question de Claude passe toujours devant, même verrouillé : l’écran DEV · Autorisation ou DEV · Question s’affiche.

**Règles du mode AUTO, par priorité**

Ce qu’Owen fait activement passe devant ce qui tourne en fond (ordre revu le 21 décembre 2026).

1. Autorisation ou question en attente : carte DEV par-dessus le module affiché.
2. Champ select ou jeu en cours, puis le bilan pendant 1 min : JEU.
3. Minuteur en marche : DEEP WORK. Suspendu ou en attente d’un appui, il ne garde l’écran que 2 min.
4. Arrivée dans un salon vocal : DISCORD pendant 30 s.
5. Claude actif (`thinking` ou `tool`), et 30 s après : DEV. Sans nouvelle de Claude pendant 15 min, il n’est plus considéré comme actif.
6. Toujours dans un salon vocal : DISCORD.
7. Musique en lecture : MUSIQUE.
8. Sinon : HOME.

Un changement n’est appliqué qu’après 5 s stables, pour éviter le clignotement.

**Pastille d’état (réservée à Claude)**

| État | Pastille |
| --- | --- |
| Rien à signaler | éteinte |
| Claude travaille | blanc doux fixe |
| Validation attendue | orange qui pulse |
| Tâche terminée | flash vert de 2 s |
| Erreur | rouge fixe jusqu’à la prochaine action |

La barre lumineuse en bas du corps de Clicky reprend exactement ces états, pour qu’on les lise aussi à l’écran.

**États de la mascotte**

| Situation | Animation de Clicky | Barre de statut |
| --- | --- | --- |
| Rien à signaler | animation du mode en cours (tenue du mode) | éteinte |
| Claude travaille | Réflexion | blanche |
| Autorisation en attente | Alerte | orange qui pulse |
| Tâche terminée, victoire, Pomodoro fini | Fête pendant 3 s | flash vert |
| Erreur | Repos, regard baissé (à dessiner) | rouge |
| Appui sur une touche physique | Appui | inchangée |
| Aucune activité depuis 5 min | Veille | éteinte |

**Veille**

Après 5 min sans événement ni appui, le rétroéclairage s’éteint (si la carte permet de le piloter, sinon il baisse au minimum) ; la pastille reste active. Tout événement, appui ou cran de molette réveille l’écran. C’est un écran LCD : pas de risque de marquage.

Verrouiller le PC éteint aussi l’écran, et le déverrouiller le rallume (ajout du 29 décembre 2026). Une demande de Claude le rallume même verrouillé.

## Direction artistique

L’interface mélange pixel art doux et web : fond noir, gris neutres, texte crème, un seul accent orange, aucun dégradé. La mascotte, Clicky, est une touche de clavier en 128 × 128 pixels qui change de tenue et d’animation selon le mode.

**Palette**

Les valeurs tombent juste en RGB565, le format de l’écran : les teintes sombres ne virent pas à l’arrondi.

| Rôle | Couleur | Usage |
| --- | --- | --- |
| Fond | #000000 | tout l’écran |
| Surface | #101010 | intérieur des cartes et des puces |
| Bord | #282828 | contour des cartes |
| Discret | #484848 | libellés secondaires, indicateur inactif |
| Texte secondaire | #A0A0A0 | libellés, unités, sous-titres |
| Crème | #F0E8D8 | texte principal, contour de Clicky |
| Orange | #F87830 | accent unique : action principale, valeurs clés, barres |
| Vert | #48DC80 | statut « terminé », barre de Clicky et pastille uniquement |
| Rouge | #F84848 | statut « erreur », barre de Clicky et pastille uniquement |

**Composants**

- **Cartes** : coins en escalier de deux marches de 3 px, bord de 2 px en #282828, fond #101010. Carte qui demande ton attention (autorisation, son en cours, qui parle) : bord orange.
- **Touches à l’écran** : dessinées comme des keycaps au-dessus des touches physiques. Contour de 2 px #404040, dessus #202020, tranche de 6 px #141414 en bas pour le relief. L’action principale du mode a un contour orange et une tranche #783010.
- **Barres** : carrés de 10 px de haut séparés de 2 px. Plein en orange, vide en #202020 ; températures normales en gris clair, seule la valeur critique passe en orange.
- **Indicateur d’écran** : au centre du bandeau, une capsule orange de 18 × 6 px pour l’écran affiché, des carrés gris de 6 × 6 px pour les autres, puis le nom de l’écran.
- **Puces** en haut à droite (Auto, Claude travaille, modèle…) : mêmes coins en escalier ; un carré qui pulse quand un état est en cours.
- **Lueur** : seulement autour de l’orange actif (point du mode, capsule, barres pleines, courbes). Aucun dégradé nulle part.

**Typographie**

- Libellés et titres en sans-serif (Inter, sous-ensemble latin), chiffres, heures, commandes et noms de fichiers en monospace (JetBrains Mono). Les deux sont convertis en 4 bits avec `lv_font_conv`.
- Tailles : heure 90 px, gros chiffres 30 à 54 px, texte 13 à 15 px, libellés 11 à 12 px.

**Mise en page (800 × 480)**

- Bandeau de 50 px : point orange et nom du mode à gauche, indicateur d’écran au centre, puces à droite.
- Colonne de gauche de 200 px (320 px sur HOME, sous l’heure) : Clicky y est centré dans l’espace libre, sans légende.
- Zone de données de 566 px de large, de y = 56 à y = 404.
- Rangée du bas de 62 px : les 4 touches, puis une case « maintenir + tourner » qui rappelle le réglage de la molette.

**Clicky**

- Sprite natif de 128 × 128 affiché pixel pour pixel. Corps noir, contour crème épais, dessus avec un reflet en L, côtés tramés en gros pixels de 2 × 2, pas de symbole sur le dessus.
- Une barre lumineuse en bas du corps, au-dessus des jambes, montre l’état de Claude, comme la pastille.
- Couleurs du sprite : #000000, #F0E8D8, #F87830, #C0C0C0, #404040, plus le vert et le rouge pour la barre.

| Mode | Tenue | Animation du mode |
| --- | --- | --- |
| HOME | tasse orange fumante, joues orange | la vapeur monte, il cligne des yeux |
| DEEP WORK | bandeau orange noué, regard concentré | les pans du bandeau flottent, il tape |
| DEV | yeux en terminal : un chevron et un curseur | le curseur clignote tant que Claude travaille |
| DISCORD | casque-micro gris | micro ouvert : la bouche bouge et des ondes sortent du casque ; micro coupé : bouche fermée ; sourdine ou hors salon : ni bouche ni ondes |
| JEU | stick d’arcade sur la tête, manette à deux mains | le stick bascule, les yeux le suivent, un bouton s’allume |
| MUSIQUE | grand casque orange, yeux fermés heureux | il hoche la tête, des notes montent |
| PC | casquette à hélice, clé en main | l’hélice tourne à la vitesse des ventilateurs, la clé s’agite |

| Animation de base | Quand | Images | Cadence |
| --- | --- | --- | --- |
| Repos | par défaut, respire et cligne des yeux | 8 | 170 ms |
| Réflexion | Claude travaille, chargement | 6 | 260 ms |
| Alerte | autorisation demandée, notification | 10 | 90 ms |
| Fête | Claude a fini, victoire, Pomodoro terminé | 12 | 85 ms |
| Appui | chaque appui sur une touche physique | 14 | 55 ms |
| Veille | écran en veille | 4 | 480 ms |

**Fabrication des sprites**

Les images ne sont pas dessinées une par une. Un script dans `tools/sprites/` construit Clicky à partir de formes, puis combine une déformation du corps (écrasé, étiré, décalé), le visage, la tenue et les effets (point d’exclamation, points, confettis, Z). Il génère toutes les planches (mode × animation) en PNG indexés 4 bits et en tableaux C pour LVGL. Une image pèse environ 8 Ko ; l’ensemble tient en moins de 1 Mo dans la PSRAM de 8 Mo.

**Façade physique**

Touches noires translucides, boîtier sombre mat, pastille en filament blanc translucide affleurante : éteint, l’objet doit rester sobre ; la couleur ne vient que de la lumière.

## Matériel, branchements et environnement

Tout le matériel se branche sans soudure, avec des câbles à 4 fils. Budget estimé : 65 à 80 € livré, selon les frais de port (regrouper les commandes chez un seul revendeur européen quand c’est possible).

**Option économique, retenue**

La phase 1 tourne sur le téléphone : rien n’est à acheter tout de suite, et la commande peut passer par AliExpress, plus lent mais moins cher.

| Pièce | Rôle | Où | Prix indicatif |
| --- | --- | --- | --- |
| [CrowPanel 7" de base (DIS08070H)](https://www.elecrow.com/esp32-display-7-inch-hmi-display-rgb-tft-lcd-touch-screen-support-lvgl.html) | écran | boutique Elecrow, ou boutique officielle Elecrow sur AliExpress | à partir de 29,40 $ + port |
| Mini clavier USB « 6 touches + 1 molette », RGB, programmable | 4 touches de l’écran, 2 touches libres, molette | AliExpress, recherche « 6 keys 1 knob macro keyboard » | 10 à 15 € |
| M5Stack RGB LED Unit (U003), facultative | pastille | boutique officielle M5Stack sur AliExpress | 3 à 5 € |
| Filament PLA | boîtier | — | déjà prévu |

Total : environ 45 à 55 € port compris, à peu près la moitié de l’option intégrée.

- Le mini clavier se branche sur le PC, pas sur l’écran. On le règle une fois avec son logiciel pour qu’il envoie F13 à F24 ; l’agent capte ces touches et les traite comme les touches de l’écran. Il marche donc aussi avec l’iPhone dès la phase 1.
- Touches 5 et 6 : retour à HOME et Silence par défaut.
- Les LED du mini clavier gardent leurs effets intégrés et ne suivent pas les modes. Le bloc de touches est séparé de l’écran ; le boîtier prévoit sa place à côté.
- Aucun câblage I2C : seule la pastille, facultative, se branche sur le port GPIO\_D avec son câble Grove.
- À vérifier : le logiciel de configuration du mini clavier est souvent un petit programme Windows non signé ; le lancer une fois pour la configuration, la mémoire du clavier garde les réglages.

**Option intégrée (DigiKey, livraison en quelques jours)**

| Pièce | Rôle | Où | Prix TTC | Stock au 21 déc. 2026 |
| --- | --- | --- | --- | --- |
| [Elecrow CrowPanel ESP32 HMI 7" (DIS08070H)](https://www.elecrow.com/esp32-display-7-inch-hmi-display-rgb-tft-lcd-touch-screen-support-lvgl.html) | écran 800×480 tactile, ESP32-S3, 8 Mo de PSRAM, 2 ports I2C, 2 ports GPIO\_D ; câble USB-C fourni | Elecrow, expédié de Chine | 29,40 $ + port | en stock |
| [Adafruit NeoKey 1x4 QT (4980)](https://www.digikey.fr/en/products/detail/adafruit-industries-llc/4980/14319123) | 4 supports de switchs MX avec LED RGB, en I2C (adresse 0x30) | DigiKey | 10,97 € | 53 |
| [Kailh Tactile Brown, lot de 10 (4954)](https://www.digikey.fr/en/products/detail/adafruit-industries-llc/4954/14113455) | switchs à petit relief, silencieux | DigiKey | 7,67 € | 2 |
| [Kailh Linear Red, lot de 10 (4952)](https://www.digikey.fr/en/products/detail/adafruit-industries-llc/4952/14113453) | switchs linéaires, pour comparer le toucher | DigiKey | 7,67 € | 9, fin de série |
| [Keycaps DSA translucides fumées, lot de 10 (5008)](https://www.digikey.fr/en/products/detail/adafruit-industries-llc/5008/14552157) | touches sombres qui laissent passer la LED | DigiKey | 6,56 € | 14 |
| [M5Stack Unit Encoder (U135)](https://www.digikey.fr/en/products/detail/m5stack-technology-co-ltd/U135/15980612) | molette cliquable, en I2C (adresse 0x40), câble Grove fourni | DigiKey | 8,77 € | 31 |
| [M5Stack RGB LED Unit (U003)](https://www.digikey.fr/en/products/detail/m5stack-technology-co-ltd/U003/12088557) | pastille (3 LED SK6812), câble Grove fourni | DigiKey | 4,36 € | 122 |
| 2 × [Adafruit 4528 Grove ↔ STEMMA QT](https://www.digikey.fr/en/products/detail/adafruit-industries-llc/4528/11627737) | relie la NeoKey au port I2C (un de rechange) | DigiKey | 2,15 € pièce | 100 |
| Filament PLA sombre + PLA blanc translucide | boîtier et diffuseur de la pastille | — | déjà prévu | — |

Le panier DigiKey fait 50,30 € TTC : la livraison est offerte à partir de 50 €, sinon elle coûte 18 €. Les deux lots de switchs servent à choisir le toucher et à passer ce seuil ; le lot Brown n’a plus que 2 exemplaires en stock. Avec l’écran, le projet revient à environ 85 à 95 € selon le port depuis la Chine.

L’écran de base a une dalle TN : les couleurs pâlissent quand on le regarde de biais, surtout du dessus. Le boîtier l’incline de 20 à 30° vers toi pour rester dans le bon angle. La version Advance en IPS est en rupture chez Elecrow, n’a qu’un port I2C et pas de port GPIO\_D pour la pastille : on garde le modèle de base.

**Branchements**

- Port **I2C** du CrowPanel (SDA IO19, SCL IO20) → câble 4528 → NeoKey → second port du NeoKey → câble 4528 → molette.
- Port **GPIO\_D** (IO38) → RGB LED Unit (pastille).
- **USB-C** du CrowPanel → PC : alimentation, programmation et liaison série avec l’agent.

**Points à vérifier avant de commander**

- Tension fournie par les ports HY2.0 du CrowPanel : la molette M5Stack fonctionne en 5 V.
- Adresses I2C sans conflit (tactile de l’écran, NeoKey, molette) : à confirmer par un scan I2C au jalon 3.
- Possibilité de piloter le rétroéclairage (pour la veille).
- Calendrier et rappels : iCloud (décidé). Créer un mot de passe d’application Apple pour le calendrier ; décider si le MacBook reste allumé en permanence pour le pont des Rappels.
- Accès à l’API RPC de Discord avec une application personnelle (membres du salon, qui parle).

**Sur le PC**

- SDK .NET 10, VS Code avec l’extension PlatformIO, SDL2 pour le simulateur LVGL, OpenSCAD, Claude Code.
- Une variable d’environnement utilisateur `BUDDY_TOKEN` (chaîne aléatoire de 32 caractères), lue par l’agent et par les hooks.

**Boucle de développement**

```
cd agent && dotnet watch                  # agent + hooks + TCP 7892
cd firmware && pio run -e simulator -t exec  # interface sur le PC (SDL)
cd firmware && pio run -e crowpanel7 -t upload  # flash de l'écran en USB
pio device monitor                         # journal série de l'écran
```

Avant l’arrivée du matériel, le simulateur se connecte à l’agent en TCP et affiche la même interface ; les touches 1 à 4 et la molette y sont simulées au clavier.

**Boîtier**

- Modélisé dans OpenSCAD avec des cotes en variables (écran, entraxe des touches 19,05 mm, molette, pastille).
- Impression d’un gabarit de façade seul d’abord, pour vérifier les découpes, puis la coque complète.
- Pastille : diffuseur de 15 à 18 mm en PLA blanc translucide, affleurant, aligné sur la rangée de touches.

## Jalons

Chaque jalon se termine par quelque chose de visible, d’abord dans le simulateur, puis sur l’écran. Les jalons 0 à 2 se font sans le matériel, pendant la livraison.

1. **Jalon 0, socle** : monorepo, `docs/PROTOCOL.md`, types C# et TypeScript, sprites générés par `tools/sprites/`.
2. **Jalon 1, agent** : agent .NET, jeton, transports TCP et WebSocket, module matériel ; liste des sondes visibles avec et sans droits admin.
3. **Jalon 2, application web + HOME + DEEP WORK** : application installée sur l’iPhone (HTTPS, appairage par QR code), bandeau, navigation tactile et molette virtuelle, Clicky animé ; HOME (heure, météo, calendrier iCloud, Rappels via le pont Mac) et DEEP WORK (Pomodoro complet).
4. **Jalon 3, DEV** : hooks Claude Code, barre de statut (quotas et contexte), niveau de risque, états de session, validation par toucher, délai d’expiration.
5. **Jalon 4, PC + MUSIQUE + JEU** : stats en direct, titre, pochette, commandes, volume, détection de jeu, raccourcis.
6. **Jalon 5, DISCORD** : test de l’API RPC (ou plan B des raccourcis), micro et sourdine, salon vocal, soundboard avec câble audio virtuel.
7. **Jalon 6, objet physique** : firmware LVGL sur le CrowPanel et simulateur, même interface que l’application web, liaison série, mini clavier ou touches physiques, pastille ; mode AUTO et verrouillage.
8. **Jalon 7, finition** : animations liées aux vraies données (hélice, bouche, rythme), polices, veille, boîtier OpenSCAD imprimé et assemblé, démarrage automatique de l’agent.

## Critères d’acceptation de la V1

- [ ] HOME affiche l’heure exacte, la météo de Bruz, les 3 prochains événements et les tâches du jour.
- [ ] Un Pomodoro complet (travail, pause, pause longue) se pilote entièrement aux touches, sans le PC.
- [ ] Les stats CPU et GPU s’affichent avec moins de 2 s de retard sur le Gestionnaire des tâches.
- [ ] Une demande d’autorisation de Claude Code apparaît sur l’écran en moins d’1 s, avec la pastille en orange, même en deep work.
- [ ] « Oui » ou « Non » sur les touches débloque Claude Code avec la bonne décision.
- [ ] Sans réponse, la demande retombe dans le terminal après le délai, sans bloquer Claude Code.
- [ ] Agent éteint ou écran débranché : Claude Code fonctionne normalement.
- [ ] Une requête de hook sans jeton est refusée.
- [ ] Débrancher puis rebrancher l’écran : il se reconnecte seul en moins de 10 s.
- [ ] La molette change de module en AUTO, verrouille au clic et règle le volume en MUSIQUE verrouillé.
- [ ] En vocal Discord, la touche Micro coupe et rétablit le micro, et un son du soundboard est entendu par les autres.
- [ ] Lancer un jeu bascule sur JEU en AUTO ; une autorisation passe devant même verrouillé.
- [ ] La musique Spotify s’affiche et se pilote depuis les touches.
- [ ] Rendu pixel art net, sans lissage, sur tout l’écran.
- [ ] 24 h d’affilée sans plantage de l’agent ni du firmware.

## Prompt de démarrage pour Claude Code

Copier ce cahier des charges dans `docs/cahier-des-charges.md` (export Markdown du doc), puis lancer Claude Code à la racine du dépôt avec :

```text
Lis HANDOVER.md puis docs/cahier-des-charges.md en entier, et ouvre
docs/maquettes/ecrans.html pour voir l'interface validée.
On commence par la phase 1 : l'application web sur mon iPhone 15 Pro.
Je n'ai pas encore le matériel. Attaque les jalons 0 et 1 :
1. Crée le monorepo selon l'arborescence du document.
2. Écris docs/PROTOCOL.md à partir de la section Protocole, puis les types
   C# et TypeScript correspondants.
3. Code l'agent : API minimale sur 127.0.0.1:7891 avec le jeton BUDDY_TOKEN,
   transport WebSocket pour le téléphone (port 7893, HTTPS, appairage par
   QR code) et TCP pour le simulateur, HardwareModule avec
   LibreHardwareMonitorLib.
4. Ajoute une commande qui liste toutes les sondes détectées, pour que je la
   lance avec et sans droits admin.
Garde la phase 2 (CrowPanel) en tête : même protocole, même mise en page
800 × 480, mêmes sprites.
Avant d'écrire du code, propose-moi un plan court et attends mon accord.
Ne touche pas à ~/.claude/settings.json : pour les hooks et la barre de
statut, donne-moi la config à coller moi-même. Réponds en français.
```

## Sources

- [Claude Code : référence des hooks](https://code.claude.com/docs/en/hooks)
- [Wiki Elecrow : CrowPanel ESP32 HMI 7.0"](https://www.elecrow.com/wiki/esp32-display-702727-intelligent-touch-screen-wi-fi26ble-800480-hmi-display.html) (ports GPIO\_D, I2C, UART)
- [Tutoriel Elecrow : LovyanGFX + LVGL sur le 7.0"](https://www.elecrow.com/wiki/ESP32_Display_7.0-inch_HMI_Arduino_Tutorial.html)
- [Guide Adafruit NeoKey 1x4 QT](https://learn.adafruit.com/neokey-1x4-qt-i2c)
- [Documentation M5Stack Unit Encoder](https://docs.m5stack.com/en/unit/encoder)
- [Discord : serveur RPC local](https://docs.discord.com/developers/topics/rpc)
- [Plugin Discord de Macro Deck](https://github.com/RecklessBoon/Macro-Deck-Discord-Plugin) (exemple d’usage de l’API RPC)
- [Réglages CalDAV d’iCloud](https://cli.nylas.com/guides/icloud-caldav-settings)
- [2Do : Rappels et iCloud CalDAV](https://www.2doapp.com/docs/faqs/data-deleted-after-ios-13-catalina-upgrade) (Rappels mis à niveau hors CalDAV, accès par EventKit)
- [Open-Meteo](https://open-meteo.com/) (météo sans clé, attribution CC BY 4.0)
- [Barre de statut de Claude Code](https://code.claude.com/docs/en/statusline)
