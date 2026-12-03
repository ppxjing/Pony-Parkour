from pathlib import Path
from copy import deepcopy
import re,json
from docx import Document
from docx.oxml.ns import qn

root=Path('D:/gitcolon/Pony-Parkour')
# Reuse only the content mappings; do not execute the earlier document builder.
scope={}
code=(root/'.gift-review/bilingual-docx.py').read_text(encoding='utf-8').split('def build(lang):')[0]
exec(compile(code,'content-mappings','exec'),scope)
gifts=scope['gifts'];names=scope['names_en'];en=scope['desc_en'];zh=scope['desc_zh'];put=scope['put']

def para_text(p,text):
    if p.runs:
        p.runs[0].text=text
        for r in p.runs[1:]:r.text=''
    else:p.add_run(text)

def language_text(text,lang):
    lines=text.splitlines()
    if not any(re.search('[\u4e00-\u9fff]',x) for x in lines):return text
    def chinese(x):
        # Bilingual template uses separate lines. Preserve technical names within each line.
        return bool(re.search('[\u4e00-\u9fff]',x)) and not x.startswith(('Developer:','Credits:'))
    chosen=[x for x in lines if (chinese(x) if lang=='zh' else not chinese(x))]
    return '\n'.join(chosen).strip()

def build(lang):
    d=Document(root/'.gift-review/latest/template.docx')
    # Keep every template section, paragraph, table, column and their formatting.
    for ti in [0,2,3]:
        for row in d.tables[ti].rows:
            for cell in row.cells:put(cell,language_text(cell.text,lang))
    if lang=='zh':
        for i,row in enumerate(d.tables[0].rows):
            put(row.cells[0],scope['items_zh'][i])
            put(row.cells[1],scope['limits_zh'][i])
        put(d.tables[0].rows[0].cells[2],'由游戏开发者填写')
    titles={0:('[Hunter or Prey] Interactive Game Developer Engagement Instruction Material Checklist','[Hunter or Prey] 互动游戏开发者互动指令材料清单'),1:('PART 1 Game Information (Required)','第一部分 游戏信息（必填）'),2:('PART 2 Instruction Section (Required)','第二部分 互动指令（必填）'),11:('PART 3 Gameplay Highlights (Required)','第三部分 玩法亮点（必填）'),12:('PART 4 Version Update Log','第四部分 版本更新记录')}
    for i,p in enumerate(d.paragraphs):
        if i in titles:para_text(p,titles[i][0 if lang=='en' else 1])
        elif 3<=i<=10:
            has_cjk=bool(re.search('[\u4e00-\u9fff]',p.text))
            if has_cjk!=(lang=='zh'):para_text(p,'')
    # Restore original template headers in their original order.
    t=d.tables[1];prototype=deepcopy(t.rows[2]._tr)
    for cell in t.rows[0].cells:put(cell,language_text(cell.text,lang))
    for row in list(t.rows)[1:]:t._tbl.remove(row._tr)
    for i,r in enumerate(gifts):
        t._tbl.append(deepcopy(prototype))
        price=r[3] if isinstance(r[3],(int,float)) else ('Free' if lang=='en' else '免费')
        gift=r[1] or (('Likes' if i==0 else 'Comments') if lang=='en' else ('点赞' if i==0 else '评论'))
        values=[r[0],gift,'',price,'',names[i] if lang=='en' else r[5],en[i] if lang=='en' else zh[i],r[7],r[8],'']
        for cell,value in zip(t.rows[-1].cells,values):put(cell,value)
    return d

d=build('en');cn=build('zh');d.add_page_break();end=d.element.body.find(qn('w:sectPr'))
for child in cn.element.body:
    if child.tag!=qn('w:sectPr'):d.element.body.insert(d.element.body.index(end),deepcopy(child))
out=root/'outputs/docx/Hunter_or_Prey_Instruction_Material_Checklist.docx'
d.save(out)
(root/'.gift-review/restore-layout-upload.json').write_text(json.dumps({'uploads':[{'local_path':str(out),'purpose':'replace_library_file','library_file_id':'libfile_7b30fe65dc2c81918c7e8119e9023b32','expected_current_version':1,'version_reason':'恢复原模板栏目、顺序、表格格式及非礼物内容，仅按要求回填无数值礼物说明，英文在前中文在后'}]}),encoding='utf-8')
print(out)
