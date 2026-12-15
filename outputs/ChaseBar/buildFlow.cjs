const fs=require('fs')
let s=fs.readFileSync('temper.cjs','utf8')
function edit(a,b,r){let i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error(a);s=s.slice(0,i)+r+s.slice(j)}
edit('function state','function paint',`function state(t){
 const run=t>=20,u=run?t-20:t,sign=run?-1:1
 const events=run?[[3,-1,'LUNA'],[5,-40,'LUNA'],[9,-40,'KIKI'],[9,40,'MAX']]:[[3,1,'KIKI'],[5,40,'MAX'],[9,480,'MAX']]
 const speed=u>=2?6*sign:0
 let tenths=(run?2820:1090)*10+sign*Math.floor(Math.max(0,u-2)*60+1e-7),hits=[]
 for(let [at,p,name] of events){
  let a=u-at;if(a<0)continue
  let dur=({1:0,40:3,480:10})[Math.abs(p)],q=dur?Math.min(1,a/dur):1
  let done=Math.sign(p)*Math.floor(Math.abs(p)*q+1e-7)
  tenths+=10*done
  if(a<dur+(dur?.84:1.65))hits.push({a,p,name,dur,q,done})
 }
 return {d:Math.floor(tenths/10),raw:tenths/10,run,u,speed,hits,wait:false,age:99,saved:99}
}
`)
s=s.replace('const {d,run,wait,sec,power,saved,age,receipt}=state(t)','const {d,run,raw,u,speed,hits}=state(t)').replace('level=d/4000','level=raw/4000')
edit('const feedback','function mood','')
s=s.replace('box(141,bar-18,998,37,18,gradient)',`box(141,bar-18,998,37,18,gradient)
box(158,bar-16,965,8,4,'#ffffff4f')
const direction=run?-1:1
const warm='#ff8154',cool='#66ecfa'
const cap=(v)=>clamp(v)
const pulse=hits.reduce((b,h)=>Math.max(b,Math.sin(Math.PI*cap(h.a/.46))*.14, h.dur?.08*Math.sin(Math.PI*cap((h.a-h.dur)/.42)):0),0)
const dirColor=run?cool:'#ffbe50'
function chevron(x,y,dir,size,opacity){
 c.save();c.globalAlpha=opacity;c.translate(x,y);c.scale(dir*size,size)
 line('M-6 -10 L5 0 L-6 10',ink,8);line('M-6 -10 L5 0 L-6 10','#fffefa',4.5);c.restore()
}
function star(x,y,r,col,rot=0){
 c.save();c.translate(x,y);c.rotate(rot);c.scale(r,r);poly([[0,-1.3],[.3,-.3],[1,0],[.3,.3],[0,1.3],[-.3,.3],[-1,0],[-.3,-.3]],col);c.restore()
}
if(speed){
 c.save();box(151,bar-16,978,33,16,'#ffffff05');c.clip()
 for(let j=0;j<4;j++){
 let v=(u*1.06+j*.25)%1
 let xx=pt+direction*(24+v*141)
 chevron(xx,bar,direction,.94,Math.sin(v*Math.PI)**.7)
 }
 c.restore()
}
`)
edit('let bob=', 'for(let [i,name',`let bob=[4,7,2,3,1][stage]*Math.abs(Math.sin(t*(stage===2?12:7)))
const shift=hits.reduce((a,h)=>a+Math.sign(h.p)*Math.sin(h.a*15)*Math.exp(-h.a*5)*.21,0)
c.save();c.translate(pt,89-bob);c.rotate(shift);c.scale(1+pulse,1-pulse*.45)
mood(0,0,1.01,stage)
c.restore()
const valueX=pt+(run?126:-126)
c.save();c.translate(valueX,87);c.scale(1+pulse*.8,1+pulse*.8)
box(-64,-28,128,61,22,'#deb27a',ink,4)
box(-64,-31,128,59,22,'#fff5d8',ink,4)
txt(String(d),0,-2,39,ink)
c.restore()
box(pt-11,bar-24,22,49,10,'#fffdf0',ink,5)
poly([[pt-14,134],[pt+14,134],[pt,149]],ink)
if(speed){
 let v=(u-2)%1
 c.save();c.globalAlpha=.85*(1-v);c.beginPath();c.arc(pt,bar,13+v*25,0,tau);c.strokeStyle='white';c.lineWidth=3*(1-v)+.4;c.stroke();c.restore()
}
for(let h of hits){
 const sign=Math.sign(h.p),col=sign>0?'#ff8858':'#66edff',anchor=sign>0?984:293,fy=260
 const fade=cap((h.dur+(h.dur?.84:1.65)-h.a)*4),power=Math.abs(h.p)>40?1.3:1
 const pop=1+.135*Math.sin(h.a*16)*Math.exp(-h.a*4)
 const label=h.name+'  '+(sign>0?'+':'−')+Math.abs(h.p)
 c.save();c.globalAlpha=fade;c.translate(anchor,fy-15*(1-fade));c.scale(pop,pop)
 box(-119,-32,238,69,24,ink,ink,4)
 box(-119,-36,238,65,24,sign>0?'#ffe2c1':'#d9fcfa',ink,4)
 pic(sign>0?12:8,-82,-5,61)
 txt(label,28,-5,h.dur===10?25:28,ink)
 if(h.dur){box(-98,21,196,7,3.5,'#12333e44');if(h.q>.04)box(-98,21,196*h.q,7,3.5,sign>0?'#f06a44':'#009da7')}
 c.restore()
 let beats=h.dur?Math.floor(h.dur*2):0
 for(let i=Math.max(0,Math.ceil((h.a-.86)*2));i<=Math.min(beats,Math.floor(h.a*2));i++){
 let elapsed=h.a-i*.5,life=elapsed/.78
 if(life>=1)continue
 let r=(1-life),amp=i===0?1:.6
 c.save();c.globalAlpha=r*.92
 let glow=c.createRadialGradient(pt,bar,2,pt,bar,66*power)
 glow.addColorStop(0,'#ffffea');glow.addColorStop(.32,col);glow.addColorStop(1,col+'00');c.fillStyle=glow;c.fillRect(pt-95,bar-95,190,190)
 c.restore()
 for(let j=0;j<10;j++){
 let angle=(j*2.4+i*1.4),spread=(1-r*r)*amp*power
 let dx=(sign*(32+7*j)+Math.cos(angle)*28)*spread,dy=Math.sin(angle)*(38+5*j)*spread+life*life*20
 c.save();c.globalAlpha=cap(r*2)
 star(pt+dx,bar+dy,(j%3+4)*r*amp*1.7,j%2?'white':col,angle+life*3)
 c.restore()
 }
 }
 if(h.dur&&h.a<h.dur){
 for(let j=0;j<3;j++){
 let v=(h.a*1.6+j/3)%1
 c.save();c.globalAlpha=Math.sin(v*Math.PI)*.9
 let px=pt+sign*(24+v*130),py=bar-1;line('M'+px+' '+py+' l'+(-sign*26)+' 0',col,8)
 star(px,py,9,'#fffdf1',Math.PI/4);c.restore()}
 }
}
box(407,228,466,60,29,'#cfa878',ink,4)
box(407,224,466,58,29,'#fff5dc',ink,4)
box(410,227,180,52,26,run?'#392c44':'#ffde6c',ink,3)
pic(run?41:40,500,253,139)
if(speed){
 txt(run?'AUTO  −6/s':'AUTO  +6/s',run?762:705,252,30,ink)
 for(let i=0;i<2;i++)chevron((run?646:814)+i*17,253,direction,.81,.55+.45*Math.cos(u*6-i*direction*1.7))
}else{
 oval(644,253,16,16,'#fff1bb',ink,3);line('M644 253 L644 242',ink,3)
 line('M644 253 L'+(644+11*Math.sin(t*tau))+' '+(253-11*Math.cos(t*tau)),ink,3)
 txt('AUTO  '+Math.ceil(2-u)+'s',758,252,30,ink)
}
`)
s=s.replace('Temper.html','Flow.html').replace('max=27.49','max=33.99').replace('%27.5','%34')
edit('<button onclick="seek(0)','</div></main>',`<button onclick="seek(0)">自动启动</button><button onclick="seek(2.8)">弹幕 +1</button><button onclick="seek(4.8)">小礼物 +40</button><button onclick="seek(9)">持续 +480</button><button onclick="seek(20)">自动回落</button><button onclick="seek(28.9)">双方抵消</button>`)
fs.writeFileSync('flow.cjs',s)
let f=fs.readFileSync('checkTemper.cjs','utf8').replaceAll('Temper','Flow').replace('0,4.4,6.1,10.8,11.36,14.45,16.05,24.94','0.7,2.5,3.24,5.22,12.2,22.6,25.4,29.3')
let start=f.indexOf('let changes='),end=f.indexOf('let imgs=')
f=f.slice(0,start)+`for(let i=0;i<3400;i++){
let t=i/100,s=state(t),u=t%20,expected=(t>=20?2820:1090)+(t>=20?-1:1)*(Math.floor(Math.max(0,u-2)*60+1e-7)/10+(u>=3?1:0)+Math.floor(Math.min(3,Math.max(0,u-5))*40/3+1e-7))+(t<20?Math.floor(Math.min(10,Math.max(0,u-9))*48+1e-7):0)
if(Math.abs(expected-s.raw)>.001)throw Error('bad '+i)
}
return [state(8).raw,state(19).raw,state(28).raw,state(32).raw,document.body.scrollWidth]}))
`+f.slice(end)
fs.writeFileSync('checkFlow.cjs',f)
fs.writeFileSync('captureFlow.cjs',fs.readFileSync('captureTemper.cjs','utf8').replaceAll('Temper','Flow').replaceAll('27.5','34'))
