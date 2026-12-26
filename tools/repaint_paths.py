"""Prepare only by default. --pilot sends three edits; --all continues the reviewed set.
Uses the Zhiniu image-edit endpoint only. Supply ZHINIU_API_KEY or --interactive.
Artwork stays in obj until reviewed; no deployment or replacement of source files.
"""
import argparse
import contextlib
import base64
import getpass
import ipaddress
import socket
import hashlib
import io
import json
import os
from pathlib import Path
import re
import secrets
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request
from PIL import Image, ImageOps

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'assets/images/cards'
OUT = ROOT / 'obj/repaint'
MODEL = 'gpt-image-2.5-sunburst'
ENDPOINT = 'https://ai.apizn.com/v1/images/edits'
PILOT = ['GuYiGu', 'ChaYunGu', 'FengHuaGu']
STYLE = '''请对输入的原创草图进行彻底重绘，只输出一幅完整横向插画。保留蛊虫或法器的物种、标志性部位与主色，但放弃矢量图标般的几何对称、平面渐变、机械金线圆环和均匀星屑。目标是《杀戮尖塔2》卡牌插画的手绘暗奇幻气质，不复制任何现有卡图或角色。用有粗细变化的深色轮廓、夸张有趣的造型、硬朗的两三层明暗色块和少量干刷纹理；冷暖对撞，单一主光源，轮廓光只落在局部。近景主体约占画面三分之二，动态斜构图，简洁背景与主体明度拉开。让观众看清蛊虫正在施展效果的那一瞬。务必在缩至150像素宽时仍能一眼认出主体。主体关键部分避开左右各10%和底部15%。不要卡框、文字、数字、印章、UI、分镜、摄影质感、3D塑料材质或任何水印。'''
SCENES = {
 'GuYiGu':'一双不对称展开的骨翼从脊骨猛然撑开，近翼冲向镜头，骨节互相咬合，青绿鬼火从骨缝透出，疾风卷起碎叶。',
 'ChaYunGu':'琥珀色眼蛊忽然睁开，细瞳锁定一股蜿蜒如鱼的金运，周围浊紫色霉运被视线划开，避免画成徽章。',
 'FengHuaGu':'粉白花蛊被一阵青蓝急风托起，花瓣翻转变成挡住冲击的弧面，飞散的花瓣交代气流方向，保留花蕊层次，避免过曝。',
}

def plan():
    ids = subprocess.check_output([sys.executable, str(ROOT/'tools/verify_paths.py'), '--names'],text=True).strip().split(',')
    table = json.loads((ROOT/'localization/zhs/cards.json').read_text('utf-8-sig'))
    rows = {}
    for name in ids:
        key = 'GZR_KZB_CARD_' + re.sub(r'(?<!^)(?=[A-Z])','_',name).upper()
        title = table[key+'.title']
        effect = re.sub(r'\{[^}]+\}|\[/?gold\]|\d+','',table[key+'.description'])
        prompt = STYLE + '\n主题：' + title + '。' + SCENES.get(name,'') + '\n机制仅用来设计画面动势，禁止写字：' + effect
        digest=hashlib.sha256((SOURCE/(name+'.png')).read_bytes()).hexdigest()
        rows[name] = dict(title=title, prompt=prompt, sha256=digest)
    return rows

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self,*args): return None

def image_bytes(item):
    if item.get('b64_json'):
        return base64.b64decode(item['b64_json'], validate=True)
    url = item['url']
    parsed = urllib.parse.urlsplit(url)
    if parsed.scheme != 'https' or not parsed.hostname or parsed.username or parsed.port not in (None,443):
        raise ValueError('invalid download link')
    if not all(ipaddress.ip_address(info[4][0]).is_global for info in socket.getaddrinfo(parsed.hostname,443)):
        raise ValueError('invalid download host')
    # Separate request, never forward the API authorization header to a CDN.
    with urllib.request.build_opener(NoRedirect).open(url, timeout=90) as response:
        if response.headers.get_content_type() not in ('image/png','image/jpeg','image/webp','application/octet-stream'):
            raise ValueError('not an image')
        blob=response.read(32*1024*1024+1)
        if len(blob)>32*1024*1024: raise ValueError('image too large')
        return blob

def edit(name, row, model, endpoint, key):
    boundary = secrets.token_hex(20)
    data = bytearray()
    for field,value in [('model',model), ('prompt',row['prompt']), ('response_format','b64_json'), ('image',None)]:
        data.extend(f'--{boundary}\r\nContent-Disposition: form-data; name="{field}"'.encode())
        if value is None:
            data.extend(b'; filename="card.png"\r\nContent-Type: image/png\r\n\r\n')
            data.extend((SOURCE/(name+'.png')).read_bytes())
        else:
            data.extend(b'\r\n\r\n'+value.encode())
        data.extend(b'\r\n')
    data.extend(f'--{boundary}--\r\n'.encode())
    req = urllib.request.Request(endpoint, bytes(data), {'Authorization':'Bearer '+key,'Content-Type':'multipart/form-data; boundary='+boundary})
    with urllib.request.build_opener(NoRedirect).open(req, timeout=420) as response:
        return image_bytes(json.load(response)['data'][0])

