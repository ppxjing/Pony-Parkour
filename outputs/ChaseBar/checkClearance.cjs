const fs=require('fs'),{createCanvas,loadImage,Path2D}=require('@napi-rs/canvas')
;(async()=>{
const src=fs.readFileSync('below.cjs','utf8')
const cast=await loadImage('../../Assets/_Project/Resources/RoundResults/SwitchCast.png')
const c=createCanvas(1280,720).getContext('2d'),tau=Math.PI*2,m=cast.width/2,n=cast.height/2,ink='#062d33'
const draw=eval('(function(run,t){'+src.slice(src.indexOf('function oval('),src.indexOf('function line('))+src.slice(src.indexOf('function line('),src.indexOf('function heart('))+src.slice(src.indexOf('function chevron('),src.indexOf('function star('))+src.slice(src.indexOf('function chaseBelowMeter()'),src.indexOf('for(let [i,name'))+'})')
let frames=0
for(let run of [true,false])for(let f=0;f<300;f++){
 c.clearRect(390,175,500,210);draw(run,f/30)
 if(new Uint32Array(c.getImageData(587,213,106,55).data.buffer).some(x=>x))throw Error('overlap '+f)
 frames++
}
console.log('checked',frames)
})()

