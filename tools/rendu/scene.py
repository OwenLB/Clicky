"""La scène 3D de la page de présentation : Clicky, le téléphone et le clavier, sur un tapis orange.

    python scene.py ecran.png sortie.png [largeur] [échantillons]

ecran.png : capture de l'application en 852 × 393 (voir README.md). Une unité = un centimètre.
"""
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SCREEN, OUT = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve()
WIDTH, SAMPLES = int(sys.argv[3]) if len(sys.argv) > 3 else 2200, int(sys.argv[4]) if len(sys.argv) > 4 else 64
RATIO = 0.62

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def lin(h):
    """#RRGGBB vers la couleur linéaire attendue par Blender."""
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c] + [1]


_mats = {}


def mat(color, rough=0.55, coat=0.0):
    key = (color, rough, coat)
    if key not in _mats:
        m = _mats[key] = bpy.data.materials.new(color)
        m.use_nodes = True
        b = m.node_tree.nodes['Principled BSDF']
        b.inputs['Base Color'].default_value = lin(color)
        b.inputs['Roughness'].default_value = rough
        b.inputs['Coat Weight'].default_value = coat
    return _mats[key]


def lit(path, strength):
    """Un écran allumé : l'image éclaire, avec un léger reflet de verre."""
    m = bpy.data.materials.new(Path(path).name)
    m.use_nodes = True
    n, b = m.node_tree.nodes, m.node_tree.nodes['Principled BSDF']
    t = n.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(str(path))
    b.inputs['Base Color'].default_value = (0, 0, 0, 1)
    b.inputs['Roughness'].default_value = 0.35
    b.inputs['Specular IOR Level'].default_value = 0.15
    m.node_tree.links.new(t.outputs['Color'], b.inputs['Emission Color'])
    b.inputs['Emission Strength'].default_value = strength
    return m


def mesh(name, verts, faces, mats, idx=None, at=None, bevel=0.0, seg=3):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    for m in mats:
        me.materials.append(m)
    if idx:
        me.polygons.foreach_set('material_index', idx)
    me.update()
    o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o)
    if at is not None:
        o.matrix_world = at
    if bevel:
        b = o.modifiers.new('bords', 'BEVEL')
        b.width, b.segments, b.limit_method, b.angle_limit = bevel, seg, 'ANGLE', math.radians(35)
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
        o.modifiers.new('normales', 'WEIGHTED_NORMAL').keep_sharp = True
    return o


def prism(name, pts, z0, z1, mats, at=None, bevel=0.0, seg=3):
    """Un contour en (x, y) extrudé en z ; deux matières : dessus, côtés."""
    n = len(pts)
    v = [(x, y, z0) for x, y in pts] + [(x, y, z1) for x, y in pts]
    f = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    return mesh(name, v, f, mats, [0, 0] + [len(mats) - 1] * n, at, bevel, seg)


def rounded(w, h, r, k=12):
    out = []
    for cx, cy, a in ((w / 2 - r, h / 2 - r, 0), (r - w / 2, h / 2 - r, 90), (r - w / 2, r - h / 2, 180), (w / 2 - r, r - h / 2, 270)):
        out += [(cx + r * math.cos(math.radians(a + 90 * i / k)), cy + r * math.sin(math.radians(a + 90 * i / k))) for i in range(k + 1)]
    return out


def stairs(w, h, s):
    """Les coins en escalier des cartes de l'application."""
    q = [(w / 2, h / 2 - 2 * s), (w / 2 - s, h / 2 - 2 * s), (w / 2 - s, h / 2 - s), (w / 2 - 2 * s, h / 2 - s), (w / 2 - 2 * s, h / 2)]
    return q + [(-x, y) for x, y in q[::-1]] + [(-x, -y) for x, y in q] + [(x, -y) for x, y in q[::-1]]


def place(x, y, z=0.0, yaw=0.0, tilt=0.0):
    return Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(tilt), 4, 'X')


def panel(name, w, h, r, material, at, z):
    pts = rounded(w, h, r)
    o = mesh(name, [(x, y, z) for x, y in pts], [tuple(range(len(pts)))], [material], at=at)
    uv = o.data.uv_layers.new()
    for l in o.data.loops:
        x, y = pts[l.vertex_index]
        uv.data[l.index].uv = (x / w + 0.5, y / h + 0.5)
    return o


# ── Le tapis : une grande touche orange ───────────────────────────────────
prism('tapis', stairs(59, 33, 1.1), -1.6, 0, [mat('#FF7A2F', 0.7), mat('#B84A14', 0.7)], bevel=0.12)

