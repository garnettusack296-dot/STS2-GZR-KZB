"""22 original wood, earth and food portraits; run with Pillow and NumPy."""
from pathlib import Path
from math import pi, sin, cos, atan2, hypot, exp
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageColor

OUT = Path(__file__).resolve().parents[1] / 'assets/images/cards'
NAMES = '''CaoRenGu DiZangHuaGu JiaoLeiTuDouGu DouShuaiHua HuaBaoGu CaoMuJieBingGu QingTengGu
ShaKengGu PanShiGu LingTuGu TuBaWangGu ShanQiuJuKuiGu ShiQiaoGu
JiuChong SiWeiJiuChong JiuYanJiuChong ChaGu JiuNangHuaGu JinXiuShiHeGu FanDaiCaoGu ChiKui ChiJi'''.split()
S=3
R=random.Random()
u=R.uniform
T=2*pi
ink='#090f1b'; gold='#f3af50'; light='#fff4be'; jade='#63e8c4'; red='#c53026'
leafy=['#102229','#125050','#459769','#b9db70']
rose=['#36153a','#911e4e','#ff6760','#fff49a']
ice=['#171840','#3745a1','#44bbee','#ddfffa']
yellow=['#391525','#a23b23','#ffa337',light]
rock=['#131320','#493639','#926049','#edb463']
porcelain=['#202539','#31607b','#9fcdc7','#fffce3']

def rgb(c): return ImageColor.getrgb(c) if isinstance(c,str) else c

def mix(a,b,t): return tuple(round(j+(k-j)*t) for j,k in zip(rgb(a),rgb(b)))

def offset(o,a,r,b=0): return o[0]+r*cos(a)-b*sin(a),o[1]+r*sin(a)+b*cos(a)

def sc(p): return tuple(round(x*S) for x in p)

def poly(points,c): d.polygon([sc(p) for p in points],fill=c)

def line(points,c,w=1): d.line([sc(p) for p in points],fill=c,width=max(1,round(w*S)),joint='curve')

def oval(o,r,h,c,b=None,w=1):
    x,y=o
    d.ellipse(sc((x-r,y-h,x+r,y+h)),fill=c,outline=b,width=max(1,round(w*S)))

def ring(o,r,h,a=0,b=T,n=75): return [(o[0]+r*cos(t),o[1]+h*sin(t)) for t in np.linspace(a,b,n)]

def curve(*p):
    a,b,c,e=p if len(p)==4 else (p[0],p[1],p[1],p[2])
    return [tuple((1-t)**3*i+3*t*(1-t)**2*j+3*t*t*(1-t)*k+t**3*l for i,j,k,l in zip(a,b,c,e)) for t in np.linspace(0,1,30)]

def taper(path,w,c,end=0):
    sides=[[],[]]
    for i,p in enumerate(path):
        a,b=path[max(0,i-1)],path[min(i+1,len(path)-1)]
        theta=atan2(b[1]-a[1],b[0]-a[0]); r=(w+(end-w)*i/(len(path)-1))/2
        for j in range(2): sides[j].append(offset(p,theta,0,r*(1-2*j)))
    poly(sides[0]+sides[1][::-1],c)

def petal(o,a,l,w,p=leafy,bend=0):
    # Fold the two halves about a curved midrib, then lay in the finer veins.
    def point(t,h): return offset(o,a,l*t,bend*sin(pi*t)+h*w*sin(pi*t)**.85*(.65+t*.7))
    def rib(h): return [point(t,h) for t in np.linspace(0,1,26)]
    poly(rib(-1)+rib(1)[::-1],p[0]); poly(rib(-1)+rib(.05)[::-1],p[2]); poly(rib(-.1)+rib(.88)[::-1],p[1]); taper(rib(-1),.5,p[3],2)
    for s in (-1,1):
        for j in range(1,10):
            t=.068*j; taper(curve(point(t,0),point(t+.1,s*.22),point(t+.29,s*.88)),u(.3,1.1),mix(p[2],p[3],u(.04,.6)))
    taper(rib(0),2,p[3]); taper(rib(.55),1,p[2]); taper(rib(-.75),1,p[3])

