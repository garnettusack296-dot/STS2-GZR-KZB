"""Eight original refinement portraits. Offline: Pillow + NumPy, no image inputs.

python -B tools/refine_moon_art.py [CardName ...] creates missing portraits only.
Paths are hand-drawn in a 500 x 380 coordinate space. A slash separates cubic
or straight segments. All images are inked at double scale before dry brushing.
"""
from math import cos, sin, pi, hypot
from pathlib import Path
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[1] / 'assets/images/cards'
S = 2
W, H = 500*S, 380*S
Y, X = np.indices((H, W), dtype='f')/S
INK = '171424'
PALE = 'fff2ba'


def rgb(col):
    return tuple(bytes.fromhex(col))


def canvas(array):
    global image, pen
    image = Image.fromarray(np.clip(array, 0, 255).astype('uint8'))
    pen = ImageDraw.Draw(image, 'RGBA')


def noise(w, h):
    return np.asarray(Image.fromarray(rng.standard_normal((h, w), dtype='f')).resize((W, H), Image.Resampling.BICUBIC))


def field(a, b, k):
    return np.array(rgb(a), dtype='f') + k[..., None]*(np.subtract(rgb(b), rgb(a), dtype='f'))


def sky(seed, dark, lit, cx, cy, inclination=0, whirl=0):
    global rng, dice, wash, bristle, grid
    rng = np.random.default_rng(seed)
    dice = random.Random(seed)
    transform()
    wash = sum(noise(7*2**i, 5*2**i)*(.67**i) for i in range(7))
    # Run a broken dry brush along the wind, curving around the local heat source.
    u, v = X-cx, Y-cy
    dist = np.hypot(u, v)
    line = v + u*inclination + 19*np.sin(u/76 + v/92) + wash*3
    line = line*(1-whirl) + whirl*dist
    grid = ((Y*S).astype(int), (X*S).astype(int))
    bristle = sum(noise(13*2**i, 82*2**i)[(line*S).astype(int) % H, grid[1]]*.71**i for i in range(4))
    tone = .06 + .87*np.exp(-(dist/184)**2) + .085*wash + .066*bristle
    tone += .10*(bristle+wash > 1.35) - .07*(wash+bristle < -.8)
    canvas(field(dark, lit, np.maximum(tone, -.06)))


def glow(x, y, radius, color, strength):
    light = np.exp(-((X-x)**2+(Y-y)**2)/radius**2)*strength
    canvas(np.asarray(image, dtype='f') + light[..., None]*np.array(rgb(color), dtype='f'))


def transform(x=0, y=0, angle=0, sx=1, sy=1):
    global origin, ax, ay
    a = angle*pi/180
    origin = x, y
    ax = sx*cos(a), -sy*sin(a)
    ay = sx*sin(a), sy*cos(a)


def point(x, y):
    return (round(S*(origin[0]+ax[0]*x+ax[1]*y)), round(S*(origin[1]+ay[0]*x+ay[1]*y)))


def path(data):
    p = []
    for step in data.split('/'):
        numbers = list(map(float, step.split()))
        if len(numbers) == 6:
            a, b = p[-1]
            c, d, e, f, g, h = numbers
            for i in range(1, 33):
                t = i/32
                r = 1-t
                p.append((a*r**3+3*c*r*r*t+3*e*r*t*t+g*t**3, b*r**3+3*d*r*r*t+3*f*r*t*t+h*t**3))
        elif len(numbers) == 2:
            p.append(tuple(numbers))
        else:
            raise ValueError(step)
    return p


def shape(c, data, edge=None, w=2.6, alpha=255):
    pts = [point(*p) for p in (path(data) if isinstance(data, str) else data)]
    if c:
        pen.polygon(pts, rgb(c)+(alpha,))
    if edge:
        pen.line(pts+[pts[0]] if c else pts, rgb(edge)+(alpha,), max(1, round(w*S)), joint='curve')


def line(c, data, w=1.4, alpha=255):
    shape(None, data, c, w, alpha)


def dot(c, x, y, rx, ry, edge=None, w=2, alpha=255):
    shape(c, [(x+rx*cos(i*pi/32), y+ry*sin(i*pi/32)) for i in range(64)], edge, w, alpha)


def flick(c, data, width, alpha=255):
    p = path(data)
    sides = [], []
    for i, (x, y) in enumerate(p):
        a, b = p[max(i-1, 0)]
        j, k = p[min(i+1, len(p)-1)]
        r = width*sin(pi*i/(len(p)-1))**.8/(2*max(.001, hypot(j-a,k-b)))
        for side, sign in zip(sides, (-1, 1)):
            side.append((x+sign*r*(b-k), y+sign*r*(j-a)))
    shape(c, sides[0]+sides[1][::-1], alpha=alpha)


def glint(x, y, r, col='fffadd'):
    shape(col, [(x-r,y), (x-.1*r,y-.12*r), (x+2,y-1.4*r), (x+.12*r,y-.12*r),
                (x+r,y), (x+.1*r,y+.12*r), (x-2,y+1.4*r), (x-.12*r,y+.12*r)])


def splinters(cx, cy, n, colors, near=95, far=300, bearing=0, sweep=2*pi):
    for _ in range(n):
        a = dice.uniform(bearing-sweep/2, bearing+sweep/2)
        l = dice.uniform(near, far)
        x, y = cx+cos(a)*l, cy+sin(a)*l*.77
        s = dice.uniform(.4, 2.8)**2
        dx, dy = cos(a)*s, sin(a)*s
        shape(dice.choice(colors), [(x-dy*.55,y+dx*.55), (x+dx*2.8,y+dy*2.8),
              (x+dy*.44,y-dx*.44), (x-dx*.62,y-dy*.62)], alpha=dice.randint(145,255))


