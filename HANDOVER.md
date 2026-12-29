# Passation — Desktop buddy « Clicky »

À lire en entier avant toute action. Ce dossier contient tout ce qui a été décidé avec Owen pendant la phase de conception : cahier des charges, maquettes validées, sprites générés et liste du matériel. Ta mission est de construire le logiciel, jalon par jalon, en restant fidèle à ce qui est écrit ici.

## Le projet en bref

Un écran compagnon posé à côté du PC fixe Windows d'Owen (Ryzen 5 7600, RX 7800 XT, 32 Go). Il affiche une mascotte en pixel art, **Clicky** (une touche de clavier), et sept modes : HOME, DEEP WORK, DEV (Claude Code), DISCORD, JEU (League of Legends), MUSIQUE et PC. Tout tourne en local.

**Deux phases, à garder toutes les deux en tête à chaque décision :**

1. **Phase 1, maintenant** : une application web (PWA) plein écran sur l'iPhone 15 Pro d'Owen, en paysage, reliée à l'agent en WebSocket chiffré sur le réseau local. Les touches sont les keycaps touchables de l'écran, on change d'écran en balayant ou avec la barre des modules à droite.
2. **Phase 2, l'objectif final** : l'objet physique sur l'écran CrowPanel 7", avec un firmware LVGL.

Même agent, même protocole, même mise en page logique de 800 × 480, mêmes sprites. Voir la section « Phase 1 : application web sur iPhone » du cahier des charges.

