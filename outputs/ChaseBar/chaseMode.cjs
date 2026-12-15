const fs=require('fs'), sharp=require('sharp')
function state(t){
 const run=t>=20,u=run?t-20:t,sign=run?-1:1
 const events=run?[[3,-1,'LUNA'],[5,-40,'LUNA'],[9,-40,'KIKI'],[9,40,'MAX'],[13,40,'MAX']]:[[3,1,'KIKI'],[5,40,'MAX'],[9,480,'MAX']]
 const speed=u>=2?6*sign:0
 let tenths=(run?2820:1090)*10+sign*Math.floor(Math.max(0,u-2)*60+1e-7),hits=[]
 for(let [at,p,name] of events){
  let a=u-at;if(a<0)continue
  let dur=({1:0,40:3,480:10})[Math.abs(p)],q=dur?Math.min(1,a/dur):1
  let done=Math.sign(p)*Math.floor(Math.abs(p)*q+1e-7)
  tenths+=10*done
  if(a<dur+(dur?.84:1.65))hits.push({a,p,name,dur,q,done})
 }
 const giftRate=hits.reduce((v,h)=>v+(h.dur&&h.q<1?h.p/h.dur:0),0)
 const net=speed+giftRate
 return {net,giftRate,d:Math.floor(tenths/10),raw:tenths/10,run,u,speed,hits,wait:false,age:99,saved:99}
}
function paint(c,cast,bg,t){
const ink='#062d33',gold='#ffda38',vio='#e8baff',tau=2*Math.PI
function box(x,y,w,h,r,f,s,l=3){c.beginPath();c.roundRect(x,y,w,h,r);c.fillStyle=f;c.fill();if(s){c.lineWidth=l;c.strokeStyle=s;c.stroke()}}
function txt(str,x,y,size,col='#fff',outline=0,align='center'){c.font='italic bold '+size+'px "Comic Sans MS",Arial,sans-serif';c.textAlign=align;c.textBaseline='middle';c.lineJoin='round';if(outline){c.strokeStyle=ink;c.lineWidth=outline;c.strokeText(str,x,y)}c.fillStyle=col;c.fillText(str,x,y)}
function grad(y,n,...colors){let g=c.createLinearGradient(0,y,0,y+n);colors.forEach((a,i)=>g.addColorStop(i/(colors.length-1),a));return g}
function poly(p,f){c.beginPath();p.forEach(([x,y])=>c.lineTo(x,y));c.closePath();c.fillStyle=f;c.fill()}
const {d,run,raw,u,speed,hits,net,giftRate}=state(t)
const m=cast.width/2,n=cast.height/2,level=raw/4000,x=110+980*level,Y=255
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
box(158,bar-16,965,8,4,'#ffffff4f')
const direction=Math.sign(net),boost=Math.abs(giftRate)>.001,hot=net>0
const tint=hot?'#ff9740':'#5feaff'
const intensity=Math.min(1,Math.abs(giftRate)/48)
const warm='#ff8154',cool='#66ecfa'
const cap=(v)=>clamp(v)
const pulse=hits.reduce((b,h)=>Math.max(b,Math.sin(Math.PI*cap(h.a/.46))*.14, h.dur?.08*Math.sin(Math.PI*cap((h.a-h.dur)/.42)):0),0)
const dirColor=run?cool:'#ffbe50'
function chevron(x,y,dir,size,opacity){
 c.save();c.globalAlpha=opacity;c.translate(x,y);c.scale(dir*size,size)
 line('M-6 -10 L5 0 L-6 10',ink,8);line('M-6 -10 L5 0 L-6 10','#fffefa',4.5);c.restore()
}
function star(x,y,r,col,rot=0){
 c.save();c.translate(x,y);c.rotate(rot);c.scale(r,r);poly([[0,-1.3],[.3,-.3],[1,0],[.3,.3],[0,1.3],[-.3,.3],[-1,0],[-.3,-.3]],col);c.restore()
}
if(direction){
 c.save();box(152,bar-16,976,33,16,'#ffffff05');c.clip()
 const travel=Math.min(138,Math.abs(pt-640)-35)
 const reach=direction*(640-pt)>0?Math.max(42,travel):Math.min(130,Math.abs(pt-(hot?1082:198))-28)
 for(let j=0;j<4;j++){
 let v=(u*(boost?1.22+intensity*.54:.74)+j*.25)%1
 let xx=pt+direction*(22+v*reach)
 chevron(xx,bar,direction,boost?1.03:.82,(boost?1:.64)*Math.sin(v*Math.PI)**.63)
 }
 c.restore()
}
for(let i=1;i<20;i++)if(i!==10)box(198+44.2*i-2,bar+(i%4?7:1),4,i%4?10:16,2,'#152d3a66')
line('M640 148 L640 195',ink,5);poly([[627,211],[640,192],[653,211]],ink);box(594,201,92,41,18,'#fff8df',ink,4);txt('50°',640,224,28,ink)
mood(136,bar,.71,0,true);heart(102,bar-28,.57);mood(1144,bar,.71,4,true);rage(1180,bar-28,.69)
let bob=[4,7,2,3,1][stage]*Math.abs(Math.sin(t*(stage===2?12:7)))
const shift=hits.reduce((a,h)=>a+Math.sign(h.p)*Math.sin(h.a*15)*Math.exp(-h.a*5)*.21,0)
c.save();c.translate(pt,89-bob);c.rotate(shift);c.scale(1+pulse,1-pulse*.45)
mood(0,0,1.01,stage)
c.restore()
const valueX=pt+(run?165:-165)
c.save();c.translate(valueX,89);c.scale(1+pulse*.8,1+pulse*.8)
box(-64,-28,128,61,22,'#deb27a',ink,4)
box(-64,-31,128,59,22,'#fff5d8',ink,4)
txt((Math.round(raw/4)/10).toFixed(1)+'°',0,1,35,ink)
c.restore()
box(pt-11,bar-24,22,49,10,'#fffdf0',ink,5)
poly([[pt-14,134],[pt+14,134],[pt,149]],ink)
if(speed){
 let v=(u-2)%1
 c.save();c.globalAlpha=.7*(1-v);c.beginPath();c.arc(pt,bar,13+v*25,0,tau);c.strokeStyle='white';c.lineWidth=3*(1-v)+.4;c.stroke();c.restore()
}
for(let h of hits){
 const sign=Math.sign(h.p),col=sign>0?'#ff8858':'#66edff',anchor=sign>0?1039:241,fy=260
 const fade=cap((h.dur+(h.dur?.84:1.65)-h.a)*4),power=Math.abs(h.p)>40?1.3:1
 const pop=1+.135*Math.sin(h.a*16)*Math.exp(-h.a*4)
 const label=h.name+'  '+(sign>0?'+':'−')+(h.dur?Math.abs(h.p)/40+'°':'1')
 c.save();c.globalAlpha=fade;c.translate(anchor,fy-15*(1-fade));c.scale(pop,pop)
 box(-119,-32,238,69,24,ink,ink,4)
 box(-119,-36,238,65,24,sign>0?'#ffe2c1':'#d9fcfa',ink,4)
 if(h.dur)pic(sign>0?12:8,-83,-5,54)
 else{box(-108,-23,48,34,11,'#fffdf7',ink,3);poly([[-98,10],[-98,21],[-84,10]],ink);for(let j=0;j<3;j++)oval(-96+j*12,-6,3,3,ink)}
 txt(label,27,-5,h.dur===10?24:26,ink)
 if(h.dur){box(-98,21,196,7,3.5,'#12333e44');if(h.q>.04)box(-98,21,196*h.q,7,3.5,sign>0?'#f06a44':'#009da7')}
 c.restore()
}
// Gift particles share a single direction, even if several gifts overlap.
if(boost&&direction){
 c.save();c.translate(pt,bar);c.scale(direction,1)
 let len=78+intensity*60
 let trail=c.createLinearGradient(-len,0,0,0)
 trail.addColorStop(0,tint+'00');trail.addColorStop(.78,tint+'cc');trail.addColorStop(1,'#fffdf4')
 poly([[-len,0],[-9,-14],[-9,14]],trail)
 for(let i=0;i<12;i++){
 let v=(u*(1.65+intensity*.53)+i*.38197)%1,px=-15-(1-v)*len,py=Math.sin(i*7.91)*(14+22*(1-v))
 c.save();c.globalAlpha=Math.sin(Math.PI*v)**.7
 line('M'+(px-12)+' '+py+' L'+px+' '+py,tint,3)
 star(px,py,3+i%5,'#fffdf0',v*1.9)
 c.restore()
 }
 c.restore()
}
for(let h of hits){
 let a=h.dur&&h.a>=h.dur?h.a-h.dur:h.a
 if(a>.7)continue
 let v=a/.7,k=1-(1-v)**3
 c.save();c.globalAlpha=(1-v)**1.4;c.beginPath();c.arc(pt,bar,11+37*k,0,tau);c.lineWidth=6*(1-v);c.strokeStyle='#fffbe6';c.stroke()
 for(let i=0;i<10;i++){
 let ang=i*tau/10+.2
 star(pt+Math.cos(ang)*62*k,bar+Math.sin(ang)*42*k,8*(1-v),i%2?'#fff5bd':'white',ang+v)
 }
 c.restore()
}
box(pt-10,bar-23,20,46,10,'#fffdf0',ink,4)
if(boost)box(pt-4,bar-16,8,32,4,hot?'#f47250':'#38bed6')
// Mode always comes from the round, independently of the meter velocity.
function chaseTag(cx,cy,prey,time){
 const dir=prey?-1:1,cycle=time*tau/3,pace=cycle*7
 c.save();c.translate(cx,cy)
 box(-139,-36,278,79,36,prey?'#765590':'#e7a737',ink,5)
 c.save()
 box(-139,-40,278,77,36,prey?grad(-40,77,'#f9e6ff','#cbacf0'):grad(-40,77,'#fff7cf','#ffda65'),ink,5)
 c.clip()
 for(let j=0;j<10;j++){
 let x=dir*(149-((time*200+j*41)%300)),y=-24+(j*19)%52
 box(x-12,y,24+(j%3)*9,3,1.5,'#ffffff83')
 }
 for(let j=0;j<9;j++){
 let x=dir*(150-((time*300+j*37)%300))
 oval(x,31,8+j%4,2,prey?'#987abb':'#ebaf36')
 }
 c.restore()
 const lead=13*Math.sin(cycle),rush=13*Math.sin(cycle-.94)
 for(let k=0;k<2;k++){
 let behind=k===Number(prey),px=(k?1:-1)*64+dir*(behind?rush:lead),phase=pace+(behind?1.9:0)
 let flight=Math.abs(Math.sin(phase*.5)),hop=flight*(k?12:9)
 let size=k?88:96
 oval(px,31,28-flight*7,4,'#39233f40')
 for(let j=0;j<4;j++){
 let q=((phase/tau+j/4)%1)
 c.save();c.globalAlpha=(1-q)*.92
 oval(px-dir*(26+q*36),30-13*q*q,6-3*q,5-2*q,'#fffef3')
 c.restore()
 }
 c.save();c.translate(px,39-hop);c.rotate(dir*(k?.095:.065)*Math.cos(phase))
 c.shadowColor='#26152e55';c.shadowOffsetY=2;c.shadowBlur=1.4
 c.drawImage(cast,k*m,prey?n:0,m,n,-size/2,-size,size,size)
 c.restore()
 }
 c.restore()
}
chaseTag(640,304,run,t)
for(let [i,name,z,ic] of [[1,'LUNA',112,43],[2,'MAX',1168,44],[3,'KIKI',1168,43]]){
 let yy=i===3?656:592
 box(z-94,yy-24,188,52,25,'#e8c192',ink,4);box(z-94,yy-26,188,49,24,'#fff0cc',ink,4)
 oval(z-63,yy-2,21,21,['','#ffce3c','#d4e4ee','#e8ab83'][i],ink,3);txt(i,z-63,yy-3,23,ink);txt(name,z+17,yy-3,23,ink)
}
if(Math.abs(t-20)<.32){
 let p=(t-19.68)/.64
 c.save();c.translate(p*2900-830,0);c.rotate(.16)
 c.fillStyle=ink;c.fillRect(-750,-600,1500,1800);c.fillStyle='#ffe3a6';c.fillRect(-728,-600,1456,1800)
 pic(44,0,360,155);c.restore()
}
}
(async()=>{
const uri=async s=>'data:image/png;base64,'+(await s.png().toBuffer()).toString('base64')
const cast=await uri(sharp('../../Assets/_Project/Resources/RoundResults/SwitchCast.png').resize(800))
const sprites={}
for(let k of ['Header_plate','MVP_card'])sprites[k]=await uri(sharp('../../Assets/_Project/Resources/RoundResults/'+k+'.png'))
for(let i of [4,8,12,40,41,43,44])sprites[i]=await uri(sharp('../../Assets/_Project/Resources/HunterHUD/'+i+'.png'))
const bg=await uri(sharp('../../Logs/CenterCheck/Center1.png').extract({left:247,top:136,width:782,height:440}).resize(1280,720,{fit:"fill"}))
fs.writeFileSync('ChaseMode.html',`<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>牧羊女 · 羊的情绪</title><style>*{box-sizing:border-box}body{margin:0;background:#10172a;color:white;display:grid;place-items:center;min-height:100vh;font:16px system-ui}main{width:min(100vw,1280px)}canvas{width:100%}input{width:95%;margin:2% 2.5%;accent-color:#ffdb35}div{text-align:center}button{border:0;border-radius:24px;background:#293755;color:white;padding:11px 17px;margin:4px;cursor:pointer;font-size:15px}button:first-child{background:#ffd643;color:#121931}</style><main><canvas width=1280 height=720></canvas><input type=range min=0 max=37.99 step=.01 value=0 id=r aria-label="时间"><div><button id=b>暂停</button><button onclick="seek(0)">牧羊女追白羊</button><button onclick="seek(2.8)">弹幕 +1</button><button onclick="seek(4.8)">小礼物 +1°</button><button onclick="seek(9)">持续 +12°</button><button onclick="seek(20)">黑化羊追牧羊女</button><button onclick="seek(28.9)">双方抵消</button><button onclick="seek(32.3)">逆向升温</button></div></main><script>${state.toString()};${paint.toString()};const ui={};for(let [i,u] of Object.entries(${JSON.stringify(sprites)})){ui[i]=new Image;ui[i].src=u}let a=new Image,g=new Image,t=0,last=0,on=true;a.src='${cast}';g.src='${bg}';function seek(v){t=v;on=true}b.onclick=()=>on=!on;r.oninput=()=>{t=+r.value;on=false};function loop(ms){if(on)t=(t+Math.min(.06,(ms-last)/1000))%38;last=ms;r.value=t;b.textContent=on?'暂停':'播放';paint(document.querySelector('canvas').getContext('2d'),a,g,t);requestAnimationFrame(loop)}Promise.all([a.decode(),g.decode(),...Object.values(ui).map(i=>i.decode())]).then(()=>requestAnimationFrame(loop))</script>`)
})()









