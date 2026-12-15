const {createCanvas,loadImage,GlobalFonts}=require('@napi-rs/canvas'),fs=require('fs'),{spawnSync}=require('child_process');
GlobalFonts.registerFromPath('C:/Windows/Fonts/comicz.ttf','GameUI');
const src='../../../Assets/_Project/Resources/',im={},ink='#082b32',cream='#fff3d8',gold='#ffcf28'
let c,g;
function init(w,h){c=createCanvas(w,h);g=c.getContext('2d');g.lineJoin='round'}
function pic(n,x,y,w,h){g.drawImage(im[n],x-w/2,y-h/2,w,h)}
function label(s,x,y,size,width,color=ink,edge=0){
g.save();g.font=size+'px "GameUI"';g.textAlign='center';let m=g.measureText(s);g.translate(x,y);g.scale(Math.min(1,width/m.width),1);let b=(m.actualBoundingBoxAscent-m.actualBoundingBoxDescent)/2;
if(edge){g.lineWidth=edge;g.strokeStyle=ink;g.strokeText(s,0,b)}
g.fillStyle=color;g.fillText(s,0,b);g.restore()}
function rect(x,y,w,h,col,r=0){g.fillStyle=col;g.beginPath();g.roundRect(x,y,w,h,r);g.fill()}
async function assets(){
for(const n of [4,10,30,32,38,39,42,43,44,46])im[n]=await loadImage(src+'HunterHUD/'+n+'.png')
im.h=await loadImage(src+'RoundResults/Header_plate.png');im.logo=await loadImage('Media/Hunter-Prey-Logo.png')
for(let n of [2,3,5,8,12,18,21])im['g'+n]=await loadImage('Media/Gifts/'+fs.readdirSync('Media/Gifts').find(f=>+f.slice(0,2)==n))
}
function star(x,y,r,color){
g.save();g.translate(x,y);g.fillStyle=color;g.beginPath();for(let i=0;i<8;i++){let a=i*Math.PI/4,k=i%2?.3:1;g.lineTo(Math.cos(a)*r*k,Math.sin(a)*r*k*1.2)}g.fill();g.restore()}
function fade(x){return Math.min(1,Math.max(0,x))}
function ease(x){x=fade(x);return x*x*(3-2*x)}
let pts=[[0,46],[.31,46],[.56,69],[.72,69],[1.02,28],[1.17,28],[1.41,55],[1.64,55],[1.89,22],[1.95,22],[2.19,-22],[2.24,-22],[2.55,-69],[3.5,-69]]
function val(t){for(let i=1;i<pts.length;i++){let [a,x]=pts[i-1],[b,y]=pts[i];if(t<=b)return x+(y-x)*ease((t-a)/(b-a))}return -69}
function trailer(n){
let t=n/60;g.clearRect(0,0,1920,540)
if(n<204){
g.save();g.translate(960,152-255*ease((t-3.01)/.37));let v=val(t)*1.77;
pic('h',0,-84,393,97);label('CHAT DECIDES',0,-83,36,312)
g.save();g.beginPath();g.roundRect(-395,-36,790,75,35);g.clip()
g.drawImage(im[38],0,0,180,48,-395,-36,396+v,75);g.drawImage(im[38],300,0,180,48,v,-36,396-v,75);g.restore()
pic(39,0,8,828,122)
for(let j=-2;j<=2;j++)rect(-3,j*14-4,6,9,'#2fa0ce',3)
pic(42,v,1,42,112)
for(let j of [-1,1]){let s=1+.13*Math.exp(-(((t-(j<0?.55:2.33))*7)**2));pic(j<0?43:44,j*445,-14,180*s,149*s)}
label('CATCH',-242,0,46,174,ink);label('RUN',242,0,47,153,gold)
g.restore()
for(let [a,name,run,row] of [[.17,'Mia',0,0],[.61,'Leo',1,0],[1.01,'Kai',0,1],[1.61,'Ava',1,0],[1.90,'Bo',1,1],[2.11,'Sam',1,2]]){
let u=t-a;if(u<0||u>.86)continue
g.save();g.globalAlpha=fade(u/.1)*fade((.86-u)/.13);g.translate(name==='Leo'?1690:216,254+row*108-u*40);pic(46,0,0,326,103);pic(run?44:43,-115,6,66,56);label(name,-42,9,33,73);label(run?'RUN':'CATCH',68,9,36,123,run?'#97205d':'#007456');g.restore()}
}else{
let a=t<5.1?3.4:5.15,b=t<5.1?4.96:7.8,u=t-a;if(u<0||t>b)return
g.save();g.globalAlpha=fade(u/.08)*fade((b-t)/.14);g.translate(960,379);let s=1-.24*Math.exp(-12*u)*Math.cos(u*22);g.scale(s,s);g.rotate(-.025);let w=t<5.1?590:810;pic('h',0,0,w,163);label(t<5.1?'RUN WINS!':'NOW YOU’RE THE PREY!',0,3,62,w-142);pic(44,-w/2+13,-1,151,131);g.restore()
}}
const cuts=[[[0,'KEEP MOVING','Use W A S D to steer.',0],[60,'CATCH SHEEP','Touch a sheep to score.',3],[142,'REACH 1,000','Keep catching sheep for points.',2],[192,'STAR BOOST','Get a burst of speed.',2],[268,'SHADOW CLONES','Three helpers for 10 seconds.',8]],[[0,'TYPE RUN','Push the bar toward RUN.',0],[55,'TYPE CATCH','Pull the bar back in time.',0],[131,'THE FLOCK TURNS','Get ready to dodge!',0],[177,'DODGE THE RAMS','Each hit costs points.',0],[240,'DODGE THE RAMS','Each hit costs points.',0],[305,'BOUNCE BUBBLE','Knock charging sheep away.',5]],[[0,'SHADOW CLONES','Three helpers for 10 seconds.',8],[95,'TOY TRAIN','Watch the red tracks!',18],[180,'WAKE THE OWNER','Get the whole flock dancing.',21],[290,'MEADOW MUSIC BOX','One spin can flip the chase.',12]]]
function card(j,i){
const [n,title,desc,gift]=cuts[j][i],bg=g.createLinearGradient(0,0,0,1920);bg.addColorStop(0,'#27616c');bg.addColorStop(.25,'#102b42');bg.addColorStop(.7,'#173043');bg.addColorStop(1,'#195662');rect(0,0,1080,1920,bg)
for(let x=-2200;x<1700;x+=102){g.save();g.translate(x,0);g.rotate(-.48);rect(0,0,46,2700,'#ffffff06');g.restore()}
for(let [x,y,r] of [[93,92,22],[153,192,10],[867,132,19],[951,72,11],[970,209,22],[209,67,8],[118,1775,14],[940,1816,18],[980,1726,10]])star(x,y,r,'#ffe393')
pic('logo',540,121,409,209);pic('h',540,315,866,195);label(title,540,315,73,682)
rect(0,411,1080,15,ink);rect(0,415,1080,8,gold)
rect(0,1420,1080,15,ink);rect(0,1424,1080,8,gold)
if(j===1&&i<3){
g.clearRect(0,626,1080,604)
rect(0,620,1080,6,gold);rect(0,1230,1080,6,gold)
g.save();g.translate(540,535);let v=[-108,65,-130][i];
g.save();g.beginPath();g.roundRect(-395,-36,790,75,35);g.clip()
g.drawImage(im[38],0,0,180,48,-395,-36,396+v,75);g.drawImage(im[38],300,0,180,48,v,-36,396-v,75);g.restore()
pic(39,0,8,828,122)
for(let j=-2;j<=2;j++)rect(-3,j*14-4,6,9,'#2fa0ce',3)
pic(42,v,1,42,112)
for(let j of [-1,1]){let s=1;pic(j<0?43:44,j*445,-14,180*s,149*s)}
label('CATCH',-242,0,46,174,ink);label('RUN',242,0,47,153,gold)
g.restore()

label(['CHAT PUSHES RUN','CHAT FIGHTS BACK','RUN WINS!'][i],540,1328,64,832,cream,9)
}else g.clearRect(0,425,1080,996)
if(gift){rect(440,1327,200,200,ink,100);rect(447,1334,186,186,cream,93);pic('g'+gift,540,1427,180,180)}
pic(46,540,1612,948,226);label(desc,540,1631,57,852)
pic(43,232,1805,108,88);pic(44,848,1805,99,88);label(['HOW TO PLAY','REVERSE THE CHASE','LIVE GIFTS'][j],540,1807,43,476,cream,6)
fs.writeFileSync('p'+j+'-'+i+'.png',c.toBuffer('image/png'))
}
async function run(){await assets();if(process.argv[2]==='wide'){init(1920,540);for(let i=0;i<500;i++){trailer(i);if(!process.stdout.write(Buffer.from(c.data())))await new Promise(y=>process.stdout.once('drain',y))}return}
init(1080,1920);for(let j=0;j<3;j++)for(let i=0;i<cuts[j].length;i++)card(j,i)
init(1920,540);for(let n of [125,265,360]){trailer(n);fs.writeFileSync('w'+n+'.png',c.toBuffer('image/png'))}
fs.writeFileSync('cuts.json',JSON.stringify(cuts))}
async function finish(){await run();const {spawn,spawnSync:sync}=require("child_process");for(let j=1;j<2;j++){let args=['-v','error','-y','-i','../v5/Hunter-Prey/Tutorial-'+(j+1)+'.mp4'];let f=cuts[j].map(([n],i)=>{args.push('-i','p'+j+'-'+i+'.png');return '['+(i?'v'+i:'0:v')+']['+(i+1)+":v]overlay=0:0:enable='between(n,"+n+','+((cuts[j][i+1]?.[0]??10000)-1)+")'[v"+(i+1)+']'});args.push('-filter_complex',f.join(';'),'-map','[v'+f.length+']','-map','0:a','-c:a','copy','-c:v','libx264','-threads','5','-preset','veryfast','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart','Media/Tutorial-'+(j+1)+'.mp4');if(spawnSync(process.env.FF,args,{stdio:'inherit',windowsHide:true}).status)throw Error('encode');console.log(j)}}finish()