def gem(o,r,h,p=yellow):
    x,y=o
    oval(o,r+1,h+1,p[0]);
    for j in range(42):
        f=j/42; k=f*2.96; i=int(k)
        oval((x-.33*f*r,y-.53*f*h),r*(1-f),h*(1-f),mix(p[i],p[i+1],k-i))
    line(ring(o,r*.96,h*.96,3,5.6),p[3],1); line(ring(o,r*.88,h*.88,.35,1.75),p[2],.9)
    oval((x-.45*r,y-.53*h),r*.13,h*.12,light)

def spark(o,r,c=light):
    for a in range(4):
        t=a*pi/2; poly([offset(o,t,0,r*.095),offset(o,t,r if a%2 else r*.65),offset(o,t,0,-r*.095)],c)
    oval(o,r*.105,r*.105,'white')

def mist(w,h):
    return np.asarray(Image.fromarray(rng.normal(size=(h,w)).astype('float32')).resize((500,380),Image.Resampling.BICUBIC))

def picture(a): return Image.fromarray(np.clip(a,0,255).astype(np.uint8))

def sky(i):
    global im,d,rng
    R.seed(590+i); rng=np.random.default_rng(211+i)
    cool=i<7 or i in [12,13,16,20]
    color=np.array(rgb('#5dbea5' if cool else '#e99953'))
    y,x=np.indices((380,500)); f=mist(6,9)*.12+mist(11,28)*.085+mist(25,62)*.035
    lum=np.exp(-((x-245)/235)**2-((y-166)/159)**2)*(1+f)
    a=[13,20,39]+lum[:,:,None]*color
    sx,sy=u(130,370),u(90,180)
    sun=np.hypot(x-sx,y-sy); r=u(48,94)
    a+=((sun<r)*.47+.36*np.exp(-(sun/r)**2))[:,:,None]*[255,208,150]
    for j in range(4):
        ridge=135+j*50-abs(np.arange(500)-250)*.31
        for k,m in [(8,32),(22,13),(72,5),(260,1.5)]: ridge+=np.interp(np.arange(500),np.linspace(0,499,k),rng.normal(size=k))*m
        height=y-ridge
        shade=(.43-j*.11+height/600+mist(17,5)*.06+mist(100,10)*.035+f*.3)
        a=np.where((height>0)[:,:,None],[8,16,29]+shade[:,:,None]*color,a)
        a+=np.exp(-((y-180-45*j+f*55)/24)**2)[:,:,None]*color*.2
    im=picture(a).resize((500*S,380*S),Image.Resampling.BICUBIC); d=ImageDraw.Draw(im)
    for s in [-1,1]:
        for k in range(17):
            x=250+s*u(117,270); y=406-abs(x-250)*.46; h=u(15,93)
            taper([(x,y+50),(x,y-h)],6,ink)
            for j in range(16):
                t=j/17; v=u(.6,1.3)*t*h*.32*(-1)**j; z=y-h+t*h
                poly([(x,z-6),(x+v,z+9),(x+v*.45,z+6),(x+v*.67,z+10),(x,z+4)],ink)
    for k in range(28):
        x,y=u(-40,540),u(215,382); l=u(35,170)
        taper(curve((x,y),(x+l*.5,y+u(-14,13)),(x+l,y-6)),u(.3,2),mix('#4c7c7d',ink,u(.25,.85)))

def finish(name):
    for k in range(380):
        x,y=u(0,500),u(0,380); r=.15+R.random()**6*1.65
        c=R.choice([light,gold,'#d77932','#eff9ce']); oval((x,y),r,r*.75,c)
        if r>1.55: taper([(x,y),(x-6,y+7)],1,c)
    small=im.resize((500,380),Image.Resampling.LANCZOS)
    a=np.asarray(small,float); y,x=np.indices((380,500))
    # Distort contour edges slightly with coarse and fine paper grain.
    def jitter(): return mist(60,46)*.7+mist(210,150)*.4
    a=a*.4+a[np.clip(np.rint(y+jitter()).astype(int),0,379),np.clip(np.rint(x+jitter()).astype(int),0,499)]*.6
    l=picture((a-137)*1.8)
    for radius,amount in [(4,.52),(21,.48)]: a+=np.asarray(l.filter(ImageFilter.GaussianBlur(radius)))*amount
    a*=np.clip(1.15-.4*((x-250)/254)**2-.42*((y-190)/190)**2,.26,1)[:,:,None]
    a+=(mist(30,21)*4+mist(110,80)*4+rng.normal(size=x.shape)*6)[:,:,None]
    picture(a).convert('RGBA').save(OUT/(name+'.png'))


