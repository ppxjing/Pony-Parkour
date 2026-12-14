"""Export the approved garment only. Unity supplies the repaired, animated fleece."""
import bpy as b, struct, os
D=os.path.dirname(os.path.abspath(__file__))
b.ops.wm.open_mainfile(filepath=D+'/Bonnet.blend')
dg=b.context.evaluated_depsgraph_get()
bones=['body','Front_R','Back_R','Back_L','Front_L']
verts={}
indices=[]
for o in b.context.scene.objects:
    if o.type!='MESH' or o.parent_type!='BONE':
        continue
    me=o.evaluated_get(dg).data
    M=o.matrix_world
    N=M.to_3x3().inverted().transposed()
    me.calc_loop_triangles()
    for t in me.loop_triangles:
        mat=me.materials[t.material_index]
        tex=mat.name.startswith('Shepherd')
        color=(1,1,1,1) if tex else (*mat.diffuse_color[:3],0)
        for k in reversed(t.loops):
            p=M@me.vertices[me.loops[k].vertex_index].co
            n=(N@me.corner_normals[k].vector).normalized()
            uv=me.uv_layers.active.data[k].uv[:] if tex else (0,0)
            key=(-p.x*.01,p.y*.01,p.z*.01,-n.x,n.y,n.z,*uv,*color,bones.index(o.parent_bone))
            indices.append(verts.setdefault(key,len(verts)))
with open(D+'/Bonnet.bin','wb') as out:
    out.write(struct.pack('<iii',3,len(verts),len(indices)))
    for v in verts:
        out.write(struct.pack('<12fi',*v))
    out.write(struct.pack('<%di'%len(indices),*indices))
print('RESULT',len(verts),len(indices)//3)
