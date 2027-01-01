"""Original local Qi legacy art. Run `python -B tools/qi_legacy_art.py` for proofs.

Optional class names limit the proof set. --install only creates missing files;
it refuses the entire selection if a destination already exists. No source art
is sampled. The first Qi volume supplies the ink, gouache and brush primitives.
"""
import argparse
from math import cos, pi, sin, tau

from PIL import Image

import qi_art as q
from qi_art import (INK, CREAM, JADE, SKY, GOLD, VIOLET, FIRE, MOSS, RED, BRASS, STEEL,
                    pose, shape, oval, stroke, plume, glow, curve, gem, spark, shard,
                    burst, ridge, mountain, leaf, cloud, backdrop, pagoda, peak)


PROOFS = q.ROOT / 'obj/qi2-art'
PEARL = ('325060', '72a8ad', 'bde0d7', 'fffce6')
DUSK = ('2a253d', '523751', '995c5e', 'ffc486')
SOIL = ('392131', '713628', 'b96632', 'edae59')
LILAC = ('41245b', '815096', 'e180ba', 'ffdfeb')
SILK = ('193952', '337c91', '81c8e9', 'def8ff')
GRASS = ('153038', '245643', '5fab69', 'c4ea94')


def filament(x, y, angle, width, length, pal):
    with pose(x, y, angle, length/160, width/40):
        shape('0 0 Q86 -32 140 -18 C182 -9 160 13 126 16 Q67 19 0 0', pal[1], INK, 3)
        shape('12 -1 Q89 -29 139 -16 151 -7 Q108 -9 119 -4 99 8 32 1', pal[2])
        shape('37 -3 73 -13 58 -4 100 -14 75 -4', pal[3])
        shape('128 -16 149 -11 158 -5 154 5 135 8', pal[3])
        for j in range(6):
            k = j*15
            stroke([(32+k, 1), (46+k, 0), (65+k, 10+j*.7)], pal[0], 1.7)
            stroke([(48+k, -3), (58+k, -7), (64+k, -14)], pal[1], 1.45)
        stroke('1 -1 Q92 -12 152 4', pal[0], 2.15)
        stroke('11 -4 Q84 -32 146 -17', pal[3], 4)
        stroke('63 11 Q129 25 156 4', pal[2], 3)
        shape('127 -16 146 -13 138 -7 130 -9', GOLD[2], INK, 1.6)


def dragonfly():
    backdrop('0d1529', '3d7e9d', 263, 126)
    glow(341, 119, 198, 191, 'ffbd6e')
    oval(350, 111, 79, 80, 'ffe49c')
    ridge(283, 133, ('20304d', '35516b', '558797'))
    for i in range(3):
        with pose(239, 179, -23+i*4):
            plume(curve(0, 0, 257+i*28, 134+i*31, -.34+i*.5, 4.09), SILK, 21-i*6)
    for x, y, a, s in [(5, 303, 8, 1.1), (397, 36, 7, .52), (418, 300, -42, .68)]:
        leaf(x, y, a, s, GRASS)
    with pose(253, 184, 25):
        for side, lengths in [(-1, (142, 166, 191, 174)), (1, (170, 208, 202, 164))]:
            with pose(0, 0, 0, side, 1):
                for i, angle in enumerate((-53, -27, -3, 22)):
                    filament(4, i*10-18, angle, (37, 48, 51, 44)[i], lengths[i], SILK)
        # Narrow segmented jade abdomen and the two tail claspers.
        shape('12 135 Q16 171 48 161 18 179 2 145 Q-4 179 39 186 5 191 -6 170 -2 139', MOSS[2], INK, 3)
        for i in reversed(range(9)):
            with pose(.16*i*i, i*15+21, -i*1.55, 1-i*.045):
                shape('-13 -8 13 -6 9 18 0 25 -11 16', GRASS[1], INK, 3)
                shape('-10 -4 -2 -6 4 8 0 18 -8 12', MOSS[2])
                stroke('-10 7 Q-2 18 11 9', BRASS[3], 3.3)
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                for i in range(3):
                    stroke([(0, 3+i*8), (31, i*19-4), (48, i*29+10)], INK, 4, (1, .15))
        oval(0, -6, 26, 47, GRASS[0], INK, 4)
        shape('-20 -29 1 -44 21 -29 14 24 1 35 -19 7', GRASS[2])
        shape('-18 -22 -6 -28 6 -10 -2 26 -14 6', MOSS[2])
        for i in range(3):
            with pose(0, -23+i*15):
                stroke('-19 -9 Q4 18 20 -9', GRASS[0], 5.5)
                stroke('-20 -12 Q4 14 22 -12', MOSS[3], 2.6)
        oval(0, -47, 30, 21, GRASS[1], INK, 4)
        for side in (-1, 1):
            gem(side*22, -51, 19, GOLD)
        gem(0, -35, 9, JADE)
        spark(13, -61, 13)
    plume('10 342 Q232 401 407 251 Q371 304 300 322', JADE, 14)


def claywing():
    shape('0 0 Q19 -58 75 -102 Q116 -136 184 -124 Q161 -116 160 -96 178 -95 153 -64 167 -60 132 -36 142 -26 108 0 31 21', SOIL[0], INK, 4)
    shape('6 1 Q45 -122 164 -120 134 -97 148 -94 104 -57 128 -60 91 -27 49 -15', SOIL[2])
    shape('16 -24 Q66 -115 141 -115 92 -91 73 -65 68 -85', SOIL[3])
    shape('25 -9 89 -68 70 -42 115 -68 92 -36 60 -15', SOIL[1])
    for i, (x, y, r) in enumerate([(147, -100, 7), (126, -62, 9), (103, -25, 6)]):
        oval(x, y, r, r*1.3, SOIL[3], INK, 2)
        oval(x+1, y, r*.49, r*.59, 'ffd792')
    stroke('5 0 Q101 -43 146 -103', SOIL[0], 4)
    stroke('45 -42 Q91 -82 167 -122', GOLD[3], 4)
    stroke('5 2 Q31 -36 71 -96', SOIL[1], 4)
    shape('3 3 Q21 -17 93 -21 137 -14 149 29 119 24 125 54 98 49 92 80 Q72 71 85 134 65 119 63 95 46 82 31 93 25 64 7 67', SOIL[0], INK, 4)
    shape('6 7 Q64 -32 120 -9 137 19 109 9 114 42 88 32 79 56 62 47 44 78 25 45', SOIL[1])
    shape('9 14 45 6 87 -15 120 -9 74 6 99 18 61 23 34 49', SOIL[2])
    stroke('19 60 Q35 39 44 76 Q75 39 86 67 96 37 116 46', SOIL[3], 4)
    oval(71, 16, 29, 23, GOLD[2], INK, 4, tilt=-.3)
    oval(72, 18, 19, 16, INK)
    oval(69, 16, 11, 9, JADE[1])
    oval(66, 11, 6, 5, CREAM)
    stroke('12 15 Q67 53 72 114', BRASS[2], 5)


