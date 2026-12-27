"""问道、开炉、废蛊材与两件信物。Original offline paintings, no input images.

python -B tools/pilgrimage_art.py [class] draws missing art. Use --redraw to
replace a plate, or --check to verify the images without writing anything.
"""
import argparse
from math import pi, tau

import numpy as np
from PIL import Image, ImageOps

import vital_art as v
from human_card_art import INK, MINT, PAPER, GOLD, splash
from human_moves_art import Page, ROOT, curve as points, star
from light_path_art import backdrop, finish, flash, pine, rng, u
from renewal_art import mote, stream, wash
from vital_art import arc, brush, curve, glow, local, mix, oval, poly, ray, spark, stroke, swipe


def place(p, angle=0, scale=1, side=1):
    """Set the origin for a group of ink contours, keeping light in world space."""
    def contour(data):
        return [local(p, side*x*scale, y*scale, angle) for x, y in points(data)]
    return contour


def cinder(x, y, r, hot=False):
    # Vesicular clinker: use the same fracture line for the lit and charred faces.
    a = u(-.49, .49)
    rim = [local((x, y), i*r*u(.72, 1.1), j*r*u(.65, 1.16), a) for i, j in
           [(-1, .28), (-.81, -.39), (-.28, -.86), (.14, -.63), (.46, -.71),
            (1, -.23), (.83, .53), (.28, .76), (-.56, .63)]]
    ridge = [rim[0], (x-.26*r, y-.23*r), (x+.17*r, y+.13*r), rim[5]]
    poly(rim, '100e20', '090a16', max(1, r*.074))
    poly(rim[:6]+ridge[-2:0:-1], '612e81' if hot else '37224e')
    poly([rim[1], rim[2], ridge[1], rim[0]], '9662ab' if hot else '624478')
    poly(ridge[1:3]+[rim[7]], '261437')
    poly([rim[5], rim[6], rim[7]], '452251')
    if hot:
        stroke(rim[1:5], 'd580ea', r*.05)
        stroke([ridge[1], (x-.04*r, y-.34*r), (x-.1*r, y+.07*r), rim[7]], 'ee55c9', r*.048)
    if r > 26:
        for _ in range(6):
            q = (x+u(-.41, .44)*r, y+u(-.4, -.16)*r)
            oval(q, u(.05, .14)*r, .083*r, '130e22', t=a)


