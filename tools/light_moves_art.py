"""Original light-path ink paintings and recipe seals. Python + Pillow + numpy.

Run from the repo with python -B tools/light_moves_art.py; --check only reads.
Reuses the refinement plates' brush, paper grain and coordinate system, not images.
"""
import argparse
from math import atan2, cos, hypot, pi, sin, tau

from PIL import Image

from refine_finishers_art import INK, ROOT, WHITE, Ink, arc, mix, path, peaks


def wake(p, line, width, palette):
    pts = path(line)
    for k, color in zip((1, .74, .45, .16), palette):
        p.brush(pts, color, k*width)


def pine(p, x, y, scale, angle):
    p.place(x, y, scale, angle)
    p.shape('-15 70 -21 30 7 0 8 -24 -10 -42 -3 -78 0 -45 19 -30 21 5 -7 34 10 62', INK)
    for i, (a,b,w) in enumerate([(-40,5,45),(58,-19,39),(-31,-37,35),(8,-72,31)]):
        p.brush([(12,b+28),(a*.5,b+16),(a,b)], INK, 9, 10)
        for j in range(12):
            z = a+w*(j/6-1)
            h = b-13*(1-abs(j/6-1)) + p.rng.uniform(-5, 4)
            p.shape([(z-12,h+12),(z,h-6),(z+10,h+9),(a,b+8)], INK)
            if j % 3:
                p.brush([(z-8,h+4),(z,h-6),(z+7,h+1)], '#586da0', 3)
    p.place()


def crescent(p, x, y, size, angle, shadow=None):
    p.place(x,y,size,angle)
    s, b = p.shape, p.brush
    edge = ('-13 -269 C172 -108 212 141 -120 295 C-34 224 2 176 11 143 '
            '-19 161 20 101 27 60 5 78 Q62 -54 22 -165 19 -129 Q17 -205 -13 -269')
    if shadow:
        s(edge, shadow, '#182349', 4)
        b('-6 -254 C165 -86 185 134 -113 290', mix(shadow,'#c8fffc',.48), 12)
    else:
        s(edge, '#203668', INK, 8)
        s('-13 -269 C172 -108 212 141 -120 295 Q34 172 41 86 27 101 Q97 -35 36 -181 39 -143', '#56ccf9')
        s('-13 -269 C172 -108 212 141 -120 295 C102 146 159 11 37 -179 54 -134', '#f8fff0')
        s('27 60 Q58 -49 22 -165 Q107 -14 27 60','#9584df')
        s('8 149 Q68 68 72 7 L64 63 102 -14 Q93 92 -47 238 17 146', '#477acb')
        b('28 -159 Q104 -75 83 21', '#c1ffff', 12)
        b('-76 263 Q67 137 92 38','#b1fff6',15)
        b('29 -225 C145 -79 160 92 -38 245', '#fffbd8', 9)
        # A hooked silver spine, broken by one warm pearl at the hinge.
        s('39 -105 Q44 -11 -19 68 22 44 -9 118 Q55 66 65 -20 39 9 Q58 -22 39 -105', '#192048',INK,4)
        s('40 -63 Q44 8 -13 64 27 40 7 83 52 14 30 27', '#98f9ff')
        s('50 -12 42 42 12 70 16 24','#ffbd80', INK,4)
        s('46 -2 30 38 16 58 19 26',WHITE)
        b('6 95 Q58 39 67 -7','#e3faff',5)
        for i in range(9):
            a = p.rng.uniform(-1.1, 1.1)
            b(arc(-150, -12, 255+i*1.9, 268, 0, a-.21, a+.11), '#c1efff', 2)
    p.place()


