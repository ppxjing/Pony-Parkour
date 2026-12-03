import fs from 'node:fs/promises';
import {FileBlob,SpreadsheetFile} from 'file:///C:/Users/27301/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/@oai/artifact-tool/dist/artifact_tool.mjs';
const root='D:/gitcolon/Pony-Parkour',p=root+'/outputs/balanced/Hunter_or_Prey_TT_Gifts.xlsx';
const w=await SpreadsheetFile.importXlsx(await FileBlob.load(p));
const s=w.worksheets.getItemAt(0),t=w.worksheets.getItemAt(1),u=w.worksheets.getItemAt(2),c=w.worksheets.getItem('并发与周期');
const mapping={
 '铁锤眩晕':['Blue Lightning','SheepSlow'],
 '星星加速':['Yellow Lightning','star_boost'],
 '冠名大羊':['Red Lightning','named_sheep'],
 '保护泡泡':['Magic Feather','safety_bubble'],
 '枕头遮挡':['Banana Peel','pillow_cover'],
 '安抚电池Ⅰ':['Heart Gaze','calm_cell_10'],
 '激怒电池Ⅰ':['Gold Boxing Gloves','rage_cell_10'],
 '正极骰子':['Mushroom','hunter_dice'],
 '负极骰子':['Traffic Cone','prey_dice'],
 '影分身':['Energy Capsule','shadow_clones'],
 '主人打喷嚏':['Energy Drop','owner_sneeze'],
 '安抚电池Ⅱ':['Wooden Box','calm_cell_100'],
 '激怒电池Ⅱ':['Power Chip','rage_cell_100'],
 '武器支援':['Wooden Rod','weapon_drop'],
 '玩具老虎机':['Gear','toy_slots'],
 '安抚电池Ⅲ':['Bell','calm_cell_299'],
 '激怒电池Ⅲ':['Scroll','rage_cell_299'],
 '玩具火车过境':['Pull Pod','toy_train'],
 '跳舞机器人':['Mystery Box','dancing_robot'],
 '主人之手':['Beacon','owner_hand'],
 '主人之脚':['Magic Potion','owner_foot']
};
const newNames=new Set(['Heart Gaze','Gold Boxing Gloves','Wooden Rod']);
const source=s.getRange('A4:J28').values.filter(row=>row[5]);
const main=[];
for(const row of source){
 const name=String(row[5]).split('\n')[0];
 if(row[3]===30&&name.includes('电池'))continue;
 if(name.includes('电池')){
  row[5]=row[5].replace(row[3]===100?'Ⅲ':row[3]===299?'Ⅳ':'Ⅰ',row[3]===100?'Ⅱ':row[3]===299?'Ⅲ':'Ⅰ');
  row[5]=row[5].replace(row[3]===100?'Cell III':row[3]===299?'Cell IV':'Cell I',row[3]===100?'Cell II':row[3]===299?'Cell III':'Cell I');
 }
 const key=String(row[5]).split('\n')[0];
 if(typeof row[3]==='number'){
  if(!mapping[key])throw new Error('Missing mapping '+key);
  row[1]=mapping[key][0];row[7]=mapping[key][1];
  row[9]=newNames.has(row[1])?'新增候选，币价已查公开目录；目标区可用性与gift ID待联调':'表内已分配；gift ID与技术联调待确认';
 }
 row[0]=main.length+1;
 main.push(row);
}
s.getRange('A4:J28').clear({applyTo:'contents'});
s.getRange(`A4:J${main.length+3}`).values=main;
s.getRange('A2').values=[['2项免费互动 + 21个付费礼物。电池仅10/100/299三档各正负两款；TT礼物已分配，gift ID与联调待确认。']];
const cycles=c.getRange('A5:H32').values.filter(row=>row[0]&&!(row[1]===30&&String(row[0]).includes('电池')));
for(const row of cycles){
 if(String(row[0]).includes('电池')){
  row[0]=row[0].replace(row[1]===100?'Ⅲ':row[1]===299?'Ⅳ':'Ⅰ',row[1]===100?'Ⅱ':row[1]===299?'Ⅲ':'Ⅰ');
  for(let i=0;i<row.length;i++)if(typeof row[i]==='string')row[i]=row[i].replaceAll('四档','三档');
 }
}
c.getRange('A5:H32').clear({applyTo:'contents'});
c.getRange(`A5:H${cycles.length+4}`).values=cycles;
c.getRange('A2').values=[['完整覆盖21个付费礼物、2项免费互动和3种盲盒结果。电池10/100/299三档；周期与并发数值为首轮测试建议。']];
const rules=u.getRange('A2:C84').values;
for(const row of rules){
 for(let i=0;i<3;i++)if(typeof row[i]==='string'){
  row[i]=row[i].replaceAll('四档','三档').replaceAll('八款','六款').replaceAll('共8款','共6款').replaceAll('23个付费','21个付费')
   .replaceAll('10/30/100/299','10/100/299').replaceAll('10、30、100、299','10、100、299')
   .replaceAll('50/160/580/1900','50/580/1900').replaceAll('5/5/10/10','5/10/10')
   .replaceAll('5/5.33/5.8/6.35','5/5.8/6.35').replaceAll('10/30电池','10币电池').replaceAll('10/30小幅','10币小幅')
   .replaceAll('安抚电池Ⅰ/Ⅱ/Ⅲ/Ⅳ与激怒电池Ⅰ/Ⅱ/Ⅲ/Ⅳ','安抚电池Ⅰ/Ⅱ/Ⅲ与激怒电池Ⅰ/Ⅱ/Ⅲ');
 }
 if(row[0]==='技术与美术')row[1]='TT礼物名称已在表内一对一分配，技术指令字符串已拟定。礼物ID、目标地区可用性、官方icon、游戏指令PNG与程序联调待确认。图需透明PNG、1:1、至少512×512。';
}
u.getRange('A2:C84').values=rules;
u.getRange('A85:C86').copyFrom(u.getRange('A83:C84'),'all');
u.getRange('A85:C86').values=[
 ['TT绑定 · 新增候选','10币Heart Gaze→安抚电池Ⅰ；10币Gold Boxing Gloves→激怒电池Ⅰ；100币Wooden Rod→武器支援。公开目录核对币价，目标直播地区和gift ID待联调。','新增3个候选，已获自主绑定授权'],
 ['TT绑定 · 来源','新增候选名称及币价参考 https://tikplay.games/en/tiktok-gifts 。其余采用用户原始素材清单。表内映射完成不代表已在TT后台或程序中配置。','来源与交付范围']
];
t.getRange('A4:J35').clear({applyTo:'contents'});
t.getRange('A2').values=[['21个付费效果已一对一分配TT礼物。新增3项标为候选，技术字符串为拟稿，gift ID及后台配置待联调。']];
t.getRange('J3').values=[['绑定状态 / 联调备注']];
const platform=main.map(row=>{
 const result=[...row];result[5]=String(row[5]).split('\n')[1]??row[5];return result;
});
for(let r=4;r<platform.length+4;r++){
 if(r>25)t.getRange(`A${r}:J${r}`).copyFrom(t.getRange('A24:J24'),'all');
 t.getRange(`A${r}:J${r}`).format.rowHeight=80;
}
t.getRange(`A4:J${platform.length+3}`).values=platform;
t.getRange('A29:J30').copyFrom(t.getRange('A24:J25'),'all');
t.getRange('A29:J30').values=[
 [null,'Health Potion',null,399,null,null,null,null,null,'原清单备用，未分配效果'],
 [null,'Iron Anchor',null,500,null,null,null,null,null,'原清单备用，未分配效果']
];
w.recalculate();
const paid=main.filter(r=>typeof r[3]==='number');
if(paid.length!==21||new Set(paid.map(r=>r[1])).size!==21||cycles.length!==26)throw new Error('Coverage or duplicate binding');
await (await SpreadsheetFile.exportXlsx(w)).save(p);
const preview=await w.render({sheetName:t.name,range:'A6:B16',scale:1,format:'png'});
await fs.writeFile(root+'/.balance-edit/bindings.png',new Uint8Array(await preview.arrayBuffer()));
console.log(JSON.stringify({paid:paid.length,batteryPrices:[10,100,299],newCandidates:[...newNames]}));