def straw(x,y,z,warrior=False):
    def at(a,b): return x+a*z,y+b*z
    def bundle(a,b,w):
        t=atan2(b[1]-a[1],b[0]-a[0]); w*=z
        line([a,b],ink,w*2)
        for i in range(65):
            f=u(-1,1); h=offset(a,t,u(-6,6)*z,f*w); q=offset(b,t,u(-13,25)*z,f*w*1.7)
            taper(curve(h,offset(h,t,hypot(a[0]-b[0],a[1]-b[1])*.55,u(-4,4)*z),q),u(.6,2.2)*z,R.choice(['#673620','#a36a32','#eaa945','#f6d782','#302023']))
        for near in [.23,.72]:
            for k in range(4):
                p=offset(a,t,hypot(a[0]-b[0],a[1]-b[1])*near+z*3*k)
                line([offset(p,t,-z*4,w*1.3),offset(p,t,0,-w*1.3)],[ink,red,'#e14d25',ink][k],z*3.3)
    for s in [-1,1]:
        bundle(at(0,45),at(42*s,137),17); bundle(at(0,-16),at(s*114,-30+s*15),11)
    bundle(at(0,-32),at(-5,72),27)
    gem(at(0,-60),34*z,36*z,rock)
    for j in range(35):
        f=u(-28,28); line([at(f,-81),at(f*.94,-39)],R.choice([ink,'#a67334','#b66921']),.9*z)
    for s in [-1,1]:
        taper([at(s*5,-52),at(s*26,-60)],8*z,ink); taper([at(s*6,-53),at(s*23,-58)],4*z,light)
    poly([at(-69,-63),at(6,-120),at(73,-74),at(12,-62)],ink)
    for j in range(95):
        f=u(-69,70); taper([at(6,-118),at(f,-68-f*.078+u(-5,3))],.65*z,R.choice([gold,'#944222','#38321a','#ceb174']),1.7*z)
    line([at(-69,-64),at(70,-75)],light,z*1.3)
    for j in range(3): taper(curve(at(-22,-31+j*4),at(-73,-17),at(-93,-85),at(-166,-72-j*12)),z*15,[red,'#e34629','#7a1013'][j])
    line([at(-22,-26),at(24,-32)],red,12*z)
    if warrior:
        for s in [-1,1]:
            for k in range(5): petal(at(0,k*13),s*.9+pi/2,59*z,12*z,leafy)
        petal(at(114,-14),-1.33,151*z,18*z,leafy,15*z)

def flower(o,n,r,p):
    for j in range(n):
        a=T*j/n; petal(o,a,r*u(.87,1.1),r*.27,p,r*.2)
    for j in range(n): petal(o,T*(j+.4)/n,r*.62,r*.22,p,-r*.07)
    gem(o,r*.2,r*.19,yellow)
    for j in range(23):
        a=T*j/23; q=offset(o,a,r*u(.18,.35)); line([o,q],gold,.9); oval(q,2,3,light)

def vine(path,w):
    for j,c in enumerate([ink,'#15514b','#38914e','#a5c957',light]):
        line([(x,y-w*j*.102) for x,y in path],c,w*[1,.79,.53,.22,.043][j])

