"""Original ink plates for the six refinement moves. No downloads or source images.

Run with Python, Pillow and numpy. Missing files are created exclusively; existing
files are never replaced. --check just validates the shipped RGBA set. A class
name selects one move (including its recipe) or one power for a partial run.
"""
import argparse
import math
from pathlib import Path
import random
import re

import numpy as np
from PIL import Image, ImageColor, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1] / 'assets/images'
INK = '#100e23'
WHITE = '#fffbd6'
TAU = math.tau
cos, sin = math.cos, math.sin


def rgb(c):
    return ImageColor.getrgb(c) if isinstance(c, str) else c


def mix(a, b, t):
    return tuple(round(x + (y - x) * t) for x, y in zip(rgb(a), rgb(b)))


def arc(x, y, rx, ry, angle=0, start=0, end=TAU, n=80):
    ca, sa = cos(angle), sin(angle)
    return [(x + ca * rx * cos(a) - sa * ry * sin(a),
             y + sa * rx * cos(a) + ca * ry * sin(a))
            for a in (start + (end-start) * i/n for i in range(n+1))]


def path(s):
    """Absolute points, with Q and C for quadratic and cubic ink strokes."""
    if not isinstance(s, str):
        return s
    tokens = iter(re.findall(r'[QC]|-?(?:\d+\.?\d*|\.\d+)', s))
    points = []
    for v in tokens:
        if v not in ('Q', 'C'):
            points.append((float(v), float(next(tokens))))
            continue
        controls = [points[-1]] + [(float(next(tokens)), float(next(tokens)))
                                  for _ in range(2 if v == 'Q' else 3)]
        extent = sum(math.dist(p, q) for p, q in zip(controls, controls[1:]))
        count = max(6, min(125, round(extent / 4)))
        for i in range(1, count+1):
            t, u = i/count, 1-i/count
            weights = (u*u, 2*t*u, t*t) if v == 'Q' else (u**3, 3*u*u*t, 3*u*t*t, t**3)
            points.append(tuple(sum(a*w for a, w in zip(d, weights)) for d in zip(*controls)))
    return points


def field(rng, width, height, size, stretch=1):
    grain = rng.normal(size=(max(2, round(height/size/stretch)), max(2, round(width/size))))
    return np.asarray(Image.fromarray(grain.astype('f')).resize((width, height), Image.Resampling.BICUBIC))


