"""Run Blender in background from project root, then Maps > Bake postcards and prefabs in Unity.
Low-poly silhouettes, one flat vertex-colour mesh per prop, metres, +Z forward in Unity.
"""
import bpy, math, struct, random, json
from pathlib import Path
from math import sin, cos, pi
from mathutils import Vector

print(bpy.app.version)
out = Path.cwd() / 'Logs/MapBake'
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
mats={}
groups={}
ink='192c42'
gold='ffbb42'
white='fff4de'
red='de4036'
wood='884431'

def rgb(hexcode):
    return tuple((c/255)**2.2 for c in bytes.fromhex(hexcode))+(1,)

def piece(c,p,s,rot=(0,0,0)):
    ob=bpy.context.object
    ob.location=p
    ob.scale=s
    ob.rotation_euler=rot
    if c not in mats:
        m=mats[c]=bpy.data.materials.new(c)
        m.diffuse_color=rgb(c)
    ob.data.materials.append(mats[c])
    return ob

def box(c,x,y,z,w,d,h,angle=0,tilt=0):
    bpy.ops.mesh.primitive_cube_add(size=1)
    return piece(c,(x,y,z),(w,d,h),(0,tilt,angle))

def oval(c,x,y,z,w,d,h,n=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=n,radius=1)
    return piece(c,(x,y,z),(w,d,h))

def taper(c,x,y,z,r,t,h,n=8,angle=0):
    bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=t,depth=h)
    return piece(c,(x,y,z),(1,1,1),(0,0,angle))

def beam(c,a,b,r,t=None):
    v=Vector(b)-Vector(a)
    o=taper(c,*((Vector(a)+Vector(b))/2),r,r if t is None else t,v.length)
    o.rotation_euler=v.to_track_quat('Z','Y').to_euler()
    return o

def save(name):
    bpy.context.view_layer.update()
    obs=[o for o in scene.objects if not o.hide_render]
    groups[name]=obs
    count=0
    with (out/(name+'.bin')).open('wb') as f:
        for o in obs:
            mesh=o.data
            col=bytes.fromhex(o.active_material.name)
            for tri in mesh.loop_triangles:
                for k in tri.vertices:
                    x,y,z=o.matrix_world @ mesh.vertices[k].co
                    f.write(struct.pack('<3f',x,z,-y)+col)
                count+=1
            o.hide_render=True
    assert 0<count<4000
    print(name,count)

# Alpine forest and calving blue ice.
taper(wood,0,0,.8,.22,.14,2)
for i,c in enumerate(['1c6456','278260','49ae72','87c966']):
    taper(c,0,0,1.5+i*.66,1.35-i*.22,.03,1.92)
save('Fir')
for j in range(2):
    for x,y,h,r in [(0,0,3.9,1),(-.86,-.25,1.9,.55),(.72,.28,2.65,.65),(.1,-.78,1.1,.45)]:
        a=(x,y,-.14)
        b=(x*1.38+.26*j,y*1.2,h*(1-.28*j))
        beam(['44bde0','72d8f6'][j],a,b,r,r*.58)
        beam('c6f6ff',b,(b[0]-.09,b[1]+.1,b[2]+.44),r*.6,.08)
    save(['Ice','Floe'][j])
for i in range(5):
    for j in range(12):
        a=2*pi*(j+.5*(i%2))/12
        if i<2 and sin(a)<-.88: continue
        r=1.64*cos(i*.29)
        box('dbf8ff' if (i+j)%3 else 'b1e9ff',r*cos(a),r*sin(a),.21+i*.42,.45,r*.54,.405,a)
taper('ecfeff',0,0,2.1,.87,.57,.27,12)
box('23527a',0,-1.48,.46,1.04,.35,.92)
for k in [-1,1]:
    box('bceaff',k*.62,-1.76,.42,.3,1.03,.86)
box('e6feff',0,-1.76,1.03,1.56,1,.37)
save('Igloo')

# Nile valley
for i in range(10):
    w=4.6-i*.44
    box('e29641' if i%2 else 'ffbf63',0,0,.175+i*.35,w,w,.36)
taper(gold,0,0,3.68,.57,0,.52,4,pi/4)
save('Pyramid')
for z,r,t,h,c in [(.2,.76,.76,.4,'a65832'),(.55,.6,.6,.3,gold),(2.05,.48,.32,2.8,'ffcd7a'),(3.54,.34,.34,.2,'1d8b98'),(3.97,.46,0,.7,gold)]:
    taper(c,0,0,z,r,t,h,4,pi/4)
for i in range(5):
    box('af5030',0,-.335+i*.022,1+i*.39,.21,.04,.14,tilt=pi/4)
save('Obelisk')
for k in range(10):
    taper('ac5e32' if k%2 else 'cf8043',.28*sin(k*.31),0,.16+k*.31,.27-k*.006,.21-k*.006,.34)
for k in range(9):
    a=k*.698
    b=(.85*cos(a),.85*sin(a),3.4+.24*(k%2))
    c=(1.78*cos(a),1.78*sin(a),2.85+.5*(k%2))
    beam('71b242',(0,0,3),b,.1,.34)
    beam('42934e',b,c,.34,.035)
