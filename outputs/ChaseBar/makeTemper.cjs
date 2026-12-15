const fs=require('fs')
let s=fs.readFileSync('emotion.cjs','utf8')
s=s.replace("small?'#fff8e6':j===4?'#853461'","j===4?'#883163'").replace('mood(136,bar,.58,0,true);mood(1144,bar,.58,4,true)','mood(136,bar,.71,0,true);heart(102,bar-28,.57);mood(1144,bar,.71,4,true);rage(1180,bar-28,.69)').replace('623,201','623,214')
s=s.slice(0,s.indexOf('let mid=wait'))+`box(539,223,202,54,27,run?'#3d2c43':'#ffdf75',ink,5)
pic(run?41:40,640,250,144)
`+s.slice(s.indexOf('for(let [i,name'))
s=s.replace('const bar=158','const bar=158').replace('function mood(cx',`const feedback=Math.min(age,saved)<1.15
if((wait && power>.038)||feedback){
 let hunt=feedback?!run:run,dir=hunt?1:-1
 c.fillStyle='#131b38a6';c.fillRect(0,0,1280,720)
 for(let side of [-1,1]){
 c.save();c.translate(side<0?0:1280,0);c.scale(-side,1)
 let edge=148+12*Math.sin(t*7)
 poly([[0,0],[edge,0],[79,197],[200,151],[78,397],[187,355],[62,566],[161,509],[110,720],[0,720]],ink)
 poly([[0,0],[edge-9,0],[67,211],[184,166],[66,411],[174,369],[47,585],[148,522],[101,720],[0,720]],side<0?'#9dbacb':'#f89cbd')
 pic(side<0?43:44,65,375+6*Math.sin(t*6),251);c.restore()}
 pic('Header_plate',640,56,437)
 txt(hunt?'CATCH SHEEP':'RUN AWAY',640,55,42,ink)
 for(let j=0;j<2;j++){
 let z=j?873:403,siz=j?243:225
 c.drawImage(cast,j*m,hunt?0:n,m,n,z-siz/2,139+10*Math.sin(t*13+j*2),siz,siz)}
 txt(feedback?(saved<1.15?'SAFE!':'GO!'):sec,640,215,feedback?70:113,gold,10)
 for(let i=-1;i<=1;i++){c.save();c.translate(640+i*41+dir*Math.sin(t*10)*10,318);c.scale(dir,1);line('M-9 -14 L7 0 L-9 14',gold,11);c.restore()}
 pic('MVP_card',640,604,608,130)
 if(feedback){
 txt(saved<1.15?'MODE SAVED!':'MODE SWITCH!',640,584,37,ink)
 txt(hunt?'CATCH THE SHEEP!':'DODGE THE SHEEP!',640,629,25,ink)
 }else{
 pic(hunt?12:8,437,602,121);txt(hunt?'SEND DARKEN':'SEND PURIFY',704,584,32,ink)
 txt(state(t).gap+(hunt?' TO KEEP RUNNING':' TO KEEP CATCHING'),703,625,23,ink)}
 return
}
function mood(cx`)
s=s.replace('mood(pt,90-bob,1.03,stage)','mood(pt,90-bob,1.03+(wait?.18*Math.sin(Math.PI*power/.038):0),stage)').replace('for(let i of [4,40,41,43,44])',`for(let k of ['Header_plate','MVP_card'])sprites[k]=await uri(sharp('../../Assets/_Project/Resources/RoundResults/'+k+'.png'))
for(let i of [4,8,12,40,41,43,44])`).replace('Emotion.html','Temper.html').replace('seek(5.9)','seek(11.36)">暴怒羊</button><button onclick="seek(5.9)')
fs.writeFileSync('temper.cjs',s)
for(let f of ['check','capture'])fs.writeFileSync(f+'Temper.cjs',fs.readFileSync(f+'Emotion.cjs','utf8').replaceAll('Emotion','Temper').replace('0,2,4.4,6.1,10.8,14.55,19,23.44','0,4.4,6.1,10.8,11.36,12.95,14.55,23.44'))
