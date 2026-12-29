"""Kian Daryan, the night-shift lamp mender: design sculpt.

  python Tools/sculpt_kian.py OUT_FOLDER [voxel]     needs bpy, numpy, scipy, scikit-image

Front is -Y, Z is up, metres, 1.80 m tall. An original character: long oilcloth coat, scarf over the mouth,
a hooked lamp pole on his back, and one small ember lamp at the chest strap. Everything else on him is dark.
"""
import math
import os
import pathlib
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from scipy.interpolate import PchipInterpolator

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from sculpt_kit import Clay, ball, fbm, lathe, limb, noise, relax, rounded, tube  # noqa: E402

RNG = np.random.default_rng(12)


def loft(keys, power=2.3, folds=None):
    """A soft tube along Z. keys: z -> (x middle, y middle, half width, half depth). folds(angle, z) scales the size."""
    zs = sorted(keys)
    curve = PchipInterpolator(zs, [keys[z] for z in zs], extrapolate=True)
    wide = max(k[2] for k in keys.values()) * 1.3
    deep = max(k[3] for k in keys.values()) * 1.3
    low, high = np.array([-wide, -deep + min(k[1] for k in keys.values()), zs[0]]), np.array([wide, deep + max(k[1] for k in keys.values()), zs[-1]])

    def f(p):
        z = np.clip(p[..., 2], zs[0], zs[-1])
        c = curve(z)
        x, y = p[..., 0] - c[..., 0], p[..., 1] - c[..., 1]
        rx, ry = c[..., 2], c[..., 3]
        if folds is not None:
            s = 1 + folds(np.arctan2(y, x), z)
            rx, ry = rx * s, ry * s
        r = (np.abs(x / rx) ** power + np.abs(y / ry) ** power + 1e-12) ** (1 / power)
        side = (r - 1) * np.minimum(rx, ry)
        return np.maximum(side, np.maximum(zs[0] - p[..., 2], p[..., 2] - zs[-1]))
    return f, low, high


def shell(shape, thick):
    f, low, high = shape
    return (lambda p: np.abs(f(p) + thick / 2) - thick / 2), low, high


def slab(test, low, high):
    return test, np.array(low, float), np.array(high, float)


def head(voxel):
    c = Clay((-.12, -.15, 1.42), (.12, .14, 1.84), voxel)
    c.add(ball((0, .014, 1.716), (.077, .096, .086)), .02)
    c.add(ball((0, -.026, 1.658), (.061, .068, .083)), .03)
    c.add(ball((0, -.036, 1.606), (.048, .054, .036)), .025)
    c.both(lambda s: limb((s * .062, .004, 1.655), (s * .030, -.066, 1.592), .014, .012), .025)      # jaw line
    c.both(lambda s: ball((s * .043, -.056, 1.664), (.021, .021, .015), (0, s * 14, 0)), .022)       # cheekbone
    c.both(lambda s: limb((s * .012, -.088, 1.704), (s * .049, -.071, 1.707), .0085, .0075), .012)   # brow
    c.both(lambda s: ball((s * .031, -.094, 1.686), (.019, .015, .012)), .011, True)                 # socket
    c.both(lambda s: ball((s * .031, -.0735, 1.686), (.0150, .0150, .0145)), .004)                   # lids...
    c.both(lambda s: ball((s * .0315, -.093, 1.6846), (.0136, .016, .0043), (0, s * -8, 0)), .0022, True)   # ...and the opening
    c.add(limb((0, -.085, 1.700), (0, -.107, 1.660), .0070, .0100), .010)                            # nose
    c.add(ball((0, -.108, 1.655), (.0105, .0105, .0090)), .006)
    c.both(lambda s: ball((s * .0115, -.099, 1.6515), (.0075, .0095, .0068)), .005)
    c.both(lambda s: ball((s * .0065, -.104, 1.6455), (.0035, .0050, .0040)), .003, True)
    c.both(lambda s: ball((s * .078, .014, 1.677), (.0075, .019, .031), (12, s * -14, 0)), .006)
    c.both(lambda s: ball((s * .086, .008, 1.681), (.0055, .011, .019), (12, s * -14, 0)), .004, True)
    c.add(limb((0, .022, 1.44), (0, -.002, 1.62), .060, .054), .03)
    return c.mesh()


