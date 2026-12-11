from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import cv2,numpy as np,json,zipfile
from psd_tools import PSDImage
base=Path(r'C:/Users/27301/.codex/generated_images/01a26417-8684-7812-8698-7bf63bfd5d20')
out=Path(r'D:/gitcolon/Pony-Parkour/output/results_and_cover');out.mkdir(parents=True,exist_ok=True)
F=Image.Resampling.LANCZOS;DARK=(4,37,40,255);FONT=r'C:/Windows/Fonts/arialbi.ttf'
root=out/'round_results';root.mkdir(exist_ok=True);(root/'sprites').mkdir(exist_ok=True);(root/'layers').mkdir(exist_ok=True)
atlas=Image.open(base/'exec-d48558cd-f4e5-430f-9591-199887366d88.png').convert('RGBA')
names=['body','header','trophy','mvp_card','leader_row','button_yellow','button_cream','mvp_badge','rank_badge','avatar_ring','supporters_caption','ribbons','happy_sheep','evil_sheep','coin_chip','confetti'];assets={}
for i,name in enumerate(names):
 r,c=divmod(i,4);a=np.array(atlas.crop((round(c*313.5),round(r*313.5),round((c+1)*313.5),round((r+1)*313.5))))
 # Main contours originate in the opaque dark outline, excluding generated colored fringe noise.
 dark=(a[:,:,:3].max(2)<140)&(a[:,:,:3].min(2)<100)&(a[:,:,3]>50)
 mask=cv2.morphologyEx(dark.astype('uint8')*255,cv2.MORPH_CLOSE,np.ones((3,3),np.uint8));cs,_=cv2.findContours(mask,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE)
 valid=[c for c in cs if cv2.contourArea(c)>25];m=np.zeros(mask.shape,np.uint8);cv2.drawContours(m,valid,-1,255,cv2.FILLED);m=cv2.dilate(m,np.ones((3,3),np.uint8))
 a[:,:,3]=np.where(m,a[:,:,3],0);bad=(a[:,:,0]>180)&(a[:,:,1]<85)&(a[:,:,2]<100);a[bad,3]=0
 im=Image.fromarray(a);assert im.getbbox(),name;im=im.crop(im.getbbox());assets[name]=im;im.save(root/'sprites'/(name+'.png'))
