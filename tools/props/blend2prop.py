"""Turn a model (glb / fbx / one object of a .blend) into a WE WHO REMAIN map prop slot (Models/Map/<Slot>/).

usage: python3 -I blend2prop.py SRC OUTDIR SLOT [options]
  --object NAME        .blend / multi-object files: only these objects (comma list)
  --size S --by height|width|none   scale (none = keep metres)
  --tris N             decimate to about N triangles (welds first)
  --yaw DEG            turn about the vertical before export
  --mode texture|palette|flat
      texture: keep UVs and the base-colour image (+ normal / emission images)
      palette: keep UVs, copy the model's own small palette image(s) as PNG (point-filtered in Unity)
      flat:    every material becomes one cell of a generated palette PNG (UVs rewritten)
  --albedo / --normal / --emit / --emitmask PATH   explicit texture files (texture mode)
  --palette PATH --palette-emit PATH                explicit palette images (palette mode)
  --recolor "matname=#rrggbb[:emit],..."            flat mode: override a material's colour / emission
  --glowhue LO-HI      texture mode, no emission image: glow = bright saturated pixels in this hue range
  --texsize N          max texture size (texture mode, default 1024)
  --gloss G            smoothness for the Unity material (json)

Writes <Slot>.obj (metres, Y up, origin = footprint centre on the floor, forward = Blender -Y),
<Slot>.mtl, <Slot>.jpg|png, <Slot>_emit.jpg|png, optional <Slot>_normal.jpg and <Slot>.json.
"""
import argparse, json, math, os, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

ap = argparse.ArgumentParser()
ap.add_argument("src"); ap.add_argument("outdir"); ap.add_argument("slot")
ap.add_argument("--object", default="")
ap.add_argument("--size", type=float, default=0.0)
ap.add_argument("--by", default="height", choices=["height", "width", "none"])
ap.add_argument("--tris", type=int, default=0)
ap.add_argument("--yaw", type=float, default=0.0)
ap.add_argument("--mode", default="texture", choices=["texture", "palette", "flat"])
ap.add_argument("--albedo", default=""); ap.add_argument("--normal", default=""); ap.add_argument("--emit", default="")
ap.add_argument("--emitmask", default="")
ap.add_argument("--palette", default=""); ap.add_argument("--palette-emit", dest="palette_emit", default="")
ap.add_argument("--recolor", default="")
ap.add_argument("--glowhue", default="")
ap.add_argument("--texsize", type=int, default=1024)
ap.add_argument("--gloss", type=float, default=0.4)
ap.add_argument("--emitk", type=float, default=2.2)
ap.add_argument("--front", default="", help="material name(s): turn the model so the side with most of these faces looks along Blender -Y")
ap.add_argument("--fast", action="store_true", help="quadric simplifier (for messy AI meshes Blender can't collapse)")
a = ap.parse_args(sys.argv[1:])

import cv2

bpy.ops.wm.read_factory_settings(use_empty=True)
ext = os.path.splitext(a.src)[1].lower()
if ext in (".glb", ".gltf"):
    bpy.ops.import_scene.gltf(filepath=a.src)
elif ext == ".fbx":
    bpy.ops.import_scene.fbx(filepath=a.src)
elif ext == ".obj":
    bpy.ops.wm.obj_import(filepath=a.src)
elif ext == ".blend":
    bpy.ops.wm.open_mainfile(filepath=a.src, load_ui=False, use_scripts=False)
want = [n.strip() for n in a.object.split(",") if n.strip()]
objs = [o for o in bpy.context.scene.objects if o.type == "MESH" and (not want or o.name in want)]
objs = [o for o in objs if not o.name.upper().startswith(("UCX_", "UBX_", "USP_"))]   # collision hulls
if not objs:
    sys.exit("no mesh objects")

