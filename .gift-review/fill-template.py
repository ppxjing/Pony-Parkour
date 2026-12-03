from pathlib import Path
from copy import deepcopy
from docx import Document
from docx.shared import Pt
import openpyxl,json

base=Path('D:/gitcolon/Pony-Parkour')
doc=Document(base/'.gift-review/latest/template.docx')
aw=openpyxl.load_workbook(base/'.gift-review/latest/audience.xlsx',data_only=True).worksheets[0]
dw=openpyxl.load_workbook(base/'.gift-review/latest/developer.xlsx',data_only=True).worksheets[0]
aud=[r for r in aw.iter_rows(values_only=True) if isinstance(r[0],(int,float))]
dev=[r for r in dw.iter_rows(values_only=True) if isinstance(r[0],(int,float))]

def put(cell,value):
    # Retain the template's paragraph and run formatting.
    p=cell.paragraphs[0]
    for child in list(cell._tc):
        if child.tag.endswith('}p') and child is not p._p: cell._tc.remove(child)
    if p.runs:
        p.runs[0].text=str(value or '')
        for run in p.runs[1:]: run.text=''
    else:p.add_run(str(value or ''))

t=doc.tables[1]
prototype=deepcopy(t.rows[2]._tr)
for r in list(t.rows)[1:]:t._tbl.remove(r._tr)
for r in aud:
    t._tbl.append(deepcopy(prototype))
    vals=[r[0],r[1] or ('点赞' if r[0]==1 else '评论'),'',r[3],'',r[5],r[6],r[7],r[8],'']
    for c,v in zip(t.rows[-1].cells,vals):put(c,v)

# Replace superseded Part 2 instructions without changing the template sections.
paras=doc.paragraphs
replacements={
3:'游戏指令说明面向主播与观众，以下按最新观众版回填。图标、指令图片与视频保留待补位置。',
4:'开发规则按最新开发者版回填，见下方开发者规则表。建议参数与待讨论项保留原文。',
5:'礼物收取份数不设上限；局内同时承载有上限，超额分组排队，份数保留。',
6:'冠名按个人连击累计；其他付费礼物按全场相同礼物连击累计。额外连击效果与模型承载分组分别处理，展示与执行方式见开发者规则。',
7:'骰子、老虎机每份独立抽取结果，合并展示时保留各观众结果与贡献。',
8:'黑化值：净化降低，黑化增加；主人的手清空黑化值，主人的脚将黑化值设为4000。',
9:'TT礼物名称与技术字符串沿用最新观众版。gift ID、图标与实际绑定状态以联调确认为准。',
10:'以下仅回填提供的两份表格，不新增或调整玩法与数值。'
}
for i,text in replacements.items():paras[i].text=text

# Insert developer data immediately after the audience command table.
heading=doc.add_paragraph('开发者规则（按最新开发者版回填）')
dt=doc.add_table(rows=1,cols=7)
dt.style=t.style
headers=['TT礼物名称','效果名称','价格','效果','并发表现','作用限制','性能上限与超额处理']
for c,v in zip(dt.rows[0].cells,headers):put(c,v)
for r in dev:
    cells=dt.add_row().cells
    vals=[r[1],r[2],r[3],r[4],r[5],r[6],r[7]]
    for c,v in zip(cells,vals):
        put(c,v)
        for p in c.paragraphs:
            for run in p.runs:run.font.size=Pt(8)
t._tbl.addnext(heading._p)
heading._p.addnext(dt._tbl)

# Keep Part 3 aligned with the updated gift content, retaining its layout.
highlights=doc.tables[3]
put(highlights.rows[1].cells[1],'观众可送礼帮助牧羊女抓羊，也能让羊加速、遮挡视线、召来旋风和火车。冠名羊展示观众名字，礼物连击可形成更大的场面，泡泡达到20连击解锁无重力行动。')
put(highlights.rows[2].cells[1],'Hunter阶段牧羊女抓温顺羊；Prey阶段狂暴羊追逐牧羊女。观众通过净化、黑化翅膀及骰子等礼物改变黑化值。主人之手将黑化值归0、净化全场羊；主人之脚将黑化值设4000、让全场羊狂暴。具体礼物数值、周期与并发处理见PART 2。')

out=base/'outputs/docx/Hunter_or_Prey_Instruction_Material_Checklist.docx'
out.parent.mkdir(parents=True,exist_ok=True)
doc.save(out)
request={'uploads':[{'local_path':str(out),'purpose':'create_library_file','library_artifact_type':'report'}]}
(base/'.gift-review/docx-upload.json').write_text(json.dumps(request),encoding='utf-8')
print(str(out))
