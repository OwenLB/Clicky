#!/usr/bin/env python3
"""Générateur des sprites de Clicky (desktop buddy).

Construit Clicky à partir de formes simples, applique les tenues de chaque mode,
puis génère toutes les animations :

  - PNG indexés (une planche horizontale par animation + une image par frame unique)
  - GIF d'aperçu (×2)
  - tableaux C pour LVGL 9 (LV_COLOR_FORMAT_I4, palette de 16 couleurs, 4 bits/pixel)
  - manifest.json (frames, durées, correspondance frame -> image unique)

Usage :
    python3 generate.py --out ../../firmware/assets/sprites            # tout
    python3 generate.py --out OUT --no-lvgl                            # sans les .c
    python3 generate.py --out OUT --only idle,mode_dev                 # quelques animations

Le rendu reproduit exactement les maquettes validées (même géométrie, mêmes couleurs).
Dépendances : numpy, Pillow.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np
from PIL import Image

N = 128          # taille du sprite
R2 = 13          # rayon² du contour crème (≈ 3,6 px)

# Palette. L'index 0 est transparent. Les valeurs tombent juste en RGB565.
PALETTE = [
    (0, 0, 0, 0),          # 0 transparent
    (0, 0, 0, 255),        # 1 noir (corps)
    (240, 232, 216, 255),  # 2 crème #F0E8D8
    (248, 120, 48, 255),   # 3 orange #F87830
    (192, 192, 192, 255),  # 4 gris clair #C0C0C0
    (64, 64, 64, 255),     # 5 gris foncé #404040
    (72, 220, 128, 255),   # 6 vert statut #48DC80
    (248, 72, 72, 255),    # 7 rouge statut #F84848
]
TRANSPARENT, BLACK, CREAM, ORANGE, LGRAY, DGRAY, GREEN, RED = range(8)

# Grilles de coordonnées (centre des pixels = +0,5, comme dans les maquettes)
Y, X = np.mgrid[0:N, 0:N]
PX = X + 0.5
PY = Y + 0.5


# ---------------------------------------------------------------- formes
def E(cx, cy, rx, ry):
    return ((PX - cx) / rx) ** 2 + ((PY - cy) / ry) ** 2 <= 1


def RR(x0, y0, x1, y1, r):
    inside = (PX >= x0) & (PX <= x1) & (PY >= y0) & (PY <= y1)
    dx = np.maximum.reduce([x0 + r - PX, np.zeros_like(PX), PX - (x1 - r)])
    dy = np.maximum.reduce([y0 + r - PY, np.zeros_like(PY), PY - (y1 - r)])
    return inside & (dx * dx + dy * dy <= r * r)


def TRI(ax, ay, bx, by, cx, cy):
    def s(p1x, p1y, p2x, p2y):
        return (PX - p2x) * (p1y - p2y) - (p1x - p2x) * (PY - p2y)
    d1, d2, d3 = s(ax, ay, bx, by), s(bx, by, cx, cy), s(cx, cy, ax, ay)
    neg = (d1 < 0) | (d2 < 0) | (d3 < 0)
    pos = (d1 > 0) | (d2 > 0) | (d3 > 0)
    return ~(neg & pos)


def LINE(a, b, t):
    (x0, y0), (x1, y1) = a, b
    dx, dy = x1 - x0, y1 - y0
    L = dx * dx + dy * dy
    if L == 0:
        u = np.zeros_like(PX)
    else:
        u = np.clip(((PX - x0) * dx + (PY - y0) * dy) / L, 0, 1)
    qx = x0 + u * dx - PX
    qy = y0 + u * dy - PY
    return qx * qx + qy * qy <= t * t


def PL(pts, t):
    m = np.zeros((N, N), bool)
    for a, b in zip(pts, pts[1:]):
        m |= LINE(a, b, t)
    return m


def U(*ms):
    out = np.zeros((N, N), bool)
    for m in ms:
        out |= m
    return out


def DIFF(a, b):
    return a & ~b


NONE = np.zeros((N, N), bool)
CHECK = (X + Y) % 2 == 0
CHECK2 = ((X // 2) + (Y // 2)) % 2 == 0


# ---------------------------------------------------------------- rendu
@dataclass
class Spec:
    body: np.ndarray
    paint: list = field(default_factory=list)   # [(masque, couleur)]


def render(spec: Spec) -> np.ndarray:
    g = np.zeros((N, N), np.uint8)
    M = spec.body
    R = int(math.ceil(math.sqrt(R2)))
    dil = np.zeros_like(M)
    padded = np.pad(M, R)
    for dy in range(-R, R + 1):
        for dx in range(-R, R + 1):
            if (dx or dy) and dx * dx + dy * dy <= R2:
                dil |= padded[R + dy:R + dy + N, R + dx:R + dx + N]
    g[dil & ~M] = CREAM
    g[M] = BLACK
    for mask, col in spec.paint:
        g[mask] = col
    return g


# ---------------------------------------------------------------- Clicky
TOP = RR(28, 20, 100, 76, 12)
HW = 36 + (Y + 0.0 - 64) * 0.3
SIDE = (Y >= 64) & (Y <= 100) & (np.abs(PX - 64) <= HW)
S1, S2 = RR(38, 108, 58, 119, 4), RR(70, 108, 90, 119, 4)
ARML0, ARMR0 = E(22, 80, 7, 10), E(106, 80, 7, 10)
LEGS = RR(44, 97, 54, 110, 0) | RR(74, 97, 84, 110, 0)
INNER = RR(33, 25, 95, 71, 9)
BAR = (Y >= 91) & (Y <= 94) & (np.abs(PX - 64) <= HW - 6)


def eyes(ex=9, ey=11, pdx=2, pdy=2, lx=52, rx=76, ly=48):
    P = [(lx + pdx, ly + pdy), (rx + pdx, ly + pdy)]
    return [
        (E(lx, ly, ex, ey) | E(rx, ly, ex, ey), CREAM),
        (U(*[E(a, b, ex * .55, ey * .55) for a, b in P]), BLACK),
        (U(*[RR(a - ex * .36, b - ey * .42, a - ex * .36 + 4, b - ey * .42 + 4, 1) for a, b in P]), CREAM),
        (U(*[E(a + ex * .24, b + ey * .26, 1.3, 1.3) for a, b in P]), CREAM),
    ]


SMILE = [((Y >= 62) & E(64, 62, 7, 4.2) & ~E(64, 59, 7, 4.2), CREAM)]
HAPPY = [((Y <= 49) & ((E(52, 49, 8, 7) & ~E(52, 52, 8, 7)) | (E(76, 49, 8, 7) & ~E(76, 52, 8, 7))), CREAM)]
BLINK = [(LINE((44, 50), (60, 50), 1.4) | LINE((68, 50), (84, 50), 1.4), CREAM)]
OPEN = [((Y >= 61) & E(64, 61, 7, 6), CREAM), ((Y >= 64) & E(64, 66.5, 3.6, 2), ORANGE)]
MID = [((Y >= 61) & E(64, 61, 6, 3.6), CREAM)]
BLUSH = [(E(41, 61, 4, 2) | E(87, 61, 4, 2), ORANGE)]
BROWS = [(LINE((42, 35), (60, 39), 1.3) | LINE((68, 39), (86, 35), 1.3), CREAM)]
FACES = {
    'n': eyes() + SMILE,
    'blink': BLINK + SMILE,
    'up': eyes(9, 11, -2, -4) + [(LINE((60, 64), (68, 62), 1.1), CREAM)],
    'wide': eyes(10, 12, 0, 0) + [(E(64, 64, 4, 3.6), CREAM)],
    'happy': HAPPY + OPEN + BLUSH,
    'squint': HAPPY + SMILE,
    'sleep': [(((Y >= 49) & E(52, 48, 8, 4) & ~E(52, 46.5, 8, 4)) |
               ((Y >= 49) & E(76, 48, 8, 4) & ~E(76, 46.5, 8, 4)), CREAM), (E(64, 63, 2.4, 2), CREAM)],
}


def clicky(face=None, bar=0, add=(), extra=(), armL=None, armR=None):
    armL = ARML0 if armL is None else armL
    armR = ARMR0 if armR is None else armR
    body = U(TOP, SIDE, armL, armR, LEGS, S1, S2, *add)
    wall = DIFF(SIDE, TOP)
    paint = [
        (wall & CHECK2, DGRAY),
        (DIFF(TOP, INNER), DGRAY),
        (INNER & ~RR(35, 27, 93, 69, 8) & ((X < 48) | (Y < 34)) & CHECK, DGRAY),
        (LINE((36.5, 29), (44, 29), 1.1) | LINE((36.5, 29), (36.5, 36), 1.1), CREAM),
    ]
    if bar:
        paint.append((BAR, bar))
    else:
        paint += [(BAR, BLACK), (BAR & CHECK, DGRAY)]
    paint += list(face if face is not None else FACES['n'])
    paint += [(S1 | S2, LGRAY), ((S1 | S2) & (Y >= 116), DGRAY)]
    paint += list(extra)
    return Spec(body=body, paint=paint)


# ---------------------------------------------------------------- composition d'une frame
def rect(o, x, y, w, h, c):
    for j in range(h):
        for i in range(w):
            Xp, Yp = int(math.floor(x + i + .5)), int(math.floor(y + j + .5))
            if 0 <= Xp < N and 0 <= Yp < N:
                o[Yp, Xp] = c


def compose(spec: Spec, p=0, dy=0, overlay=None) -> np.ndarray:
    g = render(spec)
    o = np.zeros((N, N), np.uint8)
    shr = max(.45, 1 + dy / 30)
    sh = E(64, 124, 40 * shr, 2.6) & (Y >= 120) & CHECK
    o[sh] = DGRAY
    for y in range(N):
        src = int(math.floor(100 - (100 - y) * 80 / (80 - p) + .5)) if y <= 100 else y
        if src < 0 or src >= N:
            continue
        Yd = y + dy
        if Yd < 0 or Yd >= N:
            continue
        row = g[src]
        nz = row != 0
        o[Yd, nz] = row[nz]
    if overlay:
        overlay(o)
    return o


# ---------------------------------------------------------------- overlays
def dots(n, oy):
    def f(o):
        for i in range(3):
            rect(o, 86 + i * 10, 8 - i * 3 + oy, 5, 5, CREAM if i < n else DGRAY)
    return f


def bang(oy):
    top = max(0, oy)   # reste visible en haut du sprite pendant le saut

    def f(o):
        rect(o, 110, top, 5, 11, ORANGE)
        rect(o, 110, top + 13, 5, 5, ORANGE)
    return f


def confetti(t):
    C = [ORANGE, CREAM, GREEN] * 4

    def f(o):
        for i in range(12):
            x0 = (i * 37 + 11) % 120 + 3
            y0 = (i * 53) % 110
            y = (y0 + t * 7) % 118
            rect(o, x0 + ((t + i) % 3) - 1, y, 3 if i % 2 else 2, 2, C[i])
    return f


def zzz(k, oy):
    def z(o, x, y, s, c):
        rect(o, x, y, 5 * s, s, c)
        for i in range(1, 4):
            rect(o, x + (4 - i) * s, y + i * s, s, s, c)
        rect(o, x, y + 4 * s, 5 * s, s, c)

    def f(o):
        for i, (x, y, s) in enumerate([(96, 14, 1), (106, 4, 2)]):
            ph = (k + i * 2) % 4
            z(o, x + ph * 2, y - ph * 3 + oy + 6, s, DGRAY if ph == 3 else (CREAM if i else LGRAY))
    return f


def chain(*fs):
    def f(o):
        for g in fs:
            if g:
                g(o)
    return f


# ---------------------------------------------------------------- animations de base (Clicky sans tenue)
def base_anim(frames):
    out = []
    for F in frames:
        p, dy = F.get('p', 0), F.get('dy', 0)
        oy = dy + int(math.floor(p * .8 + .5))
        arms = F.get('arms')
        spec = clicky(face=FACES[F.get('f', 'n')], bar=F.get('bar', 0),
                      armL=E(16, 54, 6, 9) if arms else None, armR=E(112, 54, 6, 9) if arms else None)
        ovs = []
        if 'dots' in F:
            ovs.append(dots(F['dots'], oy))
        if F.get('bang'):
            ovs.append(bang(oy))
        if F.get('conf'):
            ovs.append(confetti(F['t']))
        if 'z' in F:
            ovs.append(zzz(F['z'], oy))
        out.append((spec, p, dy, chain(*ovs) if ovs else None))
    return out


def celebrate_frames():
    seq = [dict(p=4), dict(dy=-6, p=-3), dict(dy=-11), dict(dy=-13), dict(dy=-11), dict(dy=-6),
           dict(p=4), dict(p=1), dict(dy=-5, p=-2), dict(dy=-7), dict(dy=-5), dict(p=3)]
    return [dict(o, f='happy', bar=GREEN, arms=1, conf=1, t=i) for i, o in enumerate(seq)]


BASE = {
    'idle': (170, [dict(p=0), dict(p=0), dict(p=1), dict(p=2), dict(p=1), dict(p=0), dict(p=0, f='blink'), dict(p=0)]),
    'think': (260, [dict(f='up', bar=CREAM, dots=1), dict(f='up', bar=CREAM, dots=2, p=1), dict(f='up', bar=CREAM, dots=3, p=1),
                    dict(f='up', bar=CREAM, dots=3), dict(f='up', bar=0, dots=0), dict(f='up', bar=0, dots=0)]),
    'alert': (90, [dict(f='wide', bar=ORANGE, bang=1), dict(f='wide', bar=ORANGE, bang=1, p=7),
                   dict(f='wide', bar=0, bang=1, p=-5, dy=-8), dict(f='wide', bar=0, bang=1, dy=-12),
                   dict(f='wide', bar=ORANGE, bang=1, dy=-6), dict(f='wide', bar=ORANGE, bang=1, p=5),
                   dict(f='wide', bar=0, bang=1), dict(f='wide', bar=0, bang=1),
                   dict(f='wide', bar=ORANGE, bang=1), dict(f='wide', bar=ORANGE, bang=1)]),
    'celebrate': (85, celebrate_frames()),
    'press': (55, [dict(p=0), dict(p=4), dict(p=9, f='squint', bar=CREAM), dict(p=9, f='squint', bar=CREAM),
                   dict(p=4, f='squint'), dict(p=-3)] + [dict(p=0)] * 8),
    'sleep': (480, [dict(f='sleep', z=0), dict(f='sleep', z=1, p=1), dict(f='sleep', z=2, p=2), dict(f='sleep', z=3, p=1)]),
}

# ---------------------------------------------------------------- tenues et animations de mode
MUG = RR(103, 73, 116, 90, 2)
MUGH = DIFF(E(118, 81, 4, 5), E(118, 81, 1.8, 2.6))
BAND = RR(27, 27, 101, 33, 1)
HB = DIFF(E(64, 50, 45, 38), E(64, 50, 41, 34)) & (Y < 40)
CUPL, CUPR = RR(17, 36, 30, 63, 5), RR(98, 36, 111, 63, 5)
DISC_X = [(U(HB, CUPL, CUPR), LGRAY), (RR(27, 40, 30, 59, 0) | RR(98, 40, 101, 59, 0), ORANGE),
          (RR(20, 42, 24, 57, 1) | RR(104, 42, 108, 57, 1), DGRAY), (PL([(24, 60), (34, 68), (48, 69)], 1.4), LGRAY)]
BOOT = E(64, 21, 11, 6) & (Y <= 21)
PAD = U(RR(36, 69, 92, 83, 6), E(42, 83, 7.5, 6.5), E(86, 83, 7.5, 6.5))
HL, HR = E(36, 82, 6.5, 7), E(92, 82, 6.5, 7)
HB2 = DIFF(E(64, 52, 48, 41), E(64, 52, 44, 37)) & (Y < 40)
CL, CR = RR(12, 33, 30, 66, 7), RR(98, 33, 116, 66, 7)
CAP = E(64, 24, 16, 9) & (Y <= 22)
STEM = LINE((64, 16), (64, 10), 1.3)
TERM = [(PL([(45, 40), (56, 48), (45, 56)], 2.2), CREAM)]
DEEP_FACE = eyes(9, 11, 1, 3) + [((Y <= 45) & (E(52, 48, 9.6, 11.6) | E(76, 48, 9.6, 11.6)), BLACK),
                                 (LINE((42, 45.5), (62, 45.5), .9) | LINE((66, 45.5), (86, 45.5), .9), CREAM),
                                 (LINE((42, 36), (60, 43), 1.7) | LINE((68, 43), (86, 36), 1.7), CREAM),
                                 (LINE((59, 64), (69, 64), 1.2), CREAM)]


def jsround(v):
    return int(math.floor(v + .5))


def mode_home(i):
    face = (BLINK + SMILE + BLUSH) if i == 6 else (eyes(9, 11, 3, 1) + SMILE + BLUSH)
    spec = clicky(face=face, add=[MUG, MUGH], extra=[(MUG | MUGH, ORANGE), (MUG & (Y <= 75), DGRAY),
                                                     (MUG & (Y >= 86) & (Y <= 87), BLACK)])

    def ov(o):
        for k, sx in enumerate([106, 111]):
            for y in range(54, 71):
                gap = ((y - 54) + i * 2 + k * 5) % 12
                if gap < 3:
                    continue
                x = sx + jsround(math.sin((y + i * 3 + k * 4) / 2.6) * 1.6)
                rect(o, x, y, 1, 1, LGRAY)
    return spec, [0, 0, 1, 2, 1, 0, 0, 0][i], 0, ov


def headband(w):
    """Le bandeau et ses deux pans (w les fait flotter) : (formes à ajouter, peinture)."""
    t1 = PL([(100, 30), (110, 26 - w), (118, 30 - w * 1.5)], 2.2)
    t2 = PL([(100, 31), (108, 36 + w * .5), (115, 40 + w)], 2.2)
    paint = [(BAND, ORANGE), (t1 | t2, ORANGE), (E(101, 30.5, 3.2, 3.2), ORANGE), (E(101, 30.5, 1.3, 1.3), BLACK)]
    return [t1, t2], paint


def mode_deep(i):
    add, paint = headband([0, 2, 3, 2, 0, -1][i])
    spec = clicky(face=DEEP_FACE, add=add, extra=paint)
    return spec, i % 2, 0, None


def mode_ready(i):
    """DEEP WORK à l'arrêt : le bandeau, mais le visage détendu."""
    add, paint = headband([0, 1, 1, 0, 0, 0, 0, 0][i])
    face = (BLINK if i == 6 else eyes(9, 11, 2, 2)) + SMILE
    return clicky(face=face, add=add, extra=paint), [0, 0, 1, 2, 1, 0, 0, 0][i], 0, None