# ── one joined, world-space mesh ────────────────────────────────────────────
dg = bpy.context.evaluated_depsgraph_get()
bm = bmesh.new()
mat_names = []
for o in objs:
    ev = o.evaluated_get(dg)
    me = ev.to_mesh()
    me.transform(o.matrix_world)
    names = [s.material.name if s.material else "_none" for s in o.material_slots] or ["_none"]
    remap = []
    for n in names:
        if n not in mat_names:
            mat_names.append(n)
        remap.append(mat_names.index(n))
    off = len(bm.faces)
    tmp = bmesh.new(); tmp.from_mesh(me)
    for f in tmp.faces:
        f.material_index = remap[f.material_index] if f.material_index < len(remap) else 0
    tmpme = bpy.data.meshes.new("tmp"); tmp.to_mesh(tmpme); tmp.free()
    bm.from_mesh(tmpme)
    bpy.data.meshes.remove(tmpme)
    ev.to_mesh_clear()
mesh = bpy.data.meshes.new(a.slot)
bm.to_mesh(mesh); bm.free()
obj = bpy.data.objects.new(a.slot, mesh)
bpy.context.scene.collection.objects.link(obj)
src_mats = {n: bpy.data.materials.get(n) for n in mat_names}

# weld + decimate
bm = bmesh.new(); bm.from_mesh(mesh)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0001)
bm.to_mesh(mesh); bm.free()
mesh.calc_loop_triangles(); before = len(mesh.loop_triangles)
if a.fast and a.tris and before > a.tris:
    import fast_simplification
    uvd = mesh.uv_layers.active.data if mesh.uv_layers.active else None
    key, verts, uvs, tris, mats = {}, [], [], [], []
    for t in mesh.loop_triangles:
        f = []
        for li, vi in zip(t.loops, t.vertices):
            uv = tuple(round(c, 5) for c in uvd[li].uv) if uvd else (0.0, 0.0)
            k = (vi, uv)
            if k not in key:
                key[k] = len(verts); verts.append(mesh.vertices[vi].co[:]); uvs.append(uv)
            f.append(key[k])
        tris.append(f); mats.append(t.material_index)
    V = np.array(verts, np.float64); F = np.array(tris, np.int64); UV = np.array(uvs, np.float64)
    pts, faces, coll = fast_simplification.simplify(V, F, 1 - a.tris / len(F), return_collapses=True)
    _, _, mapping = fast_simplification.replay_simplification(V, F, coll)
    nuv = np.zeros((len(pts), 2)); cnt = np.zeros(len(pts))
    np.add.at(nuv, mapping, UV); np.add.at(cnt, mapping, 1)
    nuv /= np.maximum(cnt, 1)[:, None]
    new = bpy.data.meshes.new(a.slot + "_f")
    new.from_pydata([tuple(p) for p in pts], [], [tuple(int(i) for i in f) for f in faces])
    uvl2 = new.uv_layers.new(name="UVMap")
    for poly in new.polygons:
        for li in poly.loop_indices:
            uvl2.data[li].uv = nuv[new.loops[li].vertex_index]
    obj.data = new; mesh = new
    print(f"{a.slot}: quadric {before} -> {len(faces)} tris")
elif a.tris and before > a.tris:
    for o in list(bpy.context.scene.objects):
        if o is not obj:
            o.hide_set(True) if False else None
    bpy.context.view_layer.objects.active = obj
    for attempt in range(4):
        mesh.calc_loop_triangles(); now = len(mesh.loop_triangles)
        if now <= a.tris * 1.3:
            break
        if attempt:   # stuck on seams/loose bits: weld harder and go again
            bm = bmesh.new(); bm.from_mesh(mesh)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005 * (attempt * 2))
            bm.to_mesh(mesh); bm.free()
            mesh.calc_loop_triangles(); now = len(mesh.loop_triangles)
        dec = obj.modifiers.new("Dec", "DECIMATE"); dec.ratio = min(1.0, a.tris / now); dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier="Dec")
mesh.calc_loop_triangles()
print(f"{a.slot}: {before} -> {len(mesh.loop_triangles)} tris")

