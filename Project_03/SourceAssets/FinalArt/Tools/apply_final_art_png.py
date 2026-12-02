"""Validate and apply an explicitly staged set of Final Art PNGs."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import tempfile

from PIL import Image


def digest(path):
    with path.open("rb") as source:
        return hashlib.file_digest(source, "sha256").hexdigest()


def resolve(path, *directories):
    resolved = Path(path).resolve(strict=True)
    if not any(resolved.is_relative_to(Path(directory).resolve()) for directory in directories) or resolved.suffix != ".png":
        raise ValueError(f"Out of scope: {path}")
    return resolved


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pair", nargs="+", help="staged-path=asset-path")
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    root = Path.cwd()
    baseline = json.loads(Path("Docs/FinalArt/QA/Resume_Baseline.json").read_text(encoding="utf-8"))["files"]
    targets = []
    for pair in args.pair:
        stage_path, asset_path = pair.split("=", 1)
        stage = resolve(stage_path, "Docs/FinalArt")
        asset = resolve(asset_path, "Assets/Game/Art", "Assets/ThirdParty/Foozle_SciFiLab_Droids")
        relative = asset.relative_to(root)
        backup = root / "Backups/FinalArt_Resume" / relative
        meta = asset.with_suffix(".png.meta")
        meta_backup = backup.with_suffix(".png.meta")
        if digest(meta) != baseline[meta.relative_to(root).as_posix()]:
            raise ValueError(f"Changed metadata: {relative}")
        already_applied = digest(asset) == digest(stage)
        original = backup if already_applied else asset
        if digest(original) != baseline[relative.as_posix()]:
            raise ValueError(f"Changed original: {relative}")
        with Image.open(original) as old, Image.open(stage) as new:
            if old.size != new.size or new.mode != "RGBA" or new.getchannel("A").getextrema() != (0, 255):
                raise ValueError(f"Image spec mismatch: {relative}")
        if not already_applied:
            targets.append((stage, asset, backup, meta, meta_backup))
    if not args.apply:
        print(f"Validated {len(args.pair)} PNGs")
        return
    for _, asset, backup, meta, meta_backup in targets:
        backup.parent.mkdir(parents=True, exist_ok=True)
        for source, saved in ((asset, backup), (meta, meta_backup)):
            if not saved.exists():
                shutil.copy2(source, saved)
            if digest(source) != digest(saved):
                raise ValueError(f"Backup mismatch: {saved}")
    for stage, asset, *_ in targets:
        # Keep incomplete PNGs outside Assets so Unity imports only the final bytes.
        with tempfile.NamedTemporaryFile(dir=root, suffix=".tmp", delete=False) as temporary:
            staged = Path(temporary.name)
            with stage.open("rb") as source:
                shutil.copyfileobj(source, temporary)
        try:
            os.replace(staged, asset)
        finally:
            staged.unlink(missing_ok=True)
    print(f"Applied {len(targets)} PNGs")


if __name__ == "__main__":
    main()
