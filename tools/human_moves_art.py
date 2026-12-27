"""人道杀招与蛊方。Offline Python + Pillow; no input art.

python -B tools/human_moves_art.py creates missing sets. --check reads only;
--redraw explicitly replaces these plates. Supply a class name to limit scope.
"""
import argparse
from math import cos, sin, pi, tau, hypot
from pathlib import Path
from random import Random
import re

from PIL import Image, ImageDraw, ImageChops, ImageFilter

ROOT = Path(__file__).resolve().parents[1] / 'assets/images'
INK, GOLD, IVORY = '#110e20', '#ffbb41', '#fff8ce'


# Same absolute Q/C brush notation as refine_finishers_art, with mirrored
# placement for the two cuirasses. Use Pillow alone for paper and pigments.
def curve(data):
    if not isinstance(data, str):
        return data
    ts = iter(re.findall(r'[QC]|-?[\d.]+', data))
    pts = []
    for op in ts:
        if op not in ('Q', 'C'):
            pts.append((float(op), float(next(ts))))
            continue
        nodes = [pts[-1]] + [(float(next(ts)), float(next(ts))) for _ in range(2 if op == 'Q' else 3)]
        n = max(8, int(sum(hypot(x-u, y-v) for (x,y),(u,v) in zip(nodes, nodes[1:]))/5))
        for i in range(1, n+1):
            t, h = i/n, 1-i/n
            w = (h*h, 2*t*h, t*t) if op == 'Q' else (h**3, 3*h*h*t, 3*t*t*h, t**3)
            pts.append(tuple(sum(a*b for a,b in zip(axis, w)) for axis in zip(*nodes)))
    return pts


def arc(x, y, r, a=0, b=tau):
    return [(x+r*cos(t), y+r*sin(t)) for t in (a+i*(b-a)/120 for i in range(121))]


class Page:
    def __init__(self, seed, icon=False):
        self.rng = Random(seed)
        self.s, self.size = (5, (128,128)) if icon else (2, (600,844))
        self.im = Image.new('RGBA', tuple(self.s*k for k in self.size))
        self.pen = ImageDraw.Draw(self.im)
        self.at()

    def at(self, x=0, y=0, scale=1, angle=0, flip=1):
        self.x, self.y, self.k, self.flip = x, y, scale, flip
        self.u, self.v = scale*cos(angle), scale*sin(angle)

    def shape(self, data, fill, edge=None, width=3):
        pts = [(round(self.s*(self.x+x*self.u*self.flip-y*self.v)),
                round(self.s*(self.y+x*self.v*self.flip+y*self.u))) for x,y in curve(data)]
        self.pen.polygon(pts, fill)
        if edge:
            self.pen.line(pts + pts[:1], edge, max(1, round(self.s*self.k*width)), joint='curve')

    def dot(self, x, y, r, fill, edge=None, width=3):
        self.shape(arc(x,y,r), fill, edge, width)

    def brush(self, data, fill, width, tip=0):
        pts = curve(data)
        if len(pts) == 2:
            pts = [pts[0], tuple((a+b)/2 for a,b in zip(*pts)), pts[1]]
        l, r = [], []
        for i,(x,y) in enumerate(pts):
            a,b = pts[max(0,i-1)]
            c,d = pts[min(i+1,len(pts)-1)]
            f = sin(pi*i/(len(pts)-1))**.78
            k = (tip+(width-tip)*f)/max(.001, 2*hypot(d-b,a-c))
            l.append((x+k*(d-b),y+k*(a-c)))
            r.append((x-k*(d-b),y-k*(a-c)))
        self.shape(l+r[::-1], fill)

    def glow(self, x, y, radius, color, opacity=1):
        r = round(radius*self.s)
        # Pillow measures from centre to corner. Fade fully at the short radius
        # so the local light never leaves a rectangular edge against the sky.
        mask = Image.radial_gradient('L').point(lambda v: round(255*opacity*max(0,1-v/179)**1.7))
        self.im.paste(color, (round(x*self.s)-r,round(y*self.s)-r,round(x*self.s)+r,round(y*self.s)+r),
                      mask.resize((r*2,r*2)))

    def sky(self, dark, light, x, y):
        self.pen.rectangle((0,0,*self.im.size), dark)
        self.glow(x,y,680,light)

    def finish(self):
        img = self.im.resize(self.size, Image.Resampling.LANCZOS)
        if self.s == 5:
            return img
        # Ragged brush edges, then three deterministic scales of paper tooth.
        rng = self.rng
        w,h = self.size
        points = {(x,y):(max(.5,min(w-.5,x+rng.uniform(-1.35,1.35))),
                         max(.5,min(h-.5,y+rng.uniform(-1.35,1.35))))
                  for x in range(0,w+1,4) for y in range(0,h+1,4)}
        mesh = [((x,y,x+4,y+4),points[x,y]+points[x,y+4]+points[x+4,y+4]+points[x+4,y])
                for x in range(0,w,4) for y in range(0,h,4)]
        img = img.convert('RGB').transform(self.size, Image.Transform.MESH, mesh, Image.Resampling.BILINEAR)
        for k,amp in ((19,6),(4,6),(1,8)):
            size = w//k,h//k
            noise = Image.frombytes('L',size,rng.randbytes(size[0]*size[1]))
            tooth = noise.point(lambda v: 128+round((v-127.5)*amp/128)).resize(self.size)
            img = ImageChops.add(img, tooth.convert('RGB'), offset=-128)
        return img.filter(ImageFilter.UnsharpMask(1.3,46,4)).convert('RGBA')


