const {createCanvas,loadImage}=require('@napi-rs/canvas'),sharp=require('sharp'),fs=require('fs');
function paint(c,cast,bg,t){
const w=1200,h=350, ink='#142039',gold='#ffda38',vio='#be60ff',tau=Math.PI*2;
function box(x,y,a,b,r,f,s,l=3){c.beginPath();c.roundRect(x,y,a,b,r);c.fillStyle=f;c.fill();if(s){c.lineWidth=l;c.strokeStyle=s;c.stroke()}}
function txt(str,x,y,size,col='#fff',outline=0,align='center'){c.font='italic 900 '+size+'px "Arial Black",Arial,sans-serif';c.textAlign=align;c.textBaseline='middle';c.lineJoin='round';if(outline){c.strokeStyle=ink;c.lineWidth=outline;c.strokeText(str,x,y)}c.fillStyle=col;c.fillText(str,x,y)}
function grad(y,n,...colors){let g=c.createLinearGradient(0,y,0,y+n);colors.forEach((a,i)=>g.addColorStop(i/(colors.length-1),a));return g}
function poly(p,f){c.beginPath();p.forEach(([x,y])=>c.lineTo(x,y));c.closePath();c.fillStyle=f;c.fill()}
let phase=t%9,rev=t>=9,sg=rev?-1:1;
let steps=[[.3,40],[1.25,480],[2.03,480],[2.82,-40]],d=1520;
let run=(v)=>Math.max(0,Math.min(1,v)),ease=v=>run(v)**2*(3-2*run(v));
for(let [at,p] of steps)d+=p*ease((phase-at)/.68);
d=Math.round(d);if(rev)d=4000-d;
let x=32+1136*(1-d/4000),cross=1.25+.68*(rev ? .8215 : .8238),wait=phase>=cross&&phase<cross+5,flip=phase>=cross+5,left=rev!==flip,age=phase-cross-5;
c.drawImage(bg,0,0,w,h);c.fillStyle=grad(0,350,'#13132866','#1721407a','#111b35e6');c.fillRect(0,0,w,h);
let msg=wait?((rev?'CATCH IN ':'RUN IN ')+Math.ceil(-age)+'s'):flip?(left?'RUN AWAY!':'CATCH THE SHEEP!'):(left?'RUN':'CATCH');
txt(msg,600,34,34,wait?(rev?'#ffdf52':'#f2bfff'):left?'#f1cfff':'#fff2a1',8);
let y=176;
if(wait){
let f=run(1+age/5),hue=rev?gold:'#e5a1ff';
box(485,55,230,7,4,ink);box(486,56,228*(1-f),5,2,hue)
}
box(25,y-6,1150,78,30,'#0c102784');box(28,y-5,1144,74,29,ink,'#fff',4);
c.save();box(33,y,1134,64,23,grad(y,64,'#ffe987','#ffd332','#ffa91e'));c.clip();
c.fillStyle=grad(y,64,'#df9bff','#b251f0','#8320ca');c.fillRect(x,y,1160,64);
for(let i=0;i<25;i++)for(let a of [-1,1]){let z=x+a*(i*43+43-(t*110)%43);poly([[z,y+13],[z-15*a,y+32],[z,y+51],[z+12*a,y+51],[z-3*a,y+32],[z+12*a,y+13]],'#ffffff38')}
box(40,y+3,1120,6,3,'#ffffff72');c.fillStyle='#fff';c.fillRect(x-4,y,8,64);c.restore();
txt('CATCH   '+(4000-d),74,210,34,ink,0,'left');txt(d+'   RUN',1126,210,34,'white',0,'right');
c.fillStyle=ink;c.fillRect(598,y+6,4,52);
poly([[581,249],[600,228],[619,249]],ink);poly([[588,247],[600,234],[612,247]],'#fff');
txt('FLIP',600,266,20,'white',5);
let jump=age>=0&&age<.49?Math.sin(age/.49*Math.PI):0;
if(wait){
let power=run(1+age/5),hue=rev?gold:'#e5a1ff';
for(let k=0;k<2;k++){
let s=k?103:110,side=k?1:-1,px=x+side*(91-15*power+2*Math.sin(t*9)),m=cast.width/2,n=cast.height/2;
c.save();c.translate(px,y-1);c.scale(1,.13);c.beginPath();c.arc(0,0,41,0,tau);c.fillStyle='#21193180';c.fill();c.restore();
c.save();c.translate(px,y-1);c.scale(1,1+.024*Math.sin(t*9));c.rotate(-side*(.08+power*.055));
c.shadowColor=hue;c.shadowBlur=6+power*15;
if(k){
let dark=rev?1-power:power;
if(dark<.5)c.scale(-1,1);
c.filter=dark<.5?'sepia('+dark*1.8+') hue-rotate(245deg) saturate('+(1+dark*5)+')':'saturate('+(dark*2-1)+') brightness('+(1+1.65*(1-dark))+')';
c.drawImage(cast,m,dark<.5?0:n,m,n,-s/2,-s,s,s);
}else c.drawImage(cast,0,0,m,n,-s/2,-s,s,s);
c.restore();
}
for(let j=0;j<12;j++){let u=(t*1.45+j*.381)%1;c.save();c.globalAlpha=Math.sin(Math.PI*u);c.translate(x+Math.sin(j*64)*36*(1-u),169-95*u);c.rotate(j+t);box(-2,-5,4,10,2,hue);c.restore()}
c.save();c.translate(x,121);let p=1+.08*Math.sin(t*11);c.scale(p,p);txt('VS',0,0,25,hue,6);c.restore();
if(Math.abs(power-.5)<.045){c.save();c.globalAlpha=1-Math.abs(power-.5)/.045;c.translate(x+84,124);c.fillStyle='#fff';c.shadowColor=hue;c.shadowBlur=22;c.beginPath();c.arc(0,0,44,0,tau);c.fill();c.restore()}
}else for(let k=0;k<2;k++){
let a=t*tau*2.55+k*2.4,dir=left?-1:1,px=x+(k?1:-1)*(63+6*Math.sin(a)+jump*16),s=k?111:124,py=y-s+10-11*Math.abs(Math.sin(a))-jump*12;
c.save();c.translate(px,y+1);c.scale(1,.12);c.beginPath();c.arc(0,0,39,0,tau);c.fillStyle='#24142566';c.fill();c.restore();
for(let j=0;j<4;j++){let u=(a/tau+j/4)%1;c.beginPath();c.arc(px-dir*(30+48*u),y-3-15*u*u,7*(1-u),0,tau);c.fillStyle='#fff6d9d0';c.fill()}
c.save();c.translate(px,py+s*.5);c.rotate(dir*(.055*Math.sin(a*2)+jump*.13));let m=cast.width/2,n=cast.height/2;
c.shadowColor='#16172980';c.shadowBlur=4;c.shadowOffsetY=3;c.drawImage(cast,k*m,left?n:0,m,n,-s/2,-s/2,s,s);c.restore();
if(k&&!left)for(let j=0;j<2;j++){let v=(t*3+j*.5)%1;c.beginPath();c.arc(px+15-v*38,py+51+v*v*17,5*(1-v),0,tau);c.fillStyle='#6de4ff';c.fill()}
}
for(let [at,p] of steps){let u=(phase-at)/1.15;if(u<0||u>1)continue;let q=p*sg>0; c.save();c.globalAlpha=run((1-u)*5);txt((q?'MAX':'LUNA')+'  +'+Math.abs(p),q?1000:200,134-33*u,30,q?'#f2c0ff':'#fff192',7);c.restore()}
for(let j=0;j<9;j++){let u=(t*1.9+j*.31)%1,ang=j*2.4,r=6+u*(jump?120:38);c.save();c.translate(x+Math.cos(ang)*r,206+Math.sin(ang)*r);c.rotate(ang+t);c.scale(1-u,1-u);poly([[0,-13],[3,-3],[9,0],[3,3],[0,13],[-3,3],[-9,0],[-3,-3]],'#fff');c.restore()}
let gap=wait?(rev?2001-d:d-2000):left?d-2000:2001-d;
txt(wait?gap+(rev?' TO KEEP RUNNING':' TO KEEP CATCHING'):Math.abs(gap)+' TO FLIP',600,311,27,'#fff',6);
for(let [i,name,z,col] of [[1,'LUNA',61,gold],[2,'MAX',993,vio],[3,'KIKI',247,gold]]){
box(z-15,282,166,53,26,'#121e36d9',col,2);c.save();c.beginPath();c.arc(z+12,308,21,0,tau);c.clip();c.fillStyle=col;c.fillRect(z-10,286,44,44);let m=cast.width/2,n=cast.height/2;c.drawImage(cast,i===1?0:m,i===2?n:0,m,n,z-12,286,48,48);c.restore();txt(i+'  '+name,z+89,309,20,'white')}
}
(async()=>{
let folder='../../Assets/_Project/Resources/RoundResults/';
let cast=await loadImage(await sharp(folder+'SwitchCast.png').resize(640).png().toBuffer());
let bg=await loadImage(await sharp('../../Logs/CenterCheck/Center1.png').extract({left:244,top:137,width:1020,height:298}).resize(1200,350).blur(4).png().toBuffer());
let canvas=createCanvas(1200,350),c=canvas.getContext('2d');
const uri=i=>{let a=createCanvas(i.width,i.height);a.getContext('2d').drawImage(i,0,0);return a.toDataURL()};
fs.writeFileSync('Duel.html',`<!doctype html><meta charset=utf-8><title>Chase · PK</title><style>body{background:#11192c;margin:0;display:grid;place-content:center;height:100vh}canvas{width:min(100vw,1440px)}input{width:100%;accent-color:#ffd545}button{color:white;border:none;background:#293653;border-radius:20px;padding:10px 24px;cursor:pointer}div{text-align:center;margin:18px}</style><canvas width=1200 height=350></canvas><div><button id=b>暂停 / 播放</button> <button onclick="t=0">牧羊女追羊</button> <button onclick="t=12.64">抓羊倒计时</button> <button onclick="t=9">黑化羊追人</button></div><input type=range min=0 max=17.99 step=.01 value=0 id=r><script>${paint.toString()};let a=new Image,g=new Image,t=0,last=0,on=true;a.src='${uri(cast)}';g.src='${uri(bg)}';b.onclick=()=>on=!on;r.oninput=()=>t=+r.value;function loop(ms){if(on)t=(t+Math.min(.06,(ms-last)/1000))%18;last=ms;r.value=t;paint(document.querySelector('canvas').getContext('2d'),a,g,t);requestAnimationFrame(loop)}Promise.all([a.decode(),g.decode()]).then(()=>requestAnimationFrame(loop))</script>`);
})();
