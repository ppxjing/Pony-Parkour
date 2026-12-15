const fs=require('fs'),{chromium}=require('playwright'),{pathToFileURL}=require('url'),path=require('path'),sharp=require('sharp')
;(async()=>{let b=await chromium.launch({channel:'chrome'})
try{let page=await b.newPage();page.on('pageerror',e=>console.log(e.message.slice(0,90)))
await page.goto(pathToFileURL(path.resolve('Percent.html')).href)
await page.evaluate(async()=>{await window.ready;on=false;sync()})
let frames=[]
for(let v of [2.36,5.93,10.77,21.91,45.4,47.88,64.32,69.5]){
let data=await page.evaluate(async v=>{t=v;sync();await Promise.all(Object.values(videos).filter(x=>x.seeking).map(x=>new Promise(r=>x.onseeked=r)))
let canvas=document.querySelector('canvas');paint(canvas.getContext('2d'),a,g,t);return canvas.toDataURL().split(',')[1]},v)
let buf=Buffer.from(data,'base64')
fs.writeFileSync('AIGifts/percent'+v+'.png',buf);frames.push({input:await sharp(buf).resize(480).png().toBuffer(),left:frames.length%2*480,top:Math.floor(frames.length/2)*270})}
console.log(await page.evaluate(()=>stats))
await sharp({create:{width:960,height:1080,channels:3,background:'#000'}}).composite(frames).png().toFile('AIGifts/percentCheck.png')
}finally{await b.close()}})()
