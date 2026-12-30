"""People of Vesper: four bodies in winter clothes, and two of the King's court in long brocade. Light enough for a crowd. All adults.

  python Tools/people/game_citizens.py man|woman|elder|worker|lord|lady OUT_FOLDER [picture size] [--look]
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "kian")]
import bpy                                                                   # noqa: E402
import numpy as np                                                           # noqa: E402

import clothes as C                                                          # noqa: E402
import game_kian as G                                                        # noqa: E402
import head as Hd                                                            # noqa: E402
import human as H                                                            # noqa: E402
import kian as K                                                             # noqa: E402
import rigging as R                                                          # noqa: E402
from sculpt_beings import sheet                                              # noqa: E402
from sculpt_kit import noise                                                 # noqa: E402

A = np.array
M, F = "macrodetails/caucasian-male-", "macrodetails/caucasian-female-"
UM, UF = "macrodetails/universal-male-", "macrodetails/universal-female-"
# Body, height in metres, hem of the coat, colours: coat, trousers, scarf or cap; what is on the head.
PEOPLE = {
    "man": ({M + "young": .55, M + "old": .45, UM + "young-averagemuscle-averageweight": .55, UM + "old-averagemuscle-averageweight": .45, "head/head-square": .3, "nose/nose-volume-incr": .3}, 1.77, .52,
            ((.040, .028, .019), (.085, .062, .044)), ((.030, .031, .034), (.055, .056, .060)), ((.075, .078, .080), (.15, .15, .15)), "cap", .75),
    "woman": ({F + "young": 1.0, UF + "young-averagemuscle-averageweight": 1.0, "head/head-oval": .5, "cheek/@-cheek-bones-incr": .3}, 1.66, .34,
              ((.012, .030, .029), (.030, .062, .058)), ((.018, .017, .019), (.036, .034, .038)), ((.070, .014, .018), (.150, .040, .042)), "shawl", 0),
    "elder": ({M + "old": 1.0, UM + "old-averagemuscle-averageweight": 1.0, "nose/nose-volume-incr": .5, "ears/@-ear-scale-incr": .5}, 1.70, .40,
              ((.042, .043, .046), (.090, .092, .096)), ((.028, .025, .022), (.052, .047, .042)), ((.026, .030, .044), (.060, .068, .092)), "cap", 1.3),
    "worker": ({F + "young": .7, F + "old": .3, UF + "young-averagemuscle-averageweight": .7, UF + "old-averagemuscle-averageweight": .3, "head/head-square": .2}, 1.70, .86,
               ((.062, .044, .020), (.130, .095, .048)), ((.022, .028, .040), (.048, .058, .080)), ((.12, .10, .075), (.24, .21, .16)), "shawl", 0),
    # The court wears what the city has lost: whole cloth, colour, gold.
    "lord": ({M + "young": .35, M + "old": .65, UM + "young-averagemuscle-averageweight": .35, UM + "old-averagemuscle-averageweight": .65, "head/head-oval": .4, "nose/nose-volume-incr": .35}, 1.82, .115,
             ((.034, .005, .011), (.092, .016, .030)), ((.014, .013, .016), (.030, .028, .034)), ((.014, .012, .013), (.034, .029, .031)), "kolah", .95),
    "lady": ({F + "young": 1.0, UF + "young-averagemuscle-averageweight": 1.0, "head/head-oval": .7, "cheek/@-cheek-bones-incr": .4}, 1.71, .085,
             ((.006, .010, .034), (.020, .032, .092)), ((.014, .013, .016), (.030, .028, .034)), ((.030, .008, .022), (.080, .026, .056)), "veil", 0),
}
GOLD = (.46, .29, .095)


def borders(o, hem, wide=.017):
    """How near a point is to the edge of the cloth: the gold goes there, and a broad band with a running pattern along the hem."""
    import bmesh
    from mathutils.kdtree import KDTree
    bm = bmesh.new()
    bm.from_mesh(o.data)
    edge = [v.co.copy() for v in bm.verts if v.is_boundary]
    bm.free()
    tree = KDTree(len(edge))
    for i, c in enumerate(edge):
        tree.insert(c, i)
    tree.balance()
    c = G.points(o)
    near = np.array([tree.find(v)[2] for v in c])
    around = np.arctan2(c[:, 0], -c[:, 1])
    low = c[:, 2] - hem
    vine = np.exp(-((low - .075 - .020 * np.sin(around * 26)) / .0075) ** 2) + np.exp(-((low - .125) / .0050) ** 2)
    gold = np.maximum(np.clip((wide - near) / .004, 0, 1), np.clip(vine, 0, 1) * (low < .16))
    o.data.attributes.new("gold", "FLOAT", "POINT").data.foreach_set("value", gold.astype(np.float32))


def gilded(mat):
    """The same cloth with gold thread where the attribute says so."""
    n, link = mat.node_tree.nodes, mat.node_tree.links.new
    b = next(x for x in n if x.type == "BSDF_PRINCIPLED")
    a = n.new("ShaderNodeAttribute")
    a.attribute_name = "gold"
    for socket, value, kind in (("Base Color", (*GOLD, 1), "RGBA"), ("Roughness", .36, "FLOAT")):
        mix = n.new("ShaderNodeMix")
        mix.data_type = kind
        slots = (6, 7, 2) if kind == "RGBA" else (2, 3, 0)
        old = b.inputs[socket].links[0].from_socket
        link(a.outputs["Fac"], mix.inputs[0])
        link(old, mix.inputs[slots[0]])
        mix.inputs[slots[1]].default_value = value
        link(mix.outputs[slots[2]], b.inputs[socket])
    return mat


def sash(coat, mat):
    """A broad silk sash, wound three times."""
    c, z0 = G.points(coat), C.WAIST + .035
    ring = c[(np.abs(c[:, 2] - z0) < .022) & (np.abs(c[:, 0]) < .185)]
    mid = ring[:, 1].mean()
    a = np.arctan2(ring[:, 0], -(ring[:, 1] - mid))
    r = np.hypot(ring[:, 0], ring[:, 1] - mid)
    angles = np.linspace(-math.pi, math.pi, 49)
    reach = np.array([np.percentile(np.append(r[np.abs((a - x + math.pi) % (2 * math.pi) - math.pi) < .16], .10), 85) for x in angles])
    reach = np.convolve(np.concatenate([reach[-4:-1], reach, reach[1:4]]), np.ones(7) / 7, 'valid')
    reach[-1] = reach[0]
    def f(u, w):
        t = (u - .5) * 2 * math.pi
        fold = .0045 * np.abs(np.sin(w * math.pi * 3 + .5 * np.sin(t * 2))) + .010 * np.sin(w * math.pi) ** .5
        q = np.interp(t, angles, reach) + .006 + fold
        return np.stack([np.sin(t) * q, mid - np.cos(t) * q, z0 + (w - .5) * .105 + .010 * np.sin(t + .6)], 1)
    return sheet("Sash", f, 160, 34, mat, .003)


def kolah(eye, mat, band):
    """A tall felt hat, a little pushed back, with a gold band."""
    head = eye + (0, .088, .046)
    def f(u, w):
        a = u * 2 * math.pi
        up = np.minimum(w / .84, 1)
        r = np.where(w < .84, 1.0 - .10 * up + .04 * np.sin(up * math.pi), (1 - ((w - .84) / .16) ** 2) ** .5 * .87)
        z = .165 * up + .018 * np.clip((w - .84) / .16, 0, 1) - .020 * np.cos(a) * -1 * (1 - up)
        return head + np.stack([np.sin(a) * .091 * r, -np.cos(a) * .116 * r + .035 * up, z], 1)
    sheet("Kolah", f, 120, 60, mat, .004)
    def g(u, w):
        a, t = u * 2 * math.pi, w * 2 * math.pi
        r = 1.03 + .035 * np.cos(t)
        return head + np.stack([np.sin(a) * .091 * r, -np.cos(a) * .116 * r + .003, .020 + .017 * np.sin(t) + .020 * np.cos(a)], 1)
    return sheet("Band", g, 120, 16, band, .001)


def diadem(eye, band):
    head = eye + (0, .075, .02)
    def g(u, w):
        a, t = (u - .5) * 2 * math.pi, w * 2 * math.pi
        r, point = 1.055 + .020 * np.cos(t), .016 * np.exp(-((np.abs(a) - math.pi) / .20) ** 2)
        return head + np.stack([np.sin(a) * .106 * r, np.cos(a) * .124 * r, .060 + (.007 + point) * np.sin(t) + point * .6], 1)
    return sheet("Band", g, 160, 14, band, .001)


def shaped(recipe):
    raw, vt, g = H.load()
    p = H.turn(H.shape(raw.copy(), recipe))
    used = np.unique([i for f in g["body"] for i, _ in f])
    p[:, 2] -= p[used, 2].min()
    return p * (Hd.TALL / p[used, 2].max()), vt, g


def face(p, vt, g, beard, recipe):
    parts = Hd.regions()
    eyes = [p[np.unique([i for f in g[f"helper-{s}-eye"] for i, _ in f])] for s in "lr"]
    middle = [e.mean(0) for e in eyes]
    size = [np.linalg.norm(e - c, axis=1).max() for e, c in zip(eyes, middle)]
    eye = (middle[0] + middle[1]) / 2
    eye[0] = 0
    q = p - eye
    x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]
    sm = C.sm
    grown = sm(-.045 - z, -.006, .014) * (1 - sm(-.128 - z, -.004, .03)) * sm(.078 - y, 0, .02) * (1 - np.clip(parts["lips"] * 1.6, 0, 1))
    parts["beard"], parts["dirt"] = grown * min(1, beard), 0 * z
    faces = [f for f in g["body"] if p[[i for i, _ in f], 2].mean() > eye[2] - .30 and abs(p[[i for i, _ in f], 0].mean()) < .16]
    o = Hd.mesh("Head", p, faces, parts, vt)
    s = o.modifiers.new("s", "SUBSURF")
    s.levels = s.render_levels = 3
    Hd.apply_all(o)
    c = G.points(o)
    rim, brow = np.zeros(len(c)), np.zeros(len(c))
    w = c - eye
    for e, r, s in zip(middle, size, (1, -1)):
        t = np.linalg.norm(c - e, axis=1) / r
        rim = np.maximum(rim, (1 - sm(t, 1.08, 1.24)) * (c[:, 1] < e[1]) * np.where(c[:, 2] > e[2] - .002, .9, .35))
        u = np.clip((w[:, 0] * s - .012) / .040, 0, 1)
        line = .0165 + .0060 * np.sin(u * 2.4) - .004 * u ** 3
        strand = .5 + .5 * noise(c * [1, 1, .45], .0016, 3)
        brow = np.maximum(brow, np.exp(-((w[:, 2] - line) / (.0040 - .0022 * u)) ** 2) * (w[:, 0] * s > .010) * (w[:, 0] * s < .054) * (w[:, 1] < .02) * (.45 + .55 * strand))
    hair = np.clip((w[:, 2] - (.066 - 1.05 * np.clip(w[:, 1] - .034, 0, .10)) + .004 * noise(c, .006, 5)) / .006, 0, 1)      # Hair shows at the edge of cap and shawl.
    rim = np.maximum(rim, hair * .97)
    o.data.attributes.new("rim", "FLOAT", "POINT").data.foreach_set("value", np.maximum(rim, brow * .85).astype(np.float32))
    skin = Hd.skin_material()
    if beard > 1:           # An old man's beard is white.
        n, link = skin.node_tree.nodes, skin.node_tree.links
        s = n["Principled BSDF"] if "Principled BSDF" in n else next(x for x in n if x.type == "BSDF_PRINCIPLED")
        old = s.inputs["Base Color"].links[0].from_socket
        a, mix, tex, ramp = n.new("ShaderNodeAttribute"), n.new("ShaderNodeMix"), n.new("ShaderNodeTexNoise"), n.new("ShaderNodeMath")
        a.attribute_name, mix.data_type, tex.inputs["Scale"].default_value = "beard", "RGBA", 900
        ramp.operation = "MULTIPLY"
        link.new(a.outputs["Fac"], ramp.inputs[0])
        ramp.inputs[1].default_value = .85
        link.new(ramp.outputs[0], mix.inputs[0])
        link.new(old, mix.inputs[6])
        mix.inputs[7].default_value = (.42, .40, .38, 1)
        link.new(mix.outputs[2], s.inputs["Base Color"])
    o.data.materials.append(skin)
    mats = Hd.eye_material()
    for e, r, n in zip(middle, size, "LR"):
        Hd.eyeball("Eye" + n, e, r * .985, (0, -1, -.02), mats)
    return o, eye


def cap(p, g, eye, mat):
    """A knitted cap: the scalp itself, a little larger."""
    top = eye[2] + .036
    def f(u, w):
        a, b = u * 2 * math.pi, w
        r = 1.075 * np.where(b < .22, 1.03, 1) * np.sin(np.minimum(1, (1 - b) * 1.12) * math.pi / 2) ** .62
        z = top - .012 + .118 * np.clip(b, 0, 1) ** .9
        q = np.stack([np.sin(a) * .083 * r, eye[1] + .087 - np.cos(a) * .110 * r, z + .016 * np.cos(a) * -1 * (1 - b) + .0], 1)
        rib = .0016 * np.sin(a * 46) * (1 - b * .8)
        return q + np.stack([np.sin(a) * rib, -np.cos(a) * rib, 0 * a], 1)
    o = sheet("Cap", f, 220, 40, mat, .005)
    return o


def shawl(eye, mat, seed, brow=.155, mantle=0.):
    """One long cloth over the hair, round the neck and across the shoulders."""
    head = eye + (0, .075, .02)
    def f(u, w):
        a = (w - .5) * 2 * math.radians(180)
        fold = .006 * np.sin(a * 9 + u * 6 + seed) * u + .010 * noise(np.stack([a * .25, u * .7, u * 0], 1), .12, seed)
        crown = np.minimum(1, u / .20) ** .55
        rx = np.interp(u, [0, .20, .45, .62, .80, 1], [.0, .104, .106, .090, .150 + .035 * mantle, .205 + .050 * mantle])
        ry = np.interp(u, [0, .20, .45, .62, .80, 1], [.0, .121, .116, .102, .140 + .010 * mantle, .172 + .012 * mantle])
        z = np.interp(u, [0, .10, .20, .45, .62, .80, 1], [.112, .100, .060, -.055, -.140, -.215 - .035 * mantle, -.300 - .125 * mantle])
        opening = np.clip((math.radians(180) - np.abs(a)) / .5, 0, 1)       # The face looks out in front; the edges lie along the cheeks.
        front = np.exp(-((np.abs(a) - math.pi) / .55) ** 2)
        inner = front * np.exp(-((u - .30) / .16) ** 2)
        q = np.stack([np.sin(a) * (rx + fold), np.cos(a) * (ry + fold) - .012 * (u > .62), z], 1)
        q[:, 0] += np.sign(np.sin(a) + 1e-9) * inner * .062
        q[:, 1] += inner * .030
        return head + q
    return sheet("Shawl", f, 110, 170, mat, .004, lambda u, w, p: (np.abs((w - .5) * 2) > .84 + .10 * np.clip((.24 - u) / .10, 0, 1)) & (u > brow) & (u < .555))


def wrap(p, g, mat):
    """A thick scarf twice round the neck."""
    j = R.joints(p)
    n = (A(j["Neck"][0]) * .6 + A(j["Neck"][1]) * .4) + (0, -.005, .0)
    def f(u, w):
        a, t = u * 4 * math.pi, w * 2 * math.pi
        r = .072 + .012 * np.sin(a * .5) + (.022 + .003 * np.sin(a * 7)) * np.cos(t)
        return n + np.stack([np.sin(a) * r, -np.cos(a) * r * 1.08, (u - .5) * .048 + (.026 + .003 * np.sin(a * 5 + 1)) * np.sin(t) - .010 * np.cos(a) - .012], 1)
    return sheet("Scarf", f, 200, 28, mat, .002)


def main():
    who, out = sys.argv[1], sys.argv[2]
    size = int(sys.argv[3]) if len(sys.argv) > 3 and sys.argv[3].isdigit() else 1024
    os.makedirs(out, exist_ok=True)
    G.OUT = out
    recipe, tall, hem, cloth, legs, extra, wears, beard = PEOPLE[who]
    label = "Citizen " + who.capitalize()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    p0, vt, g = shaped(recipe)
    p = C.pose(p0, C.relaxed())
    C.HEM = hem
    court = who in ("lord", "lady")
    if wears != "cap":          # A closed coat.
        C.vee = lambda z: np.interp(z, [C.V_LOW, 1.44, 1.52, 1.62], [.0, .003, .030, .060])
    coat, trousers, boots = C.coat(p, g), C.trousers(p, g), C.boots(p, g)
    for o in (coat, trousers):   # A crowd needs no cloth simulation: the pleats are cut into the pattern.
        o.modifiers.clear()
        o.vertex_groups.clear()
    if court:
        if who == "lord":
            C.subdivide(coat, 1)
        else:
            C.smooth(coat, 10, .5, C.co(coat)[:, 2] > 1.16)
        borders(coat, hem, .017 if who == "lord" else .022)
    vest = C.torso(p, g, "Waistcoat", 1.0, 1.545, False)
    C.subdivide(vest, 2)
    C.put(vest, C.co(vest) + C.nor(vest) * .006)
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(vest.data)          # Only what an open collar shows.
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if abs(f.calc_center_median().x) > .105 or f.calc_center_median().z < (1.24 if wears == "cap" else 1.47) or f.calc_center_median().y > .02], context="FACES")
    bm.to_mesh(vest.data)
    bm.free()
    wrists = {s: C.wrist(p, s) for s in (1, -1)}
    hands = Hd.mesh("Hands", p, [f for f in g["body"] if (lambda q: abs(q[0]) > .22 and (q - wrists[1 if q[0] > 0 else -1][0]) @ wrists[1 if q[0] > 0 else -1][1] > -.05 and np.linalg.norm(q - wrists[1 if q[0] > 0 else -1][0]) < .26)(p[[i for i, _ in f]].mean(0))], Hd.regions(), vt)
    C.subdivide(hands, 2)
    for k in ("beard", "dirt", "rim"):
        hands.data.attributes.new(k, "FLOAT", "POINT")
    head, eye = face(p, vt, g, beard, recipe)
    hands.data.materials.append(head.data.materials[0])
    wool = gilded(K.fabric("Coat brocade", *cloth, 1500., .62, .6, .00045, dust=0.)) if court else K.fabric("Coat wool", *cloth)
    if court:
        silk = K.fabric("Sash silk", (.30, .185, .060), (.50, .32, .11), 1300, .46, .7, .0003, dust=0.)
        sash(coat, silk)
    for o, m, t in ((coat, wool, .005), (trousers, K.fabric("Trouser cloth", *legs, 1100, .9, .1, .0004, dust=.2), .002), (vest, K.fabric("Vest cloth", (.020, .019, .019), (.045, .042, .041), 900, .82, .2, .0004, dust=0.), .002),
                    (boots, K.leather("Boot leather", (.016, .011, .008), (.040, .028, .020), .50, .6, 700, dust=.2), .003)):
        K.dress(o, m, t, -1.)
    for s in "LR":
        K.dress(bpy.data.objects["Sole " + s], K.leather("Sole " + s, (.010, .008, .006), (.022, .016, .012), .6, .5, dust=.2))
    knit = K.fabric("Knit", *extra, 1300, .70, .8, .0004, dust=0.) if court else K.fabric("Knit", *extra, 700, .92, .6, .0012, dust=.1)
    if wears == "cap":
        cap(p, g, eye, knit)
        wrap(p, g, knit)
    elif wears == "kolah":
        kolah(eye, knit, silk)
    else:
        cloth_ = shawl(eye, knit, 3 if who == "woman" else 5 if who == "lady" else 8, .205 if wears == "veil" else .155, 1. if wears == "veil" else 0.)
        if wears == "veil":
            borders(cloth_, -9, .012)
            gilded(knit)
            diadem(eye, silk)
    k = tall / Hd.TALL
    for o in bpy.data.objects:
        if o.type == "MESH":
            G.only(o)
            for m in list(o.modifiers):
                bpy.ops.object.modifier_apply(modifier=m.name)
            C.put(o, G.points(o) * k)
    p, eye = p * k, eye * k
    if "--look" in sys.argv:
        from look import portrait
        portrait(os.path.join(out, who + "_look.png"), (0, 0, tall * .5), tall * 2.6, 24, (420, 640), samples=12, span=tall, lens=75)
        portrait(os.path.join(out, who + "_face.png"), (0, -.03, eye[2] - .05), 1.5, 24, (420, 640), samples=12, span=tall, lens=75)
        return

    def group(name, starts, budget, keep=()):
        found = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(starts)]
        high, low = G.joined("High " + name, found), G.joined(label + " " + name, found, keep)
        G.slim(low, budget)
        return low, high
    pairs = [group("Coat", ("Coat",), 6400 if court else 5200), group("Trousers", ("Trousers",), 1400), group("Boots", ("Boots", "Sole"), 1500), group("Vest", ("Waistcoat",), 500),
             group("Knit", ("Cap", "Scarf", "Shawl", "Kolah", "Sash", "Band"), 3400 if court else 2600), group("Hands", ("Hands",), 1500), group("Head", ("Head",), 4200), group("Eyes", ("EyeLball", "EyeRball"), 500)]
    lows = [a for a, _ in pairs]
    G.unwrap(lows, .003)
    for low, times in ((pairs[6][0], 2.1), (pairs[7][0], 2.0), (pairs[5][0], 1.2)):      # Faces deserve more of the picture than their size.
        uv = low.data.uv_layers[0].data
        a = np.empty(len(uv) * 2, np.float32)
        uv.foreach_get("uv", a)
        uv.foreach_set("uv", (a * times).astype(np.float32))
    G.only(*lows)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=.003, rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    file = "Citizen_" + who.capitalize()
    images, mat = G.bake(pairs, file, size, .006, .020)
    lin = lambda i: G.pixels(i)[..., :3]
    ao = np.clip(lin(images["AO"])[..., :1] * 1.15, 0, 1)
    G.save(file + "_Color.jpg", lin(images["DIFFUSE"]) * (.60 + .40 * ao))
    G.save(file + "_Normal.jpg", lin(images["NORMAL"]))
    G.save(file + "_ORM.jpg", np.concatenate([ao, lin(images["ROUGHNESS"])[..., :1], ao * 0], -1))
    mat.name = file.replace("_", " ")
    n, link = mat.node_tree.nodes, mat.node_tree.links.new
    for x in [x for x in n if x.type == "TEX_IMAGE"]:
        n.remove(x)
    s = n["Principled BSDF"]
    for kind, socket in (("Color", "Base Color"), ("ORM", "Roughness"), ("Normal", "Normal")):
        i = n.new("ShaderNodeTexImage")
        i.image = bpy.data.images.load(os.path.join(out, f"{file}_{kind}.jpg"))
        if kind != "Color":
            i.image.colorspace_settings.name = "Non-Color"
        if kind == "ORM":
            part = n.new("ShaderNodeSeparateColor")
            link(i.outputs[0], part.inputs[0])
            link(part.outputs[1], s.inputs[socket])
        elif kind == "Normal":
            b = n.new("ShaderNodeNormalMap")
            link(i.outputs[0], b.inputs["Color"])
            link(b.outputs[0], s.inputs[socket])
        else:
            link(i.outputs[0], s.inputs[socket])
    skirt = (1.085 * k, hem * k, G.points(pairs[0][0])) if hem < .7 else None
    rig = R.skeleton(label + " Rig", p, skirt)
    wear = R.Skin(p, {i for q in ("body", "helper-tights") for f in g[q] for i, _ in f}, skirt)
    for o in lows:
        wear.wear(o, rig, "Head" if o.name.endswith("Eyes") or (o.name.endswith("Knit") and wears == "cap" and False) else None, o.name.endswith("Coat"))
    for o in list(bpy.data.objects):
        if o not in lows and o is not rig:
            bpy.data.objects.remove(o, do_unlink=True)
    print("GAME TRIANGLES", sum(G.tris(o) for o in lows), flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, f"{who}_game_v01.blend"))


main()
sys.stdout.flush()
os._exit(0)
