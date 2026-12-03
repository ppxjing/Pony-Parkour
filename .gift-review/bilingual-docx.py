from pathlib import Path
from copy import deepcopy
import re,json
from docx import Document
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.enum.text import WD_BREAK
from docx.shared import Pt
import openpyxl

root=Path('D:/gitcolon/Pony-Parkour')
template=root/'.gift-review/latest/template.docx'
source=openpyxl.load_workbook(root/'.gift-review/latest/audience.xlsx',data_only=True).worksheets[0]
gifts=[r for r in source.iter_rows(values_only=True) if isinstance(r[0],(int,float))]
names_en=['Like Box','Hunter / Prey Vote','Hammer Stun','Star Boost','Named Sheep','Safety Bubble','Pillow Cover','Purify Chicken Wings','Blacken Chicken Wings','Purify Dice','Blacken Dice','Shadow Clones','Owner Sneeze','Purify Butterfly Wings','Blacken Butterfly Wings','Machine Gun','Toy Slots','Purify Angel Wings','Blacken Demon Wings','Toy Train','Owner Hand','Owner Foot']
desc_zh=[
'点赞开启盲盒，随机获得磁铁、弹簧鞋或肥皂，可能帮忙，也可能捣乱！',
'评论6净化羊群，评论8黑化羊群，帮助主播抓羊，或让羊群变狂暴追赶主播。',
'铁锤落下砸晕羊，让它跑得更慢，方便主播抓羊或逃跑。',
'星星落下让羊跑得更快，温顺羊逃得更快，狂暴羊追得更紧！',
'让羊带上你的名字，追加礼物让你的羊变大，体型越大跑得越慢。',
'用泡泡保护牧羊女，抵挡羊的撞击。连击越多泡泡越大，连击还可解锁无重力行动！',
'用主人的枕头挡住主播的部分视线，让主播看不清羊群，制造混乱！',
'让牧羊女长出搞笑鸡翅膀，持续净化羊群、降低黑化值。',
'让牧羊女长出搞笑鸡翅膀，持续黑化羊群、增加黑化值。',
'掷出净化骰子，随机降低黑化值。点数越大，净化越多！',
'掷出黑化骰子，随机增加黑化值。点数越大，黑化越多！',
'召唤牧羊女分身，帮助主播抓温顺羊、吸引狂暴羊，分担追赶压力。',
'主人打个喷嚏掀起旋风，吹飞牧羊女和附近的羊；连续被卷中，还会越飞越高！',
'让牧羊女长出蝴蝶翅膀，持续净化羊群、降低黑化值。',
'让牧羊女长出蝴蝶翅膀，持续黑化羊群、增加黑化值。',
'给牧羊女送来机关枪，连续扫射羊群！温顺羊和狂暴羊都能击败，击败都加分！',
'转动老虎机，随机净化或黑化羊群，小概率开出大效果！',
'让牧羊女长出华丽的天使翅膀，大幅净化羊群、降低黑化值。',
'让牧羊女长出华丽的恶魔翅膀，大幅黑化羊群、增加黑化值。',
'召唤玩具火车从不同方向闯入房间，撞飞牧羊女和羊；主控连续受撞会越飞越高！',
'召唤主人的巨手，拍下震慑羊群，立即清空黑化值，净化全场羊，让主播重新追着羊跑！',
'召唤主人的巨脚，踩下激怒羊群，立即充满黑化值，让全场羊狂暴，转头追着主播跑！']
desc_en=[
'Likes open a box with a magnet, spring shoes or soap. Help or cause trouble!',
'Comment 6 to purify sheep or 8 to enrage them. Help the hunt or start a chase!',
'Drop a hammer to stun and slow a sheep, helping the streamer catch it or escape.',
'A falling star speeds up a sheep. Docile sheep flee faster; berserk sheep chase harder!',
'Put your name on a sheep! Send more to grow it bigger. Bigger sheep move slower.',
'Shield the shepherdess with a bubble. Combos grow it and unlock zero-gravity movement!',
"Block the streamer's view with the owner's pillow and cause chaos among the sheep!",
'Give the shepherdess funny chicken wings that purify sheep and reduce corruption.',
'Give the shepherdess funny chicken wings that corrupt sheep and raise corruption.',
'Roll a purifying die to reduce corruption. Higher rolls purify more!',
'Roll a corrupting die to raise corruption. Higher rolls corrupt more!',
'Summon shepherdess clones to catch docile sheep and distract berserk sheep.',
'The owner sneezes up a whirlwind! Launch sheep and the shepherdess higher with repeat hits.',
'Give the shepherdess butterfly wings that purify sheep and reduce corruption.',
'Give the shepherdess butterfly wings that corrupt sheep and raise corruption.',
'Arm the shepherdess with a machine gun! Defeat docile or berserk sheep to score.',
'Spin the slots to purify or corrupt the flock, with a chance of a huge effect!',
'Give the shepherdess glorious angel wings to greatly purify the flock.',
'Give the shepherdess striking demon wings to greatly corrupt the flock.',
'Send toy trains charging in from different directions! Repeated hits launch you higher.',
"Summon the owner's giant hand to clear corruption and calm the flock. Hunt again!",
"Summon the owner's giant foot to fill corruption and enrage the flock. Run for it!"]

