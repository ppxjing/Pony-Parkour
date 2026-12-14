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
let {d,run,wait,sec,power,saved,age,receipt,gap}=state(t)
let x=32+1136*(1-d/4000),y=242,team=d<=2000?gold:vio,m=cast.width/2,n=cast.height/2
c.drawImage(bg,0,0,1200,400);c.fillStyle=grad(0,400,'#101a3480','#171e3544','#0f172edb');c.fillRect(0,0,1200,400)
if(wait){
 box(290,8,620,61,30,'#111932ef',team,3)
 txt(run?'NOW: RUN':'NOW: CATCH',442,38,33,run?vio:gold)
 poly([[577,34],[600,34],[600,26],[616,39],[600,52],[600,44],[577,44]],'white')
 txt((run?'CATCH':'RUN')+' IN '+sec+'s',752,38,39,team)
 box(332,74,536,7,4,ink);box(333,75,534*(1-power),5,3,team)
}else txt(saved<1.45?'SAVED! KEEP RUNNING':run?'RUN FROM THE SHEEP!':'CATCH THE SHEEP!',600,43,44,run?vio:gold,10)
box(25,y-5,1150,64,25,ink,'white',4)
c.save();box(31,y,1138,52,20,grad(y,52,'#fff287','#ffd431','#ffa624'));c.clip()
c.fillStyle=grad(y,52,'#cb79ff','#a438ec','#7215bd');c.fillRect(x,y,1200,52)
for(let i=0;i<27;i++)for(let a of [-1,1]){let z=x+a*(i*44+44-(t*124)%44);poly([[z,y+10],[z-13*a,y+26],[z,y+42],[z+12*a,y+42],[z-a,y+26],[z+12*a,y+10]],'#ffffff30')}
c.fillStyle='#fff';c.fillRect(x-4,y,8,52);c.restore()
txt('HELP   '+(4000-d),62,y+27,35,ink,0,'left');txt(d+'   TRICK',1138,y+27,35,'white',0,'right')
poly([[578,308],[600,278],[622,308]],ink);poly([[586,302],[600,284],[614,302]],'white')
c.fillStyle=ink;c.fillRect(598,y+4,4,42)
let jump=age<.48?Math.sin(age/.48*Math.PI):0
for(let k=0;k<2;k++){
 let a=t*2.25*tau+k*2.3,side=k?1:-1,dir=run?-1:1,loser=run===!!k
 let size=k?145:153,dist=wait?(loser?91+24*power:88-14*power):87+5*Math.cos(a)
 let px=x+side*dist+(wait&&loser?3*Math.sin(t*49):0),lift=wait?(loser?2:6)*Math.abs(Math.sin(t*6)):11*Math.abs(Math.sin(a))+12*jump
 c.save();c.translate(px,y-3);c.scale(1,.12);c.beginPath();c.arc(0,0,46,0,tau);c.fillStyle='#13132b66';c.fill();c.restore()
 if(!wait)for(let j=0;j<4;j++){let u=(a/tau+j/4)%1;c.beginPath();c.arc(px-dir*(34+50*u),y-5-19*u*u,8*(1-u),0,tau);c.fillStyle='#fff6d9c0';c.fill()}
 c.save();c.translate(px,y+2-lift)
 c.rotate(wait?(loser?side*.1:-side*(.06+.04*Math.sin(t*7))):dir*.06*Math.sin(a*2))
 c.shadowColor=wait&&!loser?team:'#13193088';c.shadowBlur=wait&&!loser?16:4;c.shadowOffsetY=3
 let dark=wait?(run?1-power:power):Number(run)
 if(k){
 if(wait&&dark<.5)c.scale(-1,1)
 c.filter=dark===0?'none':dark<.5?'sepia('+dark*1.8+') hue-rotate(245deg) saturate('+(1+dark*4)+')':'saturate('+(dark*2-1)+') brightness('+(1+1.65*(1-dark))+')'
 c.drawImage(cast,m,dark<.5?0:n,m,n,-size/2,-size,size,size)
 }else{
 if(wait&&!run)c.scale(-1,1)
 c.drawImage(cast,0,(wait?!run:run)?n:0,m,n,-size/2,-size,size,size)
 }
 c.restore()
 if(wait&&loser){
 for(let j=0;j<3;j++){let u=(t*2+j/3)%1;c.save();c.globalAlpha=1-u;c.translate(px+side*(57+30*u),y-91+u*u*36);c.rotate(side*.6);box(-4,-10,9,20,5,'#78edff',ink,2);c.restore()}
 }
 if(wait&&k&&Math.abs(power-.5)<.04){c.save();c.globalAlpha=1-Math.abs(power-.5)/.04;c.shadowBlur=26;c.shadowColor=team;c.fillStyle='#fff';c.beginPath();c.arc(px,y-64,62,0,tau);c.fill();c.restore()}
}
if(wait){
 c.save();c.translate(x,174);c.scale(run?1:-1,1)
 for(let j=0;j<2;j++){let z=j*20-17+4*Math.sin(t*10);poly([[z,-18],[z+17,0],[z,18],[z+10,18],[z+27,0],[z+10,-18]],team)}c.restore()
}
if(receipt&&receipt[0]<.84){let [u,p]=receipt;c.save();c.globalAlpha=Math.min(1,(.84-u)*5);txt((p>0?'MAX':'LUNA')+' +480',p>0?1010:190,191-u*42,36,p>0?vio:gold,8);c.restore()}
for(let j=0;j<8;j++){let u=(t*1.8+j*.31)%1,ang=j*2.4,r=6+u*(jump?95:34);c.save();c.translate(x+Math.cos(ang)*r,268+Math.sin(ang)*r);c.rotate(ang+t);c.scale(1-u,1-u);poly([[0,-14],[3,-3],[9,0],[3,3],[0,14],[-3,3],[-9,0],[-3,-3]],'#fff');c.restore()}
let action=wait?(run?'TRICK':'HELP'):(run?'HELP':'TRICK')
txt(action+' +'+gap+(wait?' TO CANCEL':run?' TO CATCH':' TO RUN'),600,352,31,action==='HELP'?gold:vio,8)
for(let [i,name,z,col] of [[1,'LUNA',37,gold],[2,'MAX',1005,vio],[3,'KIKI',204,gold]]){
 box(z,326,156,54,26,'#111c35ee',col,2);c.save();c.beginPath();c.arc(z+27,353,21,0,tau);c.clip();c.fillStyle=col;c.fillRect(z,330,50,46);c.drawImage(cast,i===1?0:m,i===2?n:0,m,n,z+2,330,48,48);c.restore();txt(i+' '+name,z+97,354,21,'white')}
}
(async()=>{
const uri=async s=>'data:image/png;base64,'+(await s.png().toBuffer()).toString('base64')
const cast=await uri(sharp('../../Assets/_Project/Resources/RoundResults/SwitchCast.png').resize(800))
const bg=await uri(sharp('../../Logs/CenterCheck/Center1.png').extract({left:244,top:137,width:1020,height:340}).resize(1200,400).blur(4))
fs.writeFileSync('ChaseV3.html',`<!doctype html><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>牧羊女 · 推条预览</title><style>*{box-sizing:border-box}body{margin:0;background:#10172a;color:white;display:grid;place-items:center;min-height:100vh;font:16px system-ui}main{width:min(100vw,1200px)}canvas{width:100%}input{width:95%;margin:2% 2.5%;accent-color:#ffdb35}div{text-align:center}button{border:0;border-radius:24px;background:#293755;color:white;padding:11px 17px;margin:4px;cursor:pointer;font-size:15px}button:first-child{background:#ffd643;color:#121931}</style><main><canvas width=1200 height=400></canvas><input type=range min=0 max=25.99 step=.01 value=0 id=r aria-label="时间"><div><button id=b>暂停</button><button onclick="seek(3.48)">抓羊倒计时</button><button onclick="seek(8)">牧羊女追羊</button><button onclick="seek(13)">逃跑倒计时</button><button onclick="seek(17)">黑羊追人</button><button onclick="seek(21)">看挽回</button></div></main><script>${state.toString()};${paint.toString()};let a=new Image,g=new Image,t=0,last=0,on=true;a.src='${cast}';g.src='${bg}';function seek(v){t=v;on=true}b.onclick=()=>on=!on;r.oninput=()=>{t=+r.value;on=false};function loop(ms){if(on)t=(t+Math.min(.06,(ms-last)/1000))%26;last=ms;r.value=t;b.textContent=on?'暂停':'播放';paint(document.querySelector('canvas').getContext('2d'),a,g,t);requestAnimationFrame(loop)}Promise.all([a.decode(),g.decode()]).then(()=>requestAnimationFrame(loop))</script>`)
})()