def mode_break(i):
    """Pause de DEEP WORK : Clicky garde son bandeau et prend le café de HOME."""
    spec, p, dy, steam = mode_home(i)
    add, paint = headband(0)
    spec.body = U(spec.body, *add)
    spec.paint += paint
    return spec, p, dy, steam


def mode_dev(i):
    # Le curseur et la barre clignotent ensemble.
    on = i % 4 < 2
    face = TERM + ([(RR(68, 53, 86, 57.5, 1), CREAM)] if on else []) + SMILE
    spec = clicky(face=face, bar=CREAM if on else 0)
    return spec, 1 if i % 2 else 0, 0, None


def waves(i):
    """Les ondes qui sortent du casque : on entend le salon."""
    def ov(o):
        ph = i % 4
        for k in range(3):
            if k > ph:
                continue
            r = 4 + k * 4
            for a in range(-50, 51, 8):
                x = 116 + jsround(math.cos(math.radians(a)) * r)
                y = 50 + jsround(math.sin(math.radians(a)) * r * 1.3)
                rect(o, x, y, 2, 2, CREAM if k == ph else DGRAY)
    return ov


def headset(face, mic):
    """Clicky avec son casque-micro gris ; mic : couleur du bout du micro."""
    return clicky(face=face, add=[HB, CUPL, CUPR], extra=DISC_X + [(E(50, 69, 3, 2.6), mic)])