def butterfly():
    backdrop('17182b', '337077', 187, 123)
    glow(233, 172, 268, 199, 'e7b763')
    ridge(212, 222, ('193038', '2e4954', '718775'))
    for x, y, s in [(72, 313, .88), (407, 301, .86), (212, 385, .67)]:
        peak(x, y, s, SOIL)
    for _ in range(16):
        shard(q.rng.uniform(30, 470), q.rng.uniform(204, 360), q.rng.uniform(-90, 65), q.rng.uniform(5, 24), SOIL)
    with pose(249, 168, -16):
        with pose(-8, 4, 12, -1.19, 1.21):
            claywing()
        with pose(7, 0, 13, .85, .96):
            claywing()
        for side in (-1, 1):
            with pose(2, -49, 0, side, 1):
                stroke('0 -2 C6 -78 62 -83 56 -54', INK, 5, (.96, .48))
                gem(56, -52, 6, GOLD)
        for i in reversed(range(7)):
            oval(-i*.7, 29+i*11, 15-i*1.45, 10, BRASS[2], INK, 3)
        oval(0, -4, 24, 44, SOIL[0], INK, 3)
        gem(0, -7, 17, JADE)
        gem(0, -47, 20, SOIL)
        for side in (-1, 1):
            gem(side*14, -47, 10, GOLD)
        spark(-6, -12, 13)
    plume('34 311 Q269 375 465 220 Q406 282 338 303', GOLD, 17)
    plume('97 357 Q322 369 423 252 Q371 339 361 344', SOIL, 15)


def petals(x, y, scale):
    with pose(x, y, 0, scale):
        for j in range(11):
            with pose(0, 0, j*360/11, 1+.12*sin(j*3)):
                shape('0 5 Q-27 -25 -28 -64 -15 -91 5 -109 29 -82 Q39 -38 0 5', LILAC[1], INK, 3)
                shape('-5 -9 Q-29 -51 -18 -82 5 -106 0 -57 17 -78 3 -22', LILAC[2])
                stroke('-17 -85 Q-1 -103 6 -104', LILAC[3], 4)
        oval(0, 0, 36, 33, BRASS[1], INK, 4)
        for j in range(14):
            gem(26*cos(j*2.4), 23*sin(j*2.4), 7, GOLD)
        gem(0, 0, 19, GOLD)


def bee():
    backdrop('221931', '3f715f', 241, 161)
    glow(209, 178, 264, 165, 'eec964')
    for x, y, a, s in [(91, 381, 206, 1.34), (32, 94, 225, 1.2), (376, 83, -19, 1.77), (235, 355, 24, 1.33)]:
        leaf(x, y, a, s)
    petals(427, 322, 1.17)
    petals(8, 353, .64)
    with pose(228, 190, 12, .99):
        with pose(60, -12, -55, .99, 1.64):
            filament(0, 0, 5, 28, 153, PEARL)
        with pose(28, -28, -144, 1, 1.65):
            filament(0, 0, 7, 39, 161, PEARL)
        for j in range(3):
            with pose(-26+49*j, 35, -22*j):
                shape('-10 0 -26 32 -17 65 12 77 8 71 -7 59 -9 33 7 10', INK, INK, 3)
                gem(-15, 51, 14-j*3, BRASS)
        shape('-69 53 -197 87 -149 44', INK)
        shape('1 -22 Q-100 -80 -161 27 -170 61 -98 104 Q0 110 43 51', INK, INK, 5)
        for i, (x, y, a, s) in enumerate([(-125, 23, -16, .69), (-81, 11, 1, .9), (-36, 7, 15, 1)]):
            with pose(x, y, a, s):
                shape('-31 68 Q-57 -2 -10 -36 20 -31 Q-20 17 -4 91 -23 78', GOLD[1], INK, 3)
                shape('-36 26 Q-47 -8 -10 -34 14 -30 Q-14 0 -11 48', GOLD[2])
                stroke('-34 -1 Q-12 -38 11 -30', GOLD[3], 7)
        oval(24, -2, 68, 73, BRASS[1], INK, 5)
        for j in range(34):
            with pose(24, 0, j*360/34, 1+q.rng.uniform(-.07, .1)):
                shape('-5 -41 -8 -71 0 -65 5 -80 13 -56 17 -32', GOLD[2] if 7<j<24 else GOLD[3])
        oval(100, -5, 56, 53, INK, INK, 5)
        shape('54 -31 Q98 -80 138 -31 95 -5 74 10', STEEL[1])
        shape('127 25 162 55 158 65 153 53 120 43', INK)
        for i in range(2):
            with pose(87+i*32, -38, -28+29*i, .85):
                stroke('0 4 Q23 -72 73 -51', INK, 6, (.97, .5))
                gem(72, -49, 8, GOLD)
        gem(144, -17, 17, JADE)
        gem(95, -3, 36, JADE)
        spark(83, -17, 18)
        with pose(18, -36, -152, .87, 1.89):
            filament(0, 0, 6, 32, 158, SILK)
    for j in range(10):
        x, y = q.rng.uniform(277, 418), q.rng.uniform(242, 298)
        oval(x, y, 3, 3, GOLD[3])
    plume('-29 165 Q17 324 212 312 Q159 331 117 319', GOLD, 14)