def finish():
    # Let pigments intrude across contours in broken, directional strokes. Keep
    # highlights small; the dark, wider ink marks need to survive card reduction.
    a = np.asarray(image, dtype='f')
    y, x = grid
    fibers = .45*bristle + .34*noise(146, 181) + .23*noise(390, 256)
    def sample(dx, dy):
        return a[np.clip(y+np.rint(dy*S).astype(int), 0,H-1), np.clip(x+np.rint(dx*S).astype(int),0,W-1)]
    ground = sample(fibers+.42*wash, -.6*fibers+.36*noise(93,86))
    drag = sample(3.1*bristle+1.4*wash, -2*bristle+1.2*wash)
    k = np.clip(.12+.22*(np.abs(fibers)-.4),0,.56)[...,None]
    a = ground*(1-k)+drag*k
    # Scumbled paint, slight vignetting, and a low-intensity bloom from the
    # lightest pigments only. This pass reads only the freshly drawn canvas.
    bloom = Image.fromarray(np.clip((a-141)*1.8,0,255).astype('uint8'))
    a += .19*np.asarray(bloom.filter(ImageFilter.GaussianBlur(7*S)),dtype='f')
    a *= (1.018 + .029*wash + .029*bristle - .16*((X-250)**2/62500+(Y-190)**2/36100))[...,None]
    a += (2.2*bristle+1.4*wash+noise(W,H)*5)[...,None]
    return Image.fromarray(np.clip(a,0,255).astype('uint8')).resize((500,380), Image.Resampling.LANCZOS).convert('RGBA')


def sheng_lian():
    sky(514, '1c1226', 'bd4931', 240, 227, whirl=.74)
    for x, y, a in [(96,351,-48), (363,388,28), (36,227,-76), (468,153,65)]:
        transform(x,y,a)
        shape('752938','0 90/-107 -84 28 -110 -36 -251/37 -192 -18 -159 32 -138/15 -185 72 -210 52 -266/119 -196 11 -73 57 3',alpha=152)
        flick('f0732f','7 2/-37 -134 42 -90 51 -214',10,178)
    transform()
    splinters(242,195,87,['ff914b','ce5835','ffc96b','652037','ffe999'])
    glow(235,232,111,'ff9721',.76)
    # The chrysalis has just opened. A darker outer skin peels back, leaving
    # an incandescent, ragged edge. The nearer forewing is foreshortened.
    for side in (-1,1):
        transform(237,217,15,side,1)
        shape('632b32','-6 127/54 119 155 71 151 -53/121 -42/115 -68/98 -25/76 -39/60 -6/41 -21/-12 56',INK,4)
        shape('9f4931','10 111/85 80 98 54 145 -39/120 86 56 111 10 111')
        shape('f39537','-7 91/33 56 66 53 93 -13/95 14/128 -24/124 15/136 -7/124 36 52 81 -7 91')
        shape('ffdc69','-8 82/40 41/63 -8/75 5/99 -24/102 -8/142 -42/107 9 63 65 -8 82')
        line('ffeeae','3 109/56 105 117 60 132 22',2)
        # Hinged, translucent flight membranes and their ribbing.
        transform(251,172,15,side*(1.11 if side<0 else .89),1)
        shape('398e85','27 -2/68 -43 160 -24 192 59/162 64 95 46 27 -2',INK,3)
        shape('97dfbd','31 -3/104 -13 134 20 183 54/103 26 53 24 31 -3')
        line('224846','25 -3/106 -2 125 20 188 57/130 17/150 10',1.6)
        line('ffe09c','43 -8/100 -28 162 3 181 40',2)
        shape('944027','33 8/39 -61 131 -54 169 -121/180 -67 149 -12 132 -7/149 -10/99 38 52 31 33 8',INK,4)
        shape('dd7627','37 6/68 -40 133 -44 168 -112/147 -1 90 -1 37 6')
        shape('ffcc54','38 0/64 -57 143 -44 169 -117/149 -24 102 -41 38 0')
        shape('ffdf78','51 14/83 4 137 -10 157 -53/124 15 74 17 51 14')
        flick('fff1b0','37 -2/88 -62 131 -32 168 -112',5)
        flick('6c2d28','83 -9/110 -34 142 -34 148 -66',4)
        dot('602727',105,-16,13,7,INK)
        dot('49c7a2',107,-18,8,4)
        dot('fbffb8',110,-20,3,1.5)
        # Three pairs of jointed, hooked limbs.
        for y, angle, scale in [(-31,-43,.99),(5,9,1.09),(36,33,.92)]:
            transform(251-y*.25,171+y,15+angle*side,side*scale,scale)
            shape('b0632b','20 -4/72 -24/83 -17/105 22/116 17/103 39/72 -7/33 14',INK,3)
            shape('ffda65','26 -1/72 -20/83 -14/102 21/78 -5/70 -11')
            dot('cf6929',74,-16,8,7,INK)
            dot('ffdc7a',77,-19,4,3)
    transform(251,169,15)
    shape('411c23','0 -42/-95 -10 -38 89 0 121/41 73 84 -23 0 -42',INK,4)
    for y, size in [(81,22),(64,32),(43,41),(23,48)]:
        transform(251-.26*y,169+.966*y,15,size/43,1)
        shape('a14a27','-43 0/-36 25 -12 24 0 34/11 21 36 26 43 0/0 -17', INK,3)
        shape('ffc553','-42 0/-18 3 -9 8 0 17/15 0 22 7 42 0/32 17 17 6 0 26/-10 15 -27 18 -42 0')
        flick(PALE,'-39 2/-20 14 -6 11 0 22',4)
    transform(251,169,15)
    shape('d67923','0 -47/-45 -59 -66 -2 -40 25/-22 43 -14 36 0 66/18 40 45 36 50 5/56 -22 38 -52 0 -47', INK,4)
    shape('ffcd50','-50 4/-53 -35 -20 -49 17 -43/7 -30/-21 -26 -31 -22 -34 0/-24 24/-44 14')
    shape('642324','-39 0/-26 14 -8 8 0 43/11 11 26 23 40 -9/19 10 0 -52 -39 0')
    dot('ee9a2e',0,1,24,28,INK,3)
    dot('902223',0,-1,17,21,'ffe992',3)
    dot('fc5124',2,2,14,15)
    dot('ffb137',5,7,9,8)
    glint(-6,-9,12)
    # Crown and inward-curled feelers frame the living beetle's face.
    for s in (-1,1):
        transform(251,169,15,s,1)
        line(INK,'16 -64/56 -147 81 -105 94 -151',6)
        flick('ffad38','15 -64/56 -147 81 -105 94 -151',3.5)
        shape('ffc34f','78 -114/96 -133 78 -139 95 -163/94 -146 111 -127 78 -114',INK,2)
    transform(251,169,15)
    shape('643330','-34 -28/-53 -68 -20 -85 0 -77/33 -81 50 -45 31 -23/12 -11 -21 -13 -34 -28',INK,4)
    for s in (-1,1):
        transform(251,169,15,s,1)
        shape('23af9d','10 -44/35 -70 47 -49 30 -33/19 -23 10 -34 10 -44',INK,3)
        flick('caffcf','13 -35/23 -31 36 -42 36 -53',6)
        dot('fffbc6',28,-47,3,3)
        shape('e99124','2 -12/6 -58 30 -45 42 -82/17 -73 7 -82 0 -102/-7 -75 -9 -56 2 -12',INK,2.5)
        shape('ffdc65','3 -42/12 -65 31 -55 38 -76/17 -66 8 -76 0 -90')
    transform(251,169,15)
    shape('fab139','-3 -51/-20 -79 -17 -113 9 -140/6 -111/21 -120/6 -103 2 -81 -3 -51',INK,3)
    flick(PALE,'-7 -60/-14 -96 -1 -112 7 -137',6)
    transform()
    glow(255,167,43,'ff7d17',.35)
    glint(148,103,9)
    splinters(242,240,29,['ffa637','ffdb84','a23422','ffdb57'],65,188,1.5,3.1)