def white_rainbow(p):
    p.sky(307,316,['#090c23','#191b44','#483a77','#6c77bb','#efa397'],.32,1.02)
    s, b = p.shape, p.brush
    for x,y,width in [(74,161,300),(317,116,184),(495,68,180),(109,204,280),(420,251,250)]:
        b([(x-width,y-20),(x,y+6),(x+width,y-25)], '#645c95', 15)
        b([(x-width*.6,y-4),(x,y+11),(x+width*.5,y)], '#dca7bd', 3)
    peaks(p,[(-20,180),(57,228),(108,177),(183,298),(218,254),(239,317),(280,275),
             (392,374),(461,190),(508,266),(595,112),(634,205)],'#393864','#826ca0')
    peaks(p,[(-10,305),(92,406),(179,317),(243,442),(268,392),(327,445),
             (432,306),(459,390),(526,301),(610,351)],'#242552','#53609a')
    for j in range(21):
        x,y = p.rng.uniform(30,530),p.rng.uniform(378,684)
        b([(x-236,y-31),(x,y),(x+242,y-72)],p.rng.choice(['#333567','#3c4887','#465294']),p.rng.uniform(5,29))
    s('-20 42 68 160 72 212 123 240 91 352 145 339 165 446 198 466 180 610 -30 755','#151737',INK,7)
    s('70 204 120 241 92 348 74 369 94 249 33 184 82 215','#353c74')
    s('85 380 146 340 156 430 127 391 80 459 115 378','#475995')
    s('630 88 559 152 543 254 496 317 492 390 445 428 483 536 628 623','#141735',INK,7)
    s('559 157 543 254 494 321 491 390 466 414 528 364 509 353 573 272 558 277 582 147','#38457c')
    pine(p,74,217,.59,.47)
    pine(p,550,263,.49,-.49)
    # A distant hairpin in the gorge; its lower leg dives behind the blade.
    colors = ('#423f98','#4694e1','#a6f8ff','#fffef1')
    wake(p,'646 -42 C303 127 104 77 231 122 C424 174 783 91 268 243',23,colors)
    b('564 -10 C384 75 136 82 226 131', '#ffc1a2',3)
    wake(p,'460 185 C302 213 -109 324 218 397 C313 416 407 413 498 473',59,colors)
    b('303 206 C59 274 -40 382 214 406','#e0bcff',6)
    b('329 228 C72 308 33 352 295 404','#8eaff4',7)
    b('168 250 C-2 327 28 440 248 436','#736ae3',4)
    p.light(97,331,122,'#6fcaff',.84)
    crescent(p,198,315,.48,.99,'#536bbd')
    crescent(p,240,345,.69,.82,'#64b8dc')
    for line, width in [('4 273 Q158 415 401 430',16),('-6 302 Q164 425 370 456',8),
                        ('18 402 Q177 480 339 459',12),('142 220 Q272 318 419 347',7)]:
        wake(p,line,width,colors)
    s('-23 497 49 524 74 592 162 598 132 690 260 742 304 874 -25 878',INK)
    s('628 392 550 435 497 548 437 574 461 652 367 693 267 864 646 858',INK)
    s('628 399 547 438 497 548 438 575 549 552 516 545 573 462','#313c71')
    s('452 618 460 654 367 694 287 834 425 704 412 698 521 626 469 647','#222951')
    s('29 548 72 597 157 600 132 656 121 623 96 644','#39467b')
    pine(p,559,536,1.05,-.6)
    pine(p,45,558,.75,.26)
    wake(p,'639 360 Q517 652 -106 760', 39, colors)
    b('613 455 Q473 665 -22 778','#7574c8',9)
    b('549 518 Q411 640 189 662','#efafaf',4)
    wake(p,'504 193 C588 305 542 530 119 632', 28, colors)
    b('523 212 Q634 457 230 595', '#bdd5ff',4)
    crescent(p,317,386,1.04,.64)
    p.light(423,423,211,'#32daff',.68)
    p.light(330,422,67,'#ffb056',.64)
    for x,y,r in [(326,423,33),(108,340,14),(524,328,22),(382,457,49),(507,492,11),(160,659,21)]:
        p.glint(x,y,r,'#fff9e0',.51)
    for _ in range(38):
        x,y = p.rng.uniform(8,584),p.rng.uniform(239,701)
        if hypot(x-340,y-398)<137:
            continue
        p.place(x,y,p.rng.uniform(.22,1),p.rng.uniform(-.8,.6))
        s('-24 4 -1 -7 15 -5 2 2',p.rng.choice(['#71d8fa','#b6bafa','#f3b798',INK]))
    p.place()