def spent():
    backdrop((249, 165), '110f21', '483653', 'af8ca0')
    # Cold, flat-grey smoke rolls out of the breach. Its dark underside is ash.
    for p, k, s in [((165, 203), 1.1, -1), ((280, 184), 1.45, 1)]:
        f = place(p, .04, k, s)
        poly(f('0 8 C-32 -74 84 -56 26 -96 C13 -109 -20 -94 -7 -141 '
               'C4 -110 66 -127 72 -91 Q76 -77 61 -67 C79 -34 8 -51 0 8'), '423748')
        poly(f('-2 -14 C-9 -68 74 -51 40 -92 Q25 -106 17 -100 '
               'Q13 -118 1 -122 C11 -101 75 -127 66 -82 Q61 -69 43 -70 Q67 -42 21 -35'), '817482')
        brush(f('0 -11 C7 -61 83 -53 47 -91 Q17 -124 -6 -129'), 'c0adac', 8)
        brush(f('19 -42 C81 -52 67 -102 93 -103 Q104 -100 96 -92'), 'b6a0a7', 4)
    for _ in range(58):
        x, y = u(16, 467), u(18, 214)
        mote((x, y), u(2, 13), rng.choice([INK, '62405f', 'be769e']), u(-1.8, -.3))
    for x in range(-18, 550, 39):
        cinder(x, 257+abs(x-250)*.3+u(-60, 30), u(42, 93))
    # The empty gold wing cases are torn apart, rather than a living golden Gu.
    for p, a, k, s in [((278, 172), .37, .92, -1), ((211, 154), -.12, 1.1, 1)]:
        f = place(p, a, k, s)
        shell = f('41 -75 Q-76 -93 -142 56 -164 90 Q-46 103 26 23 '
                  '-18 11 16 -12 -22 -13 7 -50 -8 -50')
        wash(shell, f([(0, -70)])[0], f([(0, 78)])[0], 'fff4ae', 'd89537', '7c352c', '301529', edge=INK, w=6)
        poly(f('31 -70 Q-43 -65 -89 -4 Q-49 -30 -19 -24 -5 -45 -24 -42'), 'ffe397')
        poly(f('-155 85 Q-51 54 -29 20 -41 46 -14 27 10 26 Q-65 91 -155 85'), '3c1927')
        brush(f('-148 67 Q-98 -47 14 -66'), PAPER, 7)
        brush(f('-144 80 Q-57 46 -4 -11'), 'ffbe56', 5)
        brush(f('-140 77 Q-70 -18 -17 -42'), '8b482e', 6)
        stroke(f('38 -74 -9 -50 6 -49 -23 -13 15 -12 -20 11 24 23'), 'ffcc62', 4)
        poly(f('-80 -18 -65 4 -83 17 -78 34 -98 61 -87 34 -95 17 -76 3'), INK)
        for i in range(6):
            q = f([(-103+i*12, 59-i*7)])[0]
            oval(q, 5, 3, '55232a', 'efa449', 1, a-.48*s)
    for x, y, r in [(238, 151, 44), (189, 214, 38), (287, 205, 65), (350, 253, 44),
                    (233, 245, 69), (135, 264, 34), (162, 274, 47), (311, 292, 38)]:
        cinder(x, y, r, True)
    glow((251, 212), 106, 'bb1be9', .55)
    for p, a, k in [((317, 248), -.09, 1), ((82, 282), -.55, .62)]:
        f = place(p, a, k)
        horn = f('0 19 -24 11 -9 -7 -29 -18 23 -29 Q93 -26 117 -104 Q127 -6 0 19')
        wash(horn, p, f([(15, -42)])[0], '733128', 'f0ad42', 'fff6b3', edge=INK, w=5)
        poly(f('0 9 36 -12 18 -11 Q74 -24 100 -58 Q72 -7 0 9'), '8a4029')
        brush(f('-20 -18 Q84 -16 115 -100'), PAPER, 5)
    for x in range(-12, 559, 35):
        cinder(x, u(324, 383), u(42, 78))
    for _ in range(12):
        x, y = u(94, 402), u(257, 322)
        mote((x, y), u(7, 24), rng.choice([GOLD, 'b26931', 'ee71e9']), u(-2, 2))
    brush(points('258 214 C285 151 142 113 224 24 Q242 -1 269 -5'), '968494', 29, .92, .22)
    brush(points('248 206 C285 151 148 109 232 25'), 'd1bac0', 7)
    brush(points('259 191 C288 133 200 145 223 76 Q243 48 264 81'), 'aea1ab', 10)
    splash(curve((247, 160), (145, 53), (268, 9)), 30, 61, [INK, '44324e', 'ae9bad'])


