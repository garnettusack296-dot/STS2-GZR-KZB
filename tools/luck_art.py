"""Illustrate the three constellations with layered ink, cloisonné and silk threads."""
from pathlib import Path
import random
from math import sin, cos, pi, tau, exp
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[1] / 'assets/images/cards'
names = ('ChaYunGu YinYunGu ZhaoZaiGu YingYunGu DuanYunGu QiYunGu LianYunGu MingYunGu '
         'GuiGu JuGu HengGu GongBeiGu GongBeiAttackGu DaGu XiaoGu GuiJuGu '
         'QingTongSheLiGu BaiYinSheLiGu HuangJinSheLiGu ZiJingSheLiGu QiangQuGu BaiChongJian JinCanGu FengGu BaiYuGu').split()
colors = 'fc9e47 72c4ff eb4e47 ffa125 ff6462 d991fd f88142 c5a7ff 5debcd 47a1f9 85ccee 63dfb7 ff5535 5996ff 95f4c9 f2b451 41c5a9 bcd4fc ffa328 b772fd cf5765 77c3e6 f5ac25 f7b642 65e9b9'.split()
S = 3
ink = (8, 14, 28)
gold = (237, 170, 76)
light = (255, 237, 172)
white = (255, 255, 226)
def mix(a,b,f): return tuple(int(x*(1-f)+y*f) for x,y in zip(a,b))
def pt(x,y): return (round((250+x)*S),round((185+y)*S))
def line(ps,color=gold,w=1): d.line([pt(*p) for p in ps],color,max(1,round(w*S)),joint='curve')
def poly(ps,fill,edge=None,w=1):
    d.polygon([pt(*p) for p in ps],fill)
    if edge: line(ps+[ps[0]],edge,w)
def oval(x,y,a,b,fill=None,edge=None,w=1):
    d.ellipse([pt(x-a,y-b),pt(x+a,y+b)],fill,edge,max(1,round(w*S)))
def ray(x,y,r,t):return x+r*cos(t), y+r*sin(t)
def ring(x,y,r,n,t=0):return [ray(x,y,r,t+i*tau/n) for i in range(n)]
def star(x,y,r,c=white):
    poly([ray(x,y,r*(1 if j%2==0 else .16),j*pi/4) for j in range(8)],c)
def arc(x,y,a,b,start,end,rot=0):
    return [(x+a*cos(t)*cos(rot)-b*sin(t)*sin(rot),y+b*sin(t)*cos(rot)+a*cos(t)*sin(rot)) for t in np.linspace(start,end,110)]
def silk(x,y,r,t,stretch=.4):
    for j in range(8):
        ps=arc(x,y,r+rand(-6,6),r*stretch+rand(-4,4),rand(-1,0),rand(4.5,6.4),t)
        line(ps,rng.choice([gold,accent,low,light]),rand(.24,.75))
        if j%3==0: star(*rng.choice(ps),rand(3,8))
def pearl(x,y,r,c):
    oval(x,y,r+2,r+2,ink,gold,1.6)
    for j in range(75):
        f=j/75
        col=mix(mix(ink,c,.24+.65*exp(-f*12)),c,f)
        oval(x-.31*r*f,y-.38*r*f,r*(1-f),r*(1-f),col)
    line(arc(x,y,.87*r,.87*r,.32,1.54),c,max(1,.03*r))
    line(arc(x,y,.91*r,.91*r,3.7,4.85),light,max(1,.035*r))
    star(x-.38*r,y-.47*r,r*.25)
