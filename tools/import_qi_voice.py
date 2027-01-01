"""Import a user-supplied local clip. Does not download or package audio."""
from pathlib import Path
import json
import os
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET


def local(value):
    value = value.strip().strip('"')
    if not value or '://' in value or value.startswith(('\\\\', '//')):
        raise ValueError('请拖入本机的视频或音频文件，不接受网址。')
    src = Path(value).resolve(strict=True)
    if not src.is_file() or src.suffix.lower() not in {'.mp4', '.mkv', '.mov', '.webm', '.flv', '.wav', '.mp3', '.m4a', '.flac', '.ogg', '.aac'}:
        raise ValueError('请选择带音轨的本机视频或音频。')
    return src


def convert(src, folder):
    dest = folder / 'TwoMillionQi.mp3'
    if dest.exists():
        raise FileExistsError(f'已有彩蛋音频，未覆盖。要换音频请先将它另存：{dest}')
    folder.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=folder) as tmp:
        clip = Path(tmp) / dest.name
        subprocess.run(['ffmpeg', '-nostdin', '-v', 'error', '-protocol_whitelist', 'file', '-i', str(src),
                        '-map', '0:a:0', '-vn', '-map_metadata', '-1', '-map_chapters', '-1',
                        '-ac', '2', '-ar', '44100', '-c:a', 'libmp3lame', '-b:a', '192k', str(clip)],
                       check=True, timeout=90)
        if not 64 <= clip.stat().st_size <= 8 * 1024 * 1024:
            raise ValueError('音轨为空或超过 8 MB，未安装。')
        info = subprocess.check_output(['ffprobe', '-v', 'error', '-protocol_whitelist', 'file',
                                        '-show_entries', 'format=duration', '-of', 'json', str(clip)], timeout=15)
        seconds = float(json.loads(info)['format']['duration'])
        if not seconds > 0:
            raise ValueError('音轨没有有效时长。')
        # The temporary directory and destination share a volume; never replace an existing clip.
        os.link(clip, dest)
    return dest, seconds


def main():
    arg = sys.argv[1] if len(sys.argv) > 1 else ''
    src = local(arg or input('请把本机原视频或音频拖到此处并按回车：'))
    project = Path(__file__).resolve().parents[1] / 'GZR_KZB.csproj'
    game = ET.parse(project).findtext('./PropertyGroup/Sts2Dir')
    if not game:
        raise ValueError('无法定位游戏安装目录。')
    mod = Path(game) / 'mods' / 'GZR_KZB'
    if not (mod / 'GZR_KZB.dll').is_file():
        raise ValueError('未找到已安装的蛊真人扩展包。')
    dest, seconds = convert(src, mod / 'voices')
    print(f'已安装整段音轨（{seconds:.1f} 秒）。下次获得「两百万气道道痕」时播放一次。\n{dest}')


if __name__ == '__main__':
    try:
        main()
    except (OSError, ValueError, KeyError, subprocess.SubprocessError, ET.ParseError) as e:
        print('未能导入气道彩蛋：', e, file=sys.stderr)
        sys.exit(1)