def mode_discord(i):
    mouth = [OPEN, MID, OPEN, MID, SMILE, MID, OPEN, SMILE][i]
    face = (BLINK if i == 4 else eyes(9, 11, 2, 1)) + mouth
    return headset(face, LGRAY if i % 2 else ORANGE), [0, 1, 0, 1, 0, 0, 1, 0][i], 0, waves(i)


def mode_mute(i):
    """DISCORD micro coupé : bouche fermée, micro éteint, mais il entend toujours."""
    face = (BLINK if i == 4 else eyes(9, 11, 2, 1)) + SMILE
    return headset(face, DGRAY), 0, 0, waves(i)


def mode_deaf(i):
    """DISCORD en sourdine, ou hors salon : ni parole ni ondes."""
    face = (BLINK if i == 6 else eyes(9, 11, 2, 1)) + SMILE
    return headset(face, DGRAY), [0, 0, 1, 1, 1, 0, 0, 0][i], 0, None


def mode_game(i):
    a = [0, -1, -1, 0, 1, 1, 0, 0][i]
    tx, ty = 64 + a * 11, 12 + abs(a)  # la boule et son contour restent dans le cadre
    st = LINE((64, 17), (tx, ty), 1.9)
    bl = E(tx, ty, 6, 6)
    btn = [(80, 72), (85, 76), (80, 80), (75, 76)][i % 4]
    spec = clicky(face=eyes(9, 11, a * 3, -1) + BROWS + SMILE, armL=HL, armR=HR, add=[BOOT, st, bl, PAD], extra=[
        (BOOT, DGRAY), (BOOT & (Y <= 17) & CHECK, LGRAY), (st, LGRAY), (bl, ORANGE),
        (RR(tx - 3.5, ty - 3.5, tx - 1, ty - 1, 1), CREAM), (PAD, LGRAY),
        (RR(45, 71, 49, 80, 0) | RR(43, 73.5, 51, 77.5, 0), DGRAY),
        (E(80, 72, 2, 2) | E(85, 76, 2, 2) | E(80, 80, 2, 2) | E(75, 76, 2, 2), ORANGE),
        (E(btn[0], btn[1], 2.2, 2.2), CREAM), (RR(59, 74, 63, 76, 1) | RR(65, 74, 69, 76, 1), DGRAY), (HL | HR, BLACK)])
    return spec, 1 if a == 0 else 0, 0, None