def upper():
    backdrop('291f3c', 'd25734', 287, 39)
    glow(287, 53, 320, 243, 'ffb748')
    oval(293, 69, 85, 85, 'ffdf91')
    for x, y, s in [(16, 127, 1.02), (475, 218, 1.2), (54, 320, 1.31), (358, 354, 1.16)]:
        cloud(y, x, s, DUSK)
    for j in range(3):
        with pose(200+j*47, 204, 16+j*8, 1-j*.12):
            plume('-97 263 C-172 99 -46 34 -69 -149', GOLD, 22-j*4)
    with pose(251, 168, 21):
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                plume('8 20 C8 155 102 189 7 295 Q62 214 -10 138', GOLD, 27)
                for j in reversed(range(4)):
                    with pose(20, -37+j*16, 13+j*15, 1.03-j*.11):
                        shape('3 -1 Q83 -81 176 -34 125 -20 141 -9 51 9 6 26', RED[0], INK, 3.4)
                        shape('8 1 Q90 -71 168 -35 72 -22 141 -12 59 0 17 14', GOLD[2])
                        shape('41 -13 Q88 -52 152 -37 98 -33 112 -29', GOLD[3])
                        stroke('4 2 Q95 -65 168 -36', CREAM, 6)
                        stroke('22 17 Q92 -14 135 -8', GOLD[1], 6)
                        gem(49, -6, 8, RED)
        for j in reversed(range(6)):
            with pose(0, j*17, 0, 1.1-j*.106):
                shape('-40 -13 0 -32 40 -13 24 21 0 44 -31 17', RED[1], INK, 4)
                shape('-38 -11 1 -28 31 -13 0 -8 -8 31', GOLD[2])
                stroke('-34 -13 Q-5 -47 36 -15', GOLD[3], 6)
        shape('0 -119 23 -80 59 -69 47 -39 60 -14 15 34 0 58 -37 5 -61 -18 -41 -41 -52 -77 -25 -81', GOLD[1], INK, 5)
        shape('0 -115 12 -66 54 -66 26 -47 47 -22 10 9 1 49 -30 -14 -53 -16 -23 -45 -46 -74 -20 -67', GOLD[2])
        shape('1 -111 0 -34 -44 -70 -17 -60', GOLD[3])
        for side in (-1, 1):
            gem(33*side, -48, 14, RED)
        gem(0, -13, 23, JADE)
        spark(-8, -20, 18)
    plume('24 242 C175 106 329 348 499 140 Q475 221 361 246', GOLD, 15)


def lower():
    backdrop('121429', '3c477c', 231, 251)
    ridge(260, 159, STEEL)
    glow(190, 301, 224, 160, '5be2f0')
    for i in range(4):
        with pose(195, 275, 12+i*10, 1+i*.17):
            plume('-26 -363 Q19 -145 -2 0 Q-12 -8 -24 -129', SKY, 18+i*2)
    with pose(231, 188, 32):
        for j in range(8):
            t = j/8
            with pose(34*sin(t*4.1), -166+21*j, 24*t-12, .43+t*.75):
                shape('-38 -29 -10 -12 37 -31 28 16 -1 42 -28 24', SKY[0], INK, 4)
                shape('-35 -22 -7 -4 29 -22 6 1 0 35', SKY[2])
                stroke('-24 16 Q0 46 29 11', VIOLET[2], 5)
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                shape('12 21 Q125 -31 113 -157 88 -86 71 -96 57 -63 34 -70 4 -30', SKY[1], INK, 5)
                shape('22 12 Q117 -38 113 -141 100 -89 69 -53 79 -78 29 -20', SKY[2])
                stroke('30 11 Q124 -56 112 -150', SKY[3], 5)
                shape('26 -23 88 -10 Q157 -1 139 89 117 44 109 64 96 28 58 32 59 62 10 24', VIOLET[0], INK, 5)
                shape('54 -12 Q151 -7 137 83 114 20 87 15 116 16 96 3 54 16', VIOLET[2])
                stroke('74 -10 Q145 -8 138 76', VIOLET[3], 6)
        shape('-67 -22 -17 -58 49 -39 65 9 27 42 0 141 -28 46 -59 16', SKY[0], INK, 5)
        shape('-63 -22 -18 -54 31 -34 -9 -38 19 6 0 133 -13 37 -39 23', SKY[1])
        shape('-56 -17 -18 -48 -25 -25 -7 30 1 128 -20 26', SKY[2])
        shape('-14 24 8 -3 0 135', SKY[3])
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                gem(36, 9, 17, FIRE)
                shape('14 6 17 -29 77 -45 43 -17', STEEL[3], INK, 3)
    for j in range(24):
        a = q.rng.uniform(-2.6, -.3)
        r = q.rng.uniform(66, 195)
        shard(165+r*cos(a), 323+r*sin(a)*.49, a*57, q.rng.uniform(5, 18), SKY)
    burst(159, 309, 20, SKY[1:], 119, 0, 22)
    spark(157, 304, 39)


