const fs=require('fs')
let s=fs.readFileSync('../ChaseBar/ChaseMode.html','utf8')
s=s.slice(0,s.indexOf('<input')).replace('羊的情绪','连续领先 3 秒')+`
<style>main{width:min(100vw,1280px,calc((100vh - 125px)*1.778))}button:hover{filter:brightness(1.2)}small{display:block;color:#ccd8ee;padding:9px}button{font-weight:bold}#cool{background:#a4f6ec;color:#123341}#heat{background:#ff9999;color:#371534}</style>
<div><button id=b>暂停</button><button id=cool>净化 −10°</button><button id=heat>黑化 +10°</button><button id=tie>回到 50°</button><button id=replay>重播演示</button><small>连续领先 3 秒切换模式，回到 50° 或被反超就清零。点击加减按钮接管演示。</small></div></main><script>
let run=false,d=1840,start=null,auto=true,idx=0
const events=[[0.8,2360],[3.22,1840],[4.5,2400],[5.4,2580],[9,1640],[10.35,2240],[11.5,1520],[15.7,1840]]
function set(v,at){
 d=Math.max(0,Math.min(4000,v))
 if(run?d<2000:d>2000)start??=at
 else start=null
}
function check(at){if(start!==null&&at-start>=3){run=!run;start=null}}
function state(t){return {d,raw:d,run,u:t,speed:0,hits:[],net:0,giftRate:0}}
`+s.slice(s.indexOf('function paint'),s.indexOf('function seek'))
s=s.replace(/if\(Math.abs\(t-20\)[^]*?(?=\n};const ui)/,'').replace('chaseTag(640,304,run,t)',`
if(start===null)chaseTag(640,301,run,t)
else{
 const age=t-start,left=3-age,accent=run?'#82fff1':'#ff969f',light=run?'#dbfffc':'#ffe1d5'
 c.save();c.translate(640,299)
 c.globalAlpha=.94
 box(-185,-42,370,85,42,'#1026359a',ink,5)
 box(-183,-42,366,81,40,'#14233552',accent,4)
 oval(-141,-2,39,39,run?'#fff0af':'#e2b4fa',ink,4)
 pic(run?43:44,-141,-3,71)
 c.font='1000 36px "Microsoft YaHei",sans-serif';c.textAlign='center';c.textBaseline='middle'
 c.fillStyle=light;c.fillText(run?'即将净化':'即将黑化',-11,-1)
 for(let i=0;i<1;i++)line('M'+(78+i*10)+' -11 l7 9 -7 9',accent,4)
 oval(147,-2,53,53,'#122636',ink,4)
 oval(147,-2,44,44,'#193242','#48606a',8)
 c.beginPath();c.arc(147,-2,44,-tau/4,tau*(left/3-.25));c.strokeStyle=left<=1?'#ffdf58':accent;c.lineWidth=9;c.stroke()
 txt(Math.ceil(left),145,0,62,left<=1?'#ffdf58':'white',3)
 c.restore()
}
`)
s+=`
const ctx=document.querySelector('canvas').getContext('2d')
function draw(){
 if(auto){if(t>=16){reset()}while(idx<events.length&&events[idx][0]<=t){let [at,v]=events[idx++];check(at);set(v,at)}}
 check(t);paint(ctx,a,g,t);b.textContent=on?'暂停':'继续'
}
function reset(){idx=0;t=0;run=false;start=null;d=1840;auto=true;on=true}
function manual(v){auto=false;set(v,t);on=true;draw()}
heat.onclick=()=>manual(d+400);cool.onclick=()=>manual(d-400);tie.onclick=()=>manual(2000)
replay.onclick=reset;b.onclick=()=>{on=!on;draw()}
function loop(ms){if(on)t+=Math.min(.08,(ms-last)/1000);last=ms;draw();requestAnimationFrame(loop)}
Promise.all([a.decode(),g.decode(),...Object.values(ui).map(i=>i.decode())]).then(()=>requestAnimationFrame(loop))
</script>`
fs.writeFileSync('index.html',s)
;(async()=>{
const browser=await require('playwright').chromium.launch({channel:'chrome'})
try{let p=await browser.newPage();p.on('pageerror',console.error);await p.goto(require('url').pathToFileURL(process.cwd()+'/index.html').href)
await p.waitForFunction(()=>last>0,null,{timeout:3500})
for(let [v,name] of [[2.25,'warn'],[3.3,'saved'],[7.6,'run'],[12.2,'clean']]){
let [src,...state]=await p.evaluate(v=>{on=false;t=v;draw();return [ctx.canvas.toDataURL(),run,start]},v)
console.log(name,state);fs.writeFileSync(name+'.png',Buffer.from(src.split(',')[1],'base64'))
}
}finally{await browser.close()}
})()

