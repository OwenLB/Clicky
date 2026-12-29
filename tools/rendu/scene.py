"""La scène 3D de la page de présentation : le téléphone sur son support, le clavier, l'écran du PC et la figurine Clicky.

    python scene.py sortie.png [nuit|jour] [largeur] [échantillons] [poses]

Après la scène entière, chaque pose de la figurine est rendue seule, dans son cadre, à côté de la sortie
(dossier tenues-nuit ou tenues-jour). « poses » n'en garde que quelques-unes : home-0,music-1. Sans la scène entière.

L'écran du téléphone et le visage de la figurine sont éteints : la page les allume en HTML, projetés
dans la perspective. Leurs coins, en pixels de l'image, sont écrits dans reperes.json, à côté de la sortie.
Une unité = un centimètre, et tout est aux vraies dimensions : c'est la caméra qui se rapproche.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from bpy_extras.object_utils import world_to_camera_view
import numpy as np
from fontTools.ttLib import TTFont
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(sys.argv[1]).resolve()
OUT.parent.mkdir(parents=True, exist_ok=True)
THEME = sys.argv[2] if len(sys.argv) > 2 else 'nuit'
WIDTH = int(sys.argv[3]) if len(sys.argv) > 3 else 2000
SAMPLES = int(sys.argv[4]) if len(sys.argv) > 4 else 48
ONLY = sys.argv[5].split(',') if len(sys.argv) > 5 else None
RATIO = 0.54
ORANGE, CREAM = '#FF7A2F', '#F0E8D8'
C = {
    'nuit': dict(desk='#1B1917', wall='#0E0D0C', cap=CREAM, mod='#4A4642', case='#24211F', ink='#3A3632', ink_mod=CREAM, world=0.16, key=1.0, rim=1.0, screen=0.9),
    'jour': dict(desk='#E6DAC4', wall='#EFE6D6', cap='#3A3633', mod=CREAM, case='#211F1D', ink='#D8CFBF', ink_mod='#3A3632', world=0.5, key=0.8, rim=0.5, screen=0.8),
}[THEME]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def lin(h):
    """#RRGGBB vers la couleur linéaire attendue par Blender."""
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c] + [1]


_mats = {}


def mat(color, rough=0.5, metal=0.0, coat=0.0):
    key = (color, rough, metal, coat)
    if key not in _mats:
        m = _mats[key] = bpy.data.materials.new(color)
        m.use_nodes = True
        b = m.node_tree.nodes['Principled BSDF']
        for k, v in (('Base Color', lin(color)), ('Roughness', rough), ('Metallic', metal), ('Coat Weight', coat), ('Coat Roughness', 0.15)):
            b.inputs[k].default_value = v
    return _mats[key]


def lit(path, strength):
    """Un écran allumé, sous un verre."""
    m = bpy.data.materials.new(Path(path).name)
    m.use_nodes = True
    n, b = m.node_tree.nodes, m.node_tree.nodes['Principled BSDF']
    t = n.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(str(path))
    b.inputs['Base Color'].default_value = (0, 0, 0, 1)
    b.inputs['Roughness'].default_value = 0.22
    b.inputs['Specular IOR Level'].default_value = 0.25
    m.node_tree.links.new(t.outputs['Color'], b.inputs['Emission Color'])
    b.inputs['Emission Strength'].default_value = strength
    return m


def mesh(name, verts, faces, mats, idx=None, at=None, bevel=0.0, seg=4, smooth=True, angle=35):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for m in mats:
        me.materials.append(m)
    if idx:
        me.polygons.foreach_set('material_index', idx)
    me.polygons.foreach_set('use_smooth', [smooth] * len(me.polygons))
    me.update()
    o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o)
    if at is not None:
        o.matrix_world = at
    if bevel:
        b = o.modifiers.new('bords', 'BEVEL')
        b.width, b.segments, b.limit_method, b.angle_limit = bevel, seg, 'ANGLE', math.radians(angle)
        o.modifiers.new('normales', 'WEIGHTED_NORMAL').keep_sharp = True
    return o


def prism(name, pts, z0, z1, mats, at=None, bevel=0.0, seg=4):
    """Un contour en (x, y) extrudé en z."""
    n = len(pts)
    v = [(x, y, z0) for x, y in pts] + [(x, y, z1) for x, y in pts]
    f = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    return mesh(name, v, f, mats, [0, 0] + [len(mats) - 1] * n, at, bevel, seg)


