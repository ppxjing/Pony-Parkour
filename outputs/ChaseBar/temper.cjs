const fs=require('fs'), sharp=require('sharp')
function state(t){ if(t>11.36)t=Math.max(11.36,t-1.5);
const gifts=[[1.1,480],[2.5,480],[3.5,480],[5.1,480],[6.4,480],[7.25,480],[11.4,-480],[12.2,-480],[13,-480],[14.2,-480],[15.25,-480],[18.8,480],[19.55,480],[20.3,480],[22,-480],[22.75,-480],[23.5,-480],[24.25,-480]]
let d=560,run=false,start=null,saved=-10,flip=-10,receipt=null;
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

const bar=171,pt=198+884*level,stage=d<800?0:d<1600?1:d<=2000?2:d<3200?3:4
const feedback=Math.min(age,saved)<1.15
if((wait && power>.038)||feedback){
 let hunt=feedback?!run:run,dir=hunt?1:-1
 c.drawImage(bg,0,0,1280,720);c.fillStyle='#131b38a6';c.fillRect(0,0,1280,720)
 for(let side of [-1,1]){
 c.save();c.translate(side<0?0:1280,0);c.scale(-side,1)
 let edge=148+12*Math.sin(t*7)
 poly([[0,0],[edge,0],[79,197],[200,151],[78,397],[187,355],[62,566],[161,509],[110,720],[0,720]],ink)
 poly([[0,0],[edge-9,0],[67,211],[184,166],[66,411],[174,369],[47,585],[148,522],[101,720],[0,720]],side<0?'#9dbacb':'#f89cbd')
 pic(side<0?43:44,65,375+6*Math.sin(t*6),251);c.restore()}
 pic('Header_plate',640,56,437)
 txt(hunt?'CATCH SHEEP':'RUN AWAY',640,55,42,ink)
 for(let j=0;j<2;j++){
 let z=j?873:403,siz=j?243:225
 c.drawImage(cast,j*m,hunt?0:n,m,n,z-siz/2,139+10*Math.sin(t*13+j*2),siz,siz)}
 txt(feedback?(saved<1.15?'SAFE!':'GO!'):sec,640,215,feedback?70:113,gold,10)
 for(let i=-1;i<=1;i++){c.save();c.translate(640+i*41+dir*Math.sin(t*10)*10,318);c.scale(dir,1);line('M-9 -14 L7 0 L-9 14',gold,11);c.restore()}
 pic('MVP_card',640,604,608,130)
 if(feedback){
 txt(saved<1.15?'MODE SAVED!':'MODE SWITCH!',640,584,37,ink)
 txt(hunt?'CATCH THE SHEEP!':'DODGE THE SHEEP!',640,629,25,ink)
 }else{
 pic(hunt?12:8,437,602,121);txt(hunt?'SEND DARKEN':'SEND PURIFY',704,584,32,ink)
 txt(state(t).gap+(hunt?' TO KEEP RUNNING':' TO KEEP CATCHING'),703,625,23,ink)}
 return
}
function mood(cx,cy,k,j,small=false){
 c.save();c.translate(cx,cy);c.scale(k,k)
 if(!small)c.rotate(Math.sin(t*(j===4?35:5))*(j===4?.055:.026))
 if(j===1||j===3){pic(j===1?43:44,0,-10,j===1?147:134);c.restore();return}
 const wool=j===4?'#883163':j===2?'#ffd5a2':'#ffebcf'
 for(let pass=0;pass<2;pass++){
 for(let side of [-1,1]){
 c.save();c.translate(side*53,-2);c.rotate(-side*.29);oval(0,0,19,12,wool,pass?null:ink,9)
 if(pass)oval(0,3,13,7,j===4?'#d65886':'#ffb89d')
 c.restore()}
 for(let i=0;i<10;i++){let a=i*tau/10;oval(Math.cos(a)*37,Math.sin(a)*31,17,17,wool,pass?null:ink,9)}
 }
 oval(0,0,43,39,wool)
 for(let side of [-1,1]){
 c.save();c.scale(side,1)
 if(j===0){line('M10 -3 Q19 8 29 -4',ink,5);oval(28,11,8,5,'#ffac9c')}
 if(j===2){line('M9 -5 L28 -9',ink,5);oval(18,-1,3,4,ink)}
 if(j===4){let eye=new Path2D('M7 1 L31 -13 Q30 15 7 1');c.fillStyle='#fff9cb';c.fill(eye);c.strokeStyle=ink;c.lineWidth=4;c.stroke(eye)}
 c.restore()}
 line(j===0?'M-10 12 Q0 24 10 12':j===2?'M-8 17 Q0 12 8 17':'M-12 22 Q0 6 12 22',ink,5)
 if(!small&&j===0){heart(-46,-39,.8);heart(46,-48,.68+.09*Math.sin(t*7))}
 if(!small&&j===2){line('M-58 -31 L-70 -41 M-41 -43 L-46 -57',ink,6)}
 if(!small&&j===4){rage(48,-35,.94);for(let a of [-1,1])for(let i=0;i<3;i++){let v=(t*1.65+i/3)%1;c.save();c.globalAlpha=1-v;oval(a*(65+v*16),-16-44*v,6+v*9,5+v*8,'#fff7de');c.restore()}}
 c.restore()
}
box(132,bar-22,1016,56,26,'#d6b492',ink,5)
box(132,bar-26,1016,53,26,'#fff7df',ink,5)
let gradient=c.createLinearGradient(198,0,1082,0)
for(let [p,col] of [[0,'#6ed8ff'],[.3,'#88e9c1'],[.46,'#f3df84'],[.57,'#ffab51'],[.82,'#ff6b57'],[1,'#e83853']])gradient.addColorStop(p,col)
box(141,bar-18,998,37,18,gradient)
for(let i=1;i<20;i++)if(i!==10)box(198+44.2*i-2,bar+(i%4?7:1),4,i%4?10:16,2,'#152d3a66')
line('M640 148 L640 195',ink,5);poly([[623,214],[640,194],[657,214]],ink)
mood(136,bar,.71,0,true);heart(102,bar-28,.57);mood(1144,bar,.71,4,true);rage(1180,bar-28,.69)
let bob=[4,8,2,3,1][stage]*Math.abs(Math.sin(t*(stage===2?12:7)))
mood(pt,90-bob,1.03+(wait?.18*Math.sin(Math.PI*power/.038):0),stage)
box(pt-10,bar-23,20,47,9,'#fffef8',ink,5)
poly([[pt-13,136],[pt+13,136],[pt,151]],ink)
if(receipt&&receipt[0]<.7){
 let [u,p]=receipt,sign=Math.sign(p)
 c.save();c.globalAlpha=clamp((.7-u)*6)
 let tx=pt+(pt<640?185:-185)
 txt(p>0?'MAX +480':'LUNA −480',tx,83-32*u,24,'#fff9eb',6)
 for(let j=0;j<3;j++){let q=clamp((u-.06*j)/.5)
 if(q>0&&q<1){c.save();c.translate(pt+sign*(24+q*88),bar-3);c.scale(sign,1);poly([[-7,-10],[7,0],[-7,10]],ink);c.restore()}}
 c.restore()
}
box(539,223,202,54,27,run?'#3d2c43':'#ffdf75',ink,5)
pic(run?41:40,640,250,144)
for(let [i,name,z,ic] of [[1,'LUNA',112,43],[2,'MAX',1168,44],[3,'KIKI',1168,43]]){
 let yy=i===3?656:592
 box(z-94,yy-24,188,52,25,'#e8c192',ink,4);box(z-94,yy-26,188,49,24,'#fff0cc',ink,4)
 oval(z-63,yy-2,21,21,['','#ffce3c','#d4e4ee','#e8ab83'][i],ink,3);txt(i,z-63,yy-3,23,ink);txt(name,z+17,yy-3,23,ink)
}
}
(async()=>{
const uri=async s=>'data:image/png;base64,'+(await s.png().toBuffer()).toString('base64')
const cast=await uri(sharp('../../Assets/_Project/Resources/RoundResults/SwitchCast.png').resize(800))
const sprites={}
for(let k of ['Header_plate','MVP_card'])sprites[k]=await uri(sharp('../../Assets/_Project/Resources/RoundResults/'+k+'.png'))
for(let i of [4,8,12,40,41,43,44])sprites[i]=await uri(sharp('../../Assets/_Project/Resources/HunterHUD/'+i+'.png'))
const bg=await uri(sharp('../../Logs/CenterCheck/Center1.png').extract({left:247,top:136,width:782,height:440}).resize(1280,720,{fit:"fill"}))
fs.writeFileSync('Temper.html',`<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>牧羊女 · 羊的情绪</title><style>*{box-sizing:border-box}body{margin:0;background:#10172a;color:white;display:grid;place-items:center;min-height:100vh;font:16px system-ui}main{width:min(100vw,1280px)}canvas{width:100%}input{width:95%;margin:2% 2.5%;accent-color:#ffdb35}div{text-align:center}button{border:0;border-radius:24px;background:#293755;color:white;padding:11px 17px;margin:4px;cursor:pointer;font-size:15px}button:first-child{background:#ffd643;color:#121931}</style><main><canvas width=1280 height=720></canvas><input type=range min=0 max=27.49 step=.01 value=0 id=r aria-label="时间"><div><button id=b>暂停</button><button onclick="seek(0)">从开心到暴怒</button><button onclick="seek(11.36)">暴怒羊</button><button onclick="seek(5.9)">变成猎物</button><button onclick="seek(15.3)">恢复抓羊</button><button onclick="seek(22.3)">反推挽回</button></div></main><script>${state.toString()};${paint.toString()};const ui={};for(let [i,u] of Object.entries(${JSON.stringify(sprites)})){ui[i]=new Image;ui[i].src=u}let a=new Image,g=new Image,t=0,last=0,on=true;a.src='${cast}';g.src='${bg}';function seek(v){t=v;on=true}b.onclick=()=>on=!on;r.oninput=()=>{t=+r.value;on=false};function loop(ms){if(on)t=(t+Math.min(.06,(ms-last)/1000))%27.5;last=ms;r.value=t;b.textContent=on?'暂停':'播放';paint(document.querySelector('canvas').getContext('2d'),a,g,t);requestAnimationFrame(loop)}Promise.all([a.decode(),g.decode(),...Object.values(ui).map(i=>i.decode())]).then(()=>requestAnimationFrame(loop))</script>`)
})()








