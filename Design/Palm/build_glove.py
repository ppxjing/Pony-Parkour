import bpy as b, math, sys, json, os
from math import sin,cos,pi
from mathutils import Vector
from pathlib import Path
root=Path(__file__).resolve().parents[2]
out=root/'Logs/PalmQA'
out.mkdir(exist_ok=True,parents=True)
b.ops.wm.read_factory_settings(use_empty=True)
sc=b.context.scene
def material(name,c):
    m=b.data.materials.new(name)
    m.diffuse_color=(*c,1)
    m.roughness=.42
    return m
cream=material('Buttercream leather',(1,.79,.49))
navy=material('Midnight denim',(.016,.047,.19))
aqua=material('Pool blue',(.01,.55,.67))
gold=material('Marigold',(1,.39,.017))
lemon=material('Custard',(1,.78,.16))
thread=material('Saddle stitch',(.46,.16,.034))
def select(ob):
    b.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    b.context.view_layer.objects.active=ob
def apply(ob,kind,**kw):
    select(ob)
    mod=ob.modifiers.new(kind,kind)
    for k,v in kw.items(): setattr(mod,k,v)
    b.ops.object.modifier_apply(modifier=mod.name)
def mesh(name,verts,faces,m):
    me=b.data.meshes.new(name)
    me.from_pydata(verts,[],faces)
    me.update()
    ob=b.data.objects.new(name,me)
    sc.collection.objects.link(ob)
    me.materials.append(m)
    for p in me.polygons:p.use_smooth=True
    return ob
def loft(name,rows,m=cream,n=24):
    vs=[];fs=[]
    for x,y,z,w,d in rows:
        base=len(vs)
        for i in range(n):
            a=i*2*pi/n
            vs.append((x+w*cos(a),y+d*sin(a),z))
            if base:
                j=base+i;k=base+(i+1)%n
                fs.append((j-n,k-n,k,j))
    fs.extend([tuple(reversed(range(n))),tuple(range(len(vs)-n,len(vs)))])
    return mesh(name,vs,fs,m)
def join(parts):
    select(parts[0])
    for ob in parts:ob.select_set(True)
    b.ops.object.join()
    return parts[0]
# Palm, metacarpals and thumb pad. Front is negative Y.
parts=[loft('Five finger glove',[(0,0,-.87,.36,.26),(0,0,-.56,.42,.29),(-.025,0,-.38,.54,.33),(-.04,0,-.12,.661,.346),(0,0,.16,.703,.315),(0,.01,.38,.712,.272),(-.04,0,.52,.62,.216),(-.1,0,.62,.39,.125)])]
for x,z,h,w,drift in [(-.51,.41,1.10,.187,-.25),(-.164,.47,1.22,.19,-.055),(.185,.44,1.115,.18,.123),(.516,.32,.91,.164,.248)]:
    rows=[(x*.84,0,z-.2,w*.92,w*.85)]
    for t,r in [(0,1.03),(.19,1.015),(.36,.938),(.42,.982),(.48,.917),(.65,.87),(.69,.906),(.82,.872),(.9,.795),(.965,.536),(1,.15)]:
        rows.append((x+drift*t,-.018+.078*sin(t*pi)-.131*t*t,z+h*t,w*r,w*r*1.06))
    parts.append(loft('Phalanx',rows))
parts.append(loft('Thenar', [(-.24,-.09,-.49,.17,.14),(-.36,-.14,-.33,.28,.211),(-.49,-.191,-.105,.324,.226),(-.66,-.218,.048,.272,.201),(-.76,-.22,.14,.125,.125)]))
thumb=loft('Thumb',[(0,0,t,r,r*.94) for t,r in [(0,.242),(.3,.22),(.45,.187),(.51,.2),(.66,.19),(.75,.158),(.805,.105),(.837,.028)]])
thumb.rotation_euler[1]=-.94
thumb.location=(-.57,-.188,-.073)
for v in thumb.data.vertices:v.co.y-=.16*v.co.z**2
parts.append(thumb)
hand=join(parts)
hand.data.remesh_voxel_size=.023
b.ops.object.voxel_remesh()
apply(hand,'SMOOTH',iterations=16,factor=.68)
apply(hand,'DECIMATE',ratio=min(1,6200/len(hand.data.polygons)/2))
for p in hand.data.polygons:p.use_smooth=True
def check(objects,stage):
    scripts=Path.home()/'.codex/skills/blender-expert/scripts'
    if not scripts.exists():return
    sys.path.insert(0,str(scripts))
    sys.path.insert(0,str(out))
    import bx_audit
    if b.app.version<(5,0,0) and (out/'review41.py').exists():import review41 as bx_review
    else:import bx_review
    (out/(stage+'.json')).write_text(json.dumps(bx_audit.audit(objects[0]),default=str))
    print(bx_review.review(objects,str(out/stage),views=('front','right','threequarter','back'),res=280))