def chi_ren():
    sky(380, '131621', '853332', 291, 187, inclination=.52)
    # The cut rises out of the smoking forge; the heel of the blade is white hot.
    shape('431b2d','-12 256/110 103 126 231 316 -22/296 56/397 -17/264 184 378 86 550 39/554 396/-17 414')
    shape('8d232c','-22 245/136 151 92 174 235 59/181 151/262 112/229 171/357 163 423 52 515 55/450 92 491 104 365 205/423 211 444 161 535 152/343 231 274 426 -21 304')
    shape('d13320','-30 260/98 159 197 243 282 62/280 115/331 50/258 189 422 106 490 61/454 134 381 107 348 203/407 184 447 195 518 133/458 237 336 192 329 278/341 229 470 271 534 205/386 335 329 230 21 421')
    shape('fe6221','111 203/221 179 227 148 237 124/183 282 406 210 444 146/415 185/493 173/447 224 311 221 301 298/311 254 171 329 133 310')
    flick('ffbb3c','-15 324/165 153 358 370 534 157',14)
    splinters(261,208,88,['fcaf48','ff6536','ffcf85','ec5431'],75,280)
    shape('0c1020','149 396/267 346/287 359/379 296/420 301/510 227/533 396')
    shape('4b2430','264 347/301 320/362 301/342 325/383 300/320 350/311 335')
    flick('ff8538','278 337/365 279 418 289 523 213',4)
    # Braided tassel and leather-bound grip.
    shape('a81e32','65 301/11 289 33 215 -19 211/26 201 34 253 42 228/27 277 78 253 65 301',INK,3)
    flick('ff5437','63 292/17 262 52 243 -16 209',6)
    transform(161,241,-31)
    shape('77342c','-124 -15/-119 16/6 13/5 -17',INK,4)
    for i in range(-113,-4,19):
        shape('321c28',[(i,-14),(i+13,-13),(i+23,13),(i+10,13)],INK,1.4)
        line('f37c3f',[(i,-14),(i+12,-12),(i+18,2)],2)
    shape('b15e29','-114 -20/-147 -6/-141 8/-111 23/-108 8',INK,3)
    shape('ffcc65','-143 -5/-119 -17/-112 -13/-115 11/-121 -8')
    transform()
    shape('771834','154 216/217 140 324 151 392 73/381 93/451 26/409 168 295 220 180 263',INK,5)
    shape('e32a2a','157 214/243 131 363 139 445 36/382 164 310 140 175 242')
    shape('ff642a','159 217/221 178 320 165 371 117/367 126/439 50/361 189 266 142 172 237')
    shape('ffb83f','171 237/262 173 372 204 451 26/418 158 290 216 182 260')
    shape('fff58f','184 249/285 207 373 191 438 62/382 192 278 220 182 260')
    flick('ff9740','183 191/267 136 312 176 443 40',4)
    shape('ffce4b','203 209/225 172 260 196 279 168/271 189/318 167/279 203 263 166 203 209')
    flick('780f29','216 214/264 179 306 213 358 157',5)
    # A hinged, backswept tiger-tooth guard.
    shape('4c2330','166 279/121 244 146 209 92 177/160 172 185 212 180 235/199 235 204 269 246 289/195 287 194 271 166 279',INK,4)
    shape('c35724','102 181/156 182 127 219 175 224/157 196/201 221 161 252 226 285/193 259 168 284 145 236/152 220')
    shape('ffd16a','100 180/139 182 150 194 156 204/135 196/156 226/171 220/156 233')
    flick('ffca49','149 245/182 278 184 262 229 285',5)
    dot('dd842e',165,237,22,23,INK,3)
    dot('8c1324',166,238,15,17,INK)
    shape('ff8e27','163 254/155 237/170 219/175 241')
    glint(169,231,11)
    glow(322,170,76,'ff4820',.39)
    glint(353,166,15)
    splinters(230,218,28,['ffd966','ffb659','ffffa5'],64,227,.24,1.3)


