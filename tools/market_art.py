"""Paint the merchant's translucent sky, light brush swash and two loose props.
No screen captures or game resources are inputs. Run with python tools/market_art.py.
"""
from math import sin, cos, pi, exp
from pathlib import Path
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[1] / 'assets/images/market'
OUT.mkdir(parents=True, exist_ok=True)
rng = random.Random(811)
noise = np.random.default_rng(9821)
W, H = 1920, 1080

def sky():
    # Warm, wind-carved banks around an empty center. Leave the rug and hand visible.
    y,x = np.mgrid[:H,:W].astype(np.float32)
    def paper(w,h):
        a = noise.normal(128, 32, (h,w)).clip(0,255).astype('uint8')
        return (np.float32(Image.fromarray(a).resize((W,H), Image.Resampling.BICUBIC))-128)/32
    grain = paper(W,H)*.065 + paper(330,490)*.1 + paper(89,127)*.16 + paper(18,27)*.2
    rim = (np.abs((x - 950) / 950)**3.2 + np.abs((y-542) / 552)**3.4).clip(0,1)
    haze = (np.sin(x*.006+y*.003) * .35 + 1 + grain) * rim
    a = np.zeros((H,W,4), dtype='uint8')
    a[:,:,0] = np.clip(34 + 55*haze,0,255)
    a[:,:,1] = np.clip(13 + 31*haze,0,255)
    a[:,:,2] = np.clip(28 + 4*haze,0,255)
    a[:,:,3] = np.clip(70 + 44*rim + grain*6,0,150)
    surface = Image.fromarray(a)
    smoke = Image.new('RGBA',(W,H))
    d = ImageDraw.Draw(smoke)
    for side in (-1,1):
        for top in (-1,1):
            for j in range(9):
                r = rng.randrange(40,120)
                ox = rng.uniform(0,312)
                oy = 82 + j*49 + rng.uniform(-26,16)
                def at(u,v): return (960+side*(960-ox-u),540+top*(540-oy-v))
                cloud = [at(r*cos(t*.075)*exp(-t/42),.7*r*sin(t*.075)*exp(-t/39)) for t in range(119)]
                tail = [at(-r*2.9*(1-u/100), r*(.05*sin(u*.09)-.9*(1-u/100))) for u in range(101)]
                d.line(tail+cloud,fill=(240,141,42,47),width=6)
                d.line(cloud,fill=(255,215,118,rng.randrange(38,88)),width=2)
            for i in range(4):
                line=[]
                for t in range(850):
                    lift=30 + i*11 + (1-t/860)**4 * 260 + 25*cos((t+i*11)*.013)
                    line.append((960+side*(984-t),540+top*(540-lift)))
                d.line(line,(239,170,77,32),15-i*3)
                d.line(line,(255,198,98,52),2)
    surface=Image.alpha_composite(surface,smoke.filter(ImageFilter.GaussianBlur(2.1)))
    spots=Image.new('RGBA',(W,H))
    d=ImageDraw.Draw(spots)
    for i in range(160):
        x,y=rng.randrange(W),rng.randrange(H)
        if 230<x<1630 and 105<y<957:continue
        r=rng.choice([1,1,2,2,4,7,9])
        d.polygon([(x,y-r*1.6),(x-r*.24,y-1),(x-r,y),(x-r*.24,y+1),(x,y+r*1.6),(x+r*.23,y+1),(x+r,y),(x+r*.23,y-1)],(255,211,99,rng.randrange(40,147)))
    surface=Image.alpha_composite(surface,spots)
    arr=np.array(surface)
    arr[:,:,3]=(arr[:,:,3]*np.clip((np.arange(H)[:,None]-65)/64,0,1)).astype(np.uint8)
    Image.fromarray(arr).save(OUT/'Aether.png', optimize=True)

