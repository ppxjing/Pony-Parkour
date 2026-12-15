const fs=require('fs')
let s=fs.readFileSync('index.html','utf8').replace(/<small>.*?<\/small>/,'').replace('[3.22,1840]','[2,2160],[3.22,1960]').replace('[10.35,2240]','[10,1840],[11,2040]').replace('11.5,1520','12,1520')
.replace('function set(v,at){',`let hit=-8,broken=-8,from=0
function set(v,at){
 if(start!==null&&(run?v>d:v<d)){hit=at;from=d;if(run?v>=2000:v<=2000)broken=at}
`).replace('idx=0;t=0','hit=broken=-8;idx=0;t=0')
.replace('d,raw:d,run','d,raw:d+(from-d)*Math.max(0,1-(t-hit)/.15),run')
.replace(/if\(start===null\)chaseTag[^]*?for\(let \[i,name/, `
const dir=run?1:-1,def=run?'#ff8492':'#65f5ee',danger=run?'#80fff3':'#ff8196'
function present(x,y,k){
 c.save();c.translate(x,y);c.scale(k,k)
 for(let j of [-1,1]){c.save();c.scale(j,1);line('M0 -17 C-44 -21 -23 -55 0 -17',ink,15);line('M0 -17 C-44 -21 -23 -55 0 -17','#ffda3f',8);c.restore()}
 box(-30,-12,60,44,6,def,ink,4);box(-35,-19,70,16,5,def,ink,4);box(-6,-18,12,49,1,'#ffdd51',ink,2)
 pic(run?44:43,0,13,43);c.restore()
}
const z=(t-broken-.15)/.48
if(start===null&&z>=1)chaseTag(640,301,run,t)
else if(start===null&&z>=0){
 c.save();c.translate(640,298)
 for(let i=0;i<10;i++){let a=i*tau/10;c.save();c.rotate(a);c.globalAlpha=1-z;line('M'+(40+55*z)+' -9 l5 13',danger,9);c.restore()}
 oval(0,0,39,39,def,ink,4);line('M-19 0 l13 13 26 -29',ink,10);c.restore()
}else{
 const age=t-(start??broken),left=3-age
 c.save();c.translate(640,298)
 box(-154,-36,308,72,36,'#0d2137cf',ink,4)
 present(dir*119,-2,1+.06*Math.sin(t*12))
 for(let j=0;j<2;j++){c.save();c.scale(-dir,1);c.globalAlpha=.68+.31*Math.cos(t*10-j*2);line('M'+(-82+j*14)+' -10 l8 10 -8 10',def,7);c.restore()}
 pic(run?43:44,-dir*110,0,68)
 oval(0,0,51,51,'#152739',ink,4);oval(0,0,43,43,'#16293b','#485869',8)
 c.beginPath();c.arc(0,0,43,-tau/4,tau*(left/3-.25));c.strokeStyle=danger;c.lineWidth=9;c.stroke()
 txt(Math.ceil(left),-1,1,60,left<=1?'#ffdf58':'white',3)
 c.restore()
 for(let i=1;i*20<Math.abs(pt-640)-10;i++){c.save();c.translate(pt+dir*i*20,171);c.scale(dir,1);line('M-4 -8 l8 8 -8 8',ink,8);line('M-4 -8 l8 8 -8 8',def,4);c.restore()}
}
let q=(t-hit)/.25
if(q>=0&&q<1){let x=640+dir*119*(1-q)+(pt-640)*q,y=296-125*q-65*Math.sin(q*Math.PI);present(x,y,.95-.48*q)}
for(let [i,name`)
.replace('净化 −10°','🎁 🐑 −5°').replace('黑化 +10°','🎁 😈 +5°').replace('d-400','d-200').replace('d+400','d+200')
fs.writeFileSync('gift.html',s)
const sharp=require('sharp')
;(async()=>{
const browser=await require('playwright').chromium.launch({channel:'chrome'})
try{let p=await browser.newPage();p.on('pageerror',e=>console.log(e.message));await p.goto(require('url').pathToFileURL(process.cwd()+'/gift.html').href)
await p.waitForFunction(()=>last>0,null,{timeout:3500})
let frames=[]
for(let i=0;i<56;i++){
let src=await p.evaluate(v=>{on=false;t=v;draw();let out=document.createElement('canvas');out.width=800;out.height=450;out.getContext('2d').drawImage(ctx.canvas,0,0,800,450);return out.toDataURL()},.5+i*.07)
let buf=Buffer.from(src.split(',')[1],'base64');if(i===14)fs.writeFileSync('gift.png',buf)
frames.push(await sharp(buf).removeAlpha().raw().toBuffer())
}
await sharp(Buffer.concat(frames),{raw:{width:800,height:450*56,pageHeight:450,channels:3}}).gif({delay:70,loop:0,effort:2}).toFile('gift.gif')
}finally{await browser.close()}
})()