def rounded(w, h, r, k=8, cx=0.0, cy=0.0):
    out = []
    for x, y, a in ((w / 2 - r, h / 2 - r, 0), (r - w / 2, h / 2 - r, 90), (r - w / 2, r - h / 2, 180), (w / 2 - r, r - h / 2, 270)):
        out += [(cx + x + r * math.cos(math.radians(a + 90 * i / k)), cy + y + r * math.sin(math.radians(a + 90 * i / k))) for i in range(k + 1)]
    return out


def loft(name, rings, mats, at=None, cap=True):
    """Une peau tendue entre des contours de même longueur, chacun en (x, y, z)."""
    n = len(rings[0])
    f = [(a * n + i, a * n + (i + 1) % n, (a + 1) * n + (i + 1) % n, (a + 1) * n + i) for a in range(len(rings) - 1) for i in range(n)]
    if cap:
        f += [tuple(range(n - 1, -1, -1)), tuple((len(rings) - 1) * n + i for i in range(n))]
    return mesh(name, [p for r in rings for p in r], f, mats, at=at)


def panel(name, w, h, r, material, at, z=0.0):
    pts = rounded(w, h, r, 12)
    o = mesh(name, [(x, y, z) for x, y in pts], [tuple(range(len(pts)))], [material], at=at, smooth=False)
    uv = o.data.uv_layers.new()
    for l in o.data.loops:
        x, y = pts[l.vertex_index]
        uv.data[l.index].uv = (x / w + 0.5, y / h + 0.5)
    return o


def place(x, y, z=0.0, yaw=0.0, tilt=0.0):
    return Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(tilt), 4, 'X')


# ── Le bureau ─────────────────────────────────────────────────────────────
mesh('bureau', [(-200, -120, 0), (200, -120, 0), (200, 60, 0), (-200, 60, 0)], [(0, 1, 2, 3)], [mat(C['desk'], 0.42)], smooth=False)
mesh('mur', [(-300, 60, -20), (300, 60, -20), (300, 60, 200), (-300, 60, 200)], [(3, 2, 1, 0)], [mat(C['wall'], 0.9)], smooth=False)

# ── Le clavier : 65 %, pas de 19,05 mm, AZERTY ────────────────────────────
ttf = OUT.with_name('inter.ttf')
f = TTFont(ROOT / 'site/fonts/inter-latin-wght-normal.woff2')
f.flavor = None
f.save(ttf)
FONT = bpy.data.fonts.load(str(ttf))
U = 1.905
ROWS = [
    [('esc', 1, 'o')] + [(c, 1, '') for c in '&é"\'(-è_çà)='] + [('retour', 2, 'm')],
    [('tab', 1.5, 'm')] + [(c, 1, '') for c in 'AZERTYUIOP^$'] + [('', 1.5, 'm')],
    [('maj', 1.75, 'm')] + [(c, 1, '') for c in 'QSDFGHJKLMù'] + [('entrée', 2.25, 'o')],
    [('maj', 2.25, 'm')] + [(c, 1, '') for c in 'WXCVBN,;:!'] + [('maj', 2.75, 'm')],
    [('ctrl', 1.25, 'm'), ('win', 1.25, 'm'), ('alt', 1.25, 'm'), ('', 6.25, ''), ('alt', 1.25, 'm'), ('fn', 1.25, 'm'), ('', 1.25, 'm'), ('ctrl', 1.25, 'm')],
]
KW, KH = 15 * U, 5 * U
board = place(-18.9, -1.6, 0, 5, 5)
prism('boitier', rounded(KW + 1.3, KH + 1.3, 0.7), 0.35, 1.75, [mat(C['case'], 0.38, 0.6)], board, 0.16, 5)


