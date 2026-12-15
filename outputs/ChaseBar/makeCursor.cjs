const fs=require('fs')
let s=fs.readFileSync('barGifts.cjs','utf8')
function edit(a,b,r){let i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error(a);s=s.slice(0,i)+r+s.slice(j)}
s=s.replace(' const events=',` if(t>=66.5){
 const a=t-67, q=Math.max(0,Math.min(1,a/10)),raw=2870-Math.floor(q*480)-Math.floor((t-66.5)*60)/10
 const giftRate=a>=0&&a<10?-48:0
 return {run:true,raw,d:Math.floor(raw),u:t,speed:-6,net:giftRate-6,giftRate,hits:a>=0&&a<10.6?[{id:1,p:-480,dur:10,q,a,name:'LUNA'}]:[]}
 }
 const events=`)
s=s.replace('const valueX=hits.length','const valueX=run?pt-173:hits.length')
edit('function chaseTag','for(let [i,name',`function chaseAtCursor(){
 const dir=run?-1:1,cycle=t*tau/2.3,pace=t*tau*2.45
 c.save();c.translate(pt,bar)
 for(let k=0;k<2;k++){
 let chase=k===Number(run),px=(k?1:-1)*(58+6*Math.sin(cycle+(chase?1.9:0))),phase=pace+(chase?1.9:0)
 let flight=Math.abs(Math.sin(phase*.5)),hop=flight*(k?7:5)
 let size=k?66:73
 oval(px,18,21-flight*4,3,'#39233f58')
 for(let j=0;j<3;j++){
 let q=(phase/tau+j/3)%1,dx=px-dir*(18+q*22)
 if(Math.abs(dx)<16)continue
 c.save();c.globalAlpha=(1-q)*.96;oval(dx,17-9*q*q,5-2*q,3.5-1.5*q,'#fffef3');c.restore()
 }
 c.save();c.translate(px,25-hop);c.rotate(dir*(k?.082:.06)*Math.cos(phase))
 c.shadowColor='#15273380';c.shadowOffsetY=1.7;c.shadowBlur=2.1
 c.drawImage(cast,k*m,run?n:0,m,n,-size/2,-size,size,size)
 c.restore()
 }
 c.restore()
}
chaseAtCursor()
c.restore()
`)
s=s.replace('const travel=Math.min(138,Math.abs(pt-640)-35)','const travel=Math.min(95,Math.max(0,Math.abs(pt-640)-105))').replace('const reach=direction*(640-pt)>0?Math.max(42,travel):Math.min(130,Math.abs(pt-(hot?1082:198))-28)','const reach=Math.min(96,(direction>0?1090-pt:pt-190)-101)').replace('for(let j=0;j<4;j++){\n let v=(u*','for(let j=0;reach>35&&j<3;j++){\n let v=(u*').replace('24+j*.25','24+j*.25').replace('j*.25)%1','j/3)%1').replace('direction*(22+v*reach)','direction*(97+v*reach)')
s=s.replace('let len=78+intensity*60','let len=120+intensity*52').replace('let xx=pt+direction*(22+v*reach)','let xx=pt+direction*(97+v*reach)')
s=s.replace('BarGifts.html','CursorChase.html').replace('66.49','77.99').replace('%66.5','%78').replace('双向同屏</button>','双向同屏</button><button onclick="seek(66.5)">黑化羊追牧羊女</button>')
fs.writeFileSync('cursorChase.cjs',s)
for(let [a,b] of [['barReel','recordCursor'],['checkBar','checkCursor']]){
let f=fs.readFileSync(a+'.cjs','utf8').replaceAll('BarGifts','CursorChase').replaceAll('BarReel','CursorChase').replace('[62,66.3]','[62,66.3],[66.5,72.6]').replace('AIGifts/bar','AIGifts/cursor').replace('AIGifts/compose','AIGifts/cursorCheck').replace('64.32,40.05','64.32,69.5')
fs.writeFileSync(b+'.cjs',f)}