def yu_yi():
    sky(903, '282332', 'eab972', 218, 145, inclination=-.3)
    # Dusty amber light through a bamboo grove, visible through the jade fins.
    for x, y, a in [(72,192,14),(415,190,-12),(486,105,18),(156,154,-7),(30,89,26)]:
        transform(x,y,a)
        line('272330','0 -300/0 340',14,156)
        for h in (-95,25,145):
            transform(x-h*sin(a*pi/180),y+h*cos(a*pi/180),a)
            line('241c27','-9 2/9 -2',5,187)
            line('fdd281','-7 5/5 3',1.5,130)
            line('251e2d','0 0/23 -46 64 -57 114 -86',3,193)
            for i in (21,46,63,96):
                flick('212431',f'{i} {-i*.81}/{i+18} {-i*.84} {i+30} {-i*.7} {i+66} {-i*.33}',10,190)
    transform()
    splinters(257,153,53,['ebd783','fff4a3','ffa148'],87,263)
    glow(233,163,140,'fd9f58',.24)
    # Raised collar, shadow lining and long plate-skirt.
    transform(236,185,-9)
    shape('0f2933','-133 -74/-64 -105/-58 -139/7 -143/68 -124/64 -91/127 -60/81 30/127 154/33 134/-6 113/-85 149/-142 136/-84 45',INK,5)
    shape('19534d','-63 -132/-36 -145 47 -146 69 -124/24 -103/-33 -107')
    flick('a3ffce','-66 -130/-34 -149 36 -146 70 -126',6)
    shape('101827','-53 -125/-21 -135 25 -138 57 -122/9 -72')
    for i in range(-2,3):
        transform(238+i*31,228-i*5,-9-i*10,1,1-abs(i)*.075)
        shape('17685c','-18 -9/-39 89/-4 124/35 101/18 -6','10202a',4)
        shape('229979','-13 5/-26 86/0 107/4 8')
        shape('71e6a3','-13 11/-33 89/-6 111/-18 86')
        line('f6c875','-31 92/-5 115/29 96',4)
        line('a2efbe','-23 76/-3 92/23 81',2)
    for s in (-1,1):
        transform(236,185,-9,s,1)
        shape('217566','-3 -65/51 -93/58 -127/126 -71/77 42/0 72',INK,3)
        for y in (21,-13,-49):
            transform(236+.15*y,185+.99*y,-9,s,1)
            shape('206966','-8 -8/91 -30/76 6/41 15 21 30 0 38',INK,3)
            shape('38b992','4 -5/70 -22/50 4/7 26')
            shape('9cface','8 8/51 -15/37 3/8 21')
            flick('9effd5','2 34/21 17 47 14 76 4',4)
        # Shell-shaped shoulder caps, stacked so each overlaps the next.
        for j in (2,1,0):
            transform(236+s*(95+12*j)-8,114+28*j-15*s,-9+s*(3+j*6),s*(1.13 if s<0 else .95),1)
            shape('1a5e55','-42 -12/-17 -33 17 -50 85 -39/63 -21 70 9 105 35/37 18 20 33 -17 47/-29 18',INK,4)
            shape('299b76','-37 -13/-16 -19 24 -43 79 -38/50 -17 51 1 81 25/29 5 5 15 -17 33')
            shape('68da97','-31 -13/12 -27 28 -34 74 -36/20 -13 45 -10 51 12/27 -3 -13 16 -16 24')
            shape('c2ffcd','-25 -10/6 -28 21 -28 70 -35/34 -23 17 -24 -14 -2/-18 9')
            shape('e2b456','60 -4/63 16/86 28/60 18 2 27 -17 41/-15 31/10 19 37 14 60 17')
            dot('ffd87c',-6,18,4,5,INK,1.2)
            flick('105551','12 -1/20 -13 35 -8 51 -22',3)
        transform(236,185,-9,s,1)
        shape('16736a','0 -14/19 -82 46 -81 62 -128/70 -104 75 -84 88 -74/58 -52 28 -37 0 -14',INK,4)
        shape('71ecba','9 -28/26 -84 51 -79 60 -123/53 -82 75 -81 72 -76/58 -66 38 -58 9 -28')
        line('ffdf88','0 -22/18 -65 51 -71 62 -125',4)
    transform(236,185,-9)
    shape('322631','-89 32/-18 54 6 58 85 32/82 59/21 76 -49 71 -88 53',INK,3)
    flick('ffcb6b','-90 36/-34 59 16 63 87 36',5)
    flick('ffeea1','-88 52/-39 73 31 77 84 55',4)
    shape('c18432','-38 57/0 28/40 55/-3 83',INK,3)
    shape('ffdd7a','-34 56/0 32/20 54/-14 68')
    dot('087b67',0,55,17,18,INK,3)
    dot('a2ffcb',-4,51,9,10)
    glint(-8,47,10)
    transform()
    glow(175,132,110,'4dfff1',.19)
    glint(104,98,14)
    flick('85f4b5','-74 225/80 422 452 341 542 101',8,167)
    flick('daffbd','13 301/178 411 387 306 451 255',3,187)


