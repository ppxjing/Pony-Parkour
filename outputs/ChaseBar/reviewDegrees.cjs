const {chromium}=require('playwright'),fs=require('fs')
;(async()=>{const b=await chromium.launch({channel:'chrome'})
try{let p=await b.newPage();let frame=await p.evaluate(async src=>{
let v=document.createElement('video');v.src='data:video/mp4;base64,'+src;await new Promise((r,j)=>{v.onloadeddata=r;v.onerror=j})
let a=document.createElement('canvas');a.width=900;a.height=648;let ctx=a.getContext('2d')
for(let [i,t] of [32.6,34.55,36.6].entries()){await new Promise((r,j)=>{v.onseeked=r;v.onerror=j;v.currentTime=t});ctx.drawImage(v,48,0,1184,320,0,i*216,900,214)}
return a.toDataURL().split(',')[1]
},fs.readFileSync('Degrees.mp4').toString('base64'));fs.writeFileSync('Direction.png',Buffer.from(frame,'base64'))}finally{await b.close()}})()
