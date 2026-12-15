const {spawnSync}=require('child_process');
for(let j of [1,3]){
let a=['-v','error','-y','-i','Media/Tutorial-'+j+'.mp4','-framerate','30','-i','CineTake/Run/%04d.jpg'];
let f=[],parts=[],idx=2;
function add(input,start,end,card,output=end-start){
let i=parts.length,tag='c'+i;
let filter='['+input+':v]trim=start_frame='+start+':end_frame='+end+',setpts=PTS-STARTPTS,';
if(input===1)filter+='scale=1080:996:out_range=tv,format=yuv420p,eq=contrast=1.055:gamma=1.14:saturation=1.15,pad=1080:1920:0:425,';
if(output!==end-start)filter+='setpts=PTS*'+output+'/'+(end-start)+',fps=30,tpad=stop_mode=clone:stop=2,trim=end_frame='+output+',';
filter+='setsar=1,format=yuv420p';
if(card!=null){a.push('-i','Revised/'+(j===3?'p2-0':'p0-'+card)+'.png');filter+='[a'+i+'];[a'+i+']['+(idx++)+':v]overlay=0:0'}
f.push(filter+'['+tag+']');parts.push('['+tag+']')}
if(j===1){add(1,0,60,0);add(1,60,126,1);add(0,83,149,2);add(0,192,293);add(1,149,220,4,60)}
else{add(0,0,25);add(1,141,224,4,70);add(0,95,409)}
f.push(parts.join('')+'concat=n='+parts.length+':v=1:a=0[out]')
a.push('-filter_complex',f.join(';'),'-map','[out]','-map','0:a','-c:a','copy','-c:v','libx264','-threads','6','-preset','veryfast','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart','Revised/Tutorial-'+j+'.mp4')
console.log(f.join(';'));if(spawnSync(process.env.FF,a,{stdio:'inherit',windowsHide:true}).status)throw Error("encode")
}