def star(p, x, y, size, angle=0, color=IVORY):
    p.at(x,y,size,angle)
    p.shape('0 -1 .095 -.12 .79 0 .095 .09 0 1 -.08 .1 -.78 0 -.08 -.11',color)
    p.at()


def roof(p, x, y, k, shade, light, levels=1):
    s,b = p.shape,p.brush
    for floor in range(levels):
        p.at(x,y+floor*42*k,k*(.79+.08*floor if levels>1 else 1))
        s('-49 3 50 3 50 89 -49 89',shade)
        s('-44 8 42 8 42 32 -44 32','#6d4341')
        for i in range(-38,41,12):
            s([(i,12),(i+7,12),(i+7,29),(i,29)],p.rng.choice([GOLD,'#ffdf83','#e98534',shade]))
        s('-70 -10 Q-53 2 -6 -32 0 -45 7 -30 Q50 1 71 -12 Q61 1 45 3 41 9 -44 9 -48 3 Q-64 1 -70 -10',shade,INK,3)
        s('-65 -7 Q-41 -3 -2 -33 4 -27 Q44 -1 64 -7 39 0 -2 -15 -38 0',light)
        b('-65 -8 Q-40 9 1 -19 Q38 7 68 -10','#70aba4',3)
        for i in (-3,-2,-1,1,2,3):
            b([(i*3,-23+abs(i)*2),(i*9,-6),(i*14,2)],shade,3)
        if floor==0:
            s('-3 -29 0 -69 4 -29',shade)
            p.dot(0,-44,4,GOLD)
    p.at()


def seed(p,x,y,k,angle):
    p.glow(x,y,41*k,'#ffb83b',.61)
    p.at(x,y,k,angle)
    b,s = p.brush,p.shape
    b('1 0 Q-5 18 6 45','#ef9d2e',5,1)
    b('1 0 Q-3 15 6 45',IVORY,2,1)
    s('3 34 Q21 42 12 61 Q-1 54 3 34',GOLD)
    b('4 37 Q12 45 11 55',IVORY,4)
    for i in range(-5,6):
        u = i*5.6
        v = -25+i*i*.77+p.rng.uniform(-3,3)
        b([(0,3),(u*.48,-5),(u,v)],IVORY if i%2 else '#ffdb65',3,1)
        b([(u*.66,v*.68),(u,v),(u+2*i,v-3)],IVORY,5)
    p.dot(0,0,4,IVORY)
    p.at()


