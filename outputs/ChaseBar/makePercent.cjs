const fs=require('fs')
let s=fs.readFileSync('below.cjs','utf8')
function cut(a,b,r){const i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error(a);s=s.slice(0,i)+r+s.slice(j)}
s=s.replace('c.drawImage(bg,0,0,1280,720)','c.drawImage(bg,-88,0,1456,819)').replace('level=raw/4000','level=clampMeter(raw/4000)').replace('const m=cast.width','const clampMeter=z=>Math.max(0,Math.min(1,z));const m=cast.width')
cut("line('M640 148","mood(136",`line('M640 148 L640 195',ink,5)
for(const [pos,label,w] of [[198,'0%',72],[640,'50%',88],[1082,'100%',100]]){
 line('M'+pos+' 189 L'+pos+' 204',ink,4)
 box(pos-w/2,200,w,36,17,'#fff8df',ink,3.5);txt(label,pos,218,25,ink)
}
`)
cut('c.save();c.translate(pt,74-bob)','if(speed){',`c.save();c.translate(pt,54-bob*.48);c.rotate(shift);c.scale(1+pulse*.6,1-pulse*.36)
mood(0,0,.85,stage)
c.restore()
const reading=(Math.round(raw*10/4)/100).toFixed(2)+'%'
c.save();c.translate(pt,118);c.scale(1+pulse*.35,1+pulse*.35)
box(-78,-21,156,47,21,'#dfb67b',ink,4)
box(-78,-25,156,46,21,'#fff8df',ink,4)
txt(reading,0,-2,32,ink)
c.restore()
box(pt-11,bar-24,22,49,10,'#fffdf0',ink,5)
poly([[pt-12,141],[pt+12,141],[pt,152]],ink)
`)
s=s.replace("anchor=sign>0?253:1027,fy=252","anchor=hits.length>1?(sign>0?191:1089):(pt<640?1089:191),fy=300")
s=s.replace("Math.abs(h.p)/40+'°'","Math.abs(h.p)/40+'%'").replace('c.translate(640,354)','c.translate(pt,397)').replace('134+10*Math.sin','115+9*Math.sin').replace('BelowMeter.html','Percent.html')
fs.writeFileSync('percent.cjs',s)
for(let [a,b] of [['recordBelow','recordPercent'],['checkBelow','checkPercent'],['pairBelow','pairPercent']]){
 let f=fs.readFileSync(a+'.cjs','utf8').replaceAll('BelowMeter','Percent').replaceAll('BelowPair','PercentPair').replaceAll('AIGifts/below','AIGifts/percent').replace('height=448','height=500').replace('448*46','500*46').replace('pageHeight:448','pageHeight:500').replace('80,0,1120,373,0,224*j,672,224','80,0,1120,416,0,250*j,672,250')
 f=f.replace('2.36,5.93,10.77,21.91,35.52,47.88,64.32,69.5','2.36,5.93,10.77,21.91,45.4,47.88,64.32,69.5')
 fs.writeFileSync(b+'.cjs',f)
}
