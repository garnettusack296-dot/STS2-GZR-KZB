"""Draw the twelve heirlooms at 6x, then derive matching inventory masks."""
import hashlib
from math import cos, sin, pi, tau
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[1] / 'assets/images/relics'
S = 6
INK, GOLD, PALE, WHITE = '#1d1429', '#ef9733', '#ffe990', '#fffde1'


def xy(p):
    return tuple(round(n * S) for n in p)


def path(points):
    # Pair = corner, four numbers = quadratic control and end point.
    out = []
    for p in points:
        if len(p) == 2:
            out.append(xy(p))
        else:
            a = out[-1]
            b, c = xy(p[:2]), xy(p[2:])
            for k in range(1, 26):
                f = k/25
                out.append(tuple(round(x*(1-f)**2 + 2*y*f*(1-f) + z*f*f) for x,y,z in zip(a,b,c)))
    return out


def stroke(col, w, *points):
    draw.line(path(points), col, round(w*S), joint='curve')


def shape(col, *points, edge=INK, w=2.35):
    pts = path(points)
    draw.polygon(pts, col)
    if edge:
        draw.line(pts + [pts[0]], edge, round(w*S), joint='curve')


def oval(x,y,rx,ry,col,edge=None,w=2):
    draw.ellipse([xy((x-rx,y-ry)),xy((x+rx,y+ry))],col,edge,round(w*S))


def spark(x,y,r,col=WHITE):
    shape(col,(x-r,y),(x-1,y-1),(x,y-r*1.3),(x+1,y-1),(x+r,y),(x+1,y+1),
          (x,y+r*1.3),(x-1,y+1),edge=None)


def gem(x,y,r,base='#0c3957',mid='#23c4b6',lit='#a4ffe4'):
    oval(x,y,r+2,r+2,GOLD,INK,1.5)
    oval(x,y,r,r,base,INK,1)
    oval(x-r*.1,y-r*.19,.78*r,.69*r,mid)
    oval(x-r*.25,y-r*.35,.5*r,.37*r,lit)
    oval(x-r*.34,y-r*.42,.23*r,.18*r,WHITE)


def bead():
    # Deep volcanic glass with an ember caught inside.
    oval(64,66,51,51,'#6a1135',INK,3)
    oval(61,62,46,44,'#28142b')
    shape('#de1639',(18,62),(12,31,52,8),(36,26,40,39),(58,15,83,24),
          (49,31,47,53),(45,77,23,82),edge=None)
    shape('#fc4a36',(25,56),(19,35,39,24),(32,35,34,56),(44,44,52,42),(28,64,24,70),edge=None)
    shape('#bc1837',(15,72),(34,95,60,59),(85,32,88,8),(100,27,90,46),
          (105,44,113,37),(111,71,87,88),(69,98,79,116),(46,111,33,102),(16,95,15,72))
    shape('#ff4833',(25,84),(42,90,63,63),(86,41,87,30),(90,55,79,65),
          (97,61,105,51),(95,78,77,86),(62,94,70,109),(38,101,25,84),edge=None)
    shape('#ffbf50',(41,87),(57,85,76,59),(68,77,56,85),(72,83,86,72),
          (64,99,41,87),edge=None)
    shape(INK,(8,49),(28,86,69,69),(41,100,14,79),(27,110,64,114),
          (8,117,8,49))
    stroke('#895277',2.6,(13,65),(30,86,50,77))
    shape('#5f253f',(48,35),(64,20,79,32),(60,30,49,44),edge=None)
    oval(54,34,7,4,'#ffbeb0');spark(49,32,9)
    stroke('#ff8354',2.8,(109,74),(103,93,84,104))
    spark(86,61,5,PALE)


