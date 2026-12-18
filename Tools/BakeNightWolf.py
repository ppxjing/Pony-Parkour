"""Run with Blender 4.1 in background from project root."""
import bpy, struct, json
from pathlib import Path
from mathutils import Vector
print(bpy.app.version)
bpy.ops.wm.read_factory_settings(use_empty=True)
root=Path(__file__).resolve().parents[1]
scene=bpy.context.scene
palette=['495780','8296c1','fff2d9','1b1832','ff806c','ff452c','ffce47','32395e','ffffff']
mats=[]
for h in palette:
    mat=bpy.data.materials.new(h)
    mat.diffuse_color=[(b/255)**2.2 for b in bytes.fromhex(h)]+[1]
    mats.append(mat)

parts=[]
def part(name,c,p,r,rot=0,tip=False,phase=0):
    if tip:
        bpy.ops.mesh.primitive_cone_add(vertices=10,radius2=.07,location=p)
    else:
        bpy.ops.mesh.primitive_uv_sphere_add(segments=12,ring_count=7,location=p)
    o=bpy.context.object
    o.name=name
    o.scale=r
    o.rotation_euler[1]=rot
    o.data.materials.append(mats[c])
    for f in o.data.polygons: f.use_smooth=True
    parts.append((o,c,phase))

from math import cos,sin,tau

def loft(name,c,rows,side=1,phase=0,n=12):
    # Elliptical cross-sections from sole to crown. Mirror centres, not winding.
    points=[(x*side+w*cos(tau*j/n),y+d*sin(tau*j/n),z)
            for z,x,y,w,d in rows for j in range(n)]
    faces=[tuple(reversed(range(n)))]
    for k in range(0,len(points)-n,n):
        for j in range(n):
            a=k+j
            b=k+(j+1)%n
            faces.append((a,b,b+n,a+n))
    faces.append(tuple(range(len(points)-n,len(points))))
    m=bpy.data.meshes.new(name)
    m.from_pydata(points,[],faces)
    m.update()
    obj=bpy.data.objects.new(name,m)
    scene.collection.objects.link(obj)
    m.materials.append(mats[c])
    for f in m.polygons: f.use_smooth=True
    parts.append((obj,c,phase))

loft('Saddle',0,[(.35,0,.18,.32,.55),(.56,0,.16,.61,.86),(1,0,.14,.69,1.1),
                 (1.38,0,.16,.58,.97),(1.6,0,.05,.4,.64),(1.7,0,0,.17,.24)])
loft('Chest blaze',2,[(.28,0,-.7,.02,.02),(.56,0,-.54,.4,.33),(.9,0,-.53,.59,.48),
                      (1.25,0,-.55,.74,.49),(1.5,0,-.5,.54,.32)])
loft('Brush',0,[(.72,0,.95,.13,.16),(.94,.03,1.18,.24,.31),(1.21,.08,1.42,.36,.39),
                (1.46,.13,1.54,.42,.39),(1.73,.18,1.56,.4,.34),(1.81,.18,1.51,.32,.28)])
loft('Snowcap',2,[(1.65,.17,1.57,.28,.25),(1.79,.18,1.54,.4,.344),(2.02,.16,1.41,.29,.25),
                  (2.19,.12,1.26,.16,.15),(2.27,.04,1.04,.01,.01)])
loft('Crown',0,[(1.09,0,-.62,.41,.36),(1.29,0,-.61,.84,.66),(1.6,0,-.59,1,.8),
                (1.94,0,-.57,.96,.79),(2.2,0,-.52,.84,.72),(2.4,0,-.5,.62,.54),
                (2.51,0,-.5,.29,.28),(2.54,0,-.5,.1,.1)],n=20)
