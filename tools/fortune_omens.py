"""Faceless omens for the three Luck paintings. Coordinates are in the 500x380 crop.

Uses the same seeded brush and canvas as fortune_art; leaves all other motifs alone.
"""
from math import cos, sin, pi, tau, atan2, hypot

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import vital_art as v
from vital_art import arc, brush, curve, glow, local, mix, oval, poly, ray, spark, stroke, swipe
from renewal_art import path, wash, paint, mote
from light_path_art import field, rng, u


INK = '171222'
PALE = 'fff1ab'
HOT = 'fffad4'


def mass(ramp, a, b, *outline, edge=INK, w=2.6):
    wash(path(*outline), a, b, *ramp.split(), edge=edge, w=w)


def bristle(points, pigment, width, count=5, spread=1.):
    """Splinter a stroke into fine, tapering filaments in the direction of travel."""
    xy = np.asarray(points, float)
    dx, dy = np.gradient(xy, axis=0).T
    normals = np.column_stack((-dy, dx)) / np.maximum(.01, np.hypot(dx, dy))[:, None]
    n = len(xy)
    brush(points, pigment, width, .86, .15)
    for _ in range(count):
        start = rng.randrange(0, n//2)
        finish = rng.randrange(max(start+4, n//2), n+1)
        offset = u(-.78, .78)*spread
        drag = (np.linspace(offset, offset*.42+u(-.22, .22), n)*width)[:, None]
        brush((xy+normals*drag)[start:finish], pigment, u(.4, .19*width+.6), .59, .21)


def flick(color, w, *points):
    bristle(curve(*points), color, w)


def ground(p, night, tone, light, tilt):
    y, x = np.mgrid[:380, :500]
    r = np.exp(-((x-p[0])/202)**2-((y-p[1])/164)**2)
    tint = r + field(9, 7)*.098 + field(23, 16)*.034
    bands = [np.interp(tint, [0, .62, 1.21], c) for c in zip(*map(v.rgb, (night, tone, light)))]
    v.canvas = Image.fromarray(np.stack(bands, axis=2).astype('uint8')).resize((500*v.S, 380*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    for i in range(80):
        a = u(0, tau)
        r = u(122, 385)
        stroke_path = arc(p, r, r*u(.56, .88), a, a+u(.3, 1.52), tilt)
        col = mix(night, tone, min(1, u(.1, 1.2)*(360-r)/160) if r < 360 else 0)
        bristle(stroke_path, col, u(7, 59), 3)
    v.canvas = v.canvas.filter(ImageFilter.GaussianBlur(1.4*v.S))
    v.d = ImageDraw.Draw(v.canvas)


def wake(colors, w, *pts):
    """Back-lit brush curls; the middle colour breaks away from the darkest stroke."""
    deep, mid, high = colors.split()
    line = np.array(curve(*pts))
    dx, dy = np.gradient(line, axis=0).T
    normal = np.column_stack((-dy, dx))/np.maximum(.01, np.hypot(dx, dy))[:, None]
    normal *= (w*np.sin(np.linspace(0, pi, len(line)))**.78)[:, None]
    bristle(line, deep, w, 7)
    bristle(line-.22*normal, mid, w*.38, 7)
    bristle((line-.36*normal)[12:], high, w*.15, 4)
    for i in range(6):
        j = rng.randrange(3, 28)
        brush((line-u(-.06, .55)*normal)[j:j+rng.randrange(6, 20)], rng.choice([deep, high, mid]), u(.8, 3))


def finish(name):
    # A broad painted edge, then a finer paper tooth. Keep the darkest occlusions
    # coloured and avoid a white outline around the entire silhouette.
    size = v.canvas.size
    y, x = np.indices(size[::-1], dtype='f')
    for axis, limit in ((x, size[0]), (y, size[1])):
        axis += v.S*(field(35, 28, size)*.69 + field(119, 89, size)*.34 + field(380, 253, size)*.17)
        np.clip(axis, 0, limit-1, out=axis)
    warped = Image.fromarray(np.asarray(v.canvas)[y.astype(int), x.astype(int)])
    art = warped.resize((500, 380), Image.Resampling.LANCZOS)
    rgb = np.asarray(art, dtype='f')
    light = Image.fromarray(np.clip((rgb-163)*1.45, 0, 255).astype('uint8')).filter(ImageFilter.GaussianBlur(5))
    rgb = rgb + np.asarray(light, dtype='f')*.15
    y, x = np.mgrid[:380, :500]
    edge = ((x-250)/294)**2+((y-180)/230)**2
    dry = field(65, 364)[(y+x//2)%380, x]
    rgb *= (1.012 - .17*edge**2 + field(46, 34)*.028 + field(151, 100)*.019 + dry*.014)[:, :, None]
    rgb += v.gen.normal(0, 1.95, (380, 500, 1))
    Image.fromarray(np.clip(rgb, 0, 255).astype('uint8')).convert('RGBA').save(v.OUT / (name+'.png'))


def gold_shard(p, r, t, lit=True):
    q = [local(p, a*r, b*r, t) for a, b in [(-1, .18), (-.34, -.41), (.92, -.22), (.39, .36), (-.08, .43)]]
    poly(q, 'a95323' if lit else '502434', INK, max(.7, r*.12))
    poly([q[0], q[1], q[2], p], 'ffbe42' if lit else 'ca7437')
    swipe(PALE, .15*r, q[0], p, q[2])


def metal():
    # A split chrysalis, almost a hand drawing a spark out of a vein of gold.
    ground((289, 152), '181124', '703152', 'd96b37', -.57)
    plum = '2b162e 602455 923967'
    for w, pts in [(82, [(-56, 20), (148, 124), (85, -86), (306, 9)]),
                   (49, [(-32, 173), (92, 141), (47, 34), (227, 39)]),
                   (107, [(567, 62), (383, 139), (544, 305), (266, 332)]),
                   (62, [(549, 207), (464, 370), (351, 291), (170, 418)]),
                   (36, [(520, 279), (430, 290), (452, 410), (279, 407)])]:
        wake(plum, w, *pts)
    for p, r, a in [((52, 118), 16, -.27), ((373, 36), 11, -.8), ((449, 229), 19, -1.13),
                    ((356, 318), 15, -.28), ((96, 73), 7, .44), ((395, 292), 6, -.86)]:
        gold_shard(p, r, a, False)
    # Back vanes: reflected oxblood and a cut edge catching the flare.
    mass('23152d 733125 e69133 5a1a20', (71, 148), (197, 191),
         (175, 245), (159, 164, 48, 157, -24, 207), (36, 135, 93, 101, 161, 133),
         (134, 129), (216, 115, 253, 192, 222, 219))
    paint('d58436', (-9, 192), (56, 122, 94, 134, 157, 145), (93, 149), (119, 158), (59, 153, -9, 192))
    flick('ffc65c', 5, (7, 181), (69, 114), (131, 138))
    mass('61303a c1702d ffee93 f47a16 763121', (278, 14), (283, 168),
         (171, 191), (169, 65, 303, 76, 332, -20), (342, 31, 322, 64, 290, 80),
         (305, 62), (256, 104, 249, 155, 239, 202))
    paint('78301e', (197, 169), (217, 100, 288, 74, 309, 39), (302, 51), (325, 9), (301, 66, 258, 86, 243, 142))
    flick('fff5b6', 7, (185, 167), (212, 90), (302, 100), (333, -15))
    # Compact abdomen with overlapping, individually split chitin plates.
    tail = [(23, 346), (61, 324), (100, 301), (135, 269), (166, 236), (203, 213)]
    mass('743239 231327 1e142a', (98, 246), (152, 315), (5, 355), (98, 318, 59, 223, 194, 169),
         (249, 163, 284, 247, 205, 296), (142, 351, 74, 304, 5, 355), w=4)
    for i, (p, rx, ry) in enumerate(zip(tail, [12, 22, 33, 41, 50, 58], [13, 34, 51, 69, 85, 89])):
        def at(x, y): return local(p, x*rx, y*ry, -.57-.052*i)
        shell = path(at(-1.7, .03), (*at(-.8, -.22), *at(-.65, -.9), *at(.97, -1.0)), at(.62, -.64),
                     at(.91, -.71), (*at(1.4, .03), *at(.86, .89)), (*at(-.3, .84), *at(-.58, .3), *at(-1.7, .03)))
        wash(shell, at(0, -1), at(0, .86), 'eaa64a', '81402e', 'e48224', '501e25', '291426', edge=INK, w=3.5)
        poly([at(-1.46, .034), at(.1, -.36), at(.74, -.35), at(.3, -.04), at(.58, -.04), at(-.35, .14)], 'ffc354')
        brush(curve(at(-1.25, .06), at(-.26, -.22), at(.23, -.38), at(.87, -.35)), 'fff3b9', 1+rx*.066)
        brush(curve(at(-.99, .06), at(-.32, .42), at(.18, .66), at(.85, .72)), 'dc5a1f', 2+i*.43)
        brush(curve(at(-.8, -.16), at(.31, -.56), at(.75, -.52)), '4c1823', 2)
    # A far hook catches the current. Its inside edge stays almost black.
    mass('ffc363 fff4bc ec7f21 762721 251226', (253, 60), (322, 173),
         (202, 205), (196, 116, 257, 91, 315, 91), (298, 86), (342, 73, 395, 79, 427, 32),
         (421, 84, 381, 98, 347, 104), (357, 98), (340, 122), (316, 105),
         (269, 120, 265, 150, 276, 183), (244, 221), w=4)
    flick('fff1a1', 7, (228, 164), (261, 76), (373, 117), (423, 43))
    paint('9d371e', (221, 182), (259, 129, 260, 105, 301, 101), (279, 118), (289, 115), (254, 145, 252, 182))
    # Hollow between the two flanges, full of boiling liquid light.
    glow((311, 163), 141, 'ff6812', .82)
    for i in range(12):
        a = u(-2.8, 2.2)
        p = ray((308, 160), u(50, 101), a)
        swipe(rng.choice(['ff9921', 'ffc549', 'f87215']), u(1.4, 5), p, ray(p, 31, a+2), (309, 159))
    # Foreground wing curves out of frame, with a heavy torn, faceted rim.
    mass('2f1421 ad4217 f8a02c f9d568 ae4c1c 37152b', (168, 332), (242, 152),
         (38, 413), (158, 339, 107, 224, 192, 176), (225, 157), (199, 184),
         (239, 158, 255, 166, 276, 141), (266, 199, 242, 226, 237, 240),
         (244, 215), (214, 341, 131, 379, 38, 413), w=4)
    paint('54202a', (82, 383), (167, 317, 135, 214, 223, 180), (195, 214), (214, 202), (151, 290, 218, 269, 82, 383))
    paint('d37026', (125, 343), (181, 278, 153, 248, 186, 224), (175, 255), (192, 231), (156, 311, 178, 280, 125, 343))
    flick('ffec88', 12, (79, 386), (171, 321), (129, 211), (221, 168))
    flick('ffffc4', 5, (146, 281), (156, 220), (183, 194), (207, 186))
    flick('ffcc45', 4, (131, 361), (221, 284), (173, 220), (265, 166))
    # Near hook tilts toward the lens. Recessed cut, dark lower lip and glint.
    mass('fff5b8 f7af35 c25120 52172c 23182d', (310, 187), (335, 280),
         (168, 330), (226, 249, 172, 221, 255, 176), (243, 192), (267, 184),
         (290, 193, 309, 221, 362, 192), (350, 171), (375, 179), (404, 169),
         (453, 124), (441, 184, 419, 203, 385, 219), (403, 195), (355, 269, 308, 255, 270, 266),
         (232, 275, 223, 301, 168, 330), w=4)
    paint('782721', (205, 301), (239, 196, 254, 231, 325, 226), (305, 231), (397, 203),
          (355, 240, 315, 248, 262, 250), (277, 244), (232, 250, 215, 278, 205, 301))
    paint('ffdc69', (219, 258), (258, 188, 326, 265, 440, 146), (406, 201, 374, 209, 346, 215),
          (355, 206), (288, 248, 261, 211, 219, 258))
    flick('fff2a8', 8, (213, 282), (257, 170), (342, 287), (447, 135))
    flick('ffd554', 3, (241, 268), (295, 245), (341, 269), (390, 213))
    flick('fa7b23', 5, (175, 327), (227, 304), (231, 267), (278, 264))
    for p, r, a in [((78, 226), 10, -.72), ((138, 103), 14, .6), ((337, 277), 9, .6),
                    ((258, 323), 19, -.59), ((402, 119), 9, -1), ((456, 64), 6, -.36)]:
        gold_shard(p, r, a)
    for a,b,c in [((263, 306), (376, 282), (456, 158)), ((4, 305), (88, 106), (251, 97)),
                  ((393, 123), (457, 35), (527, 68))]:
        flick('ca5a2a', 7, a,b,c)
        flick('ffb727', 3.5, a,b,c)
        swipe('ffe394', 1.6, a,b,c)
    for a,b,c in [((135, 326), (206, 305), (211, 244)), ((164, 300), (178, 214), (243, 177)),
                  ((258, 226), (367, 254), (432, 160)), ((167, 174), (188, 112), (236, 90)),
                  ((228, 145), (319, 78), (361, 85)), ((49, 337), (148, 206), (170, 176))]:
        for _ in range(10):
            p, q = sorted([u(.1,.9), u(.1,.98)])
            if q-p < .08: continue
            line = np.array(curve(a,b,c))[int(p*41):int(q*41)]+[u(-6, 6), u(-6, 6)]
            brush(line, rng.choice(['ffe081','8b3722','f09c31','ffeda8']), u(.8, 3.3), .62, .22)
    for _ in range(27):
        a = u(-pi, pi)
        p = ray((309, 157), u(40, 125), a)
        mote(p, u(2, 6), rng.choice([PALE, 'ff8a28', 'ffe895']), a)
    # A tongue of fire rather than a jewel or a pupil.
    paint('ff8c11', (246, 95), (294, 145, 331, 106, 344, 149), (378, 117, 370, 88, 401, 82),
          (367, 116, 390, 195, 308, 197), (335, 189), (278, 202, 258, 178, 249, 151),
          (279, 171), (260, 150, 288, 137, 246, 95))
    paint('8e3523', (300, 115), (347, 151, 312, 163, 346, 157), (374, 146, 367, 124, 375, 116),
          (373, 153, 368, 179, 319, 179))
    flick('ffdb3f', 25, (267, 110), (278, 164), (333, 217), (375, 126))
    flick('ffe853', 17, (207, 220), (262, 151), (342, 195), (362, 91))
    flick('ffcd34', 9, (306, 157), (419, 155), (383, 30), (521, 61))
    swipe(PALE, 3, (303, 155), (396, 149), (406, 39), (491, 60))
    glow((310, 158), 114, 'ffb00f', .94)
    glow((310, 158), 51, 'ffe870', .68)
    spark((310, 158), 56, HOT, -.41)
    swipe(HOT, 3.3, (150, 229), (316, 152), (473, 91))
    swipe(HOT, 2.3, (294, 110), (310, 155), (340, 236))


def sprig(base, tip, width, bend, colors):
    """Roll a leaf about its midrib. The near edge folds back at the tip."""
    x,y = tip[0]-base[0], tip[1]-base[1]
    length = hypot(x,y)
    angle = atan2(y,x)
    def at(t, z): return local(base, t*length, width*(z+4*t*(1-t)*bend), angle)
    lo, mid, hi, rim = colors.split()
    vein = curve(base, at(.36,-.02), at(.63,.04), tip)
    top = curve(base, at(.28,-.68), at(.5,-.5), tip)
    under = curve(base, at(.32,.74), at(.71,.36), tip)
    wash(top+under[::-1], at(.05,.19), at(.85,-.08), lo, mid, hi, edge='12222a', w=2.6)
    wash(vein+under[::-1], at(.12,.11), at(.83,-.08), lo, mix(lo, mid, .52), mid)
    brush(vein, mix(hi,rim,.53), .053*width)
    bristle(top, rim, width*.075, 2)
    for j in [9, 16, 23, 29]:
        swipe(mix(mid,hi,.65), width*.031, vein[j-4], top[j+3], top[j+7])
        swipe(lo, width*.024, vein[j], under[j+7], under[j+9])
    if width > 34:
        bristle(top[9:28], hi, width*.113, 2)
        brush(under[20:], rim, .032*width)
        poly([under[12], under[15], vein[7]], lo)
        poly([top[22], top[24], vein[16]], mid)


def wood():
    # A pulse of jade sap hangs between a curled leaf and the split in a dead bough.
    ground((249, 158), '0a1823', '145252', '6fbc77', -.35)
    jade = '142d35 235455 318980'
    for w,pts in [(48, [(-40,166), (84,260), (108,66), (316,-24)]),
                  (56, [(539,92), (419,-8), (442,181), (246,198)]),
                  (72, [(-80,380), (66,240), (101,349), (189,224)]),
                  (38, [(387,-43), (422,113), (352,178), (272,186)])]:
        wake(jade, w, *pts)
    # The canopy is blurry only in the distance. Leave a quiet pool behind the seed.
    for x in [-155, -73, 2, 169, 322, 448, 507]:
        swipe('102632', u(18,65), (x+145,-80), (x+38,124), (x+108,231), (x-62,481))
    glow((240,154), 207, '49cf94', .48)
    v.canvas = v.canvas.filter(ImageFilter.GaussianBlur(v.S*3.3))
    v.d = ImageDraw.Draw(v.canvas)
    leaf = '08363b 267349 7bb842 c7e86d'
    young = '0a5848 58a738 c5db49 fff4a1'
    shade = '0b1e30 0e3f43 276454 489c76'
    for p,q,w,t in [((440, 179),(517, 48),73,.3), ((396,112),(477, -20),40,-.52),
                    ((96,382),(-27,210),73,.27), ((121,115),(-28,113),62,-.53),
                    ((383,302),(470, 155),66,-.36), ((511,90),(405,29),39,.3)]:
        sprig(p,q,w,t,shade)
    for p,q,w,t in [((122, 76),(68, -42),65,-.39), ((179, 81),(276,-11),59,-.5),
                    ((276, 91),(388, -17),46,.42), ((363, 150),(423,72),31,.12),
                    ((52, 267),(16, 180),24,-.31), ((477, 183),(523, 132),28,.16)]:
        sprig(p,q,w,t,leaf)
    # Old wood, split into hooked, curled-back sheaths. Broken branches carry a
    # dark line on one side only. Their lit edges converge at the heartwood.
    mass('b37943 784633 372337 151928', (320, 215), (451, 333),
         (552, 208), (458,244, 403,226, 346,258), (370,239), (347,253, 331,219, 330,199),
         (363, 137, 397,168, 430,122), (422,160, 383,171, 357,180), (478,181, 410,211, 552,150),
         (529,391), (355,425), (271,339, 228,337, 215,297), (283,310, 313,250, 285,217),
         (325,245, 343,234, 345,227), (405,198, 466, 178, 543,174), edge='111921',w=4)
    mass('92ab4e 71563c 402c32 191a2b', (320, 193), (391, 274),
         (258,261), (329,227, 290,173, 381,137), (357,169), (393,139, 389,74, 374,43),
         (423,79, 411,131, 392,160), (423,140), (380,206, 343,180, 341,226),
         (340,257, 306,270, 249,290))
    paint('271929', (315,244), (355,224, 314,191, 386,170), (354,208), (366,186), (345,249, 318,253, 315,244))
    flick('d6cf62', 6, (274,258), (340,222), (292,182), (377,143))
    flick('985438', 6, (353,169), (385,148), (418,105), (374,44))
    # Vitality is coming from the left, not a bug hovering over a flower.
    mass('453043 765335 d0ac51 345133 13232a', (85, 8), (77, 175),
         (-34,-5), (48,4, 66,87, 140,51), (104,73), (150,56, 193,32, 245,55),
         (219,51), (285,66, 254,87, 251,115), (233,68, 218,69, 184,78),
         (117,115, 118,149, 54,148), (76,155), (26,155, 45,201, -34,233), edge='131c25', w=4)
    for w,c,pts in [(19,'362538',[(-26,57),(112,151),(173,7),(242,65)]),
                    (13,'583335',[(-28,140),(82,90),(49,174),(168,89)]),
                    (8,'95b450',[(-21,68),(116,182),(136,26),(236,59)]),
                    (6,'d4dc63',[(70,133),(121,141),(149,68),(218,68)]),
                    (4,'251c2c',[(79,95),(130,113),(209,28),(240,58)])]:
        flick(c,w,*pts)
    sprig((239,75),(95,201),80,.54,leaf)
    sprig((172,83),(43,42),58,.02,shade)
    sprig((250,100),(97,39),65,-.52,young)
    sprig((245,95),(350,26),51,-.33,young)
    # A tiny shoot splits the bark beneath the hanging droplet.
    for p,q,w,t in [((238,277),(108,205),58,.26), ((260,284),(394,195),61,-.1),
                    ((231,260),(194,172),35,-.21), ((278,244),(314,137),39,.45)]:
        sprig(p,q,w,t,leaf)
    mass('fdcc61 95603a 502537 261527 17252a', (252,229), (265,368),
         (577, 159), (490, 280, 363, 209, 291, 286), (319,256), (279,273, 267,257, 247,238),
         (210,284, 149,263, 139,231), (150,249, 176,245, 186,244), (114,218, 123,181, 128,156),
         (112,171, 103,189, 104,210), (79,196), (91,259, 137,274, 167,311),
         (127,282), (150,320, 231,385, 325,346), (290,370), (373,329, 422,372, 558,434),
         edge='121524',w=4)
    for w,c,pts in [(26,'392133',[(551,205),(445,277),(280,235),(259,351)]),
                    (19,'492331',[(87,211),(156,361),(278,266),(310,361)]),
                    (15,'171b29',[(299,367),(428,291),(391,371),(561,260)]),
                    (8,'d18540',[(277,315),(352,224),(428,297),(527,212)]),
                    (8,'a55d34',[(94,224),(166,336),(303,232),(346,303)]),
                    (6,'754036',[(143,287),(229,362),(344,274),(452,339)]),
                    (8,'86933c',[(167,304),(288,361),(366,168),(517,241)]),
                    (3,'ffdb7d',[(297,289),(379,215),(427,286),(531,195)]),
                    (5,'b78248',[(112,185),(99,303),(159,255),(185,288)])]:
        flick(c,w,*pts)
    sprig((266,268),(437,233),63,-.11,young)
    sprig((246,264),(99,336),72,.54,leaf)
    sprig((280,265),(385,318),57,.36,leaf)
    sprig((251,260),(145,232),47,.22,young)
    # Five curled sepals about a pool of luminous sap.
    for i,(p,w,t) in enumerate([((179,194),35,.23), ((334,190),33,-.15), ((332,258),27,.24),
                                ((175,274),33,-.34), ((220,308),41,.28)]):
        sprig((254,253),p,w,t,'972f2e db5250 ff9664 ffe490' if i != 4 else '7c1934 dc4250 f69370 ffc376')
    glow((251,238), 101, 'ffa323', .63)
    for _ in range(33):
        r = u(7,34)
        a = u(0,tau)
        p = local((251,248), cos(a)*r, sin(a)*r*.39, -.17)
        q = ray(p, u(9,24), -pi/2+(p[0]-251)*.036)
        swipe('f6ac32', 2, p,q)
        oval(q, u(1,3.6), u(2,4.5), rng.choice([PALE, 'ffb129', 'ffcd44']), t=.5)
    # Sap drop with a refracted, inverted bud inside it. No face or eye motif.
    glow((250,163), 108, '49fcab', .53)
    mass('ffffab 3fcfa0 087868 159679 89fee7', (248,93), (256,212),
         (250,83), (257,124, 294,134, 291,172), (290,213, 238,222, 216,195),
         (185,159, 245,132, 250,83), edge='153b37', w=2.7)
    paint('0c4846',(218,155), (239,124, 245,138, 254,115), (275,137, 284,172, 278,191),
          (266,161, 241,174, 218,155))
    flick('b6ffbb', 7, (251,98), (245,141), (192,146), (219,192))
    flick('a1ffcb', 8, (225,199), (255,206), (302,195), (285,158))
    swipe('f3ffce',5,(240,122),(222,150),(214,141),(212,173))
    swipe('fff18b',3,(247,194),(259,155),(238,161),(257,129))
    paint('ffea7f',(252,169),(258,153, 268,147, 277,149),(268,159,267,169,252,169))
    paint('fff9bb',(251,180),(239,174, 229,174, 226,158),(243,162,251,165,251,180))
    glow((251,167),44,'d6ff57',.62)
    spark((223,143),15,HOT,-.25)
    for i in range(19):
        p = (u(140,360),u(95,249))
        if hypot(p[0]-251, p[1]-156)>53:
            mote(p,u(2,5),rng.choice(['ffffab','ffbd52','88e477']),u(-1.5,-.8))
    swipe('ffe997', 4, (216,254), (241,248), (242,211), (255,208))
    glow((248,216), 32,'f9ff8b',.9)
    spark((248,217),12,HOT,.4)
    sprig((-33, 376),(89,265),71,.45,shade)
    sprig((544,337),(384,395),88,.17,shade)
    for a,b,c in [((6,59),(97,110),(141,71)), ((4,137),(66,89),(88,133)),
                  ((500,243),(410,252),(305,270)), ((415,316),(287,360),(199,316)),
                  ((318,240),(406,167),(403,98))]:
        for _ in range(13):
            offsets = (u(-6, 6),u(-13,13))
            j = rng.randrange(1,27)
            brush(np.array(curve(a,b,c))[j:j+rng.randrange(6,24)]+offsets,
                  rng.choice(['492630','513238','7e4833','b0773c','a5743f']), u(.7,3.2),.72,.27)


def season():
    # A fractured glass cocoon. The two skies obey the horizon, not the tilt
    # of the case. The narrowest part of the current runs against gravity.
    ground((217, 232), '101329', '493064', 'ca5c43', .31)
    night = '191c3a 283664 396088'
    rose = '351837 77304a d4614e'
    for palette, width, pts in [
            (night, 75, [(553, 180),(400, 224),(389,-111),(114, 3)]),
            (night, 49, [(522, 123),(343, 97),(429,-60),(250,-21)]),
            (night, 66, [(310,57),(156,87),(92,-96),(-31,184)]),
            (night, 37, [(237,63),(136,78),(79,5),(-39, 111)]),
            (rose, 68, [(-60,209),(80,148),(76,440),(427,373)]),
            (rose, 54, [(280,420),(111,385),(68,232),(-52,311)]),
            (rose, 85, [(210, 319),(407,393),(406,228),(553,280)])]:
        wake(palette,width,*pts)
    # Streamers of lost time and tiny fragments of gold leaf.
    for pts, c, w in [([(-18,245),(73,333),(446,253),(503,139)], 'ffc066', 3),
                      ([(113,382),(364,318),(523,156),(480,56)],'e48748',4),
                      ([(-51,214),(125,131),(277,165),(495,24)],'4598b9',7)]:
        flick(c,w,*pts)
    for _ in range(34):
        p = (u(-5,505), u(8,370))
        if p[1] < 143:
            spark(p, u(1.6, 4), rng.choice(['72abcd','a2e5ed','d4ddeb']), -.23)
        else:
            mote(p,u(3,9),rng.choice(['b76842','de6f46','ffce63']), u(-.73,-.35))
    center = (251, 187)
    def g(x, y): return local(center,x,y,.33)
    def outline(start, *parts):
        return path(g(*start), *[sum((g(x,y) for x,y in zip(s[::2],s[1::2])), ()) for s in parts])
    def band(palette, a, b, *parts, edge='161427',w=3.3):
        wash(outline(*parts),g(*a),g(*b), *palette.split(),edge=edge,w=w)
    def rim(color, w, *pts):
        bristle(curve(*(g(*p) for p in pts)),color,w,3)
    # Far strut, worn through and stripped into two chitinous hooks.
    band('29203b 87533e f7b953 34243d',(-112,-47),(-64,-47),
         (-106,-126), (-97,-60,-47,-54,-51,-9), (-65,-35,-102,-40,-115,-74),
         (-109,-58),(-139,-74,-157,-123,-144,-156),(-127,-124,-100,-109,-93,-106))
    rim('87ddf1', 4, (-142,-147),(-131,-99),(-92,-88),(-60,-41))
    band('5b2837 f9a443 8d4034 201836',(63,68),(125,68),
         (113,127), (119,63,41,55,46,5), (57,30,94,36,118,59), (110,38),
         (149,74,139,114,160,133),(138,125), (123,107,113,105,105,91))
    rim('ffde90', 6,(56,26),(87,62),(134,46),(144,123))
    # Cool glass over a midnight sky, widening into a torn crescent at the rim.
    top = ((-94,-128),(4,-151,83,-141,99,-127),(104,-49,25,-41,15,-4),
           (16,1),(3,8,-14,4,-16,-2),(-25,-32,-116,-41,-94,-128))
    band('246584 16234a 172142 2c4d74 5fbdce', (0,-128),(0,-3),*top,w=4.2)
    poly(outline((-83,-101),(-49,-83,15,-101,76,-100), (80,-57, 21,-47, 16,-14),
                 (8,-38,-51,-26,-83,-101)), '192044')
    # Deep blue atmospheric cuts flatten at the base of the upper bulb.
    paint('314879', (201,104),(241,94, 280,117,305,110),(296,114),(328,108,341,120,345,101),
          (303,149,236,135,201,104))
    flick('59b9ca', 6, (208,113),(248,123),(266,119),(305,131))
    flick('5990ad', 5, (285,132),(298,132),(318,126),(330,131))
    # A waning moon is carved out of the sky, with the night side left open.
    glow((276,91),59,'72e9ff',.41)
    mass('fbffda bdeee5 4dafce',(248,73),(299,117),
         (266,63),(224,83, 259,132, 296,109),(304,103, 306,96, 307,86),
         (291,115, 248,94, 266,63),edge=None)
    flick('dffff5',2.6,(255,71),(234,107),(297,135),(307,86))
    for p,r in [((295,81),7),((281,72),2),((320,88),3),((237,91),2),((311,101),2),((308,112),2)]:
        spark(p,r, 'd3fbff',.18)
    # Cracked edges, dark reflection and a green rim from the receding sky.
    rim('15304d', 15, (-86,-120),(-98,-42),(-41,-46),(-20,-19))
    rim('b7ffef', 7, (-82,-122),(-95,-59),(-44,-49),(-20,-29))
    rim('63adc6', 10, (92,-126),(82,-55),(42,-66),(14,-4))
    rim('d7fdff', 3, (82,-114),(88,-87),(70,-69))
    poly(outline((-80,-112), (-59,-108),(-66,-87,-51,-63,-43,-58),(-76,-74)), '45779a')
    rim('f0fffa', 4, (-72,-102),(-76,-84),(-60,-68))
    # Warm glass below, sunset silhouetting jagged mountain spires.
    band('fff588 ff9d36 e5633a 882b48 381d3b',(1,4),(1,121),
         (-15,-3),(-13,6,-3,3,14,-3),(14,40,111,36,96,132), (53,141,-51,145,-100,118),
         (-97,52,-26,59,-15,-3),w=3.6)
    glow((219,261), 92,'ffab41',.62)
    oval((222,264),36,36,'ffd365')
    oval((222,264),31,31,'fff1ae')
    flick('ffdd71', 6, (170,258),(198,252),(264,253),(282,257))
    paint('bc4e3b',(154,264),(169,257),(180,260),(195,253),(221,266),(225,263),(236,268),
          (247,257),(255,258),(273,242),(281,262),(271,295),(145,286))
    paint('6f2943',(130,274),(146,265),(153,255),(166,276),(175,270),(171,274),
          (189,264),(214,280),(226,278),(242,284),(264,261),(267,265),(278,248),(294,283),
          (276,326),(125,290))
    paint('30203a',(122,284),(146,266),(168,282),(190,275),(186,281),(216,294),(228,291),
          (239,286),(251,288),(266,276),(269,279),(280,262),(286,273),(297,265),(292,319),
          (272,328),(177,310))
    rim('ffca62', 9, (-16,14),(-40,52),(-97,55),(-94,118))
    rim('ffe7a1', 4, (-38,35),(-81,71),(-77,70),(-90,113))
    rim('f7b261', 10, (21,14),(32,43),(98,41),(90,129))
    rim('ffe8b2', 4, (47,40),(90,72),(78,61),(86,101))
    # Curved end plates in perspective. The upriver one is narrow and seen from below.
    band('d99343 6e3540 30213a ffc461 975131', (-119,-121),(112,-121),
         (-121,-141),(-71,-161,19,-169,109,-145),(123,-153),(112,-118),
         (65,-136,-70,-133,-119,-106), (-108,-120),(-126,-112),w=4)
    rim('fff0a0', 6, (-115,-140),(-22,-171),(74,-156),(114,-141))
    rim('d49a60', 8, (-114,-126),(-89,-136),(-13,-149),(58,-133))
    rim('ffd77d', 4, (-116,-110),(-28,-143),(66,-130),(109,-119))
    band('aa673d ffdb78 9b502f 432337 221b31', (-21,104),(-27,151),
         (-123,103),(-86,136,33,108,110,92), (105,107), (123,104), (108,141),
         (87,140),(22,166,-83,169,-119,137),(-105,134),(-117,131),w=4)
    rim('ffefa9', 6, (-117,110),(-66,145),(72,101),(109,96))
    rim('ca6c39', 6, (-122,134),(-47,175),(71,140),(110,116))
    # A continuous brace is interrupted at the waist. Near and far pieces don't mirror.
    band('39203b 783946 f7a348 ffda73',(-115,76),(-58,62),
         (-116,133),(-80,61,-98,25,-19,-6),(-62,25,-49,35,-81,69),
         (-64,65),(-107,94,-62,134,-151,175),(-147,148,-123,144,-116,133))
    rim('ffe393',5,(-149,168),(-78,132),(-103,67),(-47,29))
    band('f2cc79 93533d 331e36 704043',(34,-36),(106,-49),
         (123,-168),(97,-107,117,-73,58,-31),(82,-39),(59,-15,24,-23,9,8),
         (11,-28,43,-34,56,-51),(45,-51),(86,-77,67,-129,123,-168))
    rim('fff0b0',7,(115,-161),(70,-111),(115,-86),(15,-6))
    rim('8ed5da',4,(121,-163),(92,-89),(133,-68),(58,-32))
    # A stream of sand climbs out of the sun and curls over into moonlight.
    for i in range(75):
        t = u(-1,1)
        p = g(t*u(6,35)+9*sin(t*5), t*56)
        mote(p,u(.9,3.3),rng.choice(['fffcd6','ffd76a','ffb136']), u(-1.55,-.85))
    for i in (-1,1):
        pts = [g(12*i, 57), g(-30*i, 22), g(15*i,-19), g(-3*i,-60)]
        flick('ff9b39', 6, *pts)
        swipe('fff6bb', 2, *pts)
    glow(center,63,'ffab3a',.8)
    glow(center,21,'fff796',.82)
    spark(center, 27,HOT,-.29)
    flick('ffd167',2.6, (125,235),(219,190),(305,177),(387,141))
    for a,b,c,d,col in [((190,39),(222,25),(274,50),(328,76),'ffdf97'),
                        ((120,300),(171,340),(226,319),(295,345),'cb6f37'),
                        ((197,107),(218,135),(260,111),(313,133),'4f8ca9'),
                        ((175,262),(201,249),(243,267),(271,255),'ffca6b')]:
        line = np.array(curve(a,b,c,d))
        for _ in range(12):
            j = rng.randrange(3,32)
            brush(line[j:j+rng.randrange(5,18)]+[u(-5,5),u(-4,4)],col,u(.4,2.5),.7,.24)
    for a,b,c in [((187,42),(196,30),(211,32)), ((222,41),(229,37),(218,24)),
                  ((111,290),(125,288),(148,304)), ((268,321),(255,327),(241,344))]:
        swipe('784032', 3, a,b,c)
        swipe('ffda78', 1.7, a,(b[0]+2,b[1]),(c[0]+2,c[1]))
    for p,r,t in [((122,173),13,-.7),((395,201),10,.81),((439,149),7,-.7),((80,286),20,.35),((98,194),7,-.6)]:
        gold_shard(p,r,t)
