"""Game bodies for the browser preview: python export_web.py MOVES.blend OUT.glb [picture size]"""
import os
import sys

import bpy

source, out = sys.argv[1:3]
size = int(sys.argv[3]) if len(sys.argv) > 3 else 1024
bpy.ops.wm.open_mainfile(filepath=source)
for i in bpy.data.images:
    if i.size[0] > size:
        i.scale(size, size)
        i.pack()
for a in bpy.data.actions:
    a.use_fake_user = True
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
bpy.ops.object.select_all(action="SELECT")
bpy.context.view_layer.objects.active = rig
bpy.context.scene.render.fps = 60
bpy.ops.export_scene.gltf(filepath=out, export_format="GLB", use_selection=True, export_animation_mode="ACTIONS", export_force_sampling=True, export_frame_step=1, export_optimize_animation_size=True,
                          export_image_format="JPEG" if "kian" not in source else "AUTO", export_jpeg_quality=88, export_yup=True, export_apply=False, export_def_bones=False, export_materials="EXPORT")
print("WROTE", out, os.path.getsize(out))
sys.stdout.flush()
os._exit(0)
