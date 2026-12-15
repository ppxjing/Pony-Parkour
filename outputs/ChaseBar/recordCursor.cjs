const fs=require('fs'),{chromium}=require('playwright'),{pathToFileURL}=require('url'),path=require('path')
;(async()=>{let b=await chromium.launch({channel:'chrome',args:['--disable-background-timer-throttling']})
try{let page=await b.newPage({viewport:{width:1280,height:720}});page.on('pageerror',e=>console.log(e.message.slice(0,100)))
await page.goto(pathToFileURL(path.resolve('CursorChase.html')).href)
await page.evaluate(async()=>{await window.ready;on=false;t=0;sync()})
const data=await page.evaluate(async()=>{
 let canvas=document.querySelector('canvas'),c=canvas.getContext('2d'),rec=new MediaRecorder(canvas.captureStream(30),{mimeType:'video/mp4;codecs=avc1.42001f',videoBitsPerSecond:6000000})
 const chunks=[];rec.ondataavailable=e=>chunks.push(e.data);let done=new Promise(r=>rec.onstop=r)
 let cuts=[[0,4],[4,8],[8,14],[19,25],[30,41],[46,50],[62,66.3],[66.5,72.6]],i=0
 rec.start();last=performance.now();t=0;on=true
 await new Promise(resolve=>{function tick(){if(t>=cuts[i][1]){i++;if(i===cuts.length){on=false;resolve();return}seek(cuts[i][0])}requestAnimationFrame(tick)}requestAnimationFrame(tick)})
 rec.stop();await done;let f=new FileReader();return await new Promise(res=>{f.onload=()=>res(f.result.split(',')[1]);f.readAsDataURL(new Blob(chunks))})
})
fs.writeFileSync('CursorChase.mp4',Buffer.from(data,'base64'))
console.log(await page.evaluate(async data=>{let v=document.createElement('video');v.src='data:video/mp4;base64,'+data;await new Promise((r,j)=>{v.onloadeddata=r;v.onerror=j});return [v.videoWidth,v.videoHeight,v.duration]},data))
}finally{await b.close()}})()