# front: the side carrying the most lit (emissive) faces becomes the front (Blender -Y)
if a.front:
    want_m = {m.strip() for m in a.front.split(",")}
    score = {"-Y": 0.0, "+Y": 0.0, "-X": 0.0, "+X": 0.0}
    for p in mesh.polygons:
        if mat_names[p.material_index].split(".")[0] not in want_m:
            continue
        n = p.normal
        if abs(n.z) > 0.6:
            continue
        k = ("+X" if n.x > 0 else "-X") if abs(n.x) > abs(n.y) else ("+Y" if n.y > 0 else "-Y")
        score[k] += p.area
    best = max(score, key=score.get)
    turn = {"-Y": 0, "+X": -90, "+Y": 180, "-X": 90}[best]   # degrees about Z that bring `best` round to -Y
    if turn:
        mesh.transform(Matrix.Rotation(math.radians(turn), 4, "Z"))
    print(f"{a.slot}: lit area by side {dict((k, round(v)) for k, v in score.items())} -> front was {best}")
# yaw, then footprint centre on the floor, then scale
if a.yaw:
    mesh.transform(Matrix.Rotation(math.radians(a.yaw), 4, "Z"))
co = np.array([v.co[:] for v in mesh.vertices])
lo, hi = co.min(0), co.max(0)
size = hi - lo
s = 1.0
if a.by != "none" and a.size > 0:
    s = a.size / (size[2] if a.by == "height" else max(size[0], size[1]))
centre = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]))
mesh.transform(Matrix.Scale(s, 4) @ Matrix.Translation(-centre))
co = np.array([v.co[:] for v in mesh.vertices])
size = co.max(0) - co.min(0)

os.makedirs(a.outdir, exist_ok=True)
slot = a.slot
info = {"size": [round(float(size[0]), 3), round(float(size[2]), 3), round(float(size[1]), 3)],   # Unity x, y(up), z
        "gloss": a.gloss, "emit": a.emitk}


def image_px(img):
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1]
    return px


def to_srgb8(px, linear=False):
    if linear:
        px = np.where(px <= 0.0031308, px * 12.92, 1.055 * np.power(np.clip(px, 0, None), 1 / 2.4) - 0.055)
    return (np.clip(px, 0, 1) * 255 + 0.5).astype(np.uint8)


def principled(m):
    if m is None or not m.use_nodes:
        return None
    for n in m.node_tree.nodes:
        if n.type == "BSDF_PRINCIPLED":
            return n
    return None


def linked_image(sock):
    if sock is None or not sock.is_linked:
        return None
    n = sock.links[0].from_node
    for _ in range(4):
        if n.type == "TEX_IMAGE":
            return n.image
        ins = [i for i in n.inputs if i.is_linked]
        if not ins:
            return None
        n = ins[0].links[0].from_node
    return None


