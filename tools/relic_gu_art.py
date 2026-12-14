"""Red iron relic: paired embers and a smelted crystal, on a repainted relic sky."""
from pathlib import Path
from math import sin,cos,pi
from PIL import Image,ImageOps,ImageDraw,ImageFilter
import random

root=Path(__file__).resolve().parents[1]/'assets/images'
cards=root/'cards'
random.seed(522)
bg=ImageOps.mirror(Image.open(cards/'BaiYinSheLiGu.png').convert('L'))
im=ImageOps.colorize(bg,'#0e1027','#fff5b7','#b83912',midpoint=146).resize((1500,1140))
d=ImageDraw.Draw(im)
def loc(x,y):return int(3*(275+x)),int(3*(157+y))
def rock(x,y,r,phase):
    return [loc(x+r*cos(phase+i*pi/4),y+r*.91*sin(phase+i*pi/4)) for i in range(8)]
def fire(x,y,r):
    for i in range(r,0,-1):
        f=1-i/r
        d.ellipse([loc(x-i,y-i),loc(x+i,y+i)],(255,int(65+190*f),int(25+205*f*f)))
    for a in [0,pi/2]:
        d.polygon([loc(x+cos(a+j*pi/2)*(r*1.8 if j%2==0 else 4),y+sin(a+j*pi/2)*(r*1.8 if j%2==0 else 4)) for j in range(4)],'#fff9cd')
outer=rock(0,0,120,-.24);inner=rock(-12,-7,82,-.04)
d.polygon(outer,'#301123',outline='#260f1c',width=10)
for i in range(8):
    for pts,palette in [([outer[i],inner[i-1],outer[i-1]],['#f8691e','#fdcb61','#8b1d17','#ff9231']),([outer[i],inner[i],inner[i-1]],['#642037','#e34118','#982021','#ffbe40']),([inner[i-1],inner[i],loc(3,8)],['#71162c','#c82018','#430f2a','#fb3917'])]:
        d.polygon(pts,random.choice(palette),outline='#59101b',width=5)
        d.line(pts[:2],fill='#ffba54',width=3)
for j in range(20):
    t=j*pi/10
    d.line([loc(7,7),loc(7+cos(t)*random.randrange(25,65),7+sin(t)*random.randrange(28,61))],fill='#ff9124',width=4)
for s in [-1,1]:
    t=.67*s
    d.line([loc(147*cos(a)*cos(t)-48*sin(a)*sin(t),147*cos(a)*sin(t)+48*sin(a)*cos(t)) for a in [i*pi/100 for i in range(101)]],fill='#ffe692',width=6)
    fire(s*95,73,11)
fire(7,7,24)
im=im.resize((500,380),Image.Resampling.LANCZOS).filter(ImageFilter.UnsharpMask(1,70))
im.convert('RGBA').save(cards/'ChiTieSheLiGu.png')
src=Image.open(cards/'LianYunGu.png').crop((66,0,446,380)).convert('RGBA')
mask=Image.new('L',src.size);ImageDraw.Draw(mask).ellipse((1,1,378,378),fill=255)
src.putalpha(mask.filter(ImageFilter.GaussianBlur(5)))
for suffix,size in [('',88),('_p',32)]:src.resize((size,size),Image.Resampling.LANCZOS).save(root/'powers'/('LinkedLuckPower'+suffix+'.png'))
