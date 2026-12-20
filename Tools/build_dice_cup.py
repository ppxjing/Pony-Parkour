# Blender 4.1+, run headless from project root. Target: one mesh, <16k triangles, no bitmaps.
import bpy, sys, math, json, bmesh
from math import sin,cos,pi,tau
from mathutils import Vector
from pathlib import Path
root=Path(__file__).resolve().parents[1]
out=root/'Logs/CupReview'
out.mkdir(exist_ok=True,parents=True)
mode=sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
palette=[('Jade',(.006,.33,.285),.35),('Gold',(.95,.45,.066),.78),
         ('Bronze',(.19,.046,.009),.62),('Velvet',(.029,.005,.017),0),
         ('Porcelain',(1,.856,.58),.1),('Onyx',(.013,.004,.019),.18),
         ('Crystal',(.01,.86,.75),.47)]
mats=[]
for name,rgb,metal in palette:
    m=bpy.data.materials.new(name)
    m.diffuse_color=(*rgb,1)
    m.use_nodes=True
    p=m.node_tree.nodes['Principled BSDF']
    p.inputs['Base Color'].default_value=(*rgb,1)
    p.inputs['Metallic'].default_value=metal
    p.inputs['Roughness'].default_value=.23 if name!='Velvet' else .8
    mats.append(m)
pieces=[]
def part(name,verts,faces,ids,smooth=True):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    assert not mesh.validate()
    obj=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(obj)
    for m in mats: mesh.materials.append(m)
    for f,k in zip(mesh.polygons,ids):
        f.material_index=k
        f.use_smooth=smooth
    pieces.append(obj)
    return obj

def lathe(name,profile,n=48):
    # Each profile station specifies radius, height and material of the outgoing span.
    v=[]; f=[]; ids=[]
    for r,z,k in profile:
        v.extend((r*sin(i*tau/n),-r*cos(i*tau/n),z) for i in range(n))
    for j,(_,_,k) in enumerate(profile):
        a=j*n; b=(a+n)%len(v)
        for i in range(n):
            h=(i+1)%n
            f.append((a+i,a+h,b+h,b+i)); ids.append(k)
    return part(name,v,f,ids)

lathe('Spun enamel',[(.82,-.9,1),(.9,-.9,1),(.95,-.85,1),(.95,-.77,2),(.92,-.735,0),
 (.905,-.69,0),(.704,.55,2),(.715,.59,1),(.74,.61,1),(.74,.68,1),(.7,.72,2),
 (.62,.73,1),(.6,.775,1),(.54,.82,0),(.49,.83,0),(.001,.83,3),(.001,.672,3),
 (.535,.67,3),(.585,.6,3),(.789,-.76,3),(.793,-.865,1)])
def bead(z,r,t,k=1,n=40):
    lathe('Milled edge',[(r+t*cos(a*tau/8),z+t*sin(a*tau/8),k) for a in range(8)],n)
bead(-.715,.916,.032)
bead(-.56,.889,.027)
bead(.522,.716,.035)
bead(.416,.73,.015)
if mode!='block':
    def orb(pos,scale,k,n=12,rings=8,flat=False):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=n,ring_count=rings,location=pos)
        o=bpy.context.object
        o.scale=scale
        o.name=mats[k].name
        for m in mats:o.data.materials.append(m)
        for f in o.data.polygons:
            f.material_index=k
            f.use_smooth=not flat
        pieces.append(o)
        return o
    
    # Recessed medallion, enamel cabochons and relief
    orb((0,-.786,-.068),(.456,.115,.46),2,32)
    orb((0,-.817,-.06),(.432,.11,.437),1,32)
    orb((0,-.854,-.06),(.385,.092,.395),5,32)
    orb((0,-.94,-.115),(.2,.099,.215),4,20)
    for s in [-1,1]:
        orb((s*.076,-1.034,-.118),(.025,.017,.042),5)
        orb((s*.10,-.997,.026),(.093,.069,.095),4)
        orb((s*.215,-.96,-.122),(.1,.047,.045),4).rotation_euler.y=.45*s
        # swept spiral horn with hemispherical tip
        points=[]
        for i in range(23):
            a=i*.226
            r=.176-.006*i
            points.append(Vector((s*(.237-r*cos(a)),-.973,.047+r*sin(a))))
        v=[]; f=[]
        for i,p in enumerate(points):
            direction=(points[min(i+1,22)]-points[max(i-1,0)]).normalized()
            side=Vector((0,-1,0))
            for j in range(8):
                a=j*tau/8
                v.append(p+(.081-i*.0023)*(side*cos(a)+direction.cross(side)*sin(a)))
                if i:
                    k=i*8+j; h=i*8+(j+1)%8
                    f.append((k-8,h-8,h,k))
        f.extend([tuple(reversed(range(8))),tuple(range(176,184))])
        part('Curled horn',v,f,[1]*len(f))
        orb(points[-1],(.034,)*3,1)
    orb((0,-1.02,.064),(.103,.077,.106),4)
    orb((0,-1.035,-.215),(.044,.02,.024),5)
    for j in range(12):
        a=j*tau/12
        for z,r in [(-.642,.91),(.59,.714)]:
            orb((r*sin(a),-r*cos(a),z),(.034,.034,.034),1,8,4)
        if j in (0,1,11):continue
        for k,size,r in [(1,.126,.809),(6,.089,.84)]:
            o=orb((r*sin(a),-r*cos(a),-.075),(size,.052,size*2.33),k,4,4,True)
            o.rotation_euler=(-.16,0,a)
    orb((0,0,.833),(.405,.405,.119),1,24,6)
    orb((0,0,.879),(.335,.335,.147),6,12,5,True)