def sac():
    backdrop('130f29', '74416e', 201, 159)
    glow(223, 143, 256, 228, '76eee2')
    for j in range(3):
        plume(curve(256, 199, 269-j*32, 134-j*14, -.26+j*.5, 3.91, -.39), VIOLET, 20-3*j)
    for i in range(9):
        x, y = q.rng.uniform(43, 449), q.rng.uniform(42, 323)
        r = q.rng.uniform(3.2, 16)
        oval(x, y, r, r, None, JADE[2], 1.9)
        stroke(curve(x, y, r*.82, r*.82, 3.4, 5.21), CREAM, 2)
    with pose(235, 189, -27):
        for side in (-1, 1):
            with pose(0, 0, 0, 1, side):
                for i in range(3):
                    with pose(65-i*42, 74, 22*i-31):
                        shape('3 3 7 51 -24 76 -34 70 -25 71 -2 49 -4 5', VIOLET[1], INK, 3)
                        gem(2, 49, 6, VIOLET)
        # A single transparent abdomen, no elytra or wings.
        oval(-8, 0, 146, 124, (*q.rgb('224866'), 187), INK, 5)
        oval(-8, -4, 141, 117, (*q.rgb(JADE[2]), 55), '96ebdb', 4)
        glow(-3, -22, 147, 135, 'efeaac')
        stroke(curve(-6, -3, 129, 103, -.16, 3.16), JADE[1], 22)
        stroke(curve(-4, -2, 137, 112, .11, 3.79), JADE[2], 11)
        stroke(curve(-8, 1, 137, 115, 3.08, 5.85), CREAM, 9)
        stroke(curve(-7, -1, 119, 93, 3.46, 4.97), JADE[3], 17)
        oval(-79, -72, 26, 10, 'fffef2', tilt=-.52)
        oval(75, 59, 10, 6, JADE[3], tilt=-.7)
        with pose(0, 0, 19):
            for s in (-1, 1):
                with pose(0, 0, 0, s, 1):
                    stroke('6 -26 Q7 -53 26 -46', INK, 4)
                    for j in range(3):
                        stroke([(12, -10+j*11), (31, -10+j*11), (37, -22+j*21)], INK, 4)
            oval(0, 6, 24, 30, BRASS[0], INK, 3)
            oval(0, 5, 21, 25, GOLD[1])
            oval(0, -20, 21, 18, INK)
            stroke('1 -2 Q-4 11 1 33', INK, 4)
            for s in (-1, 1):
                gem(11*s, -20, 7, GOLD)
                oval(10*s, 7, 5, 9, GOLD[3])
        oval(145, 0, 22, 28, STEEL[0], INK, 5)
        for s in (-1, 1):
            with pose(150, 0, 0, 1, s):
                stroke('6 5 Q35 10 42 46', INK, 5)
                gem(42, 46, 5, GOLD)
                gem(4, 14, 10, VIOLET)
        spark(-88, -83, 23)
    plume('15 275 Q182 364 337 200 Q285 290 175 314', JADE, 13)


def orchid_bloom():
    for i, (a, s, pal) in enumerate([(189, .83, LILAC), (21, .77, PEARL), (-50, .98, PEARL), (92, .95, PEARL), (-122, .77, LILAC)]):
        with pose(0, 0, a, s):
            shape('1 9 Q-8 -19 -28 -35 -49 -59 -44 -88 -21 -123 -1 -143 Q9 -121 28 -110 Q73 -75 36 -39 29 -14', pal[1], INK, 3)
            shape('0 7 Q-7 -35 -30 -47 -41 -80 -2 -138 0 -98 19 -109 Q59 -75 27 -44', pal[2])
            shape('-39 -73 -21 -113 -3 -133 -20 -83 -15 -64 -28 -74 -12 -37', pal[3])
            shape('6 -124 25 -101 39 -75 10 -89 26 -65 11 -71', pal[3])
            stroke('0 1 Q10 -55 -10 -91', LILAC[1], 4)
            stroke('3 -2 Q23 -42 28 -55', LILAC[2], 4)
            stroke('-1 2 Q-8 -36 -30 -60', LILAC[2], 3)
    shape('-2 5 Q-38 1 -35 28 -73 50 -41 87 -2 68 41 92 Q67 69 35 34 44 8 10 5', LILAC[1], INK, 4)
    shape('-9 2 -28 22 -12 35 -50 47 -44 75 -2 58 34 82 51 60 16 36 28 14', LILAC[2])
    shape('-43 77 -49 62 -22 56 -3 41 23 63 36 69 29 81 -3 61', LILAC[3])
    oval(0, 3, 23, 30, BRASS[1], INK, 3)
    gem(-4, -8, 19, GOLD)
    for i in range(5):
        oval(12*cos(i*.72), 13+9*sin(i*.72), 3, 3, GOLD[3])


def orchid():
    backdrop('141531', '346654', 305, 180)
    glow(309, 175, 272, 237, '9ee8a5')
    for a in [-48, -19, 17, 174, 218]:
        leaf(285, 210, a, 2.14, GRASS)
    for j in range(4):
        with pose(91, 219, -12+j*9, .89+j*.14):
            plume('0 0 C65 -2 116 -189 242 -163 Q327 -155 355 -63', MOSS, 20+j*3)
    with pose(302, 165, 14, 1.11):
        orchid_bloom()
    # The cropped profile leaves the flower and breathable mint mist dominant.
    shape('-12 -8 74 0 59 59 85 117 77 137 113 175 99 186 83 188 89 208 77 217 88 229 74 240 80 258 57 283 24 288 1 330 -12 343', DUSK[0], INK, 5)
    shape('62 43 83 115 73 135 108 175 92 181 49 164 67 143 44 101', DUSK[2])
    shape('7 179 74 185 87 205 56 211 77 226 67 238 3 233 47 226', DUSK[1])
    stroke('20 89 Q55 132 79 124', INK, 9)
    stroke('32 90 Q65 118 83 119', PEARL[3], 4)
    plume('78 216 C190 181 119 327 294 316 Q421 305 445 172', MOSS, 27)
    stroke('78 215 C183 203 186 273 292 180', JADE[3], 9)
    spark(285, 160, 19)


def detonation(x, y, s, angle):
    with pose(x, y, angle, s):
        burst(0, 0, 28, GOLD[1:], 145, 0, 42)
        for j in range(9):
            with pose(0, 0, 40*j, q.rng.uniform(.75, 1.15)):
                shape('-2 14 21 -44 36 -26 103 -48 48 5 88 24 46 33', FIRE[1], INK, 2.5)
                shape('0 8 25 -26 32 -14 94 -42 43 0 73 17 21 24', FIRE[2])
        for i in range(6):
            with pose(0, 0, 60*i, 1+.3*sin(i)):
                shape('-13 -6 52 -32 35 -4 68 12 10 30', GOLD[2])
        glow(0, 0, 71, 82, 'ffe8a4')
        spark(0, 0, 43)


def clouds():
    backdrop('19132e', '9a393c', 285, 182)
    ridge(223, 219, DUSK)
    mountain(487, 148, 189, 246)
    mountain(40, 79, 216, 328)
    for x, y, s in [(17, 121, 1.12), (272, 62, 1.49), (457, 103, 1), (237, 267, .96), (52, 337, 1.44)]:
        cloud(y, x, s, DUSK)
    for x, y, s, a in [(371, 109, .68, 12), (115, 159, .84, -16), (282, 234, 1.12, -23)]:
        glow(x, y, 133*s, 137*s, 'ee7429')
        detonation(x, y, s, a)
        for j in range(7):
            t = q.rng.uniform(0, tau)
            shard(x+109*s*cos(t), y+109*s*sin(t), t*57, q.rng.uniform(5, 18), STEEL)
    plume('1 359 Q304 389 505 172 Q376 378 256 369', FIRE, 28)
    cloud(364, 384, .94, STEEL)


