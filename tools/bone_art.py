"""Paint 碎骨反击 and its bone-shell HUD emblem locally, without source images.

python -X utf8 -B tools/bone_art.py  (add --redraw to replace these three PNGs)
"""
import argparse
from math import hypot

import numpy as np
from PIL import Image, ImageDraw

from sky_art import OUT, X, Y, U, blend, oval, poly, rand, rgb
from rule_art import brush, canvas, finish, glow, path, plume, stroke


INK, IRON, SLATE = '#100f1c', '#192331', '#354552'
PINE, JADE, MINT, FROST = '#073c40', '#139e82', '#76f3bd', '#dcffe1'
OCHRE, GOLD, BONE, LIGHT = '#915634', '#efad58', '#ffdf95', '#fff5cf'


def nib(project, scale=1):
    """Set local axes for the planes and tapered brush marks of one bone."""
    def points(nodes):
        return [project(x, y) for x, y in path(*nodes)]

    def paint(color, *nodes, rim=0):
        poly(points(nodes), color, INK if rim else None, rim*scale)

    def mark(width, color, *nodes):
        stroke(points(nodes), width*scale, color, .25)

    return paint, mark


def furnace():
    light = np.exp(-((X-178)/215)**2-((Y-144)/164)**2)
    canvas(8372, ['#190f21', '#43172a', '#90252a', '#e85120', '#ffb537'], light)
    # Wind curls back around the dark shapes; leave quiet red behind each tip.
    for width, colors, nodes in [
        (76, ('#461726', '#76202b', '#b93224'), [(-25, 0), (54, 84, 149, -2, 366, -42)]),
        (43, ('#ee6925', '#a82722', '#ffd75a'), [(-23, 56), (70, 123, 126, 15, 255, -20)]),
        (46, ('#be331d', '#902223', '#ff9934'), [(-28, 288), (-6, 164, 65, 166, 204, 28)]),
        (65, ('#4a1629', '#57192b', '#a82e25'), [(232, 120), (373, -8, 415, 58, 546, -30)]),
        (51, ('#7b1d27', '#511631', '#ba3324'), [(139, 222), (371, 160, 433, 180, 541, 86)]),
        (79, ('#3f1526', '#250f25', '#7d1b29'), [(92, 405), (255, 290, 413, 388, 542, 181)]),
        (32, ('#9e2822', '#611a2a', '#ed5424'), [(345, 342), (442, 304, 472, 258, 531, 243)]),
    ]:
        plume(width, colors, *nodes)
    for _ in range(32):
        x, y = U(-50, 550), U(-20, 340)
        dx, dy = (x-176)*.36, (y-171)*.36
        brush(U(.5, 6), (*rgb(rand.choice([GOLD, '#fa6528', '#401328'])), rand.randint(50, 160)),
              (x-dx, y-dy), (x, y+U(-6, 6), x+dx, y+dy))
    for width, nodes in [(12, [(-18, 205), (-17, 90, 142, 156, 190, 10)]),
                         (20, [(85, 354), (117, 264, 392, 380, 503, 185)]),
                         (8, [(44, 13), (97, 87, 135, 38, 211, -24)])]:
        brush(width*2.8, '#eb4721', *nodes)
        brush(width, '#ff9b2e', *nodes)
        brush(width*.24, BONE, *nodes)


def knuckle(x, y, r):
    fill, pen = nib(lambda a, b: (x+a*r/16, y+b*r/16), r/16)
    fill(IRON, (-17, -3), (-14, -12), (-5, -15), (8, -12), (17, -3),
         (11, 10), (1, 14), (-9, 10), (-15, 12), rim=3)
    fill('#5b6264', (-16, -3), (-11, -12), (2, -14), (14, -6),
         (1, -7), (-4, 1), (-13, 4))
    fill(SLATE, (15, -5), (7, 9), (-4, 10), (1, 2), (2, -5))
    pen(3, GOLD, (-16, 1), (-14, -18, 1, -17, 12, -8))
    pen(2, MINT, (14, -3), (10, 10, 3, 12))
    pen(2, INK, (-8, 7), (-1, 2, -5, -6, 8, -9))


