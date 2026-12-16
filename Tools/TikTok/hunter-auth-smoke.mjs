import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {randomUUID} from 'node:crypto';
import {once} from 'node:events';
import path from 'node:path';
import {WebSocketServer} from './vendor/ws/wrapper.mjs';

const exe = path.resolve(process.argv[2] || 'Builds/HunterRelease-1.0.1/HUNTER or PREY.exe');
async function check(label, expected, override, args = []) {
  const server = new WebSocketServer({host:'127.0.0.1', port:0});
  await once(server, 'listening');
  const token = randomUUID(), session = randomUUID();
  const env = {...process.env};
  delete env.TOY_DASH_GAME_ID;
  if (override !== undefined) env.TOY_DASH_GAME_ID = override;
  const start = Date.now();
  const child = spawn(exe, ['-batchmode','-nographics','-logFile',path.resolve('Logs',label+'.log'),
    '--ws-port',String(server.address().port),'--session-id',session,'--auth-token',token,
    '--play-id','222','--language','en',...args], {env, windowsHide:true});
  const exit = once(child,'exit');
  try {
    const signal = AbortSignal.timeout(30000);
    const auth = new Promise((resolve,reject) => {
      server.once('connection', ws => {
        ws.once('message', data => resolve([ws,data]));
        ws.on('error',reject);
      });
      signal.onabort = () => reject(new Error('AUTH timeout'));
    });
    const [ws,data] = await Promise.race([auth, exit.then(([code]) => {throw Error('Player exited '+code)})]);
    const msg = JSON.parse(data);
    assert.equal(msg.type,'AUTH');
    assert.equal(msg.client_info.game_id,expected);
    assert(msg.auth_token === token && msg.session_id === session);
    ws.send(JSON.stringify({type:'AUTH_RESULT',success:true}));
    console.log(label, expected, Date.now()-start+'ms');
  } finally {
    for (const ws of server.clients) ws.terminate();
    server.close();
    if (child.pid && child.exitCode === null) child.kill();
    if (child.pid) await exit;
  }
}
await check('hunter-default','7715411641969494804');
await check('hunter-env','333','333',['--game-id=']);
await check('hunter-cli','444','333',['--game-id','444']);
