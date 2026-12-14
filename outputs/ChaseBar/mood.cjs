const fs=require('fs'), sharp=require('sharp')
function state(t){
const gifts=[[1,-480],[1.73,-480],[10,480],[10.86,480],[19,-480],[19.86,-480],[22.4,480],[23.17,480]]
let d=2480,run=true,start=null,saved=-10,flip=-10,receipt=null;
function settle(time){
 if(start!==null&&time>=start+5){flip=start+5;run=!run;start=null}
 if((d<=2000)===run){if(start===null)start=time}
 else if(start!==null){saved=time;start=null}
}
for(let [at,p] of gifts){
 if(t<at)break;
 receipt=[t-at,p]
 let u=Math.min((t-at)/.65,1),before=d;
 d+=Math.round(p*u*u*(3-2*u))
 if((before<=2000)!==(d<=2000)){
 let a=0,b=u
 for(let i=0;i<26;i++){let m=(a+b)/2;if((before+Math.round(p*m*m*(3-2*m))<=2000)===(before<=2000))a=m;else b=m}
 settle(at+b*.65)
 }
}
settle(t)
return {d,run,wait:start!==null,sec:start===null?0:Math.ceil(start+5-t),power:start===null?0:(t-start)/5,saved:t-saved,age:t-flip,receipt,gap:Math.abs(d-(d<=2000?2001:2000))}
}
function paint(c,cast,bg,t){
const ink='#101b34',gold='#ffda38',vio='#e8baff',tau=2*Math.PI
function box(x,y,w,h,r,f,s,l=3){c.beginPath();c.roundRect(x,y,w,h,r);c.fillStyle=f;c.fill();if(s){c.lineWidth=l;c.strokeStyle=s;c.stroke()}}
function txt(str,x,y,size,col='#fff',outline=0,align='center'){c.font='italic 900 '+size+'px "Arial Black",Arial,sans-serif';c.textAlign=align;c.textBaseline='middle';c.lineJoin='round';if(outline){c.strokeStyle=ink;c.lineWidth=outline;c.strokeText(str,x,y)}c.fillStyle=col;c.fillText(str,x,y)}
function grad(y,n,...colors){let g=c.createLinearGradient(0,y,0,y+n);colors.forEach((a,i)=>g.addColorStop(i/(colors.length-1),a));return g}
function poly(p,f){c.beginPath();p.forEach(([x,y])=>c.lineTo(x,y));c.closePath();c.fillStyle=f;c.fill()}
const {d,run,wait,sec,power,saved,age,receipt}=state(t)
const m=cast.width/2,n=cast.height/2,level=d/4000,x=110+980*level,Y=255
const clamp=v=>Math.min(1,Math.max(0,v)),smooth=v=>clamp(v)**2*(3-2*clamp(v))
const blend=(a,b,v)=>'rgb('+a.map((z,i)=>Math.round(z+(b[i]-z)*v)).join(',')+')'
function oval(x,y,w,h,f,s,l=4){c.beginPath();c.ellipse(x,y,w,h,0,0,tau);c.fillStyle=f;c.fill();if(s){c.strokeStyle=s;c.lineWidth=l;c.stroke()}}
function line(path,col,width){c.lineCap='round';c.strokeStyle=col;c.lineWidth=width;c.stroke(new Path2D(path))}
function heart(x,y,k){c.save();c.translate(x,y);c.scale(k,k);let p=new Path2D('M0 20 C-48 -8 -15 -33 0 -14 C15 -33 48 -8 0 20Z');c.fillStyle='#ff6691';c.fill(p);c.strokeStyle=ink;c.lineWidth=3;c.stroke(p);oval(-12,-11,5,3,'white');c.restore()}
function rage(x,y,k){c.save();c.translate(x,y);c.scale(k,k);for(let i=0;i<4;i++){c.rotate(tau/4);line('M5 19 Q5 5 19 5',ink,10);line('M5 19 Q5 5 19 5','#ff5041',6)}c.restore()}
function face(x,y,k,v,moving){
 let f=smooth((v-.39)/.22),mad=v>.5,fur=blend([255,250,222],[212,56,139],f),skin=blend([255,222,182],[128,34,100],f)
 c.save();c.translate(x,y);c.scale(k,k);if(moving)c.rotate(Math.sin(t*(mad?29:4))*(mad?.042:.035))
 for(let pass=0;pass<2;pass++){
 for(let i=0;i<10;i++){let a=tau*i/10;oval(44*Math.cos(a),39*Math.sin(a),23,22,pass?fur:ink,pass?null:ink,11)}
 }
 oval(0,0,54,49,fur)
 for(let j of [-1,1]){c.save();c.translate(56*j,4);c.rotate(-j*.36);oval(0,0,22,12,skin,ink,5);oval(j*4,1,11,6,'#ff9198');c.restore()}
 oval(0,6,48,39,skin,ink,4)
 for(let j of [-1,0,1])oval(j*23,-30-Math.abs(j)*4,17,12,fur)
 for(let j of [-1,1]){
 c.save();c.scale(j,1)
 if(mad){let p=new Path2D('M8 7 L36 -6 Q34 26 8 7');c.fillStyle='#fff5b8';c.fill(p);c.strokeStyle=ink;c.lineWidth=4;c.stroke(p);oval(21,7,3,4,ink)}
 else{line('M11 6 Q19 -8 29 5',ink,5);oval(31,15,9,5,'#ff9292')}
 c.restore()}
 if(mad)line('M-12 28 Q0 15 12 28',ink,5)
 else{line('M-12 20 Q0 38 12 20',ink,5)}
 if(mad)rage(52,-43,1+.09*Math.sin(t*10));else heart(53,-45,1+.11*Math.sin(t*5))
 c.restore()
}
function chase(cx,prey,scale,ghost){
 c.save();c.translate(cx,103);c.scale(scale*.93,scale*.93)
 if(ghost)c.globalAlpha=.68
 for(let j=0;j<2;j++){
 let a=t*tau*2.1+j*2,px=(j?1:-1)*(81+3*Math.sin(a)),sz=j?123:133
 c.save();c.translate(px,43-8*Math.abs(Math.sin(a)));c.rotate(.045*Math.sin(2*a))
 c.shadowColor='#141124aa';c.shadowBlur=6;c.shadowOffsetY=4
 c.drawImage(cast,j*m,prey?n:0,m,n,-sz/2,-sz,sz,sz);c.restore()
 }
 c.save();c.scale(prey?-1:1,1);c.translate(3*Math.sin(t*10),-14)
 for(let z of [-15,1])poly([[z,-13],[z+10,0],[z,13],[z+9,13],[z+19,0],[z+9,-13]],'#fff')
 c.restore()
 box(-100,44,200,47,23,ghost?ink:prey?'#942aca':'#ffd43f',ink,5)
 txt(prey?'PREY':'HUNTER',0,68,36,prey||ghost?'white':ink)
 c.restore()
}
c.drawImage(bg,0,0,1200,400);c.fillStyle=grad(0,400,'#11172d66','#2a1b365e','#0b122ae8');c.fillRect(0,0,1200,400)
if(wait){
 let a=smooth(power*14)
 chase(600-255*a,run,1,false)
 c.save();c.globalAlpha=a;chase(855,!run,.88,true)
 let color=run?gold:'#ff89c4'
 c.translate(600,91)
 poly([[-87,-7],[62,-7],[62,-23],[93,0],[62,23],[62,7],[-87,7]],'white')
 oval(0,0,47,47,ink,'white',3);c.beginPath();c.arc(0,0,40,-tau/4,tau*(.75-power));c.strokeStyle=color;c.lineWidth=7;c.stroke()
 txt(sec,0,2,48,'white');c.restore()
}else{
 chase(600,run,1+.035*Math.sin(Math.PI*clamp(age/.5)),false)
 if(saved<1.4){c.save();c.globalAlpha=clamp((1.4-saved)*3);oval(782,80,33,33,'#19c699',ink);line('M766 79 L778 91 L799 67','white',8);c.restore()}
}
box(67,Y-30,1066,67,33,'#0d152d88')
box(76,Y-32,1048,64,32,ink,'#fff6dd',4)
c.save();box(84,Y-24,1032,48,24,'#34324c');c.clip()
let fill=c.createLinearGradient(105,0,1095,0)
for(let [p,col] of [[0,'#ffeb89'],[.33,'#ffc446'],[.5,'#ff7656'],[.68,'#ef3676'],[1,'#9223b5']])fill.addColorStop(p,col)
c.fillStyle=fill;c.fillRect(80,Y-24,x-80,48)
for(let i=1;i<20;i++)if(i!==10){let z=110+49*i;c.fillStyle='#130e262b';c.fillRect(z-2,Y-25,4,50)}
box(95,Y-21,998,7,4,'#ffffff46');c.restore()
c.fillStyle='#fff';c.fillRect(596,Y-24,8,48)
for(let j of [-1,1]){c.save();c.translate(600,Y);c.scale(1,j);poly([[-18,44],[0,21],[18,44]],ink);poly([[-12,41],[0,26],[12,41]],'#fff');c.restore()}
for(let z of [77,1123]){oval(z,Y,47,47,ink,'#fff7e9',4);oval(z,Y,40,40,z<600?'#fff1b5':'#73225b')}
heart(77,Y+1,1.29)
c.save();c.translate(1123,Y)
let flame=new Path2D('M-4 -35 Q-3 -16 -19 -6 L-22 -18 C-50 34 23 51 29 7 Q30 -5 21 -18 Q23 -5 14 -4 Q20 -22 -4 -35')
c.fillStyle='#ff5738';c.fill(flame);c.strokeStyle=ink;c.lineWidth=3;c.stroke(flame)
c.fillStyle='#ffe776';c.fill(new Path2D('M0 -10 C-3 0 -17 4 -12 18 Q-1 33 11 18 Q18 7 0 -10'));c.restore()
if(receipt&&receipt[0]<.75){
 let [u,p]=receipt,sign=Math.sign(p),z=sign>0?1055:145
 c.save();c.globalAlpha=clamp((.75-u)*7)
 txt((p>0?'MAX +':'LUNA −')+Math.abs(p),z,137-32*u,31,p>0?'#ffafd9':gold,7)
 for(let j=0;j<4;j++){let q=clamp((u-.06*j)/.5),px=z+(x-z)*q,py=Y-65*(1-q)-Math.sin(Math.PI*q)*34
 if(q>0&&q<1)(p>0?rage:heart)(px,py,.56)}
 c.restore()
}
c.save();c.shadowColor=d>2000?'#ff3c89':'#ffd15c';c.shadowBlur=22;oval(x,Y,57,57,ink);c.restore()
face(x,Y,.98,level,true)
if(Math.abs(x-600)<83){poly([[582,328],[600,304],[618,328]],ink);poly([[588,325],[600,309],[612,325]],'white')}
for(let [i,name,z,col] of [[1,'LUNA',282,gold],[2,'MAX',508,'#f4f6ff'],[3,'KIKI',734,'#ffb885']]){
 box(z,331,184,54,27,'#12182cdd',col,2);c.save();c.beginPath();c.arc(z+27,358,22,0,tau);c.clip();c.fillStyle=col;c.fillRect(z,331,54,54);c.drawImage(cast,i===1?0:m,i===2?n:0,m,n,z+2,335,48,48);c.restore();txt(i+'  '+name,z+111,359,25,col)}
}
(async()=>{
const uri=async s=>'data:image/png;base64,'+(await s.png().toBuffer()).toString('base64')
const cast=await uri(sharp('../../Assets/_Project/Resources/RoundResults/SwitchCast.png').resize(800))
const bg=await uri(sharp('../../Logs/CenterCheck/Center1.png').extract({left:244,top:137,width:1020,height:340}).resize(1200,400).blur(4))
fs.writeFileSync('Mood.html',`<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>牧羊女 · 羊的情绪</title><style>*{box-sizing:border-box}body{margin:0;background:#10172a;color:white;display:grid;place-items:center;min-height:100vh;font:16px system-ui}main{width:min(100vw,1200px)}canvas{width:100%}input{width:95%;margin:2% 2.5%;accent-color:#ffdb35}div{text-align:center}button{border:0;border-radius:24px;background:#293755;color:white;padding:11px 17px;margin:4px;cursor:pointer;font-size:15px}button:first-child{background:#ffd643;color:#121931}</style><main><canvas width=1200 height=400></canvas><input type=range min=0 max=25.99 step=.01 value=0 id=r aria-label="时间"><div><button id=b>暂停</button><button onclick="seek(3.48)">抓羊倒计时</button><button onclick="seek(8)">牧羊女追羊</button><button onclick="seek(13)">逃跑倒计时</button><button onclick="seek(17)">黑羊追人</button><button onclick="seek(21)">看挽回</button></div></main><script>${state.toString()};${paint.toString()};let a=new Image,g=new Image,t=0,last=0,on=true;a.src='${cast}';g.src='${bg}';function seek(v){t=v;on=true}b.onclick=()=>on=!on;r.oninput=()=>{t=+r.value;on=false};function loop(ms){if(on)t=(t+Math.min(.06,(ms-last)/1000))%26;last=ms;r.value=t;b.textContent=on?'暂停':'播放';paint(document.querySelector('canvas').getContext('2d'),a,g,t);requestAnimationFrame(loop)}Promise.all([a.decode(),g.decode()]).then(()=>requestAnimationFrame(loop))</script>`)
})()



