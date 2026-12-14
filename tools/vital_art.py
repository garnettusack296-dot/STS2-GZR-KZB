"""Eleven Vital Gu paintings. Run with the project's Pillow and numpy.

The backdrop brush texture comes from strips of the existing v0.4 paintings;
the subjects, silhouettes, strokes and light paths below are drawn afresh.
Run without arguments to render the entire set, or pass specific class names.
"""
from pathlib import Path
from math import sin, cos, pi, tau, exp, atan2, hypot
import sys
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

OUT = Path(__file__).resolve().parents[1] / 'assets/images/cards'
PAINTINGS = [
    ('FengRenGu', 'LiangFengGu', '06313d 0b6f72 6cd99b'),
    ('GuangYuanGu', 'GuangHongGu', '1c1940 573675 e47a6e'),
    ('GuRouTuanYuanGu', 'GuYiGu', '152645 503754 c16a5e'),
    ('DianJinGu', 'JinZhenGu', '142538 61513c db7934'),
    ('GongPingGu', 'LingTuGu', '122739 32585a b98b4a'),
    ('TianYuanBaoHuangLian', 'DouShuaiHua', '101743 175587 43bcdc'),
    ('QiXiangJiuChong', 'JiuChong', '321738 7c3040 de7556'),
    ('DiLiGu', 'PanShiGu', '361e35 9a452e ff9741'),
    ('QieXiGu', 'DaoQuXianGu', '181444 562976 9455cc'),
    ('HongYunGu', 'ChaYunGu', '491838 9c2232 ef5b24'),
    ('XiWangGu', 'HuaBaoGu', '0b1741 154179 1386bd'),
]
S = 3
W,H = 500,380
INK='0d0b1d'; GOLD='f7a231'; IVORY='ffed9f'; WHITE='fffce2'
def rgb(c):return tuple(bytes.fromhex(c)) if isinstance(c,str) else c
def mix(a,b,t):return tuple(round(x+(y-x)*t) for x,y in zip(rgb(a),rgb(b)))
def pt(p):return tuple(round(v*S) for v in p)
def ray(p,r,t):return p[0]+r*cos(t),p[1]+r*sin(t)
def local(p,x,y,t):return p[0]+x*cos(t)-y*sin(t),p[1]+x*sin(t)+y*cos(t)
def arc(p,a,b,start=0,end=tau,t=0):
    return [local(p,a*cos(u),b*sin(u),t) for u in np.linspace(start,end,62)]
def curve(*ps):
    pts=np.array(ps,float);u=np.linspace(0,1,43)[:,None,None]
    while pts.shape[-2]>1:pts=pts[...,:-1,:]*(1-u)+pts[...,1:,:]*u
    return list(map(tuple,pts[:,0,:]))
def stroke(ps,c,w=1):d.line([pt(p) for p in ps],rgb(c),max(1,round(w*S)),joint='curve')
def poly(ps,c,e=None,w=1):
    d.polygon([pt(p) for p in ps],rgb(c))
    if e:stroke(ps+[ps[0]],e,w)
def oval(p,a,b,c,e=None,w=1,t=0):poly(arc(p,a,b,t=t),c,e,w)
def brush(ps,c,w,taper=.65,rough=.08):
    # Tapered dry-brush strokes, expressed as a pair of ragged opposing edges.
    pts=np.asarray(ps);dx,dy=np.gradient(pts,axis=0).T
    scale=w*.5*np.maximum(np.sin(np.linspace(0,pi,len(ps))),0)**taper/np.maximum(.01,np.hypot(dx,dy))
    normal=np.column_stack((-dy,dx))*scale[:,None]
    a,b=(pts+normal*side*gen.uniform(1-rough,1+rough,(len(ps),1)) for side in (1,-1))
    poly(list(a)+list(b[::-1]),c)
def swipe(c,w,*ps):brush(curve(*ps),c,w)
def spark(p,r,c=WHITE,t=0):
    poly([ray(p,r*(1 if i%4==0 else .64 if i%2==0 else .12),t+i*pi/4) for i in range(8)],c)
