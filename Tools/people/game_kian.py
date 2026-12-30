"""Kian for the game: a light mesh, baked pictures and a skeleton, made from the detailed hero. The hero file is only read.

  python Tools/people/game_kian.py HERO.blend POSED_BODY.npy OUT_FOLDER [picture size]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy                                                                   # noqa: E402
import numpy as np                                                           # noqa: E402
from mathutils import Vector                                                 # noqa: E402
from scipy.spatial import cKDTree                                            # noqa: E402

import rigging as R                                                          # noqa: E402
import human as H                                                            # noqa: E402

HERO = BODY = OUT = None
SIZE = 2048
RNG = np.random.default_rng(4)
METAL = ("Iron", "Gunmetal", "Brass")

# Part: (what it is made of, triangles, the bone it hangs on or None, loose below the belt)
PARTS = {
    "Coat": (("Coat",), 20000, None, True), "Lapels": (("Lapel",), 2400, None, False), "Collar": (("Collar",), 1500, "Chest", False),
    "Scarf": (("Scarf",), 6500, None, False), "Boots": (("Boots",), 6500, None, False), "Gloves": (("Gloves",), 9000, None, False),
    "Trousers": (("Trousers",), 3000, None, False), "Waistcoat": (("Waistcoat",), 1600, None, False),
    "Belt": (("Belt", "Buckle", "Prong"), 1700, "Hips", False), "Strap": (("Strap",), 1000, None, False),
    "Trim": (("Cuff", "Sleeve strap", "Epaulette", "Button"), 5200, None, False),
    "BootTrim": (("Sole", "Guard", "Boot strap", "Boot buckle", "Lace", "Eyelet"), 9000, None, False),
    "Band": (("Band",), 900, "Forearm_L", False), "Lantern": (("Lamp", "Flame"), 1800, "Hips", False), "Pole": (("Pole", "Hook"), 1700, "Pole", False),
}


def only(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def tris(o):
    return sum(p.loop_total - 2 for p in o.data.polygons)


def points(o):
    v = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", v)
    return v.reshape(-1, 3)


def joined(name, objects, keep=()):
    """keep: modifiers to leave out, so cloth stays one sheet in the light copy."""
    copies = []
    for o in objects:
        c = o.copy()
        c.data = o.data.copy()
        for m in list(c.modifiers):
            if m.type in keep:
                c.modifiers.remove(m)
        bpy.context.collection.objects.link(c)
        only(c)
        for m in list(c.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
        copies.append(c)
    only(*copies)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(copies) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    return o


def slim(o, target):
    if tris(o) > target:
        m = o.modifiers.new("Slim", "DECIMATE")
        m.ratio = target / tris(o)
        only(o)
        bpy.ops.object.modifier_apply(modifier=m.name)


def unwrap(objects, margin=.0025, angle=60):
    for o in objects:
        while o.data.uv_layers:
            o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="UV")
    only(*objects)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=np.radians(angle), island_margin=margin)
    bpy.ops.object.mode_set(mode="OBJECT")


def picture(name, size, data=False, fill=(0, 0, 0, 1)):
    i = bpy.data.images.new(name, size, size, alpha=False)
    i.colorspace_settings.name = "Non-Color" if data else "sRGB"
    i.pixels.foreach_set(np.tile(np.array(fill, np.float32), size * size))
    return i


def pixels(i):
    a = np.empty(i.size[0] * i.size[1] * 4, np.float32)
    i.pixels.foreach_get(a)
    return a.reshape(i.size[1], i.size[0], 4)


def flat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m


def bake(pairs, label, size, extrude=.004, reach=.014, kinds=("NORMAL", "DIFFUSE", "ROUGHNESS", "AO"), samples=6):
    """pairs: (light, detailed). Everything lands in one set of pictures."""
    sc = bpy.context.scene
    sc.render.engine, sc.cycles.device, sc.cycles.use_denoising = "CYCLES", "CPU", False
    images = {k: picture(f"{label}_{k}", size, k != "DIFFUSE", (.5, .5, 1, 1) if k == "NORMAL" else (1, 1, 1, 1) if k == "AO" else (0, 0, 0, 1)) for k in kinds}
    target = flat(label)
    slot = target.node_tree.nodes.new("ShaderNodeTexImage")
    target.node_tree.nodes.active = slot
    everything = [o for o in bpy.data.objects if o.type in ("MESH", "CURVES")]
    for low, high in pairs:
        low.data.materials.clear()
        low.data.materials.append(target)
        for o in everything:
            o.hide_render = o not in (low, high)
        for k in kinds:
            sc.cycles.samples = 20 if k == "AO" else samples
            slot.image = images[k]
            only(low)
            high.select_set(True)
            bpy.context.view_layer.objects.active = low
            extra = {"pass_filter": {"COLOR"}} if k == "DIFFUSE" else {}
            bpy.ops.object.bake(type=k, use_selected_to_active=True, cage_extrusion=extrude * (2.5 if low.name == "Kian Coat" else 1), max_ray_distance=reach * (2.5 if low.name == "Kian Coat" else 1), margin=4, use_clear=False, **extra)
        print("BAKED", label, low.name, flush=True)
    for o in everything:
        o.hide_render = False
    return images, target


def shine(pairs, label, size):
    """Which places are metal."""
    old, image = {}, picture(label + "_METAL", size, True)
    white, black = flat("Is metal"), flat("Is not")
    for m, v in ((white, 1.), (black, 0.)):
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (v, v, v, 1), 1
    sc = bpy.context.scene
    for low, high in pairs:
        old[high.name] = list(high.data.materials)
        for i, m in enumerate(old[high.name]):
            high.data.materials[i] = white if m and m.name.startswith(METAL) else black
        for n in low.data.materials[0].node_tree.nodes:
            if n.type == "TEX_IMAGE":
                n.image = image
        sc.cycles.samples = 1
        only(low)
        high.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type="EMIT", use_selected_to_active=True, cage_extrusion=.004, max_ray_distance=.014, margin=4, use_clear=False)
        for i, m in enumerate(old[high.name]):
            high.data.materials[i] = m
    return image


def save(name, rgb, size=None, quality=92):
    """rgb: (h, w, 3) in 0..1 as it should look in the file, first row at the bottom."""
    from PIL import Image
    a = Image.fromarray((np.clip(rgb[::-1], 0, 1) * 255 + .5).astype(np.uint8))
    if size:
        a = a.resize((size, size), Image.LANCZOS)
    path = os.path.join(OUT, name)
    a.save(path, **({"quality": quality, "subsampling": 0} if name.endswith(".jpg") else {}))
    return path


def hair(rig):
    """A few thousand ribbons picked from the ninety thousand strands, each lying flat on the head."""
    out = {}
    middle = np.array([0, -.03, 1.72])
    for name, count, steps, wide, tag in (("Hair", 3400, 8, .0052, "Hair"), ("Brows", 700, 3, .0014, "Lash"), ("Lashes", 420, 4, .0011, "Lash")):
        o = bpy.data.objects[name]
        n = len(o.data.curves)
        q = np.empty(len(o.data.points) * 3, np.float32)
        o.data.attributes["position"].data.foreach_get("vector", q)
        q = q.reshape(n, -1, 3).astype(float) + np.array(o.matrix_world.translation)
        pick = RNG.choice(n, min(count, n), replace=False)
        out[name + " roots"] = q[:, 0]
        q = q[pick][:, np.linspace(0, q.shape[1] - 1, steps).round().astype(int)]
        way = np.gradient(q, axis=1)
        way /= np.linalg.norm(way, axis=2, keepdims=True) + 1e-9
        face = q - middle if name == "Hair" else np.broadcast_to(np.array([0, -1., .2]), q.shape)
        side = np.cross(way, face)
        side /= np.linalg.norm(side, axis=2, keepdims=True) + 1e-9
        t = np.linspace(0, 1, steps)
        w = wide * (1 - .55 * t ** 3) * RNG.uniform(.7, 1.35, (len(q), 1)) if name == "Hair" else wide * (1 - .9 * t) * np.ones((len(q), 1))
        a, b = q - side * w[..., None] / 2, q + side * w[..., None] / 2
        v = np.stack([a, b], 2).reshape(-1, 3)
        base = np.arange(len(q))[:, None] * steps * 2 + np.arange(steps - 1) * 2
        f = np.stack([base, base + 1, base + 3, base + 2], -1).reshape(-1, 4)
        m = bpy.data.meshes.new(name + " Cards")
        m.from_pydata(v.tolist(), [], f.tolist())
        m.polygons.foreach_set("use_smooth", [True] * len(f))
        lane = RNG.integers(0, 8, len(q))
        u = np.stack([np.broadcast_to(lane[:, None] / 8 + .004, (len(q), steps)), np.broadcast_to((lane[:, None] + 1) / 8 - .004, (len(q), steps))], 2).reshape(-1)
        vv = np.repeat(np.broadcast_to(1 - t, (len(q), steps)).reshape(-1), 2)
        uv = m.uv_layers.new(name="UV")
        ids = f.ravel()
        uv.data.foreach_set("uv", np.stack([u[ids], vv[ids]], 1).astype(np.float32).ravel())
        up = v - middle                       # Lit like the rounded mass of hair it belongs to, not like flat strips.
        up = up / np.linalg.norm(up, axis=1, keepdims=True)
        if name != "Hair":
            up = np.tile([0, -1., .15], (len(v), 1))
        m.normals_split_custom_set_from_vertices(up.tolist())
        card = bpy.data.objects.new(name + " Cards", m)
        bpy.context.collection.objects.link(card)
        m.materials.append(bpy.data.materials.get("Kian " + tag) or flat("Kian " + tag))
        out[name] = card
    return out


def dress_up(looks, p, on_head):
    """Skeleton and skin. looks: part -> (the bone it hangs on or None, loose below the belt)."""
    _, _, g = H.load()
    use = {i for k in ("body", "helper-tights") for f in g[k] for i, _ in f}
    legs = bpy.data.objects["Kian Trousers"]      # Slimmer than drawn: the coat falls over them and must not be pierced.
    if not legs.get("slim"):
        c = points(legs)
        places = R.joints(p)
        for tag, s in (("_L", 1), ("_R", -1)):
            (a, b) = places["Thigh" + tag]
            who = np.sign(c[:, 0]) == s
            t = np.clip((c[who] - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
            middle = a + t[:, None] * (b - a)
            k = .72 + .28 * np.clip((.56 - c[who][:, 2]) / .08, 0, 1)
            c[who] = np.column_stack([middle[:, :2] + (c[who] - middle)[:, :2] * k[:, None], c[who][:, 2]])
        legs.data.vertices.foreach_set("co", c.astype(np.float32).ravel())
        legs.data.update()
        legs["slim"] = 1
    skirt = (1.085, .45, points(bpy.data.objects["Kian Coat"]))
    rig = R.skeleton("Kian Rig", p, skirt)
    only(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    b = rig.data.edit_bones.new("Pole")
    b.head, b.tail, b.parent = (-.02, .20, 1.28), (.05, .20, 1.45), rig.data.edit_bones["Chest"]
    bpy.ops.object.mode_set(mode="OBJECT")
    wear = R.Skin(p, use, skirt)
    for name, (bone, loose) in looks.items():
        if name != "Kian Pole":
            wear.wear(bpy.data.objects[name], rig, bone, loose)
    for o in on_head:
        wear.wear(o, rig, None if o.name == "Kian Head" else "Head")
    pole = bpy.data.objects["Kian Pole"]
    pole.vertex_groups.clear()
    pole.modifiers.clear()
    pole.vertex_groups.new(name="Pole").add(list(range(len(pole.data.vertices))), 1, "REPLACE")
    pole.parent = rig
    pole.modifiers.new("Rig", "ARMATURE").object = rig


def eye_picture(size=512):
    """The whole ball laid flat around the pupil: the middle is where he looks, the rim is the back of the eye."""
    from PIL import Image
    x, y = np.meshgrid((np.arange(size) + .5) / size * 2 - 1, (np.arange(size) + .5) / size * 2 - 1)
    a, w = np.hypot(x, y) * np.pi, np.arctan2(y, x)
    rng = np.random.default_rng(3)
    thread = sum(np.interp((w + np.pi) / (2 * np.pi) * n % n, np.arange(n + 1), (lambda q: np.append(q, q[0]))(rng.random(n))) for n in (90, 170, 310)) / 3
    k = np.clip((thread - .32) / .36, 0, 1)[..., None]
    iris = (1 - k) * [.012, .006, .003] + k * [.150, .074, .028]
    glow = np.clip((.30 - a) / .13, 0, 1)[..., None] * .6
    iris = iris * (1 - glow) + A3(.120, .055, .020) * glow
    iris = iris * (1 + .9 * np.clip(-y * 4, 0, 1)[..., None])             # Light pools in the lower half.
    edge = lambda lo, hi: np.clip((a - lo) / (hi - lo), 0, 1)[..., None]
    c = iris * (1 - edge(.425, .52)) + A3(.008, .005, .004) * edge(.425, .52)
    c = A3(.0006, .0006, .0007) * (1 - edge(.165, .183)) + c * edge(.165, .183)
    white = A3(.50, .47, .445) * (1 - .45 * edge(.75, 1.45)) + A3(.42, .26, .21) * .45 * edge(.75, 1.45)
    c = c * (1 - edge(.525, .585)) + white * edge(.525, .585)
    c = np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
    Image.fromarray((np.clip(c[::-1], 0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(OUT, "Kian_Eye_Color.jpg"), quality=94, subsampling=0)


def A3(*v):
    return np.array(v, float)


def polish():
    """Round eyes with a clean picture, finer brows and lashes, calmer pores."""
    from PIL import Image
    eye_picture()
    look = A3(.05, -1, -.02) / np.linalg.norm([.05, -1, -.02])
    side = np.cross([0, 0, 1], look)
    side /= np.linalg.norm(side)
    up = np.cross(look, side)
    for tag in "LR":
        o = bpy.data.objects["Kian Eye_" + tag]
        c = points(o)
        mid, r = (c.min(0) + c.max(0)) / 2, np.ptp(c[:, 0]) / 2
        th, ph = np.concatenate([np.linspace(0, .62, 8), np.linspace(.8, np.pi, 11)]), np.arange(28) * 2 * np.pi / 28
        T, P = np.meshgrid(th, ph, indexing="ij")
        ball = r * (1 + .045 * np.clip(1 - (T / .60) ** 2, 0, 1))          # The clear dome over the iris.
        v = mid + (look * np.cos(T)[..., None] + (side * np.cos(P)[..., None] + up * np.sin(P)[..., None]) * np.sin(T)[..., None]) * ball[..., None]
        q = np.arange(T.size).reshape(T.shape)
        n = np.roll(q, -1, 1)
        f = np.stack([q[:-1], q[1:], n[1:], n[:-1]], -1).reshape(-1, 4)
        m = bpy.data.meshes.new(o.name)
        m.from_pydata(v.reshape(-1, 3).tolist(), [], f.tolist())
        m.polygons.foreach_set("use_smooth", [True] * len(f))
        flat_ = np.stack([.5 + T / np.pi * .5 * np.cos(P), .5 + T / np.pi * .5 * np.sin(P)], -1).reshape(-1, 2)
        m.uv_layers.new(name="UV").data.foreach_set("uv", flat_[f.ravel()].astype(np.float32).ravel())
        m.materials.append(o.data.materials[0])
        o.data = m
        o.vertex_groups.clear()
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(m)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(m)
        bm.free()
    for x in bpy.data.materials["Kian Eye"].node_tree.nodes:
        if x.type == "TEX_IMAGE":
            x.image = bpy.data.images.load(os.path.join(OUT, "Kian_Eye_Color.jpg"))
    for name, k in (("Brows Cards", .50), ("Lashes Cards", .42)):
        o = bpy.data.objects[name]
        if not o.get("fine"):
            c = points(o).reshape(-1, 2, 3)
            m = c.mean(1, keepdims=True)
            o.data.vertices.foreach_set("co", (m + (c - m) * k).astype(np.float32).ravel())
            o.data.update()
            o["fine"] = 1
    for file, k in (("Kian_Skin_Normal.png", .42), ("Kian_Cloth_Normal.png", .70)):
        path = os.path.join(OUT, file)
        kept = path.replace(".png", "_full.png")
        if not os.path.exists(kept):
            os.rename(path, kept)
        n = np.asarray(Image.open(kept).convert("RGB")).astype(float) / 127.5 - 1
        n[..., :2] *= k
        n /= np.linalg.norm(n, axis=2, keepdims=True) + 1e-9
        Image.fromarray(((n * .5 + .5) * 255 + .5).astype(np.uint8)).save(path)
    for i in bpy.data.images:
        i.reload()


def again():
    """New skeleton on parts that are baked already: python game_kian.py KIAN_GAME.blend POSED_BODY.npy OUT --rig"""
    bpy.ops.wm.open_mainfile(filepath=HERO)
    for o in [o for o in bpy.data.objects if o.type == "ARMATURE"]:
        bpy.data.objects.remove(o)
    polish()
    dress_up({"Kian " + n: (v[2], v[3]) for n, v in PARTS.items()}, np.load(BODY), [o for o in bpy.data.objects if o.name.endswith("Cards") or o.name in ("Kian Head", "Kian Eye_L", "Kian Eye_R")])
    n = 2
    while os.path.exists(os.path.join(OUT, f"kian_game_v{n:02}.blend")):
        n += 1
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"kian_game_v{n:02}.blend"))
    print("RIGGED", n, flush=True)


def main():
    bpy.ops.wm.open_mainfile(filepath=HERO)
    p = np.load(BODY)
    old = [o for o in bpy.data.objects if o.type in ("MESH", "CURVES")]
    for o in [o for o in bpy.data.objects if o.type in ("LIGHT", "CAMERA") or o.name.startswith("Studio")]:
        bpy.data.objects.remove(o)
    old = [o for o in bpy.data.objects if o.type in ("MESH", "CURVES")]

    pairs, looks = [], {}
    for name, (starts, budget, bone, loose) in PARTS.items():
        found = [o for o in old if o.type == "MESH" and o.name.startswith(starts) and not (name == "Boots" and o.name.startswith("Boot ")) and not (name == "Belt" and "stitch" in o.name)]
        high = joined("High " + name, found)
        low = joined("Kian " + name, found, ("SOLIDIFY", "BEVEL"))
        if name == "Trousers":            # Nobody sees the part under the coat.
            import bmesh
            bm = bmesh.new()
            bm.from_mesh(low.data)
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > .98], context="FACES")
            bm.to_mesh(low.data)
            bm.free()
        slim(low, budget)
        pairs.append((low, high))
        looks[low.name] = (bone, loose)
        print("PART", name, tris(high), "->", tris(low), flush=True)
    lows = [a for a, _ in pairs]
    unwrap(lows)
    images, cloth = bake(pairs, "Kian_Cloth", SIZE)
    metal = shine(pairs, "Kian_Cloth", SIZE)

    # The head keeps the base body's own seams, spread over the whole picture.
    head = bpy.data.objects["Head"]
    cards = hair(None)
    v = points(head)
    roots = {"Hair": cards["Hair roots"], "Beard": None}
    q = np.empty(len(bpy.data.objects["Beard"].data.points) * 3, np.float32)
    bpy.data.objects["Beard"].data.attributes["position"].data.foreach_get("vector", q)
    beard = q.reshape(len(bpy.data.objects["Beard"].data.curves), -1, 3)
    near = lambda r, reach: np.clip(1 - cKDTree(r).query(v)[0] / reach, 0, 1)
    under = np.clip(near(cards["Hair roots"], .006) * 2.2, 0, 1)
    stubble = np.zeros(len(v))
    for k in range(0, beard.shape[1], 2):
        stubble = np.maximum(stubble, near(beard[:, k].astype(float), .0011))
    brow = near(cards["Brows roots"], .0022)
    head.data.attributes.new("paint", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.column_stack([under, stubble, brow, np.ones(len(v))]).astype(np.float32).ravel())
    low = joined("Kian Head", [head])
    slim(low, 17000)
    uv = low.data.uv_layers[0]
    a = np.empty(len(uv.data) * 2, np.float32)
    uv.data.foreach_get("uv", a)
    a = a.reshape(-1, 2)
    lo, hi = a.min(0), a.max(0)
    uv.data.foreach_set("uv", ((a - lo) / (hi - lo).max() * .98 + .01).astype(np.float32).ravel())
    skin, face = bake([(low, head)], "Kian_Skin", SIZE, .006, .02)
    marks, m = picture("marks", SIZE, True), flat("marks")
    t = m.node_tree.nodes.new("ShaderNodeAttribute")
    t.attribute_name = "paint"
    m.node_tree.links.new(t.outputs["Color"], m.node_tree.nodes["Principled BSDF"].inputs["Emission Color"])
    m.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 1
    keep = head.data.materials[0]
    head.data.materials[0] = m
    for n in low.data.materials[0].node_tree.nodes:
        if n.type == "TEX_IMAGE":
            n.image = marks
    only(low)
    head.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.ops.object.bake(type="EMIT", use_selected_to_active=True, cage_extrusion=.006, max_ray_distance=.02, margin=4, use_clear=False)
    head.data.materials[0] = keep

    # Eyes: pictures of the two balls from the front.
    eyes = []
    for k, side in enumerate("LR"):
        ball = bpy.data.objects[f"Eye{side}ball"]
        e = joined("Kian Eye_" + side, [ball])
        slim(e, 900)
        c = points(e)
        mid, r = c.mean(0), np.ptp(c, axis=0).max() / 2
        while e.data.uv_layers:
            e.data.uv_layers.remove(e.data.uv_layers[0])
        layer = e.data.uv_layers.new(name="UV")
        ids = np.empty(len(e.data.loops), np.int32)
        e.data.loops.foreach_get("vertex_index", ids)
        w = (c[ids] - mid) / r
        layer.data.foreach_set("uv", np.where((w[:, 1] < .30)[:, None], np.stack([(w[:, 0] * .48 + .5 + k) / 2, w[:, 2] * .48 + .5], 1), [[(.02 + k) / 2, .02]]).astype(np.float32).ravel())
        eyes.append((e, ball))
    look, iris = bake(eyes, "Kian_Eye", 1024, .002, .01, ("DIFFUSE",))

    # Pictures as Unity and the web read them.
    lin = lambda i: pixels(i)[..., :3]
    ao = lambda i: np.clip(lin(i)[..., :1] * 1.15, 0, 1)
    line = lambda c: np.where(c <= .04045, c / 12.92, ((np.clip(c, 0, 1) + .055) / 1.055) ** 2.4)      # Colour pictures come back as the eye sees them.
    srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.clip(c, 0, 1) ** (1 / 2.4) - .055)
    shade = line(lin(images["DIFFUSE"]))
    save("Kian_Cloth_Color.jpg", srgb(shade * (.35 + .65 * ao(images["AO"]))))
    save("Kian_Cloth_Normal.png", lin(images["NORMAL"]))
    orm = np.concatenate([ao(images["AO"]), lin(images["ROUGHNESS"])[..., :1], lin(metal)[..., :1]], -1)
    save("Kian_Cloth_ORM.jpg", orm)
    mark = lin(marks)
    c = line(lin(skin["DIFFUSE"]))
    dark = np.array([.012, .009, .008])
    c = c * (1 - .93 * mark[..., :1]) + dark * .93 * mark[..., :1]
    c = c * (1 - .55 * mark[..., 1:2]) + np.array([.055, .034, .026]) * .55 * mark[..., 1:2]
    c = c * (1 - .60 * mark[..., 2:3]) + np.array([.030, .017, .012]) * .60 * mark[..., 2:3]
    save("Kian_Skin_Color.jpg", srgb(c * (.55 + .45 * ao(skin["AO"]))))
    save("Kian_Skin_Normal.png", lin(skin["NORMAL"]))
    save("Kian_Skin_ORM.jpg", np.concatenate([ao(skin["AO"]), lin(skin["ROUGHNESS"])[..., :1], np.zeros((SIZE, SIZE, 1))], -1))
    save("Kian_Eye_Color.jpg", lin(look["DIFFUSE"]))
    x, y = np.meshgrid((np.arange(512) + .5) / 512, (np.arange(512) + .5) / 512)
    lane, u = np.floor(x * 8), x * 8 % 1
    thread = sum(np.sin(u * f + lane * k + np.sin(y * 3 + lane) * 1.3) for f, k in ((38, 1.7), (61, 2.9), (97, 4.1))) / 3
    edge = np.clip(np.minimum(u, 1 - u) / .16, 0, 1) * np.clip(y / .30, 0, 1) ** .6
    alpha = np.clip((thread * .5 + .5) * .9 + edge * 1.1 - .55, 0, 1) * (edge > .02)
    tone = (.020 + .020 * (thread * .5 + .5))[..., None] * np.array([1., .92, .90])
    from PIL import Image
    rgba = np.concatenate([srgb(tone), alpha[..., None]], -1)
    Image.fromarray((np.clip(rgba[::-1], 0, 1) * 255 + .5).astype(np.uint8), "RGBA").save(os.path.join(OUT, "Kian_Hair.png"))
    print("PICTURES", flush=True)

    dress_up({o.name: v for o, v in ((bpy.data.objects[n], looks[n]) for n in looks)}, p, [cards[k] for k in ("Hair", "Brows", "Lashes")] + [low] + [e for e, _ in eyes])
    pieces, rig = [o for o in bpy.data.objects if o.type == "MESH" and o.parent], bpy.data.objects["Kian Rig"]
    for o in list(bpy.data.objects):
        if o not in pieces and o is not rig:
            bpy.data.objects.remove(o, do_unlink=True)

    # Real materials on the light mesh, so previews and exports look like the game.
    def dress(m, base, orm_=None, normal=None, rough=.5, double=False, clip=False):
        n, link = m.node_tree.nodes, m.node_tree.links.new
        for x in [x for x in n if x.type in ("TEX_IMAGE", "NORMAL_MAP", "SEPARATE_COLOR", "ATTRIBUTE")]:
            n.remove(x)
        s = n["Principled BSDF"]
        s.inputs["Roughness"].default_value = rough
        i = n.new("ShaderNodeTexImage")
        i.image = bpy.data.images.load(os.path.join(OUT, base))
        link(i.outputs[0], s.inputs["Base Color"])
        if clip:
            link(i.outputs[1], s.inputs["Alpha"])
        if orm_:
            i = n.new("ShaderNodeTexImage")
            i.image = bpy.data.images.load(os.path.join(OUT, orm_))
            i.image.colorspace_settings.name = "Non-Color"
            part = n.new("ShaderNodeSeparateColor")
            link(i.outputs[0], part.inputs[0])
            link(part.outputs[1], s.inputs["Roughness"])
            link(part.outputs[2], s.inputs["Metallic"])
        if normal:
            i = n.new("ShaderNodeTexImage")
            i.image = bpy.data.images.load(os.path.join(OUT, normal))
            i.image.colorspace_settings.name = "Non-Color"
            bend = n.new("ShaderNodeNormalMap")
            link(i.outputs[0], bend.inputs["Color"])
            link(bend.outputs[0], s.inputs["Normal"])
        m.use_backface_culling = not double
    cloth.name, face.name, iris.name = "Kian Cloth", "Kian Skin", "Kian Eye"
    dress(cloth, "Kian_Cloth_Color.jpg", "Kian_Cloth_ORM.jpg", "Kian_Cloth_Normal.png", double=True)
    dress(face, "Kian_Skin_Color.jpg", "Kian_Skin_ORM.jpg", "Kian_Skin_Normal.png")
    dress(iris, "Kian_Eye_Color.jpg", rough=.06)
    dress(bpy.data.materials["Kian Hair"], "Kian_Hair.png", rough=.42, double=True, clip=True)
    s = bpy.data.materials["Kian Lash"].node_tree.nodes["Principled BSDF"]
    s.inputs["Base Color"].default_value, s.inputs["Roughness"].default_value = (.012, .008, .006, 1), .6
    total = sum(tris(o) for o in pieces)
    print("GAME TRIANGLES", total, "BONES", len(rig.data.bones), "LOWEST", round(min(points(o)[:, 2].min() for o in pieces), 4), flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "kian_game_v01.blend"))


if __name__ == "__main__":
    HERO, BODY, OUT = sys.argv[1:4]
    SIZE = int(sys.argv[4]) if len(sys.argv) > 4 and sys.argv[4].isdigit() else 2048
    os.makedirs(OUT, exist_ok=True)
    again() if "--rig" in sys.argv else main()
    sys.stdout.flush()
    os._exit(0)
