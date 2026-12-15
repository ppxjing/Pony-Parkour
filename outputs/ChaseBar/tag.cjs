const fs=require('fs')
let s=fs.readFileSync('degrees.cjs','utf8')
const start=s.indexOf('box(543,256'),end=s.indexOf('for(let [i,name',start)
s=s.slice(0,start)+`// Mode always comes from the round, independently of the meter velocity.
function chaseTag(cx,cy,prey,time){
 const dir=prey?-1:1,cycle=time*tau/3,pace=cycle*7
 c.save();c.translate(cx,cy)
 box(-139,-36,278,79,36,prey?'#765590':'#e7a737',ink,5)
 c.save()
 box(-139,-40,278,77,36,prey?grad(-40,77,'#f9e6ff','#cbacf0'):grad(-40,77,'#fff7cf','#ffda65'),ink,5)
 c.clip()
 for(let j=0;j<10;j++){
 let x=dir*(149-((time*200+j*41)%300)),y=-24+(j*19)%52
 box(x-12,y,24+(j%3)*9,3,1.5,'#ffffff83')
 }
 for(let j=0;j<9;j++){
 let x=dir*(150-((time*300+j*37)%300))
 oval(x,31,8+j%4,2,prey?'#987abb':'#ebaf36')
 }
 c.restore()
 const lead=13*Math.sin(cycle),rush=13*Math.sin(cycle-.94)
 for(let k=0;k<2;k++){
 let behind=k===Number(prey),px=(k?1:-1)*64+dir*(behind?rush:lead),phase=pace+(behind?1.9:0)
 let flight=Math.abs(Math.sin(phase*.5)),hop=flight*(k?12:9)
 let size=k?88:96
 oval(px,31,28-flight*7,4,'#39233f40')
 for(let j=0;j<4;j++){
 let q=((phase/tau+j/4)%1)
 c.save();c.globalAlpha=(1-q)*.92
 oval(px-dir*(26+q*36),30-13*q*q,6-3*q,5-2*q,'#fffef3')
 c.restore()
 }
 c.save();c.translate(px,39-hop);c.rotate(dir*(k?.095:.065)*Math.cos(phase))
 c.shadowColor='#26152e55';c.shadowOffsetY=2;c.shadowBlur=1.4
 c.drawImage(cast,k*m,prey?n:0,m,n,-size/2,-size,size,size)
 c.restore()
 }
 c.restore()
}
chaseTag(640,304,run,t)
`+s.slice(end)
s=s.replaceAll('Degrees.html','ChaseMode.html').replace('自动启动','牧羊女追白羊').replace('自动回落','黑化羊追牧羊女')
fs.writeFileSync('chaseMode.cjs',s)
for(const a of ['check','capture'])fs.writeFileSync(a+'ChaseMode.cjs',fs.readFileSync(a+'Degrees.cjs','utf8').replaceAll('Degrees','ChaseMode'))
