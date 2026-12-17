import {createServer} from 'node:http';
import {createHash,createHmac,randomUUID} from 'node:crypto';
import {spawn} from 'node:child_process';
import {readFileSync, mkdtempSync, existsSync, mkdirSync} from 'node:fs';
import {once} from 'node:events';
import {setTimeout as sleep} from 'node:timers/promises';
import {fileURLToPath} from 'node:url';
import path from 'node:path';
import assert from 'node:assert/strict';

const here=fileURLToPath(new URL('.',import.meta.url));
const visual=process.argv.includes('--visual');
const catalog=process.argv.includes('--catalog');
const audience=process.argv.includes('--audience');
const flock=process.argv.includes('--flock');
assert(!flock || (!visual && !catalog && !audience),'Run --flock separately');
assert(!audience || (!visual && !catalog),'Run --audience separately');
const logs=path.resolve(process.env.TOYDASH_SMOKE_LOGS||path.join(here,'../../Logs'));
mkdirSync(logs,{recursive:true});
const dir=mkdtempSync(path.join(logs,'tt-smoke-'));
console.log(dir);
const secret=randomUUID(), acks=[];
let heartbeats=0, ended=false;
const api=createServer(async(req,res)=>{
  let raw='';
  for await(const chunk of req)raw+=chunk;
  if(req.url==='/event/ack')acks.push(JSON.parse(raw));
  if(req.url==='/heartbeat')heartbeats++;
  if(req.url==='/end_game')ended=true;
  res.end(JSON.stringify({err_no:0,data:{game_session_id:'123',heartbeat_interval_sec:2,next_heartbeat_in_sec:2}}));
});
api.listen(0,'127.0.0.1');
await once(api,'listening');
const child=spawn(process.execPath,[path.join(here,'standard-service.mjs'),'--editor-smoke','--game',process.argv.slice(2).find(x=>!x.startsWith('--'))||'E:/UnityHub/Editor/Unity.exe',
  '--game-id','111','--play-id','222','--data-dir',dir,'--webhook-port','0','--api-base','http://127.0.0.1:'+api.address().port],
  {stdio:'inherit',env:{...process.env,TIKTOK_APP_SECRET:secret,TOYDASH_FLOCK:flock?'1':'',TOYDASH_AUDIENCE:audience?'1':'',TOYDASH_SMOKE_FRAMES:(visual || audience || flock)?path.join(dir,'frames'):'',TOYDASH_CATALOG:catalog?path.join(dir,'catalog'):''}});