def study():
    backdrop((244, 191), '070f21', '145356', 'ea973a')
    # Interrupted, calligraphic traces of a single orbit, behind the unfolding Gu.
    for i in range(7):
        a = .12+i*tau/7
        tr = arc((249, 187), 213, 142, a, a+.84, -.46)
        stream(tr, 23, '9c4920', 'ffba32', 'fff68e')
        brush(arc((249, 187), 228, 156, a-.41, a+.55, -.46), 'ffcc57', 3)
        t = a-.46
        brush(curve(tr[-1], ray(tr[-1], 61, t+1.9), ray(tr[-1], 48, t+3.2), tr[-11]), GOLD, 6)
        mote(tr[0], 15, 'ffed8c', t)
    center = (233, 207)
    tilt = .48
    for s in (-1, 1):
        f = place(center, tilt, 1, s)
        wing = f('22 -72 C63 -86 133 -65 196 -126 Q175 -59 127 -40 138 -39 150 -46 '
                 'Q103 -4 34 -19')
        wash(wing, f([(38, -51)])[0], f([(181, -96)])[0], '732c24', 'ef9526', 'fff09b', edge=INK, w=4)
        for i in range(4):
            brush(f([(28, -56), (104, -53+i*10), (185-i*18, -112+i*22)]), 'fff6b7', 3)
        elytron = f('25 -62 C119 -73 144 45 109 92 Q104 66 82 51 Q60 -26 25 -62')
        wash(elytron, f([(72, 34)])[0], f([(126, -24)])[0], '341431', 'b35423', 'ffa626', 'ffe786', edge=INK, w=5)
        brush(f('39 -58 Q121 -48 111 79'), PAPER, 8)
        brush(f('63 -36 Q96 -10 104 32'), '773728', 11)
        for j in range(3):
            q = f([(83+11*j, -31+21*j)])[0]
            oval(q, 6-j, 8-j, '163b3b', GOLD, 2, tilt-s*.41)
        horn = f('17 -93 C23 -132 65 -133 45 -171 Q83 -150 52 -119 66 -119 26 -87')
        poly(horn, 'bd5e22', INK, 4)
        brush(f('24 -100 C42 -139 70 -134 48 -166'), 'ffef8a', 7)
    oval(local(center, 0, -79, tilt), 46, 41, '66301e', INK, 5, tilt)
    f = place(center, tilt)
    poly(f('-47 -65 -23 -108 Q0 -133 25 -104 46 -65 0 -32'), 'e58d18', INK, 4)
    poly(f('-19 -107 0 -141 16 -108 0 -61'), GOLD, '64272a', 3)
    poly(f('-9 -108 0 -132 0 -83'), PAPER)
    for s in (-1, 1):
        eye = local(center, 31*s, -89, tilt)
        oval(eye, 11, 17, '087677', INK, 4, tilt-.5*s)
        oval(eye, 6, 12, MINT, t=tilt-.5*s)
        brush(place(center, tilt, 1, s)('0 -52 Q32 -58 49 -81'), PAPER, 7)
    # The abdomen resolves into a single sunlit pill.
    oval(center, 77, 76, '63272a', INK, 6)
    for j in range(25):
        t = j/25
        col = mix('af4218', 'ffb419', min(1, 2*t)) if t < .5 else mix('ffb419', 'fffdc2', (t-.5)*2)
        oval((233-17*t, 207-28*t), 72*(1-t), 72*(1-t), col)
    for i in range(6):
        brush(arc(center, 68-i*4, 68-i*4, -.46+.47*i, 1.96+.44*i, -.4), 'ffe356', u(1.3, 5))
    glow((214, 188), 122, 'ffb627', .62)
    flash((197, 173), 36, GOLD, -.15)
    for j, color in enumerate(['eca224', 'fff181', PAPER]):
        trail = curve((-16, 313+j*16), (98, 182+j*31), (136, 366), (248, 224))
        brush(trail, color, 19-j*6, .93, .23)
    flash((225, 246), 21, 'ffae1a', -.76)
    for _ in range(29):
        mote(ray(center, u(98, 220), u(0, tau)), u(3, 13), rng.choice([GOLD, PAPER]), -.7)


def summit(x, y, k, side, lit, stone):
    f = place((x, y), 0, k, side)
    rim = f('-85 2 -56 -12 -37 -9 -20 -17 19 -9 50 -11 82 4 62 17 67 23 '
            '42 53 39 88 25 78 11 129 -8 99 -12 112 -28 64 -44 58 -59 29 -74 25')
    wash(rim, (x, y+8), (x, y+123*k), '131933', '222543', '49436a', edge=INK, w=3)
    poly(f('-78 5 -55 -11 -34 -8 -21 -16 29 -5 51 -9 79 5 16 15 -20 7'), stone)
    poly(f('-83 1 -63 12 -56 29 -48 32 -44 54 -39 28 -24 40 -13 84 -12 58 '
           '6 109 -5 37 15 57 0 16 -43 13'), stone)
    for i in range(10):
        a = u(-56, 30)
        z = u(9, 36)
        poly(f([(a, z), (a+u(2, 11), z+4), (a+12, z+u(15, 56))]), rng.choice([INK, '363960', '1d2341']))
    brush(f('-83 2 -49 -2 -21 6 31 10 75 3'), lit, 7)
    for a, h in [(14, 21), (36, 43), (49, 73), (67, 35)]:
        pine(x+side*a*k, y, h*k, INK)
    for a, h in [(63, 63), (87, 25), (27, 132)]:
        poly(f([(a, h), (a-9, h+6), (a-2, h+19), (a+4, h+8)]), '282546')


def bridge(line, near, far, palette):
    # Foreshortened stone treads: the same spline carries the stream of light.
    xy = np.asarray(line)
    d = np.gradient(xy, axis=0)
    d[:, 0] *= .24
    width = np.linspace(near, far, len(xy))[:, None]
    offset = d[:, ::-1]*[1, -1]*width/np.linalg.norm(d, axis=1)[:, None]
    a, b = xy-offset, xy+offset
    dark, mid, bright, high = palette
    for i in range(0, len(xy)-1, 3):
        j = i+3
        tread = [a[i], b[i], b[j], a[j]]
        poly([q+(0, 4+width[i, 0]*.14) for q in tread], INK, INK, 3)
        poly(tread, mix(mid, dark, u(.1, .64)), dark, 1+i*.05)
        brush([a[j], xy[j], b[j]], bright, 2)
    for side in (-1, 1):
        stroke(list(xy+offset*side), bright, 3)
        brush(xy+offset*side*1.24, mid, 6)
        brush(xy+offset*side*1.15, high, 3)
    stream(line, 15, mid, bright, high)


