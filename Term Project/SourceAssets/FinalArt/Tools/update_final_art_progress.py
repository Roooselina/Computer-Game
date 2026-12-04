"""Refresh the Final Art checkpoint from confirmed Unity PNG bytes."""
import csv
import hashlib
from pathlib import Path

ROOT = Path("Docs/FinalArt")
REPORTS = ROOT / "Reports"


def load(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def emit(path, rows):
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def main():
    manifest_path = REPORTS / "Art_Replacement_Manifest.csv"
    rows = load(manifest_path)
    paths = {row["old_path"]: row for row in rows}
    portrait_rows = load(ROOT / "QA/Resume_Dialogue_Portrait_Refs.csv")
    manifest_template = dict.fromkeys(rows[0], "")
    for portrait in portrait_rows:
        path = portrait["path"].replace(chr(92), "/")
        if path in paths:
            continue
        actor, emotion = portrait["portrait_id"].split("_", 1)
        row = dict(manifest_template, character_id=actor, asset_type="portrait", state=emotion,
                   old_path=path, old_frame_count="1", old_guid=portrait["guid"],
                   old_internal_id=portrait["internal_id"])
        rows.append(row)
        paths[path] = row

    choices = [p for p in (ROOT / "Characters").rglob("*.png")
               if p.parent.name in ("Unity", "UnityPortraits")]
    choices += list((ROOT / "VFX/Ready").glob("*.png"))
    choices += [ROOT / "VFX" / f"FX_{name}.png" for name in ("AcidSplash", "Spark", "Explosion")]
    prematch = {}
    for path in choices:
        prematch.setdefault(path.name.casefold(), []).append((path, digest(path)))

    for fx in load(ROOT / "VFX/VFX_Ready_Mapping.csv"):
        path = fx["destination"]
        if path not in paths:
            row = dict(manifest_template, character_id=fx["character"], asset_type="vfx",
                       state=fx["vfx_id"], old_path=path, old_guid=fx["guid"],
                       old_frame_count=fx["sprite_count"], old_fps=fx["frames_per_second"],
                       old_size=fx["sheet_width"] + "x" + fx["sheet_height"])
            rows.append(row)
            paths[path] = row

    verified = set()
    checkpoint = REPORTS / "Remaining_Art_Progress.csv"
    if checkpoint.exists():
        verified = {r["asset_path"] for r in load(checkpoint) if r["status"] == "VERIFIED"}

    progress = []
    for path, row in sorted(paths.items()):
        asset = Path(path)
        backups = Path("Backups/FinalArt_Resume") / asset
        staged = next((p for p, sha in prematch.get(asset.name.casefold(), [])
                       if asset.is_file() and sha == digest(asset)), None)
        if staged:
            row["new_source"] = staged.as_posix()
            for field in ("size", "guid", "internal_id", "frame_count", "pivot", "ppu", "fps"):
                row["new_" + field] = row["old_" + field]
            row["status"] = "VERIFIED" if path in verified else "APPLIED"
        elif not row["new_source"]:
            row["status"] = "NOT_STARTED"
        progress.append({"character": row["character_id"], "kind": row["asset_type"],
                         "state_or_effect": row["state"], "asset_path": path,
                         "staged_path": row["new_source"], "cells": row["old_frame_count"],
                         "status": row["status"], "original_backup": backups.as_posix() if backups.is_file() else "",
                         "verification": "import and game view" if path in verified else ""})

    for effect in load(ROOT / "VFX/Runtime_Effect_Inventory.csv"):
        if effect["visual_scope"] != "code_visual_combination":
            continue
        progress.append({
            "character": "", "kind": "runtime_vfx", "state_or_effect": effect["effect_id"],
            "asset_path": effect["renderer_source"],
            "staged_path": effect["updated_registered_art"] or effect["ready_staging"],
            "cells": "", "status": effect["status"], "original_backup": "",
            "verification": "",
        })

    emit(manifest_path, rows)
    emit(checkpoint, progress)
    from collections import Counter
    counts = Counter((row["kind"], row["status"]) for row in progress)
    for key, value in sorted(counts.items()):
        print(*key, value)


if __name__ == "__main__":
    main()
