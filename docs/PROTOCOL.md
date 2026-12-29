# Protocole agent ↔ écran

Version du protocole : **1** (brouillon, figé à la fin du jalon 2).

Ce document découle de la section « Protocole agent ↔ écran » du cahier des charges. Il en diffère sur un point de fond : **toute la logique de navigation vit dans l'agent** (écran affiché, mode AUTO, verrouillage, retour automatique après 30 s, sélection dans une liste, libellés des touches, choix de l'animation de Clicky). L'écran, qu'il soit l'application web ou le firmware LVGL, **dessine ce qu'il reçoit et renvoie les appuis**. Les champs qui ne figurent pas dans le cahier sont marqués **(ajout)**.

Sources de vérité : les types `agent/Contracts/Messages.cs` (C#) et `web/src/protocol/messages.ts` (TypeScript). Les deux sont testés contre `docs/protocol/examples.jsonl` : si tu ajoutes ou modifies un message, mets à jour ce fichier, les deux types et ce document.

## Transports

| Transport | Qui | Adresse | Cadrage |
| --- | --- | --- | --- |
| WebSocket sécurisé (WSS) | application web, phase 1 | `wss://<ip-du-pc>:7893/ws` | un message JSON par trame texte |
| TCP | simulateur LVGL | `127.0.0.1:7892` | un message JSON par ligne (`\n`) |
| Série USB | CrowPanel, phase 2 | port COM, 115 200 bauds | un message JSON par ligne (`\n`) |

Le même protocole passe par les trois. Les hooks de Claude Code n'utilisent pas ce protocole : ils appellent l'API HTTP de l'agent sur `127.0.0.1:7891`.

## Enveloppe

```json
{ "t": "key", "d": { "n": 1 } }
```

- `t` : type du message (voir plus bas). `d` : contenu. `d` vaut `null` quand le cahier le prévoit (`media`, `game`, `discord`, `perm`, `ask` : « rien à afficher »).
- Les clés sont courtes. Les champs facultatifs peuvent être absents ou `null` : les deux veulent dire « pas de valeur ».
- Un message inconnu est ignoré (et journalisé), jamais une erreur fatale.
- Cadence : un changement isolé part tout de suite. Ceux qui suivent de près sont regroupés (le dernier de chaque type gagne), au plus un envoi toutes les 250 ms en série et TCP, toutes les 50 ms vers le téléphone. `perm`, `ask` et `err` n'attendent jamais.
- Affichage d'avance : l'application web montre tout de suite l'écran demandé par `goto` ou par `enc` sans `hold`, puis suit la `view` de l'agent. Sans confirmation après 1,5 s, elle revient à l'écran de l'agent, qui garde le dernier mot. `keys` est toujours envoyé après la `view` à laquelle il se rapporte.

## Connexion et authentification

1. L'écran ouvre la liaison et envoie `hello`.
2. TCP et WebSocket : `hello.token` doit être valide. Pour le téléphone, c'est le jeton de session obtenu à l'appairage (voir plus bas). Sinon l'agent répond `err { code: "auth" }` et ferme. La liaison série USB n'a pas de jeton : le câble fait foi.
3. L'agent répond par un `snapshot` complet, puis envoie les changements.
4. Les deux côtés envoient `ping` toutes les 5 s et répondent `pong`. Sans rien reçu pendant 15 s, l'écran affiche « agent déconnecté », Clicky s'endort, et le client se reconnecte seul.

## Appairage du téléphone (HTTPS, hors WebSocket)

L'appairage passe par HTTPS sur le port 7893, seulement si on est sur le PC (`127.0.0.1`) pour la page d'appairage.

| Requête | Rôle |
| --- | --- |
| `GET https://127.0.0.1:7893/pair` (depuis le PC uniquement) | page avec un QR code et un code à 6 chiffres, à usage unique, valables 2 minutes |
| `POST /api/pair` `{ "code": "123456" }` ou `{ "otp": "<jeton du QR>" }` | échange le code contre un jeton de session `{ "token": "…" }` ; le code est consommé |

Le jeton de session est gardé par le téléphone, envoyé dans `hello.token`, et peut être révoqué par l'agent. Trop d'essais ratés bloquent l'appairage quelques minutes.

## Messages de l'agent vers l'écran

### `snapshot`

L'état complet, envoyé après `hello`. Contient tous les contenus ci-dessous, avec les mêmes noms de champs :

```
{ proto, time, view, keys, mascot, power, home, focus, hw, media, game, discord, sounds, dev, perm, ask }
```

`media`, `game`, `discord`, `perm` et `ask` valent `null` quand il n'y a rien à afficher.

### `time`

`{ ts, off }` : heure en secondes depuis 1970 (UTC) et décalage du fuseau en minutes. Envoyé à la connexion puis toutes les heures ; l'écran compte seul entre-temps.

### `view` (ajout) : quel écran afficher

| Champ | Contenu |
| --- | --- |
| `mode` | `home`, `deep`, `dev`, `discord`, `game`, `music`, `pc` (détermine aussi la tenue de Clicky) |
| `screen` | identifiant de l'écran (tableau ci-dessous) |
| `name` | nom du mode affiché dans le bandeau (« HOME », « DEEP WORK », « JEU »…) |
| `title` | nom de l'écran affiché à côté de l'indicateur (« Accueil », « Minuteur »…) |
| `i`, `n` | position de l'écran dans son mode (à partir de 0) et nombre d'écrans du mode qu'on peut atteindre (`perm` et `ask` ne comptent que s'il y a une demande), pour l'indicateur en capsule |
| `auto` | le mode AUTO est actif (puce « Auto ») |
| `locked` | AUTO verrouillé à la molette (cadenas) |
| `sel` | ligne sélectionnée ou position de défilement de l'écran (réglée par « maintenir + tourner ») |
| `chips[]` | puces en haut à droite : `{ text, accent?, pulse?, go? }` (« 6° Nuageux », « Claude travaille »…). `go { mode, screen }` : l'écran qu'elle ouvre quand on la touche (« Claude a fini ») |