def nine(a,w,h):
 k=min(1.3,w/a.width,h/a.height);sw=max(6,round(a.width*k));sh=max(6,round(a.height*k));a=a.resize((sw,sh),F)
 sx=[0,sw//2-1,sw//2+1,sw];sy=[0,sh//2-1,sh//2+1,sh];dx=[0,sx[1],w-(sw-sx[2]),w];dy=[0,sy[1],h-(sh-sy[2]),h];b=Image.new('RGBA',(w,h))
 for j in range(3):
  for i in range(3):
   tw=dx[i+1]-dx[i];th=dy[j+1]-dy[j]
   if tw>0 and th>0:b.alpha_composite(a.crop((sx[i],sy[j],sx[i+1],sy[j+1])).resize((tw,th),F),(dx[i],dy[j]))
 return b
layers=[]
def add(g,n,im,x,y):layers.append((g,n,int(x),int(y),im.convert('RGBA')))
def icon(g,n,key,box):
 x,y,w,h=box;a=assets[key].copy();a.thumbnail((w,h),F);add(g,n,a,x+(w-a.width)//2,y+(h-a.height)//2)
def panel(g,n,key,box):x,y,w,h=box;add(g,n,nine(assets[key],w,h),x,y)
def text(g,n,s,box,size,color=DARK):
 x,y,w,h=box;f=ImageFont.truetype(FONT,size)
 while f.getbbox(s)[2]>w and size>8:size-=1;f=ImageFont.truetype(FONT,size)
 im=Image.new('RGBA',(w,h));ImageDraw.Draw(im).text((w/2,h/2),s,font=f,fill=color,anchor='mm');add(g,n,im,x,y)
W,H=1672,941
bg=Image.open(base/'exec-3bfc15ef-1f0f-4a08-8cdf-f86e83f51611.png').convert('RGBA').resize((W,H),F);add('00_Background','Clean_scene',bg,0,0);add('00_Background','Dim_scrim',Image.new('RGBA',(W,H),(19,13,29,105)),0,0)
a=nine(assets['body'],682,808);ar=np.array(a);hsv=cv2.cvtColor(ar[:,:,:3],cv2.COLOR_RGB2HSV);m=((hsv[:,:,1]<140)&(hsv[:,:,2]>155)&(ar[:,:,3]>100)).astype('uint8');n,lab,stats,_=cv2.connectedComponentsWithStats(m,8);m=(lab==(1+np.argmax(stats[1:,4]))).astype(float);m=cv2.GaussianBlur(m,(3,3),.6)
fill=ar.copy();edge=ar.copy();fill[:,:,3]=np.round(ar[:,:,3]*m*.82).astype('uint8');edge[:,:,3]=np.round(ar[:,:,3]*(1-m)).astype('uint8');add('10_Panel','Cream_fill_82pct',Image.fromarray(fill),494,111);add('10_Panel','Opaque_border',Image.fromarray(edge),494,111)
panel('20_Header','Header_plate','header',(586,65,495,122));icon('20_Header','Happy_sheep','happy_sheep',(495,12,131,127));icon('20_Header','Evil_sheep','evil_sheep',(1041,10,129,124));text('20_Header','Title','ROUND CLEAR!',(654,87,373,55),48)
icon('30_Score','Trophy','trophy',(596,188,111,105));text('30_Score','Score_label','FINAL SCORE',(729,176,333,38),28);text('30_Score','Final_score','500 / 500',(727,211,338,73),64)
def divider(y):add('30_Score','Separator_'+str(y),Image.new('RGBA',(552,2),(163,120,81,145)),557,y)
divider(297)
panel('40_MVP','MVP_card','mvp_card',(592,336,476,120));panel('40_MVP','MVP_badge','mvp_badge',(714,306,247,44));text('40_MVP','MVP_title','ROUND MVP',(762,310,181,31),27)
icon('40_MVP','MVP_avatar_ring','avatar_ring',(637,349,106,96));icon('40_MVP','MVP_avatar','happy_sheep',(646,359,88,76));text('40_MVP','MVP_name','Mia',(766,346,250,58),48)
panel('40_MVP','MVP_subtitle_plate','button_cream',(771,408,211,34));text('40_MVP','MVP_subtitle','Top Supporter',(777,409,199,29),24)
divider(473);panel('50_Leaderboard','List_caption','supporters_caption',(688,479,294,38));text('50_Leaderboard','List_heading','TOP SUPPORTERS',(708,481,254,32),27)
for i,(name,coins) in enumerate([('Mia','1,280'),('Luna','860'),('Alex','520')]):
 y=522+i*66;g='50_Leaderboard';panel(g,f'Row_{i+1}','leader_row',(546,y,580,57));icon(g,f'Rank_badge_{i+1}','rank_badge',(553,y+5,47,47));text(g,f'Rank_{i+1}',str(i+1),(556,y+8,41,36),28)
 icon(g,f'Avatar_ring_{i+1}','avatar_ring',(618,y+2,64,54));icon(g,f'Avatar_{i+1}','evil_sheep' if i==1 else 'happy_sheep',(625,y+8,50,41));text(g,f'Name_{i+1}',name,(700,y+8,208,41),32)
 panel(g,f'Coins_chip_{i+1}','coin_chip',(944,y+10,168,38));text(g,f'Coins_{i+1}',coins+' coins',(950,y+12,156,32),25)
panel('60_Actions','Next_round_button','button_yellow',(541,734,589,87));text('60_Actions','Next_round_label','NEXT ROUND',(587,747,496,55),49)
panel('60_Actions','Main_menu_button','button_cream',(669,830,336,53));text('60_Actions','Main_menu_label','MAIN MENU',(695,836,284,35),30)
# Complete component PSDs use maintained writer in bottom-to-top insertion order.
def export(folder,name,ls,size):
 w,h=size;p=PSDImage.new('RGB',size,color=(0,0,0));groups={};merged=Image.new('RGBA',size);manifest=[]
 (folder/'layers').mkdir(exist_ok=True)
 for i,(g,n,x,y,a) in enumerate(ls):
  if g not in groups:groups[g]=p.create_group(name=g)
  groups[g].create_pixel_layer(a,name=n,top=y,left=x);merged.alpha_composite(a,(x,y));fn=f'{i:02}_{n}.png';a.save(folder/'layers'/fn);manifest.append({'group':g,'name':n,'file':'layers/'+fn,'x':x,'y':y,'width':a.width,'height':a.height})
 path=folder/(name+'.psd');p.save(path);read=PSDImage.open(path);actual=read.composite(force=True);actual.save(folder/'full_composition_preview.png');
 # Library may differ only by integer alpha rounding.
 exp=Image.new('RGB',size,'white');exp.paste(merged,mask=merged.getchannel('A'));got=Image.new('RGB',size,'white');got.paste(actual.convert('RGB'),mask=actual.convert('RGBA').getchannel('A'))
 dif=np.abs(np.array(exp).astype(int)-np.array(got).astype(int));assert dif.max()<=3,(name,dif.max())
 (folder/'layout.json').write_text(json.dumps({'canvas':size,'layers_bottom_to_top':manifest},indent=2),encoding='utf-8')
 return len(ls)
count=export(root,'Round_Results_FULL_LAYOUT',layers,(W,H))
(root/'README.txt').write_text('结算页完整分层构图，1672×941。打开PSD即为完整画面。场景、半透明填充、边框、标题装饰、小羊、奖杯、MVP卡、榜单行、头像、姓名、贡献值和按钮独立分层。动态文字为独立栅格预览，程序需使用原生字体。字体为Arial Bold Italic，没有非等比拉伸。底板仅九宫格延展空白区域。组件按效果图重建，细节与原稿略有差别。已使用psd-tools重新打开并强制按真实图层重合成验证。',encoding='utf-8')
# Cover: use original native-resolution RGBA, NOT reconstruction or enlarged screenshot crops.
croot=out/'cover';croot.mkdir(exist_ok=True);src=Image.open(r'D:/tiktok/Hunter or Prey/cover1.png').convert('RGBA');a=np.array(src);alpha=a[:,:,3];n,lab,st,_=cv2.connectedComponentsWithStats((alpha>64).astype('uint8'),8)
# Four original main shapes and six decoration islands. Preserve their native alpha edges.
seeds=[i for i in range(1,n) if st[i,4]>1000];cl=[];coverage=np.zeros(alpha.shape,np.uint8)
for i in seeds:
 x,y,w,h,area=map(int,st[i]);mask=(lab==i).astype('uint8');mask=cv2.dilate(mask,np.ones((7,7),np.uint8));coverage=np.maximum(coverage,mask)
 if area>100000:
  name='Logo' if y<500 else 'Start_button' if y<1500 else 'Settings_button' if y<1830 else 'Quit_button';group='10_Main_components'
 else:name=f'Decor_{x}_{y}';group='20_Decorations'
 data=a[y:y+h,x:x+w].copy();data[:,:,3]=np.where(mask[y:y+h,x:x+w],data[:,:,3],0);im=Image.fromarray(data);bbox=im.getbbox();im=im.crop(bbox);cl.append((group,name,x+bbox[0],y+bbox[1],im))
cl.sort(key=lambda v:(v[0],v[3],v[2]));ccount=export(croot,'Cover_FULL_LAYOUT',cl,src.size)
# Show cutout edges on two contrasting backgrounds at practical preview scale.
for folder,collection in [(root,list(assets.items())),(croot,[(n,a) for g,n,x,y,a in cl])]:
 for tag,color in [('light','#E8E8E8'),('dark','#252630')]:
  rows=(len(collection)+3)//4;board=Image.new('RGBA',(1600,rows*340),color);d=ImageDraw.Draw(board)
  for i,(n,a) in enumerate(collection):
   a=a.copy();a.thumbnail((355,280),F);r,c=divmod(i,4);board.alpha_composite(a,(c*400+(400-a.width)//2,r*340+8+(280-a.height)//2));d.text((c*400+15,r*340+303),n,fill='white' if tag=='dark' else 'black')
  board.convert('RGB').save(folder/('QC_'+tag+'.jpg'),quality=96)
(croot/'README.txt').write_text('封面完整分层构图，保持原图3840×2160，透明背景。原生像素切分，无缩放、无重绘。Logo和三个完整按钮分别作为组件保留，独立装饰另分层。完整按钮的文字和相互遮挡的小羊保留在组件内部，没有伪造被遮挡底板或将原字替换成其他字体。抠图依据源PNG的真实Alpha连通区域，清除孤立细碎残留，保留主体抗锯齿。PSD已重新打开并从实际图层重合成校验。',encoding='utf-8')
for folder,zipname in [(root,'Round_Results_PSD_Package.zip'),(croot,'Cover_PSD_Package.zip')]:
 with zipfile.ZipFile(out/zipname,'w',zipfile.ZIP_DEFLATED) as z:
  for f in folder.rglob('*'):
   if f.is_file():z.write(f,f.relative_to(folder))
print('PASS results:',count,'layers; cover:',ccount,'layers; both PSDs reopened and actual layer composites verified.')
