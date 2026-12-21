"""For dense AI meshes whose UVs are too fragmented to decimate: remesh to a clean low-poly shell, unwrap it,
bake the high-poly colour onto it with Cycles, save as a small GLB (then run blend2prop on that).
usage: python3 -I bake_lowpoly.py src.glb out.glb --tris 3000 --tex 1024 [--voxel 0.012]"""
import argparse, sys, math
import bpy
ap = argparse.ArgumentParser()
ap.add_argument("src"); ap.add_argument("out")
ap.add_argument("--tris", type=int, default=3000); ap.add_argument("--tex", type=int, default=1024)
ap.add_argument("--voxel", type=float, default=0.0)
a = ap.parse_args(sys.argv[1:])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a.src)
hi = next(o for o in bpy.context.scene.objects if o.type == "MESH")
dims = hi.dimensions
vox = a.voxel or max(dims) / 90.0

# low: copy -> voxel remesh -> decimate -> unwrap
lo = hi.copy(); lo.data = hi.data.copy(); lo.name = "Low"
bpy.context.scene.collection.objects.link(lo)
for m in list(lo.data.materials):
    pass
lo.data.materials.clear()
bpy.context.view_layer.objects.active = lo
r = lo.modifiers.new("Remesh", "REMESH"); r.mode = "VOXEL"; r.voxel_size = vox; r.adaptivity = 0.0
bpy.ops.object.modifier_apply(modifier="Remesh")
lo.data.calc_loop_triangles(); n = len(lo.data.loop_triangles)
d = lo.modifiers.new("Dec", "DECIMATE"); d.ratio = min(1.0, a.tris / max(n, 1)); d.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier="Dec")
lo.data.calc_loop_triangles(); print("low tris", len(lo.data.loop_triangles), "from remesh", n)
for p in lo.data.polygons:
    p.use_smooth = True
bpy.ops.object.select_all(action="DESELECT"); lo.select_set(True)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004)
bpy.ops.object.mode_set(mode="OBJECT")

# bake target image + material
img = bpy.data.images.new("Baked", a.tex, a.tex, alpha=False)
mat = bpy.data.materials.new("Baked"); mat.use_nodes = True
nt = mat.node_tree; bsdf = nt.nodes["Principled BSDF"]
tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = img
nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
lo.data.materials.append(mat)
nt.nodes.active = tn

sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 1
sc.render.bake.use_selected_to_active = True
sc.render.bake.cage_extrusion = vox * 2.5
sc.render.bake.max_ray_distance = vox * 6
sc.render.bake.margin = 6
bpy.ops.object.select_all(action="DESELECT")
hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active = lo
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"})
img.pack()
# export only the low mesh
bpy.ops.object.select_all(action="DESELECT"); lo.select_set(True)
bpy.data.objects.remove(hi, do_unlink=True)
bpy.ops.export_scene.gltf(filepath=a.out, use_selection=True, export_format="GLB")
print("baked", a.out)
