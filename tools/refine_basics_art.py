"""Twelve original refinement paintings. Offline, no image inputs.

python -B tools/refine_basics_art.py [CardName ...]
Requires Pillow and NumPy. Only missing sources are created, never replaced.
Coordinates are brush strokes on a 500 x 380 sheet, not game UI coordinates.
"""
import argparse
import math
import random
from contextlib import contextmanager
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


DEST = Path(__file__).resolve().parents[1] / 'assets/images/cards'
S = 3
SIZE = (500*S, 380*S)
INK = '17141f'
GOLD = '412031 8c4331 c47a35 f2b947 ffe7a1'.split()
RED = '35142a 7f1f32 bf3425 f8672d ffcc62'.split()
NIGHT = '100f1e 201e31 393148 635472 ab7986'.split()
TURQ = '0e2233 194255 207681 41b7b0 b5ffe1'.split()
JADE = '0e2429 164442 32765a 6dbf5d e4ff9b'.split()
FROST = '132345 234772 347ba5 6fcfe4 e2fff7'.split()
IVORY = '301e33 775052 ad8372 e2bb80 fff2c2'.split()
VIOLET = '251636 462056 763795 c75ab8 ffb7e1'.split()
R = random.Random()
xf = (1, 0, 0, 1, 0, 0)


@lru_cache(None)
def rgb(col):
    return tuple(bytes.fromhex(col))


def at(x, y):
    a,b,c,d,u,v = xf
    return (x*a+y*c+u, x*b+y*d+v)


@contextmanager
def pose(x, y, angle=0, scale=1, squash=1):
    """Lay down a stroke in a rotated local frame, e.g. along a wing vein."""
    global xf
    old = xf
    co,si = math.cos(math.radians(angle))*scale, math.sin(math.radians(angle))*scale
    u,v = at(x,y)
    a,b = at(x+co,y+si)
    c,d = at(x-si*squash,y+co*squash)
    xf = a-u,b-v,c-u,d-v,u,v
    try:
        yield
    finally:
        xf = old


def curve(data):
    # A pair gives a corner, four numbers a sweep, six an inflected curve.
    p = [data[0]]
    for z in data[1:]:
        if len(z)==2:
            p.append(z)
            continue
        x,y=p[-1]
        for i in range(1,21):
            t=i/20
            s=1-t
            a,b,c,d=z[:4]
            if len(z)==4:
                p.append((s*s*x+2*s*t*a+t*t*c,s*s*y+2*s*t*b+t*t*d))
            else:
                p.append((s**3*x+3*s*s*t*a+3*s*t*t*c+t**3*z[4],
                          s**3*y+3*s*s*t*b+3*s*t*t*d+t**3*z[5]))
    return p


def page(points):
    return [(round(x*S),round(y*S)) for x,y in (at(*p) for p in points)]


def paint(col, *data, edge=None, w=2.6):
    pp=page(curve(data))
    brush.polygon(pp,fill=rgb(col))
    if edge:
        brush.line(pp+[pp[0]], fill=rgb(edge), width=max(1,round(w*S*math.hypot(*xf[:2]))),joint='curve')


def ink(col,*data,w=3):
    paint(col,*data,edge=INK,w=w)


def stroke(col,w,*data,end=0,belly=0):
    pts=curve(data)
    left=[]
    right=[]
    for i,(x,y) in enumerate(pts):
        u,v=pts[max(0,i-1)]
        a,b=pts[min(len(pts)-1,i+1)]
        t=i/(len(pts)-1)
        r=((1-t)*w+end*t+belly*math.sin(t*math.pi))*.5/max(.01,math.hypot(a-u,b-v))
        dx,dy=(v-b)*r,(a-u)*r
        left.append((x+dx,y+dy))
        right.append((x-dx,y-dy))
    brush.polygon(page(left+right[::-1]),fill=rgb(col))


def oval(col,x,y,a,b=None):
    b=a if b is None else b
    k=.5523
    paint(col,(x-a,y),(x-a,y-b*k,x-a*k,y-b,x,y-b),(x+a*k,y-b,x+a,y-b*k,x+a,y),
          (x+a,y+b*k,x+a*k,y+b,x,y+b),(x-a*k,y+b,x-a,y+b*k,x-a,y))


def glow(x,y,size,col,amount=.5):
    x,y=at(x,y)
    r=max(1,int(size*S*math.hypot(*xf[:2])))
    a=np.linspace(-1,1,r*2,dtype=np.float32)**2
    mask=Image.fromarray((255*amount*(1-np.minimum(1,np.sqrt(a[:,None]+a)))**2).astype('uint8'))
    l,t=round(x*S-r),round(y*S-r)
    canvas.paste(rgb(col),(l,t,l+2*r,t+2*r),mask)


def start(seed,base,light,x,y):
    global canvas,brush,rng
    R.seed(seed)
    rng=np.random.default_rng(seed)
    canvas=Image.new('RGB',SIZE,rgb(base))
    brush=ImageDraw.Draw(canvas)
    glow(x,y,670,light,1)


