import bpy as b, math, sys,os
from mathutils import Vector
from math import *
print(b.app.version)
b.ops.wm.read_factory_settings(use_empty=True)
D=os.path.dirname(os.path.abspath(__file__))+'/'
S=b.context.scene
for f in ['Sheep/kindSheep']:
 b.ops.import_scene.fbx(filepath=os.path.abspath('Assets/ToyDash'+f+'.fbx'),use_anim=False)
 b.context.view_layer.update()
 for o in b.context.selected_objects:
  if o.type=='MESH':print(o.name,len(o.data.vertices),list(o.data.materials.keys()),tuple(round(x,3) for x in o.dimensions),[tuple(round(v,3) for v in o.matrix_world@Vector(o.bound_box[i])) for i in (0,6)])
  if o.type=='ARMATURE':print(o.name,[(p.name,tuple(round(v,3) for v in o.matrix_world@p.head)) for p in o.pose.bones][:12])

import re,bmesh
def mat(name,c,tex=None):
 m=b.data.materials.new(name);m.use_nodes=True;m.diffuse_color=(*c,1)
 n=m.node_tree; bs=n.nodes.get('Principled BSDF');bs.inputs[0].default_value=(*c,1);bs.inputs['Roughness'].default_value=.78
 if tex:
  t=n.nodes.new('ShaderNodeTexImage');t.image=b.data.images.load(os.path.abspath('Assets/ToyDash'+tex+'.png'),check_existing=True);t.image.pack();n.links.new(t.outputs[0],bs.inputs[0])
 return m
l=b.data.objects['sheep_low'];rig=b.data.objects['Root']
l.data.materials.clear();l.data.materials.append(mat('Wool',(.95,.85,.7),'Sheep/Sheep_Normal_Albedo'))
def mesh(name,v,f,ma):
 d=b.data.meshes.new(name);d.from_pydata(v,[],f);d.update()
 o=b.data.objects.new(name,d);S.collection.objects.link(o);d.materials.append(ma)
 for p in d.polygons:p.use_smooth=True
 return o
txt=open('Assets/ToyDashShepherd/Shepherd.fbx',errors='ignore').read()
def arr(key,fn=float):return list(map(fn,re.search(r'\s'+key+r':\s*([-+\d.,eE\s]+)',txt)[1].strip().rstrip(',').split(',')))
v=list(zip(*[iter(arr('Vertices'))]*3));f=[];a=[]
for i in arr('PolygonVertexIndex',int):
 a.append(i if i>=0 else ~i)
 if i<0:f.append(a);a=[]
skin=mat('Shepherd original',(.3,.62,.9),'Shepherd/ShepherdTexture')
g=mesh('Shepherd reference',v,f,skin)
uv=list(zip(*[iter(arr('UV'))]*2));u=g.data.uv_layers.new()
for x,i in zip(u.data,arr('UVIndex',int)):x.uv=uv[i]
for i in ['Eye','Mouth']:g.data.materials.append(mat(i,(.1,.05,.02),'Shepherd/Shepherd'+i))
for p,i in zip(g.data.polygons,arr('Materials',int)):p.material_index=[1,2,1,0,0][i]
b.context.view_layer.update()
print('G',g.dimensions, [tuple(x) for x in (g.bound_box[0],g.bound_box[6])])

from mathutils import Matrix
parts=[]
def attach(o):
 parts.append(o);o.parent=rig;o.parent_type='BONE';o.parent_bone='body'
 o.matrix_parent_inverse=(rig.matrix_world@rig.pose.bones['body'].matrix@Matrix.Translation((0,rig.pose.bones['body'].length,0))).inverted()
 return o
ps=[p for p in g.data.polygons if p.center.z>135 and u.data[p.loop_start].uv.x>.501]
idx=sorted(set(i for p in ps for i in p.vertices))
def cap(i):
 x,y,z=v[i];return (x*.044+.045,y*.033-.12,(z-145)*.032+.72)
hat=attach(mesh('01 | Shepherd kerchief',[cap(i) for i in idx],[[idx.index(i) for i in p.vertices] for p in ps],skin))
U=hat.data.uv_layers.new()
for x,k in zip(U.data,[i for p in ps for i in p.loop_indices]):x.uv=u.data[k].uv
def thick(o,t):
 m=o.modifiers.new('Hem thickness','SOLIDIFY');m.thickness=t;m.offset=0