def put(cell,value):
 p=cell.paragraphs[0]
 for child in list(cell._tc):
  if child.tag==qn('w:p') and child is not p._p:cell._tc.remove(child)
 if p.runs:
  p.runs[0].text=str(value or '')
  for run in p.runs[1:]:run.text=''
 else:p.add_run(str(value or ''))

items_en=['Item','Game Title','Game Category Tag','Game Icon','Game Concept Art','Game Video (optional)','Full Game Instructions','Short Game Instructions','One-Line Game Recommendation','Game Interface Screenshots','Basic Game Information','Player Demo Videos (optional)','Frequently Asked Questions (optional)']
items_zh=['项目','游戏名称','游戏分类标签','游戏图标','游戏概念图','游戏视频（选填）','完整游戏说明','简短游戏说明','一句话推荐','游戏界面截图','游戏基本信息','主播演示视频（选填）','常见问题（选填）']
limits_en=['Description & limits','Recommended 20 chars; max 40.','1–2 tags; fewer than 10 characters each.','1:1; min 512×512; recommended 1024×1024; PNG/JPG; no text.','16:9; min 1280×720; recommended 1920×1080; PNG/JPG; no text.','16:9; within 30 s; 1920×1080; MP4 (H.264).','Recommended 200 chars; max 400.','Recommended 50 chars; max 100.','Recommended 30 chars; max 50 (15 max for Chinese).','16:9; min 1280×720; PNG/JPG; 3 images.','Type, system requirements, download size, developer, languages, release date.','9:16; at least 3; 10–30 s each; min 720×1280; MP4 + TikTok UID; note language.','Up to 2 questions; max 20 characters per question.']
limits_zh=['说明与限制','建议20字符，最多40字符。','1—2个标签，每个少于10字符。','1:1；最小512×512，建议1024×1024；PNG/JPG；无文字。','16:9；最小1280×720，建议1920×1080；PNG/JPG；无文字。','16:9；30秒以内；1920×1080；MP4（H.264）。','建议200字符，最多400字符。','建议50字符，最多100字符。','建议30字符，最多50字符；中文最多15字。','16:9；最小1280×720；PNG/JPG；3张。','类型、系统要求、下载大小、开发者、支持语言、发布日期。','9:16；至少3个；每个10—30秒；最小720×1280；MP4及主播UID，注明语言。','最多2个问题，每题最多20字符。']
content_en=['To be completed by the game developer','Hunter or Prey','Casual\nAction',
'[Placeholder] A cute white sheep beside a red-eyed berserk sheep in a warm toy bedroom. AI-generated; no text.',
'[Placeholder] A toy bedroom with stacked boxes, a bed and ramps. Docile sheep flee while berserk sheep chase the shepherdess.',
'[Placeholder] Show catching sheep as Hunter, switching to Prey, and escaping berserk sheep. Record when playable.',
'Play a toy shepherdess in a giant bedroom. Catch sheep to score! Viewers send gifts to help or cause trouble. Purifying gifts calm the flock; corrupting gifts turn sheep berserk and make them chase you. Will you hunt the sheep or become their prey?',
'Catch the sheep... or they catch YOU!','Hunter or prey? You decide.',
'[Placeholder] Hunter: catching docile sheep.\n[Placeholder] Gifts changing the flock.\n[Placeholder] Prey: escaping berserk sheep.',
'Type: Windows single-player game; no base game or mod required.\nOS: Windows 10/11 (64-bit), keyboard and mouse.\nDownload size: TBD.\nDeveloper: Chengdu Meijiu Technology Co., Ltd. (English name to be confirmed).\nLanguages: English, Simplified Chinese.\nRelease date: TBD.\nCredits: "Chibi Cute Sheep" by skijerec, CC BY 4.0; shown in game credits.',
'[Placeholder] Real streamer demo videos to be supplied. TikTok UIDs: TBD.',
'Q: How does chat play?\nA: Send gifts to help or cause trouble. Likes open boxes; comments 6 and 8 purify or corrupt the flock. A named-sheep gift puts your name on a sheep.\nQ: Hunter or Prey?\nA: As Hunter, catch docile sheep. As Prey, evade berserk sheep chasing you.']
content_zh=['由游戏开发者填写','Hunter or Prey','休闲\n动作',
'[占位] 温暖玩具卧室中，可爱白羊与红眼狂暴羊并排。AI生成，无文字。',
'[占位] 玩具卧室内有箱子、床和坡道；温顺羊四散，狂暴羊追逐牧羊女。',
'[占位] 展示Hunter抓羊、切换Prey及躲避狂暴羊；游戏可玩后录制。',
'你是在巨大卧室里活动的玩具牧羊女，抓羊即可得分！观众送礼帮忙或捣乱，净化礼物让羊群温顺，黑化礼物让羊群狂暴并追赶你。你会追着羊跑，还是被羊追着跑？',
'抓住羊……否则羊就抓住你！','当猎人还是当猎物？你说了算。',
'[占位] Hunter抓温顺羊。\n[占位] 礼物改变羊群。\n[占位] Prey躲避狂暴羊。',
'类型：Windows单机游戏，不需要本体或模组。\n系统：Windows 10/11（64位），键盘和鼠标。\n下载大小：待定。\n开发者：成都玫玖科技有限公司（英文名待确认）。\n支持语言：英文、简体中文。\n发布日期：待定。\n署名：小羊模型“Chibi Cute Sheep”，作者skijerec，CC BY 4.0协议，游戏内展示署名。',
'[占位] 游戏可玩后提交真实主播演示视频，主播UID待补。',
'问：观众怎么参与？\n答：送礼帮忙或捣乱，点赞开盲盒，评论6净化、8黑化；冠名礼物让羊带上你的名字。\n问：猎人和猎物有什么区别？\n答：Hunter抓温顺羊；Prey躲避追来的狂暴羊。']

