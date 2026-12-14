"""Wind, light and theft: original procedural paintings. Pillow and NumPy."""
from math import sin, cos, pi, hypot, comb
from pathlib import Path
import random
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageColor

OUT = Path(__file__).resolve().parents[1] / 'assets/images/cards'
S = 2
W, H = 500*S, 380*S
Y, X = np.mgrid[:H, :W].astype('f') / S
ink, gold, ivory, rust, red = '#09121f', '#ffc46b', '#fffee2', '#8e4e33', '#eb523f'
rand = random.Random()
U = rand.uniform


def rgb(c):
    return ImageColor.getrgb(c) if isinstance(c, str) else c


def blend(a, b, t):
    return tuple(round(i*(1-t)+j*t) for i, j in zip(rgb(a), rgb(b)))


def pts(p):
    return [(round(x*S), round(y*S)) for x, y in p]


def line(p, c, w=1):
    draw.line(pts(p), c, max(1, round(w*S)), joint='curve')


def poly(p, c, edge=None, w=1):
    draw.polygon(pts(p), c)
    if edge:
        line(p+[p[0]], edge, w)


def oval(x, y, a, b, c, edge=None, w=1):
    draw.ellipse(pts([(x-a, y-b), (x+a, y+b)]), c, edge, max(1, round(w*S)))


def bez(p, n=40):
    degree = len(p)-1
    return [(sum(pt[0]*k for pt, k in zip(p, ks)), sum(pt[1]*k for pt, k in zip(p, ks)))
            for t in (j/n for j in range(n+1))
            for ks in [[comb(degree, i)*t**i*(1-t)**(degree-i) for i in range(degree+1)]]]


def arc(p, c, w=1, taper=0):
    curve = bez(p)
    if not taper:
        line(curve, c, w)
        return
    for i in range(len(curve)-1):
        line(curve[i:i+2], c, w*sin(pi*(i+.5)/(len(curve)-1))**taper)


def gem(x, y, a, b, c, edge=gold, base=ink):
    oval(x, y, a, b, base, edge, 1.6)
    for i in range(24):
        t = i/24
        oval(x-a*.22*t, y-b*.4*t, a*(.92-.91*t), b*(.92-.91*t), blend(base, c, t**.8))
    oval(x-a*.23, y-b*.42, a*.17, b*.12, ivory)
    arc([(x-.74*a,y+.36*b),(x,y+1.4*b),(x+.8*a,y+.3*b)], c, 1.7, 1)


def star(x, y, r, c=ivory):
    poly([(x+r*cos(t)*k, y+r*sin(t)*k) for i in range(8)
          for t,k in [(pi*i/4, .16 if i%2 else (1.6 if i%4==0 else 1))]], c)


def ribbon(p, q, a, b, edge=None, n=20):
    left, right = bez(p), bez(q)
    def strip(t):
        return [(x+t*(u-x),y+t*(v-y)) for (x,y),(u,v) in zip(left,right)]
    for i in range(n):
        poly(strip(i/n)+strip((i+1)/n)[::-1], blend(a,b,i/(n-1)))
    if edge:
        line(left,edge,1.35)


def gust(p, width, col, num=9):
    for j in range(num):
        dy=U(-width,width)
        path=[(x+U(-4,4), y+dy*U(.55,1.2)) for x,y in p]
        arc(path, (*rgb(col), rand.randint(45,185)), U(.6,2.7), 1.4)
    arc(p, col, 2.2, .6)


def leaf(x,y,dx,dy,r,a,b):
    m=hypot(dx,dy)
    nx,ny=-dy*r/m,dx*r/m
    mid=(x+dx*.46,y+dy*.46)
    ribbon([(x,y),(mid[0]-nx,mid[1]-ny),(x+dx,y+dy)],
           [(x,y),(mid[0]+nx*1.45,mid[1]+ny*1.45),(x+dx,y+dy)],a,b)
    arc([(x,y),mid,(x+dx,y+dy)],blend(a,ivory,.48),1,.6)


def field(scale, squeeze=1):
    arr = noise.standard_normal((int(380/scale*squeeze)+2,int(500/scale)+2), dtype=np.float32)
    return np.asarray(Image.fromarray(arr).resize((W,H),Image.Resampling.BICUBIC))


def pic(a):
    return Image.fromarray(np.clip(a,0,255).astype('uint8'))


