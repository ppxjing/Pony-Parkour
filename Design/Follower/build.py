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
def row(t,off=0):
 def pt(a):
  r=t+.038*cos(12*a)*max(0,t-1.1)*3
  return ((.691*sin(r)+off)*cos(a),.306+(.724*sin(r)+off)*sin(a),-.12+.124*cos(r)**4+.866*cos(r)-.095*sin(a)*sin(r))
 return [pt(i*tau/48) for i in range(48)]
cape=strip('02 | Buttercup cape',[row(i) for i in [.001,.42,.72,.98,1.15,1.32,1.43]],yellow)
cape.data.materials.append(blue);cape.data.materials.append(cream)
for p in cape.data.polygons:
 if p.index//48==4:p.material_index=1
 if p.index//48==5:p.material_index=2
thick(cape,.025)
def seal(o):
 bm=bmesh.new();bm.from_mesh(o.data)
 bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0)
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free()

def ball(name,pos,sc,m,rot=0):
 b.ops.mesh.primitive_uv_sphere_add(segments=10,ring_count=6,location=pos)
 o=b.context.object;o.name=name;o.scale=sc;o.rotation_euler.x=rot;o.data.materials.append(m)
 for p in o.data.polygons:p.use_smooth=True
 return attach(o)
def bow(x,y,z):return (x,.898+.64*y+.77*z,.41-.77*y+.64*z)
for sign in [-1,1]:
 rows=[]
 for x,r in [(.035,.06),(.18,.125),(.33,.17),(.397,.138),(.41,.02)]:
  rows.append([bow(sign*x,.08*x+r*cos(a*sign),-.4*x*x+.61*r*sin(a*sign)) for a in [tau*i/10 for i in range(10)]])
 loop=strip('03 | Bow loop',rows,blue)
 seal(loop)
 tail=attach(mesh('04 | Ribbon',[bow(sign*x,y,z) for x,y,z in [(.01,.04,.005),(.165,.04,.0),(.315,.36,-.084),(.197,.31,-.055),(.142,.4,-.085),(.065,.235,-.023),(.241,.235,-.023)]],[(0,1,6,5),(5,6,2,3),(5,3,4)],blue))
 thick(tail,.028)
ball('05 | Knot',bow(0,0,.02),(.113,.115,.09),gold,-.88)
for i in range(6):
 a=tau*i/6;ball('06 | Daisy',bow(.088*cos(a),.088*sin(a),.105),(.052,.052,.035),cream,-.88)
ball('07 | Heart',bow(0,0,.135),(.062,.062,.04),gold,-.88)
glow=mat('Mint',(.02,1,.63));bs=glow.node_tree.nodes.get('Principled BSDF');bs.inputs['Emission Color'].default_value=(.02,1,.59,1);bs.inputs['Emission Strength'].default_value=3
b.ops.mesh.primitive_torus_add(major_radius=1.06,minor_radius=.017,major_segments=64,minor_segments=6,location=(0,0,-.974))
ring=b.context.object;ring.name='08 | Mint ring (optional)';ring.data.materials.append(glow)
g.hide_render=True;g.hide_set(True);rig.hide_set(True)

S.world=b.data.worlds.new('Studio');S.world.color=(.55,.6,.75)
S.render.engine='CYCLES';S.cycles.samples=5;S.cycles.use_denoising=True;S.render.resolution_percentage=100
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
b.ops.wm.save_as_mainfile(filepath=D+'Follower.blend')
S.render.resolution_x=1500;S.render.resolution_y=760;cam.data.ortho_scale=6.05
view((0,-10,4.2))
for o in parts+[l,ring]:
 obj=o.evaluated_get(dg)
 for x,angle in [(-1.43,26),(1.43,155)]:
  n=b.data.objects.new('Preview',b.data.meshes.new_from_object(obj));S.collection.objects.link(n);n.matrix_world=Matrix.Translation((x,0,0))@Matrix.Rotation(radians(angle),4,'Z')@o.matrix_world
 o.hide_render=True
render('Follower')
b.ops.wm.open_mainfile(filepath=D+'Follower.blend')
print('RESULT',tris,'costume triangles incl ring',len(b.data.objects),'objects', [im.name for im in b.data.images if im.source=='FILE' and im.packed_file])

