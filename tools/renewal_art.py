"""食道、木道：three paintings and two inventory motifs.

Run with Python, Pillow and NumPy. No arguments paints the set; a class name
selects one painting or one icon and its matching small image / silhouette.
"""
from math import cos, pi, sin, tau
from pathlib import Path
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

import heirloom_art as h
import vital_art as v
from vital_art import INK, WHITE, arc, brush, curve, glow, local, mix, oval, poly, ray, spark, stroke, swipe


ROOT = Path(__file__).resolve().parents[1] / 'assets/images'


def path(p, *segments):
    """Chain corners, quadratic bends and cubic bends without closing the path."""
    out = [p]
    for segment in segments:
        if len(segment) == 2:
            out.append(segment)
        else:
            controls = list(zip(segment[::2], segment[1::2]))
            out.extend(curve(out[-1], *controls)[1:])
    return out


def paint(c, *segments, edge=None, w=3):
    poly(path(*segments), c, edge, w)


def wash(points, start, end, *colors, edge=None, w=3):
    """Lay a band of graded pigment inside an irregular outline."""
    pts = [v.pt(p) for p in points]
    x, y = zip(*pts)
    left, top = min(x), min(y)
    size = max(x)-left+1, max(y)-top+1
    mask = Image.new('L', size)
    ImageDraw.Draw(mask).polygon([(a-left, b-top) for a, b in pts], 255)
    x0, y0 = v.pt(start)
    x1, y1 = v.pt(end)
    dx, dy = x1-x0, y1-y0
    y, x = np.ogrid[:size[1], :size[0]]
    f = ((x+left-x0)*dx + (y+top-y0)*dy) / (dx*dx+dy*dy)
    stops = np.linspace(0, 1, len(colors))
    bands = [np.interp(f, stops, channel).astype('uint8') for channel in zip(*map(v.rgb, colors))]
    v.canvas.paste(Image.fromarray(np.stack(bands, axis=2)), (left, top), mask)
    if edge:
        stroke(points+[points[0]], edge, w)


def stream(points, width, *colors):
    for color, ratio in zip(colors, (1, .58, .22, .09)):
        brush(points, color, width*ratio, .8, .14)


def mote(p, r, c, a):
    poly([local(p, x*r, y*r, a) for x,y in [(-1,0),(.1,-.32),(.68,0),(-.28,.25)]], c)