| Brique | Techno | Rôle |
| --- | --- | --- |
| `agent/` | C# .NET 10, API minimale ASP.NET Core | collecte tout sur le PC, reçoit les hooks Claude Code, pilote l'écran (série, TCP ou WebSocket) |
| `web/` | TypeScript, PWA (choix du framework à proposer à Owen ; il connaît Vue) | phase 1 : l'interface sur l'iPhone |
| `firmware/` | C++, PlatformIO, Arduino, LovyanGFX + LVGL 9 | affiche l'interface sur le CrowPanel 7" (ESP32-S3), lit touches, molette, pastille |
| `firmware/` env `simulator` | LVGL + SDL2 sur PC | remplace l'écran tant que le matériel n'est pas arrivé |
| `mac-bridge/` | Swift, EventKit | expose les Rappels iCloud en HTTP local (le MacBook d'Owen) |
| `tools/sprites/` | Python (numpy, Pillow) | génère tous les sprites de Clicky |
| `enclosure/` | OpenSCAD | boîtier imprimé sur Bambu Lab A1 (plus tard) |

Owen est développeur fullstack (Vue/Spring Boot, a fait du Blazor/.NET et de l'Angular). Il n'a jamais fait d'électronique : explique tout ce qui touche au matériel. Il parle français : réponds-lui en français.

## Contenu de ce dossier

```
HANDOVER.md                     ce fichier
docs/cahier-des-charges.md      la spécification complète (source de vérité)
docs/maquettes/ecrans.html      les 10 écrans validés, à l'échelle 1:1 (ouvrir dans un navigateur)
docs/maquettes/animations.html  aperçu de toutes les animations de Clicky
tools/sprites/generate.py       générateur des sprites (+ README.md)
firmware/assets/sprites/        sprites déjà générés : SVG animés, PNG, GIF, LVGL (.c/.h), manifest.json
```

Copie ce contenu à la racine du dépôt `desktop-buddy/` en respectant ces chemins.

## État au 21 décembre 2026

**Validé (ne pas remettre en question sans Owen)**

- Le cahier des charges complet, dont l'arborescence, le protocole agent ↔ écran, les hooks Claude Code, les jalons et les critères d'acceptation.
- La direction artistique : fond noir, gris neutres, texte crème, accent orange unique, aucun dégradé, cartes à coins en escalier, touches dessinées en keycaps, barres en carrés de pixels, indicateur d'écran en capsule.
- Les 15 écrans (7 modes, plusieurs écrans par mode) et la navigation à la molette.
- Clicky, ses 7 tenues, ses 6 animations de base et ses 7 animations de mode. Les sprites sont générés.

**Pas encore fait**

- Le firmware. L'agent, l'application web et les sept modules sont faits (jalons 0 à 5) ; League of Legends et le mode AUTO restent à éprouver en conditions réelles.
- Le matériel n'est pas commandé. Option retenue : la version économique (écran CrowPanel + mini clavier USB « 6 touches + molette » branché sur le PC, voir la section Matériel). Le mini clavier envoie F13 à F24 que l'agent capte : il sert aussi en phase 1.
- Le schéma « Produit fini » du cahier des charges montre encore l'ancienne direction artistique : les maquettes `docs/maquettes/ecrans.html` font foi.

## Règles à respecter absolument

1. **Aucune validation automatique** d'une autorisation Claude Code. Seul un appui volontaire sur la touche « Autoriser » répond `allow`. Sans réponse avant le délai, la demande retourne au terminal. De même, une question de Claude (`AskUserQuestion`) ne reçoit que l'option choisie par un appui volontaire ; répondre à une question n'accorde jamais une autorisation.
2. **Ne modifie jamais `~/.claude/settings.json`** ni aucune config globale d'Owen. Pour les hooks et la barre de statut, fournis le bloc à coller et laisse-le faire.
3. **Réseau** : les hooks Claude Code restent sur `127.0.0.1:7891` avec l'en-tête `X-Buddy-Token`. Le seul point ouvert au réseau local est le serveur de l'application web et son WebSocket (port 7893) : HTTPS obligatoire (mkcert ou Tailscale), appairage par QR code avec jeton, pare-feu Windows limité au profil « Privé ».
4. **Secrets** : le mot de passe d'application iCloud et tout jeton vont dans le Gestionnaire d'identification Windows, jamais dans le dépôt ni dans un fichier de config versionné.
5. **League of Legends** : uniquement l'API Live Client Data officielle (`https://127.0.0.1:2999/liveclientdata/allgamedata`) et seulement les données du joueur et de son équipe. Pas de minuteurs de sorts ou d'ultimes ennemis, pas de conseils en partie, pas de lecture mémoire. Exception décidée par Owen : la champ select est lue dans l'API locale du client League (LCU), en lecture seule et sans pseudos.
6. **Discord** : l'API RPC locale demande une approbation de Discord. Prévois le plan B (raccourcis clavier globaux) dès le début.
7. **Avant chaque jalon**, propose un plan court à Owen et attends son accord. Fais de petits commits lisibles.

## Ordre de travail

Suis les jalons du cahier des charges (section Jalons), qui commencent par la phase web :

1. **Jalon 0, socle** : monorepo, `docs/PROTOCOL.md`, types C# et TypeScript, sprites déjà fournis.
2. **Jalon 1, agent** : API minimale, jeton, transports WebSocket (téléphone) et TCP (simulateur), module matériel avec LibreHardwareMonitorLib, commande qui liste toutes les sondes (Owen la lancera avec et sans droits admin, notamment pour la vitesse des ventilateurs sur sa carte mère Gigabyte B650 Eagle AX).
3. **Jalon 2, application web** : reproduis `docs/maquettes/ecrans.html` (mêmes couleurs, mêmes positions sur la toile logique de 800 × 480, mise à l'échelle en paysage), navigation tactile, molette virtuelle, Clicky avec les SVG animés. Puis HOME et DEEP WORK.
4. Jalons 3 à 5 (DEV, PC/MUSIQUE/JEU, DISCORD) sur l'application web.
5. Jalon 6 : le firmware LVGL reproduit la même interface sur le CrowPanel ; jalon 7 : finitions et boîtier.

Pour que la phase 2 reste simple : garde la logique (état, modes, écrans, navigation, règles AUTO) dans l'agent et dans des données (JSON), et l'application web comme une couche d'affichage qui ne fait que dessiner ce qu'elle reçoit et renvoyer les appuis. Le firmware fera exactement la même chose.

## Repères pour l'interface (firmware)

Constantes à reprendre telles quelles, par exemple dans `firmware/src/ui/theme.h` :

| Jeton | Valeur | Usage |
| --- | --- | --- |
| `COL_BG` | `0x000000` | fond |
| `COL_SURFACE` | `0x101010` | intérieur des cartes et des puces |
| `COL_BORDER` | `0x282828` | bord des cartes (2 px) |
| `COL_DIM` | `0x484848` | libellés discrets, indicateur inactif |
| `COL_TEXT2` | `0xA0A0A0` | libellés, unités |
| `COL_TEXT` | `0xF0E8D8` | texte principal |
| `COL_ACCENT` | `0xF87830` | accent orange unique |
| `COL_OK` / `COL_ERR` | `0x48DC80` / `0xF84848` | barre de statut et pastille uniquement |
| keycap | contour `0x404040`, dessus `0x202020`, tranche `0x141414` (6 px) | touches à l'écran |
| keycap principale | contour `0xF87830`, dessus `0x281810`, tranche `0x783010` | action principale |

- Mise en page : bandeau de 50 px ; colonne Clicky de 200 px (320 px sur HOME) avec Clicky centré dans l'espace libre, sans légende ; zone de données de 566 px de large de y = 56 à y = 404 ; rangée de touches de 62 px en bas (4 touches + case « maintenir + tourner »).
- Coins en escalier : deux marches de 3 px. En LVGL, utilise un rayon de 0 et dessine les marches (masque ou petits rectangles), pas un rayon arrondi.
- Polices : Inter (libellés) et JetBrains Mono (chiffres, code), converties en 4 bits avec `lv_font_conv`, sous-ensemble latin + symboles utilisés (`✓ ✕ ► ◄ ▲ ▼ ▌ ■ ☾ ↗ ° −`).
- Clicky est affiché pixel pour pixel (128 × 128), sans mise à l'échelle ni lissage.

## Intégrer les sprites

Le générateur `tools/sprites/generate.py` est la source mathématique de Clicky : il le construit à partir de formes (ellipses, rectangles arrondis, segments) et calcule chaque image. Il produit trois sorties équivalentes :

- **`svg/<animation>.svg`** (phase 1) : un SVG vectoriel animé par animation, autonome. Il se joue tout seul dans un `<img>` ou en ligne, net à toutes les tailles. Pour piloter l'animation en JavaScript (la rejouer, la mettre en pause), insère le SVG dans la page et utilise `document.getAnimations()`, ou affiche les images une par une avec `manifest.json`.
- **`png/` + `manifest.json`** : planches et images uniques, avec la liste des images et la durée de chacune. Pour jouer une animation, il suffit de parcourir `animations[nom].frames` en attendant `durations_ms[i]`.
- **`lvgl/`** (phase 2) : `clicky_sprites.h` déclare chaque image (`lv_image_dsc_t`, `LV_COLOR_FORMAT_I4`) et chaque animation (`clicky_anim_t` : images, durées en ms, nombre, boucle). Joue-les avec un `lv_image` et un `lv_timer`.

Correspondance état → animation : voir la section Firmware du cahier des charges (tableau « Situation / Animation / Barre de statut »). `press_<mode>` se joue à chaque appui ; `celebrate` dure 3 s puis revient à l'animation du mode. Pour toute retouche de Clicky, modifie `generate.py` et régénère : ne touche jamais aux fichiers générés à la main.

## Points à vérifier tôt (et à signaler à Owen)

- Tension des ports HY2.0 du CrowPanel : l'encodeur M5Stack attend 5 V.
- Adresses I2C : NeoKey 0x30, encodeur 0x40, tactile GT911 (0x5D ou 0x14). Fais un scan I2C dès le jalon 3.
- Pilotage du rétroéclairage de l'écran (veille).
- Réponse vide du hook `PermissionRequest` : vérifier qu'elle renvoie bien la demande au terminal.
- Barre de statut de Claude Code : `rate_limits` n'existe que pour Pro/Max, après la première réponse, et a disparu du JSON dans certaines versions. Tous les champs sont facultatifs.
- File d'attente musicale : l'API média de Windows ne la donne pas. L'écran MUSIQUE · À suivre demande l'API Web de Spotify ; sinon on le retire.
- Le MacBook doit rester allumé pour le pont des Rappels : question encore ouverte avec Owen.
- Phase 1 : maintien de l'écran allumé (Screen Wake Lock) et verrouillage en paysage dans une application web installée sur iOS ; certificat HTTPS de confiance sur l'iPhone.

## Prompt de démarrage

Owen collera ce message pour lancer la première session :

```text
Lis HANDOVER.md puis docs/cahier-des-charges.md en entier, et ouvre
docs/maquettes/ecrans.html pour voir l'interface validée.
On commence par la phase 1 : l'application web sur mon iPhone 15 Pro.
Je n'ai pas encore le matériel. Attaque les jalons 0 et 1, en gardant la
phase 2 (CrowPanel) en tête : même protocole, même mise en page, mêmes sprites.
Propose-moi un plan court (fichiers créés, dépendances, commandes à lancer)
et attends mon accord avant d'écrire du code. Réponds en français.
```
