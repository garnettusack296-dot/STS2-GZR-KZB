"""Rebuild the twelve ultimate paintings and scrolls with Pillow and NumPy.

Uses only the expansion's own v0.4 paintings for brush textures and cutouts.
Run from any directory. Pass an optional list of card class names to rebuild.
"""
import sys
import random
from math import pi, tau, sin, cos, hypot, atan2
from pathlib import Path
from functools import lru_cache
import numpy as np
from PIL import Image, ImageDraw, ImageOps, ImageFilter, ImageColor

ROOT = Path(__file__).resolve().parents[1] / 'assets/images'
ART = ROOT / 'cards'
RELIC = ROOT / 'relics'
TWO = 2
W, H = 600, 844
Y, X = np.mgrid[0:H, 0:W]
INK = '#120f22'
PAPER = '#fffdde'
GOLD = '#ffc053'
PLATES = [
    ('QiShaHongGuang', 'ShaKengGu', 'ShaNianGu', '#ff3d42', '#41153a'),
    ('GangRouFengKui', 'XuanFengGu', 'FengLiGu', '#8cf9da', '#183854'),
    ('ImmortalGhostHand', 'GuiBuJue', 'QiYunGu', '#d68cff', '#341255'),
    ('TunShiTianDi', 'ShaKengGu', 'LingTuGu', '#ff8b39', '#5f1737'),
    ('TianGuangLunZhuan', 'GuangHongGu', 'HengGu', '#8afcea', '#154864'),
    ('JinDingNiuMao', 'JinLvYiGu', 'JinZhenGu', '#ffb12a', '#852442'),
    ('XueYunJinDao', 'ChaYunGu', 'DuanYunGu', '#ffae22', '#631956'),
    ('DaErHuaXiao', 'DaGu', 'XiaoGu', '#829aff', '#41257d'),
    ('GuMuQiuLong', 'QingTengGu', 'FengLiGu', '#aeed49', '#22544b'),
    ('TianJiangSanShan', 'PanShiGu', 'LingTuGu', '#ff8042', '#553045'),
    ('HuiXuanLongYa', 'GuYiGu', 'ShanFengGu', '#96e9e9', '#203466'),
    ('JuLunGuang', 'BaoYueGuangWangGu', 'GuangHongGu', '#ffe851', '#573365'),
]


@lru_cache(maxsize=40)
def src(name):
    return Image.open(ART/(name+'.png')).convert('RGB')


def rgb(a):
    return Image.fromarray(np.clip(a, 0, 255).astype('uint8'))


def color(s):
    return ImageColor.getrgb(s) if isinstance(s, str) else s


def mix(a,b,t):
    return tuple(round(x+(y-x)*t) for x,y in zip(color(a), color(b)))


def radial(x,y,r,a): return x+cos(a)*r, y+sin(a)*r


def basis(x,y,a,scale=1):
    u=scale*cos(a); v=scale*sin(a)
    return lambda i,j: (x+i*u-j*v,y+i*v+j*u)


def curve(a,b,c,d,n=47):
    return [tuple(x*(1-t)**3+3*y*t*(1-t)**2+3*z*t*t*(1-t)+w*t**3
                  for x,y,z,w in zip(a,b,c,d)) for t in np.linspace(0,1,n)]


def oval(x,y,w,h,angle=0,a=0,b=tau):
    p=basis(x,y,angle)
    return [p(w*cos(t),h*sin(t)) for t in np.linspace(a,b,120)]


def coords(ps): return [(round(x*TWO),round(y*TWO)) for x,y in ps]


def stroke(ps,col,w=1):
    draw.line(coords(ps),fill=col,width=max(1,round(w*TWO)),joint='curve')


def poly(ps,col,edge=None,w=2):
    draw.polygon(coords(ps),fill=col)
    if edge: stroke(ps+[ps[0]],edge,w)


