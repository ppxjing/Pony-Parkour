const {createCanvas,loadImage}=require('@napi-rs/canvas'),fs=require('fs'),{execFileSync}=require('child_process')
;(async()=>{
let c=createCanvas(1050,760),g=c.getContext('2d'),base='../../../Assets/_Project/Resources/'
g.fillStyle='#888';g.fillRect(0,0,c.width,c.height)
let i=0;for(let n of [...fs.readdirSync(base+'HunterHUD').filter(x=>/^\d+.png$/.test(x)).map(x=>'HunterHUD/'+x),'RoundResults/Header_plate.png','ToyDash/RoleHUD/CatchTitle.png','ToyDash/RoleHUD/RunTitle.png','../Art/ToyDash/Cream panel.png']){
let im=await loadImage(fs.readFileSync(base+n)).catch(()=>{console.log(n);return createCanvas(1,1)}),x=i%6*175,y=95*Math.floor(i/6),f=Math.min(164/im.width,70/im.height);g.drawImage(im,x,y,im.width*f,im.height*f);g.fillStyle='white';g.font='14px Arial';g.fillText(n.split('/').pop()+' '+im.width+'x'+im.height,x,y+86);i++}
fs.writeFileSync('hud.png',c.toBuffer('image/png'))
for(let j of [1,2,3]){
let b=execFileSync(process.env.FF,['-v','error','-i','Media/Tutorial-'+j+'.mp4','-vf','crop=1080:160:0:242,scale=108:16,format=gray','-f','rawvideo','-'],{maxBuffer:2e6}),dif=[]
for(let k=1728;k<b.length;k+=1728){let d=0;for(let l=k;l<k+1728;l++)d+=Math.abs(b[l]-b[l-1728]);dif.push([k/1728,Math.round(d/1728)])}
console.log(j,b.length/1728,dif.sort((a,b)=>b[1]-a[1]).slice(0,9))}
})()


