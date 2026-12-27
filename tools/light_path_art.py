"""光道 · four original card paintings. Run offline with python -B tools/light_path_art.py [class]."""
from math import pi
from random import Random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import vital_art as v
from renewal_art import path, paint, wash, stream, mote
from vital_art import arc, brush, curve, glow, local, mix, oval, poly, ray, spark, stroke, swipe


INK = '110f21'
SUN = 'fff4ae'
HOT = 'fffef0'
ICE = 'd8ffff'
rng = Random()
u = rng.uniform


def field(w, h, size=(500, 380)):
    grain = v.gen.standard_normal((h, w), dtype='f')
    return np.asarray(Image.fromarray(grain).resize(size, Image.Resampling.BICUBIC))


def backdrop(center, dark, middle, light):
    x0, y0 = center
    y, x = np.mgrid[:380, :500]
    haze = field(10, 8)*.09 + field(32, 36)*.026
    depth = np.exp(-((x-x0)/206)**2-((y-y0)/177)**2) + haze
    layers = [np.interp(depth, (0, .6, 1.13), channel) for channel in zip(*map(v.rgb, (dark, middle, light)))]
    v.canvas = Image.fromarray(np.stack(layers, axis=2).astype('uint8')).resize((500*v.S, 380*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    for _ in range(56):
        a, r = u(0, 2*pi), u(110, 310)
        p = arc(center, r, r*.84, a, a+u(.2, 1.5), -.48)
        brush(p, mix(dark, middle, u(.04, .83)), u(4, 44), .9, .35)
    v.canvas = v.canvas.filter(ImageFilter.GaussianBlur(v.S*2))
    v.d = ImageDraw.Draw(v.canvas)


def finish(name):
    # Break the clean contour with a little dry-brush drag before downsampling.
    size = v.canvas.size
    y, x = np.indices(size[::-1], dtype='f')
    for axis, extent in ((x, size[0]), (y, size[1])):
        axis += v.S*(field(68, 51, size)*.54 + field(265, 213, size)*.24 + field(610, 469, size)*.14)
        np.clip(axis, 0, extent-1, out=axis)
    img = Image.fromarray(np.asarray(v.canvas)[y.astype(int), x.astype(int)])
    rgb = np.asarray(img.resize((500, 380), Image.Resampling.LANCZOS), dtype='f')
    y, x = np.mgrid[:380, :500]
    grain = field(31, 29)*.043 + field(158, 124)*.032 + field(500, 380)*.026
    drag = field(40, 370)[(y+x//2) % 380, x]
    falloff = ((x-248)/294)**2 + ((y-180)/240)**2
    rgb *= (1.06 + grain + drag*.025 - .21*falloff**2)[:, :, None]
    rgb += v.gen.normal(0, 2.1, (380, 500, 1))
    out = Image.fromarray(np.clip(rgb, 0, 255).astype('uint8')).convert('RGBA')
    out.save(v.OUT / (name+'.png'))


def flash(p, size, tint, t=0):
    glow(p, size*2.4, tint, .82)
    spark(p, size, HOT, t)
    spark(p, size*.44, HOT, t+.76)


def mantis():
    backdrop((239, 199), '0e1026', '61274a', 'fa7443')
    for s in (-1, 1):
        # Slender membranous flight wings behind the two cutting forelegs.
        for i in range(3):
            p = (228+s*24, 202+i*16)
            tip = (239+s*(262-27*i), 126+61*i+s*23)
            wing = curve(p, (244+s*163, 73+68*i), tip)
            wing += curve(tip, (242+s*156, 240+32*i), p)
            wash(wing, tip, p, '9f3740', 'e67c42', '532130', edge=INK, w=4)
            for k in range(4):
                swipe('752a35' if k%2 else 'ffc564', 3, p, (238+s*157, 118+i*56+k*28), tip)
        for i in range(13):
            p = (248+s*u(32, 250), u(0, 360))
            mote(p, u(3, 22), rng.choice(['fba649', '922e3b', 'ffdd71']), s*u(-.92, -.54))
    # A short, armoured thorax. The eye line is tilted against the near blade.
    for k in reversed(range(5)):
        p = (230+9*k, 176+k*34)
        oval(p, 58-k*6, 37, '28203b', INK, 6, -.2)
        brush(arc(p, 54-k*6, 30, .08, 2.96, -.2), 'cc6431', 11)
        brush(arc(p, 53-k*6, 28, .03, 2.57, -.2), 'ffdb62', 4)
    for s in (-1, 1):
        tendril = curve((226+s*29, 108), (219+s*20, -18), (233+s*106, 60), (229+s*137, -21))
        brush(tendril, INK, 10, .31)
        brush(tendril, 'f0ae58', 4, .41)
        limb = curve((237+s*25, 175), (237+s*140, 124), (235+s*178, 220), (256+s*149, 302))
        stream(limb, 53, INK, '5f2836', 'ca6030', 'ffc764')
    head = path((142, 68), (190, 94), (213, 58), (236, 83), (290, 43), (289, 81),
                (318, 51), (302, 147, 267, 142), (238, 188), (179, 146), (145, 145, 142, 68))
    wash(head, (230, 165), (198, 69), '25172b', '8d3930', 'ffb039', edge=INK, w=6)
    paint('2d172a', (164, 99), (223, 118), (296, 76), (268, 139), (239, 182), (198, 141))
    for s in (-1, 1):
        eye = (226+s*50, 113-s*11)
        oval(eye, 29, 18, '178f89', INK, 5, -s*.78-.15)
        oval(eye, 23, 13, 'bbff9e', t=-s*.78-.15)
        oval(eye, 5, 13, '083047', t=.07)
        oval((eye[0]-5, eye[1]-5), 4, 4, HOT)
        glow(eye, 53, '2bffb1', .48)
        swipe('f1a743', 8, (233+s*28, 139), (233+s*9, 150), (237+s*13, 179))
    paint('ed8536', (213, 65), (234, 96), (232, 145), (206, 100), edge=INK, w=3)
    paint(SUN, (215, 75), (228, 99), (228, 129))
    for s in (-1, 1):
        swipe('ffc849', 4, (225+s*41, 93-s*8), (221+s*52, 84-s*11), (218+s*74, 77-s*21))
        swipe('d37035', 5, (235+s*17, 145), (231+s*45, 155), (227+s*68, 125-s*11))
        swipe('ffe378', 3, (235+s*8, 157), (238+s*4, 179), (239-s*6, 187))
    blade(False)
    blade(True)
    flash((251, 222), 47, 'ffd344', -.51)
    flash((412, 92), 24, 'ffd83a', -.8)


def blade(near):
    # Paint both sickles from the hinge out; the far one is foreshortened.
    def at(x, y):
        return (x, y) if near else (495-.98*x, 385-(380-y)*.84-.031*x)

    def shape(*points):
        return [at(x, y) for x, y in path(*points)]

    shell = shape((76, 283), (148, 244, 357, 152, 471, 18), (445, 113, 365, 169),
                  (388, 162), (313, 242, 222, 265), (242, 250), (170, 296), (186, 274),
                  (123, 333), (128, 308), (72, 340), (95, 309), (54, 316))
    wash(shell, at(287, 250), at(245, 193), '732538', 'd6511c', 'ffb316', 'fff49a', edge=INK, w=6)
    edge = shape((78, 285), (226, 205, 356, 159, 468, 22))
    brush(edge, 'ffae15', 22)
    brush(edge, SUN, 14)
    poly(shape((100, 283), (258, 204, 397, 118, 465, 30), (400, 158, 300, 194),
               (344, 157), (281, 214, 130, 278)), HOT if near else 'ffef98')
    for j in range(5):
        x, y = 127+34*j, 275-19*j
        poly(shape((x, y), (x+76, y-40), (x+10, y+6), (x-19, y+33)), 'ffdb4f')
    brush(shape((74, 294), (272, 212, 399, 122, 472, 16)), HOT, 6)
    poly(shape((32, 350), (66, 302), (49, 270), (98, 279), (157, 233), (121, 282),
               (146, 285), (106, 297), (77, 338), (76, 320)), '652230', INK, 5)
    poly(shape((41, 343), (84, 290), (135, 252), (98, 304)), 'e86224')
    oval(at(91, 291), 20, 16, 'a64527', INK, 4, -.6)
    oval(at(91, 291), 13, 10, 'f5ae31', t=-.6)
    oval(at(89, 289), 7, 5, SUN, t=-.6)
    glow(at(353, 141), 123, 'ff9d04', .4)


def crystal():
    backdrop((230, 190), '100f28', '214172', '499cc0')
    # Satellites and long chips echo the main crystal's hexagonal habit.
    for x, y, size, tilt in [(78, 224, 46, .76), (134, 56, 34, -.32), (312, 323, 41, .78),
                             (335, 60, 28, .41), (91, 315, 18, .5), (346, 286, 15, 1.1)]:
        def pt(a, b):
            return local((x, y), a*size, b*size, tilt)
        top, bottom = pt(0, -1), pt(0, 1)
        poly([top, pt(.38, -.31), pt(.3, .55), bottom, pt(-.37, .2)], '2d427b', INK, 4)
        poly([top, pt(.35, -.31), bottom, pt(.05, .11)], '48b8ec')
        poly([top, pt(.35, -.31), pt(.05, .11)], ICE)
        stroke([top, pt(-.37, .2), bottom], '957aff', 2)
    a, b, c, d, e, f = (291, 20), (333, 115), (264, 281), (154, 357), (113, 260), (173, 96)
    k, l, m, n = (202, 126), (278, 127), (212, 259), (145, 249)
    poly([a, b, c, d, e, f], '1c1948', INK, 11)
    for pts, shades in [([a, f, k], 'd6faff 519df7'), ([a, k, l], '357ded 9ffaff 3057be'),
                        ([a, l, b], 'ab70ef 422669'), ([f, e, n, k], '1471aa 55ece3 2779a6'),
                        ([k, n, m, l], '264a94 398bfb 151e66'), ([b, l, m, c], '4c398a 9754ca 251f48'),
                        ([d, n, e], '101442 51c3f9'), ([d, m, n], '8d59ea 292168'),
                        ([d, c, m], '284cbc bd80fb')]:
        wash(pts, pts[0], pts[1], *shades.split(), edge='8eeaff', w=2)
    poly([k, (206, 151), (163, 240)], 'b3fbff')
    poly([l, (207, 225), (200, 188)], '1f529e')
    poly([m, (199, 250), (242, 202)], '6daaff')
    poly([d, (195, 282), (192, 262)], 'd387ff')
    for p, q in [(f, a), (k, a), (n, k), (l, b), (e, n), (m, d), (b, c)]:
        swipe(ICE, 5, p, q)
    # One warm, coherent input and a fan of separate, cool-edged outputs.
    heart = (236, 178)
    for p, q, w, tint in [((-75, 52), heart, 41, 'ffbb41'),
                          (heart, (507, -20), 40, 'ff3244'), (heart, (555, 95), 37, 'ffa320'),
                          (heart, (551, 193), 31, '29f899'), (heart, (545, 299), 42, '00c3ff'),
                          (heart, (468, 427), 47, 'b254ff')]:
        dx, dy = np.subtract(q, p)
        r = np.hypot(dx, dy)
        def side(t, spread):
            return (p[0]+t*dx-dy/r*spread, p[1]+t*dy+dx/r*spread)
        for factor, color in [(1, mix(tint, '27184a', .33)), (.79, tint), (.4, mix(tint, HOT, .52)), (.13, HOT)]:
            width = w*factor
            h = width*(.18 if p == heart else .74)
            poly([side(0, -h), side(1, -width*.58), side(1, width*.58), side(0, h)], color)
        for _ in range(12):
            bias = u(-1, 1)*w
            swipe(rng.choice([tint, mix(tint, HOT, .55)]), u(.6, 3), side(u(.07, .65), bias*.55), side(1, bias))
        glow(side(.46, 0), 100, tint, .5)
    for _ in range(22):
        a = u(0, 2*pi)
        mote(ray(heart, u(54, 176), a), u(3, 12), rng.choice([ICE, 'e0a1ff', '6ee8ff']), a)
    flash((154, 145), 22, 'ffdd4b', .4)
    flash(heart, 72, 'fff28c', .43)
    flash((278, 42), 22, '7be6ff', -.4)


def returning():
    backdrop((208, 185), '171125', '6b293a', 'ed5a26')
    for j in range(36):
        t, radius = u(-pi, pi), u(133, 302)
        brush(arc((236, 188), radius, radius*.67, t, t+u(.3, 1.43), -.48),
              rng.choice(['df5721', 'a43531', 'ff9e28', '742239']), u(1, 8))
    # The returning blade winds behind the shield's far rim, then across its face.
    for i in range(3):
        stream(arc((248, 186), 231-i*14, 128-i*9, 2.7, 5.86, -.49), 23-i*6,
               'ce3b17', 'ff9407', 'ffde47', HOT)
    for j in range(32):
        a = u(0, 2*pi)
        mote(ray((240, 184), u(134, 236), a), u(3, 17), rng.choice(['ff9637', 'ffc335', 'a33a32']), a+1.4)
    center = (214, 168)

    def at(x, y):
        return local(center, x, y, -.24)

    def face(scale, dx=0, dy=0):
        return [at(dx+x*scale, dy+y*scale) for x, y in path((0, -132), (42, -99, 115, -88),
                (122, 39, 83, 87, 0, 148), (-82, 89, -122, 32, -115, -88), (-33, -97, 0, -132))]

    wash(face(1, 18, 8), at(-40, 0), at(133, 40), '3b1621', '773023', 'dd702c', edge=INK, w=7)
    wash(face(1), at(-110, -72), at(68, 107), 'fff799', 'd76b20', '6a2020', 'ffc54a', edge=INK, w=5)
    wash(face(.86), at(-87, 92), at(90, -33), '11112b', '13374b', '328386', edge='3b1628', w=5)
    poly([at(0, -112), at(0, 124), at(-56, 65), at(-84, 12), at(-99, -75)], '152038')
    for s in (-1, 1):
        for i in range(3):
            x, y = 84-10*i, -68+46*i
            wing = [at(s*a, b) for a, b in path((0, 15+i*31), (x-8, y+40, x, y),
                     (x-32, y+29), (x-27, y+11), (21, y+47, 0, -23+i*31))]
            wash(wing, at(s*x, y), at(0, 40), 'fdbb44', 'bb5320', '532133', edge=INK, w=4)
            brush(wing[:43], 'ffca4c', 4)
        for x, y in [(101, -76), (99, -11), (81, 43), (52, 87)]:
            oval(at(s*x, y), 6, 6, '933419', INK, 2)
            oval(at(s*x-1, y-2), 3, 3, SUN)
    poly([at(0, -117), at(32, -15), at(0, 111), at(-33, 0)], 'e5912e', INK, 4)
    poly([at(0, -103), at(0, 98), at(-21, -3)], SUN)
    oval(center, 48, 53, 'f29c33', INK, 6, -.24)
    oval(center, 40, 45, '6d241c', INK, 3, -.24)
    wash(arc(center, 34, 39, t=-.24), at(0, -34), at(0, 36), '9b3115', 'ff8508', 'ffef5e')
    brush(arc(center, 29, 34, 3.37, 5.67, -.24), 'ffdf7b', 6)
    flash(center, 29, 'ffab11', -.24)
    # Broad outside cutting edge, deeply hollowed trailing edge and two hooked tips.
    blade = path((28, 248), (162, 371, 517, 150, 370, 37), (479, 66, 492, 168, 418, 236),
                 (456, 216), (355, 350, 182, 347), (202, 338), (78, 346, 28, 248))
    wash(blade, (158, 240), (192, 350), '95231d', 'ff7d08', 'ffe154', 'fffcaf', edge=INK, w=6)
    paint('ffe44d', (53, 279), (175, 361, 514, 164, 390, 48), (511, 122, 401, 269, 246, 307),
          (280, 289), (145, 343, 53, 279))
    brush(path((37, 266), (165, 416, 581, 163, 382, 42)), HOT, 13)
    brush(path((48, 264), (201, 363, 504, 149, 380, 43)), 'ffb90a', 6)
    for k in range(5):
        swipe('fff78f' if k%2 else 'f47207', 4, (325+k*16, 264-k*13), (478, 211-k*19), (428, 48+k))
    flash((374, 260), 34, 'ffad0c', -.72)
    glow((214, 315), 144, 'ff9e08', .57)


def pine(x, y, size, color):
    p = (x, y)
    q = (x-size*.13, y-size)
    stroke([p, q], color, size*.055)
    for i in range(17):
        side, t = (-1)**i, i/17
        root = (q[0]+size*t*.13, q[1]+size*t*.79)
        w = size*(.035+.32*t)*side*u(.7, 1.3)
        tip = (root[0]+w, root[1]+.1*size)
        poly([root, tip, (tip[0]-w*.39, tip[1]-.08*size), (root[0], root[1]-.13*size)], color)


def escape():
    backdrop((284, 137), '131637', '6c4b85', 'ff9d6e')
    glow((299, 136), 226, 'ffa865', .94)
    oval((286, 135), 62, 62, 'ffda91')
    for i in range(33):
        x, y = u(-140, 385), u(5, 224)
        swipe(rng.choice(['f79e88', 'c87b98', 'ffe2a1'] if abs(x-190)<123 else ['855692', '774182']),
              u(2, 16), (x, y), (x+84, y+11), (x+u(123, 260), y-9))
    for j, (dark, lit) in enumerate([('764f83', 'de8b97'), ('443767', '925783'), ('1e214e', '4b4883')]):
        for x in range(-60, 575, 74):
            y = 158+58*j+u(-51, 32)-abs(x-269)*.23
            poly([(x-139, 386), (x-45, y+71), (x-30, y+62), (x, y), (x+19, y+40),
                  (x+34, y+51), (x+94, y+170), (x+152, 390)], dark)
            poly([(x, y), (x+20, y+40), (x+34, y+51), (x+61, y+121),
                  (x+22, y+69), (x+25, y+92), (x+6, y+41), (x-14, y+67)], lit)
    # The launch point is the crag's bright lip, just below the last pine.
    cliff = [(-20, 64), (61, 118), (93, 119), (112, 165), (172, 172), (212, 192),
             (185, 215), (151, 223), (146, 252), (116, 272), (121, 293), (74, 391), (-15, 395)]
    wash(cliff, (197, 179), (37, 246), '4388b1', '23395d', '151329', edge='0b1022', w=6)
    poly([(12, 114), (97, 164), (163, 176), (207, 192), (121, 189), (98, 183), (76, 190)], '626d9c')
    for i in range(13):
        x = u(2, 174)
        y = 135+x*.35
        poly([(x, y), (x+u(5, 21), y+5), (x-31, y+68), (x-16, y+50), (x-78, y+167)],
             rng.choice(['0e132d', '222649', '335175']))
    for x, y, h in [(9, 113, 146), (51, 129, 97), (76, 145, 83), (107, 173, 56), (152, 177, 23)]:
        pine(x, y, h, '0c1028')
    for i in range(8):
        swipe('9cebff', u(1, 4), (116+i*5, 175+i), (178, 184), (208, 192))
    v.canvas = v.canvas.filter(ImageFilter.GaussianBlur(v.S*.63))
    v.d = ImageDraw.Draw(v.canvas)
    # One continuous hairpin. Keep the entire spectrum parallel to the tangent.
    rush = path((179, 183), (375, 151, 39, 297, 138, 317), (213, 332, 340, 200, 438, 85))
    dx, dy = np.gradient(rush, axis=0).T
    normal = np.stack([-dy, dx], axis=1)/np.hypot(dx, dy)[:, None]
    normal *= np.sin(np.linspace(0, pi, len(rush)))[:, None]**1.3

    def trail(offset):
        return list(rush+normal*offset)

    for i, col in enumerate(['172763', '8149f4', '1d67fc', '1ad6ff', 'adfffe', 'f6ffff', '74f5ff', '2eb3ff']):
        poly(trail(36-i*8)+trail(27-i*8)[::-1], col)
    brush(trail(-8), HOT, 12)
    for _ in range(24):
        a, b = rng.randrange(3, 48), rng.randrange(60, 85)
        brush(trail(u(-48, 52))[a:b], rng.choice(['38c2fc', 'ae86ff', ICE]), u(1, 4), .6, .21)
    # A white comet with torn, wing-like tails, not a rider or a weapon.
    plume = path((460, 54), (446, 137, 346, 218, 250, 251), (337, 191), (284, 211),
                 (375, 162, 400, 105), (341, 144), (395, 81, 460, 54))
    wash(plume, (403, 108), (427, 145), '2965f3', '45ecff', '2458ed', edge='13255f', w=4)
    paint(ICE, (454, 62), (429, 145, 317, 214), (379, 156), (355, 165),
          (408, 128, 429, 90), (393, 108), (423, 74, 454, 62))
    swipe(HOT, 15, (253, 249), (365, 195), (450, 66))
    flash((209, 180), 20, '29cfff', -.15)
    flash((420, 108), 49, '96ffff', -.91)
    glow((173, 285), 151, '07d2ff', .5)
    for _ in range(52):
        p = rng.choice(rush[9:74])
        q = ray(p, u(22, 97), u(0, 2*pi))
        mote(q, u(3, 18), rng.choice(['52faff', 'ba8cff', ICE, '61b5ff']), u(-.93, -.48))
    poly([(264, 385), (347, 347), (369, 349), (410, 309), (456, 294), (490, 231), (514, 229), (519, 392)], '0a1028')
    for x, y, size in [(492, 279, 106), (471, 304, 67), (442, 302, 45), (393, 335, 51), (411, 318, 32), (355, 360, 26)]:
        pine(x, y, size, '0a1028')


if __name__ == '__main__':
    for seed, (name, subject) in enumerate([('DaoGuangGu', mantis), ('FenGuang', crystal),
                                             ('HuiGuang', returning), ('HongDun', escape)], 583):
        if len(sys.argv) > 1 and name not in sys.argv[1:]:
            continue
        rng.seed(seed)
        v.gen = np.random.default_rng(seed)
        subject()
        finish(name)