def brush(path,tint,width,tip=.5):
    # Vary pressure and split a few dry bristles out of the trailing edge.
    n=len(path)-1; left=[]; right=[]
    for i,(x,y) in enumerate(path):
        a,b=path[max(0,i-1)];c,d=path[min(n,i+1)]
        angle=atan2(d-b,c-a)+pi/2
        size=width*(abs(sin(pi*i/n))**tip)*.5
        left.append(radial(x,y,size*rng.uniform(.85,1.12),angle))
        right.append(radial(x,y,-size*rng.uniform(.85,1.08),angle))
    poly(left+right[::-1],tint)
    if width>15: stroke(left[4:n//2],mix(tint,PAPER,.35),1.6)


def flash(x,y,r,angle=0,tint=PAPER):
    p=basis(x,y,angle)
    poly([p(r*cos(j*pi/4)*(.10 if j%2 else 1), r*sin(j*pi/4)*(.11 if j%2 else .54)) for j in range(8)],tint)
    if r>24:
        poly(oval(x,y,r*.09,r*.09),PAPER)
        for q in [-1,1]: stroke([p(0,0),p(q*r*1.15,0)],PAPER,.8)


def comet(path,col,w):
    brush(path,mix(col,INK,.45),w*1.23)
    brush(path,col,w)
    brush(path,mix(col,PAPER,.66),w*.36)
    brush(path,PAPER,w*.14)


def cut(name,vertices,center,size,angle=0,tones=None,feather=1):
    art=src(name)
    mask=Image.new('L',art.size);ImageDraw.Draw(mask).polygon(vertices,255)
    if tones: art=ImageOps.colorize(art.convert('L'),tones[0],tones[2],tones[1],midpoint=102)
    art=art.copy();art.putalpha(mask.filter(ImageFilter.GaussianBlur(feather)))
    art=art.crop(mask.getbbox()).resize(tuple(int(a*TWO) for a in size),Image.Resampling.LANCZOS)
    if angle:art=art.rotate(angle,Image.Resampling.BICUBIC,expand=True)
    canvas.paste(art,(round(center[0]*TWO-art.width/2),round(center[1]*TWO-art.height/2)),art)


def noise(x,y):
    return np.asarray(Image.fromarray(gen.standard_normal((y,x)).astype('float32')).resize((W,H),Image.Resampling.BICUBIC))


def backdrop(index):
    global canvas, draw, gen, rng, accent, shade, haze
    name,a,b,accent,shade=PLATES[index]
    rng=random.Random(3463+index);gen=np.random.default_rng(index+217)
    haze=noise(7,10)+noise(21,26)*.51+noise(46,60)*.26+noise(160,188)*.1
    dx=X-300;dy=Y-389;rad=np.hypot(dx,dy);ang=np.arctan2(dy,dx)
    # Project cropped paint samples along torn cloud banks, without the source focal point.
    turn=[.3,-.79,.84,-1,.74,.12,-.45,.64,-.7,.06,-.66,.83][index]
    phi=ang+turn*rad/173+.037*haze+index*1.31
    u=(249+np.cos(phi)*(.33*rad+148)+haze*7)
    v=(184+np.sin(phi)*(.22*rad+99)+haze*11)
    def reflect(z,w):return (w-np.abs(z%(w*2)-w)).astype(int)
    base=np.asarray(src(a),float)[reflect(v,379),reflect(u,499)]
    other=np.asarray(src(b),float)[reflect(Y*.86+haze*12,379),reflect(X*.77+dy*.52,499)]
    shade_value=np.mean(base*.69+other*.31,axis=2)
    lum=rgb(shade_value*1.34+7*haze-42)
    image=ImageOps.colorize(lum,INK,mix(accent,PAPER,.45),shade,midpoint=83)
    halo=np.exp(-(rad/215)**2)[:,:,None]
    base=np.asarray(image,float)*.76+base*.23+halo*np.array(color(accent))*.32
    canvas=rgb(base).resize((W*TWO,H*TWO),Image.Resampling.BICUBIC)
    draw=ImageDraw.Draw(canvas)
    for _ in range(31):
        t=rng.uniform(-pi,pi);r=rng.uniform(184,471)
        path=[radial(300,392,r*(1+.25*u),t+u*turn) for u in np.linspace(0,rng.uniform(.25,1.22),55)]
        brush(path,rng.choice([INK,shade,mix(shade,accent,.39)]),rng.uniform(3,19))


def finish(index):
    # Introduce broken brush edges and pigment variation across the combined silhouette.
    for _ in range(144):
        x,y=rng.randrange(600),rng.randrange(844);size=rng.uniform(2,16)
        if hypot(x-300,y-388)<175: continue
        p=basis(x,y,atan2(y-388,x-300)+rng.uniform(-.54,.54),size)
        poly([p(0,.18),p(1,0),p(-.35,-.2),p(-.5,.08)],rng.choice([accent,GOLD,INK,shade,PAPER]))
    for _ in range(18):
        x,y=radial(300,395,rng.uniform(210,380),rng.random()*tau)
        flash(x,y,rng.uniform(4,13),rng.uniform(-.42,.38),rng.choice([PAPER,accent]))
    base=np.asarray(canvas.resize((W,H),Image.Resampling.LANCZOS),float)
    scale=.78+np.hypot(X-300,Y-398)/350
    dx=noise(47,69)*.76+noise(149,188)*.4+noise(253,300)*.14
    dy=noise(47,69)*.76+noise(149,188)*.4+noise(253,300)*.14
    warped=base[np.round(Y+dy*scale).clip(0,H-1).astype(int),np.round(X+dx*scale).clip(0,W-1).astype(int)]
    base=.69*warped+.31*base
    bloom=rgb((base-154)*1.6)
    for r,k in [(4,.29),(24,.63)]:base+=np.asarray(bloom.filter(ImageFilter.GaussianBlur(r)))*k
    shade_map=np.hypot((X-300)/340,(Y-372)/448)
    base*=np.clip(1.11-.35*shade_map**2,.4,1)[:,:,None]
    base+=(haze*3+noise(90,120)*4+gen.standard_normal((H,W))*3.3)[:,:,None]
    rgb(base).convert('RGBA').save(ART/(PLATES[index][0]+'.png'))


def seven_rays():
    # Seven differently coloured ribbons converge into one searing point.
    palette=['#ed2840','#fd6921','#ffc52a','#47e593','#3fdfe9','#3771ff','#b873ff']
    for j,col in enumerate(palette):
        start=(473-j*121, -110+36*j)
        path=curve(start,(26-61*j,215+57*j),(145+34*j,492+30*j),(474,376))
        comet(path,col,43-2*j)
        for _ in range(4):
            delta=rng.uniform(-38,38)
            brush([(x+delta*(1-i/46),y+delta*.48) for i,(x,y) in enumerate(path)],col,2)
        x,y=path[32];flash(x,y,15,j*.2)
    for j in range(7):
        a=-1.49+j*.45
        brush([(474,376),radial(474,376,50,a+.22),radial(474,376,220,a)],palette[j],17)
    flash(474,376,120,-.65)
    for j in range(4):
        brush(curve((465,403),(395,600+j*14),(25,624+j*27),(64,920)),palette[j],12-2*j)


def gale():
    for j,(x,y,s,tilt) in enumerate([(92,245,.53,-.5),(388,164,.55,.37),(153,576,.52,-.49),(465,311,.69,.39),(513,506,.54,.37),(260,381,1.13,-.19)]):
        p=basis(x,y,tilt,s)
        c=['#72eac1','#61baff'][j%2];deep=mix(INK,c,.44)
        for i in range(7):
            path=curve(p(-95+i*26,22),p(-120+i*36,110),p(158-i*41,172+i*16),p(225-i*32,272+i*24))
            brush(path,[deep,c,INK][i%3],s*27)
        for sign in [-1,1]:
            poly([p(0,-68),p(sign*55,-58),p(sign*126,-108),p(sign*89,-34),p(sign*109,-14),p(sign*57,66),p(0,100)],deep,INK,4*s)
            poly([p(0,-68),p(sign*49,-53),p(sign*125,-107),p(sign*71,-30),p(sign*90,-42),p(sign*61,1),p(sign*72,8),p(sign*32,29),p(0,7)],c)
            poly([p(sign*14,-9),p(sign*73,-28),p(sign*40,13),p(sign*13,14)],INK)
            poly([p(sign*18,2),p(sign*59,-18),p(sign*37,8),p(sign*23,10)],PAPER)
            brush(curve(p(sign*25,-27),p(sign*21,-84),p(sign*92,-79),p(sign*66,-171)),c,18*s)
            stroke([p(sign*25,29),p(sign*51,20),p(sign*33,51),p(0,91)],c,4*s)
        poly([p(-28,34),p(-9,17),p(7,20),p(24,33),p(0,84)],INK)
        flash(*p(0,-33),17*s,.4)
        brush(curve(p(0,56),p(-20,118),p(97,122),p(143,181)),mix(c,PAPER,.7),9*s)


def ghost():
    # Reach out of the rift into a second aperture and withdraw a glowing insect.
    for i in range(4):
        brush(oval(410,424,196+i*8,121+i*6,-.88,.23,5.3),[accent,shade,GOLD,INK][i],6+i*2)
    for j in range(6):
        brush(curve((-30,725+j*21),(160,533),(20,300),(217+j*34,105-j*29)),mix(shade,accent,.14*j),26)
    cut('DaDaoGuiShou',[(0,185),(103,145),(218,33),(243,34),(254,13),(350,29),(362,65),(379,83),(389,122),(367,146),(324,113),(261,133),(343,112),(376,143),(371,188),(318,146),(251,192),(244,213),(299,209),(322,198),(340,204),(292,258),(255,270),(210,277),(117,278),(0,333)],(188,376),(580,475),-17,feather=2.5)
    cut('LvYaoGu',[(125,91),(189,126),(248,78),(290,120),(371,56),(329,160),(375,205),(303,210),(290,291),(253,238),(208,285),(193,215),(106,224),(173,184)],(405,441),(133,118),22,('#0e101c','#db8630','#fffabf'))
    flash(399,427,42,-1.15)
    for i in range(6):
        brush(curve((433+i*7,497),(497,730),(173,673),(329-i*47,909)),mix(accent,GOLD,i/6),9)


def swallow():
    for i in range(37):
        t=i*tau/37
        brush([radial(297,408,(268+18*sin(t*3))*u,t+2.4*(1-u)) for u in np.linspace(1.8,.13,90)],rng.choice([shade,INK,accent,GOLD]),rng.uniform(3,32))
    poly(oval(300,399,202,183,-.6),INK,accent,6)
    for j in range(4):
        brush(oval(301,400,160-13*j,140-15*j,-.6,j*1.84,j*1.84+4.7),mix(shade,INK,j*.16),17)
    for j in range(32):
        t=j*tau/32;q=basis(300+193*cos(t),399+182*sin(t),t+pi)
        h=rng.uniform(32,67)*(1.65 if j in [6,11,21,26] else 1)
        poly([q(-11,-20),q(20,-13),q(h,-17),q(27,9),q(-2,18)],'#aa4938',INK,2.6)
        poly([q(-7,-17),q(h,-17),q(29,-7),q(6,6)],'#ffda8b')
        stroke([q(0,-16),q(h,-17)],PAPER,2)
    cut('LingTuGu',[(30,176),(106,149),(134,84),(188,108),(241,2),(309,97),(352,83),(393,126),(455,141),(385,232),(279,300),(167,284)],(294,389),(162,135),-23,feather=1)
    for j in range(5):
        brush(oval(298,389,114+j*7,55+j*7,.32,-.18+j*.33,2.8+j*.33),mix(GOLD,PAPER,j*.21),4)
    flash(262,393,34,-.31)


def heaven():
    for i in range(7):
        theta=i*tau/7
        p=basis(293,381,theta)
        path=curve(p(48,-11),p(160,-174),p(302,-132),p(272,91))
        comet(path,['#4cf6df','#ecffdb','#44b8ff'][i%3],26)
        brush(curve(p(241,67),p(153,9),p(181,-13),p(87,0)),GOLD,12)
        poly([p(155,-5),p(175,-20),p(208,0),p(175,20)],shade,GOLD,3)
        flash(*p(179,-1),20,theta)
    for r in [92,111,129,211]:
        stroke(oval(293,381,r,r),mix(accent,PAPER,.4),2)
    cut('LvYaoGu',[(125,91),(189,126),(248,78),(290,120),(371,56),(329,160),(375,205),(303,210),(290,291),(253,238),(208,285),(193,215),(106,224),(173,184)],(293,388),(171,173),-18,('#142233','#278e92','#fffdb4'))
    for s in [-1,1]:
        brush(curve((286,369+s*53),(224+75*s,372+s*231),(426-111*s,329+s*313),(300+s*75,350+s*530)),PAPER,17)
    flash(291,373,60,-.48)


def rain():
    for i in range(3):
        brush(oval(335,210,304-i*39,102-i*9,-.28),mix(GOLD,shade,.22*i),29)
    for i in range(146):
        x=rng.uniform(-30,681); y=rng.uniform(90,463); length=rng.uniform(75,394)
        a=2.03+(x-300)*-.0016
        p=basis(x,y,a)
        w=rng.uniform(.8,5.6)
        poly([p(0,0),p(length*.77,-w),p(length,0),p(length*.82,w)],rng.choice([GOLD,accent,shade,PAPER]))
        if i%3==0: flash(*p(length*.82,0),rng.uniform(7,20),a)
    for i in range(7):
        p=basis(337,205,1.06+i*.16);h=356+rng.uniform(-31,103)
        poly([p(-30,0),p(217,-11),p(h,0),p(217,13)],'#b0571c',INK,3)
        poly([p(0,0),p(217,-11),p(h,0),p(213,3)],PAPER)
        stroke([p(135,0),p(h,0)],GOLD,3)
    for i in range(3):
        brush(oval(337,205,131+i*34,48+i*10,-.24),[accent,PAPER,GOLD][i],8)
    flash(337,206,105,-.26)


def knife():
    for k in range(12):
        side=(-1)**k
        x,y=291+side*rng.randrange(20,74),422+rng.randrange(-54,54)
        path=curve((x,y),(300+side*202,271),(300+side*215,660),(300+side*364,395))
        brush(path,['#f13867','#ae7df7','#4fd8ff'][k%3],rng.uniform(3,13))
    for i in range(3):
        x,y,s,t=[(188,221,.23,-1.12),(241,295,.53,-.93),(316,436,1.1,-.83)][i]
        p=basis(x,y,t,s)
        poly([p(-225,20),p(-91,20),p(-61,42),p(93,10),p(216,-92),p(120,-45),p(-98,-49),p(-121,-8),p(-220,-8)],'#c36721',INK,4)
        poly([p(-103,-31),p(78,-25),p(216,-92),p(97,12),p(-84,34)],'#ffcf43')
        poly([p(-92,29),p(66,-9),p(216,-92),p(93,10),p(-73,37)],PAPER)
        poly([p(-98,-26),p(44,-13),p(-72,5)],'#983821')
        for j in range(9):stroke([p(-210+j*11,-9),p(-202+j*11,20)],GOLD,4*s)
        poly([p(-99,-79),p(-72,-30),p(-81,29),p(-54,74),p(-111,41),p(-123,0)],GOLD,INK,4)
        poly([p(-117,-35),p(-77,2),p(-96,24),p(-132,2)],'#ad0b45',PAPER,2)
        flash(*p(-102,-3),21*s,t)
    comet(curve((39,772),(513,512),(528,282),(576,-26)),GOLD,16)
    flash(339,415,73,-1.02)


def shrink():
    center=(389,472)
    for j in range(4):
        x,y,s,t=[(172,234,1.18,-.35),(283,348,.7,.15),(343,428,.33,.58),(389,472,.145,.97)][j]
        p=basis(x,y,t,s)
        for i in range(6):
            a=i*tau/6
            pt=p(129*cos(a),123*sin(a))
            stroke([pt,center],mix(shade,accent,.66),1.9)
        poly([p(0,-108),p(133,-38),p(118,68),p(0,130),p(-121,57),p(-126,-46)],'#141e49',INK,4)
        poly([p(0,-108),p(133,-38),p(4,21),p(-126,-46)],'#79b9ff',PAPER,2)
        poly([p(4,21),p(133,-38),p(118,68),p(0,130)],'#554faa',accent,3)
        poly([p(-126,-46),p(-79,48),p(0,130),p(-121,57)],'#374799')
        for k in range(3):
            r=21+23*k;stroke([p(-r,-46),p(0,-46+r*.47),p(r,-46),p(0,-46-r*.47),p(-r,-46)],'#eefcff',2*s)
        stroke([p(4,21),p(0,130)],PAPER,2)
    for s in [-1,1]:
        for j in range(5):
            p=basis(389,472,.63+pi*j/5+(pi if s==1 else 0))
            brush(curve(p(239,98),p(149,32),p(106,0),p(41,0)),accent,6)
            poly([p(34,0),p(68,-14),p(62,0),p(68,14)],PAPER)
    flash(389,472,52,-.61)


def cage():
    cut('ShanQiuJuKuiGu',[(49,275),(116,93),(161,84),(195,33),(251,6),(301,56),(317,112),(372,91),(483,147),(486,252),(391,312),(155,344)],(292,403),(396,355),-12,('#0d1425','#637981','#f9fff1'),6)
    for j in [-3,-2,2,3,-1,1]:
        s=1 if j>0 else -1
        path=curve((257+31*j,724),(300+j*138,499),(300+103*j,232),(312+10*j,119))
        brush(path,INK,71)
        brush(path,'#563026',54)
        for k in range(8):
            dx=rng.uniform(-25,26)
            brush([(x+dx+7*sin(i*.44+k*.5),y) for i,(x,y) in enumerate(path)],rng.choice(['#311c24','#98522e','#bf8b4d','#7f4a2d']),rng.uniform(3,9))
        stroke([(x-s*24,y) for x,y in path[7:40]],'#c1d84b',2)
        for i in [10,21,31,37]:
            x,y=path[i];p=basis(x,y,rng.random()*tau)
            for t in [1,-1]:
                poly([p(0,0),p(0,25*t),p(47,40*t),p(26,9*t)],rng.choice(['#4aa153','#1c683e']),INK,2)
                stroke([p(0,0),p(47,40*t)],accent,2)
    for k in [0,1,2]:
        path=curve((-80,470+k*75),(-50,688),(440,635-k*8),(670,274+k*85))
        brush(path,INK,29);brush(path,'#587429',20);brush(path,accent,4)
    for j in range(5):
        brush(curve((300,207),(305+j*8,147),(87+j*77,105),(32+j*123,-50)),INK,28)


def mountains():
    for x,y,s in [(124,282,.78),(474,251,.71),(284,436,1.27)]:
        for j in range(18):
            v=rng.uniform(-109,101)*s
            brush([(x+v+39,y-337),(x+v+14,y-145),(x+v,y+39)],rng.choice([GOLD,shade,'#ce4931',PAPER]),rng.uniform(1,16)*s)
        p=basis(x,y,0,s)
        peaks=[(-151,36),(-118,-4),(-91,-84),(-55,-49),(-13,-143),(37,-65),(59,-80),(107,12),(140,32),(72,67),(30,52),(-63,76)]
        poly([p(*pt) for pt in peaks],'#622f33',INK,6)
        for u,v in [(-91,-84),(-13,-143),(59,-80)]:
            poly([p(u,v),p(u+45,v+88),p(u+69,40),p(u+19,21),p(u-8,59)],'#2a1c32')
            poly([p(u,v),p(u-46,v+90),p(u-8,v+46),p(u-19,v+90)],'#f28435')
            stroke([p(u-19,v+37),p(u,v),p(u+21,v+38)],'#fff591',3)
            for k in range(9):
                l=rng.randrange(15,98);m=rng.randrange(1,38)
                brush([p(u+m*.38,v+l),p(u+m*.5,v+l+14),p(u+m*.6,v+l+35)],rng.choice(['#693437','#925343','#322238']),rng.uniform(2,8))
        for j in range(4):
            brush(oval(x,y+45*s,(152+j*16)*s,(28+j*7)*s,-.13,0,pi),[accent,GOLD,PAPER,shade][j],12*s)
        for j in range(19):
            t=rng.uniform(.04,pi-.04);xx,yy=radial(x,y+40*s,rng.uniform(89,212)*s,t)
            q=basis(xx,yy,t,rng.uniform(.33,1.27)*s)
            poly([q(-21,0),q(-4,-8),q(12,0),q(-9,9)],INK,GOLD,1)
        flash(*p(10,78),53*s,-.13)


def fang():
    cut('JinLongGu',[(81,158),(53,54),(133,88),(108,6),(179,53),(158,1),(231,51),(311,41),(366,4),(358,58),(435,8),(382,105),(411,84),(360,170),(292,260),(182,247),(117,218)],(293,321),(331,233),-18,('#120e23','#5275ab','#fbffee'),3)
    for j in range(8):
        t=tau*j/8+.19; x,y=radial(294,387,205+61*sin(t),t)
        s=.88+.31*sin(t)
        brush(oval(294,387,210+54*sin(t),210+54*sin(t),0,t-.8,t+.09),'#42adb9',17*s)
        p=basis(x,y,t+1.12,s)
        ps=curve(p(-42,-33),p(8,-38),p(68,-4),p(86,50))+curve(p(86,50),p(33,7),p(11,20),p(-32,27))
        poly(ps,'#756080',INK,4*s)
        poly(curve(p(-42,-31),p(8,-35),p(68,-4),p(86,50))+curve(p(86,50),p(19,-9),p(0,23),p(-32,13)),'#dbb886')
        stroke(curve(p(-39,-27),p(8,-34),p(68,-6),p(86,50)),PAPER,4*s)
        stroke([p(-33,-22),p(-14,-2),p(-24,6),p(-9,8)],'#806159',2*s)
        if j%2: flash(*p(86,50),23,t)


def wheel():
    x,y=302,386
    for j in range(24):
        t=j*tau/24
        p=basis(x,y,t)
        poly([p(154,-39),p(201,-49),p(259,57),p(196,19),p(157,44)],'#dd6131',INK,4)
        poly([p(163,-31),p(196,-47),p(259,57),p(205,5)],PAPER)
        stroke([p(172,-26),p(210,6),p(259,57)],accent,5)
    poly(oval(x,y,176,176),'#2b1b46',accent,8)
    for i in range(8):
        t=i*tau/8
        p=basis(x,y,t)
        comet(curve(p(39,-25),p(120,-69),p(144,-21),p(157,56)),[GOLD,'#95baff'][i%2],29)
        flash(*p(163,0),17,t)
    for r in [62,83,150,187]:stroke(oval(x,y,r,r),PAPER,2)
    poly(oval(x,y,57,57),GOLD,PAPER,5)
    flash(x,y,102,-.54)
    comet(curve((-24,696),(244,647),(529,361),(615,40)),'#ff8836',32)
    flash(464,313,59,-.87)


def scroll(i):
    # Diagonal silk scroll, coloured cord and individual carved wax-seal emblem.
    global draw,TWO
    TWO=5
    icon=Image.new('RGBA',(128*TWO,128*TWO));draw=ImageDraw.Draw(icon)
    dark='#231529';base=mix(accent,'#602031',.61)
    poly([(27,20),(99,20),(97,106),(26,106)],'#a35b39',dark,4)
    poly([(32,21),(93,21),(90,106),(31,106)],'#f4bd73')
    poly([(38,21),(87,21),(85,106),(36,106)],'#ffe7a1')
    for y in [33,39,45,51,73,79,85,91]:
        stroke([(41,y),(48+y%9,y),(52+y%9,y-1),(81,y-1)],'#b97c49',1.3)
    for y in [20,104]:
        poly([(14,y-4),(111,y-4),(111,y+4),(14,y+4)],'#84482d',dark,3)
        for x in [14,109]:
            poly([(x-4,y-6),(x+4,y-6),(x+4,y+6),(x-4,y+6)],GOLD,dark,2)
        poly([(22,y-8),(103,y-8),(103,y+9),(22,y+9)],base,dark,3)
        poly([(25,y-7),(100,y-7),(100,y+1),(25,y+1)],accent)
        for x in [29,93]:stroke([(x,y-8),(x,y+8)],GOLD,4)
        stroke([(35,y-5),(85,y-5)],PAPER,1.9)
    for side in [-1,1]:
        p=basis(63+side*12,70,-.58*side)
        poly([p(-8,0),p(7,0),p(10,35),p(0,28),p(-6,40)],base,dark,2)
    stroke([(26,60),(97,60)],dark,11);stroke([(26,60),(97,60)],base,7)
    stroke([(26,59),(97,59)],accent,2)
    x=63;y=61
    poly(oval(x,y,24,24),GOLD,dark,3);poly(oval(x,y,20,20),base,dark,2)
    poly(oval(x,y,17,17),mix(INK,shade,.75),accent,1.4)
    if i in [0,5,9]:
        for j in [-1,0,1]:
            p=basis(x+j*8,y,-.33 if i!=9 else 0)
            l=14-abs(j)*5
            if i==9:poly([p(-7,8),p(0,-l),p(7,8)],accent,PAPER,1)
            else:poly([p(-3,-l),p(3,-l),p(0,l)],PAPER)
    elif i==1:
        stroke([radial(x,y,t*1.22,t) for t in np.linspace(0,11,90)],PAPER,3)
    elif i==2:
        poly(oval(x,y+2,8,9),accent)
        for j in range(5):stroke([(x-6+j*3,y),(x-11+j*5,y-9-4*sin(j*.72))],PAPER,2.7)
    elif i in [3,4,11]:
        for k in range(8):
            p=basis(x,y,pi*k/4)
            poly([p(8,-4),p(8,4),p(3,2)] if i==3 else [p(7,-4),p(14,4),p(7,4)],PAPER)
        stroke(oval(x,y,11 if i==3 else 8,11 if i==3 else 8),accent,2.6)
        if i==4:flash(x,y,8)
        if i==11:poly(oval(x,y,5,5),GOLD)
    elif i in [6,10]:
        poly([(52,67),(60,57),(75,51),(66,62),(55,71)],PAPER,accent,1)
        if i==6:stroke([(51,61),(61,72)],accent,3)
        else:stroke([(60,72),(71,63)],accent,3)
    elif i==7:
        for r in [5,12]:stroke(oval(x,y,r,r),PAPER,2)
    else:
        stroke([(63,74),(63,60)],GOLD,3)
        for j in [-1,1]:poly([(63,64),(63+j*12,59),(63+j*11,51),(63+j*4,55)],accent)
    icon=icon.rotate(22,Image.Resampling.BICUBIC,expand=True)
    icon=ImageOps.contain(icon.crop(icon.getbbox()),(116,116),Image.Resampling.LANCZOS)
    margin_x, margin_y = 128-icon.width, 128-icon.height
    icon=ImageOps.expand(icon,border=(margin_x//2,margin_y//2,(margin_x+1)//2,(margin_y+1)//2))
    name='Recipe'+PLATES[i][0]+'.png'
    icon.save(RELIC/name)
    silhouette=Image.new('RGBA',icon.size,'white');silhouette.putalpha(icon.getchannel('A'))
    silhouette.save(RELIC/'outline'/name)
    TWO=2


if __name__=='__main__':
    painters=[seven_rays,gale,ghost,swallow,heaven,rain,knife,shrink,cage,mountains,fang,wheel]
    for i,paint in enumerate(painters):
        if sys.argv[1:] and PLATES[i][0] not in sys.argv[1:]:continue
        backdrop(i);paint();finish(i);scroll(i)
        print(PLATES[i][0],flush=True)