for x in [-.27,.03,.33]: oval('824231',x,-.2,2.96,.19,.19,.25)
save('Palm')

# Blossom trees and maple trees
for mode,colors in [('Sakura',['ec79a0','ffacc7','ffced3']),('Maple',['bb3631','f2522e','ff972b'])]:
    beam('572b32',(0,0,-.14),(.15,0,2.71),.29,.16)
    for k in range(7):
        x,y=cos(k*2.4),sin(k*2.4)
        z=2.23+k*.22
        beam('69353b',(.08,0,1.24+k*.14),(x,y,z),.15,.068)
        oval(colors[k%3],x,y,z,1.02,.99,.8,2)
    oval(colors[2],.04,0,3.81,1.14,1.23,.94,2)
    save(mode)
for x in [-1.35,1.35]:
    taper(red,x,0,1.9,.18,.15,3.85)
    taper(ink,x,0,.36,.21,.21,.72)
    taper(gold,x,0,3.58,.22,.22,.13)
    oval(red,x*.65,0,2.48,.25,.25,.35,2)
    taper(gold,x*.65,0,2.17,.11,.1,.12)
box(red,0,0,2.99,3.93,.23,.19)
box(red,0,0,3.79,4.41,.44,.22)
box(ink,0,0,3.98,4.82,.58,.22)
box(gold,0,-.16,3.41,.48,.1,.68)
box(ink,0,-.22,3.41,.38,.05,.56)
for i in [-1,1]:
    box(ink,i*2.38,0,4.08,.86,.58,.21,tilt=-i*.24)
save('Torii')
for z,r,t,h,c in [(.16,.55,.5,.32,'677284'),(.85,.25,.2,1.18,'a6abb1'),(1.53,.47,.47,.2,ink),(1.96,.38,.38,.71,'ffac36'),(2.51,.79,.14,.49,ink)]:
    taper(c,0,0,z,r,t,h,6)
for i in range(6):
    beam(ink,(.38*cos(i*pi/3),.38*sin(i*pi/3),1.54),(.38*cos(i*pi/3),.38*sin(i*pi/3),2.32),.037)
oval(gold,0,0,2.86,.16,.16,.21)
save('Lantern')

# Korean pavilion with painted eaves and upswept tiled roof.
for z,w,c in [(.16,3.55,'99989d'),(.42,3.19,'e6cba3')]:
    box(c,0,0,z,w,w,.29)
for x in [-1.22,1.22]:
    for y in [-1.22,1.22]:
        taper('b0382b',x,y,1.66,.14,.125,2.32)
        taper('24887d',x,y,2.62,.21,.27,.31)
        taper('ece1cf',x,y,.7,.21,.21,.32)
for i,c in enumerate(['bc4130','197772','71bdaa','233851']):
    box(c,0,0,2.72+i*.14,3.08+.28*i,3.08+.28*i,.15)
for k in range(4):
    a=k*pi/2
    def roof(u,v,z): return (u*cos(a)-v*sin(a),u*sin(a)+v*cos(a),z)
    for i in range(-7,8):
        beam('314863' if i%2 else '435875',roof(2.06,i*.28,3.17+.32*(i/7)**4),roof(.08,i*.006,4.42),.189,.055)
        oval('dee1db',*roof(2.14,i*.28,3.17+.32*(i/7)**4),.063,.063,.063)
    beam(ink,roof(0,0,4.45),roof(2.17,2.17,3.62),.105)
taper(gold,0,0,4.62,.19,.03,.57)
save('Pavilion')
for i in range(4):
    z=i*.81
    taper('9e958c',0,0,z+.29,.79-i*.13,.79-i*.13,.59,4,pi/4)
    taper('d7cdb1',0,0,z+.71,1.22-i*.18,.54-i*.09,.36,4,pi/4)
taper('888580',0,0,3.6,.24,.01,.78)
save('Pagoda')

# American Southwest
for a,b in [((0,0,-.08),(0,0,3.63)),((0,0,1.18),(-.92,0,1.18)),((-.92,0,1.18),(-.92,0,2.32)),((0,0,1.94),(.86,0,1.94)),((.86,0,1.94),(.86,0,2.96))]:
    r=.36 if a[2]<0 else .245
    beam('318c70',a,b,r)
    oval('4cab78',*b,r,r,r,2)
    if a[0]==b[0]:
        beam('81c165',(a[0],-r,a[2]),(b[0],-r,b[2]),.038)
        oval('ff435a',b[0],0,b[2]+r,.14,.17,.22)
save('Cactus')
for i,c in enumerate(['993d32','b95135','ed8843','d9623c','93352a','c95331','ee8144','ffae65']):
    r=[1.63,1.42,1.09,1.03,.94,1,1.12,1.16][i]
    taper(c,.08*sin(i),0,i*.51+.25,r,r-.075,.54,7)
save('Mesa')
for x in [-.51,.51]:
    box(wood,x,0,1.6,.18,.21,3.2,tilt=x*.32)
for z in [1.13,2.36]:
    box('d98d44',0,0,z,1.43,.18,.19)