def hair(voxel):
    c = Clay((-.14, -.16, 1.60), (.14, .16, 1.88), voxel)
    c.add(ball((0, .022, 1.726), (.080, .097, .084)), .01)
    c.cut(slab(lambda p: (p[..., 2] - (1.742 + .10 * np.clip(-p[..., 1] - .055, -.2, .1) - 1.05 * np.clip(p[..., 1] + .03, 0, .2))), (-.14, -.16, 1.60), (.14, .16, 1.88)), .006)
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(520):   # Locks swept back and to his left, a few falling over the brow.
        up = 1 - i / 520 * 1.18
        a = i * golden
        flat = math.sqrt(max(0, 1 - up * up))
        n = np.array([math.cos(a) * flat, math.sin(a) * flat, up])
        root = np.array([0, .020, 1.722]) + n * (.074, .092, .082)
        if root[2] < 1.738 - 1.0 * max(-.0, root[1] + .03) or (n[1] < -.62 and up < .42):
            continue
        sweep = np.array([.34 + .35 * n[0], .95, .05]) + n * .26 + RNG.normal(0, .15, 3)
        if n[1] < -.45:
            sweep = np.array([.55 + .5 * n[0], -.25, -.10 + .5 * up]) + n * .28 + RNG.normal(0, .16, 3)
        sweep /= np.linalg.norm(sweep)
        length = RNG.uniform(.028, .050)
        mid = root + sweep * length * .55 + n * .010
        tip = mid + (sweep + np.array([0, .1, -.42])) * length * .55
        c.add(limb(root, mid, .0098, .0072), .006)
        c.add(limb(mid, tip, .0075, .0016), .004)
    for s in (1, -1):
        for t in np.linspace(0, 1, 9):   # Eyebrows.
            p = np.array([s * (.013 + .037 * t), -.0965 + .0235 * t ** 1.6, 1.7065 + .006 * math.sin(t * 2.4)])
            c.add(limb(p, p + np.array([s * .009, .003, .0018]), .0032 - .0012 * t, .0014), .002)
    return c.mesh()


ELBOW, WRIST = np.array([.345, .035, 1.205]), np.array([.445, -.045, .985])
SHOULDER = np.array([.180, .012, 1.448])