def start(index, color, pos):
    global im, draw, noise, hue, pale, shade, cloud
    noise = np.random.default_rng(2913+index)
    rand.seed(index+754)
    hue=color
    shade=blend(ink,hue,.34)
    pale=blend(hue,ivory,.63)
    cloud=sum(field(k,2.3)*(k/55)**.34 for k in (80,41,19,9,4,2))
    l = np.exp(-((X-pos[0])/177)**2-((Y-pos[1])/123)**2)
    sky = (.19+.46*l+.16*Y/380+cloud*.043*(.52+l))
    im=pic(sky[...,None]*rgb(hue)+np.array([1,7,22])+l[...,None]**2*[46,28,12])
    draw=ImageDraw.Draw(im,'RGBA')
    for j in range(3):
        path=[]
        h=U(70,165)
        for x in range(-5,509,2):
            h=h*.92+U(-9,18)
            y=239+48*j-h*(.38+abs(x-250)/184)+10*sin(x/11+j)+31*cos(x/37+j*14)
            path.append((x,y))
        col=blend(shade,ink,j*.4)
        poly(path+[(510,400),(-10,400)],(*col,160+32*j))
        for x,y in path:
            line([(x,y),(x-U(-5,10),y+U(1,58))],(*rgb(hue),rand.randint(10,39)),U(.4,1.9))
            if rand.random()<.13:
                h=U(6,15)*(j+1)
                for n in range(7):
                    u=y-h+n*h/7
                    poly([(x,u),(x-h*n*.045,u+h*.32),(x+h*n*.04,u+h*.27)],col)
    mist=np.exp(-((Y-255)/73)**2)*np.maximum(0,.38+cloud*.21)
    im=pic(np.asarray(im)+mist[...,None]*rgb(shade))
    draw=ImageDraw.Draw(im,'RGBA')


def finish(name):
    for _ in range(380):
        x,y=U(0,500),U(0,380)
        k=U(.1,1)**5
        color=rand.choice((gold,hue,pale))
        line([(x,y),(x+k*4,y-k*3)],(*rgb(color),rand.randint(70,253)),.4+1.4*k)
        if k>.98:
            star(x,y,U(2,5),color)
    def grain():
        return field(20)*.93+field(4)*.46+field(1.25)*.33
    a=np.asarray(im)[np.clip(((Y+grain())*S).astype(int),0,H-1),
                     np.clip(((X+grain())*S).astype(int),0,W-1)].astype('f')
    lit=pic(np.maximum(a-130,0)*(.55 if name in ('FengHuaGu','GuangHongGu','BaoYueGuangWangGu','DuBoGu') else 1.75))
    for r,g in [(3,.41),(15,.57),(39,.34)]:
        a+=np.asarray(lit.filter(ImageFilter.GaussianBlur(r*S)))*g
    a*= (1.06+.037*cloud+field(4)*.035-.38*((X-250)/274)**2-.26*((Y-189)/205)**2)[...,None]
    a+=(field(1)*7)[...,None]
    out=pic(a).resize((500,380),Image.Resampling.LANCZOS).convert('RGBA')
    out.save(OUT/(name+'.png'))


def scatter(count, c):
    for _ in range(count):
        k=U(.2,1)
        leaf(U(22,476),U(25,345),36*k,U(-22,21),8*k,c,shade)


def swallow():
    for i in range(12):
        t=i/11
        x,y=55+t*147,206+84*sin(t*pi)-32*t
        if i in (6,8,10):
            arc([(x,y),(x-48,y+56),(x+12,y+76)],ink,8,1)
        gem(x,y,10+37*t,14+43*t,hue,gold)
    for j in range(2):
        arc([(217,143),(111,52-j*57),(49,145),(116,105+j*12)],gold,3,.6)
        leaf(214,153,-96,-46-j*47,21,pale,shade)
    gem(224,169,73,72,hue)
    gem(258,183,52,54,rust)
    oval(266,181,39,43,ink,pale,2)
    for j in range(14):
        t=j*pi/7
        poly([(266+cos(t+d)*r,181+sin(t+d)*r) for d,r in [(-.16,40),(.16,41),(0,26)]],gold)
    gem(209,139,22,20,gold,ink)
    oval(210,139,5,14,ink)
    for i in range(10):
        y=i*41
        gust([(267,182),(396,180),(295,y),(536,y-80)],i+2,pale if i%3 else hue,4)
    star(272,181,17)