for i in range(12):
    a=i*pi/6
    box('f2e0bd' if i%2 else red,.76*cos(a),-.24,3.31+.76*sin(a),1.18,.1,.36,tilt=-a)
beam('53302a',(0,-.41,3.31),(0,0,3.31),.24)
save('Windmill')

# Chibi wildlife, facing Blender -Y.
for animal in ['Penguin','Bear']:
    bird=animal=='Penguin'
    body=ink if bird else 'f3f6ff'
    oval(body,0,0,.55 if bird else .64,.44 if bird else .52,.38 if bird else .87,.56 if bird else .47,2)
    cy=-.04 if bird else -.67
    cz=1.04 if bird else .93
    oval(body,0,cy,cz,.46,.41,.43,2)
    if bird:
        oval(white,0,-.18,.55,.36,.28,.46,2)
        taper('ed403b',0,0,.86,.47,.42,.125,12)
        box('ed403b',.27,-.32,.71,.14,.11,.36,tilt=-.25)
        beam('ff9720',(0,-.42,.99),(0,-.68,.96),.116,.017)
    else:
        oval('f4e8cc',0,-1.01,.89,.27,.225,.2,2)
        oval(ink,0,-1.21,.95,.131,.07,.094,2)
        taper('259fb4',0,-.56,.71,.534,.5,.154,12)
        oval(body,0,.81,.79,.17,.17,.18)
    for side in [-1,1]:
        if bird:
            oval(white,side*.163,-.346,1.064,.195,.119,.23,2)
            oval(gold,side*.21,-.141,.09,.19,.265,.093)
            beam(ink,(side*.344,0,.79),(side*.621,-.085,.31),.127,.055)
        else:
            oval(body,side*.32,-.65,1.244,.16,.126,.171,2)
            oval('dba895',side*.32,-.744,1.244,.088,.043,.099)
            for y in [-.476,.484]:
                taper(body,side*.295,y,.357,.176,.211,.67)
                oval('d5e5f4',side*.295,y-.068,.126,.211,.263,.135)
        y=-.46 if bird else -1.035
        oval(ink,side*.176,y,1.076,.066,.039,.078,2)
        oval('ffffff',side*.176+.016,y-.034,1.107,.019,.014,.023)
    save(animal)


cards=Path.cwd()/'Assets/_Project/Resources/Maps/Cards'
cards.mkdir(exist_ok=True,parents=True)
scene.render.engine='CYCLES'
scene.cycles.samples=5
scene.cycles.max_bounces=2
scene.cycles.use_denoising=True
scene.render.resolution_x=640
scene.render.resolution_y=310
scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Sky')
scene.world.color=(.62,.76,1)
scene.view_settings.view_transform='Standard'
bpy.ops.object.light_add(type='SUN',location=(0,0,9))
sun=bpy.context.object
sun.rotation_euler=(.63,-.49,-.34)
sun.data.energy=2.35
sun.data.angle=.16
bpy.ops.object.camera_add(location=(4,-16,6.7))
cam=scene.camera=bpy.context.object
cam.rotation_euler=(Vector((0,0,1.8))-cam.location).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO'
cam.data.ortho_scale=10.4

for title,base,objects in [
('Forest','8aba4c',['Fir','Fir','Fir','Fir']),
('Antarctica','a2e6ff',['Penguin','Ice','Bear','Igloo']),
('Egypt','f6b25e',['Pyramid','Palm','Obelisk','Pyramid']),
('Japan','b5ca69',['Torii','Sakura','Lantern','Sakura']),
('Korea','db9940',['Pavilion','Maple','Pagoda','Maple']),
('USA','e38c4a',['Windmill','Mesa','Cactus','Mesa'])]:
    temp=[box(base,0,0,-.25,70,70,.5)]
    def put(name,x,y,scale,yaw=0):
        from mathutils import Matrix
        for ob in groups[name]:
            clone=ob.copy()
            scene.collection.objects.link(clone)
            clone.hide_render=False
            clone.matrix_world=Matrix.Translation((x,y,0))@Matrix.Rotation(yaw,4,'Z')@Matrix.Scale(scale,4)@ob.matrix_world
            temp.append(clone)
    ice=title=='Antarctica'
    put(objects[0],-.57,-.54,1.75 if ice else .93,.36)
    put(objects[1],-3.46,1,1.2,.64)
    put(objects[2],2.44,-1.14,1.47 if ice else .69,-.36)
    put(objects[3],3.26,2.62,1.23,.13)
    put(objects[1],-1.92,4.32,.74)
    if title=='Forest':
        put('Fir',1.18,2,1.34)
    random.seed(124)
    for i in range(35):
        x=random.uniform(-6,6)
        y=random.uniform(-4,4)
        if abs(x)<2: continue
        r=random.uniform(.08,.38)
        temp.append(oval(random.choice([base,white,base]),x,y,.033,r,r*.65,r*.56))
    scene.render.filepath=str(cards/(title+'.png'))
    bpy.ops.render.render(write_still=True)
    for ob in temp: bpy.data.objects.remove(ob,do_unlink=True)
print(json.dumps(dict(groups=len(groups),cards=6)))