def keycap(cx, cy, w, d, z0, h, lean, color):
    """Une touche sculptée : flancs inclinés, dessus creusé en cylindre."""
    rings = []
    for t in (0, 0.06, 0.45, 0.8, 0.93, 0.985, 1.0):
        inset = 0.02 + 0.27 * t ** 1.25 + (0.05 if t == 0.985 else 0.11 if t == 1.0 else 0)
        z = z0 + h * (t if t < 0.98 else 0.975 if t == 0.985 else 1.0) - (0.02 if t == 1.0 else 0)
        rings.append((inset, 0.10 + 0.22 * t, z))
    loops = []
    top = None
    for inset, r, z in rings:
        ww, dd = w - 2 * inset, d - 2 * inset
        lp = [(x, y + 0.06 * (z - z0), z + lean * y) for x, y in rounded(ww, dd, min(r, dd / 2 - 0.01), 6)]
        loops.append(lp)
        top = (ww, dd, r, z)
    ww, dd, r, z = top
    for s in (0.94, 0.8, 0.55, 0.25, 0.02):
        k = 1 - s * s
        loops.append([(x * (1 - (1 - s) * min(1, dd / ww)) if ww > dd * 1.2 else x * s, y * s + 0.06 * (z - z0), z + lean * y * s - 0.085 * k) for x, y in rounded(ww, dd, min(r, dd / 2 - 0.01), 6)])
    loft('touche', [[(cx + x, cy + y, zz) for x, y, zz in lp] for lp in loops], [mat(color, 0.46)], board)
    return z - 0.085


for r, row in enumerate(ROWS):
    x = -KW / 2
    for label, u, kind in row:
        w, d = u * U - 0.09, U - 0.09
        cx, cy = x + u * U / 2, KH / 2 - (r + 0.5) * U
        x += u * U
        color = {'o': ORANGE, 'm': C['mod'], '': C['cap']}[kind]
        z = keycap(cx, cy, w, d, 1.62, [1.02, 0.92, 0.84, 0.88, 0.88][r], [-0.10, -0.05, 0.0, 0.06, 0.06][r], color)
        if label:
            t = bpy.data.curves.new('lettre', 'FONT')
            t.body, t.font, t.size, t.align_x, t.align_y = label, FONT, 0.62 if len(label) == 1 else 0.36, 'CENTER', 'CENTER'
            t.offset = 0.008
            t.materials.append(mat({'o': '#3A1503', 'm': C['ink_mod'], '': C['ink']}[kind], 0.6))
            o = bpy.data.objects.new('lettre', t)
            o.matrix_world = board @ Matrix.Translation((cx, cy + 0.06, z + 0.012))
            scene.collection.objects.link(o)

# ── L'écran du PC, 27 pouces, flou derrière ───────────────────────────────
code = Image.new('RGB', (480, 270), '#0D0C0B')
g = ImageDraw.Draw(code)
rng = np.random.default_rng(7)
for i, left in [(i, left) for i in range(27) for left in (14, 190, 340)]:  # trois colonnes, comme un éditeur partagé
    x = left + 10 * int(rng.integers(0, 3))
    if rng.random() < 0.12:
        continue
    for _ in range(int(rng.integers(1, 4))):
        n = int(rng.integers(12, 40))
        g.rectangle((x, 6 + i * 10, x + n, 11 + i * 10), fill=str(rng.choice(['#FF7A2F', '#CFC6B5', '#CFC6B5', '#6A655C', '#6A655C'])))
        x += n + 6
code_png = OUT.with_name('code.png')
code.resize((1920, 1080), 0).save(code_png)
mon = place(-7, 24, 5.6 + 17.4, 0, 90)
prism('ecran', rounded(61.4, 35.6, 0.7), -2.2, 0, [mat('#1A1817', 0.45)], mon, 0.15)
panel('image', 60, 33.8, 0.2, lit(code_png, C['screen']), mon @ Matrix.Translation((0, 0.3, 0)), 0.02)
prism('pied', rounded(7, 1.6, 0.4), 0.5, 14, [mat('#1A1817', 0.4, 0.5)], place(-7, 28.4), 0.1)
prism('socle', rounded(25, 17, 1.2), 0, 0.7, [mat('#1A1817', 0.4, 0.5)], place(-7, 28), 0.15)

# ── Le support : un ruban d'aluminium orange, plié d'un seul geste ────────
YAW = -8
base = place(5.0, 0.2, 0, YAW)
TH = math.radians(66)  # inclinaison du téléphone
up, out = Vector((math.cos(TH), math.sin(TH))), Vector((-math.sin(TH), math.cos(TH)))
corner = Vector((0.9, 2.55))
path = [(corner + up * 5.6, 0), (corner, 0.32), (corner + out * 3.1, 1.12), (Vector((-2.55, 0.28)), 1.25), (Vector((6.4, 0.28)), 0)]


