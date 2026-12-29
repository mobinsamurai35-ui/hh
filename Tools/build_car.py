"""Builds a smooth car from a few profile curves. python Tools/build_car.py NAME OUT_DIR [--render]

A body is two lofted skins: the lower shell and the cabin. Everything else (arch lips, door gaps, lamps)
is laid on the finished skin, so nothing floats and nothing has to be lined up by hand.
Front = -Y, up = Z, metres, ground = 0. Every car is an original design.
"""
import math
import sys

import bpy
import bmesh   # Only exists once bpy is loaded.
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from scipy.interpolate import BSpline, PchipInterpolator

CARS = {
    # y: half width, middle height, how much the wings stand above the middle
    "MeridianGT": dict(
        length=4.52, wheel=(.352, .25), axles=(-1.38, 1.36), track=.832, clear=.135, waist=.95, spokes=10,
        shell={-2.26: (.80, .60, 0), -1.9: (.90, .665, .02), -1.38: (.965, .765, .055), -.75: (.925, .80, .03), 0: (.915, .84, .02),
               .75: (.95, .875, .03), 1.36: (.99, .90, .055), 1.9: (.94, .925, .02), 2.26: (.86, .945, 0)},
        cabin=(-.86, 1.86), belt={-.86: .74, 0: .845, .7: .835, 1.86: .62}, roof_half=.60,
        roof={-.86: .725, -.35: 1.03, .02: 1.165, .35: 1.195, .75: 1.165, 1.25: 1.055, 1.86: .90}, sill={-.86: .725, -.45: .825, 0: .86, .8: .905, 1.86: .90},
        top=(.0, .82), side=(-.60, .98), pillars=(), doors=((-.62, .74),), nose=(.055, .10), low=.34, spine=True, plug=.026),
    "Dayrunner": dict(   # The everyday hatch in the traffic.
        length=4.12, wheel=(.325, .215), axles=(-1.30, 1.28), track=.775, clear=.165, waist=.965, spokes=7,
        shell={-2.06: (.76, .80, 0), -1.75: (.85, .865, .01), -1.30: (.885, .925, .03), -.7: (.88, .965, .015), 0: (.88, .975, .01),
               .7: (.885, .985, .01), 1.28: (.895, .995, .02), 1.75: (.86, 1.0, 0), 2.06: (.80, .99, 0)},
        cabin=(-1.02, 1.93), belt={-1.02: .72, -.2: .815, 1.2: .80, 1.93: .60}, roof_half=.61,
        roof={-1.02: .885, -.55: 1.22, -.1: 1.43, .4: 1.475, 1.1: 1.455, 1.6: 1.36, 1.93: .95}, sill={-1.02: .885, -.6: .955, 0: .985, 1.2: 1.0, 1.93: .95},
        top=(-.08, 1.52), side=(-.74, 1.46), pillars=(.36,), doors=((-.74, .36), (.36, 1.18)), nose=(.045, .085), low=.42, spine=False, plug=.02),
    "TramTug": dict(     # Low, wide and square-shouldered: it once pulled trams.
        length=4.86, wheel=(.385, .30), axles=(-1.50, 1.46), track=.865, clear=.185, waist=.975, spokes=6,
        shell={-2.43: (.87, .83, 0), -2.05: (.94, .875, .01), -1.50: (.995, .905, .05), -.8: (.96, .945, .02), 0: (.955, .965, .01),
               .8: (.97, .98, .02), 1.46: (1.005, .995, .05), 2.0: (.97, 1.0, .01), 2.43: (.90, .985, 0)},
        cabin=(-.70, 1.62), belt={-.70: .78, 0: .88, .9: .87, 1.62: .76}, roof_half=.65,
        roof={-.70: .895, -.35: 1.13, .0: 1.325, .3: 1.365, .8: 1.345, 1.2: 1.24, 1.62: .955}, sill={-.70: .895, -.3: .955, 0: .975, .9: .985, 1.62: .955},
        top=(-.02, .92), side=(-.50, .96), pillars=(), doors=((-.52, .80),), nose=(.035, .07), low=.46, spine=True, plug=.03),
}
COLORS = {"Paint": ((.012, .075, .10), .55, .16), "Accent": ((.55, .20, .07), .9, .25), "Glass": ((.006, .009, .014), .3, .04), "Trim": ((.012, .013, .015), .2, .42),
          "Tyre": ((.011, .011, .012), 0, .78), "Rim": ((.16, .165, .18), .95, .24), "Disc": ((.32, .32, .33), 1, .32), "Lamp": ((1, .86, .66), 0, .3), "TailLamp": ((1, .025, .02), 0, .3),
          "Seam": ((.003, .003, .003), 0, .7)}
