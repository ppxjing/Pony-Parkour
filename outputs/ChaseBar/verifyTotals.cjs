const fs=require('fs'),src=fs.readFileSync('totals.cjs','utf8'),state=eval('('+src.slice(src.indexOf('function state'),src.indexOf('function paint'))+')')
let prev=[0,0]
for(let i=0;i<7400;i++){
 let s=state(i/100)
 if(s.scores.some((n,j)=>n<prev[j])||s.raw>2000)throw Error(i)
 prev=s.scores
}
for(let t of [0,4.5,8.5,12.5,23.5,34.5,50.5,51.4,73])console.log(t,state(t).scores,state(t).raw)