def talon(x, y, tx, ty, width, side):
    """A curved finger of the folded iron wing, broad at the knuckle."""
    dx, dy = (tx-x)/100, (ty-y)/100
    k = width/hypot(dx, dy)/32*side
    fill, pen = nib(lambda a, b: (x+dy*a*k+dx*b, y-dx*a*k+dy*b), width/32)
    fill(INK, (-11, -3), (-51, 13, -65, 66, 0, 100), (-32, 65, -28, 33, 16, 5), rim=3)
    fill(SLATE, (-10, -3), (-49, 19, -60, 65, -1, 99),
         (-43, 59, -35, 27, 5, 3), (-4, 4))
    fill(IRON, (0, 0), (-34, 22, -46, 58, -1, 99), (-34, 62, -33, 27, 14, 4))
    fill('#558884', (14, 4), (-31, 36, -33, 61, -1, 99), (-34, 64, -35, 31, 8, 6))
    fill('#a7815e', (-10, -1), (-48, 22, -55, 61, -15, 87),
         (-45, 57, -40, 26, -21, 13), (-22, 18))
    pen(3, GOLD, (-12, 0), (-46, 18, -52, 56, -32, 69))
    pen(2, MINT, (-1, 98), (-32, 61, -35, 36, 12, 6))
    pen(2, '#849293', (-21, 16), (-38, 34, -38, 53, -29, 66))
    pen(3, INK, (-11, -1), (-10, 8, -3, 6, 7, 11))
    knuckle(x, y, width*.54)


def strut(x, y, tx, ty, width):
    dx, dy = (tx-x)/100, (ty-y)/100
    k = width/hypot(dx, dy)/32
    fill, pen = nib(lambda a, b: (x+a*dx-b*dy*k, y+a*dy+b*dx*k), width/32)
    fill(IRON, (-1, -12), (31, -9, 66, -6, 91, -18), (104, -11), (96, 18),
         (79, 22), (67, 13), (28, 6, -2, 19), (-10, 1), rim=3.5)
    fill('#596673', (-4, -11), (37, -6, 77, -11, 92, -17), (78, 0),
         (81, -5), (68, 2), (13, 1), (3, 10))
    fill(SLATE, (3, 12), (43, -1, 63, 8), (87, 2), (78, 17), (66, 10), (37, 5))
    pen(4, '#d99958', (0, -11), (28, -9, 70, -8, 92, -18))
    pen(2, BONE, (10, -10), (40, -8, 80, -12))
    pen(2, MINT, (3, 16), (30, 5, 62, 9, 82, 20))
    pen(2, INK, (7, 3), (24, -2, 65, 1))
    knuckle(x, y, width*.61)


def wings():
    # Lower, foreshortened wing closes behind the breastplate.
    for x, y, tx, ty, width in [(362, 273, 293, 387, 23), (329, 280, 257, 365, 24),
                                (299, 279, 212, 357, 25), (268, 267, 184, 334, 24)]:
        talon(x, y, tx, ty, width, -1)
    strut(273, 268, 375, 264, 26)
    strut(209, 200, 279, 269, 31)
    knuckle(374, 263, 16)
    # The nearer wing is raised, with a backward-pointing spur at the elbow.
    for x, y, tx, ty, width in [(127, 122, 106, 251, 23), (101, 104, 87, 291, 31),
                                (74, 91, 74, 334, 37), (39, 83, 46, 382, 43)]:
        talon(x, y, tx, ty, width, 1)
    fill, pen = nib(lambda x, y: (x, y))
    fill(IRON, (118, 103), (125, 61, 98, 23), (149, 49, 151, 71, 149, 102), rim=4)
    fill('#647077', (101, 26), (139, 51, 140, 83), (129, 77), (130, 61, 101, 26))
    pen(3, BONE, (100, 24), (123, 38, 148, 54, 149, 88))
    strut(-22, 56, 40, 79, 34)
    strut(39, 79, 132, 92, 36)
    strut(134, 91, 178, 179, 41)