def wood(i):
    if i==0: straw(257,186,1.02)
    if i==1:
        for k in range(38):
            x=u(94,406); taper(curve((252,194),(u(158,328),255),(x,245),(x+u(-30,30),370)),u(2,12),R.choice([gold,'#783724',ink]))
        for s in [-1,1]:
            for j in range(5): petal((250,219),-pi/2+s*(1+j*.31),u(96,165),23,leafy,s*21)
        flower((253,161),10,118,rose); gem((251,167),18,24,ice); spark((247,159),17)
    if i==2:
        for j in range(6): petal((207,128),-2.9+j*.57,u(70,129),21,leafy,17)
        for s in [1,-1]:
            o=(244+s*51,202+s*21); gem(o,80,92,rock)
            for j in range(40):
                a=u(0,T); q=offset(o,a,u(9,73)); r=u(1,6); oval(q,r,r*.7,ink,'#ba713e',.7)
            for j in range(7):
                a=u(0,T); path=[offset(o,a,k*14,u(-9,9)) for k in range(7)]; line(path,ink,5); line(path,gold,2); line(path,light,.7)
        for j in range(9):
            a=T*j/9; path=[offset((241,194),a,k*16,u(-18,18)) for k in range(5,15)]
            taper(path,6,'#7874ff'); taper(path,3,'#f4ffff'); spark(path[1],11)
    if i in (3,4):
        vine(curve((229,405),(315,292),(195,295),(252,191)),17)
        for s in [-1,1]:
            for k in range(3): petal((248,271+k*19),-1.57+s*(.85+k*.32),u(135,182),27,leafy,s*22)
        if i==3:
            for j in range(11): petal((250,221),-2.94+j*.27,158,38,ice,27)
            oval((250,137),95,30,ink,'#92fafa',5)
            for j in range(13): gem((u(188,308),u(80,146)),u(4,11),8,yellow)
            for k in range(9): petal((250,251),-2.29+k*.18,101,28,ice,-17)
            for q in [(248,63),(223,110),(287,93)]: spark(q,20)
        else:
            for k in range(8): petal((248,254),-1.74+k*.048,201-6*k,45,rose,(-1)**k*(49-k*4))
            for s in [-1,1]:
                for k in range(3): petal((249,263),-1.57+s*(.19+k*.29),126-k*15,24,leafy,29*s)
            for q in [(193,151),(267,113),(299,185),(234,171)]: gem(q,6,8,porcelain)
    if i==5:
        for x,y,z in [(79,159,.46),(420,157,.49),(130,219,.66),(377,231,.7),(243,186,1.04)]: straw(x,y,z,True)
    if i==6:
        for j in range(3):
            path=[(237+(.2*t+1)*t*6*cos(t+j*.43),137+t*8+t*10*sin(t+j*.43)) for t in np.linspace(0,11,225)]
            vine(path,24-j*4)
            for k in range(35,222,12):
                x,y=path[k]; a=atan2(y-190,x-245)+u(-.9,.9)
                if j==1: petal((x,y),a,67,16,leafy,12)
                else: taper(curve((x,y),offset((x,y),a,17),offset((x,y),a,28,12)),12,gold)
        flower((237,137),6,45,yellow)

def stone(x,y,w,h,p=rock):
    # Jagged silhouette with planes cut toward the upper left.
    def at(a,b): return x+w*a,y+h*b
    contour=[at(a*u(.81,1.1),b*u(.8,1.1)) for a,b in [(-1,-.32),(-.66,-.9),(.26,-1),(.83,-.71),(1,.25),(.64,.84),(-.22,1),(-.89,.64)]]
    v=at(-.41,-.48); q=at(.36,-.22); r=at(.24,.64)
    poly(contour,p[0]); poly([*contour[:4],q,v],p[2]); poly([contour[0],v,q,r,contour[6],contour[7]],p[1]); poly([contour[3],contour[4],r,q],mix(p[1],p[0],.43))
    poly([contour[0],contour[1],v,contour[7]],mix(p[1],p[2],.64)); poly([v,q,contour[2]],mix(p[3],p[2],.64))
    for path in [contour[:4],[contour[7],v,q,contour[3]],[q,r,contour[5]]]: taper(path,w*.045,p[3])
    for j in range(round(w)):
        a,b=u(-.72,.72),u(-.59,.47); taper([at(a,b),at(a-u(.01,.11),b+u(.08,.31))],u(.25,1.65),R.choice([p[0],p[1],p[2]]))
    for j in range(int(w/14)):
        a=u(-.63,.62); b=u(-.53,.22); path=[at(a+u(-.095,.095),b+k*.074) for k in range(7)]
        line(path,ink,u(1,3)); taper(path,u(.4,1.4),p[3])

