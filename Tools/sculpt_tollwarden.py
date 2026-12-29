"""Tollwarden, stage 2: smooth sculpt, dense mesh, PBR look.

  python Tools/sculpt_tollwarden.py OUT_FOLDER [voxel]     needs bpy, numpy, scipy, scikit-image
"""
import math
import os
import pathlib
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from sculpt_kit import Clay, ball, cracks, fbm, lathe, limb, normals, relax, rounded, tube  # noqa: E402


def sculpt(voxel):
    c = Clay((-1.32, -0.62, -0.02), (1.32, 0.62, 2.68), voxel)
    # Legs: short, planted, built to carry a bell.
    c.both(lambda s: limb((s * .23, .05, 1.06), (s * .35, -.03, .62), .205, .135), .06)
    c.both(lambda s: limb((s * .35, -.03, .62), (s * .37, .05, .17), .125, .085), .05)
    c.both(lambda s: ball((s * .30, -.10, .84), (.115, .10, .21), (0, s * 14, 0)), .05)      # quad
    c.both(lambda s: ball((s * .41, -.01, .84), (.085, .12, .20), (0, s * 12, 0)), .05)      # outer thigh
    c.both(lambda s: ball((s * .29, .15, .84), (.11, .09, .20), (0, s * 12, 0)), .05)        # hamstring
    c.both(lambda s: ball((s * .345, .125, .43), (.075, .085, .155)), .045)                  # calf, inner
    c.both(lambda s: ball((s * .415, .115, .45), (.065, .08, .145)), .045)                   # calf, outer
    c.both(lambda s: ball((s * .355, -.145, .625), (.075, .05, .085)), .035)                 # kneecap
    c.both(lambda s: limb((s * .365, -.10, .52), (s * .375, -.035, .20), .038, .03), .04)    # shin bone
    c.both(lambda s: limb((s * .37, .12, .085), (s * .39, -.17, .085), .098, .098), .06)     # foot
    c.both(lambda s: ball((s * .375, -.02, .16), (.10, .15, .09)), .06)                      # instep
    for i, x in enumerate((.305, .395, .478)):
        c.both(lambda s: limb((s * x, -.22, .072), (s * (x + (i - 1) * .018), -.355, .055), .058, .05), .022)
        c.both(lambda s: ball((s * (x + (i - 1) * .02), -.392, .067), (.03, .028, .026)), .010)
    # Pelvis and belly wall under the open ribs.
    c.add(ball((0, .05, 1.06), (.37, .25, .17)), .07)
    c.add(ball((0, -.05, 1.12), (.25, .16, .10)), .06)
    c.both(lambda s: ball((s * .21, .20, 1.02), (.16, .15, .16)), .06)
    # Two pillars of muscle and a spine carry the yoke; the middle stays open for the bell.
    c.both(lambda s: limb((s * .24, .19, 1.12), (s * .34, .20, 1.58), .095, .085), .07)
    c.both(lambda s: limb((s * .34, .20, 1.58), (s * .46, .15, 1.98), .085, .15), .08)
    c.both(lambda s: limb((s * .13, .27, 1.15), (s * .16, .29, 1.98), .07, .10), .05)
    for i in range(9):
        z = 1.16 + i * .102
        c.add(ball((0, .33 + .035 * math.sin(i / 8 * math.pi), z), (.062, .075, .045)), .03)
        c.add(limb((0, .36, z), (0, .435 + .03 * math.sin(i / 8 * math.pi), z - .03), .026, .012), .018)
    # Chest yoke, pectorals hanging over the cavity, and the slope of the neck.
    c.add(ball((0, .10, 2.05), (.60, .27, .165)), .09)
    c.both(lambda s: ball((s * .235, -.085, 2.00), (.245, .15, .135), (12, s * -8, 0)), .05)
    c.both(lambda s: limb((s * .10, .11, 2.24), (s * .60, .12, 2.12), .115, .13), .08)
    c.both(lambda s: ball((s * .33, .27, 2.02), (.23, .10, .17)), .06)
    c.cut(limb((0, -.27, 2.10), (0, -.24, 1.90), .014, .020), .05)
    c.add(limb((0, .06, 2.16), (0, -.09, 2.31), .165, .135), .07)
    c.both(lambda s: limb((s * .035, -.085, 2.13), (s * .115, -.05, 2.33), .034, .030), .05)
    # Head: heavy brow, deep eyes, broad jaw.
    c.add(ball((0, -.13, 2.41), (.150, .185, .165)), .05)
    c.add(ball((0, -.215, 2.315), (.122, .118, .088)), .045)
    c.add(ball((0, -.305, 2.275), (.062, .04, .042)), .03)
    c.both(lambda s: limb((s * .022, -.318, 2.418), (s * .115, -.262, 2.432), .030, .028), .022)
    c.both(lambda s: ball((s * .088, -.262, 2.352), (.045, .038, .032)), .025)
    c.both(lambda s: ball((s * .060, -.327, 2.388), (.036, .032, .019)), .012, True)
    c.add(limb((0, -.318, 2.405), (0, -.350, 2.345), .017, .026), .018)
    c.both(lambda s: ball((s * .020, -.343, 2.337), (.016, .015, .012)), .010)
    c.cut(limb((-.052, -.325, 2.293), (0, -.352, 2.298), .006, .007), .010)
    c.cut(limb((.052, -.325, 2.293), (0, -.352, 2.298), .006, .007), .010)
    c.both(lambda s: ball((s * .142, -.10, 2.38), (.018, .038, .048)), .012)
    # Arms.
    c.both(lambda s: ball((s * .76, .07, 2.00), (.20, .20, .22)), .08)
    c.both(lambda s: limb((s * .78, .07, 1.92), (s * .935, .09, 1.50), .135, .115), .06)
    c.both(lambda s: ball((s * .845, -.025, 1.73), (.098, .105, .175), (0, s * -18, 0)), .035)
    c.both(lambda s: ball((s * .895, .175, 1.75), (.095, .10, .19), (0, s * -18, 0)), .04)
    c.both(lambda s: ball((s * .94, .175, 1.50), (.06, .05, .06)), .03)
    c.both(lambda s: limb((s * .935, .09, 1.50), (s * 1.00, -.10, 1.10), .125, .098), .05)
    c.both(lambda s: ball((s * 1.015, .00, 1.38), (.085, .105, .165), (-24, s * -8, 0)), .035)
    c.both(lambda s: ball((s * .905, -.02, 1.36), (.075, .10, .155), (-24, s * -8, 0)), .035)
    # Hands: broad palm, separate curled fingers.
    c.both(lambda s: ball((s * .995, -.155, .945), (.078, .135, .125), (-18, 0, 0)), .045)
    for i in range(4):
        y = -.268 + i * .073
        length = (.105, .118, .112, .09)[i]
        r = (.041, .043, .041, .036)[i]
        for a, b, ra, rb in (((1.005, y, .865), (1.012, y - .012, .865 - length), r, r * .93),
                             ((1.012, y - .012, .865 - length), (.965, y - .018, .865 - length * 1.78), r * .95, r * .85),
                             ((.965, y - .018, .865 - length * 1.78), (.905, y - .016, .865 - length * 2.02), r * .87, r * .70)):
            c.both(lambda s: limb((s * a[0], a[1], a[2]), (s * b[0], b[1], b[2]), ra, rb), .010)
        c.both(lambda s: ball((s * 1.03, y - .012, .865 - length), (.032, .034, .030)), .012)
        c.both(lambda s: ball((s * 1.045, y + .004, .872), (.030, .034, .034)), .018)
    for a, b, ra, rb in (((.955, -.235, .97), (.905, -.315, .885), .050, .044), ((.905, -.315, .885), (.878, -.335, .79), .043, .034)):
        c.both(lambda s: limb((s * a[0], a[1], a[2]), (s * b[0], b[1], b[2]), ra, rb), .018)
    return c.mesh()