class Ink:
    def __init__(self, seed, side=None):
        self.rng = random.Random(seed)
        self.noise = np.random.default_rng(seed)
        self.w, self.h = (side, side) if side else (600, 844)
        self.scale = 5 if side else 2
        self.im = Image.new('RGBA', (self.w*self.scale, self.h*self.scale))
        self.pen = ImageDraw.Draw(self.im)
        self.transform = (0, 0, 1, 0)

    def place(self, x=0, y=0, scale=1, angle=0):
        self.transform = (x, y, scale*cos(angle), scale*sin(angle))

    def coords(self, pts):
        ox, oy, u, v = self.transform
        s = self.scale
        return [(round((ox+u*x-v*y)*s), round((oy+u*y+v*x)*s)) for x, y in pts]

    def line(self, ps, c, w=2):
        t = self.transform
        self.pen.line(self.coords(path(ps)), fill=c, width=max(1, round(w*self.scale*math.hypot(*t[2:]))), joint='curve')

    def shape(self, ps, c, edge=None, w=4):
        ps = path(ps)
        self.pen.polygon(self.coords(ps), fill=c)
        if edge:
            self.line(ps + ps[:1], edge, w)

    def oval(self, x, y, rx, ry, c, edge=None, w=4, angle=0):
        self.shape(arc(x, y, rx, ry, angle), c, edge, w)

    def brush(self, ps, c, w=8, base=0, tip=0):
        ps = path(ps)
        if len(ps) == 2:
            ps = [ps[0], tuple((x+y)/2 for x, y in zip(*ps)), ps[-1]]
        a, b = [], []
        for i, (x, y) in enumerate(ps):
            t = i/(len(ps)-1)
            h = .5 * (base*(1-t) + tip*t + (w-(base+tip)/2)*sin(math.pi*t)**.72)
            p, q = ps[max(0, i-1)], ps[min(len(ps)-1, i+1)]
            k = h / max(.01, math.dist(p, q))
            dx, dy = (p[1]-q[1])*k, (q[0]-p[0])*k
            a.append((x+dx, y+dy))
            b.append((x-dx, y-dy))
        self.shape(a + b[::-1], c)

    def light(self, x, y, r, c, power=.65):
        # A localized screen glaze, never a white disk.
        s = self.scale
        box = (max(0, int((x-r)*s)), max(0, int((y-r)*s)),
               min(self.im.width, int((x+r)*s)), min(self.im.height, int((y+r)*s)))
        if box[2] <= box[0] or box[3] <= box[1]:
            return
        yy, xx = np.ogrid[box[1]:box[3], box[0]:box[2]]
        glow = np.maximum(0, 1-np.sqrt((xx/s-x)**2+(yy/s-y)**2)/r)**2
        pic = np.array(self.im.crop(box))
        pic[:, :, :3] = 255-(255-pic[:, :, :3])*(1-glow[:, :, None]*power*np.array(rgb(c))/255)
        self.im.paste(Image.fromarray(pic), box[:2])

    def sky(self, x, y, colors, twist=0, squash=1):
        w, h = self.w, self.h
        yy, xx = np.mgrid[:h, :w].astype('f')
        dx, dy = xx-x, (yy-y)*squash
        r = np.hypot(dx, dy)
        angle = twist*r/430
        cloud = np.zeros_like(r)
        for k, a in ((93, .63), (40, .39), (15, .23), (6, .13), (2, .06)):
            f = field(self.noise, w, h, k, 1.5)
            u = (dx*np.cos(angle)-dy*np.sin(angle)+x).astype(int)
            v = ((dy*np.cos(angle)+dx*np.sin(angle))/squash+y).astype(int)
            cloud += f[np.abs(v % (2*h-2)-h+1), np.abs(u % (2*w-2)-w+1)]*a
        tone = np.clip(1.04-r/515 + .13*cloud + .04*np.floor(cloud*2.4), 0, 1)
        ramp = np.array([rgb(c) for c in colors])
        bg = np.stack([np.interp(tone, np.linspace(0, 1, len(ramp)), col) for col in ramp.T], axis=-1)
        self.im.paste(Image.fromarray(bg.astype('uint8')).resize(self.im.size))

    def finish(self):
        img = self.im.resize((self.w, self.h), Image.Resampling.LANCZOS)
        if self.w < 500:
            return img
        w, h = img.size
        # Broken edges, uneven pigment and dry-brush grain at different scales.
        yy, xx = np.mgrid[:h, :w].astype('f')
        def drag():
            return sum(field(self.noise, w, h, k, 1.4)*a for k, a in ((18, .92), (6, .61), (2, .33), (1, .13)))
        u, v = np.clip(xx+drag(), 0, w-1.01), np.clip(yy+drag(), 0, h-1.01)
        i, j = u.astype(int), v.astype(int)
        tx, ty = (u-i)[:, :, None], (v-j)[:, :, None]
        px = np.array(img.convert('RGB'), dtype='f')
        px = ((1-ty)*((1-tx)*px[j,i]+tx*px[j,i+1]) + ty*((1-tx)*px[j+1,i]+tx*px[j+1,i+1]))
        tooth = sum(field(self.noise, w, h, k, 1.7)*a for k, a in ((29, 3.8), (8, 3.2), (3, 2.8), (1, 3.3)))
        px += tooth[:, :, None] * np.minimum(1, .35+px/120)
        img = Image.fromarray(np.clip(px, 0, 255).astype('uint8'))
        return img.filter(ImageFilter.UnsharpMask(radius=1.5, percent=49, threshold=4)).convert('RGBA')

    def glint(self, x, y, r, col=WHITE, a=-.35):
        self.place(x, y, r, a)
        self.shape('0 -1 .1 -.13 .68 0 .1 .08 0 1 -.08 .11 -.64 0 -.09 -.09', col)
        self.place()

    def flecks(self, n, colors, angle, size=1, avoid=0):
        for _ in range(n):
            x, y = self.rng.randrange(600), self.rng.randrange(844)
            if math.hypot(x-300, y-400) < avoid:
                continue
            self.place(x, y, self.rng.uniform(.2, 1.45)*size, angle+self.rng.uniform(-.4, .4))
            self.shape('-9 0 3 -2 8 0 1 1', self.rng.choice(colors))
        self.place()


def thunder(p, ps, width, color, core=WHITE):
    pts = path(ps)
    for w, c in ((width*2.1, color), (width, core)):
        p.brush(pts, c, w, .4*w)


def gale(p, x, y, rx, ry, angle, start, end, colors, w=40):
    for i, col in enumerate(colors):
        p.brush(arc(x, y, rx+i*w*.28, ry+i*w*.28, angle, start+i*.18, end+i*.15), col, w/(1+i*.65))


def peaks(p, ridgeline, shade, lit, foot=900):
    p.shape(ridgeline + [(ridgeline[-1][0], foot), (ridgeline[0][0], foot)], shade)
    for a, b, c in zip(ridgeline, ridgeline[1:], ridgeline[2:]):
        if b[1] >= a[1] or b[1] >= c[1]:
            continue
        x, y = b
        d = min(foot-y, (a[1]+c[1]-2*y)*1.37)
        p.shape([a, b, (x-.21*d, y+.46*d), (x-.15*d, y+.41*d), (x-.48*d, y+d), (x-.38*d, y+.54*d)], lit)
        p.brush([b, (x+.09*d, y+.3*d), (x+.02*d, y+.34*d), (x+.23*d, y+.7*d)], lit, 4)


