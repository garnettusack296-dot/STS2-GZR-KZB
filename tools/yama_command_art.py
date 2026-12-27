"""阎帝·号令 — render a single opaque card painting from a blank canvas.

Run with `python -B tools/yama_command_art.py` (Pillow, NumPy).
"""
import numpy as np
from PIL import Image, ImageDraw

import vital_art as v
from renewal_art import mote, paint, path, wash
from vital_art import brush, curve, glow, local, oval, poly, spark, stroke, swipe


INK = '0e091b'
GOLD = 'ffba47'
LIGHT = 'ffeda0'
JADE = '54efc7'


def imperial_robe():
    # Cropped shoulders, brocade folds and overlapping lapels; no wearer in view.
    glow((260, 162), 435, '804280', .83)
    for side in (-1, 1):
        def fabric(*points):
            return [(235+side*x, y-tilt*x) for x, y in path(*points)]

        tilt = .15*side
        poly(fabric((90, -70), (110, 9, 183, 8, 312, 21), (310, 425), (-20, 432),
                    (-45, 173)), '100e21')
        for i in range(5):
            fold = fabric((282, 45+38*i), (166, 113+22*i, 155, 206+23*i, 80+21*i, 433))
            brush(fold, ['281936', '201833', '42203e', '321f3e', '241531'][i], 32, .87, .14)
            brush(fold[4:31], '523150', 3)
        collar = fabric((97, -70), (117, 20, 195, 16, 307, 45))
        stroke(collar, '63324a', 24)
        stroke(collar, '21162d', 18)
        brush(collar, 'd1873e', 4)
        # Curling couchwork on the sleeves.
        for x, y in [(160, 281), (212, 237), (268, 227)]:
            brush(fabric((x-28, y+39), (x+27, y+3, x-8, y-38, x-19, y-11),
                         (x-30, y+20, x+26, y+14, x+42, y-38)), '9c5c42', 2.6)
        lapel = fabric((92, -71), (99, 39, 60, 156, -131, 416))
        for width, color in [(93, INK), (77, '9a6038'), (70, '412039'), (51, '251431')]:
            stroke(lapel, color, width)
        brush(lapel, '67314c', 14)
        brush([(x+26*side, y+13) for x, y in lapel], 'e49548', 2)


def wisp(x, y, scale, direction):
    """An S-shaped tongue of fire, dragged up from beneath the tally."""
    def flame(color, *points):
        poly([(x+direction*u*scale, y+z*scale) for u, z in path(*points)], color)

    glow((x, y-10*scale), 137*scale, '1fbaab', .55)
    flame('186074', (-117, 80), (-4, 45, 21, 36, -7, -29), (23, -4, 16, 13),
          (55, -34, -24, -87, 82, -146), (46, -102, 88, -77, 61, -48),
          (83, -54, 89, -84), (78, 52, 4, 71, -117, 80))
    flame('27b3a3', (-123, 78), (-26, 55, 17, 38, 0, -9), (20, 10, 13, 29),
          (60, -26, -5, -72, 70, -128), (32, -86, 82, -77, 49, -23),
          (75, -43, 90, -67), (58, 49, 3, 63, -123, 78))
    flame(JADE, (-75, 71), (47, 27, 13, -6, 37, -49), (41, -30, 34, -5),
          (64, -46, 22, -72, 60, -107), (36, -67, 82, -38, 51, -2),
          (74, -13), (39, 35, 17, 55, -75, 71))
    flame('b2ffe1', (-60, 65), (1, 39, 40, 23, 45, -24), (44, 4, 57, -3),
          (38, 29, 8, 52, -60, 65))
    flame('45d9be', (11, -45), (-13, -85, 30, -90, 19, -122),
          (37, -92, 6, -77, 11, -45))


def at(x, y):
    # Narrow the far shoulder of the plaque and tilt the whole relief together.
    return local((251, 180), x*(1+y*.00052), y+x*.04, .335)


