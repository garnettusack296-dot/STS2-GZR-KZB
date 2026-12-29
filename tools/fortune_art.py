"""运道 · original offline paintings and combat miniatures.

From the repository root: python -B tools/fortune_art.py [class ...]
Pillow + NumPy, no source images. A power name renders both resolutions.
"""
import sys
from math import atan2, cos, pi, sin, tau

import numpy as np
from PIL import Image, ImageDraw

import vital_art as v
from light_path_art import backdrop, finish, flash, rng, u
from renewal_art import ROOT, dew, mote, paint, path, stream, wash
from vital_art import arc, brush, curve, glow, leaf, local, mix, oval, poly, ray, spark, stroke, swipe


INK = '130f23'
BRONZE = '873635'
GOLD = 'ffac23'
SUN = 'ffec86'
IVORY = 'fffcdc'
ICE = 'ccfff7'


def shape(palette, light, shade, *outline, edge=INK, w=4):
    wash(path(*outline), light, shade, *palette.split(), edge=edge, w=w)


def flecks(line, n, spread, colors, angle, size=12):
    for _ in range(n):
        p = ray(rng.choice(line), u(1, spread), u(0, tau))
        mote(p, u(2, size), rng.choice(colors), angle+u(-.45, .45))


def filament(points, w=8):
    stream(points, w*1.5, 'c54b28', GOLD, SUN, IVORY)


def eye(p, r, angle, iris='19caba', shine=ICE):
    x, y = p
    wash(arc(p, r, .78*r, t=angle), (x, y-r*.6), (x, y+r*.6),
         mix(INK, iris, .29), iris, shine, edge=INK, w=r*.19)
    oval(p, .21*r, .59*r, INK, t=angle*.4)
    oval((x-.3*r, y-.34*r), r*.28, r*.19, IVORY, t=-.24)
    brush(arc(p, r*.86, r*.62, .26, 2.61, angle), shine, .14*r)


def limb(points, size, color, rim):
    """Jointed shell; a bent knee, an armoured shin, then a narrow claw."""
    for i, (a, b) in enumerate(zip(points, points[1:])):
        w = size * .78**i
        t = atan2(b[1]-a[1], b[0]-a[0])
        c = ((a[0]+b[0])/2, (a[1]+b[1])/2)
        left, right = ray(c, w*.36, t-1.57), ray(c, w*.45, t+1.57)
        ps = curve(a, left, b) + curve(b, right, a)
        wash(ps, left, right, rim, color, INK, edge=INK, w=max(2, w*.17))
        swipe(rim, w*.13, a, left, b)
        if i:
            oval(a, w*.31, w*.38, color, INK, 2, t)
            brush(arc(a, w*.27, w*.31, 3.4, 5.5), rim, w*.17)


def metal():
    # Stag beetle catching a discharge between the two tines of its antlers.
    backdrop((298, 137), '14102b', '57366c', 'ea735a')
    for i in range(11):
        p = (u(-110, 245), u(160, 460))
        end = ray(p, u(270, 570), u(-.84, -.5))
        swipe(rng.choice(['322147', '92527e', 'd77959']), u(4, 31), p, end)
    for p in [(80, 30), (469, -30), (528, 231), (447, 346)]:
        line = curve(p, (294, 66), (392, 212), (336, 101))
        filament(line, 5)
        flecks(line, 11, 38, [GOLD, 'e57645'], -.55)
    for leg in [[(180, 212), (79, 154), (16, 172), (-12, 152)],
                [(202, 177), (152, 87), (176, 38), (163, 16)],
                [(236, 199), (323, 237), (375, 228), (401, 261)],
                [(226, 240), (290, 318), (272, 366), (296, 398)]]:
        limb(leg, 35, 'ad5434', SUN)
    # Open wing covers, one in deep purple reflection, one in the direct light.
    shape('ffd777 b45632 552039 1f1436', (130, 196), (167, 307),
          (233, 191), (208, 282, 104, 340, -8, 355), (38, 251, 112, 170, 233, 191))
    for i in range(6):
        swipe('e89049', 3, (219, 200), (145, 293+i*9), (19+i*22, 338-i*12))
    shape('ffe884 f39928 903327 321533', (140, 126), (154, 234),
          (209, 178), (168, 224, 93, 255, 10, 222), (58, 157, 143, 113, 209, 178))
    paint('713039', (22, 221), (115, 217, 174, 160), (179, 176), (111, 240, 22, 221))
    swipe(SUN, 9, (35, 207), (93, 155), (140, 144), (180, 164))
    shape('fff89d ffa51c c44b21 522138', (248, 216), (175, 356),
          (239, 195), (271, 216, 263, 329, 148, 382), (134, 340, 146, 251, 239, 195))
    paint('893227', (152, 368), (198, 328, 210, 275, 214, 222), (226, 257),
          (240, 260), (212, 334, 152, 368))
    swipe(SUN, 10, (160, 351), (152, 297), (205, 234), (235, 219))
    for p in [(139, 185), (103, 199), (203, 269), (185, 308)]:
        oval(p, 14, 9, '5a2633', GOLD, 2, -.6)
        swipe(SUN, 4, p, ray(p, 16, -.65))
    # Mandibles have different silhouettes and converge on the same light.
    shape('ffffad ffa916 b7481d 391532', (261, 54), (290, 143),
          (209, 149), (194, 87, 258, 29, 346, 34), (302, 47, 284, 68), (314, 61),
          (273, 89), (266, 119), (293, 100), (267, 154), (237, 174))
    paint('a64124', (221, 137), (221, 89, 255, 68), (240, 112), (259, 105), (235, 145))
    swipe(IVORY, 6, (218, 113), (233, 63), (277, 40), (331, 36))
    shape('ffffac f6a920 b64221 532035', (335, 154), (368, 216),
          (263, 166), (313, 136), (307, 156), (349, 140), (384, 103), (375, 131),
          (416, 118, 436, 68), (430, 145, 353, 214, 264, 201))
    swipe(SUN, 9, (281, 186), (358, 178), (397, 156), (426, 98))
    paint('8b3628', (299, 199), (364, 182, 378, 165), (358, 188), (330, 198))
    shape('fee65d ce6923 7c3025 281832', (227, 121), (236, 212),
          (183, 158), (212, 122, 240, 112), (256, 137), (285, 144), (301, 189),
          (269, 237, 217, 215), (174, 205, 183, 158))
    paint(INK, (193, 146), (236, 160), (283, 196), (265, 215), (196, 183))
    eye((210, 155), 17, .49)
    eye((269, 190), 19, .44)
    shape('fff8a1 e7841d 77301d', (237, 134), (220, 201), (221, 148), (248, 120),
          (277, 140), (268, 170), (233, 187), (244, 158), w=3)
    shape('ffeb7d e69114 8d3223 381633', (175, 172), (201, 244),
          (157, 208), (154, 180, 185, 150), (194, 201, 250, 219), (221, 248), (183, 225))
    swipe(SUN, 7, (174, 172), (184, 209), (234, 228))
    swipe(IVORY, 4, (231, 146), (248, 130), (265, 140))
    glow((337, 104), 109, GOLD, .8)
    for angle in (.35, 2.25, 4.45):
        filament(arc((336, 104), 35, 25, .12, 2.95, angle), 7)
    flash((336, 104), 48, GOLD, -.42)
    flash((188, 203), 15, GOLD, -.44)