def tornado():
    for j in range(7):
        x=U(99,418)
        line([(x,0),(x-20,40),(x+2,41),(x-49,117)],pale,U(.4,1.7))
    for i in range(83):
        t=i/82
        y=18+310*t
        x=250+31*sin(t*6)-36*t
        r=200*(1-t)**3+25+15*sin(t*pi)+U(-9,9)
        p=[(x-r,y-19),(x-r*.87,y+28),(x+r*.41,y+72),(x+r,y-30)]
        q=[(x-r*.79,y-5),(x,y+68),(x+r*.67,y+46),(x+r*.73,y-4)]
        c=blend(shade,pale,U(.05,.79))
        ribbon(p,q,c,ink,rand.choice([hue,c,shade]))
        if i%6==0:
            gust([(x-r*1.42,y-37),*p[1:3],(x+r*1.7,y-64)],4,pale,4)
    for _ in range(88):
        x,y=U(20,480),U(74,361)
        s=U(1,11)
        poly([(x,y),(x+s,y-s*.3),(x+s*.5,y+s*.65),(x-s,y+s)],ink,shade)
    gust([(38,361),(116,320),(282,345),(411,311)],14,hue,21)


def chase():
    for i in range(9):
        y=U(225,440)
        gust([(-5,y),(103,y-20),(341,219),(530,y-336)],12,hue,5)
    for j,(x,y) in enumerate([(454,272),(153,338),(258,24),(55,86)]):
        root=(269,183)
        mid=((x+269)/2,(y+183)/2)
        left=[root,(mid[0]+61,mid[1]-89),(x,y)]
        right=[root,(mid[0]-97,mid[1]+31),(x,y)]
        ribbon(left,right,pale,shade,gold)
        for i,pt in enumerate(bez(left,15)[1:]):
            arc([root,bez(right,15)[i],pt],(*rgb(pale),144),.9)
    for i in range(13):
        k=i/12
        r=8+16*k*k
        gem(75+211*k,251-35*k-42*k*k,r*1.5,r,hue,gold)
    gem(284,168,48,39,hue)
    for j in range(2):
        arc([(310,145),(295+j*130,56),(467,82-j*44)],gold,2.5,.7)
        gem(309+j*25,136+j*20,21,19,gold,ink)
    star(347,147,12)


def fan():
    gust([(41,29),(145,222),(531,-73),(484,225)],22,hue,25)
    def at(i,r):
        t=-2.81+i*.102
        return (260+r*cos(t),297+r*sin(t))
    for i in range(23):
        c=blend(shade,pale,.76 if i%2 else .34)
        for r,R,a in [(0,247,rust),(87,244,c),(214,217,gold),(228,240,shade),(98,101,gold)]:
            poly([at(i,r),at(i,R),at(i+1,R),at(i+1,r)],a)
        line([at(i,0),at(i,247)],gold if not i%2 else ink,1.6)
        for j in range(10):
            h=U(0,24)+34*sin(.42*i)**2
            x,y=at(i+j/10,109+h)
            line([(x,y),at(i+j/10,103)],(*rgb(ink),164),2)
        if i%2:
            star(*at(i+.5,233),3)
    for i in (0,23):
        line([at(i,-24),at(i,252)],rust,10)
        line([at(i,-24),at(i,252)],gold,3)
    for j in range(19):
        arc([(259,296),(284,340),(353,299),(383+U(-12,12),368)],red if j%3 else gold,2)
    gem(260,297,14,14,red)
    gust([(31,251),(128,337),(433,241),(478,91)],7,pale)


def bamboo():
    oval(307,123,70,70,(*rgb(pale),176),ivory)
    for x0,dx,w in [(351,112,16),(176,-142,21),(100,156,33),(30,66,9)]:
        for j in range(6):
            x,y=x0+dx*j/5,394-82*j
            for z in range(w):
                c=blend(ink,hue,.73*(z/w)**3)
                line([(x+z,y),(x+dx/5+z,y-82)],c,1.8)
            arc([(x-3,y),(x+w*.6,y+4),(x+w+4,y-2)],pale,2)
            if j in (1,3,4):
                h=U(-90,90)
                arc([(x,y),(x+30,y-31),(x+h,y-70)],ink,4,.8)
                for i in range(9):
                    leaf(x+h+U(-15,12),y-70+U(-8,8),U(18,103),U(-28,54),U(6,14),rand.choice((hue,pale,shade)),ink)
    for j in range(3):
        gust([(12,250+31*j),(138,89),(389,359),(530,62+j*54)],8,pale,6)
    scatter(12,gold)