def wind():
    # Nested S-curves wrap the filament around a hollow eye.
    dark,teal,sky,ice='#165575','#139eaa','#52e3d6','#d1ffec'
    shape(teal,(15,80),(0,57,24,32),(39,16,82,13),(66,15,56,26),
          (96,16,112,41),(79,27,52,46),(23,53,15,80))
    shape(sky,(14,63),(21,26,64,19),(45,27,44,35),(81,22,99,34),
          (43,25,14,63),edge=None)
    stroke(ice,2.3,(21,47),(37,30,54,27))
    shape(dark,(106,14),(132,54,106,84),(90,109,46,116),(60,111,63,103),
          (21,110,8,75),(41,104,82,68),(117,47,106,14))
    shape(sky,(116,46),(117,92,66,108),(75,99,76,92),(33,106,16,85),
          (43,96,79,83),(101,75,116,46),edge=None)
    stroke(ice,2.4,(108,68),(99,89,61,94))
    shape(teal,(57,119),(70,99,54,94),(16,83,26,58),(37,30,92,32),
          (121,33,118,10),(128,41,91,49),(61,52,52,63),
          (45,70,69,80),(98,100,57,119))
    shape(sky,(34,72),(27,59,47,47),(58,40,97,37),(111,35,118,26),
          (112,42,89,43),(42,47,34,72),edge=None)
    stroke(ice,3,(36,58),(50,41,84,40))
    shape(ice,(41,71),(49,81,68,86),(86,100,69,108),(77,95,57,89),edge=None)
    shape(dark,(7,103),(15,74,59,72),(91,67,76,57),(65,52,53,63),
          (68,35,95,51),(115,74,70,83),(16,85,7,103))
    stroke(sky,5,(14,91),(30,79,60,78),(111,69,84,50))
    stroke(ice,1.9,(18,86),(32,78,60,77),(86,75,91,63))
    for x,y,r in [(20,27,6),(104,95,7),(79,44,5)]:
        spark(x,y,r+2,'#115773');spark(x,y,r)


def mask():
    shape('#49669a',(8,16),(35,36,59,25),(93,32,118,10),(110,46,115,67),
          (86,82,79,110),(62,118),(57,98),(45,93),(41,78),(17,64),
          (24,49,8,16))
    shape('#afbfd2',(11,21),(46,40,59,29),(52,53,63,75),(62,113),
          (53,87),(44,86),(43,74),(21,61),(21,39,11,21),edge=None)
    shape('#e5f5f5',(15,26),(30,35,52,34),(41,39,42,52),(30,50),edge=None)
    shape('#2c4285',(62,29),(89,38,115,15),(96,51,109,63),(80,76,75,107),
          (65,112),(69,74),edge=None)
    shape('#82aeec',(116,15),(100,44,111,64),(91,71,79,88),(86,70,91,68),
          (70,72,72,55),(88,58,116,15),edge=None)
    shape('#d0f4ff',(23,62),(43,65,51,81),(58,76,59,58),(64,94),(44,82),edge=None)
    shape(INK,(20,39),(47,43,56,63),(28,67,20,39))
    shape(INK,(68,63),(74,44,107,36),(99,65,68,63))
    for pts in [[(28,46),(44,48,51,59),(34,57,28,46)],[(75,59),(81,47,99,44),(91,57,75,59)]]:
        shape('#59eafe',*pts,edge=None)
    stroke(PALE,2,(24,33),(42,33,57,54));stroke(PALE,2,(72,51),(89,35,105,32))
    shape('#e7a044',(49,27),(60,9),(73,27),(62,47))
    gem(61,27,7,'#192d80','#3866eb','#8eeafa')
    shape('#e4f5ff',(62,46),(68,73),(59,80),edge=INK,w=1.5)
    stroke(INK,2,(62,96),(65,89,79,84));stroke(WHITE,2,(79,69),(94,65,105,53))
    spark(97,30,6)