thick(hat,.022)
bm=bmesh.new();bm.from_mesh(hat.data)
new=bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary and all(a.index>=61 for a in e.verts)],sides=0)['faces']
for face in new:
 for loop in face.loops:loop[bm.loops.layers.uv.active].uv=(.94,.94)
bm.to_mesh(hat.data);bm.free()
yellow=mat('Buttercup',(.95,.644,.112));blue=mat('Indigo',(.047,.094,.245));cream=mat('Ivory',(.99,.936,.8));gold=mat('Honey',(1,.48,.038))
def strip(name,rows,m):
 n=len(rows[0]);return attach(mesh(name,sum(rows,[]),[(i*n+j,(i+1)*n+j,(i+1)*n+(j+1)%n,i*n+(j+1)%n) for i in range(len(rows)-1) for j in range(n)],m))

# Compress fleece under the seams, keeping the face, ears and feet unchanged.
for p in l.data.vertices:
 x,y,z=p.co
 w=min(1,max(0,(z+.866)/.13),max(0,(-z+.18)/.19),max(0,(y+.37)/.21))
 if z>-.15 and y<0:continue
 p.co.x*=1-.215*w
 p.co.y-=.18*w*(y-.28)
def garment(name,profile,mats,offset=0,rx=0,ry=0,n=48):
 rows=[]
 for z,a,d,cy,wave in profile:
  row=[]
  for j in range(n):
   t=tau*j/n;back=(1+sin(t))*.5
   row.append((rx+a*cos(t),ry+cy+d*sin(t),z+offset*back+wave*cos(t*12)))
  rows.append(row)
 ob=strip(name,rows,mats[0])
 for m in mats:
  if m.name not in ob.data.materials:ob.data.materials.append(m)
 for p in ob.data.polygons:p.material_index=ob.data.materials.find(mats[p.index//n].name)
 thick(ob,.019)
 return ob
rows=[]
for h,x,front,rear,bh,sh,wave in [
(-.335,.38,-.38,.22,.41,.095,0),
(-.379,.501,-.49,.48,.285,.017,0),
(-.451,.61,-.522,.73,.147,-.095,.018),
(-.478,.628,-.516,.825,.03,-.15,0),
(-.519,.635,-.507,.893,-.07,-.232,0),
(-.563,.624,-.48,.906,-.145,-.317,0),
(-.58,.637,-.466,.922,-.181,-.343,0),
(-.624,.68,-.423,.952,-.302,-.45,.007),
(-.667,.727,-.363,.963,-.43,-.562,.013),
(-.695,.735,-.329,.954,-.472,-.60,.018)]:
 row=[]
 for j in range(48):
  a=tau*j/48;s=sin(a);c=cos(a)
  mid=.185
  row.append((x*c,mid+(rear-mid if s>0 else mid-front)*s,sh+(bh-sh if s>0 else h-sh)*s*s+wave*cos(12*a)))
 rows.append(row)
coat=strip('02 | Bonnet dress',rows,cream)
coat.data.materials.append(blue);coat.data.materials.append(yellow)
for p in coat.data.polygons:p.material_index=[0,0,1,1,1,2,2,2,0][p.index//48]
thick(coat,.023)
belt=strip('Waist | sash',[[(x*1.032,.185+(y-.185)*1.025,z) for x,y,z in rows[i]] for i in (4,5)],cream)
thick(belt,.017)
# Short apron cut from the shepherdess texture atlas
panel=[]
for i in [5,6,7,8,9]:
 for j in range(30,43):
  x,y,z=rows[i][j]
  panel.append((x*1.032,.185+(y-.185)*1.045,z-.012+.002*abs(36-j)))
ap=attach(mesh('Apron | Shepherd print',panel,[(i,i+13,i+14,i+1) for i in range(52) if i%13<12],skin))
uvap=ap.data.uv_layers.new()
for k,lp in enumerate(ap.data.loops):
 i=lp.vertex_index;uvap.data[k].uv=(.54+.032*(i%13),.4-.029*(i//13))
thick(ap,.012)
for s in [-1,1]:
 sleeve=garment('Puffed sleeve',[
 (-.517,.112,.127,.014,0),(-.592,.186,.203,0,0),(-.681,.194,.205,0,0),
 (-.761,.151,.169,0,0),(-.785,.136,.147,0,0),(-.831,.13,.14,0,0),(-.849,.12,.132,0,0)],
 [cream,cream,cream,cream,blue,cream],0,.223*s,-.073,24)
 bone=min((p for p in rig.pose.bones if p.name.startswith('Front_') and not 'End' in p.name),key=lambda p:abs((rig.matrix_world@p.head).x-.22*s))
 sleeve.parent_bone=bone.name
 sleeve.matrix_parent_inverse=(rig.matrix_world@bone.matrix@Matrix.Translation((0,bone.length,0))).inverted()

def seal(o):
 bm=bmesh.new();bm.from_mesh(o.data)
 bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()

# Seat the patterned crown over the wool, continuing the original hem to ear level.
for p in l.data.vertices:
 x,y,z=p.co
 w=max(0,min(1,(z-.32)/.28))
 p.co.x*=1-.105*w
 p.co.y-=(.115+.19*max(0,min(1,(y+.05)/.25)))*w*(y+.18)
 p.co.z-=(.16-.025*max(0,-y))*w
rim=sorted([0,1,4,5,8,10,13,17,18,21,22,25,27,32,33,34],key=lambda k: atan2(hat.data.vertices[k].co.y+.2,hat.data.vertices[k].co.x-.045))
for p in hat.data.vertices:
 x,y,z=p.co
 p.co=((x-.045)*1.135,(y+.21)*1.16-.19,z-.147)
def brim(k,t,extra):
 x,y,z=hat.data.vertices[k].co
 a=atan2((y+.19)/.56,x/.71)
 front=max(0,-sin(a));rear=max(0,sin(a))
 low=.284+.21*front**2+.05*rear
 return (x*(1-t)+(.68+extra)*cos(a)*t,y*(1-t)+(-.19+(.538+.048*rear+extra)*sin(a))*t,z*(1-t)+low*t)
band=strip('Kerchief | fitted band',[[brim(k,t,d) for k in rim] for t,d in [(0,0),(.45,.048),(.79,.017),(.93,.02),(1,-.008)]],skin)
band.data.materials.append(cream)
uvb=band.data.uv_layers.new()
for p in band.data.polygons:
 j=p.index%16;r=p.index//16
 if r>=2:p.material_index=1
 for lp,(a,c) in zip(p.loop_indices,[(0,0),(0,1),(1,1),(1,0)]):uvb.data[lp].uv=(.522+(j%8+a)*.053,.91-(r+c)*.037)
thick(band,.024)

def ball(name,pos,sc,m,rot=0):
 b.ops.mesh.primitive_uv_sphere_add(segments=10,ring_count=6,location=pos)
 o=b.context.object;o.name=name;o.scale=sc;o.rotation_euler.x=rot;o.data.materials.append(m)
 for p in o.data.polygons:p.use_smooth=True
 return attach(o)
ball('Chest clasp',(0,-.535,-.495),(.067,.045,.066),gold)
def bow(x,y,z):return (x,.969-.68*x*x+.20*y+z,-.116-.81*y+.09*z)
for sign in [-1,1]:
 rows=[]
 for x,r in [(.035,.06),(.18,.125),(.33,.17),(.397,.138),(.41,.02)]:
  rows.append([bow(sign*x,.08*x+r*cos(a*sign),-.4*x*x+.61*r*sin(a*sign)) for a in [tau*i/10 for i in range(10)]])
 loop=strip('03 | Bow loop',rows,blue)
 seal(loop)
 tail=attach(mesh('04 | Ribbon',[bow(sign*x,y,z) for x,y,z in [(.01,.04,.005),(.165,.04,.0),(.315,.36,-.084),(.197,.31,-.055),(.142,.4,-.085),(.065,.235,-.023),(.241,.235,-.023)]],[(0,1,6,5),(5,6,2,3),(5,3,4)],blue))
 thick(tail,.028)
ball('05 | Knot',bow(0,0,.02),(.113,.115,.09),gold,-1.48)
for i in range(6):
 a=tau*i/6;ball('06 | Daisy',bow(.088*cos(a),.088*sin(a),.105),(.052,.052,.035),cream,-1.48)
ball('07 | Heart',bow(0,0,.135),(.062,.062,.04),gold,-1.48)
glow=mat('Mint',(.02,1,.63));bs=glow.node_tree.nodes.get('Principled BSDF');bs.inputs['Emission Color'].default_value=(.02,1,.59,1);bs.inputs['Emission Strength'].default_value=3
b.ops.mesh.primitive_torus_add(major_radius=1.06,minor_radius=.017,major_segments=64,minor_segments=6,location=(0,0,-.974))
ring=b.context.object;ring.name='08 | Mint ring (optional)';ring.data.materials.append(glow)
g.hide_render=True;g.hide_set(True);rig.hide_set(True)

S.world=b.data.worlds.new('Studio');S.world.color=(.55,.6,.75)
S.render.engine='CYCLES';S.cycles.samples=12;S.cycles.use_denoising=True;S.render.resolution_percentage=100
S.render.resolution_x=900;S.render.resolution_y=480
def aim(o,target):o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
for pos,en in [((-3,-4,6),600),((2,4,5),750)]:
 b.ops.object.light_add(type='AREA',location=pos);o=b.context.object;o.data.energy=en;o.data.shape='DISK';o.data.size=4;aim(o,(0,0,0))
b.ops.object.camera_add(location=(0,-10,3.6));cam=S.camera=b.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=6;aim(cam,(0,0,.15))
def render(name):
 S.render.filepath=D+name+'.png';b.ops.render.render(write_still=True)

b.ops.mesh.primitive_plane_add(size=200,location=(0,0,-1));floor=b.context.object;floor.data.materials.append(mat('Set',(.17,.114,.102)))
cam.data.ortho_scale=5.6
def view(pos):
 cam.location=pos;aim(cam,(0,0,.13))

view((4,-8,3.6));cam.data.ortho_scale=3.25;S.render.resolution_x=S.render.resolution_y=800
S.cycles.samples=12
g.scale=(.018,)*3;g.location=(-3,0,-1)
for o in S.objects:
 if o.type in ['CAMERA','LIGHT'] or o==floor:o.hide_set(True)
b.ops.object.select_all(action='DESELECT');hat.select_set(True);b.context.view_layer.objects.active=hat
for area in b.context.screen.areas:
 if area.type=='VIEW_3D':
  sp=area.spaces.active;sp.overlay.show_overlays=False;sp.shading.type='MATERIAL';sp.region_3d.view_distance=4;sp.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
b.context.view_layer.update()
dg=b.context.evaluated_depsgraph_get()
tris=0
for o in parts+[ring]:
 tmp=o.evaluated_get(dg).data;bm=bmesh.new();bm.from_mesh(tmp);print('RESULT',o.name,sum(not e.is_manifold for e in bm.edges)) if any(not e.is_manifold for e in bm.edges) else None
 tris+=len(tmp.loop_triangles);bm.free()
b.context.preferences.filepaths.save_version=0
b.data.orphans_purge(do_recursive=True)
b.ops.wm.save_as_mainfile(filepath=D+'Bonnet.blend')
S.render.resolution_x=1650;S.render.resolution_y=550;cam.data.ortho_scale=9.1
view((0,-10,2.5))
for o in parts+[l,ring]:
 obj=o.evaluated_get(dg)
 for x,angle in [(-2.9,18),(0,82),(2.9,150)]:
  n=b.data.objects.new('Preview',b.data.meshes.new_from_object(obj));S.collection.objects.link(n);n.matrix_world=Matrix.Translation((x,0,0))@Matrix.Rotation(radians(angle),4,'Z')@o.matrix_world
 o.hide_render=True
render('Bonnet')
view((0,-10,8))
S.render.resolution_x=1080;S.render.resolution_y=400;S.cycles.samples=6
render('BonnetHigh')
b.ops.wm.open_mainfile(filepath=D+'Bonnet.blend')
print('RESULT',tris,'costume triangles incl ring',len(b.data.objects),'objects', [im.name for im in b.data.images if im.source=='FILE' and im.packed_file])

