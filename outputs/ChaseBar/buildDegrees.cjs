const fs=require('fs')
let s=fs.readFileSync('flow.cjs','utf8')
function edit(a,b,r){const i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error(a);s=s.slice(0,i)+r+s.slice(j)}
s=s.replace('return {d:Math.floor',`const giftRate=hits.reduce((v,h)=>v+(h.dur&&h.q<1?h.p/h.dur:0),0)
 const net=speed+giftRate
 return {net,giftRate,d:Math.floor`).replace('const {d,run,raw,u,speed,hits}','const {d,run,raw,u,speed,hits,net,giftRate}')
s=s.replace('const direction=run?-1:1',`const direction=Math.sign(net),boost=Math.abs(giftRate)>.001,hot=net>0
const tint=hot?'#ff9740':'#5feaff'
const intensity=Math.min(1,Math.abs(giftRate)/48)`)
edit('if(speed){','for(let i=1;i<20',`if(direction){
 c.save();box(152,bar-16,976,33,16,'#ffffff05');c.clip()
 const travel=Math.min(138,Math.abs(pt-640)-35)
 const reach=direction*(640-pt)>0?Math.max(42,travel):Math.min(130,Math.abs(pt-(hot?1082:198))-28)
 for(let j=0;j<4;j++){
 let v=(u*(boost?1.22+intensity*.54:.74)+j*.25)%1
 let xx=pt+direction*(22+v*reach)
 chevron(xx,bar,direction,boost?1.03:.82,(boost?1:.64)*Math.sin(v*Math.PI)**.63)
 }
 c.restore()
}
`)
s=s.replace("poly([[623,214],[640,194],[657,214]],ink)","poly([[627,211],[640,192],[653,211]],ink);box(594,201,92,41,18,'#fff8df',ink,4);txt('50°',640,220,30,ink)")
s=s.replace('txt(String(d),0,-2,39,ink)',"txt((Math.round(raw/4)/10).toFixed(1)+'°',0,-2,36,ink)")
s=s.replace("const label=h.name+'  '+(sign>0?'+':'−')+Math.abs(h.p)","const label=h.name+'  '+(sign>0?'+':'−')+(h.dur?Math.abs(h.p)/40+'°':'1')")
edit(' let beats=h.dur','box(pt-10,bar-23',`}
// Gift particles share a single direction, even if several gifts overlap.
if(boost&&direction){
 c.save();c.translate(pt,bar);c.scale(direction,1)
 let len=78+intensity*60
 let trail=c.createLinearGradient(-len,0,0,0)
 trail.addColorStop(0,tint+'00');trail.addColorStop(.78,tint+'cc');trail.addColorStop(1,'#fffdf4')
 poly([[-len,0],[-9,-14],[-9,14]],trail)
 for(let i=0;i<12;i++){
 let v=(u*(1.65+intensity*.53)+i*.38197)%1,px=-15-(1-v)*len,py=Math.sin(i*7.91)*(14+22*(1-v))
 c.save();c.globalAlpha=Math.sin(Math.PI*v)**.7
 line('M'+(px-12)+' '+py+' L'+px+' '+py,tint,3)
 star(px,py,3+i%5,'#fffdf0',v*1.9)
 c.restore()
 }
 c.restore()
}
for(let h of hits){
 let a=h.dur&&h.a>=h.dur?h.a-h.dur:h.a
 if(a>.7)continue
 let v=a/.7,k=1-(1-v)**3
 c.save();c.globalAlpha=(1-v)**1.4;c.beginPath();c.arc(pt,bar,11+37*k,0,tau);c.lineWidth=6*(1-v);c.strokeStyle='#fffbe6';c.stroke()
 for(let i=0;i<10;i++){
 let ang=i*tau/10+.2
 star(pt+Math.cos(ang)*62*k,bar+Math.sin(ang)*42*k,8*(1-v),i%2?'#fff5bd':'white',ang+v)
 }
 c.restore()
}
`)
edit('if(hits.length)','for(let [i,name',`if(boost)box(pt-4,bar-16,8,32,4,hot?'#f47250':'#38bed6')
box(543,256,194,55,27,run?'#392c44':'#ffde6c',ink,5)
pic(run?41:40,640,283,141)
`)
s=s.replace('Flow.html','Degrees.html').replace('小礼物 +40','小礼物 +1°').replace('持续 +480','持续 +12°').replace('逆向推条','逆向升温').replace('seek(32.9)','seek(32.3)')
fs.writeFileSync('degrees.cjs',s)
for(let p of ['check','capture']){
let f=fs.readFileSync(p+'Flow.cjs','utf8').replaceAll('Flow','Degrees')
if(p==='check')f=f.replace('0.7,2.5,3.24,5.22,12.2,22.6,29.3,34.55','0.7,2.5,3.24,5.43,12.2,25.4,29.3,34.55').replace('return [state(8)',`for(let [t,v] of [[0,0],[2.1,6],[5.2,6+40/3],[9.5,54],[25.5,-6-40/3],[29.5,-6],[34.5,40/3-6],[36.1,-6]])if(Math.abs(state(t).net-v)>.001)throw Error('net '+t)
return [state(8)`)
fs.writeFileSync(p+'Degrees.cjs',f)
}