def dragon_head(pal):
    # The muzzle faces right. Antlers and whiskers double back into ribbons.
    shape('15 -37 -38 -103 -31 -78 -78 -112 -53 -72 -125 -99 -72 -58 -27 -49 -30 -19', GOLD[2], INK, 4)
    shape('4 -40 -34 -94 -26 -70 -71 -102 -43 -65 -115 -96 -58 -62 -28 -60', GOLD[3])
    shape('-63 46 -103 83 -95 45 -147 65 -99 8 -161 21 -82 -40 -118 -58 -42 -52 22 -28 50 -4 96 2 114 25 84 32 25 28 49 51 97 48 63 74 -4 69', pal[0], INK, 5)
    shape('-120 48 -74 12 -117 24 -39 -24 -79 -23 -35 -45 16 -24 42 0 102 8 106 22 54 18 -10 24 19 43 -31 32 -75 62 -54 27', pal[2])
    shape('-137 12 -76 -35 -49 -32 -26 -5 -62 -10 -90 10 -65 -13', pal[3])
    shape('20 24 88 28 58 39 91 48 49 53', INK)
    for x in (33, 57, 78):
        shape([(x, 23), (x+12, 24), (x+4, 38)], CREAM, INK, 1.4)
    shape('0 48 40 58 93 48 55 65 -21 67 -45 104 -46 69 -96 92 -45 43', pal[1], INK, 3)
    stroke('-86 83 Q-23 43 30 61 Q69 63 91 46', pal[3], 8)
    shape('-18 -8 21 1 31 17 4 12', INK)
    gem(10, 4, 12, GOLD)
    shape('34 9 13 -18 -30 -36 -64 -36 -18 -14 -40 -13 5 -5', pal[3], INK, 2.6)
    oval(92, 14, 9, 5, INK, tilt=.6)
    stroke('60 1 Q80 -5 102 6', pal[3], 7)
    plume('85 18 C155 62 81 98 44 89 Q-12 78 -44 126', pal, 10)
    plume('100 13 Q117 -45 72 -51 Q52 -49 60 -76', pal, 8)


def dragons():
    backdrop('0e1c36', '336a81', 285, 119)
    glow(347, 116, 201, 180, '8fe4d9')
    ridge(256, 176, STEEL)
    for x, y, a, s, pal in [(154, 94, 5, .54, SILK), (325, 169, -18, 1.06, PEARL)]:
        old = q.board.copy()
        with pose(x, y, a, s):
            stem = '-32 0 C-223 -100 -277 180 -411 4 Q-373 135 -198 69'
            stroke(stem, pal[0], 67, (1, 0))
            stroke(stem, pal[1], 53, (1, 0))
            stroke(stem, pal[2], 32, (1, 0), 12)
            stroke(stem, pal[3], 9, (.7, 0), 22)
            for j in range(6):
                with pose(-80-j*28, -42+j*j*2.1, -5-j*6, 1-j*.07):
                    shape('0 10 -42 -44 -25 -4 -75 -17 -27 13 -17 31', pal[2], pal[0], 3)
                    stroke('-42 -42 Q-7 -6 -4 13', pal[3], 4)
            dragon_head(pal)
        q.board.paste(Image.blend(old, q.board, .75 if s<1 else .91))
    plume('3 359 Q193 380 385 243 Q336 314 271 328', JADE, 21)
    spark(339, 169, 16)


def pearl(x, y, r, hidden=False):
    with pose(x, y, 0, r/100):
        oval(0, 0, 100, 97, PEARL[1], INK, 4)
        oval(1, -6, 96, 91, PEARL[2])
        oval(-8, -12, 83, 75, PEARL[3])
        for i in range(4):
            with pose(0, 0, 90*i+19):
                stroke('-98 -15 C-58 -66 -4 -11 67 -65 Q53 -31 22 -25', PEARL[2], 10)
                stroke('-96 -15 C-58 -59 -4 -6 67 -65 Q53 -22 22 -12', 'ffffff', 7)
        if hidden:
            glow(0, 0, 100, 102, 'd6323f')
            for j in range(9):
                with pose(0, 0, 40*j, .72+.3*sin(j*2.4)):
                    shape('0 0 15 -40 30 -32 36 -83 29 -43 24 -51 3 -24', RED[1])
            shape('0 -47 31 -14 21 17 3 55 -30 8 -31 -26', RED[0], INK, 3)
            shape('0 -36 15 -7 2 39 -11 7', RED[2])
            spark(-1, -3, 21, 'ffe689')
        stroke('-86 -29 Q-66 -86 -12 -85', 'ffffff', 11)
        spark(-72, -55, 19, 'ffffff')


def plot():
    backdrop('1e3153', '83ded5', 279, 80)
    glow(300, 60, 287, 246, 'f8f4c7')
    ridge(197, 209, ('26505e', '447c86', '83aaa3'))
    for x, y, s in [(25, 113, .82), (444, 71, .81), (325, 250, 1.2)]:
        cloud(y, x, s, PEARL)
    for x, y, s in [(43, 282, .77), (133, 255, .49), (399, 257, .58), (473, 288, .79)]:
        pagoda(x, y, s)
        peak(x, y, s)
    glow(247, 170, 183, 215, 'fff7df')
    pearl(246, 154, 116, True)
    for j in range(3):
        plume(curve(251, 145, 144+24*j, 98+14*j, -.19+j*.54, 2.75+j*.35, -.31), PEARL, 15+j*4)
    cloud(340, 28, 1.3, STEEL)
    cloud(361, 454, 1.64, STEEL)
    plume('121 394 Q252 348 248 258 Q286 317 221 403', RED, 19)


