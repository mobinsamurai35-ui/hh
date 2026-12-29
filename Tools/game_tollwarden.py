"""Tollwarden for the game: a light mesh, baked detail and a skeleton.

  python Tools/game_tollwarden.py AWAKE.blend HOLLOW.blend OUT_FOLDER [texture size]

Writes Tollwarden.fbx (body, metal, heart, both faces, armature) with normal, colour and glow maps.
The sculpts are only read.
"""
import math
import os
import pathlib
import sys

import bpy
import numpy as np
from mathutils import Vector

# name: (parent, head, tail). Left is +X. Joints follow the sculpt's own limbs.
BONES = {
    "Root": (None, (0, 0, 0), (0, 0, .25)), "Hips": ("Root", (0, .06, 1.04), (0, .10, 1.22)),
    "Spine": ("Hips", (0, .16, 1.22), (0, .20, 1.60)), "Chest": ("Spine", (0, .20, 1.60), (0, .10, 2.06)),
    "Neck": ("Chest", (0, .06, 2.16), (0, -.04, 2.31)), "Head": ("Neck", (0, -.04, 2.31), (0, -.10, 2.62)),
    "Shoulder": ("Chest", (.16, .10, 2.12), (.66, .08, 2.08)), "UpperArm": ("Shoulder", (.74, .07, 2.02), (.935, .09, 1.50)),
    "Forearm": ("UpperArm", (.935, .09, 1.50), (1.00, -.10, 1.10)), "Hand": ("Forearm", (1.00, -.10, 1.10), (1.005, -.17, .86)),
    "Fingers": ("Hand", (1.005, -.17, .86), (.955, -.18, .66)), "Thumb": ("Hand", (.955, -.235, .97), (.878, -.335, .79)),
    "Thigh": ("Hips", (.23, .05, 1.04), (.35, -.03, .62)), "Shin": ("Thigh", (.35, -.03, .62), (.37, .05, .17)),
    "Foot": ("Shin", (.37, .05, .17), (.385, -.21, .07)), "Toes": ("Foot", (.385, -.21, .07), (.39, -.42, .05)),
}
PAIRED = ("Shoulder", "UpperArm", "Forearm", "Hand", "Fingers", "Thumb", "Thigh", "Shin", "Foot", "Toes")


def only(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def triangles(objects):
    return sum(sum(p.loop_total - 2 for p in o.data.polygons) for o in objects)


def slim(o, target):
    now = triangles([o])
    if now <= target:
        return
    m = o.modifiers.new("Slim", "DECIMATE")
    m.ratio = target / now
    only(o)
    bpy.ops.object.modifier_apply(modifier=m.name)


def joined(name, objects, target):
    copies = []
    for o in objects:
        c = o.copy()
        c.data = o.data.copy()
        bpy.context.collection.objects.link(c)
        copies.append(c)
    only(*copies)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(copies) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    slim(o, target)
    return o


def segment_distance(p, a, b):
    a, b = np.array(a), np.array(b)
    t = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * (b - a), axis=1)