def rib(origin, span, depth, side):
    """A cast jade rib sweeps out of the sternum and hooks back under it."""
    def project(a, b):
        return chest(side*a*span/100, origin+b*depth/100)

    fill, pen = nib(project, depth/100)
    fill('#064044', (-5, -6), (39, -38, 107, -8, 103, 38), (101, 64, 67, 88, 43, 102),
         (98, 48, 84, 13, 44, 14), (17, 13, 5, 29), (-5, 22), rim=4)
    fill('#0d8878', (1, -7), (43, -34, 107, -5, 100, 40), (99, 57, 74, 85, 45, 100),
         (88, 67, 86, 40, 72, 23), (57, 1, 22, 12, 8, 20), (12, 14), (-4, 16))
    fill('#58cf99', (0, -7), (39, -34, 105, -6, 99, 41), (98, 64, 67, 86, 45, 100),
         (79, 73, 94, 53, 88, 33), (86, 36), (84, 12, 48, -6, 15, 7), (7, 14))
    fill('#bee9aa', (0, -4), (43, -35, 99, -3, 99, 31), (91, 14), (92, 20),
         (72, -5, 40, -10, 18, 2), (15, 0), (5, 10))
    fill('#015352', (56, 11), (80, 10, 88, 44, 75, 63), (82, 39, 74, 23, 56, 11))
    pen(4, LIGHT, (4, -5), (28, -25, 73, -17, 92, 10))
    pen(3, MINT, (6, 19), (42, -2, 71, 9, 79, 33))
    pen(4, MINT, (97, 21), (113, 62, 63, 88, 44, 101))
    pen(2.5, PINE, (21, 10), (36, 6, 45, 7))
    pen(1.7, PINE, (65, -9), (66, -2, 72, 1, 72, 7))
    pen(2.5, LIGHT, (76, 0), (96, 13, 94, 37))


def chest(x, y):
    return 178+x*.95-y*.34, 184+x*.34+y*.95


def shell():
    fill, pen = nib(chest)
    fill(INK, (-8, -4), (-108, -29, -117, 64, -47, 112), (-3, 163), (37, 117),
         (91, 61, 81, -23, -8, -4), rim=3)
    fill(PINE, (0, 144), (-90, 18), (0, 56), (66, 18))
    for j in range(3, -1, -1):
        rib(21+j*31, 100-16*j, 102-17*j, -1)
        rib(22+j*30, 67-10*j, 97-15*j, 1)
    fill('#418770', (-8, 110), (8, 109), (5, 149, -5, 179), (-8, 151), rim=3)
    pen(4, MINT, (-6, 128), (3, 143, -5, 177))
    # Overlapping vertebrae, rather than a human torso under the armour.
    for j in range(5, -1, -1):
        y, k = 28+j*23, 1-.115*j
        plate, seam = nib(lambda a, b: chest(a*k, y+b*k), k)
        plate('#426859', (-19, -7), (1, -2), (17, -10), (13, 10), (3, 25),
              (-5, 24), (-13, 15), rim=3.6)
        plate('#92d7a1', (-18, -5), (0, 2), (15, -8), (10, 8), (1, 21), (-7, 14))
        plate(BONE, (-17, -5), (-2, 0), (2, 18), (-9, 12))
        seam(3, LIGHT, (-18, -6), (-12, 6, -1, 17))
        seam(2, PINE, (1, 19), (6, 10, 6, 4))
    # Resplendent pearl held between the wing roots.
    x, y = chest(0, 0)
    oval(x, y, 32, 32, IRON, INK, 4)
    oval(x, y, 27, 27, OCHRE, GOLD, 2)
    oval(x, y, 24, 24, PINE, INK, 3)
    for i in range(20):
        t = i/20
        oval(x+t*4, y-t*8, 20-17*t, 20-17*t, blend('#007063', '#6bfbb6', t**.75))
    brush(3, MINT, (158, 184), (160, 199, 178, 208, 193, 195))
    oval(186, 174, 6, 4, FROST)
    oval(177, 179, 2, 2, LIGHT)
    glow(184, 179, 36, '#2effbd', .32)


