const {chromium}=require('playwright'),fs=require('fs')
;(async()=>{const b=await chromium.launch({channel:'chrome'})
try{let p=await b.newPage();let frame=await p.evaluate(async src=>{
let v=document.createElement('video');v.src='data:video/mp4;base64,'+src;await new Promise((r,j)=>{v.onloadeddata=r;v.onerror=j})
let a=document.createElement('canvas');a.width=960;a.height=532;let ctx=a.getContext('2d')
for(let [i,t] of [2.39,6.05,10.94,17.06,25.86,33.36,37.35,37.67].entries()){await new Promise((r,j)=>{v.onseeked=r;v.onerror=j;v.currentTime=t});ctx.drawImage(v,0,0,1280,350,(i%2)*480,Math.floor(i/2)*133,480,131)}
return a.toDataURL().split(',')[1]
},fs.readFileSync('BarReel.mp4').toString('base64'));fs.writeFileSync('BarReview.png',Buffer.from(frame,'base64'))}finally{await b.close()}})()


