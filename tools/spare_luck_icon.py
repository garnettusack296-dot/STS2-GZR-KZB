"""Two linked cash coins on a vermilion cord, drawn for the two Luck charges."""
from math import cos, sin, pi
from pathlib import Path
from PIL import Image, ImageDraw


def draw_icon(size):
    k = 8
    result = Image.new('RGBA', (88*k, 88*k))
    pen = ImageDraw.Draw(result)
    ink, rim, gold, glint = '#261832', '#9e4826', '#f4ab39', '#fff1a8'

    def xy(*coords):
        return tuple(round(c*k) for c in coords)

    def rope(path, width, color):
        pen.line([xy(*p) for p in path], fill=color, width=width*k, joint='curve')

    def coin(x, y, r, tilt):
        def disk(cx, cy, a, color):
            pen.ellipse(xy(cx-a, cy-a, cx+a, cy+a), fill=color)

        def point(a, radius):
            return xy(x + cos(a+tilt)*radius, y + sin(a+tilt)*radius)

        disk(x, y+3, r+3, ink)
        disk(x, y+3, r, rim)
        disk(x, y, r+2, ink)
        disk(x, y, r, glint)
        disk(x, y+1.6, r-1.6, gold)
        disk(x, y, r-4, rim)
        disk(x, y+0.6, r-6, '#df8427')
        for i in range(4):
            a = i*pi/2
            pen.polygon([point(a-.24, r-6), point(a+.24, r-6), point(a+.16, r-10),
                         point(a, r-12), point(a-.16, r-10)], fill=glint)
        for radius, color in [(r*.49, glint), (r*.37, ink), (r*.23, '#3e4c55')]:
            pen.polygon([point(pi/4+i*pi/2, radius) for i in range(4)], fill=color)
        pen.arc(xy(x-r+1, y-r+1, x+r-1, y+r-1), 190, 277, fill='#fffeed', width=3*k)

    def glimmer(x, y, r):
        for t, color in [(r+3, ink), (r, glint)]:
            pen.polygon([xy(x+a*t, y+b*t) for a, b in
                         [(0, -1.2), (.24, -.24), (1, 0), (.24, .24), (0, 1.2),
                          (-.24, .24), (-1, 0), (-.24, -.24)]], fill=color)

    cord = [(14, 78), (18, 69), (29, 60), (47, 36), (56, 18), (65, 9), (75, 12), (77, 19), (73, 26), (62, 30)]
    for w, c in [(11, ink), (6, '#bb2338'), (2, '#ff875b')]:
        rope(cord, w, c)
    coin(51, 30, 21, .28)
    coin(30, 54, 23, -.27)
    for w, c in [(10, ink), (6, '#bf192e'), (2, '#ff9162')]:
        rope([(29, 55), (34, 52), (42, 47), (50, 38), (52, 30)], w, c)
    glimmer(68, 64, 11)
    glimmer(16, 18, 8)
    return result.resize((size, size), Image.Resampling.LANCZOS)


if __name__ == '__main__':
    folder = Path(__file__).resolve().parents[1] / 'assets/images/powers'
    for size, suffix in [(88, ''), (32, '_p')]:
        draw_icon(size).save(folder / f'SpareLuckPower{suffix}.png')
