"""GROAN (Kayla's rusty scrap robot, Dec 23): lighter mesh, fresh UVs with colour + gloss + normal + glow baked from the
full-resolution original, and a skeleton at his real mechanical joints (each metal part follows one bone).
usage: python3 groan_prep.py <original.glb> <out_dir> [tris]"""
import sys, os, math
import bpy, bmesh
import numpy as np
from mathutils import Vector

src, out = sys.argv[1], sys.argv[2]
TRIS = int(sys.argv[3]) if len(sys.argv) > 3 else 60000
S = 2048
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
hi = next(o for o in bpy.data.objects if o.type == "MESH")
bpy.ops.object.select_all(action="DESELECT"); hi.select_set(True); bpy.context.view_layer.objects.active = hi
bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM"); bpy.ops.object.transform_apply()
hi.name = "Hi"

# 1) welded copy without the loose scraps floating in mid-air, then simplified
lo = hi.copy(); lo.data = hi.data.copy(); lo.name = "GroanMesh"; bpy.context.scene.collection.objects.link(lo)
bm = bmesh.new(); bm.from_mesh(lo.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
seen, comps = set(), []
for v in bm.verts:
    if v in seen: continue
    stack, comp = [v], []; seen.add(v)
    while stack:
        a = stack.pop(); comp.append(a)
        for e in a.link_edges:
            b = e.other_vert(a)
            if b not in seen: seen.add(b); stack.append(b)
    comps.append(comp)
comps.sort(key=len, reverse=True)
from mathutils.kdtree import KDTree
kd = KDTree(len(comps[0]))
for i, v in enumerate(comps[0]): kd.insert(v.co, i)
kd.balance()
drop = [v for c in comps[1:] if len(c) < 100 and min(kd.find(v.co)[2] for v in c) > 0.02 for v in c]
drop += [v for c in comps[1:] if len(c) < 8 for v in c]
bmesh.ops.delete(bm, geom=list(set(drop)), context="VERTS")
bm.to_mesh(lo.data); bm.free(); lo.data.update()
print("parts", len(comps), "loose verts dropped", len(set(drop)))
lo.data.materials.clear()
bpy.ops.object.select_all(action="DESELECT"); lo.select_set(True); bpy.context.view_layer.objects.active = lo
n0 = sum(len(p.vertices) - 2 for p in lo.data.polygons)
m = lo.modifiers.new("d", "DECIMATE"); m.ratio = min(1.0, TRIS / n0); m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier="d")
print("tris", n0, "->", len(lo.data.polygons))
while lo.data.uv_layers: lo.data.uv_layers.remove(lo.data.uv_layers[0])
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(50))
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.0015, area_weight=0.6)
bpy.ops.object.mode_set(mode="OBJECT")

# 2) bakes from the original: colour, roughness, normals
nt = hi.active_material.node_tree
bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
col = bsdf.inputs["Base Color"].links[0].from_socket
rough = bsdf.inputs["Roughness"].links[0].from_socket
mo = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
em = nt.nodes.new("ShaderNodeEmission")
mat = bpy.data.materials.new("M_Groan"); mat.use_nodes = True; lo.data.materials.append(mat)
sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 4; sc.cycles.use_denoising = False
bk = sc.render.bake; bk.use_selected_to_active = True; bk.cage_extrusion = 0.006; bk.max_ray_distance = 0.02; bk.margin = 10
hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active = lo
px = {}
for kind, sock in (("COL", col), ("ROUGH", rough), ("NORMAL", None)):
    img = bpy.data.images.new(kind, S, S); img.colorspace_settings.name = "sRGB" if kind == "COL" else "Non-Color"
    n = mat.node_tree.nodes.new("ShaderNodeTexImage"); n.image = img; mat.node_tree.nodes.active = n
    if sock is None:
        nt.links.new(bsdf.outputs[0], mo.inputs["Surface"]); bpy.ops.object.bake(type="NORMAL")
    else:
        nt.links.new(sock, em.inputs[0]); nt.links.new(em.outputs[0], mo.inputs["Surface"]); bpy.ops.object.bake(type="EMIT")
    a = np.empty(S * S * 4, np.float32); img.pixels.foreach_get(a); px[kind] = a.reshape(S, S, 4)[::-1, :, :3].copy()