def wine():
    stroke(INK,10,(62,50),(82,40,99,51),(119,65,98,93))
    stroke('#ba2830',5,(62,50),(82,40,99,51),(119,65,98,93))
    shape('#be202d',(99,84),(116,91),(116,113),(108,109),(103,118),(92,113),(97,97))
    stroke('#ff8340',2,(104,91),(100,111));gem(104,90,5)
    shape('#a94321',(53,14),(74,14),(73,25),(97,36,79,56),
          (117,76,97,105),(84,123,51,119),(16,116,18,85),
          (19,69,42,55),(26,31,54,24))
    shape('#e57c25',(58,18),(70,19),(68,26),(87,41,69,56),
          (98,79,79,101),(52,125,24,98),(11,78,48,55),(31,35,57,27),edge=None)
    shape('#ffc239',(50,67),(72,65,66,82),(54,105,28,93),(21,75,50,67),edge=None)
    oval(57,40,13,10,'#ffd64f');oval(53,36,5,3,WHITE)
    shape('#75382a',(49,19),(47,8),(79,8),(76,20))
    oval(63,8,16,4,'#f3af67',INK,1.6)
    shape(GOLD,(48,17),(64,20,78,17),(78,24),(62,28,48,23))
    stroke(PALE,2,(51,20),(63,23,71,21))
    for w,col in [(11,INK),(7,'#be202d'),(2,'#ff6434')]:
        stroke(col,w,(36,53),(54,63,85,54))
    for j in range(5):
        t=tau*j/5;oval(59+11*cos(t),60+10*sin(t),7,8,'#f24238',INK,1.5)
        oval(58+11*cos(t),58+10*sin(t),4,4,'#ff8663')
    gem(59,60,6);spark(34,78,6);stroke(PALE,2,(62,115),(90,114,99,95))


def tile():
    shape('#8a4027',(11,74),(51,20),(76,3,106,27),(115,38,117,77),(74,110),(18,106))
    shape('#efa12d',(13,71),(53,18),(69,9,86,15),(51,67),(34,67),edge=None)
    shape('#ffde65',(18,65),(54,19),(68,12,79,15),(49,57),edge=None)
    for j in [0,15,30]:
        x=38+j;y=45-j
        stroke(INK,7,(x-2,y),(x+38,y-21,x+50,y+28))
        stroke(GOLD,4,(x-2,y),(x+38,y-21,x+50,y+28))
        stroke(PALE,2,(x-2,y-1),(x+14,y-10,x+26,y-4))
    oval(46,80,42,42,'#983f23',INK,3)
    oval(44,77,39,38,'#ffc547',INK,1.5);oval(44,77,33,32,'#9f4e27',INK,2)
    for j in range(8):
        a=tau*j/8
        def q(t,r):return (44+r*cos(t),77+r*sin(t))
        shape('#f6a02e',q(a-.46,10),q(a-.31,21),q(a,30),q(a+.29,18),q(a+.35,11),w=1.3)
        shape(PALE,q(a-.41,12),q(a,28),q(a,13),edge=None)
    gem(44,77,11);spark(19,53,7);stroke(PALE,2,(70,107),(85,92,84,72))


def shard():
    # A broken wall and handle, not a second intact bronze cauldron.
    shape('#622c84',(66,38),(73,9,103,15),(126,24,111,49),(96,61),(87,49),(104,36,96,29),(87,22,83,41))
    stroke(GOLD,4,(74,30),(82,8,105,20),(120,28,110,44))
    shape('#632281',(7,27),(55,46,104,32),(113,49),(95,58),
          (105,67),(93,84),(97,111),(82,120),(72,95),(40,102),(49,85),
          (31,78),(37,60),(16,61))
    shape('#ab57d2',(16,45),(47,54,69,51),(71,71,54,96),(46,97),(52,83),
          (35,76),(43,56),(19,57),edge=None)
    shape('#e9993a',(6,26),(60,41,109,26),(114,41),(66,61,12,42))
    stroke(PALE,3,(11,30),(70,46,108,29))
    shape('#a15028',(63,90),(95,78),(97,110),(83,119),(74,96))
    shape(PALE,(73,91),(87,87),(84,114),edge=None)
    shape(GOLD,(70,41),(95,61),(69,88),(45,60))
    shape('#f9e369',(49,60),(70,44),(67,61),(70,85),edge=None)
    gem(70,61,12,'#471365','#c54fe7','#ffd7ff')
    stroke(PALE,3,(12,42),(24,59),(41,58),(34,75),(52,83),(44,97))
    shape('#de92ff',(22,86),(34,93),(26,108),(13,98));spark(84,35,8)


