const {createCanvas,loadImage,Path2D}=require('@napi-rs/canvas'),fs=require('fs'),{spawn}=require('child_process');
const cv=createCanvas(1920,540),g=cv.getContext('2d'),D='#142035',W='#fff9e8',Y='#ffda47',mint='#58ffdb',red='#ff8598';
let sheep;
function group(x,y,s,r,f){g.save();g.translate(x,y);g.rotate(r);g.scale(s,s);f();g.restore()}
function grad(y,h,...cs){const b=g.createLinearGradient(0,y,0,y+h);cs.forEach((c,i)=>b.addColorStop(i/(cs.length-1),c));return b}
function fill(c,edge,w){if(edge){g.strokeStyle=edge;g.lineWidth=w;g.stroke()}g.fillStyle=c;g.fill()}
function box(x,y,w,h,r,c,e,a){g.beginPath();g.roundRect(x,y,w,h,r);fill(c,e,a)}
function shape(points,c,e,a){g.beginPath();for(let i=0;i<points.length;i+=2)g.lineTo(points[i],points[i+1]);g.closePath();fill(c,e,a)}
function star(x,y,s,c=Y){group(x,y,s,.12,()=>shape([0,-1,.28,-.25,.85,0,.24,.22,0,1,-.25,.22,-.85,0,-.28,-.25],c,D,.22))}
function type(t,x,y,size,c,outline=0,font='Gill Sans Ultra Bold',limit=1550,skew=-.08){
group(x,y,1,0,()=>{g.transform(1,0,skew,1,0,0);g.font=size+'px "'+font+'"';g.textAlign='center';g.textBaseline='alphabetic';let m=g.measureText(t),b=(m.actualBoundingBoxAscent-m.actualBoundingBoxDescent)/2;g.scale(Math.min(1,limit/m.width),1);if(outline){g.lineWidth=outline;g.strokeStyle=D;g.strokeText(t,0,b)}g.fillStyle=c;g.fillText(t,0,b)})}
function clamp(x){return Math.min(1,Math.max(0,x))}
function ease(x){x=clamp(x);return x*x*(3-2*x)}
function pop(x){return 1-Math.exp(-7*x)*Math.cos(x*10)}
function fade(t,a,b){return ease((t-a)/.11)*ease((b-t)/.14)}
let pts=[[0,46],[.31,46],[.56,69],[.72,69],[1.02,28],[1.17,28],[1.41,55],[1.64,55],[1.89,22],[1.95,22],[2.19,-22],[2.24,-22],[2.55,-69],[3.5,-69]]
function val(t){for(let i=1;i<pts.length;i++){let [a,x]=pts[i-1],[b,y]=pts[i];if(t<=b)return x+(y-x)*ease((t-a)/(b-a))}return -99}
function hud(t){
let p=val(t)*1.76;
group(960,135+5*Math.sin(3*t)-210*ease((t-3.04)/.31),1,0,()=>{
box(-216,-96,432,78,34,D,W,6)
type('CHAT DECIDES',0,-70,31,W,0,'Gill Sans Ultra Bold',339)
star(-180,-69,12);star(180,-69,12)
box(-425,-43,850,99,48,'#112032',W,9)
box(-425,-50,850,99,48,D)
g.save();g.beginPath();g.roundRect(-416,-41,832,80,39);g.clip()
for(let i of [0,1]){
let x=i?p:-420,w=i?425-p:p+420
box(x,-44,w,88,0,i?grad(-40,80,'#ff947e','#fa4564','#bb1f54'):grad(-40,80,'#64fdd4','#12caa8','#029796'))
g.save();g.beginPath();g.rect(x,-45,w,90);g.clip()
for(let k=-470;k<500;k+=47){let q=k+(t*75%47)*(i?-1:1);shape([q,-44,q+21,-44,q-16,42,q-37,42],'#ffffff18')}g.restore()
}
box(-400,-37,800,13,7,'#ffffff63');box(-404,26,808,14,7,'#250a4233');g.restore()
type('CATCH',-263,1,40,W,10,'Gill Sans Ultra Bold',175)
type('RUN',265,1,43,W,10)
shape([-18,-52,18,-52,0,-29],W,D,7);shape([-18,52,18,52,0,29],W,D,7)
group(p,0,1,0,()=>{box(-12,-52,24,104,12,grad(-45,90,'#fffabb','#ffdc36','#fa8b12'),D,9);shape([0,-23,19,0,0,23,-19,0],Y,D,6);star(0,0,12,W)})
for(let i of [0,1]){
let a=i?1:-1,hit=Math.exp(-Math.pow((t-(i?2.34:1.42))/.16,2)),sz=1+hit*.17
group(426*a,-3,sz,.06*a*Math.sin(t*6),()=>{box(-60,-55,120,120,60,D,W,7);box(-53,-51,106,106,53,i?'#63345c':'#21bb9e');g.drawImage(sheep[i],-78,-87,156,148)})
}
})
}
function bubble(t,a,name,run,row,col){
let u=t-a;if(u<0||u>.89)return;let k=run?red:mint,side=name==="Leo"?1:-1;
group(name==="Leo"?1690:223,247+row*107-42*u,.86+.14*pop(u*2),side*.035,()=>{
g.globalAlpha=fade(u,0,.89)
box(-155,-39,310,88,42,D,W,6);shape([side*83,31,side*128,61,side*119,19],D,W,6)
box(-154,-40,308,84,42,D)
box(-145,-32,67,67,34,col)
type(name[0],-111,2,35,D,0,'Arial Rounded MT Bold')
type(name,-36,2,29,W,0,'Arial Rounded MT Bold',72,0)
box(10,-27,134,57,28,k)
type(run?'RUN':'CATCH',77,2,run?30:25,D,0,'Gill Sans Ultra Bold',115)
})}
function shout(t,a,b,first){
if(t<a||t>=b)return;let u=t-a;
group(960,365+46*(1-pop(u*2.5))+25*ease((t-b+.2)/.2),(.7+.3*pop(u*2.4))*(first?1:.91),-.043,()=>{
g.globalAlpha=fade(t,a,b)
let w=first?375:610;
for(let side of [-1,1]){
group(side*(w+23+10*Math.sin(u*5)),0,1,0,()=>{for(let k=-1;k<=1;k++)group(0,0,1,k*.54,()=>shape([side*6,-5,side*59,-14,side*59,14,side*6,5],k?Y:W,D,8))})
star(side*(w-30),side*77,17+3*Math.sin(u*7),Y)
}
let parts=first?[['RUN',-203,284,red],['WINS!',158,350,Y]]:[['NOW YOU’RE',-251,606,W],['THE PREY!',325,468,red]]
for(let [txt,x,len,c] of parts){
let size=first?110:94
for(let [y,color,st] of [[13,D,24],[6,'#74405b',21],[0,grad(-44,90,W,c,c),13]])type(txt,x,y,size,color,st,'Gill Sans Ultra Bold',len,-.13)
}
})
}
function frame(n){g.clearRect(0,0,1920,540);g.lineJoin='round';let t=n/60;
if(n<204){hud(t);for(let p of [[.17,'Mia',0,0,'#ffd659'],[.61,'Leo',1,0,'#9ddfff'],[1.01,'Kai',0,1,'#fdadc3'],[1.61,'Ava',1,0,'#cca8ff'],[1.90,'Bo',1,1,'#ffda6c'],[2.11,'Sam',1,2,'#a4e3ff']])bubble(t,...p)}
else {shout(t,3.4,4.97,true);shout(t,5.19,7.8,false)}
}
async function run(){
sheep=await Promise.all(['Happy','Evil'].map(n=>loadImage(n+'_sheep.png')))
if(process.argv[2]=='test'){for(let n of [60,138,232,382]){frame(n);fs.writeFileSync(n+'.png',cv.toBuffer('image/png'))}return}
const pr=spawn(process.env.FF,['-v','error','-y','-i','../v4/Hunter-Prey/Trailer.mp4','-framerate','60','-i','../v4/Run/%04d.jpg','-f','rawvideo','-pix_fmt','rgba','-s','1920x540','-framerate','60','-i','pipe:0','-filter_complex',"[1:v]scale=1920:1080:out_range=tv,format=yuv420p,eq=contrast=1.09:gamma=1.15:saturation=1.19,setsar=1,vignette=PI/5.5[game];[game][2:v]overlay=0:'if(lt(t,3.4),0,540)':shortest=1[play];[0:v]trim=start_frame=500,setpts=PTS-STARTPTS,setsar=1[end];[play][end]concat=n=2:v=1:a=0[out]",'-map','[out]','-map','0:a','-t','10','-c:a','copy','-c:v','libx264','-threads','6','-preset','veryfast','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart','Hunter-Prey/Trailer.mp4'],{stdio:['pipe','ignore','inherit'],windowsHide:true})
for(let n=0;n<500;n++){frame(n);if(!pr.stdin.write(Buffer.from(cv.data())))await new Promise(r=>pr.stdin.once('drain',r))}
pr.stdin.end();pr.on('exit',n=>process.exitCode=n)
}
run()