def wishes(p):
    p.sky('#07112e','#45dbc2',327,334)
    s,b,r = p.shape,p.brush,p.rng
    # The high wind sets the direction for the dandelion lights below.
    for a,c,w in [('640 5 Q164 -15 58 314','#122746',85),
                  ('-60 395 C-34 113 181 9 382 24','#18445b',48),
                  ('-4 391 C28 211 132 96 256 93','#2d6472',10),
                  ('628 124 C268 27 165 181 49 258','#236475',20),
                  ('36 459 Q-7 300 166 201','#3c8390',10),
                  ('430 189 Q694 228 523 466','#1d566d',55),
                  ('476 205 C633 251 598 404 512 455','#61b29f',13)]:
        b(a,c,w)
    for _ in range(45):
        p.dot(r.randrange(600),r.randrange(490),r.uniform(1,2.6),'#94cab5')
    s('-10 452 57 420 127 486 216 455 274 507 347 442 378 453 455 390 497 420 601 350 630 877 -20 877','#1a405b')
    for i,c in enumerate(['#21405a','#13233d','#090e25']):
        for j in range(14-i*3):
            x = j*(48+i*20)+r.randrange(-14,20)
            y = 522+i*94+r.randrange(-36,44)-abs(x-300)*.12
            roof(p,x,y,.51+i*.28,c,'#35617a',r.choice([1,1,2]))
    roof(p,75,443,1.07,'#111b36','#35637b',5)
    roof(p,535,500,1.41,'#111530','#234c66',4)
    roof(p,271,724,1.98,'#0a1025','#26445d',2)
    roof(p,20,697,2.13,'#080f24','#1e3a51',2)
    roof(p,594,761,2.75,'#080f24','#1e3a51',1)
    # A broad S of human will rises from the lamps into a single light.
    for line,c,width in [('61 837 C499 564 4 441 389 263','#49888c',55),
                         ('43 838 C499 564 11 441 389 263','#ec9e35',23),
                         ('79 782 C433 558 58 391 388 265','#ffe176',11),
                         ('152 705 C310 538 138 421 353 314','#fffaab',8),
                         ('291 638 C284 400 551 487 378 252','#eaa931',19),
                         ('281 605 C343 437 554 412 379 253','#ffe998',6),
                         ('62 512 C134 433 162 563 241 325','#f7b23a',7),
                         ('560 512 C299 427 318 337 392 278','#ffd87c',8)]:
        b(line,c,width)
        pts = curve(line)
        for _ in range(22):
            x,y = r.choice(pts)
            p.dot(x+r.gauss(0,21),y+r.gauss(0,23),r.uniform(1,4),r.choice([IVORY,GOLD,'#ffe57a']))
    x,y = 374,264
    p.glow(x,y,209,'#ffd65b')
    for j in range(37):
        a = tau*j/37
        k = r.uniform(.61,1.26)
        p.at(x,y,k,a)
        b('0 0 Q54 -52 113 -13',r.choice([GOLD,'#ffe888',IVORY]),r.uniform(3,13),1)
        s('95 -18 Q114 -42 137 -4 110 -8','#ffe981')
        b('96 -17 Q113 -31 137 -4',IVORY,7)
    p.at()
    p.glow(x,y,141,'#ffbd24')
    for j in range(19):
        p.at(x,y,r.uniform(.51,1.14),tau*j/19)
        s('0 0 Q38 -42 77 -22 60 -19 96 1 Q54 -11 19 16',r.choice([IVORY,'#ffde56','#fff9a9']))
    p.at()
    p.dot(x,y,39,IVORY)
    p.glow(x,y,99,IVORY)
    star(p,x,y,136,.31,'#ffffea')
    for x,y,k,a in [(192,208,.65,1.26),(513,326,.52,-.21),(259,429,.71,.41),
                    (418,458,.6,-.14),(303,539,.69,.6),(162,468,1.05,.38),
                    (69,583,.7,-.73),(189,591,1.41,.71),(377,651,1.2,-.33),
                    (505,585,.75,-.62),(312,712,.61,.47),(113,741,1.78,.72)]:
        seed(p,x,y,k,a)
    for x,y,k in [(286,192,22),(516,242,30),(256,322,31),(319,467,15),(207,529,27),(155,704,27),(450,383,11)]:
        star(p,x,y,k,.32)


