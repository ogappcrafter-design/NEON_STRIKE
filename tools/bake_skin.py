# Rebuilds a hero model whose texture layout is too fragmented to simplify (the FBX + webp exports): the simplified mesh gets
# a fresh UV layout, then colour and fine surface detail are baked onto it from the full-resolution original.
# python3 tools/bake_skin.py original.glb simplified.ply out.obj     (needs pip install bpy; writes out.jpg + out_normal.jpg)
import bpy, sys, os, math
hi_path, lo_path, out = sys.argv[1:4]; base = os.path.splitext(out)[0]; S = 2048
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=hi_path); hi = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
bpy.ops.object.select_all(action='DESELECT'); hi.select_set(True); bpy.context.view_layer.objects.active = hi
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM'); bpy.ops.object.transform_apply()
bpy.ops.wm.ply_import(filepath=lo_path, forward_axis='NEGATIVE_Z', up_axis='Y'); lo = bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(); bpy.ops.object.shade_smooth()
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.002, area_weight=0.6); bpy.ops.object.mode_set(mode='OBJECT')
nt = hi.active_material.node_tree; tex = next(n for n in nt.nodes if n.type == 'TEX_IMAGE' and any(l.to_socket.name == 'Base Color' for l in n.outputs[0].links))
em = nt.nodes.new('ShaderNodeEmission'); nt.links.new(tex.outputs[0], em.inputs[0])
mo = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'); nt.links.new(em.outputs[0], mo.inputs['Surface'])
m = bpy.data.materials.new('lo'); m.use_nodes = True; lo.data.materials.clear(); lo.data.materials.append(m)
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.use_denoising = False
bk = sc.render.bake; bk.use_selected_to_active = True; bk.cage_extrusion = 0.006; bk.max_ray_distance = 0.02; bk.margin = 12
bpy.ops.object.select_all(action='DESELECT'); hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active = lo
for kind, suffix in (('EMIT', ''), ('NORMAL', '_normal')):
    img = bpy.data.images.new(kind, S, S); img.colorspace_settings.name = 'sRGB' if kind == 'EMIT' else 'Non-Color'
    n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img; m.node_tree.nodes.active = n
    bpy.ops.object.bake(type=kind); img.filepath_raw = base + suffix + '.png'; img.file_format = 'PNG'; img.save()
bpy.ops.object.select_all(action='DESELECT'); lo.select_set(True)
bpy.ops.wm.obj_export(filepath=out, export_selected_objects=True, forward_axis='NEGATIVE_Z', up_axis='Y', export_materials=False, export_triangulated_mesh=True)
from PIL import Image
for s in ('', '_normal'):
    Image.open(base + s + '.png').convert('RGB').save(base + s + '.jpg', quality=92); os.remove(base + s + '.png')
name = os.path.basename(base); t = open(out).read().replace('\no ', f'\nmtllib {name}.mtl\no ', 1); open(out, 'w').write(t.replace('\ns ', '\nusemtl material_0\ns ', 1))
open(base + '.mtl', 'w').write(f'newmtl material_0\nKd 1 1 1\nmap_Kd {name}.jpg\n'); print('baked', out)
