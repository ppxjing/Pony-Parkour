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
const ink='#062d33',gold='#ffda38',vio='#e8baff',tau=2*Math.PI
function box(x,y,w,h,r,f,s,l=3){c.beginPath();c.roundRect(x,y,w,h,r);c.fillStyle=f;c.fill();if(s){c.lineWidth=l;c.strokeStyle=s;c.stroke()}}
function txt(str,x,y,size,col='#fff',outline=0,align='center'){c.font='italic bold '+size+'px "Comic Sans MS",Arial,sans-serif';c.textAlign=align;c.textBaseline='middle';c.lineJoin='round';if(outline){c.strokeStyle=ink;c.lineWidth=outline;c.strokeText(str,x,y)}c.fillStyle=col;c.fillText(str,x,y)}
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
function pic(i,x,y,w,h){const im=ui[i];h=h||w*im.height/im.width;c.drawImage(im,x-w/2,y-h/2,w,h)}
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
 box(-105,43,210,49,24,prey?'#36283e':'#fff8e7',ink,5)
 pic(prey?41:40,0,67,144)
 c.restore()
}
c.drawImage(bg,0,0,1280,720)
pic(4,640,659,353);pic(43,548,652,57);txt('126 / 500',674,656,32,ink)
c.save();c.translate(190,6);c.scale(.75,.75)
if(wait){
 let a=smooth(power*14)
 chase(600-255*a,run,1,false)
 c.save();c.globalAlpha=a;chase(855,!run,.88,true)
 let color='#ffbf0d'
 c.translate(600,91)
 poly([[-90,-10],[55,-10],[55,-32],[99,0],[55,32],[55,10],[-90,10]],ink)
 poly([[-85,-5],[61,-5],[61,-20],[88,0],[61,20],[61,5],[-85,5]],color)
 oval(0,0,50,50,'#fff2c9',ink,6);c.beginPath();c.arc(0,0,41,-tau/4,tau*(.75-power));c.strokeStyle=color;c.lineWidth=9;c.stroke()
 txt(sec,0,-1,52,ink);c.restore()
}else{
 chase(600,run,1+.035*Math.sin(Math.PI*clamp(age/.5)),false)
 if(saved<1.4){c.save();c.globalAlpha=clamp((1.4-saved)*3);oval(782,80,33,33,'#19c699',ink);line('M766 79 L778 91 L799 67','white',8);c.restore()}
}
box(69,Y-31,1062,69,33,'#e3ceac',ink,6)
box(69,Y-34,1062,62,31,'#fff9e9',ink,5)
c.save();box(76,Y-28,1048,50,25,'#f8f2e8');c.clip()
c.fillStyle='#9f3877';c.fillRect(70,Y-28,x-70,55)
c.fillStyle='#c05690';c.fillRect(70,Y-26,x-70,8)
c.fillStyle='#752a61';c.fillRect(70,Y+15,x-70,8)
for(let i=1;i<20;i++){let z=110+49*i;c.fillStyle=z<x?'#f6b7d155':'#decfbe';c.fillRect(z-2,Y+7,4,15)}
c.restore()
for(let i=170;i<x-85;i+=100){c.save();c.globalAlpha=.44;c.translate(i,Y-4);c.scale(.47,.47);for(let j=0;j<4;j++){c.rotate(tau/4);line("M5 19 Q5 5 19 5","#ffdde9",7)}c.restore()}c.fillStyle=ink;c.fillRect(597,Y-30,6,56)
for(let j of [-1,1]){c.save();c.translate(600,Y-3);c.scale(1,j);poly([[-22,52],[0,20],[22,52]],ink);poly([[-12,47],[0,30],[12,47]],'#fff5cb');c.restore()}

