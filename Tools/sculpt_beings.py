"""Design sculpts of the other seven beings.

  python Tools/sculpt_beings.py NAME OUT_FOLDER [--quick]     needs bpy, numpy, scipy, scikit-image

NAME: flicker, kitewright, reefbound, palimpsest, stillheron, orrery, oldnight.
The rule for all of them: every surface is a shade of black, and there is exactly one light.
Front is -Y, Z is up, metres. All shapes are original.
"""
import math
import os
import pathlib
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from sculpt_kit import Clay, ball, cracks, fbm, lathe, limb, noise, normals, relax, rounded, tube  # noqa: E402

RNG = np.random.default_rng(5)
A = np.array


# ---------------------------------------------------------------- Shared

def hide(name, color=(.013, .013, .015), rough=.42, metal=0.0, bump=.35, scale=160.0, sheen=0.0, pale=(.045, .044, .047)):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    n, link = mat.node_tree.nodes, mat.node_tree.links.new
    b = n["Principled BSDF"]
    b.inputs["Metallic"].default_value, b.inputs["Sheen Weight"].default_value = metal, sheen
    place = n.new("ShaderNodeTexCoord")
    big, fine, ramp, tone, dent = (n.new("ShaderNode" + k) for k in ("TexNoise", "TexNoise", "MapRange", "Mix", "Bump"))
    big.inputs["Scale"].default_value, big.inputs["Detail"].default_value = 5, 8
    fine.inputs["Scale"].default_value, fine.inputs["Detail"].default_value = scale, 4
    ramp.inputs[1].default_value, ramp.inputs[2].default_value = .32, .68
    ramp.inputs[3].default_value, ramp.inputs[4].default_value = max(.05, rough - .16), min(1, rough + .16)
    edge = n.new("ShaderNodeNewGeometry")          # Worn edges are a paler black, folds a deeper one.
    wear = n.new("ShaderNodeMapRange")
    wear.inputs[1].default_value, wear.inputs[2].default_value = .49, .57
    tone.data_type = "RGBA"
    tone.inputs[6].default_value, tone.inputs[7].default_value = (*[c * .8 for c in color], 1), (*[c * .55 for c in pale], 1)
    dent.inputs["Strength"].default_value, dent.inputs["Distance"].default_value = bump, .004
    for tex in (big, fine):
        link(place.outputs["Object"], tex.inputs["Vector"])
    link(big.outputs[0], ramp.inputs[0])
    link(ramp.outputs[0], b.inputs["Roughness"])
    link(edge.outputs["Pointiness"], wear.inputs[0])
    link(wear.outputs[0], tone.inputs[0])
    link(tone.outputs[2], b.inputs["Base Color"])
    link(fine.outputs[0], dent.inputs["Height"])
    link(dent.outputs[0], b.inputs["Normal"])
    return mat


def glow(name, color, power):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    b = mat.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (*color, 1), power
    return mat


def lamp(at, color, power, size=.05):
    light = bpy.data.lights.new("Inner", "POINT")
    light.energy, light.color, light.shadow_soft_size = power, color, size
    o = bpy.data.objects.new("Inner", light)
    o.location = at
    bpy.context.collection.objects.link(o)


def add(name, v, faces, mat):
    mesh = bpy.data.meshes.new(name)
    v = np.asarray(v, float)
    if isinstance(faces, np.ndarray) and faces.shape[1] == 3:
        mesh.vertices.add(len(v))
        mesh.vertices.foreach_set("co", v.ravel())
        mesh.loops.add(faces.size)
        mesh.loops.foreach_set("vertex_index", faces.ravel())
        mesh.polygons.add(len(faces))
        mesh.polygons.foreach_set("loop_start", np.arange(0, faces.size, 3))
        mesh.update()
    else:
        mesh.from_pydata([tuple(p) for p in v], [], [tuple(map(int, f)) for f in faces])
    mesh.validate()
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.materials.append(mat)
    o = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(o)
    return o


def finish(c, name, mat, detail=None, rounds=2):
    v, t = c.mesh()
    v = relax(v, t, rounds)
    if detail is not None:
        v = v + normals(v, t) * detail(v)[:, None]
    return add(name, v, t, mat)


def sheet(name, f, nu, nv, mat, thick=.006, ragged=None):
    """A piece of cloth or paper: f(u, v) gives points. ragged(u, v) True tears that bit away."""
    u, w = np.meshgrid(np.linspace(0, 1, nu), np.linspace(0, 1, nv), indexing="ij")
    p = f(u.ravel(), w.ravel())
    q = np.arange(nu * nv).reshape(nu, nv)
    faces = np.stack([q[:-1, :-1], q[1:, :-1], q[1:, 1:], q[:-1, 1:]], -1).reshape(-1, 4)
    if ragged is not None:
        mid = p[faces].mean(1)
        uu, ww = u.ravel()[faces].mean(1), w.ravel()[faces].mean(1)
        faces = faces[~ragged(uu, ww, mid)]
    o = add(name, p, faces, mat)
    solid = o.modifiers.new("Thick", "SOLIDIFY")
    solid.thickness, solid.offset = thick, 0
    return o


def rope(name, path, r, mat, sides=10, taper=None):
    path = np.asarray(path, float)
    v, f = tube(path, [(math.cos(k * 2 * math.pi / sides), math.sin(k * 2 * math.pi / sides)) for k in range(sides)], False, (.13, .21, 1))
    size = np.full(len(path), r) if taper is None else r * taper(np.linspace(0, 1, len(path)))
    v = (v.reshape(len(path), sides, 3) - path[:, None]) * size[:, None, None] + path[:, None]
    return add(name, v.reshape(-1, 3), f, mat)


def bend(points, n=40):
    """A smooth path through points."""
    from scipy.interpolate import CubicSpline
    p = np.asarray(points, float)
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])
    return CubicSpline(s, p)(np.linspace(0, s[-1], n))


def chain(c, points, radii, k=.03, side=0):
    """Limbs through points, on both sides when side = 1."""
    for a, b, ra, rb in zip(points, points[1:], radii, radii[1:]):
        if side:
            c.both(lambda s: limb(A(a) * (s, 1, 1), A(b) * (s, 1, 1), ra, rb), k)
        else:
            c.add(limb(a, b, ra, rb), k)


def hand(c, wrist, down, front, size, side, curl=.35, k=.006):
    """Four fingers and a thumb. down: the way the fingers point. front: towards the index finger."""
    d, f = A(down, float), A(front, float)
    d /= np.linalg.norm(d)
    f = f - d * (f @ d)
    f /= np.linalg.norm(f)
    p = np.cross(d, f) * side
    at = lambda x, y, z: A(wrist) + (d * x + f * y + p * z) * size
    for y in (.20, -.16):
        c.add(limb(at(.05, y * .6, 0), at(.75, y * 1.35, 0), .27 * size, .22 * size), .10 * size + k)
    for y, length in ((.36, 1.0), (.12, 1.12), (-.12, 1.05), (-.35, .82)):
        a, b = at(.80, y, .02), at(.80 + length * .52, y * 1.12, .05 + curl * .25)
        e = at(.80 + length * (.98 - curl * .15), y * 1.08, .10 + curl * .95)
        c.add(limb(a, b, .135 * size, .115 * size), .05 * size + k)
        c.add(limb(b, e, .118 * size, .060 * size), .03 * size + k * .5)
    c.add(limb(at(.25, .28, .05), at(.62, .66, .22), .16 * size, .125 * size), .08 * size + k)
    c.add(limb(at(.62, .66, .22), at(1.02, .74, .42), .12 * size, .065 * size), .03 * size + k * .5)


# ---------------------------------------------------------------- 1. Flicker: 1.45 m

