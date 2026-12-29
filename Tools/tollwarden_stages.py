"""Tollwarden's two faces: hollow while it barely trusts the hero, awake once it does.

  python Tools/tollwarden_stages.py SCULPT.blend OUT_FOLDER     never changes the input file
"""
import math
import os
import pathlib
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from look import portrait  # noqa: E402
from sculpt_kit import Clay, ball, limb, relax  # noqa: E402
from sculpt_tollwarden import new_object, nodes_of, ramp  # noqa: E402

EYE = Vector((.063, -.2665, 2.4640))   # Mirrored on X.
RADIUS = .0300


def living_eye():
    """A wet dark ball. The iris is an ember seen through amber, brightest at the bottom, around a real pupil."""
    mat, nodes, links, shader = nodes_of("Toll Living Eye")
    coords = nodes.new("ShaderNodeTexCoord").outputs["Object"]
    split = nodes.new("ShaderNodeSeparateXYZ")
    links.new(coords, split.inputs[0])

    def m(op, a, b=0.0):
        n = nodes.new("ShaderNodeMath")
        n.operation = op
        for k, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                n.inputs[k].default_value = v
            else:
                links.new(v, n.inputs[k])
        return n.outputs[0]
    x, y, z = split.outputs
    off = m("SQRT", m("ADD", m("MULTIPLY", x, x), m("MULTIPLY", z, z)))   # Distance from the line of sight.
    r = m("DIVIDE", off, RADIUS)
    front = m("LESS_THAN", y, 0.0)
    fibres = nodes.new("ShaderNodeTexNoise")
    fibres.inputs["Scale"].default_value, fibres.inputs["Detail"].default_value = 9, 5
    angle = nodes.new("ShaderNodeCombineXYZ")
    links.new(m("ARCTAN2", z, x), angle.inputs[0])
    links.new(m("MULTIPLY", r, .6), angle.inputs[1])
    links.new(angle.outputs[0], fibres.inputs["Vector"])
    ring = ramp(nodes, links, r, [(.0, (0, 0, 0)), (.165, (0, 0, 0)), (.188, (1, .56, .16)), (.28, (1, .31, .045)), (.41, (.50, .085, .008)), (.48, (.06, .008, .001)), (.52, (.004, .001, .0005))])
    streak = ramp(nodes, links, fibres.outputs["Fac"], [(.32, (.28,) * 3), (.62, (1,) * 3)])
    low = m("ADD", .75, m("MULTIPLY", z, -.9 / RADIUS))
    glow = nodes.new("ShaderNodeMix")
    glow.data_type, glow.blend_type = "RGBA", "MULTIPLY"
    glow.inputs["Factor"].default_value = 1
    links.new(ring, glow.inputs["A"])
    links.new(streak, glow.inputs["B"])
    links.new(glow.outputs["Result"], shader.inputs["Emission Color"])
    links.new(m("MULTIPLY", front, m("MULTIPLY", 2.3, m("MAXIMUM", low, .22))), shader.inputs["Emission Strength"])
    shader.inputs["Base Color"].default_value = (.030, .021, .018, 1)
    shader.inputs["Roughness"].default_value = .22
    shader.inputs["Coat Weight"].default_value, shader.inputs["Coat Roughness"].default_value = 1, .015
    shader.inputs["Coat IOR"].default_value = 2.7   # The wet film that catches the light.
    return mat


def hollow_eye():
    mat, nodes, links, shader = nodes_of("Toll Hollow Eye")
    shader.inputs["Base Color"].default_value = (.02, .01, .005, 1)
    shader.inputs["Emission Color"].default_value = (1, .42, .09, 1)
    shader.inputs["Emission Strength"].default_value = 3.2
    return mat


