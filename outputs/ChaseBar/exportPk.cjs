const {createCanvas,Path2D}=require('@napi-rs/canvas'),fs=require('fs')
const a=fs.readFileSync('totals.cjs','utf8').split('\n'),d='../../Assets/_Project/Resources/HunterHUD/PK/'
fs.mkdirSync(d,{recursive:true})
let c,t=0,bar=0,pt=0
eval([a[20],a[21],a[24],...a.slice(29,33),...a.slice(39,a.findIndex(x=>x.startsWith('box(132'))),...a.slice(a.findIndex(x=>x.startsWith('function chevron')),a.findIndex(x=>x.startsWith('if(direction)'))),`
function make(name,w,h,draw){
let cv=createCanvas(w*2,h*2); c=cv.getContext('2d');c.scale(2,2);c.translate(w/2,h/2);draw()
fs.writeFileSync(d+name+'.png',cv.toBuffer('image/png'))
}
for(let j of [0,2,4])make('Mood'+j,180,144,()=>mood(0,0,1,j))
make('Frame',1028,80,()=>{c.translate(-640,0);${a.filter(x=>x.startsWith('box(132')).join('\n')}})
make('Pin',36,68,()=>{${a[106]};poly([[-12,-30],[12,-30],[0,-19]],ink)})
for(let dark of [true,false])make(dark?'Run':'Catch',300,68,()=>{${a[159]};${a[160]}})
make('Arrow',22,32,()=>chevron(0,0,1,1,1))
make('Spark',24,30,()=>star(0,0,11,'white'))
make('Disc',64,32,()=>oval(0,0,32,16,'white'))
`].join('\n'))
const b=fs.readFileSync('../Lead3/rescue.cjs','utf8').split('\n')
;(async()=>{const ui={}
for(let id of [43,44]){ui[id]=await require('@napi-rs/canvas').loadImage(d+'../'+id+'.png')}
eval([a[20],a[21],a[24],...a.slice(29,34),...a.slice(a.findIndex(x=>x.startsWith('function star')),a.findIndex(x=>x.startsWith('if(direction)'))),`
function make(name,w,h,draw){let cv=createCanvas(w*2,h*2);c=cv.getContext('2d');c.scale(2,2);c.translate(w/2,h/2);draw();fs.writeFileSync(d+name+'.png',cv.toBuffer('image/png'))}
const age=0
for(let run of [true,false])make(run?'ToCatch':'ToRun',480,150,()=>{c.translate(-12,0)
${b.slice(3,9).join('\n')}
${b.slice(b.findIndex(x=>x.includes('translate(165')),b.findIndex(x=>x.includes('oval(0,0,51`)'))<0?b.findLastIndex(x=>x.includes('oval(0,0,51')):b.findIndex(x=>x.includes('oval(0,0,51`)'))).join('\n')}
oval(0,0,52,52,'#112637',ink,4)
})
make('Ring',104,104,()=>{c.beginPath();c.arc(0,0,43,0,tau);c.strokeStyle='white';c.lineWidth=10;c.stroke()})
make('Saved',90,90,()=>{oval(0,0,42,42,ink);line('M-21 0 L-5 16 L22 -16','#70ffce',11)})
`].join('\n'))
})()
