"""Original offline art for the Rule pair, its recipe and Tribulation Marks."""
from PIL import Image, ImageDraw, ImageOps
from rule_art import (X, Y, art, np, sin, pi, rng, u, ink, honey, sun, ivory, sea, mint, ice,
                      plume, brush, stroke, path, poly, oval, bead, star, glow, canvas, line,
                      cloud_streak, arrow, stream, finish)

iron, red, fire, blue = '#313343', '#a82d2d', '#ff5625', '#244068'
warm = [red, fire, sun]
cool = [blue, sea, mint]


def wave(colors, *p):
    plume(25, colors, *p)
    brush(8, colors[-1], *p)
    brush(2, ivory, *p)


def gu(x, y, s, soft=False, d=1):
    def pt(i, j):
        return x+d*s*(i+.21*j), y+s*(j-.21*i)

    def plate(c, *nodes, w=0):
        poly([pt(*v) for v in path(*nodes)], c, ink if w else None, w*s)

    def pen(w, c, *v):
        stroke([pt(*k) for k in path(*v)], w*s, c, .13)

    if soft:
        for i in [-1, 1]:
            p = [(52,-8),(30+45*i,-88,112+62*i,-56,91+59*i,-91)]
            pen(7, blue, *p)
            pen(4, mint, *p)
            bead(*pt(*p[-1][-2:]), 6*s)
        for i in range(9):
            a,b,r = -115+i*22, 32*sin(i*.67), 11+i*3.8
            pen(10, sea, (a,b), (a-5,b+r+20,a+18,b+r+4))
            for j,c in enumerate([blue,'#77b4c3','#ffedd7',ice]):
                oval(*pt(a+j*r*.05,b-j*r*.09),s*r*(1-j*.19),s*r*(1.1-j*.2),c)
            pen(3, mint, (a-r,b), (a-r,b+r,a,b+r))
        bead(*pt(65,-31),14*s)
        bead(*pt(89,-35),6*s)
        pen(3,blue,(62,-7),(77,1,85,-12))
        return
    for a,b in [(-70,96),(-8,127),(65,109)]:
        plate(iron,(a,12),(a+25,63),(a-55,b),(a-13,52),(a-34,17),w=5)
        pen(10,honey,(a-53,b),(a-26,57,a+20,58))
        pen(5,sun,(a+11,61),(a-23,72,a-54,b))
    for i in range(5):
        a,b = -148+i*47, 44+37*sin(i*.74)
        plate(iron,(a-14,-b),(a+64,-b,a+86,1),(a+49,b),(a-1,b-18),(a+13,0,a-14,-b),w=5)
        plate(red,(a-10,-b+3),(a+47,-b+6,a+76,-9),(a+35,14),(a+14,3))
        plate(fire,(a-10,-b),(a+51,-b+8),(a+66,-24),(a+13,-43))
        pen(11,sun,(a-12,-b),(a+30,-b,a+68,-31))
        pen(4,ivory,(a-11,-b),(a+33,-b+5,a+52,-48))
        pen(8,honey,(a+5,-26),(a+18,19,a+39,26))
        pen(5,'#8092a0',(a+10,44),(a+38,b-5,a+53,b-8))
    plate(ink,(41,-28),(111,-32,133,18),(122,49),(164,42,184,18),(168,90,55,66))
    plate(honey,(72,48),(149,72,181,23),(153,87,72,48))
    plate(red,(11,-67),(74,-73,107,-24),(157,-33,201,-96),(189,-27,140,16),(89,0,42,34),w=5)
    plate(honey,(15,-65),(92,-54,101,-12),(167,-34,198,-87),(166,-1,93,-3),(69,-36))
    pen(9,ivory,(96,-10),(163,-27,199,-91))
    pen(7,sun,(25,-60),(67,-54,92,-24))
    plate(sun,(64,29),(72,6,110,12),(86,32,64,29))
    star(*pt(83,18),8*s,ivory)
    glow(*pt(83,18),22*s,fire,.85)