def glow(p,r,c,power=.64):
    global canvas,d
    layer=Image.new('RGB',canvas.size);ld=ImageDraw.Draw(layer)
    for j in range(65):
        k=1-j/65;ld.ellipse((pt((p[0]-r*k,p[1]-r*k)),pt((p[0]+r*k,p[1]+r*k))),mix('000000',c,min(1,power*exp(-5*k*k))))
    from PIL import ImageChops
    canvas=ImageChops.screen(canvas,layer);d=ImageDraw.Draw(canvas)
def gem(p,r,c,high=WHITE):
    oval(p,r*1.1,r*1.1,INK,GOLD,max(.8,r*.045))
    for j in range(22):
        f=j/22;oval((p[0]-.27*f*r,p[1]-.31*f*r),r*(1-f),r*(1-f),mix(INK,c,.3+.7*f))
    brush(arc(p,r*.83,r*.83,.05,1.69),c,r*.16)
    spark((p[0]-.35*r,p[1]-.4*r),r*.48,high,.28)
def leaf(p,q,w,colors,bend=0):
    t=atan2(q[1]-p[1],q[0]-p[0]);l=hypot(q[0]-p[0]);at=lambda x,y:local(p,x*l,(y+bend)*w,t)
    left=curve(p,at(.22,-.65),at(.51,-.57),q);right=curve(p,at(.51,.66),at(.72,.32),q)
    vein=curve(p,at(.41,.08),at(.7,-.08),q)
    dark,mid,hi=colors.split();poly(left+right[::-1],dark,INK,min(4,w*.08))
    poly(left+vein[::-1],mid);brush(left,hi,w*.087)
    brush(vein,hi,w*.045)
    for j in range(4):
        u=7+6*j;v=17+6*j
        swipe(mix(mid,hi,.33),w*.039,vein[u],at((u+4)/42,-.2),left[v])
        swipe(mid,w*.037,vein[u],at((u+4)/42,.18),right[v])
def magic(ps,c,w):
    brush(ps,mix(c,INK,.34),w*1.55);brush(ps,c,w);brush(ps,IVORY,w*.44);brush(ps,WHITE,w*.15)
    for i in range(10):
        p=rng.choice(ps);spark(ray(p,rand(2,w*2),rand(0,tau)),rand(1,5),rng.choice([c,IVORY]),rand(-.5,.5))
def start(i,source,palette):
    global rng,rand,gen,canvas,d,base,mid,hot
    rng=random.Random(867+i);rand=rng.uniform;gen=np.random.default_rng(i+927)
    base,mid,hot=palette.split()
    # Whirlpool of coarse brushwork sampled from a narrow outer strip only.
    src=np.array(Image.open(OUT/(source+'.png')).convert('L'))
    y,x=np.mgrid[-190:190,-250:250];r=np.hypot(x,y);a=np.arctan2(y,x)
    sx=(np.sin(a*2.0+r*.005+i)*238+250).astype(int)
    sy=(np.cos(a+1.6*r*.013)*40+42).astype(int)
    v=src[sy,sx]/255*.55+.56*np.exp(-(r/172)**2)
    v*=.72+.28*np.cos(a+i*.34)**2
    canvas=ImageOps.colorize(Image.fromarray((v*255).clip(0,255).astype('uint8')),'#070916','#'+hot,'#'+base,midpoint=98).resize((W*S,H*S),Image.Resampling.BICUBIC)
    d=ImageDraw.Draw(canvas)
    for _ in range(20):
        t=rand(-pi,pi);r=rand(124,352);end=t+rand(.42,2.22)
        ps=arc((250,190),r,r*.68,t,end,i*.44)
        brush(ps,rng.choice([base,mid,mix(base,INK,.6)]),rand(4,31),.75,.21)
        brush(ps[15:],rng.choice([hot,mid,INK]),rand(.4,1.8))
    for _ in range(166):
        p=(rand(0,500),rand(0,380));s=rand(.8,5)
        if rng.random()<.12:spark(p,s*1.24,IVORY,rand(0,.7))
        else:poly([ray(p,s*.4,rand(0,tau)),ray(p,s,rand(0,tau)),ray(p,s,rand(0,tau))],rng.choice([mid,hot,IVORY]))
