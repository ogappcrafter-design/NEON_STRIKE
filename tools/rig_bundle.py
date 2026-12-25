# Skinned GLB -> WE WHO REMAIN rig bundle (.rig.bytes) in Unity space, read by Editor/RiggedHero.cs.
# Unity is left-handed: x is mirrored (positions/normals x -> -x, quaternions (x,y,z,w) -> (x,-y,-z,w),
# matrices S*M*S, triangle winding flipped) and UV v -> 1 - v. Every clip is resampled at 30 fps (LINEAR and
# STEP samplers both handled here, so Unity just gets dense linear keys).
# python3 bin_rig_bundle.py decimated.glb out.rig.bytes
import json, struct, sys, numpy as np
src, out = sys.argv[1], sys.argv[2]
b = open(src, 'rb').read()
jl = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20+jl]); off = 20+jl
bl = struct.unpack('<I', b[off:off+4])[0]; BIN = b[off+8:off+8+bl]
CT = {5126: np.float32, 5123: np.uint16, 5121: np.uint8, 5125: np.uint32}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def acc(i):
    a = J['accessors'][i]; bv = J['bufferViews'][a['bufferView']]; dt = CT[a['componentType']]; n = NC[a['type']]
    start = bv.get('byteOffset', 0)+a.get('byteOffset', 0)
    return np.frombuffer(BIN, dt, count=a['count']*n, offset=start).reshape(a['count'], n).astype(np.float64 if dt == np.float32 else np.int64)
nodes = J['nodes']; parent = {c: i for i, n in enumerate(nodes) for c in n.get('children', [])}
mesh_node = next(i for i, n in enumerate(nodes) if 'skin' in n)
skin = J['skins'][nodes[mesh_node]['skin']]; joints = skin['joints']
assert all(k not in nodes[mesh_node] for k in ('translation', 'rotation', 'scale', 'matrix')), 'mesh node must be identity'
# bones = every node under the mesh node (joints first, in skin order, then any extra)
bones = list(joints) + [i for i in range(len(nodes)) if i != mesh_node and i not in joints and i in parent]
bidx = {n: k for k, n in enumerate(bones)}
def U_pos(p): p = np.array(p, float); p[..., 0] *= -1; return p
def U_rot(q): q = np.array(q, float); q[..., 1] *= -1; q[..., 2] *= -1; return q     # glTF (x,y,z,w)
S = np.diag([-1., 1., 1., 1.])
prim = J['meshes'][nodes[mesh_node]['mesh']]['primitives'][0]; at = prim['attributes']
P = U_pos(acc(at['POSITION'])); N = U_pos(acc(at['NORMAL'])); UV = acc(at['TEXCOORD_0']).copy(); UV[:, 1] = 1-UV[:, 1]
JO = acc(at['JOINTS_0']); W = acc(at['WEIGHTS_0'])
T = acc(prim['indices']).reshape(-1, 3)[:, [0, 2, 1]]
IBM = acc(skin['inverseBindMatrices']).reshape(-1, 4, 4).transpose(0, 2, 1)       # column-major -> row-major
IBM = np.stack([S @ m @ S for m in IBM])
FPS = 30.0
clips = []
for a in J['animations']:
    dur = max(acc(s['input'])[-1, 0] for s in a['samplers'])
    n = max(2, int(round(dur*FPS))+1); ts = np.linspace(0, dur, n)
    curves = []
    for ch in a['channels']:
        node = ch['target']['node']; path = ch['target']['path']
        if node not in bidx or path == 'weights': continue
        s = a['samplers'][ch['sampler']]; ti = acc(s['input'])[:, 0]; vo = acc(s['output'])
        k = np.clip(np.searchsorted(ti, ts, side='right')-1, 0, len(ti)-1); k1 = np.minimum(k+1, len(ti)-1)
        f = np.where(k1 > k, (ts-ti[k])/np.maximum(ti[k1]-ti[k], 1e-9), 0.0).clip(0, 1)
        if s.get('interpolation', 'LINEAR') == 'STEP': f = np.zeros_like(f)
        if path == 'rotation':
            q0, q1 = vo[k], vo[k1].copy(); q1[(q0*q1).sum(1) < 0] *= -1
            v = q0*(1-f)[:, None]+q1*f[:, None]; v /= np.linalg.norm(v, axis=1, keepdims=True); v = U_rot(v); prop = 1
        elif path == 'translation': v = U_pos(vo[k]*(1-f)[:, None]+vo[k1]*f[:, None]); prop = 0
        else: v = vo[k]*(1-f)[:, None]+vo[k1]*f[:, None]; prop = 2
        curves.append((bidx[node], prop, ts, v))
    clips.append((a['name'], dur, curves))
def wstr(f, s): e = s.encode(); f.write(struct.pack('<i', len(e))); f.write(e)
with open(out, 'wb') as f:
    f.write(b'NSRG'); f.write(struct.pack('<i', 1))
    f.write(struct.pack('<i', len(bones)))
    for n in bones:
        nd = nodes[n]; wstr(f, nd.get('name', f'bone{n}'))
        f.write(struct.pack('<i', bidx.get(parent.get(n, -1), -1)))
        f.write(struct.pack('<3f', *U_pos(nd.get('translation', [0, 0, 0]))))
        f.write(struct.pack('<4f', *U_rot(nd.get('rotation', [0, 0, 0, 1]))))
        f.write(struct.pack('<3f', *nd.get('scale', [1, 1, 1])))
    f.write(struct.pack('<i', len(P)))
    for arr in (P, N, UV): f.write(arr.astype('<f4').tobytes())
    f.write(JO.astype('<i4').tobytes()); f.write(W.astype('<f4').tobytes())
    f.write(struct.pack('<i', T.size)); f.write(T.astype('<i4').tobytes())
    f.write(struct.pack('<i', len(joints))); f.write(IBM.astype('<f4').tobytes())        # row-major 4x4 per skin joint
    f.write(struct.pack('<i', len(clips)))
    for name, dur, curves in clips:
        wstr(f, name); f.write(struct.pack('<f', dur)); f.write(struct.pack('<i', len(curves)))
        for bone, prop, ts, v in curves:
            f.write(struct.pack('<iii', bone, prop, len(ts))); f.write(ts.astype('<f4').tobytes()); f.write(v.astype('<f4').tobytes())
print(f'bones {len(bones)} (skin joints {len(joints)}), verts {len(P)}, tris {len(T)}, clips {len(clips)}: ' + ', '.join(f'{c[0]} {c[1]:.2f}s' for c in clips))