def yue_mang():
    sky(10, '160e29', '184a87', 185, 194, inclination=.2, whirl=.28)
    # Indigo storm, scattering crystal slivers away from a single origin.
    shape('343363','-15 51/170 107 59 -13 311 7/138 23 136 157 -16 139',alpha=158)
    shape('3a3486','-45 277/168 439 282 199 548 225/273 266 370 393 -49 395',alpha=144)
    flick('7b66cc','-18 307/161 406 381 194 527 249',10,123)
    flick('5487bf','-14 292/132 383 376 206 543 230',3,196)
    splinters(176,182,69,['a4e9fe','8296ff','5b57af','269ddb'],99,314)
    glow(155,181,131,'156de6',.5)
    # Three distinct crystal lances: the outer barbs are shorter and diverge.
    for angle, size, width in [(-24,.91,.84),(19,.95,.92),(-4,1.09,1.14)]:
        transform(169,181,angle,size,width)
        shape('263d98','0 -5/133 -34/282 -7/156 20/116 17/6 5','121731',4)
        shape('319df7','0 -5/128 -32/274 -7/130 -3')
        shape('84e0ff','23 4/123 -20/274 -7/140 6')
        shape('e0ffff','5 0/137 -8/280 -7/123 5')
        shape('446bea','156 17/138 6/229 0')
        shape('80deff','142 -30/191 -24/159 -17')
        flick('e4ffff','102 -27/146 -36 208 -18 275 -8',2.5)
        shape('a1eeff','199 20/236 11/223 20')
        shape('6ed2fc','99 -40/120 -51/152 -42')
    transform()
    # A hooked, rough-cut sapphire. Large, alternating dark and luminous facets
    # keep the crystal readable even where the three light streaks converge.
    shape('193373','263 30/194 77 166 121 177 185/186 266 247 288 311 320/197 341 89 291 74 204/51 103 144 32 263 30',INK,6)
    shape('244ac0','259 31/164 80/112 153/109 227/198 293/295 316/164 314 36 219 102 112/145 60 196 36 259 31')
    shape('3175e7','258 31/170 76/117 137/96 181/109 112/166 65')
    shape('8dc9ff','260 30/149 73/103 122/144 66')
    shape('bdfaff','226 34/157 65/105 105/148 63')
    shape('3362cc','172 76/156 147/107 156')
    shape('13b4ee','169 76/102 156/126 179/138 136')
    shape('97f0fd','92 149/138 134/102 192')
    shape('1764c8','91 156/110 188/81 215')
    shape('59caff','92 227/108 186/154 214/146 260')
    shape('5d6ae9','95 231/147 258/137 293')
    shape('409ff2','140 287/146 258/201 289/258 313/186 311')
    shape('9aeefb','140 233/218 277/164 272')
    shape('57ccfd','146 214/149 101/253 36/153 140/171 201/209 261')
    shape('b0f4ff','312 319/188 291 144 224 157 151/168 97 222 53 261 30/198 84 164 118 178 187/190 261 247 288 312 319')
    flick('f1ffff','251 37/81 170 215 294 312 319',6)
    shape('49a6ff','106 180/149 165/167 182/143 214','182a67',3)
    shape('8afeff','112 181/143 172/161 183/142 207')
    shape('ffffff','118 182/152 183/139 197')
    line('67e4ff','92 232/149 259/203 286/193 301',2)
    glint(143,183,24)
    glint(166,66,10)
    glow(171,180,63,'47cdff',.48)
    splinters(179,180,23,['93dbff','e7f7fe','77cbdf'],110,220,pi,3.2)


def yue_xuan():
    sky(125, '11182a', '38614b', 292, 194, whirl=.64)
    # The green current has just hooked around the back of a broken stone spire.
    for x, y, k in [(503,43,1),(412,151,.58),(27,75,.8),(80,132,.78)]:
        transform(x,y,0,k,k)
        shape('182333','-131 450/-26 186/-21 65/11 -29/79 95/104 441',alpha=178)
        shape('36514d','-24 182/-23 67/10 -23/7 138',alpha=149)
    transform()
    shape('0a695c','-16 189/113 -6 380 -4 425 109/421 28 86 -40 -16 96')
    flick('70ca81','-32 128/57 41 338 -28 422 107',10)
    flick('b1ff97','-44 121/84 7 297 2 369 53',3)
    shape('202032','50 367/111 241/105 180/118 137/111 111/129 58/200 43/229 74/208 142/228 162/211 238/264 348',INK,4)
    shape('4b5050','119 112/136 65/192 48/172 123/160 235/104 297/135 154')
    shape('767457','129 67/201 45/219 71/178 73/153 94')
    shape('303742','171 106/225 76/208 145/218 157/196 160/156 222')
    line('7d975d','112 110/123 93/137 87/147 63/187 48',5)
    line('9c9b62','188 85/177 110/192 131/184 155',3)
    flick('51cb8a','-45 137/4 0 301 -44 436 84',3)
    shape('287c5b','-27 129/77 22 177 34 233 30/98 24 -53 99 78 163/209 224 299 82 424 131/357 252 249 334 -11 225')
    shape('68d183','-17 108/24 46 101 26 180 33/75 39 -32 86 61 145/41 119/143 179 256 110 338 146/178 194 48 244 -17 164')
    shape('daff99','-4 105/39 59 100 52 115 45/16 85 -6 126 67 155/47 136/116 177 162 152 226 156/128 200 -2 199 -4 105')
    flick('ffffbd','9 101/-10 207 231 173 298 145',6)
    flick('91f9a4','-8 182/146 300 258 162 466 234',6)
    splinters(198,177,65,['bbff8a','32df90','eee976','5ca168'],86,259)
    # The weapon turns back toward the viewer. Its hooked horns are deliberately
    # unequal to give the leading edge a strong sense of foreshortening.
    shape('0f4446','304 61/510 146 409 374 85 320/227 297 343 198 304 61',INK,6)
    shape('12865e','309 67/445 159 382 307 119 318/253 297 361 196 309 67')
    shape('15d382','314 78/436 198 296 290 125 317/245 277 346 203 314 78')
    shape('affd96','310 71/415 220 256 290 97 319/253 295 342 174 310 71')
    shape('70e77f','318 72/494 166 403 370 86 320/272 334 506 255 318 72')
    shape('eaffbc','307 65/483 168 398 354 95 321/330 340 479 205 307 65')
    flick('e9ffc3','312 71/349 180 261 292 102 318',6)
    flick('104e47','390 158/411 228 328 291 218 311',9)
    flick('66feae','367 136/391 203 330 259 274 279',4)
    shape('225c47','300 272/351 237 346 200 349 170/370 220 346 255 300 272')
    shape('0c5754','331 271/364 248/372 210/392 223/368 260',INK,2)
    shape('a1f659','345 263/372 220/373 244')
    shape('faff99','342 261/363 244/368 230/369 250')
    flick('9add61','69 309/194 270 254 221 275 178',3)
    glint(364,243,17)
    glow(343,252,93,'35ff85',.34)
    flick('efff9b','27 302/113 400 379 341 442 260',5)
    for x,y,a in [(96,248,26),(427,67,-39),(424,294,125),(87,343,-9),(28,270,49),(302,114,63)]:
        transform(x,y,a)
        shape('458159','-22 0/-4 -17 8 -5 28 1/15 8 4 14 -22 0',INK,2)
        shape('b0d84d','-21 0/-10 -12 7 -7 24 1/-6 -3')
    transform()


