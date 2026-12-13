const fs=require('fs'), crypto=require('crypto')
const root='Assets/_Project/Resources/ToyDash/', dir=root+'GiftAudio'
fs.mkdirSync(dir,{recursive:true})
const guid=name=>crypto.createHash('md5').update('ToyDash/audio/'+name).digest('hex')
fs.writeFileSync(dir+'.meta','fileFormatVersion: 2\nguid: '+guid(dir)+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n')
const rate=24000, tau=Math.PI*2, hz=n=>440*2**((n-69)/12)
let samples, seed=523
function layer(at,dur,fn){
  for(let i=0,j=Math.round(at*rate);i<dur*rate;i++,j++){
    const t=i/rate,u=t/dur
    samples[j]=(samples[j]||0)+fn(t,u)*Math.min(1,t*400,(dur-t)*40)
  }
}
function knock(at,f,d,g,air=.35){
  let lp=0
  layer(at,d,(t,u)=>{
    seed=seed*16807%2147483647
    lp+=.58*(seed/1073741824-1-lp)
    const p=tau*f*(t+.018*(1-Math.exp(-70*t)))
    return g*(Math.exp(-6*u)*(Math.sin(p)+.29*Math.sin(p*2.03))+air*lp*Math.exp(-12*u))
  })
}
function phrase(notes,beat,tone){
  notes.forEach((n,i)=>{
    if(!n)return
    const at=i*beat, f=hz(n), bell=tone==='bell', brass=tone==='brass'
    layer(at,bell?.64:beat*1.65,(t,u)=>{
      const p=tau*f*t*(1+.0008*Math.sin(31*t))
      return .45*Math.exp(-4*u)*(Math.sin(p)+.34*Math.sin(p*2)+
        (bell?.34:.14)*Math.sin(p*(bell?4.18:3))*Math.exp(-7*u)+(brass?.21*Math.sin(4*p):0))
    })
    if(notes.length>=5 && i%2===0){
      const b=hz(48+(i%4?7:0))
      layer(at,beat*2,(t,u)=>.27*Math.sin(tau*b*t)*Math.exp(-3*u))
      if(!bell)knock(at,i%4?230:84,.19,.33,1.4)
    }
  })
}
const cues={
 Hammer:()=>knock(0,128,.29,1,1.3),
 Star:()=>phrase([76,83,88],.066,'bell'),
 Sheep:()=>{for(const at of [0,.15])layer(at,.21,(t,u)=>Math.sin(Math.PI*u)*Math.sin(tau*(365*t+8*t*t)+1.6*Math.sin(tau*735*t)+.6*Math.sin(66*t)))},
 Bubble:()=>[0,.09].forEach((a,i)=>layer(a,.14,(t,u)=>Math.sin(tau*((320+i*150)*t+2200*t*t))*Math.exp(-3*u))),
 Light:()=>phrase([72,79],.1,'bell'),Dark:()=>phrase([63,55],.11,'brass'),
 LightM:()=>phrase([72,76,79,84],.105,'bell'),DarkM:()=>phrase([67,63,60,55],.115,'brass'),
 LightL:()=>phrase([72,76,79,84,83,79,88],.15,'bell'),DarkL:()=>phrase([67,63,60,55,58,53,48],.16,'brass'),
 DiceUp:()=>{rattle();phrase([72,79],.115)},DiceDown:()=>{rattle();phrase([67,60],.115)},
 Clones:()=>[0,.075,.15].forEach((a,i)=>knock(a,440+i*110,.22,1-i*.21)),
 Gust:()=>{let l=0;layer(0,.62,(t,u)=>{seed=seed*16807%2147483647;l+=.06*(seed/1073741824-1-l);return l*Math.sin(Math.PI*u)})},
 Rocket:()=>phrase([60,67,72,0,76,79],.135,'brass'),
 Meadow:()=>phrase([72,76,79,84,0,81,79,76,74,77,81,79,76,74,72],.185,'bell'),
 Train:()=>phrase([60,67,72,67,64,67,74,0,72],.19,'brass'),
 Hand:()=>knock(0,185,.31,1,3),Foot:()=>phrase([60,55,51,0,55,50,48],.2,'brass'),
 Stomp:()=>{knock(0,64,.44,1,1);knock(.026,147,.21,.6,2)},
 Parcel:()=>phrase([67,72,76,0,79,76,84],.155,'bell'),
 Unbox:()=>{knock(0,273,.15,1,3);phrase([79,84],.06)},
 Claw:()=>phrase([72,79,76,79,84,0,83,79,81,84,88],.14,'bell'),
 Grip:()=>{knock(0,410,.13,1);knock(.054,670,.19,.72)},Miss:()=>phrase([65,61,55],.083),
 Vacuum:()=>layer(0,.38,(t,u)=>Math.sin(tau*(90*t+490*t*t))*Math.sin(Math.PI*u)),
 Net:()=>phrase([67,76,79],.055)
}
function rattle(){[0,.046,.082,.11].forEach((a,i)=>knock(a,610-i*63,.061,.95,2))}
function wav(x){
 const b=Buffer.alloc(44+2*x.length)
 b.write('RIFF');b.writeUInt32LE(b.length-8,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16)
 b.writeUInt16LE(1,20);b.writeUInt16LE(1,22);b.writeUInt32LE(rate,24);b.writeUInt32LE(rate*2,28)
 b.writeUInt16LE(2,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(b.length-44,40)
 for(let i=0;i<x.length;i++)b.writeInt16LE(Math.round(x[i]*32767),44+i*2)
 return b
}
const preview=[]
for(const [name,make] of Object.entries(cues)){
 samples=[];make()
 const peak=samples.reduce((m,v)=>Math.max(m,Math.abs(v)),0)
 const rms=Math.sqrt(samples.reduce((s,v)=>s+v*v,0)/samples.length)
 const gain=Math.min(.78/peak,.17/rms)
 const x=Array.from(samples,v=>(v||0)*gain)
 if(!peak||x.some(v=>!Number.isFinite(v))||Math.abs(x.at(-1))>.01)throw Error(name)
 fs.writeFileSync(dir+'/'+name+'.wav',wav(x))
 fs.writeFileSync(dir+'/'+name+'.wav.meta',fs.readFileSync(root+'DryerMotor.wav.meta','utf8').replace(/guid: .*/, 'guid: '+guid(name)).replace('compressionFormat: 1','compressionFormat: 0').replace('preloadAudioData: 0','preloadAudioData: 1'))
 console.log(name,(preview.length/rate).toFixed(2),(x.length/rate).toFixed(2))
 preview.push(...x,...Array(6000).fill(0))
}
fs.mkdirSync('outputs/audio-check',{recursive:true})
fs.writeFileSync('outputs/audio-check/Gifts.wav',wav(preview))
const labels='落锤 星星加速 冠名羊 弹飞泡泡 小净化 小黑化 中净化 中黑化 大净化 大黑化 净化骰子 黑化骰子 影分身 旋风 火箭支援 牧场音乐盒 玩具火车 主人的手 大脚登场 大脚踩踏 快递盒 拆箱 娃娃机 抓取 落空 扫地机入场 回收'.split(' ')
const names=Object.keys(cues)
if(names.length!==labels.length)throw Error('Missing audition label')
fs.writeFileSync('outputs/audio-check/试听.html',`<!doctype html><html lang="zh-CN"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>牧羊女 · 礼物试听</title>
<style>body{background:#f8f5eb;color:#23433b;font:16px/1.6 system-ui;max-width:820px;margin:6vh auto;padding:18px}
h1{margin:0}p{color:#52655d}audio{width:100%;margin:12px 0}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(136px,1fr));gap:10px}
button{font:inherit;border:1px solid #c4d5bc;border-radius:13px;background:white;padding:16px 10px;cursor:pointer;color:inherit}
button:hover,button.on{background:#205549;color:white}small{display:block;opacity:.75}</style>
<h1>牧羊女 · 礼物试听</h1><p>选择一个声音单独试听，或播放全部。原始采样不包含关卡音乐和混音。</p>
<audio controls></audio><main><button data-id="Gifts">▶ 播放全部<small>27 段</small></button>
${names.map((id,i)=>'<button data-id="'+id+'">'+labels[i]+'<small>'+id+'</small></button>').join('')}</main>
<script>const a=document.querySelector('audio')
function clearActive(){document.querySelectorAll('.on').forEach(b=>b.classList.remove('on'))}
document.querySelectorAll('button').forEach(b=>b.onclick=()=>{clearActive();b.classList.add('on')
a.src=b.dataset.id==='Gifts'?'Gifts.wav':'../../Assets/_Project/Resources/ToyDash/GiftAudio/'+b.dataset.id+'.wav';a.play()})
a.onended=clearActive</script></html>`)
