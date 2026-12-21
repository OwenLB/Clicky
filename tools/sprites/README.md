# Sprites de Clicky

`generate.py` dessine Clicky à partir de formes (ellipses, rectangles arrondis, segments), applique la tenue de chaque mode et produit toutes les animations. C'est la seule source de vérité des sprites : on modifie le script, jamais les PNG ou les `.c` à la main.

```bash
pip install numpy pillow
python3 generate.py --out ../../firmware/assets/sprites --contact /tmp/planche.png
```

## Sorties

| Dossier | Contenu |
| --- | --- |
| `svg/` | un SVG animé par animation : vectoriel, autonome, se joue seul dans un navigateur (phase 1) |
| `png/` | une planche horizontale par animation (128 px de haut), PNG indexé, index 0 transparent |
| `png/frames/` | une image par frame unique (les frames identiques sont dédoublonnées) |
| `preview/` | GIF ×2 sur fond noir, pour vérifier le rythme |
| `lvgl/` | `clicky_sprites.h`, `clicky_anims.c` (tables d'animation) et un `.c` par animation : images `LV_COLOR_FORMAT_I4` pour LVGL 9 |
| `manifest.json` | palette, frames de chaque animation (référence vers une image unique), durées en ms, boucle ou non |

Format LVGL : palette de 16 couleurs ARGB8888 (ordre B, G, R, A en mémoire) puis 4 bits par pixel, pixel de gauche dans les bits de poids fort, `stride = 64`. Environ 8 Ko par image, 838 Ko pour les 104 images uniques.

## Lire une animation sans rien recompiler

- **Navigateur** : `<img src="svg/idle.svg">` suffit, l'animation tourne seule (CSS en paliers). Les animations sans boucle (`press_*`, `celebrate`) se jouent une fois et restent sur la dernière image : recharge le SVG pour les rejouer.
- **N'importe quel langage** : lis `manifest.json`, puis affiche `png/frames/<id>.png` pour chaque `frames[i]` pendant `durations_ms[i]` millisecondes.
- **LVGL** : `clicky_anim_t` donne directement les images et les durées.

## Animations

| Nom | Images | Cadence | Boucle | Usage |
| --- | --- | --- | --- | --- |
| `idle` | 8 | 170 ms | oui | repos sans tenue |
| `think` | 6 | 260 ms | oui | Claude travaille |
| `alert` | 10 | 90 ms | oui | autorisation en attente |
| `celebrate` | 12 | 85 ms | non (3 s puis retour) | tâche terminée, victoire, Pomodoro fini |
| `press` | 14 | 55 ms | non | appui sur une touche, sans tenue |
| `mode_break`, `press_break` | 8 et 7 | 170 ms | oui / non | pause de DEEP WORK : bandeau et tasse |
| `mode_ready`, `press_ready` | 8 et 7 | 170 ms | oui / non | DEEP WORK à l'arrêt : bandeau, visage détendu |
| `mode_chill`, `press_chill` | 8 et 7 | 200 ms | oui / non | MUSIQUE sans lecture : casque, visage normal |
| `mode_mute`, `press_mute` | 8 et 7 | 110 ms | oui / non | DISCORD micro coupé : bouche fermée, les ondes continuent |
| `mode_deaf`, `press_deaf` | 8 et 7 | 200 ms | oui / non | DISCORD en sourdine ou hors salon : bouche fermée, pas d'ondes |
| `sleep` | 4 | 480 ms | oui | veille |
| `mode_home` … `mode_pc` | 6 à 8 | 85 à 220 ms | oui | animation de chaque mode, avec sa tenue |
| `press_home` … `press_pc` | 7 | 55 ms + 440 ms | non | appui sur une touche, avec la tenue du mode |

Palette (index) : 0 transparent, 1 noir `#000000`, 2 crème `#F0E8D8`, 3 orange `#F87830`, 4 gris clair `#C0C0C0`, 5 gris foncé `#404040`, 6 vert `#48DC80`, 7 rouge `#F84848`. Toutes ces valeurs tombent juste en RGB565.

## Ajouter une tenue ou une animation

1. Ajouter les formes de l'accessoire (masques numpy) près de `MODES`.
2. Écrire une fonction `mode_x(i)` qui renvoie `(spec, p, dy, overlay)` pour la frame `i` : `p` écrase (positif) ou étire (négatif) le corps, `dy` le décale verticalement, `overlay` dessine les effets par-dessus.
3. L'ajouter dans `MODES`, relancer le script, vérifier le GIF dans `preview/`.