def wood():
    # A twig mantis bends to feed a single drop to the newly-opened blossom.
    backdrop((303, 140), '0b1a29', '1e6252', 'e7dc65')
    for i in range(13):
        x = u(-90, 570)
        swipe(rng.choice(['144047', '234f42', '327356']), u(5, 38),
              (x, 405), (x+u(-118, 36), 180), (x+u(-80, 65), -46))
    glow((328, 113), 217, 'ffe878', .53)
    for i in range(9):
        p = (u(12, 505), u(8, 340))
        leaf(p, ray(p, u(18, 51), -.83), u(5, 22), '1e5843 709842 c2d456', .18)
    for p, q, w in [((-39, 392), (174, 228), 100), ((546, 443), (406, 182), 117),
                    ((31, 414), (336, 302), 115), ((406, 409), (565, 220), 102)]:
        leaf(p, q, w, '0c2330 115044 4f9861', .3)
    for leg in [[(143, 169), (72, 227), (103, 293), (57, 337)],
                [(167, 131), (117, 71), (79, 41), (62, -7)],
                [(228, 119), (201, 202), (298, 176), (323, 197)]]:
        limb(leg, 30, '59953a', 'dded7e')
    shape('c6ea62 439843 185f49 132d39', (134, 113), (162, 219),
          (261, 118), (154, 38, 96, 201, -31, 156), (61, 274, 182, 218, 261, 118))
    for j in range(3):
        leaf((231-j*13, 135+j*7), (4+j*21, 37+j*11), 98-j*21,
             ['154b43 478139 b8e153', '1e6745 78b738 e5f278', '427c35 97cb38 eef785'][j], .15)
    shape('c2e957 3f983d 0e4c40', (187, 153), (213, 188), (143, 181),
          (158, 112, 242, 91), (269, 89), (251, 130), (191, 142, 172, 183))
    # Leaf-shaped raptorial arm, with jagged inner teeth.
    shape('aace43 28774b 103347', (161, 186), (175, 251),
          (193, 128), (164, 226, 141, 253), (195, 230, 231, 173), (201, 189), (223, 124))
    shape('fcf684 92be36 125b47', (205, 211), (219, 252),
          (138, 259), (171, 213, 226, 172, 289, 198), (248, 195, 227, 215),
          (213, 214), (216, 226), (198, 223), (200, 232), (178, 230), (164, 253))
    swipe(SUN, 5, (150, 248), (207, 181), (263, 194))
    for strand in [((252, 105), (185, 25), (284, 23), (286, -24)),
                   ((298, 101), (346, 13), (394, 69), (439, -23))]:
        stream(curve(*strand), 11, INK, '5b9838', SUN)
    for p, q in [((249, 104), (168, 49)), ((281, 99), (246, 22)),
                 ((315, 107), (359, 28))]:
        leaf(p, q, 42, '216341 8cbf3e f4fa7c', .19)
    shape('e7ef84 6aca4c 248448 0d3744', (256, 78), (275, 164),
          (211, 74), (277, 116, 331, 78), (324, 141, 291, 165), (246, 148), (218, 124))
    paint('195945', (226, 105), (278, 131), (324, 105), (293, 161), (262, 149))
    eye((250, 120), 23, .46, 'f29e18', 'fffe96')
    eye((309, 114), 18, -.68, 'f29e18', 'fffe96')
    paint('bbdc49', (260, 96), (282, 103), (303, 94), (282, 145), edge=INK, w=2.5)
    swipe(IVORY, 5, (263, 99), (277, 104), (282, 134))
    swipe(SUN, 4, (272, 152), (289, 164), (298, 146))
    # Petals are bent around the incoming drop, not a circular flower emblem.
    center = (309, 287)
    for i, q in enumerate([(416, 225), (317, 244), (235, 242), (175, 289), (458, 299),
                           (214, 346), (368, 349), (327, 363)]):
        a = atan2(q[1]-287, q[0]-309)
        c = ((309+q[0])/2, (287+q[1])/2)
        left, right = ray(c, 56, a-1.35), ray(c, 60, a+1.77)
        wash(curve(center, left, q) + curve(q, right, center), center, q,
             'fff794', 'ff987e', 'c64262', '712c51', edge='401c38', w=3)
        swipe('fff1c0', 7, center, left, q)
    glow(center, 82, GOLD, .79)
    for _ in range(16):
        oval(ray(center, u(2, 30), u(0, tau)), 3, 5, SUN)
    filament(curve((479, 122), (452, 244), (340, 146), (298, 221)), 5)
    dew((295, 222), 31, True)
    glow((292, 224), 76, '54ffaf', .55)
    flash((279, 207), 17, 'b4ff96')
    flecks(curve((219, 261), (357, 275), (389, 163)), 16, 26, [SUN, 'd1f064'], -1, 6)


def flying_lots():
    backdrop((215, 210), '0d1128', '343567', 'dd6552')
    for _ in range(24):
        x, y = u(-73, 503), u(0, 441)
        swipe(rng.choice(['251e44', '503255', '924457']), u(3, 26),
              (x-122, y+105), (x+103, y-83))
    # Bamboo slivers have red-lacquered ears and filed spear points. No writing.
    def lot(a, b, w, near):
        t = atan2(b[1]-a[1], b[0]-a[0])

        def at(f, y):
            return local((a[0]+f*(b[0]-a[0]), a[1]+f*(b[1]-a[1])), 0, y*w, t)

        trail = curve(at(-.54, 1), at(-.42, 0), at(-.28, 2), at(.06, 0))
        stream(trail, w*.78, '80152f', 'da2432', 'ff8053')
        filament(curve(at(-.6, 1.5), at(-.29, -1.3), at(.35, -.41), at(1.08, 0)), w*.17)
        wash([at(0, -.39), at(.8, -.57), b, at(.81, .58), at(0, .38)],
             at(.35, -.53), at(.35, .55), 'fffeac', 'f4b94b', 'ac5325', '592130', edge=INK, w=4)
        paint('fbcc59', at(.78, -.5), b, at(.74, .07), at(.81, -.23))
        paint('9e4323', at(.74, .07), b, at(.81, .53))
        for i in range(6):
            y = u(-.39, .41)
            swipe('9d562c' if i%2 else SUN, w*.045, at(u(.24, .56), y), at(.83, y*1.12))
        wash([at(-.02, -.39), at(.22, -.46), at(.2, .44), at(-.02, .4)],
             at(.1, -.42), at(.1, .42), 'ff8455', 'e13423', '871831', edge=INK, w=3)
        oval(at(.055, 0), w*.16, w*.16, '4a152c', GOLD, 2)
        for f in (.15, .26, .69):
            stroke([at(f, -.48), at(f, .48)], '713625', w*.06)
            swipe(SUN, w*.045, at(f-.012, -.45), at(f-.014, .3))
        swipe(IVORY, w*.09, at(.22, -.42), at(.81, -.55), b)
        if near:
            flash(at(.78, -.52), 23, GOLD, t)
            flecks(curve(at(.6, -.77), at(1.23, 0)), 17, 49, [GOLD, SUN, 'ff5440'], t)

    lot((42, 241), (237, 26), 27, False)
    lot((100, 286), (496, 211), 35, False)
    lot((63, 239), (325, 14), 18, False)
    # Glimpse of the tilted fortune cylinder in the foreground.
    shape('34122c b52b29 f45a29 74152a', (10, 262), (124, 383),
          (-50, 351), (44, 195), (183, 321), (80, 446), (-44, 411))
    oval((112, 264), 98, 48, '371332', INK, 13, .78)
    brush(arc((112, 264), 95, 46, -.5, 5.3, .78), GOLD, 12)
    for k in range(2):
        brush(arc((60-k*18, 318+k*18), 99, 44, .09, 3.14, .78), 'ffb843', 8)
    filament(curve((62, 240), (132, 167), (301, 218), (504, 31)), 9)
    lot((94, 248), (443, 84), 62, True)
    brush(arc((112, 264), 99, 48, .01, 2.83, .78), '73152a', 15)
    brush(arc((112, 264), 98, 45, .26, 3.36, .78), SUN, 6)
    filament(curve((28, 411), (202, 247), (267, 326), (538, 57)), 8)
    flash((125, 294), 19, GOLD, .59)


