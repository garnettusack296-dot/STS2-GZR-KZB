"""Retouch the archived, uncropped illustrations for three canon corrections.

Run explicitly from the repository with the accepted batch in obj/repaint.
The original GPT renders are read-only. No credentials or API calls required.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'obj/repaint/1145e05746a9'
OUT = ROOT / 'assets/images/cards'
S = 2
SIZE = (500*S,380*S)
Y,X = np.mgrid[:SIZE[1],:SIZE[0]].astype('f') / S
RNG = np.random.default_rng(283285369)


def original(name):
    with Image.open(SOURCE/(name+'.original')) as image:
        return ImageOps.fit(image.convert('RGB'),SIZE,method=Image.Resampling.LANCZOS)


def image(data):
    return Image.fromarray(np.uint8(np.clip(data,0,255)))


def save(im,name):
    im.resize((500,380),Image.Resampling.LANCZOS).convert('RGBA').save(OUT/(name+'.png'))


def mask(points, radius=.7):
    m=Image.new('L',SIZE)
    ImageDraw.Draw(m).polygon([(round(x*S),round(y*S)) for x,y in points],255)
    return m.filter(ImageFilter.GaussianBlur(radius*S))


def palette(values,colors):
    xp=np.linspace(0,255,len(colors))
    return np.stack([np.interp(values,xp,channel) for channel in zip(*colors)],-1)


def stroke(draw,points,colour,width=1):
    draw.line([(int(x*S),int(y*S)) for x,y in points],colour,round(width*S),joint='curve')


def glint(draw,x,y,r):
    draw.polygon([(int((x+u*r)*S),int((y+v*r)*S)) for u,v in
                  [(0,-1),(.14,-.12),(.83,0),(.12,.12),(-.04,1),(-.12,.14),(-.71,0),(-.11,-.13)]],(255,255,245,239))


def crystal():
    im=original('HuaBaoGu')
    bud=mask([(232,28),(238,22),(257,36),(279,45),(302,55),(323,73),(344,97),(356,124),(358,144),
              (351,175),(337,160),(321,155),(296,132),(289,176),(265,222),(260,237),(251,213),(248,154),
              (239,141),(218,158),(195,195),(189,202),(168,184),(155,167),(151,144),(155,120),(173,91),
              (197,72),(233,53),(235,48)],1.35)
    a=np.asarray(im,dtype='f'); r,g,b=a.transpose(2,0,1)
    lum=.43*r+.43*g+.14*b
    col=palette(lum,[(6,9,36),(23,47,104),(28,102,163),(66,165,218),(129,220,251),(197,250,255),(255,255,247)])
    # Chisel translucent facets into the existing painted folds; keep their inkwork.
    facets=[([(235,25),(258,59),(213,96),(188,149),(202,91)],26),
            ([(258,58),(267,41),(271,67),(214,103)],-24),
            ([(167,136),(204,90),(189,150),(191,199)],22),
            ([(193,190),(207,123),(291,72),(251,132)],20),
            ([(208,121),(288,71),(257,83)],-28),
            ([(291,72),(321,98),(307,144),(279,154)],-32),
            ([(291,72),(279,154),(249,183)],21),
            ([(270,162),(305,129),(260,222)],-17),
            ([(319,81),(354,120),(336,146)],37)]
    for triangle,v in facets:
        col+=np.asarray(mask(triangle,.3),dtype='f')[:,:,None]*(v/255)
    # Keep leaves at the edge of the silhouette green.
    fringe=mask([(141,145),(209,101),(357,118),(363,199),(256,248),(176,204)],3)
    w=np.maximum(np.asarray(bud,dtype='f')*np.clip((r-g+8)/15,0,1),
                 np.asarray(fringe,dtype='f')*np.clip((r-g-3)/11,0,1))
    im.paste(image(col),mask=image(w))
    d=ImageDraw.Draw(im,'RGBA')
    for points in [[(193,183),(207,122),(288,72)],[(216,102),(271,67),(267,43)],
                   [(250,180),(279,154),(292,76)],[(278,154),(306,142)],[(294,75),(321,98)],[(178,120),(202,91)]]:
        stroke(d,points,(216,255,255,155),.65)
    glint(d,207,122,12);glint(d,282,80,6);glint(d,264,163,4)
    save(im,'HuaBaoGu')


def lantern():
    im=original('DouShuaiHua')
    a=np.asarray(im,dtype='f');r,g,b=a.transpose(2,0,1)
    # The calyx below the storage vessel retains the original brushwork.
    petal=mask([(10,110),(78,110),(82,68),(109,42),(160,78),(264,130),(378,126),(351,188),
                (420,199),(426,224),(370,266),(312,300),(233,288),(188,251),(114,225),(50,211)],3)
    red=palette(.23*r+.47*g+.30*b,[(19,10,20),(49,12,33),(123,13,41),(205,28,42),(250,60,31),(255,132,43),(255,238,161)])
    im.paste(image(red),mask=image(np.asarray(petal)*np.clip((b-r+9)/27,0,1)))
    # Inflated, vertically lobed scarlet petals. Use the source folds and a second
    # crop of painted petals for local variations inside the luminous chamber.
    u=X-202+.19*(Y-150); v=Y-144-.15*(X-202)
    t=np.clip(v/94,-1,1)
    w=48+59*np.maximum(0,1-t*t)**.72
    f=u/w
    fold=np.arcsin(np.clip(f,-1,1))*9+.33*t
    grain=np.asarray(original('HuaBaoGu').convert('L'),dtype='f')
    texture=grain[np.int32((147+v*.72)*S).clip(0,SIZE[1]-1),np.int32((245+u*.67)*S).clip(0,SIZE[0]-1)]
    fine=texture-np.asarray(image(texture).filter(ImageFilter.GaussianBlur(6)),dtype='f')
    lobes=np.cos(fold); edge=1-np.abs(f)
    lum=149-44*t*t-50*f*f-26*f-23*t+18*lobes+11*np.sin(fold*2)+fine*.78
    lum+=64*np.exp(-((t+.24)**2+(.76*f+.21)**2)*3.6)
    lum-=46*np.clip((-lobes-.87)/.13,0,1)
    lum+=27*np.clip((np.sin(fold)-.87)/.13,0,1)
    lum+=RNG.normal(0,3,lum.shape)
    red=palette(lum,[(27,8,21),(67,11,24),(127,8,25),(191,14,30),(237,33,29),(255,82,24),(255,169,43),(255,248,141)])
    inside=np.minimum(w-np.abs(u)+2*lobes,94-np.abs(v)+5*lobes)+.014*fine
    im.paste((35,8,18), (0,0,*SIZE),image((inside+4)*200))
    im.paste(image(red),mask=image((inside+1)*190))
    d=ImageDraw.Draw(im,'RGBA')
    # Mouth shaped like a curled leaf, open for incoming provisions.
    for i,c in enumerate([(35,11,22),(173,48,12),(255,158,28),(255,232,106),(102,29,17),(34,13,25)]):
        h=54-i*1.3; b=18-i*1.55;tt=np.linspace(0,np.pi*2,91)
        pts=[(round((219+h*np.cos(q))*S),round((48+b*np.sin(q)+9*np.cos(q)-i)*S)) for q in tt]
        d.polygon(pts,c)
    for x,y,k in [(202,34,7),(218,23,10),(233,15,9),(247,8,6)]:
        d.ellipse(((x-k)*S,(y-k*.88)*S,(x+k)*S,(y+k*.88)*S),(255,174,31),(109,40,8),3)
        glint(d,x-2,y-2,k*.7)
    for y in (210,216):
        pts=[(x,y+.17*(x-193)-.005*(x-193)**2+1.2*np.sin(x*.08)) for x in range(96,279)]
        stroke(d,pts,(75,12,28,171),5);stroke(d,pts,(237,121,23,241),2)
        stroke(d,pts[21:61],(255,239,125,226),1.4)
    for x,y,k in [(190,214,11),(187,231,5),(186,241,3)]:
        d.ellipse(((x-k)*S,(y-k)*S,(x+k)*S,(y+k)*S),(143,29,12),(255,188,50),3)
        glint(d,x-1,y-1,k*.82)
    glint(d,143,87,12);glint(d,136,111,4)
    save(im,'DouShuaiHua')


def bone():
    im=original('SongGuGu')
    # Patch tree canopy with storm clouds from the same painting, preserving
    # fleeing silhouettes, then use the render's exaggerated curves to imply sag.
    a=np.asarray(im,dtype='f')
    left=im.crop((0,0,117*S,61*S)).resize((500*S,220*S),Image.Resampling.BICUBIC)
    backdrop=np.asarray(left,dtype='f')
    weight=np.clip((220-Y-.15*np.abs(X-242))/30,0,1)*np.clip((514-X)/65,0,1)
    a[:220*S]=a[:220*S]*(1-weight[:220*S,:,None])+backdrop*weight[:220*S,:,None]
    # Preserve the moon and build a streaked texture from the lower clouds.
    storm=original('ZhaoZaiGu').crop((0,156*S,500*S,358*S)).resize(SIZE)
    a+=(np.asarray(storm,dtype='f')-67)*weight[:,:,None]*.48
    # Replace the remaining root of the old tree with waves of rust-coloured dust.
    dust=original('ZhaoZaiGu').crop((0,235*S,243*S,377*S)).resize((500*S,196*S))
    blend=np.asarray(mask([(24,260),(135,246),(274,182),(340,201),(314,285),
                           (362,308),(357,343),(251,364),(161,388),(110,384),(50,342),(4,333)],8),dtype='f')[184*S:,:,None]/255
    a[184*S:]=a[184*S:]*(1-blend)+np.asarray(dust,dtype='f')*blend*.74
    # Resample an intact, ivory joint and draw the shaft into a drooping curve.
    # Parameterize the texture along the length of the bone, not the canvas.
    src=original('GuZhuGu'); texture=np.asarray(src,dtype='f')
    cut=mask([(234,42),(234,32),(240,26),(247,24),(259,30),(265,40),(273,39),(282,43),(293,54),
              (294,62),(289,69),(277,75),(267,75),(252,87),(235,106),(225,124),(229,132),
              (229,144),(222,150),(208,151),(193,143),(183,141),(168,133),(163,124),
              (169,113),(178,109),(192,108),(205,94),(224,69),(231,57),(229,49)],.7)
    # u increases across the frame; v follows the sagged center line.
    u=(X-104)/290
    clamped=np.clip(u,0,1)
    spine=110+126*np.sin(clamped*np.pi)**2-32*clamped
    slope=126*np.pi/290*np.sin(2*clamped*np.pi)-32/290
    # Liquefying bone hangs from its underside in viscous, tapered strands.
    flow=np.zeros_like(X)
    drops=[(135,27,4),(171,37,3.5),(204,23,4),(237,65,7),(252,32,4),(289,39,5),(323,59,4),(350,28,4)]
    for x,length,radius in drops:
        flow+=length/(1+((X-x)/radius)**2)
    v=(Y-spine-flow*np.clip((Y-spine)/19,0,1))/np.sqrt(1+.52*slope*slope)
    ax=246-39*u-.53*v
    ay=66+54*u-.37*v
    # Expand the knuckles relative to the shaft.
    k=np.maximum(-u,0)-np.maximum(u-1,0)
    ax+=71*k;ay-=105*k
    ix=(ax*S).round().astype(int).clip(0,SIZE[0]-1)
    iy=(ay*S).round().astype(int).clip(0,SIZE[1]-1)
    m=np.asarray(cut)[iy,ix]/255
    b=texture[iy,ix]
    shade=np.clip((Y-spine+8)/35,0,1)
    variation=np.asarray(original('SongGuGu').convert('L'),dtype='f')
    variation-=np.asarray(image(variation).filter(ImageFilter.GaussianBlur(8)),dtype='f')
    b=b*(1-shade[:,:,None]*np.array([.18,.34,.46]))+variation[:,:,None]*.14
    b+=np.exp(-((Y-spine+13)/9)**2)[:,:,None]*np.array([24,14,4])
    shadow=np.asarray(image(m*255).filter(ImageFilter.MaxFilter(13)),dtype='f')/255
    a*=1-shadow[:,:,None]*.82
    a=a*(1-m[:,:,None])+b*m[:,:,None]
    im=image(a)
    d=ImageDraw.Draw(im,'RGBA')
    for x,y,w in [(135,181,3),(171,250,3),(238,337,5),(323,235,4),(351,171,3)]:
        d.ellipse(((x-w-1)*S,(y-2*w)*S,(x+w+1)*S,(y+2*w)*S),(49,21,22))
        d.ellipse(((x-w)*S,(y-w*2)*S,(x+w)*S,(y+w)*S),(220,160,94))
        stroke(d,[(x-1,y-w),(x-1,y)],(255,236,169,242),1.5)
    for pts in [[(142,111),(147,125),(141,124),(146,137),(142,133)],[(144,126),(137,130)],
                [(218,184),(235,204),(225,201),(239,220),(235,206)],[(228,201),(213,194),(209,199)],
                [(279,188),(282,181),(290,201),(312,193),(304,200)],[(289,200),(289,208)],
                [(336,139),(329,129),(330,135),(323,126)],[(330,133),(340,122)]]:
        stroke(d,[(x+1.5,y-1) for x,y in pts],(255,240,193,205),2)
        stroke(d,pts,(76,35,31,233),1.4)
    save(im,'SongGuGu')


if __name__=='__main__':
    crystal();lantern();bone()
