"""Offline event paintings. Run python -B tools/journey_art.py [1 5 ... | --check].

Only our own paths, strokes and seeded paper textures. Coordinates are in the
500x380 illustration plane; no screenshots, UI or other game art are inputs.
The numbered contact print is a proof only and is not distributed with the mod.
"""
from contextlib import contextmanager
from functools import lru_cache
from math import atan2, pi, sin, cos, hypot, radians
from pathlib import Path
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'assets/images/events'
PROOF = ROOT / 'obj/v39/scenes'
K = 2
W, H = K * 500, K * 380
X = np.arange(W, dtype=np.float32)[None, :] / K
Y = np.arange(H, dtype=np.float32)[:, None] / K
seed = random.Random()
r = seed.uniform
pick = seed.choice
ink = '131325'
warm = 'ffe9a3'
cream = 'fff7d6'
brass = 'ce8240'
sea = '2da6a2'
ice = 'aef6de'
stages = []


@lru_cache(maxsize=4096)
def rgb(c):
    return c if isinstance(c, tuple) else tuple(bytes.fromhex(c))


def mix(a, b, weight):
    return tuple(max(0, min(255, int(i + (j-i)*weight))) for i, j in zip(rgb(a), rgb(b)))


def noise(n, m):
    a = rng.standard_normal((m, n), dtype=np.float32)
    return np.asarray(Image.fromarray(a).resize((W, H), Image.Resampling.BICUBIC))


def paint(top, bottom, cx, cy, radius, sun):
    global img, d
    v = np.clip((Y + noise(8, 10)*8 + noise(20, 70)*3) / 380, 0, 1)
    t = np.exp(-((X-cx)**2 + (Y-cy)**2)/(radius**2))
    grad = np.stack([((1-v)*a + v*b)*(1-t) + t*c for a,b,c in zip(rgb(top), rgb(bottom), rgb(sun))], -1)
    img = Image.fromarray(grad.astype('uint8'))
    d = ImageDraw.Draw(img, 'RGBA')


def paper():
    # An irregular carved edge at three scales, broken highlights and dry brush.
    def shift():
        return (noise(16, 12)*0.82 + noise(104, 78)*0.39 + noise(260, 198)*0.18 + noise(700, 540)*0.135)
    x = np.clip(np.rint(K*(X+shift())).astype(int), 0, W-1)
    y = np.clip(np.rint(K*(Y+shift())).astype(int), 0, H-1)
    layer = np.asarray(img)[y, x].astype('float32')
    edge = ((X-250)/280)**2 + ((Y-190)/210)**2
    brush = noise(28, 18)*0.030 + noise(42, 120)*0.033 + noise(95, 340)*0.029
    brush = np.take_along_axis(brush, ((X*K + Y*2.1).astype(int) % W), axis=1)
    light = .98 + brush + np.clip((.60-edge)*.085, -.18, .035) - .23 * edge**2/2
    grain = noise(650, 500)*2.6 + noise(245, 170)*1.3
    layer = layer*light[..., None] + grain[..., None]
    layer += np.maximum(0, 60-layer) * np.array([.01,.03,.115], dtype='float32')
    im = Image.fromarray(np.clip(layer, 0, 255).astype('uint8'))
    return im.resize((750,570), Image.Resampling.LANCZOS).filter(ImageFilter.UnsharpMask(.73, 42, 5))


xf = (1, 0, 0, 1, 0, 0)


@contextmanager
def at(x, y, s=1, turn=0, flip=False):
    global xf
    old = xf
    a,b,c,e,h,v = old
    co, si = s*cos(radians(turn)), s*sin(radians(turn))
    sg = -1 if flip else 1
    xf = ((a*co+b*si)*sg, b*co-a*si, (c*co+e*si)*sg, e*co-c*si, a*x+b*y+h, c*x+e*y+v)
    try:
        yield
    finally:
        xf = old


def to_px(q):
    a,b,c,e,h,v = xf
    return [(round((a*x+b*y+h)*K),round((c*x+e*y+v)*K)) for x,y in q]


def pen(w):
    return max(1, round(w*K*hypot(xf[0],xf[2])))


def line(c,q,w=1,alpha=255):
    d.line(to_px(q), fill=(*rgb(c),alpha), width=pen(w), joint='curve')


def poly(c,q,outline=None,w=1.35,alpha=255):
    xy = to_px(q)
    d.polygon(xy, fill=(*rgb(c),alpha))
    if outline:
        d.line(xy+[xy[0]], fill=rgb(outline), width=pen(w), joint='curve')


def rect(c,x,y,xx,yy,outline=None,w=1.5,alpha=255):
    poly(c,[(x,y),(xx,y),(xx,yy),(x,yy)],outline,w,alpha)


def oval(c,x,y,rx,ry=None,o=None,w=1.4,alpha=255):
    ry = ry or rx
    if abs(xf[1]) < .0001 or rx==ry:
        ((u,v),) = to_px([(x,y)])
        a,b = pen(rx),pen(ry)
        d.ellipse((u-a,v-b,u+a,v+b), fill=(*rgb(c),alpha),outline=rgb(o) if o else None,width=pen(w))
    else:
        poly(c,ellipse(x,y,rx,ry),o,w,alpha)


def ellipse(x,y,rx,ry,n=36):
    return [(x+rx*cos(i*2*pi/n), y+ry*sin(i*2*pi/n)) for i in range(n)]


def bend(a,b,c,n=15):
    return [((1-t)**2*a[0]+2*(1-t)*t*b[0]+t*t*c[0],(1-t)**2*a[1]+2*(1-t)*t*b[1]+t*t*c[1])
            for t in (i/n for i in range(n+1))]


def stroke(col,a,b,c,width,alpha=255,tip=0):
    q=bend(a,b,c)
    left,right=[],[]
    for k,(x,y) in enumerate(q):
        x1,y1 = q[max(0,k-1)]
        x2,y2 = q[min(15,k+1)]
        vx,vy=x2-x1,y2-y1
        t=k/15
        size=(tip*t + width*(1-t)*(.84+.6*sin(pi*t)))/max(.1,hypot(vx,vy)*2)
        left.append((x+vy*size,y-vx*size))
        right.append((x-vy*size,y+vx*size))
    poly(col,left+right[::-1],alpha=alpha)


def lens(col,a,b,c,width,o=None):
    u,v=c[0]-a[0],c[1]-a[1]
    t=width/max(.1,hypot(u,v))
    q=bend(a,(b[0]+t*v,b[1]-t*u),c)+bend(c,(b[0]-t*v,b[1]+t*u),a)
    poly(col,q,o)


def glow(x,y,rad,c,alpha=100):
    ((x,y),) = to_px([(x,y)])
    rad=pen(rad)
    for i in range(15,0,-1):
        k=rad*i//15
        d.ellipse((x-k,y-k,x+k,y+k),fill=(*rgb(c),max(1,int(alpha*(16-i)/78))))


def flare(x,y,s,c=warm):
    glow(x,y,s*1.9,c,86)
    with at(x,y,s/10):
        poly(c,[(0,-14),(1,-2),(9,0),(1,2),(0,14),(-1,2),(-9,0),(-1,-2)])
        oval(cream,0,0,1.9)


def dust(col=warm,n=80,box=(0,0,500,380),size=1.6):
    for _ in range(n):
        x,y = r(box[0],box[2]),r(box[1],box[3])
        z = r(.3,size)
        oval(col,x,y,z*.7,z,alpha=seed.randint(75,232))


def wings(x,y,s,c):
    with at(x,y,s,r(-14,18)):
        poly(c,[(-12,-4),(-7,-4),(-1,0),(4,-5),(13,-6),(6,-3),(0,4),(-6,-1)])


def moon(x,y,R,c=warm):
    glow(x,y,R*1.8,c,90)
    oval(c,x,y,R)
    for _ in range(23):
        h=r(-.93,.83)*R
        k=(R*R-h*h)**.5
        line(cream,[(x-r(.05,.8)*k,y+h),(x+r(.1,.9)*k,y+h)],r(1,R*.12),60)


def ridge(base,amp,dark,light,off=0,fold=13):
    q=[]
    for j in range(-1,fold+2):
        q.append((j*500/fold,base-r(.08,1)*amp+sin(j*.8+off)*amp*.2))
    poly(dark,q+[(540,410),(-45,410)])
    for a,b in zip(q,q[1:]):
        if a[1]>b[1]:
            x,y=b
            tri=[a,b,(x-r(3,19),y+r(15,65)),(x-20,y+30),(x-55,y+r(55,121))]
            poly(light,tri,alpha=130)
            stroke(light,(x-7,y+15),(x-8,y+25),(x-r(24,55),y+r(62,98)),3,120)


def stream(cx,y,h,col,xw,distance=180):
    for _ in range(h):
        xx=r(-xw,xw)
        yy=r(0,distance)
        t=yy/distance
        px=cx+xx*(1.32*t+.19)
        length=r(2,22)*(1+2*t)
        stroke(col,(px,y+yy),(px+length*.4,y+yy+r(-2,2)),(px+length,y+yy),r(.4,3.6),seed.randint(27,170))


def cloud(x,y,s,body,high,flip=False):
    with at(x,y,s,0,flip):
        poly(body,[(-140,18),(-45,1),(58,-2),(90,9),(185,13),(35,24),(-20,22),(-86,29)])
        for u,v,z in [(54,5,17),(25,-4,24),(-7,-9,32),(-43,0,21),(-63,9,12)]:
            oval(high,u,v-2,z+2,z*.78)
            oval(body,u+3,v+4,z,z*.73)
            stroke(high,(u-z*.86,v-3),(u-z*.34,v-z*.95),(u+z*.69,v-z*.32),3)
        stroke(high,(-8,-35),(6,-42),(78,-53),3,184)
        stroke(high,(-73,6),(-118,10),(-188,21),5,218)
        stroke(high,(-12,14),(14,10),(131,12),2,143)
        for _ in range(6):
            u,v=r(-81,32),r(25,46)
            stroke(body,(u,v),(u+38,v+1),(u+r(64,151),v-r(0,18)),r(1,5),168)


def rocks(y,c,edge,h=50,start=-14,end=518):
    u=start
    while u<end:
        w,z=r(23,95),r(7,h)
        v=y+r(-14,21)
        rock(u,v,w,z,c,edge)
        u+=w*.7


def rock(x,y,w,h,c,light):
    q=[(x,y),(x+w*.2,y-h*.81),(x+w*.63,y-h),(x+w*.93,y-h*.59),(x+w,y-7),(x+w*.8,y+6),(x+w*.32,y+12)]
    poly(c,q,mix(ink,c,.38),1.1)
    poly(light,q[1:4]+[(x+w*.4,y-h*.53)])
    poly(mix(c,light,.35),q[:2]+[(x+w*.4,y-h*.53),(x+w*.27,y+4)])
    line(mix(light,cream,.4),q[1:3],1.1)
    stroke(light,(x+w*.92,y-h*.54),(x+w*.7,y-h*.31),(x+w*.55,y),w*.08,110)


def grass(x,y,n,height,c,light,dirn=1):
    for _ in range(n):
        u=x+r(-19,19); z=height*r(.35,1.2); a=dirn*r(-.43,.94)*height
        stroke(mix(c,light,r(0,.7)),(u,y+3),(u+a*.32,y-z*.86),(u+a,y-z),z*r(.05,.22))


def pine(x,y,s,c,light,flip=False):
    with at(x,y,s,0,flip):
        stroke(c,(0,3),(14,-45),(2,-116),12)
        for k in range(8):
            v=-38-k*10; u=(-1)**k*r(23,47)*(1-k*.073)
            stroke(c,(6,v+12),(u*.5,v+10),(u,v-4),4.6)
            for _ in range(14):
                xx=u*r(.22,1.24); yy=v+r(-5,5)
                poly(c,[(xx-15,yy+6),(xx-3,yy-11),(xx+3,yy-6),(xx+7,yy-9),(xx+18,yy+4)])
            stroke(light,(u*.3,v-10),(u*.7,v-17),(u*1.5,v-5),4,150)


def cliff(x,y,s,dark,light):
    with at(x,y,s):
        poly(dark,[(-51,0),(36,-7),(47,12),(34,28),(43,56),(75,194),(94,400),(-91,400),(-69,93),(-49,33),(-60,20)])
        for j in range(9):
            u=-53+j*11; z=r(38,208)
            poly(mix(dark,light,.12+r(0,.55)*(1-j*.088)),[(u,1),(u+11,-2),(u+16,20),(u+3,43),(u+(j-4)*10,z),(u-6,z*.8),(u-5,19)])
            stroke(light,(u,-1),(u+r(-6,7),12),(u-7,z*.78),r(1,5),165)
        poly(light,[(-54,1),(-30,-9),(36,-11),(46,-6),(23,0),(-40,7)])
        grass(-27,0,18,17,dark,light)