def jewel(x,y,r,n,c,tilt=0):
    outer=ring(x,y,r,n,tilt); inner=ring(x,y,r*.67,n,tilt+.19)
    for i,p in enumerate(outer):
        v=(1-sin(i*tau/n+tilt+.6))/2
        poly([outer[i-1],p,inner[i]],mix(ink,c,.18+.78*v),gold,.55)
        poly([inner[i],inner[i-1],outer[i-1]],mix(c,white,.46*v),light,.42)
        poly([inner[i-1],inner[i],(x,y)],mix(ink,c,.45+.52*(1-v)))
    line(outer+outer[:1],light,1.5); star(*outer[n*2//3],11)
def dial(x,y,r,n=48):
    for k in [1,.96,.83]: oval(x,y,r*k,r*k,None,gold,1 if k!=.96 else 2)
    for i in range(n):
        t=tau*i/n
        line([ray(x,y,r*.95,t),ray(x,y,r*(.84 if i%4==0 else .9),t)],light if i%4==0 else gold,1.3)
        if not i%8:poly(ring(*ray(x,y,r,t),4,4),light)
def background(i):
    global rng,rand,accent,low,d,canvas,noise,grain
    rng=random.Random(815+i);rand=rng.uniform
    gen=np.random.default_rng(i+99)
    accent=tuple(bytes.fromhex(colors[i])); low=mix(ink,accent,.46)
    yy,xx=np.mgrid[-190:190,-250:250]; z=np.hypot(xx,yy)
    noise=np.zeros(z.shape)
    for j in [5,10,20,45,90,180]:
        noise+=(np.asarray(Image.fromarray(gen.normal(size=(j,j)).astype('f')).resize((500,380),Image.Resampling.BICUBIC)))*(5/j)**.33
    grain=gen.normal(size=(380,500,1))*4
    glow=np.exp(-(z/147)**2)*(.62+noise*.107)+.27*np.exp(-((z+noise*6-117)/19)**2)
    sky=np.array(ink)+glow[:,:,None]*np.array(accent)*.78
    canvas=Image.fromarray(sky.clip(0,255).astype('uint8')).resize((500*S,380*S));d=ImageDraw.Draw(canvas)
    for j in range(4):
        ps=[(-255,200)]
        for x in range(-255,256):
            y=105+j*30-abs(x)*.39+19*sin(x*.041+i+j)+noise[80*j,x%500]*13+rand(-3,3)
            ps.append((x,y))
        poly(ps+[(255,200)],mix(ink,low,.52-j*.16))
    for _ in range(330):
        x,y=rand(-245,245),rand(-176,176);r=rand(.22,1.2)
        oval(x,y,r,r,rng.choice([accent,gold,light,low]))
    for j in range(18):star(rand(-223,223),rand(-151,151),rand(2,6),gold)
    for j in range(16):
        a=rand(-.2,.2);t=rand(-.8,.8)
        ps=[(x,104+24*sin(.022*x+t)+a*x) for x in range(-268,268,3)]
        line(ps,mix(low,gold,rand(.08,.72)),rand(.33,.85))
def finish(i):
    im=canvas.resize((500,380),Image.Resampling.LANCZOS); pix=np.asarray(im).astype(float)
    bloom=Image.fromarray((pix-144).clip(0,255).astype('uint8'))
    for r,power in [(3,.74),(13,1.7)]:pix+=np.asarray(bloom.filter(ImageFilter.GaussianBlur(r)))*power
    pix+=grain+noise[:,:,None]*2.4
    Image.fromarray(pix.clip(0,255).astype('uint8')).convert('RGBA').save(OUT/(names[i]+'.png'))
def fortune(i):
    if i==0:
        dial(0,0,119,72)
        for s in [-1,1]:
            for j in range(13):
                line([(x,s*(75+j*2)*sin((x+170)*pi/340)**1.5+j*.08*x) for x in range(-170,171,3)],mix(light,low,j/13),1.6)
        pearl(0,0,62,accent); oval(0,0,14,52,ink,light,2);star(-14,-28,17)
    if i==1:
        oval(0,-14,103,103,light);oval(24,-28,94,94,ink)
        for j in range(6):
            x,y,r=rand(-95,94),rand(-12,60),rand(32,61)
            for k in range(12):
                line([(x+cos(t)*t*r*.067,y+sin(t)*t*r*.047+k) for t in np.linspace(0,15,180)],mix(light,low,k/12),1)
        for j in range(9):line([(x,j*5+44+23*sin(x*.02+j*.05)) for x in range(-189,190,2)],mix(low,light,j/9),.9)
    if i==2:
        silk(0,-61,127,-.06);silk(0,95,96,.07,.19)
        for j in range(16):
            p=[(rand(-65,65),-145),(rand(-35,20),-64),(-43+rand(-17,18),7),(35+rand(-9,9),-17),(rand(-19,9),98)]
            line(p,accent,rand(1,4));line(p,light,.72)
        star(0,97,35);oval(0,-75,32,32,ink,light,3)
    if i==3:
        for j in range(44):
            t=j*tau/44
            poly([ray(0,0,76,t),ray(0,0,112+(j%2)*38,t+.14),ray(0,0,76,t+.14)],mix(accent,ink,(j%4)*.2),light,.8)
        pearl(0,0,75,accent);silk(0,0,164,-.35,.26);star(0,0,47)
    if i==4:
        for s in [-1,1]:
            for j in range(35):
                line([(s*(x+rand(-.8,.8)),s*(.28*x+13*sin(x*.044+j*.09)+exp(-x/45)*j*2)) for x in range(11,235,2)],rng.choice([accent,gold,low]),.87)
            pearl(99*s,24*s,30,accent)
        for j in range(55):
            x,y=rand(-34,34),rand(-111,111);poly(ring(x,y,rand(1,5),3,y),light)
    if i==5:
        for j in range(75):
            phase=rand(0,1.3)
            ps=[((137-t*6)*cos(t+phase),94-t*12+33*sin(t+phase)) for t in np.linspace(0,18,220)]
            line(ps,rng.choice([accent,low,gold,light]),rand(.3,1.1))
        pearl(0,-91,26,accent);silk(0,105,143,0,.15)
    if i==6:
        for s in [-1,1]:
            dial(68*s,22*s,85,40);pearl(82*s,27*s,37,accent if s==1 else (121,215,241))
        for j in range(15):line([(142*cos(t),65*sin(2*t)+j-8) for t in np.linspace(0,tau,210)],mix(low,light,j/15),.8)
        star(0,0,25)
    if i==7:
        for t in np.linspace(0,tau,19):line([(0,0),ray(0,0,300,t)],light,.77)
        for r in range(22,201,22):
            for t in np.linspace(0,tau,19)[:-1]:line([ray(0,0,r*(1-.08*sin(a*pi)),t+a*tau/18) for a in np.linspace(0,1,12)],gold,.75)
        for s in [-1,1]:
            for k in range(4):
                ps=[(s*21,0),(s*(45+k*11),-56+k*31),(s*(76+k*12),-124+k*76)]
                line(ps,ink,9);line(ps,light,2);pearl(*ps[1],4,accent)
        pearl(0,29,41,accent);jewel(0,-24,28,6,accent);star(0,32,22)
def law(i):
    if i==8:
        dial(0,14,115,80)
        for s in [-1,1]:
            poly([(0,-104),(s*91,97),(s*25,-88)],ink,light,2)
            line([(s*12,-83),(s*77,67)],gold,5)
        pearl(0,-96,21,accent);star(89,95,21)
    if i==9:
        silk(0,0,129,-.72,.62)
        for s in [-1,1]:
            ps=[(s*x,s*y) for x,y in [(-107,-103),(76,-103),(76,-74),(-76,-74),(-76,85),(-107,85)]]
            poly(ps,ink,light,2);jewel(-91*s,-89*s,11,4,accent)
            for j in range(14):
                a=s*(j*10-61);b=s*(85+6*(j%2));line([(a,-74*s),(a,-b)],gold,2);line([(-74*s,a),(-b,a)],gold,2)
        jewel(0,0,57,4,accent)
    if i==10:
        for s in [-1,1]:
            poly([(0,0),(-79,103*s),(79,103*s)],ink,light,2)
            for k in range(32):
                x=rand(-1,1)*56;line([(x,s*96),(0,0)],mix(low,light,rand(0,.7)),.54)
            line([(-99,107*s),(99,107*s)],gold,10); line([(-99,105*s),(99,105*s)],light,2)
            line([(95*s,-111),(95*s,111)],gold,5);pearl(95*s,0,10,accent)
        for j in range(800):
            y=rand(-78,97);x=rand(-1,1)*(abs(y)*.66 if y<0 or y>75 else 2);oval(x,y,1,1,light)
        star(0,0,21)
    if i in [11,12]:
        for s in [-1,1]:
            if i==11:
                dial(69*s,0,84);jewel(69*s,0,57,8,accent,pi/8);silk(69*s,0,110,s*.78,.32)
            else:
                for k in range(4):
                    x=s*(28+k*28);y=40-k*21
                    poly([(x-13,y),(x+s*9,y-36),(x+s*37,y-149),(x+16,y+21),(0,122)],mix(ink,accent,.14*k),gold,2)
                    line([(x,y),(0,122)],light,3)
        star(0,0 if i==11 else 121,37)
    if i in [13,14]:
        for j in range(7):
            r=(20+j*18);a=.28*j
            ps=ring(0,0,r,6,a);line(ps+ps[:1],mix(low,light,j/7),1.6)
            for x,y in ps:star(x,y,4)
        jewel(0,0,104 if i==13 else 19,6,accent,.32)
        if i==14:
            for j in range(12):
                t=j*pi/6;line([ray(0,0,140,t),ray(0,0,42,t)],gold,2);poly([ray(0,0,31,t),ray(0,0,51,t-.12),ray(0,0,51,t+.12)],light)
        else:silk(0,0,178,.3,.26)
    if i==15:
        dial(0,0,122,64)
        for t in [0,pi/4]:
            for r in [103,111]:
                ps=ring(0,0,r,4,t);line(ps+ps[:1],light,2);[pearl(x,y,7,accent) for x,y in ps]
        oval(0,0,61,61,ink,light,2);jewel(0,0,50,4,accent,pi/4);star(0,0,28)
def insect(i):
    if i<=19:
        n=i-13
        for j in range(n):
            silk(0,0,128+j*6,pi*j/n,.38)
        jewel(0,0,76,n*2,accent,-pi/2)
        for x,y in ring(0,0,110,n,-pi/2):pearl(x,y,10,accent)
        for j in range(10):
            t=pi*j/10;line([ray(0,0,28,t),ray(0,0,28,t+pi)],light,.75)
        pearl(0,0,16,accent)
    elif i==20:
        jewel(0,-18,48,7,accent);silk(0,-18,119,-.3)
        for s in [-1,1]:
            for j in range(4):
                x=s*(73+j*23);y=47-j*13
                ps=[(0,127),(x,y),(x+s*8,y-81),(s*42,y-123),(x-s*11,y-69),(x-s*29,y-5)]
                poly(ps,mix(ink,accent,j*.16),gold,2);line(ps[1:4],light,1.6)
    elif i==21:
        for j in range(110):
            line(arc(0,0,rand(44,69),rand(83,119),0,tau,rand(-.4,.4)),rng.choice([low,accent,light]),.8)
        for j in range(60):
            t=rand(-1,1);line(arc(0,110*t,65*(1-t*t)**.5,rand(9,24),0,pi,rand(-.54,.54)),rng.choice([low,light,white]),1.26)
        silk(0,0,149,-.41,.31)
    elif i==22:
        for j in range(3):silk(0,0,144,j*.33,.64)
        for k in range(15):
            t=k*.31;x=-95*cos(t);y=61*sin(t)+24
            pearl(x,y,14+k*1.1,accent);oval(x-6,y+7,4,4,ink,gold)
        for s in [-1,1]:
            line([(x,y),(x+s*28,y-44),(x+s*41,y-50)],light,2);pearl(x+s*41,y-50,5,accent)
            oval(x+13*s,y-6,6,8,ink,light)
    else:
        for s in [-1,1]:
            for j in range(3):
                ps=[(0,0),(s*64,j*43-53),(s*99,j*65-67)];line(ps,ink,8);line(ps,light,1.5)
            if i==23:
                for j in range(2):
                    for k in range(12):
                        line(arc(s*89,-43+60*j,88-k*3,33-k*2,0,tau,s*(-.56+j*.68)),mix(light,low,k/12),1)
            line([(0,-55),(s*32,-105),(s*63,-115)],light,2);pearl(s*63,-115,4,accent)
        oval(0,26,53,80,ink,gold,2)
        if i==23:
            for y in range(-15,99,26):line(arc(0,y,51*(1-((y-26)/81)**2)**.5,15,0,pi),accent,13)
        else:
            for s in [-1,1]:
                for j in range(26):
                    line(arc(s*13,24,50-j*1.4,82-j,0,tau,.18*s),mix(low,accent,j/26),2)
            line([(0,-40),(0,104)],gold,3);silk(0,0,153,-.42,.31)
        pearl(0,-51,39,accent)
        for s in [-1,1]:oval(s*23,-61,10,15,ink,light,2);star(s*22,-64,5)

if __name__=='__main__':
    for i in range(len(names)):
        background(i)
        (fortune if i<8 else law if i<16 else insect)(i)
        finish(i)