def coat(voxel):
    c = Clay((-.60, -.34, .40), (.60, .36, 1.66), voxel)

    def folds(a, z):
        low = np.clip((1.02 - z) / .55, 0, 1)
        return low * (.055 * np.sin(5 * a + 1.3 + 2 * z) + .035 * np.sin(9 * a - 2.1 * z + .4)) * (.4 + .6 * low)
    body = loft({.44: (0, .030, .285, .235), .70: (0, .026, .238, .195), .95: (0, .020, .190, .150), 1.06: (0, .018, .176, .140), 1.22: (0, .010, .196, .148),
                 1.36: (0, .008, .205, .142), 1.47: (0, .014, .150, .110), 1.53: (0, .018, .080, .080)}, 2.35, folds)
    c.add(shell(body, .013), .004)
    c.add(loft({1.00: (0, .018, .178, .138), 1.22: (0, .010, .193, .145), 1.36: (0, .008, .202, .139), 1.47: (0, .014, .147, .107), 1.53: (0, .018, .078, .078)}), .01)
    c.both(lambda s: limb((s * .075, .02, 1.50), SHOULDER * (s, 1, 1), .050, .070), .05)
    c.both(lambda s: limb(SHOULDER * (s, 1, 1), ELBOW * (s, 1, 1), .076, .060), .03)
    c.both(lambda s: limb(ELBOW * (s, 1, 1), WRIST * (s, 1, 1), .060, .052), .03)
    c.both(lambda s: limb((WRIST + (ELBOW - WRIST) * .20) * (s, 1, 1), (WRIST + (ELBOW - WRIST) * .02) * (s, 1, 1), .062, .064), .006)      # turned-back cuff
    c.both(lambda s: limb(WRIST * (s, 1, 1), (WRIST - (ELBOW - WRIST) * .5) * (s, 1, 1), .050, .050), .003, True)
    c.both(lambda s: ball((s * .105, .035, 1.455), (.100, .100, .030), (0, s * 16, 0)), .02)                                                # shoulder cape
    # The front hangs open: a narrow V at the chest, a wide one from the belt down.
    c.cut(slab(lambda p: np.maximum(np.abs(p[..., 0] + .012) - (.018 + .20 * np.clip(p[..., 2] - 1.17, 0, 1) + .16 * np.clip(1.02 - p[..., 2], 0, 1)), p[..., 1] + .02), (-.3, -.34, .40), (.3, .0, 1.62)), .010)
    # Lapels and a raised collar.
    for s in (1, -1):
        for i in range(11):
            t = i / 10
            z = 1.17 + .29 * t
            x = s * (.030 + .20 * (z - 1.17) + .030 * math.sin(t * math.pi) + .006) - .012
            c.add(ball((x, -.146 + .055 * t ** 2.2, z), (.034 + .012 * math.sin(t * 2.6), .011, .026), (0, s * -12, s * 16)), .012)
    ring = np.linspace(-2.25, 2.25, 40)
    for a in ring:
        lean = .012 * math.cos(a)
        c.add(limb((.092 * math.sin(a), .022 + .088 * math.cos(a), 1.475 + .012 * math.cos(a)), (.108 * math.sin(a), .026 + .106 * math.cos(a) + lean, 1.575 + .022 * math.cos(a)), .0085, .0075), .006)
    # A vent up the back.
    c.cut(slab(lambda p: np.maximum(np.abs(p[..., 0]) - (.004 + .06 * np.clip(.80 - p[..., 2], 0, 1)), .06 - p[..., 1]), (-.1, .06, .40), (.1, .36, .80)), .006)
    v, t = c.mesh()
    v = relax(v, t, 2)
    # Cloth: long soft creases, tighter where the arm bends and the belt pulls.
    side = np.sign(v[:, 0])
    arm = np.clip((np.abs(v[:, 0]) - .20) / .05, 0, 1)
    m = v * (side[:, None] * [1, 0, 0] + [0, 1, 1])
    near = np.exp(-((np.linalg.norm(m - ELBOW, axis=1) / .085) ** 2))
    along = (m - SHOULDER) @ ((WRIST - SHOULDER) / np.linalg.norm(WRIST - SHOULDER))
    wrinkle = .0042 * near * np.sin(along * 190 + 7 * m[:, 1] * 10 + 1.5 * side) + arm * .0030 * fbm(v * [1, 1, 2.3], .055, 2, 3)
    belt = np.exp(-((v[:, 2] - 1.06) / .07) ** 2) * (1 - arm)
    wrinkle += belt * .0040 * np.sin(np.arctan2(v[:, 1], v[:, 0]) * 26 + 40 * noise(v, .10, 5) * .1)
    wrinkle += (1 - arm) * .0050 * fbm(v * [1.6, 1.6, .55], .085, 2, 9)
    from sculpt_kit import normals
    return v + normals(v, t) * wrinkle[:, None], t


def legs(voxel):
    c = Clay((-.26, -.20, .10), (.26, .22, 1.10), voxel)
    c.add(ball((0, .018, .97), (.158, .118, .12)), .02)
    c.both(lambda s: limb((s * .085, .015, .92), (s * .105, -.005, .50), .092, .066), .035)
    c.both(lambda s: limb((s * .105, -.005, .50), (s * .118, .022, .16), .066, .060), .03)
    c.both(lambda s: ball((s * .105, -.040, .515), (.052, .034, .062)), .02)        # knee patch
    c.both(lambda s: ball((s * .113, .045, .36), (.056, .055, .10)), .03)
    v, t = c.mesh()
    v = relax(v, t, 2)
    from sculpt_kit import normals
    knee = np.exp(-((v[:, 2] - .47) / .07) ** 2)
    low = np.exp(-((v[:, 2] - .24) / .07) ** 2)
    ridge = np.sin(v[:, 2] * 155 + 5 * noise(v, .06, 2))
    return v + normals(v, t) * ((knee * .0045 + low * .0060) * ridge + .004 * fbm(v * [1.5, 1.5, .6], .07, 2, 21))[:, None], t


