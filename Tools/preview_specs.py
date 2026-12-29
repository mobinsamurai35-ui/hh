"""Grey maquettes straight from the part files, to judge proportions before any real modelling.

  blender --background --factory-startup --python Tools/preview_specs.py -- OUT_FOLDER [names...]

Hide and cloth-suit parts are fused into one smooth clay body. Plates stay separate with a small bevel.
This is stage 1 (grey) only: no final materials, no sculpted detail. Parts marked accent keep their colour.
"""
import math
import pathlib
import sys

import bpy
from mathutils import Matrix, Vector

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import spec_shapes as shapes  # noqa: E402

GREY = {"skin": 0.42, "cloth": 0.52, "body": 0.40, "wall": 0.40, "trim": 0.60, "glass": 0.07, "band": 0.2}


def material(name, spec):
    key = f"{spec['name']} {name}"
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    mat = bpy.data.materials.new(key)
    mat.use_nodes = True
    shader = mat.node_tree.nodes["Principled BSDF"]
    value = GREY.get(name, 0.17)
    color = (value, value * 0.98, value * 0.95, 1)
    if name == "accent":
        code = spec["palette"]["accent"][1:7]
        color = tuple((int(code[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4)) + (1,)
        shader.inputs["Emission Color"].default_value = color
        shader.inputs["Emission Strength"].default_value = 0.7
    shader.inputs["Base Color"].default_value = color
    shader.inputs["Roughness"].default_value = 0.25 if name == "glass" else 0.62
    mat.diffuse_color = color
    return mat


def build(part, spec):
    kind = part["shape"]
    ops = bpy.ops.mesh
    if kind == "limb":
        a, b = Vector(part["from"]), Vector(part["to"])
        r0, r1 = part["r"]
        ops.primitive_cone_add(vertices=24, radius1=r0, radius2=r1, depth=(b - a).length, end_fill_type="NOTHING")
        shell = bpy.context.object
        shell.matrix_world = Matrix.Translation((a + b) / 2) @ (b - a).to_track_quat("Z", "Y").to_matrix().to_4x4()
        for point, radius in ((a, r0), (b, r1)):
            ops.primitive_uv_sphere_add(segments=24, ring_count=12, radius=radius, location=point)
            bpy.context.object.select_set(True)
            shell.select_set(True)
            bpy.context.view_layer.objects.active = shell
            bpy.ops.object.join()
        item = shell
    else:
        size = part["size"]
        if kind == "box":
            ops.primitive_cube_add(size=1)
            scale = size
        elif kind == "ball":
            ops.primitive_uv_sphere_add(segments=40, ring_count=20, radius=1)
            scale = size
        elif kind == "cylinder":
            ops.primitive_cylinder_add(vertices=48, radius=0.5, depth=1)
            scale = (size[0], size[0], size[1])
        else:
            ops.primitive_torus_add(major_segments=64, minor_segments=14, major_radius=size[0], minor_radius=size[1])
            scale = (1, 1, 1)
        item = bpy.context.object
        axis = part.get("axis", "z")
        lie = Matrix.Rotation(math.pi / 2, 4, "Y") if axis == "x" else Matrix.Rotation(math.pi / 2, 4, "X") if axis == "y" else Matrix()
        squash = Matrix.Diagonal((*part.get("squash", (1, 1, 1)), 1))
        turn = Matrix(shapes.rotation(part.get("rot", [0, 0, 0]))).to_4x4()
        item.matrix_world = Matrix.Translation(part["at"]) @ turn @ squash @ lie @ Matrix.Diagonal((*scale, 1))
    bpy.ops.object.select_all(action="DESELECT")
    item.select_set(True)
    bpy.context.view_layer.objects.active = item
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    item.name = part["name"]
    item.data.materials.clear()
    item.data.materials.append(material(part["material"], spec))
    bpy.ops.object.shade_smooth()
    if kind in ("box", "cylinder"):
        edge = item.modifiers.new("Bevel", "BEVEL")
        edge.width = min(part["size"]) * (0.12 if kind == "box" else 0.06)
        edge.segments = 2
        edge.limit_method = "ANGLE"
        item.modifiers.new("Normals", "WEIGHTED_NORMAL")
    return item


def fuse(items, voxel):
    """Clay: parts become one watertight skin, then the seams are relaxed."""
    bpy.ops.object.select_all(action="DESELECT")
    for item in items:
        item.select_set(True)
    bpy.context.view_layer.objects.active = items[0]
    if len(items) > 1:
        bpy.ops.object.join()
    body = bpy.context.object
    remesh = body.modifiers.new("Remesh", "REMESH")
    remesh.mode, remesh.voxel_size, remesh.use_smooth_shade = "VOXEL", voxel, True
    relax = body.modifiers.new("Relax", "CORRECTIVE_SMOOTH")
    relax.iterations, relax.use_only_smooth, relax.factor = 14, True, 0.5
    return body


def make(spec, offset=0.0):
    before = set(bpy.data.objects)
    items = [(p, build(p, spec)) for p in spec["parts"]]
    clay = [o for p, o in items if p["material"] == "skin"]
    if clay:
        fuse(clay, max(0.011, spec.get("height", 2) * 0.0062))
    for item in set(bpy.data.objects) - before:
        item.location.x += offset


def stage(width, height, target, distance, yaw, lens=55, pixels=(1280, 720)):
    scene = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=max(400 * width, 60), location=(0, 0, 0))
    floor = bpy.data.materials.new("Floor")
    floor.use_nodes = True
    floor.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.055, 0.06, 0.085, 1)
    bpy.context.object.data.materials.append(floor)
    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.05, 0.06, 0.11, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    scene.world = world
    span = max(width, height)
    for place, energy, size, color in (((-0.8, -1.3, 1.5), 95, 0.7, (1, 0.8, 0.6)), ((1.3, -0.5, 0.9), 26, 0.9, (0.6, 0.72, 1)),
                                       ((0.5, 1.2, 1.4), 120, 0.6, (0.62, 0.75, 1))):
        light = bpy.data.lights.new("Key", "AREA")
        light.energy, light.size, light.color = energy * span * span, size * span, color
        lamp = bpy.data.objects.new("Key", light)
        lamp.location = Vector(place) * span + Vector((0, 0, target[2]))
        lamp.rotation_euler = (Vector(target) - lamp.location).to_track_quat("-Z", "Y").to_euler()
        bpy.context.collection.objects.link(lamp)
    camera = bpy.data.objects.new("Camera", bpy.data.cameras.new("Camera"))
    camera.data.lens = lens
    camera.data.clip_start = span * 0.01
    a = math.radians(yaw)
    camera.location = Vector(target) + Vector((math.sin(a), -math.cos(a), 0.14)) * distance
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.view_settings.view_transform = "AgX"
    scene.render.resolution_x, scene.render.resolution_y = pixels


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    out = pathlib.Path(arguments[0])
    out.mkdir(parents=True, exist_ok=True)
    names = arguments[1:] or [p.name[:-11] for p in sorted((HERE / "assets_specs").glob("*_parts.json"))]
    for name in names:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        # Names joined with + stand side by side in one picture.
        specs = [shapes.load(HERE / "assets_specs" / f"{n}_parts.json") for n in name.split("+")]
        boxes = []
        for spec in specs:
            low, high = zip(*(shapes.bounds(p) for p in spec["parts"]))
            boxes.append((min(l[0] for l in low), max(h[0] for h in high), max(h[2] for h in high), max(h[1] for h in high) - min(l[1] for l in low)))
        gap = 0.35 if len(specs) > 1 else 0
        total = sum(b[1] - b[0] for b in boxes) + gap * (len(boxes) - 1)
        cursor = -total / 2
        for spec, box in zip(specs, boxes):
            make(spec, cursor - box[0])
            cursor += box[1] - box[0] + gap
        tall = max(b[2] for b in boxes)
        deep = max(b[3] for b in boxes)
        yaw = 24 if len(specs) > 1 else 34
        reach = max(total * 0.92 + deep * 0.5, tall * 1.75) * 1.72
        stage(total, tall, (0, 0, tall * 0.47), reach, yaw if len(specs) == 1 else 12)
        bpy.context.scene.render.filepath = str(out / f"{name.replace('+', '_')}_grey.png")
        bpy.ops.render.render(write_still=True)
        print("RENDERED", name)


main()