def vortex():
    for i in range(87):
        t=U(0,2*pi)
        r=U(112,280)
        def spiral(offset):
            path=[]
            for j in range(91):
                k=j/90
                a=t+5*k
                d=r*(1-k)**1.3+13+offset*sin(k*pi)
                path.append((245+d*cos(a),191+.72*d*sin(a)-.24*d*cos(a)))
            return path
        c=blend(shade,pale,U(0,1))
        poly(spiral(0)+spiral(U(5,39))[::-1],(*c,135))
        line(spiral(0),c,U(.5,2))
    gem(245,191,17,15,gold,ivory)
    star(245,191,23)
    scatter(31,gold)


def gale():
    for i in range(13):
        y=U(10,382)
        gust([(-20,y-68),(211,y+113),(371,y+26),(528,y-20)],9,pale,3)
    poly([(0,395),(0,322),(95,290),(182,310),(248,376),(330,398)],ink)
    p=[(75,318),(173,251),(34,117),(431,113)]
    q=[(159,322),(154,263),(85,151),(431,113)]
    ribbon(p,q,shade,ink,gold)
    for i in range(23):
        x,y=bez(p,27)[i+3]
        h=U(-95,41)
        b=[(x,y),(x+14,y+h),(x+94,y+h+28)]
        arc(b,ink,U(4,12),.86)
        for _ in range(41):
            u=x+U(36,141)
            v=y+h+U(4,27)+.0018*(u-x)**2
            arc([(u,v),(u+30,v+12),(u+U(30,93),v+7)],rand.choice([ink,ink,shade,blend(ink,hue,.16)]),U(1,6),.6)
    scatter(48,gold)
    gust([(0,131),(100,257),(424,294),(525,199)],16,pale)


def flower():
    arc([(142,413),(296,311),(206,249),(248,180)],ink,16)
    leaf(217,298,-122,-70,35,hue,ink)
    leaf(217,293,153,-63,46,pale,ink)
    gust([(29,265),(180,355),(541,180),(404,40)],16,pale,15)
    for j in range(4):
        for i in range(11):
            t=i*2*pi/11+j*1.4
            def pt(a,r):
                d=r*(145-27*j)*U(.93,1.05)
                return (249+cos(t+a)*d,178+.79*sin(t+a)*d-.21*d)
            end=pt(.35,1)
            l=[(249,178),pt(-.6,.53),pt(-.18,1.12),end]
            r=[(249,178),pt(.47,.5),pt(.82,1),end]
            ribbon(l,r,'#fdbdad','#800932',ivory)
            for k in range(5):
                arc([(249,178),pt(-.46+k*.21,.54),end],(255,214,170,135),.65,.6)
    for i in range(95):
        t=U(-pi,pi)
        r=U(1,33)
        x,y=249+r*cos(t),177+r*sin(t)
        line([(249,178),(x,y)],rust)
        oval(x,y,2,2,gold)
    scatter(25,'#fe87ab')


def escape():
    for i in range(16):
        y=U(80,365)
        gust([(-30,y+90),(175,y),(356,199),(530,y-170)],7,hue,5)
    for i in (3,2,1,0):
        x,y=322-i*56,107+i*26
        def path(p):
            return [(x+a,y+b) for a,b in p]
        c=blend(ink,hue,i*.24)
        for j in range(3):
            arc(path([(0,35),(-49,18),(-111,47+j*18),(-205,42+j*34)]),red if i==0 else c,8,1)
        poly(path([(0,24),(-80,55),(-167,111),(-91,88),(-182,160),(-79,129),(-131,198),(-43,123),(8,91),(-19,68),(10,37)]),c,hue)
        poly(path([(-64,93),(45,83),(9,148),(6,167),(-7,137),(9,108),(-83,130)]),c)
        poly(path([(-19,39),(-69,102),(47,77),(64,66),(-34,75),(3,48)]),c,pale)
        oval(x,y+21,19,22,c)
        poly(path([(-64,21),(-7,-11),(55,8),(17,14),(-10,15)]),c,gold)
        line(path([(-18,35),(2,40),(14,32)]),red,4)
    scatter(22,gold)
    gust([(13,361),(195,283),(464,212),(529,11)],8,pale)


