"""A coat's skirt hangs beside the hands in the rest pose. Points of it that were tied to an arm flew up with the hand, and cuff points
tied to the skirt drew a strip of cloth after it.

    python3 free_hem.py IN.blend OUT.blend

Cut the cloth at the armpit and it falls into pieces: two sleeves, and the body of the coat. A sleeve follows the arm alone, the body no arm.
Both fade in over a hand's breadth below the armpit. Where sleeve and skirt were melted into one skin, each point goes to the side its surface
faces, and the few faces that bridged the two are removed: they lie hidden between arm and hip. Prints what still stretches when both arms are raised."""
import bpy, bmesh, numpy as np, sys
from math import radians

src, dst = sys.argv[-2:]
bpy.ops.wm.open_mainfile(filepath=src)
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
B = rig.data.bones
ARM = ("UpperArm", "Forearm", "Hand", "Fingers", "Tips", "Thumb")
CLOTH = ('Coat', 'Trim', 'Lapels', 'Waistcoat', 'Strap', 'Band', 'Knit', 'Cloth')
FADE = .05
PIT = .13                                             # Metres from the shoulder joint down to the armpit.


def points(objs):
    d = bpy.context.evaluated_depsgraph_get()
    return {o.name: np.array([o.matrix_world @ v.co for v in o.evaluated_get(d).data.vertices]) for o in objs}


def stretch(title):
    objs = [o for o in bpy.data.objects if o.type == 'MESH' and o.find_armature() and any(k in o.name for k in CLOTH)]
    for p in rig.pose.bones: p.matrix_basis.identity()
    bpy.context.view_layer.update(); a = points(objs)
    for s in ('UpperArm_R', 'UpperArm_L'):
        p = rig.pose.bones[s]; p.rotation_mode = 'XYZ'; p.rotation_euler = (radians(80), 0, 0)
    bpy.context.view_layer.update(); b = points(objs)
    for s in ('UpperArm_R', 'UpperArm_L'): rig.pose.bones[s].rotation_mode = 'QUATERNION'
    for p in rig.pose.bones: p.matrix_basis.identity()
    for o in objs:
        E = np.array([e.vertices[:] for e in o.data.edges]); n = o.name
        if len(a[n]) != len(o.data.vertices): continue
        more = np.linalg.norm(b[n][E[:, 0]] - b[n][E[:, 1]], axis=1) - np.linalg.norm(a[n][E[:, 0]] - a[n][E[:, 1]], axis=1)
        if (more > .04).any(): print(title, n, 'edges', int((more > .04).sum()), 'worst', more.max().round(2), 'm', *[(a[n][E[k]].round(2).tolist()) for k in np.argsort(-more)[:4]], 'below armpit', int(((more > .04) & (a[n][E].max(1)[:, 2] < B['UpperArm_L'].head_local.z - PIT - FADE)).sum()))


