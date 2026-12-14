"""Render the Year Beast triptych from the mod's own art. Requires Pillow and NumPy."""
from pathlib import Path
from math import sin, cos, pi
import random
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps, ImageChops

ROOT = Path(__file__).resolve().parents[1] / 'assets/images'
CARDS = ROOT / 'cards'
S = 3
rng = random.Random(127)

def source(name):
    return Image.open(CARDS / (name + '.png')).convert('RGB')

def rgb(a):
    return Image.fromarray(np.clip(a, 0, 255).astype('uint8'))

def cm(v):
    return tuple(round(t*S) for t in v)

def field(size):
    w,h=size
    y,x=np.indices((h,w))
    return x-w/2,y-h/2

def sky(size):
    x,y=field(size)
    a=np.arctan2(y,x)
    r=np.hypot(x,y)
    src=np.asarray(source('SuiYingToken'),float)
    u=(r*1.7+a*30+15*np.cos(a*5)+24*np.sin(r/65))%498
    v=(42+28*np.sin(a*3+r/30)+14*np.cos(r/17+a))
    img=src[v.astype(int),u.astype(int)]*[.63,.91,1.06]
    img+=np.exp(-((r-155)**2/5000))[:,:,None]*[2,24,36]
    return rgb(img)

def overlay(im,layer):
    bright=layer.convert('L').point(lambda x:max(0,x-80))
    base=Image.composite(layer.convert('RGB'),im,layer.getchannel('A'))
    for radius,f in [(5,.5),(28,.72)]:
        glow=bright.filter(ImageFilter.GaussianBlur(radius*S))
        base=ImageChops.screen(base,ImageOps.colorize(glow,'black',(int(f*255),int(f*142),int(f*47))))
    return base

def dust(im,n):
    w,h=im.size
    layer=Image.new('RGBA',im.size)
    d=ImageDraw.Draw(layer)
    for _ in range(n):
        x,y=rng.randrange(w),rng.randrange(h)
        a=rng.random()**4*2+.15
        c=rng.choice(['#fff9dc','#ffb441','#5bbdbd','#cc8134'])
        d.ellipse((x-a*S,y-a*S,x+a*S,y+a*S),c)
        if a>2:
            d.line((x-7*S,y,x+7*S,y),'#ffd58c',2)
            d.line((x,y-5*S,x,y+5*S),'#fffadc',2)
    return overlay(im,layer)

def seal(im,r,cy):
    cx=im.width/2/S
    layer=Image.new('RGBA',im.size)
    d=ImageDraw.Draw(layer)
    for dr in [-15,-3,0,6]:
        b=r+dr
        for k in range(12):
            d.arc(cm((cx-b,cy-b,cx+b,cy+b)),30*k+1,30*k+28,'#e8ad56',rng.randint(1,3))
    for k in range(120):
        a=k*pi/60
        def pt(t):return cm((cx+t*cos(a),cy+t*sin(a)))
        d.line((pt(r-4),pt(r-(23 if k%10==0 else 10))),'#fff2ae',4 if k%10==0 else 2)
        if k%10==0:
            x,y=pt(r+6)
            d.polygon([(x-10,y),(x,y-10),(x+10,y),(x,y+10)],'#ffe4a1')
    return overlay(im,layer)

def save(im,name,size):
    im=im.resize(size,Image.Resampling.LANCZOS)
    x,y=field(size)
    shade=1.12-.36*((x/size[0])**2+(y/size[1])**2)*2.7
    grain=np.random.default_rng(23).normal(0,3.3,x.shape)
    rgb(np.asarray(im)*shade[:,:,None]+grain[:,:,None]).convert('RGBA').save(CARDS/(name+'.png'))

# A sliver of the river caught in the iris.
eye=ImageOps.mirror(source('JiaoJingGu').crop((74,58,430,329))).resize(cm((500,380)))
x,y=field(eye.size)
r=np.hypot(x/S,y/S-1)
ink=ImageOps.colorize(eye.convert('L'),'#050818','#83ded4',mid='#164155')
a=np.asarray(ink,dtype=float)
a+=np.asarray(sky((500,380)).resize(eye.size))*.34
mask=np.clip((89-r)/20,0,1)[:,:,None]
a=a*(1-mask)+np.asarray(eye)*mask*[1.23,1.05,.83]
eye=seal(rgb(a),86,189)
save(dust(eye,155),'NianShouTongGu',(500,380))

# A single engraved scale, suspended over a whirlpool.
base=seal(sky((500,380)).resize(cm((500,380))),157,190)
x,y=field(base.size)
u=(x*.961+y*.276)/S
v=(y*.961-x*.276)/S
z=np.maximum(0,(v+28)/190)
r=np.hypot(u/126,v/151)+.75*z**3
f=np.arctan2(v,u)
metal=np.exp(-((r-.91)/.037)**2)+.53*np.exp(-((r-.79)/.014)**2)+.62*np.exp(-((r-.975)/.009)**2)
metal*=.8+.26*np.sin(f*5+3*r)
blue=(.5+.5*np.cos(8*r+2*f))**3+np.sin(35*r+f*6)*.08
b=np.array(base,dtype=float)
patina=np.array(source('NianGu').resize(base.size),dtype=float)
face=patina*.13+blue[:,:,None]*[20,61,65]+[6,11,19]+metal[:,:,None]*[245,181,84]
b=np.where((r<1)[:,:,None],face,b)
scale=rgb(b)
mark=source('NianGu').crop((215,137,338,238)).resize(cm((157,129)))
mark=ImageOps.colorize(mark.convert('L').point(lambda k:max(0,k-64)*1.35),'black','#ffdb7b')
layer=Image.new('RGB',base.size);layer.paste(mark,cm((169,105)))
fade=Image.new('L',base.size)
ImageDraw.Draw(fade).ellipse(cm((180,110,312,224)),255)
layer=ImageChops.multiply(layer,fade.filter(ImageFilter.GaussianBlur(10*S)).convert('RGB'))
scale=ImageChops.screen(scale,layer)
scale=ImageChops.screen(scale,layer.filter(ImageFilter.GaussianBlur(13)))
save(dust(scale,200),'NianShouLinGu',(500,380))