| Mode | Écrans (`screen`) |
| --- | --- |
| `home` | `main` (Accueil), `agenda`, `tasks` |
| `deep` | `timer` (Minuteur) |
| `dev` | `session`, `perm` (Autorisation), `ask` (Question). Les deux derniers n'existent que le temps d'une demande : le carrousel les saute sinon |
| `discord` | `voice` (Vocal), `sounds` (Soundboard) |
| `game` | `match` (Partie : champ select, jeu et bilan) |
| `music` | `now` (Lecture) |
| `pc` | `overview` (Vue d'ensemble), `cooling` (Refroidissement) |

### `keys` (ajout) : libellés des touches

`{ labels[4], primary, hold? }` : libellés des 4 touches, `primary` (de 1 à 4, 0 = aucune) pour la touche d'action principale en orange, `hold` pour la case « maintenir + tourner » (réglage de la molette, ou `null`).

### `mascot` (ajout) : Clicky

`{ anim, bar }`.

- `anim` : `mode` (animation de la tenue du mode affiché), `idle`, `think`, `alert`, `celebrate`, `sleep`. `celebrate` dure 3 s puis revient seule à `mode`. Les animations `press_<mode>` ne passent pas par le protocole : l'écran les joue tout de suite à chaque appui.
- `bar` : barre de statut de Clicky et pastille : `off`, `white`, `orangePulse`, `greenFlash` (2 s), `red`.

### `power` (ajout)

`{ on }` : `false` éteint (ou baisse) le rétroéclairage après 5 min sans activité, ou dès que la session Windows est verrouillée (il se rallume au déverrouillage, ou si Claude attend une réponse) ; tout appui côté écran le rallume et prévient l'agent par un message.

### `home`

`weather { now, icon, min, max, note? }` (°C, `icon` : `clear`, `partly`, `cloud`, `rain`, `snow`, `storm`, `fog` ; **(ajout)** `note` : phrase courte comme « pluie vers 18 h »), `events[] { start, title }` (`start` en secondes depuis 1970 ; 3 prochains), `tasks[] { id, title, done }`, `tasksOk` (pont Mac joignable).

### `focus`

`phase` (`work`, `break`, `off`), `left` (secondes), `count` (séances du jour). **(ajout)** `total` (durée de la phase en secondes), `cycle` et `cycles` (séance 2 sur 4), `paused` (en pause, ou phase terminée qui attend un appui), `task?` (tâche en cours).

### `hw`

`cpu { load, temp }`, `gpu { load, temp, hot, vram, vramMax, clk }`, `ram { used, max }`. Charges en %, températures en °C, `vram`/`vramMax`/`ram` en Mo, `clk` en MHz. Entiers ; `null` si la sonde n'existe pas. **(ajout)** `fans[] { id, name, rpm }` (tr/min) ; la liste exacte sera figée après la commande `probes` du jalon 1. **(ajout)** `cpuName?`, `gpuName?`, `up?` (minutes depuis le démarrage), `range?` (1 ou 10 min), `cpuHist[]?`, `gpuHist[]?` (charges en %, 60 points au plus, le plus récent en dernier), `temps[]? { name, c?, limit? }` (°C, seuil d'alerte), `alert?` (surchauffe à afficher sur tous les écrans), `rec?` (secondes enregistrées), `lastRecord?` (résumé du dernier enregistrement), `fans[].pct?` (consigne en %).

### `media`

`src, title, artist, album?, playing, pos, dur` (secondes), `shuffle?`, `canPrev?`, `canNext?`, `canShuffle?`, `canSeek?` (ce que le lecteur accepte), `sources?` (lecteurs ouverts), `source?` (celui affiché), ou `null`.

### `cover`

`{ id, data }` : pochette réduite côté agent (256 px au plus, proportions gardées), une fois par morceau, et après le `snapshot`. `data` : PNG en base64, vide s'il n'y a pas de pochette.

### `game`