def roof(x,y,w,body,shine,dusk):
    with at(x,y,w/100):
        poly(body,[(-100,-15),(-83,-4),(-46,-8),(-17,-31),(0,-33),(23,-29),(55,-7),(85,-6),(102,-21),(92,-2),(65,10),(0,21),(-74,10),(-95,1)],dusk,2.5)
        poly(shine,[(-98,-13),(-76,-6),(-45,-9),(-15,-32),(13,-33),(40,-17),(16,-20),(-7,-19),(-31,-11),(-68,-2)])
        for k in range(-5,6):
            a=k*14
            stroke(shine,(a*.23,-28),(a*.5,-12),(a,8-abs(k)),1.55,146)
        poly(dusk,[(-96,-2),(-57,6),(0,10),(79,3),(100,-16),(96,0),(50,13),(1,24),(-69,13)])
        line(shine,[(-94,-4),(-72,5),(0,14),(69,6),(92,0),(98,-12)],2.5)
        for j in (-1,1):
            line(shine,[(j*86,4),(j*86,19)],1.6)
            oval(shine,j*86,20,2.6,4)


def temple(x,y,s,floors=2,wall='924731',body='26364b',shine=warm,dusk=ink):
    with at(x,y,s):
        for k in range(floors):
            z=.81**k; h=-59*(1-z)/.19
            with at(0,h,z):
                poly(dusk,[(-75,-14),(73,-14),(74,0),(2,12),(-75,3)])
                poly(wall,[(-66,-56),(62,-51),(65,-9),(3,4),(-66,-8)])
                poly(dusk,[(3,-42),(64,-46),(65,-8),(3,4)],alpha=91)
                for u in range(-5,6):
                    top=-33-abs(u*.9)
                    rect(dusk,u*11-4,top,u*11+4,-3-abs(u)*1.1)
                    rect(shine,u*11-3,top+5,u*11+1,-11-abs(u)*1.1,alpha=seed.randint(115,255))
                    line(wall,[(u*11-3,top+12),(u*11+3,top+12)],1)
                line(shine,[(-77,-12),(1,-4),(75,-13)],2)
                roof(0,-51,100,body,shine,dusk)
        stroke(dusk,(0,h-75*z),(1,h-101*z),(0,h-138*z),9*z)
        oval(shine,0,h-103*z,5*z)


def person(x,y,s=1,turn=0,c=ink,rim=warm,robe='983534',hat=True,flip=False):
    with at(x,y,s,turn,flip):
        poly(c,[(-9,-19),(-1,-21),(-6,0),(-12,2)])
        poly(c,[(0,-19),(7,-21),(9,-3),(14,0),(4,0)])
        poly(c,[(-7,-53),(-18,-44),(-20,-30),(-12,-32),(-19,-11),(-8,-8),(0,-11),(12,-8),(17,-16),(10,-35),(17,-30),(15,-46),(6,-52)])
        poly(robe,[(-15,-42),(-7,-52),(4,-49),(-6,-32),(-4,-25),(-13,-13),(-11,-28)])
        stroke(robe,(-4,-51),(-24,-51),(-48,-39),6)
        stroke(rim,(-18,-40),(-16,-50),(-1,-53),3)
        stroke(rim,(7,-47),(14,-42),(16,-33),1.8)
        oval(c,0,-55,7,9)
        if hat:
            poly(c,[(-21,-55),(-2,-68),(21,-56),(5,-54)])
            line(rim,[(-21,-55),(-2,-68),(15,-59)],1.5)
        else:
            oval(c,-3,-65,4)
            stroke(rim,(-7,-60),(-2,-67),(7,-55),2)


def thunder(x1,y1,x2,y2,c,branches=3):
    v=(y2-y1)/11; u=(x2-x1)/11
    q=[(x1+u*i+r(-20,20),y1+v*i+r(-7,7)) for i in range(1,11)]
    q=[(x1,y1),*q,(x2,y2)]
    for w,a in [(28,30),(13,56),(6,100),(2.5,255)]:
        line(c,q,w,a)
    line(cream,q,1)
    for _ in range(branches):
        x,y=pick(q[1:-1]); f=pick([-1,1]); dx=r(23,57)*f
        line(c,[(x,y),(x+dx*.66,y+9),(x+dx*.42,y+23),(x+dx,y+45)],1,230)


def shard(x,y,s,angle,c,high=warm,low=ink):
    with at(x,y,s,angle):
        poly(c,[(-9,22),(-12,-12),(0,-31),(8,-9),(6,18),(0,26)],low,1.5)
        poly(mix(c,low,.6),[(0,26),(-4,-7),(0,-31),(8,-9),(6,18)])
        poly(high,[(-12,-12),(0,-31),(-4,-7)])
        stroke(high,(-11,-11),(-10,9),(-9,22),2)
        line(mix(c,high,.5),[(-4,-7),(7,-10),(0,-31)],1)


def art(fn):
    stages.append(fn)
    return fn


@art
def cloud_halls():
    paint('1c3a58','e5c593',289,115,226,'fff7ce')
    moon(315,94,49,'fff3cb')
    for i in range(8):
        cloud(r(0,500),r(22,130),r(.19,.55),'c6beb1','fff6df',i%2)
    # Twelve buildings recede from the master hall into the sea of clouds.
    for x,y,s in [(22,170,.19),(70,155,.16),(120,166,.22),(367,124,.17),(436,107,.18),(489,137,.24),
                  (272,161,.26),(332,155,.2),(138,191,.34),(416,185,.37),(48,211,.39),(223,188,.86)]:
        tint=min(.83,max(0,(.48-s)*2))
        temple(x,y,s,3 if s>.42 else 2,mix('984b35','eacd9e',tint),mix('193952','e8c4a3',tint),warm,mix(ink,'b5937c',tint))
        cloud(x,y+10*s,s,'95aaae','fff6d1',x>230)
    for i in range(6):
        cloud(r(-20,528),r(211,279),r(.45,1.18),pick(['7599a4','91aeb6']),'fff3c9',i%2)
    for i in range(5): wings(272+i*22,80+sin(i*.7)*18,r(.37,.76),'3d4c5a')
    cliff(125,298,1.84,'162935','6b8773')
    pine(78,310,1.54,'192332','7f987b')
    person(179,285,.65,rim=cream)
    cloud(408,319,1.5,'466073','f9dfba')
    rocks(393,'111a25','445754',57)
    dust(n=34)


@art
def invasion():
    paint('130f2a','553447',198,101,205,'7a99c8')
    for j in range(12): cloud(r(0,530),r(-36,78),r(.4,1.2),'28223c','4d4966',j%2)
    for i in range(3): thunder(81+110*i,-14,124+i*56,194,'bcd9ff')
    with at(134,229,.99,-9):
        temple(0,0,.91,3,'803539','2e2033','f7ac69')
    glow(158,209,113,'ef5734',167)
    for j in range(20):
        x=r(52,209); y=r(193,252)
        stroke('f27832',(x,y),(x+r(-12,9),y-33),(x+17,y-r(39,81)),r(8,27))
        stroke(warm,(x,y),(x,y-16),(x+14,y-r(20,45)),r(5,15))
    for x in (90,245,418): cloud(x,281+r(-30,17),1.24,'2b2336','974a46',x==90)
    for x,y,s in [(250,199,.5),(356,117,.62),(421,186,.39),(316,213,.81)]:
        stroke('b1d4fc',(x,y-16),(x+71,y-34),(x+250,y-169),11,94)
        person(x,y,s,-25,'161426',ice,'744164',False,True)
    for _ in range(145):
        x,y=r(0,550),r(0,400)
        line('acc4db',[(x,y),(x-18,y+30)],r(.4,1.14),65)
    for _ in range(45):
        x,y = r(0,320),r(190,390)
        poly(ink,[(x,y),(x+7,y-6),(x+r(8,23),y+3),(x+6,y+r(10,19))])
    cloud(45,351,1.9,'161322','523443')
    person(441,338,2.65,-18,'11101e','efa772','7a2b42',True,True)
    dust('ff8c48',140,(0,135,382,378),2.5)


def crag(x,y,w,h,shadow,mid,high):
    q=[(x-w,y),(x-w*.83,y-.34*h),(x-w*.49,y-.53*h),(x-w*.37,y-.78*h),
       (x-w*.17,y-.81*h),(x,y-h),(x+w*.18,y-.85*h),(x+w*.24,y-.66*h),
       (x+w*.41,y-.7*h),(x+w*.82,y-.18*h),(x+w,y)]
    poly(shadow,q)
    for i in range(2,10):
        a,b=q[i-1],q[i]; tip=(x+(i-5)*.16*w+r(-w*.11,w*.11),y-h*r(.01,.18))
        poly(mix(shadow,mid,r(.22,.86)),[a,b,tip])
        if i<6 or i==8:
            poly(high,[a,b,((tip[0]+b[0])*.5,(b[1]*.72+tip[1]*.28)),(a[0]+4,a[1]+h*.23)])
        stroke(mix(high,mid,.52),b,((b[0]+tip[0])*0.5-6,(b[1]+tip[1])*.5),tip,w*r(.01,.06),136)
    for _ in range(32):
        k=r(.15,.85); a=x+w*r(-.7,.7)*k; b=y-h+h*k
        stroke(high,(a,b),(a-2,b+6),(a+r(-9,2),b+r(8,35)),r(.5,5),seed.randint(40,165))


def wolf(x,y,s,col,flip=False):
    with at(x,y,s,0,flip):
        poly(col,[(-49,-4),(-42,-9),(-35,-24),(-26,-29),(-10,-27),(4,-32),(13,-43),(19,-50),
                  (20,-42),(27,-47),(26,-39),(36,-31),(24,-28),(19,-17),(10,-11),(12,0),(6,0),
                  (1,-12),(-13,-14),(-18,-9),(-26,1),(-31,0),(-23,-11),(-29,-19),(-36,-8)])
        stroke('b08d94',(-35,-26),(-16,-27),(13,-35),2)


@art
def melting_mountain():
    paint('363651','fbdabe',130,100,186,'ffe2c0')
    moon(116,117,64,'fff1cc')
    ridge(225,86,'735e79','ac8896')
    cloud(436,69,.6,'74708a','d7a0ac')
    cloud(24,125,.58,'bf8d87','ffe3c8')
    crag(268,246,167,216,'56344d','bd506b','f78693')
    crag(360,239,117,137,'632942','b93c60','eb7292')
    crag(199,246,90,134,'83314d','bf527f','f798a7')
    for i in range(58):
        x=r(128,434); y=r(137,244)+abs(x-275)*.27
        h=r(1,36)
        stroke('533141',(x,y),(x-r(1,6),y+h*.65),(x-r(0,13),y+h),r(2,12),185)
    rect('73546a',0,235,500,380)
    stream(282,234,190,'e56981',205,126)
    stream(111,234,118,'ffbe8f',74,85)
    for j in range(22):
        x,y=r(7,490),r(240,320)
        rock(x,y,r(5,35),r(6,21),'443045','be667e')
    for k in range(6): wings(69+17*k,93+r(-13,10),r(.32,.69),'55364e')
    poly('282037',[(0,276),(74,289),(113,278),(236,303),(339,344),(492,287),(512,318),(518,390),(-15,390)])
    for j in range(7): wolf(51+j*20,309+r(-6,7),r(.29,.52),'201728')
    wolf(170,321,1.42,'231829')
    wolf(213,335,.71,'50314b')
    pine(470,334,1.54,'1c1b33','924459')
    for j in range(19): grass(r(0,500),r(338,390),38,r(15,46),'181525','954261')
    dust('ffccac',43,(15,155,470,367),2.1)


def fly(x,y,s,c=ice):
    with at(x,y,s,r(-51,35)):
        for i in [-1,1]:
            lens(mix(c,ink,.22),(0,-3),(i*17,-18),(i*18,-8),7,ink)
            line(c,[(0,-3),(i*11,-10),(i*17,-10)],1.3)
            stroke(c,(0,-6),(i*3,-15),(i*6,-12),.86)
        oval('212943',0,0,4,9,ink,1.2)
        oval(c,0,6,3,5)
        oval(cream,0,8,1.8)
        glow(0,8,16,c,138)


