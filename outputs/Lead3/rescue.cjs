const fs=require('fs')
let base=fs.readFileSync('gift.cjs','utf8').split("fs.writeFileSync('gift.html'")[0]
base=base.replace(/ box\(-154,[^]*? oval\(0,0,51/, `
 const hotSide=run?-1:1
 const target=run?'#78fff4':'#ff6281'
 const rim=run?'#1a9daa':'#8d246e'
 box(-212,-39,424,78,38,'#0a192bd9',ink,5)
 box(-211,-39,422,77,38,'#00000000',target,3)
 pic(run?44:43,-159,0,85)
 for(let i=0;i<2;i++)for(let j=0;j<3;j++){
 let x=(i?59:-110)+j*16
 c.globalAlpha=.46+.54*(.5+.5*Math.cos(age*9-j*1.4))
 line('M'+x+' -16 l13 16 -13 16',i?target:'#fff9d8',10)
 }
 c.globalAlpha=1
 c.save();c.translate(165,-2)
 const pulse=Math.sin(age*8)
 c.scale(1+.028*pulse,1+.028*pulse)
 c.shadowColor=target;c.shadowBlur=15
 oval(0,0,52,52,rim,ink,5);c.shadowBlur=0
 oval(0,0,48,48,run?'#a4fffc':'#ff8aaa',target,5)
 if(!run){
 for(let k of [-1,1]){
 c.save();c.scale(k,1)
 let horn=new Path2D('M23 -24 Q56 -23 57 -60 Q31 -39 15 -46 Z')
 c.strokeStyle=ink;c.lineWidth=8;c.stroke(horn);c.fillStyle='#551951';c.fill(horn)
 line('M34 -37 l7 5','#c66696',4);c.restore()
 }
 }else{oval(0,-46,33,8,'#fff8a844',ink,10);oval(0,-46,33,8,'#fff8a844','#ffe24f',5)}
 pic(run?43:44,0,2,110)
 for(let k of [-1,1])star(k*47,35*k,10+3*pulse,'#fff7a9',0)
 c.restore()
 oval(0,0,51`).replace('dir*119*(1-q)','(dir*365-65)*(1-q)').replace('let q=(t-hit)/.25','let q=(t-hit)/.16').replace('const z=(t-broken-.15)/.48','const z=(t-broken-.15)/.48').replace('start??broken','start??broken').replace('Math.ceil(left)','Math.max(1,Math.ceil(left))')
eval(base+";fs.writeFileSync('rescue.html',s)")
const sharp=require('sharp'),assert=require('assert')
;(async()=>{
const browser=await require('playwright').chromium.launch({channel:'chrome'})
try{
let p=await browser.newPage(),errors=[]
p.on('pageerror',e=>errors.push(e.message))
await p.goto(require('url').pathToFileURL(process.cwd()+'/rescue.html').href)
await p.waitForFunction(()=>last>0,null,{timeout:3500})
await p.evaluate(()=>{reset();on=false})
async function frame(v,w){
let [src,...state]=await p.evaluate(([v,w])=>{t=v;draw();let out=document.createElement('canvas');out.width=w;out.height=w*9/16;out.getContext('2d').drawImage(ctx.canvas,0,0,w,out.height);return [out.toDataURL(),run,start,d]},[v,w])
return [Buffer.from(src.split(',')[1],'base64'),state]
}
for(let [v,r,a] of [[1,false,.8],[2.4,false,.8],[3.5,false,null],[7.49,false,4.5],[7.5,true,null],[9.6,true,9],[11.3,true,null],[15,false,null]]){
let [buf,state]=await frame(v,400);assert.deepStrictEqual(state.slice(0,2),[r,a]);fs.writeFileSync(v+'.png',buf)
}
let test=await p.evaluate(()=>{
 reset();on=false;auto=false;t=0;manual(2360);on=false;t=2.99;manual(2000);on=false;t=3;draw()
 let out=[run,start];manual(2400);on=false;t=5.99;draw();out.push(run,start);t=6;draw();out.push(run,start);return out
})
assert.deepStrictEqual(test,[false,null,false,3,true,null])
assert.deepStrictEqual(errors,[])
console.log('passed')
if(process.argv[2]){
await p.evaluate(()=>{reset();on=false})
let frames=[]
for(let i=0;i<120;i++){
let [buf]=await frame(.5+i/15,800)
frames.push(await sharp(buf).removeAlpha().raw().toBuffer())
}
await sharp(Buffer.concat(frames),{raw:{width:800,height:450*120,pageHeight:450,channels:3}}).gif({delay:70,loop:0,effort:2}).toFile('rescue.gif')
}
}finally{await browser.close()}
})()

