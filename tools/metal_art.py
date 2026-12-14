"""Repaint the metal-path portraits with deterministic layered ink and metallic washes."""
from pathlib import Path
from math import sin, cos, pi, atan2, hypot
import random
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[1] / 'assets/images/cards'
S = 2
W, H = 500*S, 380*S
Y, X = np.mgrid[:H,:W].astype('f') / S
ink = '#100e19'
gold = '#e99c42'
light = '#ffedaf'
white = '#ffffeb'
red = '#9a3525'

def rgb(c):
    return np.array(tuple(bytes.fromhex(c[1:])), dtype='f')

def noise(w, h):
    return np.asarray(Image.fromarray(rng.normal(size=(h,w)).astype('f')).resize((W,H), Image.Resampling.BICUBIC))

def pt(x,y):
    return round(x*S),round(y*S)

def line(p,c=light,w=1):
    d.line([pt(*v) for v in p],c,max(1,round(w*S)),joint='curve')

def poly(p,c,edge=None,w=1):
    d.polygon([pt(*v) for v in p],c)
    if edge: line(p+[p[0]],edge,w)

def oval(x,y,a,b,c,edge=None,w=1):
    d.ellipse([pt(x-a,y-b),pt(x+a,y+b)],c,edge,max(1,round(w*S)))

def bez(p,n=40):
    a,b,c,e=p
    return [tuple((1-t)**3*a[j]+3*(1-t)**2*t*b[j]+3*(1-t)*t*t*c[j]+t**3*e[j] for j in (0,1)) for t in (i/n for i in range(n+1))]

def curve(p,c=light,w=1):
    line(bez(p),c,w)

def ring(x,y,a,b,c=gold,w=1,start=0,end=2*pi,tilt=0):
    line([(x+a*cos(t)*cos(tilt)-b*sin(t)*sin(tilt),y+b*sin(t)*cos(tilt)+a*cos(t)*sin(tilt)) for t in np.linspace(start,end,150)],c,w)

def star(x,y,r):
    for a,k in [(0,1), (pi/2,1.4),(.785,.35),(-.785,.35)]:
        dx,dy=cos(a)*r*k,sin(a)*r*k
        poly([(x+dx,y+dy),(x-dy*.085,y+dx*.085),(x-dx,y-dy),(x+dy*.085,y-dx*.085)],white)
    oval(x,y,r*.13,r*.13,white)

def glow(x,y,r,col=gold,intensity=1):
    global im,d
    a=np.asarray(im,dtype='f')
    a+=np.exp(-((X-x)**2+(Y-y)**2)/(r*r))[:,:,None]*rgb(col)*intensity
    im=Image.fromarray(a.clip(0,255).astype('uint8')); d=ImageDraw.Draw(im)

def landscape(seed,hue):
    global im,d,rng,rand,grain,mist
    rand=random.Random(352+seed); rng=np.random.default_rng(8513+seed)
    grain=noise(W,H); mist=sum(noise(6*2**i,9*2**i)*.64**i for i in range(7))
    sky=rgb(hue); mx=rand.choice([116,394,363,142]); my=rand.randint(61,152)
    dist=np.hypot(X-mx,Y-my)
    wash=.14+.67*np.exp(-dist**2/30000)+.18*mist
    a=rgb('#0d1120')+wash[:,:,None]*sky
    r=rand.randint(38,82)
    moon=rgb('#cfbc95' if seed<13 else '#e4513f')*.79+mist[:,:,None]*14
    a=np.where((dist<r)[:,:,None],moon,a)
    a+=np.exp(-dist**2/(1.4*r)**2)[:,:,None]*rgb('#efbc75' if seed<13 else '#fc481f')*.19
    for j in range(4):
        ridge=np.interp(np.arange(W),np.arange(0,W+130,130),rng.uniform(65,222,len(np.arange(0,W+130,130))))
        for step in [68,33,13,5,2]:
            k=np.arange(0,W+step,step); ridge+=np.interp(np.arange(W),k,rng.normal(0,step*.21,len(k)))
        ridge+=j*53+78*np.exp(-(X[0]-250)**2/7600)
        depth=Y-ridge
        cliffs=noise(120,6)+mist*.57
        shade=(.37-.09*j)+.10*cliffs+np.clip(depth/130,0,1)*.3
        mountain=rgb('#070913')+sky*shade[:,:,None]
        a=np.where((depth>0)[:,:,None],mountain,a)
        a+=np.exp(-((Y-206-j*45+mist*16)/29)**2)[:,:,None]*sky*.105
    im=Image.fromarray(a.clip(0,255).astype('uint8')); d=ImageDraw.Draw(im)
    for side in [1,-1]:
        edge=0 if side==1 else 500
        y=rand.randint(221,313)
        for i in range(6):
            x=edge+side*rand.randint(-35,74); h=rand.randint(55,140)
            poly([(x-3,390),(x+2,390),(x+side*11,y-h)],'#0a1018')
            for j in range(24):
                p=rand.random(); xx=x+side*11*(1-p); yy=y-h+p*(h+52); f=rand.choice([-1,1])*p*49
                poly([(xx,yy-10),(xx+f,yy+10),(xx+f*.7,yy+10),(xx+f*.75,yy+14),(xx,yy+6)],'#0a1018')
        poly([(edge,390),(edge,y),(edge+side*53,y+26),(edge+side*86,y+90),(edge+side*160,390)],'#090c15')
    glow(250,187,131,gold,.33)