def fillet(pts):
    """La ligne brisée, avec un arc du rayon voulu à chaque pli."""
    line = [pts[0][0]]
    for (a, _), (b, r), (c, _) in zip(pts, pts[1:], pts[2:]):
        u1, u2 = (a - b).normalized(), (c - b).normalized()
        half = math.acos(max(-1, min(1, u1.dot(u2)))) / 2
        t = r / math.tan(half)
        ctr = b + (u1 + u2).normalized() * (r / math.sin(half))
        v1, v2 = b + u1 * t - ctr, b + u2 * t - ctr
        ang = v1.angle_signed(v2)
        for i in range(17):
            q = -ang * i / 16
            line.append(ctr + Vector((v1.x * math.cos(q) - v1.y * math.sin(q), v1.x * math.sin(q) + v1.y * math.cos(q))))
    return line + [pts[-1][0]]


line, T, W = fillet(path), 0.38, 7.8
nrm = []
for i in range(len(line)):
    d = (line[min(i + 1, len(line) - 1)] - line[max(i - 1, 0)]).normalized()
    nrm.append(Vector((-d.y, d.x)))
rings = []
for p, n in zip(line, nrm):
    lo, hi = p - n * T / 2, p + n * T / 2
    rings.append([(-W / 2, *lo), (W / 2, *lo), (W / 2, *hi), (-W / 2, *hi)])
rib = loft('ruban', rings, [mat(ORANGE, 0.34, 0.0, 0.25)], base)
b = rib.modifiers.new('bords', 'BEVEL')
b.width, b.segments, b.limit_method, b.angle_limit = 0.11, 4, 'ANGLE', math.radians(50)
rib.modifiers.new('normales', 'WEIGHTED_NORMAL').keep_sharp = True

# ── Le téléphone : 14,7 × 7,1 × 0,8 cm ────────────────────────────────────
PW = 14.1
PH = PW * 393 / 852
R = PH * 55 / 393
DEPTH = 0.82
mid = corner + up * (T / 2 + (PH + 0.5) / 2 + 0.02) + out * (T / 2 + DEPTH + 0.02)
tel = base @ Matrix.Translation((0, *mid)) @ Matrix.Rotation(TH, 4, 'X')
prism('chassis', rounded(PW + 0.5, PH + 0.5, R + 0.25, 16), -DEPTH, 0, [mat('#6E6A65', 0.28, 0.9)], tel, 0.14, 5)
panel('verre', PW + 0.26, PH + 0.26, R + 0.13, mat('#000000', 0.12), tel, 0.006)
panel('app', PW, PH, R, mat('#000000', 0.22), tel, 0.012)
k = PW / 852
panel('ile', 24 * k, 24 * k, 11.99 * k, mat('#101317', 0.15), tel @ Matrix.Translation(((29 - 426) * k, 0, 0)), 0.018)
for x, w in ((-2.6, 1.0), (-1.2, 1.0)):
    prism('bouton', rounded(w, 0.09, 0.04), -0.52, -0.26, [mat('#6E6A65', 0.28, 0.9)], tel @ Matrix.Translation((x, (PH + 0.5) / 2 + 0.03, 0)))

# ── Clicky, en figurine de 7 cm : son visage est un écran à pixels ────────
# Une pose = une tenue et un numéro d'image. Les tenues reprennent celles de tools/sprites/generate.py.
POSES = {'home': 1, 'idle': 1, 'dev': 1, 'think': 3, 'alert': 2, 'celebrate': 3, 'sleep': 2, 'ready': 1, 'break': 1,
         'discord': 1, 'mute': 1, 'game': 3, 'music': 3, 'chill': 1, 'pc': 3}
FEET = place(16.1, -1.8, 0, -13) @ Matrix.Scale(0.063, 4)  # une unité = un pixel du dessin
SHELL, SKIRT, GREY, DARK, GREEN = CREAM, '#2B2826', '#C9C4BA', '#4A4642', '#48DC80'
toy = FEET


def glow(color, strength):
    m = mat(color, 0.4, 0, strength / 1000)  # le vernis sert de clé : une matière par intensité
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Emission Color'].default_value, b.inputs['Emission Strength'].default_value = lin(color), strength
    return m


def at(x, y, z):
    return toy @ Matrix.Translation((x, y, z))


def box(name, w, h, d, r, color, x, y, z, rough=0.4, depth_r=None, turn=0, lean=0):
    """Un bloc arrondi : contour adouci de face, puis bords adoucis en profondeur. (x, y, z) = centre."""
    m = at(x, y, z) @ Matrix.Rotation(math.radians(turn), 4, 'Y') @ Matrix.Rotation(math.pi / 2 + math.radians(lean), 4, 'X')
    m1 = color if isinstance(color, bpy.types.Material) else mat(color, rough, 0, 0.3)
    return prism(name, rounded(w, h, r, 10), -d / 2, d / 2, [m1], m, depth_r or min(r, d / 2) * 0.55, 6)


