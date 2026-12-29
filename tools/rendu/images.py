"""Met les captures et les rendus au format de la page : python images.py <captures> <bureau-nuit.png> <bureau-jour.png>

Les poses de la figurine, rendues à côté de chaque scène, sont rangées sur une planche : site/img/tenues-*.webp.
Affiche les repères à coller dans site/index.html (const REPERES) : coins des écrans, et case de chaque pose.
"""
import json
import sys
from pathlib import Path

from PIL import Image

src, img = Path(sys.argv[1]), Path(__file__).resolve().parents[2] / 'site/img'
for f in src.glob('*.png'):
    if f.stem in ('home-agenda', 'home-tasks'):  # pas montrés dans la page
        continue
    name = f.stem if f.stem.startswith('extrait-') else f'ecran-{f.stem}'
    Image.open(f).convert('RGB').save(img / f'{name}.webp', quality=82, method=6)
COLS = 6
for f in map(Path, sys.argv[2:]):
    Image.open(f).convert('RGB').save(img / f'{f.stem}.webp', quality=86, method=6)
    theme = f.stem.removeprefix('bureau-')
    marks = json.loads(f.with_name('reperes.json').read_text())
    _, _, w, h = marks['cadre']
    sheet = Image.new('RGB', (COLS * w, -(-len(marks['poses']) // COLS) * h))
    poses, visage = {}, marks['poses'][0][2]
    for i, (name, k, quad) in enumerate(marks['poses']):
        sheet.paste(Image.open(f.parent / f'tenues-{theme}' / f'{name}-{k}.png').convert('RGB'), (i % COLS * w, i // COLS * h))
        # Le numéro de la case, et la place du visage s'il a bougé.
        poses.setdefault(name, []).append([i] if quad == visage else [i, quad])
    sheet.save(img / f'tenues-{theme}.webp', quality=80, method=6)
if len(sys.argv) > 2:
    print(json.dumps({'telephone': marks['telephone'], 'ecran': marks['ecran'], 'visage': visage, 'cadre': marks['cadre'], 'poses': poses}, separators=(',', ':')))
