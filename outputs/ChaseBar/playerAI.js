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
function showGifts(c,hits,time){
 for(let h of hits){
 let {id,a,p}=h,v=videos[id],duration=v.duration
 if(a>=duration-.03||!Number.isFinite(duration))continue
 let cv=keyWhite(id);if(!cv)continue
 let side=p>0?-1:1,large=id===0||id===8,w=large?(id===0?588:634):530,hh=w*cv.height/cv.width
 let ease=Math.min(1,a/.26),exit=Math.max(0,Math.min(1,(duration-a-.03)/.32))
 let alpha=Math.min(ease,exit),scale=.92+.08*ease+.04*Math.sin(Math.PI*ease)
 let x=640+side*(large?350:327),y=large?438:438
 c.save()
 c.globalAlpha=alpha*(large?.32:.17);c.fillStyle='#121129';c.fillRect(0,0,1280,720)
 c.restore()
 c.save();c.translate(x+side*(1-ease)*50,y);c.scale(scale,scale)
 c.globalAlpha=alpha
 const glow=c.createRadialGradient(0,0,0,0,0,w*.47)
 glow.addColorStop(0,p>0?'#be32f885':'#68efff81');glow.addColorStop(1,p>0?'#7929c200':'#ffee9a00')
 c.fillStyle=glow;c.fillRect(-w/2,-w/2,w,w)
 const flip=id===0||id===6||id===4||id===8
 if(flip)c.scale(-1,1)
 c.drawImage(cv,-w/2,-hh/2,w,hh)
 c.restore()
 let hit={0:4.7,8:1.1,1:1.65,6:2.05,3:1.32,4:1.35}[id],age=a-hit
 if(age>0&&age<1.08){
 const dest=198+884*state(time).raw/4000,origin=x-side*(large?148:80),color=p>0?'#f28aff':'#82f7ff'
 c.save();c.shadowColor=color;c.shadowBlur=9
 for(let i=0;i<19;i++){
 let q=(age-i*.017)/.73
 if(q<0||q>1)continue
 let z=q*q*(3-2*q),xx=origin*(1-z)+dest*z+side*77*Math.sin(z*Math.PI),yy=445-274*z-85*Math.sin(z*Math.PI)
 c.globalAlpha=(1-i/19)*Math.min(1,(1-q)*9)
 c.fillStyle=i%3?color:'white';c.beginPath();c.arc(xx,yy,8-i*.34,0,2*Math.PI);c.fill()
 }
 c.restore()
 }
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