def python_plate(p):
    p.sky(318, 370, ['#100e26', '#291c49', '#4d337a', '#9554a6', '#ffba73'], -1.85)
    S, B, O = p.shape, p.brush, p.oval
    gale(p, 309, 356, 330, 238, -.6, 2.6, 5.7, ['#352450','#754297','#d795b0'], 68)
    gale(p, 351, 378, 350, 262, -.53, -.3, 2.45, ['#21193b','#503171','#ab5690'], 47)
    for ps in ('65 -31 114 78 95 73 174 215 132 187 239 364', '594 9 461 143 502 131 399 221 450 209 347 353', '49 275 138 363 102 348 168 447'):
        thunder(p, ps, 8, '#f28251')
    # The tail is a fuse, winding up behind the heavy foreground coils.
    S('267 478 C-77 361 186 209 310 226 C532 249 523 133 392 87 C539 102 585 279 389 309 C272 312 169 352 267 478', '#463675', INK, 9)
    S('149 351 C171 189 434 267 460 198 C437 255 373 253 311 276 Q206 291 149 351', '#ac70a5')
    B('185 283 Q217 212 380 225 Q505 218 454 134', '#ffe398', 9)
    S('148 546 C-50 481 44 314 224 318 C481 316 604 392 501 513 C671 596 507 746 223 697 C88 668 13 612 148 546', '#312452', INK, 11)
    S('82 495 C13 344 219 306 370 340 Q541 355 512 452 Q497 381 288 380 Q77 363 82 495', '#9161a6')
    S('262 489 C83 474 55 551 111 609 C164 681 459 707 556 598 C578 661 432 755 189 685 C45 644 53 566 137 539 Q87 526 73 472 Q142 521 262 489', '#19172f')
    S('145 530 C81 572 74 619 230 656 Q443 703 542 578 Q565 619 487 653 C311 752 -45 638 145 530', '#e78b47', INK, 6)
    B('135 545 C76 617 249 676 413 644', '#ffde83', 13)
    for i in range(13):
        t = .28 + .183*i
        x, y = 326+226*cos(t), 575+100*sin(t)
        B([(x, y-7), (x+16*cos(t), y+11), (x+5*cos(t), y+22)], '#452039', 5)
    S('117 563 C153 436 334 474 429 466 Q505 445 495 389 C609 488 487 562 340 575 Q213 596 117 563', '#5c478c', INK, 7)
    S('125 555 Q186 465 361 478 Q504 480 500 405 Q544 464 462 496 C378 530 269 471 125 555', '#aa71b8')
    S('201 565 Q313 611 449 526 Q368 642 201 565', '#231d40')
    # Overlapping chevron scales on the shoulder and lower turn.
    for x, y, a, n in [(88, 405, -.38, 3), (157, 532, -.15, 7), (230, 610, -.12, 6)]:
        for i in range(n):
            p.place(x+i*46, y+sin(i*.7)*13-i*3, 1, a+.22*cos(i*.8))
            S('-26 -10 -3 -20 Q8 -11 27 -13 Q15 -3 7 18 L-5 25 Q-11 1 -26 -10', '#352752', INK, 3)
            S('-26 -10 -5 -20 25 -13 Q2 -15 -5 7 Q-10 -7 -26 -10', '#ac71ae')
            S('-3 -20 15 -15 -2 -12 -9 -2', '#ffd579')
    p.place()
    # A blunt, broad head rests on the coils; the eye is deliberately closed.
    S('139 426 Q108 359 173 307 C213 264 281 260 346 293 Q418 290 447 342 L470 377 Q497 414 438 475 Q379 528 260 516 Q200 493 139 426', '#5a478a', INK, 10)
    S('139 419 Q113 283 268 278 Q343 285 378 329 Q306 303 271 362 Q208 351 139 419', '#bb79ae')
    S('152 412 Q144 348 212 341 Q187 372 228 392 Q269 412 291 392 Q330 363 383 369 Q460 372 465 406 Q397 454 274 450 Q205 444 152 412', '#362954')
    S('178 417 Q221 418 301 456 Q363 471 467 425 Q430 509 326 513 Q221 504 178 417', '#a24e42', INK, 6)
    S('185 425 Q242 434 296 459 Q378 476 463 431 Q444 468 352 485 Q263 497 185 425', '#f4b76c')
    S('200 413 Q249 393 306 405 Q294 418 308 438 Q270 420 200 413', '#634e91')
    S('290 413 Q400 430 474 392 Q474 439 355 459 L304 449 Q332 440 290 413', '#83609b')
    B('304 448 Q375 470 453 424', '#ffc478', 5)
    B('194 416 C289 426 328 504 460 434', INK, 8)
    B('436 454 Q376 488 322 491', '#ffe69a', 5)
    for x,y in [(153,385),(242,298),(258,346),(306,327),(214,316),(265,406),(172,404),(319,393)]:
        S([(x-9,y),(x,y-4),(x+7,y),(x-1,y+7)], '#76538a')
        B([(x-9,y),(x-2,y+2),(x+7,y)], '#ebb48b', 2)
    S('158 350 Q197 279 286 296 L260 302 284 321 234 319 220 349 191 335', '#e39a79', '#392344', 4)
    S('174 364 Q213 319 274 372 Q217 415 174 364', '#c88472', INK, 5)
    B('156 346 Q213 429 286 361', INK, 14)
    B('171 353 Q216 403 265 370', '#ffe991', 5)
    S('279 392 Q349 311 377 319 Q432 306 467 377 L453 373 441 392 402 377 349 396 330 378', '#9770ab', INK, 4)
    S('312 372 Q380 275 451 360 Q406 329 379 360 L369 348', '#f8c275')
    for x, y in [(351,405),(441,386)]:
        O(x,y,12,7,INK,angle=-.53)
        B([(x-14, y+6),(x, y-12),(x+10, y-10)], '#ffda8b', 4)
    B('166 320 Q212 243 337 290', '#ffe5a8', 7)
    for ps in ('-22 585 97 503 58 513 191 459 164 483 253 454', '647 366 513 470 538 434 412 544 455 523 332 620', '149 879 261 714 208 749 297 623 274 678 341 607'):
        thunder(p, ps, 9, '#ff9636')
    p.light(506,472,136,'#ff8e25',.8)
    p.light(112,505,95,'#ff9032')
    p.glint(115,493,27)
    p.flecks(52, ['#e5ac76','#ffc874','#e595aa','#9c6abb'], -.9, .87, 243)