SLOTS = list(COLORS)


def material(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        color, metal, rough = COLORS[name]
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        node = mat.node_tree.nodes["Principled BSDF"]
        node.inputs["Base Color"].default_value = (*color, 1)
        node.inputs["Metallic"].default_value, node.inputs["Roughness"].default_value = metal, rough
        if name == "Paint":
            node.inputs["Coat Weight"].default_value, node.inputs["Coat Roughness"].default_value = 1, .03
        if "Lamp" in name:
            node.inputs["Emission Color"].default_value = (*color, 1)
            node.inputs["Emission Strength"].default_value = 7 if name == "Lamp" else 4
    return mat


def make(name, verts, faces, slots, smooth=True):
    """slots: one material name, or one per face."""
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(map(float, v)) for v in verts], [], faces)
    names = [slots] if isinstance(slots, str) else sorted(set(slots), key=SLOTS.index)
    for n in names:
        mesh.materials.append(material(n))
    if not isinstance(slots, str):
        mesh.polygons.foreach_set("material_index", [names.index(s) for s in slots])
    mesh.polygons.foreach_set("use_smooth", [smooth] * len(mesh.polygons))
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def spline(points, count):
    """A smooth curve pulled by control points. It starts and ends on the first and last one."""
    p = np.asarray(points, float)
    n = len(p)
    knots = np.concatenate([[0] * 3, np.linspace(0, 1, n - 2), [1] * 3])
    return BSpline(knots, p, 3)(np.linspace(0, 1, count))


def curve(keys, column=None):
    ys = sorted(keys)
    return PchipInterpolator(ys, [keys[y] if column is None else keys[y][column] for y in ys])


def even(n, q, low):
    return max(low, int(round(n * q)))


def shell(car, q):
    """The closed lower body, nose to tail, both sides."""
    half, zmid = car["length"] / 2, .5 * (car["clear"] + .74)
    width, top, wing = (curve(car["shell"], i) for i in range(3))
    along, around = even(230, q, 44), even(64, q, 18)
    rows = []
    for s in np.linspace(0, 1, along + 1)[1:-1]:
        t = .5 - .5 * math.cos(math.pi * (.15 * math.sin(math.pi * 2 * s) / math.pi + s))   # Closer together at the ends.
        y = -half + t * 2 * half
        end = min(t, 1 - t)
        nose_h, nose_w = car["nose"]
        rw = (1 - max(0, 1 - end / nose_w) ** 2.7) ** (1 / 2.7)
        rh = (1 - max(0, 1 - end / nose_h) ** 2.4) ** (1 / 2.4)
        w, zt, f, zb, k = float(width(y)), float(top(y)), float(wing(y)), car["clear"], car["waist"]
        h = zt - zb
        ctrl = [(0, zt), (.32 * w, zt), (.62 * w, zt - .002), (.80 * w, zt + f), (.955 * w, zt + f), (1.0 * w, zt - .07), (1.005 * w, zt - .19 * h / .7),
                (k * w, zb + .52 * h), (k * w + .012, zb + .36 * h), (.995 * w, zb + .2 * h), (.97 * w, zb + .02), (.86 * w, zb), (.4 * w, zb), (0, zb)]
        row = spline(ctrl, around)
        rows.append([(x * rw, y, zmid + (z - zmid) * rh) for x, z in row])
    verts, ring = [], 2 * around - 2
    for row in rows:
        verts += row + [(-x, y, z) for x, y, z in reversed(row[1:-1])]
    faces = [(r * ring + i, r * ring + (i + 1) % ring, (r + 1) * ring + (i + 1) % ring, (r + 1) * ring + i) for r in range(len(rows) - 1) for i in range(ring)]
    for r, y, flip in ((0, -half, 1), (len(rows) - 1, half, 0)):
        verts.append((0, y, zmid))
        faces += [((r * ring + (i + 1) % ring, r * ring + i) if flip else (r * ring + i, r * ring + (i + 1) % ring)) + (len(verts) - 1,) for i in range(ring)]
    return verts, faces


