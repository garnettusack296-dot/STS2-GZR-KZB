"""Charged tuber and a fanged tail curling back on itself, at both HUD sizes."""
from pathlib import Path
from PIL import Image, ImageDraw

out = Path(__file__).resolve().parents[1] / 'assets/images/powers'
ink, gold, bone = '#160e24', '#ffcb57', '#fff6ce'
scale = 5

def draw(name):
    im = Image.new('RGBA', (88*scale, 88*scale))
    d = ImageDraw.Draw(im)
    def xy(*nums): return tuple(x*scale for x in nums)
    def oval(bounds, fill, edge=ink, width=3):
        d.ellipse(xy(*bounds), fill, edge, width*scale)
    def shape(points, color, edge=ink, width=3):
        d.polygon(xy(*points), color)
        if width: d.line(xy(*points, *points[:2]), edge, width*scale, joint='curve')
    if name == 'ThunderMinePower':
        shape([39,36,18,27,14,11,34,15,45,32,58,12,76,9,71,26,53,39], '#32b87d')
        shape([43,31,60,17,71,13,62,22], '#c3f86e', width=0)
        oval((7,26,81,82),'#aa3c27',width=5)
        oval((13,30,76,73),'#f48329','#602035',2)
        for x,y in [(24,44),(62,59),(20,56),(66,46)]: oval((x-3,y-3,x+3,y+3),'#80342a',width=0)
        shape([45,19,61,18,48,42,62,41,33,77,38,54,25,56], gold)
        shape([47,23,54,23,41,45,52,45,39,62,43,49,32,51], bone,width=0)
    else:
        for colour, width in [(ink,22),('#923fa3',14),('#e371a7',6)]:
            d.arc(xy(6,9,81,82),285,568,colour,width*scale)
        shape([13,56,6,57,5,33,19,16,43,14,40,31,26,42], '#c14d91')
        shape([11,27,25,15,44,14,37,22,20,30], '#ff906e', width=0)
        shape([18,27,30,23,25,32,20,33], gold, width=2)
        shape([30,32,41,28,31,47], bone,width=2)
        shape([11,51,38,45,47,50,20,62], '#f66b92')
        shape([25,47,31,37,34,46], bone,width=2)
        shape([53,17,64,4,63,22,79,20,64,31,72,44,56,37,45,49,46,34,36,28,49,25], gold)
        oval((49,22,61,34),bone,width=0)
    for n,suffix in [(88,''),(32,'_p')]:
        im.resize((n,n), Image.Resampling.LANCZOS).save(out / f'{name}{suffix}.png')

if __name__=='__main__':
    for model in ('ThunderMinePower','MutationBitePower'): draw(model)