def build(lang):
 d=Document(template)
 p=d.paragraphs
 for i in range(3,11):p[i]._element.getparent().remove(p[i]._element)
 titles_en=['[Hunter or Prey] Interactive Game Developer Engagement Instruction Material Checklist','PART 1 Game Information (Required)','PART 2 Instruction Section (Required)','PART 3 Gameplay Highlights (Required)','PART 4 Version Update Log']
 titles_zh=['[Hunter or Prey] 互动游戏开发者互动指令材料清单','第一部分 游戏信息（必填）','第二部分 互动指令（必填）','第三部分 玩法亮点（必填）','第四部分 版本更新记录']
 for para,text in zip(d.paragraphs,titles_en if lang=='en' else titles_zh):para.text=text
 tab=d.tables[0]
 for i,row in enumerate(tab.rows):
  vals=[(items_en if lang=='en' else items_zh)[i],(limits_en if lang=='en' else limits_zh)[i],(content_en if lang=='en' else content_zh)[i],'TT Feedback' if i==0 and lang=='en' else ('TT反馈' if i==0 else '')]
  for c,v in zip(row.cells,vals):put(c,v)
 tab=d.tables[1];proto=deepcopy(tab.rows[2]._tr)
 for row in list(tab.rows)[1:]:tab._tbl.remove(row._tr)
 headers_en=['No.','TT Gift Name','TT Gift Icon','Gift Price (coins)','Instruction Image','Command Name','Effect Description','Technical String','Type','Video']
 headers_zh=['序号','TT礼物名称','TT礼物图标','礼物价格（coins）','游戏指令图片','游戏指令名称','游戏指令说明','技术联调字符串','指令类型','视频']
 for c,v in zip(tab.rows[0].cells,headers_en if lang=='en' else headers_zh):put(c,v)
 for i,r in enumerate(gifts):
  tab._tbl.append(deepcopy(proto))
  price=r[3] if isinstance(r[3],(int,float)) else ('Free' if lang=='en' else '免费')
  gift=r[1] or (('Likes' if i==0 else 'Comments') if lang=='en' else ('点赞' if i==0 else '评论'))
  vals=[r[0],gift,'',price,'',names_en[i] if lang=='en' else r[5],desc_en[i] if lang=='en' else desc_zh[i],r[7],r[8],'']
  for c,v in zip(tab.rows[-1].cells,vals):put(c,v)
 h=d.tables[2]
 en=[['Item','To be completed by the game developer','TT Feedback'],['Gaming LIVE Highlights','Viewers can help the hunt or cause chaos with gifts. Named sheep bring viewers into the flock, while gift combos create bigger spectacles.',''],['Core Campaign Mechanics','Catch docile sheep as Hunter; evade berserk sheep as Prey. Purifying gifts reduce corruption, while corrupting gifts increase it. The owner\'s hand calms the entire flock; the owner\'s foot enrages it. Move, sprint, jump and use the room to catch sheep or escape.',''],['Core Selling Points','Viewer-driven role reversals, playful toy-bedroom scenery, named sheep, spectacular gift effects, and a tug-of-war between helping and causing trouble.','']]
 zh=[['项目','由游戏开发者填写','TT反馈'],['直播亮点','观众送礼帮助抓羊或制造混乱；冠名羊让观众加入羊群，连击礼物带来更热闹的场面。',''],['游戏核心机制','Hunter阶段抓温顺羊，Prey阶段躲避狂暴羊。净化礼物降低黑化值，黑化礼物增加黑化值；主人之手净化全场，主人之脚激怒全场。利用移动、冲刺、跳跃和场景抓羊或逃跑。',''],['核心卖点','观众推动的身份反转、玩具卧室场景、观众冠名羊、强烈礼物反馈，以及帮助与捣乱之间的对抗。','']]
 for row,vals in zip(h.rows,en if lang=='en' else zh):
  for c,v in zip(row.cells,vals):put(c,v)
 v=d.tables[3]
 hs=['Version Number','Updated Package','Expected Release Date','Description of Changes','TT Feedback'] if lang=='en' else ['版本号','更新包','预计发布日期','更新说明','TT反馈']
 for c,x in zip(v.rows[0].cells,hs):put(c,x)
 vs=['v1.0.0','[Placeholder] Hunter-or-Prey-Windows-1.0.0.zip','TBD','Initial release. Catch sheep in a toy bedroom while viewers help or cause trouble with gifts. Purify or corrupt the flock to switch between hunting and escaping.',''] if lang=='en' else ['v1.0.0','[占位] Hunter-or-Prey-Windows-1.0.0.zip','待定','首发版本。在玩具卧室里抓羊，观众通过礼物帮忙或捣乱，净化或黑化羊群，让主播在追羊与逃跑之间切换。','']
 for c,x in zip(v.rows[1].cells,vs):put(c,x)
 return d

english=build('en');chinese=build('zh')
english.add_page_break()
end=english.element.body.find(qn('w:sectPr'))
for child in chinese.element.body:
 if child.tag!=qn('w:sectPr'):english.element.body.insert(english.element.body.index(end),deepcopy(child))
out=root/'outputs/docx/Hunter_or_Prey_Instruction_Material_Checklist.docx'
english.save(out)
(root/'.gift-review/bilingual-upload.json').write_text(json.dumps({'uploads':[{'local_path':str(out),'purpose':'replace_library_file','library_file_id':'libfile_7b30fe65dc2c81918c7e8119e9023b32','expected_current_version':0,'version_reason':'同模板英文在前中文在后，观众礼物效果去除数值，保留礼物价格'}]}),encoding='utf-8')
print(out)
