"""Compare the project with the saved Final Art baseline and its backups."""
import csv
import hashlib
import json
from pathlib import Path

DOC = Path("Docs/FinalArt")
QA = DOC / "QA"
RENDER = "Assets/Game/Scripts/Runtime/Rebuild/Vfx.cs"
NEW_ART = "Assets/Game/Resources/EW/Vfx"


def digest(path):
    with Path(path).open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def main():
    snapshot = json.loads((QA / "Resume_Baseline.json").read_text(encoding="utf-8"))
    baseline = snapshot["files"]
    with (DOC / "Reports/Remaining_Art_Progress.csv").open(encoding="utf-8-sig") as stream:
        applied = [row for row in csv.DictReader(stream) if row["kind"] != "runtime_vfx" and row["status"] in ("APPLIED", "VERIFIED")]
    allowed = {row["asset_path"] for row in applied} | {RENDER}
    changed = {p for p, sha in baseline.items() if not Path(p).is_file() or sha != digest(p)}
    if changed - allowed:
        raise ValueError("Unexpected changes: " + str(sorted(changed - allowed)))
    current = {p.as_posix() for directory in ("Assets", "Packages", "ProjectSettings")
               for p in Path(directory).rglob("*") if p.is_file() and not p.name.startswith("InitTestScene")}
    permitted_new = {NEW_ART + ".meta"}
    for name in ("AureliusShadowHand", "MonitorSplatter"):
        permitted_new |= {f"{NEW_ART}/{name}.png", f"{NEW_ART}/{name}.png.meta"}
    if current - baseline.keys() - permitted_new:
        raise ValueError("Unexpected files: " + str(sorted(current - baseline.keys() - permitted_new)))
    for row in applied:
        p = Path(row["asset_path"])
        if digest(row["staged_path"]) != digest(p):
            raise ValueError("Stage differs: " + str(p))
        if p.as_posix() in changed:
            backup = Path("Backups/FinalArt_Resume") / p
            if digest(backup) != baseline[p.as_posix()]:
                raise ValueError("Backup differs: " + str(backup))
    exe = "Builds/FinalArt/Windows/ElectricWorld_LastLight.exe"
    if digest(exe) != snapshot["windows_exe"]:
        raise ValueError("Prior Windows executable changed")
    (QA / "Checkpoint_File_Preservation.txt").write_text(
        "Changed from Resume_Baseline.json\n" + "\n".join(sorted(changed))
        + "\n\nNew files\n" + "\n".join(sorted(current - baseline.keys()))
        + "\n\nAll other Assets, Packages, and ProjectSettings hashes match. Previous Windows executable matches.\n",
        encoding="utf-8")
    print(f"{len(applied)} applied PNG inputs, {len(changed)} scoped baseline changes")


if __name__ == "__main__":
    main()