def prism():
    colors=['#d64056','#fa873f','#ffdb58','#4fce86','#3bc5f7','#6284de','#b36add']
    for j,c in enumerate(colors):
        h=24*j
        ribbon([(254,194),(372,77+h),(449,-19+h),(548,37+h)],
               [(254,194),(372,101+h),(449,5+h),(548,61+h)],c,blend(c,ink,.21),c)
        gust([(253,196),(377,77+h),(449,-19+h),(548,37+h)],4,c,4)
    gust([(-4,271),(120,230),(206,208),(255,194)],9,ivory,20)
    for a,b,c in [((238,52),(134,242),'#388fb9'),((238,52),(348,240),'#7843ab'),((134,242),(348,240),'#552366')]:
        poly([a,b,(252,193)],(*rgb(c),199),pale,2)
        for j in range(13):
            t=U(0,1)
            line([(252,193),(a[0]*(1-t)+b[0]*t,a[1]*(1-t)+b[1]*t)],(255,255,244,68),U(.5,2))
    poly([(134,242),(252,289),(348,240),(252,193)],(128,207,255,119),ivory)
    star(252,193,49)
    for _ in range(29):
        star(U(120,406),U(54,290),U(1,9))


def emerald():
    for i in range(116):
        t=U(0,2*pi)
        d=U(70,258)
        x,y=cos(t),sin(t)
        line([(250,180),(250+d*x,180+d*y)],(*rgb(hue),rand.randint(50,172)),U(.4,4))
    for j in range(3):
        for i in range(8):
            t=i*pi/4+.45*j
            r=124-24*j
            leaf(250,180,r*1.24*cos(t),r*sin(t),33-j*4,rand.choice((gold,hue,pale)),ink)
    points=[(250+66*cos(j*pi/4),175+97*sin(j*pi/4)) for j in range(8)]
    for i,a in enumerate(points):
        b=points[i-1]
        poly([a,b,(242,190)],blend('#064330',hue,U(.15,.93)),gold,1)
    gem(250,180,41,57,'#a5ff50',pale,'#026536')
    star(239,162,34)
    for x,y in points:
        gem(x,y,5,6,gold,ivory)


def moon():
    for j in range(4):
        r=111+6*j
        oval(252,150,r,r,None,(*rgb(gold),160),.7)
    for j in range(104):
        t=j*pi/52
        line([(252+cos(t)*116,150+sin(t)*116),(252+cos(t)*129,150+sin(t)*129)],gold)
    gem(252,150,104,104,pale,gold,'#27578a')
    for j in range(2):
        s=1 if j else -1
        for i in range(6):
            x=252+s*(158-i*14)
            y=107+30*i
            ribbon([(252,293),(x,262),(x,y)],[(252,293),(x+56*s,289),(x,y)],ivory,rust,gold)
        for i in range(7):
            t=i*1.2
            x,y=252+s*(43+19*i),273-i**2*1.9
            gem(x,y,7,9,pale,gold)
            for k in range(i*2):
                oval(x,y+13+k*6,1.8,2,gold)
            gem(x,y+19+i*12,4,9,hue)
    ribbon([(194,79),(172,242),(350,201),(337,110)],[(194,79),(112,252),(362,306),(337,110)],ivory,gold,ivory)
    star(252,142,31)
    gem(252,284,26,35,hue,gold)
    for j in range(5):
        gust([(38,339),(161,283+j*9),(296,395),(474,282+j*8)],3,gold,3)


def hood():
    oval(218,144,117,117,(*rgb(red),116),gold)
    for j in range(12):
        gust([(240,180),(319,212),(441,59+11*j),(531,116+j*14)],5,red,3)
    for s in (-1,1):
        def mirror(p):
            return [(236+s*x,y) for x,y in p]
        p=mirror([(-10,44),(59,32),(69,175),(164,195),(200,369)])
        q=mirror([(-10,44),(-29,225),(-30,337),(-29,401)])
        ribbon(p,q,shade,ink,gold)
        for i in range(11):
            arc(mirror([(6,91),(35,159),(50+i*10,216),(66+i*15,421)]),ink,8,.8)
    oval(235,146,59,87,ink)
    for s in (-1,1):
        p=[(235,67),(235+s*62,50),(235+s*78,183),(235+s*153,292)]
        q=[(235,87),(235+s*78,118),(235+s*48,214),(235+s*153,292)]
        ribbon(p,q,shade,ink,gold)
        leaf(235+s*9,146,s*31,-13,7,'#f2bc62',red)
        arc([(235+s*6,139),(235+s*15,123),(235+s*50,121)],shade,6,1)
    for j in range(6):
        ribbon([(170,143+j*7),(216,176+11*j),(314,157+j*4)],[(170,153+j*7),(198,209+12*j),(314,161+j*6)],shade,ink)
    ribbon([(121,201),(200,286),(329,216)],[(121,201),(196,344),(329,216)],red,'#410e1b',gold)
    gem(205,255,16,18,gold)
    star(261,139,7)


