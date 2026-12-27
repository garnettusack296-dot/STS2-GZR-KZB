"""木魅蛊 · a wake of living roots. Offline, deterministic Pillow / NumPy art."""
from math import pi
from random import Random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import earth_art as earth
import vital_art as v
from renewal_art import ROOT, path, wash
from vital_art import arc, brush, curve, glow, local, mix, oval, poly, spark, swipe


INK = '101421'
WOOD = '291d28 533139 914839 cd7741 ffc967'.split()
SHADE = '122032 20323a 30504c 73835a d5c876'.split()
JADE = '052435 07534e 068466 45cc79 e7fb80'.split()
SUN = 'fff2a0'
rng = Random(291)
u = rng.uniform


def root(points, width, tip=0, palette=WOOD, light=1, detail=True):
    """Twisting bark: lift the ridges on one side, sink the splits into the other."""
    p = np.asarray(points, float)
    dx, dy = np.gradient(p, axis=0).T
    t = np.linspace(0, 1, len(p))
    w = (width*(1-t)+tip*t) * (1 + .08*np.sin(t*16)*np.sin(t*pi))
    n = np.stack([-dy, dx], axis=1)*(light*w/np.maximum(.01, np.hypot(dx, dy)))[:, None]

    def edge(f):
        return list(p + n*np.asarray(f).reshape(-1, 1))

    dark, base, mid, lit, hot = palette
    poly(edge(-.52)+edge(.52)[::-1], INK)
    poly(edge(-.43)+edge(.45)[::-1], dark)
    poly(edge(-.20+.09*np.sin(t*9))+edge(.43)[::-1], base)
    poly(edge(.03+.13*np.sin(t*8))+edge(.42)[::-1], mid)
    brush(edge(.30+.07*np.sin(t*10)), lit, width*.16, .56)
    brush(edge(.43), hot, width*.068, .8)
    if detail:
        for _ in range(12):
            a = u(-.36, .35)
            i = rng.randrange(len(p)//2)
            j = rng.randrange(i+5, len(p))
            band = edge(a+.052*np.sin(t*13+u(0, 6)))[i:j]
            brush(band, rng.choice([dark, base, lit if a>0 else mid]), u(.02, .09)*width, .8, .24)


def forest():
    y,x = np.mgrid[:380,:500]
    earth.rng = v.gen
    fog = earth.mist(10, 7)*.12+earth.mist(30, 18)*.05
    soft = np.exp(-((x-290)/242)**2-((y-133)/188)**2)
    sun = np.exp(-((x-332)/123)**2-((y-101)/100)**2)
    rgb = [6,16,33]+(soft*(1+fog))[:,:,None]*[35,142,119]+sun[:,:,None]*[175,90,4]
    v.canvas = earth.picture(rgb).resize((500*v.S, 380*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    for j in range(20):
        a = u(-40, 650)
        tint = mix('0d3140','73b473',max(0, .85-abs(a-335)/285)*u(.35,1))
        b = a-u(43,137)
        size = u(12,44)
        swipe(tint,size,(a,-220),(a-46,103),(b,384))
        swipe(tint,size*.38,(a+u(-111,108),-77),(a-39,129),(b,332))
    for a in (0,36,127,491,518):
        p = curve((a+40,-128),(a+11,139),(a-111,213),(a-48,469))
        brush(p,'0c2936',u(34,73))
        brush(p,'163c40',u(10,27))
        for _ in range(22):
            pos = a+u(-78,85),u(-25,110)
            oval(pos,u(3,30),u(2,9),rng.choice(['0a2233','12323b','174545']),t=u(-1,.1))
    for j in range(9):
        x0 = u(255,418)
        swipe('84bd70',u(2,24),(x0+72,-87),(x0-71,146),(x0-249,320))
    v.canvas = v.canvas.filter(ImageFilter.GaussianBlur(3*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    glow((327,98),240,'edfa87',.91)
    glow((154,172),153,'42f6af',.45)
    for j in range(38):
        x,y = u(30,486),u(33,343)
        swipe(rng.choice(['92ce60','f6d667','b3fca2']),u(1,4),(x,y),(x+3,y-1),(x+u(4,11),y-6))


def frond(a,b,size,lit=True,bend=.21):
    v.leaf(a,b,size, '08604c 4bb83b f6e862' if lit else '073139 08845e 69dd86', bend)


def crown():
    # The near fork has a snapped prong. The far one turns back into the sun.
    for ps,w,end in [([(192,161),(108,131),(113,87),(78,42)],50,5),
                     ([(135,112),(79,90),(44,117),(11,67)],23,1),
                     ([(122,96),(130,79),(121,38),(152,9)],20,1),
                     ([(287,134),(356,87),(362,98),(393,9)],60,4),
                     ([(347,83),(389,56),(438,94),(472,18)],29,1),
                     ([(367,69),(337,39),(358,25),(331,-8)],22,2),
                     ([(411,71),(422,47),(441,48),(445,21)],12,0)]:
        root(curve(*ps),w,end,WOOD if w>24 else SHADE,-1 if ps[0][0]>230 else 1)
    for i,(x,y,dx,dy,w) in enumerate([(96,78,-65,-30,25),(92,67,-5,-46,24),
            (129,55,46,-38,27),(74,98,-45,22,19),(367,58,13,-52,22),
            (414,66,58,20,25),(433,55,38,-18,19),(357,83,62,9,26),
            (189,105,-31,-72,45),(210,95,4,-83,37),(244,94,64,-78,48),
            (262,115,89,-38,36),(244,99,1,-54,32)]):
        frond((x,y),(x+dx,y+dy),w,i%3!=0,(-1)**i*.24)


def mantle():
    # A broad shoulder leading a whorl of trailing rootlets.
    for a,b,c,d,w in [((256,207),(342,132),(440,205),(525,109),79),
                      ((322,187),(409,170),(451,87),(422,97),21),
                      ((365,172),(476,193),(441,279),(511,253),43),
                      ((253,215),(258,288),(443,308),(362,430),133),
                      ((262,228),(367,407),(479,224),(512,349),67),
                      ((287,241),(368,351),(320,394),(163,420),63),
                      ((194,217),(132,286),(145,392),(17,382),54),
                      ((172,212),(35,225),(106,124),(32,137),37)]:
        root(curve(a,b,c,d),w,0,SHADE,-1)
    for j in range(14):
        angle = -.55+j*.31
        a = v.ray((237,191),56,angle)
        b = v.ray((237,191),u(114,164),angle-.14)
        frond(a,b,u(30,53),j in [0,2,6,10,12],.32)
    root(curve((279,223),(297,303),(440,318),(476,179)),34,0,JADE,-1)
    root(curve((254,235),(247,312),(318,355),(268,421)),56,5,WOOD,-1)
    root(curve((224,221),(94,322),(273,433),(425,346)),34,0,JADE,1)
    root(curve((136,247),(55,259),(59,206),(-23,242)),24,0,SHADE,1)
    root(curve((164,196),(160,274),(34,243),(15,349)),58,0,WOOD,-1)
    root(curve((113,260),(59,283),(124,346),(22,365)),29,0,JADE,1)


def mask():
    def at(x,y):
        return local((229,182),x,y,-.225)

    def line(*ps):
        return [at(x,y) for x,y in path(*ps)]

    def fill(color,*ps,rim=None,w=3):
        poly(line(*ps),color,rim,w)

    shell = line((-95,-26),(-103,-77),(-69,-58),(-73,-96),(-40,-70),(-13,-109),
                 (13,-88),(48,-107),(47,-73),(99,-99),(84,-44),(120,-49),
                 (93,-17,101,29,67,53),(75,37),(60,88,21,82),(-7,119),
                 (-27,89),(-73,65,-69,36),(-83,50),(-76,28,-103,6,-95,-26))
    wash(shell,at(-94,18),at(81,-41),'163439','482932','925037','dda350',edge=INK,w=6)
    fill('281d29',(-92,-55),(-68,-20,-30,-27,-6,-6),(26,-41,74,-23,112,-46),
         (83,-18,89,48,30,38),(16,63,-6,90),(-22,57),(-35,28),(-87,39,-78,-15,-92,-55))
    # Striated cheek plates draw the eye towards the pointed root of the chin.
    for s in (-1,1):
        cheek = line((s*89,-22),(s*92,54,s*44,40,s*10,88),(s*27,36),
                     (s*21,23),(s*76,25,s*78,0,s*89,-22))
        wash(cheek,at(s*20,60),at(s*85,-3),'472534','a5593a','f3bb59' if s>0 else '9e7546',edge=INK)
        for k in (0,1,2):
            brush(line((s*(83-4*k),-1+10*k),(s*65,48,s*(40-4*k),24,s*(14+6*k),85-9*k)),
                  ['633339','e7aa54','592e2d'][k],4-k)
        # Wide, recessed eyes; the brightest green is reserved for this slit.
        eye = line((s*9,12),(s*38,-13,s*55,-4,s*76,-22),
                   (s*69,17,s*45,37,s*9,12))
        poly(eye,'00b87e',INK,8)
        fill('9eff65',(s*14,11),(s*38,-7,s*52,-1,s*69,-13),(s*54,25,s*37,24,s*14,11))
        oval(at(s*42,7),11,11,'fffdbb')
        oval(at(s*41,6),3,9,'23785a',t=-.24)
        oval(at(s*39,2),3,3,'ffffff')
        brush(line((s*22,26),(s*62,41,s*79,-11)),'57e6a3',3)
        plate = line((s*4,3),(s*27,-37,s*54,-66,s*89,-76),(s*81,-51),
                     (s*112,-56),(s*83,-13,s*32,-24,s*4,3))
        wash(plate,at(s*31,-14),at(s*85,-66),'754132','ca8346','ffdb78',edge=INK,w=4)
        brush(line((s*10,-4),(s*34,-35,s*70,-22,s*106,-52)),'ffdf83',5)
        brush(line((s*20,-20),(s*45,-28,s*45,-49,s*82,-67)),'653531',5)
    front = line((-9,7),(-29,-42,-55,-38,-61,-84),(-35,-64),(-13,-108),
                 (7,-79),(41,-104),(29,-49,19,-18,-9,7))
    wash(front,at(-33,-13),at(24,-90),'5b3032','bf7040','f8c968',edge='38222b',w=4)
    for i in range(4):
        p = at(-9,-45)
        brush(arc(p,8+i*5,13+i*7,-1.55+i*.52,4.3+i*.57,-.31),
              ['813c2b','e9a254','7b422e','91502d'][i],4-i*.47)
    oval(at(-9,-45),6,9,'174039',t=-.31)
    oval(at(-9,-46),3,6,'50ef94',t=-.31)
    fill('b36d3d',(-8,-3),(-22,22),(-6,58),(9,27),(-8,-3),rim=INK,w=3)
    fill('f2bf61',(-7,5),(-8,40),(6,26))
    fill('713b30',(-51,49),(-16,61,-6,76),(11,57,46,48),(26,78,1,85,-6,114),
         (-15,87,-40,83,-51,49),rim=INK)
    for s in (-1,1):
        brush(line((34*s-5,58),(-5+9*s,75,-6,109)),'e39843',5)
        glow(at(s*43,6),63,'36fd99',.58)
    brush(line((53,-83),(79,-91),(97,-99),(85,-56)),SUN,5)
    brush(line((94,1),(84,29,70,43)),SUN,3)


def portrait():
    rng.seed(291)
    v.gen = np.random.default_rng(304)
    forest()
    crown()
    mantle()
    mask()
    root(curve((-34,383),(46,307),(197,382),(216,269)),30,0,JADE,-1)
    root(curve((513,364),(420,279),(342,366),(322,249)),38,0,SHADE,1)
    for a,b,w,lit in [((79,313),(20,288),32,True),((125,344),(71,403),39,False),
                      ((384,319),(462,262),46,True),((438,327),(502,283),33,False),
                      ((134,173),(83,146),21,True),((376,207),(419,174),17,True),
                      ((184,305),(136,316),18,True),((286,32),(299,5),13,True)]:
        frond(a,b,w,lit,-.28)
    for x,y,r in [(106,205,6),(405,118,8),(172,294,4),(381,265,6),(39,258,4)]:
        spark((x,y),r,SUN,.19)
    glow((365,62),119,'ffca48',.38)
    v.finish('MuMeiGu')


def icon(spirit):
    # Draw separately at HUD scale: fewer ridges, broad gaps between root forks.
    v.S = 7
    v.gen = np.random.default_rng(612)
    v.canvas = Image.new('RGBA',(88*v.S,88*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    if spirit:
        face = [(44,82),(22,67),(11,42),(6,24),(21,31),(18,9),(34,24),
                (44,12),(55,24),(73,7),(67,32),(82,23),(74,49),(63,68)]
        poly(face,'b96135',INK,5)
        poly([(44,78),(44,19),(56,30),(69,15),(62,39),(77,31),(60,65)],'f6ae4e')
        poly([(13,35),(36,40),(44,47),(54,39),(76,34),(64,57),(52,61),
              (44,73),(36,60),(24,56)],INK)
        for s in (-1,1):
            poly([(44+s*6,49),(44+s*23,42),(44+s*18,53),(44+s*10,54)],'87ff92')
            oval((44+s*14,49),4,4,'ffffb4')
            frond((44,29),(44+s*24,5),19,True,.25*s)
        poly([(44,25),(51,33),(44,44),(37,33)],'1cb37e',INK,2)
        poly([(44,28),(47,33),(44,37),(41,33)],'fff4a1')
    else:
        # The tips narrow into forks; the central two strands change places.
        def strand(w,*ps):
            pts = np.array(path(*ps))
            dx,dy = np.gradient(pts,axis=0).T
            n = np.stack([-dy,dx],axis=1) / np.maximum(.01,np.hypot(dx,dy))[:,None]
            t = np.linspace(0,1,len(pts))[:,None]
            for thick,shift,col in [(w+5,0,INK),(w,0,'a74724'),(w*.8,-.09,'f09736'),(w*.33,-.24,'ffe477')]:
                rad = n*(1-t**2.7)
                q = pts + rad*w*shift
                poly(list(q+rad*thick*.5)+list((q-rad*thick*.5)[::-1]),col)

        strand(7,(20,48),(9,54,13,67,20,72))
        strand(7,(63,52),(80,58,74,68,71,74))
        strand(12,(46,30),(38,52,7,32,4,69))
        strand(12,(44,30),(45,51,80,31,84,68))
        strand(12,(48,33),(72,55,32,56,52,83))
        strand(10,(39,38),(12,56,42,67,14,80))
        strand(11,(54,42),(79,52,51,66,74,81))
        strand(13,(39,30),(28,51,57,50,46,67),(43,75,36,77,29,83))
        frond((42,35),(9,12),31,True,.18)
        frond((44,33),(72,5),32,True,-.19)
        oval((44,34),10,11,'f8b349',INK,3)
        oval((44,33),5,5,'a14b23')
        oval((44,33),2,2,'ffe987')
    name = 'WoodSpiritPower' if spirit else 'RootNetworkPower'
    for suffix,size in [('',88),('_p',32)]:
        v.canvas.resize((size,size),Image.Resampling.LANCZOS).save(ROOT/'powers'/f'{name}{suffix}.png')
    v.S = 3


if __name__ == '__main__':
    portrait()
    icon(True)
    icon(False)
