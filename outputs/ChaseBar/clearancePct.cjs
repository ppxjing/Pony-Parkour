const fs=require('fs'),{createCanvas,loadImage,Path2D}=require('@napi-rs/canvas')
;(async()=>{
const src=fs.readFileSync('percent.cjs','utf8')
const cast=await loadImage('../../Assets/_Project/Resources/RoundResults/SwitchCast.png')
const c=createCanvas(1280,720).getContext('2d'),tau=Math.PI*2,m=cast.width/2,n=cast.height/2,ink='#062d33'
const draw=eval('(function(run,t,pt){'+src.slice(src.indexOf('function oval('),src.indexOf('function line('))+src.slice(src.indexOf('function line('),src.indexOf('function heart('))+src.slice(src.indexOf('function chevron('),src.indexOf('function star('))+src.slice(src.indexOf('function chaseBelowMeter()'),src.indexOf('for(let [i,name'))+'})')
let frames=0,bottom=0,peak=0
for(let pt of [198,640,1082])for(let run of [true,false])for(let f=0;f<150;f++){
 c.clearRect(0,175,1280,260);draw(run,f/30,pt)
 if(new Uint32Array(c.getImageData(pt-198,212,396,49).data.buffer).some(x=>x))throw Error('label overlap '+f)
 if(new Uint32Array(c.getImageData(pt-198,405,396,28).data.buffer).some(x=>x)){bottom++;for(let x of new Uint32Array(c.getImageData(pt-198,405,396,28).data.buffer))peak=Math.max(peak,x>>>24)}
 frames++
}
console.log('checked',frames,'bottom',bottom,'maxAlpha',peak)
})()


