const fs=require('fs')
let s=fs.readFileSync('render.cjs','utf8').split('let frames=[]')[0]+'})();'
s=s.replace('[[.55,480],[1.75,480],[3.5,-40],[4.65,40]]','[[.3,40],[1.25,480],[2.48,480],[4.65,-40]]').replace('cross=1.763','cross=1.25+.68*([0,1].reduce((v)=>v,.822))')
.replace('([0,1].reduce((v)=>v,.822))','(rev?.8215:.8238)')
.replace("('FLIP IN  '+Math.ceil(-age)+'s')","((rev?'CATCH IN ':'RUN IN ')+Math.ceil(-age)+'s')")
.replace("wait?'#fff477'","wait?(rev?'#ffdf52':'#f2bfff')")
.replace('let y=176;',`let y=176;
if(wait){
let f=run(1+age/5),hue=rev?gold:'#e5a1ff';
box(485,55,230,7,4,ink);box(486,56,228*(1-f),5,2,hue)
}`)
.replace('for(let k=0;k<2;k++){',`if(wait){
let power=run(1+age/5),hue=rev?gold:'#e5a1ff';
for(let k=0;k<2;k++){
let s=k?103:110,side=k?1:-1,px=x+side*(91-15*power+2*Math.sin(t*9)),m=cast.width/2,n=cast.height/2;
c.save();c.translate(px,y-1);c.scale(1,.13);c.beginPath();c.arc(0,0,41,0,tau);c.fillStyle='#21193180';c.fill();c.restore();
c.save();c.translate(px,y-1);c.scale(1,1+.024*Math.sin(t*9));c.rotate(-side*(.08+power*.055));
c.shadowColor=hue;c.shadowBlur=6+power*15;
if(k){
let dark=rev?1-power:power;
if(dark<.5)c.scale(-1,1);
c.filter=dark<.5?'sepia('+dark*1.8+') hue-rotate(245deg) saturate('+(1+dark*5)+')':'saturate('+(dark*2-1)+') brightness('+(1+1.65*(1-dark))+')';
c.drawImage(cast,m,dark<.5?0:n,m,n,-s/2,-s,s,s);
}else c.drawImage(cast,0,0,m,n,-s/2,-s,s,s);
c.restore();
}
for(let j=0;j<12;j++){let u=(t*1.45+j*.381)%1;c.save();c.globalAlpha=Math.sin(Math.PI*u);c.translate(x+Math.sin(j*64)*36*(1-u),169-95*u);c.rotate(j+t);box(-2,-5,4,10,2,hue);c.restore()}
c.save();c.translate(x,121);let p=1+.08*Math.sin(t*11);c.scale(p,p);txt('VS',0,0,25,hue,6);c.restore();
if(Math.abs(power-.5)<.045){c.save();c.globalAlpha=1-Math.abs(power-.5)/.045;c.translate(x+84,124);c.fillStyle='#fff';c.shadowColor=hue;c.shadowBlur=22;c.beginPath();c.arc(0,0,44,0,tau);c.fill();c.restore()}
}else for(let k=0;k<2;k++){`)
.replace("gap+' TO SAVE'","gap+(rev?' TO KEEP RUNNING':' TO KEEP CATCHING')")
.replace("Chase.html","Duel.html").replace('t=6.5','t=12.15').replace('看反转','抓羊倒计时')
s=s.replace("let steps=", "let steps=").replace("cross=1.25+.68*(rev?.8215:.8238)","cross=1.25+.68*(rev ? .8215 : .8238)")
fs.writeFileSync('duel.cjs',s)
