"""Local-only Rank 9 voice importer. No URL input, third-party assets or network requests."""
from pathlib import Path
import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
NAME = 'WuJiMoZun.ogg'
# Caption boundaries measured on BV151XBY3Eop, not verified audio edit points.
START, END = 8.95, 27.25


def media(command, *args):
    binary = shutil.which(command)
    if not binary:
        raise ValueError('需要安装 FFmpeg（含 ffprobe）。')
    result = subprocess.run([binary, '-v', 'error', *map(str, args)], stdin=subprocess.DEVNULL,
                            capture_output=True, timeout=60, creationflags=subprocess.CREATE_NO_WINDOW)
    if result.returncode:
        raise ValueError('无法读取或转换音频：' + result.stderr.decode('utf8', 'replace')[:230])
    return result.stdout


def duration(source):
    if not source.is_file():
        raise ValueError('请选择本机的视频或音频文件。')
    result = json.loads(media('ffprobe', '-protocol_whitelist', 'file', '-select_streams', 'a:0',
                              '-show_entries', 'stream=codec_name:format=duration', '-of', 'json', source))
    if not result.get('streams'):
        raise ValueError('该文件没有音轨，请选择带声音的本地文件。')
    length = float(result.get('format', {}).get('duration', '0'))
    if not math.isfinite(length) or length <= 0:
        raise ValueError('无法确定原音频的时长。')
    return length


def bounds(length):
    if 67 <= length <= 70:
        return START, END
    if length <= 60:
        return 0, length
    raise ValueError('请选择约 69 秒的原片，或不超过 60 秒的已剪录音。')


def render(source, start, end, folder):
    length = duration(source)
    span = end - start
    if not (0 <= start < end <= length + .005 and .4 <= span <= 60):
        raise ValueError(f'请在 0 到 {length:.2f} 秒内选取 0.4 至 60 秒的片段。')
    clip = folder / NAME
    listen = folder / 'preview.wav'
    filters = (f'atrim=start={start}:end={end},asetpts=PTS-STARTPTS,'
               f'loudnorm=I=-18:TP=-2:LRA=9,aresample=48000,afade=t=in:d=0.04,'
               f'afade=t=out:st={span-.22:.3f}:d=0.22')
    media('ffmpeg', '-nostdin', '-n', '-protocol_whitelist', 'file', '-i', source, '-map', '0:a:0',
          '-map_metadata', '-1', '-vn', '-af', filters, '-ac', 1, '-c:a', 'libvorbis', '-q:a', 6, clip)
    if abs(duration(clip) - span) > .1 or clip.stat().st_size > 8 * 1024**2:
        raise ValueError('实际音频长度或文件大小异常，未安装。')
    media('ffmpeg', '-nostdin', '-n', '-protocol_whitelist', 'file', '-i', clip, '-c:a', 'pcm_s16le', listen)
    return clip, listen


def destination():
    game = ET.parse(ROOT / 'GZR_KZB.csproj').findtext('.//Sts2Dir')
    mod = Path(game) / 'mods' / 'GZR_KZB'
    if not (mod / 'GZR_KZB.dll').is_file():
        raise ValueError('找不到本机扩展包，请先部署扩展。')
    return mod / 'voices' / NAME


def install(clip, dest):
    if dest.name != NAME or dest.parent.name != 'voices' or dest.parent.parent.name != 'GZR_KZB':
        raise ValueError('目标不是本地扩展的专用语音位置。')
    if dest.parent.is_symlink() or dest.parent.is_junction() or dest.is_symlink():
        raise ValueError('语音目录或文件是链接，未安装。')
    dest.parent.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=dest.parent) as temp:
        staged = Path(temp) / NAME
        shutil.copyfile(clip, staged)
        if dest.is_file():
            with tempfile.NamedTemporaryFile(dir=dest.parent, prefix='previous-', suffix='.ogg', delete=False) as backup:
                backup.write(dest.read_bytes())
        os.replace(staged, dest)