def cabin(car, q):
    """Glass over the whole cabin, and the painted parts a few millimetres above it."""
    y0, y1 = car["cabin"]
    belt, roof, sill = curve(car["belt"]), curve(car["roof"]), curve(car["sill"])
    marks = sorted({y0, y1, *car["top"], *car["side"], *[p + d for p in car["pillars"] for d in (-.045, .045)]})
    along = []
    for a, b in zip(marks, marks[1:]):   # Rows land exactly on every edge, so all edges are clean.
        along += list(np.linspace(a, b, max(2, int(round((b - a) * 34 * q))) + 1)[:-1])
    along.append(y1)
    around = even(40, q, 14)
    grid = []
    for y in along:
        zb, wb, h = float(sill(y)) - .012, float(belt(y)), max(.0, float(roof(y)) - float(sill(y)))
        wt = min(car["roof_half"], wb * .93)
        row = spline([(0, zb + h), (.4 * wt, zb + h * .999), (.78 * wt, zb + h * .985), (.99 * wt, zb + h * .955), (wt * .75 + wb * .25, zb + h * .72),
                      (wt * .32 + wb * .68, zb + h * .33), (wb, zb), (wb + .01, zb - .09)], around)
        grid.append(row)
    rail = (int(around * .40), int(around * .52))
    ring = 2 * around - 1

    def skin(name, keep, slot, lift):
        verts, faces = [], []
        for y, row in zip(along, grid):
            verts += [(-x, y, z) for x, z in row[:0:-1]] + [(x, y, z) for x, z in row]
        for r in range(len(along) - 1):
            for i in range(ring - 1):
                v = min(abs(i - (around - 1)), abs(i + 1 - (around - 1)))
                if keep((along[r] + along[r + 1]) / 2, v):
                    faces.append((r * ring + i, r * ring + i + 1, (r + 1) * ring + i + 1, (r + 1) * ring + i))
        obj = make(name, verts, faces, slot)
        if lift:
            solid = obj.modifiers.new("Solid", "SOLIDIFY")
            solid.thickness, solid.offset, solid.use_even_offset = lift, -1 if obj.data.polygons[0].normal.z < 0 else 1, False
        return obj

    def painted(y, v):
        if rail[0] <= v < rail[1]:
            return y > y0 + .02
        if v < rail[0]:
            return car["top"][0] < y < car["top"][1]
        return not car["side"][0] < y < car["side"][1] or any(abs(y - p) < .046 for p in car["pillars"])
    return [skin("Glass", lambda y, v: True, "Glass", 0), skin("Roof", painted, "Paint", .011)]


def tube(name, path, radius, slot, sides=8, closed=False, squash=1.0):
    path = [Vector(p) for p in path]
    n, verts, faces = len(path), [], []
    up = None
    for i, p in enumerate(path):
        ahead = (path[(i + 1) % n] if closed or i < n - 1 else p) - (path[i - 1] if closed or i else p)
        ahead.normalize()
        side = ahead.cross(up if up else (Vector((0, 0, 1)) if abs(ahead.z) < .9 else Vector((1, 0, 0)))).normalized()
        up = side.cross(ahead)
        for k in range(sides):
            a = k * 2 * math.pi / sides
            verts.append(p + side * math.cos(a) * radius + up * math.sin(a) * radius * squash)
    for i in range(n if closed else n - 1):
        for k in range(sides):
            a, b = i * sides, ((i + 1) % n) * sides
            faces.append((a + k, a + (k + 1) % sides, b + (k + 1) % sides, b + k))
    if not closed:
        faces += [tuple(range(sides))[::-1], tuple((n - 1) * sides + k for k in range(sides))]
    return make(name, verts, faces, slot)


def lathe(profile, slot, segments, name="Lathe"):
    """profile: (x along the axle, radius)."""
    verts = [(x, r * math.cos(a), r * math.sin(a)) for a in [k * 2 * math.pi / segments for k in range(segments)] for x, r in profile]
    n = len(profile)
    faces = [(k * n + i, k * n + i + 1, (k + 1) % segments * n + i + 1, (k + 1) % segments * n + i) for k in range(segments) for i in range(n - 1)]
    return make(name, verts, faces, slot)