def cloud(p,x,y,k,a,light,mid,deep):
    p.place(x,y,k,a)
    p.shape('-245 63 Q-184 40 -150 4 Q-96 -49 -63 -17 C-70 -141 113 -118 70 -24 '
            'Q123 -102 182 -38 Q214 3 287 -6 Q194 53 75 47 4 112 -242 132',deep)
    p.shape('-223 53 Q-170 38 -146 3 Q-106 -41 -63 -17 C-72 -139 111 -119 70 -24 '
            'Q137 -103 186 -34 Q203 -11 274 -6 Q170 21 150 -4 Q109 -35 95 12 '
            'C51 18 11 93 -64 44 Q0 56 23 6 Q2 19 -74 2 Q-120 -11 -149 34',mid)
    p.brush('-74 -5 C-78 -95 40 -124 72 -62 C91 -18 17 2 20 -42 Q29 -64 44 -39',light,13)
    p.brush('58 -5 Q107 -90 170 -49 Q207 -15 241 -16',light,8)
    p.brush('-222 52 Q-132 -20 -101 -20 Q-66 -26 -45 7',light,7)
    p.place()


def weapon(p,x,y,angle,k,kind,accent):
    # Local origin is the guard; each weapon points towards the same sun.
    p.place(x,y,k,angle)
    s,b,o = p.shape,p.brush,p.oval
    dark,lit = mix(accent,INK,.65),mix(accent,WHITE,.55)
    s('-132 -8 16 -12 16 12 -132 8','#5a2034',INK,5)
    for j in range(7):
        b([(-111+j*14,-7),(-102+j*14,8)],'#eb9655',6)
    s('-126 0 Q-146 18 -180 -5 Q-200 -18 -232 9 Q-208 -24 -173 -19 L-186 -27 Q-142 -7 -126 0',dark,INK,3)
    b('-124 2 C-159 3 -168 -36 -228 3',accent,10)
    o(-119,0,15,15,'#f7ad43',INK,4)
    o(-119,0,8,8,dark)
    if kind=='saber':
        s('-4 -12 C69 -10 199 -12 267 -72 Q238 -15 196 15 L201 4 Q141 45 70 38 53 30 -4 24',dark,INK,6)
        s('10 0 Q156 9 262 -65 Q219 -13 145 15 L166 3 Q113 29 11 21',accent)
        s('14 -9 Q189 -11 267 -71 Q204 -13 63 -2 84 -9',WHITE)
        b('23 17 Q158 33 220 -21',lit,8)
    else:
        if kind=='halberd':
            s('7 0 Q52 26 78 57 Q33 75 -34 48 Q42 145 166 51 Q79 73 33 -4',dark,INK,6)
            s('-28 55 Q57 102 155 57 Q53 125 -28 55',lit)
            b('-25 53 Q72 109 158 54',accent,15)
        if kind=='spear':
            body = '-8 -5 45 -14 19 -31 109 -17 99 -27 251 0 99 27 109 17 19 31 45 14 -8 5'
        else:
            body = '-4 -23 172 -18 251 0 172 18 -4 23'
        s(body,dark,INK,5)
        s('0 -19 166 -16 251 0 0 0',accent)
        s('0 -20 166 -16 251 0 175 -10 157 -8 165 -12 0 -12',WHITE)
        s('0 18 158 12 249 0 167 17 0 22',accent)
        b('11 0 90 -2 247 0',lit,5)
        s('3 0 40 -10 105 0 40 10','#fcb842',INK,3)
        s('22 0 46 -6 85 0 45 3',dark)
    s('-21 0 -10 -15 -18 -40 15 -59 4 -34 29 -12 29 12 4 34 15 59 -18 40 -10 15','#a94f2d',INK,6)
    s('-14 -39 10 -51 -2 -32 22 -11 -10 -18 -5 -22','#ffd06b')
    s('-13 39 8 50 -1 32 23 8 -9 15','#ef9b3a')
    s('-20 0 3 -23 39 0 3 23','#ffce63',INK,4)
    s('-11 0 4 -14 24 0 4 14',dark,INK,3)
    s('-8 0 4 -12 18 0 3 3',accent)
    b('-8 0 2 -10 14 -4',WHITE,3)
    p.place()