def finish(name):
    y,x=np.mgrid[0:H,0:W];noise=gen.normal(size=(H,W))
    def clouds(n):return np.asarray(Image.fromarray(gen.normal(size=(n,n)).astype('f')).resize((W,H),Image.Resampling.BICUBIC))
    def jitter():return np.round((clouds(52)*.69+clouds(135)*.38+clouds(240)*.18+noise*.11)*S).astype(int)
    raw=np.asarray(canvas);dx=jitter();dy=jitter()
    warped=np.mean([raw[(y*S+dy+j).clip(0,H*S-1),(x*S+dx+k).clip(0,W*S-1)] for j in range(S) for k in range(S)],axis=0)
    bloom=Image.fromarray((warped-170).clip(0,255).astype('uint8')).filter(ImageFilter.GaussianBlur(7))
    v=warped+np.asarray(bloom)*.62+(noise*3+clouds(74)*2.7+clouds(198)*2)[:,:,None]
    Image.fromarray(v.clip(0,255).astype('uint8')).convert('RGBA').save(OUT/(name+'.png'))

def wind():
    for k in range(8):
        brush(arc((245,198),233+k*7,101+k*4,.14,4.95,-.57),rng.choice(['1d9685','9cc349','5ec89d']),rand(1,7))
    for j in range(18):
        t=rand(-pi,pi);p=local((250,190),209*cos(t),128*sin(t),-.45)
        leaf(p,ray(p,rand(24,83),t-1.6),rand(9,24),'275339 86b646 f8df75',.25)
    tip=(472,28);tail=(18,330)
    top=curve(tail,(-19,118),(180,-35),tip);bottom=curve(tail,(170,186),(277,71),tip)
    poly(top+bottom[::-1],'126d65',INK,5)
    poly(top+curve(tip,(170,2),(107,197),tail),'47daa4')
    brush(top,'e7ffdd',14);brush(bottom,'64ea9c',4)
    for k in range(5):
        swipe('c8ffbf',rand(1,5),tail,(53+k*11,127),(208,26+k*6),tip)
    swipe('fafff2',13,tail,(130,69),(300,56),tip)
    for s in [1,-1]:leaf((146,158),(267+45*s,72-22*s),37,'013736 168773 b0f897',.28*s)
    gem((150,153),25,'41fbca');spark((132,129),31)
    for x,y,a in [(295,224,2.9),(395,113,2.5),(135,312,.36),(334,299,3.9)]:
        leaf((x,y),ray((x,y),85,a),31,'075037 7faa29 ffdb4f',.42)
    glow((151,158),101,'20f6ad',.4)

def light():
    for j in range(30):
        p=(236,178);t=rand(-pi,pi)
        poly([p,ray(p,366,t),ray(p,366,t+rand(.01,.08))],rng.choice([mid,hot,'8b5077']))
    glow((245,184),236,'ffd977')
    for s in (-1,1):
        for j in range(2):
            p=(242+s*34,169+j*24);q=(250+s*(170+j*40),48+j*124)
            leaf(p,q,78-j*14,'776591 f8ba70 fffac1',s*.38)
        for j in range(3):
            x=239+s*(52+9*j);y=213+j*13
            line=[(x,y),(x+s*53,y+31),(x+s*58,y+55)]
            stroke(line,INK,9);stroke(line,GOLD,2)
    p=(245,204);oval(p,91,92,INK,GOLD,3)
    for j in range(23):
        k=j/23;oval((245,204-12*k),85*(1-k),87*(1-k),mix('eca82e','fffddd',min(1,k*1.8)))
    for j in (-1,1):
        swipe('85402f',8,(245+j*77,167),(245+j*96,247),(245+j*21,275))
        swipe(INK,5,(238+j*17,115),(239+j*28,58),(245+j*59,39))
        gem((245+j*59,39),8,GOLD)
    oval((245,122),55,39,'391832',INK,5)
    brush(arc((245,124),51,35,3.22,5.93),GOLD,7)
    for s in (-1,1):gem((245+s*33,123),14,'f69b2f')
    for p in [(22,301),(414,302),(486,218),(81,134)]:
        t=atan2(p[1]-202,p[0]-245);brush(curve((245,202),p,ray(p,111,t)),IVORY,12);spark(p,17)
    spark((245,202),77,WHITE,-.22);glow((245,202),115,IVORY,.45)