def comrade(p, x, y, k, side, kind):
    p.at(x,y,k,0,side)
    s,b = p.shape,p.brush
    s('-71 137 -56 58 -40 38 -11 30 -12 12 9 9 12 26 43 43 54 60 73 139',INK)
    s('-16 22 Q-36 -32 8 -21 Q28 -16 17 6 20 11 15 13 11 22 6 25 11 36 -15 44',INK)
    if kind==0:
        p.dot(-10,-22,11,INK)
        b('-9 -23 Q-42 -6 -71 -29 Q-57 -4 -18 -8',INK,10)
    elif kind==1:
        s('-44 2 -8 -29 3 -30 46 -9 12 -7 -45 8',INK)
        b('-42 1 -8 -28 1 -27 46 -9',GOLD,4)
    else:
        s('-25 -8 -40 -27 -24 1 -47 34 -16 16 -20 45 4 25',INK)
    b('1 -20 Q24 -16 17 5 22 12 14 12 11 22 8 24 14 29 43 43 54 60','#ffd473',4)
    s('12 30 44 44 57 64 43 54 28 51 36 78 7 38','#a03932')
    s('-13 39 24 84 -10 63 -17 80 -44 47','#362039')
    b('-58 61 -40 39 -8 29 16 64','#d55d3e',5)
    p.at()