def pit(y):
    oval((250,y+42),411,166,'#51342c')
    for k in reversed(range(1,175)):
        a=k/174; p=[ink,'#411f25','#a34023','#e18e4d']; t=a*2.99; j=int(t)
        oval((250+7*sin(k/12),y+27-28*a),1.87*k,.65*k,mix(p[j],p[j+1],t-j))
    for j in range(270):
        a=u(0,T); r=u(37,354); path=[]
        for t in np.linspace(0,u(.23,1.91),35):
            z=r*exp(-.42*t); path.append((250+z*cos(a+t),y+28-z*.11+z*.35*sin(a+t)))
        taper(path,u(.6,5),R.choice([gold,light,'#8a4223','#54221e','#cd7830']))
    for k in range(29):
        a=u(0,T); r=u(83,287); z=u(3,17); stone(250+r*cos(a),y-45+r*.42*sin(a)-u(0,73),z,z*.8)
    oval((250,y+27),45,12,ink)

def pagoda(x,y,z):
    def at(a,b): return x+a*z,y+b*z
    line([at(0,-108),at(0,0)],gold,3*z)
    for j in range(3):
        w=34-j*6; h=-j*24
        poly([at(-w*.62,h),at(-w*.62,h-24),at(w*.62,h-24),at(w*.62,h)],ink)
        for a in range(-2,3): line([at(a*w*.22,h-6),at(a*w*.22,h-16)],gold,2*z)
        roof=[at(a*w,h-20-19*(1-abs(a))**2-9*a**8) for a in np.linspace(-1,1,30)]
        poly(roof+[at(w*.66,h-14),at(-w*.66,h-14)],ink); line(roof,gold,1.7*z)
        for a in [-1,1]: oval(at(w*a,h-24),1.6*z,3*z,light)

def earth(i):
    if i==7:
        pit(223)
        for j in range(6):
            path=[(250+(24+12*t)*cos(t+j),252-t*15+17*sin(t+j)) for t in np.linspace(.2,12,100)]
            taper(path,u(1,4),R.choice([gold,'#ca6a30',light]))
    if i==8:
        for j in range(33):
            x=u(75,425); stone(x,308-abs(x-250)*.25,u(9,44),u(12,36))
        stone(251,198,154,126)
        for s in [-1,1]:
            for j in range(3):
                path=curve((250,208+j*5),(250+s*99,203),(250+s*139,154+j*5)); line(path,ink,5); line(path,gold,2)
        for r in [48,36,22]: line([(250,206-r),(250+r*.75,206),(250,206+r),(250-r*.75,206),(250,206-r)],gold,2)
        gem((250,206),12,22,yellow); spark((245,193),22)
    if i==9:
        for j in range(8):
            x=u(40,460); stone(x,u(216,328),u(8,32),u(12,35))
        for j in range(19):
            x=250+(-1)**j*(18-j)*9; h=125-abs(x-250)*.55; stone(x,191+h*.4,u(28,48),h*.68)
        oval((250,184),172,39,'#293127',gold,2)
        for x,z in [(170,.86),(326,1),(245,1.35)]: pagoda(x,185,z)
        for j in range(5):
            r=185+j*9; line(ring((250,187),r,r*.37,.1,3.14),gold if j%2 else light,1)
        for j in range(9):
            a=T*j/9; x=250+208*cos(a); y=187+74*sin(a); gem((x,y),5,8); spark((x,y),16)
    if i==10:
        for s in [-1,1]:
            for j in range(4): stone(250+s*(84+19*j),168+j*38,61,52)
            for j in range(4):
                path=curve((250+s*73,153),(250+s*(122+j*9),139),(250+s*(86+19*j),48+j*12)); taper(path,42,ink); taper(path,32,'#b26934'); taper(path,9,light)
        stone(250,196,124,112)
        for s in [-1,1]:
            def at(x,y): return 250+s*x,y
            poly([at(8,200),at(106,157),at(77,221),at(21,226)],ink)
            taper([at(23,206),at(83,184)],15,gold); taper([at(24,204),at(78,185)],7,light)
            for j in range(5): taper([at(57+j*12,251-j*8),at(31+j*9,334-j*11)],24,ink)
            taper(curve(at(34,276),at(69,300),at(98,236)),23,gold); taper(curve(at(39,276),at(69,293),at(98,236)),11,light)
        stone(250,241,37,26); gem((250,147),12,24); spark((247,135),15)
    if i==11:
        for s in [-1,1]:
            stone(250+s*58,320,46,92); stone(250+s*101,158,69,56); stone(250+s*148,209,46,65); stone(250+s*159,274,53,48)
            for j in range(4): stone(250+s*(124+j*21),289,14,29)
        stone(250,214,93,85); stone(250,164,97,51); stone(250,100,54,48)
        for s in [-1,1]:
            taper([(250+s*6,108),(250+s*41,96)],9,jade)
            for j in range(7):
                x=250+s*(82+j*8); h=u(24,73)
                for k in range(4): poly([(x,126-h+k*9),(x-10,149-h+k*9),(x+10,149-h+k*9)],ink)
        for r in [32,23,12]: oval((250,193),r,r,ink,jade,2)
        gem((250,193),12,14,ice); spark((249,190),20)
    if i==12:
        oval((250,184),126,124,ink)
        for j in range(16):
            a=j*T/16; stone(*offset((250,184),a,114),u(31,48),u(35,46),['#141626','#233646','#37606f','#7feacf'])
        for j in range(42):
            a=u(0,T); r=u(32,93); taper(ring((250,184),r,r,a,a+u(1,4)),u(.4,2),R.choice([jade,light,'#137b88']))
        gem((250,184),30,39,ice); spark((241,170),28)
        for j in range(8): gem(offset((250,184),T*j/8,109),6,8,yellow)