def reunion():
    for i in range(6):
        brush(arc((250,190),196+i*6,137+i*5,i,4.3+i,-.42),rng.choice([hot,IVORY,'d65032']),rand(1,6))
    for side,palette in enumerate(['74223b e44a31 ffbd65','855a5b e8c598 fff8d4']):
        lo,body,hi=palette.split();offset=side*pi-.5
        for j in range(16):
            t=offset+j*.188;p=local((250,190),149*cos(t),108*sin(t),-.33);a=atan2(108*cos(t),-149*sin(t))-.33
            r=11+25*sin(j/15*1.94)
            for s in [-1,1]:
                q=local(p,-30,1.4*r*s,a);swipe(INK,6,p,local(p,-2,1.8*r*s,a),q)
            oval(p,r*.99,r,lo,INK,3,a)
            oval((p[0]-4,p[1]-5),r*.84,r*.8,body,t=a)
            brush(arc(p,r*.86,r*.86,3.51,5.87),hi,5)
            if j%3==1:gem(p,r*.31,hi)
        for s in [-1,1]:
            eye=local(p,4,s*19,a);gem(eye,9,hi)
            swipe(hi,3,eye,local(p,43,s*26,a),local(p,36,s*63,a))
    gem((250,190),32,'ffb43b');spark((250,190),34)
    for k in [-1,1]:magic(curve((250+k*139,190-k*75),(250+k*49,190+k*96),(250,190)),GOLD,7)
    glow((250,190),88,'ff9240')

def hand(theft):
    shadow,core,edge,gleam=('361643','71359c','be6ee2','ffceec') if theft else ('72302f','d9782f','ffc749','fff9b6')
    # Bent palm and individually jointed fingers. Thumb is below the index.
    def at(x,y):return (500-x if theft else x,y)
    palms=[(-30,247),(94,212),(154,139),(218,127),(244,182),(204,260),(98,298),(-28,375)]
    def fill(ps,c,e=None,w=1):poly([at(x,y) for x,y in ps],c,e,w)
    for j in range(17):
        a=rand(188,365);b=rand(116,257)
        swipe(rng.choice([core,shadow,edge]),rand(4,14),at(-20,a),at(68,a+81),at(212,b-40),at(323,b))
    fill(palms,shadow,INK,5)
    fill([(-10,258),(144,196),(193,150),(231,165),(177,226),(160,252),(89,256),(-15,320)],core)
    fill([(-16,251),(98,215),(157,138),(208,133),(167,166),(135,227)],edge)
    fill([(90,254),(135,199),(176,181),(172,212),(108,245)],shadow)
    def digit(ps,w):
        for i in range(3):
            a,b=ps[i:i+2];t=atan2(b[1]-a[1],b[0]-a[0]);r=w*(1-i*.18);v=r*(.08 if i==2 else .88)
            u1=ray(a,r,t-1.58);u2=ray(b,v,t-1.58);b1=ray(a,r,t+1.58);b2=ray(b,v,t+1.58)
            fill([u1,u2,b,b2,b1,a],shadow,INK,4)
            fill([u1,u2,b,a,b1],core)
            fill([u1,u2,b,ray(a,r*.53,t-1.3)],edge)
            stroke([at(*u1),at(*u2)],gleam,2.6)
            if i<2:stroke([at(*u2),at(*b)],shadow,2.6)
    if theft:
        fill([(104,181),(142,113),(187,115),(199,174),(131,206)],core,INK,3)
        fill([(104,181),(137,111),(149,115),(119,178)],edge)
        digit([(191,184),(240,136),(301,139),(343,180)],15)
        digit([(170,162),(238,93),(299,98),(348,142)],18)
        digit([(151,158),(204,77),(285,59),(346,97)],18)
        digit([(124,175),(154,99),(223,50),(278,38)],14)
        digit([(162,241),(247,250),(270,228),(321,219)],22)
    else:
        for i in range(3):digit([(137+i*27,176+i*8),(174+i*24,141+i*9),(204+i*21,173+i*10),(183+i*18,216+i*7)],16)
        digit([(161,148),(218,118),(270,107),(323,109)],18)
        digit([(166,232),(224,215),(238,176),(253,151)],19)
    gem(at(126,211),26,edge);glow(at(126,211),66,core)
    for j in range(13):
        x=rand(2,147);y=rand(257,335)
        swipe(rng.choice([core,edge,shadow]),rand(3,9),at(-20,y+16),at(x,y),at(x+rand(26,101),y-83))

