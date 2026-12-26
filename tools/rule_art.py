"""Original rule-path portraits and HUD inks. Local Pillow/NumPy only.

Run `python -X utf8 -B tools/rule_art.py` from the project. Pass model names to
draw a subset. Existing art is protected unless --redraw is explicitly given.
"""
import argparse
from math import cos, sin, pi, hypot

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import sky_art as art
from sky_art import X, Y, S, W, H, bez, blend, field, line, oval, pic, poly, rgb, star


ink, brown, rust, honey, sun, ivory = '#140e1b', '#5a2417', '#b44318', '#fc8e24', '#ffcd54', '#fff6bd'
sea, mint, ice = '#068da6', '#55eedf', '#eafff5'
rng, u = art.rand, art.U


def path(*nodes):
    """A mix of lines, quadratic and cubic brush contours in card coordinates."""
    points = [nodes[0]]
    for p in nodes[1:]:
        if len(p) == 2:
            points.append(p)
        else:
            points.extend(bez([points[-1], *zip(p[::2], p[1::2])], 24)[1:])
    return points


def stroke(points, width, color, dry=0):
    # Vary both edges separately, thinning the paint at the ends of the stroke.
    sides = [[], []]
    for i, (x, y) in enumerate(points):
        a, b = points[max(0, i-1)]
        c, d = points[min(i+1, len(points)-1)]
        r = width * .5 * max(0, sin(pi*i/(len(points)-1)))**.64 / max(.01, hypot(d-b, c-a))
        for j, sign in enumerate((-1, 1)):
            k = sign*r*(1+dry*u(-1, 1))
            sides[j].append((x+(b-d)*k, y+(c-a)*k))
    poly(sides[0]+sides[1][::-1], color)


def brush(width, color, *nodes, dry=.21):
    stroke(path(*nodes), width, color, dry)