def main():
    import tkinter as tk
    from tkinter import filedialog, messagebox, ttk
    import winsound
    app = tk.Tk()
    app.title('律道九转 · 无极定场诗')
    app.withdraw()
    src = (sys.argv[1] if len(sys.argv) > 1 else '') or filedialog.askopenfilename(
        title='请选择你有权使用的本地视频或录音', filetypes=[('影音文件','*.mp4 *.mkv *.mov *.flv *.webm *.ogg *.mp3 *.m4a *.flac *.wav *.aac'), ('全部文件','*.*')])
    if not src:
        return
    source = Path(src).resolve(strict=True)
    target = destination()
    length = duration(source)
    begin, finish = bounds(length)
    panel = ttk.Frame(app, padding=22)
    panel.grid()
    ttk.Label(panel, text='律道九转 · 无极定场诗', font=('Microsoft YaHei UI',15,'bold')).grid(columnspan=4, sticky='w')
    ttk.Label(panel, text=f'{source.name}  ·  {length:.2f} 秒', wraplength=440).grid(columnspan=4, sticky='w', pady=(10,14))
    start, end = tk.StringVar(value=f'{begin:.2f}'), tk.StringVar(value=f'{finish:.2f}')
    for col, label, var in [(0,'起点（秒）',start), (2,'终点（秒）',end)]:
        ttk.Label(panel, text=label).grid(row=2, column=col, sticky='w')
        ttk.Entry(panel, textvariable=var, width=10).grid(row=2, column=col+1, padx=(0,12), sticky='w')
    hint = '已按字幕预选原片中的四句。' if length > 60 else '已选用整段本地录音。'
    ttk.Label(panel, wraplength=430, text=hint+'请试听首尾，可微调时间。剪辑会保留原音轨中的背景声。仅在本机使用，不上传。').grid(columnspan=4, sticky='w', pady=16)
    def stop():
        winsound.PlaySound(None, 0)
    with tempfile.TemporaryDirectory() as folder:
        last = None
        def preview():
            nonlocal last
            confirm.state(['disabled'])
            try:
                stop()
                app.config(cursor='watch')
                app.update_idletasks()
                interval = (float(start.get()), float(end.get()))
                if not last or interval != last[0]:
                    work = Path(tempfile.mkdtemp(dir=folder))
                    last = (interval, *render(source, *interval, work))
                winsound.PlaySound(str(last[2]), winsound.SND_FILENAME | winsound.SND_ASYNC | winsound.SND_NODEFAULT)
                confirm.state(['!disabled'])
            except (ValueError, OSError, RuntimeError, subprocess.TimeoutExpired) as e:
                messagebox.showerror('试听失败', str(e))
            finally:
                app.config(cursor='')
        def save():
            stop()
            try:
                if not last or last[0] != (float(start.get()), float(end.get())):
                    raise ValueError('时间已变动，请重新试听。')
                if target.exists() and not messagebox.askyesno('已有录音', '备份旧录音并替换为本次试听的片段？'):
                    return
                install(last[1], target)
                messagebox.showinfo('已安装', '下次以律道本命升至九转时会自动播放。请保持「九转自动念诗」开启。')
                app.destroy()
            except (ValueError, OSError) as e:
                messagebox.showerror('未安装', str(e))
        ttk.Button(panel, text='剪辑并试听', command=preview).grid(row=4, column=0, sticky='w')
        ttk.Button(panel, text='停止', command=stop).grid(row=4, column=1)
        confirm = ttk.Button(panel, text='安装试听片段', command=save)
        confirm.grid(row=4, column=2, columnspan=2, sticky='e')
        confirm.state(['disabled'])
        for var in (start, end):
            var.trace_add('write', lambda *_: confirm.state(['disabled']))
        app.deiconify()
        try:
            app.mainloop()
        finally:
            stop()


if __name__ == '__main__':
    try:
        main()
    except (OSError, ValueError, subprocess.TimeoutExpired, ET.ParseError) as exc:
        from tkinter import messagebox
        messagebox.showerror('无法导入无极定场诗', str(exc))