def note_glyph(o, x, y, c):
    rect(o, x, y + 7, 5, 4, c)
    rect(o, x + 4, y, 2, 9, c)
    rect(o, x + 6, y, 4, 2, c)
    rect(o, x + 8, y + 2, 2, 2, c)


def headphones(face):
    """Clicky avec son casque orange."""
    return clicky(face=face, add=[HB2, CL, CR], extra=[
        (U(HB2, CL, CR), ORANGE), (RR(26, 38, 30, 61, 0) | RR(98, 38, 102, 61, 0), LGRAY),
        (E(19, 49, 3, 6) | E(109, 49, 3, 6), BLACK)])


def mode_music(i):
    """En lecture : yeux fermés heureux, il hoche doucement la tête, des notes montent."""
    face = HAPPY + [((Y >= 61) & E(64, 61, 6, 5), CREAM)] + BLUSH

    def ov(o):
        for x, y0, ph in [(4, 60, 0), (114, 50, 3), (8, 30, 5)]:
            k = (i + ph) % 8
            y = y0 - k * 5
            if y < -6:
                continue
            note_glyph(o, x + (k % 2), y, DGRAY if k > 5 else ORANGE)
    return headphones(face), [0, 1, 2, 1, 0, 1, 2, 1][i], 0, ov


