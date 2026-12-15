const fs=require('fs')
let s=fs.readFileSync('gradient.cjs','utf8')
s=s.slice(0,s.indexOf('function state'))+`function state(t){
 const events=[[1.5,-40,3],[5.5,40,4],[9.5,-40,3],[9.5,40,4],[13.5,-480,1],[24.5,480,6],[35.5,-1500,0],[51.5,1500,8],[62,-480,1]]
 const hits=[],scores=[0,0],rates=[0,0]
 for(const [at,p,id] of events){
  const a=t-at;if(a<0)break
  const points=Math.abs(p),dur=({40:3,480:10,1500:15})[points],q=Math.min(1,a/dur),side=Number(p>0)
  scores[side]+=Math.floor(points*q+1e-7)
  if(q<1)rates[side]+=points/dur
  if(a<dur+.6)hits.push({at,a,p,id,dur,q,name:side?'MAX':'LUNA'})
 }
 const giftRate=rates[1]-rates[0]
 const drift=Math.floor(Math.max(0,t-30)*60+1e-6)/10
 let raw=2000+scores[1]-scores[0]+drift
 let speed=t>=30?6:0
 if(t>=34&&t<35.5){raw=Math.min(2000,raw);if(raw===2000)speed=0}
 if(t>=35.5)raw-=27
 return {scores,rates,net:speed+giftRate,giftRate,d:Math.floor(raw),raw,run:false,u:t,speed,hits}
}
`+s.slice(s.indexOf('function paint'))
s=s.replace('const {d,run,raw','const {scores,rates,d,run,raw').replace('score=dark?d:4000-d','score=scores[i]').replace('const gained=dark?net>0:net<0','const gained=rates[i]>0').replace('const z=gained?1+pulse*.46:1;c.scale(z,z)','const z=gained?1+.055*(1+Math.sin(t*15))+.36*pulse:1;c.scale(z,z)').replace('txt(String(score),0,-1,38,ink)',`txt(score.toLocaleString('en-US'),0,-1,score>999?33:38,ink)
 if(gained){
 let phase=(t*1.7)%1;c.globalAlpha=Math.sin(phase*Math.PI)
 star(dark?-69:67,-6-12*phase,7,gold,phase*1.7)
 }`)
s=s.replace('Gradient.html','Totals.html').replace('77.99','73.99').replace('%78','%74')
s=s.slice(0,s.indexOf('<button onclick="seek'))+[ [0,'开局'],[5,'右侧加分'],[9,'双方加分'],[13,'水炮羊'],[24,'暗紫羊'],[35,'圣龙'],[49,'自动推条'],[51,'暗龙'] ].map(([t,n])=>'<button onclick="seek('+t+')">'+n+'</button>').join('')+s.slice(s.indexOf('</div></main>'))
fs.writeFileSync('totals.cjs',s)
let r=fs.readFileSync('recordGradient.cjs','utf8').replaceAll('Gradient','Totals').replace(/let cuts=.*?,i=0/,'let cuts=[[0,25],[25,30],[35,44],[48,56],[62,66]],i=0')
fs.writeFileSync('recordTotals.cjs',r)
