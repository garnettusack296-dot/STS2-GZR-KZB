"""光道 · four original power emblems. Run with Python, Pillow and NumPy."""
from math import pi, tau

import numpy as np
from PIL import Image, ImageDraw

import vital_art as v
from renewal_art import ROOT, paint, path, wash
from vital_art import arc, brush, curve, local, mix, oval, poly, ray, spark, stroke, swipe


INK = '110f25'
WHITE = 'fffdec'
GOLD = 'ffbb32'
SUN = 'fff691'
ICE = 'acfffd'


def refraction():
    # A sliver of the rear face gives the prism depth. The incoming ray bends
    # once inside the glass, then fans out at the opposite edge.
    top, left, right = (38, 8), (6, 74), (70, 74)
    poly([top, (46, 7), (78, 67), right, left], '5843bd', INK, 4)
    paint('b484ff', (42, 10), (45, 10), (73, 64), (70, 68))
    wash([top, left, right], (35, 13), (35, 74),
         'bcffff', '2fc4e1', '1762aa', '342489', edge=INK, w=4)
    paint('79fff6', (38, 13), (10, 71), (21, 65), (38, 29))
    paint('1e3d8a', (38, 26), (21, 65), (54, 65))
    paint('1594c2', (38, 26), (21, 65), (35, 52))
    paint('71e2ff', (38, 26), (54, 65), (66, 71))
    paint('457cfa', (10, 71), (21, 65), (54, 65), (66, 71))
    swipe(WHITE, 3.6, (39, 12), (27, 37), (12, 68))
    swipe(ICE, 2.8, (13, 70), (36, 68), (61, 70))
    paint(ICE, (4, 50), (21, 39), (54, 35), (56, 44), (23, 47), (5, 60), edge=INK, w=3)
    paint(WHITE, (5, 51), (22, 41), (53, 36), (54, 40), (22, 45), (6, 56))
    colors = ['ff4262', 'ff9635', 'fff457', '49f585', '31e5ff', 'ad6bff']
    for i, color in enumerate(colors):
        y = 15 + i*8
        poly([(52, 35+i*1.6), (82, y), (82, y+8.2), (52, 37+i*1.6)], color)
    stroke([(51, 35), (82, 15), (82, 63), (54, 45)], INK, 3.6)
    spark((22, 43), 10, WHITE, .2)
    spark((54, 40), 15, WHITE, -.14)


def rainbow_step():
    # A curled, gold-tipped boot in flight, with three outstretched pinions.
    boot = path((29, 26), (61, 18), (54, 47), (64, 58, 75, 51, 81, 41),
                (86, 58, 76, 72, 59, 74), (30, 79), (24, 68), (32, 44))
    wash(boot, (34, 34), (67, 72), '6333ad', '362780', '1b153c', edge=INK, w=4)
    paint('876dfa', (46, 32), (55, 29), (51, 49), (63, 61), (44, 54))
    paint('4161cb', (28, 65), (35, 47), (43, 54), (39, 63))
    paint(GOLD, (25, 67), (47, 65), (66, 63, 75, 53, 81, 41),
          (85, 58, 75, 72, 59, 74), (30, 79), edge=INK, w=3.8)
    swipe(SUN, 5, (29, 70), (70, 71), (79, 49))
    paint(GOLD, (30, 23), (65, 14), (61, 28), (34, 35), edge=INK, w=4)
    swipe(SUN, 4, (36, 26), (51, 20), (62, 18))
    for x, y, shade, color, lit in [(9, 42, '3445bf', '22d9f7', ICE),
                                    (5, 26, 'e75826', GOLD, SUN),
                                    (6, 8, 'ac2159', 'ff5471', 'ffe9ad')]:
        wing = path((43, 46), (38, y+4, x+14, y+13, x, y),
                    (x+4, y+18, 24, y+23, 39, 51))
        wash(wing, (x, y), (39, 47), lit, color, shade, edge=INK, w=3.5)
        swipe(lit, 3, (x+5, y+6), (24, y+15), (35, y+11), (40, 44))
    oval((39, 47), 10, 10, GOLD, INK, 3.5)
    oval((39, 47), 6, 6, '1597b9', INK, 2)
    spark((38, 46), 6, WHITE, .18)


def rainbow_return():
    # Two crescent blades fold back around a shared, open centre.
    for turn, shade, edge, glint in [(0, '3064c5', '41edff', ICE),
                                      (pi, '7436c8', 'ff8ad5', 'ffe1b1')]:
        def p(x, y):
            return local((44, 44), x-44, y-44, turn)

        tip, heel = p(68, 7), p(7, 56)
        spine = curve(heel, p(5, 21), p(37, 8), p(52, 20))
        inner = curve(p(62, 42), p(39, 28), p(22, 36), heel)
        blade = spine + [tip, p(67, 26), p(62, 42)] + inner
        wash(blade, p(29, 16), p(37, 42), WHITE, glint, edge, shade, edge=INK, w=4)
        poly(curve(p(10, 45), p(19, 17), p(40, 17), p(53, 23)) +
             [p(65, 12), p(56, 30)] + curve(p(56, 30), p(34, 21), p(16, 36), p(10, 45)), WHITE)
        poly([p(56, 30), p(64, 18), p(61, 38)], shade)
        swipe(WHITE, 2.2, p(12, 45), p(29, 24), p(56, 33))
        spark(p(30, 22), 11, WHITE, .24)
    spark((44, 44), 9, SUN, -.12)


def prismatic():
    center = (44, 44)
    # Folded ribbons of light curl round the solar disc; leave dark valleys
    # between rays so the tips stay separate in the small combat HUD.
    colors = ['ff496f', 'ff8b2a', 'ffdc35', '81ee47', '18e9aa',
              '29dfff', '5487ff', '9e5af8', 'ed5bf6', 'ff537d']
    for i, color in enumerate(colors):
        a = i*tau/len(colors)-pi/2
        base = ray(center, 17, a-.66)
        tip = ray(center, 40, a)
        outer = curve(base, ray(center, 35, a-.59), ray(center, 31, a-.16), tip)
        inner = curve(tip, ray(center, 28, a-.08), ray(center, 30, a+.17), ray(center, 16, a+.06))
        poly(outer+inner, mix(color, INK, .38), INK, 3.5)
        fold = curve(ray(center, 18, a-.47), ray(center, 30, a-.15), ray(center, 36, a-.06))
        poly(outer[2:-4] + fold[::-1], color)
        brush(fold, mix(color, WHITE, .63), 3.2)
    oval(center, 21, 21, 'ff8d1e', INK, 4)
    wash(arc(center, 17, 17), (42, 28), (46, 60), WHITE, SUN, GOLD, 'fa5c17')
    brush(arc(center, 16, 16, .5, 2.6), SUN, 2.5)
    spark(center, 18, WHITE, .12)


if __name__ == '__main__':
    v.S = 7
    for name, draw in [('RefractionPower', refraction), ('RainbowStepPower', rainbow_step),
                       ('RainbowReturnPower', rainbow_return), ('PrismaticPower', prismatic)]:
        v.gen = np.random.default_rng(727)
        v.canvas = Image.new('RGBA', (88*v.S, 88*v.S))
        v.d = ImageDraw.Draw(v.canvas)
        draw()
        for suffix, size in [('', 88), ('_p', 32)]:
            icon = v.canvas.resize((size, size), Image.Resampling.LANCZOS)
            icon.save(ROOT/'powers'/f'{name}{suffix}.png')