def hero(p):
    s,b,r = p.shape,p.brush,p.rng
    p.sky('#50132d','#ffad41',308,341)
    for i in range(38):
        p.at(315,338,r.uniform(.74,1.21),i*tau/38)
        s([(10,1),(r.uniform(330,530),r.uniform(-39,8)),(194,22)],r.choice(['#df5527','#ff9325','#af3730']))
    p.at()
    for j,layer in enumerate([[(0,223),(92,324),(133,292),(211,425),(392,374),(492,235),(517,307),(598,182)],
                              [(-5,327),(27,394),(88,334),(105,397),(130,382),(225,524),(388,467),(465,377),(499,423),(572,338),(620,427)],
                              [(-5,392),(49,492),(104,471),(197,596),(394,525),(436,495),(471,532),(549,438),(625,484)]]):
        s(layer+[(628,861),(-5,861)],['#cb4131','#86273b','#481835'][j])
        for x,y in layer[1::2]:
            s([(x-53,y+72),(x,y),(x-7,y+29),(x-2,y+24),(x-34,y+84),(x-30,y+56)],['#ffbb48','#ee6334','#bc3f32'][j])
    for x,y,w in [(15,149,229),(531,102,153),(521,431,210),(80,470,225),(127,604,210),(497,587,184)]:
        p.at(x,y,w/200,-.09)
        s('-201 16 Q-121 1 -65 -22 C-38 -50 11 -40 28 -17 Q48 -39 77 -23 Q99 -3 209 -1 Q-51 35 -201 16','#a63332')
        b('-191 16 Q-109 1 -65 -22 C-38 -50 11 -40 28 -17 Q48 -39 77 -23 Q99 -3 209 -1','#ffac3a',9)
        b('-99 25 Q-31 13 186 7',GOLD,5)
    p.at()
    p.glow(314,328,336,'#ffac32')
    for radius,col in [(212,'#e55c21'),(200,'#fffbc5'),(184,'#ffb32b'),(166,'#ffdd65')]:
        p.dot(314,325,radius,col)
    for a in (.51,1.9,3.6,5.1):
        b(arc(314,325,228,a,a+1.12),'#ffde62',8)
        b(arc(314,325,204,a-.3,a+.83),IVORY,16)
    p.glow(318,300,183,IVORY)
    # One anonymous martial figure. Wind, scabbard and streamers all run left.
    s('256 305 C129 218 106 316 -19 177 Q5 262 73 290 34 282 -5 268 Q37 325 126 319 C192 305 186 395 277 372','#77172b',INK,6)
    s('260 317 C135 230 101 324 -19 177 Q31 297 105 297 63 304 18 287 C107 339 145 268 217 343','#e63a29')
    b('233 295 C142 225 67 300 -3 205','#ff8a38',8)
    s('252 292 C139 355 101 295 39 393 Q97 348 129 375 C178 407 201 332 247 329','#cf2324',INK,4)
    s('275 387 126 572 105 574 93 593 162 589 208 535 278 483 303 435 326 492 347 560 346 582 411 577 402 565 377 555 365 428',INK,INK,5)
    s('296 439 328 491 346 557 332 480 348 496 359 448','#4c2441')
    b('365 429 370 492 377 554 403 564',GOLD,5)
    s('160 567 213 496 262 450 241 492 197 535','#72303c')
    # Long robes with a split hem, deep indigo shadow and hot vermilion lining.
    s('271 269 292 258 309 233 339 231 346 251 395 275 401 315 426 375 392 411 351 371 393 454 442 523 380 482 385 506 336 481 292 411 Q221 519 130 492 143 477 Q98 490 47 466 Q145 452 203 389 172 399 191 355 233 276','#25162f',INK,7)
    s('253 330 279 377 Q228 472 130 490 151 473 86 472 Q191 447 207 414 197 447','#9b2130')
    s('270 382 Q206 462 105 470 Q219 472 270 382','#ee4a26')
    s('332 280 365 264 390 278 401 328 422 375 393 403 363 353 372 317 347 334 351 298','#50233d')
    s('348 256 396 276 401 310 425 375 408 357 385 302 364 302 381 289','#ff9530')
    s('344 378 367 392 439 520 378 461 381 478 330 435','#b0292b')
    s('357 408 430 511 374 449 352 418','#f96325')
    s('273 272 301 300 347 256 330 304 312 338 273 332 287 311 234 299','#713447')
    s('267 261 310 294 350 252 320 314 277 293','#170f26')
    b('346 257 311 295 274 264','#f09b40',6)
    s('230 280 249 296 215 358 225 330 193 370','#99353b')
    s('277 333 351 342 358 366 268 355','#be2526',INK,5)
    s('277 335 352 340 354 350 276 344','#ff9226')
    s('313 354 323 338 343 348 333 366',GOLD,INK,4)
    s('369 362 388 360 398 379 391 399 378 403 363 391','#431d2b',INK,5)
    b('364 371 377 385 392 384',GOLD,3)
    s('302 261 298 224 Q294 188 332 194 349 196 357 213 355 228 363 239 356 241 349 257 332 255 327 271',INK,INK,4)
    p.dot(306,191,17,INK)
    s('335 201 Q284 184 268 231 280 224 Q279 247 245 258 276 260 306 236 291 251 316 247 320 219',INK)
    b('299 202 Q310 195 325 201',GOLD,6)
    s('344 204 356 214 354 228 363 238 354 240 347 255 336 253 344 243 338 239 348 218','#bc4e33')
    b('348 225 344 228 339 228',IVORY,3)
    # Scabbard, hilt and a single clenched hand.
    s('43 417 323 335 328 345 51 435','#48243f',INK,5)
    b('46 418 167 386 324 337',GOLD,5)
    s('231 344 243 340 260 386 246 390',GOLD,INK,5)
    s('197 359 218 351 234 362 235 379 212 390 195 381','#703040',INK,5)
    b('195 368 207 376 234 367','#ffaf40',4)
    # Crag under the feet and fellow practitioners lower in the valley.
    s('-15 662 82 622 94 580 167 574 206 558 273 579 328 560 415 569 447 612 487 605 625 684 631 867 -10 867','#211429',INK,7)
    s('0 659 82 622 95 580 167 574 208 559 273 579 327 560 412 569 356 577 299 607 244 593 213 648 224 598 171 601 146 659 149 612','#833037')
    b('78 610 94 580 167 574 208 559 273 579 327 560 415 569','#ff9940',7)
    for side in (-1,1):
        p.at(300,0,1,0,side)
        b('28 369 C415 248 395 642 7 739','#f36926',32)
        b('33 369 C411 252 394 641 7 739','#ffe26c',8)
        b('75 408 C403 358 211 638 13 655','#feaa32',9)
    p.at()
    for j,(x,y,k) in enumerate([(12,605,1.29),(121,637,1.25),(208,667,1.14),(394,679,1.27),(477,646,1.29),(581,604,1.16),(59,707,2.31),(192,749,1.79),(311,751,2),(451,713,1.98),(580,724,2.11)]):
        comrade(p,x,y,k,1 if x<320 else -1,j%3)
    for _ in range(43):
        x,y = r.uniform(0,600),r.uniform(150,785)
        if abs(x-310)>133 or y>610:
            p.at(x,y,r.uniform(.3,1.15),r.uniform(-.81,.52))
            s('0 -16 4 1 -3 11 -4 5',r.choice([IVORY,GOLD,'#ff591e']))
    p.at()
    star(p,243,361,39,-.28)
    star(p,477,212,32,-.38)


