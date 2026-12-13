from pathlib import Path
import imageio_ffmpeg as ff, subprocess as sp, numpy as np
from PIL import Image
exe=ff.get_ffmpeg_exe()
root=Path('D:/xwechat_files/wxid_jlcdxpp2prsh22_41cd/msg/video/2026-12')
files=[next(root.glob(a+'*.mp4')) for a in ['68f3a0','c1cc0d','00e8db','b945b9']]
out=Path('TransparentVideos')
out.mkdir(exist_ok=True)
rows=[]
y,x=np.indices((270,480))
bg=(54+((y//20+x//20)%2)*46)[:,:,None]
for j,f in enumerate(files):
 dest=out/(f.stem+'.mov')
 g=ff.read_frames(str(dest),pix_fmt='rgba',bpp=4,output_params=['-s','480x270'])
 m=next(g)
 tiles=[]
 for i,b in enumerate(g):
  t=np.frombuffer(b,np.uint8).reshape(270,480,4)
  if i in [0,[60,27,65,26][j],[86,51,93,41][j]]:
   a=t[:,:,3:]/255
   tiles.append((t[:,:,:3]*a+bg*(1-a)).astype('uint8'))
 print(j,i+1,m['pix_fmt'],m['audio_codec'],m['fps'],m['source_size'])
 rows.append(np.hstack(tiles))
Image.fromarray(np.vstack(rows)).save(out/'preview.jpg',quality=94)

