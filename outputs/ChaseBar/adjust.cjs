let fs=require('fs'),s=fs.readFileSync('playerAI.js','utf8')
s=s.replace('if(diff<10)','if(diff<(id===8?21:11))').replace('ctx.putImageData(im,0,0);return cv',`ctx.putImageData(im,0,0)
 ctx.save();ctx.globalCompositeOperation='destination-in'
 for(let dim=0;dim<2;dim++){
 let g=ctx.createLinearGradient(0,0,dim?0:w,dim?h:0)
 let edge=dim?.048:id===8?.16:.1
 g.addColorStop(0,'#0000');g.addColorStop(edge,'#000');g.addColorStop(1-edge,'#000');g.addColorStop(1,'#0000')
 ctx.fillStyle=g;ctx.fillRect(0,0,w,h)
 }
 ctx.restore();return cv`)
s=s.replace('0?630:700','0?588:634').replace('333:312','350:327').replace('large?451:444','large?438:438').replace('let cv=keyWhite','let cv=keyWhite')
s=s.replace(' c.drawImage(cv,-w/2,-hh/2,w,hh)\n c.restore()',` c.drawImage(cv,-w/2,-hh/2,w,hh)
 c.restore()
 let hit={0:4.7,8:1.1,1:1.65,6:2.05,3:1.32,4:1.35}[id],age=a-hit
 if(age>0&&age<1.08){
 const dest=198+884*state(time).raw/4000,origin=x-side*(large?148:80),color=p>0?'#f28aff':'#82f7ff'
 c.save();c.shadowColor=color;c.shadowBlur=9
 for(let i=0;i<19;i++){
 let q=(age-i*.017)/.73
 if(q<0||q>1)continue
 let z=q*q*(3-2*q),xx=origin*(1-z)+dest*z+side*77*Math.sin(z*Math.PI),yy=445-274*z-85*Math.sin(z*Math.PI)
 c.globalAlpha=(1-i/19)*Math.min(1,(1-q)*9)
 c.fillStyle=i%3?color:'white';c.beginPath();c.arc(xx,yy,8-i*.34,0,2*Math.PI);c.fill()
 }
 c.restore()
 }`)
fs.writeFileSync('playerAI.js',s)