def skeleton():
    data = bpy.data.armatures.new("Tollwarden Rig")
    rig = bpy.data.objects.new("Tollwarden Rig", data)
    bpy.context.collection.objects.link(rig)
    only(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (parent, head, tail) in BONES.items():
        for side in ((1, -1) if name in PAIRED else (0,)):
            tag = {1: "_L", -1: "_R", 0: ""}[side]
            b = data.edit_bones.new(name + tag)
            flip = -1 if side == -1 else 1
            b.head, b.tail = (head[0] * flip, *head[1:]), (tail[0] * flip, *tail[1:])
            if parent:
                b.parent = data.edit_bones[parent + (tag if parent in PAIRED else "")]
    bpy.ops.object.mode_set(mode="OBJECT")
    data.bones["Root"].use_deform = False
    return rig


# How far each bone's flesh reaches. Big bones must not lose their surface to thin neighbours.
GIRTH = {"Hips": .30, "Spine": .24, "Chest": .34, "Neck": .15, "Head": .19, "Shoulder": .20, "UpperArm": .16, "Forearm": .13, "Hand": .11,
         "Fingers": .10, "Thumb": .05, "Thigh": .19, "Shin": .13, "Foot": .11, "Toes": .09}


def skin(o, rig):
    """Weights from distance to each bone in units of its girth. Smooth by construction, four bones at most."""
    v = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", v)
    v = v.reshape(-1, 3)
    names, scores = [], []
    for b in rig.data.bones:
        if not b.use_deform:
            continue
        base = b.name.rsplit("_", 1)[0] if b.name[-2:] in ("_L", "_R") else b.name
        d = segment_distance(v, b.head_local, b.tail_local) / GIRTH[base]
        if b.name.endswith("_L"):
            d = d + np.clip(-v[:, 0] / .05, 0, 9)
        elif b.name.endswith("_R"):
            d = d + np.clip(v[:, 0] / .05, 0, 9)
        if base in ("Hand", "Fingers", "Thumb", "Forearm"):      # The hand hangs beside the thigh; they must not mix.
            d = d + np.clip((.70 - np.abs(v[:, 0])) / .05, 0, 9)
        if base in ("Thigh", "Shin", "Hips", "Foot", "Toes"):
            d = d + np.clip((np.abs(v[:, 0]) - .66) / .04, 0, 9)
        names.append(b.name)
        scores.append(np.maximum(d, .05) ** -5.0)
    w = np.stack(scores, 1)
    order = np.argsort(-w, 1)[:, :4]
    kept = np.zeros_like(w)
    np.put_along_axis(kept, order, np.take_along_axis(w, order, 1), 1)
    kept /= kept.sum(1, keepdims=True)
    # A few rounds of averaging with neighbours, so creases bend instead of breaking.
    e = np.empty(len(o.data.edges) * 2, np.int32)
    o.data.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    count = np.bincount(e.ravel(), minlength=len(v))[:, None]
    for _ in range(6):
        total = np.zeros_like(kept)
        np.add.at(total, e[:, 0], kept[e[:, 1]])
        np.add.at(total, e[:, 1], kept[e[:, 0]])
        kept = .5 * kept + .5 * total / np.maximum(count, 1)
    small = np.argsort(-kept, 1)[:, 4:]
    np.put_along_axis(kept, small, 0, 1)
    kept /= np.maximum(kept.sum(1, keepdims=True), 1e-9)
    for i, name in enumerate(names):
        group = o.vertex_groups.new(name=name)
        for k in np.nonzero(kept[:, i] > .002)[0]:
            group.add((int(k),), float(kept[k, i]), "REPLACE")
    hold(o, rig)
    return kept


def hold(o, rig):
    o.parent = rig
    o.modifiers.new("Rig", "ARMATURE").object = rig


def rigid(o, rig, weights):
    """Metal does not bend: each separate piece follows one bone."""
    for name in {w for w, _ in weights}:
        o.vertex_groups.new(name=name)
    for name, ids in weights:
        o.vertex_groups[name].add(ids, 1.0, "REPLACE")
    hold(o, rig)


def bake(low, high, out, size):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device, scene.cycles.samples = "CPU", 4
    mat = bpy.data.materials.new("Tollwarden Body")
    mat.use_nodes = True
    low.data.materials.clear()
    low.data.materials.append(mat)
    nodes = mat.node_tree.nodes
    for kind, label, space in (("NORMAL", "Normal", "Non-Color"), ("DIFFUSE", "BaseColor", "sRGB"), ("EMIT", "Glow", "sRGB"), ("ROUGHNESS", "Roughness", "Non-Color")):
        image = bpy.data.images.new("Tollwarden_" + label, size, size, alpha=False)
        image.colorspace_settings.name = space
        slot = nodes.new("ShaderNodeTexImage")
        slot.image = image
        nodes.active = slot
        only(low)
        high.select_set(True)
        bpy.context.view_layer.objects.active = low
        extra = {"pass_filter": {"COLOR"}} if kind == "DIFFUSE" else {}
        bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=.018, max_ray_distance=.05, margin=8, **extra)
        image.filepath_raw, image.file_format = str(out / f"Tollwarden_{label}.png"), "PNG"
        image.save()
        print("BAKED", label, flush=True)
    links, shader = mat.node_tree.links, nodes["Principled BSDF"]
    image = {n.image.name.split("_")[-1]: n for n in nodes if n.type == "TEX_IMAGE"}
    links.new(image["BaseColor"].outputs[0], shader.inputs["Base Color"])
    links.new(image["Roughness"].outputs[0], shader.inputs["Roughness"])
    links.new(image["Glow"].outputs[0], shader.inputs["Emission Color"])
    shader.inputs["Emission Strength"].default_value = 1
    bend = nodes.new("ShaderNodeNormalMap")
    links.new(image["Normal"].outputs[0], bend.inputs["Color"])
    links.new(bend.outputs[0], shader.inputs["Normal"])