@art
def firefly_meadow():
    paint('090e28','233867',307,129,172,'4f8a9a')
    crag(79,233,175,144,'3f315d','885078','bc6683')
    for j in range(6): cloud(j*95,r(162,243),r(.36,.8),'283b67','429795')
    for j in range(85): grass(r(-5,515),r(314,380),18,r(54,123),'141945','26609d')
    dust('b2fff9',240,(0,27,500,319))
    for i in range(27): fly(r(7,498),r(55,287),r(.13,.52),pick(['7cfff6','b8fabc','70c3f5']))
    for j in range(20):
        x=r(-10,520); h=r(55,184); u=x+r(-44,66)
        line('0d233d',bend((x,395),(x,338-h*.46),(u,380-h)),4)
        for i in range(5):
            y=380-h+i*7; w=(i+1)*r(5,11)
            for sg in (-1,1):
                lens('236596',(u,y+29),(u+w*sg,y-18),(u+w*sg,y),w*.25,'102348')
                stroke('60c7df',(u,y+27),(u+sg*w*.68,y-5),(u+sg*w,y),1.7)
        flare(u,372-h,r(2.2,5),ice)
    for x,y,s in [(145,120,.85),(218,160,1.34),(299,122,2.09),(342,83,.65),(381,152,.57)]:
        glow(x,y,39*s,'47f5de',145); fly(x,y,s,'d7ff8d')
    for j in range(16): grass(r(0,500),404,21,r(30,114),'070d2b','124263')
    dust('efffbe',55,(48,90,425,359),2.5)


@art
def true_yang():
    paint('572038','e56f2a',254,144,180,'fff2a4')
    for k in range(49):
        a=r(-3.17,-.05)
        poly('ffeb84',[(240,252),(238+551*cos(a),259+551*sin(a)),(245+525*cos(a+.04),252+525*sin(a+.04))],alpha=54)
    moon(249,154,129,'ffdc72')
    ridge(295,43,'9b3e36','ff8841')
    for k in range(8): cloud(41+k*66,r(70,289),r(.3,.69),'bc4d34','ffc467',k%2)
    for i in range(2):
        with at(246,296,1,0,i):
            temple(98,0,.65,4,'a9432b','823027','ffc05b','4b1f26')
            temple(158,0,.42,4,'9f3721','963327','ffad39','5c2524')
    # Exaggerated receding roofs: golden palace seen from a rider on the plain.
    temple(245,282,.95,9,'9a4520','d28721','ffef93','511724')
    temple(245,294,.54,2,'ac6521','b04912','ffce68','421221')
    for i in (-1,1):
        for j in range(3):
            a=(243+229*i,176+j*56); b=(246+312*i,262+j*38); c=(242+30*i,250+j*29)
            stroke(warm,a,b,c,3.3,120)
    for _ in range(14):
        x,y=r(4,494),r(73,314)
        flare(x,y,r(3,9))
    glow(245,93,71,'ffb941',125)
    poly('79312b',[(-1,279),(78,293),(252,297),(396,272),(512,255),(512,400),(-5,400)])
    for j in range(140):
        x=r(-34,545); y=r(285,373)
        stroke('df7235',(x,y),(x+11,y+r(-3,2)),(x+r(12,44),y-3),r(.7,3))
    for x,y,s in [(298,330,.58),(341,343,.89),(382,354,.98)]:
        wolf(x,y,s,'26182a',True)
    person(121,343,1.5,-6,'1d1424',warm,'64243b')
    for j in range(19): grass(j*29,395,33,r(17,65),'191624','623437')
    dust('ffc446',140,(-10,0,501,370),2)


def chain(x,y,xx,yy,n,z):
    turn = atan2(yy-y,xx-x)*180/pi
    step=hypot(xx-x,yy-y)/n/z
    for i in range(n):
        t=(i+.5)/n
        with at(x+t*(xx-x),y+t*(yy-y),z,turn):
            q=ellipse(0,0,step*.78,6.2 if i%2 else 2.6)
            line('171327',q+[q[0]],5.3)
            line('71677a',q[19:32],1.65)


def marble(top):
    rect('bfc6bd',0,top,500,400)
    for i in range(-6,7):
        line('5d6271',[(250+22*i,top),(250+130*i,390)],1,125)
    for i in range(5):
        y=top+i*i*6
        line('5f7385',[(0,y),(500,y)],1,120)
        line('ffeadc',[(0,y-2),(500,y-2)],1.7,155)
    stream(268,top,162,'f7ede3',250,125)


@art
def frozen_jade():
    paint('122c48','a1c4be',251,122,189,'ffffce')
    marble(265)
    for side in (False,True):
        with at(250,0,1,0,side):
            for j in [139,205]:
                rect('283548',j-25,-17,j+27,264)
                rect('60787d',j-24,-17,j-4,261)
                rect('b3cbbc',j-25,4,j-21,261)
                rect('2a364a',j-38,229,j+41,268)
                rect('dbd0b0',j-38,228,j+39,233)
    for i in range(23):
        h=202+3*i+.078*i*i
        rect('707a84',122-i*4.6,h,375+i*4.6,h+7)
        rect('d9d9c8',122-i*4.6,h,375+i*4.6,h+2.7)
    for i in range(19):
        y=312+3.6*i
        w=34+i*7.1
        line('154455',[(250-w,y+1),(244+w,y-1)],r(2,5),51)
        line('afdebc',[(265-w,y+2),(268+w,y+1)],1.4,79)
        for j in (-1,1):
            u=250+j*(127-3.5*i)
            stroke('122436',(u-6,y),(u,y-1),(u+19,y),r(3,6),110)
    for i in range(25):
        a=-3.12+i*.122; t=r(126,155)
        x,y=247+t*cos(a),172+t*sin(a)
        lens('276761',(250,190),((x+245)/2,66), (x,y),15,ink)
        oval('c4a255',x,y,8,11,'154344',2); oval('24435b',x,y,4.7,7)
        oval('69d8b0',x-1,y-2,2.1,3)
    for s in [False,True]:
        with at(249,169,1,0,s):
            for j in range(11):
                u=173-j*7; v=-120+j*14
                q=bend((0,13),(u*.64,v-60+j*3),(u,v))+bend((u,v),(u-45,v+60),(-7,35))
                poly(mix('245c62','c49956',j*.067),q,ink,2)
                stroke('d9aa51',(u,v),(u-37,v-7),(7,9),3)
                stroke('6bb9a1',(u-7,v+4),(u-24,v+19),(14,19),3)
                stroke('8ad9b3',(u,v),(u*.62,v-52+j*3),(4,11),2.7)
                for k in range(4,13,2):
                    a,b=q[k],q[32-k]
                    stroke('98bc87',(a[0]-3,a[1]),(a[0]-8,a[1]+6),(b[0],b[1]),1.5,170)
                if j%2==0:
                    with at(u-19,v-4,1,-42+4*j):
                        oval('86cbad',0,0,6.5,11,'234753',1.4)
                        oval('254158',0,1,4,7,'bb964d',1)
                        oval('98f8d9',0,-1,2,4)
            for j in range(6):
                lens('426f64',(5,-13),(53,-10),(42+j*6,27-j*4),13,ink)
            poly('755339',[(11,14),(13,33),(31,38),(8,37),(2,15)],ink)
    oval('285451',246,173,30,36,ink,2)
    oval('648875',240,173,22,31)
    for j in range(4):
        for k in range(4):
            u=227+k*10+3*(j%2); v=161+j*8
            stroke('284444',(u-5,v),(u,v+8),(u+5,v),2.1)
            stroke('cee6b3',(u-4,v),(u,v+5),(u+5,v),1.4)
    stroke(ink,(253,174),(210,110),(273,97),27,255,15)
    stroke('396d66',(253,174),(210,110),(273,97),22,255,12)
    stroke('cfb471',(240,164),(217,122),(267,98),6)
    stroke(ice,(245,162),(209,111),(269,96),3.8)
    oval('4ea995',275,97,15,11,ink,2)
    poly(brass,[(284,99),(304,108),(286,94)],ink)
    lens(cream,(265,97),(279,87),(288,96),6.5)
    oval(ink,279,95,2.8)
    oval(cream,279,94,1.3)
    for j in range(3):
        line(ink,[(271,89),(253+j*7,69-j*2)],2)
        oval('8ba56d',252+j*7,68-j*2,3.8,5,ink)
    for x,y,xx,yy in [(0,42,151,127),(0,196,184,144),(498,41,336,133),(500,231,317,162),(242,187,130,344),(261,185,387,346)]:
        chain(x,y,xx,yy,12,.95)
    for _ in range(15):
        x,y=r(132,351),r(313,344)
        oval('1f2731',x,y,r(7,39),r(2,8),alpha=203)
        if _%3==0:
            stroke('223d3c',(x,184),(x-5,205),(x,y-36),r(3,8),180)
            oval('233137',x-1,y-53,2.3,4)
            oval('15272d',x,y-23,2.1,4.2)
    glow(255,76,48,'bbffe2',89)


def bell(x,y,s):
    with at(x,y,s):
        oval('614634',0,-78,13,15,ink,2)
        oval('c1894b',0,-80,8,11,'eead50',2)
        q=bend((-58,33),(-38,18),(-38,-54))+bend((-38,-54),(0,-88),(38,-54))+bend((38,-54),(37,12),(59,34))
        poly('855336',q+[(-4,45)],ink,3)
        poly('c28841',q[:23]+[(9,-11),(-13,31),(-48,38)])
        poly('614035',q[31:]+[(42,31),(27,2)])
        poly('e2b664',[(-32,-55),(-14,-62),(-20,29),(-39,25),(-30,-5)])
        for a,b in [(-43,38),(-35,39),(2,40),(12,44),(23,50),(29,55)]:
            line('482a29',bend((-b,a),(0,a+11),(b,a)),3.5)
            line('fad185',bend((-b,a-2),(0,a+7),(b,a-2)),1.5)
        for u in (-30,-18,-6,6,18,30):
            for v in range(3): oval('975632',u,-24+v*11,3,3,'583628',1)
            stroke('ffe28c',(u-2,-27),(u+2,-28),(u+3,-25),1.5)
        oval('472934',0,37,58,11,ink,3)
        line(warm,ellipse(0,36,56,11)[18:34],2)
        oval('34222e',0,41,8,10)
        stroke(warm,(-35,-53),(-37,0),(-54,36),3)


@art
def verdict():
    paint('156178','f4bf77',165,85,161,'d0f3ce')
    for j in range(9): cloud(r(0,500),r(43,173),r(.21,.62),'96bdb0','fdf4cd',j%2)
    ridge(299,113,'5a8c81','8db391')
    cliff(372,190,1.44,'255653','72aa75'); temple(372,184,.58,1,'935733','295357','f8d986')
    cliff(283,235,1.1,'1c4243','6c9b63'); temple(290,230,.33,1)
    cliff(199,286,1.18,'1b3444','7a994b'); temple(207,281,.31,1)
    for j in range(3): cloud(r(90,393),r(279,345),r(.41,.82),'688888','ecdcbd')
    for i in range(4):
        line('ffe18e',ellipse(175,152,70+i*32,16+i*9,92),2,166-i*29)
    with at(185,128,1,-9): bell(0,0,1.27)
    flare(119,146,12)
    for s in [True,False]:
        with at(250,359,1,0,s):
            pine(221,12,1.45,'163337','416445')
    rocks(383,'19303a','5c7752',45)
    for i in range(3): person(256+i*35,347+i*3,.79+i*.1,hat=i==0,robe=['924e38','3e7665','2c4f6b'][i])
    dust('ffdf8a',98)