def ball(name, r, color, x, y, z, sx=1.0, sy=1.0, sz=1.0, half=False):
    n = 32
    rings = []
    for j in range(n + 1):
        a = math.pi * (j + .02) / (n + .04) if not half else math.pi / 2 * (1 + (j + .02) / (n + .04))
        rings.append([(r * math.sin(a) * math.cos(2 * math.pi * i / n) * sx, r * math.sin(a) * math.sin(2 * math.pi * i / n) * sy, -r * math.cos(a) * sz) for i in range(n)])
    loft(name, rings, [mat(color, 0.4, 0, 0.3)], at(x, y, z))


def tube(name, radii, color, m, n=40):
    loft(name, [[(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z) for i in range(n)] for r, z in radii], [mat(color, 0.35, 0, 0.4)], m)


def cord(name, pts, a, b, color, taper=1.0):
    """Un cordon le long de pts : a = demi-épaisseur dans le plan du trajet, b = demi-épaisseur en travers."""
    pts = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        side = Vector((0, 1, 0)) - d * d.y
        side.normalize()
        up = d.cross(side)
        k = 1 + (taper - 1) * i / (len(pts) - 1)
        rings.append([tuple(p + up * a * k * math.cos(t) + side * b * k * math.sin(t)) for t in [2 * math.pi * j / 16 for j in range(16)]])
    loft(name, rings, [mat(color, 0.38, 0, 0.3)], toy)


def curve(*pts, n=14):
    """Une courbe douce par les points donnés (Catmull-Rom)."""
    v = [Vector(p) for p in pts]
    v = [2 * v[0] - v[1]] + v + [2 * v[-1] - v[-2]]
    out = []
    for a, b, c, d in zip(v, v[1:], v[2:], v[3:]):
        for i in range(n):
            t = i / n
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [v[-2]]


def body():
    global visage
    box('tete', 78, 58, 50, 15, SKIRT, 0, 0, 76, 0.55, depth_r=7)
    box('cadre', 68, 49, 4, 11, DARK, 0, -24.6, 76, depth_r=1.6)
    visage = at(0, -26.9, 76.5) @ Matrix.Rotation(math.pi / 2, 4, 'X')
    panel('vitre', 61, 44, 8, mat('#000000', 0.22), visage)
    jupe = [[(x, y, z) for x, y in rounded(w, d, r, 10)] for z, w, d, r in ((17, 90, 56, 12), (18, 94, 60, 14), (21, 95, 61, 14.5), (34, 86, 53, 14), (48, 74, 44, 13))]
    loft('jupe', jupe, [mat(SKIRT, 0.55)], toy)
    loft('ourlet', [[(x, y, z) for x, y in rounded(w, d, r, 10)] for z, w, d, r in ((15.5, 91, 57, 13), (16.2, 95.5, 61.5, 14.5), (19.4, 96.5, 62.5, 15), (20.4, 94, 60, 14.5))], [mat(SHELL, 0.4, 0, 0.3)], toy)
    for s in (-1, 1):
        box('jambe', 11, 14, 11, 5, '#0B0B0B', s * 15, 0, 13)
        box('botte', 24, 13, 32, 5.5, GREY, s * 15, -5, 8, depth_r=5)
        box('semelle', 25, 3.4, 33, 1.6, DARK, s * 15, -5, 1.7, depth_r=1)


def arms(left=True, right=True):
    if left:
        ball('bras', 9, SHELL, -46, -6, 41, 0.8, 0.9, 1.35)
    if right:
        ball('bras', 9, SHELL, 46, -6, 41, 0.8, 0.9, 1.35)


def hand():
    ball('bras', 9, SHELL, 45, -15, 41, 0.9, 1.2, 1.1)


def mug():
    m = at(51, -30, 34)
    tube('tasse', [(8, 0), (9.6, 0.6), (10, 2), (10, 18.6), (9.7, 19.4), (9.0, 19.4), (8.7, 18.6), (8.7, 16.4), (0.1, 16.4)], ORANGE, m)
    tube('cafe', [(0.1, 16.5), (8.7, 16.5), (8.7, 16.9), (0.1, 16.9)], '#1E0F08', m)
    tore = []
    for i in range(25):
        a = -math.pi / 2 + math.pi * i / 24
        c, e = Vector((9.4 + 6.4 * math.cos(a), 0, 9.6 + 5.6 * math.sin(a))), Vector((math.cos(a), 0, math.sin(a)))
        tore.append([tuple(c + e * 1.6 * math.cos(b) + Vector((0, 2.0 * math.sin(b), 0))) for b in [2 * math.pi * j / 14 for j in range(14)]])
    loft('anse', tore, [mat(ORANGE, 0.35, 0, 0.4)], m)