def boots(voxel):
    c = Clay((-.25, -.26, -.005), (.25, .16, .30), voxel)
    for s in (1, -1):
        c.add(limb((s * .118, .030, .10), (s * .118, .026, .255), .060, .066), .03)
        c.add(limb((s * .120, .035, .062), (s * .130, -.115, .050), .050, .050), .03)
        c.add(ball((s * .131, -.140, .052), (.052, .068, .044)), .02)
        c.add(ball((s * .124, -.030, .092), (.045, .085, .045), (22, 0, 0)), .03)
        c.add(limb((s * .118, .026, .245), (s * .118, .026, .262), .071, .071), .006)      # top roll
        c.cut(slab(lambda p: p[..., 2] - .024, (s * .125 - .1, -.26, -.005), (s * .125 + .1, .16, .03)), .004)
        sole = loft({.002: (0, 0, .054, .134), .034: (0, 0, .057, .138)}, 2.6)
        f, low, high = sole
        c.add((lambda p, s=s: f(p - np.array([s * .125, -.056, 0])), low + [s * .125, -.056, 0], high + [s * .125, -.056, 0]), .002)
        c.cut(slab(lambda p: np.maximum(np.abs(p[..., 1] - .012) - .022, p[..., 2] - .010), (s * .125 - .08, -.03, -.005), (s * .125 + .08, .05, .02)), .003)     # heel break
        for i in range(6):
            z, y = .112 + i * .022, -.040 + .0095 * i * .3 + (.026 if i > 1 else .012 * i) + i * .001
            c.add(limb((s * .118 - .026, y - .010, z), (s * .118 + .026, y - .010, z + .006), .0042, .0042), .002)
    return c.mesh()


def gloves(voxel):
    c = Clay((-.62, -.24, .72), (.62, .10, 1.04), voxel)
    down = (WRIST - ELBOW) / np.linalg.norm(WRIST - ELBOW)
    down = down + np.array([-.10, .02, -.22])
    down /= np.linalg.norm(down)
    front = np.array([-.35, -1, 0.]) - down * (np.array([-.35, -1, 0.]) @ down)
    front /= np.linalg.norm(front)
    palm_in = np.cross(down, front)
    for s in (1, -1):
        def at(d, f, p):
            q = WRIST + down * d + front * f + palm_in * p
            return q * (s, 1, 1)
        c.add(limb(at(-.045, 0, 0), at(.012, 0, 0), .036, .029), .01)
        c.add(limb(at(.022, .018, 0), at(.082, .024, .002), .021, .019), .02)
        c.add(limb(at(.022, -.014, 0), at(.080, -.026, .002), .021, .018), .02)
        for i, (f, length) in enumerate(((.031, .074), (.011, .082), (-.010, .076), (-.029, .060))):
            bend = .20 + .10 * i
            joint = at(.086 + length * .48, f * 1.04, .008 + bend * .030)
            c.add(limb(at(.078, f * .92, 0), joint, .0112, .0100), .006)
            c.add(limb(joint, at(.086 + length * .96, f * 1.02, .014 + bend * .125), .0102, .0078), .004)
        c.add(limb(at(.018, .026, .006), at(.052, .054, .016), .0155, .0125), .012)
        c.add(limb(at(.052, .054, .016), at(.088, .060, .026), .0122, .0092), .005)
    v, t = c.mesh()
    return relax(v, t, 1), t


