import zipfile,xml.etree.ElementTree as E,os,openpyxl
from pathlib import Path
p=Path(__file__).parent/'Art_Assets_Shortlist.xlsx'
old=openpyxl.load_workbook(p.parent/'version1.xlsx').active
w=openpyxl.load_workbook(p); s=w.active
assert list(s.iter_rows(min_row=8,max_row=26,min_col=2,max_col=9,values_only=True))==list(old.iter_rows(min_row=8,max_row=26,min_col=2,max_col=9,values_only=True))
assert s.max_row==28
links=[(f'I{r}',s.cell(r,9).value) for r in range(8,29)]
assert len(set(x[1] for x in links))==21
with zipfile.ZipFile(p) as z: parts={n:z.read(n) for n in z.namelist()}
n='http://schemas.openxmlformats.org/spreadsheetml/2006/main'; r='http://schemas.openxmlformats.org/officeDocument/2006/relationships'; ns='http://schemas.openxmlformats.org/package/2006/relationships'
root=E.fromstring(parts['xl/worksheets/sheet1.xml'])
for x in list(root):
 if x.tag=='{%s}hyperlinks'%n:root.remove(x)
rp='xl/worksheets/_rels/sheet1.xml.rels'
rels=E.fromstring(parts[rp]) if rp in parts else E.Element('{%s}Relationships'%ns)
for x in list(rels):
 if x.attrib.get('Type','').endswith('/hyperlink'):rels.remove(x)
hs=E.Element('{%s}hyperlinks'%n)
for i,(cell,url) in enumerate(links):
 rid='assetUrl'+str(i)
 E.SubElement(hs,'{%s}hyperlink'%n,{'ref':cell,'{%s}id'%r:rid})
 E.SubElement(rels,'{%s}Relationship'%ns,{'Id':rid,'Type':r+'/hyperlink','Target':url,'TargetMode':'External'})
later=['printOptions','pageMargins','pageSetup','headerFooter','rowBreaks','colBreaks','customProperties','cellWatches','ignoredErrors','smartTags','drawing','legacyDrawing','tableParts','extLst']
idx=next((i for i,c in enumerate(root) if c.tag.split('}')[-1] in later),len(root));root.insert(idx,hs)
parts['xl/worksheets/sheet1.xml']=E.tostring(root,encoding='utf-8',xml_declaration=True)
parts[rp]=E.tostring(rels,encoding='utf-8',xml_declaration=True)
book=E.fromstring(parts['xl/workbook.xml'])
for d in book.findall('.//{%s}definedName'%n):
 if d.attrib.get('name')=='_xlnm.Print_Area':d.text="'%s'!$B$2:$I$28"%s.title
calc=book.find('{%s}calcPr'%n)
if calc is None:calc=E.SubElement(book,'{%s}calcPr'%n)
calc.attrib.update({'calcMode':'autoNoTable','iterate':'1','iterateCount':'100','iterateDelta':'0.001'})
parts['xl/workbook.xml']=E.tostring(book,encoding='utf-8',xml_declaration=True)
with zipfile.ZipFile(str(p)+'.tmp','w',zipfile.ZIP_DEFLATED) as z:
 for k,v in parts.items():z.writestr(k,v)
os.replace(str(p)+'.tmp',p)
w=openpyxl.load_workbook(p);s=w.active
assert len([s.cell(r,9).hyperlink for r in range(8,29) if s.cell(r,9).hyperlink])==21
assert s.tables['AssetList'].ref=='B7:I28'
assert w.calculation.iterate and w.calculation.calcMode=='autoNoTable'
assert not [c.coordinate for row in s for c in row if c.data_type=='e']
print('Verified: original 19 rows unchanged; total 21 unique assets; 21 clickable links; expanded filter; no cell errors.')
