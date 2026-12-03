import fs from 'node:fs/promises';
import {FileBlob,SpreadsheetFile} from 'file:///C:/Users/27301/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/@oai/artifact-tool/dist/artifact_tool.mjs';
const root='D:/gitcolon/Pony-Parkour';
const w=await SpreadsheetFile.importXlsx(await FileBlob.load(root+'/.gift-review/Hunter_or_Prey_TT_Gifts_edited.xlsx'));
const s=w.worksheets.getItemAt(0),t=w.worksheets.getItemAt(1),u=w.worksheets.getItemAt(2),c=w.worksheets.getItemAt(3);
const tiers={10:{species:'鸡翅膀',code:'S',amount:100,seconds:5},100:{species:'蝴蝶翅膀',code:'M',amount:580,seconds:10},299:{code:'L',amount:1900,seconds:10}};
const current=s.getRange('A4:J28').values.filter(row=>row[5]);
const main=[];
for(const row of current){
 const name=String(row[5]).split('\n')[0];
 if(name==='跳舞机器人')continue;
 if(name.includes('电池')){
  const purify=name.includes('安抚'),a=tiers[row[3]],species=a.species??(purify?'天使翅膀':'恶魔翅膀');
  row[5]=(purify?'净化羊群':'黑化羊群')+'·'+species+'\n'+(purify?'Purify Flock ':'Blacken Flock ')+a.code;
  row[6]='牧羊女长出'+species+'，自动撒'+(purify?'金色':'黑色')+'魔法粉末，'+a.seconds+'秒内'+(purify?'降低':'增加')+'黑化值'+a.amount+'点；连送直接累加持续时间，站立也生效。';
 }
 if(name==='正极骰子'||name==='负极骰子')row[6]=String(row[6]).split('\n')[0];
 row[0]=main.length+1;
 main.push(row);
}
if(main.filter(row=>typeof row[3]==='number').length!==20)throw new Error('Expected twenty paid gifts');
s.getRange('A4:J28').clear({applyTo:'contents'});
s.getRange(`A4:J${main.length+3}`).values=main;
s.getRange('A2').values=[['2项免费互动 + 20个付费礼物。保留影分身，跳舞机器人移出首发；净化/黑化翅膀三档，连送累加持续时间。']];
t.getRange('A4:J34').clear({applyTo:'contents'});
for(let r=4;r<main.length+4;r++)t.getRange(`A${r}:J${r}`).format.rowHeight=90;
t.getRange(`A4:J${main.length+3}`).values=main.map(row=>{const r=[...row];r[5]=String(r[5]).split('\n')[1]??r[5];return r;});
t.getRange('A2').values=[['20个付费礼物表内映射。翅膀沿用原对应TT礼物和联调字符串，gift ID及实际绑定待联调确认。']];
t.getRange('A29:J31').values=[
 [null,'Health Potion',null,399,null,null,null,null,null,'备用，未分配效果'],
 [null,'Iron Anchor',null,500,null,null,null,null,null,'备用，未分配效果'],
 [null,'Mystery Box',null,500,null,null,null,null,null,'跳舞机器人已移出首发，本礼物暂不绑定']
];
const newWingRows=[];
for(const row of c.getRange('A5:H30').values.filter(row=>row[0])){
 const name=String(row[0]);
 if(name==='跳舞机器人')continue;
 if(name.includes('电池')){
  const purify=name.includes('安抚'),a=tiers[row[1]],species=a.species??(purify?'天使翅膀':'恶魔翅膀');
  newWingRows.push([
   (purify?'净化羊群':'黑化羊群')+'·'+species,row[1],
   '每份'+a.seconds+'秒；连送n份直接增加n×'+a.seconds+'秒，无份数排队',
   '每秒'+(a.amount/a.seconds)+'点'+(purify?'降低':'增加')+'黑化值；每份合计'+a.amount+'点，自动持续撒粉',
   '六个档向各1个逻辑计时器；同档同向时间相加，强度不倍增。不同档独立计时，速率相加',
   '收到即加剩余时间，立即显示送礼者与增加秒数。同一观众连击合并计时和提示，无额外总时长封顶',
   '站立、奔跑、跳跃都生效；阶段切换保留剩余秒数。端点继续计时撒粉，数值截断在0—4000；跨局保留未用秒数',
   '标题、鸡/蝶/天使恶魔、累计时长已确认；每份数值沿用用户改稿，尚待实测'
  ]);
 }else newWingRows.push(row);
}
// Keep the author's revised parameters consistent between the overview and the cycle table.
for(const row of newWingRows){
 if(row[0]==='评论推极性'){
  row[2]='每侧每秒最多1条有效评论，全场累计99条后统一冷却120秒';
  row[3]='6净化降黑化值、8黑化升黑化值，每条1点';
  row[4]='全场共享99条计数；两侧UI分别显示该侧本轮累计';
  row[6]='冷却120秒结束重开本轮计数，换局不绕过冷却';
  row[7]='沿用用户主表99条/120秒；全场按共享口径统一';
 }
 if(row[0]==='冠名大羊'){
  row[2]='每名观众本局最多30次成长，每份加1次';
  row[3]='绑定羊增大、减速，不跳跃、限一层；仍可撞击和被捕获';
  row[7]='成长上限30及行为按用户改稿同步';
 }
 if(row[0]==='保护泡泡'){
  row[2]='每份8秒，每10份后该礼物全房冷却60秒';
  row[5]='当前按用户稿逐份执行，每份8秒；冷却中收到的付费事件处理待联调确认';
  row[7]='8秒、10次/60秒按用户稿同步；长连送合并为待优化项';
 }
 if(['枕头遮挡','影分身','主人打喷嚏','玩具老虎机'].includes(row[0])){
  row[2]+='；每20份后该礼物全房冷却60秒';
  row[7]+='；20次/60秒按用户主表同步，冷却收礼处理待确认';
 }
 if(['正极骰子','负极骰子'].includes(row[0])){
  row[2]+='；每10份后该礼物全房冷却60秒';
  row[7]+='；10次/60秒按用户主表同步，冷却收礼处理待确认';
 }
 if(row[0]==='玩具老虎机')row[3]='方向正负各50%；70%1000点、20%2000点、10%3000点，绝对变化均值1400点';
 if(row[0]==='主人之手')row[3]='命中狂暴羊消失补刷并加分；黑化值设0，立即Hunter，单次加分上限待定';
 if(row[0]==='主人之脚')row[3]='命中白羊消失补刷并扣分；黑化值设4000，立即Prey，单次扣分上限待定';
}
c.getRange('A5:H32').clear({applyTo:'contents'});
c.getRange(`A5:H${newWingRows.length+4}`).values=newWingRows;
c.getRange('A2').values=[['覆盖20个付费礼物、2项免费互动和3种盲盒结果。翅膀按时长售卖；其他连送与冷却优化项保留待确认标注。']];
const overrides={
 '版本状态':'本稿以用户修改版为底稿。本次确认鸡翅/蝴蝶翅/天使恶魔翅膀，保留影分身、移除跳舞机器人。参数按主表同步，新增整活表现与并发建议仍待实测。',
 '极性条与翻转':'统一称羊群黑化值，范围0—4000。净化固定减值、黑化固定加值。达到4000进入Prey，降至0进入Hunter，中间保持当前阶段。初始0、Hunter。',
 '电池 · 三档':'净化羊群/黑化羊群各三档：10币鸡翅膀，100币蝴蝶翅膀，299币分别为天使/恶魔翅膀。每份时长5/10/10秒，总变化100/580/1900点，沿用用户改稿数值。',
 '电池 · 并发与溢出':'同档同向合并到一个剩余时长，重复赠送直接累加秒数。六个逻辑状态可并行，不设累计时长上限。到0/4000仍持续计时撒粉，数值限幅，不储存端点外的魔法量。',
 '免费与10币对比':'10币鸡翅膀持续5秒，每秒20点，总100点。沿用用户改稿。10/100/299每币效果10/5.8/6.35，存在低档性价比倒挂，保留为下轮平衡项。',
 '骰子 · 点数与概率':'1—6点依次60/100/140/180/220/300，概率40%/25%/15%/10%/7%/3%，平均112.4点。用户现行10币翅膀100点，20币两份共200点，随机与固定收益仍需下轮平衡。',
 '老虎机 · 开奖':'199币，方向正负各50%，70%1000点、20%2000点、10%3000点，各方向的结果独立抽取，平均绝对变化1400点。按用户修改版同步。',
 '评论 · 速度与冷却':'按用户主表每侧每秒1条有效评论、全场累计99条、统一冷却120秒。净化和黑化两侧共享总计数，分别显示各侧本轮累计。',
 '评论 · 两侧独立':'用户新版改为全场累计99条后统一冷却120秒；各侧只保留自己的UI累计，不再使用独立60秒冷却。',
 '评论 · UI与冷却':'单条实际1点，同侧UI逐步显示+1、+2等；全场总计99条后进入120秒冷却，期间不存补分，冷却结束重新累计。',
 '冠名羊 · 成长':'每名观众绑定羊，成长最多30次。按新上限重标定测试公式：缩放=1+0.8n/30、速度倍率=1−0.5n/30。不可跳跃、仅一层活动，狂暴仍慢速主动追逐，可撞击和被捕获。',
 '冠名羊 · 持续':'本局成长最多30次，满后显示封顶。羊离场时保留观众成长记录，跨局重置成长。满额、补位、跨局保留未执行份数按当前专门规则处理。',
 '泡泡 · 范围':'用户新版为每份8秒，持续抵挡羊撞击，每10次后全房冷却60秒。火车、龙卷风和黑化值独立结算。付费冷却中新收礼物如何兑现待确认。',
 '泡泡 · 连续防护':'按用户改稿8秒持续防护，取代旧版10秒。主表暂用逐份执行与10次/60秒冷却；大连送表现合并为下一轮并发优化事项。',
 '星星 · 并发':'单份3秒、提高30%，目标最多在场N只；尾迹复用现有资产。现行同羊剩余最长6秒，超容量处理与连击合并仍按周期表测试建议。',
 '电池 · 六款':'六款正式展示名为净化羊群/黑化羊群。鸡翅膀10币、蝴蝶翅膀100币、天使/恶魔翅膀299币，自动撒金色/黑色魔法粉末，直接改变黑化值。',
 '电池 · 独立结算':'每档每方向独立计时与固定每秒速率。同档时间相加，不同档速率相加；净化与黑化先分别求和，再按差值结算。六个状态最多六个计时器。',
 '固定羊数与计分':'按既定规则补刷维持羊数。武器和分身按基础抓羊分计分；大手命中加分、大脚命中扣分，按用户最新稿同步，单次上限待定。',
 '大手大脚 · 命中与补刷':'大手命中狂暴羊后加分，大脚命中白羊后扣分，均消失并按既定规则在别处补刷。计分上限待确认。此条按用户修改主表同步。',
 '价值审查结论':'首发20项，保留影分身，移出跳舞机器人。翅膀按持续时间售卖，展示与运行不逐份排队。用户稿10币100点与其他两档的效率倒挂尚待后续平衡。',
 '待验证项':'翅膀资产未导入实测；小档效率、武器弹药得分、大手脚单次计分上限、付费冷却和非翅膀连击合并需后续验证。',
 '武器支援 · 得分':'100币，10秒10发单体武器，正负极消灭羊均加分。「不影响局势」解释为不直接改变黑化值；无限量仅指可收礼次数，武器实体仍受并发上限约束。',
 '冠名羊 · 归属与封顶':'昵称来自送礼者，同观众累计最多30次，满后不再增长，显示上限；本局成长记录不因临时换位丢失。按用户稿同步。',
 '冠名羊 · 狂暴行为':'冠名羊体型越大越慢，不跳跃、只在一层活动，狂暴时仍主动慢速追逐，可撞击与被捕获。移除旧版满30才生效门槛与99次上限。',
 '大手大脚 · 翻转关系':'大手使其余羊温顺、进入Hunter，黑化值归0；大脚使其余羊狂暴、进入Prey，黑化值设4000。各1000币。',
 '1000档 · 优先级':'手脚按收到顺序结算其状态变化和计分。巨手加分且设0，巨脚扣分且设4000。具体动画并发仍待与连击表现优化共同确认。',
 '1000档 · 后续争夺':'手脚无额外锁条期，已有翅膀继续按剩余时间撒粉，阶段切换不清除其时间。双方可继续争夺黑化值。'
};
let ruleRows=u.getRange('A2:C86').values.filter(row=>row[0]);
ruleRows=ruleRows.filter(row=>!String(row[0]).includes('机器人'));
for(const row of ruleRows){
 const oldKey=row[0];
 if(overrides[oldKey]){row[1]=overrides[oldKey];row[2]='用户改稿参数同步 / 本次翅膀规则确认';}
 for(let i=0;i<3;i++)if(typeof row[i]==='string')row[i]=row[i].replaceAll('电池','翅膀').replaceAll('23个付费','20个付费').replaceAll('21个付费','20个付费');
 if(String(row[0]).startsWith('冠名羊'))for(let i=0;i<3;i++)if(typeof row[i]==='string')row[i]=row[i].replaceAll('99','30');
 if(row[1]&&String(row[1]).includes('机器人'))row[1]=String(row[1]).replaceAll('、机器人','').replaceAll('机器人、','').replaceAll('和机器人','和分身').replaceAll('避开机器人碰撞区','避开主控与现存交互物');
}
ruleRows.push(
 ['翅膀 · 表现层级','同一方向优先展示该方向当前有效最高档。低档计时仍独立生效，高档到期后切换到该方向剩余最高档。净化与黑化同时存在时，左右侧分别表现对应方向与粉末。','本次并发表现建议'],
 ['翅膀 · 主播被动承受','收到后自动附着并持续撒粉。站立、移动、跳跃均按固定每秒速率生效，不按跑动距离或接触羊数计算，主播无法主动关闭。翅膀不额外提供飞行或跳跃加成。','自动被动生效已确认；飞行不附加为配套说明'],
 ['翅膀 · 卖时长','同档同向收到n份，剩余时长增加n×单份时长；强度不随份数加倍。10币200连增加1000秒，即16分40秒。100/299币200连各增加2000秒，即33分20秒。','按用户本次明确的持续时间累加逻辑'],
 ['翅膀 · 跨局与暂停','载入、系统暂停、死亡等待重生时暂停计时与效果结算。跨局保留各档向未用秒数，主控恢复可操作后自动继续，避免已购买时间因换局丢失。','本次配套生命周期建议'],
 ['翅膀 · 资产状态','小档鸡翅膀；中档蝴蝶翅膀；大档净化为天使翅膀、黑化为恶魔翅膀。商品页已有候选，具体骨骼挂接、动画和材质尚未导入验证。','造型已确认，资源待导入验证'],
 ['本次筛选决定','按用户决定保留影分身，跳舞机器人移出首发，20个付费礼物。原机器人TT礼物Mystery Box列为备用。','用户已确认']
);
u.getRange('A2:C100').clear({applyTo:'contents'});
for(let r=2;r<ruleRows.length+2;r++){
 if(r>86)u.getRange(`A${r}:C${r}`).copyFrom(u.getRange('A85:C85'),'all');
 u.getRange(`A${r}:C${r}`).format.rowHeight=96;
}
u.getRange(`A2:C${ruleRows.length+1}`).values=ruleRows;
for (const sh of w.worksheets.items) {
 const rg=sh.getUsedRange(); const vals=rg.values; let dirty=false;
 for(const row of vals) for(let j=0;j<row.length;j++) if(typeof row[j]==='string' && row[j].includes('电池')) {row[j]=row[j].replaceAll('电池','翅膀');dirty=true;}
 if(dirty)rg.values=vals;
}
w.recalculate();
if(newWingRows.length!==25)throw new Error('Cycle coverage '+newWingRows.length);
const out=root+'/outputs/final20/Hunter_or_Prey_TT_Gifts(1).xlsx';
await fs.mkdir(root+'/outputs/final20',{recursive:true});
await (await SpreadsheetFile.exportXlsx(w)).save(out);
for(const [file,range] of [['small-wings','D9:G12'],['large-wings','D19:G23']]){
 const img=await w.render({sheetName:s.name,range,scale:1,format:'png'});
 await fs.writeFile(root+'/.gift-review/'+file+'.png',new Uint8Array(await img.arrayBuffer()));
}
console.log(JSON.stringify({paid:20,cycleRows:newWingRows.length,ruleRows:ruleRows.length,output:out}));
