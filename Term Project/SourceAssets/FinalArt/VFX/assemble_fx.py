"""Fit generated effect frames to each existing Sprite rect and occupied bounds."""
import argparse
import csv
import re
from pathlib import Path

from PIL import Image, ImageDraw

ART = Path("Assets/Game/Art/Placeholder")
BASE = Path("Docs/FinalArt/VFX")
TARGET = BASE / "Ready"
RAW = BASE / "Generated"
RENDERED = BASE / "Preview"


def rects(meta, height):
    pattern = re.compile(
        r"^      name: ([^\n]+)\n      rect:\n        serializedVersion: \d+\n"
        r"        x: (\d+)\n        y: (\d+)\n        width: (\d+)\n        height: (\d+)",
        re.MULTILINE,
    )
    for name, x, y, w, h in pattern.findall(meta):
        x, y, w, h = map(int, (x, y, w, h))
        yield name, (x, height - y - h, x + w, height - y)


def split_frames(source, count):
    alpha = source.getchannel("A")
    margin = alpha.point(lambda a: 255 if a >= 50 else 0).getbbox()
    if margin is None:
        raise ValueError("Empty generated alpha")
    left, top, right, bottom = margin
    source = source.crop((left, 0, right, source.height))
    width, height = source.size
    stride = width / count
    source_alpha = source.getchannel("A").tobytes()
    projection = [sum(source_alpha[x::width]) / 255 for x in range(width)]
    splits = [0]
    for index in range(1, count):
        center = round(index * stride)
        span = round(stride * 0.25)
        choices = range(max(1, center-span), min(width-1, center+span))
        best = min(choices, key=lambda x:
            max(projection[x-2:x+3], default=0) + abs(x-center) * 0.025)
        splits.append(best)
    splits.append(width)
    return [source.crop((x, 0, y, height)) for x, y in zip(splits, splits[1:])]


def validate(image, filename):
    if image.mode != "RGBA" or image.getchannel("A").getextrema() != (0, 255):
        raise ValueError(f"Missing transparent or solid pixels: {filename}")


def build(stem):
    p = ART / f"FX_{stem}.png"
    if not p.exists():
        p = ART / "Scene" / p.name
    target = TARGET if p.parent == ART else BASE / "ReadyScene"
    target.mkdir(exist_ok=True)
    meta = p.with_suffix(".png.meta").read_text(encoding="utf-8-sig")
    with Image.open(p) as item:
        old = item.convert("RGBA")
    with Image.open(RAW / p.name) as item:
        source = item.convert("RGBA")
    if source.getchannel("A").getextrema()[0] == 255:
        raise ValueError("Generated file has no alpha")
    boxes = list(rects(meta, old.height))
    if not boxes:
        raise ValueError(f"Sprite rectangles unavailable: {p}")
    if stem == "AcidFan":
        # Cut to the discharge only, aligned to the existing left-edge pivot.
        cuts = [(127, 510), (668, 1080), (1214, 1627), (1755, 2172)]
        frames = [source.crop((left, 0, right, source.height)) for left, right in cuts]
    else:
        frames = split_frames(source, len(boxes))
    out = Image.new("RGBA", old.size)
    areas = []
    for (name, box), frame in zip(boxes, frames):
        b = old.crop(box).getchannel("A").getbbox()
        region = frame.getchannel("A").point(lambda a: 255 if a >= 55 else 0).getbbox()
        if not b or not region:
            raise ValueError(f"Empty Sprite frame: {name}")
        l, t, r, d = b
        frame = frame.crop(region).resize((r-l, d-t), Image.Resampling.NEAREST)
        a = frame.getchannel("A")
        if a.getextrema()[1] < 125:
            raise ValueError(f"Low-alpha Sprite frame: {name}")
        if a.getextrema()[1] < 255:
            a = a.point(lambda v: min(255, round(v * 255/a.getextrema()[1])))
            frame.putalpha(a)
        out.alpha_composite(frame, (box[0] + l, box[1] + t))
        placed=out.crop(box).getchannel("A").getbbox()
        if placed is None or placed[0] < l or placed[1] < t or placed[2] > r or placed[3] > d:
            raise ValueError("Renderer occupied bounds changed")
        areas.append(placed)
    validate(out, p.name)
    out.save(target / p.name)
    old_preview = old.resize((old.width*4, old.height*4), Image.Resampling.NEAREST)
    out_preview = out.resize(old_preview.size, Image.Resampling.NEAREST)
    panel = Image.new("RGB", (old_preview.width, old_preview.height*2+42), "#17212a")
    d = ImageDraw.Draw(panel)
    d.text((2,3),p.stem+" existing",fill="white")
    d.text((2,old_preview.height+24),p.stem+" replacement",fill="white")
    panel.paste(old_preview, (0,20), old_preview)
    panel.paste(out_preview, (0,old_preview.height+42), out_preview)
    panel.save(RENDERED / p.name)
    return p.as_posix(), (target / p.name).as_posix(), len(boxes), old.width, old.height


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("effects", nargs="+")
    args = parser.parse_args()
    TARGET.mkdir(exist_ok=True)
    RENDERED.mkdir(exist_ok=True)
    for name in args.effects:
        print(*build(name),sep="\t")


if __name__ == "__main__":
    main()


