let fs=require('fs'),s=fs.readFileSync('story.cjs','utf8')
let a=s.indexOf('pic(4,640'),b=s.indexOf('for(let [i,name',a)
s=s.slice(0,a)+`pic(4,640,659,353);txt('126 / 500',640,655,34,ink)
c.save();c.translate(190,3);c.scale(.75,.75)
let sx=260+680*level,y=Y-27,dir=run?-1:1
box(32,Y-29,1136,67,31,'#d4b987',ink,6)
box(32,Y-34,1136,62,31,'#fff8e8',ink,5)
for(let i=0;i<=20;i++){
 let z=260+34*i
 if(i===10){line('M600 224 L600 283',ink,5);poly([[583,308],[600,282],[617,308]],ink)}
 else box(z-2,Y-(i%5?9:19),4,i%5?12:32,2,'#c5b59e')
}
for(let i=0;i<2;i++){
 let live=Boolean(i)===run
 c.save();c.translate(i?1052:148,Y-3)
 if(live)box(-111,-30,222,60,29,'#ffdf78',ink,5)
 c.globalAlpha=live?1:.49
 if(i)txt('PREY',live?15:0,-1,36,ink);else pic(40,live?16:0,0,149)
 if(live)line('M-98 0 L-90 9 L-76 -10',ink,7)
 c.restore()
}
box(sx-13,Y-31,26,57,12,'#ffca28',ink,5)
let bounce=18*Math.sin(Math.PI*clamp(age/.48))
for(let k=0;k<2;k++){
 let a=t*tau*2.25+k*2,sz=k?163:173,px=k?sx:sx-177-5*Math.sin(a),py=y-6-11*Math.abs(Math.sin(a))-bounce
 c.save();c.translate(px,py);c.rotate(.04*Math.sin(2*a))
 c.shadowColor='#19152673';c.shadowBlur=5;c.shadowOffsetY=5
 if(k&&wait)c.filter=run?'saturate('+(1-power*.82)+') brightness('+(1+power*.77)+')':'sepia('+power*.85+') hue-rotate(260deg) saturate('+(1+power*3)+')'
 c.drawImage(cast,k*m,run?n:0,m,n,-sz/2,-sz,sz,sz);c.restore()
 for(let j=0;j<3;j++){let u=(t*2.7+j/3)%1;oval(px-dir*(49+42*u),y-7-16*u*u,10*(1-u),8*(1-u),'#fff4e5ce')}
}
if(wait){
 c.save();c.translate(sx+229,129)
 box(-115,-32,230,64,31,'#fff1cf',ink,5)
 oval(-95,0,45,45,'#fff6df',ink,6);c.beginPath();c.arc(-95,0,36,-tau/4,tau*(.75-power));c.strokeStyle='#efa009';c.lineWidth=8;c.stroke()
 txt(sec,-95,-2,46,ink)
 if(run)pic(40,31,0,142);else txt('PREY',30,-1,38,ink)
 c.restore()
}
if(receipt&&receipt[0]<.75){
 let [u,p]=receipt,sign=Math.sign(p),z=sign>0?974:220
 c.save();c.globalAlpha=clamp((.75-u)*7)
 txt((p>0?'MAX +':'LUNA −')+Math.abs(p),z,351-18*u,32,'white',7)
 for(let j=0;j<3;j++){let q=clamp((u-.06*j)/.5),px=z+(sx-z)*q,py=Y+57+Math.sin(q*Math.PI)*30
 if(q>0&&q<1){c.save();c.translate(px,py);c.scale(sign,1);poly([[-12,-10],[10,0],[-12,10]],ink);poly([[-8,-5],[4,0],[-8,5]],'#ffcd36');c.restore()}}
 c.restore()
}
c.restore()
`+s.slice(b)
s=s.replace("pic(ic,z-61,yy-3,49);txt(i+'  '+name,z+22,yy-3,23,ink)","oval(z-63,yy-2,21,21,['','#ffce3c','#d4e4ee','#e8ab83'][i],ink,3);txt(i,z-63,yy-3,23,ink);txt(name,z+17,yy-3,23,ink)").replace('MoodStory.html','SheepTrack.html')
fs.writeFileSync('track.cjs',s)
for(let a of ['check','capture'])fs.writeFileSync(a+'Track.cjs',fs.readFileSync(a+'Story.cjs','utf8').replaceAll('MoodStory','SheepTrack').replaceAll('StoryAngry','TrackAngry').replaceAll('StoryCalm','TrackCalm'))
