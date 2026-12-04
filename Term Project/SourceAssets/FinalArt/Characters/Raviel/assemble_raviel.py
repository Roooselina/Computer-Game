from pathlib import Path
import csv
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy.ndimage import binary_dilation, label

base = Path("Docs/FinalArt/Characters/Raviel")
stage = base / "Unity"
stage.mkdir(exist_ok=True)
portrait_stage = base / "UnityPortraits"
portrait_stage.mkdir(exist_ok=True)
art = Path("Assets/Game/Art")
inventory_path = Path("Docs/FinalPolish/Characters/Character_Sprite_Inventory.csv")
rows = list(csv.DictReader(inventory_path.open(encoding="utf-8-sig")))
rect_field = next(k for k in rows[0] if k.startswith("rect_xywh"))
normal = {
    "Idle":[0,1], "Walk":[2,3,4,5], "Talk":[6,7], "Hurt":[8], "Sad":[9],
    "Down":[10], "Sit":[11], "Type":[12,13], "Cup":[14], "HoldHand":[15],
    "Catch":[16], "Point":[17], "Injured":[18,19],
}
beast = {
    "Idle":[0,1], "Walk":[2,3,4,5], "Hurt":[6], "Stun":[7,8], "Leap":[9],
    "Slam":[10], "Swipe":[11], "Hold":[12], "Windup":[13,14], "Down":[15],
}
map_rows = []

def cleaned(src, cutoff):
    a = np.array(src.convert("RGBA"))
    r,g,b = [a[:,:,i].astype(int) for i in range(3)]
    tiny = ((r-g > 67) & (b-g > 55)) | ((b-r > 86) & (b-g > 90))
    a[:,:,3][tiny | (a[:,:,3] < cutoff)] = 0
    return Image.fromarray(a)

def grid(source, columns, lines):
    w,h = source.size
    cells = []
    for y in range(lines):
        for x in range(columns):
            pose = source.crop((round(x*w/columns),round(y*h/lines),round((x+1)*w/columns),round((y+1)*h/lines)))
            pose = cleaned(pose, 108)
            alpha = np.asarray(pose.getchannel("A")) > 0
            groups, _ = label(alpha, structure=np.ones((3,3)))
            sizes = np.bincount(groups.ravel())
            sizes[0] = 0
            body = groups == sizes.argmax()
            retained = alpha & binary_dilation(body, iterations=10)
            pose.putalpha(Image.fromarray(np.where(retained,255,0).astype(np.uint8)))
            cells.append(pose.crop(pose.getchannel("A").getbbox()))
    return cells

