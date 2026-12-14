"""Generate a printable Chinese recipe index from the shipped cards and relics."""
import json
import re
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont,ImageOps

root=Path(__file__).resolve().parents[1]
assets=root/'assets/images'
def table(n):return json.loads((root/'localization/zhs'/(n+'.json')).read_text('utf-8-sig'))
cards,relics=table('cards'),table('relics')
def title(n,kind='CARD'):
    if n=='ShaGu':return '杀蛊（本体）'
    stem=re.sub(r'(?<!^)(?=[A-Z])','_',n).upper()
    return (cards if kind=='CARD' else relics)[f'GZR_KZB_{kind}_{stem}.title']

paths='杀道 风道 偷道 食道 炼道（蛊虫组） 金道 运道 律道 木道 土道 骨道 光道'.split()
vitals='ShaGu FengRenGu QieXiGu QiXiangJiuChong XiWangGu DianJinGu HongYunGu GongPingGu TianYuanBaoHuangLian DiLiGu GuRouTuanYuanGu GuangYuanGu'.split()
items='ShaYiNingZhu DaTongFengXu DaoTianMianJu HuaJiuHu LianGuDing JinYuDianWa ZhuYunGuoPian GuiJuTaYin BaoLianZi ShiRenXin BaiGuShanJian BaiTianSuiPian'.split()
recipes=re.findall(r': PathRecipe<(\w+), (\w+), (\w+)>',(root/'src/Recipes/PathRecipes.cs').read_text('utf8'))
canvas=Image.new('RGB',(1800,1730),'#101920');d=ImageDraw.Draw(canvas)
gold='#efc789';white='#f5eee1';muted='#a4c2c4'
def text(x,y,t,size,color=white,font='msyh.ttc'):
    d.text((x,y),t,fill=color,font=ImageFont.truetype('C:/Windows/Fonts/'+font,size),anchor='lm')
version=json.loads((root/'GZR_KZB.json').read_text('utf-8-sig'))['version']
text(46,67,'十二真传',77,gold,'STKAITI.TTF');text(408,76,'蛊真人扩展包    /    v'+version,28)
text(1082,50,'先得蛊方，再到篝火合炼',32,gold)
text(1082,104,'任选一种主材  ＋  另一张已升级的同组常规牌',26)
d.line((46,148,1755,148),fill=gold,width=2)
for i,(path,vital,item,(move,a,b)) in enumerate(zip(paths,vitals,items,recipes,strict=True)):
    x=44+(i%3)*577;y=178+(i//3)*363
    d.rounded_rectangle((x,y,x+555,y+343),radius=16,fill='#1b2a33',outline='#3d5056',width=2)
    img=Image.open(assets/'cards'/(move+'.png'));canvas.paste(ImageOps.fit(img,(193,271)),(x+15,y+16))
    text(x+226,y+43,path,26,muted);text(x+225,y+98,title(move),44,gold,'STKAITI.TTF')
    text(x+227,y+158,'本命',21,muted);text(x+300,y+158,title(vital),26)
    text(x+227,y+224,'遗物',21,muted);text(x+300,y+224,title(item,'RELIC'),23)
    icon=Image.open(assets/'relics'/(item+'.png')).resize((82,82),Image.Resampling.LANCZOS)
    canvas.paste(icon,(x+461,y+185),icon)
    text(x+16,y+313,'主材',21,muted);text(x+96,y+313,title(a)+'  /  '+title(b),23)
text(47,1668,'单人选道：模组设置 → 蛊真人扩展包 → 共鸣流派',26,gold)
text(962,1668,'辅材不含本命、蛊屋和杀招。材料是游戏配方，并非原文。',23,muted)
canvas.save(root/'十二真传.jpg',quality=93,subsampling=0)