def cuirass(p, side):
    p.at(0 if side==1 else 600,0,1,0,side)
    s,b = p.shape,p.brush
    steel,edge,shine = ('#3e395e','#7d82b2','#badde9') if side==1 else ('#562e50','#ab5682','#f6a296')
    # Torn plumes point away from the same impact.
    s('122 215 C65 83 -32 151 -36 5 Q-2 68 62 93 16 65 28 24 Q60 109 125 118 Q200 154 169 232','#771333',INK,6)
    s('137 213 C66 46 -20 182 -28 38 Q3 101 76 114 Q179 141 137 213','#da2142')
    b('-21 46 Q16 107 102 120 159 160 149 205','#ff7149',8)
    # Crest, visor and segmented neck guard.
    s('-25 296 42 236 Q78 151 164 196 194 213 214 250 259 286 233 296 225 319 233 357 220 388 185 392 162 424 46 437 -17 381','#140f23',INK,9)
    s('22 269 Q72 157 158 197 212 249 259 286 220 278 173 259 107 301 9 345 47 255',steel,INK,5)
    s('63 229 Q103 176 160 199 198 238 142 215 102 244 148 207',edge)
    s('112 293 Q134 208 166 186 175 200 167 216 213 252 177 242',INK)
    s('148 255 173 215 219 253 254 282 196 256 160 262',edge)
    b('164 217 202 238 259 285',shine,9)
    s('151 265 Q184 225 207 162 222 112 214 201 203 247 187 268','#341d3b',INK,5)
    s('161 257 Q199 209 218 132 211 190 191 244',edge)
    s('40 235 95 285 70 368 110 389 81 421 -14 388 22 341 -3 344',steel,INK,6)
    s('19 338 42 268 56 283 49 315 66 300 48 342 12 369 28 341',edge)
    s('105 296 136 287 159 335 197 372 184 395 132 377 100 342',steel,INK,5)
    s('115 300 162 344 148 347 178 373 133 353',edge)
    s('133 287 208 270 233 290 216 309 192 337 161 320',INK)
    s('159 290 224 298 204 313 176 308','#fe2545')
    b('162 291 Q191 300 220 299',IVORY,6)
    s('173 334 225 313 234 352 214 387 172 374',steel,INK,6)
    s('173 334 225 313 212 338 225 331 207 374 198 347',edge)
    b('180 335 226 313 233 357',shine,5)
    for i in range(3):
        b([(178+12*i,344),(185+12*i,353),(185+12*i,377)],INK,5)
    s('-42 389 53 367 136 399 169 440 217 466 263 567 251 631 291 860 -25 860',INK,INK,9)
    s('90 394 160 425 210 458 257 572 211 541 171 492 139 550 69 531',steel,INK,8)
    s('149 426 216 465 253 557 210 519 197 486 191 504',edge)
    s('75 491 171 513 250 572 236 621 134 572 54 570',steel,INK,6)
    s('48 560 152 597 241 641 225 690 89 659',steel,INK,6)
    for i in range(3):
        y=377+72*i
        s([(-22,y-31),(71,y+4),(122,y+48),(86,y+102),(29,y+70),(-19,y+70)],steel,INK,8)
        s([(-10,y-22),(70,y+6),(117,y+47),(66,y+31),(59,y+38),(-12,y+8)],edge)
        b([(-10,y-22),(70,y+6),(117,y+47)],shine,5)
        p.dot(79,y+44,9,INK)
        p.dot(78,y+42,5,edge)
    s('-24 607 95 620 151 706 116 693 191 815 32 739',steel,INK,8)
    s('52 631 95 634 143 703 108 681 136 731 67 674',edge)
    p.at()