def verdure():
    """A pool edged by long grass, far beneath the hovering leaf."""
    glow((214, 142), 300, '34e9a0', .62)
    glow((344, 84), 183, 'd3ee59', .55)
    for _ in range(30):
        x = v.rand(-50,560)
        swipe(v.rng.choice(['125556','197c68','113747','0f605f']), v.rand(3,22),
              (x,-14), (x-65, 113), (x-164, v.rand(119,348)))
    for x,y,width,tip in [(-25,357,49,(92,93)), (-15,391,29,(40,188)), (31,396,40,(183,230)),
                          (405,420,60,(529,172)), (428,408,39,(356,254)), (492,392,36,(542,268))]:
        v.leaf((x,y), tip, width, '062036 0d4749 539d62', .35)
    for j in range(18):
        t = v.rand(-2,3)
        brush(arc((281,340), 24+j*11, 4+j*1.7, t, t+v.rand(1.6,4.8), -.06),
              v.rng.choice(['1f8d89','5ad3a5','145978','19646d']), v.rand(1,5))
    for j in range(2):
        stream(arc((242,191),218+12*j,109+7*j, .4, 4.65, -.49), 9-j*6,
               '428e64', 'abc744', 'fff894')
    v.canvas = v.canvas.filter(ImageFilter.GaussianBlur(1.6*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    for _ in range(40):
        p = v.rand(18,478), v.rand(18,345)
        mote(p, v.rand(3,12), v.rng.choice(['b3ce48','79ce77','49abad']), v.rand(-1.7,-.4))


def dew(p, r, hanging=False):
    """Dark inverted reflection above a bright transmitted crescent."""
    x,y = p
    def at(a,b):
        return x+a*r, y+b*r
    if hanging:
        outline = (curve(at(0,-1.85),at(.03,-.95),at(1,-.81),at(1,0))
                   + arc(p,r,r,0,pi) + curve(at(-1,0),at(-1,-.7),at(-.17,-1.05),at(0,-1.85)))
    else:
        outline = arc(p,r,r*.93,t=-.28)
        brush(arc(at(.11,.14),r,r*.94,.1,2.99,-.31),'16694d',r*.29)
    wash(outline,at(-.2,-.96),at(.18,1),'8fffd6','12716d','13bb9b','d6ff99',edge='084948',w=max(1,r*.085))
    brush(arc(p,r*.91,r*.88,3.13,5.89,-.28),'edfff2',r*.12)
    brush(arc(p,r*.81,r*.73,-.14,2.64,-.28),'ceffc5',r*.23)
    brush(arc(p,r*.91,r*.88,.12,1.71,-.33),WHITE,r*.12)
    swipe('68f5c3',r*.13, at(-.84,.37),at(-.1,-.27),at(.7,-.18))
    oval(at(-.39,-.43), r*.29, r*.155, 'f9ffff', t=-.59)
    oval(at(.41,.43),r*.09,r*.08,WHITE)
    if r>12:
        spark(at(-.59,-.38),r*.49,WHITE,.24)
        glow(at(-.46,-.45),r*1.3,'9cfffc',.31)


def blade(base, s, tilt):
    def at(x,y):
        return local(base,(x-111)*s,(y-265)*s,tilt)
    tip = at(435,34)
    stalk = [at(*p) for p in path((36,336),(75,311,72,278,121,249),(134,266),(92,286,96,319,44,346))]
    wash(stalk,at(92,277),at(103,289),'c7f563','6cb73d','144a42',edge=INK,w=4*s)
    swipe('c8f962',4*s,at(39,337),at(75,311),at(76,282),at(122,255))
    oval(at(41,341),6*s,4*s,'ddfb82','174032',1.5,.76+tilt)
    # The upper flank is sunlit; the lower rolls back into reflected blue-green.
    upper = curve(base,at(92,149),at(204,83),at(329,79),tip)
    rib = curve(base,at(197,209),at(306,195),at(365,97),tip)
    lower = curve(base,at(226,294),at(359,233),at(414,100),tip)
    poly(upper+lower[::-1], '104b36', INK, 7*s+1)
    wash(upper+rib[::-1],at(200,217),at(303,57),'37882e','83c734','b9dd39','eeef89')
    wash(lower+rib[::-1],at(260,272),at(337,83),'005043','0c8850','56b836','bce941')
    # Separate lance-shaped washes between lateral veins; widths diminish towards the apex.
    for side, boundary in [(-1,upper),(1,lower)]:
        for j in range(1,39):
            p, q = rib[j], boundary[min(j+v.rng.randint(3,7),41)]
            bend = (p[0]+(q[0]-p[0])*.59+side*4*s, p[1]+(q[1]-p[1])*.41-side*19*s)
            c = v.rng.choice(['559520','d1e937','a5d837','74b628'] if side==-1 else
                             ['6fb632','1b8d4a','42a33a','19874b'])
            ps = curve(p,bend,q)
            brush(ps[v.rng.randrange(2,16):v.rng.randrange(31,42)],c,v.rand(2,10)*s,.71,.24)
        for j, k in [(2,8),(6,14),(11,20),(16,25),(21,29),(26,33),(31,37),(36,40)]:
            p,q = rib[j],boundary[k]
            bend = p[0]+(q[0]-p[0])*.66, p[1]+(q[1]-p[1])*.3-side*18*s
            vein = curve(p,bend,q)
            for i in [10,21,28]:
                a, b = vein[i], boundary[min(41,k+v.rng.randint(1,4))]
                swipe('cfec63' if side<0 else '8cdb63',1.65*s,a,((a[0]+b[0])/2,a[1]-side*4*s),b)
            stream(vein, (7-j*.11)*s, '4e962b' if side<0 else '14683e','d8f951','fffebe')
    stream(upper,11*s,'9cc83b','e7fd6c',WHITE)
    stream(lower,7*s,'027b52','85d84e','ebff96')
    stream(rib,15*s,'3e922e','d8f64e','fffeb0',WHITE)
    for i in (5,13,21,29,37):
        glow(rib[i],61*s,'bbfc4f',.28)
        spark(rib[i], (9 if i!=13 else 17)*s, WHITE,.2)
    for x,y,r in [(161,187,9),(174,168,5),(212,150,27),(308,118,11),(322,104,4),
                  (235,240,12),(261,224,6),(343,174,9),(142,243,5)]:
        if r*s > 3:
            dew(at(x,y),r*s)
    if s>.65:
        q = lower[10]
        dew((q[0],q[1]+23),14,True)
    spark(tip,15*s,WHITE,.19)


def grass():
    v.start(53, 'QingTengGu', '082338 134954 47b189')
    verdure()
    # Three distinct steps, caught at different heights along the same wind stroke.
    stream(curve((522,291),(308,416),(-131,286),(129,90),(390,-25)), 27,
           '148c78','75f398','faffac')
    for i,(p,s,a) in enumerate([((311,325),.30,.25), ((185,277),.50,.37), ((112,178),.86,.16)]):
        x,y = p
        glow(p,89,'3cfa94',.67)
        for j in [0,1]:
            center = x-17,y+17
            stream(arc(center,60+15*j,10+7*j,-.6,4.7,-.16),6-j*3,'2bad83','c8fd76',WHITE)
        blade(p,s,a)
        spark((x-14,y+13),10+i*4,WHITE,.3)
    for x,y,r in [(79,190,12),(191,37,8),(426,45,16),(115,231,9),(356,228,13),
                  (388,266,6),(257,309,8),(243,348,4),(306,327,6)]:
        spark((x,y),r,WHITE,.23)
        glow((x,y),r*3.6,'aaff65',.49)
    v.finish('SanBuFangCaoGu')


def fang(base, tip, width, bend):
    """Ivory catching warm light along the inner edge of a recurved tooth."""
    x,y = base
    dx,dy = tip[0]-x,tip[1]-y
    def at(u,f):
        return x+dx*f+u*width, y+dy*f
    a,b = at(-.54,0),at(.54,0)
    outside = curve(a,at(-.59+bend,.5),at(-.35+bend,.83),tip)
    inner = curve(b,at(.49+bend,.44),at(.38+bend,.71),tip)
    ridge = curve(at(.17,.01),at(.09+bend,.42),at(-.05+bend,.88),tip)
    wash(outside+inner[::-1]+curve(b,at(.08,-.23),a),base,tip,
         '965059','faba64','fff5b0',edge='200e21',w=3.5)
    wash(inner+ridge[::-1],base,tip,'c16b4f','ffe99c','fffde0')
    brush(inner,'fff1ac',abs(width)*.09)
    brush(outside,'f49844',abs(width)*.055)
    brush(ridge[5:38],WHITE,abs(width)*.064)
    if abs(width)>40:
        for j in [8,14,19]:
            swipe('cf7671',1.6,outside[j],ridge[j+3],ridge[j+8])


def amber():
    # The confection has fractured right through, with a dull core under the candy shell.
    A,B,C,D,E,F,G,H = (190,184),(211,145),(252,128),(302,151),(320,202),(281,252),(229,264),(184,224)
    i,j,k,l,m = (216,174),(260,151),(297,181),(271,226),(222,234)
    poly([A,B,C,D,E,F,G,H],'8e2733','441330',6)
    for c,pts in [('ffb42e',[A,B,i]),('fff28f',[B,C,j,i]),('ec6c20',[C,D,k,j]),
                  ('ffe046',[D,E,k]),('b02921',[k,E,F,l]),('ed5b15',[l,F,G,m]),
                  ('ffac24',[G,H,m]),('a63a18',[A,i,m,H]),('ffb52a',[k,l,m])]:
        poly(pts,c,'ffb02a',1.5)
    wash([i,j,k,l,m],j,m,'ffab17','d44a18','691a36','fa6e0f',edge='ffcc31',w=2)
    for points in [[A,B,C,D],[D,E,F],[F,G,H],[i,j,k],[m,H]]:
        stroke(points,'ffe867',3)
    for points in [[(232,133),(241,159),(225,176),(249,181),(259,211),(282,227),(276,254)],
                   [(247,181),(277,174),(294,186),(321,176)],
                   [(185,219),(221,208),(235,217),(259,211)],[(260,210),(251,230),(255,255)]]:
        stroke(points,'911933',10)
        stroke(points,'ff8816',6)
        stroke(points,'fffc9e',3)
    glow((246,181),89,'ff9619',.67)
    spark((247,182),25,WHITE,-.32)
    for x,y,r in [(207,155,11),(284,237,11),(301,156,7),(225,224,6)]:
        spark((x,y),r,WHITE,-.32)


def bitter():
    v.start(48,'ChiKui','291134 773047 d74a33')
    glow((249,175),280,'ed5a20',.74)
    # Split mane and two streams of fire framing a very close, foreshortened bite.
    for side in [-1,1]:
        for j in range(18):
            x,y = v.rand(72,180), v.rand(-30,397)
            points = curve((250+side*x,y),(250+side*(x+72),y*.82+26),
                           (250+side*226,y-54),(250+side*v.rand(245,350),y-106))
            stream(points,v.rand(8,49),v.rng.choice(['5e2141','371837','87312b']),
                   v.rng.choice(['e04624','882541','bf3026']),v.rng.choice(['ffae39','e66420']))
    jaw = path((48,94),(105,95),(250,17),(400,95),(458,27),
               (416,159,446,197,473,220),(417,212),(445,282),(407,261),
               (412,291,419,307,445,330),(367,315),(335,371),(292,346),(218,401),
               (204,363),(120,381),(131,339),(57,334),(81,286),(17,292),(72,216),(23,225),
               (47,166,60,138,48,94))
    wash(jaw,(250,120),(234,372),'5b2337','341730','1c1832',edge=INK,w=6)
    for s in (-1,1):
        def at(x,y):
            return 250+s*x, y
        for x,y,r in [(187,107,87),(181,152,88),(148,205,90),(125,252,81),(103,285,80),
                      (69,303,65),(26,322,60)]:
            end = at(x+r*.79,y+r*.9)
            a = curve(at(x-24,y-17),at(x+13,y+14),at(x+16,y+r*.83),end)
            b = curve(at(x-24,y-17),at(x+24,y-8),at(x+14,y+r*.56),end)
            poly(a+b[::-1],'321c3d',INK,3)
            brush(a,'8a3956',5)
            brush(b,'db6542',2.5)
    mouth = path((69,104),(250,32,427,99),(391,219,375,322,249,327),
                 (107,319,111,235,69,104))
    wash(mouth,(249,84),(249,317),'7b2027','190d22','120b19','b42a31',edge='170c19',w=8)
    paint('822138',(113,204),(160,294,211,244,255,279),(320,245,340,277,399,188),
          (352,295,288,325,249,308),(164,308,131,265,113,204),edge='280e20',w=4)
    for s in [-1,1]:
        def at(x,y):
            return 250+s*x,y
        swipe('f46834',11,at(159,185),at(141,287),at(79,243),at(48,266))
        swipe('ce4932',16,at(186,160),at(151,317),at(103,327),at(3,325))
        swipe('ffb03b',4,at(180,186),at(126,339),at(80,320),at(0,323))
        for x,y,length,width in [(20,301,52,41),(59,294,63,40),(91,276,49,31)]:
            fang(at(x,y),at(x-5,y-length),s*width,.1)
        for x,y,length,width in [(89,96,67,42),(53,104,56,36),(18,103,42,36)]:
            fang(at(x,y),at(x-8,y+length),s*width,.14)
    glow((255,189),176,'ff7618',.53)
    amber()
    for s in [-1,1]:
        def at(x,y):
            return 250+s*x, y
        fang(at(112,264),at(163,156),s*57,.34)
        fang(at(118,113),at(66,228),s*64,.26)
        # Floodlit cheekbone, almond eye, and forked dark whiskers.
        top = [at(x,y) for x,y in path((-1,90),(22,122,63,110,109,114),
                    (154,118,163,146,191,163),(184,132),(247,155),(207,94),
                    (259,71),(204,72),(257,-20),(0,-40))]
        wash(top,at(64,5),at(83,136),'21102b','4e2344','ac4535',edge=INK,w=5)
        swipe('ff8e35',10,at(4,98),at(50,136),at(142,80),at(189,163))
        swipe('ffe676',3,at(7,100),at(58,128),at(143,87),at(178,148))
        for x,y,f in [(79,88,2),(101,83,4),(122,78,5),(152,73,8)]:
            swipe('672135',f+3,at(x,y),at(x+26,y+3),at(x+72,y-35))
            swipe('ed704b',f*.6,at(x,y+4),at(x+24,y+8),at(x+69,y-27))
        for j in [0,1]:
            swipe('ffb951',2.6,at(74+j*24,96),at(155,60+j*20),at(250,100+j*48))
        def at(x,y):
            return 250+s*x,y+max(0,(x-50)*s*.105)
        a = curve(at(50,54),at(108,45),at(112,2),at(201,-3))
        b = curve(at(50,54),at(87,95),at(166,25),at(201,-3))
        poly(a+b[::-1],INK,INK,7)
        brush(curve(at(56,57),at(113,63),at(117,23),at(173,6)),'fb5226',21)
        brush(curve(at(58,57),at(116,58),at(120,23),at(165,10)),'ffcf3d',11)
        poly([at(103,38),at(116,33),at(109,58)],INK)
        swipe('f38945',4,at(29,47),at(112,41),at(94,9),at(184,-6))
        glow(at(99,48),66,'ff5311',.48)
    nose = path((203,42),(204,14,283,15,298,37),(293,57,274,85,251,89),
                (225,86,210,67,203,42))
    wash(nose,(245,14),(252,82),'734766','251834','150d1f',edge=INK,w=5)
    swipe('c97b70',7,(209,40),(229,17),(266,24),(285,29))
    swipe('fd733a',4,(220,74),(253,107),(285,65))
    for s in [-1,1]:
        oval((250+s*28,56),12,7,'090716',t=-s*.67)
    # Tilt the action first; keep the bright cracks and flying bitter shards needle-sharp.
    y,x = np.mgrid[0:v.H*v.S,0:v.W*v.S]/v.S
    fade = np.minimum.reduce([x,500-x,y,380-y])
    mask = Image.fromarray((255*np.clip(fade/27,0,1)).astype('uint8'))
    vignette = Image.new('RGB',v.canvas.size,'#1b1028')
    vignette.paste(v.canvas,mask=mask)
    v.canvas = vignette.rotate(9, resample=Image.Resampling.BICUBIC,fillcolor='#1b1028')
    v.d = ImageDraw.Draw(v.canvas)
    for j in range(52):
        a = v.rng.choice([pi,0])+v.rand(-.56,.62)
        p = ray((244,187),v.rand(70,302),a)
        r = v.rand(3,14)
        if j%3==0:
            swipe('ffa129',r*.35,ray(p,-r*1.8,a),p,ray(p,r*7,a-.11))
        pts = [local(p,r*x,r*y,a) for x,y in [(-1,0),(-.2,-.7),(1.2,-.3),(.34,.33)]]
        poly(pts,'eb5a14','602033',1.2)
        poly([pts[0],pts[1],pts[2],p],'ffcb3c')
        stroke([pts[0],pts[1]],'fff392',1.2)
    for p in [(199,164),(281,235),(150,120),(339,166)]:
        glow(p,64,'ff851d',.48)
        spark(p, v.rand(9,25),WHITE,.46)
    for points in [[(-37,254),(33,237),(78,168),(184,169)],
                   [(274,240),(358,307),(459,145),(569,158)],
                   [(348,297),(439,280),(512,199)],
                   [(-17,305),(30,320),(134,254)]]:
        stream(curve(*points),13,'de461c','ff9e28','fff575')
    v.finish('ChiKu')


def ridge(points, width, light=True):
    """A twist of woody fibres laid along one stroke, from shade to broken rim light."""
    points = np.array(points)
    dx,dy = np.gradient(points,axis=0).T
    breadth = np.maximum(0,np.sin(np.linspace(0,pi,len(points))))**.72
    normal = np.column_stack((-dy,dx)) * (width*breadth/np.maximum(.01,np.hypot(dx,dy)))[:,None]
    brush(points,'111425',width+3,.72,.1)
    brush(points,'3e2531',width,.72,.09)
    if np.median(normal[:,1])<0:
        normal *= -1
    for offset,weight,c in [(-.14,.56,'7a3c29'),(-.23,.32,'aa5b2c'),(-.39,.10,'fcad49'),
                            (.29,.12,'1c1b29'),(.04,.07,'552231')]:
        brush(points+normal*offset,c if light else mix(c,'121e29',.52),width*weight,.81,.21)
    for j in range(7):
        t = v.rand(-.31,.31)
        line = points+normal*(t+.07*np.sin(np.linspace(j,j+5.3,len(points))))[:,None]
        a,b = v.rng.randint(0,13),v.rng.randint(21,len(points))
        brush(line[a:b],'b56732' if t>.12 else '412131',v.rand(.65,2),.8,.26)


def tuft(x,y,w,h,cold=False):
    """Broken masses of foliage on an old, wind-trained crown."""
    shadow,mid,lit,edge = (('07242c','075644','10966b','6ec570') if cold else
                           ('0b3133','146341','62ac37','d7dc4b'))
    for j,(col,scale) in enumerate([(shadow,1),(mid,.88),(lit,.69)]):
        top = []
        for k in range(43):
            u = k/42
            a = pi+u*pi
            radius = v.rand(.77,1.15)
            top.append((x+w*scale*cos(a)*radius,y-j*h*.17+h*scale*sin(a)*radius))
        base = [(x+w*scale*(1-k/12), y-j*h*.17+h*v.rand(-.2,.28)) for k in range(25)]
        poly(top+base,col)
        for k in range(11):
            a = v.rand(pi,tau)
            p = x+w*scale*cos(a)*.95,y-j*h*.17+h*scale*sin(a)*.94
            mote(p, v.rand(.06,.23)*w, edge if j==2 else lit, v.rand(-.88,.03))


def wood():
    v.start(47,'CaoRenGu','072438 176758 74d394')
    # Clouds and a light gap between distant karst pillars.
    glow((291,129),359,'62ffd7',.79)
    glow((324,135),202,'ffc953',.69)
    for i in range(24):
        a = v.rand(0,pi)
        p = ray((296,118),v.rand(210,390),a)
        swipe(v.rng.choice(['54c497','95d68a','cffcb8']),v.rand(2,24),(318,122),p)
    oval((304,139),107,107,'fff7af')
    for i in range(3):
        pts = []
        for k in range(45):
            x = k*12-12
            y = 160+45*i+64*sin(x/160)+v.rand(-22,27)
            pts += [(x,y),(x+4,y+8),(x+7,y-8)]
        poly(pts+[(520,400),(-10,400)],['79bf8b','339782','15566a'][i])
        for k in range(6):
            p = pts[v.rng.randint(10,112)]
            swipe('7ed69e',8,p,(p[0]-7,p[1]+32),(p[0]-5,p[1]+65))
    v.canvas = v.canvas.filter(ImageFilter.GaussianBlur(2.4*v.S))
    v.d = ImageDraw.Draw(v.canvas)
    # Rock ledge beneath the roots. The branches extend beyond the silhouette of the trunk.
    for i in range(10):
        x,y = -34+62*i, 316+v.rand(-6,32)
        poly([(x-56,409),(x-34,y),(x+12,y-11),(x+43,y+12),(x+67,409)],'101b29',INK,3)
        poly([(x-35,y),(x+12,y-10),(x+43,y+12),(x+5,y+4)],'226356')
    for x,y,w,h in [(106,87,87,30),(410,107,80,30),(326,56,113,34),
                    (86,162,78,21),(178,42,96,25),(262,21,64,31)]:
        tuft(x,y,w,h,True)
    for coords,w in [([(256,272),(378,224),(304,93),(462,109)],36),
                     ([(210,224),(171,147),(124,192),(55,119)],33),
                     ([(211,189),(183,122),(143,193),(24,166)],19),
                     ([(216,176),(235,56),(128,117),(52,56)],41),
                     ([(181,107),(147,100),(175,65),(110,48)],19),
                     ([(239,175),(260,158),(336,111),(373,62)],49),
                     ([(301,126),(346,120),(377,151),(433,91)],17),
                     ([(205,154),(230,108),(190,76),(281,25)],39),
                     ([(226,124),(238,46),(307,87),(331,16)],24),
                     ([(235,80),(207,59),(197,64),(192,28)],18)]:
        ridge(curve(*coords),w,light=w>20)
    # Main trunk bends against the wind, then splits into the two principal branches.
    outline = path((84,336),(178,303,231,269,194,200),(152,143,148,123,111,114),
                   (179,119,187,124,202,145),(190,92,208,83,245,52),
                   (230,118,269,126,328,87),(281,146,245,145,271,212),
                   (281,249,301,232,344,203),(308,250,299,273,392,326),
                   (304,341,202,342,84,336))
    wash(outline,(186,153),(290,253),'3d2831','9d5729','3d202a','61332b',edge=INK,w=5)
    for coords,w in [([(107,331),(268,244),(141,213),(184,126)],26),
                     ([(134,344),(332,244),(133,207),(241,60)],38),
                     ([(321,323),(348,260),(159,178),(328,87)],26),
                     ([(192,351),(286,299),(273,193),(212,113)],24),
                     ([(192,317),(360,270),(251,203),(261,152)],22),
                     ([(355,327),(297,292),(285,265),(336,213)],26)]:
        ridge(curve(*coords),w)
    # Hanging fibres and the root fan are painted in far-to-near order.
    for x,y,length in [(128,167,67),(150,115,49),(357,128,63),(372,126,41),(101,91,38)]:
        for j in range(3):
            x += 4
            swipe('15212b',v.rand(1,4),(x,y),(x+4,y+14),(x-12,y+length),(x-2,y+v.rand(.6,1.4)*length))
    for coords,w in [([(237,217),(243,313),(98,283),(28,345)],42),
                     ([(264,245),(280,321),(435,262),(512,366)],38),
                     ([(265,232),(295,327),(376,287),(429,389)],38),
                     ([(227,239),(243,326),(143,306),(90,406)],43),
                     ([(269,240),(236,348),(353,307),(354,402)],48),
                     ([(248,250),(296,315),(201,309),(215,398)],37)]:
        ridge(curve(*coords),w)
    for x,y,w,h in [(52,165,51,24),(87,136,51,23),(14,97,62,24),(98,72,80,34),
                    (170,46,79,27),(241,29,97,28),(315,68,56,18),(365,41,82,36),
                    (414,98,71,28),(480,76,47,19),(471,124,40,14),(173,105,42,11)]:
        tuft(x,y,w,h)
    # Fine grain in exposed bark; lichen follows only the upper edge of a bough or root.
    for controls in [((235,66),(205,117),(243,105),(242,157)),
                     ((233,72),(218,114),(258,101),(236,146)),
                     ((229,80),(192,123),(227,144),(225,195)),
                     ((227,84),(211,116),(237,131),(229,146)),
                     ((280,165),(318,149),(346,147),(363,109)),
                     ((162,254),(229,243),(204,221),(189,177))]:
        ps = curve(*controls)
        brush(ps,'25162a',4.6,.65,.24)
        brush([(x-2,y) for x,y in ps],'bd7738',2.4,.55,.21)
    for x,y,w,h in [(126,174,21,6),(179,144,12,4),(217,101,11,5),(321,133,18,5),
                    (377,128,13,4),(117,297,24,6),(147,287,14,6),(381,290,26,7),(351,312,14,5)]:
        tuft(x,y,w,h,True)
    for x,y,dx,dy in [(186,313,-63,83),(323,318,93,57),(209,275,-65,95),
                      (413,309,99,42),(136,309,-115,64),(289,313,46,86)]:
        roots = curve((x,y),(x+dx*.16,y+dy*.56),(x+dx*.82,y+dy*.33),(x+dx,y+dy))
        stream(roots,9,'0e1725','6f372a','cb7b36')
    # The dao mark follows the growth rings, with light running up into the canopy.
    p = (236,201)
    for r,c in [(39,'1c1626'),(33,'99502a'),(30,'103739'),(23,'0a4b45')]:
        oval(p,r*.82,r*1.34,c,t=-.29)
    for r in (38,32):
        brush(arc(p,r*.82,r*1.34,2.3,5.85,-.29),'f7af46',3.4)
    spiral = [local(p,t*2.85*cos(t),t*4.13*sin(t),-.3) for t in np.linspace(.05,9.84,135)]
    stream(spiral,10,'2ce490','bbff7e','fffac6')
    for points in [[(228,184),(210,131),(250,147),(262,102)],
                   [(253,216),(275,268),(245,284),(232,341)],
                   [(227,232),(240,282),(176,263),(129,317)],
                   [(257,225),(297,244),(278,300),(385,340)],
                   [(224,177),(201,137),(140,170),(86,164)],
                   [(245,175),(253,111),(321,145),(359,80)]]:
        stream(curve(*points),8,'118261','9dfa68','f8ffb7')
    glow(p,97,'3eff83',.71)
    spark(p,13,WHITE,.31)
    for coords,width in [([(-25,217),(81,170),(76,343),(206,269),(256,204)],13),
                         ([(515,140),(467,301),(363,293),(330,233),(246,232)],17),
                         ([(-43,281),(97,420),(280,333),(417,296),(524,208)],14)]:
        ps = curve(*coords)
        stream(ps,width,'0e8e72','67ffc2','faff91')
        for _ in range(15):
            q = ray(v.rng.choice(ps),v.rand(5,21),v.rand(0,tau))
            spark(q,v.rand(1.8,5.5),'f4ff8c',.34)
    for x,y,a,r in [(50,232,.6,37),(91,279,.1,18),(118,245,-.8,21),(395,246,-.3,27),
                    (425,187,2.4,33),(458,220,.38,30),(470,276,-.6,39),
                    (324,320,-.18,29),(155,346,.55,26),(52,299,2.6,27)]:
        v.leaf((x,y),ray((x,y),r,a),r*.51,'257045 9ad639 f6fc99',.38)
    for point in [(132,301),(350,260),(254,293),(122,163),(318,120)]:
        glow(point,49,'56ff96',.5)
        spark(point,9,'feffd8',.23)
    v.finish('MuBenGu')


def spring():
    """A young shoot breaking through the arc of returning golden qi."""
    h.shape('#eb8026',(111,33),(131,79,87,105),(31,133,10,79),
            (26,96,58,87),(38,102,29,98),(69,112,97,75),(115,55,111,33))
    h.shape('#ffde52',(116,50),(115,93,66,106),(41,113,22,97),
            (54,110,86,90),(111,75,116,50),edge=None)
    h.stroke(h.WHITE,3,(97,84),(77,108,45,105))
    h.shape('#194d39',(48,117),(45,92,62,72),(76,52,74,29),
            (88,50,72,76),(57,99,64,112),(54,120))
    h.stroke('#91da38',5,(54,113),(51,91,66,75),(74,64,77,51))
    # One folded leaf and one fully spread. The broad highlights remain visible at 32px.
    h.shape('#0c684b',(66,67),(46,80,27,67),(16,60,10,28),
            (33,34,43,32),(69,32,66,67),w=3.3)
    h.shape('#4fc23e',(15,32),(44,41,50,36),(64,42,63,63),
            (45,47,32,49),(38,61,53,70),(23,69,15,32),edge=None)
    h.shape('#c5f143',(18,34),(32,39,44,37),(57,37,61,53),
            (52,44,42,45),(29,44,18,34),edge=None)
    h.stroke('#f6ff85',3,(17,33),(31,44,40,46),(60,53,68,71))
    h.shape('#08765b',(72,53),(59,39,69,25),(80,11,109,7),
            (105,14,105,28),(103,60,72,53),w=3.3)
    h.shape('#4fce3d',(70,45),(63,27,86,18),(94,15,106,10),
            (101,17,100,29),(95,45,78,48),(96,32,93,23),edge=None)
    h.shape('#d7f958',(70,38),(68,23,102,13),(82,24,70,38),edge=None)
    h.stroke('#fffeb5',3.5,(71,53),(80,34,98,20))
    h.shape('#0a805b',(61,90),(76,57,108,69),(94,95,61,90),w=3)
    h.shape('#8fe441',(66,87),(80,63,104,70),(84,74,79,84),edge=None)
    h.stroke('#e3fc86',2.9,(64,88),(85,75,98,72))
    for x,y,r in [(26,84,9),(51,18,12),(108,90,6)]:
        h.spark(x,y,r+3,h.GOLD)
        h.spark(x,y,r,h.WHITE)
    h.spark(61,79,13,h.PALE)
    h.spark(61,79,8,h.WHITE)


def feast():
    """Tripod with a cinnabar glaze, zoomorphic handles and one golden elixir."""
    for x,s in [(37,-1),(64,0),(91,1)]:
        h.shape('#115051',(x-9,87),(x+10,87),(x+4+s*6,111),
                (x+8+s*7,118),(x-8+s*7,118),(x-4+s*6,111))
        h.stroke('#60cea0',3,(x-5,94),(x-3+s*6,111))
        h.stroke(h.GOLD,3,(x-6+s*7,114),(x+6+s*7,114))
    h.shape('#591635',(23,50),(108,50),(117,87,92,99),
            (69,111,37,101),(11,89,23,50),w=3)
    h.shape('#b41b29',(24,54),(91,53),(110,89,69,99),
            (37,106,24,79),(19,66,24,54),edge=None)
    h.shape('#fe3c29',(25,60),(42,58,64,64),(48,74,49,96),
            (23,89,25,60),edge=None)
    h.stroke('#ffaf54',3,(26,67),(25,79,34,87))
    h.stroke('#f84c34',3,(105,66),(102,87,83,95))
    h.shape('#cf7728',(39,96),(62,105,89,96),(87,102),
            (67,111,41,103),w=1.6)
    h.stroke(h.PALE,2,(43,99),(58,104,76,101))
    # Gilt cloud leiwen set against vermilion, under the rim.
    for s in (-1,1):
        def at(x,y):
            return 64+s*x, y
        lines = [at(4,76),at(19,69),at(31,68),at(29,80),at(19,84),at(19,77),at(24,76)]
        h.stroke('#65112a',6.5,*lines)
        h.stroke('#ffc447',3.5,*lines)
        h.stroke(h.PALE,1.4,at(13,72),at(21,69),at(29,68))
    h.shape('#954323',(64,62),(80,75),(64,96),(48,75),w=2)
    h.shape('#ffbe34',(64,65),(60,77,65,91),(51,75),edge=None)
    h.shape('#ffdf76',(64,65),(76,75),(66,87),(69,72),edge=None)
    h.shape('#f34c2b',(64,71),(70,76),(64,86),(58,76),w=1.2)
    # The two outward-facing guardian heads are part of the bronze casting.
    for s in (-1,1):
        def side(*points):
            return [tuple(64+s*(x-64) if i%2==0 else x for i,x in enumerate(p)) for p in points]
        h.shape('#0d504b',*side((88,51),(95,39,104,37),(114,35,120,45),(122,53),
                (111,58),(113,69,101,74),(105,64,99,58),(88,58)),w=2.4)
        h.shape('#2b9d78',*side((98,47),(109,30,118,46),(115,50),(119,52),
                (108,54),(106,64,104,66),(105,51,98,47)),edge=None)
        h.shape('#256457',*side((105,39),(91,32,101,20),(99,33,110,29),
                (118,26),(112,40,105,39)),w=2.1)
        h.stroke('#8bdca0',2.4,*side((99,27),(99,39,114,31)))
        h.shape(h.GOLD,*side((101,42),(112,44),(110,50),(105,49)),w=1.6)
        h.stroke('#99eab3',2.3,*side((110,39),(119,40,119,49)))
        h.oval(64+s*52,50,1.6,1.5,h.INK)
    h.oval(64,51,44,14,'#b45826',h.INK,3)
    h.oval(64,47,44,13,h.PALE,h.INK,2.3)
    h.oval(64,47,39,9,'#381331',h.INK,2)
    h.oval(64,49,33,6,'#ea5120')
    h.stroke(h.PALE,2.2,(30,57),(63,65,95,57))
    h.oval(64,30,23,23,'#cf4b16',h.INK,3)
    h.oval(63,29,20,20,'#ffb41f')
    h.oval(61,26,16,16,'#ffdf43')
    h.oval(58,23,10,9,'#fff69a')
    h.stroke('#fffcbd',2.7,(51,39),(69,55,81,32))
    h.shape('#fff9ab',(45,30),(62,33,78,16),(71,33,45,30),edge=None)
    h.spark(55,21,10)
    h.oval(70,16,2,2,h.WHITE)
    for x,y,r in [(32,27,5),(91,18,4),(37,55,4)]:
        h.spark(x,y,r+1,h.GOLD)
        h.spark(x,y,r)


def icon(name, painter, angle=0):
    # Use the repository's 6x gouache brush and contour; do not run its batch entry point.
    original = h.ICONS
    h.ICONS = {name: (painter,angle)}
    try:
        return h.render(name)
    finally:
        h.ICONS = original


def power():
    image = icon('HuiChunPower',spring,-5)
    for size, suffix in [(88,''),(32,'_p')]:
        image.resize((size,size),Image.Resampling.LANCZOS).save(ROOT/'powers'/f'HuiChunPower{suffix}.png')


def relic():
    image = icon('ShiDaoDiYun',feast)
    image.save(ROOT/'relics/ShiDaoDiYun.png')
    outline = Image.new('RGBA',image.size,'white')
    outline.putalpha(image.getchannel('A'))
    outline.save(ROOT/'relics/outline/ShiDaoDiYun.png')


if __name__ == '__main__':
    paintings = {'ChiKu':bitter, 'SanBuFangCaoGu':grass, 'MuBenGu':wood,
                 'HuiChunPower':power, 'ShiDaoDiYun':relic}
    for name in sys.argv[1:] or paintings:
        paintings[name]()
