"""Run from Unity project root in Blender 4.1 with -- build. Optional -- block or -- final uses external review tools."""
import bpy, bmesh, sys, json
from pathlib import Path
from math import sin,cos,pi
from mathutils import Vector as V
print(bpy.app.version)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
out=Path(__file__).resolve().parent
root=out.parents[1]
log=root/'Logs/RamArt'
log.mkdir(parents=True,exist_ok=True)
stage=sys.argv[-1]
final=stage!='block'
palette={}
def finish(name,h,m=0,r=.38,glow=0):
    col=tuple(int(h[i:i+2],16)/255 for i in (0,2,4))
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    p=mat.node_tree.nodes.get("Principled BSDF").inputs
    mat.diffuse_color=(*[v**2.2 for v in col],1)
    p['Base Color'].default_value=mat.diffuse_color
    p['Roughness'].default_value=r
    p['Metallic'].default_value=m
    if glow:
        p['Emission Color'].default_value=mat.diffuse_color
        p['Emission Strength'].default_value=glow
    palette[mat]=(col,0 if glow else .55 if m>.5 else 1)
    return mat
gold=finish('Sun gold','F3AA39',.84,.26)
edge=finish('Champagne','FFE490',.76,.2)
bronze=finish('Bronze','99501D',.67)
dark=finish('Obsidian','12152C',.24)
blue=finish('Midnight enamel','203451',.42,.27)
white=finish('Alabaster','FFF0CF',.08)

gem=finish('Malachite','00A89E',.46,.2)
ice=finish('Spirit light','62FFF6',0,.19,3)
parts=[]
def mesh(label,verts,faces,mat,smooth=True):
    me=bpy.data.meshes.new(label)
    me.from_pydata(verts,[],faces)
    bm=bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if bm.calc_volume(signed=True)<0: bmesh.ops.reverse_faces(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),label
    bm.to_mesh(me)
    bm.free()
    me.update()
    ob=bpy.data.objects.new(label,me)
    scene.collection.objects.link(ob)
    me.materials.append(mat)
    for f in me.polygons: f.use_smooth=smooth and len(f.vertices)==4
    parts.append(ob)
    return ob

def loft(label,rows,mat,smooth=True):
    n=len(rows[0])
    fs=[(i+j,i+(j+1)%n,i+(j+1)%n+n,i+j+n) for i in range(0,n*(len(rows)-1),n) for j in range(n)]
    fs.extend([tuple(reversed(range(n))),tuple(range((len(rows)-1)*n,len(rows)*n))])
    return mesh(label,[v for row in rows for v in row],fs,mat,smooth)

def profile(label,data,mat,n=24,power=1,smooth=True):
    def sp(v):return abs(v)**power*(1 if v>=0 else -1)
    return loft(label,[[(x+w*sp(cos(a)),y+d*sp(sin(a)),z) for a in [2*pi*i/n for i in range(n)]] for x,y,z,w,d in data],mat,smooth)

def sweep(label,pts,mat,n=10,depth=1,steps=1,smooth=True,axis=(0,1,0),flute=0):
    path=[V(p) for p in pts]
    if steps>1:
        ext=[path[0]]+path+[path[-1]]
        path=[]
        for i in range(len(ext)-3):
            a,b,c,d=ext[i:i+4]
            for k in range(steps):
                t=k/steps
                path.append(b+.5*t*((c-a)+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a))))
        path.append(ext[-1])
    rows=[]
    for i,p in enumerate(path):
        t=(path[min(len(path)-1,i+1)].xyz-path[max(0,i-1)].xyz).normalized()
        u=t.cross(V(axis)).normalized()
        v=u.cross(t)
        row=[]
        for j in range(n):
            a=j*2*pi/n
            row.append(p.xyz+max(.003,p.w)*(1+flute*cos(5*a))*(u*cos(a)+v*depth*sin(a)))
        rows.append(row)
    return loft(label,rows,mat,smooth)
def pair(s,name,data,*args,**kw):
    return sweep(name,[(s*x,y,z,r) for x,y,z,r in data],*args,**kw)

