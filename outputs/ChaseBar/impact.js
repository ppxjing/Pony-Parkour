function showGifts(c,hits,time,pt,bar){
 for(const h of hits){
 const {id,a,p}=h,v=videos[id],duration=v.duration
 if(!Number.isFinite(duration)||a>=duration-.03)continue
 const cv=keyWhite(id);if(!cv)continue
 // sign, orientation, display width, horizontal effect origin, height, contact, hold
 const [mirror,width,ox,oy,hit,hold]={
 3:[true,252,.31,.81,1.94,.22],4:[true,256,.52,.51,1.38,.36],
 1:[false,293,.43,.53,1.62,1.48],6:[true,293,.5,.51,2.04,.91],
 0:[true,308,.31,.4,4.55,2.94],8:[true,363,.52,.5,1.08,1.19]
 }[id]
 const sign=Math.sign(p),space=sign>0?pt:1280-pt,dist=Math.min(id===3?187:id===4?208:245,space*.55)
 const clamp=x=>Math.max(0,Math.min(1,x)),ease=clamp(a/.23),alpha=ease*clamp((duration-a-.03)/.26)
 const w=Math.min(width,space*1.04)*(1-.085*(1-ease)),height=w*cv.height/cv.width
 const impact=clamp((a-hit+.18)/.21)*clamp((hit+hold+.2-a)/.28)
 const cx=pt-sign*(dist+16*(1-ease)-impact*8),cy=bar-(id===3?9:3)-height*.438
 const tilt=id===3?0:sign*Math.min(id===0?.087:.19,Math.atan2(bar-cy,dist))*(.6+.4*impact)
 const col=p>0?'#fa55ce':id===1?'#5deaff':'#ffce44'
 c.save();c.globalAlpha=alpha
 c.save();c.translate(cx,cy);c.rotate(tilt);if(mirror)c.scale(-1,1)
 c.shadowColor='#0b19374d';c.shadowBlur=4;c.shadowOffsetY=3
 c.drawImage(cv,-w/2,-height/2,w,height);c.restore()
 // Run a short ribbon of light from the active part of the sprite into the thumb.
 const dx=(ox-.5)*w,dy=(oy-.5)*height
 const X=cx+dx*Math.cos(tilt)-dy*Math.sin(tilt),Y=cy+dx*Math.sin(tilt)+dy*Math.cos(tilt)
 const start=hit-(id===3?.12:.28),end=hit+hold+.26
 if(a>start&&a<end){
 const q=clamp((a-start)/(.001+hit-start)),fade=clamp((end-a)/.25)
 const bx=pt-sign*8,by=bar
 const pos=r=>[X+(bx-X)*r,Y+(by-Y)*r+(id===3?15:7)*Math.sin(Math.PI*r)]
 c.save();c.lineCap='round';c.globalAlpha=alpha*fade
 const from=id===3?0:.06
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
