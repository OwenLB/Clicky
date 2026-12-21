"""Le favicon : la tête de Clicky en touche de clavier, dessinée pour 16 x 16 (l'icône de l'écran d'accueil, elle, le montre en entier).

    python -B tools/sprites/favicon.py      écrit web/public/favicon.png (x4, net à 16, 32 et 64 px)
"""
from pathlib import Path

from PIL import Image

COLORS = {".": (0, 0, 0, 0), "K": (0, 0, 0, 255), "C": (0xF0, 0xE8, 0xD8, 255), "O": (0xFF, 0x7A, 0x2F, 255)}
GRID = """
..CCCCCCCCCCCC..
.CKKKKKKKKKKKKC.
CKKKKKKKKKKKKKKC
CKKKCCKKKKCCKKKC
CKKCCKCKKCCKCKKC
CKKCKKCKKCKKCKKC
CKKCKKCKKCKKCKKC
CKKKCCKKKKCCKKKC
CKKKKKKKKKKKKKKC
CKOOKKCKKCKKOOKC
CKKKKKKCCKKKKKKC
CKKKKKKKKKKKKKKC
COOOOOOOOOOOOOOC
COOOOOOOOOOOOOOC
.COOOOOOOOOOOOC.
..CCCCCCCCCCCC..
""".split()

assert len(GRID) == 16 and all(len(row) == 16 for row in GRID)
image = Image.new("RGBA", (16, 16))
image.putdata([COLORS[c] for row in GRID for c in row])
image.resize((64, 64), Image.NEAREST).save(Path(__file__).parents[2] / "web/public/favicon.png", optimize=True)
