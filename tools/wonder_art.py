"""Five Regions: pen drawings for the 78 finds and the three merchant objects.

No fonts or external artwork in the game textures. Each design uses a 128-unit
study space. Rebuild from any cwd, or pass a selection (e.g. 12 50 Portal).
A numbered proof and an inventory-size proof live only under obj/v39/icons.
"""
from math import cos, sin, radians, pi, tau, hypot
from pathlib import Path
import sys
from contextlib import contextmanager
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageChops, ImageFilter

BASE = Path(__file__).resolve().parents[1]
ART = BASE / 'assets' / 'images'
PROOFS = BASE / 'obj/v39/icons'
NAMES = '''青牛角 石锁 霸仙护腕 磨剑石 藏剑匣 薄青断剑 燧石 不灭灯芯 炎煌炉心
干涸血珠 血池残砖 血海老祖的血瓮 染血的麻绳 无名墓碑 杀字残碑 风铃 青风羽 罡风天幕
九叶草根 枯木新芽 上古年轮 一捧黄土 石人断臂 五域地脉 兽骨项链 灰骨才子的肋骨 战骨车轮
萤火虫瓶 折光棱镜 太古白天残阳 空白竹简 紫山旧棋谱 星宿棋盘 破旧钱袋 断指手套 盗天的无形口袋
半截红绳 狗尾巴草 巨阳的骰盅 缺角方尺 黑白二子 无极棋局残子 一寸光阴沙 年兽乳牙 光阴长河的浪花
变色蜥蜴鳞 兽王残牙 狂蛮图腾 半坛青竹酒 油腻的筷子 饕餮宴席 草鞋 书生的砚台 神帝城壁画残卷
一撮炉灰 毛民的破风箱 长毛老祖的炉盖 旧皮鞭 喂兽盆 狼王令 引魂香 幽魂灯芯 万魂灯
空心葫芦 沉香木塞 元始的一缕元气 长毛老祖的手札 琅琊地灵的承诺 一坛和稀泥 星萤虫群 霜玉孔雀翎
镇运锁链 黄钟天音 天晶鹰蛋 犬王铜哨 三王令牌 功德碑拓片 神帝城的旧画笔'''.split()
MARKET = ('Portal', 'Scale', 'Purse')
assert len(NAMES) == 78
INK = '#1b1429'
CREAM = '#fffde0'


def palette(text):
    return tuple('#'+s for s in text.split())


# Reflected colour, shadow, local colour, light, specular.
bronze = palette('542533 90412f c16a33 efa942 ffd989')
gold = palette('793630 c1632b f5a82f ffd763 fff6bc')
wood = palette('482336 6f3939 a45836 d9894d ffc580')
bone = palette('604056 a67058 d99f6b ffdc96 fff9cf')
slate = palette('262039 403452 615377 9487a6 c9c6da')
iron = palette('1a1b35 2d3455 465d7c 7896a9 b9d7dd')
silver = palette('353057 505783 859bb4 bedce4 f2fffc')
paper = palette('754538 b57748 e0b277 f4d891 fff8cf')
cherry = palette('501631 8d1e36 ce3035 ff5d38 ffbd78')
blood = palette('380e28 6d0f2d a71331 e72e37 ff8a65')
fire = palette('9c1a37 dd2625 ff641c ffa427 fff591')
leaf = palette('143e42 166349 4b9840 9dc938 e1f66c')
jade = palette('133246 175553 198a78 45cbb0 a7ffce')
aqua = palette('183555 0d6174 159da6 5ce9db d8fff2')
ice = palette('212e5a 3a5992 648fc7 8ee5f4 ecffff')
blue = palette('202155 313993 385fc6 52b2fc cef5ff')
violet = palette('321943 582c71 8550a3 c187e9 f2c7ff')
rose = palette('591343 973460 d95585 ff91a3 ffe1be')
carbon = palette('160f24 241c32 342945 594667 856f95')

# Geometric details and complicated little inlays can be worked in local axes.
SS = 4
O = 34
origin = (0, 0, 1, 0, 0, 1)


def point(x,y):
    a,b,c,d,e,f = origin
    return a + c*x + e*y, b + d*x + f*y


@contextmanager
def at(x, y, angle=0, scale=1, sy=None):
    global origin
    prev = origin
    u,v = point(x,y)
    a = radians(angle)
    sy = scale if sy is None else sy
    p,q = point(x + cos(a)*scale,y + sin(a)*scale)
    r,s = point(x - sin(a)*sy,y + cos(a)*sy)
    origin = u,v,p-u,q-v,r-u,s-v
    try:
        yield
    finally:
        origin = prev


def curve(*pts):
    """XY = corner, CXY XY = quadratic, CXY CXY XY = cubic."""
    out = []
    for p in pts:
        end = p[-2:]
        if len(p) == 2:
            out.append(end)
        else:
            x,y = out[-1]
            for j in range(1,21):
                t = j/20
                s = 1-t
                if len(p) == 4:
                    out.append((x*s*s+2*t*s*p[0]+t*t*p[2], y*s*s+2*t*s*p[1]+t*t*p[3]))
                else:
                    out.append((x*s**3+3*t*s*s*p[0]+3*s*t*t*p[2]+t**3*p[4],
                                y*s**3+3*t*s*s*p[1]+3*s*t*t*p[3]+t**3*p[5]))
    return out


def mapped(ps):
    return [(round((x+O)*SS),round((y+O)*SS)) for x,y in (point(*p) for p in ps)]


def weight(w):
    return max(1,round(SS*w*hypot(origin[2],origin[3])))


def line(col, w, *pts):
    d.line(mapped(curve(*pts)), col, weight(w), joint='curve')


def ink(w, *pts):
    line(INK,w,*pts)


def fill(col, *pts, edge=None, w=2.3):
    coords = mapped(curve(*pts))
    d.polygon(coords, col)
    if edge:
        d.line(coords + coords[:1], edge, weight(w), joint='curve')


