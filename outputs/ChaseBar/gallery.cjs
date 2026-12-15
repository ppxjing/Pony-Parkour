const {createCanvas,loadImage}=require('@napi-rs/canvas'),fs=require('fs')
;(async()=>{let c=createCanvas(1150,245),g=c.getContext('2d');g.fillStyle='#fff5de';g.fillRect(0,0,1150,245)
for(let [i,[t,x,name,col]] of [[0,322,'幸福','#71dbff'],[2,428,'开心','#86e5c4'],[4.4,640,'不耐烦','#ffce79'],[6.1,746,'生气','#ff9959'],[10.8,958,'暴怒','#f24655']].entries()){
let a=await loadImage('Emotion-'+t+'.png');g.save();g.translate(230*i,0);g.fillStyle=col;g.fillRect(0,0,230,8);g.beginPath();g.roundRect(13,18,204,165,18);g.clip();g.drawImage(a,x-102,0,204,165,13,18,204,165);g.restore();g.fillStyle='#062d33';g.font='bold 26px "Microsoft YaHei"';g.textAlign='center';g.fillText(name,230*i+115,223)}
fs.writeFileSync('FiveMoods.png',c.toBuffer('image/png'))})()
