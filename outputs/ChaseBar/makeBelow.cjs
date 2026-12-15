const fs=require('fs')
let s=fs.readFileSync('cursorChase.cjs','utf8')
let i=s.indexOf('function chaseAtCursor'),j=s.indexOf('for(let [i,name',i)
s=s.slice(0,i)+`c.restore()
function chaseBelowMeter(){
 const dir=run?-1:1,cycle=t*tau/2.3,pace=t*tau*2.45
 c.save();c.translate(640,354)
 for(let k=0;k<2;k++){
 let chase=k===Number(run),px=(k?1:-1)*(134+10*Math.sin(cycle+(chase?1.9:0))),phase=pace+(chase?1.9:0)
 let flight=Math.abs(Math.sin(phase*.5)),hop=flight*(k?11:8)
 let size=k?120:126
 oval(px,-4,38-flight*9,5,'#32192960')
 for(let j=0;j<4;j++){
 let q=(phase/tau+j/4)%1,dx=px-dir*(30+q*42)
 c.save();c.globalAlpha=(1-q)*.96;oval(dx,-6-14*q*q,8-3*q,6-3*q,'#fffef3');c.restore()
 }
 c.save();c.translate(px,4-hop);c.rotate(dir*(k?.074:.052)*Math.cos(phase))
 c.shadowColor='#152733aa';c.shadowOffsetY=2;c.shadowBlur=3
 c.drawImage(cast,k*m,run?n:0,m,n,-size/2,-size,size,size)
 c.restore()
 }
 c.save();c.translate(0,-53);c.scale(dir,1)
 for(let j=0;j<3;j++){
 let v=(t*1.22+j/3)%1;c.globalAlpha=.23+.77*Math.sin(Math.PI*v)
 chevron(-34+v*68,0,1,1.01,c.globalAlpha)
 }
 c.restore();c.restore()
}
chaseBelowMeter()
`+s.slice(j)
s=s.replaceAll('CursorChase.html','BelowMeter.html').replace('const reach=direction*(640-pt)>0?Math.max(42,travel):Math.min(130,Math.abs(pt-(hot?1082:198))-28)','const reach=direction*(640-pt)>0?Math.max(42,travel):Math.min(130,Math.abs(pt-(hot?1082:198))-28)').replace('const reach=Math.min(96,(direction>0?1090-pt:pt-190)-101)','const reach=Math.min(121,(direction>0?1090-pt:pt-190)-28)').replace('direction*(97+v*reach)','direction*(23+v*reach)')
fs.writeFileSync('below.cjs',s)
for(let [a,b] of [['recordCursor','recordBelow'],['checkCursor','checkBelow'],['pairCursor','pairBelow']]){
 let f=fs.readFileSync(a+'.cjs','utf8').replaceAll('CursorChase','BelowMeter').replaceAll('CursorPair','BelowPair').replaceAll('AIGifts/cursor','AIGifts/below').replace('height=360','height=448').replace('360*46','448*46').replace('pageHeight:360','pageHeight:448').replace('80,0,1120,300,0,180*j,672,180','80,0,1120,373,0,224*j,672,224')
 fs.writeFileSync(b+'.cjs',f)
}
