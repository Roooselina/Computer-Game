"""Stage or install four render-only textures with the original pixel bounds."""
import argparse
from pathlib import Path
import shutil

ASSETS = Path("Assets/Game")
REBUILD = ASSETS / "Scripts/Runtime/Rebuild"
READY = Path("Docs/FinalArt/VFX/RenderOnlyReady")
STAGE = Path("Docs/FinalArt/VFX/IntegrationReady")
NAMES = ("LaserDroneContact", "AnalyzerSecurityBody", "PredatorTorso", "PredatorFoot")


def swap(source, old, new):
    if source.count(old) != 1:
        raise ValueError("Expected one matching renderer in " + old)
    return source.replace(old, new, 1)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    destination = ASSETS / "Resources/EW/Vfx"
    changes = {
        "LaserDrone.cs": (("d.dot.sprite = px;", "d.dot.sprite = Vfx.PixelSizedArt(\"LaserDroneContact\", px);"),),
        "SecurityProgram.cs": (("vsr.sprite = sr.sprite;", "vsr.sprite = Vfx.PixelSizedArt(\"AnalyzerSecurityBody\", sr.sprite);"),),
        "PredatorPuppet.cs": (
            ("Part(px, \"Torso\",", "Part(Vfx.PixelSizedArt(\"PredatorTorso\", px), \"Torso\","),
            ("Part(px, \"Foot\",", "Part(Vfx.PixelSizedArt(\"PredatorFoot\", px), \"Foot\","),
        ),
        "Vfx.cs": ((
            "        static Image Overlay(Game g, string name, int order)",
            """        internal static Sprite PixelSizedArt(string name, Sprite fallback)
        {
            if (fallback == null) return null;
            var art = Resources.Load<Sprite>("EW/Vfx/" + name);
            return art != null && art.bounds.size == fallback.bounds.size ? art : fallback;
        }

        static Image Overlay(Game g, string name, int order)""",
        ),),
    }
    output = {}
    for filename, pairs in changes.items():
        source = (REBUILD / filename).read_text(encoding="utf-8")
        for old, new in pairs:
            source = swap(source, old, new)
        output[filename] = source
    for name in NAMES:
        for suffix in (".png", ".png.meta"):
            png = name + suffix
            if not (READY / png).is_file():
                raise FileNotFoundError(READY / png)
            if args.apply and (destination / png).exists():
                raise FileExistsError(destination / png)
    STAGE.mkdir(exist_ok=True)
    for filename, source in output.items():
        (STAGE / filename).write_text(source, encoding="utf-8")
    if args.apply:
        for name in NAMES:
            for suffix in (".png", ".png.meta"):
                filename = name + suffix
                shutil.copy2(READY / filename, destination / filename)
        for filename, source in output.items():
            (REBUILD / filename).write_text(source, encoding="utf-8")
    print(f"{len(output)} render-only scripts {'applied' if args.apply else 'staged'}")


if __name__ == "__main__":
    main()