def flicker():
    """A burnt wick that learned to walk. The head is an empty burner, and the flame inside it is the face."""
    soot = hide("Soot", rough=.78, bump=.8, scale=90, sheen=.05, pale=(.034, .032, .032))
    c = Clay((-.50, -.42, -.01), (.50, .46, 1.56), .0055)
    chain(c, [(.075, .03, .66), (.115, -.075, .42), (.110, .055, .20), (.115, -.005, .045)], [.050, .038, .028, .024], .025, 1)     # springy legs
    c.both(lambda s: limb((s * .115, .0, .036), (s * .128, -.115, .022), .030, .016), .02)
    c.both(lambda s: limb((s * .115, .0, .036), (s * .090, -.105, .020), .024, .012), .015)
    c.both(lambda s: limb((s * .112, .02, .040), (s * .112, .075, .022), .022, .010), .015)
    chain(c, [(0, .03, .68), (0, .055, .80), (0, .035, .96), (0, .0, 1.06)], [.060, .046, .078, .050], .04)                        # wasp waist, small chest
    c.both(lambda s: limb((s * .03, .01, 1.03), (s * .135, .02, 1.015), .040, .036), .03)
    chain(c, [(.135, .02, 1.015), (.235, .075, .83), (.265, -.075, .665)], [.036, .026, .021], .02, 1)
    for s in (1, -1):
        hand(c, (s * .265, -.075, .665), (s * .10, -.55, -.80), (-s * .3, -.8, .5), .072, s, .25)
    # The burner: a cup with a torn front rim, open to the sky.
    c.add(limb((0, .0, 1.05), (0, -.012, 1.13), .046, .058), .03)
    c.add(ball((0, -.01, 1.235), (.128, .125, .130)), .03)
    c.cut(ball((0, -.055, 1.262), (.100, .125, .105)), .012)
    c.cut(ball((0, -.03, 1.36), (.085, .085, .11)), .015)
    for i in range(7):       # Charred petals curl up around the opening, highest at the back.
        a = math.radians(-20 + i * 36.7)
        r = A([math.cos(a), math.sin(a)]) * (.108, .108)
        h = .09 + .085 * max(0, math.sin(a)) + .02 * (i % 2)
        base = A([r[0], r[1] - .008, 1.295])
        mid, tip = base + (r[0] * .16, r[1] * .20, h * .6), base + (-r[0] * .16, r[1] * .55, h)
        c.add(limb(base, mid, .027, .019), .018)
        c.add(limb(mid, tip, .018, .005), .008)
    for i, (x, y, z, r) in enumerate(((.05, .10, .98, .03), (-.045, .105, .93, .028), (0, .115, .86, .026), (.03, .11, .78, .022))):   # smoke-spine
        c.add(limb((x * .6, y * .55, z), (x, y + .045, z + .05), r, .006), .015)
    finish(c, "Flicker", soot, lambda v: -.0040 * cracks(v, .050, 4) ** 1.5 + .0045 * fbm(v, .045, 4, 2))
    for i in range(6):       # Threads of soot trailing from the back and elbows.
        x = (-.10, -.06, -.02, .03, .07, .11)[i]
        path = bend([(x, .07, .98 - .05 * (i % 3)), (x * 1.5, .19, .95), (x * 2.1 + .03 * math.sin(i), .29, .84 + .05 * (i % 2)), (x * 2.6, .37 + .03 * (i % 3), .86 + .06 * (i % 2))])
        rope("Thread", path, .011, soot, 8, lambda t: (1 - t) ** .7 + .06)
    c = Clay((-.12, -.15, 1.13), (.12, .10, 1.50), .004)
    c.add(ball((0, -.045, 1.232), (.044, .040, .050)), .01)
    c.add(limb((0, -.045, 1.25), (.012, -.035, 1.335), .036, .017), .02)
    c.add(limb((.012, -.035, 1.335), (-.006, -.028, 1.42), .017, .003), .01)
    c.add(limb((.026, -.05, 1.25), (.038, -.045, 1.315), .016, .003), .01)
    c.add(limb((-.026, -.05, 1.25), (-.040, -.042, 1.295), .015, .003), .01)
    finish(c, "Flame", glow("Flame", (1, .36, .06), 9))
    lamp((0, -.05, 1.27), (1, .45, .12), 7, .03)
    return 1.48, (0, 0, .76)


# ---------------------------------------------------------------- 2. Kitewright: 2.3 m