def scarf(voxel):
    c = Clay((-.20, -.22, 1.02), (.20, .18, 1.68), voxel)
    for ring_, (z, wide, thick, seed) in enumerate(((1.505, .098, .030, 0), (1.552, .088, .029, 1), (1.602, .078, .024, 2))):
        for i in range(56):
            a0, a1 = [k / 56 * 2 * math.pi for k in (i, i + 1)]

            def p(a):
                front = max(0, -math.sin(a))
                return ((wide + .004 * math.sin(3 * a + seed)) * math.cos(a), .008 - .004 * ring_ + (wide + .010 + .010 * front) * math.sin(a), z + .010 * math.sin(a * 2 + seed) + (.022 - .006 * ring_) * front ** 2 - .016 * (1 - front) * (ring_ == 2))
            c.add(limb(p(a0), p(a1), thick, thick), .010)
    for (x0, y0), (x1, y1), z1 in (((.050, -.118), (.062, -.168), 1.14), ((.030, -.120), (.024, -.172), 1.21)):
        for k in range(-2, 3):
            c.add(limb((x0 + k * .010, y0, 1.50), (x0 * .5 + x1 * .5 + k * .015, (y0 + y1) / 2 - .020, 1.36), .017, .014), .012)
            c.add(limb((x0 * .5 + x1 * .5 + k * .015, (y0 + y1) / 2 - .020, 1.36), (x1 + k * .018, y1, z1), .014, .012), .012)
    v, t = c.mesh()
    v = relax(v, t, 2)
    from sculpt_kit import normals
    a = np.arctan2(v[:, 1], v[:, 0])
    ring = np.clip((v[:, 2] - 1.45) / .05, 0, 1)
    knit = np.sin(v[:, 2] * 330 + 3 * np.sin(a * 3)) * ring + np.sin(v[:, 0] * 420) * (1 - ring)
    return v + normals(v, t) * (.0045 * fbm(v * [.6, .6, 2.0], .045, 2, 40) + .0011 * knit)[:, None], t


# ---------------------------------------------------------------- Blender