for s in (-1,1):
    for y in (-.45,.8):
        phase=s if y<0 else -2*s
        loft('Hock',0,[(.1,.41,y,.16,.15),(.34,.41,y+.04,.18,.16),
                        (.59,.43,y+.06,.21,.23),(.88,.41,y-.03,.29,.31),(1.15,.36,y,.21,.22)],s,phase,10)
        loft('Boot',3,[(.01,.415,y-.09,.206,.247),(.12,.415,y-.1,.245,.28),
                       (.23,.415,y-.045,.215,.23),(.34,.41,y+.04,.17,.17)],s,phase,10)
        for t in (-1,0,1):
            part('Toe',7,(s*(.415+t*.129),y-.297+.04*abs(t),.108),(.095,.125,.105),phase=phase)
    loft('Ear rim',0,[(2.02,.59,-.45,.32,.19),(2.29,.62,-.44,.4,.29),(2.54,.72,-.42,.32,.237),
                       (2.83,.85,-.37,.2,.16),(3.08,.956,-.31,.075,.078),(3.14,.98,-.29,.018,.025)],s)
    loft('Ear hollow',3,[(2.29,.689,-.664,.2,.071),(2.47,.736,-.622,.238,.097),
                         (2.71,.833,-.531,.157,.079),(3.018,.946,-.412,.015,.02)],s)
    loft('Ear velvet',4,[(2.33,.699,-.72,.151,.053),(2.49,.746,-.673,.193,.067),
                         (2.69,.838,-.584,.119,.056),(2.95,.926,-.457,.009,.016)],s)
    for z,x in [(1.2,.97),(1.46,1.16),(1.71,1.14)]:
        loft('Guard hair',1 if z<1.7 else 0,[(z-.22,x,-.52,.009,.01),(z-.08,x-.155,-.562,.177,.158),
              (z+.08,.75,-.571,.286,.31),(z+.32,.626,-.56,.13,.14)],s,n=9)
    loft('Ivory whiskers',2,[(1.16,.84,-.9,.012,.01),(1.31,.633,-.999,.291,.211),
          (1.51,.535,-1.04,.395,.278),(1.66,.52,-1.057,.343,.258),(1.74,.58,-1,.21,.14)],s)
    loft('Mask',1,[(1.49,.39,-1.09,.27,.21),(1.73,.43,-1.09,.428,.29),
                   (1.96,.412,-1.08,.369,.274),(2.185,.495,-1.02,.279,.193),(2.24,.55,-1,.157,.109)],s)
    part('Liner',3,(s*.436,-1.307,1.847),(.272,.089,.247),-s*.35)
    part('Amber',5,(s*.43,-1.367,1.835),(.212,.065,.185),-s*.35)
    part('Iris',6,(s*.416,-1.406,1.805),(.153,.044,.14))
    part('Pupil',3,(s*.39,-1.448,1.834),(.059,.029,.13))
    part('Spark',8,(s*.39-.047,-1.471,1.892),(.046,.024,.046))
    part('Brow',3,(s*.432,-1.37,2.013),(.326,.084,.079),-s*.42)
    part('Silver mark',1,(s*.314,-1.245,2.211),(.138,.051,.059),-s*.48)
    loft('Canine',8,[(1.052,.25,-1.536,.005,.006),(1.15,.269,-1.591,.045,.046),
                      (1.289,.283,-1.579,.084,.079)],s,n=8)
    part('Muzzle',2,(s*.167,-1.451,1.419),(.306,.338,.218))
    for x,z in [(.273,1.42),(.339,1.375),(.227,1.349)]:
        part('Freckle',7,(s*x,-1.778+(x-.22)*.42,z),(.017,.037,.017))
loft('Forelock',7,[(2.31,0,-.77,.13,.19),(2.46,0,-.65,.262,.36),
                  (2.563,0,-.49,.199,.299),(2.66,.07,-.22,.011,.02)])
part('Chin',2,(0,-1.252,1.121),(.34,.34,.136))
part('Grin',3,(0,-1.348,1.215),(.437,.333,.184))
part('Tongue',4,(0,-1.605,1.146),(.143,.075,.055))
loft('Nose',3,[(1.396,0,-1.732,.044,.058),(1.51,0,-1.759,.197,.141),
               (1.599,0,-1.741,.23,.138),(1.665,0,-1.7,.137,.084)])
part('Nose glint',1,(-.05,-1.865,1.596),(.081,.023,.022))
bpy.context.view_layer.update()
verts=[]
indices=[]
for o,c,phase in parts:
    if o.name.split('.')[0] in ('Brush','Snowcap'):
        phase=3
    elif not phase and o.name not in ('Saddle','Chest blaze'):
        phase=4
    m=o.data
    m.calc_loop_triangles()
    start=len(verts)
    for v in m.vertices:
        x,y,z=o.matrix_world@v.co
        verts.append(struct.pack('<4f4B',x*.116,z*.116,-y*.116,phase,*bytes.fromhex(palette[c]),255))
    for t in m.loop_triangles:
        indices.extend(start+i for i in t.vertices)
out=root/'Assets/_Project/Resources/ToyDash/NightWolf.bytes'
out.write_bytes(struct.pack('<ii',len(verts),len(indices))+b''.join(verts)+struct.pack('<%dH'%len(indices),*indices))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Design/NightWolf.blend'))
scene.render.engine='BLENDER_WORKBENCH'
scene.display.shading.light='STUDIO'
scene.display.shading.color_type='MATERIAL'
scene.display.shading.show_cavity=True
scene.render.resolution_x=scene.render.resolution_y=480
scene.render.resolution_percentage=100
bpy.ops.object.camera_add()
cam=scene.camera=bpy.context.object
cam.data.type='ORTHO'
cam.data.ortho_scale=4.6
for i,pos in enumerate([(4,-8,5),(8,-1,3),(0,-7,2),(-4,-4,8)]):
    cam.location=pos
    cam.rotation_euler=(Vector((0,0,1.5))-cam.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=str(root/f'Logs/wolf{i}.png')
    bpy.ops.render.render(write_still=True)
print(json.dumps(dict(vertices=len(verts),tris=len(indices)//3)))