def yue_ni_shang():
    sky(342, '17132e','604b97', 245,123, inclination=.36)
    dot('7b9be9',237,105,89,89,alpha=117)
    dot('b7e7ff',237,105,74,74)
    dot('ece9fc',234,102,71,70)
    flick('b49cca','-35 89/144 -2 201 94 340 24',12,106)
    flick('7869a9','114 43/201 105 365 -8 538 35',7,152)
    glow(227,100,93,'899aff',.28)
    splinters(253,165,37,['d6b6e3','8ed6ff','d8effa'],99,259)
    # A robe made of moonlight unfolds from its crossed collar. The long sleeves
    # blow apart; a bright sash comes forward across both to form the guard.
    shape('24335e','203 97/166 139 41 83 -48 221/19 172 78 245 145 188/126 228 23 309 -51 245/30 364 123 311 206 186/263 142',INK,4)
    shape('446cc1','202 104/104 153 66 100 -21 201/79 150 65 229 158 171/157 218 105 217 65 277/157 245 195 186 202 104')
    shape('81e6fd','-12 190/76 101 103 166 201 106/130 176 70 132 -12 190')
    shape('aeb4fc','-19 281/113 366 142 205 180 177/106 282 49 281 -19 281')
    shape('312762','263 110/345 93 402 194 521 58/493 116 450 138 428 180/348 262 303 186 261 150',INK,4)
    shape('5657c6','266 111/346 110 437 195 509 61/413 166 450 235 296 170')
    shape('95d8ff','268 111/364 114 405 189 511 62/435 190 370 142 268 111')
    shape('9ca5fc','319 164/414 259 446 134 495 104/422 162 427 209 319 164')
    shape('293575','208 92/228 85 251 89 271 115/323 102 353 178 277 205/273 278 406 339 485 313/378 378 284 305 230 325/136 372 109 324 31 351/157 288 229 250 196 165/166 136 188 104 208 92',INK,4)
    shape('427ad5','210 206/273 194/328 344 443 315 455 321/326 365 218 288 85 338/156 295 206 271 210 206')
    shape('85d9fc','247 213/211 297 165 311 81 338/184 281 204 290 223 201')
    shape('9fcefe','259 205/280 312 351 324 431 327/298 348 264 265 259 205')
    shape('5452b1','249 211/230 263 227 310 124 331/204 307 210 300 287 323')
    flick('9bc4ff','252 217/242 288 264 312 317 325',10)
    flick('e1ecff','64 342/169 302 206 250 222 201',5)
    shape('5971c9','197 108/227 129 234 149 254 177/254 120/293 108/319 144/264 213/222 205/185 127')
    shape('151935','206 93/250 89 258 98 276 110/234 154',INK,3)
    shape('73c9f1','206 93/210 136 266 141 271 197/241 197/165 130',INK,3)
    shape('e9faff','203 96/210 132 260 151 266 180/232 145 199 128 191 106')
    shape('4197e7','270 106/283 137 228 156 218 206/265 204/267 157 343 142 270 106',INK,3)
    shape('bdeaff','271 106/316 133 251 149 229 189/239 153 282 135 271 106')
    shape('de8ddc','205 177/221 189 261 186 284 175/277 207/248 218 229 216 205 201',INK,3)
    line('fff5c9','206 182/226 192 261 189 280 181',3)
    # Front sash catches an incoming arrow.
    shape('347ee0','-34 97/63 83 74 344 395 211/506 162 355 59 533 17/396 115 556 158 431 236/90 423 57 117 -34 149',INK,4)
    shape('71cafc','-37 100/66 102 83 354 400 215/500 159 370 69 520 25/417 61 534 186 418 233/106 373 81 142 -37 134')
    flick('e4faff','-16 107/89 113 99 354 406 213',8)
    flick('c7eaff','486 41/416 75 534 205 350 263',8)
    flick('9d9dff','30 154/75 236 179 383 443 224',6)
    line('e9e5fa','113 236/197 307 328 305 441 232',2)
    shape('db925e','215 181/242 224 267 177 271 171/267 225 217 233 215 181',INK,2.5)
    flick('ffedab','216 182/240 225 265 186 271 171',6)
    dot('4a4798',243,195,10,13,INK)
    dot('ecbcff',240,190,5,6)
    glint(238,189,9)
    transform(411,232,-32)
    line(INK,'0 0/124 0',9)
    line('cf8145','12 -1/122 -1',4)
    shape('d89157','-4 0/31 -15/25 0/33 13',INK,3)
    shape('fff8af','1 0/29 -13/20 0')
    transform()
    splinters(407,232,19,['ffeda7','ffd164','ddb6d4'],8,73)
    glint(407,232,25)
    glow(406,230,44,'ffbe57',.55)
    glow(212,266,71,'39aeff',.33)


