"""甲刃 · one local, deterministic card painting. Run with python -B tools/armor_blade_art.py."""
import argparse
from math import cos, pi, sin

import numpy as np
from PIL import ImageFilter

import sky_art as art
from rule_art import X, Y, brush, canvas, finish, glow, path, plume, rng, stroke, u
from sky_art import line, oval, poly, rgb


INK, DEEP, RUST = '#130e1c', '#461826', '#923015'
EMBER, GOLD, SUN, IVORY = '#e96a17', '#ffac27', '#ffda65', '#fff5c1'


def paint(color, *nodes, rim=None, w=2.6):
    poly(path(*nodes), color, rim, w)


def sky():
    # A cool wake bends into the same rising diagonal as the cutting edge.
    light = .85*np.exp(-((X-239)/230)**2-((Y+.38*X-284)/137)**2)
    canvas(7351, ['#100e24', '#282043', '#47326b', '#97517b', '#ff9527'], light)
    for width, colors, points in [
        (39, ('#1b172f', '#2c2757', '#574483'), ((-20, 161), (73, 6, 177, 143, 279, -30))),
        (-21, ('#262041', '#342450', '#6b437c'), ((-10, 157), (62, 56, 171, 158, 237, 35))),
        (27, ('#261a3a', '#412750', '#a9507b'), ((-15, 234), (76, 124, 166, 200, 313, 39))),
        (46, ('#131227', '#281e46', '#6b4080'), ((91, 406), (214, 276, 422, 387, 525, 171))),
        (-25, ('#131024', '#241839', '#4c3970'), ((205, 391), (351, 355, 421, 382, 529, 272))),
    ]:
        plume(width, colors, *points)
    for _ in range(24):
        x, y = u(-150, 131), u(67, 272)
        brush(u(1, 6), (*rgb(rng.choice(['#f9975c', '#b278b0', '#f5acc2'])), rng.randint(32, 99)),
              (x, y), (x+95, y-62, x+153, y-13, x+253, y-117), dry=.56)


def shield():
    # A single tilted, foreshortened shield. Its near lip is broken at the strike.
    def p(t, r=1):
        return 381+r*(89*cos(t)+55*sin(t)), 148+r*(-25*cos(t)+155*sin(t))

    def band(r, s, a, b, c, edge=None):
        t = np.linspace(a, b, max(4, int(abs(b-a)*34)))
        poly([p(i, r) for i in t] + [p(i, s) for i in t[::-1]], c, edge, 1.6)

    rim = [p(t) for t in np.linspace(0, 2*pi, 180)]
    poly([(x+13, y+1) for x, y in rim], '#272040', INK, 5)
    poly(rim, '#171326', INK, 4.5)
    for j in range(10):
        a, b = 2*pi*j/10, 2*pi*(j+1)/10
        band(.72, .23, a, b-.025, rng.choice(['#29234a', '#211b41', '#302455']), INK)
        band(.95, .82, a, b, rng.choice(['#49356b', '#3a305c', '#594274']), INK)
        band(.99, .93, a, b, '#74609b' if 3 <= j <= 7 else '#534379')
        band(.92, .84, a, a+.17, '#886092')
        band(.78, .74, a, b, '#574077')
        x, y = p(a+.26, .875)
        oval(x, y, 4.4, 6.3, '#2f2544', INK, 1.5)
        oval(x-1, y-2, 2.7, 3.6, '#b495bf')
    for _ in range(75):
        t, r = u(0, 2*pi), u(.56, .99)
        stroke([p(i, r) for i in np.linspace(t, t+u(.05, .52), 15)], u(.6, 4),
               (*rgb(rng.choice(['#d08ddd', '#1a1234'])), rng.randint(30, 100)), .58)
    for radius, color in [(.47, INK), (.42, '#52406f'), (.37, '#21152e')]:
        poly([p(t, radius) for t in np.linspace(0, 2*pi, 52)], color)
    paint('#413259', (357, 158), (345, 73, 392, 77, 411, 154), (397, 126, 393, 161), (399, 203, 382, 185))
    # Lit lips on deep cracks, not a decorative sunburst.
    for points in [
        [(336, 173), (307, 114), (307, 90), (290, 85), (283, 40)],
        [(344, 170), (338, 108), (327, 85), (338, 65), (322, 22)],
        [(343, 169), (383, 86), (370, 69), (382, 33), (381, -10)],
        [(346, 189), (371, 228), (363, 248), (391, 258), (405, 304)],
        [(348, 167), (411, 173), (419, 189), (449, 184), (488, 199)],
        [(347, 186), (410, 209), (426, 240), (452, 248), (471, 269)],
    ]:
        line(points, '#0d0a19', 6)
        line([(x-2, y) for x, y in points], '#c77675', 1.8)
        line(points[:3], GOLD, 2)
    glow(349, 174, 77, '#fa6c14', .68)