def relief(*points):
    return [at(x, y) for x, y in path(*points)]


def inlay(color, *points, edge=None, w=3):
    poly(relief(*points), color, edge, w)


def tally():
    # Heavy cast sidewall, stepped shoulders, and a pierced tab for the silk cord.
    outline = relief((-80, -92), (-52, -99), (-43, -119), (-25, -124),
                     (-21, -153, 21, -153, 25, -124), (43, -119), (53, -99),
                     (80, -92), (80, 117), (65, 124), (61, 139), (0, 149),
                     (-61, 139), (-65, 124), (-80, 117))
    for dx, dy, color in [(14, 7, '3e1826'), (7, 4, 'a65327')]:
        poly([(x+dx, y+dy) for x, y in outline], color, INK, 5)
    wash(outline, at(-63, -116), at(62, 125), 'fff1ab', 'ef9a38', '833224',
         'f0a345', '854025', edge=INK, w=5)
    inlay('923c1d', (-70, -84), (-43, -91), (-34, -110), (0, -118),
          (34, -110), (43, -91), (70, -84), (70, 109), (54, 116),
          (50, 130), (0, 137), (-50, 130), (-54, 116), (-70, 109), edge=LIGHT, w=2.6)
    field = relief((-61, -77), (-32, -85), (-25, -100), (0, -105), (25, -100),
                   (32, -85), (61, -77), (61, 100), (43, 108), (40, 121),
                   (0, 127), (-40, 121), (-43, 108), (-61, 100))
    wash(field, at(-47, -71), at(42, 114), 'b45422', '572031', '281128',
         '9d4321', '6a241e', edge=INK, w=4)
    for side in (-1, 1):
        def corner(*points):
            return [at(side*x, y) for x, y in points]

        stroke(corner((52, 55), (52, 90), (30, 99), (30, 110), (21, 111)), GOLD, 3)
        stroke(corner((52, 79), (37, 85), (37, 75), (45, 72)), GOLD, 3)
        stroke(corner((74, -75), (74, -40)), LIGHT, 2.5)
        brush(curve(*corner((76, -55), (76, 81), (76, 110))), LIGHT, 3.5)
        oval(at(69*side, 109), 4, 4, '88321f', LIGHT, 1.5)
    inlay('45162a', (0, 127), (-21, 99), (0, 73), (21, 99), edge=GOLD, w=3)
    inlay('e65122', (0, 117), (-12, 99), (0, 84), (12, 99))
    inlay('ffbc4e', (0, 117), (-12, 99), (0, 84), (-3, 100))
    oval(at(0, -126), 12, 11, INK, '914020', 3)
    spark(at(-78, -91), 14, 'fffad1', .31)


def silk():
    # The tied silk trails against the direction of the rising command.
    end = at(0, -128)
    loop = curve(end, (317, -9), (239, 23), (201, 44))
    for color, width in [(INK, 15), ('ac2338', 10), ('fa7243', 3)]:
        stroke(loop, color, width)
    paint('8b1634', (201, 49), (150, 29, 87, 136, -28, 58),
          (34, 71, 53, 57), (19, 60, -14, 24), (80, 76, 149, 7, 201, 36), edge=INK)
    for color, width, delta in [('d3313a', 14, 3), ('ff7840', 3, -2), ('aa213e', 6, 23)]:
        swipe(color, width, (201, 43), (162, 13), (98, 106+delta), (0, 52+delta))
    for j in range(4):
        swipe('d03b44', 2, (194, 43), (136, 21-j*12), (63, 109+j*13), (-10, 28+j*17))
    for x, y in [(191, 41), (200, 40), (209, 40)]:
        oval((x, y), 6, 11, 'd27627', INK, 2, -.12)
        oval((x-1, y-5), 4, 3, LIGHT)