def sage():
    backdrop('192d3b', '91a6a1', 230, 172)
    glow(256, 138, 354, 231, 'f4e9bb')
    oval(235, 126, 111, 111, 'ffedc6')
    ridge(227, 177, ('274153', '4c7380', 'abc4bb'))
    for i in range(5):
        with pose(203, 106+i*9, i*4):
            stroke('3 -17 Q-65 -48 -97 6 Q-159 53 -245 -20', INK, 13+i*3)
    # Ink silhouette of an anonymous cultivator with a high jade crown.
    shape('0 400 25 293 73 228 120 206 146 172 143 129 180 90 216 92 228 113 225 124 243 138 229 144 232 157 222 167 203 185 228 214 270 236 304 278 362 232 402 249 428 404', INK)
    shape('64 237 121 214 156 184 164 220 198 252 223 301 126 402 11 401 105 277 56 303', STEEL[1])
    shape('116 215 147 193 150 213 185 271 102 364 169 270 127 229 82 241', STEEL[2])
    shape('25 391 102 264 77 332 144 274 83 381', INK)
    shape('102 387 189 279 175 223 212 196 205 245 284 273 304 309 358 257 378 278 320 373 241 395', STEEL[1])
    stroke('65 406 Q140 368 196 240', GOLD[2], 6)
    shape('86 225 Q156 170 132 125 113 89 157 77 217 79 201 100 184 148 177 185 137 163 166 193 111 200', INK)
    shape('155 85 127 26 166 44 184 9 195 66 205 79', STEEL[0], INK, 4)
    shape('158 79 135 34 172 69 181 24 189 72', STEEL[2])
    shape('138 82 200 65 207 86 154 102', BRASS[2], INK, 4)
    gem(180, 83, 11, JADE)
    stroke('143 76 Q15 98 133 67 Q215 59 245 73', GOLD[3], 5)
    shape('185 98 214 92 224 115 205 117 218 124 223 124 240 137 224 143 226 154 211 157 191 139', '997158')
    shape('183 101 211 93 224 114 213 110 196 113', 'e2bf8a')
    shape('216 124 237 137 229 138 223 133', 'f3ce94')
    shape('178 98 200 110 224 111 207 117 184 113 171 103', PEARL[3], INK, 2)
    stroke('214 124 Q209 124 204 120', CREAM, 2)
    shape('153 128 182 122 195 147 223 157 208 172 230 161 Q235 193 264 229 226 206 241 241 Q276 269 314 254 Q305 280 255 270 Q289 295 326 302 Q263 313 224 277 241 295 205 279 177 234 177 203 139 185', PEARL[1], INK, 4)
    shape('152 138 180 125 201 163 181 148 Q206 195 220 164 Q209 186 252 220 227 209 211 189 Q217 237 248 248 213 241 197 215 215 258 280 300 225 279 173 196 179 177', PEARL[3])
    stroke('175 140 Q137 176 236 285', STEEL[0], 5)
    stroke('174 148 Q177 258 265 284', STEEL[1], 5)
    stroke('220 146 Q277 192 284 170 Q291 157 275 161', PEARL[3], 7)
    shape('235 392 263 344 290 300 299 250 363 235 393 304 408 365 431 414', STEEL[0], INK, 4)
    shape('253 382 283 325 315 264 357 250 379 334 349 290 342 330 337 296', STEEL[1])
    stroke('288 317 Q298 247 364 244', BRASS[2], 9)
    shape('306 254 312 232 316 196 308 181 316 180 332 196 339 209 380 214 411 202 425 181 430 193 413 217 387 231 363 243', INK, INK, 3)
    stroke('312 183 Q331 195 337 215 Q378 232 425 193', PEARL[2], 5)
    glow(369, 159, 121, 114, 'd7ffe6')
    pearl(372, 149, 61)
    plume('242 401 C375 304 501 305 456 212 Q431 190 403 194', PEARL, 20)


def converge():
    backdrop('111a33', '326578', 252, 131)
    glow(247, 169, 307, 374, 'd8dc8e')
    ridge(203, 321, ('192336', '225364', '56a397'))
    oval(231, 130, 119, 119, 'fddd91')
    for x, y, a, s, pal in [(116, -57, 17, .96, SKY), (387, 424, 177, 1.26, BRASS)]:
        with pose(x, y, a, s):
            plume('-133 -117 Q55 -81 71 74 Q73 149 182 143', pal, 46)
            plume('-236 42 C-74 114 44 -16 85 116 Q118 181 202 154', pal, 30)
    for i, pal in enumerate((JADE, SKY, BRASS, GOLD)):
        with pose(252, 195, i*90-21):
            plume('11 0 C86 -80 227 -14 214 -231 C208 -292 170 -329 207 -398', pal, 48)
            plume('6 3 C58 -11 156 0 321 -85 Q277 -11 176 8', pal, 22)
    for j in range(27):
        a, d = q.rng.uniform(0, tau), q.rng.uniform(89, 227)
        shard(252+d*cos(a), 195+d*sin(a), a*57, q.rng.uniform(3, 19), GOLD if j%2 else JADE)
    with pose(257, 178, -10, 1.47), pose(-64, -64):
        q.emblem('mark')
    with pose(110, 27, -133, .52):
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                for i in range(4):
                    filament(3, i*10-18, -53+i*25, 43, 146+35*sin(i), SILK)
        oval(0, 31, 15, 105, GRASS[2], INK, 5)
        gem(0, -36, 23, MOSS)
        for side in (-1, 1):
            gem(side*20, -49, 13, GOLD)
    with pose(383, 368, -31, .53):
        for side in (-1, 1):
            with pose(0, 0, 0, side, 1):
                claywing()
        oval(0, 13, 17, 58, SOIL[2], INK, 3)
        gem(0, -33, 20, GOLD)
    peak(75, 410, .75)
    q.hermit(105, 408, .74, JADE)
    cloud(509, 76, 1.33, STEEL)
    cloud(533, 403, 1.18, STEEL)
    spark(255, 169, 43)