def yue_hen():
    sky(420, '142032','547283', 344,133, inclination=.28)
    # Narrow valley looking back along the scar, with its cold reflection broken
    # into ripples. Distant mountain washes stay darker than the silver cut.
    dot('9aafbb',366,84,45,45)
    shape('ffe1ab','338 49/337 105 389 121 411 75/415 146 304 138 325 65',alpha=245)
    glow(366,86,65,'ffcf8e',.23)
    flick('bea9a9','241 84/354 61 389 92 553 51',9,149)
    flick('859aab','217 89/409 107 430 47 542 86',3,191)
    shape('344858','-20 241/100 103/129 99/176 152/214 115/251 170/280 150/298 167/358 127/383 168/439 123/520 109/536 266/-30 267')
    shape('213347','-23 70/91 107/155 177/178 161/225 197/265 174/293 216/367 179/433 109/523 78/537 292/-43 298')
    shape('162436','-28 100/100 166/179 222/221 237/281 245/396 189/420 149/520 113/521 283/-22 286')
    shape('305269','-28 242/503 239/516 390/-20 399')
    for _ in range(94):
        y = dice.uniform(242,380)
        x = dice.uniform(0,500)
        l = dice.uniform(15,113)
        flick(dice.choice(['182b42','6a919e','1d3958']),f'{x} {y}/{x+l*.44} {y-3} {x+l*.7} {y+2} {x+l} {y}', dice.uniform(1,5),159)
    for _ in range(33):
        y = dice.uniform(248,370)
        x = 375-(y-240)*1.54+dice.uniform(-36,36)
        line('b3d9da',[(x,y),(x+dice.uniform(4,33),y-1)],dice.uniform(.5,2.8),128)
    shape('0f1628','-32 85/7 111/48 146/70 212/163 255/119 267/210 317/144 313/237 390/-19 407')
    shape('11192a','326 407/390 324/370 323/438 263/428 246/501 154/521 392')
    # Several bamboo stems separate into upper and lower halves at the cut.
    for x,y,a,k in [(83,247,-13,1.23),(147,233,8,.82),(35,269,11,.71),(450,157,15,.59)]:
        transform(x,y,a,k,k)
        shape('0d1424','-15 -270/15 -272/13 -16/-15 -8')
        shape('0a1320','-13 17/14 9/21 300/-18 300')
        line('416173','10 14/16 289',4)
        line('385c6c','11 -250/9 -16',4)
        for yy in (-130,-39,89):
            line('121b2b',[(-17,yy),(16,yy-1)],10)
            line('496674',[(-16,yy-4),(12,yy-6)],1.5)
        dot('c2f4eb',0,13,13,5,INK,1.5)
        dot('395463',0,13,8,3)
        line('131c2a','1 -39/26 -81 64 -85 102 -97',4)
        for xx,yy in [(41,-75),(64,-87),(82,-92),(91,-92)]:
            flick('0c1425',f'{xx} {yy}/{xx+19} {yy-12} {xx+49} {yy-45} {xx+59} {yy-40}',12)
            flick('182336',f'{xx} {yy}/{xx+24} {yy-10} {xx+23} {yy+15} {xx+47} {yy+29}',9)
    transform()
    # A hairline ray, then a much brighter needle-thin crescent at its far end.
    flick('4092b5','-43 307/86 229 325 187 564 112',36,97)
    flick('a2dcea','-53 291/95 240 328 180 535 125',13,192)
    flick('fffced','-52 294/146 219 337 183 570 115',5.5)
    flick('d7f5ff','-36 332/139 199 290 205 502 136',2.4)
    shape('5688ab','180 313/356 260 395 179 284 55/431 178 373 270 180 313','182135',3)
    shape('aeedff','191 310/366 251 397 177 284 55/420 176 361 265 191 310')
    flick('ffffe9','174 315/384 250 374 148 284 55',10)
    flick('ceecfb','256 301/335 267 400 208 348 128',2.4)
    splinters(351,172,11,['c6f6ff','e7edcf','80cee5'],13,65)
    glow(353,176,51,'a8eeff',.43)
    glint(352,175,19)
    glint(151,235,8)
    splinters(91,246,14,['e2bd7e','e2f6f7','526475'],14,72)


