"""Bake the user-supplied Christmas/Models GLBs. Requires numpy, scipy and pymeshlab.
Usage: python Tools/BakeChristmas.py D:/Christmas_Assets/Christmas/Models
The game supplies the animated animals, spruce trunks and rolling flock.
"""
import sys
import pymeshlab
import json, struct
from pathlib import Path
import numpy as np
from scipy.spatial.transform import Rotation

class GLB:
    def __init__(self, path):
        raw = path.read_bytes()
        size = struct.unpack_from('<I', raw, 12)[0]
        self.data = json.loads(raw[20:20+size])
        self.buf = raw[28+size:]

    def read(self, index):
        acc = self.data['accessors'][index]
        view = self.data['bufferViews'][acc['bufferView']]
        n = {'VEC3':3, 'VEC4':4, 'SCALAR':1}[acc['type']]
        dtype = {5126:'<f4', 5125:'<u4', 5123:'<u2', 5121:'u1'}[acc['componentType']]
        return np.frombuffer(self.buf, dtype, n * acc['count'],
                             view.get('byteOffset',0) + acc.get('byteOffset',0)).reshape(-1, n)


DEST = Path(__file__).resolve().parents[1] / 'Assets/_Project/Resources/ToyDash'


def pieces(model, mesh_id, ratio):
    # Reduce each material separately so that the ribbons and bells keep their colors.
    for p in model.data['meshes'][mesh_id]['primitives']:
        mat = model.data['materials'][p['material']]
        rgb = mat['pbrMetallicRoughness']['baseColorFactor'][:3]
        light = 1 if mat['name'].startswith('Bulb') else .42 if mat['name'].startswith('Star') else 0
        color = np.rint(np.r_[np.power(rgb, 1/2.2), light].clip(0, 1)*255).astype('u1')
        points = model.read(p['attributes']['POSITION'])
        faces = model.read(p['indices']).reshape(-1, 3)
        normals = model.read(p['attributes']['NORMAL'])
        if ratio < 1 and len(faces) > 60:
            ms = pymeshlab.MeshSet()
            ms.add_mesh(pymeshlab.Mesh(points.astype('d'), faces.astype('i')))
            ms.meshing_remove_duplicate_vertices()
            # Collapse onto source vertices. Unconstrained optimum positions
            # can spike through the elf hat where its coloured strips meet.
            ms.meshing_decimation_quadric_edge_collapse(
                targetfacenum=max(48, round(len(faces)*ratio)), preservenormal=True,
                preserveboundary=ratio >= .2, optimalplacement=False, qualitythr=.25, autoclean=True)
            mesh = ms.current_mesh()
            points, normals, faces = mesh.vertex_matrix(), mesh.vertex_normal_matrix(), mesh.face_matrix()
            normals /= np.maximum(1e-7, np.linalg.norm(normals, axis=1, keepdims=True))
        yield points, normals, faces, np.tile(color, (len(points), 1))


def collect(model, indices, ratio):
    positions, normals, triangles, colors, nodes = [], [], [], [], []
    offset = 0
    for index in indices:
        for p, n, t, c in pieces(model, index, ratio):
            positions.append(p)
            normals.append(n)
            triangles.append(t+offset)
            colors.append(c)
            nodes.append(np.full(len(p), index))
            offset += len(p)
    assert offset < 65536
    return tuple(np.concatenate(items) for items in (positions, normals, triangles, colors, nodes))


def write_mesh(out, source, name, indices, ratio):
    model = GLB(source/(name+'.glb'))
    p, n, t, c, nodes = collect(model, indices, ratio)
    if name.startswith('Lamb'):
        # Ornaments are bone children. Convert the GLB's centimetre armature to
        # the local space of the repaired Unity sheep's body bone.
        offset = np.array(model.data['nodes'][8]['translation']) * .01
        p += offset
    if name == 'Flock_Trim':
        # The live shell has gaps between lambs. Seat the knot inside the
        # wool instead of balancing the ends on the display sphere.
        p[nodes == 1, 1] -= .094
    p[:, 0] *= -1
    n[:, 0] *= -1
    out.write(struct.pack('<ii', len(p), t.size))
    out.write(np.c_[p,n].astype('<f4').tobytes())
    out.write(c.tobytes())
    out.write(t[:, ::-1].astype('<u2').tobytes())
    print(name, len(p), len(t))


def write_wolf(source):
    model = GLB(source/'Wolf_Reindeer.glb')
    p, n, t, c, nodes = collect(model, [0,1], .19)
    # GLB weights identify the exact source frame (including every loop seam).
    anim = model.data['animations'][0]
    tracks = {(ch['target']['node'], ch['target']['path']):
              model.read(anim['samplers'][ch['sampler']]['output']) for ch in anim['channels']}
    weights = tracks[2, 'weights'].reshape(len(tracks[0, 'translation']), -1)
    keys = np.r_[0, weights.argmax(axis=0)]
    assert np.all(weights[keys[1:], np.arange(len(keys)-1)] == 1)
    with (DEST/'NightWolf.bytes').open('rb') as wolf:
        width, count = struct.unpack('<ii', wolf.read(8))
        assert width+len(p) <= 4096
        wolf.seek(width*8 + count*2, 1)
        assert sum(struct.unpack('<if', wolf.read(8))[0]+1 for _ in range(5)) == len(keys)
    # Append columns to the same position/normal texture sampled for idle,
    # running, attack and shadows. Wolf coordinates are already in game axes.
    frames = np.zeros((len(keys),2,len(p),4), dtype='<f2')
    for node in [0,1]:
        mask = nodes == node
        r = Rotation.from_quat(tracks[node,'rotation'][keys]).as_matrix()
        translation = tracks[node,'translation'][keys,None,:]
        frames[:,0,mask,:3] = (p[mask] @ r.transpose(0,2,1) + translation)*.1
        frames[:,1,mask,:3] = n[mask] @ r.transpose(0,2,1)
    with (DEST/'ChristmasWolf.bytes').open('wb') as out:
        out.write(struct.pack('<iii',len(p), t.size, len(keys)))
        out.write(c.tobytes())
        out.write(t.astype('<u2').tobytes())
        out.write(frames.tobytes())
    print('Wolf_Reindeer',len(p),len(t),len(keys))


if __name__ == '__main__':
    source = Path(sys.argv[1])
    with (DEST/'Christmas.bytes').open('wb') as out:
        for name in ['Lamb_Santa','Lamb_Rudolph','Lamb_Elf']:
            write_mesh(out, source, name, [1,2], .34 if name == 'Lamb_Elf' else .24)
        write_mesh(out, source, 'Flock_Trim', [0,1], 1)
        write_mesh(out, source, 'Spruce_NorthStar', range(5), .37)
        write_mesh(out, source, 'Spruce_NorthStar', range(4), .075)
    write_wolf(source)