def dragon(p):
    p.sky(204, 363, ['#0e1930', '#15304a', '#276687', '#6cbcc7', '#f0eac1'], 1.2)
    S, B = p.shape, p.brush
    peaks(p,[(-10,468),(98,234),(149,362),(334,159),(424,291),(558,134),(644,389)],'#285d7b','#73aec2')
    gale(p, 230, 321, 376, 273, -.85, 2.5, 5.7, ['#5698bc','#bcecef'], 45)
    gale(p, 277, 369, 308, 281, -.6, .3, 2.16, ['#1e466a','#4d95ae','#bcf5ed'], 60)
    # A translucent mane breaking into the gale.
    S('196 351 C270 103 602 160 673 -88 Q660 155 530 192 613 160 691 47 L616 583 Q507 693 261 708 Q473 628 411 451', '#163356', INK, 9)
    S('320 256 Q514 66 513 1 L507 111 607 -16 Q562 140 428 240 561 189 599 145 L571 226 655 188 Q546 377 332 356', '#4586a8', INK, 6)
    B('293 276 Q462 161 482 68 Q491 131 431 191', '#91dfdf', 26)
    S('358 428 Q556 404 624 255 L587 381 616 365 Q562 519 483 585 L495 548 422 605', '#337999', INK, 6)
    B('452 559 Q569 451 561 405', '#9ee3ee', 15)
    # Branching rime antlers, long windward tines.
    for x,y,a,k in [(222,304,-.34,.85),(340,309,.18,1.08)]:
        p.place(x,y,k,a)
        S('-18 15 Q-17 -34 53 -119 L43 -183 61 -162 79 -122 Q126 -179 135 -255 Q148 -209 129 -154 L183 -196 163 -153 Q147 -134 107 -113 L77 -65 132 -86 112 -60 54 -30 24 29', '#4e93b5', INK, 7)
        S('-13 2 63 -112 51 -168 82 -114 Q120 -168 134 -239 L117 -146 166 -180 101 -114 54 -39', '#e0fff0')
        B('22 -28 Q88 -94 117 -150', '#90e5e2', 8)
    p.place()
    # Far jaw and the black mouth, then the near-side cheek plates.
    S('126 488 Q173 519 247 449 L303 354 364 387 Q361 525 238 605 L149 591 Q112 565 126 488', '#111c37', INK, 9)
    S('163 536 Q212 530 280 483 L228 567 139 575', '#5b4161')
    S('132 533 L155 552 192 492 190 540 249 508 246 480 264 506 Q315 483 329 425 L355 477 Q284 608 155 594 L123 569', '#b8eaed', INK, 5)
    S('127 563 Q216 603 347 471 L320 531 284 558 306 575 234 583 164 606', '#4986ae')
    S('234 300 Q284 206 439 206 L389 255 462 239 419 316 Q399 372 353 401 L369 417 307 422 261 450 C246 470 177 512 112 503 Q73 492 74 445 L113 408 161 372 179 307', '#74b9d2', INK, 9)
    S('161 380 L179 303 211 314 244 261 225 315 264 294 234 355 216 404 176 447 87 451', '#cdf5ee')
    S('218 412 Q255 385 290 350 L383 298 325 390 372 373 305 433 259 441 Q187 524 85 483', '#34688a', INK, 4)
    S('146 479 L181 477 159 534 Q150 513 146 479', '#effde6', INK, 4)
    S('205 458 L235 450 206 495', '#effde6', INK, 4)
    S('157 477 180 478 159 528 167 488', '#8dccce')
    S('102 465 Q178 478 255 429 L217 462 151 486 110 484', '#c7eaec', INK, 3)
    S('95 424 L72 404 107 401 Q133 376 171 403 L205 407 200 438 173 459 Q126 472 84 463 L67 431', '#377096', INK, 6)
    S('74 432 L103 405 140 393 162 413 142 410 112 435', '#e1ffeb')
    S('107 431 Q111 410 134 419 L116 443', INK)
    # One sharp eye behind a heavy frozen brow.
    S('206 381 L236 329 339 294 292 363 251 379', INK)
    S('225 363 Q257 341 306 332 L269 357 253 366', '#ffad45')
    S('247 355 L267 340 262 353 251 363', '#fff6a9')
    S('202 358 Q230 300 298 288 L307 264 375 219 345 277 371 269 338 313 306 308 284 323 256 324', '#dafff0', INK, 5)
    S('222 341 L278 299 303 299 345 260 325 297 286 310 252 320', '#78bed5')
    for x,y,a in [(192,379,-.5),(224,396,-.25),(248,387,-.28),(260,400,-.34),(290,369,-.64),(317,353,-.72)]:
        p.place(x, y, 1, a)
        S('-8 -2 Q17 -9 28 -6 L9 7 -6 5', '#4d90b2', '#13334c', 2)
        S('-8 -2 24 -6 5 0', '#adf1ed')
    for i in range(4):
        p.place(299+22*i,392+32*i,1-i*.065,.08+i*.18)
        S('0 0 Q84 -18 168 -135 L142 -73 173 -86 106 -7 128 -5 Q60 30 -21 24', '#4388ae', INK, 6)
        S('-2 1 Q79 -18 161 -124 L108 -47 129 -57 61 -5 73 -7 22 13', '#c3f4ef')
        B('7 14 Q112 -16 149 -70','#73c5d8',9)
    p.place()
    for ps in ('143 445 C-29 414 123 250 -65 260', '156 453 C424 357 426 681 634 538'):
        B(ps, INK, 15, 14)
        B(ps, '#bdfbed', 8, 8)
    S('185 587 Q207 662 48 731 L155 662 114 671 Q195 600 156 574', '#c2f2ed', INK, 5)
    peaks(p,[(-8,598),(20,496),(34,581),(84,528),(51,660),(131,620),(174,774),(236,674),(244,759),(357,613),(363,666),(433,522),(446,648),(605,460),(632,606)],'#0d2443','#417f9a')
    gale(p, 300, 374, 392, 263, -.32, .74, 2.39, ['#427695','#80d3dc','#e1fee8'], 35)
    for x, y, k in [(106,664,1.35),(443,589,.65),(545,508,1.1),(39,245,.7),(377,715,.9),(458,118,.42)]:
        p.place(x,y,k,.52)
        S('0 -47 17 9 1 53 -9 11','#96d4e8','#13223d',3)
        S('0 -45 2 13 -8 11','#eefff6')
    p.place()
    p.light(255,350,51,'#ff951c')
    p.glint(255,352,19,WHITE,.25)
    p.flecks(101, ['#def8e9','#74c6db','#fffada'], -.72, 1.04, 102)


