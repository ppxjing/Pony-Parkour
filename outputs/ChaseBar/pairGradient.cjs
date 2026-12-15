const {chromium}=require('playwright'),fs=require('fs'),{pathToFileURL}=require('url'),path=require('path'),sharp=require('sharp')
;(async()=>{let b=await chromium.launch({channel:'chrome'})
try{let p=await b.newPage();await p.goto(pathToFileURL(path.resolve('Gradient.html')).href)
let frames=await p.evaluate(async()=>{await window.ready;on=false;sync()
let a1=document.querySelector('canvas'),out=document.createElement('canvas');out.width=672;out.height=556
const ctx=out.getContext('2d'),arr=[]
for(let i=0;i<46;i++){
for(let j=0;j<2;j++){
let v=(j?72.8:25.2)+i/20
paint(a1.getContext('2d'),a,g,v)
ctx.drawImage(a1,0,0,1280,530,0,278*j,672,278)
}
arr.push(out.toDataURL().split(',')[1])
}return arr})
let data=await Promise.all(frames.map(x=>sharp(Buffer.from(x,'base64')).ensureAlpha().raw().toBuffer()))
await sharp(Buffer.concat(data),{raw:{width:672,height:556*46,pageHeight:556,channels:4}}).gif({delay:50,loop:0,effort:2,dither:0}).toFile('GradientPair.gif')
console.log((await sharp('GradientPair.gif',{animated:true}).metadata()).pages)
}finally{await b.close()}})()