def water():
    # Azure whisker fish scooping up a fan of translucent scale-leaves.
    backdrop((212, 165), '0d142e', '164573', '36d2c8')
    for k in range(6):
        p = curve((-28, 120+k*22), (82, 412+k*15), (439, 400+k*15), (520, -79+k*24))
        stream(p, 52, '173367', '226d9c', '46acc9', '96e1dd')
    for i in range(22):
        p = (u(5, 493), u(22, 350))
        r = u(2, 11)
        oval(p, r, r, '185989', '65cdd7', r*.15)
        brush(arc(p, r*.71, r*.71, 3.58, 5.16), ICE, r*.27)
    for i in range(3):
        a = (129+i*77, 125-i*10)
        b = (79+97*i, 46-i*16)
        c = (b[0]+52, b[1]+i*9-18)
        d = (a[0]+41, a[1]-12+i*6)
        wash([a, b, c, d], b, a, 'ffffba', '69dfdf', '196da9', edge='103353', w=3)
        stroke([a, b, c], SUN, 3)
        swipe(ICE, 4, (b[0]+11, b[1]+6), (a[0]+7, a[1]-12))
        filament(curve((126, 182), b, c, (c[0]+6, c[1]-53)), 3)
    # Billowing forked tail and scalloped dorsal fin.
    for q, mid, upper in [((520, 174), (477, 86), (402, 196)),
                          ((459, -27), (423, 98), (301, 12)),
                          ((336, 30), (354, 178), (282, 32))]:
        a = (380, 141)
        wash(curve(a, mid, q)+curve(q, upper, a), a, q, '14619a', '26c3db', 'e1ffe5', edge=INK, w=4)
        for f in (.1, .49, .82):
            swipe(ICE, 3.5, a, (mix(mid, upper, f)), q)
    shape('84fce2 1aadb9 184f88', (205, 84), (257, 187), (145, 149),
          (210, 92, 263, 116), (233, 87), (306, 96, 326, 179), (298, 203))
    for i in range(4):
        swipe(ICE, 3, (207+i*25, 165), (240+i*25, 107+i*5), (200+i*26, 107+i*5))
    shape('42d6d8 1663a3 1c3566 54d6e3 c6ffe8', (214, 132), (225, 296),
          (68, 210), (104, 94, 232, 123, 291, 185), (339, 241, 358, 197, 375, 123),
          (401, 116), (411, 264, 323, 342, 230, 283), (171, 249, 125, 281, 68, 210))
    paint('1771a1', (83, 199), (185, 95, 184, 165), (208, 242), (148, 215), (115, 239))
    swipe('9efaf0', 10, (100, 165), (148, 120), (233, 137), (275, 176))
    swipe(ICE, 7, (78, 216), (158, 287), (228, 213), (288, 293))
    for k in range(3):
        scales = curve((192, 159+k*23), (272, 199+k*14), (307, 304+k*18), (365+k*6, 200+k*18))
        for i in range(3+k%2*2, 42, 6):
            brush(arc(scales[i], 15, 13, -1.14, 1.07, .48-i*.019),
                  ['45cac9', '1682b7', '4cc9cb'][k], 4)
    eye((131, 191), 26, -.21, GOLD, SUN)
    swipe(INK, 6, (70, 211), (91, 216), (104, 208))
    swipe(GOLD, 5, (103, 166), (120, 149), (163, 173))
    stream(curve((176, 157), (218, 200), (201, 217), (161, 236)), 11, INK, GOLD, SUN)
    shape('0b4d8b 29b4d0 a8f9f2', (185, 215), (248, 329),
          (178, 217), (266, 214, 257, 293, 338, 313), (302, 321, 271, 310),
          (282, 332), (215, 326, 186, 269, 178, 217))
    for i in range(4):
        swipe(ICE, 3, (184, 224), (230+i*18, 245), (204+i*28, 322), (302, 318))
    filament(curve((83, 215), (-26, 225), (63, 42), (137, 91)), 6)
    filament(curve((82, 222), (-68, 288), (171, 370), (229, 309)), 8)
    flash((107, 168), 17, 'ffce56', -.21)
    stream(curve((114, 430), (298, 340), (407, 423), (540, 68)), 80,
           '15315d', '157ebb', '28dbd6', ICE)


def flame(a, b, w, outer, mid, core):
    t = atan2(b[1]-a[1], b[0]-a[0])

    def at(f, k):
        return local((a[0]+f*(b[0]-a[0]), a[1]+f*(b[1]-a[1])), 0, k*w, t)

    for s, c in [(1, outer), (.7, mid), (.41, core)]:
        tip = at(s, 0)
        poly(curve(a, at(.28*s, -.65*s), at(.58*s, .21*s), tip)
             + curve(tip, at(.62*s, .57*s), at(.29*s, -.04*s), at(.46*s, .63*s))
             + curve(at(.46*s, .63*s), at(.21*s, .37*s), a), c)


def fire():
    backdrop((259, 181), '200e27', '8a1d30', 'ff8d26')
    for i in range(11):
        x = u(0, 498)
        flame((x, 399), (x+u(3, 102), u(13, 340)), u(63, 129), 'a71625', 'fc4420', 'ff9617')
    for i in range(4):
        flecks(curve((127*i, 379), (133*i+62, 15)), 13, 72, [GOLD, SUN, 'ed4227'], -1.1)
    # A coal-black scorpion. The tail sweeps in a single hooked arc over its back.
    tail = curve((272, 240), (480, 236), (461, 13), (269, 66))
    stroke(tail, INK, 59)
    for i in range(0, 43, 6):
        p = tail[i]
        t = (tail[min(i+1, 42)][1]-tail[max(i-1, 0)][1], tail[min(i+1, 42)][0]-tail[max(i-1, 0)][0])
        ang = atan2(*t)
        r = 45-i*.33
        wash(arc(p, r, r*.87, t=ang), ray(p, r, -1.2), ray(p, r, 1.9),
             'ff8c29', 'b91d22', '47102a', '180f22', edge=INK, w=4)
        brush(arc(p, r*.84, r*.74, -.88, 1.51, ang), 'ff6530', 7)
        brush(arc(p, r*.89, r*.78, -.51, 1.03, ang), SUN, 3)
    shape('ec3c21 7a0f24 1a1026', (236, 43), (233, 105), (287, 46),
          (230, 15, 158, 61, 170, 140), (201, 80, 239, 112), (277, 96))
    swipe(SUN, 6, (178, 112), (192, 46), (254, 49))
    flame((171, 137), (73, 18), 104, 'ed301d', 'ff8419', SUN)
    glow((168, 109), 88, GOLD, .73)
    for j in range(3):
        limb([(269, 210+j*24), (371, 216+32*j), (417, 266+31*j), (488, 274+37*j)],
             47, '9b2032', 'fb6121')
    for j in range(4):
        p = (302-26*j, 222-11*j)
        oval(p, 45, 62, '441127', INK, 5, .33)
        brush(arc(p, 39, 56, -1.2, 1.4, .33), 'ef3620', 10)
        brush(arc(p, 35, 55, -.23, 1.27, .33), GOLD, 4)
    # Near pincer, closing around a furious jet of flame.
    shape('fc6520 ae1027 481029 1f1020', (138, 183), (158, 325),
          (215, 246), (152, 337, 38, 275, 48, 150), (78, 194), (86, 167), (117, 225),
          (154, 247), (126, 196, 134, 159), (162, 188), (166, 165), (215, 207, 215, 246))
    paint('e32522', (64, 199), (121, 291, 205, 247), (185, 281), (120, 293), (73, 247))
    swipe(GOLD, 8, (59, 174), (66, 241), (102, 262), (152, 274))
    flame((123, 237), (24, 62), 84, 'ff2914', 'ff9914', SUN)
    shape('ff5f25 b42022 46102c 211327', (219, 127), (215, 241),
          (158, 183), (224, 103, 294, 163), (263, 216), (206, 253), (196, 224), (174, 244))
    paint(INK, (165, 174), (209, 199), (272, 165), (218, 229), (180, 211))
    for p, a in [((185, 192), .71), ((232, 192), -.57)]:
        oval(p, 20, 9, GOLD, t=a)
        oval(p, 14, 5, IVORY, t=a)
        glow(p, 45, 'ff5910', .61)
    paint('ffb222', (188, 154), (216, 164), (256, 138), (211, 183))
    shape('ffb827 fa3918 8a1224 3a0e29', (236, 238), (288, 368),
          (362, 274), (362, 336, 266, 385, 130, 325), (214, 321), (196, 311),
          (248, 300), (285, 282), (237, 283), (254, 267), (191, 274), (288, 196, 362, 274))
    swipe(SUN, 9, (211, 267), (287, 213), (343, 261))
    swipe('ff7b22', 11, (165, 333), (267, 370), (331, 307), (324, 265))
    filament(curve((-23, 348), (45, 280), (165, 369), (272, 284)), 8)
    flash((266, 290), 24, GOLD, -.23)


