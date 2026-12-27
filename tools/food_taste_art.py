"""品尝 / 余酿 · offline original paintings with the project's Pillow brushes."""
from math import pi, sin, cos, atan2, hypot
from random import Random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import vital_art as v
from renewal_art import ROOT, path, wash, paint
from vital_art import arc, brush, curve, glow, leaf, local, oval, poly, spark, stroke, swipe

INK = '130f1e'
HONEY = 'ffb22d'
LIGHT = 'fff6b5'
GREEN = '104645 409b4d f0e463'
rng = Random(802)
u = rng.uniform


def kitchen():
    y,x = np.mgrid[:380,:500]
    light = np.exp(-((x-230)/192)**2-((y-102)/135)**2)
    rgb = [12,19,38]+light[:,:,None]*[51,130,96]
    v.canvas = Image.fromarray(rgb.astype('uint8')).resize((500*v.S,380*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    for i in range(52):
        x = u(-60,590)
        swipe(rng.choice(['13343d','286155','1a464e','102434']),u(3,34),
              (x+46,-40),(x-62,126),(x-95,280))
    for i in range(6):
        x = 28+i*96
        stroke([(x,-10),(x-64,271)],'102432',11)
    v.canvas = v.canvas.filter(ImageFilter.GaussianBlur(v.S*4))
    v.d = ImageDraw.Draw(v.canvas)
    glow((235,107),265,'56dfab',.7)
    glow((215,128),160,'ffb63f',.65)
    wash([(-12,269),(511,217),(511,393),(-12,393)],(245,218),(248,380),
         '311b32','7a3840','46233a','19182b')
    for i in range(60):
        x,y = u(-130,490),u(271,406)
        swipe(rng.choice(['301c32','9b4641','5d303d','24182f']),u(1,7),
              (x,y),(x+125,y-10),(x+u(144,263),y-24))
    oval((231,344),198,28,'171426',t=-.05)


def anise(x,y,r,angle):
    for i in range(8):
        t = angle+i*pi/4
        def p(a,b):
            return x+r*(a*cos(t)-b*sin(t)),y+r*.71*(a*sin(t)+b*cos(t))
        tip = p(u(.87,1.15),0)
        poly([p(0,0),p(.45,-.21),p(.76,-.18),tip,p(.65,.2),p(.29,.15)],'9e4423',INK,r*.09)
        swipe('f19840',r*.15,p(.1,0),p(.53,-.27),tip)
        swipe('421a21',r*.17,p(.14,0),p(.55,.04),tip)
        oval(p(.5,0),r*.11,r*.07,'e58438',t=t)
    oval((x,y),r*.16,r*.13,'58212a',INK,1)


def bowl():
    wash(path((151,313),(153,350),(172,371,288,361,306,342),(305,314)),
         (156,343),(304,338),'492537','f29b49','83412a','341c2a',edge=INK,w=5)
    swipe('ffcc68',4,(155,344),(185,359),(291,345))
    side = path((58,229),(69,295,135,348,221,345),(320,342,392,296,411,214))
    wash(side,(77,283),(397,260),'19465a','57b9a0','96e0b9','3d9282','144256','091e32',edge=INK,w=7)
    paint('143849',(78,270),(131,338,242,335,301,299),(267,304),(340,273,375,251,408,219),
          (386,299,315,339,222,342),(146,344,100,307,78,270))
    swipe('49b999',5,(111,302),(179,375),(356,302))
    swipe('e9ffd3',12,(94,266),(112,296),(159,308))
    swipe('e9ffd3',4,(124,283),(140,302),(185,308))
    for s in (-1,1):
        def p(a,b):
            return 227+s*a,284+b-.00165*a*a-.045*s*a
        for a in [0,41,82]:
            curl = curve(p(a,15),p(a+66,3),p(a+28,40),p(a+19,22))
            brush(curl,'155456',8)
            brush(curl,'e4b562',3)
            swipe('22655e',5,p(a+8,30),p(a+26,42),p(a+56,24))
    oval((227,305),13,15,'e3a554',INK,3)
    poly([(226,293),(235,305),(227,315),(219,305)],'155057',INK,2)
    oval((225,302),3,4,'a9ffbf')
    def rim(a,b,start=0,end=2*pi):
        return arc((235,224),a,b,start,end,-.05)
    wash(rim(181,54),(58,225),(415,220),'9b4b2d','ffde93','d9873f','713327','fcbc57',edge=INK,w=6)
    wash(rim(173,47),(99,183),(112,250),'0a293b','2f826f','ace4bd',edge=INK,w=3)
    oval((235,230),161,37,'922e20',INK,3,-.05)
    oval((235,233),154,33,'ed7929',t=-.05)
    for i in range(24):
        a = u(0,2*pi)
        brush(arc((234,231),u(77,144),u(16,31),a,a+u(.25,1.6),-.05),
              rng.choice(['ffcc4a','ab3820','f5a021']),u(2,6))
    for x,y,dx,dy,w in [(171,233,-81,-58,34),(171,233,-20,-52,31),(305,239,30,-65,33),
                        (306,237,75,-47,29),(199,247,-59,-28,19),(332,232,44,-7,17)]:
        leaf((x,y),(x+dx,y+dy),w,GREEN,.24)
    for x,y,a in [(127,231,.22),(294,243,-.43),(155,216,-.5),(317,217,.32),(176,247,.45)]:
        oval((x,y),11,6,'b52e22',INK,2,a)
        oval((x-3,y-2),5,2,'ffab52',t=a)
    anise(345,224,20,.4)
    anise(186,232,17,-.34)
    for i in range(3):
        brush(arc((232,230),27+i*17,6+i*3,.1,5.8,-.05),LIGHT,3)
    stroke(rim(174,47,.03,3.1),INK,4)
    brush(rim(179,51,1.28,3.14),LIGHT,5)
    brush(rim(170,45,3.2,4.65),'fff0a6',4)
    brush(rim(179,51,.1,1.3),'ffac43',4)


def stick(tip,end):
    dx,dy = end[0]-tip[0],end[1]-tip[1]
    def p(f,h):
        return local(tip,hypot(dx,dy)*f,h*(5+8*f),atan2(dy,dx))
    def strip(a,b,c,d,color,edge=None,w=1):
        poly([p(a,c),p(b,c),p(b,d),p(a,d)],color,edge,w)
    strip(0,1,-1,1,'572130',INK,5)
    strip(0,1,-.86,.12,'c74e29')
    strip(0,1,-.87,-.55,'ffb655')
    strip(0,.27,-.91,.85,'ce762e',INK,2)
    strip(0,.27,-.8,-.24,'ffe582')
    for a,b in [(.28,.3),(.32,.33),(.63,.68),(.70,.72),(.79,.80)]:
        strip(a,b,-1,1,'e09a45',INK,2)
        strip(a,b,-.85,-.25,LIGHT)
    swipe('ff9253',2,p(.34,.1),p(.5,-.1),p(.62,-.2))


def steam(points,w):
    brush(points,'79bfa0',w,.8,.13)
    brush(points,'c3e3aa',w*.68)
    brush(points,'fff4ba',w*.29)


def morsel():
    # A curled amber silkworm, still trailing a strand of broth.
    paint('e5701e',(210,136),(239,157,220,169,224,183),(218,203,243,199,235,183),
          (228,169,249,158,248,142),edge=INK,w=3)
    swipe(LIGHT,4,(239,149),(220,179),(229,188))
    oval((227,190),3,4,LIGHT)
    oval((230,210),4,6,HONEY,INK,2)
    for x,y,r,t in [(207,132,20,-.44),(227,137,25,-.17),(250,131,29,.38),
                    (267,113,31,.92),(268,91,31,1.55),(248,73,30,2.23),(226,76,29,2.9)]:
        oval((x,y),r*.82,r,'92301c',INK,4,t)
        oval((x-3,y-4),r*.72,r*.83,'ef7318',t=t)
        oval((x-5,y-6),r*.61,r*.68,'ffbf24',t=t)
        brush(arc((x,y),r*.72,r*.89,3.26,5.68,t),LIGHT,4)
        oval((x-7,y-11),6,3,LIGHT,t=-.47)
        swipe('ffe876',3,(x-12,y+6),(x+3,y+19),(x+12,y+8))
    for a,b,c,d in [((187,80),(175,36),(142,49),(150,62)),((206,73),(192,42),(209,21),(221,33))]:
        q = curve(a,b,c,d)
        stroke(q,INK,6)
        brush(q,HONEY,2)
        oval(d,6,6,HONEY,INK,3)
        oval((d[0]-1,d[1]-2),2,2,LIGHT)
    face = path((168,105),(164,80,186,64,210,66),(239,68,247,98,230,117),(220,132,176,138,168,105))
    wash(face,(188,71),(204,130),'fff09a','ffb823','f67c17','ac331a',edge=INK,w=5)
    brush(face[:54],LIGHT,6)
    for x,y,r in [(179,98,5),(214,94,9)]:
        oval((x,y),r,r+3,'561c2b',INK,3,-.16)
        oval((x-2,y-3),r*.47,r*.53,'fffbcc')
        oval((x+1,y+4),r*.48,2,'f68824')
    swipe(INK,3,(188,108),(195,116),(202,106))
    swipe('ffdd52',4,(206,113),(219,115),(226,103))
    oval((192,78),8,4,LIGHT,t=-.32)
    spark((260,57),15,LIGHT,.2)
    glow((244,87),77,'ffac22',.26)


def portrait():
    rng.seed(802)
    v.gen = np.random.default_rng(866)
    kitchen()
    bowl()
    steam(path((137,217),(155,155,52,169,82,101),(104,58,152,92,119,111),(100,120,98,96,115,96)),17)
    steam(path((97,179),(23,125,59,74,88,57),(120,38,95,15,77,20)),9)
    steam(path((284,220),(405,193,295,123,408,97),(457,85,453,140,421,132),(405,126,417,111,428,116)),17)
    steam(path((330,207),(425,185,368,150,447,151),(472,150,478,133,475,126)),6)
    stick((200,94),(460,-44))
    morsel()
    stick((251,142),(542,20))
    steam(path((144,232),(236,179,93,179,153,128),(169,116,181,124,178,131)),8)
    for x,y,dx,dy,w in [(114,347,-136,-64,41),(99,345,-47,-63,31),
                        (385,344,92,-73,42),(370,351,140,-30,36)]:
        leaf((x,y),(x+dx,y+dy),w,'102433 196353 92bd57',.3)
    anise(91,340,33,.4)
    anise(404,334,38,.21)
    for x,y,r in [(128,155,5),(321,173,9),(177,49,4),(291,39,6),(72,91,7),(194,175,4),
                  (246,209,6),(107,254,10),(386,141,4),(311,97,7)]:
        spark((x,y),r,LIGHT,.22)
    glow((228,221),93,'ffb638',.43)
    v.finish('PinChang')


def icon():
    v.S = 7
    v.gen = np.random.default_rng(800)
    v.canvas = Image.new('RGBA',(88*v.S,88*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    # Wine crosses behind the purple body, then splashes in front of it.
    paint('ef7515',(6,42),(6,15,51,11,75,30),(46,23,24,33,22,53),edge=INK,w=4)
    swipe(LIGHT,5,(9,39),(13,14),(61,23))
    for x,y,r in [(63,74,5),(53,73,6),(42,70,7),(34,63,8),(35,52,9),
                  (48,46,10),(61,39,11),(62,25,11),(48,18,12)]:
        oval((x,y),r,r,'6c174f',INK,3)
        oval((x,y-1),r*.65,r*.68,'ffa121',INK,1.8)
        oval((x,y-1),r*.19,r*.55,INK)
        oval((x-r*.32,y-r*.36),r*.18,r*.18,LIGHT)
    for p in [(16,11),(35,6)]:
        stroke(curve(p,(29,12),(28,26)),INK,3)
        oval(p,3.5,3.5,HONEY,INK,2)
    oval((28,27),14,13,'911d59',INK,3)
    brush(arc((28,27),12,11,3.32,5.48),'ff7090',4)
    for x in [21,32]:
        oval((x,27),3.1,4.8,LIGHT,INK,1.7)
    paint('ef7614',(7,34),(12,59,71,73,81,39),(88,67,45,77,17,61),
          (7,55,3,45,7,34),edge=INK,w=4)
    swipe('ffce23',10,(7,39),(20,78),(82,56),(81,42))
    swipe(LIGHT,4,(8,40),(20,71),(72,66),(81,44))
    paint('ffbe18',(16,58),(17,66,27,70,24,78),(19,89,6,82,9,73),edge=INK,w=3)
    oval((14,75),2.5,4,LIGHT,t=.25)
    for suffix,size in [('',88),('_p',32)]:
        image = v.canvas.resize((size,size),Image.Resampling.LANCZOS)
        image.save(ROOT/'powers'/f'AftertastePower{suffix}.png')
    v.S = 3


if __name__ == '__main__':
    portrait()
    icon()