def cloud_streak(width, color, *nodes):
    p = path(*nodes)
    stroke(p, width, color, .29)
    for _ in range(10):
        i = rng.randrange(len(p)//2)
        d = u(-.63, .63)*width
        q = [(x, y+d+u(-1, 1)) for x, y in p[i:rng.randint(i+5, len(p))]]
        stroke(q, width*u(.03, .27), (*rgb(color), rng.randint(45, 156)), .45)


def plume(width, colors, *nodes):
    """Wind sweeps the bristles into clumps along one side of a cloud."""
    center = np.array(path(*nodes))
    normal = np.gradient(center, axis=0)[:, ::-1]*[-1, 1]
    normal /= np.maximum(1, np.linalg.norm(normal, axis=1, keepdims=True))
    normal *= width*np.sin(np.linspace(0, pi, len(center)))[:, None]
    poly(list(map(tuple, center))+list(map(tuple, (center+normal)[::-1])), colors[0])
    for _ in range(63):
        i = rng.randint(0, len(center)-6)
        n = min(len(center)-i, rng.randint(5, 15))
        a = u(-.12, .79)
        brushline = center[i:i+n]+normal[i:i+n]*np.linspace(a, a+u(-.37, .19), n)[:, None]
        c = blend(colors[1], colors[2], max(0, 1-abs(a)*1.85)**1.7)
        stroke(brushline, abs(width)*u(.05, .42), (*c, rng.randint(88, 216)), .66)


def canvas(seed, palette, light):
    rng.seed(seed)
    art.noise = np.random.default_rng(seed)
    wash = sum(field(k, 1.7)*(k/58)**.36 for k in (72, 36, 19, 8, 4, 2))
    t = (light*(1+.11*wash)+.042*wash).clip(0, 1)
    colors = np.array([rgb(c) for c in palette])
    sky = np.dstack([np.interp(t, np.linspace(0, 1, len(channel)), channel) for channel in colors.T])
    art.im = pic(sky)
    art.draw = ImageDraw.Draw(art.im, 'RGBA')


def glow(x, y, r, color, strength=1):
    # Confine the wash to a patch instead of reprocessing the whole painting.
    pad = r*2.5
    l, t = max(0, int((x-pad)*S)), max(0, int((y-pad)*S))
    a, b = min(W, int((x+pad)*S)), min(H, int((y+pad)*S))
    d2 = (X[t:b, l:a]-x)**2+(Y[t:b, l:a]-y)**2
    pixels = np.asarray(art.im.crop((l, t, a, b)), dtype='f')
    light = strength*np.exp(-d2/(r*r))
    pixels += light[..., None]*rgb(color)*(1-pixels/255)
    art.im.paste(pic(pixels), (l, t))


def finish():
    # Break the contour very slightly like pigment dragging over rough paper.
    vignette = ((X-248)/270)**2+((Y-183)/210)**2
    def drag():
        return (field(13)*.44+field(4)*.24+field(1.4)*.22)*(.69+.98*vignette)

    pixels = np.asarray(art.im)[np.clip(np.rint((Y+drag())*S).astype(int), 0, H-1),
                               np.clip(np.rint((X+drag())*S).astype(int), 0, W-1)].astype('f')
    lit = pic((pixels-135)*1.6)
    for r, power in ((3, .53), (14, .59), (33, .29)):
        pixels += np.asarray(lit.filter(ImageFilter.GaussianBlur(r*S)))*power*(1-pixels/255)
    pixels *= (1.05-.23*vignette+.029*field(16)+.026*field(4))[..., None]
    pixels += (field(.8)*4.5+field(2)*1.6+field(36)*2)[..., None]
    return pic(pixels).resize((500, 380), Image.Resampling.LANCZOS).convert('RGBA')


def arrow(x, y, a, size, far=False):
    """A bank of iron broadheads, each still separate before the compression."""
    def p(t, w):
        return x+size*(t*cos(a)-w*sin(a)), y+size*(w*cos(a)+t*sin(a))

    def cut(color, *vs, edge=None):
        poly([p(*v) for v in vs], color, edge, 1.9*size)

    top, mid, dark = ('#93697b', '#524057', '#201930') if far else ('#ffd78c', '#b44a27', '#31172a')
    for dy in [-13, -9, 13, 22]:
        brush(u(1, 4)*size, (*rgb(top), 100), p(-222, dy), (*p(-84, dy*.74), *p(-21, dy*.49)))
    cut(dark, (-260, -4), (-20, -5), (-20, 5), (-260, 4), edge=ink)
    cut(mid, (-260, -4), (-30, -4), (-31, -1), (-260, 2))
    line([p(-134, -4), p(-35, -4)], top, 1.5*size)
    for j in range(6):
        t = -58+j*4
        line([p(t, -5), p(t+2, 5)], dark, 4*size)
        line([p(t, -5), p(t+1, 1)], top, 1.45*size)
    cut(dark, (0, 0), (-52, -20), (-39, -6), (-44, 0), (-39, 7), (-52, 19), edge=ink)
    cut(mid, (0, 0), (-51, -19), (-35, -2), (-44, 0))
    cut(top, (0, 0), (-51, -19), (-34, -9))
    cut(mid, (0, 0), (-51, 18), (-41, 10))
    line([p(-40, 0), p(-4, 0)], top, 1.36*size)


def spindle():
    # The text describes a number Gu, not its anatomy. A swept-back jade
    # carapace and a single long rostrum evoke one horizontal brush stroke.
    def pos(x, y):
        return 274+.981*x+.192*y, 182-.192*x+.981*y

    def plate(color, *nodes, edge=None, w=2):
        poly([pos(x, y) for x, y in path(*nodes)], color, edge, w)

    def pen(width, color, *nodes):
        stroke([pos(x, y) for x, y in path(*nodes)], width, color, .18)

    # Far wing, tucked behind a raised row of bronze spines.
    plate(brown, (41, -23), (-5, -95, -104, -50, -174, -113), (-149, -65, -120, -56),
          (-134, -57), (-102, -25, -10, -24), edge=ink, w=4)
    plate('#d8561e', (22, -38), (-37, -72, -103, -45, -170, -108), (-141, -53, -69, -50))
    plate(sun, (29, -35), (-7, -86, -115, -55, -172, -111), (-130, -62, -70, -65),
          (-86, -70), (-3, -57, 3, -36))
    pen(4, ivory, (-167, -107), (-96, -51, -9, -83, 24, -34))
    for j in range(6):
        x = -146+j*17
        pen(2.5, honey, (x, -71+j*3), (x+23, -50+j, x+61, -44+j))

    # Curved legs fold into the slipstream; vary the size and foreshortening.
    for x, y, length, h in [(4, 9, 106, 67), (53, 12, 75, 61), (88, 11, 41, 42)]:
        b, c = x-length*.32, y+h*.59
        plate(brown, (x+7, y), (x+4, y+h*.36, b-3, c+3),
              (b-18, c-4, x-length+25, y+h*.66, x-length, y+h),
              (x-length+1, y+h-12, b-16, c-17, b-10, c-13), (x-21, y), edge=ink, w=3)
        plate(honey, (b-3, c+1), (b-28, c-15, x-length+11, y+h-15, x-length, y+h),
              (x-length+15, y+h-25, b-10, c-15), (x+5, y), (x-3, c-1, b-3, c+1))
        pen(3, sun, (b, c), (b-29, c-11, x-length+12, y+h-10, x-length, y+h))

    # Amber abdomen; the plates open toward the tail rather than the head.
    plate('#7b2e19', (-185, 2), (-87, -9, -19, -83, 61, -28), (130, -4),
          (50, 38, -8, 72, -185, 2), edge=ink, w=4)
    for j in range(5):
        x, d = -149+34*j, 14+j*7
        plate('#d45716', (x-21, 1), (x+24, -d), (x+47, -d-4, x+42, 4, x+17, d+5),
              (x-19, d-4, x-25, 2), edge=ink, w=2.3)
        plate('#602220', (x+20, -d), (x+41, d*.08, x+17, d+5), (x-6, d-3),
              (x+22, d-8, x+22, 4), (x+9, 10))
        pen(4, sun, (x-21, 2), (x-18, d-3, x+15, d+3))
        pen(3.5, '#ff7626', (x+22, -d), (x+39, -2, x+20, d+4))

    # Near wing cover: large, asymmetric light and shadow planes.
    plate('#7b2914', (-187, 6), (-83, -1, -41, -95, 50, -34), (61, -20, 36, 7),
          (0, 23, -34, 14, -61, 38), (-59, 32, -49, 26), (-123, 43, -187, 6), edge=ink, w=4)
    plate('#eb7115', (-185, 6), (-78, -5, -37, -91, 50, -34),
          (-20, -26, -20, 30, -141, 16), (-113, 15))
    plate(sun, (-183, 6), (-94, 0, -41, -85, 43, -36), (18, -40, -15, -18),
          (-6, -29), (-82, 14, -123, 8), (-102, 5))
    plate(ivory, (-172, 6), (-100, -2, -63, -55, 8, -45), (-56, -45, -98, 3, -172, 6))
    plate('#522019', (-148, 13), (-57, 17, -37, -29, 43, -33),
          (-22, -17, -38, 33, -148, 13))
    plate('#c0460f', (-126, 19), (-61, 33, -30, -6, 10, -9), (-17, 20, -43, 5, -96, 25))
    pen(5, '#ffad25', (-159, 13), (-36, 43, -35, -30, 47, -31))
    pen(3, ivory, (-175, 6), (-65, 23, -30, -39, 33, -34))
    pen(4, honey, (-96, 27), (-12, 21, -5, -12, 22, -8))
    for _ in range(38):
        x = u(-96, -20)
        y = -21-.34*(x+36)+u(-8, 10)
        pen(u(.4, 2.6), rng.choice([honey, '#ffe27c', '#ffae24']), (x, y), (x+12, y-3, x+u(14, 34), y-u(6, 14)))

    # Two overlapping head shields meet at one point on the line of flight.
    plate('#5c2017', (-6, 29), (24, 2, -14, -25, -44, -50), (7, -46, 22, -74, 87, -35),
          (110, -24, 128, -10, 174, 0), (103, 7, 70, 43, 42, 34), (58, 29),
          (27, 27, 2, 39, -17, 46), edge=ink, w=4)
    plate('#ea5b11', (-40, -48), (18, -49, 25, -68, 88, -32), (121, -8, 174, 0),
          (66, -18, 31, -3, 2, 17), (18, -14, -14, -40, -40, -48))
    plate('#ffb11f', (-39, -48), (23, -46, 20, -70, 87, -34), (127, -8, 171, 0),
          (94, -2, 42, -41), (52, -30), (-14, -40))
    plate('#ffe371', (-41, -48), (10, -47, 28, -67, 87, -33), (55, -47, 29, -43),
          (35, -45), (-21, -38))
    plate('#ffe677', (49, -43), (70, -42, 117, -13, 170, 0), (111, -7, 76, -24))
    pen(4, ivory, (-37, -48), (12, -46, 29, -68, 90, -31))
    pen(3.4, ivory, (57, -42), (88, -26, 119, -9, 168, 0))
    plate(ink, (14, 20), (39, -38, 64, -18, 100, -11), (133, -2, 169, 0),
          (111, 0, 88, 8), (64, 20, 34, 5, 14, 20))
    plate('#b85317', (-9, 40), (29, -1, 100, 22, 171, 0), (97, 6, 76, 33, 39, 27))
    plate(sun, (9, 27), (49, -3, 71, 21, 170, 0), (77, 18, 56, 7, 9, 27))
    pen(3.4, honey, (24, 10), (49, -28, 62, -17, 106, -8))
    pen(3.2, '#ffb130', (52, 32), (95, 17, 117, 4, 171, 0))
    pen(2.5, '#ffe072', (0, 33), (37, 17, 70, 37, 120, 9))
    pen(1.7, '#ff8b2e', (-31, 39), (3, 26, -13, 14, 3, 10))
    for x in [5, 11, 17, 23, 38, 46, 54, 63]:
        y = -45+max(0, x-34)*.24
        pen(u(1, 4), '#ffec84', (x-5, y+1), (x, y-2, x+u(6, 21), y+u(4, 12)))
    plate('#301323', (3, 12), (11, -11, -7, -28, -25, -41), (24, -33, 23, -11, 3, 12))
    plate('#ffa827', (0, -28), (39, -29, 34, -8, 5, 12), (18, -13, 0, -28))
    pen(2.6, ivory, (-20, -40), (10, -27, 15, -11, 6, 13))
    # Jewel-green compound eye recessed beneath a sharp overhanging brow.
    plate('#05525d', (36, 4), (51, -19, 64, -14, 81, -9), (57, 7, 45, 7, 36, 4))
    plate(mint, (42, 2), (51, -13, 66, -12, 77, -9), (59, 2, 50, 4, 42, 2))
    pen(3, ice, (45, -1), (57, -13, 70, -10, 77, -9))
    star(*pos(56, -6), 5, ice)
    glow(*pos(57, -5), 16, '#27eacc', .48)
    glow(*pos(-63, -26), 37, '#ffa62b', .23)


def one():
    light = np.exp(-((X-135)/166)**2-((Y-212)/137)**2)
    canvas(871, ['#171327', '#352344', '#71324b', '#bd4124', '#ffae32'], light)
    for width, color, nodes in [
        (33, '#542b4a', [(-29, -11), (207, 21, 144, 173, 438, 42)]),
        (72, '#241a37', [(96, -67), (288, 147, 338, -63, 545, 23)]),
        (21, '#714064', [(210, 62), (336, 117, 393, 13, 542, 41)]),
        (55, '#291a36', [(544, 163), (453, 152, 419, 327, 180, 331)]),
        (46, '#542444', [(547, 289), (388, 257, 280, 420, 89, 383)]),
        (22, '#993348', [(374, 308), (207, 389, 134, 280, 51, 419)]),
        (53, '#160f20', [(140, 409), (313, 364, 430, 309, 518, 313)]),
    ]:
        cloud_streak(width, color, *nodes)
    plume(38, ['#371e3d', '#5a2946', '#df5552'], (162, -12), (248, 135, 339, 5, 547, -21))
    plume(-31, ['#341932', '#712744', '#f7793c'], (178, 333), (323, 387, 418, 142, 532, 208))
    plume(54, ['#171326', '#322135', '#a04962'], (251, 390), (398, 308, 481, 342, 548, 221))
    plume(22, ['#311932', '#67304d', '#ad4044'], (288, 243), (411, 256, 386, 135, 535, 181))
    brush(5, '#c76335', (176, 306), (257, 352, 391, 234, 412, 225))
    brush(4, '#f28644', (226, 82), (314, 120, 352, 30, 487, 33))
    for x, y, a, k in [(137, 151, .98, .8), (89, 163, .34, .63), (182, 121, 1.31, .68),
                       (180, 297, -1.26, .77), (52, 245, -.31, .85)]:
        arrow(x, y, a, k, True)
    for x, y in [(-26, 71), (63, -40), (-55, 162), (48, 415), (136, 445), (-23, 325)]:
        arc = [(x, y), (x+58, y*.41+133, 114, 223, 199, 201)]
        cloud_streak(u(9, 17), '#e25113', *arc)
        brush(4, sun, *arc)
    for spec in [(118, 178, .69, 1.12), (142, 117, 1.1, .96), (74, 214, .01, .84),
                 (110, 253, -.7, 1.34), (134, 293, -1.2, .83)]:
        arrow(*spec)
    for _ in range(45):
        a, d = u(1.26, 4.94), u(12, 93)
        x, y = 139+d*cos(a), 214+d*sin(a)
        k = u(4, 39)
        poly([(x, y), (x+k*cos(a), y+k*sin(a)), (x+k*.41*cos(a)+3, y+k*.44*sin(a))],
             rng.choice([sun, honey, ivory]))
    for _ in range(35):
        x, y, d = u(188, 491), rng.choice([u(52, 105), u(222, 315)]), u(3, 24)
        brush(u(.4, 2.6), rng.choice(['#ef9142', '#92364b', '#d4613a']),
              (x, y), (x+d, y-d*.18, x+d*1.42, y-d*.26))
    glow(139, 211, 67, '#ff6a0b', .93)
    glow(143, 209, 29, '#fff05c', .98)
    for w, col in [(31, '#eb5415'), (11, sun), (4, ivory)]:
        brush(w, col, (36, 229), (270, 183, 553, 127), dry=.34)
    spindle()
    for x, y, k in [(446, 148, 18), (129, 211, 12), (251, 140, 7)]:
        glow(x, y, 1.75*k, '#ff9912', .74)
        star(x, y, k, ivory)
    brush(2, ivory, (388, 159), (452, 147, 532, 132))
    return finish()


def cocoon():
    # Local coordinates on a tilted ellipsoid. A few hard bands of reflected
    # light, not a round gradient, separate black iron from the silk winding.
    dx, dy = X-244, Y-182
    x = (.9*dx+.436*dy)/101
    y = (-.436*dx+.9*dy)/146
    tooth = .54*field(12)+.25*field(5)+.21*field(1.7)
    radius = np.sqrt(x*x+y*y)+.004*tooth
    z = np.sqrt(np.maximum(0, 1-radius**2))
    value = -.76*x-.51*y+.38*z+.062*tooth
    colors = np.array([rgb(c) for c in ['#070b14', '#111421', '#212535', '#424252', '#80767a', '#ededc9']])
    surface = colors[np.digitize(value, [.12, .54, .78, .934, 1.05])].astype('f')
    surface += (6*tooth+7*value)[..., None]
    rim = np.clip((.47-z+.055*tooth)*1.9, 0, 1)
    surface += (rim*np.maximum(0, -.88*x-.61*y))[..., None]*[224, 141, 47]
    surface += (rim*np.maximum(0, .55*x+y))[..., None]*[14, 134, 164]
    surface += np.maximum(0, .30-np.abs(.43*x+.91*y-.37+.039*tooth))[..., None]*[14, 78, 116]
    shape = Image.fromarray(np.where(radius < 1, 255, 0).astype('uint8'))
    art.im.paste('#090e18', (0, 0, W, H), shape.filter(ImageFilter.MaxFilter(11)))
    art.im.paste(pic(surface), (0, 0), shape)

    def place(a, b):
        return 244+.9*101*a-.436*146*b, 182+.436*101*a+.9*146*b

    # Project fine, obliquely wound strands. The far half of each turn hides
    # behind the cocoon; break the front half into patches of dark and glint.
    for angle, tilt in [(.10, .36), (.43, -.31), (-.29, .48), (.92, -.39)]:
        for _ in range(35):
            h = u(-.9, .9)
            ring = (1-h*h)**.5
            t0 = np.arcsin(np.clip(h*np.tan(tilt)/ring, -.98, .98))
            t, length = u(.02, .56), u(.28, .8)
            pts = []
            for q in np.linspace(t, min(1, t+length), 38):
                phi = t0+q*(pi-2*t0)
                a = ring*cos(phi)
                b = h*cos(tilt)+ring*sin(phi)*sin(tilt)
                pts.append(place(a*cos(angle)-b*sin(angle), a*sin(angle)+b*cos(angle)))
            stroke(pts, u(.8, 3.2), (3, 3, 12, rng.randint(58, 154)), .27)
            part = pts[rng.randint(1, 13):rng.randint(18, 37)]
            x0, y0 = part[len(part)//2]
            sheen = max(.13, min(1, (369-x0-y0)/130))
            stroke([(a, b+1.4) for a, b in part], u(.55, 2.3), (220, 214, 187, int(u(60, 174)*sheen)), .43)

    for start, end, size, color in [(3.57, 5.03, 4.4, '#ffa947'), (3.98, 4.83, 3, ivory),
                                    (2.83, 3.44, 2, sun), (-.49, .54, 2.9, '#18b6c5'),
                                    (.74, 1.72, 3.7, '#2f8599'), (1.67, 2.5, 2, '#8ec7c9')]:
        stroke([place(.99*cos(t), .99*sin(t)) for t in np.linspace(start, end, 41)], size, color, .38)
    for _ in range(32):
        angle, length = u(3.45, 4.51), u(.06, .43)
        r = u(.82, .98)
        stroke([place(r*cos(t), r*sin(t)) for t in np.linspace(angle, angle+length, 22)],
               u(.5, 2.5), rng.choice(['#bb9071', '#ffd780', '#f1edc8', '#75665d']), .44)
    for i in range(12):
        y = u(119, 196)
        brush(u(.55, 1.7), (60, 139, 159, rng.randint(37, 109)), (u(173, 252), y+47),
              (267, y+67, 316, y+21, 343, y-36), dry=.59)
    glow(206, 72, 42, '#ffaf53', .41)


def bead(x, y, r, far=False):
    """A dark lens, a refracted pool at its foot and two broken speculars."""
    def lens(color, *nodes):
        poly([(x+a*r, y+b*r) for a, b in path(*nodes)], color)

    blue, light, rim = ('#185677', '#39bed4', '#b1eee6') if far else ('#07345b', mint, ice)
    oval(x, y, r+1, r+1, '#071e2d')
    oval(x, y, r, r, sea)
    if r < 4:
        oval(x-.27*r, y-.28*r, r*.56, r*.49, rim)
        return
    for i in range(18):
        f = i/18
        oval(x-.09*r*f, y-r*.29*f, .93*r*(1-f), .93*r*(1-f), blend(sea, blue, min(1, f*1.9)))
    lens(light, (-.86, .04), (-.46, .66, .61, .33, .85, -.3), (.85, .66, -.24, 1.36, -.86, .04))
    lens(rim, (.05, .7), (.52, .5, .58, .24, .75, .11), (.69, .55, .46, .7, .05, .7))
    lens(rim, (-.93, .16), (-.99, -.6, -.5, -1.09, .25, -.87), (-.27, -.79, -.69, -.72, -.93, .16))
    oval(x-.35*r, y-.42*r, .23*r, .17*r, rim)
    oval(x-.08*r, y-.61*r, .075*r, .08*r, rim)
    if not far and r > 11:
        lens('#fceab9', (-.66, -.32), (-.39, -.78, .06, -.78, .38, -.63), (-.21, -.66, -.57, -.2))
        oval(x+.23*r, y+.38*r, .074*r, .087*r, ice)


def stream(nodes, drops, far=False):
    # Place pearls by arc length rather than in uniform parameter steps.
    pts = np.array(path(*nodes))
    distance = np.r_[0, np.linalg.norm(np.diff(pts, axis=0), axis=1).cumsum()]
    for size, color in [(18, (18, 190, 192, 49)), (7, (16, 58, 90, 216)),
                        (5, '#3ddce1'), (2, '#cdfff3')]:
        stroke(pts, size*(.59 if far else 1), color, .24)
    for f, r in drops:
        x, y = (np.interp(f*distance[-1], distance, v) for v in pts.T)
        bead(x, y, r, far)
        if r >= 18:
            star(x-.41*r, y-.46*r, r*.41, ice)
            glow(x-.43*r, y-.43*r, r*.86, '#50fdf7', .48)


def addition():
    light = np.exp(-((X-183)/201)**2-((Y-109)/144)**2)+.43*np.exp(-((Y-283)/60)**2)
    canvas(775, ['#0b1427', '#143348', '#17647b', '#459c97', '#ffa74f', '#ffef99'], light)
    for width, color, nodes in [
        (54, '#1d465e', [(-66, 65), (91, 73, 79, -36, 302, -4)]),
        (22, '#5e9f94', [(-38, 107), (136, 96, 49, -8, 239, 3)]),
        (48, '#123146', [(303, 0), (449, -4, 427, 160, 528, 126)]),
        (28, '#254961', [(378, -32), (508, -21, 436, 86, 548, 85)]),
        (78, '#0c2237', [(-64, 139), (55, 306, 262, 354, 549, 165)]),
        (32, '#248796', [(-51, 249), (99, 390, 234, 415, 471, 239)]),
        (61, '#0a1c30', [(12, 408), (227, 312, 379, 439, 531, 220)]),
        (17, '#1d566c', [(249, 389), (438, 316, 439, 376, 534, 205)]),
    ]:
        cloud_streak(width, color, *nodes)
    plume(-36, ['#12445a', '#26788b', '#ffde80'], (-28, 137), (73, 106, 89, -25, 229, -12))
    plume(34, ['#0f3047', '#165168', '#3fb2ae'], (302, 0), (446, 17, 394, 144, 536, 137))
    plume(47, ['#0b2136', '#14506a', '#3eb4b5'], (179, 371), (310, 329, 405, 376, 539, 193))
    plume(26, ['#0d314a', '#157f90', '#64efdd'], (-23, 300), (43, 281, 108, 392, 231, 321))
    for width, color, nodes in [
        (20, '#f59639', [(5, 153), (37, 130, 78, 137, 144, 75), (227, 1, 317, 53)]),
        (10, '#ffed86', [(5, 153), (123, 136, 87, 27, 289, 47)]),
        (11, '#78dacc', [(487, 200), (425, 356, 163, 303, 25, 342)]),
        (6, mint, [(19, 307), (64, 308, 133, 355, 233, 323)]),
    ]:
        cloud_streak(width, color, *nodes)
    glow(193, 84, 93, '#ffb22d', .82)
    stream([(-30, 213), (56, 216, 61, 84, 239, 106)],
           [(.13, 4), (.17, 6), (.23, 9), (.32, 13), (.40, 6), (.45, 5), (.53, 11), (.61, 7), (.66, 3)], True)
    stream([(204, 92), (349, 13, 421, 125, 436, 158)],
           [(.33, 4), (.43, 8), (.56, 10), (.65, 5), (.72, 4), (.84, 6), (.95, 3)], True)
    cocoon()

    # Two twisted currents: the nearest strand swings across the dark flank;
    # the other narrows to a bright drop disappearing into the upper winding.
    brush(11, '#073a53', (273, 148), (335, 214, 446, 99, 474, 21))
    brush(6, '#2bcac9', (260, 158), (405, 200, 399, 27, 510, -2))
    for size, color in [(23, (10, 85, 111, 164)), (8, '#45dfd5'), (3, ice)]:
        brush(size, color, (-25, 334), (134, 112, 225, 373, 428, 219))
    for x, y, r in [(37, 250, 5), (51, 234, 3), (86, 272, 5), (63, 287, 9), (89, 289, 3),
                    (116, 220, 4), (153, 224, 7), (175, 247, 4), (345, 305, 4), (374, 289, 9),
                    (391, 281, 4), (458, 178, 6), (457, 201, 3), (409, 149, 7), (421, 138, 3),
                    (381, 108, 5), (437, 48, 4), (430, 42, 8), (454, 52, 3), (301, 178, 4)]:
        bead(x, y, r)
    stream([(518, -7), (402, 10, 426, 197, 263, 154)],
           [(.11, 5), (.16, 6), (.23, 10), (.32, 14), (.42, 8), (.48, 5), (.53, 8),
            (.63, 18), (.72, 9), (.78, 6), (.84, 8), (.91, 11), (.97, 5)])
    for i in range(10):
        a = u(1.7, 5.9)
        d = u(12, 39)
        brush(u(.6, 2.3), rng.choice([ice, mint, sea]), (263, 154), (263+cos(a)*9, 154+sin(a)*9, 263+cos(a)*d, 154+sin(a)*d))
    brush(4, '#0d7695', (257, 150), (253, 175, 213, 170, 207, 204))
    brush(3, '#36bdbf', (268, 153), (252, 169, 240, 148, 236, 135))
    brush(3, mint, (267, 164), (273, 140, 295, 146, 314, 119))
    bead(263, 154, 8)
    glow(263, 154, 24, '#0ff5fd', .85)
    star(260, 151, 10, ice)
    brush(4, '#77dfdc', (37, 267), (11, 240, 35, 212, 63, 217))
    brush(4, mint, (68, 248), (100, 204, 158, 213, 196, 255))
    brush(3, ice, (48, 260), (117, 183, 141, 266, 204, 283))
    stream([(-23, 326), (52, 211, 110, 222, 207, 259), (366, 321, 491, 229, 436, 158)],
           [(.06, 6), (.11, 10), (.16, 14), (.213, 8), (.278, 28), (.36, 14), (.41, 9),
            (.449, 7), (.5, 17), (.55, 8), (.60, 11), (.66, 19), (.72, 8), (.763, 9),
            (.81, 12), (.854, 6), (.89, 9), (.927, 4), (.954, 5), (.98, 3)])
    return finish()


def icon(model):
    # Leave unpainted pixels transparent. Heavy shared contour at both HUD sizes.
    scale = 5
    im = Image.new('RGBA', (88*scale, 88*scale))
    d = ImageDraw.Draw(im)
    border = '#140f27'

    def xy(pts):
        return [(round(x*scale), round(y*scale)) for x, y in pts]

    def stripe(color, w, pts):
        d.line(xy(pts), color, round(w*scale), joint='curve')

    def shape(color, *nodes, w=0):
        pts = path(*nodes)
        d.polygon(xy(pts), color)
        if w:
            stripe(border, w, pts+[pts[0]])

    def glint(x, y, r):
        shape(ivory, (x, y-r), (x+2, y-2), (x+r*.82, y), (x+2, y+2), (x, y+r),
              (x-2, y+2), (x-r*.82, y), (x-2, y-2))

    if model in ('RuleLimitPower', 'RuleFloorPower'):
        # Matched cap / plinth. The inset is the same colour as the force it turns.
        down = model == 'RuleLimitPower'
        shadow, face, gleam = ('#952135', '#ff4c2f', '#ffb65a') if down else ('#204292', '#22a4fb', '#91feff')
        shape('#a94e20', (6, 34), (8, 10), (30, 9), (44, 4), (59, 9), (80, 10),
              (82, 34), (68, 25), (20, 25), w=4.4)
        shape(sun, (10, 27), (11, 12), (37, 11), (44, 7), (54, 11), (77, 12),
              (78, 26), (71, 18), (18, 18))
        shape(ivory, (13, 13), (41, 11), (23, 15), (13, 21))
        shape(shadow, (30, 23), (44, 8), (58, 23), (56, 44), (76, 36), (44, 83),
              (12, 36), (32, 44), w=4.5)
        shape(face, (34, 24), (44, 12), (54, 24), (52, 51), (69, 42),
              (44, 72), (20, 43), (36, 52))
        shape(gleam, (35, 24), (44, 12), (44, 72), (20, 43), (36, 52))
        shape(ivory, (37, 25), (44, 16), (42, 47), (39, 32))
        shape(ivory, (21, 44), (41, 56), (44, 69))
        if not down:
            im = im.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    elif model == 'RuleSinglePower':
        shape('#cd5525', (7, 78), (21, 53), (9, 44), (29, 43), (51, 21),
              (82, 5), (68, 39), (46, 60), (45, 78), (35, 67), (10, 82), w=4.5)
        shape('#ffc132', (18, 72), (29, 53), (15, 46), (34, 46), (51, 26),
              (78, 9), (55, 43), (40, 56), (43, 71), (35, 61))
        shape(ivory, (29, 48), (52, 24), (78, 9), (35, 52))
        shape('#017685', (22, 57), (32, 46), (42, 56), (30, 66), w=3)
        shape(mint, (25, 56), (32, 49), (37, 53), (29, 59))
        glint(57, 26, 16)
    elif model == 'RuleChainPower':
        # Three links grow along a single diagonal. Cross the last stroke of each
        # small link back over the next one so their silhouettes actually lock.
        def link(x, y, a, b, start, end, color, gleam):
            points = [(x+.71*(a*cos(t)+b*sin(t)), y+.71*(b*sin(t)-a*cos(t)))
                      for t in np.linspace(start, end, 72)]
            for c, width in [(border, 15), (color, 9)]:
                stripe(c, width, points)
            stripe(gleam, 3.3, [(xx-1, yy-2) for xx, yy in points])

        links = [(21, 67, 14, 9, '#8a4abe', '#ff99ec'), (40, 48, 18, 11, '#d864bc', '#ffcee3'),
                 (61, 27, 22, 14, honey, ivory)]
        for x, y, a, b, color, gleam in links:
            link(x, y, a, b, 0, 2*pi, color, gleam)
        for x, y, a, b, color, gleam in links[:2]:
            link(x, y, a, b, .12, 1.99, color, gleam)
        glint(65, 11, 10)
    else:  # Heng: the returning strike
        shape('#156d90', (30, 14), (75, -9, 103, 57, 65, 77), (27, 97, -3, 61, 14, 32),
              (5, 33), (31, 12), (38, 44), (26, 37), (11, 55, 43, 79, 62, 61),
              (79, 45, 67, 13, 30, 14), w=4)
        shape(mint, (31, 14), (81, 3, 93, 65, 54, 73), (87, 54, 69, 13, 31, 14))
        shape(mint, (11, 29), (30, 16), (35, 39), (25, 32), (9, 60, 42, 81, 64, 60),
              (52, 80, 1, 67, 18, 31))
        shape(ivory, (16, 28), (30, 16), (25, 27))
        shape(honey, (28, 65), (38, 49), (32, 45), (44, 42), (64, 23), (60, 43),
              (49, 52), (49, 61), (43, 56), w=3.8)
        shape(ivory, (38, 46), (46, 44), (61, 28), (53, 42), (43, 48))
    return im


CARDS = {'YiShuGu': one, 'JiaFaGu': addition}
POWERS = ('RuleLimitPower', 'RuleSinglePower', 'RuleFloorPower', 'RuleChainPower', 'RuleEchoPower')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--redraw', action='store_true', help='overwrite selected rule-path PNGs')
    parser.add_argument('models', nargs='*')
    args = parser.parse_args()
    models = args.models or [*CARDS, *POWERS]
    if set(models).difference(CARDS, POWERS):
        parser.error('unknown model name')
    for model in dict.fromkeys(models):
        if model in CARDS:
            images = {art.OUT / f'{model}.png': CARDS[model]()}
        else:
            original = icon(model)
            images = {art.OUT.parent / 'powers' / f'{model}{suffix}.png':
                      original.resize((size, size), Image.Resampling.LANCZOS)
                      for suffix, size in [('', 88), ('_p', 32)]}
        for file, image in images.items():
            with file.open('wb' if args.redraw else 'xb') as out:
                image.save(out, 'PNG')
            print(file.name, image.size)


if __name__ == '__main__':
    main()