def stone(p, r, t, hi='f8c26e', mid='a65132', low='4b2931'):
    hull = [local(p, a*r, b*r, t) for a, b in [(-1, .1), (-.5, -.7), (.45, -.86),
                                             (.95, -.2), (.48, .53), (-.13, .8)]]
    poly(hull, low, INK, max(1, r*.08))
    top = local(p, -.17*r, -.12*r, t)
    poly([*hull[:3], top], hi)
    poly([hull[2], hull[3], hull[4], top], mid)
    swipe(SUN, r*.065, hull[0], top, hull[2])


def earth():
    # An armoured cricket vaults across a freshly split ridge.
    backdrop((297, 144), '172338', '667366', 'ffe1a2')
    for k in range(3):
        ridge = [(x, 214+k*52+u(-32, 18)-abs(x-283)*.35) for x in range(-30, 557, 37)]
        poly([(-30, 430), *ridge, (557, 430)], ['49565a', '373c45', '27263b'][k])
    for k in range(5):
        p = (42+k*63, 364+k*9)
        stone(p, 103, -.12+k*.18, 'bc7e42', '733833', '211d32')
    for _ in range(26):
        p = (u(4, 312), u(219, 386))
        stone(p, u(4, 21), u(-2, 3))
    for i in range(4):
        filament(curve((-80, 381+i*16), (93, 277+i*14), (211, 296+i*9), (289, 172)), 7-i)
    for leg in [[(256, 180), (362, 213), (389, 248), (419, 238)],
                [(321, 150), (385, 194), (440, 182), (462, 193)],
                [(211, 155), (121, 79), (67, 268), (36, 264)]]:
        limb(leg, 52, '92562e', 'ffca63')
    for i in range(6):
        p = (113+34*i, 229-17*i)
        r = 38+5*i
        wash(arc(p, r*.74, r, t=-.33), ray(p, -r, 1.2), ray(p, r, 1.2),
             'fed07b', 'ab5726', '5b3032', '261e31', edge=INK, w=4)
        brush(arc(p, r*.62, r*.89, .22, 2.5, -.32), GOLD, 6)
    # Stone flanks and a folded hind femur, lined with jade in the fissures.
    shape('f8cc7d b35b27 642f2b', (197, 123), (246, 201),
          (52, 254), (109, 151, 222, 104, 305, 112), (285, 174), (174, 219), (120, 217))
    for i in range(3):
        stone((226-i*55, 148+i*25), 52-i*6, -.47)
    limb([(233, 184), (166, 81), (150, 294), (91, 327)], 68, 'a7562d', 'ffcc68')
    shape('fff18b e9973c 8a3d27 4e2831', (227, 104), (175, 155),
          (261, 191), (228, 128, 172, 59), (144, 88), (156, 142), (216, 202), (242, 208))
    paint('60312f', (162, 102), (182, 94), (220, 165), (188, 144))
    swipe(SUN, 5, (157, 91), (168, 69), (216, 121), (246, 173))
    for k in range(4):
        paint('c27841', (156, 165+k*30), (125, 143+k*30), (147, 184+k*30), edge=INK, w=2)
    for tip in [(458, 15), (526, 77)]:
        stream(curve((321, 114), (354, 21), (422, 70), tip), 11, INK, 'd38434', SUN)
    shape('ffdb83 d8842c 934428 441f2f', (321, 78), (354, 169),
          (272, 127), (295, 80), (356, 67), (395, 103), (382, 139), (350, 175), (301, 166))
    paint('713631', (290, 113), (353, 94), (386, 120), (362, 137), (340, 163), (304, 152))
    paint('e99736', (368, 123), (390, 130), (344, 173), (361, 136), edge=INK, w=3)
    eye((336, 123), 27, -.29, '22d5b4')
    paint('ffe385', (268, 107), (292, 68), (355, 58), (385, 80), (337, 84), (300, 113), edge=INK, w=3)
    swipe(ICE, 5, (288, 98), (307, 74), (349, 73))
    limb([(281, 171), (335, 218), (415, 193), (430, 205)], 44, 'b36b31', SUN)
    filament(curve((56, 348), (132, 244), (323, 311), (489, 103)), 6)
    flash((140, 300), 31, GOLD, -.31)
    flash((313, 99), 13, 'eaff95')


def dodge():
    # The arrow shears off a hair ribbon. Only its shadow reaches the face.
    backdrop((233, 131), '101632', '226277', 'afe3c4')
    oval((289, 144), 110, 110, 'b1ddbf')
    glow((290, 148), 214, 'fff3ad', .5)
    for i in range(9):
        x = u(362, 610) if i%2 else u(-146, 85)
        swipe('174252', u(14, 31), (x, 435), (x+74, -112))
        for _ in range(4):
            p = (x+32, u(24, 370))
            swipe('173850', 13, p, ray(p, 45, 3.8), ray(p, 85, u(2.4, 4.6)))
    for p in [(262, 281), (334, 261), (376, 342)]:
        stream(curve(p, ray(p, 360, -.23)), 9, '1d2646', 'ff6239', SUN)
    for k in range(8):
        ribbon = curve((186, 152), (64, 199+k*12), (94, 100+k*8), (-55, 209+k*19))
        stream(ribbon, u(15, 55), INK, '202241', '255371')
    # Indigo robes fan out behind the forward shoulder.
    shape('286985 1a364e 1c1630', (256, 227), (215, 383),
          (160, 215), (136, 279, 55, 278, -58, 238), (20, 309, 110, 308),
          (66, 323, 17, 315), (114, 422), (438, 430), (356, 272, 241, 201), (202, 209))
    paint('15233f', (36, 350), (113, 278, 211, 242), (145, 360), (269, 303), (303, 419))
    swipe('378c92', 20, (77, 300), (181, 311), (180, 237), (233, 225))
    paint('2b777f', (181, 413), (233, 348, 235, 302), (254, 344), (230, 403))
    shape('ffe0a5 eba973 95413c 45223b', (248, 130), (177, 211),
          (132, 163), (191, 111), (228, 113), (238, 130), (265, 134), (259, 144),
          (269, 153), (265, 159), (277, 173), (254, 191, 225, 193), (244, 224), (203, 251),
          (171, 214), (183, 185))
    paint('aa5542', (161, 159), (210, 150), (210, 184), (248, 190), (215, 201), (222, 218))
    swipe('66233a', 3, (245, 162), (256, 159), (269, 153))
    paint(IVORY, (205, 144), (226, 129), (234, 138), (223, 146))
    oval((223, 136), 5, 6, INK)
    swipe(INK, 5, (198, 145), (218, 129), (232, 131))
    swipe(INK, 7, (188, 142), (206, 123), (228, 128))
    paint(INK, (65, 172), (111, 151, 108, 107, 188, 97), (215, 84, 239, 114),
          (192, 118, 182, 161), (172, 139), (168, 169, 207, 201), (177, 197),
          (132, 159, 101, 206), (119, 170))
    swipe('38506c', 14, (94, 163), (147, 106), (184, 97), (217, 106))
    swipe('508785', 4, (131, 156), (148, 119), (164, 114))
    swipe(INK, 6, (212, 109), (182, 153), (213, 171), (239, 179))
    oval((109, 128), 34, 32, INK)
    brush(arc((109, 128), 26, 24, 2.71, 5.19), '405775', 9)
    stroke([(116, 154), (137, 122)], GOLD, 7)
    # The torn free end flips over in the slipstream above the arrow.
    stream(curve((131, 134), (83, 97), (38, 148), (-39, 97)), 34, '8c1935', 'ff4130', GOLD)
    stream(curve((126, 78), (69, 20), (48, 95), (-22, 19)), 30, 'ae2432', 'ff562e', GOLD)
    shape('f1c56d 319794 183454', (253, 200), (241, 264),
          (124, 187), (195, 214, 253, 203), (308, 244), (235, 248, 214, 278), (166, 254))
    swipe(SUN, 6, (146, 204), (208, 231), (253, 211), (303, 240))
    shape('4cb8b4 155878 1c2646', (229, 258), (213, 331), (305, 246), (261, 303),
          (213, 315, 148, 350), (197, 258, 226, 253))
    swipe(ICE, 7, (196, 288), (238, 235), (302, 249))
    filament(curve((51, 397), (133, 262), (300, 375), (505, 94)), 8)
    # Black iron broadhead with a scarlet shock line and binding.
    stroke([(152, 90), (520, 5)], INK, 20)
    stroke([(152, 90), (520, 5)], 'a73a2a', 10)
    swipe('ffcb62', 4, (147, 94), (515, 9))
    paint('41243d', (56, 112), (164, 53), (146, 81), (196, 92), (153, 116),
          (160, 101), edge=INK, w=4)
    paint('97b3bc', (56, 112), (164, 53), (130, 90))
    paint('ffe79b', (56, 112), (146, 86), (177, 92))
    for i in range(5):
        stroke([(184+8*i, 69-2*i), (195+8*i, 94-2*i)], 'eb613b', 5)
    stream(curve((54, 114), (169, 122), (372, 54), (539, 26)), 11, 'eb3328', GOLD, SUN)
    flash((213, 96), 22, GOLD, -.33)
    flecks(curve((149, 98), (350, 68)), 18, 43, [GOLD, 'f23738', INK], -.31)