@art
def crystal_nest():
    paint('12162b','224f68',257,165,177,'a0fff1')
    for i in range(74):
        x=r(-39,519); y=r(251,366)
        shard(x,y,r(2.5,7),r(-28,28),'256379','58bdbc','16233b')
    glow(248,180,187,'70ffde',135)
    for j in range(97):
        a=r(0,pi*2); u,v=248+168*cos(a),245+62*sin(a)
        shard(u,v,r(.58,1.34),r(45,106),'648684',warm,'1b303c')
    with at(250,159,1,-16):
        q=[(72*cos(a)*(1+.21*sin(a)),105*sin(a)) for a in (2*pi*i/96 for i in range(96))]
        poly('110f27',q,'95eadd',2.7)
        oval('281a4b',-8,3,62,94)
        oval('352364',-16,-7,51,84)
        oval('4f3888',-21,-21,38,68)
        lens('b1bcf1',(-58,-4),(-55,-83),(-6,-93),9)
        lens('887fe1',(-51,14),(-51,-60),(-8,-78),6)
        for i in range(44):
            a=r(.14,3.13); y=r(-68,70); x=60*cos(a)*(1-(y/111)**2)**.5
            if abs(x)>29: oval('615481',x,y,r(.7,3.1),r(1,4.5),alpha=137)
        for i in range(3):
            y=-8+i*32
            poly('25143e',[(-61,y-10),(-25,y+4),(0,y-10),(28,y+2),(61,y-10),(51,y+11),(23,y+22),(0,y+7),(-24,y+21),(-56,y+5)])
            line('8e7eac',[(-61,y-10),(-25,y+4),(0,y-10),(28,y+2),(61,y-10)],2.5)
        line(cream,[(-10,-98),(-22,-65),(-13,-44),(-34,-22),(-26,-18),(-36,12)],2.4)
        glow(-17,-50,29,warm,142)
    for j in range(23):
        u=45+j*18; v=279-abs(u-248)*.25+r(-6,17)
        shard(u,v,r(1.2,2.54),r(-49,69),'259aab','afffe6','132231')
    rocks(365,'132438','186b72',77)
    for _ in range(14): flare(r(29,475),r(131,343),r(2,9),ice)
    flare(248,99,14,cream)


def vortex(x,y,s,c,n,turn,ratio):
    with at(x,y,s,turn):
        for i in range(n):
            t=r(0,2*pi); radius=r(31,297); h=r(.36,2)
            def point(k):
                a=t+k*h; rad=radius*(1-.45*k)
                return rad*cos(a),rad*sin(a)*ratio
            q=[point(j/20) for j in range(21)]
            line(c,q,r(.6,2.8),seed.randint(45,178))
            if i%4==0:
                stroke(c,q[12],q[15],q[20],r(3,14),95)
                flare(*q[20],r(2,6),c)


@art
def falling_stars():
    paint('0e3f55','159c89',289,111,119,'75e5eb')
    dust('deffed',421,(5,0,480,210))
    for j in range(38):
        x,y=r(14,488),r(2,135)
        stroke('9eeaf8',(x,y),(x-9,y-12),(x-16,y-32),1.8,143)
        flare(x,y,r(2,6),ice)
    vortex(274,119,.96,'a2ffff',62,-17,.29)
    ridge(291,186,'1e6a6a','64b7a1')
    for x,y in [(8,174),(395,221),(171,200),(455,162)]:
        cliff(x,y,.72,'214250','3b856e')
        pine(x-12,y,.41,'154450','51916a')
    for j in range(3): cloud(175*j,275-j*6,.9,'3e9994','8ce8d9')
    cliff(273,163,1.12,'122941','2e705f')
    for x in (220,324): temple(x,157,.34,2,'246694','203265','b9fffa','122643')
    temple(274,153,.64,3,'427bac','284480','e0ffed','142447')
    glow(272,151,94,'33daff',215)
    flare(277,151,51,cream)
    for i in range(8):
        u,v=279+r(-99,101),145+r(-13,6)
        stroke(ice,(u,v),(268,v+2),(268-(u-270)*1.5,v+4),2.3)
    cloud(263,313,1.22,'215467','8dccb8')
    cliff(40,272,1.79,'0e1d32','285953')
    wolf(57,265,1.56,'0a1a29')
    for j in range(3): stroke('101e2f',(85,212),(62-j*9,178),(72-j*18,173),6)
    pine(472,367,1.54,'101e2e','29524e')
    rocks(394,'0b1522','263c4a',64)
    dust(ice,75,(5,135,495,378),2.5)


def paws(x,y,s):
    with at(x,y,s):
        oval('493345',0,0,64,32,ink,3)
        for i in range(4):
            x=-44+27*i; y=20-abs(1.5-i)*7
            oval('302337',x,y-8,17,19,ink)
            poly('d39e77',[(x-8,y),(x+4,y-6),(x+10,y+2),(x+11,y+23),(x+2,y+16)],ink,2)
            line(warm,[(x-8,y),(x+4,y-6),(x+9,y+7)],1.5)


@art
def diamond_bear():
    paint('190f23','382232',141,139,157,'f5af67')
    for j in range(2):
        with at(55+j*415,179,.95,181): cliff(0,0,1.67,'1b1423','66384b')
    for i in range(34):
        u,v=r(5,500),r(-58,46)
        poly('211526',[(u-47,v-48),(u,r(43,131)),(u+65,v-52)])
    oval('392236',331,215,161,133,ink,4)
    for j in range(69):
        t=r(3.27,6.23); u,v=324+144*cos(t),216+119*sin(t)
        stroke('8e4e45',(u,v),(u+r(12,35),v+8),(u+37,v+27),r(8,20),144)
    with at(211,188,1,-12):
        for s in (False,True):
            with at(0,0,1,0,s):
                oval('603742',76,-62,29,36,ink,3.5)
                oval('251e2f',76,-56,17,23)
        poly('4f313e',[(-88,-32),(-65,-65),(-9,-83),(42,-77),(83,-51),(105,-15),(101,22),(121,51),(91,46),(101,62),(42,86),(-49,75),(-102,52),(-93,40),(-124,43),(-93,7)],ink,4)
        for s in (False,True):
            with at(0,0,1,0,s):
                poly('2b1c2a',[(8,-1),(32,-36),(65,-47),(52,-34),(92,-24),(73,-12),(90,15),(56,5),(35,18)])
                stroke('996045',(13,-8),(48,-49),(72,-53),16)
                stroke('df9860',(22,-20),(47,-41),(63,-45),4)
                lens('eea64e',(16,-7),(41,5),(61,-17),7,ink)
                flare(35,-7,5)
        poly('c28768',[(-54,41),(-33,1),(2,-11),(39,8),(57,42),(39,67),(-13,69),(-41,60)],ink,3)
        poly('e7ac76',[(-48,36),(-24,5),(2,-11),(20,11),(-9,29),(-23,58)])
        poly(ink,[(-34,17),(-17,11),(23,9),(31,18),(17,39),(0,45),(-26,35)])
        stroke('81526a',(-25,18),(-6,12),(26,17),4)
        line(ink,[(-37,48),(-17,53),(0,47),(22,53),(41,46)],3)
    paws(117,265,1.1); paws(347,263,1.25)
    rocks(359,'261830','663852',52)
    poly('462939',[(100,344),(210,283),(287,274),(421,366)])
    for i in range(92):
        x=r(95,394); y=r(332,384)-51*(1-abs(x-240)/150)
        rock(x,y,r(11,32),r(8,19),'543441','b7653d')
        if i%4==0: shard(x,y,.53,r(-52,49),'57a79c',ice)
        if i%3==0: flare(x,y-9,r(3,8))
    glow(238,307,90,'e78335',109)
    dust(warm,78,(12,93,434,344))


@art
def three_kings():
    paint('1e172e','ea803d',280,176,139,'ffd5a6')
    for j in range(11): cloud(52*j,r(41,161),r(.38,.9),'523651','9b6776')
    ridge(280,80,'a34e48','ce795c')
    for x,y,w,col,high in [(114,144,107,'d99936','fff7ae'),(395,158,97,'cb443b','ffb65c'),(256,95,124,'477fbc','c0fff7')]:
        glow(x,y-19,102,col,218)
        for j in range(12):
            a=x+r(-21,21)
            poly(col,[(x,y+25),(a-19,-12),(a+24,-14)],alpha=60)
            stroke(high,(a,-32),((a+x)/2,58),(x,y+39),r(1.5,5),116)
        stroke(high,(x,-22),(x+4,32),(x,y+25),13,235,5)
        crag(x,317,w,307-y,'281829','714253',col)
        temple(x,y+14,.25,1,'8b3024','453044',high)
        flare(x,y,16,high)
    for j in range(6): cloud(80*j,r(243,296),r(.46,.74),'9a5563','edab7b')
    cliff(253,335,1.93,'21152b','673949')
    for j in range(7):
        person(172+j*29,329,r(.43,.71),robe=pick(['9e4848','3a6687','9e7136']),hat=j%2)
    for flank in (False,True):
        with at(250,393,1,0,flank):
            pine(213,6,1.21,'171528','403044')
            for j in range(9): grass(103+j*21,12,22,r(38,73),'110e1e','392639')
    dust(warm,168,(7,21,496,260),2)


def coin(x,y,s,turn=0):
    with at(x,y,s,turn):
        oval('974127',0,3,22,18,ink,2)
        oval('f6b545',0,0,22,18,'642426',2)
        oval('bb6226',0,0,16,13,'ffea76')
        rect('382131',-6,-5,6,5,'ffc64f',2)
        line(warm,ellipse(0,0,20,16)[20:32],2.4)


def reach(x,y,s,turn=0,flip=False,c='ae644a',edge='ffa96c',sh='6d3540',sleeve='293247'):
    # Open palm, fingers curling round the light. Local forearm comes from the left.
    with at(x,y,s,turn,flip):
        q=[(-123,-26),(-52,-14),(-23,-31),(-2,-52),(18,-61),(24,-54),(17,-43),(11,-40),(9,-28),(29,-26),
           (75,-49),(81,-42),(78,-36),(42,-12),(89,-29),(98,-26),(96,-17),(54,4),(83,-3),(90,1),(86,10),
           (59,20),(71,18),(77,23),(69,30),(45,36),(10,40),(-20,37),(-50,30),(-134,31)]
        poly(c,q,ink,3)
        poly(sh,q[18:]+[(-111,5),(-24,18),(16,24),(58,4)])
        stroke(ink,(60,20),(42,26),(36,25),2)
        stroke(sh,(9,-28),(-29,-13),(-16,16),5)
        stroke(sh,(-9,-6),(13,-13),(26,15),3)
        for a,b,t in [(9,9,12),(13,14,16),(17,18,20)]:
            stroke(sh,q[a],(26,q[a][1]+6),(11,q[a][1]+7),2.2)
            line(edge,q[b:t],2.7)
        line(edge,q[:6],4)
        poly(sleeve,[(-289,-49),(-103,-51),(-68,-40),(-47,-20),(-58,0),(-51,38),(-68,62),(-114,52),(-224,59)],ink,4)
        poly(ink,[(-210,22),(-103,-29),(-61,-22),(-127,19),(-66,12),(-62,51),(-108,47),(-290,49)],alpha=159)
        line(brass,[(-96,-45),(-75,-26),(-84,4),(-73,36),(-83,54)],5)
        line(edge,[(-178,-48),(-100,-46),(-68,-36),(-52,-20)],3)


@art
def collapse():
    paint('1c3343','735046',297,127,178,'eacca3')
    with at(403,213,.75,32):
        temple(0,0,1,3,'724143','2d4354')
        cliff(0,0,1.17,'323144','795255')
    vortex(256,118,1.26,'c0eee1',112,-33,.63)
    for i in range(65):
        t=r(0,2*pi); radius=r(88,257)
        x,y=253+cos(t)*radius,137+sin(t)*radius*.75
        with at(x,y,r(.15,1.1),r(0,355)): rock(-12,4,26,r(8,23),'2c1d30','73515a')
    for x,y in [(90,199),(133,266),(342,237),(437,130),(249,292)]: coin(x,y,r(.32,.75),r(-90,90))
    glow(207,153,132,cream,167)
    shard(213,126,1.43,39,'9d4438','ffc44b')
    for i in range(7): stroke(warm,(202,140),(r(120,162),r(74,136)),(r(108,132),r(17,74)),r(1,5),211)
    flare(211,122,16)
    reach(128,281,1.42,-33)
    dust(cream,145)


def whale(x,y,s,c):
    with at(x,y,s,-7):
        poly(c,bend((-87,4),(-76,-55),(42,-7))+[(87,6),(102,-10),(128,-11),(103,9),(119,28),(94,22),(80,13)]+bend((80,13),(-83,41),(-87,4)))
        poly(c,[(-19,17),(8,41),(30,46),(11,26),(2,14)])
        stroke('afded0',(-80,7),(-65,28),(5,22),4,144)
        for j in range(4): stroke('afded0',(-55,10+j*2),(-19,21+j*3),(46,15),1,147)
        oval(warm,-55,3,2)


