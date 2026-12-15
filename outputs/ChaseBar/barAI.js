const videos={},layers={},keys=SOURCES
for(let [id,b64] of Object.entries(keys)){
 let vid=document.createElement('video');vid.preload='auto';vid.muted=true;vid.playsInline=true
 vid.src='data:video/mp4;base64,'+b64;videos[id]=vid
 let layer=document.createElement('canvas')
 layer.width=+id===8?784:640;layer.height=+id===8?336:360
 layers[id]=layer.getContext('2d',{willReadFrequently:true})
}
const stats={}
function keyWhite(id){
 const video=videos[id],ctx=layers[id],cv=ctx.canvas,w=cv.width,h=cv.height
 if(video.readyState<2)return
 if(ctx.time===video.currentTime)return cv
 ctx.time=video.currentTime
 ctx.drawImage(video,0,0,w,h)
 let im=ctx.getImageData(0,0,w,h),d=im.data
 if(!stats[id])stats[id]=Array.from(d.slice(0,3))
 for(let i=0;i<d.length;i+=4){
 let low=Math.min(d[i],d[i+1],d[i+2]),diff=255-low
 if(diff<(id===8?21:11)){d[i+3]=0;continue}
 if(diff>=(id===0?46:68))continue
 let a=Math.min(1,Math.max(diff/255,(diff-9)/(id===0?37:59)))
 d[i+3]=Math.round(255*a)
 for(let k=i;k<i+3;k++)d[k]=255-(255-d[k])/a
 }
 ctx.putImageData(im,0,0)
 ctx.save();ctx.globalCompositeOperation='destination-in'
 for(let dim=0;dim<2;dim++){
 let g=ctx.createLinearGradient(0,0,dim?0:w,dim?h:0)
 let edge=dim?.048:id===8?.16:.1
 g.addColorStop(0,'#0000');g.addColorStop(edge,'#000');g.addColorStop(1-edge,'#000');g.addColorStop(1,'#0000')
 ctx.fillStyle=g;ctx.fillRect(0,0,w,h)
 }
 ctx.restore();return cv
}
function showGifts(c,hits,time,pt,bar){
 for(const h of hits){
 const {id,a,p}=h,v=videos[id],duration=v.duration
 if(!Number.isFinite(duration)||a>=duration-.03)continue
 const cv=keyWhite(id);if(!cv)continue
 // sign, orientation, display width, horizontal effect origin, height, contact, hold
 const [mirror,width,ox,oy,hit,hold]={
 3:[true,252,.32,.78,1.70,.22],4:[true,256,.52,.51,1.38,.36],
 1:[false,307,.43,.53,1.62,1.48],6:[true,309,.5,.51,2.04,.91],
 0:[true,339,.31,.4,4.55,2.94],8:[true,392,.52,.5,1.08,1.19]
 }[id]
 const sign=Math.sign(p),space=sign>0?pt:1280-pt,dist=Math.min(id===3?187:id===4?208:245,space*.57)
 const clamp=x=>Math.max(0,Math.min(1,x)),ease=clamp(a/.23),alpha=ease*clamp((duration-a-.03)/.26)
 const w=Math.min(width,space*1.04)*(1-.085*(1-ease)),height=w*cv.height/cv.width
 const impact=clamp((a-hit+.18)/.21)*clamp((hit+hold+.2-a)/.28)
 const cx=pt-sign*(dist+16*(1-ease)-impact*8),cy=bar-9-height*.46
 const tilt=id===3?0:sign*Math.atan2(bar-cy,dist)*(.48+.52*impact)
 const col=p>0?'#fa55ce':id===1?'#5deaff':'#ffce44'
 c.save();c.globalAlpha=alpha
 c.save();c.translate(cx,cy);c.rotate(tilt);if(mirror)c.scale(-1,1)
 c.shadowColor='#0b19374d';c.shadowBlur=4;c.shadowOffsetY=3
 c.drawImage(cv,-w/2,-height/2,w,height);c.restore()
 // Run a short ribbon of light from the active part of the sprite into the thumb.
 const dx=(ox-.5)*w,dy=(oy-.5)*height
 const X=cx+dx*Math.cos(tilt)-dy*Math.sin(tilt),Y=cy+dx*Math.sin(tilt)+dy*Math.cos(tilt)
 const start=hit-(id===3?.08:.28),end=hit+hold+.26
 if(a>start&&a<end){
 const q=clamp((a-start)/(.001+hit-start)),fade=clamp((end-a)/.25)
 const bx=pt-sign*8,by=bar
 const pos=r=>[X+(bx-X)*r,Y+(by-Y)*r+(id===3?15:7)*Math.sin(Math.PI*r)]
 c.save();c.lineCap='round';c.globalAlpha=alpha*fade
 const from=id===3?0:.28
 c.beginPath()
 for(let j=0;j<=36;j++){let r=from+q*(1-from)*j/36;let [xx,yy]=pos(r);c.lineTo(xx,yy)}
 c.shadowColor=col;c.shadowBlur=10
 c.strokeStyle=col;c.lineWidth=id===3?7:11;c.stroke()
 c.strokeStyle='#fff9eb';c.lineWidth=4;c.stroke()
 for(let j=0;j<6;j++){
 const r=((a-start)*2.7+j/6)%1
 if(r>q)continue
 let [xx,yy]=pos(r);c.beginPath();c.arc(xx,yy+Math.sin(j*3.5+a*20)*7,2.9,0,Math.PI*2);c.fillStyle='white';c.fill()
 }
 c.restore()
 }
 if(a>=hit&&a<hit+hold+.4){
 const age=a-hit,r=age%.39/.39
 c.save();c.translate(pt,bar);c.globalAlpha=alpha*(1-r)*clamp((hit+hold+.4-a)/.3)
 c.beginPath();c.arc(0,0,13+31*r,0,Math.PI*2);c.strokeStyle='white';c.lineWidth=4;c.stroke()
 for(let j=0;j<10;j++){c.rotate(.62832);c.fillStyle=j%2?col:'white';c.fillRect(-2,16+26*r,4,8+8*r)}
 c.restore()
 }
 c.restore()
 }
}
function sync(){
 let live=new Set()
 for(let h of state(t).hits){
 let v=videos[h.id];if(h.a>v.duration-.025)continue
 live.add(h.id)
 if(!v.seeking&&Math.abs(v.currentTime-h.a)>(on?.105:.018))v.currentTime=h.a
 if(on&&v.paused)v.play().catch(()=>{})
 }
 for(let [id,v] of Object.entries(videos))if((!on||!live.has(+id))&&!v.paused)v.pause()
}
function seek(v){t=v;on=true;last=performance.now();sync()}
b.onclick=()=>on=!on;r.oninput=()=>{t=+r.value;on=false;sync()}
function loop(ms){if(on)t=(t+Math.min(.1,(ms-last)/1000))%66.5;last=ms;r.value=t;b.textContent=on?'暂停':'播放';sync();paint(document.querySelector('canvas').getContext('2d'),a,g,t);requestAnimationFrame(loop)}
window.ready=Promise.all([a.decode(),g.decode(),...Object.values(ui).map(i=>i.decode()),...Object.values(videos).map(v=>new Promise((res,rej)=>{v.onloadeddata=res;v.onerror=rej}))]).then(()=>requestAnimationFrame(loop))