for ob in pieces:
    bm=bmesh.new()
    bm.from_mesh(ob.data)
    assert all(e.is_manifold for e in bm.edges),ob.name
    assert bm.calc_volume(signed=True)>0,ob.name
    bm.free()
    ob.select_set(True)
bpy.context.view_layer.objects.active=pieces[0]
bpy.ops.object.join()
cup=bpy.context.object
cup.name='CrownCup'
mesh=cup.data
mesh.calc_loop_triangles()
tris=len(mesh.loop_triangles)
print("RESULT",json.dumps(dict(triangles=tris,version=bpy.app.version)))
assert tris<16000
if mode in ('block','review'):
    sys.path.append(str(Path.home()/'.codex/skills/blender-expert/scripts'))
    import bx_review
    if bpy.app.version < (5,0,0):
        src=Path(bx_review.__file__).read_text(encoding='utf8')
        exec('\n'.join(line for line in src.splitlines() if '.media_type =' not in line),bx_review.__dict__)
    print(bx_review.review([cup],str(out/mode),views=('front','right','threequarter','low'),res=240))
if mode=='export':
    # Material palette index in UV.x, normalized height in UV.y. One draw per cup.
    while mesh.uv_layers:
        mesh.uv_layers.remove(mesh.uv_layers[0])
    uv=mesh.uv_layers.new(name='Palette')
    for face in mesh.polygons:
        for j in face.loop_indices:
            v=mesh.vertices[mesh.loops[j].vertex_index].co
            uv.data[j].uv=((face.material_index+.5)/8,(v.z+1)*.5)
    editable=mesh.copy()
    mesh.materials.clear()
    folder=root/'Assets/_Project/Resources/ToyDash/GiftDice'
    bpy.ops.export_scene.fbx(filepath=str(folder/'CrownCup.fbx'),use_selection=True,
        object_types={'MESH'},bake_anim=False,axis_forward='-Z',axis_up='Y',apply_scale_options='FBX_SCALE_ALL')
    cup.data=editable
    twin=cup.copy()
    twin.data=editable.copy()
    scene.collection.objects.link(twin)
    for i,rgb in [(0,(.19,.024,.43)),(6,(.94,.076,.39))]:
        mat=mats[i].copy()
        mat.diffuse_color=(*rgb,1)
        mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(*rgb,1)
        twin.data.materials[i]=mat
    cup.location.x=-1.13
    twin.location.x=1.13
    cup.rotation_euler=(.16,-.13,.27)
    twin.rotation_euler=(-.35,.13,-.28)
    def aim(obj,pos):
        obj.location=pos
        obj.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
    bpy.ops.object.camera_add()
    cam=scene.camera=bpy.context.object
    aim(cam,(0,-10,.25))
    cam.data.type='ORTHO'
    cam.data.ortho_scale=5.08
    for pos,power,size,color in [((-4,-4,5),730,3,(1,.87,.73)),((4,-3,1),450,2,(.72,.82,1)),
                                  ((1,2,4),1050,3,(1,.82,.52)),((-2,-4,-2),180,2,(.76,.88,1))]:
        bpy.ops.object.light_add(type='AREA')
        lamp=bpy.context.object
        aim(lamp,pos)
        lamp.data.energy=power
        lamp.data.shape='RECTANGLE'
        lamp.data.size=size
        lamp.data.size_y=.36*size
        lamp.data.color=color
    scene.world=bpy.data.worlds.new('Midnight')
    scene.world.color=(.033,.046,.095)
    scene.render.engine='CYCLES'
    scene.cycles.samples=12
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1200
    scene.render.resolution_y=700
    scene.render.resolution_percentage=100
    scene.render.filepath=str(out/'CrownCup.png')
    scene.view_settings.look='AgX - Medium High Contrast'
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(root/'Tools/CrownCup.blend'))
    bpy.ops.render.render(write_still=True)
print('RESULT',json.dumps({'triangles':tris,'mode':mode}))