# The beast's face is drawn in mirrored, tapered brush strokes.
def mask_art():
    layer=Image.new('RGBA',cm((600,844)))
    d=ImageDraw.Draw(layer)
    dark='#080e1b';jade='#134253';gold='#e5a64d';light='#fff0b4'
    for side in [-1,1]:
        def p(x,y):return cm((300+side*x,355+y))
        def stroke(c,*pts,w=1,edge=None):
            xy=[p(x,y) for x,y in pts]
            if w==0:d.polygon(xy,c,outline=edge,width=3)
            else:d.line(xy,c,width=round(S*w),joint='curve')
        for k in range(42):
            t=k/41
            a=-1.34+t*2.97
            length=rng.uniform(190,306)
            dx,dy=cos(a),sin(a)
            def point(r,b):return (r*dx-b*dy,r*dy+b*dx)
            root=point(80,-14); tip=point(length,-53-38*sin(12*t))
            mid=point(length*.69,11);tail=point(length*.83,-27)
            stroke(rng.choice([jade,dark,'#193141','#142332']),root,point(length*.64,-36),tip,tail,mid,point(134,27),w=0,edge='#99733d')
            stroke(rng.choice([gold,'#3f96a1','#88673c']),root,mid,tail,tip,w=.8)
        stroke(dark,(0,-133),(85,-117),(204,-168),(183,-62),(141,-22),(151,45),(98,122),(44,158),(-2,158),w=0,edge=gold)
        stroke(jade,(88,-105),(189,-156),(141,-67),(148,-117),w=0,edge=gold)
        stroke(dark,(48,-82),(69,-156),(143,-210),(162,-285),(171,-212),(149,-157),(104,-107),(98,-72),w=0,edge=light)
        stroke(gold,(58,-107),(80,-157),(146,-208),(162,-278),(155,-201),(93,-145),w=0)
        for k in range(7):
            stroke('#ce9045',(85+10*k,-144-9*k),(112+9*k,-126-10*k),w=1.6)
        stroke('#245463',(5,-119),(44,-85),(125,-77),(85,-60),(29,-52),(12,-12),w=0)
        stroke(gold,(13,-9),(34,-60),(104,-79),(159,-119),(124,-70),(59,-43),w=0)
        stroke(light,(24,-18),(48,-49),(131,-77),(95,-50),(65,-31),w=0)
        stroke('#fa9e28',(31,-7),(73,-25),(119,-45),(86,-8),(52,4),w=0,edge=light)
        stroke(light,(35,-6),(107,-36),(77,-9),(59,-5),w=0)
        stroke(dark,(62,-20),(69,-27),(67,-5),w=0)
        stroke('#226072',(114,-23),(94,10),(55,27),(105,18),(137,-7),(118,47),(73,69),(50,49),(32,42),(30,6),(42,18),(79,7),w=0,edge=gold)
        stroke(gold,(0,48),(25,39),(58,56),(46,74),(11,79),(0,88),w=0)
        stroke(dark,(0,55),(39,54),(11,68),(0,82),w=0)
        stroke(light,(0,86),(31,98),(73,84),(104,58),(79,101),(55,145),(64,104),(28,113),w=0)
        stroke(gold,(0,153),(27,144),(46,125),(33,167),(0,201),w=0)
        for k in range(4):
            stroke(gold,(22,79+k*4),(75,64+k*4),(162,59+k*9),(233,96+k*8),(281,68+k*9),w=1 if k else 2)
            stroke(gold,(2,-130+k*17),(18,-96+k*16),(1,-59+k*11),w=1.6)
    # Reflect the finished half to keep the taper of the chin clear of the mane.
    half=layer.crop((layer.width//2,0,layer.width,layer.height))
    layer.paste(ImageOps.mirror(half),(0,0))
    return layer

bg=sky((600,844)).resize(cm((600,844)))
bg=seal(bg,239,354)
beast=overlay(bg,mask_art())
river=source('SuiYingToken').crop((0,278,500,380)).resize(cm((600,185)))
flow=Image.new('RGB',bg.size)
flow.paste(river,cm((0,581)))
fade=Image.new('L',bg.size)
ImageDraw.Draw(fade).ellipse(cm((-25,611,625,728)),220)
flow=ImageChops.multiply(flow,fade.filter(ImageFilter.GaussianBlur(30*S)).convert('RGB'))
beast=ImageChops.screen(beast,flow.filter(ImageFilter.GaussianBlur(5)))
beast=dust(beast,490)
save(beast,'ShangGuNianShouBian',(600,844))
icon=beast.crop(cm((125,180,475,530))).convert('RGBA')
alpha=Image.new('L',icon.size);ImageDraw.Draw(alpha).ellipse((0,0,icon.width-1,icon.height-1),255)
icon.putalpha(alpha)
for sz,suffix in [(88,''),(32,'_p')]:
    icon.resize((sz,sz),Image.Resampling.LANCZOS).save(ROOT/'powers'/('NianShouFormPower'+suffix+'.png'))