def light(color):
    """La barre d'état, allumée en bas de la jupe."""
    box('barre', 74, 4.2, 3, 1.2, glow(color, 0.7), 0, -28, 31, depth_r=0.8, lean=-17)


def headband():
    def ring(w, d, z):
        return [(x, y - 1.6, z) for x, y in rounded(w, d, 10, 10)]
    loft('bandeau', [ring(76, 52, 88), ring(81.5, 57.5, 88), ring(82.5, 58.5, 89), ring(80, 57.5, 95.5), ring(78, 55.5, 96.5), ring(68, 45, 97)], [mat(ORANGE, 0.5)], toy, cap=False)
    ball('noeud', 5, ORANGE, 41.5, -13, 92, 0.8, 1, 1)
    cord('pan', curve((43, -13, 94), (51, -15, 98.5), (61, -17, 95)), 3.6, 1.1, ORANGE, 1.25)
    cord('pan', curve((43, -13, 93), (49, -16, 87), (56, -18, 81)), 3.6, 1.1, ORANGE, 1.25)


def headphones(shell, pad, hole, thick):
    arc = [(48 * math.cos(a), 0, 74 + 40 * math.sin(a)) for a in [math.radians(8 + 164 * i / 40) for i in range(41)]]
    cord('arceau', arc, thick, 5.5, shell)
    for s in (-1, 1):
        for w, h, d, r, c, x in ((12, 34, 34, 11, shell, 49), (5, 28, 28, 9, pad, 41.5)):
            pts = rounded(d, h, r, 10)
            m = at(s * x, 0, 76) @ Matrix.Rotation(math.pi / 2, 4, 'Y') @ Matrix.Rotation(math.pi / 2, 4, 'Z')
            prism('oreillette', pts, -w / 2, w / 2, [mat(c, 0.4, 0, 0.3)], m, 3.4 if w > 6 else 1.6, 6)
        m = at(s * 55.1, 0, 76) @ Matrix.Rotation(math.pi / 2, 4, 'Y') @ Matrix.Rotation(math.pi / 2, 4, 'Z')
        prism('grille', rounded(9, 18, 4.4, 10), -0.4, 0.4, [mat(hole, 0.6)], m)


def micro(tip):
    cord('perche', curve((-49, -12, 63), (-47, -27, 55), (-34, -36, 50.5), (-20, -37, 50)), 1.5, 1.5, GREY)
    ball('micro', 4.2, tip, -17, -37, 50, 1.25, 1, 1)


def pixels(art, size, m, material):
    """Un petit dessin en cubes, posé dans l'air : # = un cube."""
    rows = art.split('/')
    for j, row in enumerate(rows):
        for i, c in enumerate(row):
            if c == '#':
                q = m @ Matrix.Translation(((i - len(row) / 2 + 0.5) * size, 0, (len(rows) / 2 - j - 0.5) * size))
                e = size / 2
                prism('cube', [(-e, -e), (e, -e), (e, e), (-e, e)], -e, e, [material], q)


def pad(k):
    m = [-1, 0, 1][k]
    box('manette', 58, 15, 9, 6.5, GREY, 0, -40, 47, depth_r=3, lean=-14)
    for s in (-1, 1):
        box('poignee', 15, 16, 10, 7, GREY, s * 22, -40.5, 42, depth_r=4, turn=s * -14, lean=-14)
        ball('main', 8, SHELL, s * 32, -39, 41, 0.9, 1.05, 1.05)
    for w, h in ((9, 3), (3, 9)):
        box('croix', w, h, 2, 0.6, DARK, -15, -45, 48.5, lean=-14)
    for i, (x, z) in enumerate(((0, 4.4), (4.4, 0), (0, -4.4), (-4.4, 0))):
        ball('bouton', 2.1, CREAM if i == k else ORANGE, 15 + x, -44.8 + z * 0.25, 48.5 + z, 1, 0.7, 1)
    ball('socle', 12, DARK, 0, 0, 103.5, 1, 1, 0.55, half=True)
    top = (m * 11, 0, 121 - abs(m) * 2)
    cord('manche', [(0, 0, 107), (m * 5, 0, 113), top], 2, 2, GREY)
    ball('boule', 7, ORANGE, *top)