def scale(x, y, size, angle, depth=1):
    """A folded gilt lamella, still riveted or peeling away in perspective."""
    def pos(a, b):
        return x+size*(a*cos(angle)-depth*b*sin(angle)), y+size*(a*sin(angle)+depth*b*cos(angle))

    def facet(color, *nodes, rim=None, w=2.6):
        poly([pos(*p) for p in path(*nodes)], color, rim, size*w)

    facet(DEEP, (-24, -14), (-11, -23, 15, -13, 32, 0), (21, 5, 8, 24, -19, 19),
          (-15, 7, -24, -14), rim=INK, w=3.8)
    facet(EMBER, (-23, -14), (-8, -22, 18, -11, 31, 0), (7, 1, -7, 8, -18, 6))
    facet(GOLD, (-22, -14), (-7, -22, 17, -10, 31, 0), (5, -7, -1, 0, -14, 0))
    facet(SUN, (-21, -14), (-6, -22, 14, -10, 30, -1), (3, -9, -7, -11, -19, -8))
    facet('#b94912', (-17, 8), (-4, 9, 9, -1, 31, 0), (14, 5, 2, 16, -17, 16))
    facet(GOLD, (-18, 18), (-3, 19, 12, 9, 31, 0), (17, 6, 4, 23, -18, 18))
    facet(IVORY, (-16, 3), (-1, 6, 6, -4, 31, 0), (12, -1, -5, 11, -16, 3))
    stroke([pos(*p) for p in path((-23, -13), (-13, -20, 5, -15, 20, -6))], 2*size, IVORY, .34)


def pauldron():
    # Close crop of the empty right shoulder: lacquer underneath, three tiers
    # of overlapping lames and a rolled crest with inset garnet studs.
    paint('#211325', (-10, 236), (14, 179, 111, 160, 141, 250), (172, 365), (159, 401), (-10, 401), rim=INK, w=6)
    for i in [2, 1, 0]:
        x, y = 64+i*12, 276+i*36
        paint('#742123', (-16, y+60), (x+17, y+46, x+53, y+21, x+67, y-14),
              (x+88, y+26), (x+63, y+72, 53, y+91, -18, y+91), rim=INK, w=5)
        brush(9, '#d44719', (-12, y+68), (x+31, y+41, x+50, y+35, x+72, y+8))
        brush(5, GOLD, (-12, y+75), (x+19, y+61, x+60, y+34, x+78, y+15))
    for i in [2, 1, 0]:
        for j in [3, 2, 1, 0]:
            scale(3+j*38+i*8, 270+35*i-5*j*j, 1.07-.06*j, 1.42-.28*j, 1.21)
    paint(DEEP, (-18, 231), (22, 155, 81, 149, 133, 195), (127, 246, 64, 290, -12, 285), rim=INK, w=6)
    paint('#a64116', (-16, 236), (10, 172, 77, 153, 129, 194), (95, 230, 42, 256, -11, 253))
    paint(GOLD, (-8, 225), (29, 165, 78, 155, 130, 194), (107, 192, 106, 187),
          (97, 208, 77, 231, 19, 238), (51, 212), (29, 223, 12, 216, -8, 225))
    paint(SUN, (13, 207), (42, 168, 81, 161, 126, 192), (86, 173, 68, 206, 40, 211), (57, 194))
    # Raised ribs catch the same light as the individual scales underneath.
    for x, y, dx in [(47, 181, -53), (79, 173, -49), (108, 181, -34)]:
        brush(9, RUST, (x, y), (x, y+23, x+dx*.61, 230, x+dx, 247))
        brush(4.2, SUN, (x-3, y), (x-3, y+21, x+dx*.61-5, 230, x+dx-6, 246))
    brush(6, IVORY, (-1, 221), (30, 172, 80, 158, 131, 195))
    for w, c in [(24, INK), (17, '#382235'), (4, '#98511c')]:
        brush(w, c, (-34, 258), (50, 271, 111, 227, 132, 191))
    for w, c in [(9, EMBER), (3.5, SUN)]:
        brush(w, c, (-19, 278), (54, 284, 123, 232, 132, 191))
    for x, y, r in [(17, 258, 6), (57, 248, 10), (94, 229, 5.8)]:
        oval(x, y, r+2, r+1, GOLD, INK, 2)
        oval(x, y, r-1, r-2, '#952223', DEEP, 1.5)
        oval(x+1, y-2, r*.45, r*.36, '#fa451f')
        oval(x+2, y-3, r*.22, r*.19, IVORY)


