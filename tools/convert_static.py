# Static (unrigged) GLB -> decimated OBJ + JPG for a hero slot (AutoRigger rigs it in Unity).
# python3 tools/convert_static.py in.glb targetFaces out.obj out.jpg [texSize]
# Keeps glTF axes (Y up, model faces +Z; AutoRigger turns it round if needed), flips V for OBJ.
import json, struct, sys, os, io, numpy as np, pymeshlab
from PIL import Image
src, target, out_obj, out_jpg = sys.argv[1], int(sys.argv[2]), sys.argv[3], sys.argv[4]
tex_size = int(sys.argv[5]) if len(sys.argv) > 5 else 2048
b = open(src, 'rb').read()
jl = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20+jl]); off = 20+jl
bl = struct.unpack('<I', b[off:off+4])[0]; BIN = b[off+8:off+8+bl]
CT = {5126: np.float32, 5123: np.uint16, 5121: np.uint8, 5125: np.uint32}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}
def acc(i):
    a = J['accessors'][i]; bv = J['bufferViews'][a['bufferView']]; dt = CT[a['componentType']]; n = NC[a['type']]
    start = bv.get('byteOffset', 0)+a.get('byteOffset', 0); stride = bv.get('byteStride', 0); item = np.dtype(dt).itemsize*n
    if stride and stride != item:
        raw = np.frombuffer(BIN, np.uint8, count=stride*(a['count']-1)+item, offset=start)
        raw = np.lib.stride_tricks.as_strided(raw, shape=(a['count'], item), strides=(stride, 1))
        return np.ascontiguousarray(raw).view(dt).reshape(a['count'], n).copy()
    return np.frombuffer(BIN, dt, count=a['count']*n, offset=start).reshape(a['count'], n).copy()
# Node transforms (world matrix of the mesh node)
def local(n):
    if 'matrix' in n: return np.array(n['matrix']).reshape(4, 4).T
    from scipy.spatial.transform import Rotation as R
    M = np.eye(4); M[:3, :3] = R.from_quat(n.get('rotation', [0, 0, 0, 1])).as_matrix() @ np.diag(n.get('scale', [1, 1, 1])); M[:3, 3] = n.get('translation', [0, 0, 0]); return M
parent = {c: i for i, n in enumerate(J['nodes']) for c in n.get('children', [])}
mi = next(i for i, n in enumerate(J['nodes']) if 'mesh' in n)
M = np.eye(4); k = mi
while True:
    M = local(J['nodes'][k]) @ M
    if k not in parent: break
    k = parent[k]
prim = J['meshes'][J['nodes'][mi]['mesh']]['primitives'][0]; at = prim['attributes']
P = acc(at['POSITION']).astype(np.float64); P = P @ M[:3, :3].T + M[:3, 3]
UV = acc(at['TEXCOORD_0']).astype(np.float64)
F = acc(prim['indices']).reshape(-1, 3).astype(np.int32)
F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
print('source', len(P), 'verts', len(F), 'faces')
ms = pymeshlab.MeshSet()
# Exporters split every vertex along UV seams, and the simplifier can't cross those cracks (it stalled at 2x the target
# and shredded the surface). Weld by position first; the UVs live on the triangle corners, so the seams survive.
ms.add_mesh(pymeshlab.Mesh(vertex_matrix=P, face_matrix=F, v_tex_coords_matrix=UV))
ms.apply_filter('compute_texcoord_transfer_vertex_to_wedge')
ms.apply_filter('meshing_merge_close_vertices', threshold=pymeshlab.PureValue(1e-5 * float(np.ptp(P, axis=0).max())))
print('welded', ms.current_mesh().vertex_number(), 'verts', ms.current_mesh().face_number(), 'faces')
for attempt in range(5):
    if ms.current_mesh().face_number() <= target * 1.05: break
    ms.apply_filter('meshing_decimation_quadric_edge_collapse_with_texture', targetfacenum=target, qualitythr=0.3,
                    extratcoordw=2.0, preserveboundary=attempt == 0, boundaryweight=1.5, optimalplacement=True, preservenormal=attempt == 0, planarquadric=True)
    print('pass', attempt, ms.current_mesh().face_number())
ms.apply_filter('compute_normal_per_vertex', weightmode='By Angle')
mm = ms.current_mesh(); Vd = mm.vertex_matrix(); Fd = mm.face_matrix(); Wt = mm.wedge_tex_coord_matrix().reshape(-1, 2); Nd = mm.vertex_normal_matrix()
keys = np.c_[Fd.reshape(-1), np.round(Wt, 6)]
uniq, inv = np.unique(keys, axis=0, return_inverse=True); inv = inv.reshape(-1, 3)
vt = uniq[:, 1:3]
with open(out_obj, 'w') as f:
    f.write(f'mtllib {os.path.splitext(os.path.basename(out_obj))[0]}.mtl\n')
    for v in Vd: f.write(f'v {v[0]:.6f} {v[1]:.6f} {v[2]:.6f}\n')
    for t in vt: f.write(f'vt {t[0]:.6f} {1 - t[1]:.6f}\n')
    for n in Nd: f.write(f'vn {n[0]:.5f} {n[1]:.5f} {n[2]:.5f}\n')
    f.write('usemtl material_0\n')
    for fi in range(len(Fd)):
        a = [f'{Fd[fi, c] + 1}/{inv[fi, c] + 1}/{Fd[fi, c] + 1}' for c in range(3)]
        f.write('f ' + ' '.join(a) + '\n')
with open(os.path.splitext(out_obj)[0] + '.mtl', 'w') as f:
    f.write(f'newmtl material_0\nKd 1 1 1\nmap_Kd {os.path.basename(out_jpg)}\n')
mat = J['materials'][prim.get('material', 0)]
ti = mat['pbrMetallicRoughness']['baseColorTexture']['index']; tx = J['textures'][ti]; img = J['images'][tx.get('source', tx.get('extensions', {}).get('EXT_texture_webp', {}).get('source'))]
bv = J['bufferViews'][img['bufferView']]
im = Image.open(io.BytesIO(BIN[bv.get('byteOffset', 0):bv.get('byteOffset', 0)+bv['byteLength']])).convert('RGB')
if im.size[0] != tex_size: im = im.resize((tex_size, tex_size), Image.LANCZOS)
im.save(out_jpg, quality=90)
print('wrote', out_obj, len(Vd), 'verts', len(Fd), 'faces;', out_jpg, im.size)