def lance(tip_x, tip_y, reach, width):
    # All four trajectories recede toward the same pearl. Vary length and
    # foreshortening so the enormous front spear overlaps the smaller ones.
    dx, dy = tip_x-178, tip_y-184
    distance = hypot(dx, dy)
    dx, dy = dx/distance, dy/distance
    k, w = reach/215, width/60

    def project(a, b):
        return tip_x+a*k*dx-b*w*dy, tip_y+a*k*dy+b*w*dx

    fill, pen = nib(project, w**.6)
    source = -distance/k+25/k
    fill('#047667', (source, -5), (-231, -13), (-237, -21), (-119, -5),
         (-118, 14), (-180, 12), (-238, 19), (-226, 12), (source, 5))
    pen(19, '#19c99c', (source, 0), (-239, 0, -180, 0))
    pen(6, FROST, (source, 0), (-233, -4, -177, 0))
    for j in range(10):
        a, b = U(source-14, -166), rand.choice([-1, 1])*U(11, 37)
        pen(U(.6, 3.6), rand.choice((MINT, JADE, GOLD)), (a, b),
            (a+37, b*.8, a+U(60, 126), b*.73))
    # Knobbed shank and two chipped barbs at the socket.
    fill(PINE, (-218, -3), (-211, -12), (-202, -13), (-195, -8),
         (-182, -5, -166, -11, -147, -15), (-137, 13), (-171, 7, -189, 4, -201, 12),
         (-212, 8), rim=3)
    fill('#7cb890', (-215, -3), (-207, -12), (-190, -6), (-152, -11),
         (-150, 6), (-192, 1), (-204, 7), (-209, 2))
    fill(BONE, (-215, -2), (-208, -10), (-187, -5), (-153, -9),
         (-163, 0), (-189, -2), (-203, 1), (-206, -3))
    pen(3.5, LIGHT, (-212, -6), (-197, -5, -181, -4, -162, -10))
    pen(2.4, MINT, (-205, 10), (-190, 0, -164, 7, -143, 8))
    fill('#377667', (-158, -5), (-184, -34), (-158, -25, -143, -27, -119, -22),
         (-116, 15), (-150, 28), (-174, 36), (-153, 12), rim=3.5)
    fill(BONE, (-181, -32), (-144, -22), (-154, -17), (-158, -11))
    fill(MINT, (-167, 31), (-137, 7), (-126, 19))
    # Ivory edge above a dark jade hollow. The chipped cutting edge and the
    # countercurve beneath it meet well in front of the brightest bevel.
    fill('#335549', (-156, -13), (-144, -23), (-127, -21), (-118, -26), (-89, -22),
         (-82, -18), (-79, -20), (-56, -17, -21, -5, 0, 0),
         (-67, 6, -100, 29, -137, 24), (-155, 16), (-164, 5), rim=3.8)
    fill('#c08646', (-157, -12), (-144, -22), (-128, -19), (-118, -25), (-89, -21),
         (-82, -17), (-79, -19), (0, 0), (-71, -1), (-130, 5), (-160, 10))
    fill(BONE, (-154, -12), (-144, -21), (-134, -17), (-115, -24), (-91, -21),
         (-84, -16), (-78, -18), (-5, -1), (-99, -6), (-132, -1), (-126, -6), (-153, 4))
    fill(LIGHT, (-141, -12), (-115, -23), (-88, -20), (-84, -16), (-76, -18),
         (-4, -1), (-115, -13), (-127, -10), (-121, -14))
    fill('#84c496', (-154, 9), (-129, 3, -72, -6, -1, 0),
         (-72, 4, -99, 26, -135, 22), (-127, 16), (-144, 20))
    fill(JADE, (-150, 11), (-110, 1, -67, 0, -9, 1), (-69, 6, -96, 18, -117, 19),
         (-99, 11), (-132, 15), (-127, 11))
    fill(PINE, (-141, 10), (-102, -4, -46, 1, -6, 0), (-69, 1, -94, 7, -132, 12))
    pen(4.7, MINT, (-147, 16), (-83, 16, -79, 2, -2, 0))
    pen(2.3, FROST, (-107, 17), (-65, 3, -20, 1, 0, 0))
    pen(3.2, LIGHT, (-153, 4), (-116, -8, -54, -6, 0, 0))
    pen(3, LIGHT, (-153, -10), (-131, -23, -107, -26, -85, -19))
    fill(INK, (-119, -25), (-124, -17), (-121, -13), (-128, -7), (-123, -13), (-126, -17))
    fill('#ae6f40', (-88, -21), (-87, -15), (-79, -10), (-86, -16))
    pen(3, INK, (-140, -18), (-161, -9, -145, 7, -157, 15))
    for _ in range(19):
        a = U(-134, -58)
        b = U(-.17, -.06)*abs(a)
        pen(U(.4, 1.6), (*rgb(rand.choice((LIGHT, OCHRE))), rand.randint(65, 154)),
            (a, b), (a+8, b+1, a+U(10, 35), b+U(0, 4)))