def pearl():
    for i in range(10):
        oval(223,304,144-i*12,27-i*2,None,(*rgb(gold),146),.8)
    for j in range(21):
        x=U(134,288)
        arc([(x,306),(U(90,338),243),(218,208)],gold,U(.7,2),.9)
    gem(221,212,61,61,pale,ivory,shade)
    star(194,176,22)
    # A gloved hand pinches the pearl from its resting place.
    for i in range(4):
        p=[(404,95+i*13),(319,85+i*7),(241,71+i*16),(156+i*18,105+i*9),(143+i*7,206+i*6)]
        q=[(404,129+i*18),(305,127+i*17),(229,102+i*15),(179+i*12,149+i*9),(143+i*7,206+i*6)]
        ribbon(p,q,shade,ink,gold)
    ribbon([(402,141),(320,151),(321,211),(258,247)],[(416,178),(335,186),(306,265),(258,247)],shade,ink,gold)
    poly([(343,83),(514,-36),(530,166),(383,203)],ink,shade,3)
    for j in range(6):
        arc([(342+j*7,84-j*4),(380+j*5,104),(384+j*8,200-j*3)],gold if j%2 else rust,4)
    gem(361,138,15,19,red)
    gust([(130,291),(330,240),(412,356),(492,294)],9,hue)


def dice():
    for i in range(16):
        t=U(0,pi*2)
        x,y=247+cos(t)*189,185+sin(t)*139
        r=U(8,24)
        gem(x,y,r,r*.8,gold,rust,rust)
        poly([(x-r*.3,y-r*.3),(x+r*.3,y-r*.3),(x+r*.3,y+r*.3),(x-r*.3,y+r*.3)],ink,gold)
    dots=[[(0,0)],[(-1,-1),(1,1)],[(-1,-1),(0,0),(1,1)],[(i,j) for i in (-1,1) for j in (-1,1)],[(i,j) for i in (-1,1) for j in (-1,1)]+[(0,0)],[(i,j) for i in (-1,1) for j in (-1,0,1)]]
    for x,y,r,t,nums in [(328,134,83,-.28,[5,6,4]),(184,203,110,.22,[3,1,2])]:
        v=[(x+r*cos(t+j*pi/3-pi/2),y+r*sin(t+j*pi/3-pi/2)) for j in range(6)]
        for i,n in enumerate(nums):
            a,b,c=v[2*i-1:2*i+2] if i else (v[5],v[0],v[1])
            poly([(x,y),a,b,c],['#eedaba','#a67452','#d3b28f'][i],gold,2)
            for u,w in dots[n-1]:
                px=x+(.5+.27*u)*(a[0]-x)+(.5+.27*w)*(c[0]-x)
                py=y+(.5+.27*u)*(a[1]-y)+(.5+.27*w)*(c[1]-y)
                z=r*(.19 if n==1 else .096)
                oval(px,py,z,z*.9,'#a00820' if n in (1,4) else ink,rust,1.5)
                arc([(px-z,py),(px,py+1.47*z),(px+z,py)],ivory,1,.6)
    gust([(7,316),(187,401),(362,324),(504,103)],8,gold,8)


def claw():
    for i in range(17):
        x=U(20,155)
        gust([(x,400),(x+118,225),(40,131),(193,80)],10,hue,3)
    ribbon([(0,223),(148,240),(180,53),(316,76)],[(85,415),(157,313),(315,215),(316,76)],shade,ink,gold)
    for i in range(4):
        x=291+i*31
        y=42+i*i*10
        p=[(189+i*17,166+i*20),(x,y),(x+76,y+17),(x+29,y+128-i*6)]
        q=[(204+i*16,223+i*17),(x,y+63),(x+39,y+33),(x+29,y+128-i*6)]
        ribbon(p,q,shade,ink,pale)
        arc([p[0],(x,y+24),p[-1]],hue,2,1)
        leaf(x+37,y+96-i*6,-15,52,8,pale,shade)
    ribbon([(212,212),(250,287),(295,276),(344,243)],[(120,281),(255,374),(318,299),(344,243)],shade,ink,pale)
    for i in range(6):
        x,y=103+i*19,236-i*11
        gem(x,y,14,18,hue,pale)
    gem(325,214,30,29,gold,ivory,rust)
    star(313,209,16)