def kitewright():
    """A tall maker of its own wings: spars grown from the back, black sailcloth stitched, torn and patched between them."""
    skin = hide("Bone", (.010, .010, .012), rough=.52, bump=.75, scale=140, pale=(.050, .052, .058))
    cloth = hide("Sail", (.009, .009, .011), .80, bump=.7, scale=420, sheen=.05, pale=(.022, .023, .027))
    cord = hide("Cord", (.016, .016, .018), .85, bump=.8, scale=300, pale=(.05, .05, .055))
    c = Clay((-.54, -.40, -.01), (.54, .42, 2.46), .0055)
    # Legs: long thighs, a bony knee, a calf, a heel and three hooked toes.
    chain(c, [(.085, .02, 1.12), (.108, -.045, .64)], [.080, .046], .04, 1)
    c.both(lambda s: ball((s * .118, -.035, .92), (.050, .055, .16), (4, 0, 0)), .03)
    c.both(lambda s: ball((s * .108, -.085, .625), (.030, .026, .044)), .016)
    chain(c, [(.108, -.045, .62), (.102, .040, .17), (.104, .005, .055)], [.042, .025, .028], .025, 1)
    c.both(lambda s: ball((s * .108, .040, .46), (.036, .042, .115), (-6, 0, 0)), .025)
    c.both(lambda s: limb((s * .104, .045, .16), (s * .104, .070, .028), .016, .022), .014)
    for x, y in ((-.030, -.165), (.006, -.195), (.040, -.160)):
        c.both(lambda s: limb((s * (.106 + x * .3), -.03, .045), (s * (.108 + x), y * .72, .040), .024, .017), .012)
        c.both(lambda s: limb((s * (.108 + x), y * .72, .040), (s * (.110 + x * 1.15), y, .010), .015, .005), .006)
    c.add(ball((0, .02, 1.14), (.120, .085, .090)), .04)
    c.both(lambda s: limb((s * .040, -.050, 1.095), (s * .112, -.045, 1.185), .020, .024), .018)        # Hip bones.
    chain(c, [(0, .02, 1.15), (0, .035, 1.36), (0, .02, 1.62), (0, .015, 1.80)], [.082, .060, .104, .056], .05)
    c.add(ball((0, -.020, 1.62), (.118, .078, .135)), .04)
    c.both(lambda s: ball((s * .052, -.080, 1.690), (.052, .020, .040), (0, s * 10, 0)), .022)
    for k in range(6):          # Ribs, each a separate bone under dry skin.
        z, r = 1.655 - .040 * k, .110 - .005 * k
        c.both(lambda s: limb((s * .020, -.094 + .004 * k, z + .010), (s * r * .82, -.060, z - .012), .0085, .0085), .007)
        c.both(lambda s: limb((s * r * .82, -.060, z - .012), (s * (r + .008), .010, z + .012), .0085, .007), .007)
    for k in range(3):
        c.both(lambda s: ball((s * .024, -.036 - .004 * k, 1.385 - .062 * k), (.024, .018, .028)), .014)
    c.both(lambda s: limb((s * .018, -.070, 1.765), (s * .195, -.012, 1.782), .013, .015), .012)       # Collar bones.
    c.both(lambda s: limb((s * .04, .02, 1.79), (s * .205, .03, 1.745), .046, .044), .035)
    c.both(lambda s: ball((s * .222, .025, 1.725), (.048, .052, .066)), .022)
    c.both(lambda s: limb((s * .016, -.045, 1.945), (s * .020, -.074, 1.775), .013, .010), .010)       # Cords of the neck.
    chain(c, [(.222, .03, 1.72), (.315, .07, 1.42), (.335, -.10, 1.13)], [.042, .029, .022], .02, 1)
    c.both(lambda s: ball((s * .262, .035, 1.585), (.036, .040, .085), (0, s * -16, 0)), .02)
    c.both(lambda s: ball((s * .322, .035, 1.335), (.033, .037, .080), (-32, 0, 0)), .02)
    for s in (1, -1):
        hand(c, (s * .335, -.10, 1.13), (s * .05, -.35, -.93), (-s * .5, -.8, .1), .098, s, .3, .003)
    # Head: folded like a kite. Four overlapping leaves of bone and one seam.
    c.add(limb((0, .015, 1.80), (0, -.02, 1.95), .038, .042), .025)
    c.add(ball((0, -.025, 2.06), (.076, .100, .140)), .03)
    c.add(limb((0, -.110, 2.13), (0, -.150, 1.90), .020, .008), .030)
    for k, (y, z, w) in enumerate(((-.075, 2.115, .070), (-.030, 2.165, .072), (.025, 2.200, .062))):
        c.both(lambda s: limb((s * .010, y - .040, z + .055), (s * w, y + .020, z - .105), .013, .006), .010)
    c.add(limb((0, .01, 2.17), (0, .125, 2.40), .040, .005), .04)
    c.both(lambda s: ball((s * .054, -.116, 2.055), (.024, .032, .062), (0, s * 10, s * -24)), .016, True)
    c.cut(limb((0, -.165, 2.10), (0, -.175, 1.90), .0035, .0035), .006)
    finish(c, "Kitewright", skin, lambda v: .0034 * fbm(v * [1, 1, .35], .035, 4, 3) - .0034 * cracks(v, .070, 8, (1, 1, 2.6)) + .0012 * fbm(v, .010, 2, 5), 1)

    def tatter(name, u_path, width, seed, down=(0, 0, 0), mat=cloth):
        """A torn strip along a path, wide at its root, frayed at its end."""
        n = len(u_path)

        def f(u, w):
            p = u_path[np.minimum((u * (n - 1)).astype(int), n - 1)]
            return p + ((w - .5) * width * (1 - .55 * u))[:, None] * wide + np.outer(np.sin(u * 11 + w * 4 + seed) * .018 * u, (0, 1, .3))
        t = u_path[-1] - u_path[0]
        wide = np.cross(t, (0, 1, .15))
        wide /= np.linalg.norm(wide)
        tear = lambda u, w, p: noise(p, .030, seed) * .55 + noise(p, .010, seed + 3) * .25 + 2.4 * np.clip(u - .62, 0, 1) + 3.5 * np.clip(np.abs(w - .5) - .40, 0, 1) > .74
        return sheet(name, f, n, 18, mat, .003, tear)
    # Six sails in three depths. Each hangs between two spars, full of wind, and older cloth hangs behind it.
    ends = []
    for s in (1, -1):
        plan = (((.07, .11, 1.70), (1.20, .50, 2.42), (1.02, .60, 1.34), .16, 1, 1.0), ((.06, .11, 1.42), (.98, .56, 1.22), (.52, .60, .36), .13, 2, 1.0),
                ((.05, .15, 1.76), (.66, .74, 2.72), (1.02, .84, 2.06), .10, 3, 1.35), ((.05, .15, 1.30), (.84, .82, .80), (.26, .74, .22), .10, 4, 1.35))
        for root, high, low, belly, seed, rot in plan:
            seed += 10 * (s > 0)
            wobble = A([.03 * math.sin(seed * 2.1), 0, .06 * math.sin(seed * 1.3)])           # The two sides are not mirror twins.
            r, h, l = (A(p) * (s, 1, 1) for p in (root, high, low))
            h, l = h + wobble, l - wobble
            out = np.cross(h - r, l - r)
            out = out / np.linalg.norm(out) * (1 if out[1] > 0 else -1)

            def place(u, w, r=r, h=h, l=l, out=out, belly=belly, seed=seed):
                edge = h[None] * (1 - w[:, None]) + l[None] * w[:, None]
                scallop = 1 - .20 * np.sin(w * math.pi * 3) ** 2 * u ** 3
                p = r + (edge - r) * (u * scallop)[:, None]
                fold = .020 * np.sin(w * 26 + u * 5 + seed) * u + .010 * np.sin(w * 61 + seed * 2 - u * 9) * u + .012 * fbm(p, .09, 3, seed)
                return p + out * (np.sin(u * math.pi * .72) * np.sin(w * math.pi) * belly + fold)[:, None]
            tear = lambda u, w, p, seed=seed, rot=rot: (noise(p, .11, seed) * .8 + noise(p, .028, seed) * .32 + 11 * np.clip(u - .84, 0, 1) > 1.28 / rot) | ((noise(p, .055, seed + 5) + .3 * noise(p, .016, seed) > .93 / rot) & (u > .32))
            sheet("Sail", place, 220, 190, cloth, .0035, tear)
            tips = (h + (h - r) * .10, l + (l - r) * .10, (h + l) / 2 * .98 + r * .02)
            for tip, size, lean in ((tips[0], .020, .05), (tips[1], .017, .05), (tips[2], .012, belly * .93)):
                path = bend([r, r + (tip - r) * .5 + out * lean, tip], 60)
                rope("Spar", path, size, skin, 10, lambda t, seed=seed: (1 - .74 * t) * (1 + .10 * np.sin(t * 40 + seed) ** 8 + .45 * np.exp(-((t - .5) / .012) ** 2)))
                ends.append((path, out))
                claw = tip - r                       # Every spar ends in a hook.
                claw /= np.linalg.norm(claw)
                rope("Hook", bend([tip - claw * .01, tip + claw * .045 + (0, 0, .004), tip + claw * .060 + A([0, -.012, -.040]), tip + claw * .030 + A([0, -.010, -.062])], 16), size * .42, skin, 8, lambda t: 1 - .9 * t)
            for w0, w1 in ((.02, .02), (.98, .98), (.5, .5)):      # Stitches along the spars.
                q = np.linspace(.10, .90, 44)
                a = place(q, np.full(44, w0 + .022 * (1 if w0 < .6 else -1)))
                b = place(q + .008, np.full(44, w0 - (.004 if w0 != .5 else .022)))
                for k in range(44):
                    rope("Stitch", np.linspace(a[k] - out * .006, b[k] - out * .006, 3), .0021, cord, 5)
            for k in range(2):      # Patches, sewn on with thick thread.
                u0, w0 = RNG.uniform(.35, .62), RNG.uniform(.22, .70)
                du, dw = RNG.uniform(.10, .15), RNG.uniform(.09, .14)
                sheet("Patch", lambda u, w: place(u0 + (u - .5) * du + .012 * (w - .5), w0 + (w - .5) * dw) - out * .007, 14, 14, skin if k else cloth, .003,
                      lambda u, w, p: noise(p, .02, k) + 5 * np.clip(np.maximum(abs(u - .5), abs(w - .5)) - .43, 0, 1) > .95)
                ring = np.linspace(0, 1, 8, endpoint=False)
                for e, (du1, dw1) in enumerate(((0, 1), (1, 0), (0, -1), (-1, 0))):
                    for t in ring:
                        across = A([(t - .5), .46]) if e in (0, 2) else A([.46, (t - .5)])
                        uv = (across[0] * (1 if e != 3 else -1), across[1] * (1 if e != 2 else -1))
                        seg = place(A([u0 + uv[0] * du - du1 * .006, u0 + uv[0] * du + du1 * .010]), A([w0 + uv[1] * dw - dw1 * .012, w0 + uv[1] * dw + dw1 * .012])) - out * .013
                        rope("Stitch", seg, .0023, cord, 5)
            for k in range(3):      # Loose strips blowing from the hem.
                e = place(A([.86]), A([.15 + .33 * k]))[0]
                drop = RNG.uniform(.16, .34)
                tatter("Strip", bend([e, e + A([.05 * s, .05, -drop * .4]), e + A([.10 * s, .13, -drop * .75]), e + A([.17 * s, .17, -drop])], 40), .055, seed + k)
        # Rigging: lines from the shoulder and hip to the spars, with knots and rings.
        for (a, b, sag) in (((.215, .06, 1.76), (.72, .32, 2.08), .05), ((.215, .06, 1.76), (.62, .38, 1.52), .06), ((.115, .06, 1.17), (.58, .38, 1.28), .05), ((.115, .06, 1.17), (.36, .36, .78), .04),
                            ((.72, .32, 2.08), (.62, .38, 1.52), .05), ((.62, .38, 1.52), (.58, .38, 1.28), .02), ((.02, .13, 2.37), (.46, .50, 2.40), .06), ((.02, .13, 2.37), (.72, .32, 2.08), .07)):
            a, b = A(a) * (s, 1, 1), A(b) * (s, 1, 1)
            rope("Line", bend([a, (a + b) / 2 - (0, 0, sag), b], 26), .0042, cord, 7)
            v, f = lathe([(.001, -1), (.8, -.7), (1, 0), (.8, .7), (.001, 1)], 12, 3)
            for q in (a, b):
                add("Knot", v * .013 + q, f, cord)
        for k in range(5):       # Long strips from the hips.
            x = s * (.035 + .026 * k)
            tatter("Streamer", bend([(x, .085, 1.14 - .02 * k), (x * 1.9, .20, .92), (x * 2.5 + .03 * s, .33 + .02 * k, .62), (x * 3.0, .45 + .05 * k, .34), (x * 3.1, .62 + .03 * k, .12 + .05 * k)], 70), .085, k + 40)
        for (p, d, r0, r1, turns, length) in (((.329, -.055, 1.20), (.018, -.155, -.260), .034, .030, 6, .16), ((.107, .015, .30), (0, -.03, -.30), .040, .038, 7, .20)):   # Wrappings on the forearms and shins.
            p, d = A(p) * (s, 1, 1), A(d) * (s, 1, 1)
            d = d / np.linalg.norm(d)
            e1 = np.cross(d, (0, 1, 0))
            e1 /= np.linalg.norm(e1)
            e2 = np.cross(d, e1)

            def wrap(u, w, p=p, d=d, e1=e1, e2=e2):
                a, t = u * turns * 2 * math.pi, u + (w - .5) * .26
                r = r0 + (r1 - r0) * u + .0022 * np.sin(a * .5 + 1) + .004 * (w - .5)
                return p + d * ((t - .5) * length)[:, None] + e1 * (np.cos(a) * r)[:, None] + e2 * (np.sin(a) * r)[:, None]
            sheet("Wrap", wrap, 260, 6, cloth, .0026)
    # A ruff of broken ribs and cloth stands behind the head.
    crown = []
    for k in range(11):
        a = math.radians(18 + 14.4 * k)
        tip = A([math.cos(a) * .40, .16 + .06 * (k % 2), 1.94 + math.sin(a) * (.44 + .05 * (k % 3 == 1))])
        base = A([math.cos(a) * .075, .055, 1.80 + math.sin(a) * .05])
        path = bend([base, (base + tip) / 2 + (0, .05, 0), tip], 30)
        crown.append(path)
        rope("Rib", path, .0095, skin, 8, lambda t: 1 - .88 * t)
    for k in range(10):
        p, q = crown[k], crown[k + 1]
        web = lambda u, w, p=p, q=q: p[(u * 23).astype(int)] * (1 - w[:, None]) + q[(u * 23).astype(int)] * w[:, None] + np.outer(np.sin(w * math.pi) * .022 * u, (0, 1, 0))
        sheet("Web", web, 24, 12, cloth, .0028, lambda u, w, p, k=k: noise(p, .05, k) * .6 + noise(p, .014, k) * .25 + 3.2 * np.clip(u - .62 + .30 * np.sin(w * math.pi), 0, 1) > .78)
    # The one light: a cold seam where the breastbone parts, and the thread it sews with.
    ice = (.52, .62, 1)
    c = Clay((-.06, -.20, 1.44), (.06, -.02, 1.80), .0032)
    c.add(limb((0, -.102, 1.725), (0, -.106, 1.52), .0030, .0036), .003)
    c.add(ball((0, -.102, 1.655), (.0085, .011, .040)), .010)
    finish(c, "Seam", glow("Cold", ice, 8))
    lamp((0, -.19, 1.65), ice, 1.7, .03)
    return 2.42, (0, .1, 1.36)


# ---------------------------------------------------------------- 3. Reefbound: 2.2 m