def branch():
    backdrop((231, 117), '19162f', '675382', 'ffc687')
    glow((243, 113), 260, 'ffab62', .81)
    oval((242, 122), 62, 62, 'ffeeb9')
    for i in range(30):
        x, y = u(-100, 450), u(9, 195)
        swipe(rng.choice(['bf7492', 'ffb080', 'ffe39d'] if abs(x-167)<170 else ['4c436e', '8f5e83']),
              u(2, 13), (x, y), (x+90, y-3), (x+u(110, 241), y-26))
    for j, (dark, lit) in enumerate([('915775', 'd78279'), ('493e68', '856386'), ('272743', '55416c')]):
        for x in range(-30, 604, 61):
            y = 160+j*55+u(-22, 44)-abs(x-245)*.38
            poly([(x-112, 397), (x-33, y+61), (x-22, y+55), (x, y), (x+15, y+51),
                  (x+35, y+69), (x+80, 393)], dark)
            poly([(x, y), (x-22, y+55), (x-33, y+61), (x-48, y+102), (x-9, y+54),
                  (x-6, y+65), (x+3, y+36)], lit)
        for _ in range(16):
            x, y = u(-166, 467), u(174, 278)+j*46
            swipe(lit, u(4, 18), (x, y), (x+75, y+27), (x+241, y-8))
    for x, y, r in [(206, 88, 7), (228, 71, 4), (248, 80, 5), (264, 68, 3)]:
        poly([(x-r, y-r*.5), (x, y), (x+r*1.3, y-r), (x, y+r*.45)], INK)
    # Two floating sanctuaries; a different path climbs to each.
    jade = ('103354', '008d9e', '3df9db', 'e5fff0')
    ember = ('591f3b', 'ce372e', 'ff7943', 'fff5a5')
    summit(114, 143, 1.05, -1, jade[2], '386378')
    summit(379, 115, .91, 1, ember[2], 'ad585e')
    for x, y, k, tint, face in [(114, 143, .92, jade[2], jade[1]), (375, 115, 1.06, GOLD, ember[1])]:
        f = place((x, y), 0, k)
        poly(f('-26 0 -26 -30 26 -30 26 0'), INK)
        poly(f('-19 -3 -19 -24 17 -24 17 -3'), face)
        poly(f('-9 -2 -9 -24 9 -24 9 -2'), tint)
        for t, s in [(-49, .68), (-28, 1)]:
            roof = place((x, y+t*k), 0, s*k)
            poly(roof('-46 -11 Q-24 0 -4 -22 0 -36 4 -22 Q24 0 46 -11 Q38 1 27 2 23 7 -23 7 -27 2 Q-38 1 -46 -11'), INK)
            brush(roof('-41 -9 Q-25 -4 0 -19 Q24 -3 43 -9'), tint, 3)
        glow((x, y-17*k), 45, tint, .52)
    left = curve((114, 138), (81, 197), (219, 185), (239, 243))
    right = curve((374, 110), (420, 178), (267, 176), (259, 243))
    bridge(left, 3, 23, jade)
    bridge(right, 3, 24, ember)
    for s, palette in [(1, ember), (-1, jade)]:
        trail = curve((249+s*20, 238), (248+s*27, 293), (137+s*72, 297), (208+s*91, 421))
        bridge(trail, 22, 91, palette)
        stream(curve((251, 250), (258+s*43, 157), (231+s*254, 166), (245+s*122, 109)), 12,
               *palette[1:])
    for p, col in [((248, 233), GOLD), ((178, 195), jade[2]), ((328, 174), ember[2])]:
        glow(p, 102, col, .48)
    flash((249, 239), 34, 'ffd569', .17)
    for x, y, h in [(2, 325, 146), (32, 358, 115), (485, 330, 145), (421, 379, 85)]:
        pine(x, y, h, INK)
        poly([(x-93, 396), (x-21, y-8), (x, y-16), (x+35, y+9), (x+97, 396)], INK)


