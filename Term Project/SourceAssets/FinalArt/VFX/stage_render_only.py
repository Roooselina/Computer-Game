from pathlib import Path
import hashlib
import re
from PIL import Image

BASE=Path("Docs/FinalArt/VFX")
STAGED=BASE/"RenderOnlyReady"
STAGED.mkdir(exist_ok=True)
META=Path("Assets/Game/Art/Portraits/edward_quiet.png.meta").read_text(encoding="utf-8-sig")
def stage(name, source, size, box=None, image_type="sprite", ppu=32):
    with Image.open(BASE/"Generated"/source) as file:
        image=file.convert("RGBA")
    if box is not None:
        image=image.crop(box)
    alpha=image.getchannel("A").point(lambda a:255 if a>=50 else 0)
    area=alpha.getbbox()
    if area is None:
        raise ValueError("No art detected: "+source)
    frame=image.crop(area).resize(size,Image.Resampling.NEAREST)
    if frame.getchannel("A").getextrema()[0]>=250:
        raise ValueError("Missing transparency: "+name)
    filename=STAGED/(name+".png")
    frame.save(filename)
    guid=hashlib.md5(("ew.render.art.v1/"+name).encode(),usedforsecurity=False).hexdigest()
    meta=re.sub(r"(?m)^guid: \w+",f"guid: {guid}",META)
    meta=re.sub(r"  internalIDToNameTable:\n.*?  externalObjects:", "  internalIDToNameTable: []\n  externalObjects:",meta,flags=re.S)
    meta=re.sub(r"  spriteSheet:\n.*?\n  mipmapLimitGroupName:", "  spriteSheet:\n    serializedVersion: 2\n    sprites: []\n    outline: []\n    physicsShape: []\n    bones: []\n    spriteID: "+guid+"\n    internalID: 0\n    vertices: []\n    indices: \n    edges: []\n    weights: []\n    secondaryTextures: []\n    spriteCustomMetadata:\n      entries: []\n    nameFileIdTable: {}\n  mipmapLimitGroupName:",meta,flags=re.S)
    meta=meta.replace("filterMode: 1","filterMode: 0").replace("alignment: 7","alignment: 0")
    meta=meta.replace("spriteMeshType: 1","spriteMeshType: 0").replace("spriteGenerateFallbackPhysicsShape: 1","spriteGenerateFallbackPhysicsShape: 0")
    meta=re.sub(r"textureCompression: [12]","textureCompression: 0",meta)
    meta=meta.replace("spritePixelsToUnits: 100",f"spritePixelsToUnits: {ppu}")
    if image_type=="texture":
        meta=meta.replace("spriteMode: 1","spriteMode: 0").replace("textureType: 8","textureType: 0")
    filename.with_suffix(".png.meta").write_text(meta,encoding="utf-8")
    print(name,frame.size,frame.getchannel("A").getextrema(),guid)
if __name__=="__main__":
    stage("AureliusShadowHand","AureliusShadowHand.png",(35,128))

    stage("ReplaySplatter","ReplaySplatter.png",(32,32))
    stage("LacrimosaSonicBand","LacrimosaSonicBand.png",(128,16))
    stage("LaserDroneContact","LaserDroneContact.png",(40,40),ppu=320)
    stage("AnalyzerSecurityBody","AnalyzerSecurityBody.png",(48,48),ppu=384)
    stage("LuReactionParticle","LuReactionParticle.png",(32,32),image_type="texture")
    stage("PredatorTorso","PredatorPuppet.png",(64,64),(0,0,570,768),ppu=512)
    stage("PredatorFoot","PredatorPuppet.png",(64,64),(570,0,2048,768),ppu=512)