def reefbound():
    """A guard the sea would not give back. One arm is still his. The other has become a reef."""
    skin = hide("Drowned", (.011, .014, .015), .44, bump=.9, scale=70, pale=(.034, .040, .042))
    reef = hide("Reef", (.014, .014, .014), .70, bump=.9, scale=70, pale=(.070, .068, .066))
    c = Clay((-.62, -.42, -.01), (.62, .42, 2.24), .0070)
    chain(c, [(.13, .02, .98), (.175, -.045, .54), (.18, .04, .14)], [.125, .084, .062], .05, 1)
    c.both(lambda s: ball((s * .185, .085, .36), (.068, .072, .125)), .04)
    c.both(lambda s: limb((s * .18, .05, .07), (s * .20, -.16, .05), .070, .055), .04)
    c.add(ball((0, .02, 1.02), (.205, .145, .13)), .05)
    chain(c, [(0, .02, 1.05), (0, .03, 1.26), (0, .02, 1.52)], [.165, .170, .205], .08)
    c.both(lambda s: ball((s * .115, -.105, 1.55), (.135, .085, .105), (8, 0, 0)), .05)
    c.both(lambda s: limb((s * .06, .05, 1.72), (s * .28, .04, 1.62), .080, .100), .06)
    c.both(lambda s: ball((s * .13, .13, 1.52), (.15, .08, .17)), .05)
    # Head: a sailor's hood of skin, heavy brow, face worn smooth by water.
    c.add(limb((0, .03, 1.70), (0, -.02, 1.84), .086, .078), .04)
    c.add(ball((0, -.02, 1.965), (.112, .130, .138)), .04)
    c.add(ball((0, -.085, 1.895), (.072, .072, .070)), .04)
    c.add(limb((-.055, -.128, 1.985), (.055, -.128, 1.985), .024, .024), .03)
    c.both(lambda s: ball((s * .044, -.150, 1.950), (.030, .032, .021)), .014, True)
    c.cut(limb((-.034, -.150, 1.880), (.034, -.150, 1.880), .004, .004), .012)
    c.add(limb((0, -.140, 1.965), (0, -.158, 1.915), .013, .019), .016)
    # His own arm.
    chain(c, [(.30, .04, 1.62), (.405, .06, 1.28), (.425, -.08, .98)], [.098, .074, .055], .04)
    c.add(ball((.385, -.02, 1.46), (.066, .075, .11)), .04)
    hand(c, (.425, -.08, .98), (.05, -.25, -.96), (-.4, -.9, .1), .145, 1, .55)
    chain(c, [(-.30, .04, 1.62), (-.42, .03, 1.36)], [.105, .13], .05)
    finish(c, "Reefbound", skin, lambda v: .0085 * fbm(v * [1, 1, .55], .06, 5, 7) - .0030 * cracks(v, .045, 5) ** 2 + .0045 * np.clip(noise(v, .017, 9) - .15, 0, 1))
    crust = Clay((-.52, -.34, .02), (.52, .34, 2.24), .0060)      # Barnacles: old wounds the sea has mended.
    body = bpy.data.objects["Reefbound"].data
    co, no = np.empty(len(body.vertices) * 3), np.empty(len(body.vertices) * 3)
    body.vertices.foreach_get("co", co)
    body.vertices.foreach_get("normal", no)
    co, no = co.reshape(-1, 3), no.reshape(-1, 3)
    centres = A([(-.20, -.12, 1.72), (-.05, -.13, 1.40), (.10, -.10, 2.06), (-.09, -.06, 2.04), (.36, 0, 1.62), (.17, -.10, .60), (-.18, -.10, .36), (-.14, .10, 1.62), (.12, -.13, 1.08), (.41, .02, 1.22)])
    reach = A([.20, .11, .085, .10, .12, .10, .10, .16, .07, .08])
    d = np.linalg.norm(co[:, None] - centres[None], axis=2) / reach
    near = np.where(d.min(1) < 1)[0]
    for i in RNG.choice(near, 330, replace=False):
        r = RNG.uniform(.008, .021) * (1.25 - .7 * d[i].min())
        crust.add(limb(co[i] - no[i] * r * .5, co[i] + no[i] * r * 1.0, r * 1.15, r * .68), .004)
        crust.cut(ball(co[i] + no[i] * r * 1.75, (r * .46,) * 3), .003)
    finish(crust, "Crust", reef, None, 1)
    # The reef: a wall of branching coral, plates and tube sponges, from shoulder to knee.
    c = Clay((-1.18, -.52, .34), (-.08, .46, 2.06), .0070)
    chain(c, [(-.34, .03, 1.60), (-.50, .0, 1.30), (-.575, -.06, .98), (-.585, -.09, .74)], [.135, .185, .215, .165], .06)
    tips = []
    for i in range(190):
        t = RNG.random() ** .85
        spine = A([-.36 - .24 * t ** .7, .02 - .10 * t, 1.66 - .92 * t])
        a, lift = RNG.uniform(0, 2 * math.pi), RNG.uniform(-.35, .9)
        out = A([math.cos(a) * .95 - .18, math.sin(a), lift])
        if out[0] > .55 and t < .8:
            continue
        out /= np.linalg.norm(out)
        r0 = .13 + .085 * math.sin(math.pi * min(1, t + .12))
        p, r = spine + out * r0 * .8, RNG.uniform(.020, .040)
        for step in range(RNG.integers(2, 5)):    # Knobbly branches.
            q = p + (out + RNG.normal(0, .38, 3) + (0, 0, .18)) * RNG.uniform(.035, .062)
            c.add(limb(p, q, r, r * .88), .012)
            p, r = q, r * .88
        c.add(ball(p, (r * 1.35,) * 3), .008)
        tips.append((p, r, out))
    for i, (z, w, y) in enumerate(((1.70, .20, .06), (1.52, .25, .10), (1.28, .27, .12), (1.02, .25, .10))):     # Shelf plates on the outside.
        c.add(ball((-.60 - .03 * i, y, z), (w, .22, .022), (6 * (-1) ** i, 16 + 4 * i, 12 * i)), .02)
    for p, r, out in tips[::3]:
        c.cut(ball(p + out * r * 1.1, (r * .62,) * 3), .005)      # Open mouths of the sponges.
    finish(c, "Reef", reef, lambda v: .0045 * fbm(v, .020, 3, 4) - .0040 * cracks(v, .026, 9), 1)
    polyps = glow("Polyps", (.05, .80, .66), 5)
    heart = A([-.52, -.20, 1.10])
    lit = sorted(tips[::3], key=lambda q: np.linalg.norm(q[0] - heart))[:14]
    for p, r, out in lit:      # One living patch.
        v, f = lathe([(.001, -.5), (.40, -.42), (.52, 0), (.38, .40), (.001, .52)], 20, 4)
        add("Polyp", v * r * 1.15 + p + out * r * .75, f, polyps)
    lamp(heart + (0, -.14, 0), (.08, .85, .70), 5, .08)
    eye = glow("Eye", (.05, .80, .66), 5)      # The same light looks out of his face: two sunken eyes under heavy lids.
    wet = hide("Wet", (.006, .008, .008), .10, bump=.05, pale=(.010, .012, .012))
    v, f = lathe([(.001, -1)] + [(math.sin(a), -math.cos(a)) for a in np.linspace(.12, math.pi - .12, 22)] + [(.001, 1)], 36, 1)
    for s in (1, -1):
        at, look = A([s * .044, -.127, 1.951]), A([s * .10, -1, -.06])
        look /= np.linalg.norm(look)
        turn = A(Vector((0, 0, 1)).rotation_difference(Vector(look)).to_matrix())
        add("Eyeball", v * .0225 @ turn.T + at, f, wet)
        iris, g = lathe([(.0042, -.0006), (.0098, -.0006), (.0106, .0006), (.0098, .0022), (.0046, .0030), (.0042, .0010)], 36, 2)
        add("Iris", iris @ turn.T + at + look * .0204, g, eye)
        for up, drop in ((1, .0085), (-1, .0120)):       # Lids.
            arc = [at + A([x * .031, -.0215 + .0100 * abs(x) ** 2, up * (drop * (1 - .75 * x * x)) + .002 * s * x]) for x in np.linspace(-1, 1, 9)]
            rope("Lid", bend(arc, 30), .0062, skin, 10, lambda t: .55 + .45 * np.sin(t * math.pi))
        lamp(at + look * .055, (.08, .85, .70), .055, .01)
    for k in range(17):        # Weed hangs from the brow and shoulders like wet hair.
        a = math.radians(15 + k * 15 + RNG.uniform(-5, 5))
        if k < 11:
            p = A([.108 * math.cos(a), -.02 + .125 * math.sin(a), 2.02])
        else:
            p = A([(-.26, -.20, .22, .28, .12, -.10)[k - 11], (.02, -.12, -.10, .02, .14, .15)[k - 11], 1.70])
        out = A([p[0], p[1] + .01, 0])
        out /= np.linalg.norm(out)
        drop = RNG.uniform(.22, .50)
        rope("Weed", bend([p, p + out * .035 + (0, 0, -.06), p + out * .055 + (.012, 0, -.06 - drop * .5), p + out * .045 + (RNG.uniform(-.03, .03), 0, -.06 - drop)]), .0125, skin, 8, lambda t: 1.1 - .95 * t)
    for k in range(4):
        x, z = (-.18, .10, .22, -.05)[k], (1.36, 1.18, 1.52, 1.66)[k]
        path = bend([(x, -.19, z), (x - .02, -.225, z - .16), (x + .03, -.20, z - .34), (x - .01, -.215, z - .50)])
        rope("Weed", path, .012, skin, 8, lambda t: 1.1 - .9 * t)
    return 2.16, (-.12, 0, 1.08)


# ---------------------------------------------------------------- 4. Palimpsest: 1.4 m at the shoulder, 2.5 m with its horns