def broken_breath():
    backdrop('1b1628', '96433a', 249, 79)
    glow(275, 325, 344, 335, '35628c')
    for j in range(4):
        with pose(0, 53*j, -13):
            plume('-45 -87 C146 44 316 -69 535 -22 Q414 -18 316 12', FIRE, 34)
            plume('13 436 C165 482 213 274 492 391 Q437 354 340 351', SKY, 36)
    # A masked martial artist reels back as the two currents split at his throat.
    shape('-42 520 8 298 73 243 160 219 184 155 139 103 123 18 168 -40 265 -28 318 34 315 61 349 78 332 104 352 129 322 156 297 178 319 232 405 271 507 442 503 591 -44 598', INK)
    shape('127 49 129 0 188 -41 266 -20 308 32 267 10 293 62 212 -1', STEEL[1])
    shape('148 26 182 -31 277 -15 294 19 209 -8', STEEL[2])
    shape('201 29 282 -12 315 40 286 25 312 64 345 77 309 111 288 152 226 132 169 81', BRASS[1], INK, 4)
    shape('234 29 290 2 309 37 281 27 246 58 217 36', GOLD[2])
    shape('219 56 267 55 306 32 314 59 260 84', INK)
    shape('260 62 293 51 280 68', CREAM)
    shape('318 101 336 124 313 146 296 125', FIRE[1])
    shape('314 103 333 105 334 118 327 116', CREAM)
    plume('203 32 Q52 63 -32 -68 Q-12 66 96 78', RED, 45)
    with pose(112, 311, -21, -1.36, 1.36):
        q.pauldron(0, 0, 0, 1, 1, STEEL)
    with pose(350, 295, 26, 1.26):
        q.pauldron(0, 0, 0, 1, 1, STEEL)
    shape('108 272 225 357 317 241 300 409 170 482 79 351', STEEL[1], INK, 6)
    shape('100 292 228 392 300 302 239 423', STEEL[2])
    plume('-22 126 Q98 210 210 183 Q255 167 298 189 Q387 197 489 -163', GOLD, 46)
    plume('484 342 Q366 161 259 230 Q83 331 25 580 Q99 415 128 414', SKY, 49)
    burst(253, 204, 32, GOLD[1:], 117, 11, 55)
    glow(255, 209, 144, 116, 'ffdd99')
    stroke('-52 185 151 207 183 181 235 214 266 193 289 219 346 174 528 193', 'fffceb', 10)
    spark(250, 203, 39)
    for j in range(13):
        shard(q.rng.uniform(62, 460), q.rng.uniform(149, 247), q.rng.uniform(0, 180), q.rng.uniform(4, 13), BRASS)


CARDS = {'TianQiXianGu': dragonfly, 'DiQiXianGu': butterfly, 'RenQiXianGu': bee,
         'ShangQiXianGu': upper, 'XiaQiXianGu': lower, 'QiNangGu': sac,
         'TuQiRuLanFragment': orchid, 'QiQunYunBaoFragment': clouds, 'LongQiFragment': dragons,
         'InquiryQiAvatar': sage, 'InquiryQiPlot': plot}
MOVES = {'GuiHaiQiZong': converge, 'ShangQiBuJieXiaQi': broken_breath}


def breath_mark():
    for j, pal in enumerate((GOLD, SKY)):
        with pose(64, 64, j*180):
            shape('-55 -24 -16 -22 -13 -54 20 -54 17 -24 51 -28 27 -7 3 -15 -13 -6', pal[1], INK, 6)
            shape('-45 -22 -7 -19 -9 -50 6 -50 4 -21 41 -24 26 -13 3 -18 -14 -11', pal[3])
    shape('8 63 45 51 58 62 83 47 80 62 122 64 66 78 63 69 45 82 48 68', CREAM, INK, 3)


def insect_mark(kind):
    with pose(67 if kind=='bee' else 64, 71 if kind=='bee' else 64, -12 if kind=='earth' else 17):
        if kind == 'bee':
            shape('-49 2 -53 32 -16 25', INK, INK, 4)
            oval(-11, 7, 42, 32, INK)
            for i in range(2):
                with pose(-31+24*i, 4, -8):
                    shape('-7 -21 4 -26 8 33 -3 30', GOLD[2])
            for s in (-1, 1):
                oval(-10+18*s, -24, 16, 29, SILK[2], INK, 4, s*.72)
                oval(-9+20*s, -32, 6, 17, SILK[3], tilt=s*.72)
            gem(28, 0, 24, GOLD)
            gem(32, -4, 13, JADE)
            return
        for s in (-1, 1):
            with pose(0, 0, 0, s, 1):
                if kind == 'earth':
                    shape('0 1 Q20 -34 49 -40 48 -10 32 1 49 19 28 47 2 16', SOIL[2], INK, 5)
                    shape('8 -1 32 -26 44 -34 32 -10', GOLD[2])
                    gem(27, 17, 13, JADE)
                    stroke('6 -15 Q17 -53 29 -45', INK, 4)
                else:
                    for j in range(4):
                        with pose(0, -5, -43+29*j, .91 if j in [0, 3] else 1):
                            shape('2 0 Q40 -18 53 -7 Q63 14 10 3', SILK[2], INK, 3.2)
                            stroke('16 -2 Q44 -11 50 -4', SILK[3], 3)
        oval(0, 7, 8, 47, SOIL[3] if kind=='earth' else MOSS[2], INK, 4)
        gem(0, -18, 12, GOLD)


def iron():
    shape('9 19 31 24 38 14 62 32 91 11 97 26 120 16 104 58 96 89 64 116 23 85 21 52', STEEL[0], INK, 6)
    for s in (-1, 1):
        with pose(64, 62, 0, s, 1):
            shape('1 -28 22 -44 44 -24 28 16 0 48', STEEL[1], INK, 4)
            shape('4 -8 34 -32 24 -5 0 32', STEEL[2])
            shape('5 -3 29 -24 11 -2 24 -7 3 16', STEEL[3])
            shape('8 -13 36 -40 57 -52 45 -15 12 3', INK, INK, 3)
            stroke('12 -6 Q34 -28 53 -43', GOLD[2], 6)
    gem(64, 59, 16, RED)


def orchid_mark():
    leaf(65, 87, 165, .63)
    leaf(64, 97, -6, .67)
    with pose(62, 66, -15, .425):
        orchid_bloom()


def dragon_mark():
    with pose(70, 64, -20, .414):
        dragon_head(JADE)


def scale_mark():
    for x, y, a, pal in [(39, 50, -29, BRASS), (84, 54, 27, RED), (60, 74, -8, GOLD)]:
        with pose(x, y, a):
            shape('-27 -25 Q0 -52 29 -25 31 6 4 44 -21 18', pal[1], INK, 5)
            shape('-24 -24 Q-1 -48 20 -26 -2 -21 -14 2 3 26 -18 12', pal[2])
            stroke('-22 -22 Q-3 -47 25 -25', pal[3], 6)
            shape('3 -18 14 -5 5 26 -4 3', pal[3])
    spark(58, 57, 14)