def dou_shuai_deng():
    sky(995, '0d1a26', '306653', 254, 158, inclination=-.8, whirl=.19)
    # Overhanging, twisted vine with dark foreground leaves. The hanging flower
    # is open; its curling petals are a lantern and a store of spirit stones.
    shape('18232a','-10 272/39 91 101 30 181 44/235 47 240 -14 341 -18/346 -43/-25 -61',INK,4)
    shape('1d3231','-23 376/92 235 15 311 171 288/144 329 172 328 200 368/211 392/-35 417')
    shape('21202a','289 -12/347 26 391 21 426 82/404 65/431 126/473 146 459 186 518 223/528 -23')
    for x,y,a,k in [(83,35,133,.85),(112,12,75,.68),(218,24,178,.78),(413,51,142,.75),
                    (437,96,78,.69),(486,235,124,1.2),(103,320,-142,.88),(170,382,-154,1.14),
                    (399,352,-34,1.13),(123,269,159,1.12),(329,385,-27,1.32)]:
        transform(x,y,a,k,k)
        shape('133438','0 0/25 -51 83 -30 129 -4/70 -12 67 43 0 0',INK,3)
        shape('256446','1 1/38 -40 66 -29 121 -6/77 -18 36 -8 1 1')
        flick('a7b855','0 1/28 -36 74 -32 121 -7',4)
        flick('4a8762','3 2/54 8 61 -15 107 -8',3)
    transform()
    splinters(231,190,56,['ffed9b','7dd597','d48943'],103,291)
    glow(233,200,157,'ff832a',.46)
    # The stem loops through a brass suspension bead.
    line(INK,'228 103/303 6 169 -19 163 32/156 69 228 38 260 -41',13)
    line('59874d','229 101/303 6 169 -19 163 32/156 69 228 38 260 -41',8)
    flick('f1df69','230 98/281 31 218 -9 175 12',3)
    dot('af6b29',240,68,15,14,INK,3)
    dot('ffd453',236,64,8,7)
    glint(234,62,7)
    # Lantern bowl and far lip. The golden flame/backlight silhouettes the jade.
    shape('8a1d38','214 80/94 113 86 277 216 300/344 305 389 116 246 79',INK,5)
    shape('eb4625','221 84/107 125 127 268 219 289/332 291 373 129 240 85')
    shape('ff951d','230 99/130 134 149 258 232 278/337 260 332 135 230 99')
    shape('ffe559','243 110/243 141 186 153 203 178/207 142/168 167 167 225 214 257/312 265 307 187 273 155/277 195/244 172 267 149 243 110')
    shape('fff7a9','243 146/233 181 205 165 196 213/208 196/205 266 295 260 259 182/258 198')
    for s in (-1,1):
        transform(231,191,8,s,1)
        shape('64213e','-3 96/119 51 27 -36 161 -64/131 -4 188 78 -3 96',INK,4)
        shape('bd273d','14 91/105 42 61 -31 155 -59/98 19 139 76 14 91')
        shape('ff5741','61 61/97 18 67 -22 153 -58/103 -18 127 -1 61 61')
        flick('ffce6e','18 91/99 45 45 -37 155 -60',5)
        shape('d43436','42 89/130 64 84 0 186 17/134 19 182 102 42 89',INK,3)
        shape('fc742d','48 88/125 72 97 14 177 17/127 31 158 57 48 88')
        flick('ffdd60','51 86/111 68 110 10 176 17',5)
        shape('ae293a','0 -107/62 -154 64 -77 119 -93/64 -35 51 -105 0 -107',INK,3)
        shape('f96133','7 -105/56 -136 78 -80 116 -92/69 -61 56 -102 7 -105')
        flick('ffcf6b','9 -105/68 -124 65 -57 117 -93',4)
    transform()
    shape('58944d','184 94/216 78 206 72 241 77/272 77 279 99 292 103/278 111 253 97 242 90/219 106 214 111 184 94',INK,3)
    flick('ffe370','194 93/217 82 239 60 283 100',4)
    # Unequal facets distinguish the enclosed treasures from the flame.
    for x,y,a,k in [(192,210,-26,.85),(250,214,20,1.0),(218,191,-10,.72),(271,185,24,.57)]:
        transform(x,y,a,k,k)
        shape('14665c','-23 -2/-3 -35/20 -17/24 13/6 32/-19 19',INK,3)
        shape('37c49a','-22 -2/-3 -33/1 -2/-12 14')
        shape('6ef9e7','-3 -32/19 -16/0 1')
        shape('248991','3 2/19 -13/22 13/6 25')
        shape('9df8bd','-19 -4/1 0/-10 17')
        line('fffaa4','-21 -3/-3 -31/17 -16',2.5)
        glint(-1,-5,9)
    transform()
    shape('721734','111 187/139 214 220 269 326 212/302 315 127 340 111 187',INK,4)
    shape('cd2d2c','118 206/161 244 236 265 321 216/284 305 147 328 118 206')
    shape('f35a22','151 260/198 275 271 252 308 239/264 283 197 302 151 260')
    shape('a6232f','158 218/209 224 213 257 208 285/186 241 161 259 158 218',INK,2)
    shape('ef4732','160 221/207 232 218 250 207 282/192 241 180 253 160 221')
    shape('f24b32','206 286/196 235 256 232 281 216/273 273 240 260 206 286',INK,2)
    shape('ff8c26','207 281/212 241 258 241 275 221/254 254 240 247 207 281')
    flick('ffe478','162 222/183 249 198 235 206 281',4)
    flick('fff083','206 278/210 247 248 240 280 218',5)
    line('602032','113 194/121 292 295 310 329 205',8)
    line('ffd363','113 192/121 290 295 308 329 203',4)
    dot('9c3529',208,282,11,11,INK)
    dot('ffe574',205,280,6,7)
    line(INK,'208 290/201 310/184 344',8)
    line('f4b549','208 290/201 310/184 344',4)
    shape('b82127','204 307/219 348 179 345 178 383/158 339 189 321 204 307',INK,3)
    flick('ff8b36','202 310/191 335 162 335 179 378',8)
    dot('ffbf4d',203,307,7,6,INK,2)
    glint(208,279,10)
    glow(232,145,68,'ff971c',.4)
    glint(266,158,13)


CARDS = {'ShengLianGu': sheng_lian, 'ChiRenToken': chi_ren, 'YuYiToken': yu_yi,
         'YueMangGu': yue_mang, 'YueXuanGu': yue_xuan, 'YueNiShang': yue_ni_shang,
         'YueHenGu': yue_hen, 'DouShuaiDengGu': dou_shuai_deng}


def render(name):
    CARDS[name]()
    return finish()


if __name__ == '__main__':
    names = sys.argv[1:] or list(CARDS)
    if not set(names) <= CARDS.keys():
        raise SystemExit('Available: ' + ', '.join(CARDS))
    for name in names:
        target = OUT / (name+'.png')
        if target.exists():
            print('Keep:', target.name)
            continue
        art = render(name)
        with target.open('xb') as handle:
            art.save(handle, format='PNG')
        print('Created:', target.name)