def propeller(k):
    ball('calotte', 17, ORANGE, 0, 0, 103, 1, 1, 0.6, half=True)
    tube('axe', [(1.5, 0), (1.5, 9)], GREY, at(0, 0, 111))
    a0 = math.radians([12, 72, 132][k])
    for s, c in ((0, GREY), (math.pi, DARK)):
        m = at(0, 0, 119.6) @ Matrix.Rotation(a0 + s, 4, 'Z') @ Matrix.Translation((12, 0, 0)) @ Matrix.Rotation(math.radians(16), 4, 'X')
        prism('pale', [(11 * math.cos(t), 4 * math.sin(t)) for t in [2 * math.pi * i / 32 for i in range(32)]], -0.8, 0.8, [mat(c, 0.35, 0, 0.3)], m, 0.4)
    ball('moyeu', 3, ORANGE, 0, 0, 120)


def wrench():
    m = at(48, -25, 46) @ Matrix.Rotation(math.radians(14), 4, 'Y') @ Matrix.Rotation(math.pi / 2, 4, 'X')
    steel = mat('#B9B6B0', 0.25, 0.8)
    head = [(8.2 * math.sin(t), 25 + 8.2 * math.cos(t)) for t in [math.radians(32 + 296 * i / 40) for i in range(41)]]
    notch = [(-3.4, 25.5), (-1.8, 23), (1.8, 23), (3.4, 25.5)]
    prism('cle', head + notch, -2.2, 2.2, [steel], m, 0.6)
    prism('cle', rounded(6, 42, 2.8, 8, 0, 0), -1.7, 1.7, [steel], m, 0.6)


CONFETTI = [(-44, 118), (-24, 126), (30, 124), (52, 112), (56, 92), (-36, 110), (14, 131), (55, 66), (44, 130), (-10, 122), (54, 122), (-52, 104)]


def dress(name, k):
    """Habille Clicky pour une pose, et renvoie de quoi le ranger ensuite."""
    global toy
    before = set(scene.collection.objects)
    toy = FEET @ Matrix.Translation((0, 0, {'alert': (0, 9), 'celebrate': (0, 7, 13)}.get(name, (0,) * 3)[k]))
    body()
    if name in ('home', 'break'):
        arms(right=False)
        hand()
        mug()
    elif name == 'pc':
        arms(right=False)
        hand()
        wrench()
        propeller(k)
    elif name == 'celebrate':
        for s in (-1, 1):
            ball('bras', 9, SHELL, s * 47, -6, 68, 0.8, 0.9, 1.35)
        light(GREEN)
    elif name == 'game':
        pad(k)
    else:
        arms()
    if name in ('ready', 'break'):
        headband()
    if name in ('discord', 'mute'):
        headphones(GREY, ORANGE, DARK, 2.6)
        micro(ORANGE if name == 'discord' else DARK)
    if name in ('music', 'chill'):
        headphones(ORANGE, GREY, '#0B0B0B', 3.2)
    if name in ('dev', 'think'):
        light(CREAM)
    if name == 'alert' and k == 0:
        light(ORANGE)
    toy = FEET  # ce qui flotte dans l'air ne saute pas avec lui
    air = glow(CREAM, 0.3) if THEME == 'nuit' else glow(DARK, 0.0)
    tilt = Matrix.Rotation(math.radians(8), 4, 'Y')
    if name == 'alert':
        pixels('#/#/#/ /#', 5.4, at(54, -6, 114 + 5 * k) @ tilt, glow(ORANGE, 0.45))
    if name == 'think':
        for i in range(k + 1):
            pixels('#', 5.6, at(27 + 11 * i, -4, 116 + 4 * i), air)
    if name == 'sleep':
        for x, z, size in (((33, 112, 2.1), (52, 124, 3.1)) if k else ((42, 117, 2.6),)):
            pixels('#####/   # /  #  / #   /#####', size, at(x, -4, z), air)
    if name == 'music':
        for x, z in ((-34, 119 + 4 * k), (57, 104 + 5 * k)):
            pixels(' ###/ # #/ #  /##  /##  ', 2.7, at(x + (k % 2) * 2, -6, z) @ tilt, glow(ORANGE, 0.45))
    if name == 'celebrate':
        for i, (x, z) in enumerate(CONFETTI):
            pixels('#', 3.2, at(x + ((k + i) % 3) * 2, -10 + (i * 7) % 16, z - 6 * k) @ Matrix.Rotation(i + k, 4, 'Y') @ Matrix.Rotation(i * 2 + k, 4, 'X'), glow([ORANGE, CREAM, GREEN][i % 3], 0.4))
    return [o for o in scene.collection.objects if o not in before]


