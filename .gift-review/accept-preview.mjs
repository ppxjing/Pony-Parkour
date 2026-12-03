import fs from 'node:fs/promises';
import {FileBlob,SpreadsheetFile} from 'file:///C:/Users/27301/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/@oai/artifact-tool/dist/artifact_tool.mjs';
const root='D:/gitcolon/Pony-Parkour';
const w=await SpreadsheetFile.importXlsx(await FileBlob.load(root+'/outputs/combo-revised/Hunter_or_Prey_TT_Gifts(1).xlsx'));
for(const sh of w.worksheets.items){
 const rg=sh.getUsedRange(),v=rg.values;
 for(const row of v)for(let j=0;j<row.length;j++)if(typeof row[j]==='string'){
  row[j]=row[j].replaceAll('当前成长上限30次','成长封顶待讨论').replaceAll('当前成长上限30次','成长封顶待讨论');
  if(row[j].includes('未使用弹药到期转补给待执行')||row[j].includes('未用弹药到期转补给'))row[j]=row[j].replaceAll('未使用弹药到期转补给待执行','剩余弹药到期处理待讨论').replaceAll('未用弹药到期转补给','剩余弹药处理待讨论');
 }
 rg.values=v;
}
const main=w.worksheets.getItemAt(0),rules=w.worksheets.getItemAt(2),cycles=w.worksheets.getItemAt(3),full=w.worksheets.getItem('效果价格并发总表');
main.getRange('A2').values=[['用户已授权计入本次对话预览：20款付费＋2项免费。建议参数及红字待讨论项保留原状态，未视为实测定案。']];
full.getRange('E6').values=[['不跳跃、只在一层；变大后减速，狂暴时仍慢速追逐。成长封顶、断连判定与跨combo是否保留大小待讨论。']];
full.getRange('F6').values=[['不新增羊总数；无空位排队。单份5秒，同combo后续每份+1秒；成长和断连上限待讨论。']];
full.getRange('F17').values=[['用射线判命中，建议最多20条可见弹道。剩余弹药到期如何处理、是否自动开火，待讨论；不默认增加长补给队列。']];
// Normalize the corresponding lifecycle record, preserving proposal status.
let cv=cycles.getUsedRange().values;
for(const row of cv){
 if(row[0]==='冠名大羊'){row[4]='不跳跃、限一层；狂暴时仍慢速追逐；成长封顶与断连判定待讨论';row[5]='无空位保留任务；同combo按5+(n−1)秒执行，跨combo是否保留大小待讨论';}
 if(row[0]==='机关枪支援'){row[4]='建议100发/10秒、5发命中击败一羊，最多20羊；正负极都加分；是否自动开火待讨论';row[5]='建议1把武器、最多20条可见弹道；剩余弹药到期处理待讨论';}
}
cycles.getUsedRange().values=cv;
let rv=rules.getUsedRange().values;
for(const row of rv){
 if(row[0]==='版本状态')row[1]='用户已授权计入上一条完整对话预览。已提出的效果、价格及周期同步；所有建议参数与待讨论内容保留标记，不代表实机验证或全部定案。';
 if(row[0]==='机关枪弹药')row[1]='建议10秒100发、单发单目标不穿透。是否按住射击或自动开火、剩余弹药到期处理、无目标时是否扣弹均待讨论；本次不擅自增加无限补给队列。';
 if(row[0]==='冠名计时')row[1]='单份5秒，同combo每追加1份延长1秒并变大，即5+(n−1)秒。成长封顶、断连阈值、跨combo是否保留大小、计时结束后恢复方式待讨论。';
}
rules.getUsedRange().values=rv;
for(const sh of w.worksheets.items){const vals=sh.getUsedRange().values;for(let i=0;i<vals.length;i++)for(let j=0;j<vals[i].length;j++)if(typeof vals[i][j]==='string'&&vals[i][j].includes('待讨论'))sh.getRange(`${String.fromCharCode(65+j)}${i+1}`).format.font.color='#C00000';}
w.recalculate();await fs.mkdir(root+'/outputs/accepted-preview',{recursive:true});const out=root+'/outputs/accepted-preview/Hunter_or_Prey_TT_Gifts(1).xlsx';await(await SpreadsheetFile.exportXlsx(w)).save(out);console.log(out);