# ── Le clavier ────────────────────────────────────────────────────────────
PITCH = 2.05
ROWS = [[1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.5], [1.5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1], [1.75, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1.75], [1.25, 1.25, 1.25, 5, 1.25, 1.25, 1.25]]
CREAM = {(0, 0), (0, 11), (1, 0), (2, 0), (3, 0), (3, 1), (3, 2), (3, 4), (3, 5), (3, 6)}
ORANGE = {(2, 10)}
board = place(-13, -7.2, 0, 3, 4)
kw, kh = 12.5 * PITCH, 4 * PITCH
prism('boitier', stairs(kw + 1.5, kh + 1.5, 0.45), 0.1, 1.7, [mat('#1C1B1A', 0.5)], board, 0.14)
for r, row in enumerate(ROWS):
    x = -kw / 2
    for c, u in enumerate(row):
        w, d = u * PITCH - 0.22, PITCH - 0.22
        cx, cy = x + u * PITCH / 2, kh / 2 - (r + 0.5) * PITCH
        x += u * PITCH
        z0, z1, t = 1.5, 3.0 + [0.25, 0.08, 0, 0.05][r], 0.3
        lo = [(cx + a * w / 2, cy + b * d / 2, z0) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        hi = [(cx + a * (w / 2 - t), cy + 0.08 + b * (d / 2 - t), z1) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        tone = '#FF7A2F' if (r, c) in ORANGE else '#F0E8D8' if (r, c) in CREAM else '#34322F'
        mesh('touche', lo + hi, [(3, 2, 1, 0), (4, 5, 6, 7)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], [mat(tone, 0.5)], at=board, bevel=0.2, seg=4)

# ── L'écran du PC : du code en gros pixels ────────────────────────────────
code = Image.new('RGB', (320, 180), '#0A0A0A')
g = ImageDraw.Draw(code)
g.rectangle((0, 0, 319, 13), fill='#181716')
for i, c in enumerate(('#FF7A2F', '#484848', '#484848')):
    g.rectangle((8 + i * 9, 5, 11 + i * 9, 8), fill=c)
LINES = [(0, 'o26 c40'), (0, 'g18 c30 g22'), (1, 'c34 g50'), (1, 'o20 c26 g30'), (2, 'g40 c44'), (2, 'c22 g26 o16'), (1, 'g14'), (0, ''), (0, 'o26 c52'), (1, 'g36 c20 g44'), (1, 'c30 o24'), (2, 'g60 c18'), (0, 'g14'), (0, '')]
for i, (ind, line) in enumerate(LINES):
    x = 26 + ind * 12
    g.rectangle((10, 23 + i * 11, 15, 26 + i * 11), fill='#2C2B29')
    for w in line.split():
        n = int(w[1:])
        g.rectangle((x, 22 + i * 11, x + n, 27 + i * 11), fill={'o': '#FF7A2F', 'c': '#B9B1A2', 'g': '#55524D'}[w[0]])
        x += n + 6
code_png = OUT.with_name('code.png')
code.resize((1920, 1080), 0).save(code_png)
mon = place(-11, 9.5, 11.2, 5, 84)
prism('ecran', stairs(27, 16.1, 0.45), -1.3, 0, [mat('#1C1B1A', 0.5)], mon, 0.12)
panel('image', 25.6, 14.4, 0.05, lit(code_png, 0.8), mon, 0.02)
prism('pied', stairs(3.2, 1.4, 0.2), 0.5, 9, [mat('#2A2927', 0.5)], place(-11.2, 11.4, 0, 5), 0.1)
prism('socle', stairs(12, 7, 0.45), 0, 0.7, [mat('#2A2927', 0.5)], place(-11.1, 10.6, 0, 5), 0.12)

# ── Le téléphone, sur son support ─────────────────────────────────────────
PW = 23.0
PH = PW * 393 / 852
R = PH * 55 / 393
YAW, TILT = -7, 60
tel = place(14.6, -6.4, 1.0 + (PH / 2 + 0.5) * math.sin(math.radians(TILT)), YAW, TILT)
prism('chassis', rounded(PW + 1.1, PH + 1.1, R + 0.55, 20), -1.05, 0, [mat('#8B8781', 0.35)], tel, 0.22, 4)
panel('verre', PW + 0.55, PH + 0.55, R + 0.28, mat('#000000', 0.3), tel, 0.012)
panel('app', PW, PH, R, lit(SCREEN, 1.0), tel, 0.03)
k = PW / 852
panel('ile', 24 * k, 24 * k, 12 * k * 0.999, mat('#15191D', 0.2), tel @ Matrix.Translation(((29 - 426) * k, 0, 0)), 0.045)
base = place(14.6, -6.4, 0, YAW)
prism('support', stairs(12, 6.4, 0.45), 0, 1.0, [mat('#F0E8D8', 0.55)], base @ Matrix.Translation((0, 1.2, 0)), 0.14)
prism('butee', stairs(12, 1.0, 0.2), 0, 1.9, [mat('#F0E8D8', 0.55)], base @ Matrix.Translation((0, -3.4, 0)), 0.12)
prism('dossier', stairs(9, 7.6, 0.45), -2.1, -1.1, [mat('#F0E8D8', 0.55)], tel @ Matrix.Translation((0, -1.2, 0)), 0.14)

# ── Clicky : son dessin de 128 × 128, sculpté pixel par pixel ─────────────
px = np.array(Image.open(ROOT / 'firmware/assets/sprites/png/frames/mode_home_0.png').convert('RGBA')).astype(int)
px[120:, :, 3] *= (px[120:, :, 0] == 240)  # l'ombre dessinée au sol : la vraie lumière s'en charge
px[:72, 100:, 3] *= (px[:72, 100:, 0] != 192)  # la vapeur
TONES = {240: '#F0E8D8', 64: '#474542', 0: '#0B0B0B', 192: '#C0C0C0', 248: '#FF7A2F'}
names = list(TONES)
P, BACK = 0.112, -13
alt = np.full((130, 130), BACK)
tone = np.zeros((130, 130), int)
for y in range(128):
    for x in range(128):
        r_, _, _, a_ = px[y, x]
        if not a_:
            continue
        face = 27 <= y <= 70 and 33 <= x <= 95
        h = {240: 0, 64: 2, 0: 1, 192: 9, 248: 0}[r_]
        if face:
            h = {240: 0, 64: 2, 0: -1, 248: 0}[r_]
        if x >= 102 and y >= 72 and r_ != 240:
            h = 7  # la tasse, tenue vers l'avant
        if y >= 106:
            h = {240: 7}.get(r_, 9)  # les bottes dépassent
        alt[y + 1, x + 1], tone[y + 1, x + 1] = h, names.index(r_)
V, F, M = [], [], []


def quad(pts, m):
    F.append(tuple(range(len(V), len(V) + 4)))
    V.extend(pts)
    M.append(m)


for y, x in zip(*np.nonzero(alt > BACK)):
    h, m = alt[y, x], tone[y, x]
    x0, x1, z0, z1 = x - 69, x - 68, 122 - y, 123 - y
    quad([(x0, -h, z0), (x1, -h, z0), (x1, -h, z1), (x0, -h, z1)], m)
    quad([(x1, -BACK, z0), (x0, -BACK, z0), (x0, -BACK, z1), (x1, -BACK, z1)], m)
    for dx, dy, e in ((1, 0, [(x1, z0), (x1, z1)]), (-1, 0, [(x0, z1), (x0, z0)]), (0, -1, [(x1, z1), (x0, z1)]), (0, 1, [(x0, z0), (x1, z0)])):
        n = alt[y + dy, x + dx]
        if n < h:
            (ax, az), (bx, bz) = e
            quad([(ax, -h, az), (ax, -n, az), (bx, -n, bz), (bx, -h, bz)], m)
low = min(v[2] for v in V)
V = [(a * P, b * P, (c - low) * P) for a, b, c in V]
stand = place(14.6, 8.6, 0, -5)
mesh('clicky', V, F, [mat(TONES[n], 0.45) for n in names], M, stand @ Matrix.Translation((0, 0, 7.2)))
# Il est debout sur une grosse touche.
lo = [(a * 8, b * 4.4, 0) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
hi = [(a * 7.1, b * 3.5, 7.2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
mesh('estrade', lo + hi, [(3, 2, 1, 0), (4, 5, 6, 7)] + [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], [mat('#34322F', 0.5)], at=stand, bevel=0.5, seg=5)


# ── Lumière, cadrage, rendu ───────────────────────────────────────────────
def lamp(at, to, size, power, color='#FFFFFF'):
    d = bpy.data.lights.new('lampe', 'AREA')
    d.size, d.energy, d.color = size, power, lin(color)[:3]
    o = bpy.data.objects.new('lampe', d)
    o.location = at
    o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    scene.collection.objects.link(o)


lamp((-34, -26, 52), (0, 0, 2), 26, 34000, '#FFF4E6')
lamp((40, -44, 30), (8, 0, 6), 34, 15000, '#FFFFFF')
lamp((10, 46, 38), (4, 4, 6), 24, 16000, '#FFE2CC')
scene.world = bpy.data.worlds.new('fond')
scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs[0].default_value = lin('#FFFFFF')
scene.world.node_tree.nodes['Background'].inputs[1].default_value = 0.32

cam = bpy.data.cameras.new('camera')
cam.lens = 95
eye = bpy.data.objects.new('camera', cam)
target = Vector((0.6, 0, 7.6))
el, az, dist = math.radians(26), math.radians(-5), 172
eye.location = target + dist * Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)))
eye.rotation_euler = (target - eye.location).to_track_quat('-Z', 'Y').to_euler()
scene.collection.objects.link(eye)
scene.camera = eye

r = scene.render
r.engine = 'CYCLES'
r.resolution_x, r.resolution_y, r.film_transparent = WIDTH, round(WIDTH * RATIO), True
r.image_settings.file_format, r.image_settings.color_mode = 'PNG', 'RGBA'
r.filepath = str(OUT)
scene.view_settings.view_transform = 'Standard'
scene.cycles.samples, scene.cycles.use_denoising, scene.cycles.device = SAMPLES, True, 'CPU'
scene.cycles.max_bounces = 6
bpy.ops.render.render(write_still=True)