def pose(rig, out):
    """A swing and a step, only to see that joints bend cleanly. Undone before the export."""
    from look import portrait
    turns = {"Spine": (0, 14, 0), "Chest": (6, 16, 0), "Head": (0, -22, 0), "UpperArm_R": (-62, 0, 24), "Forearm_R": (-58, 0, 0), "UpperArm_L": (34, 0, 10), "Forearm_L": (-36, 0, 0),
             "Fingers_L": (0, 0, -30), "Fingers_R": (0, 0, 45), "Thigh_L": (-36, 0, 0), "Shin_L": (44, 0, 0), "Thigh_R": (22, 0, 0), "Shin_R": (18, 0, 0)}
    for name, turn in turns.items():
        b = rig.pose.bones[name]
        b.rotation_mode = "XYZ"
        b.rotation_euler = [math.radians(a) for a in turn]
    for o in bpy.data.objects:
        if o.name.startswith("Hollow_Eye"):
            o.hide_render = True
    portrait(str(out / "pose_test.png"), (0, 0, 1.32), 6.9, 26, (800, 900), samples=24)
    for b in rig.pose.bones:
        b.rotation_euler = (0, 0, 0)
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA") or o.name == "Studio":
            bpy.data.objects.remove(o, do_unlink=True)


def plain(name, color, metallic, roughness, glow=None, power=1.0, image=None):
    """Materials an engine can read: constants or one picture. The game's setup menu finds them by these names."""
    mat = bpy.data.materials.new("Tollwarden " + name)
    mat.use_nodes = True
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Metallic"].default_value, shader.inputs["Roughness"].default_value = metallic, roughness
    if glow:
        shader.inputs["Emission Color"].default_value, shader.inputs["Emission Strength"].default_value = (*glow, 1), power
    if image:
        slot = mat.node_tree.nodes.new("ShaderNodeTexImage")
        slot.image = image
        mat.node_tree.links.new(slot.outputs[0], shader.inputs["Emission Color"])
    return mat


def wear(o, mat):
    o.data.materials.clear()
    o.data.materials.append(mat)
    o.data.polygons.foreach_set("material_index", np.zeros(len(o.data.polygons), np.int32))


def iris_picture(out, size=512):
    """The living eye painted flat, looking straight on. Same colours as the sculpt's shader."""
    a = (np.arange(size) + .5) / size * 2 - 1
    x, z = np.meshgrid(a, a)
    d, w = np.hypot(x, z), np.arctan2(z, x)
    stops = [(.0, (0, 0, 0)), (.165, (0, 0, 0)), (.188, (1, .56, .16)), (.28, (1, .31, .045)), (.41, (.50, .085, .008)), (.48, (.06, .008, .001)), (.52, (0, 0, 0))]
    rgb = np.stack([np.interp(d, [q[0] for q in stops], [q[1][c] for q in stops]) for c in range(3)], -1)
    fibre = .68 + .32 * np.clip(np.sin(w * 47 + 3 * np.sin(w * 11)) * .6 + np.sin(w * 83 + d * 9) * .5, -1, 1)
    rgb *= (fibre * np.clip(.80 - z * .9, .25, 1.4))[..., None]
    rgb = np.clip(rgb, 0, 1) ** (1 / 2.2)
    image = bpy.data.images.new("Tollwarden_Iris", size, size, alpha=False)
    image.pixels.foreach_set(np.dstack([rgb, np.ones((size, size))]).astype(np.float32).ravel())
    image.filepath_raw, image.file_format = str(out / "Tollwarden_Iris.png"), "PNG"
    image.save()
    return image


def face_uv(o, radius=.0300):
    """Flat projection from the front. The back of the ball reads the picture's black corner."""
    layer = o.data.uv_layers.active or o.data.uv_layers.new()
    for loop in o.data.loops:
        q = o.data.vertices[loop.vertex_index].co
        layer.data[loop.index].uv = (q.x / radius / 2 + .5, q.z / radius / 2 + .5) if q.y < .002 else (.01, .01)


