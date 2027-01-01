"""Offline ink and gouache illustrations for the Qi path (Pillow + NumPy).

python -B tools/qi_art.py [ClassName ...]    # proofs in obj/qi-art
python -B tools/qi_art.py --install          # create missing files only
No external images, fonts, model weights or network access are used.
"""
import argparse
from contextlib import contextmanager
from math import atan2, cos, hypot, pi, radians, sin, tau
from pathlib import Path
from random import Random
import re

import numpy as np
from PIL import Image, ImageColor, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
PROOFS = ROOT / 'obj/qi-art'
DEST = ROOT / 'assets/images'
INK, DARK, CREAM = '131528', '1e2036', 'fff7d9'
JADE = ('134456', '227786', '5ad2c7', 'beffe2')
SKY = ('143456', '396eae', '69cde9', 'd7ffff')
GOLD = ('723332', 'c86832', 'ffbb51', 'fff1ae')
VIOLET = ('402455', '744587', 'cd82ca', 'ffe1d8')
FIRE = ('731f33', 'ca3828', 'ff7935', 'ffe68c')
MOSS = ('1a4642', '36876c', '9ade72', 'fbffaf')
RED = ('451a30', '8e2532', 'dd5139', 'ffb35b')
BRASS = ('592c30', 'a55331', 'e49843', 'ffdf83')
SKIN = ('592839', 'a64d3f', 'e18656', 'ffc787')
STEEL = ('1a253e', '30435c', '6994a0', 'c3ddd2')


def rgb(c):
    return ImageColor.getrgb('#' + c) if isinstance(c, str) else c


def mix(c, d, amount):
    return tuple(round(a + (b - a)*amount) for a, b in zip(rgb(c), rgb(d)))


def bezier(points, n=22):
    if len(points) == 3:
        a, b, c = points
        return [(s*s*a[0]+2*s*t*b[0]+t*t*c[0], s*s*a[1]+2*s*t*b[1]+t*t*c[1])
                for i in range(n+1) for t in [i/n] for s in [1-t]]
    a, b, c, d = points
    return [(s**3*a[0]+3*s*s*t*b[0]+3*s*t*t*c[0]+t**3*d[0],
             s**3*a[1]+3*s*s*t*b[1]+3*s*t*t*c[1]+t**3*d[1])
            for i in range(n+1) for t in [i/n] for s in [1-t]]


def points(path):
    """Absolute point pairs with optional quadratic or cubic curves."""
    if not isinstance(path, str):
        return path
    tokens = iter(re.findall(r'Q|C|-?\d+(?:\.\d+)?', path))
    out = []
    for x in tokens:
        if x in ('C', 'Q'):
            p = [(float(next(tokens)), float(next(tokens))) for _ in range(3 if x == 'C' else 2)]
            out.extend(bezier([out[-1]]+p)[1:])
        else:
            out.append((float(x), float(next(tokens))))
    return out


def curve(x, y, rx, ry, start=0, stop=tau, tilt=0, n=60):
    return [(x + rx*cos(t)*cos(tilt) - ry*sin(t)*sin(tilt),
             y + rx*cos(t)*sin(tilt) + ry*sin(t)*cos(tilt))
            for i in range(n+1) for t in [start+(stop-start)*i/n]]


def begin(name, w=500, h=380, tall=False, icon=False):
    global board, draw, mat, rng, noise, top, bot, output, scale, small
    seed = int.from_bytes(name.encode(), 'big') % 2147483629
    rng, noise = Random(seed), np.random.default_rng(seed)
    small = icon
    output = (600, 844) if tall else (w, h)
    scale = 4 if icon else 2
    size = tuple(n*scale for n in output)
    board = Image.new('RGBA' if icon else 'RGB', size)
    draw = ImageDraw.Draw(board, 'RGBA')
    s = size[0]/(128 if icon else 500)
    margin = (size[1]-380*s)/2 if not icon else 0
    mat = (s, 0, 0, s, 0, margin)
    top, bot = -margin/s, (size[1]-margin)/s


def loc(x, y):
    a, b, c, d, u, v = mat
    return round(a*x+c*y+u), round(b*x+d*y+v)


@contextmanager
def pose(x, y, angle=0, sx=1, sy=None):
    global mat
    old = mat
    a, b, c, d, _, _ = old
    r = radians(angle)
    sy = sx if sy is None else sy
    mat = ((a*cos(r)+c*sin(r))*sx, (b*cos(r)+d*sin(r))*sx,
           (c*cos(r)-a*sin(r))*sy, (d*cos(r)-b*sin(r))*sy, *loc(x, y))
    try:
        yield
    finally:
        mat = old


def shape(p, color, edge=None, width=2.6):
    a = [loc(x, y) for x, y in points(p)]
    if color:
        draw.polygon(a, fill=rgb(color))
    if edge:
        draw.line(a+[a[0]], fill=rgb(edge), width=max(1, round(width*hypot(*mat[:2]))), joint='curve')


def oval(x, y, rx, ry, col, edge=None, width=2.6, tilt=0):
    shape(curve(x, y, rx, ry, tilt=tilt), col, edge, width)


def stroke(p, col, w, ends=(0, 0), offset=0):
    """A tapered, offset brush following a curve, normal to its tangent."""
    a = points(p)
    hi, lo = [], []
    for i, (x, y) in enumerate(a):
        t = i/(len(a)-1)
        x0, y0 = a[max(0, i-1)]
        x1, y1 = a[min(len(a)-1, i+1)]
        r = atan2(y1-y0, x1-x0)
        f = ends[0]*(1-t) + ends[1]*t
        m = w*(f+(1-f)*sin(pi*t)**.78)/2
        hi.append((x-(m+offset)*sin(r), y+(m+offset)*cos(r)))
        lo.append((x+(m-offset)*sin(r), y-(m-offset)*cos(r)))
    shape(hi+lo[::-1], col)


def plume(p, pal=JADE, w=24, tail=0):
    stroke(p, pal[0], w*1.15, (tail, 0))
    stroke(p, pal[1], w, (tail, 0), -w*.04)
    stroke(p, pal[2], w*.63, (tail*.75, 0), -w*.13)
    stroke(p, pal[3], w*.17, (tail*.65, 0), -w*.31)


def glow(x, y, w, h, color, alpha=.8):
    """Localized wash, composited beneath the following ink strokes."""
    xx, yy = loc(x, y)
    dx, dy = round(w*hypot(*mat[:2])), round(h*hypot(*mat[2:4]))
    box = (max(0, xx-dx), max(0, yy-dy), min(board.width, xx+dx), min(board.height, yy+dy))
    if box[0] >= box[2] or box[1] >= box[3]:
        return
    u, v = (box[2]-box[0])//5+1, (box[3]-box[1])//5+1
    p = np.linspace((box[0]-xx)/dx, (box[2]-xx)/dx, u)[None, :]
    q = np.linspace((box[1]-yy)/dy, (box[3]-yy)/dy, v)[:, None]
    mask = Image.fromarray((255*alpha*np.maximum(0, 1-p*p-q*q)**3).astype('uint8'))
    board.paste(rgb(color), box, mask.resize((box[2]-box[0], box[3]-box[1]), Image.Resampling.BILINEAR))


