import os
import time

import bpy

SRC = r"E:\BEN10 GAME\My project\Assets\Art\ThirdParty\PolyHaven\Models\jacaranda_tree\jacaranda_tree_1k.fbx"
DST = r"E:\BEN10 GAME\My project\Assets\Art\Generated\Models\jacaranda_tree_decimated.fbx"
os.makedirs(os.path.dirname(DST), exist_ok=True)

t0 = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
before = sum(len(o.data.polygons) for o in meshes)
print("[DECIMATE] meshes=%d polys_before=%d" % (len(meshes), before))
for o in meshes:
    mod = o.modifiers.new(name="Decimate", type="DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = 0.12
    mod.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.modifier_apply(modifier=mod.name)
after = sum(len(o.data.polygons) for o in bpy.context.scene.objects if o.type == "MESH")
print("[DECIMATE] polys_after=%d elapsed=%.1fs" % (after, time.time() - t0))
bpy.ops.export_scene.fbx(filepath=DST, use_selection=False, embed_textures=False)
print("[DECIMATE] exported %s (%.1f MB)" % (DST, os.path.getsize(DST) / 1048576))