def lids(side, awake):
    """Thin lids wrapped over the ball. The inner corner sits higher, which is what makes the gaze gentle."""
    c = np.array((EYE.x * side, EYE.y, EYE.z))
    span = .060
    clay = Clay(c - span, c + span, .00125)
    clay.add(ball(c + (0, .002, 0), (RADIUS * 1.07,) * 3), .004)
    clay.add(ball(c + (0, .010, .001), (RADIUS * 1.62, RADIUS * 1.02, RADIUS * 1.42)), .010)   # Runs out under the skin, so there is no rim.
    up, down = (.0118, -.0088) if awake else (.0060, -.0060)
    n = 9
    for k in range(n):   # The opening: an almond, laid along the ball.
        t = k / (n - 1) * 2 - 1
        x = t * .0245
        top = up * (1 - abs(t) ** 2.2) + .0028 * (-t)
        low = down * (1 - abs(t) ** 2.0) + .0014 * (-t)
        mid, half = (top + low) / 2, max((top - low) / 2, .0012)
        clay.cut(ball(c + (side * x, -.030, mid), (.0052, .030, half)), .0022)
    # A soft fold over the upper lid and a pouch under the lower one: age and tiredness.
    a, b = c + (-side * .027, -.0165, .0165), c + (side * .029, -.0085, .0110)
    mid = c + (0, -.0215, .0225 if awake else .0165)
    for p, q in ((a, mid), (mid, b)):
        clay.add(limb(p, q, .0050, .0044), .012)
    clay.add(limb(c + (-side * .018, -.0190, -.0200), c + (side * .020, -.0140, -.0205), .0042, .0036), .014)
    v, t = clay.mesh()
    v = relax(v, t, 2)
    keep = v[t].mean(1)
    inside = np.linalg.norm(keep - c, axis=1) < RADIUS * .985   # Nobody sees the back of the lid.
    return v, t[~inside]


def dress(awake):
    for name in [o.name for o in bpy.data.objects if o.name.startswith(("Sphere", "Eye ", "Lid "))]:
        bpy.data.objects.remove(bpy.data.objects[name], do_unlink=True)
    hide = bpy.data.materials["Toll Hide"]
    if not awake:
        for s in (1, -1):
            bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=.0185, location=(s * .062, -.284, 2.464), scale=(1.2, .8, .62), rotation=(0, math.radians(s * 14), 0))
            bpy.context.object.name = f"Eye {s}"
            bpy.context.object.data.materials.append(bpy.data.materials.get("Toll Hollow Eye") or hollow_eye())
            bpy.ops.object.shade_smooth()
        return
    wet = bpy.data.materials.get("Toll Living Eye") or living_eye()
    for s in (1, -1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=96, ring_count=48, radius=RADIUS, location=(EYE.x * s, EYE.y, EYE.z))
        eye = bpy.context.object
        eye.name = f"Eye {s}"
        eye.data.materials.append(wet)
        bpy.ops.object.shade_smooth()
        look = Vector((.42, -1.0, .02)) if s else None   # Both eyes on the same point, near the viewer.
        eye.rotation_euler = (look.normalized()).to_track_quat("-Y", "Z").to_euler()
        v, f = lids(s, True)
        lid = new_object(f"Lid {s}", v, f, hide)
        tone = lid.data.attributes.new("tone", "FLOAT", "POINT")
        tone.data.foreach_set("value", np.full(len(v), .5, np.float32))


def heart(strength, skin):
    ember = bpy.data.materials["Toll Ember"].node_tree.nodes["Principled BSDF"]
    ember.inputs["Emission Strength"].default_value = strength
    bpy.data.materials["Toll Hide"].node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = skin


if __name__ == "__main__":
    source, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(source))
    quick = "--quick" in sys.argv
    spark = bpy.data.lights.new("Eye Light", "AREA")   # A small window for the wet film to reflect.
    spark.energy, spark.size, spark.color = 4.0, .22, (1, .93, .82)
    lamp = bpy.data.objects.new("Eye Light", spark)
    lamp.location = (.18, -1.5, 2.86)
    lamp.rotation_euler = (EYE - lamp.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(lamp)
    for name, awake, glow, skin in (("awake", True, 7, 5.5), ("hollow", False, 3.0, 2.2)):
        if quick and not awake:
            continue
        dress(awake)
        heart(glow, skin)
        bpy.ops.wm.save_as_mainfile(filepath=str(out / f"tollwarden_v07_{name}.blend"), copy=True)
        portrait(str(out / f"face_{name}.png"), (0, -.16, 2.41), 1.45, 27, (800, 760), samples=48 if not quick else 24, height=.0)
        if not quick:
            portrait(str(out / f"body_{name}.png"), (0, 0, 1.32), 6.6, 26, (800, 1000))
    sys.stdout.flush()
    os._exit(0)   # bpy as a module can hang while shutting down.