def duel(p):
    p.sky('#1b0c23','#f24356',290,402)
    s,b,r = p.shape,p.brush,p.rng
    for i in range(34):
        p.at(300,438,r.uniform(.65,1.27),i*tau/34)
        s('39 9 392 -29 202 4 281 12',r.choice(['#601443','#a5204e','#dc3658']))
    p.at()
    b('341 -30 310 99 335 88 275 201 311 176 290 308 329 246 308 460','#ff5b59',12)
    b('324 371 301 556 322 532 268 750 302 720 269 868','#fa4051',8)
    for side in (1,-1):
        cuirass(p,side)
    for x in (195,405):
        p.glow(x,300,38,'#ff482b',.56)
    # Equal and opposite blades pierce both breastplates; one scarlet thread.
    for side in (1,-1):
        p.at(0 if side==1 else 600,0,1,0,side)
        s('149 506 428 344 347 412 367 407 207 499','#f72c49')
        s('149 506 429 344 318 425 307 425 202 494','#ffe7ab')
        b('139 511 276 437 421 350','#fffdf0',10)
        for crack in ['157 500 121 434 133 441 60 355 47 312',
                      '157 500 84 483 94 467 55 454 -12 415',
                      '157 500 115 537 88 531 76 568 -22 619',
                      '157 500 197 589 167 572 188 641 157 725',
                      '157 500 127 609 117 591 95 641 27 698',
                      '157 500 185 456 176 450 189 417 176 393',
                      '157 500 200 527 221 523 267 598']:
            b(crack,'#640f38',21)
            b(crack,'#ff2f3b',12)
            b(crack,'#ffd892',4)
    p.at()
    for line in ['154 499 C258 539 310 447 447 499','154 499 C299 416 305 558 447 499']:
        b(line,'#690a34',19)
        b(line,'#ff1b37',11)
        b(line,'#ffaea0',3)
    for x in (156,444):
        p.glow(x,501,97,'#ff6027',.9)
        star(p,x,501,89,.29 if x==156 else -.29,'#ffe05c')
        star(p,x,501,61,.97,'#fffedc')
        for _ in range(29):
            a,d=r.uniform(0,tau),r.uniform(74,205)
            p.at(x+cos(a)*d,501+sin(a)*d,r.uniform(.34,1.3),a)
            s('-14 3 3 -6 16 0 5 2',r.choice(['#ff6244','#ed2342',INK,'#ffd286']))
    p.at()
    star(p,300,421,41,.3)


