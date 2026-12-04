import csv
from pathlib import Path
from PIL import Image, ImageDraw
import numpy as np
from scipy.ndimage import label

ROOT = Path("Docs/FinalArt/Characters/Survivors")
STAGED = ROOT / "Unity"
PREVIEWS = ROOT / "Previews"
for folder in (STAGED, PREVIEWS):
    folder.mkdir(exist_ok=True)
SOURCES = Path("Docs/FinalPolish/Characters/Character_Sprite_Inventory.csv")
MOTION = {
    "Calm": [2], "Down": [16], "Guard": [8, 9], "Hurt": [14], "Idle": [0, 1],
    "Scared": [3], "Sit": [15], "Strike": [11], "Toss": [12, 13],
    "Walk": [4, 5, 6, 7], "Windup": [10],
}


def crop_cell(atlas, column, row, columns, rows, hard=False):
    sprite = atlas.crop(tuple(round(v) for v in (
        column * atlas.width / columns, row * atlas.height / rows,
        (column + 1) * atlas.width / columns, (row + 1) * atlas.height / rows
    )))
    alpha = sprite.getchannel("A")
    mask = alpha.point(lambda v: 255 if v >= 148 else 0)
    if hard:
        labels, _ = label(np.asarray(mask) > 0, structure=np.ones((3, 3), dtype=int))
        populations = np.bincount(labels.ravel())
        if len(populations) > 1:
            largest = populations[1:].argmax() + 1
            mask = Image.fromarray(((labels == largest) * 255).astype(np.uint8))
    bounds = mask.getbbox()
    if bounds is None:
        raise ValueError(f"No figure in cell {column}, {row}")
    if hard:
        sprite.putalpha(mask)
    else:
        sprite.putalpha(alpha.point(lambda v: 0 if v < 26 else 255 if v >= 247 else v))
    return sprite.crop(bounds)


def persist_mapping(label, lines):
    with (ROOT / f"{label}_Apply_Map.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["staged", "target", "character", "state", "cells"])
        writer.writerows(lines)


def add_contact(canvas, frame, caption, x, y, w, h):
    scaled = frame.resize((w, h), Image.Resampling.NEAREST)
    canvas.paste(scaled, (x, y), scaled.getchannel("A"))
    ImageDraw.Draw(canvas).text((x + 2, y + h + 1), caption, fill="white")


def export_motion(inventory, rect_key):
    source = Image.open(ROOT / "dynamics_atlas.png").convert("RGBA")
    mapping = []
    for char, shift in (("survivorA", 0), ("survivorB", 4)):
        contact = Image.new("RGB", (864, 420), "#292534")
        ordinal = 0
        for state, source_cells in MOTION.items():
            clip = [r for r in inventory if r["character_id"] == char and r["state_or_emotion"] == state]
            target = Path(clip[0]["source_file"])
            old = Image.open(target).convert("RGBA")
            sheet = Image.new("RGBA", old.size)
            rects = sorted({tuple(map(int, line[rect_key].split(","))) for line in clip})
            assert len(rects) == len(source_cells)
            for cell_num, ((x, bottom_origin, w, h), source_cell) in enumerate(zip(rects, source_cells)):
                y = old.height - bottom_origin - h
                floor = old.crop((x, y, x + w, y + h))
                left, top, right, bottom = floor.getchannel("A").getbbox()
                pose = crop_cell(source, source_cell % 4 + shift, source_cell // 4, 8, 5, hard=True)
                if state == "Down":
                    target_h = min(bottom - top, 25)
                elif state == "Sit":
                    target_h = min(bottom - top, 38)
                else:
                    target_h = bottom - top
                target_w = min(w - 1, max(right - left, round(target_h * pose.width / pose.height)))
                pose = pose.resize((target_w, target_h), Image.Resampling.NEAREST)
                sprite = Image.new("RGBA", (w, h))
                offset = max(0, min(w - target_w, (left + right - target_w) // 2))
                sprite.alpha_composite(pose, (offset, bottom - target_h))
                assert sprite.getchannel("A").getextrema() == (0, 255)
                sheet.alpha_composite(sprite, (x, y))
                add_contact(contact, sprite, f"{state} {cell_num+1}", ordinal % 9 * 96, ordinal // 9 * 140, 96, 123)
                ordinal += 1

            staged = STAGED / target.name
            sheet.save(staged)
            mapping.append((staged.as_posix(), target.as_posix(), char, state, len(rects)))
            frames = []
            for line in clip:
                x, bottom_origin, w, h = map(int, line[rect_key].split(","))
                y = sheet.height - bottom_origin - h
                frames.append(sheet.crop((x, y, x + w, y + h)).resize((144, 192), Image.Resampling.NEAREST))
            frames[0].save(PREVIEWS / f"{char}_{state}.gif", save_all=True, append_images=frames[1:],
                           duration=[max(10, round(float(row["duration_s"]) * 1000)) for row in clip],
                           disposal=2, loop=0 if clip[0]["clip_wrap"] == "loop" else 1)
        contact.crop((0, 0, 864, 280)).save(ROOT / f"Dynamics_{char}_Contact.png")
    persist_mapping("Sprite", mapping)


def export_portraits():
    source = Image.open(ROOT / "expression_atlas.png").convert("RGBA")
    mapping = []
    contact = Image.new("RGB", (440, 345), "#292534")
    for i, state in enumerate(("neutral", "scared")):
        target = Path("Assets/Game/Art/Portraits") / f"survivor_{state}.png"
        size = Image.open(target).size
        assert size == (600, 900)
        pose = crop_cell(source, i, 0, 2, 1)
        pose.thumbnail((540, 753), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", size)
        canvas.alpha_composite(pose, ((canvas.width - pose.width) // 2, canvas.height - pose.height))
        assert canvas.getchannel("A").getextrema() == (0, 255)
        staged = STAGED / target.name
        canvas.save(staged)
        mapping.append((staged.as_posix(), target.as_posix(), "survivor", state, 1))
        add_contact(contact, canvas, state, i * 220, 0, 220, 329)
    persist_mapping("Portrait", mapping)
    contact.save(ROOT / "Expression_Contact.png")


if __name__ == "__main__":
    with SOURCES.open(encoding="utf-8-sig") as stream:
        inventory = [row for row in csv.DictReader(stream) if row["character_id"] in ("survivorA", "survivorB") and row["kind"] == "frame"]
    rect_key = next(k for k in inventory[0] if k.startswith("rect_xywh"))
    export_motion(inventory, rect_key)
    export_portraits()