const exit=once(child,'exit');
const log=()=>existsSync(dir+'/unity.log')?readFileSync(dir+'/unity.log','utf8'):'';
try{
  const deadline=Date.now()+(visual || flock?550000:235000)+(catalog?400000:0);
  while(!log().includes('TT SCENE READY')){
    assert(child.exitCode===null && Date.now()<deadline,'Unity did not start');
    await sleep(500);
  }
  const url=JSON.parse(readFileSync(dir+'/service-state.json')).webhookUrl;
  const health=()=>fetch(new URL('/health',url)).then(r=>r.json());
  while(!(await health()).ready){assert(Date.now()<deadline);await sleep(100);}
  async function fire(id,instruction,count,valid=true,comment_text,viewer='Smoke'){
    const ts=Math.floor(Date.now()/1000);
    const body=JSON.stringify({event_id:id,event:'command',game_id:'111',play_id:'222',game_session_id:'123',ts_unix:ts,
      data:{message_id:id,instruction,count,comment_text,trigger_nick_name:viewer,trigger_encrypted_id:viewer.toLowerCase()+'-id'}});
    const signature=createHmac('sha256',valid?secret:'bad').update(['tiktok-game-interaction-webhook-v1',ts,id,createHash('sha256').update(body).digest('hex')].join('\n')).digest('hex');
    const r=await fetch(url,{method:'POST',body,headers:{'x-tiktok-event-id':id,'x-tiktok-webhook-timestamp':String(ts),'x-tiktok-webhook-signature':'v1='+signature}});
    assert.equal(r.status,valid?200:401);
    return r.json();
  }
  async function waitFor(marker){
    while(!log().includes(marker)){
      assert(child.exitCode===null && Date.now()<deadline,'Missing '+marker);
      await sleep(50);
    }
  }
  const expected=[];
  if(flock){
    let next=300;
    for(const count of [50,100]){
      for(const command of ['CalmCell10','RageCell10']){
        for(const viewer of count===100?['Smoke']:['Smoke',command==='CalmCell10'?'Smoke':'Guest']){
          const id=String(next++);
          await fire(id,command,count,true,undefined,viewer);
          expected.push([id,true]);
          if(count===100)assert((await fire(id,command,count,true,undefined,viewer)).duplicate);
        }
      }
      await waitFor(count===50?'TT FLOCK SPLIT PASS':'TT FLOCK COMBO PASS');
    }
  } else if(audience){
    const cases=[
      ['AudienceLike',299,true],['web_like',303,true],['AudienceLike',0,false],
      ['AudienceComment',5,true,' catch '],['RUN',3,true],['web_comment',2,true,'prey'],
      ['AudienceComment',1,false],['RUN',1,true,'CATCH'],['CATCH',0,false],
      ['AudienceComment',1,false,'RUN!'],['MORE',1,false],['UnknownGift',1,false,'RUN'],
      ['CATCH',2,true],['RUN',13,true,'RUN!'],['CATCH',11,true,'CATCH now']
    ];
    for(const [i,[command,count,ok,body]] of cases.entries()){
      const id=String(200+i);
      await fire(id,command,count,true,body);
      expected.push([id,ok]);
      if(i===0 || i===3) assert((await fire(id,command,count,true,body)).duplicate);
      if(i===0) await waitFor('TT LIKES 299');
      if(i===1) await waitFor('TT LIKES 602');
    }
    await waitFor('TT AUDIENCE PASS');
  } else {
    await fire('90','LightDice',10,false);
    await fire('91','UnknownGift',1);
    await fire('92','LightDice',0);
    await fire('93','LightDice',10);
    assert((await fire('93','LightDice',10)).duplicate);
    await fire('94','Gift08',2);
    await fire('95','Dark Dice',3);
    expected.push(['91',false],['92',false],['93',true],['94',true],['95',true]);
    if(visual || catalog){
      let id=100;
      async function send(command,count=1){
        const key=String(id++);
        await fire(key,command,count);
        expected.push([key,true]);
      }
      if(catalog){
        const commands=['BananaPeel','StarBoost','Palm','CalmCell10','RageCell10','HunterDice','PreyDice',
          'NamedSheep','BounceBubble','ShadowClones','HairDryer','ToySlots','RobotVacuum','ToyBlaster',
          'ToyTrain','ParcelTrap','ClawMachine','WakeOwner','OwnerFoot',
          'Star Accelerator','Purify Flock','Darken Flock','Lucky Sheep Spin','Bumper Vacuum',"Owner's Foot"];
        for(const [i,command] of commands.entries()){
          await waitFor('TT CATALOG READY '+i+' slot=');
          await send(command);
          await waitFor('TT CATALOG APPLIED '+i+' slot=');
          console.log('Applied',command);
        }
        await waitFor('TT CATALOG PASS '+commands.length);
      }
      if(visual) for(let i=0;i<3;i++){
        await waitFor('TT GROUP '+i+' READY');
        await send(i===2?'GiantStomp':'ToyTrain');
        await waitFor('TT GROUP '+i+' JOIN');
        const burst=[send('HairDryer'),send('ParcelTrap')];
        if(i===2)burst.push(send('ToyTrain'));
        else burst.push(send('BounceBubble',i===1?50:5));
        if(i===0)for(const command of ['ShadowClones','RocketSupport','BananaPeel','StarBoost','PillowCover'])burst.push(send(command));
        await Promise.all(burst);
      }
      if(visual) await waitFor('TT VISUAL PASS');
    }
  }
  while(child.exitCode===null && Date.now()<deadline)await sleep(250);
  assert.equal(child.exitCode,0);
  await exit;
  assert.deepEqual(acks.map(a=>[a.message_id,a.result]).sort(),expected.sort());
  assert(ended && heartbeats>0);
  if(!audience && !flock) assert(log().includes('TT SCENE PASS') && log().includes('TT HANDOFF PASS'));
  if(flock) console.log('TT FLOCK PASS signed gifts, retries, ACKs, heartbeat, end_game, videos and scores');
  else
  console.log('PASS signed webhook, duplicate, invalid requests, ACKs, heartbeat, end_game, Unity effects and coins');
}finally{
  if(child.exitCode===null)child.kill();
  api.close();
}