def mode_chill(i):
    """MUSIQUE sans lecture : casque sur la tête, visage normal."""
    face = (BLINK if i == 6 else eyes(9, 11, 2, 1)) + SMILE
    return headphones(face), [0, 0, 1, 1, 1, 0, 0, 0][i], 0, None


def mode_pc(i):
    wb = [9, 6, 2, 6, 9, 6, 2, 6][i]
    sw = [0, 1, 2, 1, 0, -1, -2, -1][i]
    wH = LINE((102, 97), (116 + sw, 63), 1.9)
    wHead = DIFF(E(118.5 + sw, 58, 6, 6), U(E(118.5 + sw, 58, 2.6, 2.6), TRI(118.5 + sw, 58, 123 + sw, 46, 128 + sw, 51)))
    spec = clicky(face=eyes(9, 11, 3, -1) + SMILE, add=[CAP, STEM, wH, wHead], extra=[
        (CAP, ORANGE), (CAP & (Y >= 20), DGRAY), (STEM, LGRAY),
        (E(64 - wb - 1, 9, wb, 2.4), LGRAY if i < 4 else DGRAY), (E(64 + wb + 1, 9, wb, 2.4), DGRAY if i < 4 else LGRAY),
        (E(64, 9, 2.4, 2.4), ORANGE), (DIFF(wH | wHead, ARMR0), LGRAY)])
    return spec, 0, 0, None


