"""Offline illustrations: untangling jade cicada and white light dissolving ice and fire."""
from PIL import Image, ImageDraw, ImageOps
from parity_art import save, wave, warm, cool
from rule_art import (X, Y, art, np, sin, cos, u, ink, honey, sun, ivory, sea, mint, ice,
                      brush, stroke, path, poly, oval, bead, star, glow, canvas, line, cloud_streak, finish)


def ground(seed):
    canvas(seed, [ink, '#272042', '#264773', '#418da0'],
           np.exp(-((X-257)/178)**2-((Y-183)/178)**2))
    for _ in range(16):
        y = u(20,390)
        cloud_streak(u(5,23),'#221939',(-20,y),(170,y+31,311,y-119,520,y-83))


def wing(root, mid, tip, tail):
    pts = path(root,(*mid,*tip),(*tail,*root))
    poly(pts,'#27818e',ink,5)
    stroke(pts,9,mint,.08)
    for d in (.16,.48,.73):
        a,b = mid[0]*d+tail[0]*(1-d),mid[1]*d+tail[1]*(1-d)
        brush(9,ice,root,(a,b,*tip))
        brush(3,ivory,root,(a-8,b-12,*tip))


def jade():
    ground(881)
    for i in range(7):
        y = 103+i*29
        strand = path((-25,y+112),(175,y+122,87,y-131,298,y-41),(397,y+15,399,y-132,546,y-59))
        stroke(strand,16,ink)
        stroke(strand,9,'#b32c52')
        stroke(strand,3,honey)
    wing((260,203),(49,185),(41,74),(165,29))
    wing((247,203),(184,134),(233,20),(309,46))
    wing((267,209),(252,285),(168,355),(81,271))
    wing((277,196),(394,194),(418,289),(326,338))
    for i in range(8):
        x,y,r = 131+24*i,259-13*i,9+i*3.5
        oval(x,y,r,r,'#1d4a62',ink,4)
        oval(x+3,y-r*.12,r*.86,r*.85,'#92e5c9')
        oval(x,y-r*.42,r*.62,r*.36,ice)
    for x,y in [(348,52),(432,137)]:
        brush(10,ink,(301,157),(285,129,x-52,y+7,x,y))
        brush(5,mint,(301,157),(285,129,x-52,y+7,x,y))
        bead(x,y,7)
    bead(309,149,20)
    bead(278,140,10)
    wave(cool,(16,307),(188,377,386,131,485,31))
    for _ in range(34):
        x,y = u(336,445),u(74,224)
        brush(u(2,7),sun,(x,y),(x+11,y-14,x+u(34,88),y-u(3,60)))
    glow(333,149,48,ice,.83)
    star(333,149,26,ivory)
    return finish()


def disintegrate():
    ground(882)
    for i in range(9):
        x,y = 45+40*i,u(146,290)
        poly([(x-65,393),(x-39,y+59),(x,y),(x+20,y+57),(x+93,409)],'#284467',ink,5)
        poly([(x-36,y+52),(x,y),(x+4,y+67),(x-18,y+91)],'#6ac3d3')
        line([(x-52,326),(x-34,y+53),(x,y)],ice,2)
    for i in range(5):
        wave(warm,(390+i*23,398),(373,286,224+i*21,308,352+i*21,93))
    for i in range(52):
        a = u(0,6.28)
        x,y = 258+u(17,112)*cos(a),213+u(25,100)*sin(a)
        col = '#d8ffff' if x < 267 else '#ffce6a'
        s = u(2,9)
        poly([(x-s,y),(x+2,y-1.6*s),(x+s,y+s)],col,ink,1)
    wave(cool,(39,350),(84,256,392,239,351,39))
    for x,y in [(160,54),(234,36)]:
        poly(path((x-29,y-8),(x-4,y-23,x+33,y-12),(x+5,y+26,x-29,y-8)),ink)
        brush(10,ice,(x-18,y-6),(x+3,y-1,x+23,y-11))
        for width,c in [(13,'#5ae2df'),(6,ice),(2,ivory)]:
            brush(width,c,(x,y),(x+47,y+85,309+(x-195)*.34,352))
        star(x,y,16,ice)
    for i in range(14):
        a = u(0,6.28)
        brush(3,ivory,(253,212),(253+39*cos(a),212+39*sin(a),253+125*cos(a+.15),212+125*sin(a+.15)))
    glow(253,212,47,ice,.93)
    star(253,212,27,ivory)
    return ImageOps.fit(finish(), (600,844))


def emblem(scroll):
    art.im = Image.new('RGBA',(256,256))
    art.draw = ImageDraw.Draw(art.im)
    if scroll:
        poly([(22,12),(106,12),(106,115),(22,115)],'#e7b970',ink,5)
        for y in (17,109):
            poly([(9,y-9),(119,y-9),(119,y+9),(9,y+9)],'#8a3148',ink,4)
            line([(20,y-4),(108,y-4)],sun,3)
    poly(path((7,63),(32,8,96,23,121,62),(99,104,36,112,7,63)),sea,ink,5)
    for x in (42,77):
        bead(x,55,17)
        line([(x,55),(x+11,89)],ice,5)
        star(x+11,89,11,ivory)
    return art.im.rotate(12, Image.Resampling.BICUBIC) if scroll else art.im


if __name__ == '__main__':
    save('cards','JieXianGu',jade())
    save('cards','QianJie',disintegrate())
    recipe = emblem(True).resize((128,128),Image.Resampling.LANCZOS)
    save('relics','RecipeQianJie',recipe)
    mask = Image.new('RGBA',recipe.size,'white')
    mask.putalpha(recipe.getchannel('A'))
    save('relics/outline','RecipeQianJie',mask)
    icon = emblem(False)
    for suffix,size in [('',88),('_p',32)]:
        save('powers','QianJieSealPower'+suffix,icon.resize((size,size),Image.Resampling.LANCZOS))