def finish():
    """Dry edges, paper tooth and a very short reflected-light falloff."""
    def noise(a,b):
        grid=rng.standard_normal((b,a),dtype=np.float32)
        return np.asarray(Image.fromarray(grid).resize(SIZE,Image.Resampling.BICUBIC))
    def tooth():
        return 1.65*noise(70,54)+.98*noise(212,160)+.52*noise(800,595)
    h,w=SIZE[::-1]
    y,x=np.ogrid[:h,:w]
    im=np.asarray(canvas)[np.clip(np.rint(y+tooth()).astype(int),0,h-1),
                          np.clip(np.rint(x+tooth()).astype(int),0,w-1)]
    # Break large flat fields into crossed brush marks; keep the silhouette sharp.
    streaks=noise(38,192)
    streaks=streaks[(y+x//2)%h,x]
    dry=noise(192,43)[y,(x-y)%w]
    grain=6*noise(16,12)+4*noise(54,47)+4*streaks+2*dry+5*noise(352,266)+13*noise(w,h)
    v=((x/w-.5)**2+(y/h-.5)**2).astype('f')
    out=im.astype('f')*(1.06-.53*v[...,None]) + grain[...,None]
    light=Image.fromarray(np.maximum(out-148,0).astype('uint8')).filter(ImageFilter.GaussianBlur(9*S))
    out+=np.asarray(light)*.28
    return Image.fromarray(np.clip(out,0,255).astype('uint8')).resize((500,380),Image.Resampling.LANCZOS).convert('RGBA')


def wash(col,x,y,deg,length,width,hook=0):
    # Split ends follow the direction of the brush.
    with pose(x,y,deg):
        for j in range(18):
            m=R.uniform(-width,width)
            z=length*R.uniform(.62,1.24)
            stroke(col,0,(R.uniform(-.12,.12)*length,m*.45),(z*.42,hook+m,z,m*.5),belly=R.uniform(.5,width*.44))


def chip(x,y,deg,scale,pal):
    with pose(x,y,deg,scale):
        ink(pal[1],(-14,-3),(6,-11),(16,-3),(9,10),(-4,8),w=2)
        paint(pal[3],(-14,-3),(6,-11),(16,-3),(3,-2),(-4,8))
        paint(pal[4],(-14,-3),(6,-11),(2,-6))
        paint(pal[2],(3,-2),(16,-3),(3,6))


def sparks(x,y,angle,spread,count,dist,cols):
    for _ in range(count):
        with pose(x,y,angle+R.uniform(-spread,spread)):
            r=R.uniform(dist*.25,dist)
            w=R.uniform(.8,3.7)
            paint(R.choice(cols),(r,0),(r+w*1.6,-w*.6),(r+w*R.uniform(2,8),0),(r+w,w*.6))


def eye(x,y,deg,r,pal,slit=True):
    with pose(x,y,deg,r/20):
        oval(INK,0,0,24,21)
        oval(pal[1],0,0,20,17)
        oval(pal[3],1,2,17,14)
        paint(pal[4],(-14,4),(1,14,16,-4),(9,20,-11,16,-14,4))
        if slit:
            paint(INK,(2,-16),(11,-5,9,6,3,15),(-5,6,-4,-11,2,-16))
        oval('fffad9',-6,-6,5,4)
        oval('fffad9',-11,1,1.6)


def feeler(x,y,a,s,pal):
    with pose(x,y,a,s):
        stroke(INK,10,(0,0),(26,-67,102,-70,126,-38),(137,-20,119,-12,116,-28),end=1)
        stroke(pal[3],3,(-1,-2),(30,-69,100,-70,126,-40))
        paint(pal[4],(123,-40),(130,-28),(111,-49))


def leg(pal,origin,knee,tip,claw,width=15):
    x,y=knee
    a,b=tip
    stroke(INK,width*1.52,origin,knee,end=width*.9)
    stroke(pal[2],width,origin,knee,end=width*.49)
    stroke(pal[3],width*.4,origin,(x,y-width*.28))
    oval(INK,x,y,width*.66)
    oval(pal[2],x,y,width*.46)
    oval(pal[4],x-2,y-2,width*.22)
    stroke(INK,width*.94,knee,tip,end=width*.46,belly=width*.38)
    stroke(pal[1],width*.63,knee,tip,end=width*.26,belly=width*.18)
    stroke(pal[3],width*.25,(x-2,y-2),(a-3,b-3))
    stroke(INK,width*.58,tip,(a+(claw[0]-a)*.2,claw[1],*claw),belly=width*.21)
    stroke(pal[3],width*.25,tip,(a+(claw[0]-a)*.2,claw[1],*claw))


def plate(x,y,a,r,pal,squash=1):
    """A chitin scale, pointing to the left."""
    with pose(x,y,a,r/50,squash):
        ink(pal[0],(-66,17),(-32,-51,4,-52,38,-27),(56,-5,42,29,12,38),(-11,42,-18,19,-66,17))
        paint(pal[2],(-60,14),(-29,-42,6,-50,35,-26),(45,-14,37,-5,24,6),(11,14,-23,1,-60,14))
        paint(pal[1],(-48,14),(-11,-2,28,14,41,-15),(41,25,14,36),(-1,35,-27,11,-48,14))
        paint(pal[3],(-54,7),(-25,-34,2,-46,29,-27),(11,-29,-16,-14,-24,-3),(-20,-14),(-30,-8))
        stroke(pal[4],1,(-42,-8),(-9,-40,6,-36,23,-29),belly=5)
        stroke(pal[3],5,(39,-14),(40,10,21,26))
        stroke(INK,3,(-24,13),(-3,4,5,-7))
        stroke(pal[3],2,(-7,7),(0,7,12,1))


def plume(x,y,deg,s,cols):
    with pose(x,y,deg,s):
        paint(cols[0],(-30,0),(-63,-60,16,-67,-18,-121),(13,-108,15,-84),(47,-124,18,-135,45,-176),
              (29,-128,88,-93,53,-64),(75,-74,76,-98),(90,-37,55,-1,13,10))
        paint(cols[1],(-24,1),(-52,-46,16,-60,-6,-100),(17,-79,9,-61),(46,-73,31,-116,44,-135),
              (39,-105,73,-78,37,-39),(55,-44,67,-60),(55,-18,38,2,7,1))
        paint(cols[2],(-11,0),(-25,-30,14,-39,5,-65),(18,-60,19,-44),(31,-53,41,-72,41,-91),
              (58,-45,21,-30,28,-9),(42,-22),(25,7,4,1))
        stroke(cols[1],3,(-48,-53),(-35,-84,-3,-72,-26,-132),belly=2)


FIRE = ('bf3024','ff8326','ffe890')


def CuiHuoGu():
    """A split-winged ember beetle fans a new flame towards the upper right."""
    start(17,'101728','973239',335,122)
    wash('302037',-65,82,-13,391,93,77)
    wash('501f2c',129,393,-21,482,72,23)
    glow(387,126,185,'ff8b20',.9)
    plume(398,189,25,1.43,('9d242b','df4323','ffad30'))
    plume(358,180,8,1.17,FIRE)
    sparks(328,210,-51,86,38,241,FIRE)
    # Raking light shines through the two layers of the wing.
    ink('671e32',(193,194),(57,182,-25,111,-12,25),(113,27,157,76,193,194))
    paint('d74525',(163,171),(92,139,38,108,2,36),(88,46,142,84,163,171))
    paint('ffac36',(145,147),(61,93,26,53),(116,86,145,147))
    for n in range(3):
        stroke('50172a',5,(178,181),(117+n*28,95,19+n*37,40+n*11))
    ink(RED[0],(182,196),(114,111,135,31,207,-25),(185,26,267,69,222,171))
    paint(RED[2],(183,179),(131,100,157,45,196,-5),(169,56,248,64,213,156))
    stroke(RED[4],3,(201,154),(226,74,163,59,198,0),belly=11)
    leg(RED,(224,215),(115,227),(71,302),(94,308))
    leg(GOLD,(241,231),(235,312),(300,353),(327,329))
    leg(RED,(284,215),(365,282),(426,257),(430,214),19)
    leg(GOLD,(277,200),(390,219),(420,192),(411,179),12)
    for i in range(5):
        plate(86+i*31,289-i*18,-26,26+10*i,GOLD if i<3 else RED,1.15)
    # Big near elytron drawn backwards like a cocked flint.
    ink(RED[0],(238,204),(145,239,61,210,-32,159),(35,168,94,76,185,124),(216,138,243,173,238,204),w=5)
    paint(RED[2],(225,184),(166,170,87,213,-5,163),(47,173,108,93,179,128),(202,139,221,168,225,184))
    paint(RED[3],(42,161),(93,136,151,101,194,148),(157,130,95,173,64,166),(77,160))
    stroke(RED[4],2,(51,156),(113,124,162,101,211,158),belly=6)
    stroke(GOLD[2],5,(231,190),(174,200,63,225,1,167))
    for i in range(4):
        stroke(RED[0],4,(177-21*i,187+i),(145-21*i,189,129-21*i,168+i))
    feeler(269,161,-48,.89,GOLD)
    feeler(291,155,-6,.72,RED)
    plate(242,196,-24,67,RED,1.25)
    plate(294,173,-13,52,NIGHT,1.18)
    ink(GOLD[2],(294,151),(310,116,348,129,361,90),(369,127,345,152,323,168))
    paint(GOLD[4],(301,151),(318,128,346,132,360,102),(357,127,325,131,322,146))
    eye(306,175,-30,17,GOLD)
    ink(RED[2],(312,203),(360,171,347,206,388,161),(374,224,341,221,312,203))
    stroke('ffcc60',5,(329,197),(371,196,381,173))
    glow(364,153,81,'ffb023',.75)
    plume(355,176,36,.66,('ff7120','ffca35','fff9bc'))
    sparks(363,153,-93,66,15,128,('fff8af','ffa531'))
    wash('171424',-36,386,-16,221,32,-50)


def WenLuGu():
    """A copper-shelled hearth bug cradles the coals under a vented carapace."""
    start(24,'101826','4d706d',144,138)
    wash('2f4e55',-41,200,-35,330,46,-34)
    wash('182631',249,38,21,320,57,-25)
    wash('27313a',-31,291,3,546,80,11)
    glow(239,296,198,'ee6529',.9)
    for i in range(15):
        chip(R.randint(9,488),R.randint(326,415),R.uniform(-37,20),R.uniform(.9,3.6),NIGHT)
    for x,y,s in ((180,107,.75),(259,111,1.03),(326,137,.6)):
        plume(x,y,-18,s,('8a5140','de813d','ffcc64'))
    for n in (-1,1):
        with pose(249,213,90,1,n):
            leg(GOLD,(-24,112),(-67,176),(52,210),(78,192),25)
            leg(TURQ,(16,100),(19,167),(94,149),(98,121),32)
            leg(GOLD,(-19,54),(60,111),(100,67),(69,42),23)
    # Doubling the base lip makes the glow read as a furnace rather than a light bulb.
    ink('401f29',(89,132),(100,48,366,45,389,152),(385,224,310,305,204,277),(139,265,80,194,89,132),w=6)
    paint('e55324',(111,143),(195,190,324,190,369,139),(369,222,309,274,238,268),(140,258,117,196,111,143))
    paint('ffc346',(125,167),(214,223,332,203,357,167),(317,282,165,276,125,167))
    paint('fff7a4',(160,203),(218,229,296,217,326,203),(276,264,189,249,160,203))
    for i in range(7):
        x=108+i*44
        h=1-abs(i-3)/3
        u=x+(3-i)*17
        ink('49252a',(x-8,140),(x-14+h*7,189+h*32,u-13,222+h*54),(u+20,229+h*46),
            (u+9,192,x+22,192,x+12,148))
        stroke('d18943',4,(x-7,148),(x-9,199,u-6,233+h*37))
    ink(GOLD[0],(85,165),(133,244,315,276,376,169),(365,267,237,302,142,240),(113,226,85,165))
    stroke('bf6431',8,(107,201),(204,297,351,246,371,182))
    ink('163033',(78,141),(96,18,350,22,396,138),(383,231,116,227,78,141),w=5)
    paint('335659',(101,144),(116,63,311,35,372,118),(305,174,183,182,101,144))
    paint('66917f',(117,127),(155,68,247,77,293,76),(247,78,174,177,117,127))
    for i in range(4):
        x=129+i*70
        stroke(INK,15,(x,183-abs(2-i)*8),(x-42+i*23,112,180+i*37,83))
        stroke(GOLD[3],5,(x-2,181-abs(2-i)*8),(x-44+i*23,112,178+i*37,83))
    with pose(235,94,4):
        oval(INK,0,0,102,34)
        oval(GOLD[2],0,-4,98,28)
        oval('68262a',0,-8,86,21)
        oval('f8772c',0,-4,80,17)
        oval('ffe38a',0,-6,67,13)
        stroke('fff8b9',3,(-86,-16),(-25,-44,62,-22,82,-13))
    glow(230,84,120,'ff8c29',.6)
    ink(GOLD[1],(70,116),(88,203,343,235,399,123),(419,236,93,249,70,116),w=4)
    stroke(GOLD[4],4,(74,127),(107,204,343,222,396,136))
    plate(219,254,13,60,TURQ,1.04)
    feeler(189,249,192,.72,GOLD)
    feeler(252,250,39,.63,GOLD)
    for x in (191,240):
        eye(x,263 if x<220 else 270,8,13,GOLD,False)
        stroke(INK,8,(x-17,251+(x-191)*.15),(x+3,269+(x-191)*.15,x+23,255+(x-191)*.15))
    sparks(234,93,-86,56,17,120,('ffc758','fc9639'))
    glow(205,309,81,'ff8925',.53)


def FengMo():
    """An oblique, counter-rotating pair of jade millstones pulverizes cinnabar."""
    start(32,'0f1628','398483',267,137)
    for i in range(4):
        wash(('214653','26636b','275461','204453')[i],-25,94*i+72,-17,560,31,(-1)**i*84)
    with pose(257,200,-23):
        for radius in (314,266,225):
            stroke('6bc2b9',0,(-radius,-19),(-radius,-170,radius,-167,radius,4),belly=R.randint(4,16))
        for i in range(14):
            chip(R.randrange(-229,215),R.choice([-1,1])*R.randrange(51,147),R.randrange(-32,44),R.uniform(.28,1),GOLD)
        oval(INK,0,21,175,84)
        oval('1c3b48',0,14,169,79)
        oval('62958a',0,-1,162,66)
        oval('381d29',0,0,150,61)
        oval('db482a',0,3,138,52)
        oval('ffbb42',0,0,103,46)
        for i in range(15):
            a=math.radians((i+1)*180/16)
            x=160*math.cos(a)
            y=72*math.sin(a)
            stroke(INK,7,(x,y),(x-20,y+22))
            stroke('9cd6a9',3,(x+7,y),(x-14,y+21))
        for _ in range(22):
            chip(R.randrange(-158,139),R.randrange(10,54),R.randrange(-15,33),R.uniform(.37,1.05),RED)
        # The off-center spindle is a curling larva with a blade on each tergite.
        oval(INK,-8,-30,145,70)
        oval('294957',-5,-34,140,66)
        oval('559488',-6,-43,135,54)
        oval('153244',-5,-43,92,40)
        for i in range(9):
            a=i*40
            with pose(-8,-45,0,1,.52):
                with pose(0,0,a):
                    ink('3b7067',(23,-51),(88,-84,136,-47,183,5),(136,-23,91,29,44,8))
                    paint('8bd1ae',(43,-47),(96,-74,151,-25,168,-6),(106,-40,87,2,61,0))
                    stroke('d8f9be',4,(49,-51),(104,-73,144,-24,177,-2))
        plate(-40,-62,10,38,TURQ)
        plate(5,-64,19,45,TURQ)
        plate(36,-49,49,34,GOLD)
        eye(42,-50,25,12,RED)
        stroke('ffe99d',1,(-203,21),(-101,111,191,31,202,-5),belly=8)
        for i in range(6):
            r=176+20*i
            stroke(('4db4ab','9fe4bf','397f81')[i%3],0,(r,-47),(r+22,90+i*18,-r+12,178+i*12,-r,-25),belly=R.randint(9,24))
        stroke('ecffd1',0,(229,-68),(330,116,-231,186,-237,14),belly=6)
        sparks(-115,22,162,32,22,167,('ffde6d','ef7637','fff6a9'))
        sparks(91,16,-11,21,18,162,FIRE)
        for n in range(8):
            chip(R.choice([-1,1])*R.randint(133,244),R.randint(22,134),R.randint(-30,38),R.uniform(.42,1.4),RED)
        glow(-93,42,88,'ffad33',.64)


def leaf(x,y,a,s,pal,bend=1):
    with pose(x,y,a,s,bend):
        ink(pal[0],(0,0),(35,-71,102,-41,154,-79),(113,-27,106,24,0,0))
        paint(pal[2],(5,-1),(50,-62,102,-41,145,-72),(107,-27,39,-10,5,-1))
        paint(pal[1],(5,0),(77,-9,107,-35,139,-64),(90,10,99,6,5,0))
        stroke(pal[3],2,(10,-7),(51,-59,103,-44,149,-75),belly=4)
        stroke(pal[4],4,(6,-3),(74,-17,123,-42,147,-71))
        for i in range(3):
            stroke(pal[0],2.5,(38+i*21,-13-i*8),(64+i*20,-10-i*7,81+i*14,-12-i*9))


def drop(x,y,deg,r,pal):
    with pose(x,y,deg,r/35):
        ink(pal[1],(0,-88),(-5,-46,-43,-28,-36,5),(-29,51,26,45,34,11),(47,-21,6,-44,0,-88))
        paint(pal[3],(1,-69),(-4,-38,-41,-28,-29,6),(-21,40,23,39,31,5),(41,-20,3,-42,1,-69))
        paint(pal[2],(1,-50),(-11,-26,-32,-13,-20,5),(-8,24,18,12,23,-3),(29,-17,5,-38,1,-50))
        stroke(pal[4],0,(-26,4),(-19,31,16,35,29,5),belly=11)
        stroke('fffed8',2,(-24,0),(-29,-18,-9,-29,-5,-45),belly=7)
        oval('ffffe1',-11,-10,4)
        oval(pal[4],18,-1,3)


def NingCuiGu():
    """An orchid mantis distills the nectar from two stems into one amber drop."""
    start(61,'1a1129','88416a',262,175)
    glow(342,135,240,'ccb984',.6)
    for i in range(9):
        leaf(R.randint(0,475),420,-R.randint(31,138),R.uniform(.77,1.56),VIOLET)
    wash('221832',-75,269,30,430,65,-52)
    wash('302136',480,297,-134,213,48,45)
    leaf(60,327,-19,1.52,JADE)
    leaf(57,333,-47,1.64,JADE)
    leaf(57,334,-87,1.36,TURQ)
    stroke(INK,20,(-27,395),(142,255,318,315,390,243))
    stroke(JADE[2],9,(-27,392),(147,249,320,315,390,243))
    leg(JADE,(166,156),(128,130),(58,234),(28,238))
    leg(JADE,(176,170),(116,267),(174,344),(213,325),17)
    leg(JADE,(210,138),(205,240),(161,292),(139,280),14)
    # Body and arched thorax sweep upward; the petal armor then bows down.
    ink('154139',(64,231),(122,83,149,50,266,56),(226,71,210,152,175,189),(156,215,103,210,64,231),w=4)
    paint('5d9b49',(76,217),(136,106,144,71,237,63),(200,98,185,154,169,167),(144,188,121,167,76,217))
    for x,y,a in ((66,226,-11),(112,178,-15),(164,131,-12)):
        leaf(x,y,a,.75,JADE,1.22)
    ink('245848',(177,138),(192,46,242,4,316,90),(308,121,280,113,265,81),(244,56,231,113,210,161))
    stroke(JADE[3],19,(191,133),(206,48,255,35,285,76))
    stroke(JADE[4],4,(197,94),(233,3,277,59,303,84))
    feeler(301,99,-16,1.04,JADE)
    feeler(321,116,32,.98,IVORY)
    # Serrated sickles tilt inward, pinching the liquid between their tips.
    for flip,x,y in ((1,222,122),(-1,308,129)):
        with pose(x,y,90,.93,flip):
            ink('174338',(0,1),(24,64,84,58,93,-5),(78,-53,55,-71,31,-92),
                (41,-70),(31,-68),(52,-52),(39,-52),(58,-25),(48,-29),(51,-4),(21,-19))
            paint(JADE[3],(2,2),(28,44,61,56,89,-4),(75,-37,46,-67,39,-79),(76,-18,76,-19,54,4),(43,10,25,-14))
            stroke(JADE[4],5,(19,19),(86,75,96,-20,31,-90))
            stroke(JADE[2],6,(60,5),(73,-5,69,-31))
    ink('264333',(248,68),(264,97,302,36,342,94),(353,109,349,143,316,166),
        (297,153,266,149,263,119),(255,96,248,68),w=4)
    paint(JADE[3],(255,80),(290,101,311,52,341,101),(303,80,326,119,314,155),(293,137,269,104,255,80))
    stroke(JADE[4],7,(263,85),(286,91,308,54,333,92))
    eye(294,115,24,20,VIOLET)
    eye(338,114,27,11,VIOLET)
    stroke('fffca1',4,(312,152),(313,183,308,205),end=3)
    glow(309,226,139,'fdcb39',.82)
    drop(307,224,3,36,GOLD)
    for x,y,r in ((265,231,5),(343,185,7),(300,272,4),(352,244,3)):
        oval('fff9c0',x,y,r)
    leaf(485,361,-126,1.1,JADE,-.83)
    leaf(522,289,-148,.95,VIOLET,-1.2)
    leaf(236,404,-8,1.86,TURQ)


def RongCaiGu():
    """An iron-eating grub dribbles a stream of molten ore into the crucible."""
    start(67,'151623','ad4931',319,249)
    for i in range(3):
        wash('2f1f2c',-21,103+i*75,-23,575,36,82)
    glow(358,256,210,'ff872b',.91)
    for i in range(14):
        chip(R.randint(-30,90),R.randint(65,376),R.uniform(-66,46),R.uniform(1.2,4.2),NIGHT)
    for i in range(5):
        chip(R.randint(435,551),R.randint(220,380),R.uniform(-66,46),R.uniform(1.2,3),RED)
    sparks(353,260,-77,80,42,251,FIRE)
    oval(INK,337,336,235,72)
    oval(GOLD[1],337,324,225,65)
    oval('f6791f',337,322,212,56)
    oval('ffbf3c',342,315,180,41)
    stroke('fff59c',0,(159,321),(184,279,487,262,519,324),belly=9)
    for i in range(6):
        chip(R.randrange(164,483),R.randrange(295,346),R.uniform(-24,29),R.uniform(.5,1.5),RED)
    leg(RED,(158,182),(112,268),(56,308),(40,286),23)
    leg(NIGHT,(216,151),(256,252),(205,302),(177,278),27)
    leg(GOLD,(294,114),(416,103),(473,184),(445,207),16)
    for i,(x,y,a,r) in enumerate(((44,225,-42,47),(98,182,-46,66),(151,148,-37,78),(217,119,-18,84))):
        with pose(x,y,a,r/72):
            ink('3a3040',(-45,72),(-52,-41,-45,-54,-2,-106),(-5,-82),(47,-43),(57,40),(36,71),w=5)
            paint('6b5260',(-45,9),(-35,-58,-7,-94),(-9,-69),(18,-35),(-14,-56))
            paint('261e2c',(-39,49),(-11,-53),(14,-23),(46,-39),(53,39),(20,58))
            paint('ab3625',(12,-71),(39,-28),(29,-3),(44,18),(28,66),(44,61),(57,37),(48,-46))
            stroke('ffae28',4,(24,-57),(44,-28),(36,-3),(48,17),(32,69))
            stroke('d65727',6,(-11,51),(-8,6,-25,-4,-9,-38))
    # Chunky broken lips. The mouth is a hollow glowing cone, not a second eye.
    ink('281d2b',(199,123),(219,45,308,26,388,103),(376,118),(428,142),(408,199),
        (358,207),(350,186),(310,213),(254,188),(232,137),w=5)
    paint('584151',(203,118),(235,41,315,33,381,101),(314,83),(277,124),(236,108))
    paint('93716d',(225,88),(273,31,352,82),(284,68),(247,94),(269,72))
    paint('b6422b',(260,168),(289,175),(324,151),(381,110),(331,171),(279,191))
    eye(296,124,-34,26,GOLD)
    ink('332533',(223,78),(262,105,299,106,337,75),(312,128,254,142,223,78))
    stroke('92605c',3,(236,90),(269,120,309,106,328,88),belly=4)
    with pose(371,180,35):
        oval(INK,0,0,62,46)
        oval('c83b22',0,0,57,40)
        oval('ff9026',1,1,49,33)
        oval('ffdf68',1,2,38,24)
        for i in range(3):
            x=-39+30*i
            ink(NIGHT[2],(x,-39),(x+18,-45),(x+9,-11),w=2)
    paint('fa6520',(337,172),(348,226,321,249,333,294),(257,287,265,328,360,332),
          (430,330,451,299,389,299),(367,277,417,235,406,193))
    paint('ffbb28',(346,174),(351,254,318,270,352,308),(295,291,301,330,393,318),
          (415,308,378,302,371,300),(351,266,408,228,393,190))
    stroke('fffba6',19,(363,178),(387,220,326,272,364,313),(398,324,406,308,429,314))
    glow(363,219,114,'ffca35',.67)
    for x,y,r in ((315,239,9),(413,251,7),(271,267,5),(398,279,5)):
        drop(x,y,9,r,GOLD)
    sparks(361,307,-89,83,25,112,('fffbb5','ffd027'))
    wash('221a29',-22,365,3,569,24,37)


def splash(x,y,a,s,pal):
    with pose(x,y,a,s):
        ink(pal[2],(0,0),(25,-85,87,-46,95,-155),(124,-129,93,-69,88,-56),
            (126,-58,143,-91,139,-120),(171,-93,142,-34,97,-18),(169,-17,166,-58,207,-53),
            (173,-43,190,5,93,13),(137,30,210,12,217,22),(148,57,41,29,0,0),w=2)
        paint(pal[3],(8,0),(24,-63,110,-60,97,-144),(121,-90,54,-51,75,-45),
              (111,-35,147,-80,143,-108),(152,-54,121,-36,72,-19),(120,-10,180,-41,187,-45),
              (137,0,63,-8,42,1),(84,27,164,26,197,25),(99,51,29,13,8,0))
        stroke(pal[4],1,(95,-151),(127,-99,21,-60,21,-20),belly=9)
        stroke(pal[4],2,(145,-103),(144,-25,76,-42,41,-11),belly=8)
        stroke(pal[4],1,(194,-50),(145,6,83,-24,52,-2),belly=7)
        for _ in range(12):
            x1,y1=R.uniform(5,176),R.uniform(-155,-20)
            stroke(pal[4],R.uniform(2,8),(x1,y1),(x1+R.random()*14,y1+R.random()*21))


def LengCuiGu():
    """A blade-backed vermilion diving beetle hits cold water and flashes to steam."""
    start(82,'142134','366781',178,198)
    for i in range(6):
        wash(('1e3749','1b3040','32596c')[i%3],-25,145+i*61,-33,652,44,73)
    glow(315,134,189,'fc6141',.75)
    sparks(192,229,-36,14,33,345,FIRE)
    for i in range(6):
        stroke('adcbc9',1,(147+29*i,260),(31+22*i,208,218+21*i,103,63+33*i,-55),belly=R.uniform(7,23))
        stroke('e4eee0',0,(141+29*i,226),(21+21*i,163,195+21*i,110,47+30*i,8),belly=R.uniform(2,7))
    wash('103047',-63,349,-9,640,81,-16)
    splash(153,251,-21,.76,TURQ)
    with pose(161,244,-34):
        for y in (-1,1):
            with pose(73,0,0,1,y):
                ink(RED[0],(0,11),(42,42,67,126,260,98),(149,87,123,30,56,6))
                paint(RED[2],(13,22),(73,62,89,113,229,99),(122,84,118,37,74,24))
                stroke(RED[4],1,(21,25),(86,37,113,113,250,98),belly=7)
                stroke(RED[3],2,(27,17),(102,43,105,88,202,91),belly=10)
                leg(NIGHT,(28,16),(-5,56),(-64,51),(-72,33),10)
        ink(RED[0],(-31,1),(71,-61,91,-41,187,-25),(330,-5,414,-12),(163,37,59,59,-31,1),w=4)
        paint(RED[2],(-22,1),(99,-46,128,-27,208,-19),(359,-8),(151,24,59,34,-22,1))
        paint('ffa52f',(0,-4),(124,-48,250,-2,353,-10),(178,-2,117,13,0,-4))
        for i in range(7):
            x=104+i*26
            stroke('77222a',9-i,(x,-33+3*i),(x+30,0,x,33-3*i))
            stroke('ffea84',4,(x+6,-32+3*i),(x+36,0,x+8,27-3*i))
        ink('1c2331',(-30,1),(12,-65,64,-59,89,-35),(53,-23,94,1,75,36),(46,66,8,32,-30,1))
        paint('456682',(-22,0),(17,-52,45,-60,83,-36),(32,-35,21,0,-22,0))
        eye(26,-16,-20,15,RED)
        eye(26,19,21,12,GOLD)
    splash(166,247,-132,1.07,FROST)
    splash(159,253,15,1.29,FROST)
    stroke('b8f8f4',0,(-28,328),(108,367,223,278,542,348),belly=16)
    stroke('5ebed9',0,(27,394),(148,312,287,367,510,339),belly=12)
    glow(155,242,99,'ffffbe',.78)
    sparks(169,234,-66,114,24,97,('fffde5','ffbe46'))


def DingHuoGu():
    """A scorpion locks a single flame between the barb and its cupped claws."""
    start(111,'101720','71402d',275,195)
    wash('24323b',-61,53,-4,590,78,-20)
    wash('19232d',6,325,7,530,62,20)
    glow(266,190,219,'fe6a20',.9)
    for i in range(9):
        chip(R.uniform(0,492),R.uniform(335,420),R.uniform(-30,22),R.uniform(.9,2.6),NIGHT)
    for i in range(3):
        leg(GOLD,(168-i*15,264-i*13),(108-i*31,280-i*19),(82-i*30,348-i*17),(100-i*27,350-i*16),13)
    for x,y,a,r in ((153,266,44,56),(112,222,68,46),(92,175,89,43),
                    (92,126,104,40),(117,86,139,37),(156,59,160,34),(197,47,177,31)):
        with pose(x,y,a):
            plate(-9,0,0,r,GOLD,1.13)
            plate(2,0,1,r,NIGHT,1.15)
            stroke('e38137',3,(-26,-12),(-12,-28,19,-37,30,-11))
    ink(GOLD[0],(207,25),(244,3,325,27,272,105),(276,53,219,88,207,25),w=4)
    paint(GOLD[2],(214,27),(237,11,302,26,280,78),(277,40,232,70,214,27))
    stroke(GOLD[4],1,(227,23),(263,15,296,40,275,94),belly=7)
    stroke('ff7c24',3,(225,49),(241,62,268,53,271,75))
    # Leaning weight and off-axis shell separate the scorpion from its captive flame.
    leg(GOLD,(179,259),(233,335),(327,316),(330,281),17)
    ink(NIGHT[0],(131,230),(193,173,254,215,254,270),(247,345,130,321,131,230),w=4)
    paint(NIGHT[2],(137,232),(170,209,212,195,244,257),(185,238,201,300,160,281))
    stroke('e09348',6,(152,219),(197,188,248,219,249,261))
    eye(206,240,24,15,GOLD)
    eye(228,255,43,11,GOLD)
    for x,y,a,s in ((357,260,-20,1.07),(280,297,21,.91)):
        with pose(x,y,a,s):
            ink(GOLD[0],(-56,21),(39,53,74,-16,16,-120),(36,-63,4,-59,-17,-34),
                (-26,-63,-18,-82,-9,-92),(-74,-71,-70,-5,-56,21),w=4)
            paint(GOLD[2],(-53,16),(10,36,68,0,23,-96),(35,-56,9,-52,-28,-14),(-22,-41,-35,-53,-17,-83),(-56,-57,-68,-18,-53,16))
            paint(GOLD[3],(-33,12),(42,14,33,-64,28,-73),(27,-44,-16,-17,-33,12))
            stroke(GOLD[4],1,(10,5),(44,-29,22,-70,19,-104),belly=6)
            stroke(GOLD[4],1,(-55,-10),(-51,-56,-27,-71,-16,-83),belly=4)
            oval(INK,-42,6,12)
            oval(RED[3],-42,6,8)
            oval(GOLD[4],-45,2,3)
    glow(276,188,116,'ff8725',.8)
    plume(271,217,-13,.72,FIRE)
    plume(275,219,-24,.49,('ff8a28','ffd63e','fffac0'))
    sparks(273,170,-91,76,17,79,('ffc64c','ff7921','fff7a8'))


def FengXiangGu():
    """Folding pleats and a pair of reed-like mouthpieces drive two jets of air."""
    start(93,'171528','40585a',253,145)
    for i in range(5):
        wash(('27323f','203440','36555b','1e2531','281f31')[i],-47,i*88-40,20,624,33,68)
    glow(362,256,208,'e89247',.63)
    for x,y,r in ((103,331,2.4),(438,294,2.1),(307,352,1.7),(383,365,2.6)):
        chip(x,y,-12,r,RED)
        plume(x-2,y-16,48,.48,FIRE)
    with pose(216,172,18):
        for x,y,a,s in ((-33,-16,-123,.82),(26,-32,-59,.94),(39,-38,-28,1.2)):
            with pose(x,y,a,s):
                ink('142b39',(0,0),(28,-68,137,-80,202,-25),(146,-16,79,37,0,0))
                paint('41838a',(11,-4),(52,-63,118,-63,192,-26),(86,-12,30,10,11,-4))
                for i in range(5):
                    stroke('193d50',4,(5,-2),(51+i*13,-18-i*14,78+i*28,-9-i*5))
                stroke('ace3c7',1,(10,-8),(51,-64,131,-64,187,-29),belly=7)
        leg(GOLD,(12,21),(-71,86),(-153,87),(-182,63),15)
        leg(TURQ,(46,7),(57,117),(-14,150),(-29,125),17)
        leg(GOLD,(56,4),(91,94),(148,89),(158,68),14)
        # Bellows taper along a shallow arc. Each fold has a warm leather face
        # and a cooler bronze backing; the contracting hind plates interlock.
        ink('402132',(-187,-41),(-123,-106,38,-77,79,-29),(103,58,-66,90,-166,52),w=5)
        for i in range(6):
            x=-156+i*35
            r=68+13*math.sin(i*.83)
            with pose(x,5-i*2,-9+i*3):
                ink('241931',(-21,-r+9),(46,-r-33,55,r,6,r),(0,r-15),(-19,r-6),(23,15,-15,-51,-21,-r+9))
                paint('994031',(-14,-r+9),(28,-r-21,42,r-30,8,r-5),(5,r-28),(21,1,-6,-47,-14,-r+9))
                stroke('ee9346',8,(-12,-r+7),(25,-r-6,38,39,8,r-10))
                stroke('ffde8d',3,(-10,-r+6),(10,-r+9,21,-31,19,4))
                stroke('a35736',3,(-11,r-17),(1,r-51,0,r-73))
        plate(-155,3,177,33,TURQ,2.05)
        feeler(90,-15,-8,.93,GOLD)
        plate(60,-4,14,71,TURQ,1.15)
        ink('163038',(75,-37),(100,-62,147,-23,148,16),(147,58,76,55,66,25),(85,6,75,-37))
        paint('398280',(78,-30),(104,-50,139,-19,140,8),(125,-9,102,-21,78,-30))
        stroke('b8edc5',4,(83,-39),(113,-55,146,-2,142,5))
        eye(107,3,10,21,GOLD)
        for a in (2,26):
            with pose(133,19,a):
                ink(GOLD[1],(-11,-8),(37,-5,49,-14),(52,14),(8,5,-12,9))
                stroke(GOLD[3],5,(-5,-5),(18,-2,48,-11))
                oval(INK,50,0,8,15)
                oval('a2ffe7',51,0,5,12)
                for i in range(3):
                    stroke(('5abda9','a4efd1','f6ffe0')[i],12-3*i,(50,1),(96,-11,148,-38,216,3),belly=38-i*13)
                sparks(48,0,0,32,15,140,('f6ffde','f5b549','bcffdd'))
    sparks(411,245,7,47,31,192,FIRE)


def shard(x,y,a,s,pal):
    with pose(x,y,a,s):
        ink(pal[1],(-15,17),(-30,-82),(2,-157),(28,-97),(21,5))
        paint(pal[3],(-26,-82),(1,-146),(2,-76),(-13,9))
        paint(pal[2],(1,-147),(24,-97),(15,1),(2,-77))
        paint(pal[4],(2,-150),(-1,-78),(-23,-83))
        stroke(pal[4],4,(2,-76),(23,-97),(3,-151))
        stroke(pal[3],3,(5,-72),(16,-16))
        stroke(pal[4],2,(-7,-94),(-17,-86),(-6,-52))


def BingLian():
    """The wings of an amber pupa are held mid-unfurling inside a prism."""
    start(133,'15122e','4765b5',195,125)
    for i in range(6):
        wash(('282451','2d3765','453074')[i%3],i*131-100,408,-63,557,22,20)
    glow(259,160,250,'87e3fb',.8)
    for i in range(15):
        shard(R.randint(0,500),R.randint(359,462),R.uniform(-43,33),R.uniform(.73,2.1),FROST if i%3 else VIOLET)
    for i in range(19):
        chip(R.uniform(0,500),R.uniform(7,354),R.uniform(-75,27),R.uniform(.2,.68),FROST)
    with pose(245,185,17):
        ink('223e6b',(6,-181),(-114,-79),(-93,115),(1,179),(97,78),(106,-111),w=5)
        paint('63b7dc',(6,-172),(-108,-79),(-60,-59),(60,-72),(101,-108))
        paint('e4ffff',(6,-172),(-108,-80),(-64,-62),(0,-113))
        paint('99f2ff',(6,-171),(0,-113),(63,-70),(102,-109))
        paint('358cac',(-108,-77),(-87,109),(-49,77),(-61,-54))
        paint('6dceed',(102,-101),(57,-68),(66,65),(93,77))
        paint('23517a',(-88,111),(-52,72),(70,63),(96,80),(1,175))
        paint('92dbe0',(-79,112),(4,154),(-32,111),(-53,80))
        paint('3887b8',(-62,-56),(-53,75),(62,67),(54,-69))
        paint('245083',(-45,-38),(0,-87),(43,-38),(35,54),(-23,76))
        glow(-4,-9,101,'ff9c51',.66)
        for sign in (-1,1):
            with pose(-5,-6,-90,1,sign):
                ink(GOLD[1],(0,2),(14,34,7,71,67,72),(49,52,79,46,37,21),(59,12,29,4,29,4))
                paint(GOLD[3],(3,3),(24,40,20,65,58,66),(42,42,57,25,15,14))
                stroke('fff6b0',2,(8,8),(30,53,36,57,51,58),belly=5)
                ink('8e4e35',(-9,5),(-34,17,-58,54,-24,57),(32,58,0,13,-9,5))
                stroke(GOLD[3],10,(-6,17),(-17,49,-41,43,-29,28))
                feeler(26,0,-121,.22,IVORY)
        for i in range(6):
            plate(-5,51-i*14,-87,10+i*2,IVORY)
        eye(-6,-32,0,10,GOLD,False)
        for x,y in ((-108,-77),(-61,-59),(57,-68),(94,-99)):
            stroke('d6fffb',3,(x,y),(x*.85,70),(1,170))
        stroke('c2fff9',3,(-103,5),(-44,-37),(-22,-36),(29,-79))
        stroke('74c9ea',6,(-60,93),(7,32),(30,30),(93,-36))
        stroke('e2fffb',1,(-46,78),(13,25),(21,26),(94,-40),belly=3)
        stroke('e3fffe',3,(-63,-60),(0,-110),(60,-71))
    for x,y,a,s in ((131,416,-31,1.48),(209,401,-26,.87),(300,431,53,1.37),(394,421,27,1.39),(13,399,-15,1.62)):
        shard(x,y,a,s,FROST)
    for x,y,s in ((185,97,1.1),(352,179,.8),(112,242,.6),(254,296,.68),(414,92,.43)):
        with pose(x,y,13,s):
            glow(0,0,50,'c8fff3',.79)
            paint('eefffa',(-23,0),(-3,3),(0,37),(3,4),(22,0),(3,-3),(0,-35),(-3,-3))


def JingLianGu():
    """An ivory silkworm pulls a blade of pure gold through its spent black husk."""
    start(155,'171729','6e4764',206,160)
    for i in range(5):
        wash(('331d39','4f314b','2f273e')[i%3],-51,i*84-55,15,619,40,-49)
    glow(221,148,201,'e09954',.74)
    for i in range(6):
        x=34+i*75
        stroke('945543',0,(x,419),(x+180,210,x-192,158,x+47,-35),belly=R.uniform(2,6))
    # Back strands cross behind the bug and meet at the cutting point.
    for i in range(6):
        stroke(('ae6135','ed9d40','f5d279')[i%3],1,(-26,86+47*i),
               (52,368+i*23,306+i*22,350,381,212),(472,81,336,19-i*15,167,7-i*17),belly=2.7)
    ink(NIGHT[0],(-18,342),(128,183),(135,243),(183,184),(166,303),(241,225),(276,379),(-36,393))
    paint(NIGHT[2],(13,331),(122,202),(92,265),(115,247),(108,301),(61,321))
    paint(NIGHT[2],(128,272),(176,205),(155,290),(141,264))
    for i in range(7):
        chip(R.randint(4,316),R.randint(308,420),R.uniform(-55,62),R.uniform(1.56,3.2),NIGHT)
    for x,y,a,r in ((120,307,-8,29),(163,296,-28,40),(192,261,-62,53),(178,218,-112,57),
                    (149,173,-117,60),(151,122,-61,61),(191,95,-12,62)):
        with pose(x,y,a,r/50):
            ink(IVORY[1],(-40,-42),(-2,-72,53,-45,48,-1),(48,52,-19,63,-43,33),
                (-26,13,-29,-20,-40,-42),w=3.1)
            paint(IVORY[3],(-36,-41),(1,-65,42,-42,42,-12),(27,32,-4,31,-30,22),(-24,6,-34,-30,-36,-41))
            paint(IVORY[4],(-32,-39),(-3,-60,38,-43,35,-17),(21,-35,-16,-21,-23,3),(-25,-30))
            stroke('ffdd89',2,(-37,32),(-14,52,29,47,42,13),belly=3)
            oval(IVORY[1],12,11,7,10)
            oval(GOLD[3],13,10,4,7)
            stroke('fff3c6',3,(17,-21),(32,-8,22,17))
            stroke('7f4430',2,(-25,-5),(-9,3,-24,21))
    for i in range(3):
        leg(GOLD,(194-i*12,152+i*34),(247+i*12,155+i*39),(294+i*7,129+i*55),(317+i*8,145+i*27),12)
    feeler(242,73,-2,.86,GOLD)
    feeler(236,64,-134,.78,IVORY)
    ink(IVORY[1],(188,97),(175,63,226,31,278,57),(314,70,316,114,281,139),
        (264,145,201,144,188,97),w=4)
    paint(IVORY[3],(190,86),(207,28,308,47,301,106),(282,88,243,152,190,86))
    paint(IVORY[4],(201,79),(229,40,283,52,296,82),(278,67,266,81,261,71),(251,65,238,87,201,79))
    eye(252,97,-26,17,TURQ)
    eye(294,90,-24,9,TURQ)
    stroke('794324',6,(275,123),(289,113,291,122,297,129))
    # A dark flake on each side of the thread visibly separates under tension.
    ink(NIGHT[1],(305,230),(363,155),(442,185),(462,220),(381,201))
    paint(NIGHT[3],(314,226),(366,163),(382,192))
    paint(NIGHT[2],(371,165),(435,186),(449,209),(389,198))
    ink(NIGHT[0],(315,255),(381,223),(463,250),(414,349),(341,319))
    paint(NIGHT[2],(323,257),(379,228),(396,266),(351,312))
    paint(NIGHT[3],(323,256),(378,229),(345,282))
    paint('ac603d',(323,257),(380,226),(456,251),(370,245))
    stroke('ffde76',4,(318,251),(381,222),(453,244))
    for i in range(4):
        stroke(('f7ae38','ffd672','ffef99','fffcdd')[i],3,(285,121),
               (337+10*i,157,274+12*i,219,388,214),(424,215,506,228+18*i,541,275),belly=5-i)
    glow(352,209,97,'ffc733',.72)
    stroke('ffce4a',1,(-61,308),(45,390,280,232,365,214),(428,199,494,144,513,93),belly=8)
    stroke('fff7b7',0,(-36,314),(73,361,266,236,365,214),(418,202,492,148,522,78),belly=3)
    for x,y,a,s in ((270,305,17,.58),(410,133,46,.55),(463,286,21,.8),(114,229,6,.45)):
        chip(x,y,a,s,GOLD)
    sparks(356,214,-11,161,32,146,('ffb43a','fff79b','f5ad4d'))


def fin(x,y,a,s,flip=1):
    # Long, soft bifurcated fins. The free filaments extend past the membrane.
    with pose(x,y,a,s,flip):
        ink('12485a',(0,0),(24,-83,122,-68,159,-109),(148,-76,137,-63,109,-53),
            (150,-68,167,-27,212,-70),(157,32,44,32,0,0),w=2.4)
        paint('3bb0b1',(4,-3),(35,-71,119,-61,150,-99),(114,-44,47,-46,14,-6),
              (91,-48,151,-28,199,-58),(157,-7,51,19,4,-3))
        paint('afefd7',(11,-9),(38,-66,117,-58,145,-94),(119,-52,38,-54,11,-9))
        paint('93ead5',(14,0),(88,-46,144,-19,194,-54),(155,-19,90,-16,14,0))
        stroke('dbffdc',2,(11,-6),(58,-85,114,-42,166,-125),belly=5)
        stroke('f3c66a',2,(4,-4),(82,-89,194,11,225,-106),belly=4)
        stroke('ddffdc',1,(6,2),(91,24,183,-2,210,-64),belly=4)
        for i in range(5):
            stroke('1d6a77',2,(11,-2),(33+i*9,-27+i*11,77+i*16,-4-i*3,96+i*19,-21-i*5))


def ShuiLianGu():
    """A crowned aquatic Gu folds a tide back into a single pearl."""
    start(191,'0c142b','187e89',302,142)
    for i in range(6):
        wash(('123249','1c4c62','15384f')[i%3],-73,i*87+50,-15,634,39,107)
    oval('46979a',119,81,57)
    oval('96c4ac',119,80,50)
    wash('1d4e63',-17,82,8,198,7,36)
    glow(164,160,221,'7effd7',.44)
    for i in range(4):
        stroke(('19718a','2ba5ae','87e3cf','3eb5b2')[i],1,(-23,233+9*i),
               (30,346+i*19,362+14*i,403,421+18*i,193),(446+15*i,61,282+8*i,-19,247,-12),belly=7+i*2)
    # Reverse the sweep at the tail to wrap a loop round the pearl.
    fin(260,291,195,.99,-1)
    fin(231,286,176,1.14,1)
    stroke('bbeac3',1,(296,303),(109,243,119,199,8,326),belly=7)
    fin(348,155,-57,.79)
    fin(365,215,-24,.93)
    ink('173048',(190,281),(224,266,286,323,321,228),(345,158,284,141,192,164),
        (203,39,341,-3,394,118),(452,253,345,338,273,320),(245,312,207,296,190,281),w=5)
    paint('23788a',(204,283),(257,271,303,321,337,213),(342,145,265,118,208,148),
          (216,75,336,9,387,118),(433,235,351,327,271,314))
    paint('6edccc',(229,286),(324,317,372,230,326,161),(303,122,244,134,216,144),
          (308,48,374,133,376,192),(386,264,309,333,229,286))
    stroke('fff2b6',3,(216,282),(315,316,372,207,326,160),(295,124,260,133,214,152),belly=12)
    for x,y,a,r in ((278,299,166,14),(306,293,148,17),(330,280,139,20),(356,256,120,23),
                    (375,218,93,26),(376,175,70,30),(361,133,57,33),(326,104,27,40),(282,96,9,41)):
        with pose(x,y,a):
            ink('164258',(-r*.8,-r),(-r*1.3,r*.3,-r*.3,r*.94),(r*1.1,r*.6,r*1.45,-r*.4,r*.8,-r*.93),
                (r*.2,-r*.13,-r*.4,-r*.68,-r*.8,-r),w=2)
            paint('299798',(-r*.73,-r*.84),(-r*.9,r*.42,-r*.1,r*.71),(r*.48,r*.36,r*.76,-r*.54),
                  (-r*.12,-r*.17,-r*.44,-r*.52,-r*.73,-r*.84))
            stroke('b5ffdb',2,(-r*.8,-r*.83),(-r*.79,r*.09,-r*.41,r*.63,r*.11,r*.72),belly=3)
            stroke('ffe187',1,(r*.23,r*.73),(r*.87,r*.29,r*.92,-r*.5),belly=3)
    fin(270,125,29,.88)
    fin(239,114,-17,.78)
    # Horns, cheek fins and a long larval brow instead of a mammalian snout.
    ink('6c412b',(182,126),(140,109,122,62,163,19),(142,72,191,55,204,87),(218,63,199,44,229,6),
        (224,43,269,55,241,104),(214,138,182,126))
    paint('eaae42',(182,119),(155,94,132,77,154,38),(145,78,195,57,206,98),(240,67,206,64,225,23),
          (221,58,252,79,233,93),(211,127,182,119))
    stroke('fff6c5',2,(158,29),(141,84,184,56,202,94),belly=5)
    stroke('ffefa2',3,(222,26),(213,60,248,62,231,96),belly=4)
    ink('13273c',(120,190),(146,152,136,92,216,85),(277,76,299,140,260,167),
        (238,182,231,185,215,189),(183,224,145,209,120,190),w=4)
    paint('1a8187',(127,187),(158,153,145,102,213,92),(260,82,276,121,264,138),
          (247,121,207,190,165,195))
    paint('6bd2ba',(134,184),(161,151,158,98,220,97),(163,128,216,144,134,184))
    stroke('c4ffe0',1,(130,185),(161,154,157,98,208,95),belly=7)
    eye(203,145,-28,25,GOLD)
    ink('206976',(170,132),(200,103,246,135,271,97),(265,136,199,126,181,146),w=2)
    stroke('ffe7a2',3,(175,130),(207,106,246,136,268,100),belly=5)
    eye(172,108,36,11,TURQ,False)
    for i in range(3):
        stroke(('d3fadc','97dfc9','ffdd87')[i],6,(205+i*14,179-i*6),
               (244+i*11,176,260,218+i*17,313+i*14,186+i*11))
    stroke('ffe99a',3,(134,183),(46,181,98,70,24,104),(3,121,40,142,37,113),belly=2)
    stroke('d5fff2',4,(159,198),(147,251,4,272,18,151),(22,138,29,131,34,148))
    stroke('fff6bb',3,(171,206),(218,251,109,298,97,214),(96,201,108,199,109,207))
    # A ribbon of brine streams out of the mouth and curls within the orb.
    stroke('8ffee0',13,(149,200),(193,241,229,216,240,242),(256,277,179,268,198,248))
    glow(214,241,102,'42fbd9',.92)
    eye(213,235,-8,34,TURQ,False)
    stroke('ffffdc',1,(185,240),(183,274,273,237,215,220),(198,217,191,229,209,234),belly=4)
    for i in range(15):
        x,y=R.uniform(15,479),R.choice([R.uniform(8,62),R.uniform(279,359)])
        r=R.uniform(2,8)
        oval('6fdccf',x,y,r)
        oval('22687a',x+1,y,r*.74)
        oval('d6ffec',x-r*.35,y-r*.41,r*.35)
    stroke('7cedd7',1,(115,376),(391,401,490,301,517,131),belly=14)
    stroke('bcffed',1,(284,373),(410,347,480,271,487,198),belly=5)


def QiangLianGu():
    """A massive scarab wrenches an amethyst shield apart and draws in its power."""
    start(223,'190f22','af3135',318,217)
    glow(237,185,264,'d92638',.7)
    for i in range(10):
        wash(('512034','752235','2c1828')[i%3],256,211,36*i+9,347,R.uniform(16,48),57)
    sparks(279,214,28,180,39,361,('b6362a','f49d39','fbe574'))
    # Displaced center of gravity, one shoulder thrust toward the viewer.
    ink(NIGHT[0],(-60,109),(69,57,82,-46,257,-7),(405,15,548,181,546,344),
        (395,285,214,308,28,220),w=6)
    for x,y,a,s in ((55,77,-20,1.42),(343,51,25,1.27),(412,126,43,1.46)):
        with pose(x,y,a,s):
            ink('46172b',(-72,48),(-69,-21,-12,-28,77,-94),(59,-42,51,3,10,20),(-26,19,-43,25,-72,48))
            paint('9d2030',(-60,28),(-48,-20,9,-27,71,-84),(36,-1,-10,-12,-60,28))
            stroke('eb432c',1,(-54,15),(-24,-27,28,-27,65,-79),belly=7)
            stroke('fda642',4,(24,5),(57,-32,61,-55,73,-86))
    with pose(234,127,12):
        ink('24172c',(-132,-67),(-76,-108,67,-103,128,-57),(140,-13,82,65,23,87),
            (-9,115,-81,78,-99,54),(-144,5,-132,-67),w=5)
        paint('582137',(-124,-65),(-56,-99,50,-104,119,-58),(97,4,85,35,34,51),
              (3,85,-50,69,-80,39),(-29,43,-21,-40,-124,-65))
        paint('a41f2f',(-102,-70),(-48,-102,56,-95,107,-54),(24,-74,14,-3,0,30),(-5,-36,-26,-57,-102,-70))
        for sign in (-1,1):
            with pose(0,0,90,1,sign):
                ink('281728',(-71,4),(-108,36,-171,38,-211,0),(-182,58,-150,85,-95,71),
                    (-116,92,-129,100,-136,97),(-92,129,-63,79,-45,35))
                paint('a0582a',(-78,18),(-114,54,-167,40,-200,15),(-158,79,-117,67,-85,57),
                      (-107,94,-110,89,-121,101),(-77,102,-61,48,-56,38))
                stroke('fdcd58',1,(-81,25),(-124,60,-158,46,-202,13),belly=10)
                ink('270f23',(28,31),(-16,29,-15,99,-32,105),(23,99,39,80,28,31))
                paint('ff6422',(22,39),(-3,51,-3,74,-19,98),(20,87,30,68,22,39))
                paint('ffec62',(20,43),(8,66,2,81,-8,89),(22,77,28,58,20,43))
                stroke('fffce2',3,(21,48),(18,65,7,73,5,77))
                ink('211729',(24,23),(-53,36,-82,149,-56,177),(-62,126,21,95,24,23),w=4)
                paint('ac2633',(12,36),(-44,54,-64,134,-59,161),(-55,103,14,76,12,36))
                stroke('fc7f34',2,(5,39),(-52,76,-54,113,-58,146),belly=6)
                ink('b4692c',(36,64),(61,66,92,42,110,8),(77,48,69,31,53,25))
                stroke('ffe687',5,(44,55),(76,52,89,35,104,17))
        ink('9b4624',(0,-118),(-30,-59),(-16,-1),(0,49),(21,-9),(26,-74))
        paint('ffc149',(0,-110),(-24,-59),(-13,-10),(0,41),(0,-44))
        paint('ffed99',(0,-98),(-19,-58),(-5,-24))
        eye(-1,-37,4,16,RED)
    # The two halves are staggered along the break. Bright edges pull toward the jaws.
    with pose(277,260,-15):
        ink('351635',(-120,-45),(-35,-71),(-22,-12),(-46,-5),(-9,24),(-25,97),(-95,55),(-116,12),w=5)
        ink('431d48',(-15,-83),(98,-59),(112,-23),(93,57),(3,108),(15,17),(-32,-3),(2,-11),w=5)
        paint('9740a1',(-109,-36),(-44,-61),(-29,-16),(-61,-5),(-18,30),(-28,88),(-84,47))
        paint('d779bd',(-100,-35),(-47,-55),(-36,-18),(-84,13))
        paint('7e3788',(-5,-73),(93,-50),(83,46),(10,97),(41,15),(12,-9))
        paint('cf4e9e',(-2,-69),(81,-44),(17,7))
        stroke('ffadd1',6,(-107,-36),(-53,-56),(-74,-2))
        stroke('ff94bd',7,(89,-42),(79,42),(11,94))
        stroke('ffcf80',6,(-26,-74),(-14,-13),(-40,-4),(-4,20),(-16,91))
        stroke('ffe9ac',5,(-12,-80),(6,-7),(-23,-2),(15,15),(2,100))
        glow(-10,-7,94,'ff5933',.84)
        sparks(-2,-10,-28,175,28,173,('fff8a1','ffd44b','f04b3e'))
    # Opposing hooked claws cross the broken guard. Different scales give foreshortening.
    for x,y,a,s,flip in ((144,250,24,1.24,1),(388,260,168,.99,-1)):
        with pose(x,y,a,s,flip):
            ink('1f1323',(-172,-125),(-99,-92,-55,-144,-2,-59),(4,-40,33,-34,24,0),
                (-31,79,-117,62,-172,45),w=6)
            paint('6b152b',(-166,-114),(-88,-81,-66,-127,-8,-55),(-45,-84,-54,11,-129,21))
            paint('b1212a',(-155,-103),(-112,-83,-60,-118,-22,-68),(-68,-75,-79,-23,-121,-6))
            stroke('ff7d36',4,(-137,-86),(-82,-92,-74,-93,-22,-69))
            ink('521b28',(-106,-26),(-73,-63,-35,-77,5,-40),(51,3,41,42,103,34),
                (53,100,-64,82,-106,-26),w=5)
            paint('ab3224',(-95,-24),(-88,-57,-31,-69,-4,-34),(15,6,26,38,70,43),(-3,60,-65,22,-95,-24))
            paint('f0762a',(-86,-29),(-53,-57,-25,-51,0,-21),(-27,-31,-30,3,-8,25),(-60,4,-62,-12,-86,-29))
            stroke('ffcb4d',1,(-83,-39),(-29,-78,10,-16,32,14),belly=7)
            # Gold surfaces on the inside of the crushing jaw catch the stolen light.
            ink('6b3026',(-36,-28),(3,-70,56,-92,85,-49),(54,-64,32,-36,27,-19),(14,-25),(9,-9))
            paint('e5a239',(-29,-29),(9,-66,51,-80,76,-54),(37,-70,24,-39,18,-35),(-4,-35))
            stroke('ffe79b',4,(-16,-41),(22,-71,62,-69,81,-51))
            stroke('ffc74a',3,(-52,17),(7,78,71,61,99,39),belly=8)
            oval(INK,-58,-19,14)
            oval('df892b',-58,-20,9)
            oval('ffda78',-61,-23,5)
    for x,y,a,s in ((191,299,40,.42),(340,182,12,.46),(287,351,56,.7),(325,352,-43,.81),(242,341,-20,.8),(363,148,-32,.61)):
        chip(x,y,a,s,VIOLET)
    sparks(258,257,-77,25,22,149,('ffa337','ffe87d','ffd524'))
    stroke('ffd349',1,(263,288),(267,216,149,262,187,171),belly=5)
    stroke('ffae3c',1,(269,275),(287,192,357,270,307,169),belly=5)


def render(pictures):
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('names',nargs='*',metavar='CardName')
    args=parser.parse_args()
    source={f.__name__:f for f in pictures}
    for key in args.names or source:
        if key not in source:
            parser.error('Unknown painting: '+key)
    for key in args.names or source:
        dest=DEST/(key+'.png')
        if dest.exists():
            print('Keep:', dest.name)
            continue
        source[key]()
        result=finish()
        with dest.open('xb') as fp:
            result.save(fp,'PNG')
        print('Created:',dest.name, flush=True)


if __name__ == '__main__':
    render([CuiHuoGu, WenLuGu, FengMo, NingCuiGu, RongCaiGu, LengCuiGu,
            DingHuoGu, FengXiangGu, BingLian, JingLianGu, ShuiLianGu, QiangLianGu])