MODES = {
    'home': (170, 8, mode_home),
    'deep': (130, 6, mode_deep),
    'break': (170, 8, mode_break),
    'ready': (170, 8, mode_ready),
    'dev': (220, 8, mode_dev),
    'discord': (110, 8, mode_discord),
    'mute': (110, 8, mode_mute),
    'deaf': (200, 8, mode_deaf),
    'game': (120, 8, mode_game),
    'music': (170, 8, mode_music),
    'chill': (200, 8, mode_chill),
    'pc': (85, 8, mode_pc),
}
PRESS_P = [0, 4, 9, 9, 4, -3, 0]
PRESS_MS = [55, 55, 55, 55, 55, 55, 440]


# ---------------------------------------------------------------- construction de toutes les animations
def build_all():
    anims = {}
    for name, (ms, frames) in BASE.items():
        anims[name] = dict(ms=[ms] * len(frames), frames=[compose(s, p, dy, ov) for s, p, dy, ov in base_anim(frames)],
                           loop=name not in ('press', 'celebrate'))
    for name, (ms, n, fn) in MODES.items():
        frames = []
        for i in range(n):
            spec, p, dy, ov = fn(i)
            frames.append(compose(spec, p, dy, ov))
        anims[f'mode_{name}'] = dict(ms=[ms] * n, frames=frames, loop=True)
        spec0, _, _, ov0 = fn(0)
        anims[f'press_{name}'] = dict(ms=PRESS_MS, frames=[compose(spec0, p, 0, ov0) for p in PRESS_P], loop=False)
    return anims


# ---------------------------------------------------------------- export
def pal_img(a: np.ndarray, scale=1) -> Image.Image:
    im = Image.fromarray(a, 'P')
    flat = []
    for r, g, b, _ in PALETTE:
        flat += [r, g, b]
    im.putpalette(flat + [0] * (768 - len(flat)))
    im.info['transparency'] = 0
    if scale != 1:
        im = im.resize((a.shape[1] * scale, a.shape[0] * scale), Image.NEAREST)
        im.info['transparency'] = 0
    return im


