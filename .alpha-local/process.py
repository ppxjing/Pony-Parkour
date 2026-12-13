from pathlib import Path
import imageio_ffmpeg as ff, subprocess as sp, numpy as np
from PIL import Image
exe=ff.get_ffmpeg_exe()
root=Path('D:/xwechat_files/wxid_jlcdxpp2prsh22_41cd/msg/video/2026-12')
files=[next(root.glob(a+'*.mp4')) for a in ['68f3a0','c1cc0d','00e8db','b945b9']]
out=Path('TransparentVideos')
out.mkdir(exist_ok=True)
import cv2
folder=out/'Premultiplied'
folder.mkdir(exist_ok=True)
for f in files:
 src=out/(f.stem+'.mov')
 g=ff.read_frames(str(src),pix_fmt='rgba',bpp=4);next(g)
 cmd=[exe,'-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgba','-s','1280x720','-r','24','-i','-','-i',str(src),'-map','0:v','-map','1:a','-c:a','copy','-c:v','prores_ks','-profile:v','4','-pix_fmt','yuva444p10le','-threads','6',str(folder/src.name)]
 p=sp.Popen(cmd,stdin=sp.PIPE)
 for b in g:
  t=np.frombuffer(b,np.uint8).reshape(720,1280,4).copy()
  a=t[:,:,3].copy()
  t[:,:,:3]=cv2.merge([cv2.multiply(c,a,scale=1/255) for c in cv2.split(t)[:3]])
  p.stdin.write(t.tobytes())
 p.stdin.close();assert p.wait()==0
 print(src,flush=True)
sp.check_call([exe,'-loglevel','error','-y',*[v for f in files for v in ['-i',str(folder/(f.stem+'.mov'))]],'-filter_complex',''.join('[%d:v]format=rgb24,scale=854:480,setsar=1[v%d];'%(i,i) for i in range(4))+'[v0][v1][v2][v3]concat=n=4:v=1:a=0[v]','-map','[v]','-an','-pix_fmt','yuv420p','-crf','15',str(out/'Black-preview.mp4')])