def paint(name, color, rough, metal=0.0, bump=0.0, scale=300.0, glow=None, sheen=0.0, sub=0.0, coat_=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    b = nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = rough, metal
    b.inputs["Sheen Weight"].default_value, b.inputs["Subsurface Weight"].default_value, b.inputs["Coat Weight"].default_value = sheen, sub, coat_
    b.inputs["Subsurface Radius"].default_value, b.inputs["Subsurface Scale"].default_value = (1, .35, .2), .012
    place = nodes.new("ShaderNodeTexCoord")
    broad = nodes.new("ShaderNodeTexNoise")
    broad.inputs["Scale"].default_value, broad.inputs["Detail"].default_value = 9, 6
    links.new(place.outputs["Object"], broad.inputs["Vector"])
    ramp = nodes.new("ShaderNodeMapRange")   # Wear: some places rubbed shiny, some dusty.
    ramp.inputs[1].default_value, ramp.inputs[2].default_value, ramp.inputs[3].default_value, ramp.inputs[4].default_value = .3, .7, max(.02, rough - .13), min(1, rough + .12)
    links.new(broad.outputs[0], ramp.inputs[0])
    links.new(ramp.outputs[0], b.inputs["Roughness"])
    if bump:
        fine = nodes.new("ShaderNodeTexNoise")
        fine.inputs["Scale"].default_value, fine.inputs["Detail"].default_value = scale, 3
        node = nodes.new("ShaderNodeBump")
        node.inputs["Strength"].default_value, node.inputs["Distance"].default_value = bump, .002
        links.new(place.outputs["Object"], fine.inputs["Vector"])
        links.new(fine.outputs[0], node.inputs["Height"])
        links.new(node.outputs[0], b.inputs["Normal"])
    if glow:
        b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (*glow[0], 1), glow[1]
    return mat


def solid(name, v, faces, mat, smooth=True):
    mesh = bpy.data.meshes.new(name)
    v = np.asarray(v, float)
    if isinstance(faces, np.ndarray):
        mesh.vertices.add(len(v))
        mesh.vertices.foreach_set("co", v.ravel())
        mesh.loops.add(faces.size)
        mesh.loops.foreach_set("vertex_index", faces.ravel())
        mesh.polygons.add(len(faces))
        mesh.polygons.foreach_set("loop_start", np.arange(0, faces.size, 3))
        mesh.update()
    else:
        mesh.from_pydata([tuple(p) for p in v], [], faces)
    mesh.validate()
    mesh.polygons.foreach_set("use_smooth", [smooth] * len(mesh.polygons))
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def main():
    out = pathlib.Path(sys.argv[1])
    voxel = float(sys.argv[2]) if len(sys.argv) > 2 else .004
    out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    oil = paint("Oilcloth", (.016, .018, .022), .46, bump=.35, scale=520)
    wool = paint("Wool", (.115, .040, .022), .92, bump=.6, scale=900, sheen=.5)
    canvas = paint("Canvas", (.021, .021, .022), .82, bump=.5, scale=700)
    leather = paint("Leather", (.016, .012, .010), .44, bump=.4, scale=260)
    skin = paint("Skin", (.42, .235, .150), .50, bump=.10, scale=900, sub=.16)
    lock = paint("Hair", (.010, .008, .007), .42, bump=.3, scale=400)
    iron = paint("Iron", (.050, .050, .054), .38, 1.0, bump=.2, scale=140)
    brass = paint("Brass", (.36, .20, .075), .30, 1.0)
    ember = paint("Ember", (1, .42, .10), .3, glow=((1, .33, .06), 7))
    white = paint("Eye", (.40, .37, .34), .12, coat_=1)
    iris = paint("Iris", (.050, .028, .014), .10, coat_=1)
    black = paint("Pupil", (.001, .001, .001), .08, coat_=1)

    fine = min(voxel, .002)
    for name, piece, mat in (("Head", head(fine), skin), ("Hair", hair(fine), lock), ("Coat", coat(voxel), oil), ("Trousers", legs(voxel), canvas),
                             ("Boots", boots(voxel * .7), leather), ("Gloves", gloves(voxel * .6), leather), ("Scarf", scarf(voxel * .7), wool)):
        v, t = piece
        if name in ("Head", "Hair", "Boots"):
            v = relax(v, t, 2)
        solid(name, v, t, mat)
        print(f"PART {name:9} {len(t):,} triangles", flush=True)
    # Shirt in the coat's opening.
    c = Clay((-.22, -.20, .92), (.22, .20, 1.52), voxel)
    c.add(loft({.94: (0, .018, .150, .112), 1.06: (0, .016, .152, .118), 1.24: (0, .008, .172, .126), 1.38: (0, .006, .170, .112), 1.50: (0, .016, .080, .075)}), .01)
    v, t = c.mesh()
    solid("Shirt", relax(v, t, 2), t, canvas)
    # Eyes.
    for s in (1, -1):
        for name, r, at, mat in (("Eyeball", .0132, (0, 0, 0), white), ("Iris", .0072, (-.0005 * s, -.0079, -.0008), iris), ("Pupil", .0032, (-.0005 * s, -.01235, -.0008), black)):
            bpy.ops.mesh.primitive_uv_sphere_add(segments=40, ring_count=20, radius=r, location=(s * .031 + at[0], -.0735 + at[1], 1.686 + at[2]))
            o = bpy.context.object
            o.name = name
            if name != "Eyeball":
                o.scale = (1, .82 if name == "Iris" else .55, 1)
            o.data.materials.append(mat)
            bpy.ops.object.shade_smooth()
    # Belt and the strap that carries the lamp.
    ang = np.linspace(0, 2 * math.pi, 96, endpoint=False)
    belt = np.stack([.188 * np.cos(ang), .019 + .150 * np.sin(ang), 1.045 + .006 * np.sin(ang * 2 + 1)], 1)
    solid("Belt", *tube(belt, rounded(.008, .046, .003)), leather)
    k = np.linspace(0, 1, 60)
    path = np.stack([.128 - .300 * k, -.108 - .064 * np.sin(np.clip(k * 1.25 + .06, 0, 1) * math.pi * .5) + .075 * np.clip(k - .72, 0, 1) * 2, 1.478 - .42 * k], 1)
    solid("Strap", *tube(path, rounded(.007, .036, .003), closed=False, up=(0, -1, .1)), leather)
    v, q = lathe([(.012, 0), (.030, .002), (.032, .008), (.026, .012)], 48)
    lamp_at = np.array([-.066, -.196, 1.205])
    solid("Lamp foot", v + lamp_at - [0, 0, .045], q, brass)
    v, q = lathe([(.002, 0), (.019, .004), (.0235, .026), (.021, .050), (.012, .060), (.001, .062)], 48)
    solid("Lamp glass", v + lamp_at - [0, 0, .034], q, ember)
    v, q = lathe([(.026, 0), (.031, .003), (.024, .014), (.010, .024), (.006, .036), (.001, .038)], 48)
    solid("Lamp cap", v + lamp_at + [0, 0, .026], q, brass)
    for i in range(5):
        a = i * 2 * math.pi / 5 + .3
        d = np.array([math.cos(a) * .0275, math.sin(a) * .0275, 0])
        solid("Lamp bar", *tube([lamp_at + d - [0, 0, .034], lamp_at + d * 1.06, lamp_at + d + [0, 0, .028]], rounded(.0035, .0035, .001), closed=False, up=(1, 0, .01)), brass)
    # The lamplighter's pole across his back: his tool, and his weapon.
    a, b = Vector((-.34, .215, .62)), Vector((.40, .205, 1.93))
    way = (b - a).normalized()
    turn = way.to_track_quat("Z", "Y").to_matrix()
    v, q = lathe([(.004, 0), (.016, .004), (.017, .05), (.0125, .07), (.0125, (b - a).length - .12), (.018, (b - a).length - .10), (.019, (b - a).length - .02), (.011, (b - a).length)], 40)
    solid("Pole", np.array([a + turn @ Vector(p) for p in v]), q, iron)
    hook = []
    for i in range(34):
        t = i / 33
        r, ang_ = .075, math.pi * (1.0 - 1.45 * t)
        hook.append(b + way * (.03 + .080 + r * math.sin(ang_) * 1.15 if t > 0 else .0) + Vector((1, 0, 0)).cross(Vector((0, 1, 0))) * 0 + (turn @ Vector((1, 0, 0))) * (r + r * math.cos(ang_)) )
    hook = [b, b + way * .05] + hook[1:]
    solid("Hook", *tube(hook, rounded(.016, .010, .004), closed=False, up=(0, 1, .02)), iron)
    v, q = lathe([(.020, 0), (.022, .004), (.022, .026), (.020, .030)], 40)
    for t in (.36, .62):
        solid("Collar", np.array([a + way * ((b - a).length * t) + turn @ Vector(p) for p in v]), q, brass)
    # The tide band on the left wrist (his tool for talking to beings).
    mid = WRIST + (ELBOW - WRIST) * .10
    axis = Vector(WRIST - ELBOW).normalized().to_track_quat("Z", "Y").to_matrix()
    v, q = lathe([(.0660, -.024), (.0700, -.021), (.0715, 0), (.0700, .021), (.0660, .024)], 64)
    solid("Band", np.array([Vector(mid) + axis @ Vector(p) for p in v]), q, iron)
    v, q = lathe([(.0716, -.0035), (.0730, 0), (.0716, .0035)], 64)
    solid("Band light", np.array([Vector(mid) + axis @ Vector(p) for p in v]), q, ember)

    total = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons)
    print(f"TOTAL {total:,} triangles", flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out / "kian_sculpt_v01.blend"))
    from look import portrait
    quick = "--quick" in sys.argv
    s = 14 if quick else 36
    portrait(str(out / "kian_full.png"), (.02, 0, 1.0), 5.1, 28, (560, 860) if quick else (900, 1380), samples=s, span=1.5, lens=74, key=.75)
    portrait(str(out / "kian_back.png"), (-.02, 0, 1.0), 5.1, 205, (560, 860) if quick else (900, 1380), samples=s, span=1.5, lens=74, key=.75)
    portrait(str(out / "kian_face.png"), (0, -.02, 1.60), 1.55, 24, (560, 560) if quick else (1000, 1000), samples=s, span=1.5, lens=70, key=.8)


if __name__ == "__main__":
    main()
    sys.stdout.flush()
    os._exit(0)