@art
def merit_stone():
    paint('286882','fff1af',384,118,154,'fff3ba')
    moon(374,81,48,cream)
    whale(327,90,1.22,'417e89')
    for j in range(7): cloud(j*79,r(152,184),r(.31,.69),'87c5bd','ffedb4')
    ridge(224,41,'559f9a','72c6ad')
    rect('247080',0,206,500,395)
    stream(355,207,498,'a2e5b6',214,179)
    stream(366,211,159,'f4dd87',65,169)
    oval('d6a968',164,268,183,28)
    rocks(271,'284547','88a057',46,-38,261)
    for j in range(3):
        rect('243040',77+j*7,276-j*9,242-j*7,285-j*9,ink)
        rect('95a977',77+j*7,274-j*9,242-j*7,278-j*9)
    poly('142738',[(105,254),(98,88),(133,48),(177,36),(210,83),(212,256)],ink,4)
    poly('2c5659',[(132,251),(128,89),(177,36),(210,83),(212,256)])
    line('ffe187',[(134,244),(130,93),(176,48),(206,85),(208,245)],3)
    for j in range(3):
        x=149+j*20
        for i in range(11):
            y=99+i*12
            poly('ecc46b',[(x,y-1),(x+6,y+4),(x,y+8),(x-3,y+4)],alpha=seed.randint(109,224))
    for i in range(6):
        a=i*pi/3
        lens(warm,(169,79),(172+13*cos(a),77+13*sin(a)),(169+16*cos(a),79+16*sin(a)),4)
    flare(178,74,9)
    for i in range(6): wings(314+i*20,r(137,174),r(.29,.7),'265565')
    person(247,286,.7,rim=warm,robe='ba4931')
    rocks(391,'131828','2e4952',67)
    for x in [7,53,459,495]: grass(x,392,35,r(41,133),'101c2b','388063',1 if x<250 else -1)


def flame(x,y,s,c='fa6635',hi='ffd575',lean=0):
    with at(x,y,s,lean):
        q=bend((-11,2),(-31,-14),(-17,-53))+[(-11,-34)]+bend((-11,-34),(-2,-46),(-9,-87))+bend((-9,-87),(13,-64),(10,-34))+[(22,-53)]+bend((22,-53),(27,-8),(11,0))
        poly(c,q)
        stroke(hi,(0,0),(-13,-16),(2,-41),15)
        stroke(hi,(0,0),(17,-10),(14,-29),9)


@art
def sea_of_regret():
    paint('14132d','513952',199,137,161,'ef8382')
    moon(179,127,71,'e58a7f')
    ridge(208,46,'432743','885061')
    for i in range(22): flame(i*27,226,r(.31,1.1),'251733','8a5071',-18)
    rect('1c213a',0,198,500,392)
    stream(164,198,268,'eb6a6a',101)
    for i in range(20):
        u,v=r(-34,535),r(202,290)
        stroke('985071',(u,v),(u+17,v-5),(u+99,v+2),3)
    with at(195,261,1.04,-8):
        poly(ink,[(-70,-23),(-37,-9),(48,-8),(74,-19),(55,1),(3,8),(-48,3)])
        stroke('f89c75',(-65,-19),(-12,1),(68,-16),3)
        line(ink,[(9,-7),(11,-115)],4)
        poly('994458',bend((7,-114),(-52,-97),(-64,-34))+[(-31,-39),(6,-26)],ink,2)
        line('ffad81',[(-64,-34),(-34,-38),(7,-31)],2)
        for j in range(4): stroke('472441',(8,-40-j*15),(-28,-52-j*11),(-57+11*j,-49-j*17),3)
        person(30,-9,.54,robe='ce6e55')
        flare(46,-23,8)
    for flank in (False,True):
        with at(250,326,1,0,flank):
            if flank: v=148
            else: v=0
            with at(0,v):
                poly('0b1024',bend((282,4),(180,-258),(31,-167))+bend((31,-167),(170,-196),(63,-68))+[(0,0),(65,99),(303,77)])
                for j in range(13):
                    u=r(53,267); v=-160+.003*(u-70)**2
                    flame(u,v+20,r(.25,1.4),'0c1020','422844',-37)
                    stroke('a85867',(u,v),(u+85,v+28),(u+20,v+128),r(2,6),144)
    for j in range(56):
        u,v=r(-21,521),r(286,388)
        stroke('885271',(u,v),(u+42,v-33),(u+117,v+1),r(2,7),144)
    dust('fd9b71',118,(23,86,480,311),2)


def beam(x,c,shine):
    rect(c,x-18,-13,x+16,400,ink,3)
    rect(shine,x-16,-15,x-11,390,alpha=172)
    for j in range(6):
        u=x+r(-16,17)
        stroke(ink,(u,0),(u-2,201),(u+5,390),r(2,5),96)
    for j in [16,36,297,319]: rect(brass,x-21,j,x+20,j+6,ink,2)


@art
def painted_lives():
    paint('654037','c1754e',252,116,230,'ffdf93')
    moon(298,123,54,'eb7751')
    ridge(211,126,'955947','ebb567')
    for j in range(7): cloud(j*84,r(71,147),r(.21,.4),'cb925f','ffdda0')
    for x,h in [(109,176),(364,186),(283,202),(168,214),(437,242)]:
        temple(x,h,.48,3,'b5683b','4b5144','ffc16e','542c31')
    poly('dfad6d',[(0,204),(229,190),(531,251),(515,390),(-15,392)])
    for j in range(20):
        x,y=r(39,449),r(193,273)
        person(x,y,r(.21,.53),c='522933',robe=pick(['b63737','497362','e09d4a']),hat=j%3)
    for x,y,s in [(128,277,1.08),(264,298,1.33),(380,280,.91)]:
        with at(x,y,s):
            person(0,0,c='493034',rim=warm,robe=pick(['276562','ca4435']),hat=x==128)
            if x==128:
                line('6e392e',[(-32,-37),(30,-37)],4)
                for i in [-24,27]:
                    line('5c352c',[(i,-37),(i,-22)],1.8)
                    oval('965135',i,-16,11,8,'532932')
            elif x==264:
                line('603828',[(9,0),(31,-69)],5)
                poly('c2472e',[(31,-69),(49,-68),(38,-54),(46,-45),(27,-51)])
            else: oval('ba5b3e',16,-25,11,14,ink)
    for i in range(23):
        x,y=r(26,498),r(-13,288)
        line('61303a',[(x,y),(x-12,y+15),(x-6,y+21),(x-23,y+49)],r(.4,1.7),87)
        poly('ffdf9c',[(x,y),(x-4,y+17),(x-17,y+10)],alpha=95)
    for i in (13,488): beam(i,'4b242c','a85931')
    for y in (3,306):
        rect('34212b',0,y,500,y+16,ink,2)
        for i in range(18):
            x=i*31
            line('b76a3a',[(x,y+7),(x+13,y+7),(x+13,y+12),(x+20,y+12),(x+20,y+3),(x+3,y+3)],1.6)
    rect('241c28',0,325,500,401)
    person(195,390,2.51,3,'191526','e7a35e','304057',False)
    stroke(ink,(229,280),(259,269),(278,220),22)
    line(brass,[(268,241),(288,195)],4)
    glow(283,213,43,'ffe69a',145)
    for j in range(7): stroke('f7d889',(285,212),(319,213),(326+r(-13,36),131+j*11),2.2,174)


def leaf(x,y,s,angle,c='41a36b'):
    with at(x,y,s,angle):
        lens(c,(0,0),(19,-25),(8,-65),29,ink)
        stroke('d5d977',(1,0),(17,-26),(8,-60),3)
        for i in range(4):
            y=-10-i*10
            stroke('a3cb62',(10,y),(14,y-4),(21,y-10),2)


@art
def bean_soldier():
    paint('5d272e','c88046',159,207,204,'ffcf65')
    for j in range(16): cloud(r(0,524),r(5,109),r(.27,.73),'974538','f1954c')
    for j in range(8): temple(j*76,235,r(.28,.59),2,'a5492e','593a3a','ffd46f','441e2a')
    for j in range(26): flame(r(0,514),279,r(.46,1.63),lean=-18)
    with at(293,191,1.27,15):
        for j in range(13): leaf(r(-65,64),r(-66,19),r(.65,1.11),r(-77,54),'306843')
        for a in [-1,1]:
            with at(0,0,1,0,a==1):
                stroke(ink,(41,-19),(96,-5),(125,85),79,255,48)
                stroke('325645',(41,-19),(96,-5),(125,85),72,255,40)
                for i in range(3):
                    x=60+21*i; y=-22+26*i
                    oval('557e43',x,y,29,29,ink,3)
                    stroke('b2bc4f',(x-24,y-4),(x,y-46),(x+26,y),9)
                leaf(79,18,.81,54,'60953d')
        poly('223537',[(-65,-31),(0,-42),(52,-25),(58,139),(-48,155)],ink,4)
        for i in range(8): leaf(r(-49,53),133,r(.94,1.49),r(-27,37),'335738')
        for i in range(3):
            with at(0,i*23):
                poly('45643e',[(-53,0),(7,14),(49,-4),(44,21),(3,39),(-49,22)],ink,3)
                line('a2a444',[(-49,20),(3,36),(44,19)],3)
        oval('263f35',-3,-54,42,46,ink,3)
        poly('608139',[(-47,-60),(-30,-89),(0,-110),(23,-85),(46,-63),(6,-70)],ink,3)
        for a in [-1,1]:
            u=17*a
            lens('fff6a6',(4*a,-46),(17*a,-47),(30*a,-60),8,ink)
            glow(u,-51,18,'ffff5a',143)
            stroke('92b949',(39*a,-51),(36*a,-21),(13*a,-17),7)
        stroke('92ac4f',(-27,-32),(-4,-9),(27,-36),5)
        for j in range(7):
            stroke('1b302c',(52,61),(108,-51),(178+r(-38,82),r(-122,33)),r(5,14))
    poly('201326',[(0,242),(140,281),(204,353),(329,309),(524,268),(530,393),(-23,391)])
    for j in range(5):
        x,y=24+34*j,298+12*j
        person(x,y,r(.47,.86),-14,robe='ac3b2d')
        line(ink,[(x+13,y),(x+55,y-98)],3)
    rocks(383,'1d1626','684138',53)
    dust('ffc05b',197,(16,62,498,364),2.3)


def jar(x,y,s,jade='652842',high='e77743'):
    with at(x,y,s):
        oval(ink,0,2,41,10)
        for side in [-1,1]:
            with at(0,0,1,0,side<0):
                line(ink,bend((37,-85),(96,-73),(50,-42)),14)
                line(jade,bend((37,-85),(96,-73),(50,-42)),8)
        q=bend((-26,-99),(-90,-84),(-41,-6))+bend((-41,-6),(0,11),(41,-6))+bend((41,-6),(87,-82),(26,-99))
        poly(jade,q,ink,3)
        poly(mix(jade,high,.6),q[:14]+[(-3,-9),(11,-58),(-4,-89)])
        stroke(high,(-51,-66),(-54,-41),(-38,-19),11)
        stroke(cream,(-53,-71),(-55,-61),(-52,-49),3)
        for j in [0,8,59]:
            line('361c29',bend((-52,-76+j),(0,-53+j),(54,-76+j)),5)
            line('fdc369',bend((-52,-78+j),(0,-56+j),(54,-78+j)),1.8)
        rect(jade,-25,-115,24,-92,ink,3)
        oval(high,0,-98,36,11,ink,2)
        oval(high,0,-113,34,9,ink,3)
        oval('271621',0,-113,27,6)
        stroke('e43b29',(8,-98),(51,-111),(80,-72),9)
        stroke('cd382f',(10,-98),(57,-84),(28,-35),8)


def bamboo(x,y,s,angle=0):
    with at(x,y,s,angle):
        for j in range(5):
            v=-91*j
            rect('21423b',-9,v-90,8,v,ink,2)
            rect('507147',2,v-87,6,v,alpha=130)
            rect('26362b',-12,v-92,10,v-84,ink)
            stroke('8b9e48',(-9,v-92),(1,v-88),(12,v-90),2.4)
            if j%2:
                for i in range(11):
                    u=r(8,93); z=v-80-u*.33
                    lens(pick(['233832','2d5740','416443']),(u,z),(u+12,z+1),(u+r(5,52),z+r(-35,73)),r(7,18))
                stroke(ink,(6,v-82),(22,v-93),(110,v-114),4)


