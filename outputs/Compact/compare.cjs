const sharp=require('sharp');
(async()=>{
 const rows=[];
 for(let dir of ['PKUnity','Compact']){
  const input=await sharp('../'+dir+'/frame2.png').extract({left:0,top:0,width:640,height:202}).png().toBuffer();
  rows.push({input,left:0,top:rows.length*207})
 }
 await sharp({create:{width:640,height:409,channels:3,background:'#092d33'}}).composite(rows).png().toFile('compare.png')
})()
