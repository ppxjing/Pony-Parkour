let fs=require('fs'),s=fs.readFileSync('flow.cjs','utf8')
s=s.replace("[9,40,'MAX']","[9,40,'MAX'],[13,40,'MAX']").replaceAll('%34','%38').replace('max=33.99','max=37.99').replace('双方抵消</button>','双方抵消</button><button onclick="seek(32.9)">逆向推条</button>')
.replace('run?126:-126','run?165:-165').replace('sign>0?984:293','sign>0?1039:241').replace('r*.92','r*.46').replace("let xx=pt+direction*(24+v*141)","let xx=pt+direction*(24+v*Math.min(141,Math.max(50,Math.abs(pt-640)-37)))")
.replace("pic(sign>0?12:8,-82,-5,61)",`if(h.dur)pic(sign>0?12:8,-83,-5,54)
 else{box(-108,-23,48,34,11,'#fffdf7',ink,3);poly([[-98,10],[-98,21],[-84,10]],ink);for(let j=0;j<3;j++)oval(-96+j*12,-6,3,3,ink)}`)
.replace('run?646:814','run?623:814')
.replace('if(h.dur&&h.a<h.dur){','if(h.dur&&h.a<h.dur){')
.replace('let px=pt+sign*(24+v*130),py=bar-1','let px=pt+sign*(37+v*132),py=bar-26-10*Math.sin(v*Math.PI)')
.replace('box(407,228',`box(pt-10,bar-23,20,46,10,'#fffdf0',ink,4)
if(hits.length){c.save();c.globalAlpha=.95;box(pt-4,bar-16,8,32,4,hits.length>1?'#ffca28':hits[0].p>0?'#f47250':'#38bed6');c.restore()}
box(407,228`)
.replace('c.save();c.translate(anchor,fy','c.save();c.translate(anchor,fy')
.replace("txt(label,28,-5,h.dur===10?25:28,ink)","txt(label,27,-5,h.dur===10?24:26,ink)")
.replace('c.globalAlpha=.85*(1-v)','c.globalAlpha=.7*(1-v)')
.replace('let [i,name,z,ic]', 'let [i,name,z,ic]')
.replace('}\n}\n(async()=>{',`}
if(Math.abs(t-20)<.32){
 let p=(t-19.68)/.64
 c.save();c.translate(p*2900-830,0);c.rotate(.16)
 c.fillStyle=ink;c.fillRect(-750,-600,1500,1800);c.fillStyle='#ffe3a6';c.fillRect(-728,-600,1456,1800)
 pic(44,0,360,155);c.restore()
}
}
(async()=>{`)
fs.writeFileSync('flow.cjs',s)
let f=fs.readFileSync('checkFlow.cjs','utf8').replace('i<3400','i<3800').replace('if(Math.abs(expected-s.raw)', 'if(Math.abs(expected+(t>33?Math.floor(Math.min(3,t-33)*40/3+1e-7):0)-s.raw)').replace('0.7,2.5,3.24,5.22,12.2,22.6,25.4,29.3','0.7,2.5,3.24,5.22,12.2,22.6,29.3,34.55')
fs.writeFileSync('checkFlow.cjs',f)
fs.writeFileSync('captureFlow.cjs',fs.readFileSync('captureFlow.cjs','utf8').replace('elapsed%34','elapsed%38').replace('elapsed<34','elapsed<38'))