def myriad(p):
    x,y = 317,374
    p.sky(x,y,['#1c122d','#482148','#a33e3b','#ff9d30','#ffdc6d'],1.9,.96)
    s,b = p.shape,p.brush
    for i in range(44):
        a = p.rng.uniform(0,tau)
        p.place(x,y,1,a)
        d = p.rng.uniform(230,550)
        s([(33,-5),(d,-33),(147,p.rng.uniform(3,28))],p.rng.choice(['#e87832','#d75426','#ffb334']))
    p.place()
    upper = ('#f59848','#9f4557','#431c42')
    lower = ('#ffbf55','#a64d46','#45203d')
    cloud(p,142,43,1.27,3.06,*upper)
    cloud(p,549,76,1.09,3.61,*upper)
    cloud(p,8,259,.93,2.17,*upper)
    cloud(p,626,360,1.12,-1.32,*upper)
    cloud(p,137,693,1.26,.31,*lower)
    cloud(p,501,661,1.28,-.47,*lower)
    # A turbulent solar corona, stroked in overlapping, uneven flares.
    for i in range(17):
        p.place(x,y,p.rng.uniform(.88,1.1),tau*i/17)
        s('165 -123 Q240 -58 197 62 Q211 27 265 -4 Q214 45 206 115 Q189 155 119 164 179 39', '#d95422')
        b('187 -108 Q224 -14 186 79 Q214 32 247 18','#ffad24',17)
    p.place()
    for r,c in [(196,'#ffaf21'),(184,WHITE),(171,'#f4931f'),(159,'#b33c23'),(146,'#6a2130')]:
        p.oval(x,y,r,r,c)
    for i in range(3):
        a = i*tau/3
        b(arc(x,y,212,210,0,a,a+1.8),'#fff193',8)
        b(arc(x,y,164,164,0,a+.3,a+1.9),'#ffe76f',5)
    for i in range(12):
        p.place(x,y,1,i*tau/12)
        s('28 -9 Q128 -49 149 6 Q117 -7 91 16 L109 16 Q72 35 18 19','#ed5f21')
        b('0 0 Q111 -37 141 3','#ffce36',12)
    p.place()
    arms = [(132,190,'halberd','#49bff9'),(463,144,'spear','#cb76ff'),
            (511,576,'saber','#ff493b'),(96,568,'jian','#16f9bd')]
    for u,v,kind,tint in arms:
        angle = atan2(y-v,x-u)
        k = hypot(x-u,y-v)/270
        p.place(u,v,k,angle)
        wake(p,'-222 75 Q-101 -107 56 -51 Q143 -14 247 1',24,(mix(tint,INK,.6),tint,mix(tint,WHITE,.45),WHITE))
        b('-211 -108 Q-96 98 157 28',tint,9)
        b('-96 -140 Q-64 -69 109 -42',tint,6)
        weapon(p,u,v,angle,k,kind,tint)
        p.light(u,v,88,tint,.34)
    p.light(x,y,177,'#ff8d09',1)
    for i in range(15):
        p.place(x,y,p.rng.uniform(.59,1.31),i*tau/15)
        s('-22 1 44 -8 99 -18 69 -3 165 9 38 16', '#ffcc32')
        b('0 0 30 7 106 8',WHITE,11)
    p.place()
    p.oval(x,y,58,58,'#ffda35')
    p.oval(x,y,42,42,WHITE)
    p.light(x,y,171,'#ffbd38',.97)
    p.glint(x,y,139,'#fffdef',.19)
    cloud(p,336,754,1.18,-.18,'#ef8f46','#582641','#241832')
    cloud(p,33,793,1.4,.11,'#b23d36','#411d3c','#161427')
    cloud(p,653,764,1.42,-.42,'#da603a','#411d3c','#161427')
    for i in range(52):
        a,r = p.rng.uniform(0,tau),p.rng.uniform(150,417)
        p.place(x+r*cos(a),y+r*sin(a),p.rng.uniform(.2,1.3),a-.48)
        s('-14 0 2 -4 16 1 4 3',p.rng.choice(['#ffdc70','#ff8040',WHITE]))
    p.place()
    for u,v in [(100,569),(459,142),(470,263),(207,381),(266,176),(512,576)]:
        p.glint(u,v,19,WHITE,.39)


