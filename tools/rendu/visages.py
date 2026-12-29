"""Les visages de Clicky pour la figurine de la scène : site/img/visages.png, une bande d'images de 61 × 44.

Le générateur des sprites les dessine sans accessoire ni sautillement : tenues et sauts sont dans la 3D (scene.py).
Affiche la table des animations, à coller dans site/index.html (const VISAGES).
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/sprites'))
sys.dont_write_bytecode = True
import generate as g  # noqa: E402

nu = g.clicky
g.clicky = lambda face=None, **_: nu(face=face)
g.headband = lambda w: ([], [])

anims = {name: (ms, [spec for spec, *_ in g.base_anim(frames)]) for name, (ms, frames) in g.BASE.items() if name != 'press'}
anims |= {f'mode_{name}': (ms, [fn(i)[0] for i in range(n)]) for name, (ms, n, fn) in g.MODES.items()}
faces, table = [], {}
for name, (ms, specs) in anims.items():
    line = table[name] = []
    for spec in specs:
        px = np.array([c[:3] for c in g.PALETTE], np.uint8)[g.compose(spec)][27:71, 34:95].copy()
        px[(px == 64).all(axis=2)] = 0  # ni cadre ni trame sur la vitre
        if name in ('mode_deep', 'mode_ready', 'mode_break'):
            px[:10] = 0  # le reflet serait devant le bandeau
        i = next((i for i, f in enumerate(faces) if (f == px).all()), None)
        if i is None:
            i = len(faces)
            faces.append(px)
        if line and line[-1][0] == i:
            line[-1][1] += ms
        else:
            line.append([i, ms])
Image.fromarray(np.concatenate(faces, axis=1)).quantize(8).save(ROOT / 'site/img/visages.png', optimize=True)
print(json.dumps(table, separators=(',', ':')))