def scene(i):
    colors = warm if i == 0 else cool
    canvas(342+i, [ink,iron,*colors], np.exp(-((X-243)/209)**2-((Y-180)/124)**2))
    for _ in range(13):
        b = u(-60,470)
        cloud_streak(u(10,45), rng.choice([iron,ink,colors[0]]), (-45,b), (235,b+u(-80,80),549,b-119))
    if not i:
        for y in (121,248,334):
            wave(warm,(-50,y+61),(65,y,94,y+16,333,y-97))
        gu(244,187,1)
        wave(warm,(273,339),(429,284,449,176,524,65))
        star(421,120,18)
    elif i == 1:
        for y in [76,176,268]:
            arrow(339,y,pi+(y-180)/254,.91)
        wave(cool,(-11,155),(242,-40,418,77,313,242))
        gu(195,204,.99,True)
        wave(cool,(15,373),(308,337,471,189,299,49))
        stream([(93,329),(314,319,395,157,303,90)],[(.3,6),(.46,11),(.53,4),(.75,8)])
        glow(336,173,49,mint)
        star(336,173,21)
    elif i == 2:
        wave(cool,(529,254),(284,392,60,209,177,76))
        wave(warm,(-20,155),(205,-32,493,122,317,297))
        gu(163,141,.65)
        gu(366,255,.81,True,-1)
        wave(warm,(145,206),(280,161,259,251,406,305))
        wave(cool,(356,193),(214,240,238,134,96,64))
        glow(251,191,36,ivory)
        star(251,191,17)
    else:
        for d in [-1,1]:
            def p(a,b): return 248+d*a,b
            v = [p(12,23),p(99,64),p(152,127),p(98,197),p(24,225),p(5,196),p(40,129),p(4,142),p(19,72)]
            poly(v,iron,ink,6)
            poly(v[:4],red)
            poly(v[2:5],ink)
            line(v[4:],honey,6)
            line(v[4:],ivory,2)
            line([v[6],p(74,111),p(71,95),p(117,72)],sun,2)
            wave(cool,p(124,400),(*p(28,299),*p(31,274),*p(0,203)))
            for _ in range(17):
                x,y = u(43,143),u(189,302)
                poly([p(x,y),p(x+u(4,25),y-9),p(x+5,y+9)],iron,honey,1)
        brush(13,mint,(186,394),(265,271,251,16))
        glow(248,205,51,ivory)
        gu(231,236,.25,True)
        star(249,205,25)
        return ImageOps.fit(finish(),(600,844))
    return finish()


def badge(i):
    art.im = Image.new('RGBA',(256,256))
    art.draw = ImageDraw.Draw(art.im)
    def cut(c,*pts): poly(path(*pts),c,ink,5)
    if i == 3:
        cut('#ffda8a',(23,19),(105,19),(105,109),(23,109))
        for y in (19,109):
            cut(red,(12,y-7),(116,y-7),(116,y+7),(12,y+7))
            line([(21,y),(106,y)],sun,5)
        oval(64,64,36,36,blue,ink,5)
    if i == 0:
        cut(red,(6,14),(60,25),(77,49),(119,10),(103,80),(55,118),(18,85))
        poly([(10,19),(55,29),(73,61),(116,18),(93,69),(50,85)],honey)
        poly([(35,37),(75,66),(104,42),(63,88)],ivory)
    elif i == 1:
        gu(63,77,.43,True)
    else:
        if i == 4:
            cut('#4c8786',(13,86),(29,30),(74,8),(109,25),(118,78),(67,118),(21,108))
            poly([(17,83),(33,32),(75,12),(103,28),(84,77),(29,103)],'#a0dbc1')
        if i == 2:
            cut(red,(9,53),(35,17),(85,8),(116,47),(99,95),(52,107),(21,89))
        k = .61 if i == 3 else 1
        cut(sun if i==4 else mint,*[(64+k*(x-64),64+k*(y-64)) for x,y in [(94,17),(26,69),(56,72),(31,116),(102,52),(68,50)]])
        star(62,62,16*k,ivory)
    return art.im.rotate(9,Image.Resampling.BICUBIC) if i == 3 else art.im


def save(folder, name, image):
    dest = art.OUT.parent / folder / (name+'.png')
    if dest.is_file():
        print('Keep existing:', name)
    else:
        with dest.open('xb') as f:
            image.save(f, 'PNG')
        print(name)


if __name__ == '__main__':
    for i, name in enumerate(['QiangGu', 'RuoGu', 'QiangRuoHuanWei', 'YiRuoShengQiang']):
        save('cards', name, scene(i))
    for i, name in enumerate(['RuleStrongPower', 'RuleWeakPower', 'UnderdogPower',
                              'RecipeYiRuoShengQiang', 'TribulationLedger']):
        im = badge(i)
        if i < 3:
            for suffix,size in [('',88),('_p',32)]:
                save('powers', name+suffix, im.resize((size,size),Image.Resampling.LANCZOS))
        else:
            im = im.resize((128,128),Image.Resampling.LANCZOS)
            save('relics', name, im)
            mask = Image.new('RGBA', im.size, 'white')
            mask.putalpha(im.getchannel('A'))
            save('relics/outline', name, mask)