def main():
    awake, hollow, out = (pathlib.Path(a) for a in sys.argv[1:4])
    size = int(sys.argv[4]) if len(sys.argv) > 4 else 2048
    out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(awake))
    with bpy.data.libraries.load(str(hollow)) as (source, target):
        target.objects = [n for n in source.objects if n.startswith("Eye ") and n != "Eye Light"]
    pale = [o for o in target.objects]
    for o in pale:
        bpy.context.collection.objects.link(o)
    old = [o for o in bpy.data.objects if o.type == "MESH"]
    high = bpy.data.objects["Body"]

    body = joined("Body_Game", [high], 60000)
    only(body)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.003)
    bpy.ops.object.mode_set(mode="OBJECT")
    print("UNWRAPPED", triangles([body]), flush=True)
    if "--reuse" not in sys.argv:
        bake(body, high, out, size)

    rig = skeleton()
    kept = skin(body, rig)
    pieces = [body]
    groups = {"Cage": (("Rib", "Strap", "Rivet", "Strand"), 16000, "Spine"), "Shackle_L": (("Shackle 1", "Lug 1"), 1800, "Forearm_L"),
              "Shackle_R": (("Shackle -1", "Lug -1"), 1800, "Forearm_R"), "Belt": (("Link",), 9000, "Hips"),
              "Nails_L": (("Nail 1",), 500, "Toes_L"), "Nails_R": (("Nail -1",), 500, "Toes_R"), "Heart": (("Heart",), 3500, "Spine"),
              "Awake_Lids": (("Lid",), 5000, "Head")}
    for name, (starts, budget, bone) in groups.items():
        found = [o for o in old if o.name.startswith(starts)]
        o = joined(name, found, budget)
        rigid(o, rig, [(bone, list(range(len(o.data.vertices))))])
        pieces.append(o)
    # Eyes stay separate objects on the head bone, so the game can turn them.
    for source_eyes, label in (([o for o in old if o.name in ("Eye 1", "Eye -1") and o not in pale], "Awake_Eye"), (pale, "Hollow_Eye")):
        for o in source_eyes:
            side = "L" if o.matrix_world.translation.x > 0 else "R"
            c = o.copy()
            c.data = o.data.copy()
            c.name = c.data.name = f"{label}_{side}"
            bpy.context.collection.objects.link(c)
            slim(c, 1200)
            world = o.matrix_world.copy()
            c.parent, c.parent_type, c.parent_bone = rig, "BONE", "Head"
            c.matrix_world = world
            pieces.append(c)
    labels = [o.name.split(".")[0] for o in pieces]
    for o in old:
        bpy.data.objects.remove(o, do_unlink=True)
    for o, label in zip(pieces, labels):   # The sculpt had some of these names until now.
        o.name = o.data.name = label
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA") or o.name == "Studio":
            bpy.data.objects.remove(o, do_unlink=True)

    iron = plain("Iron", (.050, .034, .022), .95, .42)
    skins = {"Cage": iron, "Shackle_L": iron, "Shackle_R": iron, "Belt": iron, "Nails_L": iron, "Nails_R": iron,
             "Heart": plain("Heart", (.06, .025, .012), 0, .6, (1, .30, .05), 3), "Awake_Lids": plain("Lids", (.013, .011, .012), 0, .46),
             "Hollow_Eye": plain("Hollow Eye", (.02, .01, .005), 0, .5, (1, .42, .09), 3.2),
             "Awake_Eye": plain("Living Eye", (.030, .021, .018), 0, .08, (0, 0, 0), 2.6, iris_picture(out))}
    for o in pieces[1:]:
        wear(o, skins[o.name if o.name in skins else o.name[:-2]])
        if o.name.startswith("Awake_Eye"):
            face_uv(o)

    count = triangles(pieces)
    v = np.empty(len(body.data.vertices) * 3)
    body.data.vertices.foreach_get("co", v)
    print("GAME TRIANGLES", count, "BODY", triangles([body]), "BONES", len(rig.data.bones), flush=True)
    print("WEIGHTS max bones", int((kept > .002).sum(1).max()), "unweighted", int((kept.sum(1) < .99).sum()), "lowest point", round(float(v[2::3].min()), 4), flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out / "tollwarden_game_v01.blend"))
    if "--pose" in sys.argv:
        pose(rig, out)
    only(rig, *pieces)
    bpy.ops.export_scene.fbx(filepath=str(out / "Tollwarden.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             bake_anim=False, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", path_mode="STRIP", mesh_smooth_type="FACE")
    print("EXPORTED", flush=True)


if __name__ == "__main__":
    main()
    sys.stdout.flush()
    os._exit(0)
