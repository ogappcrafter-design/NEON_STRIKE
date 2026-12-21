"""SIGNAL STAG (Kayla's Mech Deer, AstroCom): one decimated mesh with its own UVs and baked colour / glow / gloss maps.
Unity's Standard shader can't read the pack's vertex colours (that's where its part colours live), so they're baked.
usage: python3 -I deer_prep.py <mech-deer-lite.glb> <out_dir> [tris] [res]"""
import sys, os
import bpy
import numpy as np

src, out = sys.argv[1], sys.argv[2]
target = int(sys.argv[3]) if len(sys.argv) > 3 else 20000
RES = int(sys.argv[4]) if len(sys.argv) > 4 else 1024
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.context.scene.objects):
    if o.type == "MESH" and o.parent is None:
        bpy.data.objects.remove(o, do_unlink=True)       # the pack's environment sphere
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
hi = next(o for o in bpy.context.scene.objects if o.type == "MESH")
arm.name = arm.data.name = "DeerRig"
if arm.animation_data: arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.rotation_mode = "QUATERNION"; pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
bpy.context.view_layer.update()
b = arm.data.bones
print("arm rot", tuple(arm.rotation_quaternion), "scale", tuple(arm.scale), "Head", tuple(round(x, 3) for x in b["Head"].head_local),
      "Body", tuple(round(x, 3) for x in b["Body"].head_local), "Tail", tuple(round(x, 3) for x in b["Tail"].head_local))

# low copy: decimate, fresh non-overlapping UVs
lo = hi.copy(); lo.data = hi.data.copy(); bpy.context.scene.collection.objects.link(lo)
lo.name = lo.data.name = "DeerMesh"
bpy.ops.object.select_all(action="DESELECT")
lo.select_set(True); bpy.context.view_layer.objects.active = lo
tris = sum(len(p.vertices) - 2 for p in lo.data.polygons)
m = lo.modifiers.new("Dec", "DECIMATE"); m.decimate_type = "COLLAPSE"; m.ratio = min(1.0, target / tris); m.use_collapse_triangulate = True
# the armature modifier must stay last (and is applied in Unity by skinning, not here)
bpy.ops.object.modifier_move_to_index(modifier="Dec", index=0)
bpy.ops.object.modifier_apply(modifier="Dec")
uv = lo.data.uv_layers.new(name="Bake")
lo.data.uv_layers.active = uv
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=1.45, island_margin=0.01, area_weight=0.0)
bpy.ops.object.mode_set(mode="OBJECT")
print("tris", tris, "->", sum(len(p.vertices) - 2 for p in lo.data.polygons))

# bake targets: one image node, active, in every material of the low mesh (they share the hi mesh's materials,
# so give the low mesh its own copies)
imgs = {k: bpy.data.images.new(f"bake_{k}", RES, RES, alpha=False, float_buffer=False) for k in ("color", "emit", "rough")}
lo_mats = []
for i, slot in enumerate(lo.material_slots):
    mc = slot.material.copy(); slot.material = mc; lo_mats.append(mc)
def target_image(img):
    for mat in lo_mats:
        nt = mat.node_tree
        n = nt.nodes.get("BakeTarget") or nt.nodes.new("ShaderNodeTexImage")
        n.name = "BakeTarget"; n.image = img
        nt.nodes.active = n

sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 8
bk = sc.render.bake
bk.use_selected_to_active = True; bk.cage_extrusion = 0.012; bk.max_ray_distance = 0.03; bk.margin = 16; bk.margin_type = "EXTEND"
hi.hide_render = False
bpy.ops.object.select_all(action="DESELECT")
hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active = lo
# bake in rest pose, both meshes unskinned
for o in (hi, lo):
    for md in o.modifiers:
        if md.type == "ARMATURE": md.show_render = md.show_viewport = False
target_image(imgs["color"]); bk.use_pass_direct = False; bk.use_pass_indirect = False; bk.use_pass_color = True
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"})
target_image(imgs["emit"]); bpy.ops.object.bake(type="EMIT")
target_image(imgs["rough"]); bpy.ops.object.bake(type="ROUGHNESS")
for o in (hi, lo):
    for md in o.modifiers:
        if md.type == "ARMATURE": md.show_render = md.show_viewport = True

def arr(img):
    a = np.array(img.pixels[:], np.float32).reshape(RES, RES, 4)[::-1]
    return a
col, emi, rou = arr(imgs["color"]), arr(imgs["emit"]), arr(imgs["rough"])
def srgb(x): return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, None), 1 / 2.4) - 0.055)
import cv2
rgb = (np.clip(srgb(col[..., :3]), 0, 1) * 255).astype(np.uint8)
smooth = np.clip((1.0 - rou[..., 0]) / 0.65, 0, 1)            # material scales alpha by 0.65
cv2.imwrite(os.path.join(out, "T_Deer.png"), np.dstack([rgb[..., ::-1], (smooth * 255).astype(np.uint8)]))
e = np.clip(srgb(np.clip(emi[..., :3], 0, 1)), 0, 1)
cv2.imwrite(os.path.join(out, "T_Deer_Emit.png"), (e[..., ::-1] * 255).astype(np.uint8))
print("emit coverage", float((e.max(-1) > 0.2).mean()), "smooth mean", float(smooth.mean()))

# keep only the low mesh, one plain material, the bake UVs as its only UV map
bpy.data.objects.remove(hi, do_unlink=True)
for name in [u.name for u in lo.data.uv_layers if u.name != "Bake"]:
    lo.data.uv_layers.remove(lo.data.uv_layers[name])
lo.data.uv_layers["Bake"].name = "UVMap"
for a in list(lo.data.color_attributes): lo.data.color_attributes.remove(a)
mat = bpy.data.materials.new("M_Deer"); lo.data.materials.clear(); lo.data.materials.append(mat)
bpy.ops.object.select_all(action="DESELECT"); lo.select_set(True); bpy.context.view_layer.objects.active = lo
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "deer_work.blend"))