def gild():
    for j in range(8):
        x=rand(287,518);y=rand(194,302)
        leaf((418,398),(x,y),rand(34,70),'184037 527c3b b2c967',rand(-.54,.6))
    hand(False)
    swipe(INK,16,(398,408),(439,240),(323,207),(328,113))
    swipe(GOLD,10,(398,408),(439,240),(323,207),(328,113))
    for p,q,w,t in [((399,315),(268,237),68,.22),((389,277),(490,184),53,.1),((351,215),(275,164),40,-.28),((349,192),(444,127),55,.28),((328,124),(381,35),44,.25)]:
        leaf(p,q,w,'8e3630 e28428 ffec79',t)
        spark(q,12,WHITE,.22)
    glow((324,105),106,GOLD,.89);spark((324,105),62,WHITE,.2)
    for k in range(24):
        t=rand(-pi,pi);r=rand(56,159);p=ray((324,105),r,t)
        brush(curve(ray((324,105),14,t),p),rng.choice([GOLD,IVORY]),rand(.8,3.4))

def steal():
    glow((154,189),168,'ff7733',.66);hand(True)
    for j in range(4):
        magic(curve((-24,305+j*8),(156,317),(34,134-j*6),(200,112),(247,185+j*5)),GOLD,rand(2,6))
    magic(curve((-22,303),(124,382),(69,91),(253,211)),GOLD,19)
    for j in range(5):
        brush(arc((204,170),63+j*6,35+j*4,j,j+3.5,-.51),rng.choice([IVORY,'ffc351','b971d5']),rand(1,6))
    gem((213,171),26,'ff9227');glow((212,168),103,GOLD,.8);spark((210,163),35)

def balance():
    for s in [-1,1]:
        for k in range(4):
            x=250+s*(123+36*k)
            poly([(x,323),(x,54),(x+22*s,65),(x+20*s,343)],'0b1520',mid,2)
            stroke([(x,323),(x,54)],hot,1)
        swipe(INK,30,(250+s*123,380),(250+s*235,34),(250+s*92,14),(250,-17))
    glow((250,181),245,'f8cc6b',.85)
    for k in range(3):
        poly([(136+27*k,361-18*k),(359-27*k,361-18*k),(347-27*k,343-18*k),(146+27*k,343-18*k)],'28635c',INK,4)
        stroke([(146+27*k,344-18*k),(347-27*k,344-18*k)],GOLD,3)
    for s in [-1,1]:
        poly([(250,85),(250+s*12,125),(250+s*20,278),(250+s*58,306),(250,309)],'2b6565' if s==1 else '55877a',INK,3)
        line=[(250,88),(250+s*177,67+16*s),(250+s*123,102+12*s),(250+s*24,111)]
        poly(line,'304b45',INK,4);stroke(line[:2],IVORY,4)
        x=250+s*158;y=242+16*s
        for direction in [-1,1]:
            a=(x,83+16*s);b=(x+direction*74,y)
            stroke([a,b],INK,5);stroke([a,b],GOLD,2)
        oval((x,y),78,16,'123940',GOLD,3)
        poly(arc((x,y),78,42,0,pi)+arc((x,y),78,14,pi,0),'2d6865',INK,3)
        brush(arc((x,y),79,15,0,pi),IVORY,6)
        gem((x,85+16*s),12,'39b6af');gem((x,y+31),10,GOLD)
        if s==-1:
            for j in range(8):
                t=pi+j*.44;leaf((x,y-12),ray((x,y-12),rand(45,70),t),30,'155742 4eac64 caf489',.17)
            for j in range(8):
                t=2*pi*j/8;leaf((x,y-39),ray((x,y-39),34,t),24,'9b2b38 e66551 ffa574',.16)
            gem((x,y-39),11,GOLD)
        else:
            oval((x,y-43),39,40,'ad8870',INK,3)
            oval((x-5,y-49),34,33,'f6d999');poly([(x-19,y-40),(x-18,y-5),(x+15,y-5),(x+21,y-42)],'e8bb87')
            for a in [-1,1]:oval((x+15*a,y-42),12,15,INK,t=a*.33)
            poly([(x,y-36),(x-6,y-20),(x+6,y-20)],INK)
            for j in range(5):stroke([(x-13+6*j,y-7),(x-13+6*j,y-14)],INK,2)
    poly([(250,18),(277,73),(250,120),(223,73)],'418e70',INK,4)
    gem((250,86),26,'48d1b1');gem((250,283),23,'49c6af');spark((250,25),22)