def rod(p, a, k, tint, highlight):
    f = place(p, a, k)
    poly(f('-60 -5 56 -5 61 -2 60 6 -60 6'), tint, INK, 3)
    poly(f('-58 -4 55 -4 57 -1 -57 1'), highlight)
    for x in (-51, 48):
        poly(f([(x, -5), (x+5, -5), (x+5, 6), (x, 6)]), GOLD, INK, 1)
    brush(f('-56 -3 11 -3 52 -4'), PAPER, 2)


def formula():
    backdrop((238, 182), '080f25', '224568', '34becc')
    # An unrolled silk formula; its broken ink circle is the ground for a
    # second, hovering star diagram rather than rows of pseudo-calligraphy.
    for _ in range(21):
        x, y = u(14, 493), u(5, 368)
        swipe(rng.choice(['396282', '07142b', '1f2d4a']), u(4, 18), (x, y), (x+175, y-49))
    for j in range(3):
        brush(arc((241, 176), 227+j*8, 141+j*8, -2.73, -.01, -.35), '4498b0', 4-j)
    for j in range(4):
        rod((100+j*15, 91-j*6), -1.1+j*.23, .75, '9e4225', 'f9ae48')
    center, angle = (244, 202), -.27
    f = place(center, angle)
    silk = f('-154 -112 Q-80 -113 -48 -105 Q113 -83 156 -112 158 87 '
             'C57 128 23 63 -159 108')
    wash(silk, (113, 255), (393, 169), '773529', 'ffc563', 'fff1ba', 'e5ad5a', '733129', edge=INK, w=6)
    for y, b, c in [(-91, -86, -84), (87, 66, 74)]:
        for dt in (0, 6):
            line = curve(*f([(-154, y+dt), (-51, b+dt), (59, c+dt), (156, b+dt)]))
            stroke(line, 'a55429', 1+dt*.38)
    for _ in range(60):
        x, y = u(-144, 107), u(-73, 62)
        swipe(rng.choice(['e4a356', 'ca9143', 'fff4c1']), u(1, 3), *f([(x, y), (x+u(5, 37), y+1)]))
    for side in (-1, 1):
        q = local(center, 155*side, -10, angle)
        g = place(q, angle)
        rod(q, angle+pi/2, 2.16, '9b4027', 'ffda64')
        paper = g('-23 -96 Q0 -106 23 -94 23 107 Q0 123 -23 107')
        wash(paper, *g([(-24, 0), (24, 0)]), '6e3226', 'bd6b2a', 'fff2a0', 'd0984e', '592526', edge=INK, w=5)
        for y in (-95, 88):
            poly(g([(-25, y), (24, y), (24, y+15), (0, y+20), (-25, y+15)]), 'a12b23', INK, 4)
            stroke(g([(-24, y+3), (0, y+7), (24, y+3)]), GOLD, 3)
        oval(g([(0, 107)])[0], 24, 9, 'fab854', INK, 3, angle)
        oval(g([(0, 113)])[0], 8, 7, '642a2a', INK, 2, angle)
        brush(g('-1 -76 Q-5 -13 -1 85'), PAPER, 4)
    for j in range(6):
        brush(arc(center, 105+j, 64+j, j+.03, j+.98, angle), '8c4730', u(2, 7), 1, .3)
    ink = '122847'
    for side in (-1, 1):
        g = place(center, angle, 1, side)
        poly(g('0 -16 Q40 -76 106 -49 Q85 -9 13 -6 80 2 80 39 Q33 48 0 5'), ink)
        brush(g('7 -11 39 -34 84 -45 42 -17 7 -11'), '43818c', 13)
        brush(g('7 0 Q48 5 71 34'), '56838b', 13)
        brush(g('4 -26 Q9 -54 23 -65'), ink, 5)
    poly(f('0 -40 16 -9 0 58 -17 -8'), ink)
    poly(f('0 0 7 10 0 38 -7 10'), '438c8f')
    # Stars project out of the diagram. The lacquer counting rods float across
    # the lower right edge; their loose bundle is separate from the silk.
    ring = [(245, 79), (187, 109), (129, 150), (205, 193), (187, 246), (259, 218),
            (334, 238), (319, 183), (368, 103), (306, 118), (245, 79)]
    for line in (ring, [ring[2], (241, 184), ring[8]], [ring[0], (241, 184), ring[5]]):
        stroke(line, '0a587b', 5)
        stroke(line, '66ffff', 2)
    for j, q in enumerate(ring[:-1]):
        r = 14 if j in (0, 2, 8) else 8
        oval(q, r*.63, r*.63, '1098b4', ink, 2)
        glow(q, r*2, '12faff', .8)
        spark(q, r, PAPER, .3)
    glow((241, 184), 108, '0cedff', .84)
    flash((241, 184), 39, '2cffff', -.28)
    for j in range(4):
        rod((313+j*21, 285+j*6), -.92+j*.09, 1.04, 'a02727' if j%2 else 'cc6a25', 'ffb851')
    rod((364, 303), .23, 1.28, 'be382c', 'ff8a42')
    for _ in range(18):
        q = rng.choice(ring)
        mote(ray(q, u(8, 52), u(0, tau)), u(3, 10), MINT, -.82)


