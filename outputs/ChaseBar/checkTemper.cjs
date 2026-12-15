const {chromium}=require('playwright'),fs=require('fs'),{pathToFileURL}=require('url'),path=require('path'),sharp=require('sharp')
;(async()=>{
const browser=await chromium.launch({channel:'chrome'})
try{
const page=await browser.newPage({viewport:{width:390,height:844}})
await page.goto(pathToFileURL(path.resolve('Temper.html')).href)
console.log(await page.evaluate(async()=>{await Promise.all([a.decode(),g.decode()]);on=false;let changes=[],prev='';
for(let i=0;i<2750;i++){let s=state(i/100),id=s.run+' '+s.wait;if(id!==prev){changes.push([i/100,id,s.d]);prev=id}
if(s.wait!==((s.d<=2000)===s.run)||s.gap<1||s.wait&&(s.sec<1||s.sec>5))throw Error('bad '+i)}
return [changes,document.body.scrollWidth]}))
let imgs=[]
for(let v of [0,4.4,6.1,10.8,11.36,14.45,16.05,24.94]){
let data=await page.evaluate(v=>{t=v;let canvas=document.querySelector('canvas');paint(canvas.getContext('2d'),a,g,t);return canvas.toDataURL().split(',')[1]},v)
let buf=Buffer.from(data,'base64');fs.writeFileSync('Temper-'+v+'.png',buf)
imgs.push({input:await sharp(buf).resize(390).png().toBuffer(),left:imgs.length%2*392,top:Math.floor(imgs.length/2)*221})}
await sharp({create:{width:784,height:884,channels:3,background:'#10172a'}}).composite(imgs).png().toFile('TemperMobile.png')
}finally{await browser.close()}
})()




