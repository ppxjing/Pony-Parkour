import bpy as b, math, os
from math import sin,cos,pi
from mathutils import Vector
print(b.app.version)
b.ops.wm.read_factory_settings(use_empty=True)
root=os.path.dirname(os.path.abspath(__file__))
sc=b.context.scene
mats={}
for name,col in zip('Ink Navy Gold Ruby Mint Ivory'.split(),['111329','25395f','ffae32','cb253d','38fddd','fff1bd']):
 m=b.data.materials.new(name);m.use_nodes=True
 c=tuple((v/255)**2.2 for v in bytes.fromhex(col))+(1,)
 m.diffuse_color=c
 p=m.node_tree.nodes.get('Principled BSDF').inputs
 p['Base Color'].default_value=c;p['Metallic'].default_value=.5 if name=='Gold' else .18;p['Roughness'].default_value=.31
 mats[name]=m
parts=[]
def finish(o,color,r=.025):
 o.data.materials.append(mats[color])
 if r:
  mod=o.modifiers.new('Soft edge','BEVEL');mod.width=r;mod.segments=2
  o.modifiers.new('Normals','WEIGHTED_NORMAL')
 parts.append(o)
 return o
def cylinder(pos,r,w,color,axis='x',edge=.025,n=32):
 b.ops.mesh.primitive_cylinder_add(vertices=n,radius=r,depth=w,location=pos,rotation={'x':(0,pi/2,0),'y':(pi/2,0,0),'z':(0,0,0)}[axis])
 return finish(b.context.object,color,edge)
def box(pos,size,color,r=.04):
 b.ops.mesh.primitive_cube_add(size=1,location=pos)
 o=b.context.object;o.dimensions=size;b.ops.object.transform_apply(location=False,rotation=False,scale=True)
 return finish(o,color,r)
def join(name):
 b.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 b.context.view_layer.objects.active=parts[0]
 b.ops.object.convert(target='MESH');b.ops.object.join()
 o=b.context.object;o.name=name;b.ops.object.transform_apply(location=True,rotation=True,scale=True)
 o.data.calc_loop_triangles();print(name,len(o.data.loop_triangles));parts.clear()
def path(pts,rad,mat):
 cu=b.data.curves.new('Curl','CURVE');cu.dimensions='3D';cu.bevel_depth=rad;cu.bevel_resolution=1;cu.use_fill_caps=True
 s=cu.splines.new('POLY');s.points.add(len(pts)-1)
 for p,v in zip(s.points,pts):p.co=(*v[:3],1);p.radius=v[3]
 o=b.data.objects.new('Curl',cu);sc.collection.objects.link(o);finish(o,mat,0)
def star(x,y,z,r,axis='x'):
 pts=[]
 for j in range(11):
  a=j*pi/5;d=r*(.46 if j%2 else 1)
  pts.append((x+(axis=='y')*sin(a)*d,y+(axis=='x')*sin(a)*d,z+cos(a)*d,1))
 path(pts,.029,'Ivory')
box((0,-.16,.45),(1.62,1.95,.4),'Ruby',.14)
box((0,-.16,.32),(1.66,1.97,.12),'Gold')
for s in [-1,1]:
 box((s*.68,-.15,.88),(.29,1.41,.88),'Ruby',.14)
 for x,r,w,c in [(.91,.62,.35,'Ink'),(1.06,.57,.14,'Gold'),(1.13,.47,.08,'Ruby'),(1.18,.32,.09,'Navy'),(1.23,.24,.08,'Gold')]:
  cylinder((s*x,-.18,.62),r,w,c)
 star(s*1.28,-.18,.62,.17)
 for i in range(8):
  a=i*pi/4;cylinder((s*1.18,-.18+.395*sin(a),.62+.395*cos(a)),.043,.045,'Gold',edge=.009,n=8)
 pts=[]
 for j in range(49):
  t=j/48;a=t*2.55*pi;d=.54*(1-t)+.055
  pts.append((s*(.97-.1*t),.01+d*sin(a),1.51+d*cos(a),1.32-t))
 path(pts,.133,'Gold')
 for offset,r,c in [(0,.183,'Gold'),(-.065,.148,'Navy'),(-.114,.112,'Mint')]:
  cylinder((s*.97,.01+offset,2.105),r,.095,c,'y',.022,12)
join('Carriage')
def band(y,r,w,c,edge=.035):cylinder((0,y,1.48),r,w,c,'y',edge)
band(.11,.667,2.78,'Navy',.16)
for args in [(-1.27,.51,.19,'Gold'),(-1.39,.32,.14,'Ruby'),(-.94,.734,.19,'Gold'),(-.77,.68,.08,'Mint'),(.45,.7,.1,'Gold'),(.68,.675,.23,'Ruby'),(.89,.74,.13,'Ink'),(.99,.75,.08,'Mint'),(1.21,.805,.37,'Gold'),(1.42,.835,.17,'Navy'),(1.53,.83,.12,'Gold'),(1.59,.68,.045,'Ink'),(1.617,.49,.026,'Mint'),(1.634,.425,.03,'Ink')]:band(*args)
star(0,1.66,1.48,.31,'y')
for j in range(12):
 a=pi*j/6
 cylinder((.74*sin(a),1.62,1.48+.74*cos(a)),.041,.055,'Ivory','y',.01,8)
box((0,-.13,2.14),(.35,.84,.12),'Gold')
box((0,-.13,2.205),(.24,.69,.07),'Ink')
for i in range(3):box((0,i*.2-.33,2.25),(.175,.105,.045),'Mint',.019)
for rad,y,thick,c in [(.62,1.63,.052,'Navy'),(.56,1.64,.028,'Gold'),(.76,1.56,.06,'Gold')]:
 b.ops.mesh.primitive_torus_add(major_segments=40,minor_segments=8,major_radius=rad,minor_radius=thick,location=(0,y,1.48),rotation=(pi/2,0,0))
 finish(b.context.object,c,0)
join('Crown')
b.ops.export_scene.fbx(filepath=os.path.abspath(root+'/../../Assets/_Project/Resources/ToyDash/StarRam.fbx'),object_types={'MESH'},bake_anim=False,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y')
sc.world=b.data.worlds.new('Sky');sc.world.color=(.095,.125,.19)
def aim(o):o.rotation_euler=(Vector((0,.12,1.14))-o.location).to_track_quat('-Z','Y').to_euler()
for pos,w in [((4,4,6),700),((-3,1,4),480),((2,-4,5),820)]:
 b.ops.object.light_add(type='AREA',location=pos);l=b.context.object;l.data.energy=w;l.data.size=4;aim(l)
b.ops.object.camera_add(location=(5,6,3.65));sc.camera=b.context.object;aim(sc.camera);sc.camera.data.lens=49
sc.render.engine='CYCLES';sc.cycles.samples=12;sc.render.resolution_x=800;sc.render.resolution_y=640
sc.render.filepath=root+'/hero.png'
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=root+'/StarRam.blend')
b.ops.render.render(write_still=True)
print('RESULT {"ok":true}')
