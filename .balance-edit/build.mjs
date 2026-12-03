import fs from 'node:fs/promises';
import {FileBlob,SpreadsheetFile} from 'file:///C:/Users/27301/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/@oai/artifact-tool/dist/artifact_tool.mjs';
const root='D:/gitcolon/Pony-Parkour';
const w=await SpreadsheetFile.importXlsx(await FileBlob.load(root+'/.balance-edit/Hunter_or_Prey_TT_Gifts.xlsx'));
const s=w.worksheets.getItemAt(0), t=w.worksheets.getItemAt(1), u=w.worksheets.getItemAt(2);
const before=(await w.render({sheetName:s.name,range:'D6:G8',scale:1,format:'png'}));
await fs.writeFile(root+'/.balance-edit/before.png',new Uint8Array(await before.arrayBuffer()));
const gifts=[
 [1,'铁锤眩晕','Hammer Stun','锤中一只羊，显示眩晕图标，移速降低50%，持续2秒。','Buff'],
 [1,'星星加速','Star Boost','星星落在一只羊身上，移速提高30%，持续3秒，奔跑带尾迹。','Debuff'],
 [1,'冠名大羊','Named Sheep','昵称跟随专属羊，最多99次成长。体型越大越慢，满30次后狂暴时慢追、不跳跃，限一层。',null],
 [10,'保护泡泡','Safety Bubble','立即保护牧羊女，10秒内持续抵挡羊的撞击，结束后泡泡消失。','Buff'],
 [10,'枕头遮挡','Pillow Cover','主人的枕头落到镜头前，遮住约40%画面，持续3秒后滑走。','Debuff'],
 [10,'微型正极电池','Hunter Cell I','电池落地通电，5秒内固定向Hunter推进50点，电量逐格耗尽。',null],
 [10,'微型负极电池','Prey Cell I','电池落地通电，5秒内固定向Prey推进50点，电量逐格耗尽。',null],
 [20,'正极骰子','Hunter Dice','普通骰子从床沿滚下，按点数向Hunter推进60、100、140、180、220或300点。',null],
 [20,'负极骰子','Prey Dice','普通骰子从床沿滚下，按点数向Prey推进60、100、140、180、220或300点。',null],
 [30,'影分身','Shadow Clones','身边出现6个分身，持续10秒。Hunter时单次礼物最多协助抓2只羊，Prey时吸引狂暴羊。','Buff'],
 [30,'主人打喷嚏','Owner Sneeze','床边响起喷嚏，龙卷风定向吹飞牧羊女及其周围0.5米内的羊，连续命中可叠高。',null],
 [30,'小型正极电池','Hunter Cell II','电池落地通电，5秒内固定向Hunter推进160点，电量逐格耗尽。',null],
 [30,'小型负极电池','Prey Cell II','电池落地通电，5秒内固定向Prey推进160点，电量逐格耗尽。',null],
 [100,'大型正极电池','Hunter Cell III','电池落地通电，10秒内固定向Hunter推进580点，电量逐格耗尽。',null],
 [100,'大型负极电池','Prey Cell III','电池落地通电，10秒内固定向Prey推进580点，电量逐格耗尽。',null],
 [199,'玩具老虎机','Toy Slots','自动开奖，方向正负各50%。90%推进1000点，10%推进3000点，开奖后立即结算。',null],
 [299,'巨型正极电池','Hunter Cell IV','巨型电池落地通电，10秒内固定向Hunter推进1900点，电量逐格耗尽。',null],
 [299,'巨型负极电池','Prey Cell IV','巨型电池落地通电，10秒内固定向Prey推进1900点，电量逐格耗尽。',null],
 [100,'跳圈加码','Ring Challenge','10秒内连续穿圈，每圈加1至3分，最多加12分。撞圈弹开扣1分并重置连击，狂暴羊避让。',null],
 [399,'玩具火车过境','Toy Train','火车撞飞羊和牧羊女。羊高度固定，主控在2秒连击窗口内受撞可叠高，单段最多突破房顶一次。',null],
 [500,'跳舞机器人','Dancing Robot','机器人跳舞20秒，接触它的羊消失并给主播计分，每秒最多计2只，单次礼物最多计40只。','Buff'],
 [1000,'主人之手','Owner Hand','巨手拍中狂暴羊，羊消失补刷。立即切为Hunter并清空翻转进度，命中不计抓羊得分。','Buff'],
 [1000,'主人之脚','Owner Foot','巨脚踩中白羊，羊消失补刷。立即切为Prey并清空翻转进度，命中不计抓羊得分。','Debuff']
];
const free=[
 [1,null,null,'点赞 · 免费',null,'点赞盲盒\nLike Box','每150赞随机开出磁铁、弹簧鞋或肥皂，多出的赞计入下一轮。','web_like',null,null],
 [2,null,null,'评论 · 免费',null,'评论推极性\nHunter / Prey Vote','6推Hunter、8推Prey。每条有效评论1点，每侧每秒最多1点，累计99点后独立冷却60秒。',null,null,null]
];
s.getRange('A4:J40').clear({applyTo:'contents'});
for(let r=4;r<=28;r++){
 if(r>15)s.getRange(`A${r}:J${r}`).copyFrom(s.getRange('A10:J10'),'all');
 s.getRange(`A${r}:J${r}`).format.rowHeight=76;
}
s.getRange('A4:J5').values=free;
gifts.sort((a,b)=>a[0]-b[0]);
const data=gifts.map((g,i)=>[i+3,i===0?'Blue Lightning':'待绑定',null,g[0],null,g[1]+'\n'+g[2],g[3],i===0?'SheepSlow':null,g[4],null]);
s.getRange('A6:J28').values=data;
s.getRange('A2').values=[['2项免费互动 + 23个付费礼物。翻转门槛4000点，新增数值为首轮测试建议，平台礼物映射待确认。']];
t.getRange('A2').values=[['原平台礼物价位参考。允许增加同价位位置，已取消3000档，完整效果与价格见第一张表。']];
const rules=[
 ['版本状态','首轮平衡建议。已接受的玩法按对话更新，新增概率、配额、时长和4000点门槛待实际游玩验证。'],
 ['极性条与翻转','使用当前阶段的翻转进度0—4000。朝相反阵营推进时加进度，朝当前阵营推进时减进度，最低0。达到4000后切换阵营，并归零，下一轮再累计。'],
 ['电池 · 四档','价格10/30/100/299，每档Hunter、Prey各一款。总量50/160/580/1900，时长5/5/10/10秒。效率5/5.33/5.8/6.35点每币。'],
 ['电池 · 并发与溢出','各电池独立计时，按有效充能量结算。达到0或触发翻转时，未能应用的电量暂存到该电池，待方向再次能产生作用时释放，最长保留30秒。任何时刻结算速率不超过该电池原每秒速率。'],
 ['推条 · 同时到达','同一结算帧的Hunter/Prey普通推条先分别求和再抵消，按净值更新。普通推进达到4000后翻转归零，剩余净值继续按原目标方向结算。'],
 ['评论 · 速度与冷却','每侧全房间共享每秒最多1条计分，单条1点。各侧累计计入99点后冷却60秒。两侧独立。UI同位置更新+1至+99，其余评论不计分。长期上限约0.623点每秒每侧。'],
 ['免费与10币对比','10币电池50点，5秒兑现，相当于50条有效评论。免费累计这50点至少约50秒。点赞盲盒不直接推极性条，无法用点每币与免费点赞直接比较。'],
 ['骰子 · 点数与概率','1—6点依次推进60/100/140/180/220/300。概率40%/25%/15%/10%/7%/3%，平均112.4点。对照20币电池总量100点，随机均值溢价12.4%。'],
 ['老虎机 · 开奖','199币，先以50%/50%确定Hunter或Prey，再以90%/10%决定1000或3000点。两次抽取独立，单方向大奖概率5%，绝对推进均值1200点，约6.03点每币。方向相反可抵消既有进度。'],
 ['1000档 · 优先级','主人之手指定Hunter，主人之脚指定Prey，效果触发时立即设定阵营并清零翻转进度。同阵营触发也清除对方已经积累的翻转进度。多个1000礼物按接收顺序逐次表现和结算。'],
 ['1000档 · 后续争夺','大手大脚每次只结算一次翻转。此前电池的剩余电量继续按原方向作用，可以重新累积反转。无额外锁条期。刚触发的大额效果应在画面明确署名并展示完整落地动作。'],
 ['点赞 · 磁铁','牧羊女做Call动作，前方范围内的羊向她靠近一步。正负极均向内拉。'],
 ['点赞 · 弹簧鞋','持续10秒，每次按空格均为高跳。重复开出刷新剩余时长到10秒。'],
 ['点赞 · 肥皂','持续10秒，松键仍滑行、转向有惯性。重复开出刷新剩余时长到10秒。'],
 ['铁锤 · 并发','单只羊移速降低50%持续2秒。多份优先分配不同羊，重复命中续时，单羊剩余减速时间最多4秒。'],
 ['星星 · 并发','单只羊移速提高30%持续3秒。多份优先分配不同羊，重复命中续时，单羊剩余加速时间最多6秒。星星与铁锤同时存在时速度倍率相乘，各自独立到期。'],
 ['冠名羊 · 成长','每个观众绑定一只羊，最多99次成长。缩放=1+0.8×次数/99，移速倍率=1−0.5×次数/99，最多1.8倍体型、最低50%原速。满30次进入大羊状态，不跳跃、限一层，狂暴时仍慢速主动追逐。'],
 ['冠名羊 · 持续','本局内羊消失后，将该观众的昵称和成长迁移到其补刷羊。下一局重置成长。满99次后继续赠送不增加体型，UI明确显示已达上限。'],
 ['泡泡 · 范围','10秒内抵挡羊撞击。火圈撞击、火车、龙卷风和极性翻转继续各自结算。重复赠送刷新剩余时长到10秒。'],
 ['枕头 · 遮挡','遮挡约40%游戏画面3秒，保留主控附近、极性条与关键计时可读。重复触发延时，连续遮挡最多6秒。'],
 ['影分身 · 配额','6个分身持续10秒。Hunter阶段单次礼物合计最多协助抓2只羊。Prey阶段每个分身吸引附近狂暴羊，受一次撞击后消失。多次礼物各自结算。'],
 ['喷嚏 · 位移','每次生成一股沿床边向触发时主控位置前进的风。主控及其0.5米内羊首次吹高1.5米，空中再命中加高0.75米，最多3米，落地重置。'],
 ['跳圈 · 得分','100币，10秒。火圈主动迎面移动，成功连续奖励1/2/3分，后续每圈3分，单次最多加12分。撞圈扣1分并弹开，连续奖励归1。扣分不低于本局0分。狂暴羊避让跳圈区域。'],
 ['机器人 · 得分','500币，持续20秒，触碰羊自动计分。每秒最多2只、单次最多40只。每只按一次普通抓羊的基础分计分，补刷点避开机器人碰撞区。复用现有跳舞资产。'],
 ['火车 · 连击','399币。羊受撞固定高度；主控首次为基础高度，2秒内再受火车撞击则升阶并刷新窗口，超时重置。同段最多突破房顶一次，最高到屋顶上方一个主控身高。基础高度和每阶高度依场景标定。'],
 ['固定羊数与计分','按既定规则补刷，保持规定羊数。大手大脚命中不计抓羊得分，机器人和分身在配额内按普通抓羊计分。其他礼物移动羊不会自动计为抓获。'],
 ['价值审查结论','10/30电池小幅补条，100/299提高每币效率。跳圈399降至100，火车500降至399，降低操作失败或单次位移的价格。500机器人持续自动得分，1000立即指定阵营翻转。'],
 ['待验证项','尚无完整实机局长、普通抓羊目标和玩家操作数据。12分跳圈上限、40只机器人上限需要与本局目标核对后实测。本表不把未实测数值描述为最终平衡。'],
 ['技术与美术','web_like与SheepSlow沿用旧表、待联调确认。其他技术字符串、TT礼物映射与指令PNG待补。图需透明背景、1:1、至少512×512。']
];
u.getRange('A2:B45').clear({applyTo:'contents'});
for(let r=2;r<=rules.length+1;r++){
 if(r>13)u.getRange(`A${r}:B${r}`).copyFrom(u.getRange('A13:B13'),'all');
 u.getRange(`A${r}:B${r}`).format.rowHeight=90;
}
u.getRange(`A2:B${rules.length+1}`).values=rules;
u.getRange('B1').values=[['规则与首轮测试参数']];
// Retain the original platform inventory as a reference, and state actual required quantities.
t.getRange('J3').values=[['本次效果数量 / 待绑定']];
const counts=new Map();
for(const g of gifts)counts.set(g[0],(counts.get(g[0])??0)+1);
const shown=new Set();
const original=t.getRange('A4:J27').values;
for(let i=0;i<original.length;i++){
 const price=original[i][3];
 if(typeof price==='number'&&!shown.has(price)){
  t.getRange(`J${i+4}`).values=[['本次'+(counts.get(price)??0)+'个效果，映射待确认']];
  shown.add(price);
 }
}
t.getRange('A2').values=[['原平台礼物库存参考，新增同价位数量及映射待平台确认。23个付费效果与建议价格见第一张表。']];
w.recalculate();
if(gifts.length!==23)throw new Error('Gift count mismatch');
for(const g of gifts){if(g[2].length>20||g[3].length>80)throw new Error('Text limit '+g[1]);}
await fs.mkdir(root+'/outputs/balanced',{recursive:true});
await (await SpreadsheetFile.exportXlsx(w)).save(root+'/outputs/balanced/Hunter_or_Prey_TT_Gifts.xlsx');
for(const [file,range] of [['progress','D11:G23'],['top','D25:G28']]){
 const p=await w.render({sheetName:s.name,range,scale:1,format:'png'});
 await fs.writeFile(root+'/.balance-edit/'+file+'.png',new Uint8Array(await p.arrayBuffer()));
}
console.log(JSON.stringify({count:gifts.length,diceMean:112.4,slotMean:1200,threshold:4000}));