def invisible():
    for i in range(6):
        r=114+8*i
        oval(249,196,r,r,None,(*rgb(hue),160),1)
    for i in range(120):
        t=pi*i/60
        line([(249+r*cos(t),196+r*sin(t)) for r in (147,158 if i%5 else 168)],pale)
    # Open palm with a transparent interior through which the landscape shows.
    outline=[(195,371),(192,308),(152,247),(96,188),(91,170),(105,163),(128,171),(174,207),
             (157,89),(162,72),(177,66),(190,76),(213,171),(210,53),(219,36),(233,33),(243,46),(251,161),
             (270,66),(278,53),(294,53),(302,68),(292,176),(324,109),(336,100),(350,104),(353,118),
             (326,208),(320,254),(291,309),(302,378)]
    poly(outline,(*rgb(ink),129),pale,3)
    for k in range(3):
        line([(239+(x-239)*(1-.03*k),205+(y-205)*(1-.028*k)) for x,y in outline],hue,1)
    for i in range(29):
        x,y=rand.choice(outline)
        star(x,y,U(1,5))
    for j in range(2):
        arc([(169,202),(251,151+112*j),(302,202)],gold,3,.8)
    gem(235,202,27,29,hue,pale)
    oval(235,202,5,17,ink,gold)
    arc([(182,213),(215,229),(233,298)],hue,3,.8)
    arc([(193,241),(258,301),(312,217)],hue,2,.6)
    gust([(55,344),(130,393),(332,290),(476,122)],6,gold)


def hidden():
    for j in range(6):
        r=65+10*j
        arc([(37,98),(250,98-r),(460,98)],gold,2,.6)
    for j in (1,-1):
        arc([(78,91),(254,91+78*j),(419,91)],pale,6,1)
    gem(249,91,36,39,gold,ivory)
    oval(249,91,6,24,ink)
    for i in range(29):
        x=U(80,420)
        poly([(250,93),(x,370),(x+U(5,14),370)],(255,222,138,16))
    oval(249,171,23,22,ink)
    poly([(244,136),(177,176),(323,176)],ink,gold)
    body=[(237,190),(194,207),(183,257),(137,301),(214,272),(198,353),(246,321),(321,364),(298,271),(358,303),(311,239),(298,209),(261,189)]
    poly(body,ink,hue)
    for j in range(75):
        y=U(203,354)
        x=U(192,281)
        line([(x,y),(x+U(22,176),y-U(2,18))],rand.choice((shade,hue,ink)),U(1,4))
    for i in range(45):
        x,y=U(266,439),U(143,323)
        leaf(x,y,U(10,34),-U(1,32),6,ink,shade)
    gust([(60,203),(227,365),(454,229),(416,126)],8,pale)


def ghosts():
    for x,y,r in [(89,192,43),(403,135,48),(250,122,84)]:
        for j in range(17):
            dx=U(-r,r)
            arc([(x+dx,y+17),(x+dx*1.4,y+117),(x-r,291),(x+U(-46,165),346)],rand.choice((shade,hue,ink)),U(2,11),1)
        for s in (1,-1):
            ribbon([(x,y-r*.7),(x+s*r*1.5,y-r),(x+s*r*.39,y+r),(x+s*r*.17,y+r*1.4)],
                   [(x,y-r*.7),(x-s*r*.29,y),(x+s*r*.17,y+r*1.4)],hue,ink,pale)
            leaf(x+s*r*.12,y+r*.28,s*r*.52,-r*.23,r*.19,ivory,hue)
            arc([(x+s*r*.33,y+r*.36),(x+s*r*.46,y+r*.72),(x+s*r*.23,y+r*1.09)],ink,5,.8)
        oval(x,y+.8*r,r*.09,r*.22,ink)
    for i in range(7):
        gust([(12,340+i*5),(180,196+i*22),(360,428),(508,237+i*7)],6,hue,4)