# Use -- pedestal for the matching plinth. Both sculptures share finishes and export settings.
pedestal=stage.startswith("pedestal")
asset="RegentPlinth" if pedestal else "Regent"
if pedestal:
    sys.path.insert(0,str(out))
    sys.dont_write_bytecode=True
    from pedestal import build
    build(profile,loft,pair,gold,edge,bronze,dark,blue,ice,gem,white,finish,detail=stage!="pedestal-block")
else:
    profile('Carved skull',[(0,y,z,w,d) for z,w,y,d in [
     (-1.69,.24,-1.48,.26),(-1.54,.53,-1.28,.67),(-1.24,.67,-1,.98),
     (-.92,.76,-.57,1.29),(-.54,1.01,-.32,1.46),(-.19,1.24,-.21,1.43),
     (.18,1.27,-.15,1.38),(.55,1.36,-.15,1.41),(.98,1.33,.01,1.35),
     (1.41,1.08,.12,1.1),(1.65,.51,.22,.62)]],blue,32,.81)
    profile('Roman bridge',[(0,y,z,w,d) for z,y,w,d in [
     (-1.34,-1.96,.42,.12),(-1.1,-1.91,.53,.34),(-.74,-1.76,.43,.35),
     (-.28,-1.53,.32,.32),(.24,-1.44,.29,.24),(.66,-1.41,.48,.21),(.93,-1.32,.27,.13)]],blue,20)
    profile('Nose leather',[(0,-2.16,-1.4,.09,.11),(0,-2.21,-1.23,.45,.19),(0,-2.16,-1.06,.55,.18),(0,-2.12,-.99,.36,.11)],dark,20,.8)
    for s in [-1,1]:
        def line(name,data,*args,**kw):return pair(s,name,data,*args,**kw)
        line('Muzzle',[(.04,-1.96,-1.31,.12),(.22,-1.94,-1.32,.27),(.42,-1.82,-1.31,.21),(.58,-1.55,-1.22,.04)],blue,12,.95,3,axis=(0,0,1))
        line('Ear',[(1,.04,.04,.14),(1.64,-.31,-.4,.32),(2.12,-.51,-.46,.22),(2.54,-.54,-.25,.01)],blue,12,.46,4)
        line('Socket',[(.22,-1.58,.03,.02),(.57,-1.51,.14,.245),(.94,-1.31,.29,.2),(1.24,-.88,.47,.01)],dark,12,.85,4)
        line('Watchfire',[(.31,-1.72,.08,.008),(.62,-1.67,.13,.125),(.92,-1.52,.26,.102),(1.14,-1.27,.4,.006)],ice,10,.74,4)
        line('Brow',[(.12,-1.55,.25,.04),(.54,-1.61,.44,.19),(1.06,-1.36,.64,.23),(1.56,-.81,.98,.01)],gold,8,.78,4)
        line('Cheek',[(1.29,-.78,.05,.02),(1.02,-1.17,-.33,.17),(.77,-1.42,-.76,.118),(.64,-1.65,-1.21,.01)],gold,8,.66,4)
        def horn(t):
            a=2.65-5.92*t
            r=1.55-1.04*t
            return (2.3+r*cos(a),.58-1.97*t+.28*sin(a),.49+r*sin(a),.65*(1-t)**.7+.012)
        line('Ram horn',[horn(i/80) for i in range(81)],gold,16,1,flute=.048)
        for i in range(6):
            x=1.13+.45*sin(i*.62)
            z=.8-.45*i
            line('Ruff',[(x*.58,.36,z+.62,.08),(x,.17,z+.04,.65-i*.041),(x+.13,-.14,z-.5,.48-i*.048),(x-.21,-.42,z-1,.02)],white,12,1.4,4)
        line('Temple curl',[(.08,-.43,1.3,.24),(.58,-.94,1.46,.55),(1.16,-.95,1.23,.41),(1.57,-.98,1.44,.02)],white,12,1,5)
        line('Beard',[(.28,-.76,-1.13,.22),(.52,-.77,-1.62,.55),(.48,-.86,-2.2,.34),(.06,-1,-2.87,.01)],white,12,1.25,4)
        line('Diadem',[(.03,-1.59,.55,.07),(.7,-1.16,1.13,.18),(1.07,-.62,1.73,.165),(1.51,-.28,2.78,.006)],gold,8,1,4)
    sweep('Crown spine',[(0,-1.64,.35,.02),(0,-1.6,1.38,.63),(0,-1.15,2.16,.39),(0,-.7,3.29,.008)],gold,8,.57,4)


    if final:
        for s in (-1,1):
            # Stepped embossed horn bands. Gradually increase spacing at the slender tip.
            for j in range(18):
                t=.092+j*.046
                collar=j in (1,2,7,12,16)
                ring=[]
                for delta,scale in [(-.014,.965),(-.009,1.065),(-.004,1.092),(.006,1.075),(.011,.98)]:
                    x,y,z,r=horn(t+delta)
                    ring.append((x,y,z,r*scale))
                line('Gilded ridge',ring,edge if collar else bronze,16,1,flute=.045)
            line('Brow crest',[(.18,-1.67,.26,.007),(.62,-1.73,.48,.044),(1.12,-1.47,.67,.064),(1.56,-.83,.98,.005)],edge,8,1,4)
            line('Eye trim',[(.36,-1.69,.01,.01),(.74,-1.59,-.06,.042),(1.1,-1.28,.09,.043),(1.35,-.94,.37,.008)],edge,8,1,4)
            line('Tear inlay',[(.41,-1.62,-.13,.008),(.55,-1.59,-.29,.05),(.64,-1.53,-.5,.008)],ice,6,1,3)
            line('Nostril',[(.09,-2.38,-1.29,.008),(.23,-2.36,-1.19,.056),(.39,-2.31,-1.12,.021)],bronze,8,1,4)
            line('Nasal ridge',[(.19,-1.63,.17,.006),(.22,-1.78,-.29,.034),(.31,-1.99,-.68,.042),(.43,-2.14,-1.04,.008)],gold,8,.8,4)
            line('Ears',[(1.06,-.4,-.28,.07),(1.72,-.82,-.89,.27),(2.29,-.78,-1.02,.19),(2.73,-.47,-.91,.008)],gold,10,.53,4)
            line('Inner ears',[(1.32,-.72,-.57,.01),(1.78,-.97,-.9,.126),(2.42,-.84,-1.01,.01)],blue,8,.64,4)
            line('Filigree',[(.3,-1.53,.88,.02),(.93,-1.47,1.47,.106),(1.34,-1.17,1.6,.092),(1.56,-1,2.08,.008)],edge,8,1,4)
            line('Tiara blade',[(.39,-1.36,1.28,.072),(.69,-1.26,1.87,.22),(.91,-1.05,2.35,.14),(.9,-.72,2.85,.006)],gold,6,.59,4,False)
            line('Tiara inlay',[(.48,-1.52,1.53,.01),(.73,-1.4,1.99,.094),(.89,-1.13,2.43,.008)],ice,6,.75,3)
            for j in range(3):
                x=1.36-j*.145
                z=-.41-j*.58
                line('Swept fleece',[(x-.42,-.71,z+.58,.02),(x,-.87,z+.17,.31),(x+.13,-.85,z-.21,.27),(x-.23,-.96,z-.72,.012)],white,10,1,4,flute=.09)
                line('Gilt ribbon',[(x+.33,-.81,z+.05,.01),(x+.29,-1,z-.31,.063),(x-.19,-1,z-.76,.008)],gold,8,1,4)
            line('Mantle',[(1.94,-.02,-.87,.009),(1.52,-.37,-1.73,.171),(.93,-.84,-2.27,.154),(.12,-1.54,-2.79,.036)],gold,8,.84,4)
            line('Pectoral',[(1.28,-.89,-1.64,.006),(.84,-1.17,-2.04,.17),(.28,-1.56,-2.26,.14),(.05,-1.65,-2.8,.007)],edge,8,.73,4)
            line('Chin curls',[(.28,-1.37,-1.54,.1),(.59,-1.46,-1.79,.23),(.85,-1.33,-1.84,.15),(.97,-1.21,-1.63,.008)],white,10,.91,4)
        sweep('Throat',[(0,-.95,-1.29,.27),(0,-1.05,-1.96,.69),(0,-1.2,-2.51,.54),(0,-.88,-3.36,.008)],white,14,.95,4,flute=.08)
        def jewel(title,y,z,w,h):
            for i,(k,mat) in enumerate([(1,edge),(.84,dark),(.72,gem),(.43,ice)]):
                a=y-i*w*.174
                profile(title,[(0,a,z-h*k,.005,.004),(0,a-.035,z-h*k*.08,w*k,.42*w*k),(0,a+.04,z+h*k,.004,.004)],mat,8,1,False)
        jewel('Moonstone',-1.99,1.42,.485,.83)
        jewel('Pendant',-1.71,-2.39,.42,.66)
        for s in (-1,1):
            line('Crown tines',[(.012,-1.81,1.83,.013),(.31,-1.64,2.22,.098),(.24,-1.31,2.64,.058),(.04,-1.02,2.97,.008)],edge,8,1,4)