def palimpsest():
    """The oldest beast: it was clay, then skin, then paper. Everything ever written is still on it, one text over another."""
    core = hide("Char", rough=.66, bump=.9, scale=80, pale=(.040, .038, .036))
    clay = hide("Tablet", (.013, .012, .011), .86, bump=1.0, scale=120, pale=(.075, .068, .060))
    page = hide("Page", (.011, .010, .010), .84, bump=.6, scale=260, pale=(.044, .040, .036))
    cord = hide("Cord", (.016, .015, .014), .85, bump=.8, scale=300, pale=(.06, .055, .05))
    c = Clay((-.46, -1.42, -.01), (.46, 1.10, 1.92), .0080)
    # A deep chest, a high arched neck, long thin legs and split hooves.
    chain(c, [(0, .50, 1.10), (0, .16, 1.04), (0, -.26, 1.08), (0, -.54, 1.22)], [.150, .135, .225, .165], .08)
    chain(c, [(0, -.52, 1.26), (0, -.74, 1.46), (0, -.86, 1.62)], [.150, .110, .092], .06)
    c.add(limb((0, -.88, 1.64), (0, -1.24, 1.40), .092, .044), .04)
    c.add(limb((0, -.94, 1.56), (0, -1.19, 1.38), .050, .026), .02)
    c.both(lambda s: ball((s * .070, -1.000, 1.605), (.024, .046, .021), (34, 0, s * 14)), .012, True)
    c.cut(limb((0, -1.10, 1.425), (0, -1.28, 1.335), .007, .009), .010)
    for s in (1, -1):
        chain(c, [(s * .13, -.36, 1.04), (s * .160, -.29, .70), (s * .145, -.40 + .05 * s, .40), (s * .145, -.36 + .06 * s, .11)], [.115, .058, .034, .028], .05)
        chain(c, [(s * .12, .46, 1.04), (s * .175, .33, .74), (s * .150, .62 - .05 * s, .46), (s * .150, .52 - .06 * s, .11)], [.145, .080, .038, .028], .05)
        for y in (-.36 + .06 * s, .52 - .06 * s):
            c.add(ball((s * .147, y + .006, .130), (.031, .036, .030)), .012)
            for t in (1, -1):        # The split hoof.
                c.add(limb((s * .147 + t * .013, y + .002, .100), (s * .147 + t * .025, y - .052, .020), .019, .024), .006)
            c.cut(limb((s * .147, y - .035, .085), (s * .147, y - .100, .0), .004, .011), .004)
        c.add(ball((s * .160, -.385, .690), (.040, .040, .052)), .02)
    for k in range(9):               # The ribs show, and between them the old writing.
        y = -.46 + .070 * k
        c.both(lambda s: limb((s * .10, y + .02, 1.24 - .010 * k), (s * (.232 - .010 * abs(k - 3)), y, 1.06), .013, .013), .010)
        c.both(lambda s: limb((s * (.232 - .010 * abs(k - 3)), y, 1.06), (s * .085, y - .03, .885), .013, .010), .010)
    finish(c, "Palimpsest", core, lambda v: .0060 * fbm(v * [1, .5, 1], .06, 3, 6) - .0030 * cracks(v, .060, 7), 1)
    hold = {}

    def touch(name, start, way):
        """Where a line from outside meets a sculpt, and which way that place faces."""
        from mathutils.bvhtree import BVHTree
        if name not in hold:
            hold[name] = BVHTree.FromObject(bpy.data.objects[name], bpy.context.evaluated_depsgraph_get())
        hit = hold[name].ray_cast(Vector(start), Vector(way).normalized(), 1.5)
        return (None, None) if hit[0] is None else (A(hit[0]), A(hit[1]))
    marks_v, marks_f = [], []

    def stroke(p, along, n, size):
        """One wedge pressed by a reed: a head and a thin tail."""
        n = n / np.linalg.norm(n)
        along = along - n * (along @ n)
        along /= np.linalg.norm(along)
        side, i = np.cross(n, along), len(marks_v) * 5
        marks_v.append(p + A([along * -.26 + side * .24, along * -.26 - side * .24, along * .04 + side * .060, along * .04 - side * .060, along * 1.0]) * size + n * .0022)
        marks_f.extend([(i, i + 1, i + 3), (i, i + 3, i + 2), (i + 2, i + 3, i + 4)])

    def sign(p, right, n, size):
        """An invented letter of two to four strokes."""
        n = n / np.linalg.norm(n)
        right = right - n * (right @ n)
        right /= np.linalg.norm(right)
        up = np.cross(n, right)
        for _ in range(RNG.integers(2, 5)):
            a = RNG.choice([0, 0, -90, -90, -45])
            d = right * math.cos(math.radians(a)) + up * math.sin(math.radians(a))
            stroke(p + (right * RNG.uniform(-.45, .30) + up * RNG.uniform(-.30, .45)) * size, d, n, size * RNG.uniform(.45, .80))
    # The face is a clay tablet, broken and tied on.
    c = Clay((-.20, -1.42, 1.22), (.20, -.76, 1.86), .0050)
    a, b = A([0, -.900, 1.790]), A([0, -1.300, 1.395])
    for x, w0, w1 in ((0, .034, .026), (.038, .031, .018), (.068, .024, .008)):
        c.both(lambda s: limb(a + (s * x, .0, -.10 * x), b + (s * x * .45, .035 * (x > 0), .0), w0, w1), .022)
    c.both(lambda s: ball((s * .066, -1.045, 1.640), (.027, .060, .027), (42, 0, s * 12)), .010, True)
    c.cut(limb((.090, -.93, 1.88), (.018, -1.03, 1.735), .022, .003), .006)           # A piece is missing from the brow.
    c.cut(limb((-.02, -1.34, 1.46), (-.055, -1.22, 1.52), .012, .002), .005)
    finish(c, "Tablet", clay, lambda v: .0030 * fbm(v, .03, 4, 2) - .0075 * np.clip(cracks(v, .085, 12) - .35, 0, 1), 1)
    slope = (b - a) / np.linalg.norm(b - a)
    front = A([0, -slope[2] * -1, slope[1] * -1]) * -1
    front = front if front[1] < 0 else -front
    for i in range(11):
        for x in (-.026, .0, .026):
            if (i > 7 and x) or RNG.random() < .10:
                continue
            q = a + slope * (.075 + .042 * i) + (x * (1 - .03 * i), 0, 0) + front * .3
            p, n = touch("Tablet", q, -front)
            if p is not None:
                sign(p, A([1., 0, 0]), n, .024)
    # Shoulder and hip tablets, like armour nobody remembers putting on.
    for s in (1, -1):
        for y, z, size, tilt in ((-.40, 1.13, .125, 8), (-.27, 1.00, .095, -14), (.42, 1.13, .125, 5), (.30, 1.02, .085, 16)):
            p, n = touch("Palimpsest", (s * .8, y, z), (-s, 0, -.12))
            if p is None:
                continue
            up = A([0, math.sin(math.radians(tilt)), 1.])
            up -= n * (up @ n)
            up /= np.linalg.norm(up)
            r = np.cross(up, n)
            v, f = [], []
            grid = 26

            def plate(u, w, p=p, r=r, up=up, n=n, size=size):
                x, zz = (u - .5) * 1.5, (w - .5) * 2.0
                return p + r * (x * size)[:, None] + up * (zz * size)[:, None] + n * (.030 - .030 * x ** 2 - .018 * zz ** 2 + .0035 * noise(np.stack([u, w, u * 0 + y], 1), .12, 4))[:, None]
            o = sheet("Plate", plate, grid, grid, clay, .024, lambda u, w, p, k=y: (np.abs(u - .5) + np.abs(w - .5) + .10 * noise(p, .035, 8) > .80) | (abs((u - .5) + .6 * (w - .42) + .05 * noise(p, .03, 3)) < .016))
            soft = o.modifiers.new("Edge", "BEVEL")
            soft.width, soft.segments = .004, 2
            for i in range(5):
                for j in range(3):
                    u, w = .30 + .20 * j, .76 - .13 * i
                    if abs(u - .5) + abs(w - .5) < .40 and abs((u - .5) + .6 * (w - .42)) > .07:
                        sign(plate(A([u]), A([w]))[0] + n * .0125, r, n, size * .19)
    # Horns: two rolled scrolls, long as a spear, swept back over the body like an ibex on an old cup.
    for s in (1, -1):
        path = bend([(s * .050, -.885, 1.735), (s * .095, -.905, 1.98), (s * .165, -.74, 2.28), (s * .235, -.40, 2.44), (s * .290, -.02, 2.37), (s * .320, .25, 2.11), (s * .330, .30, 1.86)], 220)
        way = np.gradient(path, axis=0)
        way /= np.linalg.norm(way, axis=1)[:, None]
        e = np.cross(way, (0, 1, .02 * s))
        e = np.cross(way, np.cross(way, (s * 1., 0, 0)))      # Points away from the body all along.
        e /= -np.linalg.norm(e, axis=1)[:, None]
        g = np.cross(way, e)
        size = lambda t: (.066 - .046 * t ** 1.15) * (1 + .11 * np.abs(np.sin(t * 34)) ** 6)

        def roll(u, w):
            i = np.minimum((u * 219).astype(int), 219)
            a = w * 2 * math.pi * 2.6 + u * 5 * s
            r = size(u) * (.62 + .38 * w)
            return path[i] + e[i] * (np.cos(a) * r)[:, None] + g[i] * (np.sin(a) * r)[:, None]
        sheet("Horn", roll, 220, 110, page, .0028, lambda u, w, p: (w > .80) & (noise(p, .030, 3 + s) * .6 + noise(p, .011, 5) * .25 + 3.4 * np.clip(w - .93, 0, 1) * 4 > .62))
        for t in (.035, .16, .30, .47, .64, .80, .93):          # Tied with cord, each knot a different hand.
            i = int(t * 219)
            q = np.linspace(0, 1, 40)
            for lift in (-.007, 0, .007):
                r = float(size(A([t]))[0]) * 1.06 + .003
                rope("Tie", path[i] + way[i] * lift + e[i] * (np.cos(q * 2 * math.pi) * r)[:, None] + g[i] * (np.sin(q * 2 * math.pi) * r)[:, None], .0036, cord, 6)
        for t, drop in ((.47, .22), (.64, .34), (.80, .26)):        # Seals hang from the ties.
            i = int(t * 219)
            p = path[i] - (0, 0, float(size(A([t]))[0]))
            rope("Thread", bend([p, p + (s * .006, .01, -drop * .5), p + (0, .015, -drop)], 16), .0022, cord, 5)
            v, f = lathe([(.001, -1), (.36, -1), (.42, -.92), (.42, .92), (.36, 1), (.001, 1)], 20, 4)
            add("Seal", v * .030 + p + (0, .015, -drop - .028), f, clay)
        for k in range(26):                                      # The writing runs up the horn.
            t = .06 + .034 * k
            i = min(218, int(t * 219))
            side = e[i] * .75 + A([0, -.65, 0]) * (1 if t < .5 else 0) + g[i] * .2
            side -= way[i] * (side @ way[i])
            side /= np.linalg.norm(side)
            if RNG.random() > .12:
                sign(path[i] + side * float(size(A([t]))[0]) * 1.03, way[i], side, .030 - .014 * t)
    # Pages laid like feathers, layer over layer, each curled by an old fire.
    count = 0

    def leaf(root, along, up, length, width, curl, seed, name="Leaf"):
        along, up = along / np.linalg.norm(along), up / np.linalg.norm(up)
        side = np.cross(along, up)
        side /= np.linalg.norm(side)

        def f(u, w):
            x = (w - .5) * width * (1 - .20 * u)
            lift = curl * u ** 2 + .16 * width * np.sin(w * math.pi) * (1 - u) + .010 * np.sin(u * 9 + w * 6 + seed)
            return root + along * (u * length)[:, None] + side * x[:, None] + up * lift[:, None]
        tear = lambda u, w, p: noise(p, .035, seed) * .5 + noise(p, .012, seed) * .22 + 2.6 * np.clip(u - .80, 0, 1) * 2 + 2.2 * np.clip(np.abs(w - .5) - .42, 0, 1) * 5 > .72
        sheet(name, f, 30, 20, page, .0026, tear)
        return f, side
    for row in range(17):
        t = row / 16
        y = -.86 + 1.46 * t
        z = np.interp(y, [-.88, -.72, -.54, -.26, .16, .50, .62], [1.70, 1.56, 1.385, 1.305, 1.175, 1.250, 1.20])
        r = np.interp(y, [-.88, -.72, -.54, -.26, .16, .50, .62], [.095, .115, .165, .215, .135, .150, .10])
        for k in range(-2, 3):
            a = k * .46 + RNG.normal(0, .08) + (.23 if row % 2 else 0)
            n = A([math.sin(a), 0, math.cos(a)])
            root = A([n[0] * r * .92, y + RNG.normal(0, .02), z - r + n[2] * r * .98])
            big = 1.65 if abs(k) <= 1 and t < .55 else 1.05
            leaf(root, A([n[0] * .25, 1, n[2] * (.75 if abs(k) <= 1 and t < .55 else .22)]) + RNG.normal(0, .10, 3), n, RNG.uniform(.19, .28) * big, RNG.uniform(.14, .20), RNG.uniform(.05, .14) * big, count)
            count += 1
    for s in (1, -1):
        leaf(A([s * .085, -.90, 1.67]), A([s * .85, .55, .10]), A([0, .3, 1]), .27, .11, -.05, count)       # Ears.
        for hip, z0 in ((-.33, .90), (.38, .92)):
            for i in range(4):
                for a in (-.9, .1, 1.1):
                    d = A([s * math.cos(a), math.sin(a), 0])
                    count += 1
                    leaf(A([s * .150, hip + (.05 if i % 2 else 0), z0 - .10 * i]) + d * (.075 - .010 * i), A([d[0] * .28, d[1] * .22 + .25, -1]), d, .20 - .014 * i, .12 - .010 * i, .045, count)

    def ribbon(points, width, seed, n=130, flat=(1., 0, 0)):
        """A long strip of an unrolled scroll."""
        path = bend(points, n)

        def f(u, w):
            i = np.minimum((u * (n - 1)).astype(int), n - 1)
            return path[i] + np.outer((w - .5) * width * (1 - .15 * u), flat) + np.outer(.012 * np.sin(u * 17 + seed + w * 2) * np.sin(math.pi * u), (0, .4, 1))
        sheet("Scroll", f, n, 16, page, .0026, lambda u, w, p: noise(p, .040, seed) * .4 + noise(p, .012, seed) * .22 + 4.2 * np.clip(np.abs(w - .5) - .40, 0, 1) + 1.4 * np.clip(u - .90, 0, 1) * 4 > .70)
        return path
    for k in range(7):       # A beard of strips under the jaw and down the neck.
        x, y, z = .052 * math.sin(k * 2.4), -1.12 + .085 * k, 1.42 - .022 * k
        drop = (.36, .52, .44, .60, .48, .40, .34)[k]
        ribbon([(x, y, z), (x * 1.3, y + .02, z - drop * .35), (x * 1.6, y - .02, z - drop * .7), (x * 1.5, y + .03, z - drop)], .050 + .010 * (k % 3), k, 60, A([.8, .6 * (-1) ** k, 0]))
    path = ribbon([(0, .56, 1.20), (.01, .74, 1.19), (.04, .93, .95), (.06, 1.00, .55), (.05, 1.07, .16), (.02, 1.26, .022), (-.06, 1.50, .020), (-.12, 1.74, .024)], .17, 30, 200)       # The tail is still being read.
    for i in range(24, 185, 6):
        way = path[i + 1] - path[i - 1]
        n = np.cross(way, (1, 0, 0)) * -1
        n = n / np.linalg.norm(n)
        for x in (-.042, .0, .042):
            if RNG.random() > .22:
                for face in (1, -1):
                    sign(path[i] + (x, 0, 0) + n * face * .008, A([1., 0, 0]), n * face, .026)
    end = path[-1] + (0, .02, .038)
    q = lambda u, w: end + np.stack([(w - .5) * .19, np.cos(u * 17 + 4.2) * (.012 + .030 * u), np.sin(u * 17 + 4.2) * (.012 + .030 * u)], 1)
    sheet("Roll", q, 160, 6, page, .0026)
    # Pages leave the back like smoke and take their words with them.
    for k in range(46):
        t = (k + .5) / 46
        a = t * 8.0
        p = A([math.sin(a) * (.08 + .42 * t), .16 + .95 * t + .22 * math.cos(a), 1.38 + 1.35 * t ** .85]) + RNG.normal(0, .030 + .085 * t, 3)
        along, up = RNG.normal(0, 1, 3) + (0, .6, .8), RNG.normal(0, 1, 3)
        length = RNG.uniform(.17, .30) * (1 - .55 * t)
        f, side = leaf(p, along, up, length, length * .72, .05 * (1 - t), 300 + k, "Loose")
        for _ in range(int(5 * (1 - t)) + 1):
            for face in (1, -1):
                u, w = A([RNG.uniform(.2, .7)]), A([RNG.uniform(.28, .72)])
                n = np.cross(f(u + .02, w)[0] - f(u, w)[0], f(u, w + .02)[0] - f(u, w)[0])
                n = n / np.linalg.norm(n) * face
                sign(f(u, w)[0] + n * .003, side, n, .020)
        if k > 8:
            sign(p + RNG.normal(0, .07, 3), RNG.normal(0, 1, 3), RNG.normal(0, 1, 3), .020)
    # The rib cage carries the oldest text.
    for s in (1, -1):
        for k in range(8):
            for j in range(6):
                p, n = touch("Palimpsest", (s * .8, -.425 + .070 * k, 1.135 - .040 * j), (-s, 0, 0))
                if p is not None and RNG.random() > .16:
                    sign(p + n * .001, A([0, s * 1., 0]), n, .025)
    fire = glow("Ink", (1, .50, .14), 3)      # Old fire: some lines burn, most only remember it.
    tree, wire = fire.node_tree.nodes, fire.node_tree.links.new
    spot, tone = tree.new("ShaderNodeTexNoise"), tree.new("ShaderNodeMapRange")
    spot.inputs["Scale"].default_value = 7
    tone.inputs[1].default_value, tone.inputs[2].default_value, tone.inputs[3].default_value, tone.inputs[4].default_value = .42, .70, .10, 7
    wire(tree.new("ShaderNodeTexCoord").outputs["Object"], spot.inputs["Vector"])
    wire(spot.outputs[0], tone.inputs[0])
    wire(tone.outputs[0], tree["Principled BSDF"].inputs["Emission Strength"])
    ink = add("Ink", np.concatenate(marks_v), np.array(marks_f), fire)
    ink.data.polygons.foreach_set("use_smooth", [False] * len(ink.data.polygons))
    lamp((.42, -.24, 1.02), (1, .60, .25), 1.6, .08)
    lamp((-.42, -.24, 1.02), (1, .60, .25), 1.6, .08)
    lamp((0, -1.34, 1.72), (1, .60, .25), .7, .05)
    return 2.10, (0, .16, 1.27)