c.save();c.translate(76,Y-3);c.scale(1.42,1.42)
let flame=new Path2D('M-4 -35 Q-3 -16 -19 -6 L-22 -18 C-50 34 23 51 29 7 Q30 -5 21 -18 Q23 -5 14 -4 Q20 -22 -4 -35')
c.fillStyle='#ed4266';c.fill(flame);c.strokeStyle=ink;c.lineWidth=4;c.stroke(flame)
c.fillStyle='#ffb8c4';c.fill(new Path2D('M0 -10 C-3 0 -17 4 -12 18 Q-1 33 11 18 Q18 7 0 -10'));c.restore()
if(receipt&&receipt[0]<.75){
 let [u,p]=receipt,sign=Math.sign(p),z=sign>0?1005:182
 c.save();c.globalAlpha=clamp((.75-u)*7)
 txt((p>0?'MAX +':'LUNA −')+Math.abs(p),z,168-35*u,31,p>0?'#ffafd9':'#fff9eb',7)
 for(let j=0;j<4;j++){let q=clamp((u-.06*j)/.5),px=z+(x-z)*q,py=Y+70*(1-q)+Math.sin(Math.PI*q)*26
 if(q>0&&q<1)(p>0?rage:heart)(px,py,.78)}
 c.restore()
}
c.save();c.translate(x,Y-6);c.rotate(d>2000?.046*Math.sin(t*25):.045*Math.sin(t*5))
pic(d>2000?44:43,0,0,d>2000?137:150)
c.restore()
if(Math.abs(x-600)<83){poly([[582,328],[600,304],[618,328]],ink);poly([[588,325],[600,309],[612,325]],'white')}
c.restore()
for(let [i,name,z,ic] of [[1,'LUNA',112,43],[2,'MAX',1168,44],[3,'KIKI',1168,43]]){
 let yy=i===3?103:43
 box(z-94,yy-24,188,52,25,'#e8c192',ink,4);box(z-94,yy-26,188,49,24,'#fff0cc',ink,4)
 pic(ic,z-61,yy-3,49);txt(i+'  '+name,z+22,yy-3,23,ink)
}
}
(async()=>{
const uri=async s=>'data:image/png;base64,'+(await s.png().toBuffer()).toString('base64')
const cast=await uri(sharp('../../Assets/_Project/Resources/RoundResults/SwitchCast.png').resize(800))
const sprites={}
for(let i of [4,40,41,43,44])sprites[i]=await uri(sharp('../../Assets/_Project/Resources/HunterHUD/'+i+'.png'))
const bg=await uri(sharp('../../Logs/CenterCheck/Center1.png').extract({left:247,top:136,width:782,height:440}).resize(1280,720,{fit:"fill"}))
fs.writeFileSync('Flock.html',`<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>牧羊女 · 羊的情绪</title><style>*{box-sizing:border-box}body{margin:0;background:#10172a;color:white;display:grid;place-items:center;min-height:100vh;font:16px system-ui}main{width:min(100vw,1280px)}canvas{width:100%}input{width:95%;margin:2% 2.5%;accent-color:#ffdb35}div{text-align:center}button{border:0;border-radius:24px;background:#293755;color:white;padding:11px 17px;margin:4px;cursor:pointer;font-size:15px}button:first-child{background:#ffd643;color:#121931}</style><main><canvas width=1280 height=720></canvas><input type=range min=0 max=25.99 step=.01 value=0 id=r aria-label="时间"><div><button id=b>暂停</button><button onclick="seek(3.48)">抓羊倒计时</button><button onclick="seek(8)">牧羊女追羊</button><button onclick="seek(13)">逃跑倒计时</button><button onclick="seek(17)">黑羊追人</button><button onclick="seek(21)">看挽回</button></div></main><script>${state.toString()};${paint.toString()};const ui={};for(let [i,u] of Object.entries(${JSON.stringify(sprites)})){ui[i]=new Image;ui[i].src=u}let a=new Image,g=new Image,t=0,last=0,on=true;a.src='${cast}';g.src='${bg}';function seek(v){t=v;on=true}b.onclick=()=>on=!on;r.oninput=()=>{t=+r.value;on=false};function loop(ms){if(on)t=(t+Math.min(.06,(ms-last)/1000))%26;last=ms;r.value=t;b.textContent=on?'暂停':'播放';paint(document.querySelector('canvas').getContext('2d'),a,g,t);requestAnimationFrame(loop)}Promise.all([a.decode(),g.decode(),...Object.values(ui).map(i=>i.decode())]).then(()=>requestAnimationFrame(loop))</script>`)
})()




