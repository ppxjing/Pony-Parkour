const fs=require('fs')
let s=fs.readFileSync('mood.cjs','utf8')
function sub(a,b,r){let i=s.indexOf(a),j=s.indexOf(b,i+1);if(i<0||j<0)throw Error(a);s=s.slice(0,i)+r+s.slice(j)}
sub('function face','function chase',`function pic(i,x,y,w,h){const im=ui[i];h=h||w*im.height/im.width;c.drawImage(im,x-w/2,y-h/2,w,h)}
`)
s=s.replace('#101b34','#062d33').replace('italic 900 ','italic bold ').replace('"Arial Black",Arial','"Comic Sans MS",Arial')
sub(' box(-100',' c.restore()\n}',` box(-105,43,210,49,24,prey?'#36283e':'#fff8e7',ink,5)
 pic(prey?41:40,0,67,144)
`)
sub('c.drawImage(bg','if(wait){',`c.drawImage(bg,0,0,1280,720)
pic(4,640,659,353);pic(43,548,652,57);txt('126 / 500',674,656,32,ink)
c.save();c.translate(190,6);c.scale(.75,.75)
`)
sub('let color=run','}else{\n chase',`let color='#ffbf0d'
 c.translate(600,91)
 poly([[-90,-10],[55,-10],[55,-32],[99,0],[55,32],[55,10],[-90,10]],ink)
 poly([[-85,-5],[61,-5],[61,-20],[88,0],[61,20],[61,5],[-85,5]],color)
 oval(0,0,50,50,'#fff2c9',ink,6);c.beginPath();c.arc(0,0,41,-tau/4,tau*(.75-power));c.strokeStyle=color;c.lineWidth=9;c.stroke()
 txt(sec,0,-1,52,ink);c.restore()
`)
sub('box(67,Y','if(receipt',`box(69,Y-31,1062,69,33,'#e3ceac',ink,6)
box(69,Y-34,1062,62,31,'#fff9e9',ink,5)
c.save();box(76,Y-28,1048,50,25,'#f8f2e8');c.clip()
c.fillStyle='#9f3877';c.fillRect(70,Y-28,x-70,55)
c.fillStyle='#c05690';c.fillRect(70,Y-26,x-70,8)
c.fillStyle='#752a61';c.fillRect(70,Y+15,x-70,8)
for(let i=1;i<20;i++){let z=110+49*i;c.fillStyle=z<x?'#f6b7d155':'#decfbe';c.fillRect(z-2,Y+7,4,15)}
c.restore()
c.fillStyle=ink;c.fillRect(597,Y-30,6,56)
for(let j of [-1,1]){c.save();c.translate(600,Y-3);c.scale(1,j);poly([[-22,52],[0,20],[22,52]],ink);poly([[-12,47],[0,30],[12,47]],'#fff5cb');c.restore()}
heart(76,Y-3,1.91)
c.save();c.translate(1120,Y-3);c.scale(1.42,1.42)
let flame=new Path2D('M-4 -35 Q-3 -16 -19 -6 L-22 -18 C-50 34 23 51 29 7 Q30 -5 21 -18 Q23 -5 14 -4 Q20 -22 -4 -35')
c.fillStyle='#ed4266';c.fill(flame);c.strokeStyle=ink;c.lineWidth=4;c.stroke(flame)
c.fillStyle='#ffb8c4';c.fill(new Path2D('M0 -10 C-3 0 -17 4 -12 18 Q-1 33 11 18 Q18 7 0 -10'));c.restore()
`)
sub('c.save();c.shadowColor=d','(async()=>{',`c.save();c.translate(x,Y-6);c.rotate(d>2000?.046*Math.sin(t*25):.045*Math.sin(t*5))
pic(d>2000?44:43,0,0,d>2000?137:150)
c.restore()
if(Math.abs(x-600)<83){poly([[582,328],[600,304],[618,328]],ink);poly([[588,325],[600,309],[612,325]],'white')}
c.restore()
for(let [i,name,z,ic] of [[1,'LUNA',112,43],[2,'MAX',1168,44],[3,'KIKI',1168,43]]){
 let yy=i===3?103:43
 box(z-94,yy-24,188,52,25,'#e8c192',ink,4);box(z-94,yy-26,188,49,24,'#fff0cc',ink,4)
 pic(ic,z-61,yy-3,49);txt(i+'  '+name,z+22,yy-3,23,ink)
}
}
`)
s=s.replace("const bg=await uri",`const sprites={}
for(let i of [4,40,41,43,44])sprites[i]=await uri(sharp('../../Assets/_Project/Resources/HunterHUD/'+i+'.png'))
const bg=await uri`).replace('left:244,top:137,width:1020,height:340}).resize(1200,400).blur(4)','left:244,top:136,width:1020,height:440}).resize(1280,720,{fit:"fill"})')
s=s.replace('let a=new Image','const ui={};for(let [i,u] of Object.entries(${JSON.stringify(sprites)})){ui[i]=new Image;ui[i].src=u}let a=new Image').replace('Promise.all([a.decode(),g.decode()]','Promise.all([a.decode(),g.decode(),...Object.values(ui).map(i=>i.decode())]').replace('Mood.html','Flock.html').replace('width=1200 height=400','width=1280 height=720').replace('100vw,1200px','100vw,1280px').replace("p>0?'#ffafd9':gold","p>0?'#ffafd9':'#fff9eb'")
fs.writeFileSync('flock.cjs',s)
for(let a of ['check','capture'])fs.writeFileSync(a+'Flock.cjs',fs.readFileSync(a+'Mood.cjs','utf8').replaceAll('Mood','Flock').replace('width:1200,height:400','width:1280,height:720').replace('height:528','height:884').replace('*132','*221'))