# ---------------------------------------------------------------- 5. Stillheron: 2.8 m

def stillheron():
    """It stands in water that is not there and waits for the moment to come to it."""
    skin = hide("Lacquer", (.010, .011, .015), .22, bump=.15, scale=140, pale=(.032, .036, .046))
    quill = hide("Quill", (.010, .011, .014), .40, bump=.5, scale=300, pale=(.030, .033, .042))
    c = Clay((-.60, -.66, -.01), (.60, .62, 2.94), .0075)
    chain(c, [(.095, .04, 1.36), (.115, -.05, .74), (.105, .02, .05)], [.070, .036, .024], .04)                                # the leg it stands on
    chain(c, [(-.095, .04, 1.36), (-.135, -.30, 1.12), (-.110, .02, .80), (-.105, -.03, .72)], [.070, .038, .025, .020], .04)  # the one it holds up
    for (x, y, z), drop in (((.105, .02, .035), 0), ((-.105, -.03, .71), 1)):
        for a, length in ((-.42, .19), (0, .22), (.42, .19), (math.pi, .11)):
            d = A([math.sin(a), -math.cos(a), 0])
            e = A([x, y, z]) + d * length * (.55 if drop else 1) + ((0, 0, -.13) if drop else (0, 0, -.016))
            c.add(limb((x, y, z), e, .018, .008), .012)
    c.add(ball((0, .05, 1.42), (.120, .115, .11)), .04)
    chain(c, [(0, .05, 1.42), (0, .075, 1.66), (0, .035, 1.94)], [.095, .080, .112], .06)
    c.add(ball((0, -.045, 1.88), (.105, .070, .150)), .05)
    c.both(lambda s: limb((s * .04, .04, 2.03), (s * .205, .06, 1.99), .055, .048), .04)
    chain(c, [(.205, .06, 1.99), (.300, .16, 1.60), (.255, -.06, 1.27)], [.046, .032, .024], .03, 1)
    for s in (1, -1):
        hand(c, (s * .255, -.06, 1.27), (-s * .12, -.62, -.70), (-s * .7, -.5, .4), .105, s, .15)
    neck = bend([(0, .03, 2.02), (0, .055, 2.16), (0, .10, 2.32), (0, .03, 2.47), (0, -.09, 2.52)], 14)
    for a, b, k in zip(neck, neck[1:], range(13)):
        r = .066 - .0025 * k
        c.add(limb(a, b, r, r - .002), .02)
    c.add(ball((0, -.155, 2.535), (.064, .098, .064)), .035)
    c.add(limb((0, -.19, 2.535), (0, -.62, 2.445), .034, .0045), .03)                                                           # the bill
    c.cut(limb((0, -.235, 2.518), (0, -.62, 2.438), .0022, .0022), .005)
    c.both(lambda s: ball((s * .058, -.185, 2.552), (.013, .026, .010), (12, 0, 0)), .008, True)
    finish(c, "Stillheron", skin, lambda v: .0022 * fbm(v * [1, 1, .3], .05, 3, 3))
    count = 0

    def feather(root, tip, width, sag, seed):
        root, tip = A(root, float), A(tip, float)
        way = tip - root
        flat = np.cross(way, A([root[0], root[1] - .05, .05]) + 1e-6)
        flat /= np.linalg.norm(flat)
        out = np.cross(flat, way)
        out /= np.linalg.norm(out)
        if out @ A([root[0], root[1] - .04, 0]) < 0:
            out = -out

        def f(u, w):
            shape = np.sin(np.clip(u * .93 + .07, 0, 1) ** .62 * math.pi) ** .75
            x = (w - .5) * 2
            split = .012 * np.sin(u * 60 + np.abs(x) * 9) * np.abs(x)
            return root + way * (u + .035 * (1 - np.abs(x)) * u)[:, None] + flat * (x * width * shape + split)[:, None] + out * (sag * np.sin(u * math.pi) - .22 * width * x ** 2 * shape)[:, None]
        return sheet("Feather", f, 40, 11, quill, .0032)
    # A mantle of long blades, closed like a coat, open at the front.
    for ring, (z, n, length, r, w) in enumerate(((2.03, 13, .46, .15, .046), (1.97, 17, .66, .175, .050), (1.88, 19, .92, .165, .054), (1.74, 17, 1.16, .150, .056))):
        for i in range(n):
            a = math.radians(-62 + (304 - 0) * i / (n - 1))
            if -118 < math.degrees(a) % 360 - 360 < -62 and ring < 4:
                continue
            d = A([math.cos(a), math.sin(a)])
            flare = 1.55 + .22 * ring + .05 * math.sin(i * 5)
            root = (d[0] * r * 1.12, .04 + d[1] * r * .80, z)
            tip = (d[0] * r * flare * 1.1, .07 + d[1] * r * flare * 1.05, z - length * (1 + .05 * math.sin(i * 3.7 + ring)))
            feather(root, tip, w, .030, count)
            count += 1
    for k in range(5):        # Crest.
        path = bend([(0, -.115 + .012 * k, 2.585), (.012 * (k - 2), .03, 2.66 - .012 * k), (.030 * (k - 2), .22, 2.62 - .035 * k), (.045 * (k - 2), .40, 2.50 - .05 * k)])
        rope("Crest", path, .009, quill, 8, lambda t: 1.05 - t)
    # The light: a single drop, stopped in the air below the bill.
    c = Clay((-.06, -.70, 2.22), (.06, -.54, 2.46), .003)
    c.add(ball((0, -.622, 2.300), (.026, .026, .029)), .01)
    c.add(limb((0, -.622, 2.315), (0, -.622, 2.372), .015, .0008), .014)
    finish(c, "Drop", glow("Drop", (.42, .62, 1), 10))
    lamp((0, -.68, 2.31), (.45, .64, 1), 6, .03)
    return 2.74, (0, -.05, 1.38)


