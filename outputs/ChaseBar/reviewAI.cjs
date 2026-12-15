const {chromium}=require('playwright'),fs=require('fs')
;(async()=>{const b=await chromium.launch({channel:'chrome'})
try{let p=await b.newPage();let frame=await p.evaluate(async src=>{
let v=document.createElement('video');v.src='data:video/mp4;base64,'+src;await new Promise((r,j)=>{v.onloadeddata=r;v.onerror=j})
let a=document.createElement('canvas');a.width=960;a.height=1080;let ctx=a.getContext('2d')
for(let [i,t] of [1.96,5.8,10.7,16.83,25.55,32.95,36.95,38.28].entries()){await new Promise((r,j)=>{v.onseeked=r;v.onerror=j;v.currentTime=t});ctx.drawImage(v,0,0,1280,720,(i%2)*480,Math.floor(i/2)*270,480,270)}
return a.toDataURL().split(',')[1]
},fs.readFileSync('GiftReel.mp4').toString('base64'));fs.writeFileSync('GiftReview.png',Buffer.from(frame,'base64'))}finally{await b.close()}})()