def lotus():
    for j in range(15):
        t=rand(0,tau);brush(arc((244,286),rand(135,316),rand(22,83),t,t+rand(1,3),-.12),rng.choice(['2a9fad','418dcd',IVORY]),rand(1,5))
    for s in [-1,1]:
        leaf((260,291),(250+s*272,247+s*12),79,'05294e 1a848b 8eeaca',s*.29)
        leaf((250,279),(250+s*175,332),40,'075562 199395 b6dc81',s*.33)
    glow((250,190),203,'46eaff',.6)
    for j in range(9):
        t=pi+.23+j*.34
        q=(250+206*cos(t),230+rand(144,178)*sin(t))
        leaf((250,282),q,89,'163376 418ad0 ccefff',.24*cos(t))
    for j in range(7):
        t=pi+.23+j*.443
        q=(250+161*cos(t),218+114*sin(t))
        leaf((250,266),q,82,'21539a 63c8f0 fffad7',-.27*cos(t))
    oval((251,193),79,27,'db6b23',IVORY,5)
    for j in range(25):
        p=(250+rand(-63,63),190+rand(-14,14));oval(p,6,5,IVORY,GOLD,2)
    for j in range(9):
        p=(250+rand(-69,69),189);x=rand(150,341)
        magic(curve(p,(x,152),(432-x,90),(x+rand(-61,62),rand(-53,75))),GOLD,rand(2,9))
    glow((250,163),115,'ffc22e',.83);spark((238,142),36)
    for s in [-1,1]:
        for j in range(3):
            leaf((250,285),(250+s*(196-54*j),204+19*j),68,'0d3295 3a9fe1 cdeefb',.25*s)
    leaf((250,290),(246,213),78,'123588 60ccf2 fffdec',0)
    spark((241,230),16)

def wine():
    glow((239,170),222,'dd6c45')
    # Seven separate perfume ribbons.
    for j,col in enumerate('f5604d fea32d f4de3d 74d151 34d1c7 4a8be9 c777da'.split()):
        x=120+j*39
        ps=curve((x,245),(x-104,125),(x+204-33*j,100),(x+75,71),(x*1.35-122,-40))
        brush(ps,mix(INK,col,.56),21);brush(ps,col,12);brush(ps,IVORY,2)
        spark(ps[31],8)
    oval((241,339),105,21,'6d334a',INK,5);oval((241,329),87,14,'f0c372',INK,4)
    poly(arc((239,208),173,119,0,pi),'593050',INK,6)
    for r,col in [(171,'e7953a'),(155,'8e4044'),(124,'eecb6c'),(110,'1d3842')]:
        poly(arc((239,209),r,r*.68,0,pi),col)
    oval((239,208),175,47,'683233',GOLD,7);oval((239,214),161,36,'e5a634',INK,3)
    for j in range(9):
        t=.28+j*.32;gem((239+149*cos(t),234+59*sin(t)),7,'ff7c46')
    for j in range(9):
        t=pi+.34+j*.34;p=(229+108*cos(t),210+51*sin(t)-.13*j*j*6);r=20+3.4*j
        oval(p,r,r,'b17c6c',INK,3);oval((p[0]-2,p[1]-5),r*.95,r*.87,'f3d19a')
        brush(arc(p,r*.84,r*.87,3.16,6.1),WHITE,9)
        if j in (2,4,6):oval(ray(p,r*.56,1.62),8,6,'bd6240',INK,2)
    for s in (-1,1):
        e=ray(p,26,1.4+s*.87);oval(e,7,10,INK);oval((e[0]-2,e[1]-4),2,3,WHITE)
        a=(p[0]+s*39,p[1]-59);swipe(INK,5,(p[0]+s*13,p[1]-33),(p[0]+s*15,p[1]-79),a);gem(a,7,GOLD)
    brush(arc((p[0]+5,p[1]+23),7,4,0,pi),INK,3)
    brush(arc((239,203),173,48,0,pi),IVORY,8)
    for j in range(12):
        p=rand(48,421),rand(190,253);oval(p,4,5,GOLD,IVORY,1)
    spark((126,241),21)

