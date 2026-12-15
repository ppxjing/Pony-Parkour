const {chromium}=require('playwright'),fs=require('fs'),{pathToFileURL}=require('url'),path=require('path'),sharp=require('sharp')
;(async()=>{
const browser=await chromium.launch({channel:'chrome'})
try{
const page=await browser.newPage({viewport:{width:390,height:844}})
await page.goto(pathToFileURL(path.resolve('Flow.html')).href)
console.log(await page.evaluate(async()=>{await Promise.all([a.decode(),g.decode()]);on=false;for(let i=0;i<3800;i++){
let t=i/100,s=state(t),u=t%20,expected=(t>=20?2820:1090)+(t>=20?-1:1)*(Math.floor(Math.max(0,u-2)*60+1e-7)/10+(u>=3?1:0)+Math.floor(Math.min(3,Math.max(0,u-5))*40/3+1e-7))+(t<20?Math.floor(Math.min(10,Math.max(0,u-9))*48+1e-7):0)
if(Math.abs(expected+(t>33?Math.floor(Math.min(3,t-33)*40/3+1e-7):0)-s.raw)>.001)throw Error('bad '+i)
}
return [state(8).raw,state(19).raw,state(28).raw,state(32).raw,document.body.scrollWidth]}))
let imgs=[]
for(let v of [0.7,2.5,3.24,5.22,12.2,22.6,29.3,34.55]){
let data=await page.evaluate(v=>{t=v;let canvas=document.querySelector('canvas');paint(canvas.getContext('2d'),a,g,t);return canvas.toDataURL().split(',')[1]},v)
let buf=Buffer.from(data,'base64');fs.writeFileSync('Flow-'+v+'.png',buf)
imgs.push({input:await sharp(buf).resize(390).png().toBuffer(),left:imgs.length%2*392,top:Math.floor(imgs.length/2)*221})}
await sharp({create:{width:784,height:884,channels:3,background:'#10172a'}}).composite(imgs).png().toFile('FlowMobile.png')
}finally{await browser.close()}
})()




