const fs=require('fs')
let s=fs.readFileSync('chaseMode.cjs','utf8')
function cut(a,b,r){let i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error(a);s=s.slice(0,i)+r+s.slice(j)}
cut('function state','function paint',`function state(t){
 const events=[[.35,-40,3],[4.35,40,4],[8.35,-480,1],[19.35,480,6],[30.35,-1500,0],[46.35,1500,8],[62.35,-40,3],[62.35,40,4]]
 let raw=1650+Math.floor(Math.max(0,t-30)*60)/10, hits=[],giftRate=0
 for(let [at,p,id] of events){
 let a=t-at;if(a<0)break
 let dur=({40:3,480:10,1500:15})[Math.abs(p)],q=Math.min(1,a/dur)
 raw+=Math.sign(p)*Math.floor(Math.abs(p)*q+1e-6)
 if(q<1)giftRate+=p/dur
 if(a<dur+.6)hits.push({a,p,id,dur,q,name:p>0?'MAX':'LUNA'})
 }
 let speed=t>=30?6:0
 return {net:speed+giftRate,giftRate,d:Math.floor(raw),raw,run:false,u:t,speed,hits}
}
`)
s=s.replace('c.drawImage(bg,0,0,1280,720)','c.drawImage(bg,0,0,1280,720);showGifts(c,hits,t)').replace('run?165:-165','pt<280?169:-165').replace('sign>0?1039:241','sign>0?253:1027').replace('h.dur===10?24:26','h.dur===15?21:h.dur===10?24:26')
cut('if(Math.abs(t-20)','(async()=>{','}\n')
s=s.replace('ChaseMode.html','LiveGifts.html').replace('max=37.99','max=66.49')
cut('<button onclick="seek(0)','</div></main>',`<button onclick="seek(0)">天使羊</button><button onclick="seek(4)">恶魔羊</button><button onclick="seek(8)">水炮羊</button><button onclick="seek(19)">暗紫羊</button><button onclick="seek(30)">圣龙</button><button onclick="seek(46)">暗龙</button><button onclick="seek(62)">双向同屏</button>`)
cut('function seek(v)','</script>',`${fs.readFileSync('playerAI.js','utf8').replace('SOURCES',JSON.stringify(Object.fromEntries([0,1,3,4,6,8].map(i=>[i,fs.readFileSync('AIGifts/'+i+'.mp4').toString('base64')]))))}`)
fs.writeFileSync('giftDemo.cjs',s)