def seal():
    shape('#6f2337',(13,53),(66,34),(116,54),(116,96),(61,119),(12,96))
    shape('#da4336',(13,56),(60,76),(60,116),(14,95),edge=None)
    shape('#ff9454',(12,51),(66,32),(116,54),(60,76))
    shape('#f3ae41',(12,85),(60,104),(116,84),(116,96),(60,119),(12,96))
    stroke(PALE,2,(16,91),(60,110),(110,91))
    for x,y in [(20,64),(40,72),(71,74),(90,66)]:
        s=1 if x<60 else -1
        stroke('#ffbe55',3,(x,y+15),(x,y),(x+13,y+5*s),(x+13,y+15+5*s),(x+7,y+15+3*s),(x+7,y+6+3*s))
    oval(64,39,35,35,'#8b362c',INK,3);oval(62,36,32,32,GOLD,INK,2)
    oval(61,35,26,26,'#bc5827',INK,1.5)
    shape('#173e45',(47,21),(77,21),(77,51),(47,51))
    shape('#49bdaa',(50,24),(73,24),(73,48),(51,48),(61,40),edge=None)
    stroke(PALE,4,(48,48),(48,22),(75,22));stroke(WHITE,3,(34,32),(37,11,57,7))
    spark(43,16,5)


def seed():
    for s in [-1,1]:
        shape('#0e6f62',(62,111),(64+s*50,112,64+s*58,56),(64+s*27,56,62,96))
        stroke('#7fdc62',3,(64+s*54,61),(64+s*38,85,64+s*30,85))
    shape('#0d584f',(61,6),(105,31,99,67),(96,103,61,112),(22,102,24,62),(24,32,61,6))
    shape('#20b977',(60,10),(98,40,83,72),(58,108,30,76),(13,50,60,10),edge=None)
    shape('#95ec64',(56,19),(78,38,53,56),(26,67,31,48),(38,28,56,19),edge=None)
    shape('#e7ff98',(66,18),(86,55,59,85),(70,54,63,40),edge=None)
    oval(45,36,6,5,WHITE);spark(50,42,7)
    for s in [-1,1]:
        shape('#ef746f',(64,111),(64+s*14,70,64+s*53,81),(64+s*36,123,64,111))
        shape('#ffb790',(64,108),(64+s*23,81,64+s*44,84),(64+s*29,101,64,108),edge=None)
    shape('#ffa171',(64,120),(37,104,64,76),(88,103,64,120))
    shape(PALE,(63,85),(53,103,63,113),edge=None);oval(62,60,3,4,'#0b6647')


def heart():
    shape('#643a36',(9,42),(20,21),(44,12),(65,31),(83,12),(108,20),
          (121,44),(111,73),(65,119),(14,74),w=3)
    shape('#c36e40',(11,42),(21,22),(44,14),(65,33),(82,14),(104,21),(108,50),
          (89,78),(65,115),(39,78),(18,65),edge=None)
    for color,points in [('#f6b853',[(13,43),(22,23),(43,15),(31,39)]),
                         ('#fa9951',[(32,38),(44,15),(63,32),(49,54)]),
                         ('#ffcc71',[(68,32),(83,15),(103,21),(87,40)]),
                         ('#7d4434',[(82,42),(103,22),(108,50),(91,77)]),
                         ('#e39753',[(16,45),(31,40),(51,73),(40,81)]),
                         ('#8f4536',[(52,65),(81,44),(87,82),(65,114)]),
                         ('#febe66',[(39,80),(54,76),(64,112)])]:
        shape(color,*points,w=1.25)
    for pts in [[(22,54),(38,54),(50,65),(68,32)],[(65,107),(69,74),(84,57),(105,56)],[(51,68),(76,64)]]:
        stroke('#652526',8,*pts);stroke('#f26124',5.2,*pts);stroke('#fff37b',2.5,*pts)
    shape('#e4541c',(46,61),(64,45),(82,61),(64,85),w=2.5)
    shape('#fff986',(53,61),(64,50),(76,61),(64,78),edge=None);spark(64,58,10)


