"""Five original Rule portraits and four HUD stamps. Never replace existing paintings."""
from math import cos
from PIL import Image, ImageDraw
from rule_art import (X, Y, art, np, sin, pi, rng, u, ink, honey, sun, ivory, sea, mint, ice,
                      brush, stroke, path, poly, oval, bead, star, glow, canvas, line,
                      cloud_streak, arrow, finish)
from parity_art import save, wave, warm, cool, iron, red, fire, blue


def wing(x, y, size, far):
    def p(i, j):
        return x + size*(i+.38*j), y + size*(j-.46*i)

    def shape(c, *nodes, width=0):
        poly([p(*k) for k in path(*nodes)], c, ink if width else None, width*size)

    a,b,c = (blue, sea, mint) if far else ('#6f2630', honey, ivory)
    for d in [-1, 1]:
        for i in range(3):
            h = d*(144-i*29)
            t = -64-i*51
            shape(a,(40,0),(23,h*.67,t+32,h,t,h),(t+24,h*.71,t-7,h*.55),(-84,d*18,-8,0),width=6)
            shape(b,(37,0),(11,h*.66,t+12,h,t,h),(t+42,h*.62),(-26,h*.36))
            shape(c,(28,0),(-5,h*.7,t,h),(t+35,h*.84,12,h*.63))
            shape(iron,(20,0),(t+41,h*.72),(t+40,h*.45))
        stroke([p(*k) for k in path((53,d*5),(96,d*7,98,d*73,154,d*37))],6,c)
        bead(*p(146,d*41),7*size)
    for i in range(7):
        xx = i*24-104
        r = (13+i*3 if i < 5 else 24) * size
        oval(*p(xx,0),r*1.33,r,iron,ink,4*size)
        oval(*p(xx,-7),r,r*.66,b,ink,2)
    bead(*p(48,0),25*size,far)
    star(*p(38,-10),13*size,c)


def double():
    for i in (150,250,356):
        wave(cool,(-40,i),(180,i+36,346,i-153,560,i-211))
    wing(165,163,.73,True)
    wing(318,192,.97,False)
    glow(357,165,54,sun,.57)
    brush(8,ivory,(17,326),(296,360,452,154,518,70))


def shield():
    wave(warm,(-24,266),(93,236,134,176,171,22))
    for x,y in [(152,114),(115,193),(143,263)]:
        arrow(x,y,-.39,.94)
    for i in range(3):
        a,b = 292+i*36,96+i*48
        poly(path((a,b),(a+54,b-76,a+68,b-26),(a+81,b-32,a+56,b+44),(a+38,b+4),(a-21,b+41)),iron,ink,7)
        brush(7,honey,(a,b),(a+73,b-58,a+70,b+16))
    poly(path((110,193),(156,54,258,82,297,30),(379,130,400,216,297,320),(183,318,120,254,110,193)),blue,ink,11)
    for x,y,s in [(218,123,48),(184,207,54),(321,191,58),(263,256,57),(260,170,70)]:
        pts = [(x+s*cos(i*pi/3-.15),y+s*sin(i*pi/3-.15)) for i in range(6)]
        poly(pts,'#16444b',ink,7)
        poly([pts[0],(x-12,y+12),pts[2],*pts[3:]],sea)
        poly([*pts[2:],(x-19,y-26)],'#61ccb3')
        line(pts[2:6],mint,4)
    bead(248,167,32)
    wave(cool,(332,347),(38,293,74,74,354,9))
    star(125,190,29,ivory)
    glow(128,187,44,sun)


def duel():
    for d, palette in [(-1,cool),(1,warm)]:
        def p(a,b):
            return 244-d*(a-.12*b), 173+d*(b+.39*a)

        def plate(c,*nodes,w=0):
            poly([p(*k) for k in path(*nodes)],c,ink if w else None,w)

        base,hot,glint = palette
        for i in range(4):
            j = i*35
            plate(iron,(51+j,-22),(136+j,-136),(119+j,-47),(182+j,19),(133+j,97),(39+j,33),w=6)
            plate(base,(55+j,-24),(127+j,-117),(109+j,-36),(151+j,4),(108+j,12))
            plate(hot,(62+j,-26),(129+j,-122),(82+j,-23),(129+j,0))
        plate(base,(194,5),(54,-1,76,-126),(25,-47,119,78),(159,88),w=7)
        plate(hot,(85,-41),(74,-69,76,-119),(54,-53,115,23))
        plate(iron,(134,14),(86,15,42,55,0,0),(36,104,167,66),w=7)
        plate(glint,(1,0),(33,46,62,36),(30,52,1,0))
        plate(glint,(113,23),(146,17),(145,44,113,23))
        star(*p(137,28),11,ivory)
        glow(*p(137,28),27,hot,.69)
        wave(palette,p(330,36),p(190,152)+p(56,144)+p(-7,3))
    for i in range(17):
        a = u(-pi,pi)
        poly([(243,174),(252,185),(244+u(51,157)*cos(a),178+u(74,188)*sin(a))],rng.choice([sun,honey,ivory]))
    star(244,176,60,ivory)
    glow(244,176,68,honey)


