"""Paint only the two immortal forms and their combat icons. No network calls."""
from PIL import Image, ImageDraw
from parity_art import gu, wave, warm, cool, save
from rule_art import (art, X, Y, np, path, poly, canvas, cloud_streak, stroke, brush, line,
                      glow, star, finish, bead, rng, u, ink, ivory, mint, ice, sun, honey)


def portrait(weak):
    # A dawn burst over the mountains versus quiet, moonlit curtains of silk.
    light = np.exp(-((X-265)/205)**2-((Y-146)/161)**2)
    palette = [ink, '#181638', '#304690', '#5ad1b3'] if weak else [ink, '#351539', '#a02b31', '#ffb839']
    canvas(615+weak, palette, light)
    for i in range(13):
        y = u(70,370)
        cloud_streak(u(8,34),rng.choice(palette[:3]),(-44,y),(225,y+u(-140,60),548,y-91))
    for i in range(14):
        x,y = i*43-30,u(212,341)
        poly([(x-47,425),(x-19,y+24),(x,y),(x+26,y+40),(x+104,410)],ink)
        brush(6,palette[2],(x-44,409),(x-21,y+18,x,y))
    if weak:
        for i in range(4):
            dx = 37*i
            nodes = [(-27,237+dx),(99,381+dx,374+dx,269,263+dx,28),(230+dx,-31,175+dx,-10,192+dx,42)]
            stroke(path(*nodes),32-i*5,'#004b62',.17)
            stroke(path(*nodes),11-i,mint,.13)
            stroke(path(*nodes),3,ice)
        # The amber blades dissipate at the third veil.
        for y in (103,171,229):
            tip = 389-abs(y-169)*.53
            poly([(538,y-57),(tip+43,y-8),(tip+51,y+5),(512,y-26)],'#cf5916',ink,4)
            brush(8,sun,(530,y-53),(tip+86,y-24,tip+43,y-8))
            for _ in range(9):
                x = tip+u(0,38)
                h = y+u(-14,19)
                poly([(x,h),(x+u(3,12),h-u(1,10)),(x+3,h+4)],honey)
            star(tip,y,10,ivory)
        gu(197,191,.96,True)
        wave(cool,(92,383),(287,270,349,206,277,81))
        for x,y,r in [(147,277,9),(286,224,16),(316,176,7),(167,105,12),(78,178,5)]:
            bead(x,y,r)
        glow(248,149,65,mint,.44)
        star(252,143,14,ice)
    else:
        glow(198,107,94,honey,.7)
        for side in (-1,1):
            for i in range(4):
                tip = (268+side*(87+i*49),-16+i*23)
                edge = path((292,228),(tip[0]-side*64,94+i*12,*tip),
                            (tip[0]+side*6,117+i*20,264,254))
                poly(edge,'#922139' if i%2 else '#d35012',ink,4)
                stroke(edge,10,sun,.2)
                brush(5,ivory,(282,221),(tip[0]-side*40,109,*tip))
        wave(warm,(-32,51),(235,256,376,220,537,52))
        gu(268,207,1.04,d=-1)
        for i in range(4):
            x,y = 287+i*42,146+i*6
            poly([(x-23,y),(x,y-19),(x+14,y-11),(x+14,y+29)],sun,ink,3)
            line([(x-19,y),(x,y-15),(x+5,y-9)],ivory,3)
        wave(warm,(-37,292),(120,196,223,394,529,229))
        wave(warm,(-19,336),(103,244,230,431,516,260))
        star(86,76,23,ivory)
    return finish()


def seal(weak):
    art.im = Image.new('RGBA',(256,256))
    art.draw = ImageDraw.Draw(art.im)
    if weak:
        for i in range(3):
            x = 19+27*i
            curve = path((x,8),(x+62,38,x+46,94,x-9,118))
            stroke(curve,48,ink)
            stroke(curve,35,'#28699a')
            stroke(curve,16,mint)
        bead(45,60,20)
        star(45,55,15,ice)
    else:
        for y in (9,49):
            poly([(8,y+46),(65,y),(119,y+46),(69,y+32),(62,y+60)],'#e5481c',ink,6)
            line([(20,y+38),(65,y+7),(106,y+39)],sun,7)
        star(65,53,16,ivory)
    return art.im


if __name__ == '__main__':
    for weak,card,power in [(False,'QiangXianGu','RuleMightPower'),(True,'RuoXianGu','RuleDiminishPower')]:
        save('cards',card,portrait(weak))
        image = seal(weak)
        for suffix,size in [('',88),('_p',32)]:
            save('powers',power+suffix,image.resize((size,size),Image.Resampling.LANCZOS))
