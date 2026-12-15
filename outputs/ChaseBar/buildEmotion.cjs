const fs=require('fs')
let s=fs.readFileSync('track.cjs','utf8')
function swap(a,b,content){const i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error(a);s=s.slice(0,i)+content+s.slice(j)}
swap('const gifts=',',start=null',`const gifts=[[1.1,480],[2.5,480],[3.5,480],[5.1,480],[6.4,480],[7.25,480],[11.4,-480],[12.2,-480],[13,-480],[14.2,-480],[15.25,-480],[18.8,480],[19.55,480],[20.3,480],[22,-480],[22.75,-480],[23.5,-480],[24.25,-480]]
let d=560,run=false`)
swap('c.save();c.translate(190,3)','for(let [i,name',`
const bar=158,pt=198+884*level,stage=d<800?0:d<1600?1:d<=2000?2:d<3200?3:4
function mood(cx,cy,k,j,small=false){
 c.save();c.translate(cx,cy);c.scale(k,k)
 if(!small)c.rotate(Math.sin(t*(j===4?35:5))*(j===4?.055:.026))
 if(j===1||j===3){pic(j===1?43:44,0,-10,j===1?147:134);c.restore();return}
 const wool=small?'#fff8e6':j===4?'#853461':j===2?'#ffd5a2':'#ffebcf'
 for(let pass=0;pass<2;pass++){
 for(let side of [-1,1]){
 c.save();c.translate(side*53,-2);c.rotate(-side*.29);oval(0,0,19,12,wool,pass?null:ink,9)
 if(pass)oval(0,3,13,7,j===4?'#d65886':'#ffb89d')
 c.restore()}
 for(let i=0;i<10;i++){let a=i*tau/10;oval(Math.cos(a)*37,Math.sin(a)*31,17,17,wool,pass?null:ink,9)}
 }
 oval(0,0,43,39,wool)
 for(let side of [-1,1]){
 c.save();c.scale(side,1)
 if(j===0){line('M10 -3 Q19 8 29 -4',ink,5);oval(28,11,8,5,'#ffac9c')}
 if(j===2){line('M9 -5 L28 -9',ink,5);oval(18,-1,3,4,ink)}
 if(j===4){let eye=new Path2D('M7 1 L31 -13 Q30 15 7 1');c.fillStyle='#fff9cb';c.fill(eye);c.strokeStyle=ink;c.lineWidth=4;c.stroke(eye)}
 c.restore()}
 line(j===0?'M-10 12 Q0 24 10 12':j===2?'M-8 17 Q0 12 8 17':'M-12 22 Q0 6 12 22',ink,5)
 if(!small&&j===0){heart(-46,-39,.8);heart(46,-48,.68+.09*Math.sin(t*7))}
 if(!small&&j===2){line('M-58 -31 L-70 -41 M-41 -43 L-46 -57',ink,6)}
 if(!small&&j===4){rage(48,-35,.94);for(let a of [-1,1])for(let i=0;i<3;i++){let v=(t*1.65+i/3)%1;c.save();c.globalAlpha=1-v;oval(a*(65+v*16),-16-44*v,6+v*9,5+v*8,'#fff7de');c.restore()}}
 c.restore()
}
box(132,bar-22,1016,56,26,'#d6b492',ink,5)
box(132,bar-26,1016,53,26,'#fff7df',ink,5)
let gradient=c.createLinearGradient(198,0,1082,0)
for(let [p,col] of [[0,'#6ed8ff'],[.3,'#88e9c1'],[.46,'#f3df84'],[.57,'#ffab51'],[.82,'#ff6b57'],[1,'#e83853']])gradient.addColorStop(p,col)
box(141,bar-18,998,37,18,gradient)
for(let i=1;i<20;i++)if(i!==10)box(198+44.2*i-2,bar+(i%4?7:1),4,i%4?10:16,2,'#152d3a66')
line('M640 135 L640 182',ink,5);poly([[623,201],[640,181],[657,201]],ink)
mood(136,bar,.58,0,true);mood(1144,bar,.58,4,true)
let bob=[4,8,2,3,1][stage]*Math.abs(Math.sin(t*(stage===2?12:7)))
mood(pt,74-bob,1.07,stage)
box(pt-10,bar-23,20,47,9,'#fffef8',ink,5)
poly([[pt-13,122],[pt+13,122],[pt,137]],ink)
if(receipt&&receipt[0]<.7){
 let [u,p]=receipt,sign=Math.sign(p)
 c.save();c.globalAlpha=clamp((.7-u)*6)
 let tx=pt+(pt<640?149:-149)
 txt(p>0?'MAX +480':'LUNA −480',tx,83-32*u,24,'#fff9eb',6)
 for(let j=0;j<3;j++){let q=clamp((u-.06*j)/.5)
 if(q>0&&q<1){c.save();c.translate(pt+sign*(24+q*88),bar-3);c.scale(sign,1);poly([[-7,-10],[7,0],[-7,10]],ink);c.restore()}}
 c.restore()
}
let mid=wait?513:640
c.save();c.translate(mid,254)
box(-180,-39,360,78,36,'#fff1cf',ink,5)
box(-171,-31,158,62,28,run?'#3d2c43':'#ffdf75',ink,3)
pic(run?41:40,-92,0,128)
for(let j=0;j<2;j++){
 let a=t*tau*2.3+j*2,px=j?128:32,sz=j?88:96
 c.save();c.translate(px,42-5*Math.abs(Math.sin(a)));c.rotate(Math.sin(a*2)*.046)
 c.drawImage(cast,j*m,run?n:0,m,n,-sz/2,-sz,sz,sz);c.restore()
}
c.save();c.translate(80,4);c.scale(run?-1:1,1);poly([[-9,-5],[1,-5],[1,-12],[13,0],[1,12],[1,5],[-9,5]],ink);c.restore()
if(wait){
 c.translate(314,0)
 box(-125,-33,260,66,30,'#fff5da',ink,5)
 oval(-90,0,41,41,'#fff6df',ink,5);c.beginPath();c.arc(-90,0,33,-tau/4,tau*(.75-power));c.strokeStyle='#ec9900';c.lineWidth=7;c.stroke()
 txt(sec+'s',-90,-2,31,ink);poly([[-41,-4],[-20,-4],[-20,-13],[-5,0],[-20,13],[-20,4],[-41,4]],ink)
 if(run)pic(40,62,0,122);else txt('PREY',62,-1,33,ink)
}else if(saved<1.3){oval(225,0,30,30,'#19ac83',ink);line('M210 0 L221 11 L240 -11','white',7)}
c.restore()
`)
s=s.replace('let yy=i===3?103:43','let yy=i===3?656:592').replace("SheepTrack.html","Emotion.html")
swap('<button onclick="seek(3.48)','</div></main>',`<button onclick="seek(0)">从开心到暴怒</button><button onclick="seek(5.9)">变成猎物</button><button onclick="seek(13.8)">恢复抓羊</button><button onclick="seek(20.8)">反推挽回</button>`)
s=s.replace('t=0,last=0','t=0,last=0')
fs.writeFileSync('emotion.cjs',s)
for(let a of ['check','capture']){
 let f=fs.readFileSync(a+'Track.cjs','utf8').replaceAll('SheepTrack','Emotion').replace('0,3.48,5.5,7.8,12.8,14.9,17,23.7','0,2,4.4,6.1,10.8,14.55,19,23.44').replace("if(v===0)fs.writeFileSync('TrackAngry.png',buf);if(v===7.8)fs.writeFileSync('TrackCalm.png',buf);if(v===3.48)fs.writeFileSync('Emotion4.png',buf)","fs.writeFileSync('Emotion-'+v+'.png',buf)")
 fs.writeFileSync(a+'Emotion.cjs',f)
}