if stage in ('block','final','pedestal-review','pedestal-block'):
    sys.path.append(str(Path.home()/'.codex/skills/blender-expert/scripts'))
    sys.path.insert(0,str(log))
    import bx_review,bx_audit
    report=bx_audit.audit(parts[0])
    (log/(stage+'.json')).write_text(json.dumps(report,default=str))
    print('AUDIT',report.keys())
    print('SHEET',bx_review.review(parts,str(log/stage),views=('front','right','threequarter'),modes=('silhouette','matcap','wire'),res=330))
print(json.dumps({'parts':len(parts),'triangles':sum(len(o.data.loop_triangles) for o in parts)}))



if final and stage!='pedestal-block':
    def aim(obj,point=(0,0,0)):
        obj.rotation_euler=(V(point)-obj.location).to_track_quat('-Z','Y').to_euler()
    def lamp(name,pos,power,size,tint):
        data=bpy.data.lights.new(name,'AREA')
        data.energy=power
        data.shape='DISK'
        data.size=size
        data.color=tint
        obj=bpy.data.objects.new(name,data)
        scene.collection.objects.link(obj)
        obj.location=pos
        aim(obj)
    lamp('Silk',(-5,-6,6),1150,5,(1,.87,.65))
    lamp('Ice',(5,-4,1),800,4,(.52,.78,1))
    lamp('Rim',(1,2,6),1450,4,(1,.68,.29))
    lamp('Fill',(-1,-5,-4),250,3,(.49,.8,1))
    scene.world=bpy.data.worlds.new('Dusk')
    scene.world.color=(.016,.029,.064)
    bpy.ops.object.camera_add(location=(2,-27,3) if pedestal else (3,-23,.45))
    scene.camera=bpy.context.object
    scene.camera.data.lens=85
    aim(scene.camera)
    scene.render.engine='CYCLES'
    scene.cycles.samples=8
    scene.cycles.use_denoising=True
    scene.render.resolution_percentage=100
    scene.render.resolution_x=1100
    scene.render.resolution_y=610 if pedestal else 900
    scene.render.filepath='//'+asset+'.png'
    scene.view_settings.view_transform='AgX'
    scene.view_settings.look='AgX - Medium High Contrast'
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.overlay.show_overlays=False
            area.spaces.active.shading.color_type='MATERIAL'
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(out/(asset+'.blend')))
    bpy.ops.render.render(write_still=True)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in parts:
        me=ob.data
        attr=me.color_attributes.new(name='Finish',type='BYTE_COLOR',domain='CORNER')
        rgb,k=palette[me.materials[0]]
        for item in attr.data: item.color_srgb=(*rgb,k)
        me.materials.clear()
        ob.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    bpy.ops.object.join()
    ob=bpy.context.object
    ob.name=asset
    bpy.ops.export_scene.fbx(filepath=str(root/'Assets/_Project/Resources'/(asset+'.fbx')),
        use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',
        bake_space_transform=True,axis_forward='-Z',axis_up='Y',colors_type='SRGB',
        use_triangles=True,bake_anim=False,add_leaf_bones=False)
    print(json.dumps({'triangles':len(ob.data.loop_triangles),'vertices':len(ob.data.vertices)}))
