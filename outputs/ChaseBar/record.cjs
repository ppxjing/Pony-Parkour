const {chromium}=require('playwright'),fs=require('fs'),{pathToFileURL}=require('url'),path=require('path');
(async()=>{
const browser=await chromium.launch({channel:'chrome',args:['--disable-background-timer-throttling']});
try{
const page=await browser.newPage({viewport:{width:1200,height:350}})
await page.goto(pathToFileURL(path.resolve('Duel.html')).href);
await page.evaluate(async()=>{await Promise.all([a.decode(),g.decode()]);on=false})
for(let v of [3.64,12.64,14.8,16.4]){
let data=await page.evaluate(v=>{t=v;let canvas=document.querySelector('canvas');paint(canvas.getContext('2d'),a,g,t);return canvas.toDataURL().split(',')[1]},v)
fs.writeFileSync('check'+v+'.png',Buffer.from(data,'base64'))
}
let data=await page.evaluate(async()=>{
const canvas=document.querySelector('canvas'),ctx=canvas.getContext('2d');
t=9;paint(ctx,a,g,t);
let stream=canvas.captureStream(30),rec=new MediaRecorder(stream,{mimeType:'video/mp4;codecs=avc1.42001f',videoBitsPerSecond:5100000}),chunks=[];
rec.ondataavailable=e=>chunks.push(e.data);
const done=new Promise(res=>rec.onstop=res);
rec.start();let start=performance.now();
await new Promise(res=>{function tick(now){let elapsed=(now-start)/1000;t=(9+elapsed)%18;paint(ctx,a,g,t);if(elapsed<18)requestAnimationFrame(tick);else res()} requestAnimationFrame(tick)});
rec.stop();await done;let f=new FileReader();return await new Promise(res=>{f.onload=()=>res(f.result.split(',')[1]);f.readAsDataURL(new Blob(chunks))})});
fs.writeFileSync('Duel.mp4',Buffer.from(data,'base64'))
console.log(await page.evaluate(async data=>{let video=document.createElement('video');video.src='data:video/mp4;base64,'+data;await new Promise((r,j)=>{video.onloadeddata=r;video.onerror=j});return [video.videoWidth,video.videoHeight,video.duration]},data))
}finally{await browser.close()}
})()