def detail(v, t):
    """Pores, dried-clay cracks and long muscle fibres, pushed along the surface."""
    n = normals(v, t)
    face = np.clip(1 - np.linalg.norm((v - (0, -.24, 2.36)) / (.20, .16, .18), axis=1), 0, 1) ** .5
    hand = np.clip((1.05 - v[:, 2]) / .15, 0, 1) * (np.abs(v[:, 0]) > .8)
    calm = 1 - .75 * face - .45 * hand
    big = cracks(v, .115, 3, (1, 1, 1.35))
    small = cracks(v, .038, 11)
    region = np.clip(fbm(v, .34, 3, 5) * 1.5 + .55, 0, 1)
    seam = big ** 1.4 * region * calm
    push = -.0075 * seam - .0014 * small * calm + .0045 * fbm(v, .09, 3, 21) * calm + .0011 * fbm(v, .018, 3, 33)
    return v + n * push[:, None], seam, small * (1 - .6 * face), fbm(v, .22, 4, 44)


def new_object(name, v, f, material, matrix=None, smooth=True):
    mesh = bpy.data.meshes.new(name)
    v, f = np.asarray(v, np.float32), np.asarray(f, np.int32)
    mesh.vertices.add(len(v))
    mesh.vertices.foreach_set("co", v.ravel())
    mesh.loops.add(f.size)
    mesh.loops.foreach_set("vertex_index", f.ravel())
    mesh.polygons.add(len(f))
    mesh.polygons.foreach_set("loop_start", np.arange(0, f.size, f.shape[1], dtype=np.int32))
    mesh.update(calc_edges=True)
    mesh.polygons.foreach_set("use_smooth", np.full(len(mesh.polygons), smooth))
    item = bpy.data.objects.new(name, mesh)
    mesh.materials.append(material)
    if matrix is not None:
        item.matrix_world = matrix
    bpy.context.collection.objects.link(item)
    return item