stretch('BEFORE')
modes = {p.name: p.rotation_mode for p in rig.pose.bones}
for o in bpy.data.objects:
    if o.type != 'MESH' or not any(k in o.name for k in CLOTH) or 'Weapon' in o.name: continue
    names = [g.name for g in o.vertex_groups]
    ids = {i for i, n in enumerate(names) if n.startswith(ARM)}
    if not ids: continue
    me = o.data; n = len(me.vertices)
    v = np.array([o.matrix_world @ x.co for x in me.vertices])
    w = np.array([sum(g.weight for g in x.groups if g.group in ids) for x in me.vertices])
    cut = B['UpperArm_L'].head_local.z - PIT
    low = v[:, 2] < cut
    root = list(range(n))

    def find(a):
        while root[a] != a: root[a] = root[root[a]]; a = root[a]
        return a

    key = {}                                          # Seams split vertices: join those that sit on the same point.
    for i in np.nonzero(low)[0]:
        k = tuple(np.round(v[i], 4)); j = key.setdefault(k, i); root[find(i)] = find(j)
    for e in me.edges:
        a, b = e.vertices
        if low[a] and low[b]: root[find(a)] = find(b)
    comp = {}
    for i in np.nonzero(low)[0]: comp.setdefault(find(i), []).append(int(i))
    # Melted together: a point is sleeve if it lies on the arm and looks away from it.
    pieces = []
    for c in comp.values():
        arm = np.zeros(n, bool); near = np.full(n, 9.); out = np.zeros(n)
        normal = np.array([(o.matrix_world.to_3x3() @ x.normal).normalized() for x in me.vertices])
        for side in ("_L", "_R"):
            for bone in ("UpperArm", "Forearm"):
                a, b = np.array(B[bone + side].head_local), np.array(B[bone + side].tail_local)
                if bone == "Forearm": b = b + (b - a) / np.linalg.norm(b - a) * .015
                t = np.clip(((v - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1); d = v - a - t[:, None] * (b - a); r = np.linalg.norm(d, axis=1)
                take = r < near; near[take] = r[take]; out[take] = ((d * normal).sum(1) / np.maximum(r, 1e-6))[take]
                past = ((v - b) @ (b - a)) > 0
                if bone == "Forearm": out[take & past] = -1
        arm[c] = (near[c] < .10) & (out[c] > .15)
        share = arm[c].mean()
        if (w[c] > .9).mean() < .04 or (w[c] < .1).mean() < .04 or share < .02:
            pieces.append((c, w[c].mean() > .55)); continue
        links = {i: [] for i in c}
        for e in me.edges:
            a, b = e.vertices
            if a in links and b in links: links[a].append(b); links[b].append(a)
        for _ in range(6):                            # Lone points join their neighbours.
            arm[c] = [(sum(arm[k] for k in links[i]) + arm[i]) * 2 > len(links[i]) + 1 for i in c]
        pieces += [([i for i in c if arm[i]], True), ([i for i in c if not arm[i]], False)]
        bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); inside = set(c)
        bridge = [f for f in bm.faces if len({bool(arm[x.index]) for x in f.verts if x.index in inside}) == 2 and min(v[x.index, 2] for x in f.verts) < cut - FADE]
        cutfaces = [f.index for f in bridge]; bm.free()
        me["bridge"] = cutfaces
    fixed = 0
    for c, sleeve in pieces:
        good = [i for i in c if (w[i] > .9 if sleeve else w[i] < .1)]
        for i in c:
            keep = min(1, max(0, (v[i, 2] - (cut - FADE)) / FADE)); gs = me.vertices[i].groups
            wrong = [g for g in gs if (g.group in ids) != sleeve]
            away = sum(g.weight for g in wrong) * (1 - keep); own = sum(g.weight for g in gs) - sum(g.weight for g in wrong)
            if away < .01: continue
            fixed += 1
            if own < .05:                             # Nothing right in it at all: do as the nearest good point does.
                if not good: continue
                j = min(good, key=lambda k: ((v[k] - v[i]) ** 2).sum()); copy = [(g.group, g.weight) for g in me.vertices[j].groups]
                for g in list(gs): g.weight = 0
                for g, share in copy: o.vertex_groups[g].add([i], share, 'REPLACE')
                continue
            wrong = {g.group for g in wrong}
            for g in gs: g.weight *= keep if g.group in wrong else (own + away) / own
    gone = list(me.get("bridge", []))
    if gone:
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in gone], context='FACES_ONLY')
        bmesh.ops.delete(bm, geom=[x for x in bm.edges if not x.link_faces], context='EDGES'); bm.to_mesh(me); bm.free()
        del me["bridge"]
    print('FREED', o.name, fixed, 'of', n, 'pieces', len(comp), 'parted', len(pieces), 'bridging faces removed', len(gone))
stretch('AFTER')
for p in rig.pose.bones: p.rotation_mode = modes[p.name]
bpy.ops.wm.save_as_mainfile(filepath=dst)
