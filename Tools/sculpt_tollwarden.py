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
    c = Clay((-1.32, -0.62, -0.02), (1.32, 0.62, 2.80), voxel)
    # Legs: short, planted, built to carry the weight.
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
    for i, x in enumerate((.292, .388, .480)):   # Three stout toes: a joint, a knuckle, a bed for the nail.
        turn = (i - 1) * .030
        c.both(lambda s: limb((s * x, -.215, .098), (s * (x + turn), -.325, .088), .053, .046), .014)
        c.both(lambda s: limb((s * (x + turn), -.325, .088), (s * (x + turn * 1.6), -.392, .056), .046, .043), .010)
        c.both(lambda s: ball((s * (x + turn), -.322, .112), (.036, .034, .028)), .012)
    for x in (.338, .438):
        c.both(lambda s: limb((s * x, -.235, .135), (s * x, -.36, .11), .007, .012), .014, True)
    # Pelvis and belly wall under the open ribs.
    c.add(ball((0, .05, 1.06), (.37, .25, .17)), .07)
    c.add(ball((0, -.05, 1.12), (.25, .16, .10)), .06)
    c.both(lambda s: ball((s * .21, .20, 1.02), (.16, .15, .16)), .06)
    # Two pillars of muscle and a spine carry the yoke; the middle stays open for the heart.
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
    # Head: a giant's. Small skull, heavy brow, and a jaw wider than the forehead. Mouth shut.
    c.add(ball((0, -.115, 2.475), (.148, .180, .158)), .05)
    c.add(ball((0, -.060, 2.420), (.150, .150, .130)), .05)                                       # back of the skull into the neck
    c.both(lambda s: limb((0, -.276, 2.506), (s * .118, -.222, 2.516), .034, .020), .045)         # one long brow, thinning to the temples
    c.both(lambda s: ball((s * .060, -.292, 2.512), (.050, .026, .020), (0, s * 9, 0)), .030)
    c.both(lambda s: ball((s * .106, -.228, 2.424), (.048, .044, .030), (0, s * 20, 0)), .050)                    # cheekbone
    c.both(lambda s: ball((s * .063, -.312, 2.466), (.034, .034, .019)), .014, True)              # eye socket
    c.add(limb((0, -.296, 2.485), (0, -.330, 2.420), .021, .031), .020)                           # broad flat nose
    c.both(lambda s: ball((s * .026, -.322, 2.410), (.019, .020, .015)), .012)
    c.add(ball((0, -.232, 2.360), (.118, .098, .066)), .035)                                      # upper lip and muzzle
    c.both(lambda s: ball((s * .152, -.095, 2.352), (.040, .078, .098), (-14, 0, 0)), .040)       # corner of the jaw, below the ear
    c.both(lambda s: limb((s * .160, -.110, 2.296), (s * .112, -.272, 2.254), .056, .060), .036)  # the long side of it
    c.add(ball((0, -.272, 2.246), (.138, .082, .064)), .040)                                      # chin, square and forward
    c.both(lambda s: ball((s * .058, -.330, 2.240), (.050, .030, .040)), .036)
    c.cut(ball((0, -.372, 2.236), (.007, .018, .026)), .024)                                      # the cleft
    c.add(ball((0, -.314, 2.312), (.066, .026, .015)), .034)                    # lower lip
    c.cut(limb((-.088, -.296, 2.330), (0, -.338, 2.340), .0045, .0060), .014)                     # a shut mouth, turned down
    c.cut(limb((.088, -.296, 2.330), (0, -.338, 2.340), .0045, .0060), .014)
    c.both(lambda s: ball((s * .156, -.070, 2.452), (.017, .036, .046), (0, 0, s * 18)), .012)    # small ears
    # Shoulders: plates of the same black stone, stacked like slate and split at the edges.
    for i, (x, z, w, d, lean) in enumerate(((.700, 2.205, .195, .235, 16), (.835, 2.135, .190, .245, 40), (.935, 2.000, .165, .225, 64), (.975, 1.865, .120, .185, 78))):
        c.both(lambda s: ball((s * x, .065, z), (w, d, .040), (0, s * lean, 0)), .012)
    c.both(lambda s: limb((s * .70, -.20, 2.25), (s * .84, -.03, 2.27), .008, .016), .012, True)
    c.both(lambda s: limb((s * .90, .30, 2.12), (s * .93, .08, 2.18), .008, .016), .012, True)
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
    face = np.clip(1 - np.linalg.norm((v - (0, -.26, 2.38)) / (.20, .15, .19), axis=1), 0, 1) ** .5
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
    shader.inputs["Emission Color"].default_value = (1, .42, .09, 1)
    shader.inputs["Emission Strength"].default_value = 6
    return mat