def form(mat, *pts, w=2.6, bevel=5, col=None):
    """Angled cuts of bounced light and dark on an irregular mask, not gradients."""
    coords = mapped(curve(*pts))
    x = min(p[0] for p in coords)-1
    y = min(p[1] for p in coords)-1
    W = max(p[0] for p in coords)-x+2
    H = max(p[1] for p in coords)-y+2
    mask = Image.new('L',(W,H))
    ImageDraw.Draw(mask).polygon([(u-x,v-y) for u,v in coords],255)
    tile = Image.new('RGB',(W,H),col or mat[2])
    if bevel:
        b = min(weight(bevel), int(min(W,H)*.26))
        for dx,dy,t in [(-b,-b,1),(-b//3,-b//2,0),(b//2,b,3),(b//4,b//3,4)]:
            shift = Image.new('L',(W,H),0)
            shift.paste(mask,(dx,dy))
            tile.paste(mat[t],(0,0,W,H),ImageChops.invert(shift))
    canvas.paste(tile,(x,y),mask)
    if w:
        d.line(coords + coords[:1],INK,weight(w),joint='curve')


def oval(x,y,a,b=None,angle=0,start=0,end=360):
    b = a if b is None else b
    s,c = sin(radians(angle)),cos(radians(angle))
    r = [radians(start+(end-start)*i/55) for i in range(56)]
    return [(x+a*cos(t)*c-b*sin(t)*s,y+a*cos(t)*s+b*sin(t)*c) for t in r]


def dot(col,x,y,a,b=None,angle=0,edge=None,w=1.7):
    fill(col,*oval(x,y,a,b,angle),edge=edge,w=w)


def orb(mat,x,y,a,b=None,angle=0,w=2.3):
    b = a if b is None else b
    form(mat,*oval(x,y,a,b,angle),w=w,bevel=min(a,b)*.56)


def gleam(x,y,r=5,col=CREAM):
    fill(col,(x-r,y),(x-r*.18,y-r*.25),(x,y-r*1.38),(x+r*.2,y-r*.22),
         (x+r,y),(x+r*.2,y+r*.22),(x,y+r*1.38),(x-r*.18,y+r*.2))


def trim(mat, w, *pts, edge=2):
    ink(w+edge*2,*pts)
    line(mat[1],w,*pts)
    line(mat[3],w*.52,*[(x-.55,y-w*.13) for x,y in curve(*pts)])


def ring(mat,x,y,rx,ry,width=5,angle=0):
    trim(mat,width,*oval(x,y,rx,ry,angle),edge=1.7)
    line(mat[4],width*.35,*oval(x,y,rx,ry,angle,191,286))


def jewel(mat,x,y,r,setting=gold):
    if setting:
        orb(setting,x,y,r*1.35,w=1.7)
    orb(mat,x,y,r,w=1.5)
    dot(mat[4],x-.16*r,y-.34*r,.52*r,.27*r,-18)
    dot(CREAM,x-.28*r,y-.42*r,.2*r)


def blade(mat,x,y,length,width,angle):
    with at(x,y,angle):
        h=length; w=width
        form(mat,(0,0),(-w*.9,-h*.33,-w*.55,-h*.66),(0,-h*.86,0,-h),
             (w*.92,-h*.60,w*.5,-h*.3),(w*.4,-h*.13,0,0),w=1.9,bevel=3)
        fill(mat[3],(0,-3),(-w*.6,-h*.42,0,-h*.86),(-w*.25,-h*.52,0,-3))
        line(mat[1],1.4,(0,0),(-w*.1,-h*.25,1,-h*.63))


def cord(mat,w,*pts):
    trim(mat,w,*pts)
    ps=curve(*pts)
    last=0
    for (x,y),(u,v) in zip(ps,ps[1:]):
        dist=hypot(x-u,y-v)
        if dist<=0:
            continue
        a=(u-x)/dist; b=(v-y)/dist
        while last<dist:
            xx=x+a*last; yy=y+b*last
            line(mat[0],1.6,(xx-w*.35*a+w*.4*b,yy-w*.35*b-w*.4*a),
                 (xx-w*.45*b,yy+w*.45*a))
            last+=w*.88
        last-=dist


def plume(x,y,scale=1,angle=0,mat=fire):
    with at(x,y,angle,scale):
        form(mat,(0,1),(-34,-7,-18,-26,-20,-37),(-15,-34,-11,-27),
             (-13,-48,6,-42,3,-65),(26,-45,4,-32,15,-26),(21,-31,23,-41),
             (32,-12,16,-1,0,1),w=2.5,bevel=4)
        fill(mat[3],(0,0),(-15,-5,-12,-23),(-8,-15,-5,-16),(-7,-26,8,-33,6,-48),
             (19,-40,2,-23,13,-16),(17,-19),(18,-9,9,0,0,0))
        fill(mat[4],(-3,0),(-13,-7,0,-14,0,-24),(5,-18,4,-8,8,-10),(8,-3,2,-1,-3,0))


def tassel(x,y,h,angle=0,mat=cherry):
    with at(x,y,angle,h/37):
        form(mat,(0,0),(-9,12,-10,30),(-5,34),(-3,25),(0,37),(4,34),(5,26),
             (9,31),(7,8,0,0),w=1.7,bevel=3)
        line(mat[4],1.5,(-1,10),(-4,17,-4,27))
        orb(gold,0,5,6,4,w=1.5)
        orb(mat,0,0,5,w=1.4)


def dice(x,y,scale,a):
    with at(x,y,a,scale):
        form(bone,(-15,-13),(-5,-17),(14,-13),(15,10),(9,16),(-14,13),w=2,bevel=5)
        fill(bone[1],(10,-8),(14,-12),(14,10),(9,15))
        fill(bone[4],(-14,-12),(-5,-16),(13,-12),(8,-9))
        for i,j in [(-9,-5),(4,-4),(-9,7),(4,8)]:
            dot(blood[2],i,j,2.4,edge=blood[0],w=1)


# Three interactive objects are deliberately diegetic: no captions, no baked UI.
def portal():
    # An amber scrying mirror with dragonfly feelers; raking light on the bronze.
    for s in (-1,1):
        with at(64,53,0,s,1):
            trim(bronze,3,(4,-29),(13,-44,28,-45),(34,-45,35,-40))
            jewel(aqua,35,-40,3)
            for j in range(3):
                with at(28,14,-19*j+9,1-.16*j):
                    form(jade,(1,13),(19,9,32,-18),(21,-9,6,-10),(-5,-3,-6,4),w=2)
                    fill(jade[3],(5,6),(22,-4,26,-11),(6,-6))
                    line(gold[3],1.3,(4,3),(19,0,25,-11))
    form(bronze,(52,84),(75,83),(70,106),(73,116),(64,125),(54,116),(57,105))
    for i in range(3):
        trim(gold,2.5,(56,99+i*5),(64,103+i*5,71,99+i*5),edge=.8)
    orb(bronze,64,60,46,45,w=3)
    ring(gold,64,59,39,39,7)
    for i in range(14):
        a=tau*i/14+.23
        dot(bronze[0],64+39*cos(a),59+39*sin(a),1.8)
        dot(gold[4],64+39*cos(a),58+39*sin(a),1.2)
    orb(carbon,64,59,34,34,w=1.8)
    for r,col in [(30,'#46263f'),(26,'#78343f'),(21,'#d36432'),(16,'#ffa72b'),(9,'#ffda64')]:
        dot(col,64,57,r)
    for i in range(4):
        with at(64,57,90*i+16):
            fill(gold[3],(-29,1),(-25,-17,1,-21,15,-7),(-3,-18,-17,-12,-29,1))
    mark=[(37,50),(45,32,64,32),(54,33,40,54)]
    fill(gold[4],*mark)
    gleam(64,57,13)
    gleam(41,40,4)
    for s in (-1,1):
        with at(64,60,0,s,1):
            form(bronze,(8,41),(13,30),(29,29),(32,13),(48,9),(43,22),
                 (38,19),(37,33),(23,39),(18,36),(22,43),(11,49),w=1.9)
            line(gold[4],1.8,(10,40),(14,33),(32,31),(35,16),(45,11))
            form(gold,(4,-38),(19,-44),(27,-39),(11,-34),(1,-24),w=1.6)
    form(bronze,(54,20),(64,2),(74,20),(64,31),w=1.9)
    jewel(aqua,64,18,6)
    jewel(jade,64,95,7)
    gleam(87,25,5)


def scale():
    # Off-balance pans hanging from a long beam.
    form(bronze,(42,101),(51,94),(66,93),(86,102),(92,114),(59,123),(29,112))
    fill(gold[3],(35,111),(48,105),(74,110),(58,118))
    trim(gold,3,(38,104),(62,113),(85,104),edge=1.3)
    form(bronze,(56,30),(70,29),(67,77),(72,95),(84,101),(60,108),(43,101),(56,92))
    line(gold[3],3,(59,39),(60,83),(57,94),(48,100))
    for y in (78,84):
        orb(gold,63,y,9,3.5,w=1.5)
    ring(gold,63,16,8,11,4)
    form(bronze,(8,23),(24,20),(45,26),(62,23),(84,33),(109,32),(121,26),
         (116,41),(97,45),(78,42),(63,34),(25,31),(12,35),w=2)
    line(gold[4],2,(13,25),(24,23),(46,29),(63,26),(85,36),(111,35),(117,31))
    jewel(jade,63,30,9)
    for x,y in [(22,30),(106,42)]:
        for k in (-21,18):
            trim(gold,1.9,(x,y),(x+k,y+43),edge=1)
        jewel(cherry,x,y,3.6)
        orb(bronze,x,y+43,24,5.7,w=2)
        if x>64:
            for i in range(3):
                orb(gold,x-8,y+42-4*i,9,3.4,w=1.2)
            orb(gold,x+7,y+37,8.4,7.6,w=1.4)
            dot(bronze[2],x+7,y+37,4.8)
            gleam(x+6,y+34,3.5)
        else:
            jewel(aqua,x-5,y+37,7)
        trim(gold,1.6,(x,y+4),(x+3,y+46),edge=.8)
        form(bronze,(x-23,y+43),(x-3,y+52,x+23,y+43),
             (x+14,y+60,x-11,y+64,x-23,y+43),w=2,bevel=5)
        line(gold[4],2,(x-20,y+46),(x-2,y+54,x+21,y+46))
        jewel(jade,x,y+57,2.8)
    gleam(13,24,5)
    gleam(118,78,4)


def purse():
    # Puckered indigo silk, gilded drawstring and a cut jade clasp.
    cord(gold,5,(79,43),(130,25,123,79,102,86))
    cord(gold,4,(78,41),(106,40,111,59,97,69))
    tassel(102,84,35,-19)
    form(violet,(36,47),(40,38),(24,20),(42,21),(50,7),(67,18),(86,10),
         (83,25),(100,25),(85,43),(88,52),(114,66,111,100),
         (99,125,42,129,15,107),(-2,87,16,64,36,47),w=3.3,bevel=11)
    fill(violet[1],(27,21),(47,26,54,39),(49,14),(59,23),(77,19),
         (69,40),(83,22),(90,26),(81,36),(79,48),(53,51),(39,42))
    fill(violet[1],(19,102),(44,117,94,103,96,78),(90,60),(102,69,107,88),
         (104,118,49,127,19,102))
    fill(violet[3],(41,53),(37,77,16,78),(30,58,41,53))
    fill(violet[3],(55,47),(69,83,27,98),(47,84,55,47))
    fill(violet[0],(64,54),(61,82,74,89),(68,71,77,54))
    fill(violet[3],(74,49),(84,86,90,88),(97,71,74,49))
    for j in (0,6):
        cord(gold,7,(35,38+j),(60,50+j,87,39+j))
    for s in (-1,1):
        with at(60,86,0,s,1):
            line(gold[2],2.4,(4,10),(16,17,33,3),(41,-6,33,-11),(23,-14,23,-6),(26,0,31,-5))
            line(gold[3],1.8,(12,15),(26,19,35,11))
    ring(gold,61,85,17,17,4.4)
    form(gold,(61,68),(76,84),(61,102),(46,85),w=1.4)
    form(violet,(61,77),(68,85),(61,93),(54,85),w=1.4)
    jewel(jade,60,48,8)
    line(gold[4],1.7,(55,50),(64,63,70,54))
    gleam(46,75,5)
    gleam(35,28,4)


def drop(x,y,scale=1,mat=blood,angle=0):
    with at(x,y,angle,scale):
        form(mat,(0,-14),(-1,-6,-10,1,-8,6),(-6,15,8,13,8,4),(8,0,2,-5,0,-14),w=1.6,bevel=3)
        dot(mat[4],-4,2,1.5,3,31)


def draw_find(job):
    if not 1 <= job <= 78:
        raise ValueError(job)
    if job<=15: weapons(job)
    elif job<=30: wilds(job)
    elif job<=45: trinkets(job)
    elif job<=60: trades(job)
    elif job<=66: spirits(job)
    else: realms(job)


def weapons(job):
    if job==1:  # Qing ox: curl, broken ridges and a hollow bell-shaped root.
        form(jade,(112,12),(98,60,49,59,24,41),(0,57,17,106,47,113),
             (91,112,119,59,112,12),w=3.2,bevel=10)
        fill(jade[3],(48,56),(71,57,92,43),(81,63,53,71))
        for i in range(3):
            x=49+i*14
            line(jade[0],2.3,(x,53-i*2),(x+20,65-i*4,x+15,103-i*11))
            line(jade[4],1.7,(x+4,55-i*2),(x+14,61-i*3,x+16,74-i*4))
        trim(gold,8,(33,46),(58,56,67,90,54,109))
        orb(bronze,32,79,20,37,-27)
        dot(INK,32,79,14,30,-27)
        line(wood[1],4,*oval(32,79,10,24,-27,175,313))
    elif job==2:  # Stone weight with a rectangular opening, seen from the side.
        with at(63,67,-12):
            trim(iron,17,(-25,-10),(-25,-37),(-16,-46),(18,-46),(27,-37),(27,-10))
            for x in range(-12,17,7):
                ink(3,(x,-53),(x-4,-39))
            form(slate,(-38,-21),(30,-21),(49,-10),(54,37),(40,49),(-44,49),(-53,41),(-48,-6))
            fill(iron[3],(-46,-6),(-37,-19),(30,-19),(43,-9))
            fill(iron[1],(31,-6),(47,-8),(52,36),(38,47),(33,41))
            ink(2,(-49,28),(-33,22),(-28,2),(-34,-6))
            trim(iron,5,(-49,36),(33,36),(49,28))
            ring(bronze,1,14,14,14,5)
            dot(slate[0],1,15,10)
            line(slate[4],2,(-42,1),(-22,0))
    elif job==3:
        with at(64,64,23):
            form(iron,(-42,-44),(41,-44),(29,44),(0,57),(-31,46),bevel=12)
            for y in (-40,-10,19):
                r=39-(y+40)*.13
                form(bronze,(-r,y),(-11,y+15),(0,y+7),(11,y+15),(r,y),(r-1,y+13),
                     (0,y+34),(-r+1,y+13),w=2)
                for s in (-1,1): orb(gold,s*(r-7),y+11,3,w=1.1)
            form(gold,(-43,-47),(43,-47),(39,-33),(1,-26),(-40,-34))
            form(iron,(0,-38),(24,-11),(0,28),(-24,-11))
            jewel(cherry,0,-9,12)
            gleam(-10,-17,6)
    elif job==4:
        form(wood,(8,72),(73,28),(120,54),(117,80),(50,119),(10,99))
        form(iron,(12,52),(75,13),(114,33),(115,72),(47,108),(12,89),bevel=8)
        form(silver,(12,52),(74,12),(114,33),(48,74),w=2)
        fill(iron[1],(50,76),(113,35),(112,49),(62,84),(49,98))
        ink(2,(29,65),(30,74),(22,85))
        for i in range(5):
            line(slate[0],1.7,(26+6*i,51+3*i),(76+5*i,23+i*4))
        line(silver[4],2,(43,65),(100,31))
        gleam(84,50,9)
    elif job==5:
        with at(63,68,36):
            for x in (-14,11):
                cord(cherry,7,(x,-38),(x,-66))
                orb(gold,x,-66,8,4)
                trim(gold,5,(x-13,-42),(x,-37),(x+14,-42))
            form(wood,(-30,-36),(21,-36),(31,-29),(31,51),(22,61),(-30,61),bevel=7)
            form(jade,(-24,-31),(17,-31),(17,52),(-24,52),w=2,bevel=5)
            fill(jade[0],(7,-29),(15,-29),(15,48),(-4,50))
            for y in (-32,18,52):
                trim(bronze,8,(-30,y),(20,y),(31,y-6))
            form(gold,(-14,17),(-2,-16),(10,17),(-2,34))
            jewel(blood,-2,14,6)
            tassel(27,14,48,-26)
    elif job==6:
        with at(57,71,41):
            cord(iron,13,(0,7),(0,53))
            form(silver,(-17,8),(-15,-57),(-7,-49),(1,-69),(4,-44),(18,-57),(17,8),bevel=6)
            fill(ice[1],(0,-57),(6,-40),(15,-51),(14,5),(0,1))
            fill(aqua[3],(-3,3),(-1,-51),(5,-21),(2,-28),(5,-5))
            form(ice,(9,-80),(18,-70),(8,-58),w=1.6)
            form(gold,(-41,-6),(-21,3),(0,-6),(24,1),(39,-9),(30,13),(1,19),(-32,15))
            jewel(aqua,0,8,11)
            orb(gold,0,52,11,8)
            gleam(-13,-30,7)
    elif job==7:
        form(slate,(9,90),(29,51),(55,46),(84,67),(90,98),(67,113),(29,111),bevel=8)
        form(iron,(13,88),(46,65),(67,86),(64,111),(27,108))
        fill(silver[3],(17,81),(31,57),(54,49),(46,63))
        form(iron,(67,26),(97,10),(115,34),(108,72),(81,59),(66,47))
        fill(silver[3],(72,29),(94,15),(89,47))
        for x,y,a,h in [(58,58,-49,39),(64,60,5,23),(73,68,84,38),(68,68,144,23)]:
            blade(fire,x,y,h,8,a)
        gleam(63,63,19,gold[3]); gleam(63,63,10)
    elif job==8:
        cord(wood,15,(26,108),(25,78,79,101,63,55))
        trim(cherry,7,(25,110),(13,116)); trim(fire,6,(29,108),(39,116))
        for i in range(3):
            ring(bronze,61,79+i*8,21,8,5,-8)
        plume(63,66,1.04,13)
        drop(93,44,.51,fire,35)
        line(carbon[0],4,(65,71),(65,61,60,55))
        dot(gold[4],59,54,3)
    elif job==9:
        plume(65,77,1.13,-7)
        for s in (-1,1):
            with at(64,72,0,s,1):
                form(iron,(0,37),(36,49),(31,20),(54,-1),(45,-35),(29,-9),(0,1))
                trim(gold,5,(1,38),(29,42),(23,19),(48,-2),(44,-19))
                fill(fire[2],(13,18),(25,-2),(44,-24),(33,-2))
        form(blood,(64,28),(96,72),(64,115),(32,71),bevel=9)
        form(fire,(63,36),(85,71),(64,103),(40,71),w=1.3)
        fill(gold[4],(63,51),(75,74),(62,92),(48,73))
        gleam(60,64,15)
    elif job==10:
        for x,y,r in [(18,84,6),(102,57,4),(95,98,8),(81,112,4)]: orb(blood,x,y,r)
        drop(59,63,4.1,blood,17)
        fill(blood[1],(27,88),(51,101,89,67),(87,100,51,106,27,88))
        ink(2.6,(68,37),(56,52),(63,64),(54,74),(58,89))
        ink(2,(63,63),(77,60),(83,69))
        line(cherry[4],2,(57,55),(65,64),(60,70))
    elif job==11:
        form(wood,(11,46),(74,23),(114,37),(116,51),(102,63),(116,66),
             (118,79),(56,111),(11,88),bevel=9)
        fill(bronze[1],(57,74),(113,41),(114,50),(94,63),(114,68),(115,78),(57,108))
        form(bone,(11,46),(74,21),(94,27),(88,35),(114,37),(56,73),w=2)
        ink(2.5,(56,73),(51,84),(59,94),(55,110))
        ink(2,(105,60),(86,74),(93,78),(82,96))
        line(bronze[3],2,(111,55),(92,72))
        for i in range(13):
            dot(wood[1],rnd.randint(15,41),rnd.randint(66,87),rnd.uniform(.6,2.1),1)
        form(blood,(12,46),(44,34),(56,40),(81,29),(102,42),(78,56),
             (78,99,64,82,67,62),(56,68),(44,59),(39,91,32,82,31,56),w=1.4)
        line(cherry[4],2,(23,44),(44,37),(59,43))
        drop(70,94,.56)
    elif job==12:
        for s in (-1,1): ring(bronze,64+s*37,55,17,16,7)
        orb(bronze,63,110,29,8)
        form(blood,(34,21),(94,21),(90,34),(126,49,96,92,85,109),
             (66,118,39,109),(19,85,7,54,38,37),bevel=12)
        fill(blood[3],(35,43),(58,36,86,43),(30,45,36,88),(15,64,35,43))
        trim(gold,6,(27,79),(56,94,101,79))
        trim(bronze,6,(42,102),(65,111,88,101))
        orb(bronze,64,21,35,11); dot(INK,64,21,27,6); dot(blood[3],62,22,21,3)
        trim(gold,4,(35,33),(60,44,91,34))
        drop(62,66,1.6,gold); drop(62,68,.92,blood)
        drop(84,36,.77); gleam(32,52,5)
    elif job==13:
        cord(bone,14,(34,109),(20,80,100,68,104,36),(107,4,35,1,27,34),
             (15,72,97,63,98,92),(100,110,79,111,69,112))
        cord(blood,14,(26,40),(25,69,91,65,97,87))
        for i in range(3):
            cord(wood,11,(40+i*11,80),(53+i*11,55))
        drop(87,88,.9); drop(57,102,.65)
        for j in (-1,0,1): trim(bone,4,(34,105),(33+j*10,119-j*4))
    elif job==14:
        with at(61,65,9):
            form(slate,(-33,38),(-35,-28),(-23,-49),(0,-57),(23,-49),(38,-28),
                 (38,-5),(31,0),(38,8),(36,38),bevel=10)
            form(iron,(-21,26),(-21,-24),(-3,-39),(15,-26),(15,26),w=2)
            ink(2,(-26,-41),(-13,-28),(-11,-14),(-3,-12))
            form(slate,(-40,32),(39,31),(50,49),(-48,49))
        for x,y,r,a in [(43,100,28,-63),(48,103,34,-27),(44,103,24,14),(91,108,21,41)]:
            blade(jade,x,y,r,12,a)
        orb(slate,97,109,14,9)
    elif job==15:
        form(carbon,(27,108),(18,77),(26,55),(18,28),(39,9),(74,17),(70,27),
             (95,16),(109,35),(99,67),(108,81),(89,113),(47,119),bevel=9)
        fill(slate[2],(21,30),(40,14),(67,19),(34,29),(29,44))
        fill(slate[1],(97,34),(90,75),(96,81),(73,112),(86,111),(104,80),(95,66))
        # The actual brush cuts of 杀, not a typeset label.
        for a,b,c in [((39,31),(48,30),(85,56)),((74,25),(83,31),(30,59)),
                      ((31,63),(39,70),(94,59)),((58,52),(66,48),(57,105)),
                      ((44,73),(51,77),(28,93)),((70,77),(74,72),(88,96))]:
            fill(cherry[3],a,b,c,edge=blood[2],w=2)
            line(fire[4],1.4,a,c)
        drop(75,99,.51)


def wilds(job):
    if job==16:
        with at(60,52,16):
            ring(bronze,0,-38,9,11,5)
            cord(cherry,4,(0,9),(-2,48))
            tassel(0,36,43,-12)
            form(jade,(-37,11),(-29,7),(-29,-13,-18,-24),(8,-45,31,-23,27,0),
                 (30,7,38,10),(5,32,-37,11),bevel=8)
            trim(gold,5,(-30,0),(0,-9,30,0))
            orb(bronze,0,12,38,9); dot(INK,0,13,32,5)
            orb(gold,0,19,8)
            jewel(gold,-4,-18,5,bronze)
        trim(aqua,3,(92,25),(115,14,110,31),(108,35,100,32))
    elif job==17:
        form(jade,(26,99),(12,65,28,43),(29,59),(41,26,69,19),(60,31),
             (84,11,115,10),(109,51,94,61),(95,42),(87,72,66,79),(78,62),
             (59,97,39,93),(20,118),(14,116),bevel=9)
        fill(aqua[3],(23,97),(36,43,101,19),(73,42,23,97))
        for i in range(5):
            x=39+i*11; y=90-i*12
            line(jade[0],2,(x,y-11),(x+14,y-12,x+26,y-21))
        trim(bone,3.2,(17,114),(45,56,106,17),edge=1)
        line(aqua[4],2,(53,86),(61,80,72,68))
    elif job==18:
        # Funnel pulled out into four separate ragged ribbons.
        form(ice,(7,46),(30,9,95,15,118,38),(90,35),(115,47),(100,64),
             (79,67),(84,78),(54,111),(45,115),(53,87),(29,78),(39,74))
        orb(iron,64,39,55,20,-8)
        for i in range(3):
            with at(64-i*4,48+22*i,-11,.93-.21*i):
                form(aqua if i!=1 else ice,(-62,-24),(-44,17,43,4,60,-15),(54,16,6,29,-43,13),
                     (-17,14),(-56,5,-62,-24),w=2)
                line(ice[4],3,(-39,0),(-13,9,40,-1))
        line(aqua[3],3,(29,34),(44,22,86,24,96,30),(81,38,55,34))
        blade(leaf,91,90,25,11,44); blade(leaf,22,68,18,10,-48)
    elif job==19:
        for i in range(5):
            x=68+(i-2)*14
            trim(bone,5,(62,59),(76,85,30,86,x,113-rnd.randrange(10)),edge=1.3)
        form(bronze,(52,59),(74,57),(84,77,60,85),(49,84,47,70))
        for i,a in enumerate((-89,-67,-43,-19,5,29,54,77,101)):
            blade(leaf if i%3 else jade,64,58,49+6*(i%2),18,a)
        jewel(leaf,63,58,8,bronze)
    elif job==20:
        form(wood,(13,93),(46,59),(38,42),(30,39),(32,28),(48,37),(59,53),
             (86,26),(104,29),(98,47),(107,43),(88,70),(101,74),(113,69),
             (116,79),(98,89),(75,84),(44,115),bevel=8)
        orb(bone,29,103,22,10,35)
        line(wood[0],3,(27,88),(55,72,68,53),(92,35))
        line(wood[3],2.8,(49,99),(71,72),(82,73))
        trim(leaf,5,(68,60),(69,34,55,27))
        blade(leaf,65,38,43,27,-60); blade(jade,66,40,34,20,21)
        dot(leaf[4],41,22,4,2,23)
    elif job==21:
        form(wood,(6,61),(18,33),(44,17),(71,17),(82,12),(110,33),(119,60),
             (111,81),(113,95),(82,112),(48,117),(20,106),(7,85),bevel=8)
        for x in (21,36,66,91,105):
            ink(2.3,(x,78),(x-6,99),(x-3,107-abs(x-60)*.2))
        orb(bone,62,58,53,42,-12)
        for i in range(4):
            r=44-i*10
            line(wood[1],3,*oval(62+i*2,57,r,r*.72,-12,25,378))
            line(paper[4],2,*oval(61+i*2,56,r-2,r*.72-2,-12,168,304))
        fill(wood[0],(10,65),(49,51),(27,61),(45,60),(9,72))
        blade(jade,87,83,33,18,59)
    elif job==22:
        form(bronze,(6,92),(22,84),(38,54),(58,37),(77,44),(87,61),(105,70),
             (122,96),(77,106),(34,102),bevel=9)
        fill(bone[2],(17,89),(42,58),(58,43),(68,49),(54,70),(47,92))
        for i in range(34):
            x=rnd.uniform(17,107); y=rnd.uniform(51+abs(x-61)*.85,96)
            dot(rnd.choice([bronze[1],bone[3],bronze[0]]),x,y,rnd.uniform(1.2,3.4),1.5,-30)
        for x,y,r in [(5,100,5),(92,105,9),(43,112,6),(81,79,12),(34,66,7)]:
            orb(wood,x,y,r,r*.72,-10,w=1.5)
        blade(leaf,58,43,33,14,-44); blade(leaf,56,46,24,12,42)
    elif job==23:
        with at(65,65,36):
            form(slate,(-20,-13),(-26,13),(-35,45),(-19,38),(-10,61),
                 (1,49),(18,60),(34,49),(22,-13),bevel=10)
            fill(iron[3],(-18,1),(-7,0),(-8,34),(-26,38))
            trim(bronze,7,(-25,4),(0,11),(24,4))
            form(iron,(-31,-42),(-4,-54),(27,-40),(31,-22),(21,-4),(-21,-4),(-32,-26))
            for i in range(4):
                x=-33+i*16; y=-48+abs(i-1)*4
                form(silver,(x,y),(x+5,y-5),(x+14,y-4),(x+15,y+14),(x+10,y+21),(x,y+16),w=2)
            form(slate,(-31,-30),(-10,-32),(0,-24),(-17,-13),(-33,-11))
            line(fire[3],2,(-7,11),(5,22),(-2,32),(9,44))
    elif job==24:
        form(wood,(8,59),(23,42),(65,33),(116,51),(110,79),(84,92),(69,117),
             (58,98),(37,102),(19,78),bevel=8)
        for x,y,h,r,mat in [(64,49,44,28,iron),(38,57,35,25,slate),(87,63,36,25,jade),
                            (26,72,24,21,wood),(62,79,39,31,bronze)]:
            form(mat,(x-r,y),(x-r*.4,y-h*.72),(x,y-h),(x+r,y-5),(x+1,y+9),w=1.7)
            fill(mat[3],(x,y-h),(x-3,y-7),(x-r+6,y-4))
        for x,y in [(20,68),(49,57),(86,62),(108,69)]:
            line(gold[3],3,(x,y),(x,78),(65,91),(68,108))
        jewel(gold,65,88,7); gleam(60,84,5)
    elif job==25:
        cord(wood,9,*oval(64,46,45,37,-9))
        for i in range(5):
            a=radians(209+i*29)
            orb(bone,64+45*cos(a),46+37*sin(a),7,8,a*57,w=1.4)
        for i in range(9):
            a=radians(15+i*19)
            x=64+45*cos(a); y=45+38*sin(a)
            if i%2:
                jewel(jade,x,y,7,bronze)
            else:
                with at(x,y,i*16-64,1.3 if i==4 else 1):
                    form(bone,(-9,-5),(9,-7),(14,17,-2,32),(0,17,-11,8),bevel=4)
                    trim(bronze,5,(-10,2),(9,1),edge=1.2)
                    fill(bone[4],(-6,6),(-1,6),(0,17))
    elif job==26:
        form(bone,(32,111),(79,108,103,80,97,48),(92,27,56,26,47,37),
             (27,50,30,75,12,66),(6,61,17,51,17,42),(15,25,38,24),
             (84,-10,124,36,113,77),(105,112,69,124,32,111),bevel=7)
        line(bone[4],4,(24,41),(59,4,109,20,108,65))
        fill(bone[1],(102,55),(110,91,55,112),(81,95,102,55))
        for i in range(4):
            x=53+i*7
            ink(2,(x,28),(x+4,18+i%2*5))
        for x,y,r in [(20,58,4),(26,52,2),(34,38,3)]: dot(bone[0],x,y,r)
    elif job==27:
        ring(iron,64,64,43,43,13)
        for i in range(8):
            with at(64,64,45*i+8):
                trim(bone,8,(0,-10),(0,-42))
                form(bone,(-9,-38),(-2,-58),(3,-66),(9,-38),w=2)
                orb(bronze,0,-39,7,5,w=1.7)
        ring(bronze,64,64,31,31,4)
        form(bone,(44,71),(37,35,92,31,85,69),(77,76),(74,86),(53,86),(51,75))
        for x,a in [(54,21),(74,-21)]:
            dot(INK,x,62,8,6,a); dot(cherry[3],x,62,4,2,a)
            ink(2,(x+4,78),(x+4,86))
        fill(INK,(60,74),(64,66),(68,74))
    elif job==28:
        with at(64,63,13):
            form(aqua,(-19,-40),(19,-40),(18,-23),(39,-14,42,30),(41,58,-36,61,-41,36),
                 (-44,-10,-18,-23),col=jade[0],bevel=7)
            form(wood,(-18,-40),(-22,-56),(21,-56),(18,-40))
            trim(ice,8,(-24,-40),(1,-36),(23,-40))
            for x,y,r in [(-11,-8,6),(15,4,10),(-14,22,8),(8,35,4)]:
                orb(leaf,x,y,r+2); dot(gold[4],x,y,r*.75); gleam(x-1,y,r+1)
            line(ice[4],4,(-31,14),(-31,-2,-22,-11))
            line(aqua[3],3,(33,22),(35,40,7,45))
    elif job==29:
        for i,mat in enumerate((cherry,fire,gold,leaf,aqua,violet)):
            line(mat[3],7,(74,60),(123,28+i*12))
        trim(ice,6,(2,42),(51,66))
        form(blue,(14,91),(60,13),(81,22),(102,92),(61,113))
        form(ice,(14,91),(60,13),(61,112),w=2)
        form(aqua,(61,111),(60,16),(98,90),w=1.5)
        fill(ice[4],(23,84),(55,30),(36,79))
        fill(violet[3],(58,78),(90,62),(96,77),(61,99))
        line(CREAM,4,(17,49),(59,70),(86,58))
        gleam(58,69,14); gleam(55,23,6)
    elif job==30:
        for i in range(9):
            with at(64,60,40*i+5):
                form(gold,(-10,-30),(6,-55),(10,-63),(13,-32),w=2)
        orb(fire,64,61,41)
        orb(gold,62,58,33)
        fill(gold[4],(34,56),(42,17,91,32,92,62),(68,40,34,56))
        fill(blood[2],(75,21),(67,48),(78,47),(64,72),(68,55),(58,55),edge=fire[1],w=2)
        form(ice,(5,91),(10,77,29,80),(36,58,59,76),(73,70,83,84),(108,77,121,94),
             (87,97),(110,106),(41,103),(43,97),bevel=6)
        line(ice[4],2,(14,88),(45,90,60,85)); gleam(48,39,8)


def grid(x,y,w,h,n,col):
    for i in range(n+1):
        line(col,1.6,(x+i*w/n,y),(x+i*w/n,y+h))
        line(col,1.6,(x,y+i*h/n),(x+w,y+i*h/n))


def trinkets(job):
    if job==31:
        with at(65,64,15):
            for i in range(8):
                x=13*i-53; y=(i-3)**2*.6-43
                form(bone if i<5 else bronze,(x,y),(x+13,y-2),(x+13,y+80),(x,y+82),w=1.9)
                line(paper[3],1.6,(x+4,y+6),(x+4,y+73))
            for y in (-26,22):
                cord(jade,5,(-52,y+5),(-12,y-6,44,y+6))
            orb(wood,47,0,13,46); orb(bone,46,-43,13,6)
            dot(wood[0],46,-43,7,3)
            for y in (-19,29): trim(jade,5,(34,y),(44,y+5,59,y))
    elif job==32:
        with at(62,63,-23):
            form(violet,(-41,-50),(35,-50),(44,-41),(39,56),(-34,56),(-41,48),bevel=8)
            trim(bone,8,(-36,44),(-28,49),(39,49))
            form(violet,(-41,-50),(34,-50),(34,40),(-41,43),bevel=7)
            for y in (-37,-19,10,29): trim(bone,4,(-44,y),(-31,y+2),edge=1.3)
            form(paper,(-21,-36),(23,-36),(22,24),(7,18),(-8,23),(-22,20),w=1.6)
            grid(-16,-27,33,33,4,wood[1])
            for x,y,c in [(-8,-19,carbon),(0,-11,carbon),(8,-19,silver),(8,-3,carbon),(-8,-3,silver)]:
                orb(c,x,y,4,w=1)
            tassel(35,29,36,-23)
    elif job==33:
        form(bronze,(5,55),(71,21),(123,50),(121,68),(64,112),(8,72),bevel=8)
        form(blue,(5,55),(68,13),(123,50),(62,93),col=blue[0],bevel=6)
        for i in range(6):
            line(blue[3],1.3,(17+i*10,54-i*6.6),(63+i*9.6,84-i*6.8))
            line(blue[3],1.3,(17+i*9.2,54+i*6),(67+i*8.7,21+i*5.8))
        p=[(27,48),(46,49),(55,41),(74,41),(83,57),(105,51)]
        line(gold[3],3,*p)
        for x,y in p: orb(gold,x,y,5,4,w=1.3)
        for x,y in [(46,61),(65,53),(64,67)]: orb(ice,x,y,8,6,w=1.5)
        for x,y,r in [(45,48,8),(75,40,12),(103,50,9),(63,20,5)]: gleam(x,y,r)
    elif job==34:
        form(wood,(17,100),(10,74,21,51,44,44),(31,15),(49,21),(65,11),(83,18),
             (74,43),(102,50,106,83),(103,107,76,111),(35,122,17,100),bevel=10)
        fill(wood[1],(46,41),(53,27),(64,38),(77,23),(70,44))
        form(bone,(21,62),(45,56),(55,83),(32,93),w=1.6)
        for i in range(5): ink(2,(24+i*5,65-i*1.5),(20+i*5,60-i*1.5))
        trim(wood,7,(41,36),(61,41,76,37))
        cord(bone,6,(42,41),(62,49,78,39),(96,29,91,55))
        fill(INK,(68,87),(93,71),(98,93),(67,99))
        for x,y in [(87,90),(99,96),(105,107)]:
            orb(gold,x,y,14,7,9); dot(bronze[1],x,y-1,6,2,9)
    elif job==35:
        with at(61,62,14):
            form(wood,(-29,38),(-42,12,-36,-12),(26,-26),(30,-3),(43,-21),(58,-9),
                 (53,12,27,13,23,35),bevel=9)
            orb(carbon,50,-16,10,5,41,w=2)
            for i in range(4):
                x=-29+i*17; y=(-19,-32,-36,-27)[i]
                with at(x,-5-4*i,(-17,-6,5,12)[i]):
                    form(wood,(-8,4),(-10,y), (7,y-3),(11,3),(6,8),(-5,9),w=2,bevel=4)
                    orb(carbon,-1,y-1,9,4,-5,w=2)
                    line(bone[2],2,(-8,y+6),(3,y+8,8,y+5))
            ink(2,(21,21),(17,2,38,-12))
            for x in (-22,-13,-4,5):
                line(wood[0],3,(x,9),(x+6,17))
                line(bone[3],1.7,(x,9),(x+5,14))
            trim(bronze,7,(-31,31),(-3,37,25,31))
            form(carbon,(-34,35),(25,32),(29,54),(-32,56))
            line(gold[3],3,(-24,39),(-23,50),(7,48),(6,39),(-24,39))
            trim(bronze,4,(-1,45),(18,44),edge=1)
            orb(gold,18,44,4,w=1)
    elif job==36:
        # An unwinding patch pocket with a second sky inside it.
        form(violet,(15,39),(91,21),(106,72),(122,61),(107,90),(77,113),(36,99),
             (19,69),(9,67),(23,61),bevel=9)
        fill(blue[0],(25,50),(86,34),(96,80),(75,101),(42,90))
        line(aqua[3],3,(28,61),(42,90),(75,101),(96,80),(94,63))
        orb(ice,56,39,48,15,-14); dot(INK,56,39,39,10,-14)
        form(aqua,(38,40),(32,11,64,20,82,7),(72,24,47,21,51,34),
             (58,27,75,29),(62,41,38,40),w=1.6)
        line(violet[3],3,(45,70),(52,45,86,56,83,73),(82,86,58,90,57,74),(58,67,74,65,70,72))
        for x,y,r in [(71,72,10),(98,35,5),(38,57,6),(28,21,5)]: gleam(x,y,r)
    elif job==37:
        cord(cherry,12,(14,100),(20,76,62,88,69,48),(76,-3,5,19,30,52),
             (45,74,87,71,112,24))
        cord(cherry,10,(55,77),(37,68,39,47),(70,48,74,67),(63,79,55,77))
        for x,y,s in [(15,98,-1),(110,26,1)]:
            for i in range(3):
                trim(cherry,4,(x,y),(x+s*6,y-s*7),(x+s*(i*7-1),y-s*(19-i*4)),edge=1.1)
        ring(gold,88,52,6,10,4,-46)
        gleam(91,46,4)
    elif job==38:
        trim(leaf,5,(31,115),(59,68,56,45))
        form(leaf,(36,107),(33,71,8,53),(34,59,43,92))
        blade(leaf,41,98,58,20,54)
        with at(57,58,51):
            for i in range(12):
                for s in (-1,1):
                    x=s*(13-.16*(i-5)**2); y=-4.6*i
                    orb(leaf if i<9 else bone,x*.54,y,8,12,s*26,w=.8)
                    for m in range(4):
                        line(rnd.choice([leaf[3],leaf[4],bone[3]]),rnd.uniform(1,2),
                             (x*rnd.uniform(.5,1.0),y+5),(x*rnd.uniform(1.25,1.9),y-rnd.uniform(7,16)))
            line(leaf[1],1.8,(0,3),(1,-54))
    elif job==39:
        with at(52,57,-25):
            form(cherry,(-31,-42),(30,-42),(42,31),(-42,31),bevel=9)
            orb(bronze,0,-42,31,9)
            trim(gold,6,(-34,-26),(0,-13,34,-26))
            orb(gold,0,31,43,16); dot(INK,0,32,38,10)
            form(gold,(0,-19),(16,-2),(1,16),(-14,0),w=2)
        dice(77,93,1.32,12); dice(106,70,1,-13)
        gleam(62,76,6)
    elif job==40:
        with at(63,65,22):
            form(bronze,(-43,-51),(-16,-51),(-16,17),(44,17),(44,27),(35,27),(41,41),
                 (-39,41),(-46,34),bevel=6)
            line(bone[3],4,(-21,-41),(-21,23),(37,23))
            for i in range(9): ink(2,(-43,8*i-45),(-32-5*(i%2),8*i-45))
            for i in range(7): ink(2,(-24+8*i,40),(-24+8*i,30+4*(i%2)))
            orb(iron,-32,29,5)
            form(wood,(47,32),(55,28),(56,42),w=1.4)
    elif job==41:
        orb(silver,75,44,43,33,-24)
        fill(silver[4],(41,51),(45,21,89,18),(51,31,41,51))
        line(ice[4],3,(75,67),(98,56,106,41))
        orb(carbon,48,79,42,33,14)
        dot(iron[2],37,69,22,11,-12)
        dot(silver[3],31,66,12,5,-12); dot(ice[4],26,65,6,3,-12)
        line(slate[3],2.4,(21,93),(44,113,73,98))
        gleam(89,22,8)
    elif job==42:
        form(carbon,(11,62),(5,29,40,8,74,17),(81,33),(57,43),(72,58),
             (38,74),(48,95),(24,91),(11,62),bevel=10)
        form(ice,(90,28),(125,42,122,101,77,111),(56,108),(48,87),(80,67),
             (70,48),(94,45),bevel=8)
        line(violet[3],3,(74,20),(78,32),(53,43),(65,57),(34,73))
        line(gold[3],3,(55,91),(87,68),(76,51),(100,50))
        dot(silver[3],35,38,14,6,-35); dot(INK,95,80,9); dot(bone[4],34,53,7)
        gleam(64,66,10)
    elif job==43:
        with at(64,64,24):
            for s in (-1,1): trim(bronze,6,(s*31,-47),(s*31,47))
            for s in (-1,1):
                with at(0,0,0,1,s):
                    form(ice,(-28,-39),(28,-39),(27,-13,5,0),(-5,0),(-26,-10,-28,-39),col=blue[0])
                    line(ice[4],2.5,(-20,-32),(-18,-21,-12,-16))
                    form(gold,(-37,-51),(37,-51),(41,-40),(-41,-40))
                    orb(bronze,0,-50,37,7)
            fill(gold[2],(-18,-23),(18,-23),(7,-4,0,2),(-17,-14))
            fill(gold[3],(-22,37),(-2,18),(22,37))
            for x,y in [(0,6),(-2,11),(1,16),(-8,-18),(5,-15),(-12,33)]: dot(CREAM,x,y,2)
            gleam(-10,-20,6)
    elif job==44:
        form(bone,(16,44),(7,21,29,8,52,26),(91,3,115,25,105,53),
             (100,77,79,106,55,113),(60,82,38,73),(15,64,16,44),bevel=10)
        fill(bone[3],(27,47),(18,20,47,24),(47,38,72,32),(59,54,72,90),(50,65,27,47))
        line(wood[1],2.8,(53,25),(52,40,68,46))
        cord(cherry,6,(21,52),(52,65,98,52)); cord(cherry,5,(30,62),(71,58,100,43))
        ring(gold,41,69,9,11,4); tassel(35,78,35,25)
    elif job==45:
        form(blue,(6,100),(26,89,18,54,49,28),(71,4,110,11,117,43),
             (98,31,93,55),(79,29,61,64,81,74),(100,85,115,62),(113,111,68,111),
             (34,122,6,100),bevel=8)
        form(ice,(15,94),(45,79,20,38,77,19),(114,15,115,41),(106,29,95,47),
             (87,26,66,43),(55,48,53,82,15,94),w=1.7)
        trim(aqua,5,(31,99),(72,87,42,43,83,36),edge=1)
        line(ice[4],4,(50,106),(84,102,112,78))
        ring(gold,79,69,20,20,4)
        trim(gold,3,(76,54),(79,70),(91,65),edge=1)
        drop(25,35,.66,ice,-26); drop(46,14,.44,ice,11)
        gleam(62,53,7)


def trades(job):
    if job==46:
        with at(63,62,22):
            form(jade,(-38,-27),(-31,-55,0,-53),(29,-54,39,-27),(39,20,0,59),
                 (-28,31,-38,-27),bevel=10)
            fill(leaf[3],(-30,-28),(-27,-48,2,-46),(9,-26,-2,47))
            fill(aqua[3],(1,-46),(26,-42,32,-24),(3,44))
            fill(blue[2],(31,-24),(28,15,2,47),(14,-6))
            fill(violet[3],(-18,21),(-19,13,0,-6),(18,-20,32,-17),(24,0,2,3))
            line(jade[0],2,(1,-48),(-7,-9,1,44))
            for i in range(3):
                line(jade[1],1.8,(-26+i*4,-28+16*i),(-2,-3+14*i),(28-i*5,-26+15*i))
            gleam(-17,-28,8)
    elif job==47:
        form(bone,(11,106),(34,86,42,39,36,25),(50,15),(76,20),(98,12),(95,28),
             (114,31),(93,53),(86,78,59,88),(62,77),(35,107,11,106),bevel=8)
        fill(bone[1],(31,94),(69,53,54,27),(82,32),(66,78,31,94))
        fill(bone[4],(24,99),(61,60,45,29),(36,80,24,99))
        form(iron,(36,34),(41,11),(62,19),(79,5),(78,24),(116,17),
             (96,55),(87,45),(75,59),(63,40),(48,50),w=2)
        trim(gold,5,(40,29),(57,28),(75,46),(92,35),(105,35))
        jewel(cherry,75,31,8)
        ink(2,(59,73),(52,66),(60,57))
    elif job==48:
        for s in (-1,1):
            with at(64,58,0,s,1):
                form(bone,(18,-15),(49,-20,52,-53),(67,-3,36,6),bevel=6)
                blade(fire,31,10,35,15,115); blade(cherry,28,17,40,16,151)
        form(cherry,(64,9),(101,34),(96,78),(83,107),(64,120),(46,105),
             (32,79),(25,32),bevel=10)
        for s in (-1,1):
            with at(64,56,0,s,1):
                form(wood,(0,6),(14,-13),(34,-18),(28,10),(10,16),w=1.8)
                fill(gold[4],(7,4),(25,-6),(23,4),(13,7),edge=INK,w=1.4)
                form(bone,(8,20),(27,16),(14,47),w=1.9)
                line(gold[3],2,(7,-9),(18,-27))
        form(jade,(64,25),(75,67),(64,77),(53,67))
        trim(carbon,7,(54,98),(64,103),(74,98))
    elif job==49:
        # Green-glazed liquor jar; the bamboo sprig and the tied red rag read first.
        blade(jade,67,40,52,16,68); blade(leaf,63,45,45,13,35)
        form(jade,(39,27),(84,26),(87,43),(123,60,94,101,88,112),
             (64,120,34,112),(5,72,19,48,40,40),bevel=10)
        fill(leaf[2],(29,59),(48,47,92,62),(67,91,36,98),(27,84,29,59))
        orb(bronze,62,25,29,10); dot(jade[0],61,24,23,6); dot(gold[2],60,26,18,3)
        trim(cherry,9,(36,34),(64,48,89,33))
        form(cherry,(84,34),(114,43),(98,48),(114,64),(95,63),(80,43))
        trim(bronze,5,(32,102),(66,113,93,101))
        trim(bone,4,(46,93),(68,57),edge=1)
        blade(jade,54,76,20,9,-17); blade(jade,58,71,21,11,85)
        line(jade[4],3,(26,82),(21,66,32,59))
    elif job==50:
        orb(wood,65,96,41,10,17)
        for x,y,a in [(18,88,60),(34,113,32)]:
            with at(x,y,a):
                form(wood,(-3,0),(-6,-116),(6,-116),(3,0),(0,3),bevel=3,w=2)
                for j in (-111,-100,-96): trim(gold,3,(-5,j),(5,j),edge=1)
                line(bone[4],1.6,(-2,-4),(-3,-46))
                drop(-1,-11,.41,gold,-a)
        drop(20,108,.64,gold); gleam(46,75,5); gleam(91,24,6)
    elif job==51:
        orb(bronze,64,98,37,13)
        orb(jade,64,80,59,24)
        orb(gold,64,74,58,19); dot(jade[0],64,74,51,14)
        for x,y,a in [(21,72,-18),(38,71,-48),(77,73,58),(102,71,25)]: blade(leaf,x,y,28,16,a)
        trim(bone,12,(72,55),(103,24))
        orb(bone,100,19,8,10,-20); orb(bone,110,27,8,9,24)
        form(wood,(86,33),(106,50),(87,61),(70,92,29,83),(5,60,38,27,65,32),bevel=9)
        fill(bronze[3],(30,61),(28,43,57,38),(49,54,30,61))
        for i in range(3): line(cherry[0],3,(52+i*11,39+i*2),(64+i*9,55+i*3))
        for x,y in [(25,70),(39,79),(94,75)]: orb(cherry,x,y,9)
        trim(gold,4,(15,89),(64,110,114,88),edge=1.3)
        line(silver[4],2.5,(47,25),(31,14,51,11,46,2))
    elif job==52:
        with at(63,64,35):
            form(wood,(-23,43),(-20,21,-36,-21),(-42,-65,24,-74,32,-36),
                 (39,-10,21,9,22,44),(18,68,-22,69,-23,43))
            for i in range(13):
                y=-48+i*8; r=21+8*cos((y+20)*.046)
                cord(bone,7,(-r,y),(-5,y+8,r+2,y-3))
            ring(wood,0,30,18,22,6)
            cord(leaf,7,(-26,-4),(-2,-31),(28,-5))
            cord(bronze,7,(-25,10),(-3,-22),(23,8))
            trim(leaf,6,(-3,-33),(-4,-19))
            orb(gold,-3,-26,5)
    elif job==53:
        form(carbon,(12,58),(49,24),(110,36),(120,54),(116,90),(81,111),(16,93),bevel=8)
        form(iron,(12,58),(48,24),(109,35),(118,64),(82,92),(14,76),bevel=6)
        orb(carbon,66,59,39,21,9); dot('#100d1b',66,60,34,17,8)
        line(ice[2],3,*oval(67,59,30,14,10,9,87))
        with at(87,38,26):
            form(slate,(-12,-26),(9,-26),(12,22),(-4,27),(-12,23),bevel=5)
            for y in (-20,13): trim(bronze,4,(-10,y),(10,y),edge=1)
            line(gold[3],2,(-2,-12),(4,-6),(-5,3),(2,8))
        blade(bone,31,88,25,11,43); dot(INK,42,80,4)
    elif job==54:
        with at(62,63,-18):
            form(paper,(-44,-42),(47,-42),(50,21),(35,14),(24,38),(19,25),(4,38),
                 (-9,27),(-18,43),(-44,29),bevel=6)
            dot(cherry[2],22,-19,11)
            for x,y,r in [(-11,8,15),(11,15,12),(31,13,9)]:
                fill(wood[1],(x-r,y+5),(x-r*.65,y-10),(x+r*.65,y-10),(x+r,y+5))
                for j in range(2):
                    v=y-7-j*10
                    fill(jade[0],(x-r,v),(x-3,v-6),(x,v-12),(x+3,v-6),(x+r,v))
                    line(jade[3],1.6,(x-r,v),(x+r,v))
                line(gold[3],2,(x,y-5),(x,y+3))
            line(wood[1],4,(-28,6),(0,4,33,17))
            trim(bronze,8,(-40,-53),(-40,48))
            form(bone,(-52,-43),(-30,-43),(-30,39),(-52,39),bevel=6)
            for y in (-40,36): trim(jade,6,(-52,y),(-31,y))
            tassel(43,6,50,-21)
    elif job==55:
        form(slate,(8,99),(17,79),(42,61),(54,48),(87,76),(104,79),(119,98),
             (76,113),(40,104),bevel=8)
        fill(silver[2],(18,92),(55,55),(68,68),(46,90),(37,82))
        for x,y,r,a in [(42,70,15,-39),(85,89,19,-17),(53,93,23,28),(17,104,10,12)]:
            with at(x,y,a):
                form(carbon,(-r,2),(-r*.6,-8),(r*.4,-8),(r,3),(-r*.2,9),w=2)
                line(fire[2],2,(-r*.7,1),(-1,-3),(r*.3,2))
                dot(gold[3],-1,-3,2)
        form(silver,(53,53),(32,32,75,23,58,6),(96,23,55,33,53,53),w=1.5)
        drop(86,48,.57,fire,20); drop(26,44,.4,cherry,-25)
    elif job==56:
        with at(76,64,22):
            form(bronze,(-59,-8),(-21,-17),(-21,17),(-59,8))
            orb(iron,-59,0,6,9)
            dot(INK,-60,1,3,6)
            trim(ice,3,(-66,-2),(-89,-13,-85,-2),(-82,3,-79,0),edge=1)
            trim(aqua,3,(-68,4),(-80,18,-89,13),edge=1)
            for s in (-1,1):
                trim(wood,10,(27,s*35),(58,s*42)); orb(bronze,58,s*42,7)
            for i in range(4):
                y=-23+i*14
                form(cherry if i!=1 else wood,(-30,0),(33,y-8),(44,y+4),(36,y+14),(-30,6),w=2)
                line(cherry[4],2,(-6,y*.31),(34,y+5))
            for s in (-1,1):
                trim(wood,15,(-33,s*10),(39,s*38))
                orb(bronze,26,s*33,4,w=1.3)
            ring(bronze,-29,0,11,13,6)
            ink(3,(17,-4),(10,3),(22,6),(14,15))
            for i in range(3): line(bone[3],2,(7+i*3,-1+i*5),(18+i*3,4+i*5))
    elif job==57:
        ring(bronze,64,31,17,19,9)
        orb(gold,64,86,59,23,-6)
        form(bronze,(12,82),(16,58,47,48),(46,35),(79,31),(82,44),
             (106,49,116,71),(109,93,26,103,12,82),bevel=7)
        trim(gold,5,(44,40),(62,48,83,36))
        trim(gold,6,(11,80),(29,94,104,89,117,69))
        for i in range(5):
            x=28+i*17; y=60+(i-1.7)**2*2-i*2
            dot(INK,x,y+6,5,10,12*i-22)
            dot(fire[3],x,y+10,3,4,12*i-22)
        jewel(jade,61,41,8)
    elif job==58:
        for i in range(3): ring(wood,56+i*5,61+i*4,44-7*i,39-6*i,7,-21)
        trim(wood,5,(86,57),(82,93,128,59,113,28))
        for j in (-1,0,1): trim(wood,2.8,(113,31),(109+j*8,12+j*4),edge=1.2)
        cord(wood,13,(16,113),(77,64))
        for x,y in [(21,109),(71,69)]: trim(bronze,6,(x-6,y-8),(x+7,y+8))
        trim(cherry,6,(44,82),(52,91))
    elif job==59:
        form(wood,(9,53),(115,51),(100,98),(65,113,29,98),bevel=9)
        trim(bronze,7,(24,92),(64,107,103,92))
        orb(bronze,63,53,56,23); dot(wood[0],63,51,47,15)
        for x,y in [(35,53),(53,46),(73,47),(88,56),(51,58),(68,56)]: orb(cherry,x,y,12,7,13)
        with at(68,38,54):
            trim(bone,12,(0,-26),(0,22))
            for i in (-1,1):
                for s in (-1,1): orb(bone,s*6,i*23,8,9,w=1.9)
        for x,y in [(53,81),(63,79),(73,81)]: dot(bone[3],x,y,3)
        dot(bone[3],63,89,9,5)
    elif job==60:
        tassel(65,84,42,-14)
        form(bronze,(13,9),(42,25),(64,17),(84,25),(114,9),(105,50),(118,70),
             (92,74),(90,90),(64,107),(38,91),(35,75),(9,68),(22,48),bevel=8)
        for s in (-1,1):
            with at(64,60,0,s,1):
                form(iron,(0,-36),(16,-24),(41,-39),(34,-7),(43,4),(22,4),(30,13),
                     (13,19),(0,38),w=2)
                fill(ice[4],(7,1),(27,-12),(24,-2),(14,5),edge=INK,w=1.7)
                fill(silver[3],(2,-27),(14,-17),(6,-17),(2,-9))
                fill(ice[3],(34,-28),(24,-19),(29,-14))
        form(silver,(64,49),(79,81),(64,91),(49,81))
        dot(INK,64,78,9,6); jewel(aqua,64,34,7)


def spirit_face(x,y,k=1):
    with at(x,y,0,k):
        form(aqua,(-15,6),(-25,-19,1,-13,9,-34),(6,-17,26,-3,11,9),
             (2,15,6,22),(-5,18,-7,12),(-13,15),bevel=5,w=2)
        for s in (-1,1): dot(jade[0],s*7,0,3,6,s*34)
        ink(2,(0,6),(-1,12))


def spirits(job):
    if job==61:
        for x,a,h in [(30,-14,74),(56,12,91),(85,35,71)]:
            with at(x,93,a):
                trim(wood,7,(0,2),(0,-h)); trim(cherry,6,(0,1),(0,-h*.26))
                orb(fire,0,-h,5); dot(gold[4],0,-h-2,3)
        form(silver,(75,6),(84,20,40,21,50,35),(62,48,92,25,106,39),
             (84,35,62,61,37,39),(18,20,70,19,75,6),w=1.7)
        orb(bronze,55,104,38,14,5); orb(slate,56,99,33,9,5)
        trim(gold,4,(24,104),(53,113,86,107))
    elif job==62:
        form(violet,(21,44),(51,76,39,14,84,5),(65,23,106,40,89,73),
             (105,66,111,48),(115,86,87,96),(37,105,21,44),bevel=8)
        spirit_face(65,59,1.43)
        cord(carbon,13,(29,113),(35,93,74,122,64,73))
        trim(ice,6,(46,91),(63,98),(80,90))
        trim(ice,6,(45,101),(62,109),(78,100))
        drop(22,33,.54,aqua,18)
    elif job==63:
        for x,y,k in [(23,53,.78),(101,53,.82),(64,44,1.32)]: spirit_face(x,y,k)
        for s in (-1,1):
            with at(64,61,0,s,1):
                form(iron,(0,18),(38,8),(50,-9),(58,10),(35,27),(0,28))
                trim(gold,4,(0,22),(32,18),(49,5),edge=1)
        form(violet,(25,70),(49,78),(64,55),(80,79),(103,71),(77,97),
             (95,111),(65,121),(31,111),(51,97),bevel=7)
        jewel(aqua,64,90,13)
        trim(gold,4,(38,108),(65,119,89,108))
        gleam(55,79,7)
    elif job==64:
        with at(65,63,21):
            form(bronze,(-13,-47),(12,-47),(11,-39),(36,-29,24,-6,17,1),
                 (62,31,26,63,-3,60),(-43,61,-56,19,-18,0),(-35,-21,-28,-35,-12,-39),bevel=9)
            orb(bone,0,-49,17,8); dot(wood[0],0,-49,12,5); dot(INK,1,-48,10,3)
            fill(gold[2],(-31,32),(-38,21,-21,5),(-1,6,-25,15,-31,32))
            dot(gold[3],-15,-22,5,9,27)
            cord(cherry,6,(-19,-5),(0,2,20,-3))
            ring(cherry,27,-9,11,9,4,-21)
            tassel(26,-1,42,-31)
            line(bone[3],2,(-24,43),(-7,59,21,45))
    elif job==65:
        with at(66,61,34):
            form(wood,(-29,-10),(32,-10),(24,45),(0,58,-21,47),bevel=8)
            for i in range(5):
                x=-19+i*9
                line(wood[0],2,(x,3),(x-4,29,x*.85,41-i%2*10))
            form(wood,(-43,-31),(40,-31),(37,0),(12,15,-41,-2),bevel=7)
            trim(bronze,6,(-40,-10),(-3,6,37,-9))
            orb(bone,0,-31,42,19)
            for i in range(3):
                line(wood[1],2.2,*oval(-2+i*2,-32,32-i*9,12-i*3,0,-12,298))
            fill(wood[0],(37,-38),(7,-30),(40,-32))
            drop(18,17,.76,gold,15)
    elif job==66:
        # A single lit strand curling out of the cloud, with three colours of qi.
        form(jade,(17,38),(31,2,93,8,98,52),(102,78,64,97,48,77),
             (67,88,80,53,61,40),(44,26,34,49,17,38),bevel=6)
        form(ice,(15,113),(71,120,145,57,111,21),(117,69,46,63,34,36),
             (12,3,65,3,62,32),(36,-1,-20,50,47,80),(67,90,39,104,15,113),bevel=6)
        form(gold,(13,81),(30,103,107,95,98,56),(90,68,73,68,50,52),
             (75,79,32,91,13,81),bevel=4,w=1.7)
        line(aqua[4],3,(36,53),(45,72,93,86,111,45))
        jewel(gold,63,44,12,aqua); gleam(60,43,11)
        drop(27,67,.45,ice,-30); drop(78,107,.53,jade,46)


def spark_bug(x,y,k,a):
    with at(x,y,a,k):
        for s in (-1,1):
            orb(ice,s*13,-8,8,17,s*42,w=2)
            line(ice[4],2,(s*6,-3),(s*16,-17))
            ink(2,(s*3,-10),(s*9,-21))
        orb(blue,0,8,12,17)
        orb(iron,0,-7,9)
        dot(ice[3],0,13,9); gleam(0,12,10)


def realms(job):
    if job==67:
        with at(62,64,14):
            form(wood,(-44,-45),(31,-52),(44,-42),(43,47),(-37,54),(-45,48),bevel=7)
            trim(bone,9,(-39,46),(38,40))
            form(jade,(-44,-48),(35,-54),(34,37),(-44,44),bevel=7)
            for y in range(-37,40,16): cord(bone,5,(-46,y),(-32,y-2))
            form(paper,(-20,-36),(19,-39),(17,16),(-21,20),w=1.5)
            for x in (-8,7): ink(3,(x,0),(x*1.3,10))
            orb(wood,-1,-2,14,10,w=1.6)
            trim(bronze,4,(-15,-9),(13,-10),edge=1)
            plume(-1,-10,.30,5)
            # A lock of white hair caught in the binding.
            form(silver,(29,-26),(42,-1,24,10,36,47),(24,38,22,24),
                 (20,33,18,56),(1,36,35,9,29,-26),w=1.7)
            jewel(gold,29,-25,6)
    elif job==68:
        # A three-use contract sealed between cloud-shaped ends.
        with at(64,55,-13):
            form(paper,(-43,-29),(43,-29),(43,30),(-42,30),bevel=6)
            for s in (-1,1):
                with at(0,0,0,s,1):
                    trim(bronze,8,(42,-45),(42,45))
                    form(ice,(32,-35),(52,-35),(52,37),(32,37),bevel=5)
                    for y in (-31,32): trim(gold,6,(32,y),(52,y))
                    line(wood[1],2,(10,-7),(22,-14,27,-6),(24,2,20,-3))
            tassel(-7,25,43,9); tassel(5,26,39,-10)
            cord(cherry,6,(0,-29),(0,30))
            jewel(cherry,0,11,16)
            for x,y in [(-6,14),(0,6),(6,14)]: dot(gold[4],x,y,3)
    elif job==69:
        form(bronze,(28,34),(93,34),(96,46),(118,56,103,100,86,112),
             (51,120,34,109),(17,91,10,62,31,45),bevel=9)
        trim(bone,6,(31,102),(59,118,96,101))
        trim(wood,9,(24,76),(64,95,105,72))
        orb(bone,62,34,41,13); dot(wood[0],62,34,35,8)
        form(wood,(30,35),(24,27,50,27,54,12),(62,27,88,11,92,35),
             (108,40,88,53,98,70),(90,90,75,63,78,46),(51,38,63,80,48,78),
             (36,78,50,52,30,35),bevel=5)
        fill(rose[2],(53,34),(48,22),(58,14),(70,29),(63,38))
        fill(rose[4],(58,19),(58,32),(52,24)); dot(wood[3],70,33,5,2)
        drop(49,91,.61,wood)
    elif job==70:
        line(blue[3],3,(14,57),(15,8,77,12,94,35))
        line(ice[3],2,(112,48),(124,81,63,123,32,96))
        spark_bug(35,84,.82,-51); spark_bug(103,75,.63,35)
        spark_bug(86,24,.87,36); spark_bug(25,27,.5,-12); spark_bug(61,59,1.29,-20)
        for x,y,r in [(63,99,8),(10,65,5),(108,46,5),(49,15,5)]:
            gleam(x,y,r+2,blue[3]); gleam(x,y,r*.68)
    elif job==71:
        form(ice,(17,118),(40,94),(18,97),(41,79),(22,76),(38,67),
             (12,24,79,-4,113,14),(117,60,109,75,76,82),(88,84),(65,94),
             (73,100),(44,102),bevel=8)
        fill(aqua[3],(22,110),(61,62,42,26),(62,57,106,56),(68,70,22,110))
        trim(silver,4,(12,123),(55,91,77,40),edge=1.2)
        with at(74,46,40):
            form(jade,(0,42),(-62,2,-18,-38,0,-42),(35,-26,47,13,0,42))
            orb(gold,0,-2,24,27)
            orb(blue,0,-4,19,21); orb(ice,0,0,13,16)
            dot(blue[0],0,-4,9,12); dot(ice[4],-4,-9,4)
            gleam(-18,-19,8)
        for i in range(3):
            line(ice[4],2,(36+i*13,86-i*7),(61+i*11,87-i*6))
    elif job==72:
        for x,y in [(25,104),(96,27)]:
            ring(iron,x,y,14,22,9,39)
            trim(gold,6,(x-16,y-5),(x-2,y+10))
        ring(bronze,61,64,21,37,12,45)
        for x,y in [(40,86),(83,41)]:
            trim(silver,9,(x+10,y-11),(x-9,y+8))
        with at(64,65,27):
            ring(gold,0,-15,14,15,5)
            form(gold,(-25,-11),(24,-11),(20,14),(0,26),(-21,12),bevel=6)
            dot(INK,0,0,6); fill(INK,(-2,3),(3,3),(6,13),(-6,13))
            gleam(-16,-8,6)
    elif job==73:
        with at(66,65,17):
            ring(bronze,0,-47,13,13,7)
            form(gold,(-46,37),(-35,22,-36,-18),(-30,-49,27,-48,33,-22),
                 (32,19,47,35),(4,52,-46,37),bevel=10)
            for y in (-22,13): trim(bronze,5,(-35,y),(0,y-10,33,y))
            for i in range(-2,3):
                for y in (-11,2): orb(bronze,i*13,y+i*i*.6,4,w=1.4)
            orb(bronze,0,36,48,13); dot(wood[0],0,37,41,9)
            orb(gold,0,43,13,12)
            line(gold[4],3,(-28,-25),(-22,-36,-5,-37))
            gleam(-33,21,7)
        for s in (-1,1):
            line(gold[3],3,(64+s*46,41),(64+s*61,56,64+s*50,74))
    elif job==74:
        for x,y,a in [(44,89,-39),(90,92,27),(25,99,-49),(95,103,49)]:
            blade(ice,x,y,51,20,a)
        form(blue,(59,10),(81,4,112,57,93,82),(71,111,22,89,30,59),
             (31,43,44,13,59,10),bevel=9)
        fill(ice[2],(63,17),(90,54),(66,87),(39,65))
        fill(ice[3],(61,16),(48,65),(37,59),(44,34))
        for s in (-1,1):
            with at(64,60,0,s,1):
                fill(ice[4],(0,7),(24,-13),(19,0),(9,6),(18,5),(3,16))
                for j in range(3):
                    form(aqua if j==1 else ice,(-7,49-j*9),(36+j*8,39-j*11),(46,50-j*8),
                         (9,58-j*9),w=1.8)
        gleam(50,33,8); jewel(gold,64,53,5)
    elif job==75:
        cord(cherry,6,(34,72),(0,72,9,16,46,23),(68,29,74,60,47,85))
        ring(bronze,42,78,13,16,6,-23)
        with at(72,64,40):
            form(bronze,(-15,-53),(15,-53),(17,-10),(31,23),(30,38),(0,48),
                 (-29,38),(-31,21),(-17,-10),bevel=8)
            trim(gold,6,(-18,-39),(18,-39)); trim(gold,6,(-23,-4),(22,-4))
            fill(INK,(-9,-28),(9,-28),(10,-14),(-10,-14))
            orb(gold,0,25,21,20)
            for x in (-10,0,10): dot(wood[0],x,17+abs(x)*.4,3.5,4)
            dot(wood[0],0,32,10,6)
            gleam(-14,11,6)
    elif job==76:
        for x,y,a,m in [(32,66,-29,jade),(95,65,30,cherry),(63,65,3,gold)]:
            with at(x,y,a):
                ring(bronze,0,-38,10,12,5)
                form(bronze,(-20,-26),(0,-40),(21,-26),(20,28),(0,44),(-19,28))
                form(m,(-14,-23),(0,-33),(14,-23),(14,24),(0,36),(-14,25),w=1.8)
                if m==gold:
                    fill(bronze[0],(-11,-8),(-5,-2),(0,-13),(5,-2),(11,-8),
                         (8,10),(-8,10),edge=INK,w=1.6)
                    line(bronze[0],3,(-8,15),(8,15))
                    dot(gold[4],0,3,3)
                else:
                    fill(bone[4],(0,-16),(11,0),(0,18),(-11,0))
                jewel(m,0,-22,5,bronze)
        tassel(65,104,26,-11)
    elif job==77:
        with at(64,66,13):
            form(paper,(-42,-52),(-14,-48),(15,-53),(44,-49),(39,-10),(48,25),
                 (39,18),(42,49),(16,44),(9,53),(-19,45),(-41,49),(-35,16),(-45,8),bevel=7)
            form(iron,(-27,33),(-27,-28),(-16,-39),(10,-39),(26,-29),(28,32),
                 (8,30),(2,36),col=iron[1],w=1.4)
            line(bone[3],2,(-17,28),(-17,-24),(0,-34),(18,-24),(18,26))
            # A rubbing of the dragon whale and surf, rather than faux characters.
            fill(paper[3],(-14,4),(-11,-21,8,-17,6,1),(12,1,15,-9),(13,2,8,5),
                 (14,6,14,12),(7,8,2,5),(-4,-7,-14,4))
            dot(iron[0],-7,-7,2)
            for y in (10,16,22):
                line(bone[3],2,(-14,y+3),(-9,y-4,-1,y+2),(5,y+6,12,y+1))
            dot(bone[3],1,-21,3.6)
            for i in range(25): dot(paper[2],rnd.choice([-25,24])+rnd.uniform(-4,4),rnd.randint(-26,29),1)
            orb(cherry,25,29,12); fill(gold[3],(25,22),(32,29),(25,36),(18,29))
    elif job==78:
        form(aqua,(23,88),(5,63,24,46,47,43),(22,53,28,74,50,80),
             (62,85,78,72,81,66),(80,89,56,94,49,100),bevel=5)
        drop(13,39,.55,jade,-18); drop(55,113,.48,iron,23)
        with at(64,62,45):
            ring(cherry,0,-64,6,10,4)
            form(wood,(-8,-60),(8,-60),(10,20),(-10,20),bevel=5)
            for y in (-54,-49,8,17): trim(bronze,5,(-10,y),(10,y),edge=1.3)
            form(bone,(-10,20),(10,20),(28,49,4,68),(-13,78,-4,80),
                 (-27,61,-17,35,-10,20),bevel=6)
            form(carbon,(-17,41),(-7,49),(0,37),(4,51),(17,44),(20,60,4,68),
                 (-8,74,-3,81),(-20,74,-17,41),w=1.3)
            line(aqua[3],2,(-11,51),(-16,60,-8,70))
            line(gold[3],2,(-4,-46),(-4,2))
            jewel(jade,0,11,6)



DECOR = {'Portal':portal,'Scale':scale,'Purse':purse}


def paint(job):
    global d,canvas,SS,rnd
    market = job in MARKET
    size = 256 if market else 128
    SS = 6 if market else 4
    canvas = Image.new('RGBA',((128+2*O)*SS,)*2)
    d=ImageDraw.Draw(canvas)
    rnd = random.Random(job)
    if market:
        DECOR[job]()
    else:
        draw_find(job)
    assert canvas.getbbox(), job
    bounds=canvas.getbbox()
    assert min(bounds[:2])>SS*2 and max(bounds[2:])<canvas.width-SS*2,(job,bounds)
    canvas = canvas.crop((bounds[0]-2*SS,bounds[1]-2*SS,bounds[2]+2*SS,bounds[3]+2*SS))
    frame=Image.new('RGBA',canvas.size,INK)
    frame.putalpha(canvas.getchannel('A').filter(ImageFilter.MaxFilter(SS*2+1)))
    frame.alpha_composite(canvas)
    frame=frame.crop(frame.getbbox())
    inset = int(size*.926)*2
    factor=inset/max(frame.size)
    frame=frame.resize(tuple(round(i*factor) for i in frame.size),Image.Resampling.LANCZOS)
    sheet=Image.new('RGBA',(size*2,)*2)
    sheet.alpha_composite(frame,((sheet.width-frame.width)//2,(sheet.height-frame.height)//2))
    # Speckled dry gouache. Pigment changes in both hue and value; preserve the
    # silhouette, including all antialiasing, so it doubles as the hover mask.
    rng = np.random.default_rng((81+MARKET.index(job)) if market else job)
    rgba=np.array(sheet)
    rgb=rgba[:,:,:3].astype(np.float32)
    h,w=rgba.shape[:2]
    y,x=np.mgrid[0:h,0:w]/w
    tooth=rng.normal(0,.035,(h,w))
    for n,m,strength in [(34,55,.045),(81,120,.042),(17,7,.028)]:
        texture=Image.fromarray(rng.normal(0,strength,(m,n)).astype('f'))
        tooth+=np.asarray(texture.resize((w,h),Image.Resampling.BICUBIC))
    rgb*=np.where(rgb.mean(axis=2)>39,(1.08+.24*(.85-x*.88-y)+tooth),1)[:,:,None]
    rgba[:,:,:3]=np.clip(rgb,0,255)
    return Image.fromarray(rgba).resize((size,size),Image.Resampling.LANCZOS)


def proof(files,small=False):
    size,cols,step,rise=(32,13,50,60) if small else (128,9,158,157)
    rows=(len(files)+cols-1)//cols
    result=Image.new('RGB',(cols*step,rows*rise+(0 if small else 304)),'#212032')
    brush=ImageDraw.Draw(result)
    try:
        font=ImageFont.truetype('msyh.ttc',12 if small else 14)
    except OSError:
        font=ImageFont.load_default()
    for i,f in enumerate(files):
        x,y=i%cols*step,i//cols*rise
        if (i//cols+i%cols)%2:
            brush.rectangle((x,y,x+step-1,y+rise-1),'#363347')
        with Image.open(f) as im:
            im=im.resize((size,size),Image.Resampling.LANCZOS)
            result.paste(im,(x+(step-size)//2,y+5),im)
        label=f'{i+1:02d}' if small else f'{i+1:02d} {NAMES[i]}'
        brush.text((x+step//2,y+rise-15),label,anchor='mm',font=font,fill='#f9db9c')
    if not small:
        for i,base in enumerate(MARKET):
            with Image.open(ART/'market'/(base+'.png')) as im:
                result.paste(im,((i*2+1)*result.width//6-128,rows*rise+20),im)
    result.save(PROOFS/('inventory.png' if small else 'contact.png'))


def render(items):
    files = []
    for folder in (ART/'relics/outline',ART/'market',PROOFS):
        folder.mkdir(exist_ok=True,parents=True)
    for job in items:
        icon=paint(job)
        mask=icon.getchannel('A')
        assert mask.getextrema()==(0,255)
        assert icon.mode=='RGBA' and icon.size==((256,)*2 if job in MARKET else (128,)*2)
        left,top,right,bottom=mask.getbbox()
        assert min(left,top,icon.width-right,icon.height-bottom)>=1, (job,mask.getbbox())
        if job in MARKET:
            f=ART/'market'/f'{job}.png'
        else:
            f=ART/'relics'/f'Wonder{job:02d}.png'
            white=Image.new('RGBA',icon.size,'white')
            white.putalpha(mask)
            outline=f.parent/'outline'/f.name
            white.save(outline)
            with Image.open(outline) as im:
                assert im.getchannel('A').tobytes()==mask.tobytes() and im.convert('RGB').getextrema()==((255,255),)*3
            files.append(f)
        icon.save(f)
        with Image.open(f) as saved:
            assert saved.mode==icon.mode and saved.size==icon.size and saved.tobytes()==icon.tobytes(), f
    if set(range(1,79))<=set(items):
        files=sorted(set(files))
        silhouettes=set()
        for f in files:
            with Image.open(f) as im:
                silhouettes.add(im.getchannel('A').tobytes())
        assert len(silhouettes)==len(files)==78
    if set(range(1,79))<=set(items) and all((ART/'market'/(key+'.png')).is_file() for key in MARKET):
        proof(files)
        proof(files,True)
    print(f'Drew {len(files)} relics and outlines, {len(items)-len(files)} interactive props.')


if __name__=='__main__':
    render([int(v) if v.isdecimal() else v for v in sys.argv[1:]] or [*range(1,79),*MARKET])