def furnace():
    backdrop((240, 196), '150f27', '753043', 'ff762b')
    # Two heat currents beneath the tripod. The cool rising vapour gets the
    # only near-white highlights above the bronze rim.
    for s in (-1, 1):
        for i in range(5):
            stream(curve((256+s*i*12, 388), (250+s*303, 307), (251+s*138, 241),
                         (245+s*u(179, 319), u(44, 207))), u(12, 63), '871733', 'e3391f', 'ff8b24', GOLD)
    for _ in range(44):
        x, y = u(0, 509), u(61, 380)
        mote((x, y), u(4, 18), rng.choice(['ea482a', GOLD]), -.94)
    center, angle = (246, 204), -.12
    f = place(center, angle)
    for s in (-1, 1):
        g = place(center, angle, 1, s)
        foot = g('52 57 98 36 Q83 79 112 116 126 121 115 130 94 129 Q78 105 63 99')
        wash(foot, *g([(60, 88), (106, 69)]), '40152a', 'c3371e', 'f08f24', edge=INK, w=6)
        brush(g('88 66 Q87 99 112 123'), GOLD, 6)
        ribbon = g('88 -25 Q110 -92 178 -78 189 -97 197 -63 Q166 -66 168 -36 Q167 8 106 32')
        for w, color in [(31, INK), (20, 'a33724'), (11, 'fdb637'), (4, PAPER)]:
            stroke(ribbon, color, w)
        poly(g('141 -68 165 -43 153 -28 126 -45'), 'a83123', INK, 4)
        brush(g('145 -67 159 -45 131 -47'), GOLD, 7)
    bowl = f('-115 -41 Q-87 -6 -131 16 Q-126 93 0 103 Q145 92 132 9 Q93 -12 115 -41')
    wash(bowl, *f([(-133, 0), (127, 0)]), '781931', 'ef5321', 'b92720', '64122b', 'e7551a', edge=INK, w=7)
    poly(f('-125 30 Q-49 104 125 40 Q97 98 0 100 Q-101 88 -125 30'), '63132a')
    brush(f('-125 12 Q-34 74 130 6'), 'ff7623', 11)
    brush(f('-116 55 Q-27 122 111 54'), GOLD, 10)
    poly(f('-22 78 0 90 22 78 16 117 27 137 0 145 -27 137 -16 117'), '8d2526', INK, 5)
    poly(f('-15 90 2 99 -8 124 -19 136 -10 116'), 'ffae25')
    # Taotie eyebrows and two blazing openings are cast into the body.
    for s in (-1, 1):
        g = place(center, angle, 1, s)
        brow = g('10 41 Q52 -9 107 -3 87 23 102 27 62 65 83 39 47 48')
        wash(brow, *g([(52, 7), (52, 48)]), 'ffec80', 'ff9e18', '9c301c', edge=INK, w=4)
        poly(g('16 46 77 25 52 55 33 60'), 'ff8723', INK, 5)
        poly(g('24 47 64 34 45 52 33 54'), 'fff98e')
        brush(g('22 69 53 67 108 29'), 'ff9b21', 8)
        glow(g([(41, 46)])[0], 43, 'ff8319', .68)
    poly(f('0 8 24 33 0 85 -24 33'), 'ff971c', INK, 5)
    poly(f('0 12 0 72 -15 36'), 'ffe389')
    for y, r, c in [(-28, 123, 'a8391e'), (-39, 128, 'ffd754'), (-43, 116, '732032'), (-43, 101, '14c2bf')]:
        oval(f([(0, y)])[0], r, r*.234, c, INK, 4, angle)
    brush(f('-124 -33 Q-33 1 106 -31'), 'ffa824', 6)
    # A slow turquoise plume bends in on itself, then escapes towards the right.
    mist = points('148 172 C121 122 201 148 172 98 Q159 78 142 108 Q128 58 201 65 '
                  'C243 72 228 19 305 9 Q273 28 294 55 C329 28 360 69 400 27 '
                  'Q400 88 336 87 Q352 104 328 116 Q294 95 288 135 Q328 113 333 154 '
                  'Q270 195 148 172')
    wash(mist, (202, 36), (244, 166), '205071', '159c9e', '37f3cf', edge='082b45', w=4)
    poly(points('165 171 C223 147 138 69 234 87 Q196 105 221 131 C248 87 218 57 276 26 '
                'Q259 53 291 71 Q329 95 371 59 C334 125 289 67 275 108 '
                'Q243 161 312 137 Q278 172 165 171'), '65ffdc')
    brush(points('174 169 C268 145 198 68 276 38 Q275 62 302 75'), 'efffee', 12)
    brush(points('285 158 Q249 130 286 101 C317 82 349 124 394 49'), MINT, 6)
    brush(points('167 162 C104 125 171 48 195 86 Q204 113 189 124'), '74ffce', 5)
    brush(points('217 113 C265 46 152 37 216 7 Q248 0 270 -18'), '34d9bc', 11)
    brush(points('201 51 C204 13 261 41 227 75 Q205 90 198 70'), '9fffd7', 6)
    brush(points('258 160 C280 141 229 102 290 69 Q336 60 322 84 Q312 99 296 89'), 'ceffea', 7)
    brush(points('276 153 C331 65 390 138 358 154 Q340 159 337 148'), '34d9bc', 7)
    glow((232, 140), 110, '05ffd6', .74)
    flash((236, 137), 24, '62ffca', .15)
    glow((222, 334), 127, 'ff5515', .59)
    for i in range(3):
        brush(arc((224, 325), 159+i*32, 22+i*9, -.7, 4.5, -.13), ['ff6733', 'ffcc51', 'fe3511'][i], 7-i)