# ---------------------------------------------------------------- Assembly

def metalwork(bronze, ember, eye):
    # Shackles on both wrists, thick and plain, each with a lug where a chain used to run.
    band = [(.118, .092), (.140, .094), (.152, .086), (.156, .070), (.150, .058), (.148, .0), (.150, -.058), (.156, -.070), (.152, -.086), (.140, -.094), (.118, -.092)]
    for s in (1, -1):
        v, f = lathe(band, 144, 6)
        frame = place((s * .984, -.055, 1.185), (s * -.16, .46, .97))
        new_object(f"Shackle {s}", v, f, bronze, frame)
        q = np.arange(48) * 2 * math.pi / 48
        ring = np.stack([np.cos(q) * .040, 0 * q, np.sin(q) * .040], 1)
        v, f = tube(ring, [(.012 * math.cos(j * math.pi / 6), .012 * math.sin(j * math.pi / 6)) for j in range(12)], up=(0, 1, 0))
        new_object(f"Lug {s}", v, f, bronze, frame @ Matrix.Translation((s * .172, 0, 0)))
    # Toenails: blunt and thick, like roof slates.
    for s in (1, -1):
        for i, x in enumerate((.292, .388, .480)):
            v, f = lathe([(0, .012), (.012, .0115), (.022, .008), (.026, .001), (.024, -.006), (0, -.008)], 40, 6)
            v[:, 1] *= 1.15
            new_object(f"Nail {s} {i}", v, f, bronze, place((s * (x + (i - 1) * .047), -.418, .082), (s * (i - 1) * .16, -.62, .78)))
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
    # Two standing straps tie the hoops together, clear of the heart.
    for s in (1, -1):
        w = math.radians(-90 + s * 50)
        path = [(a * math.cos(w), y + b * math.sin(w), z) for z, a, b, y in ((1.20, .335, .29, .055), (1.285, .357, .312, .055), (1.455, .417, .347, .045),
                (1.625, .442, .362, .040), (1.795, .437, .347, .050), (1.90, .41, .32, .05))]
        fine = np.array([np.array(path)[:, d] for d in range(3)])
        q = np.linspace(0, 5, 48)
        fine = np.stack([np.interp(q, range(6), fine[d]) for d in range(3)], 1)
        v, f = tube(fine, rounded(.046, .014, .006), False, (math.cos(w), math.sin(w), 0))
        new_object(f"Strap {s}", v, f, bronze)
    # The heart: an ember the size of a head, caught in the cage. Strands hold it to the spine and yoke.
    clay = Clay((-.22, -.20, 1.32), (.22, .30, 1.84), .0055)
    clay.add(ball((0, .035, 1.555), (.128, .115, .135)), .03)
    clay.add(ball((.045, .010, 1.625), (.085, .085, .080)), .03)
    clay.add(ball((-.055, .030, 1.610), (.070, .080, .078)), .03)
    clay.add(ball((.015, .030, 1.440), (.070, .070, .080)), .04)
    v, t = clay.mesh()
    v = relax(v, t)
    v = v + normals(v, t) * (.010 * fbm(v, .07, 4, 9) - .010 * cracks(v, .055, 5))[:, None]
    new_object("Heart", v, t, ember)
    for k, (a, b) in enumerate((((.04, .06, 1.68), (.13, .16, 1.96)), ((-.05, .07, 1.68), (-.14, .17, 1.95)), ((0, .12, 1.56), (.02, .30, 1.60)), ((.02, .10, 1.44), (-.03, .30, 1.36)))):
        q = np.linspace(0, 1, 28)[:, None]
        path = np.array(a) * (1 - q) + np.array(b) * q + np.array([(.018, 0, 0)]) * np.sin(q * 9 + k)
        v, f = tube(path, [(.013 * math.cos(j * math.pi / 6), .013 * math.sin(j * math.pi / 6)) for j in range(12)], False)
        new_object(f"Strand {k}", v, f, bronze)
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
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=.0185, location=(s * .062, -.284, 2.464), scale=(1.2, .8, .62), rotation=(0, math.radians(s * 14), 0))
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
    bpy.ops.wm.save_as_mainfile(filepath=str(out / "tollwarden_v06.blend"))
    portrait(str(out / "tollwarden_v06.png"), (0, 0, 1.32), 6.6, 26, (900, 1100))
    portrait(str(out / "tollwarden_v06_head.png"), (0, -.12, 2.40), 2.3, 32, (800, 700), height=.02)
    portrait(str(out / "tollwarden_v06_foot.png"), (.36, -.12, .22), 2.2, 24, (800, 560), height=.30)
    sys.stdout.flush()
    os._exit(0)   # bpy as a module can hang while shutting down.