def finish():
    if small:
        return board.resize(output, Image.Resampling.LANCZOS)
    # Bend the ink edges along a rough paper grain. Broad pigment variation and
    # diagonal dry-brush marks are separate from the high-frequency tooth.
    w, h = board.size
    def field(dx, dy=None):
        dims = (max(3, h//(dy or dx)), max(3, w//dx))
        a = noise.standard_normal(dims, dtype=np.float32)
        return np.asarray(Image.fromarray(a).resize((w, h), Image.Resampling.BICUBIC))
    y, x = np.ogrid[:h, :w]
    def drift():
        return np.rint(.93*field(19)+.62*field(7)+.45*field(3)+.28*field(1)).astype('int32')
    a = np.asarray(board)[(y+drift()).clip(0, h-1), (x+drift()).clip(0, w-1)].astype('float32')
    grain = field(42)*3.6 + field(15)*2.7 + field(6)*2.2 + field(2)*3.2 + field(1)*4
    brush = field(30, 4)[(y+x//2) % h, x]
    grain += (brush + 1.25*(brush > 1.05))*2.1
    edge = np.maximum(0, ((x-w*.5)/(w*.7))**2+((y-h*.48)/(h*.7))**2-.16)
    a *= (1-.32*edge[..., None])
    a += grain[..., None]*np.array([1., .96, .87], dtype=np.float32)
    return Image.fromarray(a.clip(0, 255).astype('uint8')).resize(output, Image.Resampling.LANCZOS).convert('RGBA')


def backdrop(cold, warm, cx=315, cy=150):
    board.paste(rgb(cold), (0, 0, *board.size))
    glow(cx, cy, 520, 640, warm, .95)
    for _ in range(45):
        x = rng.uniform(-140, 550)
        y = rng.uniform(top, bot+110)
        l = rng.uniform(60, 235)
        stroke([(x, y), (x+l*.33, y-l*.23), (x+.61*l, y-l*.2), (x+l, y-l*.49)],
               (*rgb(rng.choice([cold, warm])), rng.randint(12, 50)), rng.uniform(2, 36))


def spark(x, y, r, col=CREAM, tilt=-12):
    with pose(x, y, tilt, r):
        shape([(0, -1.35), (.11, -.13), (1, 0), (.1, .1), (0, 1.35), (-.08, .11), (-1, 0), (-.11, -.1)], col)


def gem(x, y, r, pal=JADE):
    oval(x, y, r, r*.96, pal[0], INK, r*.2)
    oval(x+.03*r, y-.09*r, .87*r, .8*r, pal[1])
    oval(x-.12*r, y-.23*r, .64*r, .54*r, pal[2])
    oval(x-.3*r, y-.42*r, .32*r, .21*r, CREAM, tilt=-.55)
    stroke(curve(x, y, .77*r, .76*r, .03, 1.74), pal[3], .17*r)


def shard(x, y, angle, size, pal=STEEL):
    with pose(x, y, angle, size/16):
        shape('-13 1 0 -7 17 -5 4 5 -8 9', pal[0], INK, 1.6)
        shape('-12 1 0 -6 16 -5 0 0 -7 6', pal[2])
        shape('-8 -1 1 -6 10 -5 4 -4', pal[3])


def burst(x, y, count, pal, dist=180, minimum=25, maximum=160):
    for i in range(count):
        with pose(x, y, rng.uniform(0, 360)):
            a = rng.uniform(minimum, maximum)
            n = rng.uniform(.3, 1.45)*dist
            w = rng.uniform(1, 8)
            shape([(a, 0), (a+n*.2, -w), (a+n, 0), (a+n*.25, .3*w)], rng.choice(pal))


def mountain(x, y, w, h, pal=STEEL, flip=1):
    with pose(x, y, 0, flip*w/100, h/100):
        shape('-54 100 -43 83 -36 80 -28 46 -21 53 -12 25 -8 24 1 0 7 9 13 35 18 27 33 71 39 65 60 100', pal[0])
        shape('1 0 -8 24 -12 25 -21 53 -28 46 -38 87 -14 56 -18 79 -2 40 -8 41 4 15', pal[1])
        shape('1 1 -7 24 -12 25 -18 46 -6 31 -10 42 3 17 -2 19', pal[2])
        shape('18 27 12 36 11 63 18 42 24 55', pal[1])
        shape('-26 51 -34 79 -23 59 -24 69 -21 54', pal[2])
        shape('7 24 5 54 -4 83 9 53', pal[1])


def ridge(y, h, pal, n=9):
    for i in range(n+1):
        mountain(500*i/n, y+rng.uniform(-h*.41, h*.45), rng.uniform(105, 190), h*1.45, pal, rng.choice([-1, 1]))


def bracer():
    shape('-74 205 -56 19 39 5 94 205', STEEL[0], INK, 5)
    shape('-52 26 29 23 66 190 -45 201', STEEL[1])
    for k in range(4):
        with pose(0, 29+k*38, 0, 1+k*.075):
            shape('-62 -13 Q-20 15 51 -9 60 17 Q-9 51 -68 10', '452635', INK, 3)
            shape('-60 -10 Q-12 14 50 -7 56 12 Q-7 34 -64 6', 'a44134')
            stroke('-61 -10 Q-6 17 55 -8', 'fe9350', 5)
            shape('-38 8 -8 14 30 7 9 17 -25 19', 'da5a39')
    shape('-62 -25 Q-13 0 47 -27 56 2 Q2 44 -67 3', BRASS[0], INK, 4)
    shape('-60 -22 Q-10 0 46 -25 48 -9 Q-5 23 -64 -5', BRASS[2])
    stroke('-58 -20 Q-5 2 49 -24', BRASS[3], 6)
    shape('-25 -8 -5 -28 20 -7 -4 22', BRASS[2], INK, 2.6)
    gem(-4, -5, 11)


def fist():
    backdrop('11172c', '566581', 344, 116)
    for i in range(8):
        y = 50+i*45
        plume([(-50, y+55), (38, y+4), (120, y+14), (300, y-82)], JADE if i%2 else SKY, 35 if i%2 else 14)
    glow(327, 120, 224, 195, 'f68d3b')
    burst(318, 130, 49, GOLD, 220, 0, 100)
    for i in range(16):
        a = rng.uniform(-1.6, 1.25)
        l = rng.uniform(90, 212)
        shard(300+cos(a)*l, 144+sin(a)*l, rng.uniform(0, 360), rng.uniform(5, 29))
    with pose(179, 245, 48, 1.18):
        shape('-48 63 -52 -5 -95 -77 -90 -124 -63 -144 -3 -167 68 -150 92 -103 67 -42 39 14 45 57', SKIN[0], INK, 5)
        shape('-45 59 -47 5 -84 -72 -69 -104 52 -116 68 -66 32 6 40 45', SKIN[1])
        shape('-38 35 -46 1 -81 -81 -45 -69 1 -14 -11 -42 37 -33 25 5', SKIN[2])
        for j, (x, y, angle, s) in enumerate([(61, -129, 16, .8), (19, -145, 4, .95), (-29, -143, -6, 1.06), (-72, -120, -16, 1)]):
            with pose(x, y, angle, s):
                shape('-23 6 Q-24 -21 -10 -24 12 -23 24 -12 26 30 19 56 1 66 -22 54 -27 30', SKIN[1], INK, 3.5)
                shape('-21 2 -12 -20 10 -21 19 -11 16 23 4 38 -15 41 -22 27', SKIN[2])
                shape('-21 0 -11 -20 9 -21 21 -10 14 9 3 2 -19 12', SKIN[3])
                stroke('-23 -1 Q-6 -37 24 -10', CREAM, 6)
                stroke('-21 35 Q-4 31 10 34', SKIN[0], 2.5)
                stroke('-7 38 Q-1 37 12 39', SKIN[0], 1.7)
                shape('16 17 23 2 24 24 11 54', SKIN[0])
        shape('56 -27 Q87 -55 77 -77 58 -98 8 -87 -23 -83 Q-37 -70 -19 -56 21 -45 36 -15', SKIN[1], INK, 4)
        shape('72 -62 58 -90 8 -83 -25 -80 -15 -67 35 -61 46 -39', SKIN[2])
        shape('-19 -81 3 -83 10 -71 5 -62 -18 -66 -25 -74', SKIN[3], SKIN[0], 2)
        stroke('1 -83 Q51 -105 74 -76', SKIN[3], 7)
        stroke('-40 -27 Q-22 -20 -15 18', SKIN[1], 4)
        bracer()
    plume('-44 271 C44 224 136 281 225 192 Q152 277 87 269', JADE, 26)
    plume('73 412 C169 301 269 341 341 161 Q310 264 275 278', GOLD, 25)
    spark(334, 78, 26)


def pauldron(x, y, a, flip=1, s=1, pal=JADE):
    with pose(x, y, a, s*flip, s):
        for i in (2, 1, 0):
            with pose(8*i, 24*i, -5*i, 1-i*.025):
                shape('-18 3 Q25 -24 67 -18 105 -41 94 -6 114 6 88 29 3 38', pal[0], INK, 4)
                shape('-13 3 Q29 -17 69 -13 98 -33 88 -6 103 5 64 9 26 21', pal[1])
                shape('-12 6 Q15 -16 62 -12 39 -5 80 -9 19 12', pal[2])
                shape('2 27 84 14 110 5 88 25 3 36', BRASS[1], INK, 2.3)
                stroke('1 30 Q75 22 106 8', BRASS[3], 4)
                oval(72, 1, 5, 5, GOLD[2], INK, 1.7)
        shape('-24 8 11 -36 Q52 -26 96 -70 81 -30 97 -35 59 1 9 21', pal[1], INK, 4)
        shape('-20 8 12 -32 Q59 -25 92 -64 62 -17 18 -6', pal[2])
        stroke('-10 -4 Q64 -19 97 -68', pal[3], 7)
        shape('-12 7 4 2 Q62 -7 86 -28 57 -1 8 17', BRASS[2])


def cuirass():
    backdrop('0d1526', '146679')
    glow(220, 173, 305, 268, 'a3ffe3')
    for i in range(5):
        plume(curve(255, 175, 220+i*15, 108+i*16, 2, 5.85, -.4), JADE, 17+i*3)
    with pose(245, 173, -10, 1.02):
        pauldron(-78, -61, -8, -1, .91)
        shape('-99 -57 -55 -89 50 -92 113 -53 79 72 92 132 1 165 -95 122 -75 68', JADE[0], INK, 6)
        for j in [3, 2, 1, 0]:
            with pose(0, 24+j*27, 0, 1+j*.03):
                shape('-85 -7 0 11 84 -6 81 24 3 52 -81 23', JADE[1], INK, 3.6)
                shape('-82 1 -13 19 -1 36 75 12 81 21 1 47 -78 22', JADE[0])
                shape('-76 7 -25 19 -57 20 -80 14', JADE[2])
                for k in range(-3, 4):
                    stroke([(k*20, 6-abs(k)*3), (k*20+1, 30-abs(k)*7), (k*20-1, 47-abs(k)*7)], INK, 2.2)
                stroke([(-79, 20), (-21, 40), (0, 47), (64, 28), (81, 22)], GOLD[2], 4)
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                shape('0 4 66 -77 107 -56 91 10 2 63 -7 27', JADE[1], INK, 4)
                shape('0 20 79 -47 88 -23 48 15 7 47', JADE[2])
                shape('7 23 80 -40 41 3 69 -9 7 41', JADE[3])
                shape('0 -35 66 -95 92 -75 37 -5 8 18', BRASS[0], INK, 3)
                shape('3 -26 65 -88 79 -77 41 -24 4 6', BRASS[2])
                stroke('3 -24 Q66 -83 66 -93', BRASS[3], 7)
        oval(0, -88, 61, 31, BRASS[2], INK, 4)
        oval(0, -90, 51, 22, INK)
        plume('-28 -83 Q-6 -102 -25 -117 Q-53 -149 -14 -170 Q-31 -134 4 -130 C28 -118 20 -85 13 -79', JADE, 25)
        pauldron(64, -57, 8, 1, 1.18)
        shape('0 -48 33 0 2 59 -36 0', BRASS[2], INK, 4)
        shape('0 -41 -1 50 -31 0', BRASS[3])
        gem(0, 0, 23)
        spark(-6, -11, 14)
    plume('31 260 C153 391 420 210 514 178 C436 218 458 254 349 255', JADE, 21)
    plume('113 356 Q327 328 408 257 Q364 315 260 336', SKY, 14)


def collector():
    backdrop('15152b', '5d4753', 307, 164)
    glow(242, 203, 259, 241, 'e49a48')
    for j in range(2):
        plume(curve(235, 165, 255+j*11, 121+32*j, .37+j*2, 4.85, -.47), JADE, 22-j*8)
    with pose(238, 187, -24, 1.05):
        for side in (-1, 1):
            for i in range(3):
                with pose(60-i*46, side*40, (i-1)*side*30, 1, side):
                    shape('0 -22 25 17 0 56 -43 68 -72 99 -53 57 -11 45 2 15 -14 -4', BRASS[1], INK, 3)
                    shape('11 -1 20 16 -1 53 -47 64 -15 51 -6 48 7 16', BRASS[3])
                    gem(0, 49, 7, GOLD)
        oval(-48, 0, 115, 97, JADE[0], INK, 5)
        oval(-52, -7, 108, 86, JADE[1])
        oval(-67, -20, 90, 71, JADE[2])
        shape('-155 -3 Q-134 59 -67 62 Q-3 69 35 5 Q23 90 -49 91 Q-136 90 -155 -3', JADE[0])
        stroke('-151 -33 Q-104 -118 -19 -76', 'ddffe0', 13)
        stroke('-143 -35 Q-105 -93 -39 -78', CREAM, 4)
        for i, col in enumerate([JADE[1], JADE[3], CREAM]):
            stroke([(-50+(.5+7*t)*cos(t), -10+(.5+6*t)*sin(t)) for t in np.linspace(.1, 12.6, 135)], col, (26, 14, 3)[i])
        spark(-87, -66, 16)
        for j in range(2):
            with pose(9+40*j, 0, 0, 1-j*.13):
                shape('-56 -93 Q-17 -80 15 -46 39 -8 31 57 -23 90 -42 74 Q20 -5 -56 -93', BRASS[0], INK, 3)
                shape('-49 -89 Q42 -11 -35 76 Q15 52 17 13 Q21 -43 -49 -89', BRASS[2])
                stroke('-48 -86 Q-5 -46 0 6', BRASS[3], 7)
                gem(18, -9, 8, SKY)
        oval(66, 0, 48, 64, STEEL[0], INK, 4)
        shape('37 -48 78 -64 97 -39 108 0 82 35 60 13', STEEL[1])
        stroke('40 -46 Q76 -68 98 -36', STEEL[3], 7)
        for s in (-1, 1):
            with pose(89, s*19, 0, 1, s):
                stem = '6 5 C37 25 62 106 111 55'
                stroke(stem, INK, 8, (1, .5))
                stroke(stem, BRASS[2], 4, (1, .5))
                gem(111, 55, 7, GOLD)
                shape('10 -9 Q31 -28 45 0 25 -6 5 12', BRASS[2], INK, 3)
                gem(0, 9, 17 if s==1 else 14, GOLD)
    plume('511 267 C447 218 461 161 395 159 C341 158 332 131 349 137 Q407 150 438 118', JADE, 27)
    plume('503 51 Q445 107 407 96 Q378 76 354 120', GOLD, 14)
    spark(372, 121, 16)


def palm():
    backdrop('142037', '366480', 173, 195)
    glow(185, 159, 256, 244, '8bfaed')
    burst(186, 187, 46, JADE[1:], 230, 45, 182)
    for j in range(3):
        plume(curve(178, 157, 167+j*31, 121+j*26, .3+j*.4, 5.92-j*.3, -.86), SKY, 20-j*3)
    with pose(294, 280, -28, 1.15):
        # An open, flexed palm. The thumb and thenar pad lead the thrust.
        shape('-44 36 -52 -9 Q-92 -64 -78 -100 -83 -152 Q-79 -178 -60 -163 -47 -123 -50 -201 Q-42 -225 -24 -204 -14 -134 -12 -228 Q-1 -249 14 -228 19 -137 31 -206 Q50 -221 56 -198 53 -119 65 -83 94 -120 Q111 -133 122 -119 105 -82 87 -54 49 -5 39 48', SKIN[1], INK, 4.8)
        shape('-37 10 -66 -51 -52 -85 -75 -108 -79 -151 Q-71 -172 -62 -155 -48 -116 -29 -96 -45 -194 Q-36 -213 -27 -198 -13 -126 1 -107 -8 -211 Q-4 -242 10 -221 12 -133 24 -106 33 -197 Q45 -212 51 -197 42 -104 54 -84 22 -67 6 -32 -3 -6', SKIN[2])
        shape('-67 -121 -79 -151 -67 -163 -60 -153 -51 -125 -65 -137 -60 -109', SKIN[3])
        shape('-45 -193 -41 -209 -30 -203 -27 -171 -37 -176 -32 -147', SKIN[3])
        shape('-9 -220 0 -234 9 -224 8 -171 -1 -185 1 -153', SKIN[3])
        shape('34 -197 46 -207 50 -195 44 -145 39 -158 27 -134', SKIN[3])
        shape('-56 -93 -28 -116 15 -110 50 -95 36 -85 22 -91 -30 -80 -43 -44 -59 -63', SKIN[3])
        shape('18 -16 Q22 -69 61 -78 94 -117 117 -119 98 -86 67 -52 40 -12', SKIN[2])
        stroke('13 -17 Q25 -77 70 -84', SKIN[0], 3.6)
        stroke('-66 -73 Q-15 -98 27 -77', SKIN[0], 3)
        stroke('-58 -69 Q-37 -31 7 -33', SKIN[0], 2.7)
        stroke('60 -70 Q91 -118 120 -117', SKIN[3], 7)
        for x, y in [(-72, -129), (-37, -169), (1, -194), (41, -170)]:
            for k in (0, 21):
                stroke([(x-9, y+k), (x, y+k-2), (x+10, y+k+1)], SKIN[0], 2)
        bracer()
    glow(256, 207, 94, 97, 'fff2be', .8)
    plume('267 213 C316 175 208 144 213 225 C216 269 326 283 370 208 Q409 140 332 90', JADE, 15)
    plume('260 197 C199 260 123 203 44 238 Q95 215 99 207', JADE, 21)
    spark(247, 206, 42)


def arrow(x, y, angle, s=1, broken=False):
    with pose(x, y, angle, s):
        shape('-174 -3 -26 -4 -12 0 -32 5 -177 4', 'a84931', INK, 2.7)
        stroke('-176 -2 Q-102 -3 -31 -2', GOLD[2], 2.4)
        for f in (-1, 1):
            with pose(0, 0, 0, 1, f):
                shape('-169 2 -185 16 -164 13 -155 9 -160 15 -136 3', RED[2], INK, 1.6)
        if not broken:
            shape('-42 -15 0 0 -46 14 -34 1', STEEL[1], INK, 2)
            shape('-39 -12 -2 0 -34 1', CREAM)
            for i in range(3):
                oval(-40-i*5, 0, 3, 6, BRASS[2], INK, 1)


def guard():
    backdrop('122234', '459486', 269, 97)
    glow(243, 131, 279, 237, 'b8ffbe')
    for x, y, a in [(94, 167, 19), (168, 107, 50), (380, 123, 135), (440, 207, 145)]:
        arrow(x, y, a, 1.3)
        burst(x, y, 12, GOLD[1:], 50, 0, 22)
        spark(x, y, 18)
    for side, x, y in [(1, 167, 193), (-1, 325, 183)]:
        with pose(x, y, -41*side, side*1.43, 1.43):
            shape('-44 19 -56 -37 -50 -70 -31 -84 15 -91 41 -63 49 -22 30 15', STEEL[0], INK, 4)
            for i in range(4):
                with pose(-40+i*22, -68-4*i, 3):
                    shape('-12 -2 2 -13 12 -9 13 28 -3 38 -13 21', STEEL[1], INK, 2)
                    shape('-11 0 1 -12 12 -7 5 6 -10 11', STEEL[2])
            shape('-59 -21 Q-18 -29 4 -60 26 -62 27 -45 -2 -10 -23 -4', STEEL[1], INK, 3)
            bracer()
    for i in range(3):
        plume(curve(257, 288, 195+i*22, 183+i*20, 2.84+.37*i, 6.8-.2*i, .08), JADE, 18-i*3)
    plume('36 308 Q213 381 437 269 Q396 300 359 299', MOSS, 24)
    spark(174, 106, 27)


def peak(x, y, s=1, pal=STEEL):
    with pose(x, y, 0, s):
        shape('-166 39 -153 15 -108 6 -92 -4 19 1 130 -12 114 2 162 6 138 57 77 117 80 74 4 163 -26 118 -84 97 -122 55', pal[0], INK, 2)
        shape('-150 21 -108 6 -90 -2 37 2 124 -10 84 7 146 6 76 16 -35 22', pal[2])
        shape('-80 4 19 3 9 13 -46 15 41 10 80 1 123 -9 58 4 39 5', pal[3])
        shape('-30 20 83 15 43 23 11 93 17 48 -11 76 8 29 -60 43 -138 30', pal[1])
        shape('77 20 148 9 110 54 125 26 82 78 98 33', pal[1])
        shape('-122 27 -88 33 -36 83 -66 62', pal[1])


def hermit(x, y, s=1, robes=RED):
    with pose(x, y, 0, s):
        # Seen from behind, knees and wide sleeves crossed on the ledge.
        plume('0 -99 C43 -153 64 -80 118 -131 Q117 -103 94 -101 Q123 -99 145 -120', robes, 11)
        oval(3, -148, 13, 15, INK)
        oval(1, -122, 23, 27, INK)
        stroke('-12 -139 Q3 -133 19 -138', GOLD[2], 4)
        shape('-15 -110 -31 -92 -44 -89 -61 -42 -94 -26 -72 0 -38 7 66 4 89 -8 93 -27 62 -44 44 -88 15 -104', INK, INK, 4)
        shape('-25 -94 -43 -82 -66 -35 -87 -26 -49 -13 -21 -48 -28 -30 15 -38 39 -79 14 -94', robes[0])
        shape('-17 -101 -42 -84 -60 -38 -35 -67 -47 -43 -5 -65 32 -89', robes[1])
        shape('-34 -86 -4 -67 26 -90 8 -93 -9 -84 -20 -94', robes[2])
        shape('-44 -77 -68 -31 -89 -25 -77 -34 -56 -71', robes[3])
        shape('37 -85 56 -39 84 -23 78 -10 53 -25 28 -71', robes[1])
        stroke('-37 -28 Q-11 -37 33 -34', BRASS[2], 4)
        shape('-20 -119 Q-4 -56 -24 -31 7 -47 4 -66 13 -55 10 -88 23 -127', INK)
        stroke('-10 -126 Q-7 -81 -16 -66', STEEL[1], 5)


def breath():
    backdrop('242138', 'f09757', 208, 128)
    glow(204, 132, 175, 186, 'ffe793')
    oval(200, 126, 79, 79, 'ffeba7')
    ridge(193, 128, ('8f5658', 'c57d58', 'ffb964'))
    ridge(251, 140, ('43374c', '78445a', 'df885b'))
    for i in range(6):
        y = rng.uniform(142, 295)
        stroke([(0, y), (115, y-11), (202, y+4), (520, y-12)], 'ffbe77', rng.uniform(2, 12))
    mountain(-36, 75, 221, 334)
    mountain(517, 4, 240, 381, STEEL, -1)
    peak(239, 293, 1.14)
    hermit(248, 290, 1.28, SKY)
    plume('14 209 C80 349 360 339 430 217 Q488 140 372 122', JADE, 16)
    plume('411 82 C273 43 132 149 185 221 Q198 242 230 226', GOLD, 12)
    glow(250, 221, 39, 34, 'ffdc71')
    spark(249, 217, 14)


def explode():
    backdrop('260f25', 'a5232b', 245, 224)
    glow(259, 190, 327, 292, 'de3e1e')
    burst(252, 186, 78, FIRE, 428, 4, 133)
    for x, y, a, f in [(122, 98, -20, -1), (362, 158, 24, 1)]:
        pauldron(x, y, a, f, 1.13)
    for i in range(17):
        a = rng.uniform(0, tau)
        r = rng.uniform(94, 224)
        shard(253+cos(a)*r, 182+sin(a)*r, rng.uniform(0, 360), rng.uniform(13, 45), JADE)
    for j in range(11):
        with pose(246, 188, j*32, rng.uniform(.66, 1.48)):
            shape('0 0 85 -29 64 -5 184 -31 88 18 119 29 24 43', FIRE[2])
            shape('0 0 57 -18 45 -2 142 -16 54 16 69 24 0 25', GOLD[2])
    burst(252, 186, 30, GOLD[2:], 144, 3, 40)
    glow(248, 179, 143, 148, 'fff398', .92)
    for a in range(0, 360, 29):
        with pose(253, 181, a, rng.uniform(.68, 1.2)):
            shape('0 -40 130 9 36 6 21 39 0 50', 'fff5c9')
    for x, y, a in [(47, 218, 12), (102, 301, -46), (353, 71, -39), (420, 291, -55), (212, 18, 53)]:
        shard(x, y, a, 39, STEEL)
    plume('44 332 Q209 381 409 218 Q374 254 374 263', FIRE, 24)


def exhale():
    backdrop('151128', '694374', 304, 157)
    glow(302, 169, 236, 259, 'ff9145')
    for i in range(7):
        with pose(-18, 167, rng.uniform(-24, 24), rng.uniform(.8, 1.25)):
            plume('-14 -15 Q57 23 147 -34 Q74 56 22 58', VIOLET, 41)
    # An anonymous Qi adept raises a white brow and exhales a sweeping gust.
    shape('-6 386 53 275 96 257 99 181 77 76 152 15 252 47 283 98 285 142 315 176 290 188 293 201 283 211 292 230 269 263 212 275 215 343 174 392', SKIN[0], INK, 5)
    shape('105 123 163 33 251 52 279 97 275 143 309 174 280 181 289 193 277 199 252 202 284 211 283 232 266 249 220 242 179 179', SKIN[2])
    shape('188 56 245 60 276 98 272 124 248 110 203 121 238 106', SKIN[3])
    shape('184 165 238 136 270 143 260 161 228 173 243 210', SKIN[1])
    shape('236 173 253 165 274 187 257 194', SKIN[3])
    shape('277 137 283 149 309 174 282 170', SKIN[3])
    shape('188 100 232 126 276 125 257 147 236 149 215 137', INK)
    shape('225 128 265 129 255 142 241 141', CREAM)
    oval(254, 134, 5, 8, INK)
    shape('278 106 Q217 111 184 69 194 96 146 51 Q155 108 223 121 267 116', 'fff4c9', INK, 3.5)
    shape('169 78 203 105 224 106 199 91 236 107 265 108 228 116 191 103', 'c4a684')
    shape('-14 54 Q50 44 75 -30 178 -12 Q266 17 286 87 241 53 191 51 Q158 64 161 140 154 236 80 279 95 242 46 262 70 233 -8 247', INK)
    for i in range(6):
        y = 29+i*25
        stroke(bezier([(181-i*6, 32+i*6), (105, y-4), (75, y+55), (-33, y+60)]), STEEL[1 if i%2 else 2], 9+i*2)
    shape('135 178 Q167 237 212 237 178 208 223 238 259 226 289 221 Q263 305 162 304 203 283 102 305 Q154 244 135 178', STEEL[2], INK, 4)
    stroke('131 284 Q242 269 283 226', STEEL[3], 17)
    shape('-19 382 57 273 171 310 240 283 259 389', RED[0], INK, 5)
    shape('-2 352 37 304 163 339 221 298 159 367', RED[2])
    stroke('20 298 Q124 337 171 331', GOLD[2], 6)
    plume('283 204 C336 207 393 110 483 133 Q406 132 449 80 Q482 55 532 73', GOLD, 52)
    plume('278 206 C368 146 428 327 528 190 Q504 252 456 264', JADE, 43)
    stroke('281 204 Q404 211 513 155', CREAM, 10)
    glow(300, 201, 54, 40, 'ffe8ac')
    spark(300, 204, 13)


def beetle():
    backdrop('211b30', 'a7613d', 296, 123)
    glow(309, 146, 212, 229, 'ffcb74')
    arrow(247, 93, 61, 1.25, True)
    arrow(351, 108, 139, 1.14, True)
    for i in range(14):
        shard(rng.uniform(120, 379), rng.uniform(0, 110), rng.uniform(0, 360), rng.uniform(3, 20))
    peak(216, 314, 1.51)
    with pose(218, 203, -11, 1.05):
        for x, y, a in [(-83, 34, 17), (-12, 52, -21), (55, 31, -39)]:
            with pose(x, y, a):
                shape('-25 -8 1 39 -21 82 8 104 44 89 10 92 -4 79 19 38 14 10', BRASS[0], INK, 4)
                shape('12 19 15 38 -9 77 -7 61 3 36', BRASS[2])
                gem(8, 41, 9, GOLD)
        oval(-25, 0, 119, 71, INK)
        for i in range(3):
            with pose(-81+i*51, 1, -8+i*4):
                shape('-61 13 Q-53 -82 35 -89 Q-13 -11 27 62 -31 30 -28 57', STEEL[0], INK, 4)
                shape('-56 9 Q-51 -69 29 -85 Q-18 -37 -9 18 -23 -17 -27 24', STEEL[1])
                shape('-52 -12 Q-26 -66 19 -79 -28 -33 -24 -49', STEEL[3])
                stroke('33 -87 Q-31 -16 23 60', GOLD[2], 10)
                stroke('33 -88 Q-39 -17 19 52', GOLD[3], 4)
        shape('20 33 Q21 -47 74 -51 130 -23 119 38 92 59 53 54', STEEL[0], INK, 4)
        shape('90 24 139 33 119 42 133 58 97 48', BRASS[2], INK, 3)
        gem(83, 22, 15, FIRE)
        shape('-8 -74 Q41 -118 85 -59 125 -25 177 -112 172 -78 204 -94 Q169 8 93 -8 39 -28 24 37', BRASS[1], INK, 4)
        shape('-1 -74 Q38 -110 83 -53 129 -19 174 -102 168 -68 195 -88 Q130 -9 71 -47 24 -78 30 -12', BRASS[2])
        stroke('1 -76 Q40 -112 85 -54 Q131 -29 177 -109', GOLD[3], 8)
        shape('88 -34 Q130 -15 172 -56 145 -18 118 -19', GOLD[3])
    spark(247, 102, 33)
    spark(350, 101, 23)
    plume('4 189 Q101 354 321 301 Q217 349 61 277', GOLD, 18)


def leaf(x, y, a, s=1, pal=MOSS):
    with pose(x, y, a, s):
        shape('0 0 Q-6 -42 88 -35 Q42 14 0 0', pal[0], INK, 2.2)
        shape('1 -2 Q4 -38 85 -34 Q45 -31 1 -2', pal[2])
        shape('12 -1 Q40 -19 78 -29 46 -4 16 1', pal[1])
        stroke('0 -2 Q15 -26 73 -33', pal[3], 2.3)


def wing(pal, eye=False):
    shape('-1 3 Q51 -83 137 -76 Q155 -74 179 -95 168 -61 151 -50 167 -51 143 -27 111 -20 122 -16 Q85 4 3 9', pal[0], INK, 3)
    shape('1 3 Q58 -76 138 -71 174 -90 Q121 -33 56 -26 104 -33 149 -46 129 -22 18 0 67 -5 99 -10 81 1', pal[2])
    stroke('2 1 Q59 -82 137 -74 Q152 -74 176 -92', pal[3], 8)
    for i in range(5):
        with pose(25+i*19, -5-4*i, 6*i):
            stroke('0 0 Q12 -19 15 -35', pal[1], 2.5)
    if eye:
        oval(101, -49, 24, 14, INK, tilt=-.32)
        oval(102, -51, 18, 9, BRASS[2], tilt=-.32)
        gem(103, -51, 9, VIOLET)


def sunrise():
    backdrop('46223a', 'f9823c', 244, 158)
    glow(253, 175, 275, 264, 'ffd882')
    burst(251, 163, 30, ('ffce70', 'ffb654'), 310, 45, 128)
    oval(257, 167, 112, 112, 'fff1a5')
    ridge(251, 150, ('7a3942', 'bb5843', 'f77f47'))
    for x, y, a, s in [(180, 316, 207, 1.8), (255, 339, -18, 2.5), (151, 405, 186, 2.4), (276, 378, 12, 2.8), (223, 298, -47, 1.1)]:
        leaf(x, y, a, s)
    stroke('171 396 Q257 292 273 239', MOSS[0], 18)
    stroke('171 391 Q257 292 273 239', MOSS[2], 6)
    with pose(243, 174, 12, 1.03):
        for side in (-1, 1):
            with pose(0, 7, 0, side, 1):
                with pose(10, -6, 32, .91):
                    wing(GOLD)
                with pose(6, -17, -6):
                    wing(RED)
                stroke('8 -26 Q15 -86 51 -81', INK, 5)
                gem(51, -81, 5, GOLD)
        for i in range(6, 0, -1):
            oval(0, i*14, 27-3*i, 14, BRASS[2], INK, 3)
            stroke([(-21+3*i, i*14), (0, i*14+6), (22-3*i, i*14-2)], BRASS[0], 4)
        oval(0, -15, 30, 35, RED[0], INK, 4)
        gem(0, -7, 19, GOLD)
        for side in (-1, 1):
            gem(side*18, -39, 11, JADE)
    plume('71 228 Q159 314 276 248 Q341 187 422 200', GOLD, 14)
    spark(239, 171, 16)


def wind():
    backdrop('10223b', '32898c', 335, 140)
    ridge(261, 160, ('173249', '255168', '4a8291'))
    for i in range(4):
        y = 69+i*58
        plume(bezier([(-26, y+38), (240, y+56), (330, y-126), (540, y-65)]), JADE, 15+i*3)
    # Pennants are bent in the same direction by a single passing wind Gu.
    for x, y, a, s in [(485, 189, 18, .79), (373, 267, 8, .57), (222, 323, 19, .4)]:
        with pose(x, y, a, s):
            shape('-5 -15 3 -16 9 248 -3 245', BRASS[1], INK, 3)
            gem(-1, -19, 9, GOLD)
            shape('0 0 Q-84 -41 -148 7 -232 4 -198 26 -229 38 Q-116 22 -96 61 -1 84', RED[0], INK, 3)
            shape('-5 3 Q-90 -30 -147 11 -218 7 -165 19 -189 24 Q-103 7 -24 62', RED[2])
            stroke('-4 7 Q-77 -21 -146 14', GOLD[2], 5)
    with pose(246, 158, -18, 1.03):
        for side in (-1, 1):
            with pose(-12, 2, 0, -1, side):
                with pose(0, 1, 6, .87):
                    wing(MOSS)
                with pose(22, 0, -19, .95):
                    wing(JADE)
        for i in range(9, 0, -1):
            with pose(-21*i, 4*sin(i*.7), 76, 1-i*.054):
                shape('-14 -18 0 -10 13 -17 10 9 0 23 -11 8', JADE[1], INK, 3)
                shape('-12 -14 -3 -9 1 12 -7 6', JADE[3])
        oval(7, -1, 47, 27, MOSS[1], INK, 4)
        shape('-25 -6 -68 -26 -4 -17 18 -32 51 -9 25 16 -7 11', MOSS[2], INK, 3)
        stroke('-59 -22 Q6 -12 15 -27', MOSS[3], 5)
        gem(48, -11, 17, GOLD)
        gem(42, 15, 23, GOLD)
    plume('-31 336 C136 266 320 315 395 115 Q414 63 520 78', JADE, 19)
    for x, y, a, s in [(80, 60, 48, .65), (59, 300, 19, .7), (137, 356, 11, .45), (346, 170, -26, .6), (432, 56, 38, .54)]:
        leaf(x, y, a, s, GOLD)


def transmute():
    backdrop('17172e', '855693', 217, 157)
    glow(266, 226, 243, 254, 'edaacc')
    for j in range(3):
        plume(curve(262, 185, 252-j*20, 146-j*20, .77+j, 5.82, .38), VIOLET, 35-j*6)
    with pose(223, 194, 31, 1.1):
        for side in (-1, 1):
            with pose(0, -7, 0, side, 1):
                stroke('0 -28 Q0 -102 60 -96', INK, 5)
                gem(60, -96, 8, VIOLET)
                with pose(5, 11, 54, .78):
                    wing(VIOLET, True)
                with pose(2, 5, -7, 1, 1.18):
                    wing(JADE if side==1 else VIOLET, True)
                plume('20 36 Q21 113 91 113 Q146 104 123 58', GOLD if side==1 else VIOLET, 12)
        shape('0 -58 Q46 -3 0 98 Q-48 2 0 -58', INK)
        for j in range(6):
            gem(0, j*17-7, 13-j*1.65, GOLD)
        gem(0, -28, 16, VIOLET)
    for i, col in enumerate((JADE, GOLD, VIOLET)):
        with pose(295, 161, (i-1)*31, 1.01):
            plume('0 30 C72 6 67 -52 152 -40 Q119 -36 135 -16 Q170 19 225 -29', col, 26)
            for _ in range(9):
                x, y = rng.uniform(34, 158), rng.uniform(-63, 25)
                shard(x, y, rng.uniform(0, 180), rng.uniform(3, 10), col)
    spark(322, 158, 22)


def escape():
    backdrop('151630', '6970aa', 325, 125)
    oval(345, 123, 95, 95, 'bddcd8')
    ridge(210, 200, ('20203e', '393b61', '8988aa'))
    mountain(21, 115, 245, 277, STEEL, -1)
    mountain(495, 279, 219, 115)
    for i in range(5):
        plume(bezier([(-53, 156+i*58), (71, 224+i*25), (209, 199+i*15), (344, 105+i*3)]), SKY, 10+4*i)
    with pose(284, 164, -23, 1.21):
        shape('16 -36 32 -46 47 -37 58 -7 40 -1 49 19 117 34 72 34 110 47 18 42 -21 23 -60 52 -143 68 -75 27 -120 41 -66 11 -153 7 -86 -5 -149 -17 -44 -24 -7 -38', INK)
        shape('22 -19 55 -5 50 -28 32 -35', BRASS[2])
        shape('54 -24 38 -20 26 -24 37 -17 53 -17', INK)
        shape('48 -21 43 -19 51 -19', CREAM)
        shape('8 -38 Q-30 -45 -48 -71 -31 -44 -84 -58 -91 -39 -52 -25 -43 -17 -2 -27', INK)
        shape('-116 10 -22 -26 7 -17 -6 -1 -55 4 -18 5 -80 25 -42 19 -75 38', SKY[1])
        shape('-65 -18 -31 -34 5 -27 -17 -23 -45 -14', SKY[2])
        shape('-81 31 -20 4 8 -2 -9 7 30 24 0 13 -33 21', STEEL[1])
        plume('34 -7 Q-2 -14 -39 -48 Q-89 -77 -173 -44', RED, 19)
        shape('21 3 48 0 76 -12 124 -8 90 2 71 0 42 23', STEEL[1], INK, 4)
        stroke('21 3 Q55 7 72 -12', SKY[2], 5)
    plume('-26 362 C174 299 256 355 436 134 Q401 194 392 223', JADE, 24)
    burst(444, 86, 14, JADE[2:], 64, 12, 34)
    spark(431, 89, 30)


def cloud(y, x, s, pal=SKY):
    with pose(x, y, 0, s):
        shape('-110 25 Q-130 -12 -76 -12 Q-61 -67 -18 -38 Q32 -81 52 -32 Q102 -35 91 3 134 20 93 30 -54 37', pal[0], INK, 2.5)
        shape('-107 14 Q-114 -16 -72 -7 Q-67 -56 -17 -31 Q25 -77 49 -24 Q92 -37 87 1 59 -8 41 8 -60 8', pal[1])
        stroke('-102 1 Q-88 -15 -66 -3 Q-55 -53 -17 -26 Q24 -75 49 -22 Q79 -29 88 -10', pal[2], 10)
        stroke('-11 -33 Q26 -71 47 -26', pal[3], 6)
        stroke('-86 16 C-50 -16 36 41 66 -1 Q21 27 -6 0', pal[2], 8)


def vast():
    backdrop('13122b', '465c76', 255, 150)
    glow(256, 151, 249, 195, 'edb56f')
    ridge(261, 169, STEEL)
    for i, pal in enumerate((VIOLET, SKY, JADE, GOLD)):
        with pose(325, 165, -21+i*13):
            plume('-386 41 Q-236 131 -135 27 Q-52 -68 39 18', pal, 31)
    cloud(288, 129, .87, STEEL)
    cloud(315, 398, 1.31, STEEL)
    # A whiskered many-segmented sky Gu, wreathed in a crown of cloud.
    for j in reversed(range(13)):
        t = j/12
        x, y = 297-248*t, 147-53*sin(t*5.2)
        with pose(x, y, 48*cos(t*5.2)-5, 1-t*.68):
            shape('7 -24 -19 -62 6 -55 -3 -92 38 -47 31 4', GOLD[2], INK, 3)
            shape('20 -48 2 -80 9 -53 -9 -55', GOLD[3])
            oval(0, 0, 36, 49, JADE[0], INK, 3)
            oval(2, -6, 34, 39, JADE[1])
            stroke('-27 -26 Q13 -63 31 -14', JADE[3], 11)
            gem(0, -9, 11, GOLD)
    with pose(322, 178, 14, 1.13):
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                shape('6 -25 Q7 -71 24 -94 12 -135 45 -105 71 -143 57 -95 80 -107 Q40 -43 47 -27', BRASS[1], INK, 3)
                shape('17 -44 30 -91 16 -128 42 -97 68 -137 51 -85 72 -101 45 -65', BRASS[3])
                shape('5 -9 Q69 -74 85 -53 116 -74 94 -42 119 -39 Q104 9 17 43', STEEL[2], INK, 3)
                stroke('14 -6 Q92 -70 88 -45 Q91 -21 105 -31', CREAM, 13)
                plume('18 22 C89 4 126 48 104 63 Q62 83 46 64', GOLD, 14)
        shape('-48 -51 0 -81 53 -44 38 42 10 73 -32 60 -51 23', JADE[0], INK, 4)
        shape('-45 -46 -3 -73 47 -44 8 15 1 56 -16 28', JADE[1])
        shape('-34 -40 -3 -66 37 -45 3 6', JADE[2])
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                gem(31, 4, 19, GOLD)
                shape('9 4 Q14 -25 70 -43 47 -17 25 -9', CREAM, INK, 2)
                shape('9 44 Q35 88 70 42 Q58 106 16 74', BRASS[2], INK, 3)
                plume('16 42 C59 49 64 129 133 86 Q104 128 66 109', JADE, 15)
        gem(0, -38, 14, VIOLET)
        spark(-3, -41, 11)
    plume('-32 311 Q177 370 278 261 Q226 344 139 353', GOLD, 17)


def wall_fragment():
    backdrop('191531', '684357', 328, 165)
    glow(281, 188, 183, 243, '57bcca')
    ridge(264, 133, STEEL)
    peak(102, 339, .94)
    hermit(132, 329, .87)
    for j in range(5):
        with pose(198+19*j, 352-2*j, -7+j*1.4, .85+j*.03):
            plume('0 21 C-5 -42 123 -192 -21 -341 Q66 -321 68 -194', JADE, 28)
    for x, y, a in [(294, 120, 170), (333, 180, 161), (314, 235, 166)]:
        arrow(x, y, a, 1.12)
        burst(x, y, 8, GOLD, 46, 1, 12)
        spark(x, y, 26)
    for i in range(16):
        shard(rng.uniform(142, 251), rng.uniform(30, 112), rng.uniform(0, 180), rng.uniform(4, 14), JADE)
    plume('135 347 Q228 348 345 225 Q343 278 215 356', JADE, 16)


def wall():
    backdrop('1c122b', 'c35f47', 400, 143)
    glow(380, 104, 255, 261, 'f89944')
    oval(444, 12, 74, 74, 'ffd389')
    ridge(242, 311, ('301d37', '733648', 'dc643d'))
    for i in range(12):
        x, y = rng.uniform(282, 438), rng.uniform(-82, 365)
        with pose(x, y, -28, rng.uniform(.75, 1.43)):
            plume('223 12 Q80 -21 0 0 Q29 21 141 18', FIRE, 21)
            shard(16, 2, -11, 17, FIRE)
    wall_line = '228 -193 C281 -10 402 168 213 445 Q133 505 54 582'
    shape(wall_line + ' -50 568 -50 -194', '123354')
    glow(212, 178, 172, 401, '4bc5bd')
    for j in range(9):
        with pose(-32*j, 0, j*.69):
            plume(wall_line, JADE if j%3!=2 else SKY, 14+13*(j%3))
            stroke('213 -38 Q336 201 187 380', JADE[3], 4)
    for j in range(9):
        with pose(287, 9+j*46, -17-j*2, .92):
            stroke('-273 -84 Q-25 -61 -4 14', (*rgb(JADE[3]), 120), 4)
    mountain(-19, 118, 246, 490)
    mountain(82, 271, 155, 300)
    peak(23, 339, 1.16)
    hermit(127, 340, .72)
    for x, y, s in [(286, -6, .65), (304, 156, 1.5), (256, 341, .85)]:
        glow(x, y, 98*s, 93*s, 'ffbc3c')
        burst(x, y, 18, GOLD[1:], 60*s, 0, 26*s)
        spark(x, y, s*34)
        for i in range(6):
            shard(x+rng.uniform(16, 136), y+rng.uniform(-85, 85), rng.uniform(-140, 138), s*rng.uniform(4, 18), FIRE)
    plume('302 158 C352 21 508 37 553 -167 Q506 42 446 57', GOLD, 39)
    plume('302 158 C330 263 452 198 512 334 Q443 272 462 340', FIRE, 34)
    mountain(488, 311, 247, 269, STEEL, -1)
    cloud(493, 94, 1.56, STEEL)


def blades(partial=False):
    backdrop('17172d', '624478' if partial else '246273', 241, 156)
    ridge(270, 294, STEEL)
    if not partial:
        oval(249, -5, 95, 95, 'f7b75d')
        for x, y, a in [(61, 12, 25), (239, 104, -14), (390, -102, -38), (446, 393, -47)]:
            with pose(x, y, a, .82):
                mountain(0, -70, 162, 118)
                shape('-82 42 78 42 53 55 -43 58', 'fcaa56', INK, 3)
                peak(0, 86, .55)
        burst(234, 153, 27, JADE[1:], 332, 68, 179)
    else:
        burst(270, 158, 32, VIOLET[1:], 212, 92, 147)
    with pose(240 if partial else 255, 194 if partial else 192, 83 if partial else 12, .83 if partial else 1.23):
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                pal = SKY if side==1 else JADE
                if partial and side==1:
                    shape('-16 16 16 -80 37 -60 50 -66 58 -47 2 16', pal[1], INK, 3)
                    shape('2 6 37 -60 46 -50', pal[3])
                    for j in range(8):
                        shard(32+10*j, -88-12*j+rng.uniform(-17, 12), -48, rng.uniform(4, 16), pal)
                else:
                    shape('-24 6 Q15 -136 176 -205 25 -2 10 34', pal[0], INK, 4)
                    shape('-17 0 Q17 -128 171 -202 Q27 -82 -4 12', pal[2])
                    shape('-6 13 Q48 -111 171 -201 15 2', pal[3])
                    stroke('16 -11 Q60 -106 165 -194', CREAM, 5)
                    plume('17 -23 C31 -89 116 -227 180 -258 Q124 -202 145 -204', pal, 18)
                shape('12 -9 -19 7 -85 89 -56 113 -16 52 19 61 7 28 39 15', BRASS[1], INK, 3.5)
                shape('10 -5 -21 11 -80 87 -70 91 -24 38 6 49 2 27 32 15', BRASS[2])
                stroke('2 1 Q-54 52 -63 74', BRASS[3], 5)
                with pose(-78, 113, 31):
                    for col, w in [(INK, 28), (BRASS[0], 21), (BRASS[2], 13)]:
                        stroke(curve(0, 0, 39, 51), col, w, (1, 1))
                    stroke(curve(0, 0, 39, 51, 2.71, 5.98), GOLD[3], 7)
        gem(0, 0, 19, GOLD)
        spark(-6, -4, 16)
    if not partial:
        plume('-18 380 Q305 156 522 -109 Q459 9 421 32', JADE, 23)
        plume('498 367 Q159 135 -19 -115 Q25 -13 32 -4', SKY, 22)
        glow(244, 123, 97, 94, 'fbffff', .92)
        spark(244, 123, 54)
        cloud(492, 215, 1.6, STEEL)


def capture():
    backdrop('180f2b', '743c62', 236, 164)
    ridge(282, 310, ('201c36', '412946', 'ac5973'))
    glow(217, 122, 266, 320, 'f39551')
    burst(229, 152, 23, GOLD[1:], 276, 39, 155)
    # The giant palm emerges from below and closes around the fleeing rider.
    shape('104 604 109 389 44 252 93 146 208 109 394 138 432 233 396 351 307 448 278 602', JADE[0], INK, 6)
    shape('196 561 147 359 55 240 110 148 221 118 376 153 382 229 321 307 264 381 246 568', JADE[1])
    for x, y, angle, s in [(182, 111, -12, 1.23), (269, 92, 7, 1.25), (354, 129, 19, 1.1), (405, 183, 36, .95)]:
        with pose(x, y, angle, s):
            shape('-42 79 -44 -52 -27 -108 6 -125 37 -110 45 -64 39 48 22 97', JADE[0], INK, 4)
            shape('-33 63 -41 -49 -24 -102 7 -119 31 -105 36 -65 4 -37 -2 5', JADE[1])
            shape('-40 -50 -21 -103 10 -120 31 -104 -3 -84 -16 -49 -30 12', JADE[2])
            stroke('-39 -37 Q-32 -118 12 -120', JADE[3], 9)
            stroke('-27 -41 Q-2 -55 36 -56', JADE[0], 4)
            stroke('-24 -36 Q0 -48 29 -47', JADE[2], 3)
            shape('-21 -87 3 -102 18 -100 21 -74 8 -62 -17 -67', JADE[2], JADE[0], 2.5)
    with pose(247, 144, -17, .9):
        shape('-14 -49 -23 -18 -82 -32 -120 -93 -144 -82 -104 -7 -34 24 -41 120 58 122 33 3 81 -37 99 -123 78 -127 54 -51 25 -29 12 -55', INK)
        pauldron(29, -28, -41, 1, .53, RED)
        pauldron(-29, -19, 37, -1, .58, RED)
        oval(-2, -52, 31, 39, INK)
        shape('-27 -54 17 -67 14 -32 -6 -19 -19 -31', BRASS[2], INK, 3)
        shape('-31 -52 19 -50 12 -43 -19 -43', INK)
        plume('7 -32 C61 -94 16 -149 103 -201 Q71 -146 148 -175', RED, 29)
    shape('49 269 Q-1 79 68 95 108 93 129 156 202 220 312 190 340 223 317 269 219 302 172 364', JADE[1], INK, 5)
    shape('35 208 Q13 105 66 98 110 104 115 157 211 231 306 196 333 223 273 228 221 253 118 222 66 193 126 263', JADE[2])
    stroke('30 166 Q45 21 119 156 Q188 218 252 198', JADE[3], 12)
    stroke('88 298 Q212 211 313 235', JADE[0], 6)
    shape('149 362 Q305 262 378 219 402 172 429 225 Q406 314 305 391 246 428 210 407', JADE[1])
    shape('297 315 334 247 385 211 393 189 414 228 376 272', JADE[2])
    stroke('171 366 Q211 320 328 281 Q371 268 400 217', JADE[0], 7)
    stroke('177 383 Q223 326 314 299', JADE[2], 9)
    stroke('240 433 Q237 362 383 315', JADE[0], 5)
    for i in range(5):
        with pose(238, 428+i*28, -17, 1.23):
            plume('-241 -22 Q-137 94 259 -63 Q105 9 128 30', JADE if i%2 else SKY, 27)
    plume('-9 289 Q171 475 497 233 Q429 306 429 328', JADE, 31)
    spark(167, 185, 19)
    spark(299, 172, 31)


def pagoda(x, y, s):
    with pose(x, y, 0, s):
        shape('-80 0 -38 -94 -3 -205 33 -94 85 0', INK)
        for j in range(4):
            with pose(0, -32*j, 0, 1-j*.15):
                shape('-61 0 -60 -43 58 -43 66 0', RED[0], INK, 4)
                for k in range(-3, 4):
                    shape([(k*17-4, -6), (k*17-5, -28), (k*17+5, -28), (k*17+4, -5)], GOLD[2])
                shape('-99 -58 Q-39 -39 0 -93 Q35 -42 102 -58 65 -27 -61 -27', STEEL[0], INK, 4)
                stroke('-97 -56 Q0 -19 101 -56', GOLD[2], 5)
                stroke('-94 -57 Q-34 -44 0 -89', STEEL[2], 6)
        gem(-2, -177, 8, GOLD)


def sea():
    backdrop('141632', '49748b', 273, 89)
    glow(232, 59, 261, 275, 'ffbd68')
    oval(233, 43, 107, 107, 'ffe6a4')
    for x, y, a, s in [(25, -14, -17, .79), (468, -62, 30, 1.1), (376, 73, -9, .52)]:
        with pose(x, y, a, s):
            cloud(0, 0, 1, STEEL)
    ridge(170, 228, ('403654', '694665', 'b56d6a'))
    for j in range(12):
        a = j*tau/12
        x, y = 235+226*cos(a), 217+46*sin(a)
        cloud(y, x, rng.uniform(.48, .85), STEEL)
    for i in range(10):
        t = i*.54
        p = [(240+cos(a)*r, 235+sin(a)*r*.35+(r-125)*.28) for a in np.linspace(t, t+3.41, 96)
             for r in [48+(a-t)*82]]
        plume(p, [JADE, SKY, VIOLET, GOLD, MOSS][i%5], 25+i*2)
    peak(232, 169, .75)
    pagoda(232, 167, .74)
    for x, y, s in [(36, 329, .69), (431, 241, .41), (130, 240, .28), (398, 387, .97)]:
        peak(x, y, s)
        pagoda(x, y, s*.55)
    for x, y, s, pal in [(7, 446, 1.2, SKY), (485, 468, 1.3, JADE), (128, 527, 1.7, STEEL), (327, 520, 1.3, STEEL)]:
        cloud(y, x, s, pal)
    plume('-42 549 C112 401 253 497 326 315 Q415 176 525 209', JADE, 42)
    plume('-15 364 Q115 456 192 320 Q191 403 126 430', GOLD, 23)
    spark(230, 39, 24)


def hollow():
    backdrop('131331', '5a5285', 240, 212)
    glow(251, 205, 283, 271, '56cee1')
    for j in range(6):
        a = j*tau/6
        plume([(244+cos(t+a)*(33+t*91), 177+sin(t+a)*(31+t*82)) for t in np.linspace(0, 5, 113)], SKY if j%2 else VIOLET, 33)
    for x, y, a in [(50, -96, 21), (355, -27, -60), (80, 296, -135), (382, 393, 75)]:
        pauldron(x, y, a, 1, .82, BRASS)
    for j in range(36):
        a, d = rng.uniform(0, tau), rng.uniform(90, 298)
        shard(237+d*cos(a), 179+d*sin(a), a*57+53, rng.uniform(4, 19), GOLD if j%3 else STEEL)
    oval(240, 176, 107, 96, '100d28', tilt=-.63)
    for j in range(4):
        plume(curve(240, 176, 100+j*10, 86+j*7, j*1.57, 3+j*1.57, -.73), JADE if j%2 else SKY, 21)
    for j in range(2):
        a = j*pi
        plume([(240+cos(t+a)*(3+t*36), 172+sin(t+a)*(2+t*33)) for t in np.linspace(.1, 6, 118)], JADE if j else VIOLET, 14)
    spark(239, 175, 17)
    mountain(5, 357, 168, 231)
    mountain(483, 259, 181, 297, STEEL, -1)
    peak(195, 485, .77)
    hermit(186, 483, .72)


def roar():
    backdrop('24132c', 'bc4640', 287, 130)
    glow(274, 155, 296, 343, 'fa9438')
    ridge(252, 330, ('30172b', '612238', 'b14931'))
    burst(131, 300, 50, FIRE, 384, 2, 169)
    with pose(147, 292, -48):
        for j in range(4):
            with pose(38+127*j, 0, 0, .78+j*.27):
                plume(curve(0, 0, 46, 178, .2, 5.94), GOLD, 23)
        shape('-67 -18 535 -154 509 153 -68 19', FIRE[2])
        shape('-70 -8 547 -125 511 -80 431 -51 540 -65 472 65 388 38 529 131 -68 15', GOLD[2])
        shape('-106 0 507 -58 429 -15 582 -11 490 73', 'fff3b5')
        for i in range(15):
            y = rng.uniform(-109, 109)
            stroke([(0, 0), (241, y*.48), (501, y)], rng.choice([CREAM, GOLD[2], 'ffffff']), rng.uniform(2, 9))
        for i in range(23):
            shard(rng.uniform(68, 430), rng.choice([-1, 1])*rng.uniform(91, 210), rng.uniform(0, 180), rng.uniform(11, 47), STEEL)
        for j in range(3):
            stroke(curve(104+j*112, 0, 40+j*13, 128+j*29, -.5*pi, .5*pi), CREAM, 6)
    mountain(28, 249, 268, 316, ('211326', '733036', 'f48042'))
    mountain(486, 121, 284, 471, ('241629', '613044', 'eb6f3d'))
    plume('-52 527 Q75 294 121 313 Q108 363 165 396', GOLD, 65)
    plume('168 330 C346 326 339 529 534 430 Q453 549 385 492', FIRE, 59)
    glow(159, 285, 142, 135, 'fffac6')
    spark(157, 280, 68)


def land(inward):
    pal = SKY if inward else GOLD
    backdrop('171627', '465981' if inward else 'b55335', 255, 138)
    glow(257, 122, 252, 244, pal[2])
    ridge(214, 194, STEEL if inward else ('452336', '793c39', 'da7f42'))
    peak(257, 224, 1.11)
    if inward:
        oval(244, 213, 139, 37, INK, SKY[3], 4)
        for i in range(3):
            with pose(249, 198, 0, 1-i*.14):
                plume('0 23 C-15 -45 -232 -38 -151 -131 Q-83 -178 -27 -139', JADE if i%2 else SKY, 24)
                plume('0 28 C65 -8 170 -27 145 -117 Q123 -199 231 -225', VIOLET, 18)
        for j in range(4):
            plume(curve(247, 198-j*28, 71+j*26, 23+j*5, .57-j*.6, 5.31-j*.5, -.09), SKY, 12)
    else:
        for side in (-1, 1):
            with pose(253, 221, 0, side, 1):
                shape('0 6 45 -108 79 -66 84 -86 162 3 102 65 64 29', STEEL[0], INK, 4)
                shape('11 -2 47 -98 56 -58 69 -22 41 -51 28 -3', GOLD[2])
                plume('0 -6 Q7 -192 148 -185 Q90 -155 139 -111', GOLD, 46)
                plume('0 10 Q32 -94 131 -77 Q185 -71 223 -119', FIRE, 25)
        burst(250, 199, 26, GOLD[1:], 122, 0, 44)
        glow(253, 172, 91, 143, CREAM)
        spark(249, 154, 56)
    cloud(308, 64, 1, STEEL)
    cloud(331, 451, 1.3, STEEL)
    plume('-21 331 Q232 445 526 253 Q372 372 228 375', pal, 28)


CARDS = {'XiaoJiaZiQiGu': collector, 'StartQiFist': fist, 'StartQiPalm': palm,
         'StartQiGuard': guard, 'StartQiBreath': breath, 'QiJiaGu': cuirass,
         'BaoQiGu': explode, 'YingQiGu': beetle, 'ZhaoQiGu': sunrise,
         'FengQiGu': wind, 'YangMeiTuQiGu': exhale, 'HuaQiXianGu': transmute,
         'QiDunXianGu': escape, 'DaQiXianGu': vast, 'QiWallFragment': wall_fragment,
         'QiShearFragment': lambda: blades(True), 'InquiryXiDi': lambda: land(True),
         'InquiryHuDi': lambda: land(False)}
MOVES = {'QiWall': wall, 'QiShear': blades, 'YiQiDaQinNa': capture,
         'WuLiangQiHai': sea, 'XiXi': hollow, 'HuAng': roar}
def emblem(kind):
    if kind == 'mark':
        for i in range(2):
            with pose(64, 64, i*180):
                p = '-55 15 C-29 75 55 51 39 -4 Q22 -34 0 -2 C25 -13 21 15 -2 12 Q-28 12 -26 -17'
                shape(p, JADE[1], INK, 6)
                stroke('-53 16 C-21 58 49 48 36 -7 Q27 -25 10 -11', JADE[3], 10)
        gem(64, 64, 13, GOLD)
    elif kind == 'dawn':
        with pose(64, 65):
            for j in range(7):
                with pose(0, 0, -78+26*j):
                    shape('-12 -30 0 -59 12 -30', GOLD[2], INK, 4)
            gem(0, 0, 33, GOLD)
            leaf(-5, 46, 222, .66)
            leaf(-7, 47, -5, .77)
    elif kind == 'air':
        for x, y, s in [(44, 56, .78), (7, 84, 1.12), (9, 110, .74)]:
            with pose(x, y, -7, s):
                shape('0 2 Q70 21 89 -5 C111 -26 73 -57 63 -19 Q77 -27 81 -19 Q87 -16 0 2', JADE[2], INK, 4)
                stroke('65 -21 Q89 -44 92 -17 Q91 3 28 1', JADE[3], 6)
        leaf(3, 46, -12, .62, GOLD)
        leaf(70, 101, 25, .53, MOSS)
    elif kind == 'iron':
        shape('7 30 52 13 86 33 115 13 103 84 68 118 19 85', STEEL[1], INK, 7)
        shape('13 35 35 31 64 81 92 42 114 18 73 102 56 99', STEEL[2])
        shape('34 75 Q31 41 78 45 103 53 101 14 111 39 122 34 Q114 74 78 65 57 63 47 89', GOLD[2], INK, 5)
        stroke('40 55 Q52 33 86 51', GOLD[3], 6)
        gem(66, 75, 13, FIRE)
    elif kind == 'great':
        for s in (-1, 1):
            with pose(64, 64, 0, s, 1):
                shape('2 -2 26 -54 30 -32 56 -48 36 -8 53 -14 40 15 4 41', GOLD[2], INK, 5)
                stroke('9 7 Q26 -12 25 -40', GOLD[3], 7)
                shape('0 -16 50 -8 26 32 0 52', JADE[1], INK, 4)
                shape('5 14 31 1 20 22 6 29', CREAM)
        gem(64, 49, 20, VIOLET)
    elif kind == 'sea':
        oval(63, 49, 35, 35, GOLD[2], INK, 5)
        with pose(62, 69, 0, .31):
            pagoda(0, 0, 1)
        for y, pal in [(63, SKY), (86, JADE)]:
            with pose(63, y):
                shape('-58 -11 Q-26 11 -5 1 29 -11 57 -8 Q39 32 6 25 -41 21', pal[1], INK, 5)
                stroke('-52 -6 Q-24 15 3 4 Q33 -10 51 -6', pal[3], 9)
    elif kind == 'wall':
        for j in range(3):
            with pose(21+j*27, 13):
                p = '0 0 Q37 29 3 100 28 87 Q55 31 21 -3'
                shape(p, JADE[1], INK, 5)
                stroke('5 6 Q33 35 7 91', JADE[3], 9)
        spark(92, 54, 19)
    elif kind == 'shear':
        for s in (-1, 1):
            with pose(64, 62, 0, s, 1):
                shape('-34 34 0 -12 48 -51 9 9 -18 41', SKY[2], INK, 5)
                stroke('1 0 Q39 -43 47 -49', CREAM, 7)
                oval(-29, 33, 21, 22, GOLD[2], INK, 5)
                oval(-29, 33, 9, 10, INK)
        gem(64, 62, 11, GOLD)
    elif kind == 'hand':
        shape('25 98 10 58 Q13 41 23 49 36 64 25 31 Q30 15 40 22 53 53 48 15 Q57 2 66 14 70 47 78 18 Q92 11 94 22 89 57 106 37 Q118 33 117 49 97 95 75 111 42 113', JADE[2], INK, 5)
        shape('25 64 57 84 93 62 68 100 43 102', JADE[1])
        gem(66, 69, 16, GOLD)
    elif kind == 'void':
        oval(64, 64, 50, 50, '130c29', SKY[1], 5)
        for a, pal in [(0, VIOLET), (180, SKY)]:
            with pose(64, 64, a):
                plume(curve(0, 4, 47, 35, -1.6, 2.6, -.43), pal, 24)
                stroke('-9 -26 Q39 -6 1 3', pal[2], 10)
        spark(64, 63, 12)
    elif kind == 'ray':
        shape('12 117 35 53 36 74 112 10 94 45 120 33 65 101 81 98', FIRE[2], INK, 5)
        shape('21 109 78 60 101 37 70 76 78 74', GOLD[3])
        stroke(curve(66, 66, 15, 49, 0, tau, -.77), GOLD[2], 9, (1, 1))


def terrain(inward):
    with pose(65, 81, 0, .34, .25):
        peak(0, 0)
    if inward:
        oval(64, 74, 51, 17, INK, SKY[2], 4)
        for i in range(3):
            with pose(64, 65-19*i, -6, .71+i*.16):
                shape('-51 -11 Q-10 11 50 -18 Q52 11 13 15 -47 10', SKY[1], INK, 4)
                stroke('-46 -6 Q0 12 48 -14', JADE[3], 8)
        spark(35, 30, 11)
    else:
        for s in (-1, 1):
            with pose(64, 82, 0, s, 1):
                shape('0 4 Q-1 -28 25 -68 56 -51 36 -46 44 -28 24 -39', GOLD[2], INK, 4)
                shape('4 -2 14 -33 29 -60 37 -53 26 -48', GOLD[3])
                shape('2 1 22 -24 30 -12 41 -20 54 1 39 21', RED[0], INK, 4)
                shape('2 1 19 -17 23 0 36 -9 11 8', FIRE[2])
        spark(63, 65, 24)


def mushroom():
    pal = ('994129', 'ed9138', 'ffdf83', 'fffedc')
    shape('16 113 Q46 99 43 58 79 51 Q80 97 112 112 74 108 66 122 46 109', pal[2], INK, 5)
    shape('40 109 Q60 88 55 55 68 52 Q64 92 86 110 67 100 60 114', 'fffce3')
    stroke(curve(62, 79, 45, 9, -.44, 3.6, -.1), GOLD[1], 9)
    stroke(curve(62, 78, 45, 9, -.44, 3.6, -.1), pal[3], 5)
    for x, y, r in [(35, 41, 24), (86, 36, 24), (57, 30, 24), (63, 49, 22), (25, 50, 19), (101, 48, 20)]:
        oval(x, y, r, r*.88, pal[1], INK, 4)
    for x, y, r in [(24, 49, 17), (103, 48, 16), (87, 35, 19), (37, 39, 20), (60, 29, 21), (63, 49, 19)]:
        oval(x, y, r, r*.8, pal[2])
        oval(x-2, y-4, r*.83, r*.58, pal[3])
    spark(68, 42, 27, 'ffffff')


def scroll(kind, pal):
    with pose(64, 64, -11, .92):
        shape('-42 -48 42 -48 42 51 -42 51', BRASS[3], INK, 5)
        shape('-31 -44 33 -44 25 46 -29 46', CREAM)
        for y in (-49, 49):
            with pose(0, y):
                shape('-59 -6 59 -6 59 7 -59 7', GOLD[2], INK, 4)
                shape('-48 -9 48 -9 48 9 -48 9', pal[0], INK, 4)
                shape('-45 -6 45 -6 45 0 -45 0', pal[2])
        shape('-51 -8 51 -8 51 8 -51 8', pal[0], INK, 4)
        oval(0, 0, 39, 39, GOLD[2], INK, 4)
        oval(0, 0, 34, 34, pal[0], INK, 3)
        with pose(-35, -35, 0, .55):
            emblem(kind)


POWERS = {'QiDaoDaoHenPower': lambda: emblem('mark'), 'ZhaoQiPower': lambda: emblem('dawn'),
          'YingQiPower': lambda: emblem('iron'), 'FengQiPower': lambda: emblem('air'),
          'DaQiPower': lambda: emblem('great'), 'WuLiangQiHaiPower': lambda: emblem('sea')}
RELICS = {'XiDi': lambda: terrain(True), 'HuDi': lambda: terrain(False), 'TwoMillionQi': mushroom,
          'RecipeQiWall': lambda: scroll('wall', JADE), 'RecipeQiShear': lambda: scroll('shear', SKY),
          'RecipeYiQiDaQinNa': lambda: scroll('hand', BRASS), 'RecipeWuLiangQiHai': lambda: scroll('sea', MOSS),
          'RecipeXiXi': lambda: scroll('void', VIOLET), 'RecipeHuAng': lambda: scroll('ray', RED)}


def render(name):
    if name in CARDS or name in MOVES:
        begin(name, tall=name in MOVES)
        (CARDS | MOVES)[name]()
        return {f'cards/{name}.png': finish()}
    power = name in POWERS
    size = 88 if power else 128
    begin(name, size, size, icon=True)
    (POWERS | RELICS)[name]()
    im = finish()
    if power:
        return {f'powers/{name}.png': im, f'powers/{name}_p.png': im.resize((32, 32), Image.Resampling.LANCZOS)}
    outline = Image.new('RGBA', im.size, 'white')
    outline.putalpha(im.getchannel('A'))
    return {f'relics/{name}.png': im, f'relics/outline/{name}.png': outline}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('names', nargs='*')
    parser.add_argument('--install', action='store_true', help='only install if none of the requested files already exist')
    opts = parser.parse_args()
    catalog = CARDS | MOVES | POWERS | RELICS
    images = {}
    for name in opts.names or catalog:
        if name not in catalog:
            parser.error('Unknown illustration: '+name)
        images.update(render(name))
    if opts.install:
        existing = [p for p in images if (DEST/p).exists()]
        if existing:
            raise FileExistsError(f'Refusing to replace installed images: {existing}')
    for path, im in images.items():
        file = (DEST if opts.install else PROOFS)/path
        file.parent.mkdir(parents=True, exist_ok=True)
        with file.open('xb' if opts.install else 'wb') as stream:
            im.save(stream, 'PNG')
    print('Installed' if opts.install else 'Proofed', len(images), 'images')


if __name__ == '__main__':
    main()
