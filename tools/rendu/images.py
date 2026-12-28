"""Met les captures et le rendu au format de la page : python images.py <captures> <rendu.png>"""
import sys
from pathlib import Path

from PIL import Image

src, img = Path(sys.argv[1]), Path(__file__).resolve().parents[2] / 'site/img'
for f in src.glob('*.png'):
    if f.stem in ('telephone', 'home-agenda', 'home-tasks'):  # pas montrés dans la page
        continue
    name = f.stem if f.stem.startswith('extrait-') else f'ecran-{f.stem}'
    Image.open(f).convert('RGB').save(img / f'{name}.webp', quality=82, method=6)
if len(sys.argv) > 2:
    r = Image.open(sys.argv[2])
    r.crop(r.getchannel('A').getbbox()).save(img / 'bureau.webp', quality=86, method=6)