def box(name, center, size, slot, bevel=.01, segments=3, matrix=None):
    bpy.ops.mesh.primitive_cube_add(size=1)
    obj = bpy.context.object
    obj.name = name
    obj.data.transform(Matrix.Translation(center) @ (matrix or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1)))
    obj.data.materials.append(material(slot))
    if bevel:
        mod = obj.modifiers.new("Bevel", "BEVEL")
        mod.width, mod.segments = bevel, segments
    for f in obj.data.polygons:
        f.use_smooth = True
    return obj


def outward(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()


def join(name, parts):
    graph = bpy.context.evaluated_depsgraph_get()
    for part in parts:
        if part.modifiers:
            mesh = bpy.data.meshes.new_from_object(part.evaluated_get(graph))
            part.modifiers.clear()
            part.data = mesh
        outward(part)
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = obj.data.name = name
    return obj


def wheel(car, side, q):
    """Outer face looks along 'side'. The origin is the middle of the axle."""
    radius, width = car["wheel"]
    seg, h, rim = even(112, q, 24), width / 2, radius * .70
    s = side
    tyre = [(-h * .80, rim - .012), (-h * .94, rim + .012), (-h * 1.0, rim + (radius - rim) * .42), (-h * .95, radius - .026), (-h * .82, radius - .008), (-h * .66, radius)]
    groove = []
    for g in (-.38, 0, .38):
        groove += [(h * g - .009, radius), (h * g - .006, radius - .008), (h * g + .006, radius - .008), (h * g + .009, radius)]
    tyre += (groove if q > .5 else []) + [(-x, r) for x, r in reversed(tyre)]
    parts = [lathe(tyre, "Tyre", seg)]
    parts.append(lathe([(s * h * .84, rim - .014), (s * h * .90, rim + .004), (s * h * .93, rim - .006), (s * h * .86, rim - .022), (s * h * .60, rim - .034), (-s * h * .5, rim - .05), (-s * h * .84, rim - .012)], "Rim", seg))
    parts.append(lathe([(-s * .034, .05), (-s * .034, rim * .80), (-s * .012, rim * .80), (-s * .012, .05)], "Disc", even(80, q, 20)))
    hub = [(s * h * .20, .075), (s * h * .52, .066), (s * h * .62, .050), (s * h * .64, .030)]
    parts.append(lathe(hub, "Rim", even(48, q, 14)))
    parts.append(lathe([(s * h * .60, .030), (s * h * .74, .027), (s * h * .77, .018), (s * h * .77, 0.0005)], "Accent", even(6 if q > .5 else 6, 1, 6)))
    if q > .2:
        pair = car["spokes"]
        steps = even(9, q, 4)
        for n in range(pair):
            for lean in ((-1, 1) if q > .5 else (0,)):
                verts, faces = [], []
                for i in range(steps):
                    t = i / (steps - 1)
                    r = .052 + (rim - .030 - .052) * t
                    a = n * 2 * math.pi / pair + lean * (.055 + .16 * t ** 1.3) * (10 / pair) ** .7
                    x = s * h * (.50 - .16 * math.sin(math.pi * min(1, t * 1.05)) + .34 * t ** 2.2)
                    half = (.0135 - .004 * t) * (1 if q > .5 else 2.2) * (10 / pair) ** .5
                    deep = .020 - .007 * t
                    c, z = math.cos(a), math.sin(a)
                    for dt, dx in ((-half, -deep), (-half, deep * .45), (-half * .55, deep), (half * .55, deep), (half, deep * .45), (half, -deep)):
                        verts.append((x + s * dx, r * c - dt * z, r * z + dt * c))
                for i in range(steps - 1):
                    faces += [(i * 6 + k, i * 6 + (k + 1) % 6, (i + 1) * 6 + (k + 1) % 6, (i + 1) * 6 + k) for k in range(6)]
                parts.append(make("Spoke", verts, faces, "Rim"))
    else:
        parts.append(lathe([(s * h * .4, .06), (s * h * .5, rim - .02)], "Rim", seg))
    return join("Wheel", parts)


def build(name, q, suffix):
    car = CARS[name]
    half, (radius, tyre_w) = car["length"] / 2, car["wheel"]
    front, rear = car["axles"]
    verts, faces = shell(car, q)
    body = make("Shell", verts, faces, "Paint")
    outward(body)
    bm = bmesh.new()
    bm.from_mesh(body.data)
    low, trim = car["low"], car["clear"] + .055
    zt = car["shell"][min(car["shell"])][1]
    lines = [((0, 0, trim), (0, 0, 1)), ((0, 0, low), (0, 0, 1)), ((.64, 0, 0), (1, 0, 0)), ((-.64, 0, 0), (1, 0, 0))]
    if car["spine"]:
        lines += [((x, 0, 0), (1, 0, 0)) for x in (-.085, -.055, .055, .085)]
    for co, no in lines:   # Real edges where the colour changes, so no jagged borders.
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    for f in bm.faces:
        c = f.calc_center_median()
        slot = "Paint"
        if c.z < trim or (c.z < low and abs(c.x) < .64 and abs(f.normal.y) > .35 and abs(c.y) > half - .5):
            slot = "Trim"
        elif car["spine"] and .055 < abs(c.x) < .085 and f.normal.z > .35 and c.z > .5:
            slot = "Accent"
        f.material_index = ["Paint", "Trim", "Accent"].index(slot)
    bm.to_mesh(body.data)
    bm.free()
    for n in ("Trim", "Accent"):
        body.data.materials.append(material(n))
    skin = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())

    def on_side(y, z, s, sink=0):
        hit = skin.ray_cast(Vector((s * 2, y, z)), Vector((-s, 0, 0)))
        return hit[0] - Vector((s * sink, 0, 0)) if hit[0] else None

    def on_end(x, z, s, sink=0):
        hit = skin.ray_cast(Vector((x, s * 4, z)), Vector((0, -s, 0)))
        return hit[0] - Vector((0, s * sink, 0)) if hit[0] else None

    def on_top(x, y, sink=0):
        hit = skin.ray_cast(Vector((x, y, 3)), Vector((0, 0, -1)))
        return hit[0] - Vector((0, 0, sink)) if hit[0] else None

    parts, detail = [], q > .3
    arch = radius + .042
    cutters = []
    for y in (front, rear):
        for s in (-1, 1):
            n = even(46, q, 14)
            path = []
            for i in range(n):
                a = math.radians(-22 + 224 * i / (n - 1))
                p = on_side(y + (arch + .004) * math.cos(a), radius + (arch + .004) * math.sin(a), s)
                if p:
                    path.append(p)
            parts.append(tube("Lip", path, .0105, "Trim" if name != "MeridianGT" else "Paint", 8 if detail else 5))
            parts.append(lathe([(s * .62, arch * .30), (s * .62, arch), (s * (car["shell"][min(car["shell"], key=lambda k: abs(k - y))][0] - .035), arch)], "Trim", even(60, q, 18), "Well"))
            parts[-1].data.transform(Matrix.Translation((0, y, radius)))
            bm = bmesh.new()   # Open below: the wheel stands on the road, not in a drum.
            bm.from_mesh(parts[-1].data)
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, car["clear"] + .02), plane_no=(0, 0, -1), clear_outer=True)
            bm.to_mesh(parts[-1].data)
            bm.free()
            cut = lathe([(s * .62, .0004), (s * .62, arch), (s * 1.4, arch), (s * 1.4, .0004)], "Trim", even(72, q, 24), "Cut")
            cut.data.transform(Matrix.Translation((0, y, radius)))
            outward(cut)
            cutters.append(cut)
    for cut in cutters:
        mod = body.modifiers.new("Arch", "BOOLEAN")
        mod.operation, mod.solver, mod.object, mod.material_mode = "DIFFERENCE", "EXACT", cut, "INDEX"
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(body.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    body.modifiers.clear()
    # The cutter also closed the floor between the wheels: take those inside faces away.
    bm = bmesh.new()
    bm.from_mesh(mesh)
    inside = [f for f in bm.faces if any(abs(math.hypot(f.calc_center_median().y - y, f.calc_center_median().z - radius) - arch) < .012 and
              abs(f.normal.y * (f.calc_center_median().y - y) + f.normal.z * (f.calc_center_median().z - radius)) > .85 * arch for y in (front, rear))]
    bmesh.ops.delete(bm, geom=inside, context="FACES")
    bm.to_mesh(mesh)
    bm.free()
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    body.data = mesh
    for cut in cutters:
        bpy.data.objects.remove(cut)
    parts.insert(0, body)
    parts += cabin(car, q)

    # Floor pan, so there is no hole to see through under the arches.
    parts.append(box("Floor", (0, 0, car["clear"] + .10), (1.0, car["length"] - .7, .12), "Trim", .02, 1))
    n = even(40, q, 10)

    def bar(points, r, slot, squash=1.0):
        points = [p for p in points if p is not None]
        if len(points) > 2:
            parts.append(tube("Bar", points, r, slot, 10 if detail else 5, squash=squash))

    lamp_z, tail_z = zt - .085, car["shell"][max(car["shell"])][1] - .15
    w0, w1 = car["shell"][min(car["shell"])][0], car["shell"][max(car["shell"])][0]
    for s in (-1, 1):
        xs = np.linspace(.40, .95, n)
        bar([on_end(s * x * w0, lamp_z - .030 + .062 * x * x, -1, .004) for x in xs], .021, "Trim", .9)
        bar([on_end(s * x * w0, lamp_z - .030 + .062 * x * x, -1, -.012) for x in xs[1:-1]], .0085, "Lamp")
        bar([on_end(s * x * w0, lamp_z - .115 + .05 * x, -1, .002) for x in np.linspace(.62, .92, n // 2)], .012, "Lamp" if name == "TramTug" else "Trim")
    xs = np.linspace(-.84, .84, n * 2)
    bar([on_end(x * w1, tail_z + .03 * x * x, 1, .004) for x in xs], .026, "Trim", .9)
    bar([on_end(x * w1, tail_z + .03 * x * x, 1, -.016) for x in xs[1:-1]], .0095, "TailLamp")
    for z in np.linspace(car["clear"] + .10, low - .045, 4 if detail else 2):   # Grille blades.
        bar([on_end(x, z, -1, -.004) for x in np.linspace(-.56, .56, n)], .0065, "Rim" if name == "TramTug" else "Seam")
    if detail:
        for s in (-1, 1):
            for a, b in car["doors"]:
                zlow, zhigh = car["clear"] + .15, lambda y: float(curve(car["sill"])(y)) - .02
                door = [(a + .05, zhigh(a + .05)), (a + .015, .72), (a, .55), (a + .02, zlow + .05), (a + .08, zlow)]
                door += [(b - .10, zlow), (b - .03, zlow + .05), (b, .55), (b + .015, .72), (b - .02, zhigh(b - .02))]
                pts = []
                for (y0, z0), (y1, z1) in zip(door, door[1:]):
                    k = max(2, int(math.hypot(y1 - y0, z1 - z0) / .05))
                    pts += [(y0 + (y1 - y0) * i / k, z0 + (z1 - z0) * i / k) for i in range(k)]
                keep = [p for p in pts if all(math.hypot(p[0] - y, p[1] - radius) > arch + .02 for y in (front, rear))]
                bar([on_side(y, z, s, .001) for y, z in keep], .0032, "Seam")
                grip = b - .17
                bar([on_side(y, zhigh(grip) - .135, s, -.004) for y in np.linspace(grip - .085, grip + .085, 9)], .011, "Trim", .55)
            hood0, hood1 = -half + .30, car["cabin"][0] + .10
            bar([on_top(s * (.60 + .10 * t) * float(curve(car["shell"], 0)(hood0 + (hood1 - hood0) * t)), hood0 + (hood1 - hood0) * t, .001) for t in np.linspace(0, 1, n)], .0032, "Seam")
        hx = .60 * float(curve(car["shell"], 0)(-half + .30))
        bar([on_top(x, -half + .30 - .05 * (1 - (x / hx) ** 2), .001) for x in np.linspace(-hx, hx, n)], .0032, "Seam")
        bx = .62
        bar([on_top(x, half - .22, .001) for x in np.linspace(-bx, bx, n)], .0032, "Seam")

    # Splitter, skirts and diffuser follow the body's own plan.
    width = curve(car["shell"], 0)
    for s in (-1, 1):
        a, b = front + arch + .06, rear - arch - .06
        ys = np.linspace(a, b, even(24, q, 6))
        path = [(s * (float(width(y)) * .965 + .004), y, car["clear"] + .028) for y in ys]
        parts.append(tube("Skirt", path, .036, "Trim", 10 if detail else 6, squash=.55))
        parts.append(box("Mirror stalk", (s * (.80 if name != "MeridianGT" else .82), car["side"][0] + .10, float(curve(car["sill"])(car["side"][0] + .1)) + .015), (.20, .05, .022), "Trim", .008, 2))
        bpy.ops.mesh.primitive_uv_sphere_add(segments=even(40, q, 12), ring_count=even(24, q, 8))
        shape = bpy.context.object
        shape.data.transform(Matrix.Translation((s * .955, car["side"][0] + .10, float(curve(car["sill"])(car["side"][0] + .1)) + .075)) @ Matrix.Diagonal((.105, .075, .062, 1)))
        bm = bmesh.new()
        bm.from_mesh(shape.data)
        cut_y = car["side"][0] + .135
        edge = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, cut_y, 0), plane_no=(0, 1, 0), clear_outer=True)
        rim = [e for e in edge["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
        glass = bmesh.ops.contextual_create(bm, geom=rim)["faces"]
        for f in bm.faces:
            f.smooth = True
        for f in glass:
            f.material_index, f.smooth = 1, False
        bm.to_mesh(shape.data)
        bm.free()
        shape.data.materials.append(material("Paint"))
        shape.data.materials.append(material("Glass"))
        parts.append(shape)
        parts.append(lathe([(-.05, .036), (.05, .040), (.055, .036), (.05, .032), (-.05, .030)], "Rim", even(32, q, 10), "Exhaust"))
        parts[-1].data.transform(Matrix.Translation((s * .42, half - .045, car["clear"] + .10)) @ Matrix.Rotation(math.pi / 2, 4, "Z"))
    if detail:
        for x in (-.42, -.21, 0, .21, .42):
            parts.append(box("Fin", (x, half - .16, car["clear"] + .045), (.012, .26, .09), "Trim", .003, 1))
    xs = np.linspace(-.93, .93, n * 2)
    lip = [on_end(x * w0, car["clear"] + .09, -1, .02) for x in xs]
    lip = [p for p in lip if p]
    parts.append(tube("Splitter", [(p.x, p.y, car["clear"] + .02) for p in lip], .05, "Trim", 10 if detail else 6, squash=.28))
    result = [join("Body" + suffix, parts)]
    for tag, y, s in (("FL", front, 1), ("FR", front, -1), ("RL", rear, 1), ("RR", rear, -1)):
        w = wheel(car, s, q)
        w.name = w.data.name = "Wheel_" + tag + suffix
        w.location = (s * car["track"], y, radius)
        result.append(w)
        if q > .5:
            bracket = tube("Caliper", [(s * (car["track"] - .02), y + math.cos(a) * radius * .47, radius + math.sin(a) * radius * .47) for a in np.linspace(.5, 1.5, 9)], .034, "Accent", 8)
            outward(bracket)
            bpy.ops.object.select_all(action="DESELECT")
            bracket.select_set(True)
            result[0].select_set(True)
            bpy.context.view_layer.objects.active = result[0]
            bpy.ops.object.join()
    for obj in result:   # Sharp where surfaces meet, smooth along them.
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(38))
    return result


def triangles(objects):
    return sum(len(p.vertices) - 2 for o in objects for p in o.data.polygons)


if __name__ == "__main__":
    name, out = sys.argv[1], sys.argv[2]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    first = build(name, .8, "_LOD0")
    lo, hi = [Vector([f((o.matrix_world @ v.co)[i] for o in first for v in o.data.vertices) for i in range(3)]) for f in (min, max)]
    print(f"{name} LOD0 {triangles(first):,} triangles, size {hi.x - lo.x:.2f} x {hi.y - lo.y:.2f} x {hi.z - lo.z:.2f}, lowest point {lo.z:.4f}")
    if "--render" in sys.argv:
        sys.path.insert(0, __file__.rsplit("/", 1)[0])
        import look
        for tag, yaw, high in (("front", 38, .16), ("rear", 146, .22), ("side", 90, .05)):
            look.portrait(f"{out}/{name}_{tag}.png", (0, 0, .55), 8.2, yaw, (1280, 640), lens=62, samples=20, span=2.6, height=high)
        for extra in [o for o in bpy.data.objects if o not in first]:
            bpy.data.objects.remove(extra)
    if "--export" in sys.argv:
        everything = list(first)
        for q, suffix in ((.40, "_LOD1"), (.18, "_LOD2")):
            level = build(name, q, suffix)
            print(f"  {suffix[1:]} {triangles(level):,} triangles")
            everything += level
        bpy.ops.object.select_all(action="DESELECT")
        for obj in everything:
            obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=f"{out}/{name}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
                                 object_types={"MESH"}, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