# ── Lumière, cadrage, rendu ───────────────────────────────────────────────
def lamp(at, to, size, power, color='#FFFFFF'):
    d = bpy.data.lights.new('lampe', 'AREA')
    d.size, d.energy, d.color = size, power, lin(color)[:3]
    o = bpy.data.objects.new('lampe', d)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(o)


lamp((-30, -22, 46), (0, 0, 2), 30, 30000 * C['key'], '#FFF1E0' if THEME == 'nuit' else '#FFFAF3')
lamp((42, -26, 24), (8, 0, 4), 22, 9000 * C['key'], '#FFFFFF')
lamp((34, 34, 30), (6, 0, 4), 16, 14000 * C['rim'], '#FFB384')
scene.world = bpy.data.worlds.new('fond')
scene.world.use_nodes = True
bg = scene.world.node_tree.nodes['Background']
bg.inputs[0].default_value, bg.inputs[1].default_value = lin('#FFF6EA'), C['world']

cam = bpy.data.cameras.new('camera')
cam.lens = 92
eye = bpy.data.objects.new('camera', cam)
target = Vector((3.1, 0, 5.6))
el, az, dist = math.radians(18), math.radians(7), 92
eye.location = target + dist * Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)))
eye.rotation_euler = (target - eye.location).to_track_quat('-Z', 'Y').to_euler()
scene.collection.objects.link(eye)
scene.camera = eye
cam.dof.use_dof = True
cam.dof.focus_distance = (tel.translation - eye.location).length
cam.dof.aperture_fstop = 0.05


def corners(m, w, h, z=0.0):
    """Haut gauche, haut droite, bas droite, bas gauche, en pixels."""
    pts = []
    for x, y in ((-w / 2, h / 2), (w / 2, h / 2), (w / 2, -h / 2), (-w / 2, -h / 2)):
        q = world_to_camera_view(scene, eye, m @ Vector((x, y, z)))
        pts.append([round(q.x * WIDTH, 1), round((1 - q.y) * round(WIDTH * RATIO), 1)])
    return pts


r = scene.render
r.engine = 'CYCLES'
r.resolution_x, r.resolution_y = WIDTH, round(WIDTH * RATIO)
r.image_settings.file_format, r.image_settings.color_mode = 'PNG', 'RGB'

scene.view_settings.view_transform = 'Standard'
scene.cycles.samples, scene.cycles.use_denoising, scene.cycles.device = SAMPLES, True, 'CPU'
scene.cycles.max_bounces = 6
r.use_persistent_data = True

FRAME = (1450, 400, 530, 560)  # le cadre des poses, dans une image large de 2000 : x, y, largeur, hauteur
bpy.context.view_layer.update()
marks = {'telephone': corners(tel, PW, PH, 0.012), 'ecran': corners(mon @ Matrix.Translation((0, 0.3, 0)), 60, 33.8, 0.02), 'cadre': FRAME, 'poses': []}
worn = []
if not ONLY:
    worn = dress('home', 0)
    marks['tasse'] = corners(at(51, -30, 53.4), 18, 18)
    r.filepath = str(OUT)
    bpy.ops.render.render(write_still=True)
r.use_border = r.use_crop_to_border = True
r.border_min_x, r.border_max_x = FRAME[0] / 2000, (FRAME[0] + FRAME[2]) / 2000
r.border_min_y, r.border_max_y = 1 - (FRAME[1] + FRAME[3]) / 1080, 1 - FRAME[1] / 1080
scene.cycles.samples = min(SAMPLES, 32)
for name, count in POSES.items():
    for i in range(count):
        if ONLY and f'{name}-{i}' not in ONLY:
            continue
        for o in worn:
            bpy.data.objects.remove(o)
        worn = dress(name, i)
        marks['poses'].append([name, i, corners(visage, 61, 44)])
        r.filepath = str(OUT.parent / f'tenues-{THEME}' / f'{name}-{i}.png')
        bpy.ops.render.render(write_still=True)
OUT.with_name('reperes.json').write_text(json.dumps(marks))