def volley():
    furnace()
    wings()
    glow(217, 177, 90, '#00c384', .55)
    for args in [(227, 18, 124, 29), (334, 24, 160, 37), (436, 172, 174, 40),
                 (465, 60, 222, 64)]:
        lance(*args)
    shell()
    # Fragments carried in the same slipstream, not a uniform particle field.
    for x, y, dx, dy in [(165, 74, 3, -17), (241, 92, 11, -21), (288, 54, 6, -5),
                         (340, 63, 15, -8), (375, 135, 27, -7), (296, 204, 14, -1),
                         (315, 229, 32, 5), (368, 210, 9, 3), (264, 144, 16, -10),
                         (68, 304, -14, 19), (186, 333, -7, 14), (413, 292, -18, 19)]:
        p = [(x, y), (x+dx*.35+dy*.19, y+dy*.35-dx*.19), (x+dx, y+dy),
             (x+dx*.33-dy*.22, y+dy*.33+dx*.22)]
        poly(p, JADE, INK, 2)
        poly(p[:3], BONE)
    brush(15, PINE, (-21, 210), (15, 314, 11, 354, 172, 390))
    brush(6, JADE, (-17, 225), (6, 314, 15, 344, 141, 390))
    brush(2.5, MINT, (0, 280), (19, 357, 70, 364, 150, 391))
    brush(5, JADE, (157, 385), (222, 346, 387, 407, 463, 264))
    brush(2, MINT, (227, 373), (312, 356, 398, 372, 454, 280))
    return finish()


def emblem():
    # Simplify to three pairs of ribs with dark gaps visible at 32 pixels.
    scale = 6
    im = Image.new('RGBA', (88*scale, 88*scale))
    draw = ImageDraw.Draw(im)

    def shape(color, *nodes, rim=0, mirror=False):
        p = [(round(x*scale), round(y*scale)) for x, y in path(*nodes)]
        for pts in (p, [(88*scale-x, y) for x, y in p]) if mirror else (p,):
            draw.polygon(pts, color)
            if rim:
                draw.line(pts+[pts[0]], INK, round(rim*scale), joint='curve')

    shape(SLATE, (35, 31), (25, 11), (5, 5), (12, 16, 1, 36, 11, 51),
          (14, 35, 20, 26), (17, 50, 25, 55), (29, 39), (39, 41), rim=4, mirror=True)
    shape('#80c3b3', (8, 10), (22, 19), (12, 26, 11, 42), mirror=True)
    shape(BONE, (8, 8), (23, 13), (34, 33), (19, 20), mirror=True)
    shape(LIGHT, (8, 8), (23, 13), (24, 17), mirror=True)
    shape(PINE, (44, 83), (14, 62, 14, 31, 44, 27), (74, 31, 74, 62, 44, 83), rim=5)
    shape(JADE, (44, 80), (34, 67), (44, 30), (54, 67))
    shape(MINT, (44, 80), (41, 59), (44, 40), (48, 60))
    for x, y in [(30, 62), (24, 49), (20, 36)]:
        shape('#9c7952', (45, y+1), (x, y-17, x-9, y+9, x+7, y+21),
              (x+1, y+1, 34, y+6, 44, y+12), rim=3.5, mirror=True)
        shape(BONE, (44, y+3), (28, y-7, x-3, y+2, x+5, y+16),
              (x+1, y-1, 34, y+3, 44, y+9), mirror=True)
        shape(LIGHT, (43, y+3), (32, y-4, x, y-3, x+2, y+8),
              (x+4, y, 32, y, 43, y+6), mirror=True)
    for x, y, r, color in [(44, 26, 17, INK), (44, 26, 13, BONE), (44, 26, 11, PINE),
                           (44, 26, 9, JADE), (43, 24, 7, MINT), (40, 22, 3, LIGHT)]:
        draw.ellipse(((x-r)*scale, (y-r)*scale, (x+r)*scale, (y+r)*scale), color)
    return im


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--redraw', action='store_true')
    args = parser.parse_args()
    icon = emblem()
    images = {OUT/'BoneVolley.png': volley()}
    for suffix, size in [('', 88), ('_p', 32)]:
        images[OUT.parent/'powers'/f'BoneShellPower{suffix}.png'] = icon.resize(
            (size, size), Image.Resampling.LANCZOS)
    for file, image in images.items():
        with file.open('wb' if args.redraw else 'xb') as stream:
            image.save(stream, 'PNG')
        print(file.name, image.mode, image.size, image.getextrema()[3])