@art
def wine_trail():
    paint('365d5d','a9884d',224,124,152,'ffdf91')
    moon(194,96,37,'ffe7a2')
    ridge(170,83,'78915c','a9b56e')
    for j in range(6):
        x=78+j*53; y=r(146,193)
        pine(x-18,y,.7,'354d40','73875a')
        temple(x,y,r(.2,.35),1,'995335','31473e','f4c566','253338')
    for j in range(4): bamboo(j*25,304,.94,r(-14,12))
    ridge(246,46,'1c3431','546342')
    for i in range(15): grass(i*32,270,18,r(45,79),'1c342c','849649')
    crag(444,329,125,280,'161e27','345248','737b53')
    poly('151a20',[(360,310),(390,265),(402,212),(431,189),(427,254),(463,327)])
    rock(9,413,400,121,'293131','99824b')
    jar(151,333,1.47)
    for k in range(7):
        u=149+r(-29,18)
        line(cream,bend((u,170),(62,86),(233,121))+bend((233,121),(381,149),(388,211)),r(.6,3),136)
    for j in range(11):
        t=j/10; x=216+124*t; y=263-23*sin(t*pi*1.7)
        z=7+6*t
        stroke(ink,(x,y+2),(x-2,y+21),(x+5,y+17),3)
        oval('d8b780',x,y,z,z+3,ink,1.8)
        oval('f9e9b7',x-2,y-4,z*.79,z*.86)
    oval(ink,344,287,3.2)
    stroke(ink,(334,283),(339,261),(349,261),3)
    for j in range(12): grass(r(7,500),399,19,r(33,88),'111e26','334d34')
    dust('ffdb78',67)


def cart(x,y,s):
    with at(x,y,s):
        poly('7e3840',[(-48,-74),(19,-94),(62,-59),(65,-22),(-42,-15)],ink,3)
        poly('d7a564',[(-57,-24),(-52,-66),(-45,-87),(-29,-98),(28,-103),(42,-94),(18,-72),(14,-27)],ink,3)
        for u in [-41,-18,8]: line('5f302a',bend((u,-24),(u,-95),(u+22,-99)),4)
        oval('452632',40,-60,22,38,ink,3)
        rect('593033',-66,-31,69,-15,ink,3)
        for u in [-38,43]:
            oval('421d23',u,-11,24,26,ink,3)
            for j in range(5):
                with at(u,-11,1,j*36): line('cf8540',[(0,-23),(0,23)],3)
            oval('722b23',u,-11,7,7,ink,2)
            line('d27d3b',ellipse(u,-11,23,24),3)


@art
def ambush():
    paint('4a3752','e19449',251,168,191,'ffc459')
    ridge(180,135,'865157','bd7859')
    crag(502,264,208,258,'41293f','843f47','c56543')
    crag(-4,264,184,331,'482636','8f4740','992f34')
    poly('633143',[(0,199),(164,215),(290,199),(508,206),(517,405),(-10,406)])
    poly('bd623c',[(101,400),(306,301),(212,226),(238,194),(305,237),(412,293),(482,393)])
    for j in range(18): flame(r(113,363),r(178,252),r(.67,1.94),lean=24)
    for x,y,s in [(174,205,.39),(224,236,.58),(311,276,1.03)]: cart(x,y,s)
    for j in range(7):
        person(r(137,279),r(247,322),r(.43,.88),r(-26,15),robe='ed5329',hat=j%2)
    for j in range(24):
        x=r(14,513); y=r(25,275)
        with at(x,y,r(.36,1.21),r(-63,-35)):
            line('f8ad59',[(0,20),(0,-160)],2,78)
            line(ink,[(0,-70),(0,0)],2.5)
            poly(ink,[(-5,-2),(0,14),(5,-4)])
            poly(ink,[(-5,-70),(0,-62),(5,-70),(5,-60),(0,-55),(-5,-60)])
    with at(456,417,2.44,10,True):
        person(0,0,1.46,rim='f8ad59',robe='79283a')
        line(ink,bend((29,-99),(64,-65),(30,-25)),4)
        line(ink,[(29,-99),(15,-62),(30,-25)],1.5)
        line(ink,[(4,-61),(69,-58)],2)
        stroke(ink,(4,-58),(23,-69),(43,-60),9,255,6)
    rocks(397,'201526','51232f',55)
    dust('ffbf63',169)


def scroll(x,y,s,turn=0):
    with at(x,y,s,turn):
        rect('d5a35f',-50,-30,50,32,ink,3)
        rect('f5d893',-46,-23,48,20)
        for u,v,t in [(-22,0,.6),(-3,4,1),(12,4,.75),(24,5,.63)]:
            poly('9b603e',[(u-19*t,v+10*t),(u-8*t,v+2*t),(u,v-15*t),(u+5*t,v-3*t),(u+8*t,v-5*t),(u+17*t,v+10*t)])
            stroke('e8b877',(u,v-12*t),(u-2*t,v+2*t),(u-11*t,v+9*t),3)
        oval('be522f',19,-10,6)
        for u in [-52,51]:
            rect('553034',u-3,-43,u+4,43,ink)
            rect('a84730',u-6,-33,u+7,34,ink,2)
            rect('ed924a',u-3,-32,u+1,32)
            for v in [-34,34]: oval(brass,u,v,8,4,ink)


@art
def examination():
    paint('442532','88493b',205,102,159,'ffd279')
    for i in range(9):
        u=58*i
        rect('d49255',u-26,21,u+26,197,'69362c',6)
        for j in range(2): rect('ffe096',u-21+j*21,39,u-6+j*21,162,alpha=173)
        for j in range(4): line('643135',[(u-26,59+j*32),(u+26,59+j*32)],4)
    for x in [27,139,361,472]: beam(x,'6c2a2a','dc8852')
    rect('432331',0,187,500,390)
    for u in [82,188,304,412]:
        line('221922',[(u,0),(u,54)],3)
        oval('be4931',u,54,25,28,ink,2)
        oval('f49137',u,53,14,23)
        glow(u,54,35,'ffb939',147)
        rect('521f29',u-10,22,u+9,28)
        rect('521f29',u-10,77,u+9,83)
        line(brass,[(u,83),(u,99)],3)
    with at(244,195,1.68):
        person(0,0,1,robe='813630',hat=False)
        poly('edbd73',[(-5,-54),(-4,-46),(0,-37),(4,-49),(3,-55)])
        line('39202b',[(11,-47),(28,-38),(42,-51)],7)
    poly('904333',[(162,175),(330,175),(501,391),(5,391)],ink,5)
    for j in range(12):
        y=198+15*j; z=74+(y-175)*.67
        stroke('cd7540',(247-z,y),(227,y-4),(247+z,y),r(1,4),143)
    for j in range(3):
        for flank in (False,True):
            with at(250,0,1,0,flank):
                person(147+j*19,222+j*76,1.12+j*.46,c='191523',rim='faaf53',robe='434050',hat=False)
    scroll(237,303,1.31,-7)
    glow(266,242,101,'4bffe9',147)
    fly(267,229,2.87,'a9ffeb')
    stroke('65edd7',(286,202),(330,178),(316,109),3)
    dust('ffdd80',83)


@art
def vein_in_stone():
    paint('160f1c','6a4945',247,188,130,'fac564')
    for y in range(55,411,43): rocks(y,'2b2031','6a4542',78)
    with at(257,201,1,-18):
        q=[(-166,33),(-138,-52),(-101,-83),(-10,-91),(76,-83),(123,-68),(148,-23),(138,41),(87,83),(-31,89),(-115,67)]
        poly('24333a',q,ink,5)
        for i in range(11):
            a,b=q[i-1],q[i]
            poly(pick(['655756','a88161','895c46','4a4442']),[a,b,(a[0]*.43,a[1]*.47)])
        for t,c in [(.84,'307b6d'),(.76,'54b899'),(.7,'285456'),(.59,'112838')]:
            poly(c,[(u*t,v*t) for u,v in q],mix(c,ice,.48),2)
        for i in range(21):
            a=i*.3; x,y=72*cos(a),45*sin(a)
            shard(x,y,r(.32,.99),r(-21,21)+a*180/pi,'2b918b',ice,'244441')
        glow(0,0,79,'7affe8',195)
        with at(-3,-3,2.32,51): fly(0,0,1.02,warm)
        flare(3,7,19,cream)
    with at(384,162,1.28,45):
        rect('783831',-11,-151,9,37,ink,3)
        line('e69c57',[(-6,-118),(-6,28)],4)
        poly('45404a',[(-17,-18),(19,-18),(9,7),(0,44),(-14,3)],ink,3)
        poly('c3c7a5',[(-14,-17),(-5,-15),(0,44),(-11,10)])
    rocks(389,'241b2b','584043',72)
    for j in range(23):
        x,y=r(18,449),r(33,359)
        if (x-257)**2+(y-179)**2>122**2: shard(x,y,r(.18,.51),r(-80,80),'258172',ice)
    dust('dbffbe',147,(96,65,455,366))


def letter(x,y,s,turn=0):
    with at(x,y,s,turn):
        rect('cf8c56',-61,-34,62,39,ink,3)
        poly('ffda92',[(-60,-33),(62,-33),(0,16)],'643337',2)
        poly('eab769',[(-58,36),(0,3),(59,36)],'814236',1.7)
        oval('8f2336',0,9,14,13,'592331',2)
        oval('ca3a34',-2,7,10,10)
        stroke('f68555',(-10,6),(-9,-3),(6,1),3)


@art
def courier():
    paint('294456','e99767',308,99,171,'ffd994')
    moon(358,79,42,'ffe8ac')
    ridge(257,92,'855764','bc7064')
    for j in range(6): cloud(j*89,r(116,242),r(.27,.64),'996877','eeb478')
    ridge(384,53,'331c32','673646')
    for i in range(5):
        x=157+i*81
        rect('392238',x-39,285,x+41,386)
        temple(x,r(292,326),r(.38,.68),2,'703335','2c243a','f6a24c')
    with at(122,277,1.65,-14):
        person(0,19,1.88,c='1a1c31',rim='f1bf86',robe='256474')
        stroke('1a1c31',(6,-61),(29,-28),(67,-51),24,255,9)
        stroke('efd399',(62,-51),(68,-50),(78,-57),6)
    for j in range(8):
        stroke('ffda7b',(246,139),(219,r(213,269)),(64,r(233,317)),r(1.7,5),169)
    with at(281,147,1.22,-14):
        for flank in (False,True):
            with at(0,0,1,0,flank):
                for j in range(6):
                    u,v=87+j*6,-104+j*16
                    q=bend((24,3),(49,v-9),(u,v))+bend((u,v),(99,v+36),(36,17))
                    poly('fbe3b8',q,'703a44',1.6)
                    stroke('cc7e55',(38,9),(68,v+11),(u-7,v+7),3)
        letter(0,1,.97,4)
    for x,y,s in [(403,43,.31),(421,99,.43),(344,33,.23)]: letter(x,y,s,-21)
    roof(126,346,257,'181729','ac5347','0b1122')
    dust(warm,117)


def sword(x,y,s,turn):
    with at(x,y,s,turn):
        poly('999e9b',[(-9,-107),(8,-107),(6,-23),(0,12),(-8,-14)],ink,2.6)
        poly('3b4859',[(8,-107),(0,-100),(0,12),(7,-24)])
        rect('553041',-5,-144,5,-107,ink)
        for j in range(6): line('bc8049',[(-5,-139+j*5),(5,-132+j*5)],2)
        oval(brass,0,-145,8,6,ink,2)
        poly(brass,[(-24,-113),(0,-106),(24,-111),(19,-101),(0,-98),(-21,-103)],ink,3)
        stroke('942e30',(0,-136),(28,-114),(62,-135),9)
        stroke('c9483b',(4,-135),(18,-121),(52,-116),4)


@art
def last_request():
    paint('4c3e54','833948',375,131,205,'faae59')
    moon(373,134,55,'ffce7d')
    ridge(245,55,'863f46','a05e4e')
    ridge(293,81,'42273a','733949')
    for j in range(10): wings(r(256,431),r(79,162),r(.29,.88),'3a2436')
    for j in range(20): grass(27*j,340,27,r(66,135),'392233','925031')
    sword(334,294,1.46,11)
    rock(-111,382,291,274,'21172b','613341')
    with at(184,234,1.94,10):
        poly('171427',[(-42,-28),(-21,-47),(2,-42),(24,-12),(51,16),(81,25),(93,46),(43,39),(11,44),(-57,46),(-41,8)])
        poly('70313d',[(-32,-40),(-12,-42),(2,-31),(-5,-17),(13,15),(-30,39),(-24,20),(-39,7)])
        oval('261628',-2,-47,15,18)
        poly('2d1c2b',[(-48,-57),(-5,-81),(37,-45),(0,-43),(-18,-45)],ink,3)
        poly('a05c36',[(-46,-57),(-4,-81),(-7,-51)])
        line('eda862',[(-47,-58),(-5,-81),(37,-46)],2)
        stroke('e4984e',(-35,-30),(-22,-7),(4,9),3)
        stroke('261325',(-28,-19),(-12,17),(22,17),23,255,8)
        letter(23,17,.38,21)
        stroke('a86343',(11,10),(15,19),(24,20),6)
    for j in range(23): grass(j*26,398,16,r(41,95),'151526','3e1d30')
    for j in range(36):
        x,y=r(12,498),r(63,356)
        lens('eb8634',(x,y),(x+7,y-5),(x+16,y-3),r(1.4,6))


