const fs=require('fs')
let s=fs.readFileSync('flock.cjs','utf8')
function edit(a,b,str){let i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error();s=s.slice(0,i)+str+s.slice(j)}
edit('function chase','c.drawImage(bg','')
edit('if(wait){\n let a','box(69,Y-31',`let y=Y-37
for(let i=0;i<2;i++){
 let target=Boolean(i),live=target===run,soon=wait&&!live,z=i?995:205
 c.save();c.translate(z,159)
 if(!live&&!soon)c.globalAlpha=.62
 box(-110,-29,220,58,29,i?'#36283e':'#fff8e7',ink,6)
 pic(i?41:40,0,0,146)
 if(live){
 oval(-98,0,26,26,'#16bb8b',ink,5)
 line('M-110 0 L-101 10 L-84 -10','white',7)
 }
 if(soon){
 let r=41+2*Math.cos(t*tau)
 oval(-99,0,r,r,'#fff6cc',ink,5);c.beginPath();c.arc(-99,0,r-8,-tau/4,tau*(.75-power));c.strokeStyle='#ffad00';c.lineWidth=7;c.stroke()
 txt(sec,-99,-1,44,ink)
 }
 c.restore()
}
let bounce=16*Math.sin(Math.PI*clamp(age/.45))
for(let k=0;k<2;k++){
 let a=t*tau*2.2+k*2,sz=k?153:165,px=600+(k?1:-1)*(112+5*Math.sin(a)),py=y-7-10*Math.abs(Math.sin(a))-bounce
 c.save();c.translate(px,py);c.rotate(.045*Math.sin(2*a))
 c.shadowColor='#19152673';c.shadowBlur=5;c.shadowOffsetY=5
 if(k&&wait){c.filter=run?'saturate('+(1-power*.8)+') brightness('+(1+power*.75)+')':'sepia('+power*.8+') hue-rotate(260deg) saturate('+(1+power*4)+')'}
 c.drawImage(cast,k*m,run?n:0,m,n,-sz/2,-sz,sz,sz);c.restore()
 if(k&&wait){
 for(let i=0;i<3;i++){
 let v=(t*.85+i/3)%1;c.save();c.globalAlpha=Math.sin(v*Math.PI);(run?heart:rage)(px+58+24*Math.sin(v*4),py-63-v*118,.72+v*.35);c.restore()
 }}
}
c.save();c.translate(600,137);c.scale(run?-1:1,1)
for(let j=0;j<2;j++){let u=-24+j*26+5*Math.sin(t*10);let a=new Path2D('M'+u+' -19 l18 19 -18 19');c.strokeStyle=ink;c.lineWidth=17;c.stroke(a);c.strokeStyle='white';c.lineWidth=9;c.stroke(a)}
c.restore()
`)
edit('c.save();c.translate(x,Y-6)','c.restore()\nfor(let [i,name',`box(x-10,Y-30,20,55,9,'#fff5e8',ink,5)
if(wait){
let sign=run?-1:1
c.save();c.translate(600,Y+67);c.scale(sign,1)
let reach=Math.max(20,(x-600)*sign)
line('M0 0 L'+reach+' 0',ink,13);line('M0 0 L'+reach+' 0','#fff6de',6)
poly([[reach-4,-18],[reach+23,0],[reach-4,18]],ink)
poly([[reach,-10],[reach+15,0],[reach,10]],'#fff6de');c.restore()
}
`)
s=s.replace('z,168-35*u','z,86-35*u').replace("Flock.html","MoodStory.html").replace('let a=t*tau*2.2','let a=t*tau*2.2')
fs.writeFileSync('story.cjs',s)
for(let a of ['check','capture'])fs.writeFileSync(a+'Story.cjs',fs.readFileSync(a+'Flock.cjs','utf8').replaceAll('Flock','MoodStory').replace('Angry.png','StoryAngry.png').replace('Calm.png','StoryCalm.png'))