MOVES = {'ZhongWangSuoGui':wishes, 'RenZhongHaoJie':hero, 'LiangBaiJuShang':duel}


def recipe(i):
    p=Page(45,True)
    p.at(64,64,1,-.24)
    s,b,o=p.shape,p.brush,p.dot
    deep,high=[('#123856','#44d9be'),('#772235','#ff8933'),('#421531','#e82c53')][i]
    s('-32 -40 32 -40 32 40 -32 40','#9a532f',INK,4)
    s('-28 -37 28 -37 28 37 -28 37','#ffe497')
    for y in (-41,41):
        s([(-46,y-5),(46,y-5),(46,y+5),(-46,y+5)],GOLD,INK,3)
        s([(-37,y-8),(37,y-8),(37,y+8),(-37,y+8)],deep,INK,3)
        s([(-34,y-5),(34,y-5),(34,y+1),(-34,y+1)],high)
        b([(-31,y-3),(0,y-4),(31,y-3)],IVORY,2)
    s('-37 -5 37 -5 37 6 -37 6',deep,INK,3)
    s('-21 8 -4 13 -26 38 -27 28 -38 29',high,INK,3)
    s('21 8 4 13 26 38 27 28 38 29',deep,INK,3)
    o(0,0,29,GOLD,INK,4)
    o(0,0,24,deep,INK,2)
    if i==0:
        for j in range(-3,4):
            x,y=j*6,-18+j*j*1.7
            b([(0,3),(x*.51,-4),(x,y)],IVORY,2,1)
            o(x,y,3,IVORY)
        s('0 0 -5 11 1 21 5 12',GOLD)
        o(0,1,4,high)
    elif i==1:
        o(0,-4,16,high)
        o(0,-4,11,IVORY)
        s('-23 9 -11 0 -7 4 2 -10 19 12 4 19',deep)
        b('-20 10 -11 0 -7 4 2 -10 20 12',GOLD,3)
    else:
        s('-18 -13 0 -3 18 -13 5 1 17 14 0 6 -17 14 -5 1',high)
        s('8 -20 -10 2 -2 2 -9 21 11 -4 2 -4',IVORY)
    return p.finish()


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    mode=parser.add_mutually_exclusive_group()
    mode.add_argument('--check',action='store_true')
    mode.add_argument('--redraw',action='store_true')
    parser.add_argument('name',nargs='?',choices=MOVES)
    args=parser.parse_args()
    for i,(name,draw) in enumerate(MOVES.items()):
        if args.name and args.name!=name:
            continue
        card=ROOT/'cards'/(name+'.png')
        icon=ROOT/'relics'/('Recipe'+name+'.png')
        outline=icon.parent/'outline'/icon.name
        if not args.check:
            if args.redraw or not card.exists():
                p=Page(870+i)
                draw(p)
                p.finish().save(card)
            if args.redraw or not icon.exists():
                recipe(i).save(icon)
            if args.redraw or not outline.exists():
                with Image.open(icon) as original:
                    white=Image.new('RGBA',original.size,'white')
                    white.putalpha(original.getchannel('A'))
                    white.save(outline)
        with Image.open(card) as a, Image.open(icon) as b, Image.open(outline) as c:
            assert a.mode==b.mode==c.mode=='RGBA'
            assert a.size==(600,844) and a.getextrema()[3]==(255,255)
            assert b.size==c.size==(128,128) and b.getextrema()[3]==(0,255)
            assert c.getextrema()[:3]==((255,255),)*3
            assert b.getchannel('A').tobytes()==c.getchannel('A').tobytes()
            print('PASS',name,'opaque plate + scroll + matching white silhouette')


if __name__=='__main__':
    main()
