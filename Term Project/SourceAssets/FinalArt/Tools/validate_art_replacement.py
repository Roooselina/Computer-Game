from pathlib import Path
import csv,hashlib,json,re
from PIL import Image

root=Path('Docs/FinalArt')
reports=root/'Reports'
if (reports / "Remaining_Art_Progress.csv").is_file():
    from audit_final_art_checkpoint import main
    main()
    raise SystemExit
reports.mkdir(exist_ok=True)
baseline=json.loads((root/'QA/Baseline.json').read_text(encoding='utf-8'))['sha256']
sources=Path('Docs/FinalPolish/Characters/Character_Sprite_Inventory.csv')
rows=list(csv.DictReader(sources.open(encoding='utf-8-sig')))
group={}
for row in rows:
 key=(row['character_id'],row['kind'],row['state_or_emotion'],row['source_file'].replace('\\','/'))
 group.setdefault(key,[]).append(row)
mapping={
  f'Assets/Game/Art/Portraits/meilin_{expr}.png':f'Docs/FinalArt/Characters/Meilin/Unity/meilin_{expr}.png'
  for expr in ('determined','sad','scared','smile','surprised')
}
for name in ('Explosion','Spark'):
 key=f'Assets/Game/Art/Placeholder/FX_{name}.png'
 mapping[key]=f'Docs/FinalArt/VFX/FX_{name}.png'
 group[('shared','vfx',name,key)]=[]
hash_file=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()
allowed=set(mapping)|{
 'Assets/Game/Resources/EW/Audio/SoundBank.asset',
 'Assets/Game/Scripts/Runtime/UI/TitleController.cs',
 'Assets/Game/Scripts/Runtime/Core/Game.cs',
 'Assets/Game/Scripts/Editor/EWMenu.cs',
 'Assets/Game/Tests/PlayMode/FinalPolishTests.cs',
}
diff=[]
for p,b in baseline.items():
 if not Path(p).exists() or hash_file(p)!=b: diff.append(p)
new=[p.as_posix() for p in Path('Assets').rglob('*') if p.is_file() and p.suffix.lower() not in ('.wav','.ogg','.mp3','.fbx') and p.as_posix() not in baseline]
assert not set(diff+new)-allowed, sorted(set(diff+new)-allowed)
assert set(mapping) <= set(diff)
for p,stage in mapping.items():
 meta=p+'.meta'
 assert hash_file(meta)==baseline[meta]
 assert hash_file(p)==hash_file(stage)
 assert hash_file(Path('Backups/FinalArt_2026-12-01')/p)==baseline[p]
 with Image.open(Path('Backups/FinalArt_2026-12-01')/p) as old, Image.open(p) as im:
  assert old.size==im.size and im.mode=='RGBA' and im.getchannel('A').getextrema()==(0,255)
for p in baseline:
 if p.endswith(('.anim','.controller','.unity','.prefab')): assert hash_file(p)==baseline[p]
headers='character_id,asset_type,state,old_path,new_source,old_size,new_size,old_frame_count,new_frame_count,old_guid,new_guid,old_internal_id,new_internal_id,old_pivot,new_pivot,old_ppu,new_ppu,old_fps,new_fps,status,notes'.split(',')
with (reports/'Art_Replacement_Manifest.csv').open('w',encoding='utf-8-sig',newline='') as stream:
 w=csv.writer(stream);w.writerow(headers)
 for (char,kind,state,p),rest in sorted(group.items()):
  m=Path(p+'.meta').read_text(encoding='utf-8-sig')
  guid=re.search(r'^guid: (\w+)',m,re.M)[1]
  ids=';'.join(re.findall(r'^      internalID: (-?\d+)',m,re.M)) or '21300000'
  dim='x'.join(map(str,Image.open(p).size))
  piv=';'.join(sorted({x['pivot_xy (0~1)'] for x in rest})) or '0.5,0.5'
  units=re.search(r'^  spritePixelsToUnits: ([.\d]+)',m,re.M)[1]
  fps=rest[0]['clip_fps'] if rest else '16'
  count=len(ids.split(';'))
  modified=p in mapping
  w.writerow([char,kind,state,p,mapping.get(p,''),dim,dim if modified else '',count,count if modified else '',guid,guid if modified else '',ids,ids if modified else '',piv,piv if modified else '',units,units if modified else '',fps,fps if modified else '', 'PASS' if modified else 'PARTIAL','PNG and meta checked against baseline' if modified else 'Original kept; final replacement pending'])
(root/'QA/Asset_Diff_Verified.txt').write_text('\n'.join(['Allowed asset changes:']+sorted(diff)+['','No serialized metadata, Scene, Prefab, AnimationClip or Animator Controller bytes changed.']),encoding='utf-8')
print(len(mapping),'textures; existing metadata and scene/animation content verified; scoped changed files',len(diff))
