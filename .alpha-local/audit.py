from pathlib import Path
import imageio_ffmpeg as ff, subprocess as sp, numpy as np
from PIL import Image
exe=ff.get_ffmpeg_exe()
root=Path('D:/xwechat_files/wxid_jlcdxpp2prsh22_41cd/msg/video/2026-12')
files=[next(root.glob(a+'*.mp4')) for a in ['68f3a0','c1cc0d','00e8db','b945b9']]
out=Path('TransparentVideos')
out.mkdir(exist_ok=True)
for j,f in enumerate(files):
 g=ff.read_frames(str(out/'Premultiplied'/(f.stem+'.mov')),pix_fmt='rgba',bpp=4)
 m=next(g)
 for i,b in enumerate(g):
  t=np.frombuffer(b,np.uint8).reshape(720,1280,4)
  assert t[:,:,3].min()==0 and t[:,:,3].max()==255
  if j==2 and i==105:Image.fromarray(t[:,:,:3]).resize((480,270)).save('.alpha-local/test.png')
 print(j,i+1,m['pix_fmt'])
g=ff.read_frames(str(out/'Black-preview.mp4'));print(next(g)['duration'],sum(1 for b in g))