def finish(name):
    for _ in range(305):
        x=rand.uniform(0,500); y=rand.uniform(0,380); l=rand.expovariate(.55)
        if (x-250)**2+(y-190)**2<9000 and rand.random()<.85: continue
        line([(x,y),(x+.55*l,y-l)],rand.choice([gold,light,'#ee812b']),rand.uniform(.3,1.4))
    a=np.asarray(im,dtype='f'); highlights=(a.min(axis=2)*.5+a.max(axis=2)*.5-147).clip(0,100)
    shine=Image.fromarray((a*(highlights[:,:,None]/102)).astype('uint8'))
    for r,f in [(4,.23),(16,.28),(39,.29)]: a+=np.asarray(shine.filter(ImageFilter.GaussianBlur(r*S)))*f*(1-a/255)
    a*=(1-.33*((X-250)**2/62500+(Y-190)**2/36100))[:,:,None]
    a+=(grain*10+mist*4+noise(230,170)*4)[:,:,None]
    img=Image.fromarray(a.clip(0,255).astype('uint8')).resize((500,380),Image.Resampling.LANCZOS).convert('RGBA')
    img.save(OUT/(name+'.png'))

palettes = {
 'g':['#392021','#995020','#ffb03b','#fff4ab','#b5641a','#502510','#efa444'],
 's':['#101224','#39445e','#9caabe','#eaffff','#445975','#171623','#8899a7'],
 'b':['#3f2c29','#a67757','#eddebd','#fffbe4','#e4cf9d','#6d564e','#dfb887'],
 'r':['#2f091b','#720f23','#de3020','#ff9a50','#a71b21','#420d20','#bd2c1b'],
 'k':['#050611','#141427','#283147','#506078','#1a1c2c','#070915','#262339'],
 'j':['#051721','#14515a','#46aca6','#d3fabc','#26867f','#104151','#368681']}

