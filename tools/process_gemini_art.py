"""
Process Gemini Nano Banana 3 transparent PNGs into game-ready GZR_KZB assets:
- Relics: 128x128 RGBA PNG -> my-mod/assets/images/relics/{Name}.png
- Powers: 88x88 (*_p.png) & 32x32 (*.png) RGBA PNG -> my-mod/assets/images/powers/
Also builds a dark-background preview sheet to verify transparency & crispness.
"""
from __future__ import annotations

from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
RELIC_DIR = ROOT / "assets" / "images" / "relics"
POWER_DIR = ROOT / "assets" / "images" / "powers"
PREVIEW_PATH = ROOT / "tools" / "preview_processed_art.png"

RELIC_SOURCES = {
    "KuangManXuePi": ("狂蛮血皮残片", r"C:\Users\33263\.dsh\attachments\v1\objects\c8\c851138fe4d677a16df95a88c2cca84706410735bcaf758d9c15a85b9a0a0e80"),
    "ShouPiGu": ("兽皮蛊", r"C:\Users\33263\.dsh\attachments\v1\objects\f7\f7516b5d75cc364a951e3299001c2cef1a9f6c7b8035bf7fe7fbcac4103e7bf6"),
}

POWER_SOURCES = {
    "HuangNiaoFormPower": ("黄鸟之势", r"C:\Users\33263\.dsh\attachments\v1\objects\02\022f678fc24d1e62a1921efe989b4aa0eb4815e8df8ae0351f4f9878b4be2531"),
    "LvYuFormPower": ("绿鱼内息", r"C:\Users\33263\.dsh\attachments\v1\objects\ea\ea6cfbcaba3cd5761d95c163466063a11b51663def8b2e0d5e31d5a7b7613a5a"),
    "LanBaoFormPower": ("蓝豹之势", r"C:\Users\33263\.dsh\attachments\v1\objects\4d\4ddac75ebfd544ccf557fdf131cedf28a23b5facd97d6dac3dbf717b2dc6512c"),
    "ZiYouCanQueFormPower": ("血战披风", r"C:\Users\33263\.dsh\attachments\v1\objects\e4\e4043249acf8da89973947dfe37d8a1118886cdba18d4330b4c59ac8e1903c83"),
    "JianJiaoFormPower": ("上古剑蛟", r"C:\Users\33263\.dsh\attachments\v1\objects\82\8273312037b788a240c57671ada5376e5dab22085448f27393a08c13fa3005a0"),
    "BuGuaGuiFormPower": ("卜卦龟形态", r"C:\Users\33263\.dsh\attachments\v1\objects\a3\a36bea07a85b5ae154e1a932af7798184a6380297b0db0ccb900ab96fa3bb7ae"),
}


def fit_square_rgba(src_path: str, target_size: int, fill_ratio: float = 0.88) -> Image.Image:
    im = Image.open(src_path).convert("RGBA")
    alpha = im.getchannel("A")
    # Use a small threshold so faint stray pixels don't skew bounding box
    mask = alpha.point(lambda p: 255 if p > 12 else 0)
    bbox = mask.getbbox()
    if bbox:
        cropped = im.crop(bbox)
    else:
        cropped = im

    w, h = cropped.size
    max_inner = max(1, int(round(target_size * fill_ratio)))
    scale = min(max_inner / w, max_inner / h)
    nw = max(1, int(round(w * scale)))
    nh = max(1, int(round(h * scale)))
    resized = cropped.resize((nw, nh), Image.Resampling.LANCZOS)

    canvas = Image.new("RGBA", (target_size, target_size), (0, 0, 0, 0))
    canvas.alpha_composite(resized, ((target_size - nw) // 2, (target_size - nh) // 2))
    return canvas


def main() -> None:
    RELIC_DIR.mkdir(parents=True, exist_ok=True)
    POWER_DIR.mkdir(parents=True, exist_ok=True)

    preview_items: list[tuple[str, Image.Image, str]] = []

    for key, (label, path) in RELIC_SOURCES.items():
        raw = Image.open(path)
        a_ext = raw.getchannel("A").getextrema() if "A" in raw.getbands() else (255, 255)
        print(f"[Relic] {key}: mode={raw.mode}, size={raw.size}, alpha={a_ext}")
        out_128 = fit_square_rgba(path, 128, fill_ratio=0.90)
        out_path = RELIC_DIR / f"{key}.png"
        out_128.save(out_path, "PNG")
        preview_items.append((label, out_128, "128×128"))

    for key, (label, path) in POWER_SOURCES.items():
        raw = Image.open(path)
        a_ext = raw.getchannel("A").getextrema() if "A" in raw.getbands() else (255, 255)
        print(f"[Power] {key}: mode={raw.mode}, size={raw.size}, alpha={a_ext}")
        out_88 = fit_square_rgba(path, 88, fill_ratio=0.92)
        out_32 = fit_square_rgba(path, 32, fill_ratio=0.94)
        out_88.save(POWER_DIR / f"{key}_p.png", "PNG")
        out_32.save(POWER_DIR / f"{key}.png", "PNG")
        preview_items.append((label, out_88, "88×88 + 32×32"))

    # Build 4x2 dark preview sheet
    cols, rows = 4, 2
    cell_w, cell_h = 200, 196
    sheet = Image.new("RGBA", (cols * cell_w + 40, rows * cell_h + 40), (24, 28, 36, 255))
    sd = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 17)
        font_sm = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 13)
    except Exception:
        font = ImageFont.load_default()
        font_sm = font

    for idx, (label, im, tag) in enumerate(preview_items):
        r, c = divmod(idx, cols)
        x0 = 20 + c * cell_w
        y0 = 20 + r * cell_h
        sd.rounded_rectangle(
            (x0 + 8, y0 + 8, x0 + cell_w - 8, y0 + cell_h - 8),
            radius=14,
            fill=(36, 42, 54, 255),
            outline=(70, 82, 102, 255),
            width=2,
        )
        sheet.alpha_composite(im, (x0 + (cell_w - im.width) // 2, y0 + 18 + (128 - im.height) // 2))
        tw = sd.textbbox((0, 0), label, font=font)[2]
        sd.text((x0 + (cell_w - tw) // 2, y0 + 146), label, fill=(238, 242, 248, 255), font=font)
        sw = sd.textbbox((0, 0), tag, font=font_sm)[2]
        sd.text((x0 + (cell_w - sw) // 2, y0 + 168), tag, fill=(148, 162, 184, 255), font=font_sm)

    sheet.save(PREVIEW_PATH, "PNG")
    print(f"Saved preview: {PREVIEW_PATH}")


if __name__ == "__main__":
    main()