def earth():
    glow((252,181),219,'ff8f23',.86)
    for i in range(15):
        t=i*tau/15;p=(243+217*cos(t),268+106*sin(t));a=rand(13,27)
        q=(243+a*cos(t),268+a*.58*sin(t))
        swipe(GOLD,9,q,p,local(p,90,10,t))
    oval((250,278),278,88,'fdaa29')
    for j in range(3):
        for k in range(9):
            x=(k-1)*73+rand(-14,14);y=229+j*62+rand(-12,15)-abs(x-228)*.036
            if j==1 and abs(x-241)<42:continue
            if j==0 and abs(x-241)<83:continue
            a=rand(30,52);b=rand(27,49)
            ps=[(x+a*cos(t)*rand(.83,1.13),y+b*sin(t)*rand(.88,1.09)) for t in np.linspace(0,tau,7)[:-1]]
            poly(ps,'392136',INK,4);poly([ps[0],ps[-1],ps[-2],ps[3],(x,y+9)],'934331')
            poly([ps[2],ps[3],(x,y+9),ps[1]],'552240')
            stroke([ps[3],ps[-2],ps[-1]],GOLD,3)
            for i in range(5):stroke([(x-15+i*8,y-11),(x-5+i*8,y+1)],'c76a32',1.3)
    for ps in [[(244,277),(291,288),(289,308),(391,338),(364,351),(427,384)],[(239,280),(162,304),(156,319),(52,337),(27,396)],[(240,275),(266,312),(206,341),(233,389)]]:
        stroke(ps,'ff6820',15);stroke(ps,GOLD,9);stroke(ps,IVORY,4)
    for j in range(47):
        p=(rand(55,442),rand(92,244));r=rand(2,11)
        poly([ray(p,r,k*1.25) for k in range(5)],'512132',INK,1.5);stroke([ray(p,r,0),ray(p,r,1)],GOLD,2)
    for w,c in [(22,INK),(16,GOLD),(5,IVORY)]:swipe(c,w,(244,279),(280,180),(195,181),(251,68))
    for p,q,w,s in [((248,222),(397,106),75,.32),((235,158),(73,85),68,.24),((228,116),(303,35),49,-.1)]:
        leaf(p,q,w,'8b3b14 fab425 fff882',s)
        spark(q,10)
    for s in [-1,1]:
        magic(curve((243,282),(258+s*92,255),(260+s*89,198),(247+s*14,144)),GOLD,6)
    glow((245,275),113,'ffac12',.89);spark((246,274),31)

