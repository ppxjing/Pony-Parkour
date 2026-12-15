const fs=require('fs')
let s=fs.readFileSync('percent.cjs','utf8')
function edit(a,b,r){let i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error(a);s=s.slice(0,i)+r+s.slice(j)}
edit('let gradient=c.createLinearGradient(198','box(158,bar',`c.save()
box(141,bar-18,998,37,18,grad(bar-18,37,'#89f9ec','#3fdbdb','#13aebb'));c.clip()
c.fillStyle=grad(bar-18,37,'#ff9ac5','#fa618e','#dd396b');c.fillRect(pt,bar-18,1140-pt,37)
c.restore()
`)
edit('for(const [pos,label,w]', 'mood(136',`poly([[627,211],[640,193],[653,211]],ink)
for(let i=0;i<2;i++){
 const dark=i===1,score=dark?d:4000-d,center=dark?997:283
 const gained=dark?net>0:net<0
 c.save();c.translate(center,217)
 box(-145,-26,290,56,24,ink,ink,3)
 box(-144,-27,288,52,24,dark?'#ffb6d1':'#a0f7ee',ink,4)
 txt(dark?'RUN':'CATCH',dark?80:-75,0,28,ink)
 c.translate(dark?-48:58,0)
 const z=gained?1+pulse*.46:1;c.scale(z,z)
 txt(String(score),0,-1,38,ink)
 c.restore()
}
`)
edit('const reading=', 'box(pt-11', '')
s=s.replace('pt,54-bob*.48','pt,80-bob*.48').replace('mood(0,0,.85,stage)','mood(0,0,1.02,stage)').replace("const label=h.name+'  '+(sign>0?'+':'−')+(h.dur?Math.abs(h.p)/40+'%':'1')","const label=h.name+'  +'+Math.abs(h.p)").replace('fy=300','fy=316').replace('Percent.html','PK.html').replace('羊的情绪','羊群 PK')
fs.writeFileSync('pk.cjs',s)
for(let a of ['record','check','pair']){
let f=fs.readFileSync(a+'Percent.cjs','utf8').replaceAll('Percent','PK').replaceAll('AIGifts/percent','AIGifts/pk')
fs.writeFileSync(a+'PK.cjs',f)}