def drum(p):
    p.sky(271,316,['#100d21','#3d1d31','#8b3631','#e57931','#ffd581'],.8)
    S,B,O=p.shape,p.brush,p.oval
    for i in range(3):
        gale(p,289,375,285+i*61,202+i*64,-.35,2.6,5.9,['#5e2731','#eda35a'],26)
    for a in ('136 -5 232 141 182 102 289 267','491 -9 393 184 439 151 296 298'):
        thunder(p,a,12,'#ff8a1d')
    p.place(266,351,1,-.33)
    S('-201 0 -187 225 Q-156 360 16 346 Q174 344 202 248 204 4','#3a2938',INK,10)
    S('-181 36 -84 62 -47 327 -141 297 -186 229','#99684c')
    S('-153 58 -72 103 -111 171 -61 154 -94 277 -133 235','#d5995e')
    S('-81 104 86 90 71 309 -35 323 -59 237 -33 217','#645463',INK,5)
    S('91 73 180 39 167 231 121 275 135 217 108 229','#766270')
    for i in range(5):
        p.place(266,351,1,-.33)
        x=79*(i-2);y=125-.0016*x*x
        S([(x-32,y),(x,y+106),(x+33,y),(x,y+40)],'#d58643',INK,4)
        B([(x-29,y+6),(x,y+99),(x+23,y+25)],'#ffda79',5)
    for y in (214,233):
        B(arc(0,y,197,101,0,0,3.14),INK,29,17,17)
        B(arc(0,y,197,101,0,0,3.14),'#e7994e',16,9,9)
    O(0,20,207,135,'#8e4b37',INK,8)
    O(0,0,213,131,'#d89851',INK,9)
    O(0,0,184,106,'#793d36',INK,4)
    O(-3,-3,171,95,'#d78742','#ffdd86',5)
    for i in range(19):
        a=i*TAU/19
        x,y=199*cos(a),118*sin(a)
        O(x,y,9,8,'#733f31',INK,3)
        O(x-1,y-3,6,4,'#ffe292')
    for i in range(9):
        a=i*TAU/9
        pts=[(0,0),(54*cos(a+.24),39*sin(a+.24)),(83*cos(a),49*sin(a)),(94*cos(a+.15),61*sin(a+.15)),(161*cos(a),89*sin(a))]
        B(pts,'#8e3729',13);B(pts,'#ffe480',6)
    p.place()
    thunder(p,'455 -11 218 212 291 177 188 306 265 256 252 345',32,'#ff9224')
    p.light(252,345,188,'#ffc034',.97);p.glint(252,345,77,WHITE,.46)
    for i in range(3):
        gale(p,300,366,292+54*i,229+66*i,-.33,.3,2.95,['#c44525','#ffbf50','#ffeab0'],21-i*5)
    for i in range(27):
        a=p.rng.uniform(0,TAU);r=p.rng.uniform(263,445)
        p.place(295+r*cos(a),386+r*sin(a),p.rng.uniform(.24,1.2),a)
        S('-30 -11 -4 -23 27 -11 18 16 -16 13','#473040',INK,4)
        S('-30 -11 -4 -23 25 -10 -11 -6 -16 12','#e39153')
    p.place();p.flecks(60,['#ffc567','#ff8636','#d25739'],-1.1,1.4,176)


