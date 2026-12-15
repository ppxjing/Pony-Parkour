const sharp=require("sharp"),fs=require("fs")
;(async()=>{
 const sheets=[[4,5,10],[11,12,13],[3,6,18]]
 for(let i=0;i<sheets.length;i++){
 const rows=[]
 for(let n of sheets[i]){
 const input=await sharp('frame'+n+'.png').extract({left:0,top:0,width:640,height:142}).png().toBuffer()
 rows.push({input,left:0,top:rows.length*146})
 }
 await sharp({create:{width:640,height:434,channels:3,background:'#092d33'}}).composite(rows).png().toFile(['compare','limit','small'][i]+'.png')
 }
 const files=fs.readdirSync("frames").filter(n=>n.endsWith(".png") && fs.statSync("frames/"+n).mtimeMs>=fs.statSync("frames/0000.png").mtimeMs).sort()
 await sharp(files.map(n=>'frames/'+n),{join:{animated:true}}).gif({delay:110,effort:2,dither:.14,colours:192}).toFile('Score.gif')
 console.log((await sharp('Score.gif').metadata()).pages)
})()