def blade():
    # Build a single continuous edge with a dark fuller. Interpolate across
    # two Beziers so highlights follow the steel all the way to the tip.
    tip = (450, 34)
    spine = np.array(art.bez([(147, 193), (235, 169), (360, 155), tip], 150))
    edge = np.array(art.bez([(161, 278), (310, 269), (420, 181), tip], 150))

    def q(t, h):
        i = round(t*150)
        return tuple(spine[i]+h*(edge[i]-spine[i]))

    def strip(a, b, color, start=0, end=1):
        t = np.linspace(start, end, 96)
        poly([q(i, a) for i in t]+[q(i, b) for i in t[::-1]], color)

    def drag(a, b, h, k, width, color, dry=.27):
        stroke([q(t, v) for t, v in zip(np.linspace(a, b, 32), np.linspace(h, k, 32))], width, color, dry)

    poly(list(map(tuple, spine))+list(map(tuple, edge[::-1])), DEEP, INK, 6)
    strip(.015, .11, GOLD)
    strip(.09, .27, '#803017')
    strip(.25, .83, EMBER)
    strip(.31, .68, GOLD)
    strip(.61, .77, '#722218')
    strip(.77, 1, SUN)
    strip(.914, .997, IVORY)
    # Reflections are broad and angular, not a smooth gradient.
    for color, pts in [
        ('#b34112', [(0, .24), (.35, .24), (.18, .53), (.25, .49), (.14, .67), (0, .73)]),
        (SUN, [(.25, .64), (.47, .22), (.64, .22), (.5, .48), (.56, .44), (.43, .64)]),
        (IVORY, [(.36, .63), (.52, .24), (.58, .19), (.48, .49), (.49, .37)]),
        ('#ec6b13', [(.51, .64), (.75, .22), (.87, .16), (.72, .51), (.78, .45), (.72, .66)]),
        (SUN, [(.69, .53), (.93, .09), (1, .14), (.77, .65), (.79, .46)]),
        ('#ef7613', [(.05, .81), (.31, .75), (.23, .89), (.24, .86), (.16, .94)]),
        (IVORY, [(.3, .98), (.43, .79), (.59, .72), (.53, .89), (.68, .73), (.67, .96)]),
    ]:
        poly([q(t, h) for t, h in pts], color)
    for _ in range(125):
        t, h = u(.03, .91), u(.13, .9)
        color = (*rgb(rng.choice([IVORY, SUN, GOLD, RUST])), rng.randint(30, 137))
        drag(t, min(.99, t+u(.03, .25)), h, h-u(0, .1), u(.4, 3.5), color, .67)
    for h, k, w, color in [(.02, -.01, 4, IVORY), (.19, .09, 11, DEEP), (.22, .12, 3, SUN),
                           (.61, .56, 4, SUN), (.73, .73, 3, EMBER), (.96, .98, 7, IVORY)]:
        drag(.03, 1, h, k, w, color, .12)
    drag(.35, .98, .98, .99, 3, '#ffffed')
    # The last three scales are nearly flush with the spine.
    for x, y, size, a, d in [(291, 159, 1.24, -.51, .49), (246, 174, 1.35, -.44, .64),
                            (199, 186, 1.31, -.39, .75), (165, 213, 1.15, -.56, 1.04)]:
        scale(x, y, size, a, d)
    paint(DEEP, (149, 196), (166, 212, 190, 233, 227, 229), (195, 246, 197, 260, 157, 276),
          (164, 256, 164, 223, 149, 196), rim=INK, w=3)
    paint(EMBER, (151, 201), (177, 226, 194, 230, 222, 230), (183, 245, 178, 261, 159, 273))
    paint(GOLD, (151, 200), (172, 228, 195, 230, 224, 230), (198, 238, 184, 252, 159, 273), (187, 236))
    brush(4, IVORY, (151, 198), (168, 221, 184, 232, 225, 230))