def wave(p,x,y,k,a,shade,blue,foam):
    p.place(x,y,k,a)
    p.shape('-239 123 C-71 63 -149 -121 14 -124 Q119 -130 103 -40 Q99 -72 68 -69 L87 -42 Q41 -73 27 -14 C11 59 129 134 249 99 Q193 222 9 198 Q-66 174 -239 123',shade,INK,5)
    p.shape('-199 128 Q-114 88 -80 -2 C-47 -95 -8 -116 63 -97 Q-42 -77 -30 34 Q-19 145 184 136 Q76 199 -26 158 Q-134 112 -199 128',blue)
    p.shape('-123 55 Q-82 -131 29 -128 Q114 -121 111 -43 Q97 -78 74 -69 L83 -52 Q17 -76 15 -10 Q-11 -46 21 -69 Q-20 -55 -23 -28 L-27 -58 -58 -19 -52 -46 -86 5 -80 -20',foam)
    p.brush('-123 90 C-30 -47 -125 115 107 149',foam,9)
    p.brush('-54 45 Q-3 156 168 124',foam,5)
    for i in range(6):
        p.oval(48+13*i,-135+2*i*i,4+i%3,8-i%4,foam,angle=-.67)
    p.place()


def seas(p):
    p.sky(266,377,['#0c1426','#0f374c','#176978','#75d0b7','#ffe397'],2.4)
    for i in range(4):
        a=i*math.pi/2-.32
        wave(p,301+223*sin(a),398-223*cos(a),1.02,a,'#122b47','#23768b','#88dbcc')
    for i in range(2):
        gale(p,290,390,203+24*i,199+19*i,0,.7+i*3,3.6+i*3,['#3aa59f','#cef9da'],23)
    # An ancient dipper needle settles on the still water amid four breakers.
    S,B,O=p.shape,p.brush,p.oval
    p.place(300,390,1,-.31)
    O(0,10,164,132,'#6d372b',INK,9)
    O(0,0,164,130,'#d3984e',INK,6)
    O(0,0,138,106,'#155565',INK,6)
    O(0,0,114,89,'#142c45','#ffda73',4)
    for i in range(12):
        a=i*TAU/12
        x,y=150*cos(a),118*sin(a)
        S([(x-8,y),(x,y-9),(x+9,y),(x,y+8)],'#ffdf80',INK,2)
    S('-226 61 -58 -15 4 -44 229 -71 48 21 3 41','#be5034',INK,8)
    S('-216 57 2 -41 224 -69 0 1','#ffda6e')
    S('12 -5 225 -70 10 38','#ff9542')
    B('-187 46 Q-18 -17 216 -69',WHITE,6)
    O(0,0,46,41,'#df923c',INK,7);O(0,-5,31,30,'#149d95',INK,4)
    O(-6,-12,20,16,'#63e4bc');O(-12,-19,8,6,WHITE)
    p.place();p.glint(462,279,41);p.light(465,280,134,'#ffc33c')
    p.flecks(73,['#99eacb','#f5facc','#7abed5'],.8,1,214)


def snowflake(p,x,y,k,a):
    for i in range(6):
        p.place(x,y,k,a+TAU*i/6)
        p.shape('-9 2 -9 -46 -45 -80 -39 -101 -9 -75 -13 -122 0 -161 15 -120 10 -75 42 -102 46 -81 11 -46 12 0','#82cfef','#193658',4)
        p.shape('0 -8 -7 -49 -41 -81 -38 -93 -6 -67 -10 -119 0 -157', '#f0fffa')
        p.shape('2 -42 9 -62 42 -95 43 -84', '#ddf8ff')
    p.place(x,y,k,a)
    p.oval(0,0,28,28,'#ebfff6','#357baf',5)
    p.place()


def reflection(p):
    p.sky(251,339,['#170f31','#3a2950','#714578','#e09699','#ffdc9e'],-.7)
    S,B,O=p.shape,p.brush,p.oval
    O(407,182,86,86,'#ffe1a8')
    B('193 164 Q470 205 641 132','#c57582',18)
    B('363 231 Q480 247 627 192','#f2ac9e',7)
    peaks(p,[(-34,384),(16,265),(107,328),(194,212),(333,384),(426,264),(495,317),(571,206),(653,379)],'#463c68','#e2bed2')
    S('-5 455 Q328 480 610 425 610 855 -6 855','#263058')
    for i in range(60):
        x=p.rng.uniform(-12,616);y=p.rng.uniform(440,850);d=p.rng.uniform(25,190)
        B([(x-d,y+6),(x,y),(x+d,y-9)],p.rng.choice(['#61487c','#985986','#465083','#a36c98']),p.rng.uniform(1,8))
    # Polished oval of blue ice catches the snow; glacial reflection below it.
    p.place(279,371,1,.37)
    S('-152 92 -127 -143 -58 -207 70 -210 156 -77 135 150 48 216 -87 194','#4e3472',INK,9)
    O(0,0,158,205,'#40709f',INK,7)
    O(-5,-9,146,188,'#193759','#c5f9ee',10)
    O(0,-4,133,171,'#255184','#759cd0',4)
    S('-132 10 -46 -153 5 -175 -123 72','#488cb9')
    S('-111 93 39 -166 61 -150 -103 110','#5399c7')
    B(arc(0,0,155,198,0,2.74,4.99),'#fff0c9',12)
    p.place()
    snowflake(p,278,368,.96,-.09)
    p.light(278,366,173,'#75ecff',.82);p.glint(278,368,65,WHITE,-.09)
    snowflake(p,285,644,.52,.31)
    for i in range(7):
        y=571+i*23
        B([(54,y+7),(288,y),(461,y-9)],'#263058',10+i*2)
        B([(119,y+7),(256,y+6),(434,y-4)],'#7fcad2',3)
    for x,y,k in [(94,560,.25),(474,410,.25),(135,167,.19),(434,690,.22),(552,324,.14)]:
        snowflake(p,x,y,k,.43)
    gale(p,271,394,349,194,-.27,.15,2.42,['#6178ab','#abd8ed','#fff3e0'],17)
    p.flecks(112,['#faefe9','#a1b8e1','#fff4da'],-.85,.67,145)