def scroll():
    for j in range(5):
        x=14+j*21;y=[19,10,5,12,18][j]
        shape('#a38d82',(x+1,y+15),(x-8,y+3,x+4,y),(x+10,y+4),(x+17,y-1,x+20,y+5),
              (x+23,y+12,x+17,y+17),(x+16,105-y*.4),(x+25,116-y*.4,x+15,121-y*.4),
              (x+9,117-y*.4),(x-8,127-y*.4,x+2,103-y*.4),w=2.6)
        shape('#eddbc2',(x+2,y+13),(x-3,y+4,x+4,y+3),(x+10,y+7),(x+18,y+4),
              (x+11,y+19),(x+9,103),(x+2,110-y*.45),edge=None)
        stroke(WHITE,2,(x+3,y+6),(x+5,y+14),(x+4,43))
        stroke('#725750',1.6,(x+15,36),(x+8,47),(x+13,51),(x+4,61))
    for y in [31,88]:
        stroke(INK,10,(10,y),(56,y+8,117,y));stroke('#a32631',6,(10,y),(56,y+8,117,y))
        stroke('#ff7241',2,(12,y-2),(50,y+5,99,y))
    oval(64,63,23,23,'#5b3032',INK,2.5)
    shape('#ffefc6',(49,61),(42,44,63,42),(85,43,79,64),(73,70),(73,78),(55,78),(55,70))
    oval(57,58,5,6,INK);oval(70,58,5,6,INK);oval(58,57,2,2,'#5ef4ce');oval(71,57,2,2,'#5ef4ce')
    for x in [60,67]:stroke('#5a4032',2,(x,72),(x,78))


def crystal():
    shape('#b57939',(18,41),(68,5),(109,23),(106,67),(62,122),(41,93),(44,76),(24,66),w=3)
    for color,pts in [('#fff8bf',[(21,41),(68,7),(53,39)]),('#ffc749',[(69,7),(107,24),(53,39)]),
                      ('#fffefa',[(53,39),(106,24),(73,80),(60,114)]),('#ffcf57',[(22,43),(53,39),(60,114),(27,62)]),
                      ('#b5dafa',[(76,80),(105,26),(104,65),(65,114)]),('#da7a36',[(27,62),(46,76),(41,92),(59,113)])]:
        shape(color,*pts,edge='#89522a',w=1.4)
    shape('#f19a2d',(32,59),(61,53),(68,24),(73,52),(98,50),(72,61),(62,94),(60,64),edge=None)
    spark(66,57,21);stroke(WHITE,3,(27,42),(52,39),(101,26))
    for x,y,r in [(14,77,9),(97,93,12),(38,16,7)]:
        shape(PALE,(x,y-r),(x+r*.6,y),(x,y+r*1.4),(x-r*.6,y),w=1.8);spark(x,y,r*.44)