def metal(p,m='g',angle=.3,edge=None):
    x,y=zip(*[pt(*v) for v in p]); x0=max(0,min(x)); y0=max(0,min(y)); x1=min(W,max(x)+1); y1=min(H,max(y)+1)
    if x1<=x0 or y1<=y0: return
    shape=Image.new('L',(x1-x0,y1-y0)); ImageDraw.Draw(shape).polygon([(i-x0,j-y0) for i,j in zip(x,y)],255)
    sl=np.s_[y0:y1,x0:x1]; q=X[sl]*cos(angle)+Y[sl]*sin(angle)
    q=(q-q.min())/(np.ptp(q)+.01)*6+mist[sl]*.051
    lut=np.array([rgb(c) for c in palettes[m]])
    v=np.stack([np.interp(q,np.arange(7),ch) for ch in lut.T],axis=-1)
    im.paste(Image.fromarray(v.astype('uint8')),(x0,y0),shape)
    line(p+[p[0]],edge or palettes[m][1],1.1); line(p[:max(2,len(p)//3)],palettes[m][3],.75)

def leaf(a,b,width,m='g',bend=0):
    x,y=a; u,v=b; t=atan2(v-y,u-x); dx,dy=-sin(t),cos(t)
    def f(q,r): return (x+(u-x)*q+dx*r,y+(v-y)*q+dy*r)
    path=bez([a,f(.3,width+bend),f(.7,width*.7+bend),b])+bez([b,f(.75,bend-width*.28),f(.34,bend-width),a])
    metal(path,m,t+pi/2); curve([a,f(.3,bend),f(.7,bend),b],palettes[m][3],.8)

def jewel(x,y,r,m='g'):
    oval(x,y,r*1.24,r*1.24,ink,gold,2); p=palettes[m]
    for i in range(24):
        f=i/24; a=r*(1-f); oval(x-r*.31*f,y-r*.44*f,a,a,p[min(3,int(f*4))])
    oval(x-r*.33,y-r*.43,r*.17,r*.13,white)

def joint(x,y,u,v,r,m='b'):
    t=atan2(v-y,u-x)
    def f(q,h): return x+q*(u-x)-r*h*sin(t),y+q*(v-y)+r*h*cos(t)
    path=[]
    for s in [1,-1]:
        z=0 if s==1 else 1
        path+=bez([f(z,s*1.2),f(.48,s*.48),f(.52,s*.64),f(1-z,s*1.2)])
    metal(path,m,t+pi/2)
    for z in (0,1):
        for h in (-.65,.65):
            a,b=f(z,h); oval(a,b,r*.74,r*.74,palettes[m][2],palettes[m][1]); ring(a,b,r*.6,r*.52,palettes[m][3],1,3,5.8)
    for h in [-.6,-.36,.58]: line([f(.09,h),f(.37,h*.6)],palettes[m][1],.65)

def ribs(x,y,k,m='b'):
    for i in range(11):
        a=x+5*sin(i*.46); b=y+i*15*k
        joint(a,b,a+3,b+14*k,9*k,m)
        if i>7: continue
        for s in [-1,1]:
            t=(63+38*sin(i*.48))*k*s
            p=bez([(a,b),(a+t*.52,b-26*k),(a+t*1.5,b-11*k),(a+t*.57,b+45*k)])
            metal(p+bez([p[-1],(a+t*1.18,b-16*k),(a+t*.53,b-9*k),(a,b+9*k)]),m,.87*s)

def bamboo():
    for x,t,k in [(125,-.17,.57),(352,.31,.59),(194,.39,1.05)]:
        for i in range(4):
            y=357-i*100; a=x+t*i*100; b=a+t*100
            joint(a,y,b,y-97,23*k)
            for j in range(3): ring(a,y+j*3,30*k,6,'#6b503d' if j!=1 else light,2,0,pi,t)
            if i%2:
                for s in (-1,1):
                    curve([(a,y),(a+s*53,y-63),(a+s*59,y-22),(a+s*111,y-84)],'#362726',4)
                    for j in range(6): leaf((a+s*(26+j*12),y-27-j*6),(a+s*(62+j*12),y-10-j*7+(-1)**j*39),9*k,'j' if j%3 else 'b',s*11)
    star(274,154,17)

def jade():
    ribs(250,123,1.17,'j')
    metal([(216,105),(205,87),(210,54),(230,41),(270,41),(290,54),(295,87),(284,105),(272,107),(268,131),(232,131),(228,107)],'j')
    for s in (-1,1):
        leaf((250+s*31,67),(250+s*74,22),13,'j',s*16)
        oval(250+s*20,83,13,11,ink,light); star(250+s*20,83,9)
        for j in range(4): line([(250+s*5*j,119),(250+s*5*j,131)],ink)
        for j in range(9): leaf((250,321),(250+s*(20+j*15),253+j*9),16,'j',s*23)
    poly([(250,93),(242,109),(258,109)],ink)
    jewel(250,184,23,'j'); glow(250,184,90,'#3effb8',.54); star(243,174,18)

def iron():
    for j in range(6):
        x=178+26*j; y=318-44*j
        for s in (-1,1):
            leaf((x,y),(x+s*69+39,y+s*35-30),16,'s',14)
        metal([(x-40,y-35),(x+4,y-31),(x+53,y-2),(x+23,y+38),(x-36,y+14)],'s')
        metal([(x-44,y-27),(x-11,y-43),(x+60,y-1),(x+51,y+14),(x-23,y-19)],'k')
        line([(x-40,y-24),(x-12,y-39),(x+54,y+1)],gold,2)
        jewel(x+8,y-9,9,'r')
    star(300,133,20)

def wings(bone=True):
    for s in (-1,1):
        def f(x,y): return 250+s*x,y+(0 if bone else s*x*.16)
        if bone:
            for j in range(9):
                a=f(52+j*15,127-j*9); b=f(42+j*19,282-j*18)
                leaf(a,b,10,'b',-s*29); joint(*a,*f(58+j*15,162-j*9),6)
            for a,b in [((3,236),(62,111)),((62,111),(168,56)),((168,56),(210,104))]: joint(*f(*a),*f(*b),10)
        else:
            for j in range(14): leaf(f(5,165+j),f(220-j*9,28+j*16),21,'s' if j%4==0 else 'k',-s*83)
            for j in range(8): leaf(f(1,174),f(160-j*13,68+j*19),17,'j' if j%3==0 else 'k',-s*42)
            leaf(f(2,201),f(88,336),21,'k',s*19)
            leaf(f(0,196),f(39,304),14,'s',s*12)
    if bone: ribs(250,211,.57); jewel(250,208,13,'j')
    else:
        leaf((250,253),(250,106),32,'s'); oval(250,131,23,24,ink)
        poly([(239,121),(250,93),(261,121)],gold); oval(237,128,4,3,light); oval(263,128,4,3,light)
        leaf((230,146),(270,146),11,'r',13)
    star(312,110,15)

def pine():
    for j,(x,y,u,v,w) in enumerate([(177,350,277,248,25),(277,248,224,183,20),(224,183,285,109,13),(285,109,261,72,8),(252,221,135,174,11),(246,162,355,138,9)]):
        joint(x,y,u,v,w)
        for h in range(4): curve([(x+h*3,y),(x+55,y-50),(u-43,v+39),(u+h*3,v)],'#513629',2)
    for x,y,k in [(132,162,1),(359,125,.95),(261,63,1.3),(203,112,.72),(304,196,.6)]:
        for j in range(20):
            a=x+rand.uniform(-57,57)*k; b=y+rand.uniform(-20,14)+abs(a-x)*.24
            line([(x,y+24),(a,b)],ink,3)
            for i in range(15):
                t=i*.235; line([(a,b),(a+cos(t)*rand.uniform(10,28),b-sin(t)*rand.uniform(10,28))],rand.choice(['#07383c','#2b6860','#8ba873',ink]),1.5)
    for i in range(9): leaf((211,320),(64+i*43,360-abs(4-i)*9),9,'b',rand.randint(-22,22))
    star(276,231,14)

def needles():
    for j in [0,6,1,5,2,4,3]:
        x=95+j*49; y=126-73*sin(j*pi/6); u=183+30*j; v=286+46*sin(j*pi/6)
        curve([(x,y),(x-82,y+30),(x-28,y-69),(x-136,y-11)],'#ab2820',3)
        curve([(x,y),(x-82,y+30),(x-28,y-69),(x-136,y-11)],'#ff9165',1)
        metal([(x-7,y),(x,y-9),(x+7,y),(u,v)],'g'); line([(x+3,y),(u,v)],light,1.5)
        oval(x,y+6,2,6,ink,light); jewel(x+(u-x)*.12,y+29,7,'r')
    for i in [1,2,3]: ring(235,197+i*9,179,44,gold,1,0,pi,-.29)
    star(242,48,23); star(272,323,12)

def gang():
    for j in range(36):
        t=j*pi/18; p=lambda r,q=0:(250+r*cos(t+q),184+r*sin(t+q))
        leaf(p(81),p(169 if j%3==0 else 136,.12),10,'g',9)
    for r,c,w in [(114,ink,9),(118,light,2),(108,gold,3),(101,light,1)]: ring(250,184,r,r,c,w)
    for j in range(12):
        t=j*pi/6; jewel(250+112*cos(t),184+112*sin(t),6,'r')
    for s in (-1,1):
        for i in range(4): leaf((250+s*22,176+i*10),(250+s*85,129+29*i),10,'g',-s*16)
        leaf((250+s*8,155),(250+s*39,93),18,'g',s*31)
    oval(250,202,49,67,ink,light,2)
    for s in (-1,1): leaf((250,259),(250+s*7,156),36,'g',s*31)
    jewel(250,150,24); jewel(250,188,12,'r'); star(242,140,19); glow(250,184,92,gold,.4)

def hand():
    metal([(192,374),(204,278),(150,209),(197,154),(340,173),(326,254),(291,299),(317,374)],'s')
    for j in range(4):
        x=198+39*j; y=[77,44,54,88][j]; dx=(j-1.35)*16
        for k in range(3):
            a=x+dx*(1-k/3); b=y+k*(186-y)/3; h=(186-y)/3
            metal([(a-14,b+7),(a-8,b),(a+10,b),(a+16,b+6),(a+17-dx/3,b+h+7),(a-dx/3,b+h+13),(a-17-dx/3,b+h+4)],'s')
            line([(a-10,b+7),(a+10,b+7)],gold,2)
        jewel(x,183,12,'s')
    for j in range(3):
        x=126+j*23; y=143+j*33
        metal([(x-14,y+12),(x-8,y-7),(x+12,y-5),(x+37,y+30),(x+9,y+48)],'s',-.42)
    metal([(190,206),(252,187),(323,207),(297,269),(249,292),(209,263)],'k',.5,gold)
    for j in range(3):
        y=286+j*27; metal([(188,y),(251,y+18),(316,y-3),(323,y+24),(250,y+46),(185,y+28)],'g' if j==0 else 's')
    jewel(253,237,30,'s'); jewel(253,237,17,'j'); star(245,231,20)

def copper():
    for s in (-1,1):
        for j in range(3):
            x=250+88*s; y=155+46*j
            leaf((x,y),(x+67*s,y-51+53*j),22,'g',-s*32)
            for i in [-1,0,1]: leaf((x+57*s,y-38+53*j),(x+s*(84+i*7),y-69+54*j+i*10),6,'j')
    oval(250,199,122,138,'#1c2925',gold,5)
    for j in range(6,-1,-1):
        for i in range(-3,4):
            x=250+34*i+17*(j%2); y=85+j*34
            if ((x-250)/107)**2+((y-185)/119)**2>1: continue
            metal([(x-17,y-12),(x+17,y-12),(x+16,y+10),(x,y+26),(x-16,y+10)],'g',.9)
            line([(x-12,y+5),(x,y+16),(x+12,y+5)],'#522d22',2)
            oval(x,y,3,3,'#448579')
    for s in [-1,1]: leaf((250,118),(250+48*s,36),13,'j',s*29)
    jewel(250,98,31,'j'); star(246,86,15); star(306,204,12)

def robe():
    for s in [-1,1]:
        def f(x,y): return 250+s*x,y
        for j in range(5):
            curve([f(44,171),f(204,73+j*11),f(101,254+j*12),f(259,144+j*7)],red if j%2 else gold,3)
        p=[f(0,68),f(32,50),f(91,78),f(134,145),f(198,200),f(157,283),f(91,239),f(72,165),f(53,201),f(94,331),f(0,344)]
        metal(p,'g',s*.43)
        metal([f(145,157),f(201,196),f(160,289),f(113,252)],'k',s*.2,light)
        for j in range(6):
            a=f(143+j*9,165+j*6); b=f(113+j*9,249+j*6); line([a,b],gold,1.3)
            leaf(f(17+j*5,203),f(8+j*15,332),5,'k',s*5)
        for j in range(5): leaf(f(31,79),f(90+j*8,94+j*19),9,'g',-s*14)
    poly([(214,55),(286,55),(250,145)],ink,light,3)
    for s in [-1,1]: metal([(250+s*36,46),(250+s*57,68),(250-s*38,193),(250-s*59,181)],'k',.6,light)
    metal([(186,174),(311,174),(307,205),(190,205)],'r'); jewel(250,189,19,'j'); star(244,182,13)

def bell():
    for i in range(5): ring(250,295,127+i*24,29+i*6,gold,1)
    ring(250,75,34,40,'#743d23',17); ring(250,75,34,40,light,3)
    p=bez([(111,285),(177,238),(105,66),(250,69)])
    metal(p+[(500-x,y) for x,y in p[::-1]],'g',.01)
    for y,r,h in [(89,65,11),(113,86,5),(210,99,7),(245,108,10),(275,128,9)]:
        for c,w in [('#4c2013',h+4),(gold,h),(light,1.5)]:ring(250,y,r,13,c,w,pi,2*pi)
    oval(250,286,139,26,ink,gold,7); ring(250,286,139,26,light,2); jewel(250,294,17)
    for i in range(7):
        x=166+i*28
        for j in range(3): jewel(x,124+j*26+abs(i-3)*3,7)
        line([(x-12,118),(x-14,197)],'#7f3f17',2)
        leaf((x,206),(x,235),8,'g')
    star(220,98,21); glow(250,299,62,gold,.56)

def dragon():
    path=bez([(422,47),(431,258),(43,351),(137,170)])+bez([(137,170),(237,-20),(478,313),(178,337)])
    for i,(x,y) in enumerate(path):
        r=6+i*.44; oval(x,y,r,r,'#904016',light,1.3)
        for h in [-.65,0,.65]: oval(x+r*h,y,r*.34,r*.57,'#cb6a15',gold,1.5)
    for s in [-1,1]:
        def f(x,y):return 245+x*s,y
        for j in range(13): leaf(f(47,135+j*6),f(87+42*sin(j*.22),48+j*19),17,'g' if j%3 else 'r',s*45)
        for j in range(3): leaf(f(31+j*13,132-j*29),f(82+j*15,26+j*12),13-j*2,'b',-s*16)
        metal([f(0,96),f(77,142),f(58,192),f(22,226),f(0,212)],'g',s*.57)
        leaf(f(16,172),f(71,144),14,'k',s*8); jewel(*f(42,163),8,'j')
        leaf(f(9,161),f(95,112),14,'g',s*16)
        leaf(f(37,217),f(42,264),12,'b',s*10)
        curve([f(24,217),f(201,139),f(98,314),f(219,211)],light,2.5)
    metal([(245,123),(264,183),(288,209),(272,233),(217,233),(202,209),(226,183)],'g')
    for x in [224,266]: oval(x,212,9,6,ink)
    jewel(245,118,14,'r'); star(238,111,18)
    for i in range(7): leaf((245,238),(193+i*17,284+27*sin(i*.55)),9,'g',-15)

def heart():
    for j in range(16):
        t=pi*j/8
        leaf((250+55*cos(t),185+55*sin(t)),(250+186*cos(t),185+152*sin(t)),25,'k',-42)
    for x,y,u,v in [(244,173,203,69),(248,149,267,50),(278,171,338,115),(234,149,166,95)]:
        p=bez([(x,y),(x-25,y-65),(u+15,v+24),(u,v)])
        line(p,ink,31); line(p,red,25); line([(a-4,b) for a,b in p],'#ed543c',5); oval(u,v,14,8,ink,'#fe6850',2)
    metal(bez([(216,120),(79,186),(260,311),(300,306)])+bez([(300,306),(302,274),(388,71),(216,120)]),'r',-.39)
    for i in range(17):
        x=rand.randint(179,301); y=rand.randint(206,258)
        curve([(236,129),(293,170),(x-50,y-33),(x,y)],rand.choice([red,'#fc7646','#4a0923']),rand.uniform(1,4))
    leaf((214,120),(280,288),11,'r',-29); jewel(248,190,18,'r'); star(243,184,18); glow(248,190,86,'#fd301a',.52)

def face(x,y,k,m):
    for s in [-1,1]:
        def f(a,b):return (x+s*a*k,y+b*k)
        leaf(f(49,-15),f(78,-125),20*k,m,-17*s*k)
        metal([f(0,-65),f(74,-36),f(60,28),f(24,80),f(0,90)],m,s*.36)
        leaf(f(8,8),f(66,-24),19*k,'k',s*9*k)
        leaf(f(16,8),f(55,-12),8*k,'r',s*4*k)
        oval(*f(32,0),k*3,k*4,white)
        leaf(f(36,28),f(18,67),12*k,'b',s*8*k)
        line([f(0,32),f(13,24),f(5,4)],ink,k*3)
    jewel(x,y-39*k,10*k,'r')

def vapor():
    for j in range(47):
        t=j*.31; x=250+rand.uniform(-74,74); y=339+rand.uniform(-17,15)
        p=bez([(x,y),(x+275*sin(t),252),(x-157*cos(t),166),(x+123*sin(t),rand.uniform(0,128))])
        for i in range(39): line(p[i:i+2],['#521322',ink,'#8d1426','#c72729'][j%4],(40-i)*.34)
    face(250,179,1.22,'k'); glow(250,174,95,'#f92119',.58)
    for s in [-1,1]:
        for j in range(5): leaf((250+s*42,232),(250+s*(98+j*22),143+j*27),20,'r',s*66)
    star(211,179,12)

def thought():
    for j in range(28):
        t=pi*j/14; leaf((250+78*cos(t),182+41*sin(t)),(250+194*cos(t),182+133*sin(t)),16,'r' if j%2 else 'k',22)
    p=bez([(84,180),(217,292),(294,262),(416,180)])+bez([(416,180),(294,83),(217,85),(84,180)])
    metal(p,'b',-.33); line(p,ink,7)
    jewel(250,181,57,'r'); oval(250,181,17,56,ink,gold,1.5)
    for j in range(6): ring(250,181,92+j*13,72+j*13,'#fe6844',1,.81+j*.8,2.84+j*.8,.27)
    for s in [-1,1]: leaf((250+s*15,110),(250+s*206,107),21,'k',s*48)
    star(225,156,18); glow(250,181,91,'#ff351e',.35)

def shadow():
    for x in [31,64,148,376,434,489]:
        u=rand.randint(-94,30)
        for j in range(5):
            a=x+u*j/4; y=j*85; line([(a,y),(a+.25*u,y+82)],ink,11)
            for k in range(3): leaf((a,y),(a+76-k*15,y+16*k-38),7,'k',-10)
    metal([(42,380),(183,208),(223,192),(281,180),(355,217),(443,380)],'k',.68)
    for j in range(11): leaf((251,201),(84+j*35,390),27,'k' if j!=3 else 'r',-53)
    oval(249,148,59,85,ink)
    metal([(191,159),(265,187),(310,152),(299,213),(237,249),(194,208)],'k')
    leaf((203,149),(246,169),6,'r'); leaf((295,149),(258,169),6,'r'); star(269,163,10)
    for j in range(3): leaf((230,228),(512,143+j*43),17,'r',81-j*41)
    metal([(65,167),(228,42),(267,43),(431,123),(256,143)],'k',.15,gold)
    for j in range(24): line([(244,45),(76+j*15,165-j*1.78)],'#4f4433',.9)
    line([(63,167),(430,124)],light,1.5)
    for j in range(9): line([(150+j*5,158),(163+j*3,251+j*6)],red,1.5)

def hunt():
    for j in range(20):
        x=rand.uniform(40,348); y=rand.uniform(134,296)
        curve([(x,y),(x-64,y-107),(52,y+49),(-12,y-151)],'#e73131' if j%2 else ink,rand.uniform(1,7))
    for x,y,k in [(173,125,.68),(180,261,.8),(295,195,1.12)]:
        def f(a,b):return x+a*k,y+b*k
        for j in range(10): leaf(f(-12,9),f(-142+j*8,-70+j*17),21*k,'r' if j%3==0 else 'k',-25)
        metal([f(-72,41),f(-60,-32),f(-89,-102),f(-20,-61),f(13,-90),f(21,-46),f(66,-16),f(111,-13),f(89,31),f(27,35),f(-27,65)],'k',.6)
        leaf(f(-62,-76),f(-35,-33),12*k,'r'); leaf(f(-7,-26),f(47,-9),10*k,'r'); star(*f(27,-15),10*k)
        line([f(11,18),f(28,10),f(92,19)],'#e64022',3)
        for i in range(6): leaf(f(30+i*10,12+i),f(33+i*10,28+i%2*8),5*k,'b')
        oval(*f(99,-8),9*k,7*k,ink)

def fan():
    for j in range(22):
        t=-2.68+j*.102
        def f(r,a=0):return 250+r*cos(t+a),303+r*sin(t+a)
        metal([(250,303),f(245),f(245,.113)],'k' if j%2 else 'r',t+1.57)
        line([f(0),f(241)],gold,1.2); line([f(192),f(192,.11)],light,2)
        if j%2: leaf(f(43),f(175,.04),7,'s')
    for j in range(3):ring(250,303,218+j*6,218+j*6,gold,1,-2.68,-.43)
    for i in range(6):curve([(250,303),(260,358),(333,305),(364+i*4,359)],red,2)
    jewel(250,303,16); star(245,299,11)

def lock():
    for j in range(35):
        t=j*2*pi/35; x=250+149*cos(t); y=156+99*sin(t)
        for w,c in [(13,ink),(9,'#65758b'),(2,light)]: ring(x,y,21,6 if j%2 else 11,c,w,0,2*pi,atan2(99*cos(t),-149*sin(t)))
    for s in [-1,1]:
        for i in range(6): leaf((250+s*143,174-i*11),(250+s*(54+i*12),180-i*19),14,'s',-s*26)
    ring(250,227,44,57,ink,21); ring(250,227,44,57,gold,10)
    metal([(183,216),(317,216),(321,280),(250,331),(179,280)],'r',.47,light)
    for s in [-1,1]: leaf((250+s*16,286),(250+s*62,230),12,'g',s*23)
    jewel(250,250,23,'g'); oval(250,250,9,10,ink); poly([(250,250),(239,291),(261,291)],ink); star(240,240,10)

def hush():
    for j in range(4):ring(246,318,95+j*34,16+j*6,'#5b7788',1.5)
    oval(248,306,78,16,ink,gold,2)
    metal([(223,305),(238,225),(263,225),(279,305)],'g')
    metal(bez([(122,190),(169,293),(337,267),(378,190)]),'k',.35,gold)
    oval(250,190,128,23,ink,gold,4); oval(250,190,110,17,'#682320',red,2)
    for j in range(9): leaf((250,256),(140+27*j,204),12,'g',12)
    curve([(240,190),(233,162),(249,167),(239,150)],ink,7)
    for i in range(24):
        x=rand.randint(143,389); y=rand.randint(6,56)
        curve([(239,153),(185+i*2,87),(397-i*3,129),(x,y)],rand.choice(['#8393a1','#b8bac2','#383e4c']),rand.uniform(.5,2))
    leaf((239,155),(254,123),12,'r',-7); star(238,152,9); glow(239,153,51,'#ff4424',.58)

def hundred():
    for j in range(5):
        for i in range(6-j):
            x=55+j*40+i*80; y=92+j*54+rand.uniform(-14,14)
            face(x,y,.43+j*.04,'k' if j%2 else 's')
    face(250,201,1.37,'r'); glow(250,208,86,'#fb1822',.4); star(206,201,10)

def crimson():
    for s in [-1,1]:
        def f(a,b):return 250+s*a,b
        for j in range(10): leaf(f(4,189),f(140+j*4,66+j*29),31,'k',-s*36)
        for j in range(8): leaf(f(3,183),f(112+j*5,79+j*29),26,'r',-s*28)
        for y in [135,243]: jewel(*f(89,y),23,'r'); jewel(*f(89,y),12,'g')
        curve([f(1,147),f(22,69),f(90,23),f(122,42)],light,2)
        leaf(f(0,186),f(72,334),17,'r',s*31)
    p=bez([(250,148),(189,77),(129,189),(250,269)])
    metal(p+[(500-x,y) for x,y in p[::-1]],'r',.3,light)
    leaf((250,263),(250,117),12,'g'); jewel(250,184,22,'r'); star(243,177,21); glow(250,184,123,'#ff1509',.49)

CARDS = {
    'JinZhenGu':needles, 'JinGangGu':gang, 'TieShouGu':hand, 'TongPiGu':copper,
    'YanChiGu':lambda:wings(False), 'JinLvYiGu':robe, 'JinLongGu':dragon,
    'JinZhongZhaoGu':bell, 'GuZhuGu':bamboo, 'JingTieGuGu':iron, 'GuYiGu':wings,
    'SongGuGu':pine, 'YuGuGu':jade, 'ShaXinGu':heart, 'ShaQiGu':vapor,
    'ShaNianGu':thought, 'AnShaGu':shadow, 'ZhuiMingGu':hunt, 'CangFengGu':fan,
    'SuoHouGu':lock, 'JueXiGu':hush, 'BaiShaGu':hundred, 'ChiXinShaGu':crimson,
}
if __name__=='__main__':
    for i,(name,paint) in enumerate(CARDS.items()):
        if sys.argv[1:] and name not in sys.argv[1:]: continue
        hues=['#70929e','#ab6242','#5c678d','#638f85'] if i<13 else ['#6d6184','#984352','#585f79','#6b7a89']
        landscape(i,hues[i%4]); paint(); finish(name)
        print(name,flush=True)
