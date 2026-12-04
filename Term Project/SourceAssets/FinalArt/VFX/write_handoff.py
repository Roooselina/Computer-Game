"""Write the handoff for the existing replacement Sprite sheets."""
import csv
import hashlib
import re
from pathlib import Path

from PIL import Image

from assemble_fx import ART, BASE, TARGET, rects, validate

description = {
    "FX_Acid": ("Venelle", "Corrosive glob and droplets", "registered GameConfig set", "image15.gif"),
    "FX_AcidFan": ("Venelle", "Left-anchored pressure fan", "VenelleBoss.Tick / PressureWindup", "image16.gif"),
    "FX_Arc": ("Lu / guards / Venelle / analyzer", "Electric conduction arc", "PlayerSkills / Guard / VenelleBoss / PatternBoss", "image10.gif;image12.gif"),
    "FX_Bolt": ("Lu", "Spark Shot projectile flash", "GameDatabase.spark_shot / PlayerSkills", "image10.gif"),
    "FX_Bubbles": ("Venelle", "Poison bubbles during mix and puddle", "VenelleBoss.Tick / Toss", "image17.gif"),
    "FX_Flask": ("Venelle", "Rotating thrown flask", "VenelleBoss.Toss", "image15.gif"),
    "FX_Heal": ("Shared", "Pickup glint animation", "Pickup", ""),
    "FX_LightDot": ("Lu / shared", "Powerline transit mote and projectile", "PowerLine / Projectile / BossBase / GuideBook", "image11.gif;image48.gif"),
    "FX_PuddleAcid": ("Venelle", "Floor poison pool", "VenelleBoss.Toss", "image17.gif"),
    "FX_ReactBurst": ("Venelle", "Chemical reaction flash", "VenelleBoss.Tick / Toss / OnDamage", "image17.gif"),
    "FX_ToxicMist": ("Venelle / predator scenes", "Poison cloud rising and dissipating", "VenelleBoss / StoryEventsRebuildA / SurviveWaves", "image17.gif"),
}
config = Path("Assets/Game/Resources/EW/GameConfig.asset").read_text(encoding="utf-8-sig")
folder = BASE / "Ready"
with (BASE / "VFX_Ready_Mapping.csv").open("w", encoding="utf-8-sig", newline="") as f:
    w = csv.writer(f)
    w.writerow(("vfx_id","character","runtime_event","runtime_reference","reference_gif","destination",
                "staged_png","sprite_count","sheet_width","sheet_height","frames_per_second","loop",
                "nominal_cycle_seconds","guid","staged_sha256","status"))
    for file in sorted(folder.glob("FX_*.png")):
        dst = ART / file.name
        meta = dst.with_suffix(".png.meta").read_text(encoding="utf-8-sig")
        part = config.split("  - name: "+file.stem+"\n",1)[1].split("\n  - name:",1)[0]
        with Image.open(file) as im, Image.open(dst) as old:
            validate(im, file.name)
            if im.size != old.size:
                raise ValueError("Incorrect final sheet dimensions: " + file.name)
            width, height = im.size
            frames = len(list(rects(meta,height)))
            fps = int(re.search(r"^    fps: (\d+)", part, re.MULTILINE)[1])
            loop = re.search(r"^    loop: (\d+)", part, re.MULTILINE)[1]
            guid = re.search(r"^guid: (\w+)",meta,re.MULTILINE)[1]
        w.writerow((file.stem,*description[file.stem],dst.as_posix(),file.as_posix(),
                    frames,width,height,fps,loop,f"{frames/fps:.6f}",guid,
                    hashlib.sha256(file.read_bytes()).hexdigest(),
                    "APPLIED" if file.read_bytes() == dst.read_bytes() else "VALIDATED"))

