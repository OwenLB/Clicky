"""La scène 3D de la page de présentation : le téléphone sur son support, le clavier, l'écran du PC et la figurine Clicky.

    python scene.py sortie.png [nuit|jour] [largeur] [échantillons]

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
THEME = sys.argv[2] if len(sys.argv) > 2 else 'nuit'
WIDTH = int(sys.argv[3]) if len(sys.argv) > 3 else 2000
SAMPLES = int(sys.argv[4]) if len(sys.argv) > 4 else 48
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
toy = place(15.0, -1.8, 0, -13) @ Matrix.Scale(0.066, 4)  # une unité = un pixel du dessin


def box(name, w, h, d, r, color, x, y, z, rough=0.4, depth_r=None):
    """Un bloc arrondi : contour adouci de face, puis bords adoucis en profondeur. (x, y, z) = centre."""
    pts = rounded(w, h, r, 10)
    at = toy @ Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.pi / 2, 4, 'X')
    return prism(name, pts, -d / 2, d / 2, [mat(color, rough, 0, 0.3)], at, depth_r or min(r, d / 2) * 0.55, 6)


SHELL, SKIRT = CREAM, '#2B2826'
box('tete', 78, 58, 50, 15, SKIRT, 0, 0, 76, 0.55, depth_r=7)
box('cadre', 68, 49, 4, 11, '#4A4642', 0, -24.6, 76, depth_r=1.6)
visage = toy @ Matrix.Translation((0, -26.9, 76.5)) @ Matrix.Rotation(math.pi / 2, 4, 'X')
panel('vitre', 61, 44, 8, mat('#000000', 0.22), visage)
jupe = []
for z, w, d, r in ((17, 90, 56, 12), (18, 94, 60, 14), (21, 95, 61, 14.5), (34, 86, 53, 14), (48, 74, 44, 13)):
    jupe.append([(x, y, z) for x, y in rounded(w, d, r, 10)])
loft('jupe', jupe, [mat(SKIRT, 0.55)], toy)
loft('ourlet', [[(x, y, z) for x, y in rounded(w, d, r, 10)] for z, w, d, r in ((15.5, 91, 57, 13), (16.2, 95.5, 61.5, 14.5), (19.4, 96.5, 62.5, 15), (20.4, 94, 60, 14.5))], [mat(SHELL, 0.4, 0, 0.3)], toy)
for s in (-1, 1):
    box('jambe', 11, 14, 11, 5, '#0B0B0B', s * 15, 0, 13)
    box('botte', 24, 13, 32, 5.5, '#C9C4BA', s * 15, -5, 8, depth_r=5)
    box('semelle', 25, 3.4, 33, 1.6, '#4A4642', s * 15, -5, 1.7, depth_r=1)


def ball(name, r, color, x, y, z, sx=1.0, sy=1.0, sz=1.0):
    n = 24
    rings = [[(r * math.sin(math.pi * (j + .02) / (n + .04)) * math.cos(2 * math.pi * i / n) * sx, r * math.sin(math.pi * (j + .02) / (n + .04)) * math.sin(2 * math.pi * i / n) * sy, -r * math.cos(math.pi * (j + .02) / (n + .04)) * sz) for i in range(n)] for j in range(n + 1)]
    loft(name, rings, [mat(color, 0.4, 0, 0.3)], toy @ Matrix.Translation((x, y, z)))


ball('bras', 9, SHELL, -46, -6, 41, 0.8, 0.9, 1.35)
ball('bras', 9, SHELL, 45, -15, 41, 0.9, 1.2, 1.1)


def tube(name, radii, color, at, n=40):
    loft(name, [[(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z) for i in range(n)] for r, z in radii], [mat(color, 0.35, 0, 0.4)], at)


tasse = toy @ Matrix.Translation((51, -30, 34))
tube('tasse', [(8, 0), (9.6, 0.6), (10, 2), (10, 18.6), (9.7, 19.4), (9.0, 19.4), (8.7, 18.6), (8.7, 16.4), (0.1, 16.4)], ORANGE, tasse)
tube('cafe', [(0.1, 16.5), (8.7, 16.5), (8.7, 16.9), (0.1, 16.9)], '#1E0F08', tasse)
tore = []
for i in range(25):
    a = -math.pi / 2 + math.pi * i / 24
    c = Vector((9.4 + 6.4 * math.cos(a), 0, 9.6 + 5.6 * math.sin(a)))
    e = Vector((math.cos(a), 0, math.sin(a)))
    tore.append([tuple(c + e * 1.6 * math.cos(b) + Vector((0, 2.0 * math.sin(b), 0))) for b in [2 * math.pi * j / 14 for j in range(14)]])
loft('anse', tore, [mat(ORANGE, 0.35, 0, 0.4)], tasse)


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
r.filepath = str(OUT)
bpy.context.view_layer.update()
OUT.with_name('reperes.json').write_text(json.dumps({
    'telephone': corners(tel, PW, PH, 0.012),
    'visage': corners(visage, 61, 44),
    'tasse': corners(tasse @ Matrix.Translation((0, 0, 19.4)), 18, 18),
    'ecran': corners(mon @ Matrix.Translation((0, 0.3, 0)), 60, 33.8, 0.02),
}))
scene.view_settings.view_transform = 'Standard'
scene.cycles.samples, scene.cycles.use_denoising, scene.cycles.device = SAMPLES, True, 'CPU'
scene.cycles.max_bounces = 6
bpy.ops.render.render(write_still=True)