def spirit(p, scale, t):
    """A brush of gold becomes a fish, the same omen seen in 察运."""
    def at(x, y):
        return local(p, x*scale, y*scale, t)

    for tip, bow, inner in [((182, -115), (168, -29), (125, -52)),
                            ((211, -39), (181, -41), (185, 20)),
                            ((103, -97), (29, -59), (92, -43))]:
        a = at(139, -24) if tip[0] > 140 else at(49, -32)
        wash(curve(a, at(*bow), at(*tip)) + curve(at(*tip), at(*inner), a),
             a, at(*tip), 'ed6a19', GOLD, SUN, edge=SUN, w=2*scale)
        swipe(IVORY, 3*scale, a, at(*inner), at(*tip))
    body = curve(p, at(42, -74), at(114, -4), at(148, -34))
    body += curve(at(148, -34), at(106, 20), at(18, 35), p)
    wash(body, at(38, -29), at(47, 26), SUN, 'ffa20c', 'dc551d', GOLD, edge=SUN, w=3*scale)
    for i in range(3):
        swipe('ffe976', 3*scale, at(61, -20+i*8), at(91, -28+i*12), at(78, -4+i*7))
    swipe(IVORY, 4*scale, p, at(29, -41), at(77, -34))
    swipe(SUN, 5*scale, at(34, 5), at(61, 41), at(98, 23))
    oval(at(26, -9), 6*scale, 6*scale, '813225', SUN, 2*scale)
    oval(at(24, -11), 2*scale, 2*scale, IVORY)
    glow(at(56, -1), 91*scale, GOLD, .45)


def gather():
    backdrop((249, 159), '140f29', '572557', 'f47b3b')
    for i in range(8):
        p = curve((u(-90, 28), u(0, 444)), (95, 84), (142, 32), (258, 114))
        brush(p, rng.choice(['331534', '5b285f', '8e3962']), u(12, 57), .7, .26)
    for p in [(-20, 54), (176, -30), (479, -34), (528, 208)]:
        tail = curve(p, (311, 111), (376, 169), (225, 179))
        filament(tail, 6)
        flecks(tail, 12, 44, [GOLD, SUN, 'ec6d32'], .3)
    # Far fingers, lit on the inner edges by the omen settling in the palm.
    for x, y in [(160, 131), (119, 121), (83, 141)]:
        shape('ffdf87 f79650 a33d45 5d2041', (x+32, y+14), (x-11, y+55),
              (x+139, y+127), (x+24, y+73), (x-6, y+18),
              (x-14, y-15, x+16, y-6, x+28, y+19), (x+53, y+47), (x+142, y+73))
        swipe(SUN, 4, (x, y), (x+21, y+1), (x+30, y+25))
    paint('ed9650', (116, 220), (197, 177), (272, 190), (309, 229), (175, 259))
    shape('ffe597 ffaf53 d05540 632244 3d1632', (215, 190), (154, 286),
          (424, 313), (339, 242), (347, 200, 373, 177), (377, 152, 337, 152, 316, 183),
          (289, 216), (226, 201, 149, 221), (105, 206), (64, 177),
          (28, 177, 45, 205, 83, 230), (142, 268), (179, 273), (212, 310), (274, 323),
          (344, 395))
    paint('fab05d', (137, 226), (192, 189), (274, 195), (301, 222), (217, 253))
    paint('b9493b', (109, 230), (149, 244), (225, 244, 261, 287), (184, 258), (150, 260))
    paint('92323d', (240, 294), (291, 298), (342, 253), (344, 304), (312, 331))
    swipe('ffcf6b', 9, (48, 187), (92, 202), (109, 235), (188, 222))
    swipe('ae4234', 6, (128, 217), (131, 232), (121, 235))
    swipe('da663b', 7, (240, 228), (295, 236), (287, 274))
    swipe(SUN, 9, (262, 257), (314, 234), (314, 175), (364, 162))
    shape('537a91 333469 22163e', (367, 270), (430, 403),
          (259, 330), (321, 320, 375, 236), (515, 284), (536, 447), (318, 427))
    stroke(path((276, 349), (368, 312, 386, 243)), BRONZE, 20)
    stroke(path((276, 349), (368, 312, 386, 243)), GOLD, 12)
    swipe(IVORY, 5, (279, 344), (369, 308), (384, 247))
    for i in range(3):
        swipe('65477a', 16, (385-i*24, 279+i*27), (415, 314+i*20), (526-i*17, 312+i*53))
    glow((216, 178), 165, 'ff9426', .62)
    spirit((196, 173), 1.18, -.26)
    filament(curve((458, 11), (525, 332), (-29, 309), (214, 172)), 8)
    filament(curve((521, 124), (393, 376), (42, 309), (-21, 174)), 4)
    flash((222, 192), 32, GOLD, -.16)


def scatter():
    # A lacquer fan casts three fish in different directions.
    backdrop((209, 235), '220f2b', '8c2347', 'ff7436')
    for i in range(16):
        p = (u(-74, 268), u(139, 381))
        brush(curve(p, (144, 94), (358, 16), (546, u(20, 221))),
              rng.choice(['722042', '421736', 'b72849']), u(9, 57), .71, .21)
    for a, b, c in [((121, 246), (-11, 12), (304, 43)), ((220, 232), (185, 13), (428, 117)),
                    ((249, 280), (373, 133), (498, 248))]:
        line = curve(a, b, c)
        filament(line, 13)
        flecks(line, 19, 43, [GOLD, SUN, 'ff8167'], -.66)
    spirit((262, 53), .75, 2.88)
    spirit((420, 110), 1.08, 2.81)
    spirit((474, 241), .74, 3.03)
    pivot = (154, 345)
    # Alternating planes of folded scarlet paper, a strip of gold at the rim.
    for k in range(12):
        a = -2.24+.184*k
        b = a+.184
        p, q = ray(pivot, 221, a), ray(pivot, 221, b)
        r, s = ray(pivot, 86, b), ray(pivot, 86, a)
        wash([p, q, r, s], p, q, *(['ff6634', 'b12235'] if k%2 else ['821435', 'd8382f']),
             edge='66132c', w=2)
        poly([p, q, ray(pivot, 202, b), ray(pivot, 202, a)], GOLD if k%2 else 'd87529')
        stroke([pivot, s], INK, 12)
        stroke([pivot, s], 'ac5630', 7)
        swipe('f88749', 3, p, s)
        if not k%2:
            spark(ray(pivot, 158, a+.08), 11, SUN, a)
    for a in [-2.24, -.032]:
        stroke([pivot, ray(pivot, 240, a)], INK, 18)
        stroke([pivot, ray(pivot, 240, a)], '9d4829', 11)
        swipe(SUN, 4, pivot, ray(pivot, 240, a))
    oval(pivot, 18, 18, GOLD, INK, 4)
    oval(pivot, 9, 9, '5d1f35', SUN, 2)
    filament(curve((-24, 116), (137, 342), (367, 310), (531, 68)), 8)
    flash((257, 161), 27, GOLD, -.47)


