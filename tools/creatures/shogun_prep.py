"""SHOGUN: metre scale, plain bone names, katana in the right hand, scabbard on the left hip, palette texture.
usage: python3 -I shogun_prep.py <SHOGUN_Lowpoly.fbx> <out_dir>"""
import sys, os, math
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]

# 1) metre scale, Z up, no object rotation: armature space == world space
bpy.ops.object.select_all(action="DESELECT")
for o in [arm] + meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
arm.name = arm.data.name = "ShogunRig"

# 2) plain bone names (vertex groups follow)
for b in arm.data.bones:
    if b.name.startswith("mixamorig:"):
        b.name = b.name[len("mixamorig:"):]

# 3) weapon: katana into the right fist, blade forward; scabbard hung on the left hip, pointing back and down
def move(bone_names, mesh_obj, M, new_parent):
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    for n in bone_names:
        b = eb[n]
        b.head = M @ b.head; b.tail = M @ b.tail
        b.roll = 0.0 if False else b.roll
    root = eb[bone_names[0]]
    root.use_connect = False
    root.parent = eb[new_parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    if mesh_obj is not None:
        mw = mesh_obj.matrix_world
        local = mw.inverted() @ M @ mw
        mesh_obj.data.transform(local)
        mesh_obj.data.update()

def about(point, rot):
    p = Vector(point)
    return Matrix.Translation(p) @ rot.to_4x4() @ Matrix.Translation(-p)

katana_bones = ["Katana", "Katana_Handle", "Katana_Bend", "Katana_Bend.001", "Katana_Bend.002"]
scabbard_bones = ["Scabbard", "Scabbard.001", "Scabbard.002"]
kat = bpy.data.objects.get("Katana_Geo"); scb = bpy.data.objects.get("Scabbard_Geo")
grip_now = Vector((0.0, 0.0, 0.12))                    # middle of the handle, as modelled (blade hangs down from z 0.02)
hand = arm.data.bones["RightHand"]
grip_to = hand.head_local.lerp(hand.tail_local, 0.75) + Vector((0.0, -0.02, -0.025))
rotK = Matrix.Rotation(math.radians(-90), 3, "X")       # blade (-Z) -> forward (-Y)
MK = Matrix.Translation(grip_to - grip_now) @ about(grip_now, rotK)
move(katana_bones, kat, MK, "RightHand")
# the scabbard was a child of the handle: give it its own transform first (separate chain)
bpy.ops.object.mode_set(mode="EDIT")
arm.data.edit_bones["Scabbard"].parent = None
bpy.ops.object.mode_set(mode="OBJECT")
top_now = Vector((0.0, 0.0, 0.02))
top_to = Vector((0.19, 0.06, 0.80))
rotS = Matrix.Rotation(math.radians(48), 3, "X") @ Matrix.Rotation(math.radians(-8), 3, "Y")
MS = Matrix.Translation(top_to - top_now) @ about(top_now, rotS)
move(scabbard_bones, scb, MS, "Hips")

# 4) one mesh, one palette texture: every face's UVs point at its material's cell
PAL = {  # name: (rgb 0-1 sRGB, smoothness, emission rgb)
    "black": ((0.13, 0.13, 0.15), 0.45, None),
    "white": ((0.86, 0.87, 0.9), 0.55, None),
    "glow":  ((0.85, 1.0, 1.0), 0.6, (0.75, 1.0, 1.0)),
    "metal": ((0.22, 0.33, 0.62), 0.8, None),
    "Red":   ((0.78, 0.05, 0.06), 0.5, None),
    "Gray":  ((0.6, 0.61, 0.66), 0.45, None),
}
order = list(PAL)
N, CELL = 4, 16      # 4x4 grid of 16 px cells -> 64 px texture
def cell_uv(i):
    cx, cy = i % N, i // N
    return ((cx + 0.5) / N, 1.0 - (cy + 0.5) / N)

for o in meshes:
    me = o.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers.active.data
    slot_names = [s.material.name.split(".")[0] if s.material else "Gray" for s in o.material_slots]
    for poly in me.polygons:
        name = slot_names[poly.material_index] if poly.material_index < len(slot_names) else "Gray"
        if name not in PAL:
            name = "Gray"
        u, v = cell_uv(order.index(name))
        for li in poly.loop_indices:
            uv[li].uv = (u, v)

bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
body = bpy.data.objects["SHOGUN_Geo"]
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()
body.name = body.data.name = "ShogunMesh"
mat = bpy.data.materials.new("M_Shogun")
body.data.materials.clear()
body.data.materials.append(mat)
for p in body.data.polygons:
    p.material_index = 0

img = np.zeros((N * CELL, N * CELL, 4), np.uint8)
emit = np.zeros((N * CELL, N * CELL, 3), np.uint8)
for i, name in enumerate(order):
    rgb, sm, em = PAL[name]
    cx, cy = i % N, i // N
    img[cy * CELL:(cy + 1) * CELL, cx * CELL:(cx + 1) * CELL] = [int(rgb[2] * 255), int(rgb[1] * 255), int(rgb[0] * 255), int(sm * 255)]
    if em:
        emit[cy * CELL:(cy + 1) * CELL, cx * CELL:(cx + 1) * CELL] = [int(em[2] * 255), int(em[1] * 255), int(em[0] * 255)]
import cv2
cv2.imwrite(os.path.join(out, "T_Shogun.png"), img)
cv2.imwrite(os.path.join(out, "T_Shogun_Emit.png"), emit)

# preview material in Blender (palette)
mat.use_nodes = True
nt = mat.node_tree
bsdf = nt.nodes.get("Principled BSDF")
tex = nt.nodes.new("ShaderNodeTexImage")
tex.image = bpy.data.images.load(os.path.join(out, "T_Shogun.png")); tex.interpolation = "Closest"
nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
etex = nt.nodes.new("ShaderNodeTexImage")
etex.image = bpy.data.images.load(os.path.join(out, "T_Shogun_Emit.png")); etex.interpolation = "Closest"
nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"]); bsdf.inputs["Emission Strength"].default_value = 3.0

bpy.ops.object.select_all(action="DESELECT")
body.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
print("bones", len(arm.data.bones), "tris", sum(len(p.vertices) - 2 for p in body.data.polygons))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "shogun_work.blend"))