def horizon(p):
    p.sky(354,364,['#0b2038','#165874','#57b5ba','#f6b276','#ffe4a2'],0,1.18)
    S,B,O=p.shape,p.brush,p.oval
    O(367,337,105,105,'#ffde88');O(367,336,93,93,'#fff4ba')
    for x,y,w in [(12,133,313),(104,190,259),(549,285,139),(480,309,134),(452,86,205),(601,117,179)]:
        S([(x-w,y+9),(x-w*.6,y-6),(x-w*.42,y-11),(x-w*.2,y-35),(x+w*.18,y-17),(x+w,y+8),(x+w*.18,y+3),(x+w*.3,y+10)],'#57969d')
        B([(x-w,y+8),(x,y+9),(x+w,y+8)],'#ffe3a1',8)
    peaks(p,[(-15,400),(131,313),(207,388),(240,365),(303,403),(450,403),(534,347),(643,316)],'#386375','#73b6b1',453)
    S('-10 400 620 400 620 867 -10 867','#15526c')
    S('-10 402 615 402 600 500 422 580 296 609 74 530','#27919b')
    S('0 402 603 402 471 442 298 470 63 439','#82c6b0')
    for i in range(90):
        x=p.rng.uniform(0,650);y=p.rng.uniform(409,674);d=p.rng.uniform(18,113)
        B([(x-d,y+6),(x,y-1),(x+d,y-9)],p.rng.choice(['#89d5bd','#2b7586','#56afaa']),p.rng.uniform(1,7))
    for i in range(33):
        x=p.rng.gauss(367,30);y=p.rng.uniform(399,582);d=p.rng.uniform(8,90)
        B([(x-d,y),(x,y-2),(x+d,y-6)],p.rng.choice([WHITE,'#ffe697','#feb96e']),p.rng.uniform(2,8))
    # The opened pass, an empty stone stair and a flock lifting out over the sea.
    S('-18 209 60 281 64 334 125 372 108 456 199 478 230 533 172 542 277 599 22 803 -17 846','#162c44',INK,7)
    S('59 279 122 367 107 437 95 373 50 346 76 388 55 417','#528991')
    S('620 341 560 411 511 449 487 547 444 582 380 744 623 826','#12334e',INK,6)
    S('602 359 538 454 576 431 510 508 536 486 499 543 511 451','#427d83')
    for i in range(5):
        x=278-i*29;y=555+i*(35+i*5);d=66+36*i
        S([(x-d,y),(x+d,y-17),(x+d*1.34,y+38),(x+d*1.29,y+87),(x-d*1.3,y+95)],'#13243a',INK,5)
        S([(x-d,y),(x+d,y-17),(x+d*1.34,y+22),(x+.27*d,y+29),(x+.11*d,y+21),(x+.16*d,y+30),(x-d*1.4,y+42)],'#466778',INK,4)
        B([(x-d,y),(x,y-6),(x+d,y-17)],'#ffd183',9)
    for x,y,k,a in [(250,333,1.17,-.42),(405,239,.64,-.35),(464,183,.38,.04),(203,271,.44,-.23),(510,223,.29,.14)]:
        p.place(x,y,k,a)
        S('-100 -43 Q-36 -46 0 -4 Q43 -41 93 -15 Q45 -24 6 13 L-7 10 Q-27 -21 -100 -43','#121e35')
        S('-9 0 Q0 -12 17 2 10 14 28 23 -9 18 -24 22','#192a40')
        B('-80 -39 Q-29 -42 1 0','#ffe198',3)
    p.place();p.light(365,385,157,'#ffb32b',.56)
    B('-28 649 C221 568 319 703 663 446','#76cfc1',13)
    B('-28 665 C221 574 319 715 663 455','#e4ffe0',5)
    p.flecks(30,['#9dd5b9','#ffd597','#ebfae1'],-.4,1.1,178)


MOVES = {'JingMianDianMang': python_plate, 'LongXingBingXue': dragon,
         'MenLeiShiGu': drum, 'SiHaiJieZhun': seas, 'YingXue': reflection,
         'TuiYiBuHaiKuoTianKong': horizon}


POWERS = ('LuHuoPower', 'LianDaoHenPower', 'ShengLianPower')