def swash():
    pic=Image.new('RGBA',(600,180)); d=ImageDraw.Draw(pic)
    for j in range(720):
        v=rng.uniform(-1,1)
        color=rng.choice(['#34172c','#251426','#32162a','#532534']) if abs(v)<.88 else rng.choice(['#9f532a','#784129','#bd8044','#ffc558'])
        shift=rng.gauss(-12 if v>0 else 6,8)
        lo=int(31+abs(v)**3*74+shift+rng.uniform(0,31))
        hi=int(569-abs(v)**3*74+shift+rng.uniform(-31,0))
        line=[(t,92+v*57 + 4*cos(5*t/400)-3*sin(t/130)+rng.uniform(-1.7,1.7)) for t in range(lo,hi,9)]
        d.line(line,fill=color+('a0' if abs(v)>.86 else 'ff'),width=rng.randrange(1,6))
    pic.resize((448,134),Image.Resampling.LANCZOS).save(OUT/'Brush.png')

def props():
    size=4
    def blank():
        global image,pen
        image=Image.new('RGBA',(256*size,)*2); pen=ImageDraw.Draw(image)
    def p(points): return [(x*size,y*size) for x,y in points]
    def stroke(points,c,w): pen.line(p(points),fill=c,width=w*size,joint='curve')
    def shape(points,c,w=0):
        pen.polygon(p(points),c)
        if w:stroke(points+[points[0]],'#221530',w)
    def disc(x,y,r,c): pen.ellipse(((x-r)*size,(y-r)*size,(x+r)*size,(y+r)*size),fill=c)
    def save(name): image.resize((256,256),Image.Resampling.LANCZOS).save(OUT/(name+'.png'))
    blank()
    for x,y,r,col in [(124,138,108,'#231124'),(124,140,98,'#a84222'),(129,126,105,'#2e1522'),(129,126,98,'#f2a235'),(133,125,82,'#b85a1d'),(135,130,72,'#ffbe41')]:disc(x,y,r,col)
    shape([(48,80),(65,52),(112,30),(168,42),(191,61),(135,53),(88,65),(61,104)],'#ffe386')
    shape([(100,88),(171,96),(161,167),(90,158)],'#61301c',9)
    shape([(106,100),(161,106),(155,151),(98,145)],'#331932')
    stroke([(91,168),(163,178),(177,100)],'#ffe46a',6)
    save('Cash')
    blank()
    shape([(26,62),(74,51),(96,31),(151,41),(175,23),(220,42),(211,96),(230,164),(204,214),(155,208),(119,228),(71,216),(34,225),(46,166),(23,110)],'#a3562b',11)
    shape([(33,65),(77,56),(99,37),(143,48),(175,29),(214,45),(197,99),(220,167),(202,201),(151,196),(120,215),(80,203),(39,217),(51,166),(28,107)],'#e4a858')
    shape([(78,55),(100,37),(109,123),(121,214),(86,205),(76,150)],'#ffe09b')
    shape([(142,49),(174,30),(154,102),(163,199),(139,201),(134,113)],'#ffe896')
    shape([(35,68),(71,58),(43,80),(32,111)],'#fff0b3')
    for x,y,r in [(87,114,31),(131,105,43),(167,108,24),(69,121,15)]:
        shape([(x-r,y),(x-4,y-r),(x+r,y)],'#674032')
        shape([(x-r+8,y-3),(x-4,y-r+7),(x,y-7),(x-11,y-11)],'#f1c571')
    stroke([(54,141),(84,129),(101,146),(124,131),(154,138),(184,116),(204,129)],'#476060',6)
    for i in range(15):disc(82+5*i,183-31*i/15+sin(i*.47)*9,2.8,'#9b3131')
    for l in [[(154,141),(181,170)],[(180,139),(153,169)]]:stroke(l,'#a22124',7)
    stroke([(65,209),(91,201),(109,207)],'#6e3424',4)
    shape([(172,196),(192,172),(200,200)],'#623229',4)
    for x,y,r,c in [(182,63,22,'#2c1830'),(182,63,16,'#cc4430'),(183,64,9,'#ff9a4d')]:disc(x,y,r,c)
    save('Map')

if __name__=='__main__':
    sky(); swash(); props()