def bowl(x,y,w,h,tea=True):
    oval((x,y+h),w*.46,h*.18,ink,gold,2)
    for j in range(115):
        t=j/115; a=(.45+.55*(1-t)**.52)*w
        col=mix('#20536a' if tea else '#6c191a',ink,t*.86)
        line([(x-a,y+h*t),(x+a,y+h*t)],col,h/114+1)
    for f in [.76,.86,.91]: line(ring((x,y+h*f),w*(.45+.55*(1-f)**.52),h*.16,0,pi),gold,2)
    for j in range(11):
        a=pi*(j+1)/12; q=x+w*.82*cos(a),y+h*(.42+.16*sin(a))
        for k in range(5):
            t=T*k/5; taper([q,offset(q,t,w*.065)],w*.044,jade if tea else gold)
    oval((x,y),w,h*.32,'#d7e0c7',gold,2); oval((x,y),w*.94,h*.25,'#67321b',ink,1)
    line(ring((x,y),w*.89,h*.2,0,2.7),gold,1.6)

def steam(x,y):
    for j in range(10):
        a=u(0,T); h=u(76,147); path=[(x+41*cos(a+t*3)+t*17*sin(t*8),y-t*h) for t in np.linspace(0,1,45)]
        taper(path,u(.5,3),R.choice([light,'#cee8de',gold]))

def worm(parts,r,p,eyes=False):
    for j,o in enumerate(parts):
        z=r*(.48+.52*sin((j+1)*1.8/len(parts)))
        for s in [-1,1]:
            x,y=o; taper(curve(o,(x+z*s*1.42,y+z*.45),(x+z*s*1.25,y+1.18*z)),7,gold)
        gem(o,z,z,p)
        if eyes and j!=len(parts)-1:
            oval(o,z*.56,z*.56,ink,gold,2); gem(o,z*.39,z*.39,yellow); oval(o,z*.1,z*.36,ink)
    x,y=parts[-1]
    for s in [-1,1]:
        q=x+s*r*1.1,y-r*1.65
        taper(curve((x+s*.43*r,y-r*.68),(x+s*.39*r,y-r*1.87),q),4,ink); gem(q,4,5,yellow)
        a=x+s*r*.47,y-r*.06; oval(a,r*.215,r*.27,ink,gold,1.6); oval((a[0]-2,a[1]-3),2.6,3,light)
    line(ring((x,y+r*.27),r*.19,r*.11,0,pi),ink,2)

