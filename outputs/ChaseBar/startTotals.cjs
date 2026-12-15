const sharp=require('sharp')
;(async()=>{
let list=[]
for(const [i,t] of [0,3.5,7.5,11.5].entries()){
let input=await sharp('AIGifts/totals'+t+'.png').extract({left:0,top:0,width:1280,height:408}).resize(600).png().toBuffer()
list.push({input,left:0,top:i*195})
}
await sharp({create:{width:600,height:778,channels:3,background:'#152733'}}).composite(list).png().toFile('TotalsStart.png')
})()
