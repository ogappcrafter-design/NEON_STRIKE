"""Spinosaurus: import, drop the helper sphere, decimate to a phone budget, name the bones, save a working .blend."""
import sys, bpy, time
src, out = sys.argv[1], sys.argv[2]
target_tris = int(sys.argv[3]) if len(sys.argv) > 3 else 14000
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for o in list(bpy.context.scene.objects):
    if o.name.startswith("Icosphere"): bpy.data.objects.remove(o, do_unlink=True)
arm = next(o for o in bpy.context.scene.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH")
arm.name = "SpinoRig"; arm.data.name = "SpinoRig"; mesh.name = "SpinoMesh"; mesh.data.name = "SpinoMesh"

names = {"000": "Base", "001": "Hips", "004": "Spine1", "003": "Spine2", "002": "Chest",
         "041": "Neck1", "040": "Neck2", "039": "Neck3", "038": "Neck4", "037": "Head", "036": "Jaw1", "035": "Jaw2",
         "009": "ThighA", "008": "ShinA", "007": "AnkleA", "006": "FootA", "005": "ToeA",
         "014": "ThighB", "013": "ShinB", "012": "AnkleB", "011": "FootB", "010": "ToeB",
         "029": "ShoulderA", "028": "UpperArmA", "027": "ForearmA", "026": "HandA", "025": "PalmA",
         "034": "ShoulderB", "033": "UpperArmB", "032": "ForearmB", "031": "HandB", "030": "PalmB"}
for i, n in enumerate(["024", "023", "022", "021", "020", "019", "018", "017", "016", "015"]):
    names[n] = f"Tail{i + 1}"
claws = {"A": ["044", "043", "042", "047", "046", "045", "050", "049", "048", "053", "052", "051"],
         "B": ["056", "055", "054", "059", "058", "057", "062", "061", "060", "065", "064", "063"]}
for side, ids in claws.items():
    for k, n in enumerate(ids):
        names[n] = f"Claw{side}{k // 3 + 1}_{k % 3 + 1}"
for b in arm.data.bones:
    num = b.name.split("_")[-1]
    if num in names:
        old = b.name
        b.name = names[num]          # vertex groups follow bone renames automatically
print("bones:", sorted(b.name for b in arm.data.bones)[:8], "...", len(arm.data.bones))
unnamed = [b.name for b in arm.data.bones if b.name.startswith("Bone_")]
print("unnamed:", unnamed)

me = mesh.data
import bmesh
bm = bmesh.new(); bm.from_mesh(me)
v0 = len(bm.verts)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)
loose = [v for v in bm.verts if not v.link_faces]
bmesh.ops.delete(bm, geom=loose, context="VERTS")
print(f"welded {v0} -> {len(bm.verts)} verts")
bm.to_mesh(me); bm.free()
me.calc_loop_triangles(); before = len(me.loop_triangles)
t = time.time()
dec = mesh.modifiers.new("Dec", "DECIMATE"); dec.ratio = target_tris / before; dec.use_collapse_triangulate = True
# the armature modifier must stay last: move decimate to the top
bpy.context.view_layer.objects.active = mesh
while mesh.modifiers.find("Dec") > 0:
    bpy.ops.object.modifier_move_up(modifier="Dec")
bpy.ops.object.modifier_apply(modifier="Dec")
me.calc_loop_triangles()
bm = bmesh.new(); bm.from_mesh(me)
loose = [v for v in bm.verts if not v.link_faces]; bmesh.ops.delete(bm, geom=loose, context="VERTS"); bm.to_mesh(me); bm.free()
print(f"decimated {before} -> {len(me.loop_triangles)} tris in {time.time()-t:.1f}s; verts {len(me.vertices)}")
# weights: keep at most 4 per vertex, normalised (Unity skins with 4)
bpy.ops.object.mode_set(mode="WEIGHT_PAINT") if False else None
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
bpy.ops.wm.save_as_mainfile(filepath=out)