def gate():
    for i in range(9):
        t = i/9
        a,b = 50+119*t, 355-125*t
        poly([(a,b),(488-t*183,b-36),(466-t*168,b-26),(a+6,b+14)],iron,ink,4)
        line([(a,b),(471-t*168,b-34)],honey,2)
    for d in [-1,1]:
        def p(i,j):
            return 236+d*i+.12*j, 164+j-.16*i*d
        def face(col,*nodes,w=0):
            poly([p(*k) for k in nodes],col,ink if w else None,w)
        face(blue,(90,-81),(123,-95),(146,109),(78,122),w=8)
        face('#13404a',(113,-85),(47,-145),(22,153),(137,112),w=7)
        face(sea,(47,-137),(25,151),(63,113),(71,-88))
        face(iron,(71,-92),(104,-69),(109,84),(62,116))
        for j in (-81,76):
            face(honey,(32,j),(116,j*.74),(116,j*.74+8),(30,j+14),w=3)
        line([p(44,-136),p(23,145)],ivory,5)
        face(iron,(6,-72),(113,-106),(194,-151),(164,-93),(95,-66),w=6)
        line([p(7,-74),p(110,-106),p(193,-149)],sun,4)
        bead(*p(70,15),17)
        x,y = p(71,42)
        oval(x,y,14,21,ink,sun,4)
    glow(250,191,83,sun)
    wave(warm,(237,166),(275,281,95,252,-42,401))
    star(242,182,39,ivory)


def link(x,y,r,palette,front=False):
    pts = []
    for a in np.linspace(.13*pi, (1.02 if front else 2.13)*pi, 85):
        i,j = cos(a)*r,sin(a)*r*.66
        pts.append((x+.87*i+.5*j,y-.5*i+.87*j))
    for w,c,off in [(.47,ink,0),(.37,palette[0],0),(.23,palette[1],-.06),(.045,palette[2],-.135)]:
        line([(i,j+r*off) for i,j in pts],c,r*w)


def chain():
    wave(cool,(-24,177),(137,-12,189,232,488,33))
    for i in range(3):
        x,y = 108+i*141,251-71*i
        link(x,y,102,warm if i==1 else cool)
        if i: link(x-141,y+71,102,cool if i==1 else warm,True)
    for x,y in [(177,212),(305,150)]:
        bead(x,y,19)
        star(x-6,y-6,24,ice)
        glow(x,y,37,mint,.69)
    wave(warm,(44,399),(156,253,378,369,511,115))


def badge(i):
    art.im = Image.new('RGBA',(256,256))
    art.draw = ImageDraw.Draw(art.im)
    if i == 0:
        poly([(26,116),(48,65),(20,54),(95,9),(75,51),(104,55)],fire,ink,7)
        poly([(30,112),(67,56),(41,51),(91,16),(58,47),(89,57)],sun)
        star(76,54,25,ivory)
    elif i == 1:
        for x,y,c in [(49,52,mint),(79,79,sun)]:
            poly([(x-38,y-17),(x+23,y-39),(x+40,y-17),(x-20,y+41),(x-11,y+1)],c,ink,6)
            bead(x+1,y-7,12)
    elif i == 2:
        for d in [-1,1]:
            poly([(64+d*47,29),(64+d*9,9),(64+d*9,115),(64+d*47,90)],sea,ink,6)
            line([(64+d*9,14),(64+d*9,108)],sun,6)
            bead(64+d*29,62,10)
        star(64,57,24,ivory)
    else:
        link(43,79,34,cool)
        link(84,50,34,warm)
        link(43,79,34,cool,True)
    return art.im


if __name__ == '__main__':
    for i,(name,draw) in enumerate([('GongBei',double),('FangBei',shield),('Dou',duel),('Guan',gate),('Lian',chain)]):
        colors = [cool,warm,warm,warm,cool][i]
        canvas(715+i,[ink,iron,*colors],np.exp(-((X-236)/191)**2-((Y-167)/135)**2))
        for _ in range(9):
            y = u(-12,456)
            cloud_streak(u(9,39),rng.choice([iron,ink,colors[0]]),(-70,y),(202,y-39,568,y-173))
        draw()
        save('cards',name+'XianGu',finish())
    for i,name in enumerate(['RuleNextHitPower','RuleAmplifyPower','RuleGatePower','RuleLinkPower']):
        image = badge(i)
        for suffix,size in [('',88),('_p',32)]:
            save('powers',name+suffix,image.resize((size,size),Image.Resampling.LANCZOS))