def sequence(motions, prefix, source, columns, lines):
    poses = grid(Image.open(base/source).convert("RGBA"), columns, lines)
    labelled = []
    for state, requested in motions.items():
        name = f"{prefix}_{state}.png"
        target = art / "Placeholder" / name
        bindings = [r for r in rows if Path(r["source_file"]).name == name and r["kind"] == "frame"]
        rects = sorted({tuple(map(int,r[rect_field].split(","))) for r in bindings})
        assert len(rects) == len(requested), (target, rects, requested)
        original = Image.open(target).convert("RGBA")
        sheet = Image.new("RGBA", original.size)
        for (x,y,w,h), index in zip(rects, requested):
            sy = original.height-y-h
            old = original.crop((x,sy,x+w,sy+h))
            bounds = old.getchannel("A").getbbox()
            px, _, pr, bottom = bounds
            pose = poses[index]
            if prefix == "Raviel":
                fit = (w-2, 52)
                if state in {"Down", "Sad", "Sit"}: fit = (w-2, {"Down":30,"Sad":40,"Sit":44}[state])
            else:
                fit=(w-2, h-2)
                if state=="Down": fit=(w-2, 44)
            scale = min(fit[0]/pose.width, fit[1]/pose.height)
            rw,rh=max(1,round(pose.width*scale)),max(1,round(pose.height*scale))
            if prefix == "RavielBeast" and state in {"Walk","Idle"}:
                rh=86 if state=="Idle" else (84 if index in {2,4} else 81)
            pose = pose.resize((rw,rh), Image.Resampling.NEAREST)
            ox = max(0, min(w-pose.width, (px+pr-pose.width)//2))
            oy = max(0, min(h-pose.height, bottom-pose.height))
            sheet.alpha_composite(pose,(x+ox,sy+oy))
        sheet.save(stage/name)
        assert sheet.size == original.size and sheet.getchannel("A").getextrema() == (0,255)
        map_rows.append((stage/name,target,"VALIDATED",len(rects)))
        frames = []
        for r in bindings:
            x,y,w,h = map(int,r[rect_field].split(",")); sy = sheet.height-y-h
            im=sheet.crop((x,sy,x+w,sy+h))
            frames.append(im.resize((w*2,h*2),Image.Resampling.NEAREST))
        if frames:
            preview=base/"Previews"; preview.mkdir(exist_ok=True)
            frames[0].save(preview/(target.stem+".gif"),save_all=True,append_images=frames[1:],duration=[max(10,round(float(r["duration_s"])*1000)) for r in bindings],disposal=2,loop=0)
        labelled.append((state,sheet.copy()))
    preview=Image.new("RGB",(720,((len(labelled)+2)//3)*112),"#272338"); draw=ImageDraw.Draw(preview)
    for idx,(state,sheet) in enumerate(labelled):
        dx,dy=(idx%3)*240,(idx//3)*112
        sheet.thumbnail((227,91),Image.Resampling.NEAREST)
        preview.paste(sheet,(dx,dy),sheet.getchannel("A"));draw.text((dx+3,dy+94),state,fill="white")
    preview.save(base/(prefix+"_motion_review.png"))

sequence(normal,"Raviel","normal_motions_master.png",5,4)
sequence(beast,"RavielBeast","beast_motions_master.png",4,4)

master = cleaned(Image.open(base/"portrait_master.png"),6)
expressions = Image.open(base/"expressions_master.png").convert("RGBA")
names = ("neutral","pained","sad","smile","smirk","surprised")
face_mask = Image.new("L", master.size)
draw = ImageDraw.Draw(face_mask)
draw.ellipse((477,508,717,662),fill=255)
face_mask = face_mask.filter(ImageFilter.GaussianBlur(19))
contact = Image.new("RGB",(720,560), "#292537")
for index, name in enumerate(names):
    result=master.copy()
    if index:
        j,k=index%3,index//3
        face=cleaned(expressions.crop((j*512,k*512,(j+1)*512,(k+1)*512)),12)
        scaled=face.resize((648,648),Image.Resampling.LANCZOS)
        overlay=Image.new("RGBA",master.size)
        overlay.alpha_composite(scaled,(293,153))
        result=Image.composite(overlay,master,face_mask)
    bounds=result.getchannel("A").getbbox()
    result=result.crop(bounds)
    result.thumbnail((588,878),Image.Resampling.LANCZOS)
    portrait=Image.new("RGBA",(600,900))
    portrait.alpha_composite(result,((600-result.width)//2,900-result.height))
    portrait.putalpha(portrait.getchannel("A").point(lambda x: 0 if x<7 else min(255,round(x*255/248))))
    target=art/"Portraits"/f"raviel_{name}.png"
    portrait.save(portrait_stage/target.name)
    assert portrait.size == Image.open(target).size and portrait.getchannel("A").getextrema()==(0,255)
    map_rows.append((portrait_stage/target.name,target,"VALIDATED",1))
    portrait.thumbnail((172,258))
    x,y=index%3*240,index//3*280
    contact.paste(portrait,(x+34,y),portrait.getchannel("A"));ImageDraw.Draw(contact).text((x+35,y+258),name,fill="white")
contact.save(base/"Raviel_expression_review.png")
with (base/"staged_mapping.csv").open("w",newline="",encoding="utf-8") as f:
    w=csv.writer(f);w.writerow(["staged","target","status","cells"]);w.writerows([[a.as_posix(),b.as_posix(),c,d] for a,b,c,d in map_rows])
print(len(map_rows), sum(row[-1] for row in map_rows))