def elixir(x,y,s):
    with at(x,y,s):
        oval('1d4656',0,5,24,24,ink,2.5)
        oval('32a49c',-4,7,17,16)
        rect('245366',-9,-31,9,-7,ink,2)
        rect(brass,-8,-39,8,-30,ink,2)
        rect('e5ae57',-13,-29,13,-22,ink)
        stroke(ice,(-18,0),(-22,9),(-11,15),6)
        oval('d4f991',0,10,7)
        glow(0,9,11,ice,180)


@art
def fire_sale():
    paint('2d1725','ab592d',297,156,203,'ffb13d')
    crag(487,352,191,334,'301623','602633','b04225')
    crag(38,391,135,300,'20152b','673333','8d3028')
    for x,y,col in [(129,209,'f49a37'),(244,126,'ffe573'),(385,179,'9aeeb7')]:
        for j in range(6):
            u=x+r(-43,33)
            poly(col,[(x,y+46),(u-25,-10),(u+18,-10)],alpha=34)
            stroke(col,(x,292),(u,y-25),(u,-23),r(2,6),123)
        glow(x,y,59,col,130)
        for j in range(5): line(col,ellipse(x,y+40,48-j*6,10-j),1,154)
    scroll(130,202,.73,8)
    elixir(244,129,1.49)
    shard(382,168,1.3,13,'59c2ae',cream)
    rocks(383,'181426','864736',104)
    oval('643034',258,304,171,38,ink,4)
    oval('d59f45',258,298,172,27,ink,3)
    oval('402336',258,298,147,24)
    for j in range(5): line('fca347',ellipse(258,294,135-j*24,18-j*3),2,165)
    for j in range(3): flare(114+j*137,277,13)
    dust('ffdd8a',165,(54,34,444,330),2.1)


@art
def burned_recipe():
    paint('281925','482133',223,191,191,'d47735')
    for j in range(10):
        with at(250,190,1,-24):
            y=-301+j*61
            rect('45242c',-440,y,442,y+61,ink,2,139)
            for k in range(10):
                u,v=r(-320,260),y+r(2,59)
                stroke('9a4c36',(u,v),(u+62,v+5),(u+r(76,228),v),r(.5,5),126)
    with at(237,183,1.62,-13):
        q=[(-100,-77),(-54,-75),(-43,-66),(-45,-72),(27,-76),(31,-72),(60,-75),(55,-59),(77,-53),(90,-35),(83,-20),(59,-9),(88,-7),(85,20),(67,32),(76,49),(47,64),(34,58),(30,62),(13,54),(-23,64),(-42,60),(-96,72)]
        for t,c in [(1.07,'2f1a28'),(1.025,'bc5726'),(1,'e1ac60')]: poly(c,[(u*t,v*t) for u,v in q])
        rect('814436',-101,-83,-88,74,ink,2.3)
        line('e3ad65',[(-97,-80),(-97,72)],3)
        for j in range(24):
            x,y=r(-75,57),r(-62,50)
            oval('8e482b',x,y,r(1,7),r(1.5,4),alpha=61)
        with at(-14,-11,1.02,-33):
            c='54312e'
            for flank in [False,True]:
                with at(0,0,1,0,flank):
                    for i in range(3): line(c,[(4,i*9),(17+i*3,i*9-6),(33+i*3,i*12+3)],1.25)
                    line(c,bend((0,0),(29,-42),(46,-22))+bend((46,-22),(52,-2),(5,7)),1.45)
                    stroke(c,(2,-7),(5,-28),(17,-39),2)
            for j in range(5): oval('895233',0,j*7,9-j,7,c,1.3)
            oval(c,0,-6,8,8)
            for k in range(4): line(c,[(0,0),(53,14+k*4)],.65,169)
        for j in range(3):
            x=-68+j*16
            line('80362c',ellipse(x,37,6,7),1.6)
            stroke('683129',(x,37),(x+8,28),(x+11,29),1.2)
    for j in range(6): flame(337+j*11,256-j*14,r(.28,.74),lean=32)
    glow(386,210,69,'ff7b2f',162)
    coin(74,276,.81,-13); elixir(106,308,1.23)
    dust('ffbd50',115,(194,78,477,341),2)


@art
def longevity():
    paint('35182c','7f3b38',231,156,170,'ffb751')
    moon(243,152,96,'f5cd72')
    for j in range(5): cloud(j*117,r(178,264),r(.36,.69),'b85f44','f6c36e')
    for flank in [False,True]:
        with at(250,380,1,0,flank):
            stroke('221724',(4,38),(219,-31),(284,-249),56,tip=23)
            stroke('442331',(13,46),(111,-102),(260,-112),24,tip=7)
            for j in range(24):
                t=r(0,1); u=69+176*t; v=-10-159*t
                leaf(u,v,r(.52,1.71),r(-89,41),'345445' if j%2 else '2e3c3a')
                if j%4==0:
                    oval('af352c',u,v,13,14,ink,2)
                    oval('e5582b',u+2,v-4,8,9)
                    oval(warm,u-1,v-7,3)
    with at(242,163,1.23,17):
        for j in range(16):
            t=j/16; u=-27+54*t
            q=bend((u,-19),(u-40,32),(u+18,66))+bend((u+18,66),(u+54,92),(u+r(15,45),129))
            line('72383a',q,5)
            line(pick(['edc990','ffefbd','fff7d8']),q[:-3],3.3)
        for i in range(9):
            x,y=sin(i*.61)*18,62-13*i
            oval('dda364',x,y,11+2*i,10+i,'672e2b',1.9)
            oval('ffdda4',x-2,y-4,8+2*i,8+i)
            stroke(cream,(x-i*2,y-5),(x-6,y-18),(x+i*2,y-6),5)
        for a in (-1,1):
            stroke('723931',(-10,-46),(a*42,-111),(a*50,-83),5)
            stroke(cream,(-10,-46),(a*40,-106),(a*50,-83),3)
            oval('e79944',a*50,-84,5,6,'682831')
        oval('f4cc8c',-15,-51,31,31,'59313a',2.5)
        oval('ffeca7',-19,-60,25,19)
        for u in [-31,-1]:
            stroke('643335',(u-6,-50),(u,-44),(u+6,-51),3)
            stroke(cream,(u+6,-55),(u,-64),(u-15,-53),4)
        line('a3492f',[(-16,-72),(-11,-65),(-16,-60),(-21,-65),(-16,-72)],2.2)
        for sg in [-1,1]:
            stroke(cream,(-15,-42),(sg*42,-16),(sg*55,-53),8)
            stroke(cream,(-15,-42),(sg*34,-18),(sg*87,-39),4)
        stroke(cream,(-23,-38),(-48,5),(19,62),14)
    dust('ffe19c',151,(57,34,427,343),2.2)
    flare(182,127,14)


@art
def splinter():
    global img,d
    paint('230f36','343449',244,178,203,'7861b1')
    dust('eebcff',212)
    for j in range(33):
        x,y=r(-30,534),r(-70,435)
        u=r(.15,1.43)
        shard(x,y,u,r(-86,86),'7052aa','e694f3','291334')
    border=[(83,186),(182,91),(324,32),(404,172),(304,311),(160,282)]
    poly('99c4df',border,'281540',6)
    poly('5843b1',[border[0],border[5],border[4],(223,166)])
    poly('412153',[border[3],border[4],(223,166)])
    gem=[(108,189),(202,101),(309,54),(374,171),(288,265),(164,255)]
    outer=img
    paint('316983','f1cb87',200,151,117,'ffe8a1')
    moon(228,148,31)
    ridge(214,77,'467471','77a27e')
    ridge(230,56,'325457','688968')
    for j in range(3): cloud(185+j*40,185,.32,'abb99a','ffebb9')
    cliff(289,174,.76,'1b3745','4e9a76')
    temple(292,171,.27,2,'8e3945','34485a')
    for j in range(6): pine(129+12*j,242,.64,'193a3b','426749')
    for j in range(4): stroke(ice,(255+j*6,176),(262+j*3,209),(241+j*6,291),4,209,11)
    cloud(221,259,.76,'709794','d3f1d1')
    mask=Image.new('L',img.size,0)
    ImageDraw.Draw(mask).polygon(to_px(gem),fill=255)
    outer.paste(img,(0,0),mask)
    img=outer; d=ImageDraw.Draw(img,'RGBA')
    for j in range(6):
        poly(pick(['a264cd','77d9e3','ea9af9']),[border[j-1],border[j],gem[j]],alpha=115)
        line('e9bcff',[border[j],gem[j],gem[j-1]],2.3,187)
    poly('ffdafa',[(202,102),(224,92),(128,220),(119,204)],alpha=70)
    for i in [0,2,4]: flare(*border[i],15,ice)
    for x,y,s,a in [(103,336,1.4,48),(384,295,.92,-47),(420,55,.59,-38)]: shard(x,y,s,a,'6254ae','ffa4f1')


@art
def broken_aperture():
    paint('24142d','c64735',301,143,146,'ffad3d')
    for i in range(9): cloud(72*i,r(14,72),r(.61,1.32),'2a1929','61344d')
    for i in range(5): thunder(114+i*76,-24,228+i*23,196,'f3aaff')
    ridge(188,52,'872e36','cc5332')
    for j in range(22): flame(r(15,499),224,r(.34,1.16),lean=23)
    for x,y,angle in [(78,176,-31),(403,179,23)]:
        with at(x,y,.37,angle): temple(0,0,1,2,'642b3c','43263b','ff9041')
    rect('361e31',0,197,506,388)
    for j in range(24):
        a=j*pi/23; b=a+r(.14,.22); z=r(.88,1.27)
        def pt(t,w): return 256+131*cos(t)*w,224+48*sin(t)*w
        q=[pt(a,z),pt(a-.05,z+1),pt(a+.08,z+1.33),pt(a,5),pt(b,5),pt(b-.12,z+1.3),pt(b,z+.2),pt(a+.12,z-.12)]
        poly(pick(['482233','271a2b','381927']),q,'a43827',1)
        poly('76293a',[pt(a,z),pt(b,z+.2),pt(a+.07,z+1.4)])
        line('ff7f2f',q[:4],r(1,4),173)
    for i in range(7):
        u,v=r(18,488),r(260,402)
        rock(u,v,r(29,89),r(12,32),'24192c','81232f')
    oval('170f22',257,225,141,49,'ff9d2d',4)
    for i in range(59):
        a=r(0,6.3); x,y=256+139*cos(a),225+48*sin(a)
        stroke('ffb432',(x,y),(x-r(4,10),y-14),(x+r(-26,17),y-r(18,59)),r(1,6),179)
    glow(254,222,97,'fa572a',156)
    with at(247,213,.9,19):
        rock(-26,3,56,21,'231725','8f3e3a')
        temple(0,-14,.19,1)
    for j in range(44):
        x,y=r(19,465),r(102,322); z=r(1,7)
        poly(ink,[(x,y-z),(x+z,y),(x-1,y+z),(x-z,y+2)])
    person(159,356,.89,rim='ffc766')
    dust('ffe25e',197,(4,56,490,371),2.6)


