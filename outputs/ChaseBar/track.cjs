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
c.drawImage(bg,0,0,1280,720)
pic(4,640,659,353);txt('126 / 500',640,655,34,ink)
c.save();c.translate(190,3);c.scale(.75,.75)
let sx=260+680*level,y=Y-27,dir=run?-1:1
box(32,Y-29,1136,67,31,'#d4b987',ink,6)
box(32,Y-34,1136,62,31,'#fff8e8',ink,5)
for(let i=0;i<=20;i++){
 let z=260+34*i
 if(i===10){line('M600 224 L600 283',ink,5);poly([[583,308],[600,282],[617,308]],ink)}
 else box(z-2,Y-(i%5?9:19),4,i%5?12:32,2,'#c5b59e')
}
for(let i=0;i<2;i++){
 let live=Boolean(i)===run
 c.save();c.translate(i?1052:148,Y-3)
 if(live)box(-111,-30,222,60,29,'#ffdf78',ink,5)
 c.globalAlpha=live?1:.49
 if(i)txt('PREY',live?15:0,-1,36,ink);else pic(40,live?16:0,0,149)
 if(live)line('M-98 0 L-90 9 L-76 -10',ink,7)
 c.restore()
}
box(sx-13,Y-31,26,57,12,'#ffca28',ink,5)
let bounce=18*Math.sin(Math.PI*clamp(age/.48))
for(let k=0;k<2;k++){
 let a=t*tau*2.25+k*2,sz=k?163:173,px=k?sx:sx-177-5*Math.sin(a),py=y-6-11*Math.abs(Math.sin(a))-bounce
 c.save();c.translate(px,py);c.rotate(.04*Math.sin(2*a))
 c.shadowColor='#19152673';c.shadowBlur=5;c.shadowOffsetY=5
 if(k&&wait)c.filter=run?'saturate('+(1-power*.82)+') brightness('+(1+power*.77)+')':'sepia('+power*.85+') hue-rotate(260deg) saturate('+(1+power*3)+')'
 c.drawImage(cast,k*m,run?n:0,m,n,-sz/2,-sz,sz,sz);c.restore()
 for(let j=0;j<3;j++){let u=(t*2.7+j/3)%1;oval(px-dir*(49+42*u),y-7-16*u*u,10*(1-u),8*(1-u),'#fff4e5ce')}
}
if(wait){
 c.save();c.translate(sx+229,129)
 box(-115,-32,230,64,31,'#fff1cf',ink,5)
 oval(-95,0,45,45,'#fff6df',ink,6);c.beginPath();c.arc(-95,0,36,-tau/4,tau*(.75-power));c.strokeStyle='#efa009';c.lineWidth=8;c.stroke()
 txt(sec+'s',-95,-2,34,ink);poly([[-46,-4],[-28,-4],[-28,-12],[-14,0],[-28,12],[-28,4],[-46,4]],ink)
 if(run)pic(40,48,0,119);else txt('PREY',45,-1,34,ink)
 c.restore()
}
if(receipt&&receipt[0]<.75){
 let [u,p]=receipt,sign=Math.sign(p),z=sign>0?974:220
 c.save();c.globalAlpha=clamp((.75-u)*7)
 txt((p>0?'MAX +':'LUNA −')+Math.abs(p),z,351-18*u,32,'white',7)
 for(let j=0;j<3;j++){let q=clamp((u-.06*j)/.5),px=sx+sign*(25+q*117),py=Y+62
 if(q>0&&q<1){c.save();c.translate(px,py);c.scale(sign,1);poly([[-12,-10],[10,0],[-12,10]],ink);poly([[-8,-5],[4,0],[-8,5]],'#ffcd36');c.restore()}}
 c.restore()
}
c.restore()
for(let [i,name,z,ic] of [[1,'LUNA',112,43],[2,'MAX',1168,44],[3,'KIKI',1168,43]]){
 let yy=i===3?103:43
 box(z-94,yy-24,188,52,25,'#e8c192',ink,4);box(z-94,yy-26,188,49,24,'#fff0cc',ink,4)
 oval(z-63,yy-2,21,21,['','#ffce3c','#d4e4ee','#e8ab83'][i],ink,3);txt(i,z-63,yy-3,23,ink);txt(name,z+17,yy-3,23,ink)
}
}
(async()=>{
const uri=async s=>'data:image/png;base64,'+(await s.png().toBuffer()).toString('base64')
const cast=await uri(sharp('../../Assets/_Project/Resources/RoundResults/SwitchCast.png').resize(800))
const sprites={}
for(let i of [4,40,41,43,44])sprites[i]=await uri(sharp('../../Assets/_Project/Resources/HunterHUD/'+i+'.png'))
const bg=await uri(sharp('../../Logs/CenterCheck/Center1.png').extract({left:247,top:136,width:782,height:440}).resize(1280,720,{fit:"fill"}))
fs.writeFileSync('SheepTrack.html',`<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>牧羊女 · 羊的情绪</title><style>*{box-sizing:border-box}body{margin:0;background:#10172a;color:white;display:grid;place-items:center;min-height:100vh;font:16px system-ui}main{width:min(100vw,1280px)}canvas{width:100%}input{width:95%;margin:2% 2.5%;accent-color:#ffdb35}div{text-align:center}button{border:0;border-radius:24px;background:#293755;color:white;padding:11px 17px;margin:4px;cursor:pointer;font-size:15px}button:first-child{background:#ffd643;color:#121931}</style><main><canvas width=1280 height=720></canvas><input type=range min=0 max=25.99 step=.01 value=0 id=r aria-label="时间"><div><button id=b>暂停</button><button onclick="seek(3.48)">抓羊倒计时</button><button onclick="seek(8)">牧羊女追羊</button><button onclick="seek(13)">逃跑倒计时</button><button onclick="seek(17)">黑羊追人</button><button onclick="seek(21)">看挽回</button></div></main><script>${state.toString()};${paint.toString()};const ui={};for(let [i,u] of Object.entries(${JSON.stringify(sprites)})){ui[i]=new Image;ui[i].src=u}let a=new Image,g=new Image,t=0,last=0,on=true;a.src='${cast}';g.src='${bg}';function seek(v){t=v;on=true}b.onclick=()=>on=!on;r.oninput=()=>{t=+r.value;on=false};function loop(ms){if(on)t=(t+Math.min(.06,(ms-last)/1000))%26;last=ms;r.value=t;b.textContent=on?'暂停':'播放';paint(document.querySelector('canvas').getContext('2d'),a,g,t);requestAnimationFrame(loop)}Promise.all([a.decode(),g.decode(),...Object.values(ui).map(i=>i.decode())]).then(()=>requestAnimationFrame(loop))</script>`)
})()






