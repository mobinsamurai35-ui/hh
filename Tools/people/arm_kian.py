"""Gives Kian a weapon for each way of fighting, in the hand and where it is worn when the hands are empty.

  python Tools/people/arm_kian.py GAME.blend OUT.blend [picture.png]

Sizes come from Tools/assets_specs/kian_weapons_parts.json. The weapon in the hand hangs on the Pole bone, exactly where the pole is held,
so every clip that holds the pole can hold any of these. Unity shows one set and hides the rest (KianArms.cs).
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import bpy                                                                   # noqa: E402
import numpy as np                                                           # noqa: E402
from mathutils import Matrix, Vector                                         # noqa: E402

SPEC = json.load(open(os.path.join(HERE, "..", "assets_specs", "kian_weapons_parts.json")))["weapons"]
FOOT, TIP = Vector((-.306, .1935, .655)), Vector((.302, .214, 1.92))
SHAFT = (TIP - FOOT).normalized()
GRIP = {"Edge": .62, "Signhand": .62, "Swift": .62, "Colossus": .70}


class Mesh:
    """Built along +X: x runs up the weapon, y is the edge, z the flat side."""

    def __init__(self):
        self.v, self.f, self.m = [], [], []

    def loft(self, rings, mat, caps=True):
        n, base = len(rings[0]), len(self.v)
        for r in rings:
            self.v += [tuple(p) for p in r]
        for k in range(len(rings) - 1):
            for i in range(n):
                a, b = base + k * n + i, base + k * n + (i + 1) % n
                self.f.append((a, b, b + n, a + n))
                self.m.append(mat)
        if caps:
            self.f += [tuple(base + i for i in reversed(range(n))), tuple(base + (len(rings) - 1) * n + i for i in range(n))]
            self.m += [mat, mat]

    def tube(self, stations, mat, sides=20, turn=0.):
        """stations: x, half width across the edge, half width across the flat, then optional shift in y."""
        a = np.arange(sides) * 2 * math.pi / sides + turn
        self.loft([[(s[0], math.cos(t) * s[1] + (s[3] if len(s) > 3 else 0), math.sin(t) * s[2]) for t in a] for s in stations], mat)

    def block(self, x0, x1, hy, hz, mat, bevel=.012, y=0., z=0.):
        def ring(x, by, bz, c):
            return [(x, y + sy, z + sz) for sy, sz in ((by - c, bz), (-by + c, bz), (-by, bz - c), (-by, -bz + c), (-by + c, -bz), (by - c, -bz), (by, -bz + c), (by, bz - c))]
        self.loft([ring(x0, hy - bevel, hz - bevel, bevel * .8), ring(x0 + bevel, hy, hz, bevel), ring(x1 - bevel, hy, hz, bevel), ring(x1, hy - bevel, hz - bevel, bevel * .8)], mat)

    def make(self, name, mats, place, rig, bones):
        me = bpy.data.meshes.new(name)
        me.from_pydata([place @ Vector(p) for p in self.v], [], self.f)
        for m in mats:
            me.materials.append(m)
        me.polygons.foreach_set("material_index", self.m)
        me.update()
        o = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(o)
        import bmesh
        b = bmesh.new()
        b.from_mesh(me)
        bmesh.ops.recalc_face_normals(b, faces=b.faces)
        b.to_mesh(me)
        b.free()
        me.shade_auto_smooth(angle=math.radians(32)) if hasattr(me, "shade_auto_smooth") else None
        for p in me.polygons:
            p.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(32))
        uv = me.uv_layers.new(name="UV")
        uv.data.foreach_set("uv", np.zeros(len(me.loops) * 2, "f"))
        for bone, who in bones.items():
            g = o.vertex_groups.new(name=bone)
            g.add(list(range(len(me.vertices))) if who is None else [i for i in range(len(me.vertices)) if who(i)], 1., "REPLACE")
        o.parent = rig
        o.modifiers.new("Rig", "ARMATURE").object = rig
        return o


STEEL, CORD, BRASS, LIGHT = 0, 1, 2, 3


def blade(m, s):
    a, b = s["blade"]
    w, t, c = s["width"], s["thick"], s["curve"]
    rows, thin = [], []
    n = 46
    for k in range(n + 1):
        u = k / n
        x = a + (b - a) * u
        bend = -c * (u ** 1.8)
        point = min(1, (1 - u) / .085) ** .72                  # The last hand's width runs out into the point.
        wide = w * (1 - .16 * u) * (.02 + .98 * point)
        top = -wide * .5 + (w * .5 * (1 - point) * .2)
        edge = wide * .5
        side = t * .5 * (1 - .25 * u) * (.10 + .90 * point)
        rows.append([(x, bend + edge, 0), (x, bend + edge * .30, side * .92), (x, bend + top * .30, side), (x, bend + top * .42, side * .52), (x, bend + top * .72, side * .52), (x, bend + top * .84, side), (x, bend + top, side * .5),
                     (x, bend + top, -side * .5), (x, bend + top * .84, -side), (x, bend + top * .72, -side * .52), (x, bend + top * .42, -side * .52), (x, bend + top * .30, -side), (x, bend + edge * .30, -side * .92)])
        if .03 < u < .80:                                      # Down in the groove on both sides: his light, thin as a hair.
            thin.append((x, bend + top * .57, side * .56 * (1 if u < .7 else 1 - (u - .7) / .11 * .5)))
    m.loft(rows, STEEL)
    for z in (1, -1):
        m.loft([[(x, y - .0011, h * z), (x, y + .0011, h * z), (x, y + .0011, h * z * 1.07), (x, y - .0011, h * z * 1.07)] for x, y, h in thin], LIGHT)


def handle(m, s, thick=.0165):
    a, b = s["handle"]
    n = round((b - a) / .0032)
    rings, sides = [], 28
    for k in range(n + 1):
        x = a + (b - a) * k / n
        ring = []
        for i in range(sides):
            t = i * 2 * math.pi / sides
            p = (x - a) / .030 * math.pi
            weave = max(abs(math.sin(p + t)), abs(math.sin(p - t)))           # Cord crossing over cord leaves diamonds.
            r = thick * (1 + .10 * weave) * (1 + .06 * math.cos((x - a) / (b - a) * 2 * math.pi))
            ring.append((x, math.cos(t) * r * 1.12, math.sin(t) * r * .84))
        rings.append(ring)
    m.loft(rings, CORD)
    m.tube([(a - .022, thick * .72, thick * .55), (a - .019, thick * 1.05, thick * .85), (a - .004, thick * 1.30, thick * 1.0), (a + .008, thick * 1.26, thick * .98)], BRASS, 20)
    m.tube([(b - .010, thick * 1.24, thick * .98), (b + .004, thick * 1.30, thick * 1.02), (b + .008, thick * 1.1, thick * .8)], BRASS, 20)


def guard(m, x, wide, flat, sides, turn=0., mat=BRASS):
    m.tube([(x - .0045, wide * .90, flat * .90), (x - .003, wide, flat), (x + .003, wide, flat), (x + .0045, wide * .90, flat * .90)], mat, sides, turn)
    m.tube([(x - .0052, wide * .62, flat * .62), (x + .0056, wide * .62, flat * .62)], STEEL, sides, turn)


def sword(kind):
    s, m = SPEC[kind], Mesh()
    blade(m, s)
    handle(m, s, .0165 if kind != "Swift" else .0145)
    if kind == "Edge":
        guard(m, s["guard"], .042, .036, 8, math.pi / 8)
    elif kind == "Signhand":
        guard(m, s["guard"], .046, .046, 4, math.pi / 4)
    else:
        guard(m, s["guard"], .030, .020, 12)
    m.block(s["blade"][0] - .006, s["blade"][0] + .022, s["width"] * .54, s["thick"] * .85, BRASS, .002)
    return m


def hammer():
    s, m = SPEC["Colossus"], Mesh()
    a, b = s["haft"]
    m.tube([(a, .006, .006), (a + .05, .019, .019), (a + .075, .024, .024), (a + .10, .019, .019)], BRASS, 14)
    m.tube([(a + .09 + (b - a - .09) * k / 40, .0185 + .0016 * math.sin(k * 1.9), .0175 + .0014 * math.sin(k * 1.3 + 1)) for k in range(41)], STEEL, 14)
    for x0, x1 in ((-.52, -.24), (-.10, .14)):
        n = 60
        m.tube([(x0 + (x1 - x0) * k / n, .0222 + .0020 * (k % 3 == 0), .0212 + .0020 * (k % 3 == 0)) for k in range(n + 1)], CORD, 16)
        for x in (x0, x1):
            m.tube([(x - .008, .0245, .0235), (x - .006, .0265, .0255), (x + .006, .0265, .0255), (x + .008, .0245, .0235)], BRASS, 16)
    x0, x1 = s["head"]
    hy, hz = s["block"][0] / 2, s["block"][1] / 2
    # A core with a slit of fire, two heavy faces, and iron bands that hold them together.
    m.block(x0 + .030, x1 - .030, hy * .60, hz * .80, STEEL, .012)
    for side in (-1, 1):
        y0, y1 = side * hy * .50, side * hy
        faces = Mesh()
        faces.block(0, abs(y1 - y0), (x1 - x0) / 2, hz, STEEL, .020)
        base = len(m.v)
        m.v += [((x0 + x1) / 2 + p[1], y0 + side * p[0], p[2]) for p in faces.v]
        m.f += [tuple(base + i for i in f) for f in faces.f]
        m.m += faces.m
        ring = Mesh()
        ring.block(.035, .058, (x1 - x0) / 2 + .007, hz + .007, BRASS, .006)
        base = len(m.v)
        m.v += [((x0 + x1) / 2 + p[1], y0 + side * p[0], p[2]) for p in ring.v]
        m.f += [tuple(base + i for i in f) for f in ring.f]
        m.m += ring.m
        for u in (-1, 1):
            for w in (-1, 1):
                nail = Mesh()
                nail.tube([(0, .014, .014), (.008, .013, .013), (.013, .006, .006)], BRASS, 10)
                base = len(m.v)
                m.v += [((x0 + x1) / 2 + u * .085 + p[1], y1 + side * (p[0] - .003), w * hz * .58 + p[2]) for p in nail.v]
                m.f += [tuple(base + i for i in f) for f in nail.f]
                m.m += nail.m
    for z in (-1, 1):
        for k in range(3):
            y = (k - 1) * .048
            m.block((x0 + x1) / 2 - .085, (x0 + x1) / 2 + .085, .010, .004, LIGHT, .002, y, z * hz * .80)
        for k in range(4):
            y = (k - 1.5) * .048
            m.block(x0 + .038, x1 - .038, .012, .012, STEEL, .004, y, z * hz * .83)
    m.tube([(x1 - .035, .050, .050), (x1 - .010, .046, .046), (x1 + .012, .030, .030), (x1 + .060, .003, .003)], BRASS, 14)
    m.tube([(x0 - .020, .034, .034), (x0 - .006, .046, .046), (x0 + .035, .048, .048)], BRASS, 14)
    return m


def along(axis, edge, at):
    """A frame with x up the weapon, y towards its edge."""
    x = axis.normalized()
    y = (edge - x * edge.dot(x)).normalized()
    z = x.cross(y)
    return Matrix.Translation(at) @ Matrix((x, y, z)).transposed().to_4x4()


EDGE = (Vector((.6, -.3, -.29)) - SHAFT * Vector((.6, -.3, -.29)).dot(SHAFT)).normalized()        # The side that cuts, in the pose the body was made in.


def main():
    source, out = sys.argv[1], sys.argv[2]
    bpy.ops.wm.open_mainfile(filepath=source)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for o in list(bpy.data.objects):
        if o.name.startswith("Weapon"):
            bpy.data.objects.remove(o, do_unlink=True)
    look = {"Weapon Steel": ((.018, .018, .022), .22, .75), "Weapon Grip": ((.030, .020, .016), .82, 0), "Weapon Brass": ((.20, .115, .045), .38, .9), "Weapon Light": ((0, 0, 0), .5, 0)}
    mats = []
    for name, (c, rough, metal) in look.items():
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = (*c, 1), rough, metal
        if name == "Weapon Light":
            b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (1, .42, .10, 1), 9
        mats.append(m)

    # The lantern hangs from a hook, so it gets a joint of its own there. The game lets it swing (LivingBody).
    lantern = bpy.data.objects.get("Kian Lantern")
    if lantern and "Lantern" not in rig.data.bones:
        spots = [lantern.matrix_world @ v.co for v in lantern.data.vertices]
        x, y = ((min(p[i] for p in spots) + max(p[i] for p in spots)) / 2 for i in (0, 1))
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.mode_set(mode="EDIT")
        joint = rig.data.edit_bones.new("Lantern")
        joint.head, joint.tail = (x, y, max(p.z for p in spots)), (x, y, min(p.z for p in spots))
        joint.parent = rig.data.edit_bones["Hips"]
        bpy.ops.object.mode_set(mode="OBJECT")
        lantern.vertex_groups.clear()
        lantern.vertex_groups.new(name="Lantern").add(list(range(len(lantern.data.vertices))), 1., "REPLACE")

    from animate_human import Human
    body = Human(rig)
    made = {}
    for kind in ("Edge", "Signhand", "Swift", "Colossus"):
        mesh = hammer() if kind == "Colossus" else sword(kind)
        made[kind] = mesh
        mesh.make(f"Weapon {kind}", mats, along(SHAFT, EDGE, FOOT + SHAFT * GRIP[kind]), rig, {"Pole": None})

    # The other blade: it runs through the left fist, point forward while the arm hangs.
    k = body.thumb["_L"].copy()
    made["Swift"].make("Weapon Swift Left", mats, along(k, Vector((0, 0, -1)), body.fist["_L"]), rig, {"Hand_L": None})

    # Worn: long blade and hammer across the back, the short ones low behind the belt.
    made["Edge"].make("Worn Edge", mats, along(Vector((.46, -.02, -.88)), Vector((-.8, .2, -.5)), Vector((-.165, .185, 1.575))), rig, {"Chest": None})
    made["Colossus"].make("Worn Colossus", mats, along(Vector((-.36, -.02, .93)), Vector((.93, 0, .36)), Vector((.015, .235, 1.02))), rig, {"Chest": None})
    made["Signhand"].make("Worn Signhand", mats, along(Vector((.97, .0, .22)), Vector((-.22, 0, .97)), Vector((-.20, .175, 1.075))), rig, {"Hips": None})
    made["Swift"].make("Worn Swift", mats, along(Vector((.90, .0, -.42)), Vector((.42, 0, .90)), Vector((-.17, .172, 1.12))), rig, {"Hips": None})
    made["Swift"].make("Worn Swift Left", mats, along(Vector((-.90, .0, -.42)), Vector((-.42, 0, .90)), Vector((.17, .186, 1.12))), rig, {"Hips": None})

    # Iron over the knuckles.
    for tag in ("_L", "_R"):
        hand, end = body.head["Hand" + tag], body.head["Fingers" + tag]
        way = (end - hand).normalized()
        across = body.knuckle[tag].normalized()
        up = way.cross(across).normalized()
        if up.dot(body.fist[tag] - end) > 0:       # Away from the palm.
            up = -up
        m = Mesh()
        back = Matrix.Translation(hand) @ Matrix((way, across, up)).transposed().to_4x4()
        size = (end - hand).length
        m.block(size * .22, size * .98, .040, .0065, STEEL, .005, 0, .021)
        m.block(size * .36, size * .86, .026, .0040, BRASS, .003, 0, .028)
        m.block(size * .46, size * .76, .0035, .0020, LIGHT, .0012, 0, .0318)
        a = np.arange(26) * 2 * math.pi / 26
        rows = []
        for x, r in ((-.085, .046), (-.080, .049), (-.055, .046), (-.030, .043), (-.008, .041), (-.002, .043), (.004, .041)):
            rows.append([(x, math.cos(t) * r, math.sin(t) * r * .86) for t in a])
        rows += [[(p[0] - .0002, p[1] * .93, p[2] * .93) for p in r] for r in rows[::-1]]
        m.loft(rows + [rows[0]], STEEL, caps=False)
        for x in (-.074, -.016):
            m.loft([[(x + d, math.cos(t) * (r + .0035), math.sin(t) * (r + .0035) * .86) for t in a] for d, r in ((-.004, .044), (-.003, .0475), (.003, .0475), (.004, .044))], BRASS)
        knobs = len(m.v)
        for i in range(4):
            y = (i - 1.5) * .0195
            m.tube([(size + d, .0098 * k, .0098 * k) for d, k in ((-.013, .5), (-.010, .92), (-.002, 1.05), (.010, 1.0), (.019, .75), (.024, .30))], STEEL, 12)
            for j in range(len(m.v) - 72, len(m.v)):
                p = m.v[j]
                m.v[j] = (p[0], p[1] + y, p[2] + .0135)
        m.make("Weapon Brawler" + (" Left" if tag == "_L" else ""), mats, back, rig, {"Hand" + tag: lambda i, k=knobs: i < k, "Fingers" + tag: lambda i, k=knobs: i >= k})
    for o in bpy.data.objects:
        if o.name.startswith(("Weapon", "Worn")):
            print(o.name, len(o.data.polygons))
    bpy.ops.wm.save_as_mainfile(filepath=out)
    if len(sys.argv) > 3:
        picture(sys.argv[3])


def picture(path):
    from look import portrait
    from PIL import Image
    sets = {"Edge": 1, "Colossus": 1, "Swift": 1, "Signhand": 1, "Brawler": 1}
    row = []
    for kind in sets:
        for o in bpy.data.objects:
            if o.name.startswith("Weapon"):
                o.hide_render = kind != "Brawler" or not o.name.startswith("Weapon Brawler")
            elif o.name.startswith("Worn"):
                o.hide_render = not o.name.startswith("Worn " + kind)
            elif o.name == "Kian Pole":
                o.hide_render = True
        for yaw, height, far, span in ((205, 1.15, 5.2, 1.5),):
            portrait("/tmp/arm.png", (0, 0, height if kind != "Brawler" else .95), far, yaw if kind != "Brawler" else 35, (330, 520), samples=10, span=span, lens=70)
            row.append(Image.open("/tmp/arm.png").convert("RGB"))
    o = Image.new("RGB", (330 * len(row), 520))
    for i, x in enumerate(row):
        o.paste(x, (330 * i, 0))
    o.save(path)


if __name__ == "__main__":
    main()
    sys.stdout.flush()
    os._exit(0)
