"""Draw the two small HUD marks from geometry. No game textures are needed."""
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[1] / 'assets/images/powers'
S = 6
INK, EDGE, LIGHT = '#22152a', '#edac4e', '#fff3bd'


def icon(name):
    image = Image.new('RGBA', (88 * S, 88 * S))
    draw = ImageDraw.Draw(image)

    def shape(points, fill, border=INK, width=3):
        pts = [(x * S, y * S) for x, y in points]
        draw.polygon(pts, fill)
        if width:
            draw.line(pts + pts[:1], border, width=width * S, joint='curve')

    def ring(r, color, edge, width):
        draw.ellipse(tuple(n * S for n in (44-r, 44-r, 44+r, 44+r)), color, edge, width * S)

    if name == 'CourtWardPower':
        # Three gates, with a split turquoise shield and gold upturned eaves.
        shape([(8,21),(42,6),(79,21),(72,58),(44,83),(14,58)], EDGE)
        shape([(15,25),(43,12),(72,25),(65,55),(44,75),(21,55)], '#10374a', width=2)
        shape([(44,17),(68,26),(61,53),(44,69)], '#14747a', width=0)
        for y, w in [(25,39),(39,32),(53,24)]:
            roof=[(44-w,y-3),(44-w+10,y),(44,y-12),(34+w,y),(44+w,y-3),
                  (38+w,y+8),(44,y+2),(50-w,y+8)]
            shape(roof, '#ffcb67')
            draw.line([(x*S,y1*S) for x,y1 in roof[:5]], LIGHT, width=2*S)
        shape([(44,51),(51,59),(44,70),(37,59)], '#a8ffe7', width=2)
    else:
        ring(39, '#a63639', INK, 4)
        ring(33, '#451932', EDGE, 3)
        for x in (10,78):
            shape([(x,33),(x+7,44),(x,55),(x-7,44)], LIGHT, width=2)
        shape([(20,13),(68,13),(60,34),(50,44),(60,54),(68,75),(20,75),(28,54),(38,44),(28,34)], '#f87444')
        shape([(28,20),(60,20),(44,44)], '#ffe086', width=0)
        shape([(44,44),(58,68),(30,68)], '#fff3bd', width=0)
        for y in (14,74):
            shape([(17,y-4),(71,y-4),(66,y+4),(22,y+4)], EDGE, width=2)
        shape([(44,31),(49,42),(60,44),(49,47),(44,59),(39,47),(28,44),(39,42)], '#fffbe4', '#a33d27', 1)

    for size, suffix in [(88,''),(32,'_p')]:
        image.resize((size,size), Image.Resampling.LANCZOS).save(OUT / f'{name}{suffix}.png')


if __name__ == '__main__':
    for power in ('CourtWardPower', 'FateClockPower'):
        icon(power)