# ---------------------------------------------------------------- 6. Orrery: 2.4 m

def orrery():
    """A sky that ran down. The moons are dead, but nobody told them to stop circling."""
    skin = hide("Meteor", (.013, .012, .016), .36, .25, bump=.35, scale=90, pale=(.042, .040, .050))
    cloth = hide("Shroud", (.011, .010, .014), .72, bump=.4, scale=380, sheen=.12, pale=(.026, .023, .033))
    rock = hide("Moon", (.016, .016, .018), .85, bump=.9, scale=26, pale=(.060, .058, .064))
    c = Clay((-.66, -.52, .50), (.66, .42, 2.44), .0070)
    chain(c, [(0, .03, 1.18), (0, .05, 1.42)], [.078, .070], .05)
    c.both(lambda s: limb((s * .03, .085, 1.40), (s * .10, .085, 1.86), .046, .062), .04)
    c.add(ball((0, .035, 1.95), (.205, .110, .070)), .05)
    c.both(lambda s: limb((s * .09, .03, 1.98), (s * .285, .04, 1.94), .064, .070), .04)
    c.both(lambda s: ball((s * .30, .04, 1.95), (.090, .080, .070)), .03)
    for i, z in enumerate((1.80, 1.69, 1.58, 1.48)):            # Open ribs around the hollow.
        w = (.170, .165, .145, .112)[i]
        for s in (1, -1):
            pts = [(s * w * math.sin(a), .06 - (.17 - .02 * i) * (1 - math.cos(a)) * .62, z - .035 * math.sin(a / 2)) for a in np.linspace(.35, 2.55, 12)]
            for p, q, k in zip(pts, pts[1:], range(11)):
                c.add(limb(p, q, .020 - .0009 * k, .019 - .0009 * k), .012)
    chain(c, [(.30, .04, 1.94), (.50, .06, 1.66), (.545, -.17, 1.48)], [.055, .038, .030], .03, 1)
    for s in (1, -1):
        hand(c, (s * .545, -.17, 1.48), (s * .02, -.82, .30), (0, .3, .9), .118, s, .18)
    c.add(limb((0, .02, 1.98), (0, -.01, 2.10), .046, .040), .03)
    # Head: an eclipse. A black globe with a smaller one standing in front of it.
    c.add(ball((0, -.01, 2.225), (.130, .130, .130)), .015)
    c.cut(ball((0, -.115, 2.235), (.098, .070, .098)), .008)
    finish(c, "Orrery", skin, lambda v: .0040 * fbm(v, .055, 4, 5) - .0042 * cracks(v, .085, 3) ** 1.4)
    violet = glow("Eclipse", (.46, .25, 1), 9)

    def globe(name, at, r, mat, rough, seed, n=64):
        v, f = lathe([(math.sin(a) * 1.0, -math.cos(a)) for a in np.linspace(.001, math.pi - .001, n // 2)], n, 1)
        dirs = v / np.linalg.norm(v, axis=1, keepdims=True)
        push = np.zeros(len(v))
        if rough:
            g = np.random.default_rng(seed)
            push = .10 * fbm(dirs * 1.3 + seed, .9, 4, seed)
            for _ in range(16):         # Craters.
                q = g.normal(size=3)
                q /= np.linalg.norm(q)
                d, size = np.linalg.norm(dirs - q, axis=1), g.uniform(.14, .42)
                push += rough * size * (np.where(d < size, -(1 - (d / size) ** 2) * .32, 0) + .13 * np.exp(-(((d - size) / (size * .20)) ** 2)))
        add(name, dirs * (r * (1 + push))[:, None] + at, f, mat)
    globe("Corona", A([0, -.052, 2.235]), .086, violet, 0, 1)
    globe("Eclipse Moon", A([.004, -.112, 2.236]), .080, skin, .15, 2, 96)
    globe("Core", A([0, -.02, 1.66]), .082, rock, .5, 4, 96)
    lamp((0, -.20, 2.235), (.50, .30, 1), 4, .03)
    # The shroud: robe-like from the waist, wound by its own gravity into a point above the ground.
    def robe(u, w):
        a = w * 2 * math.pi
        z = 1.40 - 1.22 * u
        r = np.interp(u, [0, .10, .34, .68, 1], [.080, .150, .235, .150, .010])
        turn = a + 2.6 * u ** 1.5
        fold = 1 + (.13 * np.sin(5 * a) + .07 * np.sin(11 * a + 6 * u)) * np.clip(u * 3, 0, 1)
        return np.stack([r * fold * np.cos(turn), .04 + r * fold * np.sin(turn) * .85, z + .02 * np.sin(5 * a) * u], 1)
    sheet("Robe", robe, 150, 220, cloth, .006, lambda u, w, p: (noise(p, .07, 3) > .80) & (u > .45))
    for k in range(7):
        a = k * .9
        path = bend([(.10 * math.cos(a), .04 + .10 * math.sin(a), 1.32), (.26 * math.cos(a + .5), .05 + .25 * math.sin(a + .5), 1.08), (.33 * math.cos(a + 1.2), .05 + .30 * math.sin(a + 1.2), .80), (.18 * math.cos(a + 2.1), .05 + .17 * math.sin(a + 2.1), .50), (.06 * math.cos(a + 3), .05 + .06 * math.sin(a + 3), .20)], 70)
        sheet("Band", lambda u, w, path=path: path[(u * 69).astype(int)] + (w - .5)[:, None] * A([0, .01, .085]) * (1 - .8 * u[:, None]), 70, 6, cloth, .004)
    # Dead moons, each on its own slope, and the grit that follows them. No rings: only what still falls.
    for k, (radius, tilt, start, size) in enumerate(((.62, .34, 3.75, .095), (.74, -.26, 5.55, .062), (.70, .55, .75, .078), (.88, .12, 4.75, .042), (.80, -.48, 2.35, .052))):
        def at(a):
            return A([radius * math.cos(a), .02 + radius * math.sin(a) * .80, 1.74 + radius * tilt * math.sin(a + k)])
        globe("Dead Moon", at(start), size, rock, .8, 10 + k, 72)
        g = np.random.default_rng(k)
        for j in range(46):
            back = .10 + g.random() ** 1.6 * 1.15
            p = at(start - back) + g.normal(0, .010 + .016 * back, 3)
            globe("Grit", p, g.uniform(.003, .0105) * (1.25 - .8 * back / 1.25), rock, .4, j, 10)
    return 2.40, (0, 0, 1.30)


# ---------------------------------------------------------------- 7. Old Night: 3.6 m

def oldnight():
    """What the dark was before anyone owned it. A mountain that is only a cloak, and one star inside it."""
    cloth = hide("Night", (.0095, .0090, .0105), .68, bump=.45, scale=140, sheen=.12, pale=(.028, .025, .029))
    skin = hide("Stone", (.012, .011, .012), .34, bump=.4, scale=60, pale=(.040, .036, .038))
    c = Clay((-1.62, -1.12, -.02), (1.62, 1.22, 3.78), .0150)
    keys = [(0, .10, 1.36, 1.02), (.5, .08, 1.10, .84), (1.2, .06, .84, .62), (2.0, .05, .74, .48), (2.55, .04, .66, .40), (2.86, .02, .44, .32), (3.05, .0, .25, .24)]
    zs = [k[0] for k in keys]

    def cloak(p):
        z = np.clip(p[..., 2], 0, 3.05)
        cy, rx, ry = (np.interp(z, zs, [k[i] for k in keys]) for i in (1, 2, 3))
        x, y = p[..., 0], p[..., 1] - cy
        a = np.arctan2(y / ry, x / rx)
        low = np.clip((3.0 - z) / 1.9, 0, 1)
        fold = low ** .75 * (.110 * np.sin(7 * a + .9 * np.sin(z * 1.7)) + .060 * np.sin(13 * a + 1.3 * z) + .026 * np.sin(29 * a - z)) + .30 * np.clip(.45 - z, 0, 1) ** 1.6
        r = np.sqrt((x / rx) ** 2 + (y / ry) ** 2) / (1 + fold)
        return np.maximum((r - 1) * np.minimum(rx, ry) * .8, p[..., 2] - 3.05)
    c.add((cloak, A([-1.60, -1.10, -.02]), A([1.60, 1.20, 3.06])), .02)
    c.both(lambda s: ball((s * .56, .03, 2.52), (.30, .30, .23), (0, s * 20, 0)), .16)
    c.add(ball((0, -.02, 3.16), (.315, .36, .42)), .14)                       # hood
    c.add(limb((0, .10, 3.45), (0, .30, 3.66), .17, .03), .12)                # its peak falls back
    c.add(limb((0, -.24, 3.40), (0, -.33, 3.33), .16, .10), .10)
    c.cut(ball((0, -.36, 3.09), (.205, .34, .285)), .045)                     # the hollow
    c.cut(ball((0, -.72, 1.05), (.16, .40, 1.15)), .10)                       # the cloak parts, on nothing
    finish(c, "Old Night", cloth, lambda v: .010 * fbm(v * [1.4, 1.4, .35], .16, 4, 8) + .004 * fbm(v * [1, 1, .3], .045, 2, 3))
    # Hands as long as a man, held low and open.
    c = Clay((-1.10, -1.22, .74), (1.10, -.10, 2.12), .0085)
    for s in (1, -1):
        chain(c, [(s * .66, -.22, 2.02), (s * .80, -.42, 1.66), (s * .74, -.70, 1.40)], [.085, .066, .056], .05)
        hand(c, (s * .74, -.70, 1.40), (-s * .16, -.50, -.72), (-s * .75, -.35, .5), .31, s, .12, .012)
    finish(c, "Hands", skin, lambda v: .0050 * fbm(v * [1, 1, .5], .07, 4, 4) - .0045 * cracks(v, .12, 6) ** 1.5)
    for s in (1, -1):        # Wide sleeves.
        def sleeve(u, w, s=s):
            a = w * 2 * math.pi
            path = bend([(s * .52, -.02, 2.46), (s * .72, -.20, 2.12), (s * .82, -.42, 1.80), (s * .84, -.56, 1.56)], 600)[(u * 599).astype(int)]
            r = np.interp(u, [0, .5, 1], [.20, .20, .285]) * (1 + (.10 * np.sin(6 * a) + .05 * np.sin(13 * a)) * u)
            return path + np.stack([r * np.cos(a) * .95, r * np.sin(a) * .62 - .10 * u, r * np.sin(a) * .75 - .22 * u ** 2 * (np.sin(a) < 0) * np.abs(np.sin(a))], 1)
        sheet("Sleeve", sleeve, 90, 150, cloth, .014, lambda u, w, p: noise(p, .05, 2) * .5 + 12 * np.clip(u - .93, 0, 1) > .62)
    # One star, very far inside.
    star = glow("Star", (1, .10, .07), 26)
    v, f = lathe([(.0005, -1), (.7, -.7), (1, 0), (.7, .7), (.0005, 1)], 24, 4)
    add("Star", v * .017 + A([0, -.12, 3.13]), f, star)
    for k in range(4):
        d = A([math.cos(k * math.pi / 2), 0, math.sin(k * math.pi / 2)])
        rope("Ray", np.linspace(0, 1, 12)[:, None] * d * (.085 if k % 2 else .055) + A([0, -.125, 3.13]), .0052, star, 6, lambda t: (1 - t) ** 1.6 + .02)
    lamp((0, -.20, 3.12), (1, .16, .11), .7, .04)
    return 3.66, (0, -.1, 1.78)


# Kitewright stands in cold light with no warm lamp near it.
MOOD = {"kitewright": ((.42, .58, 1), (.40, .55, 1), (.50, .68, 1), (.46, .60, 1), 1.05)}
BEINGS = {f.__name__: f for f in (flicker, kitewright, reefbound, palimpsest, stillheron, orrery, oldnight)}


def main():
    name, out = sys.argv[1], pathlib.Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    quick = "--quick" in sys.argv
    bpy.ops.wm.read_factory_settings(use_empty=True)
    height, middle = BEINGS[name]()
    graph = bpy.context.evaluated_depsgraph_get()
    total = 0
    for o in bpy.data.objects:
        if o.type == "MESH":
            m = o.evaluated_get(graph).to_mesh()
            m.calc_loop_triangles()
            total += len(m.loop_triangles)
    print(f"{name} {total:,} triangles, {height} m", flush=True)
    path = out / f"{name}_v01.blend"
    while path.exists():     # Never over the only copy.
        path = path.with_name(f"{name}_v{int(path.stem[-2:]) + 1:02}.blend")
    if not quick:
        bpy.ops.wm.save_as_mainfile(filepath=str(path))
    from look import portrait
    yaw = {"palimpsest": 48, "reefbound": 14, "stillheron": 40}.get(name, 26)
    wide = {"palimpsest": 1.36, "kitewright": 1.17, "oldnight": 1.12, "orrery": 1.05}.get(name, 1.0)
    portrait(str(out / f"{name}.png"), middle, height * 2.55 * wide, yaw, (520, 640) if quick else (1000, 1230), samples=14 if quick else 44, span=height, lens=70, key=.95, mood=MOOD.get(name),
             floor=(.010, .012, .018) if name in MOOD else (.022, .024, .034))


if __name__ == "__main__":
    main()
    sys.stdout.flush()
    os._exit(0)
