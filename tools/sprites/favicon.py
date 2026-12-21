"""Le favicon : l'icône de l'application (Clicky et sa tasse), recadrée au plus près pour rester lisible dans un onglet.

    python -B tools/sprites/favicon.py      lit web/public/icon-512.png, écrit web/public/favicon.png
"""
from pathlib import Path

from PIL import Image, ImageDraw

public = Path(__file__).parents[2] / "web/public"
icon = Image.open(public / "icon-512.png").convert("RGB")
left, top, right, bottom = icon.convert("L").point(lambda v: 255 if v > 24 else 0).getbbox()
side = round(max(right - left, bottom - top) * 1.06)
x, y = (left + right - side) // 2, (top + bottom - side) // 2
tile = icon.crop((x, y, x + side, y + side)).convert("RGBA")
mask = Image.new("L", tile.size, 0)
ImageDraw.Draw(mask).rounded_rectangle((0, 0, side - 1, side - 1), side // 7, fill=255)
tile.putalpha(mask)
tile.resize((96, 96), Image.LANCZOS).save(public / "favicon.png", optimize=True)
