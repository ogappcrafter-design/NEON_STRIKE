"""RUBBLE (Kayla's armored cyber-rat, Meshy rig): metre scale, Z up, facing -Y, decimated, texture + gloss + glow maps.
usage: python3 -I rubble_prep.py <Character_output.fbx> <out_dir> [tris]"""
import sys, os, math
import bpy
import numpy as np
from mathutils import Vector

src, out = sys.argv[1], sys.argv[2]
target = int(sys.argv[3]) if len(sys.argv) > 3 else 24000
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
body = next(o for o in bpy.context.scene.objects if o.type == "MESH")
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)
if arm.animation_data:
    arm.animation_data.action = None

bpy.ops.object.select_all(action="DESELECT")
for o in (arm, body):
    o.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
arm.name = arm.data.name = "RubbleRig"
body.name = body.data.name = "RubbleMesh"

bones = arm.data.bones
hf, hd = bones["headfront"].head_local, bones["Head"].head_local
print("head", tuple(round(x, 3) for x in hd), "headfront", tuple(round(x, 3) for x in hf), "hips", tuple(round(x, 3) for x in bones["Hips"].head_local))
zs = [v.co.z for v in body.data.vertices]
print("height", round(max(zs) - min(zs), 3), "minz", round(min(zs), 3))

# decimate (weights and UVs ride along)
tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
bpy.ops.object.select_all(action="DESELECT")
body.select_set(True); bpy.context.view_layer.objects.active = body
m = body.modifiers.new("Dec", "DECIMATE")
m.decimate_type = "COLLAPSE"; m.ratio = target / tris; m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=m.name)
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
print("tris", tris, "->", sum(len(p.vertices) - 2 for p in body.data.polygons))

# textures
img = bpy.data.images[0]
img.filepath_raw = os.path.join(out, "_base_src.png"); img.file_format = "PNG"; img.save()
mat = body.data.materials[0]; mat.name = "M_Rubble"
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "rubble_work.blend"))