def thorn(x,y,s,turn):
    with at(x,y,s,turn):
        q=bend((0,0),(117,-47),(181,31))
        line('0e1021',q,12)
        line('56274a',[(u,v-4) for u,v in q],2.7)
        for j in range(1,15,2):
            u,v=q[j]; h=(-1)**(j//2)*r(12,28)
            poly('130e20',[(u-5,v),(u+10,v),(u-4,v-h)])
            stroke('ae3e70',(u+7,v),(u,v-h*.55),(u-4,v-h),1.5)


@art
def unmarked_immortal():
    paint('100f26','401831',268,160,138,'b54a85')
    moon(254,166,83,'f99abb')
    for j in range(19): thorn(r(-160,509),r(22,400),r(.63,1.61),r(-150,170))
    glow(260,149,132,'cb4774',181)
    with at(256,175,1.37,16):
        for flank in [False,True]:
            with at(0,0,1,0,flank):
                poly('572b66',bend((3,11),(83,-22),(91,48))+bend((91,48),(49,25),(86,97))+bend((86,97),(34,88),(7,13)),ink,4)
                stroke('f44c8a',(21,17),(74,17),(72,82),6)
                q=bend((1,-12),(47,-99),(138,-76))+[(116,-58),(110,-41),(99,-38),(93,-19),(76,-17),(73,-6),(51,1),(47,9),(26,16),(4,14)]
                poly('252347',q,ink,4)
                for j in range(5):
                    stroke('885691',(7,7),(38,-32),(127-12*j,-72+15*j),3)
                stroke('d95080',(16,-18),(46,-68),(126,-75),7)
                lens('d95d8c',(24,-12),(53,-39),(91,-46),22,ink)
                oval('27203f',56,-29,12,13,'ffa291',2)
                oval('ffe9a1',55,-33,4,5)
                for j in range(3): line(ink,[(4,-1),(32,10+j*8),(36+j*9,48+j*7)],2.4)
                stroke(ink,(0,-12),(39,-74),(12,-93),4)
                flare(13,-92,5,'ff83aa')
        for j in range(7):
            oval('491d4d',0,36-j*9,7+j,8,ink,2)
            stroke('f56a99',(-5-j,35-j*9),(-1,41-j*9),(5+j,35-j*9),2)
        oval(ink,0,-22,12,12)
        oval('ffce77',0,-21,6,8)
        oval(ink,0,-22,2,6)
    thorn(-21,243,1.71,25); thorn(512,226,1.5,149)
    dust('ff9dc6',146,(14,27,481,369),1.7)


def beetle(x,y,s,turn=0):
    with at(x,y,s,turn):
        for flank in (True,False):
            with at(0,0,1,0,flank):
                for j in range(3):
                    v=j*14-13
                    line(ink,[(8,v),(33,v*1.6),(41,v*2.1+4)],4.8)
                    line('df802a',[(8,v),(33,v*1.6),(41,v*2.1+4)],2)
                stroke(ink,(6,-25),(21,-42),(10,-58),4)
                stroke(warm,(5,-25),(20,-46),(11,-57),1.6)
        oval('ae4e2c',0,-18,16,16,ink,3)
        oval('b96325',0,7,24,32,ink,3)
        oval('ed982c',-3,6,21,27)
        oval('ffe681',-7,-3,14,17)
        line('6a3030',[(0,-17),(0,37)],2)
        stroke(cream,(-17,9),(-24,-9),(-6,-17),4)
        for u in [-12,12]:
            oval(ink,u,-25,3)
            for j in range(3): stroke('913d20',(u,0+j*8),(u*.5,4+j*8),(0,2+j*8),2)
        flare(-13,-8,7)


@art
def fool_gold():
    paint('301528','603031',156,145,123,'ffb748')
    for i in range(11):
        x,y=r(6,496),r(0,222)
        line('271626',[(x,-3),(x,y)],2)
        glow(x,y,39,'ffa905',125)
        oval('ae3e31',x,y,19,21,'53222b',2)
        oval('e47a2e',x,y,12,19)
    poly('151324',[(196,375),(228,183),(273,151),(309,52),(373,8),(419,64),(447,182),(493,226),(529,365)])
    poly('703340',[(236,209),(296,80),(374,9),(405,41),(349,31),(325,78),(294,144)])
    poly('392039',[(265,203),(314,65),(350,34),(389,45),(430,111),(398,93),(350,77)])
    for u in [320,374]: lens('ffc574',(u-13,106),(u,114),(u+11,99),5)
    lens('eaab72',(318,135),(353,163),(382,114),10)
    for j in range(7):
        x=328+j*6; y=144-(j-2)**2*.75
        line('714135',[(x,y-4),(x+1,y+4)],1.4)
    reach(324,240,1.29,2,True,'a65440','e29456','532538','492138')
    rect('461f27',-3,301,504,385)
    for j in range(41): coin(r(0,511),r(289,390),r(.51,1.04),r(-15,15))
    glow(222,149,78,'ffb030',207)
    beetle(225,153,1.73,-17)
    flare(194,128,17)
    dust('ffd872',104,(63,64,410,311))


@art
def tributary():
    paint('17132c','20315a',214,127,153,'645a95')
    dust('ceb1dd',212)
    moon(188,121,44,'f6b286')
    ridge(195,92,'3b345e','a97184')
    ridge(226,65,'191f40','473863')
    for j in range(3): cloud(j*183,168,.41,'734c72','e6a585')
    def river(dx):
        return (bend((173+dx*.14,159),(456+dx*.42,175),(206+dx*.65,220),26)
               +bend((206+dx*.65,220),(-36+dx,259),(229+dx*1.44,316),22)
               +bend((229+dx*1.44,316),(384+dx*1.7,352),(242+dx*2,413),24))
    for w,c in [(80,'172345'),(70,'275780'),(57,'318cb0'),(43,'66dac9'),(22,'ffe1a0')]:
        poly(c,river(w)+river(-w)[::-1])
    for j in range(139):
        q=river(r(-65,65)); i=seed.randrange(60)
        line(pick([ice,'b2c3d3',cream]),q[i:i+seed.randrange(4,17)],r(.55,2.7),seed.randint(64,208))
    for j in range(19):
        x,y=pick(river(r(-66,66)))
        flare(x,y,r(3,7))
    with at(340,155,1.15,26):
        q=bend((-43,-65),(-41,-16),(0,0))+bend((0,0),(-43,17),(-42,64))+[(43,64)]+bend((43,64),(41,19),(0,0))+bend((0,0),(42,-19),(43,-65))
        poly('87c8db',q,ink,3,169)
        poly('f4bf59',[(-29,-32),(29,-32),(0,0)])
        poly('ffd77f',[(-35,59),(-2,31),(37,59)])
        line(warm,[(1,-34),(1,55)],2)
        for u in [-47,47]: rect('934748',u-3,-62,u+4,62,ink,2)
        for v in [-66,63]:
            rect('ac5c3d',-60,v-7,60,v+8,ink,3)
            line(warm,[(-55,v-4),(56,v-4)],2)
        flare(0,0,14)
    crag(-27,390,154,146,'101428','28203d','61465f')
    pine(42,339,1.15,'141428','4e425c')
    person(94,342,.61,robe='8d4156')
    crag(497,403,101,132,'17142d','34244c','543952')


def fur(x,y,s,c='5d3040',rim='ffb84c'):
    with at(x,y,s):
        oval(ink,0,8,38,49)
        for j in range(31):
            a=2*pi*j/31; u,v=34*cos(a),44*sin(a)
            stroke(c,(u*.72,v*.83),(u*1.31,v*1.06),(u+r(-16,17),v+r(5,26)),r(13,23))
            if v<10: stroke(rim,(u,v-8),(u+8,v-4),(u+16,v+9),3)
        oval(c,0,2,33,43)
        oval('27192c',0,-11,24,19)
        for sg in [-1,1]:
            oval('ffdb7e',10*sg,-9,3,5)
            stroke(rim,(3*sg,-20),(12*sg,-26),(24*sg,-16),4)
        stroke('ae6446',(-12,17),(0,25),(12,17),2.4)


@art
def furnace_contest():
    paint('321329','b33e26',229,183,170,'ffaf37')
    for j in range(13):
        x=j*44
        poly(pick(['8a2330','ab4226','504349']),[(x,-4),(x+39,-4),(x+36,43),(x+13,r(68,108)),(x,55)],'4f2231',2)
    for j in range(12): fur(16+j*43,r(138,161),r(.45,.61),'673044')
    for j in range(6): fur(34+j*84,r(197,222),r(.86,1.21),pick(['533547','673249','95574a']))
    for i in range(24): flame(r(145,359),324,r(.61,2),lean=r(-13,21))
    for i in [-1,1]:
        with at(250,241,1,0,i<0):
            rect('382533',48,40,74,96,ink,4)
            line('cd8048',[(51,48),(52,88)],4)
            line(ink,bend((84,-41),(174,-104),(91,12)),24)
            line(brass,bend((84,-41),(174,-104),(91,12)),12)
    oval('241d30',250,245,112,69,ink,4)
    oval('824138',234,234,94,63)
    oval('4d3338',241,236,73,61)
    for j in range(9):
        x=157+j*23; y=246+27*sin(j*pi/8)
        poly('f29338',[(x-8,y-5),(x,y-18),(x+9,y-6),(x,y+8)],ink,2)
        glow(x,y-4,14,'ff7224',96)
    oval(brass,250,193,116,24,ink,5)
    oval('ffb536',250,192,99,15,'582439',3)
    for j in range(11): flame(r(174,329),198,r(.3,1.71),'ff922d','ffdf58',lean=r(-17,23))
    glow(244,145,79,'fcbc34',167)
    beetle(252,111,.79,23)
    flare(229,108,18)
    for x in [18,103,413,479]: fur(x,355,1.55,'302030','ad5036')
    dust('ffe679',209,(89,62,399,357),2.4)


@art
def a_fair_trade():
    paint('271730','58263b',238,127,169,'dc823f')
    moon(256,158,98,'ffd372')
    for j in range(5): cloud(j*122,r(107,261),r(.47,.96),'944132','d57c43')
    for i in range(8):
        x,y=r(-45,535),r(3,342)
        if abs(x-249)>130: coin(x,y,r(.18,.74),r(-66,75))
    line(ink,[(250,-15),(250,85)],9)
    for y in range(2,55,15): oval(brass,250,y,7,7,ink,2)
    line(ink,[(100,63),(397,111)],15)
    line('b17336',[(100,62),(397,110)],9)
    line(warm,[(100,59),(397,107)],2)
    oval(brass,250,85,19,19,ink,4)
    oval('6b2831',250,85,9,9,ink,2)
    for x,y,top in [(119,216,66),(375,266,106)]:
        for u in (-66,66):
            line('321e2b',[(x,top),(x+u,y)],4)
            line('db994b',[(x-1,top),(x+u-1,y)],1.4)
        oval('d38034',x,top,8,8,ink,2)
        poly('764131',bend((x-77,y),(x,y+69),(x+77,y)),ink,3)
        oval('ed9f3a',x,y,77,11,ink,3)
        oval('8b4326',x,y-1,62,7)
        stroke(warm,(x-67,y+7),(x,y+19),(x+66,y+5),4)
    shard(120,173,1.25,5,'c6324d',warm,'42132d')
    flare(111,150,13)
    elixir(347,238,.88)
    coin(393,239,1.07,37)
    reach(72,306,1.1,-8,False,'b35e43','ffce8d','5c2d3a','142033')
    reach(437,339,1.17,12,True,'bd8263','ffedb1','784145','6c2634')
    dust(warm,87)


# End of the plates. Do not consume the same RNG stream for adjacent paintings.
def draw(index):
    global rng
    rng = np.random.default_rng(index+1587)
    seed.seed(index+849244)
    stages[index-1]()
    im = paper()
    target = OUT/f'Journey{index:02}.png'
    im.save(target,compress_level=6)
    print(index,stages[index-1].__name__,target.stat().st_size,flush=True)


def proof(require_all=True):
    assert len(stages)==32
    sheet=Image.new('RGB',(1280,8*252),'#171725')
    caption=ImageDraw.Draw(sheet)
    swatches=set()
    size=0
    for j in range(32):
        src=OUT/f'Journey{j+1:02}.png'
        if not require_all and not src.is_file(): continue
        with Image.open(src) as im:
            assert im.format=='PNG' and im.size==(750,570) and im.mode=='RGB', src
            im.load()
            sample=im.resize((24,18),Image.Resampling.BOX).tobytes()
            assert sample not in swatches and max(sample)-min(sample)>100, src
            swatches.add(sample)
            size+=src.stat().st_size
            x,y=(j%4)*320,(j//4)*252
            sheet.paste(im.resize((300,228),Image.Resampling.LANCZOS),(x+10,y+4))
            caption.text((x+11,y+234),f'{j+1:02} {stages[j].__name__}',fill='#eadfb5')
    sheet.save(PROOF/'journey-proof.jpg',quality=95)
    print(f'Checked {len(swatches)} distinct RGB 750x570 PNGs, {size} bytes. See obj/v39/scenes/journey-proof.jpg')


if __name__=='__main__':
    OUT.mkdir(parents=True,exist_ok=True)
    PROOF.mkdir(parents=True,exist_ok=True)
    if sys.argv[1:]==['--check']:
        proof()
    else:
        plates=list(map(int,sys.argv[1:]))
        if any(not 1<=plate<=len(stages) for plate in plates):
            raise SystemExit('Use plate numbers from 1 to 32.')
        for plate in plates or range(1,len(stages)+1):
            draw(plate)
        proof(not plates)
