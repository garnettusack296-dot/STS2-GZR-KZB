"""奴道 · 奴印 / 随从护主. Render the two HUD sizes with Pillow and NumPy."""
from math import pi

import numpy as np
from PIL import Image, ImageDraw

import vital_art as v
from renewal_art import ROOT, paint, path, wash
from vital_art import arc, brush, oval, poly, spark, swipe


INK = '100e20'
GOLD = 'ffbc32'
LIGHT = 'fff7a6'
WHITE = 'ffffee'
ICE = 'b5fff9'


def bind_mark():
    # Gold jaws hinged at the corners of a single amber eye.
    center = (44, 44)
    oval(center, 36, 36, '632231', INK, 4)
    wash(arc(center, 35, 35), (44, 9), (44, 79),
         LIGHT, GOLD, 'a64913', 'ff9e18', '8f3317')
    oval(center, 25, 25, '2f1021', INK, 4)
    brush(arc(center, 32, 32, -3.06, -.24), WHITE, 4)
    brush(arc(center, 31, 31, .29, 2.89), GOLD, 4)
    brush(arc(center, 28, 28, .75, 2.72), LIGHT, 2.6)
    for side in (-1, 1):
        # Broad locking lugs, with a pin and a chamfered inner edge.
        def lug(x, y):
            return 44+side*x, y

        poly([lug(30, 32), lug(38, 33), lug(40, 47), lug(35, 56),
              lug(28, 55), lug(24, 44)], 'b55616', INK, 3.6)
        poly([lug(30, 34), lug(37, 35), lug(38, 43), lug(26, 44)], GOLD)
        oval(lug(32, 44), 4.4, 4.4, INK)
        oval(lug(32, 43), 2.5, 2.5, LIGHT)
        poly([lug(26, 19), lug(23, 17), lug(19, 29)], '792619')
        poly([lug(25, 68), lug(21, 71), lug(18, 60)], '632231')

    for turn in (0, pi):
        points = [v.local(center, x, y, turn) for x, y in
                  [(-10, -34), (0, -40), (10, -34), (0, -21)]]
        poly(points, GOLD, INK, 3.3)
        poly([points[0], points[1], points[3]], LIGHT)

    eye = path((15, 44), (35, 20, 52, 19, 73, 44), (52, 68, 33, 67, 15, 44))
    wash(eye, (44, 27), (44, 60), 'c1521a', GOLD, LIGHT, 'ff9a19', edge=INK, w=3.8)
    oval(center, 15, 16, 'bd3215', INK, 2.5)
    wash(arc(center, 13.8, 14.7), (44, 29), (44, 57), 'ad1d12', 'ff7113', 'ffd82e')
    paint(INK, (44, 28), (54, 42, 50, 50, 44, 60), (36, 49, 36, 39, 44, 28))
    spark((37, 37), 8.5, WHITE, -.26)
    oval((50, 51), 1.8, 1.8, LIGHT)
    spark((21, 20), 10, WHITE, -.4)


def retainer():
    # The shield remains visible between the ears and beneath the muzzle.
    shield = path((44, 6), (61, 16, 82, 17), (80, 44),
                  (79, 61, 59, 77, 44, 84), (29, 77, 9, 61, 8, 44), (6, 17),
                  (27, 16, 44, 6))
    wash(shield, (15, 14), (66, 69), WHITE, '60ffff', '12abdc', '006498', edge=INK, w=4)
    field = path((44, 14), (59, 22, 75, 23), (73, 45),
                 (72, 58, 56, 70, 44, 76), (32, 70, 16, 58, 15, 45), (13, 23),
                 (29, 22, 44, 14))
    wash(field, (19, 25), (70, 58), '107dc5', '173985', '111d4f', edge=INK, w=3)
    paint('12cbd8', (44, 69), (65, 56), (55, 67), (44, 74))
    swipe(ICE, 3.8, (10, 22), (9, 60), (43, 80))
    swipe('4dfffa', 3.4, (45, 80), (77, 61), (78, 38))

    # Mirrored cheek tufts and upright ears frame a narrow canine muzzle.
    half = [(44, 20), (34, 21), (20, 6), (18, 23), (22, 34), (15, 44),
            (23, 43), (18, 54), (29, 52), (34, 62), (44, 69)]
    head = half + [(88-x, y) for x, y in half[-2:0:-1]]
    wash(head, (31, 15), (53, 62), WHITE, 'bdedff', '559cca', '174779', edge=INK, w=4)
    for side in (-1, 1):
        def fur(color, *points):
            poly([(44+side*x, y) for x, y in points], color)

        fur('13446a', (22, 14), (21, 31), (13, 25))
        fur('39c4de', (22, 17), (20, 27), (17, 25))
        fur('206795', (0, 37), (11, 27), (19, 31), (10, 35), (14, 45), (3, 54))
        fur(ICE, (2, 53), (13, 43), (22, 50), (14, 49), (10, 56), (0, 66))
        fur(WHITE, (2, 54), (13, 43), (17, 44), (9, 50), (5, 58))
        fur(INK, (19, 33), (5, 39), (2, 46), (12, 44))
        fur('ffb728', (15, 37), (6, 40), (6, 43), (11, 42))
        fur(LIGHT, (13, 38), (7, 40), (8, 42))
    paint(WHITE, (44, 23), (48, 28), (44, 36), (40, 28))
    paint('76b7d2', (44, 43), (50, 54), (44, 59), (38, 54))
    paint(INK, (36, 54), (44, 51, 52, 54), (50, 59), (44, 63), (38, 59))
    swipe('75b8d1', 2.1, (38, 56), (43, 53), (48, 55))
    spark((11, 24), 7, WHITE, -.25)


if __name__ == '__main__':
    v.S = 7
    for name, draw in [('BindMarkPower', bind_mark), ('RetainerPower', retainer)]:
        v.gen = np.random.default_rng(728)
        v.canvas = Image.new('RGBA', (88*v.S, 88*v.S))
        v.d = ImageDraw.Draw(v.canvas)
        draw()
        for suffix, size in [('', 88), ('_p', 32)]:
            icon = v.canvas.resize((size, size), Image.Resampling.LANCZOS)
            icon.save(ROOT/'powers'/f'{name}{suffix}.png')