def lion():
    pit(306)
    for s in [-1,1]:
        def pt(a,b): return 250+s*a,b
        base=pt(39,172); shoulder=pt(120,54)
        for j in range(5):
            a=pt(205-j*27,77+j*39); b=pt(178-j*27,116+j*39)
            path=curve(a,pt(161-j*23,71+j*35),b)
            poly([base,shoulder]+path,ink); taper([shoulder,b],8,'#3c3873'); taper([shoulder,b],2,jade); line(path,'#5177a6',1.5)
        path=[base,shoulder,pt(205,77)]; taper(path,15,ink); taper(path,4,jade)
        for j in range(46):
            a=-1.5+3.8*j/46; q=pt(75*cos(a),192+77*sin(a)); end=pt(92*cos(a)+u(-14,14),167+119*sin(a))
            taper(curve((250,201),q,end),30,R.choice([ink,'#1a4951','#296974','#184056']))
        gem(pt(85,247),28,25,leafy)
        for j in range(4): taper(curve(pt(68+j*11,249),pt(64+j*12,269),pt(56+j*10,281)),11,jade)
        gem(pt(44,156),18,19,rock)
    gem((250,195),58,53,rock)
    for s in [-1,1]:
        taper([(250+9*s,203),(250+51*s,176)],23,ink); taper([(250+13*s,202),(250+44*s,188)],8,gold)
        taper([(250+22*s,224),(250+24*s,251)],11,light); gem((250+14*s,219),19,15,rock)
        for j in range(4): taper(curve((250+16*s,218+j*3),(250+53*s,212+j*7),(250+73*s,214+j*10)),1.5,light)
    poly([(236,209),(264,209),(250,223)],ink)