def place(at, toward, spin=0.0):
    return Matrix.Translation(at) @ Vector(toward).to_track_quat("Z", "Y").to_matrix().to_4x4() @ Matrix.Rotation(spin, 4, "Z")


# ---------------------------------------------------------------- Materials

def nodes_of(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    return mat, mat.node_tree.nodes, mat.node_tree.links, mat.node_tree.nodes["Principled BSDF"]


def ramp(nodes, links, source, stops):
    r = nodes.new("ShaderNodeValToRGB")
    links.new(source, r.inputs[0])
    while len(r.color_ramp.elements) < len(stops):
        r.color_ramp.elements.new(0.5)
    for e, (place_, color) in zip(r.color_ramp.elements, stops):
        e.position, e.color = place_, (*color, 1) if len(color) == 3 else color
    return r.outputs[0]


def attribute(nodes, name):
    a = nodes.new("ShaderNodeAttribute")
    a.attribute_name = name
    return a.outputs["Fac"]


def hide_material():
    mat, nodes, links, shader = nodes_of("Toll Hide")
    base = ramp(nodes, links, attribute(nodes, "tone"), [(.25, (.0045, .0040, .0045)), (.5, (.011, .0095, .010)), (.78, (.030, .025, .025))])
    mix = nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    links.new(attribute(nodes, "seam"), mix.inputs["Factor"])
    links.new(base, mix.inputs["A"])
    mix.inputs["B"].default_value = (.0015, .0012, .0012, 1)
    links.new(mix.outputs["Result"], shader.inputs["Base Color"])
    links.new(ramp(nodes, links, attribute(nodes, "tone"), [(.2, (.34,) * 3), (.8, (.58,) * 3)]), shader.inputs["Roughness"])
    shader.inputs["Subsurface Weight"].default_value = .04
    links.new(ramp(nodes, links, attribute(nodes, "heat"), [(.0, (0, 0, 0)), (.45, (.55, .10, .015)), (1, (1, .46, .12))]), shader.inputs["Emission Color"])
    shader.inputs["Emission Strength"].default_value = 5.5
    return mat


def bronze_material():
    mat, nodes, links, shader = nodes_of("Worn Bronze")
    coords = nodes.new("ShaderNodeTexCoord").outputs["Object"]

    def field(scale, detail_=8, rough=.6):
        t = nodes.new("ShaderNodeTexNoise")
        t.inputs["Scale"].default_value, t.inputs["Detail"].default_value, t.inputs["Roughness"].default_value = scale, detail_, rough
        links.new(coords, t.inputs["Vector"])
        return t.outputs["Fac"]
    grime = field(7)
    metal = ramp(nodes, links, grime, [(.30, (.018, .013, .010)), (.52, (.050, .034, .022)), (.75, (.110, .070, .038))])
    patina = nodes.new("ShaderNodeMix")
    patina.data_type = "RGBA"
    links.new(ramp(nodes, links, field(4.2, 10, .7), [(.57, (0, 0, 0)), (.70, (.75,) * 3)]), patina.inputs["Factor"])
    links.new(metal, patina.inputs["A"])
    patina.inputs["B"].default_value = (.020, .024, .026, 1)
    edge = nodes.new("ShaderNodeNewGeometry").outputs["Pointiness"]
    worn = nodes.new("ShaderNodeMix")
    worn.data_type = "RGBA"
    links.new(ramp(nodes, links, edge, [(.505, (0, 0, 0)), (.56, (1, 1, 1))]), worn.inputs["Factor"])
    links.new(patina.outputs["Result"], worn.inputs["A"])
    worn.inputs["B"].default_value = (.42, .25, .11, 1)
    links.new(worn.outputs["Result"], shader.inputs["Base Color"])
    shader.inputs["Metallic"].default_value = .95
    links.new(ramp(nodes, links, field(16), [(.3, (.24,) * 3), (.72, (.55,) * 3)]), shader.inputs["Roughness"])
    bump = nodes.new("ShaderNodeBump")   # Hammer marks and fine pitting.
    bump.inputs["Strength"].default_value, bump.inputs["Distance"].default_value = .35, .006
    dents = nodes.new("ShaderNodeTexVoronoi")
    dents.inputs["Scale"].default_value = 24
    dents.feature = "SMOOTH_F1"
    links.new(coords, dents.inputs["Vector"])
    links.new(dents.outputs["Distance"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return mat


def ember_material():
    mat, nodes, links, shader = nodes_of("Toll Ember")
    t = nodes.new("ShaderNodeTexNoise")
    t.inputs["Scale"].default_value, t.inputs["Detail"].default_value = 9, 8
    links.new(nodes.new("ShaderNodeTexCoord").outputs["Object"], t.inputs["Vector"])
    shader.inputs["Base Color"].default_value = (.06, .025, .012, 1)
    links.new(ramp(nodes, links, t.outputs["Fac"], [(.36, (.22, .03, .004)), (.52, (1, .32, .05)), (.7, (1, .72, .30))]), shader.inputs["Emission Color"])
    shader.inputs["Emission Strength"].default_value = 7
    return mat


def iris_material():
    mat, nodes, links, shader = nodes_of("Toll Eye")
    shader.inputs["Base Color"].default_value = (.02, .01, .005, 1)
    shader.inputs["Emission Color"].default_value = (1, .55, .18, 1)
    shader.inputs["Emission Strength"].default_value = 9
    return mat


# ---------------------------------------------------------------- Assembly

def metalwork(bronze, ember, eye):
    # Shoulder bells, tipped outward. A thick lip and turned rings catch the light.
    cap = [(0, .262), (.045, .262), (.062, .250), (.070, .236), (.115, .232), (.170, .205), (.208, .150), (.226, .085), (.233, .078),
           (.238, .066), (.236, .052), (.246, .006), (.262, -.048), (.270, -.054), (.277, -.066), (.275, -.080), (.300, -.122), (.312, -.140),
           (.313, -.156), (.300, -.164), (.284, -.150), (.255, -.085), (.225, .040)]
    for s in (1, -1):
        v, f = lathe(cap, 192, 7)
        new_object(f"Shoulder Bell {s}", v, f, bronze, place((s * .775, .075, 2.02), (s * .50, 0, .87)))
        v, f = lathe([(0, .052), (.020, .050), (.032, .034), (.026, .014), (.040, .004), (.055, .0), (.0555, -.01)], 48, 6)
        new_object(f"Shoulder Crown {s}", v, f, bronze, place((s * .905, .075, 2.246), (s * .50, 0, .87)))
        cuff = [(.108, .128), (.128, .134), (.141, .126), (.142, .112), (.133, .100), (.131, .050), (.139, .042), (.140, .030), (.133, .020), (.136, -.045),
                (.148, -.088), (.160, -.100), (.163, -.114), (.154, -.126), (.136, -.122), (.112, -.09)]
        v, f = lathe([(a * 1.09, b) for a, b in cuff], 144, 6)
        new_object(f"Cuff {s}", v, f, bronze, place((s * .984, -.055, 1.185), (s * -.16, .46, .97)))
    # Head: an open crown like the top of a bell, set well above the brow.
    crown = [(0, .148), (.022, .148), (.034, .138), (.036, .120), (.050, .112), (.095, .100), (.135, .070), (.158, .028), (.164, .018), (.172, .008), (.173, -.004),
             (.186, -.018), (.193, -.028), (.190, -.040), (.176, -.040), (.160, -.022), (.145, .015)]
    v, f = lathe(crown, 160, 6)
    v[:, 1] *= 1.16
    new_object("Crown", v, f, bronze, place((0, -.115, 2.492), (0, .16, 1)))
    # Ribs: forged flat hoops, fixed into the spine, each with rivets.
    for i, (z, a, b, y) in enumerate(((1.285, .345, .30, .055), (1.455, .405, .335, .045), (1.625, .43, .35, .040), (1.795, .425, .335, .050))):
        angles = np.arange(160) * 2 * math.pi / 160
        dip = .022 * np.cos(angles * 2)
        path = np.stack([a * np.cos(angles), y + b * np.sin(angles), z + dip], 1)
        v, f = tube(path, rounded(.024, .066, .010))
        new_object(f"Rib {i}", v, f, bronze)
        v, f = lathe([(0, .0125), (.008, .0115), (.0135, .006), (.0150, -.004)], 24, 4)
        for k in range(12):
            w = k / 12 * 2 * math.pi + .13
            n = Vector((math.cos(w) / a, math.sin(w) / b, 0)).normalized()
            p = Vector((a * math.cos(w), y + b * math.sin(w), z + .022 * math.cos(w * 2))) + n * .0125
            new_object(f"Rivet {i}.{k}", v, f, bronze, place(p, n))
    # Two standing straps tie the hoops together, clear of the bell.
    for s in (1, -1):
        w = math.radians(-90 + s * 50)
        path = [(a * math.cos(w), y + b * math.sin(w), z) for z, a, b, y in ((1.20, .335, .29, .055), (1.285, .357, .312, .055), (1.455, .417, .347, .045),
                (1.625, .442, .362, .040), (1.795, .437, .347, .050), (1.90, .41, .32, .05))]
        fine = np.array([np.array(path)[:, d] for d in range(3)])
        q = np.linspace(0, 5, 48)
        fine = np.stack([np.interp(q, range(6), fine[d]) for d in range(3)], 1)
        v, f = tube(fine, rounded(.046, .014, .006), False, (math.cos(w), math.sin(w), 0))
        new_object(f"Strap {s}", v, f, bronze)
    # The bell inside: an ember-hot clapper on a forged stem.
    v, f = lathe([(0, .16), (.022, .158), (.026, .13), (.018, .10), (.030, .075), (.072, .045), (.112, -.010), (.128, -.065), (.115, -.118), (.070, -.150), (.030, -.166),
                  (.022, -.185), (0, -.192)], 128, 7)
    new_object("Clapper", v, f, ember, place((0, .045, 1.53), (0, 0, 1)))
    v, f = lathe([(.0, .30), (.017, .30), (.017, .20), (.024, .19), (.024, .17), (.017, .16), (.016, .0), (0, 0)], 48, 3)
    new_object("Stem", v, f, bronze, place((0, .045, 1.67), (0, 0, 1)))
    # Belt of heavy links, sagging at the front.
    count = 30
    for k in range(count):
        w = k / count * 2 * math.pi
        sag = .055 * max(0.0, -math.sin(w)) ** 2
        p = Vector((.405 * math.cos(w), .045 + .305 * math.sin(w), 1.085 - sag))
        along = Vector((-.405 * math.sin(w), .305 * math.cos(w), 0)).normalized()
        q = np.arange(32) * 2 * math.pi / 32
        loop = np.stack([np.cos(q) * .052, np.sin(q) * .028, 0 * q], 1)
        circle = [(.0105 * math.cos(j * math.pi / 5), .0105 * math.sin(j * math.pi / 5)) for j in range(10)]
        v, f = tube(loop, circle)
        outward = Vector((p.x, p.y - .045, 0)).normalized()
        frame = Matrix((along, outward.cross(along), outward)).transposed().to_4x4()
        new_object(f"Link {k}", v, f, bronze, Matrix.Translation(p) @ frame @ Matrix.Rotation(math.radians(24 if k % 2 else -52), 4, "X"))
    for s in (1, -1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=.0195, location=(s * .060, -.300, 2.388))
        bpy.context.object.data.materials.append(eye)
        bpy.ops.object.shade_smooth()


def build(voxel):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    v, t = sculpt(voxel)
    v = relax(v, t)
    v, seam, small, tone = detail(v, t)
    body = new_object("Body", v, t, hide_material())
    glow = np.clip(1 - np.linalg.norm((v - (0, .02, 1.60)) / (.42, .36, .52), axis=1), 0, 1) ** .8 * seam
    for name, values in (("seam", np.clip(seam * .9 + small * .35, 0, 1)), ("tone", np.clip(tone * .55 + .5 - small * .12, 0, 1)), ("heat", glow)):
        layer = body.data.attributes.new(name, "FLOAT", "POINT")
        layer.data.foreach_set("value", values.astype(np.float32))
    metalwork(bronze_material(), ember_material(), iris_material())
    total = sum(sum(p.loop_total - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
    print(f"BODY {len(t)} TOTAL {total} TRIANGLES")
    return body


if __name__ == "__main__":
    from look import portrait
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    out = pathlib.Path(args[0])
    out.mkdir(parents=True, exist_ok=True)
    build(float(args[1]) if len(args) > 1 else .006)
    bpy.ops.wm.save_as_mainfile(filepath=str(out / "tollwarden_v02_black.blend"))
    portrait(str(out / "tollwarden_black.png"), (0, 0, 1.28), 6.4, 26, (900, 1100))
    sys.stdout.flush()
    os._exit(0)   # bpy as a module can hang while shutting down.
