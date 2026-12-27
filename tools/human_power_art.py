"""人道 · 薪火、人中豪杰。Run with Python, Pillow and NumPy."""
from math import pi

import numpy as np
from PIL import Image, ImageDraw

import vital_art as v
from light_power_art import GOLD, INK, SUN, WHITE
from renewal_art import ROOT, paint, path, wash
from vital_art import arc, brush, oval, poly, ray, spark, stroke, swipe


def ember(center, size, tilt):
    points = [ray(center, size * (1 if i % 2 == 0 else .33), tilt + i*pi/4)
              for i in range(8)]
    poly(points, GOLD, INK, 2.7)
    spark(center, size*.8, WHITE, tilt+pi/2)


def pass_torch():
    # The leather grip runs diagonally across the lower half. Keep the bands
    # broad enough to read separately from the bronze cup at combat size.
    wash([(13, 76), (34, 42), (49, 53), (24, 83)], (24, 58), (38, 69),
         'ffb347', 'ce5020', '6a202f', '35152e', edge=INK, w=4.5)
    for x, y in [(19, 70), (25, 61), (31, 52)]:
        stroke([(x, y), (x+15, y+3)], INK, 3.2)
        swipe('ffcd6a', 2.4, (x, y-2), (x+8, y), (x+14, y+1))
    paint(GOLD, (15, 71), (28, 79), (23, 84), (12, 78), edge=INK, w=3.6)
    swipe(SUN, 3, (14, 77), (16, 74), (22, 78))

    # Wind pulls the outer tongues away from a nearly white heart.
    fire = path((30, 41), (19, 30, 34, 23, 28, 13), (36, 16, 38, 21, 38, 25),
                (43, 16, 55, 17, 54, 4), (67, 12, 63, 23, 60, 30),
                (66, 28, 70, 24, 72, 19), (81, 38, 65, 51, 54, 54))
    wash(fire, (43, 9), (54, 52), 'ffb828', 'ff7316', 'fa3817', 'a91537', edge=INK, w=4.2)
    paint(GOLD, (34, 41), (27, 35, 35, 30, 34, 24), (40, 28, 39, 33, 40, 34),
          (42, 26, 54, 23, 56, 13), (60, 24, 54, 32, 57, 38),
          (65, 36, 69, 31, 70, 29), (68, 42, 60, 48, 52, 50))
    paint(SUN, (36, 41), (44, 37, 44, 30, 52, 26), (49, 36, 60, 38, 52, 48))
    paint(WHITE, (39, 43), (44, 42, 47, 39, 48, 34), (51, 38, 52, 44, 48, 46))
    swipe(SUN, 2.8, (41, 28), (45, 20), (56, 19), (56, 10))
    swipe('ffab22', 3, (72, 25), (73, 36), (60, 46))

    wash([(27, 37), (60, 53), (42, 63), (29, 56)], (29, 44), (52, 58),
         'ffda61', 'e27a1a', '8b2b27', '531633', edge=INK, w=4)
    paint(SUN, (31, 46), (41, 51), (35, 57), (31, 55))
    paint(GOLD, (26, 34), (62, 51), (57, 59), (24, 43), edge=INK, w=4)
    swipe(WHITE, 3.6, (27, 39), (35, 40), (56, 51))
    ember((15, 27), 9, -.17)
    ember((71, 63), 10, .14)
    ember((37, 8), 5, .22)


def heroes():
    # The halo frames three separate heads. Reserve the warm ivory and gold
    # for the leader's topknot, head and folded lapels.
    center = (44, 41)
    wash(arc(center, 36, 36), (44, 7), (44, 59), 'aaffeb', '23f5bc', '08788e', edge=INK, w=4)
    wash(arc(center, 28, 28), (44, 15), (44, 61), '154460', '072434', '128e83', edge=INK, w=3)
    brush(arc(center, 33, 33, 3.52, 5.88), WHITE, 3.5)
    for sign in (-1, 1):
        def p(x, y):
            return (44 + sign*x, y)

        shoulder = [p(x, y) for x, y in [(6, 58), (19, 48), (31, 49), (38, 56),
                                         (39, 69), (17, 75), (6, 72)]]
        wash(shoulder, p(24, 48), p(30, 74), '81ffcf', '0db597', '11406a', edge=INK, w=4)
        swipe('b9ffde', 4, p(37, 66), p(38, 54), p(27, 52))
        paint('115066', p(30, 53), p(20, 71), p(14, 70))
        head = p(25, 41)
        wash(arc(head, 9.5, 11), p(29, 32), p(20, 50), WHITE, '72ffdc', '0ca99e', edge=INK, w=4)
        swipe(WHITE, 3, p(32, 42), p(32, 34), p(24, 33))

    robe = path((16, 74), (18, 56), (19, 51, 33, 45, 44, 42),
                (55, 45, 69, 51, 70, 56), (72, 74), (44, 84))
    wash(robe, (34, 48), (50, 82), '59f8ba', '09877b', '144565', '10203b', edge=INK, w=4.4)
    for sign in (-1, 1):
        swipe('8bffda', 4, (44+25*sign, 72), (44+23*sign, 52), (44+12*sign, 49))
    paint(GOLD, (26, 50), (36, 45), (54, 66), (47, 75), edge=INK, w=3)
    paint(WHITE, (29, 50), (35, 47), (48, 67))
    paint(GOLD, (51, 44), (62, 50), (40, 81), (32, 77), edge=INK, w=3.4)
    paint(WHITE, (53, 46), (59, 50), (36, 76))
    oval((44, 17), 6, 6, '184359', INK, 3.5)
    stroke([(38, 17), (50, 17)], GOLD, 3)
    head = path((31, 33), (30, 16, 58, 16, 57, 33), (56, 44, 49, 49, 44, 50),
                (39, 49, 32, 44, 31, 33))
    wash(head, (39, 25), (49, 48), WHITE, 'fff5b6', 'ffbc42', edge=INK, w=4.2)
    swipe(WHITE, 4.5, (35, 37), (32, 24), (48, 24))
    spark((68, 18), 9, WHITE, .13)


if __name__ == '__main__':
    v.S = 7
    for name, draw in [('PassTorchPower', pass_torch), ('HeroesPower', heroes)]:
        v.gen = np.random.default_rng(728)
        v.canvas = Image.new('RGBA', (88*v.S, 88*v.S))
        v.d = ImageDraw.Draw(v.canvas)
        draw()
        for suffix, size in [('', 88), ('_p', 32)]:
            icon = v.canvas.resize((size, size), Image.Resampling.LANCZOS)
            icon.save(ROOT/'powers'/f'{name}{suffix}.png')
