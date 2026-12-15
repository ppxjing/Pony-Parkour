const {createCanvas,loadImage}=require('@napi-rs/canvas'),fs=require('fs')
async function draw(){let p='HunterPrey/release/HunterPrey/hunterprey.png';fs.copyFileSync(p,'Media/Styles/Icon-Chase.png')
let im=await loadImage(p),c=createCanvas(730,408),g=c.getContext('2d');g.fillStyle='#eff5fa';g.fillRect(0,0,730,408)
function show(x,y,s,circle){g.save();if(circle){g.beginPath();g.arc(x+s/2,y+s/2,s/2,0,Math.PI*2);g.clip()}g.imageSmoothingQuality="high";g.drawImage(im,x,y,s,s);g.restore()}
show(24,24,360);show(459,15,198,true)
g.fillStyle='#134450';g.font='bold 14px Arial';g.textAlign='center'
for(let [i,s] of [32,48,64].entries()){let x=455+i*103;show(x-s/2,254-s/2,s);show(x-s/2,329-s/2,s,true);g.fillText(s+' px',x,388)}
fs.writeFileSync('Icons.png',c.toBuffer('image/png'))}draw()
