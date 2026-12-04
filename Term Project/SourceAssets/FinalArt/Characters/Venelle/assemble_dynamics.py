import argparse
import csv
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path("Docs/FinalArt/Characters/Venelle")
HISTORY = Path("Docs/FinalPolish/Characters/Character_Sprite_Inventory.csv")
KEEP = {
 "Attack": (0, [16, 17, 18]), "Climb": (0, [14, 15]), "Collapsed": (0, [27]),
 "Comb": (1, [2, 3]), "Dash": (0, [13]), "Dizzy": (0, [20, 21]),
 "Down": (0, [22]), "Downed": (0, [26]), "Fall": (0, [12]), "Grab": (1, [0, 1]),
 "Hurt": (0, [19]), "Idle": (0, [0, 1]), "Jump": (0, [11]), "Laugh": (1, [4, 5]),
 "Mix": (1, [6, 7, 8]), "Pant": (0, [29, 30]), "Share": (1, [9]), "Sit": (0, [23]),
 "SitQuiet": (0, [24, 25]), "Spray": (1, [10, 11]), "Stalk": (0, [6, 7, 8, 9, 10]),
 "Supported": (1, [12, 14, 13, 15]), "TalkWalk": (1, [16, 17, 18, 19]),
 "Throw": (1, [20, 21]), "Toss": (1, [22, 23]), "Walk": (0, [2, 3, 4, 5]),
 "Wind": (1, [24, 25]), "Windup": (1, [26, 27]),
}


def crop_pose(atlas, index):
    x, y = index % 8, index // 8
    x0, x1 = [round(a * atlas.width / 8) for a in (x, x + 1)]
    y0, y1 = [round(a * atlas.height / 4) for a in (y, y + 1)]
    cell = atlas.crop((x0, y0, x1, y1))
    hard_alpha = cell.getchannel("A").point(lambda a: 255 if a >= 144 else 0)
    box = hard_alpha.getbbox()
    if box is None:
        raise ValueError(f"Missing pose in cell {index}")
    cell.putalpha(hard_alpha)
    return cell.crop(box)


def assemble(staged, alt_sizes):
    source_atlases = [Image.open(ROOT / f"dynamics_{name}.png").convert("RGBA") for name in ("action", "interaction")]
    with HISTORY.open(encoding="utf-8-sig") as stream:
        rows = [r for r in csv.DictReader(stream) if r["character_id"] == "venelle" and r["kind"] == "frame"]
    rect_key = next(k for k in rows[0] if k.startswith("rect_xywh"))
    mapping = []
    contact = Image.new("RGB", (960, 800), "#262331")
    draw = ImageDraw.Draw(contact)
    ordinal = 0
    for state, (atlas_index, indices) in KEEP.items():
        clip = [r for r in rows if r["state_or_emotion"] == state]
        known = {r["sprite_name"]: tuple(map(int, r[rect_key].split(","))) for r in clip}
        ordered_rects = sorted(known.values())
        assert len(ordered_rects) == len(indices)
        target = Path(clip[0]["source_file"])
        previous = Image.open(target).convert("RGBA")
        sheet = Image.new("RGBA", previous.size)
        for original_rect, index in zip(ordered_rects, indices):
            x, y, w, h = original_rect
            upper = previous.height - y - h
            original_frame = previous.crop((x, upper, x + w, upper + h))
            left, top, right, bottom = original_frame.getchannel("A").getbbox()
            pose = crop_pose(source_atlases[atlas_index], index)
            fit_h = min(h, bottom - top)
            if state == "Downed":
                fit_h = min(fit_h, int(h * .58))
            if state == "Down":
                fit_h = min(fit_h, int(h * .26))
            fit_w = min(w - 2, right - left + alt_sizes, max(right - left, round(fit_h * pose.width / pose.height)))
            fitted = pose.resize((fit_w, fit_h), Image.Resampling.NEAREST)
            fit_x = max(0, min(w - fit_w, (left + right - fit_w) // 2))
            frame = Image.new("RGBA", (w, h))
            frame.alpha_composite(fitted, (fit_x, bottom - fit_h))
            assert frame.getchannel("A").getextrema() == (0, 255)
            sheet.alpha_composite(frame, (x, upper))
            upgraded = frame.resize((96, 128), Image.Resampling.NEAREST)
            px, py = (ordinal % 10) * 96, (ordinal // 10) * 133
            contact.paste(upgraded, (px, py), upgraded.getchannel("A"))
            draw.text((px, py), f"{state} {indices.index(index) + 1}", fill="white")
            ordinal += 1
        output = staged / target.name
        sheet.save(output)
        mapping.append((output.as_posix(), target.as_posix(), "venelle", state, len(ordered_rects)))
        preview = ROOT / "Previews"
        preview.mkdir(exist_ok=True)
        sequence = []
        for line in clip:
            x, y, w, h = map(int, line[rect_key].split(","))
            upper = sheet.height - y - h
            sequence.append(sheet.crop((x, upper, x + w, upper + h)).resize((192, 256), Image.Resampling.NEAREST))
        sequence[0].save(preview / f"{state}.gif", save_all=True, append_images=sequence[1:],
                         duration=[max(10, round(float(r["duration_s"]) * 1000)) for r in clip],
                         disposal=2, loop=0 if clip[0]["clip_wrap"] == "loop" else 1)
    contact.save(ROOT / "Dynamics_Contact.png")
    with (ROOT / "Sprite_Apply_Map.csv").open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.writer(stream)
        writer.writerow(["staged", "target", "character", "state", "cells"])
        writer.writerows(mapping)
    print(len(mapping), sum(row[4] for row in mapping))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--width-extra", type=int, default=6)
    args = parser.parse_args()
    staged_dir = ROOT / "Unity"
    staged_dir.mkdir(exist_ok=True)
    assemble(staged_dir, args.width_extra)
