"""Les visages de Clicky pour la figurine de la scène : site/img/visages.png, une bande d'images de 61 × 44.

Affiche la table des animations, à coller dans site/index.html (const VISAGES).
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
SPRITES = ROOT / 'firmware/assets/sprites'
anims = json.loads((SPRITES / 'manifest.json').read_text())['animations']
faces, table = [], {}
for name, a in anims.items():
    if name.startswith('press'):
        continue
    line = table[name] = []
    for f, ms in zip(a['frames'], a['durations_ms']):
        px = np.array(Image.open(SPRITES / f'png/frames/{f}.png').convert('RGB'))[27:71, 34:95].copy()
        px[((px == 64) | (px == 192)).all(axis=2)] = 0  # ni cadre, ni micro, ni manette sur la vitre
        if name in ('mode_discord', 'mode_game'):
            px[39:, :24 if name == 'mode_discord' else 61] = 0
        i = next((i for i, g in enumerate(faces) if (g == px).all()), None)
        if i is None:
            i = len(faces)
            faces.append(px)
        if line and line[-1][0] == i:
            line[-1][1] += ms
        else:
            line.append([i, ms])
Image.fromarray(np.concatenate(faces, axis=1)).quantize(8).save(ROOT / 'site/img/visages.png', optimize=True)
print(json.dumps(table, separators=(',', ':')))
