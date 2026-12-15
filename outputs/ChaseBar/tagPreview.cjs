const fs=require('fs'),sharp=require('sharp'),{chromium}=require('playwright'),path=require('path'),{pathToFileURL}=require('url')
;(async()=>{
let browser=await chromium.launch({channel:'chrome'})
try{
let page=await browser.newPage()
await page.goto(pathToFileURL(path.resolve('ChaseMode.html')).href)
let imgs=await page.evaluate(async()=>{
on=false;await Promise.all([a.decode(),g.decode(),...Object.values(ui).map(i=>i.decode())])
const src=document.querySelector('canvas'),out=document.createElement('canvas');out.width=656;out.height=123
const ctx=out.getContext('2d'),frames=[]
for(let i=0;i<60;i++){
 for(let k=0;k<2;k++){
 paint(src.getContext('2d'),a,g,k*21+i/20)
 ctx.drawImage(src,476,233,328,123,k*328,0,328,123)
 }
 frames.push(out.toDataURL().split(',')[1])
}
return frames
})
let raw=await Promise.all(imgs.map(data=>sharp(Buffer.from(data,'base64')).ensureAlpha().raw().toBuffer()))
await sharp(Buffer.concat(raw),{raw:{width:656,height:123*60,channels:4,pageHeight:123}}).gif({delay:50,loop:0,effort:4,dither:.3}).toFile('TwoModes.gif')
console.log((await sharp('TwoModes.gif',{animated:true}).metadata()).pages)
}finally{await browser.close()}
})()