def luck():
    # Red auspicious clouds and a scarlet winged beetle.
    p=(260,145);oval(p,129,129,'f5b239','ffeb9b',4)
    for i in range(21):
        t=i*tau/21
        poly([ray(p,110,t),ray(p,rand(152,228),t+.11),ray(p,110,t+.18)],GOLD)
    glow(p,228,'fff340',.9)
    for k,(x,y,r) in enumerate([(21,229,88),(445,185,81),(364,234,83),(99,256,87),(208,273,68),(301,260,60),(39,318,63),(413,320,81)]):
        oval((x,y),r*1.36,r,'891831',INK,4)
        q=[(x+r*cos(t)*(t/12),y+r*sin(t)*.82*(t/12)) for t in np.linspace(0,13,117)]
        brush(q,'ed4528',r*.55);brush(q,'ff932a',r*.19);brush(q,IVORY,r*.038)
    for s in (-1,1):
        for j in range(3):
            ps=[(252+s*39,132+18*j),(252+s*(84+17*j),109+47*j),(252+s*(120+14*j),85+65*j)]
            stroke(ps,INK,9);stroke(ps,GOLD,3)
        swipe(INK,7,(252+s*18,111),(252+s*41,36),(252+s*87,42))
        gem((252+s*87,42),7,'ff7232')
    oval((252,112),49,41,'591329',INK,5)
    for s in (-1,1):
        gem((252+s*29,94),11,GOLD)
        p=(252+s*38,178);oval(p,49,79,'711429',INK,5,-s*.34)
        oval((p[0],p[1]-13),42,64,'d9252c',GOLD,3,-s*.34)
        brush(arc(p,45,75,3.5,5.75,-s*.34),IVORY,9)
        for j in range(3):
            q=(p[0]+s*9*j,145+32*j);gem(q,11-j*2,GOLD)
        leaf((252,126),(252+s*5,223),18,'702414 e69712 fff585')
    gem((252,122),17,GOLD);spark((244,112),25)
    for j in range(4):
        magic(curve((-24,333+j*19),(201,181+j*12),(286,412),(519,191+j*9)),GOLD,rand(3,9))

def hope():
    for j in range(13):
        x=rand(-5,509);y=rand(28,121)
        poly([(x-32,-4),(x,y),(x+23,-4)],INK,base,3)
    p=(276,134)
    for j in range(12):
        brush(arc(p,105+j*3,89+j*3,rand(0,2.8),rand(5,8),-.48),rng.choice(['95f5fb','2d84dc',mid]),rand(1,6))
    glow(p,172,'70fcff',.78)
    for j in range(50):
        x=rand(-5,505);y=rand(223,400)+64*exp(-((x-249)/116)**2);r=rand(9,26)
        stroke([(x,y),(x-11,y+87)],'102c53',4)
        for k in range(5):
            t=k*tau/5;oval(ray((x,y),r*.57,t),r*.59,r*.32,rng.choice(['1c3775','2e589c','19385d']),hot,1,t)
        oval((x,y),r*.24,r*.24,'bafeff')
    for j in range(43):
        q=(rand(14,482),rand(61,311));r=rand(1,9)
        spark(q,r,WHITE,.24);oval(q,r*.42,r*.42,'d5fffc')
    for x,y,r in [(341,93,9),(178,111,16),(388,224,18),(93,213,10),(251,179,35)]:
        p=(x,y);glow(p,r*3.6,'6befff',.69)
        for s in [-1,1]:
            for k in [0,1]:
                q=local(p,s*r*(2.7-k*.86),r*(-1.4+k*2),.25)
                leaf(p,q,r*1.38,'1760b6 66d5fd e6fff2',s*.38)
        oval(p,r*.43,r,'67e8ff',WHITE,2,.26)
        brush(curve(p,(x-11,y+r*1.4),(x-r*2,y+r*2),(x-r*.4,y+r*4)),WHITE,r*.12)
        spark(p,r*.67);glow(p,r*1.83,'a8f7ff',.82)
    for s in [-1,1]:
        for k in range(5):
            q=(250+s*(221-22*k),rand(259,373))
            leaf((250+s*251,396),q,rand(27,46),'111831 183261 3e74b1',s*.39)

if __name__=='__main__':
    subjects=[wind,light,reunion,gild,balance,lotus,wine,earth,steal,luck,hope]
    for i,((name,source,palette),subject) in enumerate(zip(PAINTINGS,subjects,strict=True)):
        if len(sys.argv)>1 and name not in sys.argv[1:]:continue
        start(i,source,palette)
        subject()
        finish(name)
