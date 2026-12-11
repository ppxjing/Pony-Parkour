from pathlib import Path
from PIL import Image,ImageDraw
import numpy as np,cv2,json,zipfile
from psd_tools import PSDImage
out=Path(r'D:/gitcolon/Pony-Parkour/output/results_and_cover');root=out/'round_results';F=Image.Resampling.LANCZOS
code=Path(r'D:/gitcolon/Pony-Parkour/output/build_results_cover.py').read_text(encoding='utf-8-sig')
exec(code[code.index('def nine('):code.index('layers=[]')]);exec(code[code.index('def export('):code.index('count=export(')])
atlas=Image.open(r'C:/Users/27301/.codex/generated_images/01a26417-8684-7812-8698-7bf63bfd5d20/exec-d48558cd-f4e5-430f-9591-199887366d88.png').convert('RGBA')
row=atlas.crop((14,438,312,522));mask=Image.new('L',row.size);ImageDraw.Draw(mask).rounded_rectangle((4,5,293,78),36,fill=255);row.putalpha(Image.fromarray(np.minimum(np.array(mask),np.array(row)[:,:,3])));row=row.crop(row.getbbox());row.save(root/'sprites'/'leader_row.png');sprite=nine(row,580,57)
p=PSDImage.open(root/'Round_Results_FULL_LAYOUT.psd')
for old in list(p.descendants()):
 if old.name not in ['Row_1','Row_2','Row_3']:continue
 g=old.parent;idx=list(g).index(old);im=sprite;new=g.create_pixel_layer(im,name=old.name,top=old.top,left=old.left);g.remove(old);g.remove(new);g.insert(idx,new)
 for f in (root/'layers').glob('*_'+old.name+'.png'):im.save(f)
p.save(root/'Round_Results_FULL_LAYOUT.psd');p=PSDImage.open(root/'Round_Results_FULL_LAYOUT.psd');p.composite(force=True).save(root/'full_composition_preview.png')
# Re-export native cover with a 4px alpha edge margin, not a hard threshold bounding crop.
croot=out/'cover';src=Image.open(r'D:/tiktok/Hunter or Prey/cover1.png').convert('RGBA');a=np.array(src);alpha=a[:,:,3];n,lab,st,_=cv2.connectedComponentsWithStats((alpha>64).astype('uint8'),8);cl=[]
for i in range(1,n):
 if st[i,4]<=1000:continue
 x,y,w,h,area=map(int,st[i]);mask=cv2.dilate((lab==i).astype('uint8'),np.ones((9,9),np.uint8));x0=max(0,x-4);y0=max(0,y-4);x1=min(src.width,x+w+4);y1=min(src.height,y+h+4)
 if area>100000:name='Logo' if y<500 else 'Start_button' if y<1500 else 'Settings_button' if y<1830 else 'Quit_button';group='10_Main_components'
 else:name=f'Decor_{x}_{y}';group='20_Decorations'
 data=a[y0:y1,x0:x1].copy();data[:,:,3]=np.where(mask[y0:y1,x0:x1],data[:,:,3],0);im=Image.fromarray(data);bb=im.getbbox();im=im.crop(bb);cl.append((group,name,x0+bb[0],y0+bb[1],im))
cl.sort(key=lambda v:(v[0],v[3],v[2]));export(croot,'Cover_FULL_LAYOUT',cl,src.size)
# Recreate sheet QC from final, corrected sprites.
for tag,color in [('light','#E8E8E8'),('dark','#252630')]:
 files=sorted((root/'sprites').glob('*.png'));board=Image.new('RGBA',(1600,1360),color);d=ImageDraw.Draw(board)
 for i,f in enumerate(files):
  im=Image.open(f).convert('RGBA');im.thumbnail((355,280),F);r,c=divmod(i,4);board.alpha_composite(im,(c*400+(400-im.width)//2,r*340+8+(280-im.height)//2));d.text((c*400+15,r*340+303),f.stem,fill='white' if tag=='dark' else 'black')
 board.convert('RGB').save(root/('QC_'+tag+'.jpg'),quality=96)
for folder,name in [(root,'Round_Results_PSD_Package.zip'),(croot,'Cover_PSD_Package.zip')]:
 with zipfile.ZipFile(out/name,'w',zipfile.ZIP_DEFLATED) as z:
  for f in folder.rglob('*'):
   if f.is_file():z.write(f,f.relative_to(folder))
print('PASS: corrected results row sprites, preserved native cover alpha edges, reopened final PSDs and updated both packages.')