uvl = mesh.uv_layers.active
tex_ext = "jpg"
if a.mode == "flat":
    # every material -> one palette cell
    rec = {}
    for item in filter(None, [x.strip() for x in a.recolor.split(",")]):
        k, v = item.split("=")
        parts = v.split(":")
        col = tuple(int(parts[0].lstrip("#")[i:i + 2], 16) / 255 for i in (0, 2, 4))
        em = tuple(int(parts[1].lstrip("#")[i:i + 2], 16) / 255 for i in (0, 2, 4)) if len(parts) > 1 else None
        rec[k] = (col, em)
    N, CELL = 8, 8
    pal = np.zeros((N * CELL, N * CELL, 3), np.uint8)
    pem = np.zeros((N * CELL, N * CELL, 3), np.uint8)
    for i, n in enumerate(mat_names[:N * N]):
        m = src_mats.get(n)
        b = principled(m)
        col, em = (0.5, 0.5, 0.5), None
        if b is not None:
            img = linked_image(b.inputs["Base Color"])
            if img is not None and img.size[0] > 0:
                col = tuple(image_px(img)[..., :3].reshape(-1, 3).mean(0))
            else:
                c = b.inputs["Base Color"].default_value
                col = tuple(float(x) for x in c[:3])
            es = b.inputs["Emission Strength"].default_value
            ec = b.inputs["Emission Color"].default_value
            if es > 0.01 and max(ec[:3]) > 0.01:
                em = tuple(min(1.0, float(x)) for x in ec[:3])
            col = tuple(to_srgb8(np.array(col), linear=True) / 255.0)
            if em:
                em = tuple(to_srgb8(np.array(em), linear=True) / 255.0)
        elif m is not None and m.use_nodes:
            for nd in m.node_tree.nodes:
                if nd.type == "EMISSION":
                    em = tuple(to_srgb8(np.array(nd.inputs["Color"].default_value[:3]), linear=True) / 255.0)
                    col = em
        base = n.split(".")[0]
        if base in rec:
            col = rec[base][0]
            if rec[base][1] is not None:
                em = rec[base][1]
        cx, cy = i % N, i // N
        pal[cy * CELL:(cy + 1) * CELL, cx * CELL:(cx + 1) * CELL] = [int(col[2] * 255), int(col[1] * 255), int(col[0] * 255)]
        if em:
            pem[cy * CELL:(cy + 1) * CELL, cx * CELL:(cx + 1) * CELL] = [int(em[2] * 255), int(em[1] * 255), int(em[0] * 255)]
        print(f"  cell {i}: {n:28s} col {tuple(round(x, 2) for x in col)} emit {tuple(round(x, 2) for x in em) if em else '-'}")
    if uvl is None:
        uvl = mesh.uv_layers.new(name="UVMap")
    for p in mesh.polygons:
        i = min(p.material_index, N * N - 1)
        u, v = ((i % N) + 0.5) / N, 1 - ((i // N) + 0.5) / N
        for li in p.loop_indices:
            uvl.data[li].uv = (u, v)
    cv2.imwrite(f"{a.outdir}/{slot}.png", pal)
    cv2.imwrite(f"{a.outdir}/{slot}_emit.png", pem)
    info["palette"] = True
    tex_ext = "png"
elif a.mode == "palette":
    pal = cv2.imread(a.palette, cv2.IMREAD_COLOR)
    cv2.imwrite(f"{a.outdir}/{slot}.png", pal)
    if a.palette_emit:
        cv2.imwrite(f"{a.outdir}/{slot}_emit.png", cv2.imread(a.palette_emit, cv2.IMREAD_COLOR))
    info["palette"] = True
    tex_ext = "png"
else:
    # texture mode: base colour (+normal, +emission) from files or from the first material
    m = next((src_mats[n] for n in mat_names if src_mats.get(n) is not None), None)
    b = principled(m)
    def load(path, sock_name, linear):
        if path:
            return cv2.imread(path, cv2.IMREAD_COLOR)
        if b is None:
            return None
        sock = b.inputs.get(sock_name)
        img = linked_image(sock)
        if img is None or img.size[0] == 0:
            return None
        px = image_px(img)[..., :3]
        out = to_srgb8(px, linear=False)
        return out[..., ::-1].copy()
    alb = load(a.albedo, "Base Color", False)
    if alb is None:
        sys.exit("no base colour texture")
    S = min(a.texsize, alb.shape[0])
    alb_s = cv2.resize(alb, (S, S), interpolation=cv2.INTER_AREA)
    cv2.imwrite(f"{a.outdir}/{slot}.jpg", alb_s, [cv2.IMWRITE_JPEG_QUALITY, 92])
    nrm = load(a.normal, "Normal", True) if a.normal else None
    if nrm is None and b is not None:
        nm = b.inputs["Normal"]
        if nm.is_linked and nm.links[0].from_node.type == "NORMAL_MAP":
            img = linked_image(nm.links[0].from_node.inputs["Color"])
            if img is not None and img.size[0]:
                nrm = to_srgb8(image_px(img)[..., :3])[..., ::-1].copy()
    if nrm is not None:
        cv2.imwrite(f"{a.outdir}/{slot}_normal.jpg", cv2.resize(nrm, (S, S), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 92])
    em = None
    if a.emit:
        em = cv2.resize(cv2.imread(a.emit, cv2.IMREAD_COLOR), (S, S), interpolation=cv2.INTER_AREA)
    elif a.emitmask:
        mk = cv2.resize(cv2.imread(a.emitmask, cv2.IMREAD_GRAYSCALE), (S, S), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
        em = (alb_s.astype(np.float32) * mk[..., None]).astype(np.uint8)
    elif b is not None and linked_image(b.inputs["Emission Color"]) is not None:
        e = load("", "Emission Color", False)
        em = cv2.resize(e, (S, S), interpolation=cv2.INTER_AREA)
    if em is None:
        hsv = cv2.cvtColor(alb_s, cv2.COLOR_BGR2HSV).astype(np.float32)
        h, sat, val = hsv[..., 0] * 2, hsv[..., 1] / 255, hsv[..., 2] / 255
        lo_h, hi_h = (float(x) for x in a.glowhue.split("-")) if a.glowhue else (0, 360)
        hue_ok = (h >= lo_h) & (h <= hi_h) if lo_h <= hi_h else ((h >= lo_h) | (h <= hi_h))
        mk = np.clip((sat - 0.45) / 0.25, 0, 1) * np.clip((val - 0.55) / 0.3, 0, 1) * hue_ok
        mk = cv2.GaussianBlur(mk.astype(np.float32), (0, 0), 1.0)
        em = (alb_s.astype(np.float32) * mk[..., None]).astype(np.uint8)
    cv2.imwrite(f"{a.outdir}/{slot}_emit.jpg", em, [cv2.IMWRITE_JPEG_QUALITY, 90])

# ── OBJ: Blender (x, y, z) -> OBJ (x, z, -y): Y up, Blender's -Y front becomes +Z ──
mesh.calc_loop_triangles()
mesh.corner_normals if hasattr(mesh, "corner_normals") else None
verts = [(v.co.x, v.co.z, -v.co.y) for v in mesh.vertices]
uvs, uvi = [], {}
norms, ni = [], {}
faces = []
cn = mesh.corner_normals
for tri in mesh.loop_triangles:
    f = []
    for k in range(3):
        li = tri.loops[k]
        vi = tri.vertices[k]
        uv = tuple(round(x, 5) for x in (uvl.data[li].uv if uvl else (0.5, 0.5)))
        if uv not in uvi:
            uvi[uv] = len(uvs); uvs.append(uv)
        n = cn[li].vector
        nn = (round(n.x, 4), round(n.z, 4), round(-n.y, 4))
        if nn not in ni:
            ni[nn] = len(norms); norms.append(nn)
        f.append((vi + 1, uvi[uv] + 1, ni[nn] + 1))
    faces.append(f)
with open(f"{a.outdir}/{slot}.mtl", "w") as fh:
    fh.write(f"newmtl {slot}\nKd 1 1 1\nmap_Kd {slot}.{tex_ext}\n")
with open(f"{a.outdir}/{slot}.obj", "w") as fh:
    fh.write(f'# WE WHO REMAIN prop "{slot}" (metres, Y up, origin = footprint centre on the floor)\n')
    fh.write(f"mtllib {slot}.mtl\no {slot}\nusemtl {slot}\n")
    for v in verts:
        fh.write(f"v {v[0]:.4f} {v[1]:.4f} {v[2]:.4f}\n")
    for t in uvs:
        fh.write(f"vt {t[0]:.5f} {t[1]:.5f}\n")
    for n in norms:
        fh.write(f"vn {n[0]:.4f} {n[1]:.4f} {n[2]:.4f}\n")
    for f in faces:
        fh.write("f " + " ".join(f"{v}/{t}/{n}" for v, t, n in f) + "\n")
with open(f"{a.outdir}/{slot}.json", "w") as fh:
    json.dump(info, fh)
print(f"{slot}: {len(faces)} tris, {len(verts)} verts, size (x, up, z) {info['size']}, mode {a.mode}")