def seal(sun):
    p = Ink(41,128)
    s,b,o = p.shape,p.brush,p.oval
    accent, dark = ('#ffac2c','#721631') if sun else ('#64e8ff','#25225b')
    p.place(64,64,1,-.30)
    s('-32 -43 32 -43 32 44 -32 44','#ab6534',INK,4)
    s('-28 -37 29 -37 29 36 -28 36','#ffdc90')
    for y in [-41,41]:
        s([(-46,y-5),(46,y-5),(46,y+5),(-46,y+5)],'#f6bd5b',INK,3)
        s([(-38,y-8),(38,y-8),(38,y+8),(-38,y+8)],dark,INK,3)
        s([(-34,y-5),(34,y-5),(34,y+2),(-34,y+2)],accent)
        b([(-30,y-3),(0,y-4),(29,y-3)],WHITE,2)
    s('-34 -5 34 -5 34 5 -34 5',dark,INK,3)
    s('-22 9 -2 15 -27 42 -26 30 -39 31',accent,INK,3)
    s('20 6 4 17 23 42 24 31 39 33',dark,INK,3)
    o(0,0,28,28,'#ffbe49',INK,4)
    o(0,0,23,23,dark,INK,2)
    if sun:
        for j in range(8):
            p.place(64,64,1,j*pi/4+.19)
            s('4 -5 20 0 5 4',accent)
        o(0,0,10,10,WHITE)
    else:
        s('-1 -20 C27 -3 13 16 -17 15 Q11 0 -1 -20',accent)
        s('-1 -20 C24 -4 11 13 -17 15 Q15 3 -1 -20',WHITE)
        b('-20 3 Q-6 -5 5 0',WHITE,4)
        b('-15 9 Q-9 4 2 5',accent,3)
    return p.finish()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check',action='store_true')
    parser.add_argument('--redraw',action='store_true',help='replace these six images explicitly')
    args = parser.parse_args()
    for i,(name,draw) in enumerate([('BaiHongLueYing',white_rainbow),('WanXiangLiuGuang',myriad)]):
        card = ROOT/'cards'/(name+'.png')
        icon = ROOT/'relics'/('Recipe'+name+'.png')
        outline = icon.parent/'outline'/icon.name
        if not args.check:
            page = Ink(617+i)
            draw(page)
            recipe = seal(i)
            white = Image.new('RGBA',recipe.size,'white')
            white.putalpha(recipe.getchannel('A'))
            for image, target in [(page.finish(),card),(recipe,icon),(white,outline)]:
                if args.redraw or not target.exists():
                    image.save(target)
        with Image.open(card) as plate, Image.open(icon) as color, Image.open(outline) as mask:
            assert plate.mode == color.mode == mask.mode == 'RGBA'
            assert plate.size == (600,844) and plate.getchannel('A').getextrema()==(255,255)
            assert color.size == mask.size == (128,128) and color.getchannel('A').getextrema()==(0,255)
            assert mask.getextrema()[:3] == ((255,255),)*3
            assert color.getchannel('A').tobytes() == mask.getchannel('A').tobytes()
            print('PASS',name,'opaque plate + transparent scroll, matching white outline')


if __name__ == '__main__':
    main()