def ward():
    backdrop((219, 149), '0b1228', '523251', 'f15530')
    for i in range(29):
        p = (u(-127, 516), u(-48, 360))
        swipe(rng.choice(['a43240', '582444', '983941']), u(2, 16), p, ray(p, u(95, 230), .92))
    for x, y in [(60, 176), (148, 119), (237, 115), (353, 127), (463, 163)]:
        p = (x, y)
        stream(curve(ray(p, 283, 4.03), p), 36, 'b71d2c', 'ff441a', GOLD, SUN)
        stone(p, 15, .97, 'fff5b0', 'ff8d11', 'a61f29')
    # A solitary figure stands in the blue shadow under an oil-paper umbrella.
    paint(INK, (93, 409), (120, 340, 223, 303), (212, 266, 226, 235),
          (209, 195, 253, 197, 249, 226), (290, 224, 280, 288),
          (267, 306), (358, 318, 374, 434))
    swipe('348794', 8, (120, 385), (149, 344), (218, 322), (233, 295))
    swipe('287692', 18, (216, 324), (254, 383), (290, 315))
    swipe('14506c', 6, (250, 234), (274, 244), (279, 286))
    stream(curve((241, 235), (192, 244), (185, 312), (85, 267)), 15, '8c2034', 'fc4333', GOLD)
    stroke([(198, 66), (354, 400)], INK, 22)
    stroke([(198, 66), (354, 400)], 'b3602d', 12)
    swipe('ffdc77', 5, (199, 68), (354, 400))
    cap = (219, 113)
    # Underside and bamboo ribs, partly hidden behind the tilted leading edge.
    oval((261, 207), 227, 44, '13243a', INK, 6, -.36)
    for i in range(11):
        q = local((261, 207), 219*cos(i*pi/10), 42*sin(i*pi/10), -.36)
        stroke([cap, q], '28717b', 4)
    edge = [(46, 288), (91, 232), (162, 199), (253, 167), (356, 143), (421, 136), (475, 127)]
    for i, (p, q) in enumerate(zip(edge, edge[1:])):
        wash([cap, p, q], cap, p, 'fff179', '2ac8c9', '177090', '173355', edge=INK, w=4)
        swipe(ICE, 4, (221, 116), p)
        stroke([p, q], '80f6e3', 4)
    for i in range(3):
        strand = curve((-28, 395-i*19), (59, 111-i*11), (243, 55-i*9), (549, 149-i*13))
        filament(strand, 13-i*4)
    paint('ffeaa2', (219, 115), (168, 146), (192, 146), (119, 201), (176, 150),
          (154, 149), (182, 129))
    paint(SUN, (219, 115), (277, 127), (259, 138), (365, 143), (272, 134), (289, 125))
    flash((217, 108), 51, GOLD, -.38)
    for p in [(154, 136), (225, 105), (354, 105)]:
        flecks(curve(p, ray(p, 49, -1.33)), 13, 49, [GOLD, SUN, 'f7471d'], -1.17)
    filament(curve((361, 416), (479, 352), (393, 195), (548, 146)), 5)


def cloud(p, r, t, dark, mid, rim):
    a = np.linspace(0, 8.4, 132)
    scroll = [local(p, r*i*.14*cos(i), r*i*.115*sin(i), t) for i in a]
    oval(p, r, r*.82, dark, t=t)
    brush(scroll, mid, r*.56, .68, .15)
    brush(scroll, rim, r*.1, .64, .19)


def shatter():
    # A foreshortened iron gauntlet drives through a bank of auspicious clouds.
    backdrop((301, 135), '161029', '624276', 'ffa843')
    bank = [(29, 93, 104), (154, 46, 78), (271, -31, 104), (430, 62, 103),
            (482, 188, 91), (398, 301, 112), (307, 352, 84)]
    for x, y, r in bank:
        cloud((x, y), r, u(-2, 2), '341c49', '713961', 'c37789')
    for i in range(17):
        t = u(-pi, pi)
        a = (296, 146)
        q = ray(a, u(123, 315), t)
        c = ray(a, 80, t+.13)
        d = ray(a, 116, t-.04)
        poly([a, c, q, d], rng.choice(['ffb422', 'fb7933', 'f74536', SUN]))
        flecks(curve(d, q), 4, 33, [GOLD, SUN, '361936'], t, 17)
    flash((297, 143), 107, GOLD, -.57)
    # Scaled bracer and rolled cuff.
    shape('e38448 8e2432 431632 1c1831', (53, 248), (172, 391), (-40, 324),
          (161, 183), (291, 306), (156, 455), (-70, 418))
    for i in range(4):
        a, b = (103-i*35, 218+i*26), (237-i*36, 328+i*35)
        paint('631632', a, (a[0]+60, a[1]+82), b, (a[0]+34, a[1]+115), edge=INK, w=4)
        swipe('ee5736', 8, a, (a[0]+61, a[1]+89), b)
    shape('aa8f87 4b4055 271835', (203, 136), (275, 272), (119, 203), (123, 141), (204, 111),
          (298, 125), (353, 206), (305, 257), (221, 293), (157, 254))
    # Receding row of knuckles; each bent finger has a distinct lit facet.
    for i in range(3, -1, -1):
        x, y = 176+i*35, 95+i*24
        shape('ffdc8b c07a51 764154 37213b', (x+42, y-3), (x+1, y+72),
              (x-15, y+19), (x+18, y-4), (x+52, y+1), (x+80, y+28), (x+72, y+52),
              (x+41, y+81), (x+14, y+74), (x-12, y+47))
        paint('773749', (x+21, y+47), (x+62, y+22), (x+40, y+65), (x+12, y+70))
        swipe(SUN, 6, (x+3, y+11), (x+30, y-15), (x+68, y+20))
        swipe('281b36', 5, (x+5, y+38), (x+29, y+39), (x+50, y+13))
    shape('ffc65c b35843 583047 37213e', (177, 119), (164, 214), (118, 188), (143, 115),
          (197, 98), (240, 132), (220, 165), (188, 147), (190, 187), (159, 223))
    swipe(SUN, 7, (134, 148), (152, 108), (200, 99), (224, 129))
    shape('ffdb7e d97729 7d2633', (117, 221), (232, 302),
          (103, 181), (152, 229, 256, 277), (238, 321), (128, 287, 84, 213))
    swipe(IVORY, 6, (102, 207), (151, 265), (248, 291))
    filament(curve((-56, 285), (142, 338), (316, 356), (546, 54)), 8)
    cloud((11, 370), 93, -.65, '251335', '652555', 'c36d74')
    flash((267, 119), 32, GOLD, -.24)


