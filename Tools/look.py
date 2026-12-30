"""Studio lighting shared by the previews."""
import math

import bpy
from mathutils import Vector


def portrait(path, target, distance, yaw, pixels, lens=70, samples=40, span=2.6, floor=(.035, .038, .055), key=1.0, height=.10, mood=None):
    """mood: four light colours (key, side, back, back) and how strong they are."""
    scene = bpy.context.scene
    if "Studio" not in bpy.data.objects:
        n = 48   # A curved backdrop, so there is no horizon line.
        r = span * 2
        prof = [(-span * 5, 0)] + [(span * 2.2 + r * math.sin(a), r - r * math.cos(a)) for a in [i / 14 * math.pi / 2 for i in range(15)]] + [(span * 2.2 + r, span * 7)]
        verts = [(x, y, z) for x in (-span * 12, span * 12) for y, z in prof]
        faces = [(i, i + 1, i + 1 + len(prof), i + len(prof)) for i in range(len(prof) - 1)]
        mesh = bpy.data.meshes.new("Studio")
        mesh.from_pydata(verts, [], faces)
        mesh.polygons.foreach_set("use_smooth", [True] * len(faces))
        mat = bpy.data.materials.new("Studio")
        mat.use_nodes = True
        mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*floor, 1)
        mat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .55
        mesh.materials.append(mat)
        bpy.context.collection.objects.link(bpy.data.objects.new("Studio", mesh))
        world = bpy.data.worlds.new("World")
        world.use_nodes = True
        world.node_tree.nodes["Background"].inputs[0].default_value = (.10, .13, .22, 1)
        world.node_tree.nodes["Background"].inputs[1].default_value = .35
        scene.world = world
        for spot, power, size, color in (((-1.0, -1.35, 1.35), 62 * key, .55, (1, .82, .62)), ((1.5, -.7, .5), 12 * key, 1.0, (.55, .70, 1)),
                                         ((1.0, 1.15, 1.25), 120 * key, .5, (.55, .72, 1)), ((-1.2, 1.1, .8), 58 * key, .4, (1, .62, .36))):
            if mood:
                color, power = mood[len([o for o in bpy.data.objects if o.name.startswith("Light")])], power * mood[4]
            light = bpy.data.lights.new("Light", "AREA")
            light.energy, light.size, light.color = power * span * span, size * span, color
            lamp = bpy.data.objects.new("Light", light)
            lamp.location = Vector(spot) * span * 1.15 + Vector((0, 0, target[2]))
            lamp.rotation_euler = (Vector(target) - lamp.location).to_track_quat("-Z", "Y").to_euler()
            bpy.context.collection.objects.link(lamp)
    camera = bpy.data.objects.get("Eye")
    if camera is None:
        camera = bpy.data.objects.new("Eye", bpy.data.cameras.new("Eye"))
        bpy.context.collection.objects.link(camera)
    camera.data.lens, camera.data.clip_start = lens, span * .01
    a = math.radians(yaw)
    camera.location = Vector(target) + Vector((math.sin(a), -math.cos(a), height)) * distance
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.device, scene.cycles.samples, scene.cycles.use_denoising, scene.cycles.max_bounces = "CPU", samples, True, 5
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.render.resolution_x, scene.render.resolution_y = pixels
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED", path)
