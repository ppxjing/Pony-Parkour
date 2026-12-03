import fs from 'node:fs/promises';
import {FileBlob,SpreadsheetFile} from 'file:///C:/Users/27301/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/@oai/artifact-tool/dist/artifact_tool.mjs';
const root='D:/gitcolon/Pony-Parkour';
const p=root+'/outputs/balanced/Hunter_or_Prey_TT_Gifts.xlsx';
const w=await SpreadsheetFile.importXlsx(await FileBlob.load(p));
const s=w.worksheets.getItemAt(0),u=w.worksheets.getItemAt(2);
const rows=s.getRange('F4:G28').values;
let changed=0;
for(let i=0;i<rows.length;i++){
 if(String(rows[i][0]).startsWith('跳圈加码')){
  s.getRange(`F${i+4}:G${i+4}`).values=[['武器支援\nWeapon Drop','给牧羊女发放武器，可主动消灭羊。无论Hunter或Prey，消灭羊都给主播加分，随后按既定规则补刷。']];
  changed++;
 }
}
const rules=u.getRange('A2:B30').values;
for(let i=0;i<rules.length;i++){
 if(rules[i][0]==='跳圈 · 得分')rules[i]=['武器支援 · 得分','沿用100币档。为牧羊女发放武器，玩家主动消灭羊，Hunter与Prey阶段均按一次普通抓羊基础分计分，击杀后按既定规则补刷。武器类型、弹药、射程、持续时间和得分上限待定。'];
 if(rules[i][0]==='价值审查结论')rules[i][1]='10/30电池小幅补条，100/299提高每币效率。100币武器需玩家操作得分，399火车提供大范围位移，500机器人持续自动得分，1000立即指定阵营翻转。武器参数需与机器人收益校准。';
 if(rules[i][0]==='待验证项')rules[i][1]='尚无完整实机局长、普通抓羊目标和玩家操作数据。机器人40只上限需与本局目标核对，武器弹药、时长与得分上限需和机器人收益一起测试。';
 if(rules[i][0]==='固定羊数与计分')rules[i][1]='按既定规则补刷，保持规定羊数。大手大脚命中不计抓羊得分，武器消灭羊在正负极均按普通抓羊计分，机器人与分身按配额计分。其他礼物移动羊不自动计为抓获。';
 if(rules[i][0]==='泡泡 · 范围')rules[i][1]='10秒内抵挡羊撞击。火车、龙卷风和极性翻转继续各自结算。重复赠送刷新剩余时长到10秒。';
}
if(changed!==1)throw new Error('Expected one ring gift');
u.getRange('A2:B30').values=rules;
w.recalculate();
await (await SpreadsheetFile.exportXlsx(w)).save(p);
const r=await w.render({sheetName:s.name,range:'D19:G21',scale:1,format:'png'});
await fs.writeFile(root+'/.balance-edit/weapon.png',new Uint8Array(await r.arrayBuffer()));
console.log('Updated one gift and related rules');
