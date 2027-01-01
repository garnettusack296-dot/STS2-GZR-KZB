"""Gold-striped cicada wasp, a single scarlet ray and its returning wake."""
from rule_art import (X, Y, np, ink, sun, ivory, honey, star, path, brush, cloud_streak,
                      glow, oval, poly, canvas, finish, u, line)
from parity_art import save, wave, iron, fire


def paint():
    crimson = ['#630d3d', '#d11137', '#ff5145']
    canvas(781, [ink, '#252136', '#662041', '#bf2941', '#ff8953'],
           np.exp(-((X-252)/175)**2-((Y-174)/141)**2))
    for _ in range(12):
        y = u(12,540)
        cloud_streak(u(11,38), '#251c37', (-55,y),(128,y-37,369,y-109,539,y-254))
    wave(crimson,(-22,279),(7,2,388,60,495,211))
    for x,y in [(267,40),(155,36),(56,91)]:
        poly(path((229,190),(x-51,y+45,x,y),(x+81,y-3,271,159,241,185)), '#784358',ink,6)
        brush(16,'#c97465',(232,177),(x+43,y+51,x,y))
        brush(6,'#ffdeb0',(235,169),(x+37,y+12,x,y))
        brush(3,'#e7c4b3',(238,158),(x-6,y+29,x,y))
    for x in [164,206,245]:
        poly([(x,171),(x+24,184),(x,246),(x-52,284),(x-11,233)],iron,ink,5)
        line([(x+4,211),(x-5,236),(x-43,277)],fire,3)
    poly(path((283,187),(385,143,452,79,539,18),(401,158,338,192,266,205)),ivory,ink,8)
    for i in range(6):
        x,y = 105+i*38,212-i*8
        r = [28,45,60,65,60,39][i]
        oval(x,y,49,r,ink,ink,6)
        poly(path((x-33,y-r*.75),(x+15,y-r*1.43,x+50,y-r*.65,x+43,y-7),
                  (x+31,y+31,x+9,y+r),(x+33,y-16,x-33,y-r*.75)),honey,ink,3)
        brush(12,sun,(x-34,y-r*.68),(x+15,y-r*1.47,x+51,y-2,x+29,y+19))
        brush(5,ivory,(x-40,y-r*.59),(x-4,y-r,x+22,y-r*.6))
        brush(9,'#92263b',(x-21,y+r*.77),(x+15,y+r,x+25,y+17))
    for x,y,h in [(88,215,26),(122,206,41),(157,199,53),(197,191,60),(239,183,56),(276,172,41)]:
        poly(path((x-12,y-h),(x+12,y-h*.7,x+29,y+9,x+7,y+h),
                  (x+34,y+h*.53,x+29,y-h*.45,x+5,y-h-3)),honey,ink,2)
        brush(8,sun,(x-6,y-h),(x+16,y-h*.5,x+28,y+5,x+18,y+h*.49))
        brush(4,ivory,(x-5,y-h),(x+13,y-h*.71,x+18,y-6))
    oval(311,166,27,22,'#550520',ink,5)
    oval(314,164,18,13,'#fa1738')
    star(317,161,15,ivory)
    glow(316,161,29,'#fa1237')
    for i in [0,1,2]:
        brush(16,'#ed1132',(335,152),(341,176-i*12,546,18+54*i))
        brush(4,'#ffe4b7',(312,167),(365,153-i*12,535,25+54*i))
    wave(crimson,(528,109),(471,339,98,372,-41,228))
    wave(crimson,(540,189),(417,282,306,344,160,285))
    star(398,124,22,ivory)
    glow(396,127,53,'#f92133')
    return finish()


if __name__ == '__main__':
    save('cards','TouShengXianGu',paint())