if 'block' in sys.argv:
    check([hand],'block')
    print(json.dumps({'stage':'block','faces':len(hand.data.polygons)}))
    sys.exit(0)
# Rolled cuff, double welt, applied badge and piping
def band(name,rows,m):
    return loft(name,[(0,0,z,w,w*.82) for z,w in rows],m,40)
band('Cuff', [(-1.065,.47),(-1.055,.55),(-1.01,.585),(-.93,.586),(-.73,.55),(-.57,.581),(-.53,.54)],navy)
band('Folded rim',[(-.688,.534),(-.67,.605),(-.625,.635),(-.54,.627),(-.495,.581),(-.49,.51),(-.51,.47)],aqua)
band('Upper piping',[(-.725,.54),(-.72,.588),(-.696,.61),(-.667,.603),(-.653,.581)],gold)
band('Hem',[(-1.06,.5),(-1.05,.57),(-1.022,.608),(-.98,.61),(-.963,.58)],aqua)
def tube(name,points,r,m):
    cu=b.data.curves.new(name,'CURVE')
    cu.dimensions='3D';cu.bevel_depth=r;cu.bevel_resolution=1;cu.resolution_u=3;cu.use_fill_caps=True
    sp=cu.splines.new('BEZIER');sp.bezier_points.add(len(points)-1)
    for bp,p in zip(sp.bezier_points,points):
        bp.co=p;bp.handle_left_type='AUTO';bp.handle_right_type='AUTO'
    ob=b.data.objects.new(name,cu);sc.collection.objects.link(ob);cu.materials.append(m)
    select(ob);b.ops.object.convert(target='MESH')
def badge(side):
    for r,y,m in [(.255,.508,gold),(.188,.55,lemon)]:
        pts=[]
        for i in range(10):
            a=pi*i/5
            d=r*(.56 if i%2 else 1)
            pts.append((sin(a)*d,side*y,-.814+cos(a)*d))
        pts+= [(x,yy-side*.075,z) for x,yy,z in pts]
        faces=[tuple(range(10)),tuple(reversed(range(10,20)))]+[(i,i+10,(i+1)%10+10,(i+1)%10) for i in range(10)]
        if side<0:faces=[tuple(reversed(f)) for f in faces]
        ob=mesh('Shooting star',pts,faces,m)
        apply(ob,'BEVEL',width=.017,segments=3)
        for p in ob.data.polygons:p.use_smooth=p.area<.01
for side in (-1,1):badge(side)
for i in range(28):
    a=i*2*pi/28
    if abs(sin(a))>.91:continue
    tube('Hem stitch',[(.576*sin(t),.474*cos(t),-.85) for t in (a-.061,a+.061)],.014,lemon)
# Project seams directly onto the sculpt.
def seam(path,side,r,m):
    pts=[]
    for x,z in path:
        ok,p,_,_=hand.ray_cast(Vector((x,side*2,z)),Vector((0,-side,0)))
        if ok:pts.append(tuple(p))
    tube('Inset seam',pts,r,m)
for i in (-1,0,1):
    seam([(i*(.16+.15*t),-.26+t*.62-.08*abs(i)) for t in [j/10 for j in range(11)]],1,.029,thread)
seam([(-.56+t*1.08,.25+.06*sin(t*pi)-.12*t) for t in [j/16 for j in range(17)]],-1,.014,thread)
seam([(-.17+.085*sin(t*pi)-.18*t,-.39+t*.54) for t in [j/12 for j in range(13)]],-1,.013,thread)
objects=list(sc.objects)
b.context.preferences.filepaths.save_version=0
select(hand)
b.ops.wm.save_as_mainfile(filepath=str(root/'Design/Palm/StarGlove.blend'))
glove=join(objects)
glove.name='StarGlove'
apply(glove,'TRIANGULATE')
me=glove.data
colors=me.color_attributes.new(name='Tint',type='FLOAT_COLOR',domain='CORNER')
for p in me.polygons:
    c=me.materials[p.material_index].diffuse_color
    for i in p.loop_indices:colors.data[i].color=c
me.materials.clear()
select(glove)
b.ops.export_scene.fbx(filepath=str(root/'Assets/_Project/Resources/ToyDash/StarGlove.fbx'),use_selection=True,bake_space_transform=True,colors_type='LINEAR',use_custom_props=False,bake_anim=False)
if 'review' in sys.argv:check([glove],'detail')
print(json.dumps({'tris':len(me.polygons),'size':list(glove.dimensions)}))