def mane():
    with pose(64, 62):
        for i in range(12):
            with pose(0, 0, i*30, .99-.06*sin(i*4)):
                shape('-24 -20 Q-37 -47 -6 -57 6 -58 -2 -48 Q19 -49 21 -25 0 -13', RED[1], INK, 4)
                stroke('-20 -22 Q-31 -48 3 -55', GOLD[2], 8)
        shape('-36 -27 -13 -26 0 -30 14 -26 35 -30 28 -4 20 20 0 37 -21 22 -32 -6', GOLD[2], INK, 4)
        for s in (-1, 1):
            with pose(0, 0, 0, s, 1):
                shape('8 4 1 -16 31 -21 23 -7', INK)
                shape('9 -9 25 -15 16 -4', CREAM)
                oval(10, 15, 12, 11, GOLD[3], INK, 2)
        shape('-12 5 0 0 12 5 0 16', INK)
        gem(0, -24, 9, JADE)


def book():
    with pose(64, 64, -13, .94):
        shape('-48 -33 -30 -52 49 -52 49 40 28 54 -48 54', BRASS[2], INK, 6)
        shape('-42 -27 -25 -44 44 -47 34 -33', CREAM)
        shape('-46 -34 33 -34 31 52 -46 53', JADE[0], INK, 5)
        shape('-42 -29 29 -29 26 40 -26 48', JADE[1])
        for y in (-16, 5, 26):
            stroke([(-48, y), (-39, y+4), (-28, y)], GOLD[2], 6, (1, 1))
        oval(0, 7, 24, 26, GOLD[2], INK, 4)
        with pose(-28, -21, 0, .44):
            q.emblem('mark')
        shape('21 15 42 17 45 68 31 55 20 63', RED[2], INK, 3)


def recipe(confluence):
    # Reuse the blank scroll furniture of the first volume, never its icons.
    q.scroll('blank', JADE if confluence else RED)
    with pose(64, 64, -11, .49), pose(-64, -64):
        if confluence:
            for a, pal in [(0, SKY), (180, GOLD)]:
                with pose(64, 64, a):
                    shape('-54 4 Q-66 -41 -14 -52 29 -38 41 -53 53 -8 7 -11 22 -19 Q-10 -48 -54 4', pal[2], INK, 4)
                    stroke('-53 0 Q-22 -71 37 -28', pal[3], 6)
            gem(64, 64, 19, GOLD)
        else:
            breath_mark()


POWERS = {'TianQiPower': lambda: insect_mark('sky'), 'DiQiPower': lambda: insect_mark('earth'),
          'RenQiPower': lambda: insect_mark('bee'), 'BreathlessPower': breath_mark}
RELICS = {'QiGongGuo': lambda: pearl(64, 64, 54), 'QiIron': iron, 'QiOrchid': orchid_mark,
          'QiDragon': dragon_mark, 'QiScale': scale_mark, 'QiLion': mane, 'QiLegacy': book,
          'RecipeGuiHaiQiZong': lambda: recipe(True), 'RecipeShangQiBuJieXiaQi': lambda: recipe(False)}


def gallery(images):
    sheet = Image.new('RGBA', (920, 808), '#211e2f')
    for i, name in enumerate(CARDS):
        pic = images[f'cards/{name}.png'].resize((176, 134), Image.Resampling.LANCZOS)
        sheet.alpha_composite(pic, (4+i%5*184, 4+i//5*142))
    for i, name in enumerate(MOVES):
        pic = images[f'cards/{name}.png'].resize((176, 248), Image.Resampling.LANCZOS)
        sheet.alpha_composite(pic, (188+i*184, 288))
    for i, name in enumerate(POWERS):
        x, y = 586+i%2*158, 295+i//2*118
        sheet.alpha_composite(images[f'powers/{name}.png'], (x, y))
        sheet.alpha_composite(images[f'powers/{name}_p.png'], (x+92, y+35))
    for i, name in enumerate(RELICS):
        x, y = 11+i%5*182, 539+i//5*133
        pic = images[f'relics/{name}.png']
        sheet.alpha_composite(pic, (x, y))
        sheet.alpha_composite(pic.resize((32, 32), Image.Resampling.LANCZOS), (x+129, y+45))
    sheet.save(PROOFS/'gallery.png')


def render(name):
    if name in CARDS or name in MOVES:
        q.begin(name, tall=name in MOVES)
        (CARDS | MOVES)[name]()
        return {f'cards/{name}.png': q.finish()}
    power = name in POWERS
    size = 88 if power else 128
    q.begin(name, size, size, icon=True)
    inset = .89 if name.startswith('Recipe') else .92 if name in ('QiLion', 'QiLegacy', 'QiScale') else 1
    with pose(64, 64, 0, inset), pose(-64, -64):
        (POWERS | RELICS)[name]()
    im = q.finish()
    if power:
        return {f'powers/{name}.png': im, f'powers/{name}_p.png': im.resize((32, 32), Image.Resampling.LANCZOS)}
    outline = Image.new('RGBA', im.size, 'white')
    outline.putalpha(im.getchannel('A'))
    return {f'relics/{name}.png': im, f'relics/outline/{name}.png': outline}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('names', nargs='*')
    parser.add_argument('--install', action='store_true')
    opts = parser.parse_args()
    catalog = CARDS | MOVES | POWERS | RELICS
    images = {}
    for name in opts.names or catalog:
        if name not in catalog:
            parser.error('Unknown illustration: '+name)
        images.update(render(name))
    if opts.install:
        existing = [p for p in images if (q.DEST/p).exists()]
        if existing:
            raise FileExistsError(f'Refusing to replace installed images: {existing}')
    for path, im in images.items():
        file = (q.DEST if opts.install else PROOFS)/path
        file.parent.mkdir(parents=True, exist_ok=True)
        with file.open('xb' if opts.install else 'wb') as stream:
            im.save(stream, 'PNG')
    if not opts.names and not opts.install:
        gallery(images)
    print('Installed' if opts.install else 'Proofed', len(images), 'images')


if __name__ == '__main__':
    main()