`name, since` (secondes depuis 1970), ou `null`. League of Legends ajoute : `champion?, position?, level?, kills?, deaths?, assists?, participation?` (%), `teamKills?, enemyKills?, cs?, gold?, vision?, time?` (s), `event?, eventAt?` (s), `result?` (`win`/`lose`), `over?` (bilan de fin de partie), `draft?` (champ select puis chargement : `phase` `plan`/`ban`/`pick`/`final`/`load`, `left` en s, `allies[]`, `enemies[]`, `bans[]`, `enemyBans[]` de `{ id, name, position?, me?, locked? }`, `position?`, `yourTurn?`, et selon le mode `banSlots?`, `enemyBanSlots?`, `bench[]?`, `rerolls?` ; `enemies[]` est vide quand l'équipe adverse est cachée). Icônes : `GET /lol/champion/{id}.png`.

### `discord`

`mute, deaf, channel?, members[] { name, speaking, mute, deaf, avatar? }, server?, icon?` (ordre fixe : toi, puis par nom ; `server` et `icon` : nom et image du serveur), ou `null` si Discord est fermé.

### `sounds`

`page, pages, names[4], playing?`. `note?` : avertissement à afficher (câble audio absent, fichier illisible).

### `dev`

`sessions[] { id, project, state, tool? }`, `state` parmi `idle`, `thinking`, `tool`, `waiting`, `done`, `error`. **(ajout, issus de la barre de statut)** : `ctx` (contexte libre, %), `r5` et `r7` : `{ left, reset }` (quota restant en % et moment du reset, secondes depuis 1970), `model`, `add`, `del`, `ctxTok` et `ctxMax` (tokens utilisés et taille de la fenêtre), `ctxRead` (dont relus du cache), `cacheUntil` (fin du cache, secondes depuis 1970). Tous facultatifs : l'écran affiche « — » quand ils manquent. **(jalon 3)** `current?` : session mise en avant `{ project, state, since, actions, history[] { ts, text }, files[] { name, add, del }, plan[] { text, status }, action? }` ; `silent?` : les demandes d'autorisation et les questions restent dans le terminal. `done?[] { project, at, text?, error? }` : réponses de Claude pas encore vues, la plus récente d'abord ; `text` est le début de la réponse, sans mise en forme. Elles s'effacent quand on a ouvert `dev/session` puis quitté DEV, ou quand la session repart.

### `perm`

`id, project, tool, summary, expires` (secondes depuis 1970), ou `null` une fois résolue. **(ajout)** `risk` (`low`, `mid`, `high`), `impact[]` (phrases d'impact), `cmd?` (commande ou chemin, en entier jusqu'à 2000 caractères, coupure signalée au-delà), `accepted?[] { text, count }` (déjà accepté dans la session), `open?` (vue « Détail »), `q` (nombre de demandes dans la file, celle-ci comprise). Une seule carte à la fois.

### `ask` (ajout)

Une question de Claude (outil `AskUserQuestion`), ou `null` : `{ id, project, question, options[] { label, desc? }, i, n, expires, q, header?, terminal? }`. `i` et `n` : place de la question dans la série posée d'un coup ; `id` change à chaque question. `q` : demandes dans la file, partagée avec `perm`. `terminal` : plusieurs choix possibles, on ne peut répondre que dans le terminal. Le terminal reste utilisable en même temps : la première réponse gagne.

### `err` (ajout)

`{ code, msg? }`, `code` parmi `auth`, `proto`. Suivi de la fermeture de la liaison.

## Messages de l'écran vers l'agent

### `hello`

`{ fw, proto, kind, token? }` : version du firmware ou de l'application, version du protocole, `kind` parmi `web`, `firmware`, `sim`, jeton de session (TCP et WebSocket).

### `key`

`{ n, long? }` : touche `n` (1 à 4), appui long. Plus de champ `module` : l'agent sait quel écran est affiché.

### `enc` et `click` (modifiés)

- `enc { delta, hold }` : `delta` crans (positif = vers le bas ou la droite), `hold` à vrai pour « maintenir + tourner ». Le balayage gauche/droite de l'application web envoie `enc` avec `delta` ±1.
- `click {}` : clic de la molette (verrouille ou déverrouille l'AUTO).

### `perm.answer`

`{ id, decision }`, `decision` parmi `allow` et `deny`. Seul un appui volontaire sur la touche « Autoriser » produit `allow`.

### `ask.answer` (ajout)

`{ id, n }` : l'option `n` (1 à 4) de la question `id`. Ignoré si la question affichée a changé entre-temps. Ne vaut jamais accord pour une autorisation.

### `media.seek` (ajout)

`{ pos }` : aller à `pos` secondes dans le morceau.

### `media.source` (ajout)

`{ i }` : suivre le lecteur `sources[i]`.

### `goto` (ajout, débogage)

`{ mode, screen }` : afficher directement un écran (panneau « Modes » de l'application web).

### `wake` (ajout)

`{}` : tout contact avec l'écran pendant la veille. L'agent renvoie `power { on: true }`.

## Les deux sens

`ping` / `pong` : `{ ts }` (millisecondes), toutes les 5 s.