def lvgl_bytes(a: np.ndarray) -> bytes:
    pal = b''.join(bytes([b, g, r, al]) for r, g, b, al in PALETTE + [(0, 0, 0, 0)] * (16 - len(PALETTE)))
    hi = a[:, 0::2].astype(np.uint8)
    lo = a[:, 1::2].astype(np.uint8)
    return pal + ((hi << 4) | lo).tobytes()


def c_array(name: str, data: bytes) -> str:
    lines = []
    for i in range(0, len(data), 24):
        lines.append('  ' + ', '.join(f'0x{b:02x}' for b in data[i:i + 24]) + ',')
    body = '\n'.join(lines)
    return (f'static const uint8_t {name}_map[] = {{\n{body}\n}};\n\n'
            f'const lv_image_dsc_t {name} = {{\n'
            f'  .header.magic = LV_IMAGE_HEADER_MAGIC,\n'
            f'  .header.cf = LV_COLOR_FORMAT_I4,\n'
            f'  .header.flags = 0,\n'
            f'  .header.w = {N},\n  .header.h = {N},\n  .header.stride = {N // 2},\n'
            f'  .data_size = sizeof({name}_map),\n  .data = {name}_map,\n}};\n\n')


def export(anims, out: Path, lvgl=True):
    (out / 'png' / 'frames').mkdir(parents=True, exist_ok=True)
    (out / 'preview').mkdir(parents=True, exist_ok=True)
    if lvgl:
        (out / 'lvgl').mkdir(parents=True, exist_ok=True)

    unique: dict[str, str] = {}      # hash -> id d'image unique
    unique_arrays: dict[str, np.ndarray] = {}
    manifest = dict(size=N, palette=['#%02X%02X%02X%s' % (r, g, b, '' if a else '00') for r, g, b, a in PALETTE],
                    format='I4 (4 bits par pixel, index 0 transparent)', animations={})

    for name, A in anims.items():
        ids = []
        for arr in A['frames']:
            h = hashlib.sha1(arr.tobytes()).hexdigest()[:12]
            if h not in unique:
                uid = f'{name}_{len([k for k in unique.values() if k.startswith(name + "_")])}'
                unique[h] = uid
                unique_arrays[uid] = arr
                pal_img(arr).save(out / 'png' / 'frames' / f'{uid}.png')
            ids.append(unique[h])
        sheet = np.concatenate(A['frames'], axis=1)
        pal_img(sheet).save(out / 'png' / f'{name}.png')
        gif = [pal_img(f, 2).convert('RGBA') for f in A['frames']]
        bg = [Image.alpha_composite(Image.new('RGBA', g.size, (0, 0, 0, 255)), g).convert('P', palette=Image.ADAPTIVE) for g in gif]
        bg[0].save(out / 'preview' / f'{name}.gif', save_all=True, append_images=bg[1:], duration=A['ms'], loop=0, disposal=2)
        manifest['animations'][name] = dict(frames=ids, durations_ms=A['ms'], loop=A['loop'])

    manifest['unique_images'] = len(unique_arrays)
    manifest['bytes_per_image'] = 64 + N * N // 2
    manifest['total_bytes'] = manifest['unique_images'] * manifest['bytes_per_image']
    (out / 'manifest.json').write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding='utf-8')
    export_svg(anims, out, manifest, unique_arrays)

    if lvgl:
        by_anim: dict[str, list[str]] = {}
        for uid in unique_arrays:
            by_anim.setdefault(uid.rsplit('_', 1)[0], []).append(uid)
        hdr = ['#pragma once', '#include "lvgl.h"', '', '/* Généré par tools/sprites/generate.py — ne pas modifier à la main. */', '',
               'typedef struct { const lv_image_dsc_t * const *frames; const uint16_t *ms; uint8_t count; bool loop; } clicky_anim_t;', '']
        for uid in unique_arrays:
            hdr.append(f'extern const lv_image_dsc_t clicky_{uid};')
        hdr.append('')
        table = ['#include "clicky_sprites.h"', '']
        for name, A in manifest['animations'].items():
            hdr.append(f'extern const clicky_anim_t clicky_anim_{name};')
            fr = ', '.join(f'&clicky_{u}' for u in A['frames'])
            ms = ', '.join(str(m) for m in A['durations_ms'])
            table += [f'static const lv_image_dsc_t * const {name}_frames[] = {{ {fr} }};',
                      f'static const uint16_t {name}_ms[] = {{ {ms} }};',
                      f'const clicky_anim_t clicky_anim_{name} = {{ {name}_frames, {name}_ms, {len(A["frames"])}, {"true" if A["loop"] else "false"} }};', '']
        (out / 'lvgl' / 'clicky_sprites.h').write_text('\n'.join(hdr) + '\n', encoding='utf-8')
        (out / 'lvgl' / 'clicky_anims.c').write_text('\n'.join(table), encoding='utf-8')
        for anim, uids in by_anim.items():
            src = ['#include "clicky_sprites.h"', '']
            for uid in uids:
                src.append(c_array(f'clicky_{uid}', lvgl_bytes(unique_arrays[uid])))
            (out / 'lvgl' / f'clicky_{anim}.c').write_text('\n'.join(src), encoding='utf-8')
    return manifest


