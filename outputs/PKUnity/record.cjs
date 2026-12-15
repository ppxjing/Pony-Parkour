const {chromium}=require("playwright"), fs=require("fs")
;(async()=>{
const browser=await chromium.launch({channel:"chrome",args:["--disable-background-timer-throttling"]})
try{
const p=await browser.newPage()
const files=fs.readdirSync("frames").filter(n=>n.endsWith(".png") && fs.statSync("frames/"+n).mtimeMs>=fs.statSync("frames/0000.png").mtimeMs).sort()
await p.evaluate(()=>window.framesPK=[])
for(let i=0;i<files.length;i+=10){
 const data=files.slice(i,i+10).map(n=>fs.readFileSync("frames/"+n,"base64"))
 await p.evaluate(async d=>{for(const b of d){const im=new Image();im.src="data:image/png;base64,"+b;await im.decode();framesPK.push(im)}},data)
}
const result=await p.evaluate(async()=>{
 const c=document.createElement("canvas");c.width=640;c.height=360
 const ctx=c.getContext("2d");ctx.drawImage(framesPK[0],0,0)
 const rec=new MediaRecorder(c.captureStream(30),{mimeType:"video/mp4;codecs=avc1.42001f",videoBitsPerSecond:3400000})
 const chunks=[];rec.ondataavailable=e=>chunks.push(e.data)
 const done=new Promise(resolve=>rec.onstop=resolve)
 rec.start()
 for(const f of framesPK){ctx.drawImage(f,0,0);await new Promise(r=>setTimeout(r,108))}
 rec.stop();await done
 const file=new Blob(chunks,{type:"video/mp4"}),v=document.createElement("video")
 v.src=URL.createObjectURL(file)
 await new Promise((ok,no)=>{v.onloadeddata=ok;v.onerror=no})
 const b=await new Promise(r=>{let rd=new FileReader();rd.onload=()=>r(rd.result.split(",")[1]);rd.readAsDataURL(file)})
 return {b,w:v.videoWidth,h:v.videoHeight,t:v.duration}
})
console.log(result.w,result.h,result.t);fs.writeFileSync("PK.mp4",Buffer.from(result.b,"base64"))
}finally{await browser.close()}
})()
