# Rigged GLB (skin + animations) -> decimated skinned FBX for Unity, keeping every bone and clip.
# python3 bin_convert_rigged.py in.glb targetFaces out.fbx out_texture.jpg
import json, struct, sys, io, subprocess, os, numpy as np, pymeshlab
from scipy.spatial import cKDTree
from PIL import Image
src, target, out_fbx, out_tex = sys.argv[1], int(sys.argv[2]), sys.argv[3], sys.argv[4]
b = open(src, 'rb').read()
jl = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20+jl]); off = 20+jl
bl = struct.unpack('<I', b[off:off+4])[0]; BIN = bytearray(b[off+8:off+8+bl])
CT = {5126: np.float32, 5123: np.uint16, 5121: np.uint8, 5125: np.uint32}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def acc(i):
    a = J['accessors'][i]; bv = J['bufferViews'][a['bufferView']]; dt = CT[a['componentType']]; n = NC[a['type']]
    start = bv.get('byteOffset', 0)+a.get('byteOffset', 0); stride = bv.get('byteStride', 0); item = np.dtype(dt).itemsize*n
    if stride and stride != item:
        raw = np.frombuffer(bytes(BIN), np.uint8, count=stride*a['count'], offset=start).reshape(a['count'], stride)[:, :item]
        return np.frombuffer(raw.tobytes(), dt).reshape(a['count'], n).copy()
    return np.frombuffer(bytes(BIN), dt, count=a['count']*n, offset=start).reshape(a['count'], n).copy()
prim = J['meshes'][0]['primitives'][0]; at = prim['attributes']
P = acc(at['POSITION']).astype(np.float64); UV = acc(at['TEXCOORD_0']).astype(np.float64)
JO = acc(at['JOINTS_0']).astype(np.int64); W = acc(at['WEIGHTS_0']).astype(np.float64)
if J['accessors'][at['WEIGHTS_0']].get('normalized') and W.max() > 1.5: W /= W.max()
F = acc(prim['indices']).reshape(-1, 3).astype(np.int32)
F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]     # drop degenerate (the stray "line")

ms = pymeshlab.MeshSet()
ms.add_mesh(pymeshlab.Mesh(vertex_matrix=P, face_matrix=F, v_tex_coords_matrix=UV))
ms.apply_filter('compute_texcoord_transfer_vertex_to_wedge')
f0 = ms.current_mesh().face_number()
for attempt in range(4):   # the texture-safe collapse stalls at seams; a few passes get it to the target
    if ms.current_mesh().face_number() <= target * 1.05: break
    ms.apply_filter('meshing_decimation_quadric_edge_collapse_with_texture', targetfacenum=target, qualitythr=0.3,
                    extratcoordw=2.0, preserveboundary=attempt == 0, boundaryweight=1.5, optimalplacement=True, preservenormal=True, planarquadric=True)
    print('pass', attempt, ms.current_mesh().face_number())
ms.apply_filter('compute_normal_per_vertex', weightmode='By Angle')
mm = ms.current_mesh(); Vd = mm.vertex_matrix(); Fd = mm.face_matrix(); Wt = mm.wedge_tex_coord_matrix().reshape(-1, 2); Nd = mm.vertex_normal_matrix()
# split vertices where UVs differ (texture seams)
keys = np.c_[Fd.reshape(-1), np.round(Wt, 6)]
uniq, inv = np.unique(keys, axis=0, return_inverse=True); inv = inv.reshape(-1)
vi = uniq[:, 0].astype(int)
pos = Vd[vi].astype(np.float32); nrm = Nd[vi].astype(np.float32); uv = uniq[:, 1:3].astype(np.float32)
nrm /= np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-8)
idx = inv.astype(np.uint32)
# skin weights: from the nearest original vertex (the decimated surface lies on the original one)
_, near = cKDTree(P).query(pos.astype(np.float64))
joints = JO[near].astype(np.uint16); weights = W[near].astype(np.float32)
weights /= np.maximum(weights.sum(1, keepdims=True), 1e-8)

def add_view(arr, target=None):
    global BIN
    while len(BIN) % 4: BIN.append(0)
    o = len(BIN); data = arr.tobytes(); BIN += data
    J['bufferViews'].append({'buffer': 0, 'byteOffset': o, 'byteLength': len(data), **({'target': target} if target else {})})
    return len(J['bufferViews'])-1
def add_acc(arr, ctype, typ, target=None, minmax=False):
    v = add_view(arr, target)
    a = {'bufferView': v, 'componentType': ctype, 'count': int(arr.shape[0]), 'type': typ}
    if minmax: a['min'] = arr.min(0).tolist(); a['max'] = arr.max(0).tolist()
    J['accessors'].append(a); return len(J['accessors'])-1
prim['attributes'] = {'POSITION': add_acc(pos, 5126, 'VEC3', 34962, True), 'NORMAL': add_acc(nrm, 5126, 'VEC3', 34962),
                      'TEXCOORD_0': add_acc(uv, 5126, 'VEC2', 34962), 'JOINTS_0': add_acc(joints, 5123, 'VEC4', 34962),
                      'WEIGHTS_0': add_acc(weights, 5126, 'VEC4', 34962)}
prim['indices'] = add_acc(idx, 5125, 'SCALAR', 34963)
# texture out as jpg; the game builds its own material
mat = J['materials'][0]; tx = J['textures'][mat['pbrMetallicRoughness']['baseColorTexture']['index']]
img = J['images'][tx['source'] if 'source' in tx else list(tx['extensions'].values())[0]['source']]
bv = J['bufferViews'][img['bufferView']]
Image.open(io.BytesIO(bytes(BIN[bv.get('byteOffset', 0):bv.get('byteOffset', 0)+bv['byteLength']]))).convert('RGB').save(out_tex, quality=94)
J['materials'] = [{'name': mat.get('name', 'skin')}]
for k in ('textures', 'images', 'samplers'): J.pop(k, None)
for k in ('extensionsUsed', 'extensionsRequired'): J.pop(k, None)
J['buffers'] = [{'byteLength': len(BIN)}]
js = json.dumps(J, separators=(',', ':')).encode(); js += b' '*((4-len(js) % 4) % 4)
while len(BIN) % 4: BIN.append(0)
glb = struct.pack('<III', 0x46546C67, 2, 12+8+len(js)+8+len(BIN)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(BIN), 0x004E4942) + bytes(BIN)
tmp = out_fbx[:-4]+'_decimated.glb'; open(tmp, 'wb').write(glb)
subprocess.run(['assimp', 'export', tmp, out_fbx, '-f', 'fbx'], check=True, capture_output=True)
print(f'faces {f0} -> {len(Fd)}, verts {len(pos)}, joints used {np.unique(joints[weights>0.01]).size}, glb {tmp}, fbx {out_fbx} {os.path.getsize(out_fbx)//1024} KB')