def stride():
    # Each footfall of the winged hare sends a fresh shock wave across the valley.
    backdrop((269, 180), '071c30', '16675f', 'c3d259')
    for j in range(3):
        peaks = [(x, 256+50*j-u(17, 85)-abs(232-x)*.26) for x in range(-20, 550, 36)]
        poly([(-26, 402), *peaks, (551, 402)], ['245656', '173c44', '101f32'][j])
    for i in range(12):
        x, y = u(-123, 393), u(64, 332)
        swipe(rng.choice(['24585b', '338f76', '9db74b']), u(4, 19), (x-90, y+7), (x+117, y-23))
    for j in range(3):
        p = arc((333, 285), 86+j*87, 22+j*13, -.66, 4.82, -.14)
        stream(p, 17-j*2, 'e3521c', GOLD, SUN, IVORY)
        flecks(p, 11, 22, [GOLD, 'ff4923', SUN], -.32)
    for i in range(3):
        flame((156, 152), (-43, 10+i*91), 107, 'c32e25', 'ff7621', 'ffdf4c')
    # Far legs first, then a long arcing back.
    shape('f39334 c34530 641d36', (177, 153), (109, 234),
          (176, 174), (118, 221), (53, 244), (37, 236, 43, 221), (107, 191),
          (151, 118), (209, 134))
    shape('fff2ba e38944 a34132', (306, 191), (380, 235),
          (247, 193), (318, 168), (382, 198), (429, 191), (456, 208, 415, 218),
          (380, 225), (337, 205), (289, 221))
    shape('ffb935 ef5a21 bb3032 4e203a', (203, 95), (190, 221),
          (122, 165), (114, 97, 188, 76, 240, 101), (295, 121, 296, 149), (341, 185),
          (325, 252, 259, 213), (219, 185, 182, 197), (109, 215), (60, 209),
          (8, 221, 23, 193, 52, 190), (97, 188))
    paint('ffb344', (37, 194), (89, 190), (140, 153), (184, 124), (207, 141), (157, 170), (92, 202))
    swipe(SUN, 8, (130, 148), (122, 102), (173, 90), (215, 98))
    shape('fffdd5 f8c174 e76538', (267, 172), (307, 245),
          (215, 177), (269, 154, 325, 172), (312, 218), (357, 258),
          (361, 283, 334, 280), (282, 227), (253, 212))
    # Feather-shaped hind wings and flame-marked ears pulled back by the wind.
    for i in range(3):
        q = (31+i*33, 14+i*47)
        a = (248-i*8, 156+i*10)
        wash(curve(a, (158, 30+i*31), q) + curve(q, (98, 128+i*31), a), q, a,
             'fff7ac', 'ffe8aa', 'f89b44', edge=INK, w=3.5)
        swipe('bf4b2a', 5, q, (126, 88+i*36), a)
        swipe(IVORY, 4, q, (146, 50+i*27), a)
    for p, q, left, right in [((340, 143), (269, 5), (301, 20), (378, 23)),
                              ((320, 155), (153, 15), (259, 29), (187, 103))]:
        wash(curve(p, left, q) + curve(q, right, p), q, p,
             'ffd765', 'ff672e', 'ed3920', 'b42633', edge=INK, w=4)
        swipe('812039', 12, p, left, q)
        swipe(SUN, 6, p, right, q)
    shape('ffeb93 ff9027 e9481e 9e2831', (339, 101), (316, 197),
          (280, 128), (351, 83, 398, 134, 409, 166), (419, 191, 374, 202),
          (345, 201), (309, 223), (312, 200), (259, 201), (280, 176), (247, 167), (285, 150))
    paint('fff2c3', (407, 167), (373, 168, 344, 191), (294, 182), (314, 192), (287, 196),
          (348, 197), (399, 195), (413, 179))
    eye((350, 150), 20, .36, 'cb2933', 'ffc32e')
    paint(INK, (397, 168), (415, 165), (410, 178), (402, 179))
    swipe(IVORY, 6, (327, 127), (350, 126), (372, 142))
    swipe(INK, 3, (390, 187), (398, 193), (406, 176))
    filament(curve((-14, 292), (116, 221), (246, 326), (333, 279)), 6)
    flash((347, 279), 39, GOLD, -.13)
    for p in [(232, 315), (442, 297), (415, 345), (91, 362), (469, 264)]:
        stone(p, u(6, 15), u(-1, 1), 'eacc70', '805435', '262337')


def season():
    # Sun and moon occupy opposite wings of an hourglass moth. Tilt the entire
    # thorax, but let the last few grains drop vertically onto the dawn horizon.
    backdrop((251, 247), '100e2b', '473074', 'ff7959')
    for i in range(5):
        y = 272+i*23
        line = curve((-12, y-24), (125, y+36), (362, y+36), (523, y-69))
        stream(line, 60, '301644', '763066', 'db5364', 'ff9869')
    for i in range(17):
        p = (u(14, 484), u(9, 282))
        spark(p, u(2, 7), 'ffe7b5', .13)
    oval((247, 351), 65, 65, 'ffd16a')
    glow((247, 351), 112, 'ffac37', .71)
    for i in range(6):
        swipe('81264b', 4+i, (114-i*19, 327+i*13), (257, 339+i*13), (413+i*23, 321+i*13))
    # Unequal wing spans and scalloped edges.
    for s, tip, tint, shadow in [(-1, (11, 28), 'ca64bf', '38235f'), (1, (451, 11), '39c6d4', '19306b')]:
        root = (269+12*s, 144)
        wing = path(root, (266+111*s, 46, *tip), (260+216*s, 99, 266+174*s, 147),
                    (264+187*s, 151), (263+146*s, 187, 268+104*s, 182),
                    (263+206*s, 238, 245+130*s, 291), (251+116*s, 266),
                    (249+72*s, 300, 240+123*s, 353), (262+40*s, 317, 239+13*s, 205))
        wash(wing, tip, (249, 242), SUN, tint, shadow, '1c1437', edge=INK, w=5)
        for j in range(3):
            pt = (262+(180-j*27)*s, 61+j*45)
            swipe(shadow, 5, root, (250+s*102, 93+j*37), pt)
        swipe(SUN, 6, root, (270+113*s, 53), tip)
        swipe(tint, 18, root, (258+168*s, 222), (259+116*s, 265))
        swipe('ffbd5e', 4, root, (250+s*100, 237), (250+68*s, 291), (245+119*s, 345))
        for j in range(4):
            p = (246+s*(67+18*j), 249-17*j)
            oval(p, 5+j, 8+j, SUN if j == 2 else tint, INK, 2, -.7*s)
    # Waning moon at left; a radiant sun at right.
    oval((130, 116), 41, 41, 'ffe9ad', INK, 4)
    oval((143, 106), 36, 36, '63347e')
    spark((149, 102), 19, IVORY, .21)
    for i in range(10):
        a = i*tau/10
        swipe(SUN, 6, ray((369, 101), 30, a), ray((369, 101), 54, a))
    oval((369, 101), 32, 32, 'ff9927', INK, 4)
    oval((369, 101), 23, 23, SUN)
    glow((365, 103), 83, GOLD, .6)
    for s in [-1, 1]:
        stream(curve((274+s*17, 115), (277+s*12, 34), (288+s*93, 72), (277+s*87, 8)),
               13, INK, 'b67b56', SUN)
    oval((271, 116), 35, 29, '332044', INK, 4)
    for s in (-1, 1):
        eye((273+19*s, 109+3*s), 12, -.5*s, '5bc7ea')
    shape('c1ffff 4688b8 211e4f 503576', (281, 139), (246, 268),
          (219, 125), (322, 146), (308, 193, 271, 200), (300, 238, 286, 289),
          (187, 265), (199, 214, 245, 194), (215, 169, 219, 125))
    paint('ffb226', (231, 156), (303, 170), (254, 187, 259, 200), (239, 258),
          (277, 277), (203, 258), (241, 244), (255, 197))
    swipe(IVORY, 5, (227, 132), (222, 170), (249, 190))
    swipe(ICE, 5, (273, 209), (289, 242), (280, 279))
    for a, b in [((216, 125), (324, 147)), ((183, 263), (290, 289))]:
        stroke([a, b], INK, 19)
        stroke([a, b], GOLD, 10)
        swipe(SUN, 6, a, b)
    for i in range(6):
        oval((239+i*.5, 218+i*8), 2, 3, SUN)
    flash((256, 197), 26, 'ffcd44', .23)
    filament(curve((-20, 270), (159, 371), (453, 322), (535, 154)), 5)


def antlers():
    for s in (-1, 1):
        def at(x, y):
            return 44+s*x, y

        horn = curve(at(7, 56), at(45, 42), at(22, 9), at(15, 6))
        horn += curve(at(15, 6), at(51, 19), at(42, 62), at(6, 77))
        wash(horn, at(33, 11), at(23, 71), SUN, GOLD, 'e65d1d', edge=INK, w=4.5)
        swipe(IVORY, 4, at(25, 16), at(50, 43), at(8, 69))
        paint(GOLD, at(30, 43), at(18, 36), at(24, 54), edge=INK, w=2.6)
    paint(GOLD, (44, 39), (62, 61), (44, 83), (26, 61), edge=INK, w=4)
    paint('fffaac', (44, 43), (44, 75), (31, 61))
    paint('ffda30', (44, 4), (51, 22), (67, 26), (51, 32), (44, 49),
          (38, 32), (21, 26), (38, 22), edge=INK, w=3)
    spark((44, 27), 15, IVORY, pi/2)


