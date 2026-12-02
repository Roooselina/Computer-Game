import csv
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path("Docs/FinalArt/Characters/Aurelius")
STAGED = ROOT / "Unity"
STAGED.mkdir(exist_ok=True)
PREVIEWS = ROOT / "Previews"
PREVIEWS.mkdir(exist_ok=True)
SOURCES = Path("Docs/FinalPolish/Characters/Character_Sprite_Inventory.csv")
MOTION = {
    "Broken": [8, 9], "Cast": [6], "Down": [12], "Hurt": [7], "Idle": [0, 1],
    "Ruined": [10, 11], "Talk": [2, 3], "Windup": [4, 5],
}


def cell(atlas, nth, columns, rows):
    column, row = nth % columns, nth // columns
    return atlas.crop(tuple(round(v) for v in (
        column * atlas.width / columns, row * atlas.height / rows,
        (column + 1) * atlas.width / columns, (row + 1) * atlas.height / rows,
    )))


def clean(im, threshold):
    alpha = im.getchannel("A")
    final_alpha = alpha.point(lambda c: 255 if c >= threshold else 0)
    bbox = final_alpha.getbbox()
    if bbox is None:
        raise ValueError("Missing figure in atlas cell")
    if threshold < 130:
        final_alpha = alpha.point(lambda c: 0 if c < threshold else 255 if c >= 247 else c)
    im.putalpha(final_alpha)
    return im.crop(bbox)


def write_mapping(category, mapping):
    with (ROOT / f"{category}_Apply_Map.csv").open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["staged", "target", "character", "state", "cells"])
        writer.writerows(mapping)


def add_contact(canvas, frame, caption, x, y, w, h):
    preview = frame.resize((w, h), Image.Resampling.NEAREST)
    canvas.paste(preview, (x, y), preview.getchannel("A"))
    ImageDraw.Draw(canvas).text((x + 4, y + h + 3), caption, fill="white")


def export_sprites(rows, rect_key):
    source = Image.open(ROOT / "dynamics_atlas.png").convert("RGBA")
    mapping = []
    ordinal = 0
    contact = Image.new("RGB", (840, 428), "#292534")
    for state, poses in MOTION.items():
        lines = [r for r in rows if r["kind"] == "frame" and r["state_or_emotion"] == state]
        target = Path(lines[0]["source_file"])
        old = Image.open(target).convert("RGBA")
        sheet = Image.new("RGBA", old.size)
        rects = sorted({tuple(map(int, line[rect_key].split(","))) for line in lines})
        assert len(rects) == len(poses)
        for i, ((x, bottom_origin, width, height), pose) in enumerate(zip(rects, poses)):
            y = old.height - bottom_origin - height
            old_frame = old.crop((x, y, x + width, y + height))
            left, top, right, bottom = old_frame.getchannel("A").getbbox()
            new_frame = clean(cell(source, pose, 4, 4), 144)
            pixel_height = bottom - top
            if state == "Down":
                pixel_height = round(height * .43)
            elif state == "Ruined":
                pixel_height = round(pixel_height * .82)
            elif state == "Broken":
                pixel_height = round(pixel_height * .93)
            pixel_width = min(width - 2, max(right - left, round(pixel_height * new_frame.width / new_frame.height)))
            frame = Image.new("RGBA", (width, height))
            pivot_offset = max(0, min(width - pixel_width, (left + right - pixel_width) // 2))
            frame.alpha_composite(new_frame.resize((pixel_width, pixel_height), Image.Resampling.NEAREST),
                                  (pivot_offset, bottom - pixel_height))
            assert frame.getchannel("A").getextrema() == (0, 255)
            sheet.alpha_composite(frame, (x, y))
            add_contact(contact, frame, f"{state} {i + 1}", ordinal % 7 * 120, ordinal // 7 * 214, 106, 194)
            ordinal += 1
        staged = STAGED / target.name
        assert sheet.size == old.size
        sheet.save(staged)
        mapping.append((staged.as_posix(), target.as_posix(), "aurelius", state, len(rects)))
        frames = []
        for line in lines:
            x, bottom_origin, w, h = map(int, line[rect_key].split(","))
            y = sheet.height - bottom_origin - h
            frames.append(sheet.crop((x, y, x + w, y + h)).resize((128, 192), Image.Resampling.NEAREST))
        frames[0].save(PREVIEWS / f"{state}.gif", save_all=True, append_images=frames[1:],
                       duration=[max(10, round(float(r["duration_s"]) * 1000)) for r in lines],
                       disposal=2, loop=0 if lines[0]["clip_wrap"] == "loop" else 1)
    write_mapping("Sprite", mapping)
    contact.save(ROOT / "Dynamics_Contact.png")


def export_portraits(rows):
    alt = Image.open(ROOT / "expression_atlas.png").convert("RGBA")
    master = Image.open(ROOT / "portrait_master.png").convert("RGBA")
    figures = dict(determined=master, gentle=cell(alt, 0, 2, 1), pained=cell(alt, 1, 2, 1))
    contact = Image.new("RGB", (660, 350), "#292534")
    mapping = []
    for i, line in enumerate(r for r in rows if r["kind"] == "portrait"):
        state = line["state_or_emotion"]
        target = Path(line["source_file"])
        original_size = Image.open(target).size
        assert original_size == (600, 900)
        sprite = clean(figures[state], 36)
        sprite.thumbnail((570, 775), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", original_size)
        canvas.alpha_composite(sprite, ((canvas.width - sprite.width) // 2, canvas.height - sprite.height))
        assert canvas.getchannel("A").getextrema() == (0, 255)
        staged = STAGED / target.name
        canvas.save(staged)
        mapping.append((staged.as_posix(), target.as_posix(), "aurelius", state, 1))
        add_contact(contact, canvas, state, i * 220, 0, 220, 330)
    write_mapping("Portrait", mapping)
    contact.save(ROOT / "Expression_Contact.png")


if __name__ == "__main__":
    with SOURCES.open(encoding="utf-8-sig") as stream:
        inventory = [row for row in csv.DictReader(stream) if row["character_id"] == "aurelius"]
    rect_key = next(k for k in inventory[0] if k.startswith("rect_xywh"))
    export_sprites(inventory, rect_key)
    export_portraits(inventory)