def cauldron():
    for x in [23,103]:
        stroke(INK,15,(x-9,47),(x-18,4,x+10,15),(x+18,26,x+8,46))
        stroke('#397a6b',10,(x-9,47),(x-18,4,x+10,15),(x+18,26,x+8,46))
        stroke('#eac266',3,(x-11,37),(x-14,10,x+9,14))
    for x,s in [(38,-1),(64,0),(90,1)]:
        shape('#274850',(x-12,85),(x+12,85),(x+7+s*7,110),(x+9+s*7,118),(x-10+s*7,118),(x-7+s*7,109))
        stroke('#6ec59e',3,(x-6,93),(x-4+s*7,113));stroke(GOLD,3,(x-7+s*7,113),(x+6+s*7,113))
    shape('#17394a',(10,41),(110,38),(117,62,106,84),(91,109,42,99),(10,95,10,41),w=3)
    shape('#358574',(15,51),(91,45),(108,78,79,92),(23,107,15,51),edge=None)
    shape('#69be99',(19,52),(75,50),(39,74),(25,74),edge=None)
    oval(64,43,59,15,'#bb7336',INK,3);oval(64,40,58,13,PALE,INK,1.5)
    oval(64,39,50,8,'#192c41',INK);oval(64,42,37,5,'#31bb96')
    shape('#57ffd5',(41,43),(54,35,48,26),(64,32,60,14),(76,18,73,33),
          (87,27),(85,39,77,44),edge='#11544d',w=1.6)
    shape(WHITE,(56,43),(70,36,64,26),(75,32,70,44),edge=None)
    for s in [-1,1]:
        def a(x,y):return 64+s*x,y
        pts=[a(43,59),a(38,83),a(24,86),a(22,68),a(31,66),a(30,76)]
        stroke(INK,7,*pts);stroke('#efbb59',3.5,*pts)
    shape('#cd8136',(64,53),(85,72),(64,95),(43,72))
    shape(PALE,(64,56),(49,72),(62,87),edge=None)
    gem(64,73,11);spark(28,50,6)


ICONS = {
    'ShaYiNingZhu': (bead, -11), 'DaTongFengXu': (wind, 6),
    'DaoTianMianJu': (mask, -12), 'HuaJiuHu': (wine, -15),
    'JinYuDianWa': (tile, -6), 'ZhuYunGuoPian': (shard, -12),
    'GuiJuTaYin': (seal, 8), 'BaoLianZi': (seed, -10),
    'ShiRenXin': (heart, 12), 'BaiGuShanJian': (scroll, 13),
    'BaiTianSuiPian': (crystal, -14), 'LianGuDing': (cauldron, 0),
}


def render(name):
    global draw
    paint, angle = ICONS[name]
    canvas = Image.new('RGBA',(128*S,128*S))
    draw = ImageDraw.Draw(canvas)
    paint()
    canvas = canvas.rotate(angle, expand=True, resample=Image.Resampling.BICUBIC)
    # Thin unified ink contour, including around sparks and small floating fragments.
    silhouette = canvas.getchannel('A').filter(ImageFilter.MaxFilter(11))
    base = Image.new('RGBA',canvas.size,INK)
    base.putalpha(silhouette)
    base.alpha_composite(canvas)
    base = base.crop(base.getbbox())
    base.thumbnail((119*S,119*S),Image.Resampling.LANCZOS)
    im = Image.new('RGBA',(128*S,128*S))
    im.alpha_composite(base,((im.width-base.width)//2,(im.height-base.height)//2))
    # Dry gouache grain and an upper-left bounce light, clipped by the painted alpha.
    rng = np.random.default_rng(int(hashlib.sha256(name.encode()).hexdigest()[:8],16))
    y,x = np.mgrid[0:128*S,0:128*S]/S
    grain = rng.normal(0,6,x.shape)
    for w,h in [(36,75),(120,210)]:
        grain += np.asarray(Image.fromarray(rng.normal(0,6,(h,w)).astype('f')).resize(im.size,Image.Resampling.BICUBIC))
    rgba = np.array(im)
    rgb = rgba[:,:,:3].astype(float)
    brightness = 1.04-.003*(x+y-108)+grain/140
    rgb *= np.where(rgb.mean(axis=2)>34, brightness, 1)[:,:,None]
    rgba[:,:,:3] = np.clip(rgb,0,255)
    return Image.fromarray(rgba).resize((128,128),Image.Resampling.LANCZOS)


if __name__ == '__main__':
    (OUT/'outline').mkdir(parents=True,exist_ok=True)
    for name in ICONS:
        img = render(name)
        img.save(OUT/(name+'.png'))
        white = Image.new('RGBA',img.size,'white')
        white.putalpha(img.getchannel('A'))
        white.save(OUT/'outline'/(name+'.png'))