def recipe(i):
    p=Ink(i,128)
    S,B,O=p.shape,p.brush,p.oval
    c=['#bb76f0','#63deff','#ff7238','#2de6ba','#acbaff','#ffcf55'][i]
    dark=mix(c,INK,.77)
    p.place(64,64,1,-.32)
    S('-33 -43 33 -43 33 44 -33 44','#b76737',INK,4)
    S('-30 -36 29 -36 29 38 -30 38','#ffce77')
    S('-28 -34 24 -32 24 29 -28 32','#ffebac')
    for y in [-41,41]:
        S([(-46,y-5),(46,y-5),(46,y+5),(-46,y+5)],'#ffc449',INK,3)
        S([(-38,y-8),(38,y-8),(38,y+8),(-38,y+8)],dark,INK,3)
        S([(-33,y-5),(33,y-5),(33,y+2),(-33,y+2)],c)
        B([(-29,y-3),(0,y-4),(30,y-3)],WHITE,2)
    S('-34 -5 34 -5 34 5 -34 5',dark,INK,3)
    S('-22 9 -2 15 -26 42 -25 30 -39 31',c,INK,3)
    S('20 6 4 17 23 42 24 31 39 33',dark,INK,3)
    O(0,0,27,27,'#f6b84e',INK,4);O(0,0,22,22,dark,INK,2)
    if i==0:
        S('9 -19 -14 3 -3 3 -10 19 16 -5 4 -5',WHITE)
    elif i==1:
        S('-15 4 -6 -8 -7 -17 1 -10 13 -16 7 -5 16 -7 3 9 -15 13',c)
        S('-8 4 7 -4 0 4',WHITE)
    elif i==2:
        S('-14 -6 -12 10 0 15 13 10 15 -6',c)
        O(0,-6,15,8,WHITE,INK,2)
        B('-9 3 Q-4 14 10 5',WHITE,3)
    elif i==3:
        S('-19 4 1 -8 19 -4 -2 9',c);S('-19 4 1 -8 19 -4',WHITE)
    elif i==4:
        for a in range(3):
            p.place(64,64,1,a*math.pi/3)
            p.line('0 -16 0 16',WHITE,4)
    else:
        O(1,-3,11,11,c);S('-17 0 19 0 13 11 -13 11',dark)
        B('-19 3 Q-4 9 18 3',WHITE,4);B('-14 9 Q-4 14 15 9',c,3)
    return p.finish()


def power(i):
    p=Ink(i,88)
    S,B,O=p.shape,p.brush,p.oval
    c=['#ff5b20','#30d8bf','#fcaf32'][i]
    O(44,44,43,43,['#461829','#112a39','#372449'][i],INK,1)
    if i==0:
        S('28 75 Q9 62 18 31 L28 44 Q23 29 47 6 Q44 24 59 37 L65 23 Q82 63 53 76',c,INK,3)
        S('31 73 Q19 60 33 42 L36 52 Q48 40 45 25 Q72 51 54 70','#ffb733')
        S('36 72 Q26 59 43 48 L44 56 53 43 Q66 71 36 72',WHITE)
    if i==1:
        S('8 45 37 13 69 23 79 42 45 79 17 68','#235564',INK,4)
        S('10 43 36 13 64 22 29 38 19 62','#63a394')
        for j in range(3):
            p.place(29+j*15,44+j*2,.9 if j!=1 else 1.25,.41)
            S('-5 23 -6 -1 1 -7 2 -24 7 -9 5 3 0 9',c,INK,2)
            B('-3 18 Q-5 5 1 0 4 -17',WHITE,3)
        p.place()
    if i==2:
        S('9 47 Q44 68 79 47 L63 70 27 70',c,INK,3)
        S('17 56 44 71 70 56 60 76 30 76','#e16235',INK,3)
        S('19 44 44 9 70 44 52 36 45 60 35 36',c,INK,3)
        S('27 38 44 13 60 38 44 29',WHITE)
        B('15 46 Q43 68 73 46',WHITE,5)
    p.light(44,46,41,c,.5)
    return p.finish()


def save(im, relative):
    target = ROOT / relative
    if target.exists():
        print('Keep:', relative)
        return
    with target.open('xb') as f:
        im.save(f, format='PNG')
    print('New:', relative, im.size)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check',action='store_true')
    parser.add_argument('names', nargs='*')
    args = parser.parse_args()
    if args.check:
        validate()
        return
    for i, (name, draw) in enumerate(MOVES.items()):
        if not args.names or name in args.names:
            if not (ROOT/'cards'/(name+'.png')).exists():
                page = Ink(3700+i)
                draw(page)
                save(page.finish(), 'cards/'+name+'.png')
            icon=recipe(i)
            save(icon,'relics/Recipe'+name+'.png')
            outline=Image.new('RGBA',icon.size,'white')
            outline.putalpha(icon.getchannel('A'))
            save(outline,'relics/outline/Recipe'+name+'.png')
    for i,name in enumerate(POWERS):
        if not args.names or name in args.names:
            icon=power(i)
            save(icon,'powers/'+name+'.png')
            save(icon.resize((32,32),Image.Resampling.LANCZOS),'powers/'+name+'_p.png')


def validate():
    def read(relative,size):
        with Image.open(ROOT/relative) as im:
            assert im.size==size and im.mode=='RGBA' and im.getbbox(),relative
            alpha=im.getchannel('A')
            assert alpha.getextrema()==((255,255) if size[0]==600 else (0,255)),relative
            if 'outline' in relative:
                assert im.getextrema()[:3]==((255,255),)*3
            return alpha.tobytes()
    for name in MOVES:
        read('cards/'+name+'.png',(600,844))
        pair=[read('relics/'+d+'Recipe'+name+'.png',(128,128)) for d in ('','outline/')]
        assert pair[0]==pair[1],name
    for name in POWERS:
        read('powers/'+name+'.png',(88,88))
        read('powers/'+name+'_p.png',(32,32))
    print('PASS: six opaque plates, six recipe/white-outline pairs, three power pairs')


if __name__ == '__main__':
    main()
