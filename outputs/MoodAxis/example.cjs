const fs=require("fs"),sharp=require("sharp")
;(async()=>{
const files=fs.readdirSync("frames").filter(n=>n.endsWith(".png") && fs.statSync("frames/"+n).mtimeMs>=fs.statSync("frames/0000.png").mtimeMs).sort()
const imgs=files.slice(-35).map(n=>"frames/"+n)
await sharp(imgs,{join:{animated:true}}).gif({delay:files.slice(-35).map((_,i)=>i===34?1400:110),effort:3,colours:192,dither:.18}).toFile("PK.gif")
console.log((await sharp("PK.gif").metadata()).pages)
})()

