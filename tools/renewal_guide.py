"""Player-facing v0.7 quick reference. Uses only shipped artwork and Windows fonts."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps

root = Path(__file__).resolve().parents[1]
art = root / 'assets/images'
W, H = 1680, 1220
paper = Image.new('RGB', (W, H), '#101820')
ink, muted, gold, leaf = '#fbf1da', '#b4c6ca', '#ffc778', '#97e3ac'
for x, name, shade in [(0, 'QiXiangJiuChong', '#21151e'), (W//2, 'TianYuanBaoHuangLian', '#0c2427')]:
    with Image.open(art/'cards'/f'{name}.png') as im:
        blur = ImageOps.fit(im.convert('RGB'), (W//2, H)).filter(ImageFilter.GaussianBlur(90))
        paper.paste(Image.blend(Image.new('RGB', blur.size, shade), blur, .13), (x, 0))
paper = paper.filter(ImageFilter.GaussianBlur(70))
d = ImageDraw.Draw(paper)


def text(x, y, value, size, color=ink, *, style='msyh.ttc', right=False, limit=None):
    font = ImageFont.truetype('C:/Windows/Fonts/' + style, size)
    box = d.textbbox((x, y), value, font=font, anchor='rm' if right else 'lm')
    assert box[0] > 0 and box[2] < W and (not limit or box[2] <= limit), (value, box)
    d.text((x, y), value, font=font, fill=color, anchor='rm' if right else 'lm')


def diamond(x, y, r, color):
    d.polygon(((x-r, y), (x, y-r), (x+r, y), (x, y+r)), fill=color)


text(62, 81, '食以养身，木以回春', 78, gold, style='STKAITI.TTF')
text(1615, 65, '蛊真人扩展包    /    v0.7.0', 32, right=True)
text(1615, 112, '新牌与连招    ·    一阶本命，未升级牌面', 24, muted, right=True)
d.line((62, 156, 1618, 156), '#91754e', 2)
diamond(840, 156, 9, gold)

cards = [
    ('ChiKu', '吃苦', '食道  /  普通攻击', gold, '保留，消耗。造成 11 点伤害。', '击杀进补：生命上限 +1。', '精英或首领战另加 1 力量。'),
    ('SanBuFangCaoGu', '三步芳草蛊', '木道  /  普通技能', leaf, '消耗。回复 3 点生命，回 1 费。', '获得 1 层回春。', '这一费当场返还，下回合还有余力。'),
    ('MuBenGu', '木本蛊', '木道  /  罕见能力', leaf, '获得 2 层木道道痕和 2 层回春。', '木道道痕能增强治疗。', '趁回春还在，用青藤蛊抽牌、挂虚弱。'),
]
for i, (name, title, rarity, tint, line1, line2, tip) in enumerate(cards):
    x = 60 + i * 530
    with Image.open(art/'cards'/f'{name}.png') as im:
        assert im.size == (500, 380)
        paper.paste(im, (x, 194))
    d.rectangle((x, 194, x+499, 573), outline='#aa9165', width=2)
    d.line((x, 574, x+499, 574), tint, 3)
    text(x, 626, title, 47, tint, style='STKAITI.TTF')
    text(x+498, 628, rarity+'  ·  1 费', 22, muted, right=True)
    text(x+2, 686, line1, 27, limit=x+500)
    text(x+2, 732, line2, 27, limit=x+500)
    text(x+2, 777, tip, 25, muted, limit=x+500)

paths = [
    (60, 'relics/ShiDaoDiYun.png', gold, '食道  ·  看准最后一击',
     '七香酒虫  →  吃苦', '无其他加成时，能收掉 16 血的无格挡敌人。',
     '每战只进补一次，随从不算。想养敏捷，换吃亏或吃鸡。',
     '力量和敏捷从下场起生效，各最多 3 点，持续到本局结束。'),
    (860, 'powers/HuiChunPower.png', leaf, '木道  ·  给下回合留一手',
     '三步芳草蛊  →  木本蛊  →  花苞蛊', '三费起手，接下来四回合的能量依次为 5、4、4、3。',
     '每回合开始消耗 1 层回春，回 1 费、治疗 2 点。',
     '叠层延长时间，满血照常回费。花苞蛊的能量另算。'),
]
for x, icon, tint, heading, combo, line1, line2, line3 in paths:
    d.line((x, 836, x+758, 836), '#627075', 2)
    with Image.open(art/icon) as emblem:
        emblem = emblem.resize((76, 76), Image.Resampling.LANCZOS)
        paper.paste(emblem, (x+2, 858), emblem)
    text(x+96, 896, heading, 41, tint, style='STKAITI.TTF')
    text(x+2, 970, combo, 31, style='msyhbd.ttc', limit=x+758)
    for i, value in enumerate([line1, line2, line3]):
        text(x+2, 1026+i*42, value, 25, ink if not i else muted, limit=x+758)

d.line((60, 1156, 1620, 1156), '#91754e', 1)
text(62, 1186, '开局选道    /    模组设置  →  蛊真人扩展包  →  共鸣流派', 24, gold)
text(1618, 1186, '击杀看底蕴，续航看回春', 24, muted, right=True)
paper.save(root/'食木双修.jpg', quality=94, subsampling=0)
