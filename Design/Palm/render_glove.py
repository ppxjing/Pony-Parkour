import bpy as b, math, json
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[2]
b.ops.wm.open_mainfile(filepath=str(root/'Design/Palm/StarGlove.blend'))
sc=b.context.scene
objs=list(sc.objects)
for sign in [-1,1]:
    empty=b.data.objects.new('Study',None)
    sc.collection.objects.link(empty)
    for ob in objs:
        if sign==1:
            ob=ob.copy();sc.collection.objects.link(ob)
        ob.parent=empty
    empty.location.x=1.35*sign
    empty.rotation_euler=(0,sign*.17,(-.32 if sign<0 else 3.52))
sc.world=b.data.worlds.new('Twilight')
sc.world.color=(.035,.066,.133)
sc.render.engine='CYCLES'
sc.cycles.samples=6
sc.cycles.use_denoising=True
sc.render.resolution_x=1100;sc.render.resolution_y=720
sc.render.resolution_percentage=100
def aim(ob):
    ob.rotation_euler=(Vector((0,0,.31))-ob.location).to_track_quat('-Z','Y').to_euler()
b.ops.object.camera_add(location=(0,-10,1))
sc.camera=b.context.object
sc.camera.data.type='ORTHO';sc.camera.data.ortho_scale=5.7;aim(sc.camera)
for p,e,c in [((-4,-4,5),720,(1,.82,.67)),((4,-3,2),520,(.62,.83,1)),((0,2,3),900,(.6,.85,1))]:
    b.ops.object.light_add(type='AREA',location=p)
    light=b.context.object;aim(light)
    light.data.energy=e;light.data.color=c;light.data.size=4
sc.render.filepath=str(root/'Design/Palm/GloveStudy.png')
b.ops.render.render(write_still=True)
print(json.dumps({'render':sc.render.filepath}))