def demon():
    # The command bears the same upturned horns and split forehead jewel as the children.
    for side in (-1, 1):
        def facet(color, *points, edge=None, w=3):
            poly([at(x*side, y) for x, y in path(*points)], color, edge, w)

        facet('9a371c', (35, -24), (65, -49, 92, -54, 95, -108),
              (128, -66, 88, -8, 46, 7), edge=INK, w=6)
        facet(GOLD, (39, -24), (70, -50, 92, -53, 95, -107), (108, -58, 84, -33, 39, -12))
        facet(LIGHT, (45, -28), (74, -52, 92, -56, 95, -107), (100, -63, 84, -45, 45, -28))
        facet('e47624', (64, -6), (84, -25, 98, -31, 105, -63), (103, -43, 92, -23, 64, -6))
        facet('fda93b', (43, 4), (92, -3), (55, 31), (33, 32), edge=INK, w=4)
        facet('9a4325', (42, 18), (81, 4), (53, 26))
    face = relief((0, -73), (47, -70, 67, -39, 56, 3), (59, 26), (41, 44),
                  (30, 71), (0, 58), (-30, 71), (-41, 44), (-59, 26), (-56, 3),
                  (-67, -39, -47, -70, 0, -73))
    wash(face, at(-39, -62), at(33, 49), '975379', '402044', '210f2b',
         '100d21', edge=INK, w=8)
    stroke(face, GOLD, 3.2)
    brush(face[-42:], LIGHT, 5)
    for side in (-1, 1):
        def part(color, *points):
            poly([at(x*side, y) for x, y in path(*points)], color)

        part('793145', (0, -9), (27, -41, 54, -44), (52, -32), (26, -29, 0, -9))
        part('e4873c', (0, -9), (25, -38, 53, -40), (54, -34), (35, -35, 0, -9))
        part(INK, (4, 10), (10, -22, 44, -16, 53, -31), (50, 7, 21, 14, 4, 10))
        part('13c9ac', (7, 6), (27, -10, 40, -9, 49, -18), (38, 4, 20, 9, 7, 6))
        part('eeffcb', (7, 6), (27, -10, 40, -9, 49, -18), (36, -2, 18, 4, 7, 6))
        part('a94928', (56, 1), (30, 22), (12, 17), (31, 36), (45, 28))
        part(GOLD, (56, 1), (52, 14), (30, 35), (26, 27))
        part('e19c41', (10, 29), (27, 37), (14, 58))
        part(LIGHT, (10, 29), (20, 35), (14, 58))
        part('813331', (3, 52), (26, 60), (35, 48), (29, 68))
    inlay('ee5824', (0, -66), (-14, -48), (0, -20), (14, -48), edge=GOLD, w=3)
    inlay(LIGHT, (0, -65), (-13, -48), (0, -25), (-3, -47))
    for side in (-1, 1):
        glow(at(28*side, -3), 50, '32fbd3', .36)
    spark(at(-36, -7), 13, 'f4ffe5', .28)
    glow(at(0, -48), 53, 'ff7d32', .34)


def render():
    v.gen = np.random.default_rng(2218)
    v.canvas = Image.new('RGB', (v.W*v.S, v.H*v.S), '#090a1b')
    v.d = ImageDraw.Draw(v.canvas)
    imperial_robe()
    wisp(124, 219, .94, -1)
    wisp(365, 170, 1.12, 1)
    glow((249, 186), 243, 'f45e24', .43)
    tally()
    silk()
    demon()
    # Two swift strokes of spirit flame cross back in front of the bronze.
    for i in range(3):
        swipe(['157886', '24bcac', JADE][i], 12-i*4,
              (510, 109+i*8), (444, 270), (336, 309-i*4), (236, 311-i*3))
    for x, y in [(95, 203), (396, 109), (365, 301), (119, 294), (310, 43)]:
        for _ in range(6):
            pos = (x+v.gen.uniform(-48, 48), y+v.gen.uniform(-36, 36))
            mote(pos, v.gen.uniform(2, 8), v.gen.choice([GOLD, 'b76a39', JADE]), -.91)
    v.finish('YanDiHaoLing')


if __name__ == '__main__':
    render()
