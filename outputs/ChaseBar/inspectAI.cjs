const fs=require('fs'),{chromium}=require('playwright'),{pathToFileURL}=require('url'),path=require('path')
;(async()=>{let b=await chromium.launch({channel:'chrome',args:['--allow-file-access-from-files']})
try{let p=await b.newPage();await p.goto(pathToFileURL(path.resolve('ChaseMode.html')).href)
const r=await p.evaluate(async()=>{
on=false
let out=document.createElement('canvas');out.width=960;out.height=10*110;let c=out.getContext('2d'),info=[]
for(let i=0;i<10;i++){let v=document.createElement('video');v.muted=true;v.src='AIGifts/'+i+'.mp4'
await new Promise((res,rej)=>{v.onloadeddata=res;v.onerror=rej})
info.push([i,v.videoWidth,v.videoHeight,v.duration,v.webkitAudioDecodedByteCount])
for(let j=0;j<5;j++){let sec=v.duration*[.05,.24,.48,.74,.94][j];await new Promise(res=>{v.onseeked=res;v.currentTime=sec});c.drawImage(v,j*192,i*110,192,108)}
}
return [info,out.toDataURL('image/jpeg',.91).split(',')[1]]})
console.log(r[0]);fs.writeFileSync('AIGifts/frames.jpg',Buffer.from(r[1],'base64'))}finally{await b.close()}})()