def ascension(p):
    s, b = p.shape, p.brush
    ink, jade, glint = '#0d1327', '#2bc69a', '#b0ffcc'
    # A hollow jade aperture, split diagonally. The deep inner sky remains
    # visible even through the opening when the relic is shown in the belt.
    p.dot(64, 61, 39, '#113555', ink, 4)
    p.dot(64, 62, 29, '#136a7e')
    s('20 66 Q10 22 52 13 47 26 61 25 46 40 Q31 57 46 78 62 92 78 81 '
      '99 77 92 86 104 85 Q77 120 36 95 18 82', '#096052', ink, 4)
    s('21 60 Q20 26 46 18 40 31 54 28 38 42 Q23 78 62 91 82 83 91 81 77 98 '
      'Q30 106 21 60', jade)
    s('23 59 Q25 27 45 20 37 32 47 31 31 41', glint)
    s('71 10 Q123 17 109 74 103 62 97 71 90 52 Q88 36 69 34 77 23 65 25', jade, ink, 4)
    s('72 29 82 20 72 20 74 13 Q108 18 108 56 102 37 95 35 91 46 84 34', glint)
    s('99 47 103 56 99 64 94 53', '#095c60')
    b('28 40 Q14 75 54 95', '#fbffdb', 4)
    s('59 12 64 6 65 16 54 22', glint, ink, 2)
    s('7 48 16 48 15 57', jade, ink, 2)
    s('112 74 120 66 117 81', glint, ink, 2)
    # Curls on both sides cross the jade, but never bury the break.
    s('7 89 Q-1 72 18 69 Q31 66 33 81 Q43 77 48 85 55 94 73 89 Q79 76 92 80 '
      'Q102 60 114 78 Q132 98 109 101 99 114 77 107 Q65 127 46 114 38 110 36 104 '
      'Q10 108 7 89', '#4276a4', ink, 4)
    s('7 85 Q6 71 20 72 Q31 72 30 84 23 79 21 85 Q20 94 37 88 Q33 96 52 93 '
      'Q81 98 87 87 91 94 99 82 Q108 65 118 87 Q111 80 106 87 100 96 110 92 '
      'Q107 101 91 97 66 119 41 99 Q12 105 7 85', '#abebe3')
    b('8 86 Q10 65 30 78 Q33 86 46 87', '#fffbdf', 5)
    b('48 99 Q77 107 92 84 Q99 74 113 79', '#fffcdd', 6)
    s('40 58 Q62 55 65 28 Q67 53 90 56 65 61 62 86 Q58 62 40 58', '#ffae37', ink, 2)
    star(p, 64, 57, 23, .08, '#fffbd6')