def feast(i):
    if i==13:
        bowl(241,246,135,78,False)
        worm([(324,237),(310,224),(296,209),(268,205),(239,219),(205,219),(188,192),(197,164),(218,142)],42,porcelain)
        for q in [(279,128),(158,137),(296,104),(336,167)]: gem(q,8,11,yellow)
    if i==14:
        for j,p in enumerate([rose,leafy,ice,yellow]):
            o=offset((250,185),T*j/4+.81,128); gem(o,30,37,p)
            for k in range(4): line(ring(o,40+k*3,39+k*3,j*pi/2,j*pi/2+2),p[3],1)
        parts=[(250+105*cos(a),185+86*sin(a)) for a in np.linspace(-.96,3.96,18)]+[(205,149),(230,174),(260,177)]
        worm(parts,33,['#2d1036','#97374e','#fa9a5b','#fff2cc'])
    if i==15:
        for s in [-1,1]:
            for k in range(8): petal((250,195),-1.58+s*(.64+k*.24),177-8*k,27,ice,s*24)
        worm([(286,296),(246,290),(209,270),(201,230),(227,205),(269,202),(297,173),(291,134),(256,111),(213,121)],32,['#1c0b29','#552859','#b44456','#ffcf8f'],True)
    if i==16:
        steam(244,195)
        oval((248,307),165,32,'#184556',gold,3); bowl(248,195,132,105)
        for j in range(5): petal((229,191),-2.65+j*.58,u(82,145),22,leafy,16)
        for j in range(7): petal((u(168,312),u(190,205)),u(-.35,.28),29,6,leafy,3)
    if i==17:
        path=curve((63,0),(206,146),(297,30),(461,114)); vine(path,14)
        for k in range(4,29,3): petal(path[k],u(-1.2,2.6),u(71,109),23,leafy,14)
        for x,y,z in [(142,137,.66),(349,144,.71),(238,125,1.1)]:
            vine(curve(min(path,key=lambda q:abs(q[0]-x)),(x+12,y-21),(x,y)),6)
            gem((x,y+91*z),65*z,78*z,yellow); gem((x,y+22*z),35*z,43*z,rose)
            for k in range(6): petal((x,y-7*z),.23+k*.53,51*z,14*z,rose,13*z)
            for k in range(3): line(ring((x,y+51*z+k*4),55*z,15*z,.1,3),[ink,gold,red][k],4*z)
            gem((x,y+69*z),9*z,12*z,ice)
            for k in range(7): taper([(x+k-3,y+76*z),(x+u(-10,10)*z,y+128*z)],2,red)
    if i==18:
        for w,c in [(25,ink),(17,'#8d2523'),(3,gold)]: line([(133,257),(133,92),(178,49),(322,49),(367,92),(367,257)],c,w)
        for j in reversed(range(3)):
            y=126+j*57; oval((250,y+47),116,26,ink,gold,2)
            for k in range(238):
                t=(k-119)/119; h=25*(1-t*t)**.5; line([(131+k,y),(131+k,y+46+h)],mix('#bd3921','#320d1c',abs(t+.16)*.82),1.2)
            for k in [3,10,42,46]: line(ring((250,y+k),119,25,0,pi),gold,1.6)
            for a in np.linspace(.38,2.76,12):
                x=250+116*cos(a); b=y+25*sin(a)+26; line([(x,b-12),(x+9,b),(x,b+12),(x-9,b),(x,b-12)],gold,1.2); oval((x,b),3,4,light)
        oval((250,126),123,28,'#711619',gold,2); oval((250,116),108,27,'#b8331b',gold,2)
        for r in [90,69,41]: oval((250,114),r,r*.22,None,gold,1)
        gem((250,94),19,21,yellow); gem((250,174),17,26,leafy)
        for k in range(22): taper([(250,197),(250+u(-18,21),u(253,283))],3,R.choice([red,'#ff7933','#981120']))
    if i==19:
        for j in range(14): petal((250,334),-2.99+j*.22,u(135,243),21,leafy,u(-47,47))
        for s in [-1,1]:
            path=curve((250,239),(250+86*s,22),(250+142*s,109)); line(path,gold,3)
            for j in range(9,29):
                x,y=path[j]; petal((x,y),1.2+s*((-1)**j*.5),26,6,yellow,3)
        gem((250,235),99,91,leafy); oval((250,163),86,32,ink,gold,3); oval((250,148),72,31,'#c58537')
        for j in range(410):
            a=u(0,T); r=u(.1,1)**.5; x=250+r*75*cos(a); y=150+31*r*sin(a)-31*(1-r); oval((x,y),5,3,R.choice([light,'#fcdb95','#faf3de']),'#b48547',.55)
        for j in range(11): petal((250,316),-2.44+j*.174,139,19,leafy,8)
        line(ring((250,193),88,21,0,pi),red,6); gem((250,213),13,14,yellow)
    if i==20: lion()
    if i==21:
        steam(239,184); oval((250,268),182,58,'#1d4661',gold,3); oval((250,260),182,52,'#cacaaa',gold,2); oval((250,259),154,36,'#225556',ink,2)
        for j in range(24):
            a=u(0,T); petal((250+89*cos(a),250+26*sin(a)),a,75,14,leafy,10)
        roast=['#43111a','#95271a','#e77826','#ffd87d']
        for s in [1,-1]:
            x=250+s*108; line([(x,188),(x+s*42,115)],light,17)
            for k in [-1,1]: gem((x+s*42+k*8,115+5*s*k),13,12,porcelain)
            taper([(x+s*31,141),(x,210)],24,roast[1],78); gem((x,208),44,56,roast)
            if s==1:
                gem((249,208),109,78,roast)
                for j in range(3): taper(curve((224+21*j,138),(241+21*j,161),(229+21*j,185)),5,'#903517')
                gem((276,239),66,35,roast)
        for j in range(80):
            x,y=u(110,371),u(174,271); line([(x,y),(x+3,y+2)],R.choice([light,gold,'#73261b']),1.5)
        for q in [(144,172),(302,223),(201,145)]: spark(q,18)

if __name__=='__main__':
    for i,name in enumerate(NAMES):
        sky(i)
        (wood if i<7 else earth if i<13 else feast)(i)
        finish(name)
