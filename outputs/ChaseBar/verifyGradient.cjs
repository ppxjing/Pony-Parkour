const fs=require('fs'),src=fs.readFileSync('gradient.cjs','utf8')
const state=eval('('+src.slice(src.indexOf('function state'),src.indexOf('function paint'))+')')
let count=0
for(let i=0;i<7800;i++){
 let t=i/100,s=state(t),left=4000-s.d,right=s.d
 if(left+right!==4000||(left<right)!==s.run||Math.abs((1-s.raw/4000)*884-left/4000*884)>.222)throw Error('score '+t)
 for(let h of s.hits)if(!src.includes('anchor=sign>0?1089:191'))throw Error()
 count++
}
console.log(count)
