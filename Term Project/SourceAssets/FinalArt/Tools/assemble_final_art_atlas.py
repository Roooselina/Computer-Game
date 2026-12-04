"""Assemble a character atlas using its original Unity slice coordinates."""
import csv
import json
from pathlib import Path

from PIL import Image, ImageDraw
import numpy as np
from scipy import ndimage

ROOT = Path("Docs/FinalArt")
ART = Path("Assets/Game/Art/Placeholder")
INVENTORY = Path("Docs/FinalPolish/Characters/Character_Sprite_Inventory.csv")


def alpha_crop(image):
    mask = image.getchannel("A").point(lambda value: 255 if value >= 145 else 0)
    values = np.asarray(mask)
    labels, count = ndimage.label(values, structure=np.ones((3, 3), dtype=np.uint8))
    if count:
        sizes = np.bincount(labels.ravel())
        sizes[0] = 0
        largest = int(sizes.argmax())
        mask = Image.fromarray(np.where(labels == largest, 255, 0).astype(np.uint8))
    image.putalpha(mask)
    visible = mask.getbbox()
    if not visible:
        raise ValueError("Empty source pose")
    return image.crop(visible)


def read_cell(atlas, columns, rows, index):
    column, row = index % columns, index // columns
    left = round(column * atlas.width / columns)
    right = round((column + 1) * atlas.width / columns)
    top = round(row * atlas.height / rows)
    bottom = round((row + 1) * atlas.height / rows)
    return alpha_crop(atlas.crop((left, top, right, bottom)))


def assemble(plan_path):
    plan = json.loads(Path(plan_path).read_text(encoding="utf-8-sig"))
    folder = Path(plan_path).parent
    source_dir = Path(plan.get("source_dir", ART))
    stage = folder / "Unity"
    stage.mkdir(exist_ok=True)
    atlases = {key: (Image.open(folder / filename).convert("RGBA"), cols, rows)
               for key, (filename, cols, rows) in plan["atlases"].items()}
    with INVENTORY.open(encoding="utf-8-sig") as stream:
        inventory = list(csv.DictReader(stream))
    rect_field = next(key for key in inventory[0] if key.startswith("rect_xywh"))
    thumbnails = []
    for name, poses in plan["sheets"].items():
        original_path = source_dir / (name + ".png")
        with Image.open(original_path) as source:
            original = source.convert("RGBA")
        references = [row for row in inventory if row["kind"] == "frame"
                      and row["source_file"].replace(chr(92), "/") == original_path.as_posix()]
        rectangles = list(dict.fromkeys(tuple(map(int, row[rect_field].split(","))) for row in references))
        rectangles.sort(key=lambda rect: (rect[0], rect[1]))
        if len(rectangles) != len(poses):
            raise ValueError(f"{name}: expected {len(rectangles)} poses, got {len(poses)}")
        sheet = Image.new("RGBA", original.size)
        for (x, y, width, height), token in zip(rectangles, poses):
            if token == "empty":
                thumbnails.append((name, Image.new("RGBA", (width, height))))
                continue
            atlas_id, index, *shift = token.split(":")
            move = int(shift[0]) if shift else 0
            pose = read_cell(*atlases[atlas_id], int(index))
            top = original.height - y - height
            old = original.crop((x, top, x + width, top + height))
            left, upper, right, lower = old.getchannel("A").getbbox()
            bounds_height = lower - upper
            natural_width = round(bounds_height * pose.width / pose.height)
            pose_width = max(1, min(width - 2, right - left + 8, natural_width))
            pose_height = bounds_height
            if pose.width > pose.height * 1.15:
                pose_height = min(pose_height, round(pose_width * pose.height / pose.width))
            pose = pose.resize((pose_width, pose_height), Image.Resampling.NEAREST)
            center = (left + right - pose_width) // 2 + move
            center = max(0, min(width - pose_width, center))
            frame = Image.new("RGBA", (width, height))
            frame.alpha_composite(pose, (center, lower - pose_height))
            sheet.alpha_composite(frame, (x, top))
            thumbnails.append((name, frame))
        sheet.save(stage / original_path.name)
        preview = []
        for row in references:
            x, y, width, height = map(int, row[rect_field].split(","))
            top = original.height - y - height
            preview.append(sheet.crop((x, top, x + width, top + height)).resize(
                (width * 3, height * 3), Image.Resampling.NEAREST))
        preview[0].save(ROOT / "Previews" / (name + ".gif"), save_all=True,
                        append_images=preview[1:], disposal=2, loop=0,
                        duration=[max(10, round(float(row["duration_s"]) * 1000)) for row in references])
    cols, tile_width, tile_height = 10, 110, 150
    height = ((len(thumbnails) + cols - 1) // cols) * tile_height
    contact = Image.new("RGB", (cols * tile_width, height), "#242732")
    draw = ImageDraw.Draw(contact)
    for index, (name, frame) in enumerate(thumbnails):
        left, top = index % cols * tile_width, index // cols * tile_height
        frame = frame.resize((frame.width * 2, frame.height * 2), Image.Resampling.NEAREST)
        contact.paste(frame, (left, top), frame.getchannel("A"))
        draw.text((left, top + 130), name, fill="white")
    contact.save(ROOT / "Previews" / (folder.name + "_motion_review.png"))
    print(f"Staged {len(plan['sheets'])} sheets with {len(thumbnails)} cells")


if __name__ == "__main__":
    import sys
    assemble(sys.argv[1])

