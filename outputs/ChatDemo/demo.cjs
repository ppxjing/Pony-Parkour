const fs=require('fs'),sharp=require('sharp'),{createCanvas,loadImage,Path2D}=require('@napi-rs/canvas')
const a=fs.readFileSync('../ChaseBar/totals.cjs','utf8').split('\n'),ui={}
function state(t){
 let gain=(start,n,d)=>Math.floor(n*Math.max(0,Math.min(1,(t-start)/d)))
 let d=1780-gain(3.1,12,.55)-gain(4,200,1.6)+gain(6.7,212,1.8)
 let net=t>3.1&&t<5.7?-1:t>6.7&&t<8.6?1:0
 return {scores:[1240,980],rates:[0,0],d,run:false,raw:d,u:t,speed:0,hits:[],net,giftRate:0}
}
function chat(c,t,pt,bar,ink,box,txt,oval,star,poly){
 const intro=t>.8&&t<2.85
 for(let i=0;i<2;i++){
 const dir=i?-1:1,x=i?997:283,word=i?'RUN':'CATCH',color=i?'#ffb4d0':'#91f8ef',accent=i?'#ff528d':'#21ecf7'
 const age=t-(i?6.36:2.76),active=age>0&&age<(i?2.7:3.35)
 const k=active?1+.045*Math.sin(age*14):1
 c.save();c.translate(x,224)
 box(-145,-26,290,56,24,ink,ink,3);box(-144,-27,288,52,24,color,ink,4)
 txt(i?'980':'1,240',i?-78:81,0,33,ink)
 c.save();c.translate(-dir*59,0);c.scale(k,k)
 if(active){c.shadowColor=accent;c.shadowBlur=22}
 box(-78,-23,156,47,19,active?'#fffce1':'#fffdf2',ink,4)
 c.shadowBlur=0
 function bubble(x,y,r,col){
 c.save();c.translate(x,y);c.scale(r,r);box(-19,-15,38,28,10,col);poly([[-11,9],[-13,22],[3,10]],col)
 for(let j=-1;j<=1;j++)oval(j*9,0,2.6,2.6,'white')
 c.restore()}
 bubble(-49,0,.95,ink);txt(word,21,0,27,ink)
 c.restore();c.restore()
 if(intro||active){
 let v=intro?t-.8:age
 const anchor=i?1062:218
 const count=i?Math.ceil(Math.min(1,age/2.14)*212):age<1.24?12:12+Math.ceil(Math.min(1,(age-1.24)/1.6)*200)
 const text=intro?('Type '+word).slice(0,Math.floor(v*11))+(v<1.05||Math.sin(v*12)>0?'|':''):word+' ×'+count
 c.save();c.translate(anchor,315);c.globalAlpha=Math.min(1,v*7,((intro?2.85:i?9.06:6.11)-t)*6)
 box(-125,-25,250,60,25,ink);box(-125,-30,250,59,25,intro?'#fff7dc':color,ink,5)
 poly([[-14,-27],[0,-46],[14,-27]],ink);poly([[-10,-25],[0,-39],[10,-25]],intro?'#fff7dc':color)
 if(active)bubble(-91,0,.85,ink)
 txt(text,active?18:0,0,intro?32:30,ink)
 c.restore()
 }
 if(active){
 for(let j=0;j<5;j++){
 let v=(age-j*.14)/.72;if(v<0)continue;v%=1
 let px=x-dir*56+(pt-x+dir*56)*v,py=199-30*v-67*Math.sin(Math.PI*v)
 c.save();c.globalAlpha=Math.sin(v*Math.PI);c.shadowColor=accent;c.shadowBlur=9
 oval(px,py,9,9,accent,ink,2);oval(px-2,py-2,4,4,'white');c.restore()
 }
 if(age>.34)for(let j=0;j<6;j++){let q=(age*2+j/6)%1;star(pt+Math.cos(j*5)*q*48,bar+Math.sin(j*5)*q*40,11*(1-q),'#fff9cc',q*3)}
 }
 }
}
const paint=eval('('+[...a.slice(19,100),...a.slice(101,112),...a.slice(153,155),'chat(c,t,pt,bar,ink,box,txt,oval,star,poly)',...a.slice(171,190),'c.restore()','}', 'chaseBelowMeter()','}'].join('\n').replace('126 / 500','1000 / 2000').replace('115+9','83+12').replace('pt,397','pt,385')+')')
;(async()=>{
const root='../../Assets/_Project/Resources/'
for(let id of [4,43,44])ui[id]=await loadImage(await sharp(root+'HunterHUD/'+id+'.png').resize(id===4?360:154).png().toBuffer())
const bg=await loadImage(await sharp('../../Logs/CenterCheck/Center1.png').extract({left:247,top:136,width:782,height:440}).resize(1280,720).png().toBuffer())
const cast=await loadImage(await sharp(root+'RoundResults/SwitchCast.png').resize(400).png().toBuffer())
const frames=[]
for(let i=0;i<150;i++){
 const cv=createCanvas(1280,720),c=cv.getContext('2d')
 paint(c,cast,bg,i/15)
 const pic=sharp(cv.data(),{raw:{width:1280,height:720,channels:4}}).resize(720,405)
 if([0,30,53,74,114].includes(i))await pic.clone().toFile(i+'.png')
 frames.push(await pic.raw().ensureAlpha().toBuffer())
 if(process.argv[2]&&i===30)return
}
await sharp(Buffer.concat(frames),{raw:{width:720,height:405*150,channels:4,pageHeight:405}}).gif({delay:67,effort:2,dither:.15,colours:192}).toFile('Chat.gif')
console.log((await sharp('Chat.gif').metadata()).pages)
})()


