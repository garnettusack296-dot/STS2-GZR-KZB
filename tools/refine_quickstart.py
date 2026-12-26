"""One-page guide composed from the expansion's local, original cards (Windows)."""
from pathlib import Path
from functools import lru_cache

import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageOps


ROOT = Path(__file__).resolve().parents[1]
CARDS = ROOT / 'assets' / 'images' / 'cards'
W, H = 1680, 1320
PAPER, INK, SOFT, GOLD = '#efe3c9', '#152a2b', '#b6c9c3', '#ffd38b'
JADE, RED = '#8ce9cc', '#ffab70'


@lru_cache(None)
def font(size, kind='body'):
    family = {'display': 'STXINGKA.TTF', 'kai': 'STKAITI.TTF',
              'body': 'msyh.ttc', 'bold': 'msyhbd.ttc'}
    return ImageFont.truetype(str(Path('C:/Windows/Fonts') / family[kind]), size)


def card(name, w, h):
    with Image.open(CARDS / (name + '.png')) as source:
        return ImageOps.fit(source.convert('RGB'), (w, h), method=Image.Resampling.LANCZOS)


def paint():
    rng = np.random.default_rng(130)
    y, x = np.ogrid[:H, :W]
    grain = rng.normal(0, 2.9, (H, W)) + 6*np.sin(x/328 + y/535)
    page = Image.fromarray(np.clip(np.array([16, 33, 34]) + grain[..., None], 0, 255).astype('uint8'))
    d = ImageDraw.Draw(page)

    def txt(pos, value, size, color=PAPER, kind='body', align='lm', right=W-28):
        face = font(size, kind)
        box = d.textbbox(pos, value, font=face, anchor=align)
        assert box[0] >= 0 and box[2] <= right and box[3] < H, (value, box)
        d.text(pos, value, font=face, fill=color, anchor=align)

    def rule(x, y, w, color):
        d.line((x, y, x+w, y), color, 2)
        for cx in (x, x+w):
            d.polygon([(cx-5,y),(cx,y+5),(cx+5,y),(cx,y-5)],color)

    def plate(rect, fill, border, w=2, corner=14):
        x, y, r, b = rect
        z = corner
        points = [(x+z,y),(r-z,y),(r,y+z),(r,b-z),(r-z,b),(x+z,b),(x,b-z),(x,y+z)]
        d.polygon(points,fill)
        d.line(points + [points[0]],border,w)

    def feather(name, left, top, w, h, fade=0.25):
        k = np.clip(np.linspace(0,1,w)/fade, 0, 1)
        mask = Image.fromarray(np.broadcast_to((k*255).astype('uint8'),(h,w)).copy())
        page.paste(card(name,w,h),(left,top),mask)

    feather('ShengLianGu', 925, 0, 755, 388, .38)
    # Header: keep the title, the vital's instruction and the single rule together.
    d.rectangle((62, 48, 121, 160), '#983e22', '#ecb672', 3)
    d.rectangle((69, 55, 114, 153), None, '#edbb78', 1)
    for i, s in enumerate('炼道'): txt((92, 80+47*i),s,40,'#ffe7bd','kai','mm')
    txt((148,104),'第一炉怎么打',105,GOLD,'display')
    txt((64, 217),'一转起手，先打升炼蛊。',42,PAPER,'bold')
    txt((65, 285),'花 1 费打 7，得 1 层炼道道痕，炉里已有 2 火。',32,SOFT)
    txt((65, 342),'再手打第一张基础牌，凑满 3 火，自动炼成一张 0 费牌。',30,SOFT)
    rule(65,389,1550,'#a09269')

    for n, (hue, bg, image, need, combo, result, formula, total, hint) in enumerate([
        (RED,'#332425','ChiRenToken','想抢伤害','接月光蛊','赤刃','本命 7  +  月光 6  +  赤刃 9','2 费  ·  打 22','用攻击添最后一火，拿到赤刃后再点一次。'),
        (JADE,'#153835','YuYiToken','要扛重击','接玉皮蛊','玉衣','本命打 7，玉皮挡 5  +  玉衣挡 8','2 费  ·  打 7  挡 13','用技能添最后一火，拿到玉衣后再点一次。')]):
        left = 62 + n*794
        plate((left,431,left+760,879),bg,'#ae7852' if not n else '#478f7d')
        img = card(image, 326, 231)
        page.paste(img,(left+403,459))
        d.rectangle((left+402,458,left+729,690),outline=hue,width=2)
        txt((left+33,486),need,29,hue,'bold')
        txt((left+30,553),combo,51,PAPER,'kai')
        d.line((left+37,625,left+101,625),hue,3)
        d.polygon([(left+100,617),(left+116,625),(left+100,633)],hue)
        txt((left+137,622),result,56,hue,'display')
        txt((left+33,725),formula,29,'#ddcfb6',right=left+733)
        txt((left+33,783),total,43,hue,'bold',right=left+735)
        txt((left+33,841),hint,27,'#eee3d0',right=left+735)

    # The lower strip is deliberately light, separating camp costs from combat.
    strip = np.clip(np.array([237,222,187]) + grain[924:1208,:,None], 0, 255).astype('uint8')
    page.paste(Image.fromarray(strip), (0,924))
    txt((60,980),'第一次篝火',56,INK,'display')
    txt((64,1053),'单人选「升炼」，先看成品再确认。',30,INK,'bold',right=740)
    txt((64,1109),'只换 1 张主材，辅材保留。',29,INK)
    txt((64,1158),'成功占 1 次篝火行动，取消不花次数。',29,INK)
    d.line((694,955,694,1177),'#a59169',2)
    for n,(pic,name,aux,bonus) in enumerate([('YueMangGu','月芒蛊','小光蛊','1 费打 14'),('YueNiShang','月霓裳','玉皮蛊','1 费挡 8，再打 7')]):
        top = 949 + 122*n
        page.paste(card(pic,146,106),(736,top))
        d.rectangle((735,top-1,882,top+106),outline='#7f6a4b',width=2)
        txt((912,top+28),'主材月光蛊  /  有'+aux,27,'#514530')
        txt((910,top+78),name,44,INK,'kai')
        txt((1116,top+77),bonus,32,'#71391f','bold')
    txt((62,1250),'小光蛊也是技能。想出赤刃，别让它先凑满炉火。',29,GOLD,'bold')
    txt((62,1292),'仅算初始牌和本命加成，不计其他增减伤、能量与敌方格挡。',23,SOFT)
    txt((1618,1266),'蛊真人扩展包    /    v0.13.0',28,SOFT,'body','rm')
    return page


if __name__ == '__main__':
    target = ROOT / 'docs' / '炼道第一炉.png'
    paint().save(target, optimize=True)
    print(target)