def letter(p):
    s, b = p.shape, p.brush
    ink, gold, light = '#201323', '#ffbd2a', '#fff5a1'
    p.at(62, 59, 1, -.27)
    # Ochre silk paper, red folded lining, tied once under a vermilion seal.
    s('-50 -34 50 -34 50 34 -50 34', '#ae4b1f', ink, 5)
    s('-47 -30 46 -30 46 30 -47 30', gold)
    s('-45 27 0 -3 46 27', '#ed8c1f')
    s('-45 32 -45 27 -11 2 12 2 46 28 46 31', '#ffe268', ink, 2.5)
    s('-49 -32 48 -32 48 -24 0 12 -49 -23', '#b91b23', ink, 3)
    s('-48 -32 48 -32 0 5', '#ffdc55', ink, 2.5)
    s('-46 -31 43 -31 1 -24 -2 -9', light)
    b('-32 -24 Q3 -29 38 -28', '#ffffda', 4)
    for side in (-1, 1):
        p.at(62, 59, 1, -.27, side)
        s('6 10 19 7 30 30 21 27 16 37', '#d51925', ink, 2)
        b('13 10 20 21 24 27', '#ff692b', 4)
    p.at(62, 59, 1, -.27)
    # Knotted silk cord hanging off the lower right fold.
    b('16 10 Q30 14 28 43 Q27 51 22 54', ink, 8, 5)
    b('16 10 Q30 14 28 43 Q27 51 22 54', '#f73227', 4, 3)
    s('24 47 Q23 57 10 63 23 65 25 59 24 66 21 69 Q41 67 30 48', '#e41e2c', ink, 3)
    b('28 49 Q31 64 23 65', '#ff9434', 4)
    p.dot(27, 46, 5, gold, ink, 2.5)
    p.dot(0, 2, 20, '#9b112f', ink, 3.5)
    p.dot(0, 0, 16, '#f22c23', '#ff7628', 2)
    s('-12 -4 -3 1 0 -11 4 1 12 -4 7 6 0 11 -8 6', gold, '#7e1730', 1.6)
    b('-7 3 0 8 7 3', light, 3)
    b('-15 -7 Q-11 -17 2 -16', light, 3)


CARDS = {'SpentGuMaterial': spent, 'InquiryStudy': study, 'InquiryBranch': branch,
         'InquiryFormula': formula, 'FurnaceTrial': furnace}
RELICS = {'AscensionSeal': ascension, 'MarketLetter': letter}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--redraw', action='store_true')
    mode.add_argument('--check', action='store_true')
    parser.add_argument('name', nargs='?', choices=[*CARDS, *RELICS])
    args = parser.parse_args()
    for seed, (name, draw) in enumerate(CARDS.items(), 701):
        if args.name and args.name != name:
            continue
        target = ROOT/'cards'/(name+'.png')
        if not args.check and (args.redraw or not target.exists()):
            rng.seed(seed)
            v.gen = np.random.default_rng(seed)
            draw()
            finish(name)
        with Image.open(target) as image:
            assert image.mode == 'RGBA' and image.size == (500, 380)
            assert image.getextrema()[3] == (255, 255)
            print(name, '500x380 opaque RGBA')
    for name, draw in RELICS.items():
        if args.name and args.name != name:
            continue
        target = ROOT/'relics'/(name+'.png')
        outline = target.parent/'outline'/target.name
        if not args.check and (args.redraw or not target.exists()):
            p = Page(702, icon=True)
            draw(p)
            # Keep even the faint Lanczos fringe off the texture boundary.
            p.im = ImageOps.expand(p.im, border=3*p.s)
            p.finish().save(target)
        with Image.open(target) as image:
            alpha = image.getchannel('A')
            assert image.mode == 'RGBA' and image.size == (128, 128) and alpha.getextrema() == (0, 255)
            left, top, right, bottom = alpha.getbbox()
            assert min(left, top) > 0 and max(right, bottom) < 128
            if not args.check and (args.redraw or not outline.exists()):
                white = Image.new('RGBA', image.size, 'white')
                white.putalpha(alpha)
                white.save(outline)
            with Image.open(outline) as silhouette:
                assert silhouette.mode == 'RGBA' and silhouette.size == image.size
                assert silhouette.getextrema()[:3] == ((255, 255),)*3
                assert silhouette.getchannel('A').tobytes() == alpha.tobytes()
                print(name, '128x128 transparent RGBA + matching white silhouette')


if __name__ == '__main__':
    main()