def mask():
    for s in (1,-1):
        def p(coords):
            return [(251+s*x,y) for x,y in coords]
        for j in range(12):
            arc(p([(102,156),(201,112),(172,343),(281,199+j*5)]),red if j%3 else gold,3)
        outer=p([(0,88),(57,96),(123,31),(110,142),(118,215),(0,319)])
        inner=p([(0,88),(0,319)])
        ribbon(outer,inner,'#d8bda0' if s==1 else shade,'#594144' if s==1 else ink,gold)
        ribbon(p([(7,191),(31,138),(92,141)]),p([(7,191),(67,210),(92,141)]),ink,'#4b0d15',gold)
        leaf(251+s*21,183,s*47,-20,11,gold,red)
        for j in range(3):
            arc(p([(20,208+j*18),(79,209+j*12),(99,160+j*20)]),red if j!=1 else gold,6,1)
        ribbon(p([(13,149),(90,132),(101,70)]),p([(13,149),(56,86),(101,70)]),red,rust,gold)
        arc(p([(0,268),(15,279),(51,243)]),red,6,.8)
        for j in range(15):
            oval(251+s*104,197+j*7,3,3,gold)
        gem(251+s*104,308,10,18,red)
    gem(251,116,14,25,red)
    poly([(235,230),(267,230),(251,243)],ink,gold)


def den():
    oval(280,105,69,69,'#dd9261',gold)
    poly([(70,270),(114,231),(382,235),(438,278),(410,314),(81,325)],ink)
    for i in range(15):
        y=237+i*5
        line([(102-i*2,y),(391+i*2,y+3)],(*rgb(shade),150),1.5)
    for x,y,w in [(149,236,52),(351,243,59),(261,239,90)]:
        for j in range(3):
            h=w*(1-j*.19)
            poly([(x-h*.56,y),(x-h*.56,y-h*.58),(x+h*.56,y-h*.58),(x+h*.56,y)],ink)
            for i in range(-3,4):
                u=x+i*h*.15
                for z in range(3):
                    line([(u-h*.04,y-h*.11-z*h*.1),(u+h*.04,y-h*.11-z*h*.1)],gold if i%2 else rust,h*.079)
            for s in (-1,1):
                p=[(x,y-h*.93),(x+s*h*.73,y-h*.41),(x+s*h,y-h*.8)]
                q=[(x,y-h*.5),(x+s*h*.74,y-h*.49),(x+s*h,y-h*.8)]
                ribbon(p,q,shade,ink,gold)
                line([(x+s*h*.82,y-h*.67),(x+s*h*.82,y-h*.34)],rust,1)
                gem(x+s*h*.82,y-h*.34,4,7,red)
            y-=h*.49
        line([(x,y),(x,y-h*.72)],ink,4)
    for j in range(11):
        y=242+9*j
        w=21+j*j*.56
        poly([(253-w,y),(253+w,y),(260+w,y+11),(247-w,y+11)],ink,shade)
        line([(253-w,y),(253+w,y)],rust,2)
    for s in (1,-1):
        for j in range(3):
            p=[(250+s*322,-66),(250+s*U(9,63),U(39,126)),(250+s*325,176),(250+s*U(43,152),391)]
            ribbon(p,[(250+s*305,-50),(250+s*287,395)],blend(shade,ink,j*.43),ink,shade)
        for j in range(28):
            x=250+s*U(110,195)
            arc([(x,20),(x-s*40,40),(x+U(-31,14),U(82,206))],ink,U(1,6),1)
    gust([(83,310),(213,235),(351,323),(438,257)],9,hue)


CARDS = [
    ('CanFengGu','4abcbf',swallow), ('LongJuanGu','599fc7',tornado),
    ('ZhuiFengGu','57bfa9',chase), ('ShanFengGu','2395ab',fan),
    ('LiangFengGu','64bd93',bamboo), ('XuanFengGu','59b7da',vortex),
    ('FengLiGu','80b4bd',gale), ('FengHuaGu','56a3a8',flower),
    ('FengDun','58b3ad',escape), ('GuangHongGu','627abd',prism),
    ('LvYaoGu','2ed986',emerald), ('BaoYueGuangWangGu','5f8bcd',moon),
    ('DaDaoXianGu','9173aa',hood), ('DaoQuXianGu','9471cf',pearl),
    ('DuBoGu','b06156',dice), ('DaDaoGuiShou','a967d3',claw),
    ('WuXiangShou','5d9fcb',invisible), ('ShenBuZhi','9176be',hidden),
    ('GuiBuJue','50bbbe',ghosts), ('JianMianBuXiangShi','9663a5',mask),
    ('ZeiChao','68859d',den),
]

if __name__ == '__main__':
    for index,(name,color,paint) in enumerate(CARDS):
        if len(sys.argv)>1 and name not in sys.argv[1:]:
            continue
        start(index,'#'+color,(260,138))
        paint()
        finish(name)
        print(name)