import cv2
def srgb8(a): return (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
c = px["COL"]
smooth = np.clip(1.0 - px["ROUGH"][..., 0], 0.05, 0.85)
cv2.imwrite(f"{out}/T_Groan.png", np.dstack([srgb8(c[..., ::-1]), srgb8(smooth)]))
cv2.imwrite(f"{out}/T_Groan_Normal.png", srgb8(px["NORMAL"][..., ::-1]))

# glow: the furnace screen in his chest and the blue vent on his back (picked by place AND colour)
lo.data.calc_loop_triangles()
place = np.zeros((S, S), np.uint8)
uv = lo.data.uv_layers.active.data
eye = np.zeros((S, S), np.uint8)
for t in lo.data.loop_triangles:
    p = sum((lo.data.vertices[i].co for i in t.vertices), Vector()) / 3
    q = np.array([[uv[l].uv.x * S, (1 - uv[l].uv.y) * S] for l in t.loops], np.int32)
    if (abs(p.x) < 0.075 and -0.005 < p.z < 0.165 and p.y < -0.03) or (abs(p.x) < 0.06 and p.y > 0.08 and 0.05 < p.z < 0.12):
        cv2.fillConvexPoly(place, q, 255)
    if (p - Vector((-0.031, -0.19, 0.262))).length < 0.011: cv2.fillConvexPoly(eye, q, 255)
lum = c.max(-1); blue = c[..., 2] - c[..., 0]
glow = ((lum > 0.62) | ((blue > 0.12) & (lum > 0.3))) & (cv2.dilate(place, np.ones((3, 3))) > 0)
g = cv2.GaussianBlur(glow.astype(np.float32), (0, 0), 1.2)[..., None]
emit = c * g * np.array([0.75, 0.95, 1.0]) + (cv2.GaussianBlur(eye, (0, 0), 1.0).astype(np.float32) / 255)[..., None] * np.array([0.6, 0.95, 1.0])
cv2.imwrite(f"{out}/T_Groan_Emit.png", srgb8(emit[..., ::-1]))
print("glow share", float(glow.mean()), "eye", float((eye > 0).mean()))

# 3) skeleton (original coordinates: +Z up, faces -Y, his right is -X)
B = {  # name: (head, tail, parent)
    "Root":      ((0, 0.05, -0.394), (0, 0.05, -0.30), None),
    "Hips":      ((0, 0.06, -0.09), (0, 0.06, 0.0), "Root"),
    "Chest":     ((0, 0.06, 0.005), (0, 0.04, 0.20), "Hips"),
    "Head":      ((0, -0.085, 0.26), (0, -0.20, 0.26), "Chest"),
    "R_Arm":     ((-0.205, 0.0, 0.19), (-0.325, 0.01, 0.05), "Chest"),
    "R_Fore":    ((-0.325, 0.01, 0.05), (-0.42, 0.01, -0.12), "R_Arm"),
    "R_Hand":    ((-0.42, 0.01, -0.12), (-0.43, 0.01, -0.17), "R_Fore"),
    "R_Fingers": ((-0.445, 0.01, -0.150), (-0.42, 0.0, -0.24), "R_Hand"),
    "R_Thumb":   ((-0.365, -0.09, -0.112), (-0.34, -0.13, -0.20), "R_Hand"),
    "L_Arm":     ((0.205, 0.0, 0.19), (0.325, 0.03, 0.045), "Chest"),
    "L_Fore":    ((0.325, 0.03, 0.045), (0.385, -0.05, -0.075), "L_Arm"),
    "L_Hand":    ((0.385, -0.05, -0.075), (0.41, -0.09, -0.2), "L_Fore"),
    "R_Thigh":   ((-0.085, 0.05, -0.10), (-0.185, 0.02, -0.195), "Hips"),
    "R_Shin":    ((-0.185, 0.02, -0.195), (-0.215, 0.04, -0.345), "R_Thigh"),
    "R_Foot":    ((-0.215, 0.04, -0.345), (-0.225, -0.10, -0.385), "R_Shin"),
    "L_Thigh":   ((0.085, 0.05, -0.10), (0.165, 0.02, -0.155), "Hips"),
    "L_Shin":    ((0.165, 0.02, -0.155), (0.185, 0.04, -0.34), "L_Thigh"),
    "L_Foot":    ((0.185, 0.04, -0.34), (0.19, -0.10, -0.385), "L_Shin"),
}
SC = 4.8 / 0.788                          # metres: 4.8 m tall
def W(p): return Vector((p[0], p[1], p[2] + 0.3945)) * SC

def line(x, z, a, b):                     # is (x,z) above the line a-b?
    return z > a[1] + (x - a[0]) * (b[1] - a[1]) / (b[0] - a[0])

def bone_of(p):
    x, y, z = p; ax = abs(x); s = "R" if x < 0 else "L"
    inner = 0.185 + max(0.0, 0.17 - z) * 0.4
    arm = ax > inner if z > 0.0 else ax > (0.272 if x < 0 else 0.255)
    if arm and z > -0.27:
        if line(ax, z, (0.37, 0.135), (0.26, 0.047)): return s + "_Arm"
        if x < 0:
            if ax < 0.385 and z < -0.112: return "R_Thumb"
            if z < -0.150: return "R_Fingers"
            if z < -0.128: return "R_Hand"
            return "R_Fore"
        if z < (-0.068 if ax < 0.395 else -0.098): return "L_Hand"
        return "L_Fore"
    if z > 0.004:
        if y < -0.112 and z > 0.165 and ax < 0.085: return "Head"
        return "Chest"
    if z > -0.147 and ax < (0.105 if z > -0.07 else 0.088): return "Hips"
    if x < 0:
        return "R_Foot" if z < -0.352 else "R_Shin" if z < -0.222 else "R_Thigh"
    return "L_Foot" if z < -0.342 else "L_Shin" if z < -0.158 else "L_Thigh"

names = list(B); idx = {n: i for i, n in enumerate(names)}
me = lo.data; N = len(me.vertices)
co = np.empty(N * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
lab = np.array([idx[bone_of(p)] for p in co])
# his left arm comes off when he dies: cut the skin at that shoulder so it separates cleanly instead of stretching
LA = {idx["L_Arm"], idx["L_Fore"], idx["L_Hand"]}
bm = bmesh.new(); bm.from_mesh(me); lay = bm.verts.layers.int.new("bone"); bm.verts.ensure_lookup_table()
for i, v in enumerate(bm.verts): v[lay] = int(lab[i])
side = {f: sum(v[lay] in LA for v in f.verts) * 2 > len(f.verts) for f in bm.faces}
cut = [e for e in bm.edges if len(e.link_faces) == 2 and side[e.link_faces[0]] != side[e.link_faces[1]]]
bmesh.ops.split_edges(bm, edges=cut)
for f, s in side.items():
    for v in f.verts:
        if s and v[lay] not in LA: v[lay] = idx["L_Arm"]
        elif not s and v[lay] in LA: v[lay] = idx["Chest"]
lab = np.array([v[lay] for v in bm.verts]); bm.verts.layers.int.remove(lay)
bm.to_mesh(me); bm.free(); me.update(); N = len(me.vertices)
print("shoulder cut:", len(cut), "edges")
ed = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
# small separate pieces (bolts, plates, wires) go whole to the bone most of them sit on
par = np.arange(N)
def find(i):
    while par[i] != i: par[i] = par[par[i]]; i = par[i]
    return i
for a, b in ed:
    ra, rb = find(a), find(b)
    if ra != rb: par[ra] = rb
roots = np.array([find(i) for i in range(N)])
for r in np.unique(roots):
    k = np.where(roots == r)[0]
    if len(k) < 900: lab[k] = np.bincount(lab[k]).argmax()
w = np.eye(len(names), dtype=np.float32)[lab]
deg = np.bincount(ed.ravel(), minlength=N)[:, None].astype(np.float32)
for _ in range(2):                        # a thin soft seam at each joint, solid metal everywhere else
    acc = np.zeros_like(w); np.add.at(acc, ed[:, 0], w[ed[:, 1]]); np.add.at(acc, ed[:, 1], w[ed[:, 0]])
    w = 0.5 * w + 0.5 * acc / np.maximum(deg, 1)
order = np.argsort(-w, 1); keep = np.zeros_like(w)
np.put_along_axis(keep, order[:, :2], np.take_along_axis(w, order[:, :2], 1), 1)
keep /= keep.sum(1, keepdims=True)
print("verts per bone", {n: int((lab == i).sum()) for n, i in idx.items()})

arm_d = bpy.data.armatures.new("GroanRig"); arm = bpy.data.objects.new("GroanRig", arm_d); sc.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
for n, (h, t, p) in B.items():
    b = arm_d.edit_bones.new(n); b.head, b.tail = W(h), W(t)
    if p: b.parent = arm_d.edit_bones[p]
bpy.ops.object.mode_set(mode="OBJECT")
for v in me.vertices: v.co = W(v.co)
for n in names: lo.vertex_groups.new(name=n)
for i, n in enumerate(names):
    for v in np.where(keep[:, i] > 0.01)[0]: lo.vertex_groups[i].add([int(v)], float(keep[v, i]), "REPLACE")
lo.parent = arm; mod = lo.modifiers.new("Armature", "ARMATURE"); mod.object = arm

# preview material, then save the working file
nt2 = mat.node_tree; nt2.nodes.clear()
o2 = nt2.nodes.new("ShaderNodeOutputMaterial"); b2 = nt2.nodes.new("ShaderNodeBsdfPrincipled"); nt2.links.new(b2.outputs[0], o2.inputs[0])
for f, inp in (("T_Groan.png", "Base Color"), ("T_Groan_Emit.png", "Emission Color")):
    t = nt2.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.abspath(f"{out}/{f}")); nt2.links.new(t.outputs[0], b2.inputs[inp])
    if "Emit" not in f: t.image.alpha_mode = "CHANNEL_PACKED"
b2.inputs["Emission Strength"].default_value = 2.5; b2.inputs["Roughness"].default_value = 0.55
bpy.data.objects.remove(hi)
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(f"{out}/groan_work.blend"))