def sprout():
    shape('dbff55 78cd2a 117441', (12, 22), (46, 63), (46, 59),
          (13, 61, 8, 39, 4, 16), (39, 16, 52, 35, 46, 59))
    swipe('f2ffbb', 5, (9, 21), (25, 27), (43, 54))
    shape('e9ff86 82d921 178b4c', (75, 10), (44, 61), (42, 58),
          (34, 18, 61, 16, 81, 5), (82, 37, 78, 54, 42, 58))
    swipe(IVORY, 5, (46, 53), (53, 28), (76, 14))
    shape('e1ffff 35e7ce 057897', (39, 37), (54, 81), (45, 32),
          (52, 46, 67, 47, 65, 65), (64, 87, 25, 89, 24, 65), (23, 51, 40, 42, 45, 32))
    oval((38, 58), 5, 8, IVORY, t=.53)
    swipe(ICE, 4, (36, 75), (57, 82), (61, 60))


def tide():
    shape('b7ffff 42d8ff 1273dd 163880', (47, 5), (40, 81), (6, 67),
          (45, 69, 49, 36, 20, 44), (21, 25, 53, 18, 64, 36),
          (54, 15, 35, 18, 29, 12), (58, -2, 89, 26, 78, 54),
          (71, 78, 36, 90, 6, 67))
    swipe(ICE, 6, (23, 70), (50, 76), (74, 43), (42, 34))
    swipe('49dfff', 5, (48, 74), (77, 59), (75, 32))
    paint(ICE, (11, 27), (4, 10), (21, 16), (23, 29), edge=INK, w=3.4)
    spark((59, 22), 13, IVORY, .22)


def blaze():
    shape('ffc731 ff721b ed1c15 99112c', (48, 8), (51, 82), (31, 79),
          (9, 75, 6, 55, 14, 31), (20, 43, 29, 45), (22, 25, 42, 27, 37, 5),
          (59, 11, 63, 27, 58, 41), (70, 35, 73, 23), (92, 64, 64, 89, 31, 79), w=4.5)
    paint('ffb81b', (30, 69), (17, 58, 20, 45), (32, 53), (29, 43, 49, 35, 48, 19),
          (59, 38, 48, 41, 52, 54), (68, 48), (64, 77, 30, 69))
    paint(IVORY, (37, 72), (28, 54, 43, 56, 44, 40), (48, 55), (56, 55), (61, 70, 37, 72))
    swipe(SUN, 3, (15, 37), (10, 62), (23, 70))


def ridge():
    shape('fae680 d48b37 824033', (49, 18), (36, 76), (4, 62), (19, 34), (28, 40),
          (45, 5), (65, 39), (73, 31), (84, 66), (45, 82), (6, 72))
    paint('ffdc78', (17, 65), (43, 13), (40, 48))
    paint('64392d', (45, 10), (60, 43), (50, 59), (45, 32), (38, 49))
    paint('88432d', (13, 63), (39, 49), (31, 66), (44, 78), (18, 71))
    paint('60322f', (79, 62), (60, 61), (69, 44))
    stroke([(10, 65), (33, 67), (78, 61)], INK, 4)
    paint('47e1a1', (44, 33), (57, 51), (42, 68), (30, 52), edge=INK, w=3.5)
    paint(IVORY, (43, 38), (43, 57), (34, 52))


def hare():
    shape('fff9a7 ff9943 ed3923', (36, 11), (31, 54), (40, 53),
          (1, 46, 5, 17, 5, 16), (19, 12, 36, 26, 39, 36),
          (25, 22, 34, 6, 38, 4), (54, 13, 57, 29, 55, 40))
    swipe('bb1936', 6, (12, 22), (17, 34), (36, 43))
    swipe('bb1936', 6, (39, 10), (46, 20), (48, 38))
    shape('ffca43 ff6122 cf2b1b', (52, 35), (33, 74), (22, 55),
          (50, 7, 81, 48, 83, 61), (75, 76, 53, 74), (26, 82), (30, 73), (9, 69))
    paint('fff3be', (20, 67), (48, 67), (71, 56), (80, 62), (72, 73, 33, 74), (38, 70))
    oval((55, 49), 9, 10, INK)
    oval((53, 46), 4, 4, IVORY)
    paint(INK, (73, 56), (83, 57), (79, 65))


def hourglass():
    for s in (-1, 1):
        shape('77f6fc 2581b6 513183' if s == 1 else 'ffacdb ac58cd 59338c',
              (44+36*s, 8), (44+12*s, 67), (44+7*s, 38),
              (44+23*s, 19, 44+39*s, 13), (44+38*s, 39, 44+24*s, 47),
              (44+36*s, 48), (44+33*s, 64, 44+19*s, 71), (44+12*s, 52))
    shape('bbfffd 4367ab 39285b', (36, 20), (49, 65), (23, 11), (66, 11),
          (63, 33, 50, 43), (67, 55, 65, 74), (23, 74), (20, 57, 38, 43), (24, 32, 23, 11))
    paint(SUN, (30, 25), (58, 25), (44, 43))
    stroke([(44, 40), (44, 64)], GOLD, 3)
    paint(GOLD, (44, 55), (60, 70), (28, 70))
    for y in (11, 74):
        stroke([(19, y), (69, y)], INK, 13)
        stroke([(22, y), (66, y)], GOLD, 6)
        swipe(IVORY, 3, (23, y-2), (61, y-2))
    spark((45, 42), 11, IVORY)


def omen():
    # A free silhouette for the stored resource, not a miniature of a card.
    shape('fff37c ffad0e cd4e16', (35, 7), (46, 82), (6, 49),
          (6, 18, 38, 10, 56, 23), (64, 29), (71, 14), (71, 42, 50, 51),
          (46, 64, 25, 69), (31, 56), (9, 58, 6, 49))
    shape('fff59b ffbb13 f7720d', (75, 45), (34, 79), (66, 29),
          (80, 37, 85, 56, 72, 73), (67, 58), (64, 75, 40, 81), (59, 57, 53, 46))
    paint('ffb519', (23, 23), (42, 5), (56, 21), (44, 20), edge=INK, w=3)
    swipe(SUN, 5, (12, 39), (24, 13), (46, 24))
    swipe('a84418', 4, (40, 22), (53, 40), (33, 52))
    oval((24, 38), 7, 7, INK)
    oval((23, 36), 3, 3, IVORY)
    spark((55, 28), 14, IVORY, .16)


CARDS = {'JinYunGu': metal, 'MuYunGu': wood, 'FeiQian': flying_lots,
         'ShuiYunGu': water, 'HuoYunGu': fire, 'TuYunGu': earth,
         'BiHuo': dodge, 'NaYun': gather, 'SanYun': scatter, 'XiaoZai': ward, 'PoYun': shatter,
         'ZouYunGu': stride, 'ShiYunGu': season}
POWERS = {'JinYunPower': antlers, 'MuYunPower': sprout, 'ShuiYunPower': tide,
          'HuoYunPower': blaze, 'TuYunPower': ridge, 'ZouYunPower': hare,
          'ShiYunPower': hourglass, 'StoredLuckPower': omen}


def render(name, draw, seed):
    rng.seed(seed)
    v.gen = np.random.default_rng(seed)
    if name in CARDS:
        v.S = 3
        draw()
        finish(name)
    else:
        v.S = 7
        v.canvas = Image.new('RGBA', (88*v.S, 88*v.S))
        v.d = ImageDraw.Draw(v.canvas)
        draw()
        for suffix, size in [('', 88), ('_p', 32)]:
            icon = v.canvas.resize((size, size), Image.Resampling.LANCZOS)
            icon.save(ROOT/'powers'/f'{name}{suffix}.png')


if __name__ == '__main__':
    drawings = {**CARDS, **POWERS}
    unknown = set(sys.argv[1:]) - drawings.keys()
    if unknown:
        sys.exit('Unknown artwork: ' + ', '.join(sorted(unknown)))
    for seed, (name, draw) in enumerate(drawings.items(), 521):
        if len(sys.argv) == 1 or name in sys.argv[1:]:
            render(name, draw, seed)