def shatter():
    # Broken purple steel in front of the lower bevel anchors the crossover.
    paint('#352749', (314, 232), (305, 198), (326, 208), (337, 187), (363, 211), (361, 244),
          (345, 231), (336, 248), rim=INK, w=3.8)
    paint('#8c5580', (314, 232), (306, 199), (323, 219), (335, 244))
    paint('#f48c50', (305, 198), (324, 209), (338, 185), (351, 207), (337, 199), (323, 214))
    for x, y, length, angle in [(339, 186, 126, .48), (343, 181, 86, 1.23), (337, 183, 64, 2.12),
                                (341, 181, 94, -.35), (340, 181, 26, -2.02), (339, 182, 47, -2.74)]:
        for c, r, k in [(EMBER, 6, 1), (SUN, 4, .82), (IVORY, 2, .71)]:
            dx, dy = cos(angle), sin(angle)
            poly([(x+r*dy, y-r*dx), (x+length*k*dx, y+length*k*dy), (x-r*dy, y+r*dx)], c)
    for _ in range(37):
        a, r = u(-.56, 2.16), u(25, 162)
        x, y = 345+r*cos(a), 177+r*sin(a)
        w = u(1.1, 5.4)
        if w > 4.6:
            poly([(x, y), (x+10, y-14), (x+17, y+2), (x+7, y+7)], '#39264c', INK, 2.4)
            poly([(x, y), (x+10, y-14), (x+6, y)], GOLD)
        else:
            poly([(x, y), (x+w*2.5*cos(a), y+w*2.5*sin(a)), (x+w*sin(a), y-w*cos(a))], rng.choice([EMBER, GOLD, IVORY]))
    glow(339, 182, 36, '#ff8e10', .78)
    glow(339, 182, 14, '#fff7a0', 1.1)


def scumble():
    """Drag small angular dabs of the existing pigment along local contours."""
    base = art.im
    px = base.load()
    grey = base.convert('L').filter(ImageFilter.GaussianBlur(3))
    dy, dx = np.gradient(np.asarray(grey, dtype='f'))
    slopes = np.arctan2(-dx, dy)
    for _ in range(24000):
        i, j = rng.randrange(base.width), rng.randrange(base.height)
        x, y = i/art.S, j/art.S
        a = slopes[j, i] if abs(dx[j, i])+abs(dy[j, i]) > .9 else -.56
        a += u(-.55, .55)
        d, w = u(2, 10), u(.4, 2.3)
        tx, ty, nx, ny = cos(a)*d, sin(a)*d, -sin(a)*w, cos(a)*w
        v = rng.randint(-24, 22)
        paint_tint = tuple(max(0, min(255, c+v)) for c in px[i, j])
        poly([(x-tx, y-ty), (x+nx, y+ny), (x+tx+nx, y+ty+ny),
              (x+.53*tx-nx, y+.53*ty-ny), (x-.71*tx-nx, y-.71*ty-ny)],
             (*paint_tint, rng.randint(28, 126)))


def portrait():
    sky()
    shield()
    for width, colors, points in [
        (-15, (RUST, EMBER, GOLD), ((10, 251), (58, 98, 207, 206, 297, 91))),
        (16, ('#8f2919', EMBER, GOLD), ((31, 358), (176, 355, 275, 264, 348, 198))),
        (6, ('#76352c', EMBER, SUN), ((125, 376), (198, 325, 279, 323, 336, 245))),
    ]:
        plume(width, colors, *points)
        brush(2.8, SUN, *points)
    pauldron()
    glow(143, 207, 54, '#ff871b', .55)
    blade()
    for args in [(87, 141, .64, -.53, .86), (136, 159, .91, -.18, .77),
                 (132, 227, .66, -.86, .95), (154, 260, .81, -.45, 1.25),
                 (186, 291, .75, -.32, .78), (185, 144, .39, -.51, .99)]:
        scale(*args)
    for _ in range(63):
        x = u(6, 263)
        y = rng.choice([u(96, 174), u(324, 383)])-.24*x
        w = u(.5, 3.2)
        poly([(x, y), (x+3*w, y-2*w), (x+w, y+w)], rng.choice([GOLD, SUN, EMBER]))
    shatter()
    scumble()
    return finish()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--redraw', action='store_true', help='replace only the existing ArmorBladeToken portrait')
    args = parser.parse_args()
    image = portrait()
    target = art.OUT / 'ArmorBladeToken.png'
    with target.open('wb' if args.redraw else 'xb') as stream:
        image.save(stream, 'PNG')
    print(target.name, image.size, image.mode)