def save_result(raw, path):
    with Image.open(io.BytesIO(raw)) as im:
        im.load()
        if im.width < 500 or im.height < 380 or im.width < im.height: raise ValueError('unexpected format')
        rgba=im.convert('RGBA')
        if rgba.getchannel('A').getextrema()[0]!=255: raise ValueError('unexpected transparency')
        card=ImageOps.fit(rgba,(500,380),method=Image.Resampling.LANCZOS)
        if card.convert('L').getextrema()[1]-card.convert('L').getextrema()[0]<40: raise ValueError('flat image')
        temp=path.with_suffix('.part')
        card.save(temp,format='PNG')
        temp.replace(path)

def batch_version(rows, model=MODEL):
    return hashlib.sha256((model+json.dumps(rows,sort_keys=True)).encode()).hexdigest()[:12]

def resume_plan(rows):
    # Installing approved pictures changes source hashes, not the identity of this batch.
    manifest=OUT/'plan.json'
    if not manifest.exists(): return rows
    saved_plan=json.loads(manifest.read_text('utf8'))
    # The original manifest was a bare card map. Its directory uses the old model's hash.
    previous_model=saved_plan.get('model', 'gpt-image-2')
    previous=saved_plan.get('cards', saved_plan)
    dest=OUT/batch_version(previous, previous_model)
    if not dest.is_dir(): return rows
    if previous_model != MODEL:
        sys.exit(f'旧批次使用 {previous_model}，当前模型为 {MODEL}。保留 {dest}，请核对后仅为尚需绘制的牌另建清单，勿重复付费。')
    if previous.keys()!=rows.keys(): sys.exit('卡牌名单已变，已停止。')
    for name,row in rows.items():
        saved=dest/(name+'.png')
        if saved.exists():
            with Image.open(saved) as im:
                im.load()
                if im.size!=(500,380) or im.mode!='RGBA': sys.exit(name+' 成图异常，已停止。')
            if hashlib.sha256(saved.read_bytes()).hexdigest()==row['sha256']:
                row['sha256']=previous[name]['sha256']
        if row!=previous[name]: sys.exit(name+' 原图或提示词已变，已停止以防重复计费。')
    return previous

@contextlib.contextmanager
def batch_lock():
    if os.name!='nt':
        yield
        return
    import msvcrt
    with (OUT/'running.lock').open('a+b') as lock:
        lock.seek(0)
        try: msvcrt.locking(lock.fileno(),msvcrt.LK_NBLCK,1)
        except OSError: sys.exit('已有重绘任务运行中，不重复启动。')
        yield

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    group=parser.add_mutually_exclusive_group()
    group.add_argument('--pilot',action='store_true')
    group.add_argument('--all',action='store_true')
    parser.add_argument('--interactive',action='store_true')
    args=parser.parse_args()
    OUT.mkdir(parents=True,exist_ok=True)
    with batch_lock(): run(args)

def run(args):
    print(f'生图模型：{MODEL}', flush=True)
    rows=resume_plan(plan())
    manifest=OUT/'plan.json'
    snapshot=dict(model=MODEL, cards=rows)
    if not manifest.exists() or json.loads(manifest.read_text('utf8'))!=snapshot:
        manifest.write_text(json.dumps(snapshot,ensure_ascii=False,indent=2),encoding='utf8')
    if not (args.pilot or args.all):
        print(len(rows),'inputs prepared; no requests made.');return
    version=batch_version(rows, MODEL)
    dest=OUT/version
    dest.mkdir(exist_ok=True)
    if args.all and not all((dest/(name+'.png')).is_file() for name in PILOT): sys.exit('Run --pilot and inspect results first.')
    completed={n for n in rows if (dest/(n+'.png')).exists()}
    todo=[n for n in (PILOT if args.pilot else rows) if n not in completed]
    count=sum(not (dest/(n+'.original')).exists() for n in todo)
    print(f'本批已完成 {len(completed)}/{len(rows)} 张，本次待处理 {len(todo)} 张（复用原图 {len(todo)-count} 张，需付费请求 {count} 张）。',flush=True)
    key=os.getenv('ZHINIU_API_KEY')
    if count and not key and args.interactive and sys.stdin.isatty():
        print('仅发送到 '+ENDPOINT+'，模型 '+MODEL+'。会产生费用。')
        key=getpass.getpass('请粘贴智纽生图专用令牌后按回车（输入不显示，不保存；直接回车取消）：').strip()
    if count and not key: sys.exit('未提供智纽令牌，未发送请求。')
    for index,name in enumerate(todo,1):
        path=dest/(name+'.png'); raw=dest/(name+'.original')
        if path.exists(): continue
        print(f'[{index}/{len(todo)}] 正在重绘：',rows[name]['title'],flush=True)
        try:
            if not raw.exists():
                temp=raw.with_suffix('.download')
                temp.write_bytes(edit(name,rows[name],MODEL,ENDPOINT,key))
                temp.replace(raw)
            save_result(raw.read_bytes(),path)
        except urllib.error.HTTPError as exc: sys.exit(f'{name}: HTTP {exc.code}，已停下，未自动重试。')
        except Exception as exc: sys.exit(f'{name}: {type(exc).__name__}，请核对智纽用量后再重试。')
    print('已完成，原卡面未改变。新图目录：',dest)
    if args.interactive and os.name=='nt': os.startfile(dest)

if __name__=='__main__': main()