def frame_paths(a: np.ndarray) -> str:
    """Une image -> un <path> par couleur, fait de rectangles horizontaux (runs)."""
    out = []
    for col in range(1, len(PALETTE)):
        d = []
        for y in range(N):
            row = a[y] == col
            if not row.any():
                continue
            x = 0
            while x < N:
                if row[x]:
                    x0 = x
                    while x < N and row[x]:
                        x += 1
                    d.append(f'M{x0} {y}h{x - x0}v1h-{x - x0}z')
                else:
                    x += 1
        if d:
            r, g, b, _ = PALETTE[col]
            out.append(f'<path fill="#{r:02X}{g:02X}{b:02X}" d="{"".join(d)}"/>')
    return ''.join(out)


def export_svg(anims, out: Path, manifest: dict, unique_arrays: dict):
    """Un SVG animé par animation : vectoriel, autonome, joue seul dans un navigateur ou un <img>.

    Chaque image unique est décrite une fois dans <defs>, puis chaque frame est un <use>
    affiché pendant sa durée grâce à une animation CSS en paliers (step-end).
    """
    (out / 'svg').mkdir(parents=True, exist_ok=True)
    for name, A in manifest['animations'].items():
        ids = A['frames']
        ms = A['durations_ms']
        total = sum(ms)
        loop = A['loop']
        defs = ''.join(f'<g id="{u}">{frame_paths(unique_arrays[u])}</g>' for u in dict.fromkeys(ids))
        css, uses, t = [], [], 0
        for i, (u, d) in enumerate(zip(ids, ms)):
            s, e = t / total * 100, (t + d) / total * 100
            t += d
            last = i == len(ids) - 1
            if not loop and last:
                kf = f'0%{{visibility:hidden}}{s:.4f}%{{visibility:visible}}100%{{visibility:visible}}'
            elif s == 0:
                kf = f'0%{{visibility:visible}}{e:.4f}%{{visibility:hidden}}100%{{visibility:hidden}}'
            else:
                kf = f'0%{{visibility:hidden}}{s:.4f}%{{visibility:visible}}{e:.4f}%{{visibility:hidden}}100%{{visibility:hidden}}'
            css.append(f'@keyframes k{i}{{{kf}}}.f{i}{{visibility:hidden;animation:k{i} {total}ms step-end {"infinite" if loop else "1 forwards"}}}')
            uses.append(f'<use href="#{u}" class="f{i}"/>')
        svg = (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {N} {N}" width="{N}" height="{N}" '
               f'shape-rendering="crispEdges"><title>Clicky · {name}</title>'
               f'<style>{"".join(css)}</style><defs>{defs}</defs>{"".join(uses)}</svg>')
        (out / 'svg' / f'{name}.svg').write_text(svg, encoding='utf-8')


def contact_sheet(anims, path: Path, scale=2):
    rows = list(anims.items())
    w = max(len(A['frames']) for _, A in rows) * N * scale
    h = len(rows) * N * scale
    im = Image.new('RGBA', (w, h), (0, 0, 0, 255))
    for r, (_, A) in enumerate(rows):
        for c, f in enumerate(A['frames']):
            im.alpha_composite(pal_img(f, scale).convert('RGBA'), (c * N * scale, r * N * scale))
    im.convert('RGB').save(path)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--out', default='out')
    ap.add_argument('--no-lvgl', action='store_true')
    ap.add_argument('--only', default='')
    ap.add_argument('--contact', default='', help='chemin d\'une planche contact PNG (aperçu global)')
    a = ap.parse_args()
    anims = build_all()
    if a.only:
        keep = set(a.only.split(','))
        anims = {k: v for k, v in anims.items() if k in keep}
    m = export(anims, Path(a.out), lvgl=not a.no_lvgl)
    if a.contact:
        contact_sheet(anims, Path(a.contact))
    print(f"{len(m['animations'])} animations, {m['unique_images']} images uniques, {m['total_bytes'] / 1024:.0f} Ko")


if __name__ == '__main__':
    main()
