"""Kian's clothes: a fitted long coat with wide lapels, dark shirt and waistcoat, trousers, boots, gloves, scarf.
The coat's skirt, sleeves and the trousers are draped by a cloth simulation, so the folds are where weight puts them."""
import sys; import os; HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('KIAN_WORK', os.path.join(HERE, 'work')); os.makedirs(WORK, exist_ok=True); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import math, time, bpy, bmesh, numpy as np, human as H
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from head import body, mesh, co, nor, apply_all, Nodes, strands, scatter
RNG = np.random.default_rng(21)
sm = lambda a, lo, hi: np.clip((a - lo) / (hi - lo), 0, 1) ** 2 * (3 - 2 * np.clip((a - lo) / (hi - lo), 0, 1))
WAIST, HEM, V_LOW = 1.085, .45, 1.265


def new(name, v, f, smooth=True):
    m = bpy.data.meshes.new(name); m.from_pydata([list(map(float, a)) for a in v], [], [list(map(int, a)) for a in f])
    m.polygons.foreach_set('use_smooth', [smooth] * len(m.polygons)); o = bpy.data.objects.new(name, m); bpy.context.collection.objects.link(o); return o


def put(o, c): o.data.vertices.foreach_set('co', np.asarray(c, np.float32).ravel()); o.data.update()


def group(o, name, w):
    g = o.vertex_groups.new(name=name)
    for i in np.nonzero(w > .001)[0]: g.add([int(i)], float(w[i]), 'REPLACE')


def subdivide(o, n, simple=False):
    s = o.modifiers.new('s', 'SUBSURF'); s.levels = s.render_levels = n
    if simple: s.subdivision_type = 'SIMPLE'
    apply_all(o); o.data.polygons.foreach_set('use_smooth', [True] * len(o.data.polygons))


def smooth(o, times, factor=.5, only=None):
    e = np.array([x.vertices for x in o.data.edges]); c = co(o); n = len(c); deg = np.bincount(e.ravel(), minlength=n)[:, None]
    for _ in range(times):
        a = np.zeros_like(c); np.add.at(a, e[:, 0], c[e[:, 1]]); np.add.at(a, e[:, 1], c[e[:, 0]]); d = (a / np.maximum(deg, 1) - c) * factor
        c = c + (d if only is None else d * only[:, None])
    put(o, c)


def tree(o): return BVHTree.FromPolygons(co(o).tolist(), [tuple(f.vertices) for f in o.data.polygons])


def simulate(cloths, colliders, frames):
    sc = bpy.context.scene; sc.frame_start, sc.frame_end = 1, frames
    for o in colliders: o.modifiers.new('hit', 'COLLISION'); o.collision.thickness_outer = .003; o.collision.cloth_friction = 8
    for o in cloths: o.modifiers['cloth'].point_cache.frame_end = frames
    for f in range(1, frames + 1): sc.frame_set(f)
    for o in cloths: apply_all(o)
    for o in colliders: o.modifiers.clear()


def cloth(o, mass, stiff, bend, pin, shrink=0., quality=6, selfhit=False):
    group(o, 'pin', pin); m = o.modifiers.new('cloth', 'CLOTH'); q = m.settings
    q.quality, q.mass, q.air_damping = quality, mass, 1.2
    q.tension_stiffness = q.compression_stiffness = stiff; q.shear_stiffness = stiff * .5; q.bending_stiffness = bend; q.tension_damping = q.compression_damping = 8; q.bending_damping = .6
    q.vertex_group_mass = 'pin'; q.pin_stiffness = 1.; q.shrink_min = shrink; m.collision_settings.distance_min = .003; m.collision_settings.use_self_collision = selfhit; m.collision_settings.self_distance_min = .003


def wrist(p, s):
    b, j, _ = H.rig(); k = 'LR'[s < 0]; w = H.joint(p, j, b[f'wrist.{k}']['head']); e = w - H.joint(p, j, b[f'lowerarm01.{k}']['head']); return w, e / np.linalg.norm(e)


def torso(p, g, name, low, neck, sleeve=True):
    """The upper body without hands or legs, from the smooth suit the base body carries."""
    fs = [f for f in g['helper-tights'] if p[[i for i, _ in f], 2].mean() > .80]
    o = mesh(name, p, fs); bm = bmesh.new(); bm.from_mesh(o.data); every = lambda: bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=every(), plane_co=(0, 0, low), plane_no=(0, 0, -1), clear_outer=False)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < low and abs(f.calc_center_median().x) < .30], context='FACES')
    bmesh.ops.bisect_plane(bm, geom=every(), plane_co=(0, -.02, neck), plane_no=(0, -.40, 1), clear_outer=True)
    for s in (1, -1):
        if sleeve: w, e = wrist(p, s); bmesh.ops.bisect_plane(bm, geom=[x for x in every() if (x.verts[0].co if hasattr(x, 'verts') else x.co).x * s > .25], plane_co=w + e * .004, plane_no=e, clear_outer=True)
        else: bmesh.ops.delete(bm, geom=[f for f in bm.faces if abs(f.calc_center_median().x) > .19 and f.calc_center_median().z > low], context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(o.data); bm.free(); return o


def vee(z):                          # Half the opening of the coat at a height.
    return np.interp(z, [V_LOW, 1.36, 1.46, 1.62], [.0, .046, .070, .076])


def coat(p, g):
    o = torso(p, g, 'Coat', WAIST, 1.585)
    bm = bmesh.new(); bm.from_mesh(o.data); every = lambda: bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=1, use_grid_fill=True)
    for s in (1, -1):                # Cut the deep V.
        for (z0, z1) in ((V_LOW, 1.36), (1.36, 1.46), (1.46, 1.62)):
            a, b = Vector((s * float(vee(z0)), 0, z0)), Vector((s * float(vee(z1)), 0, z1)); t = b - a
            part = [f for f in bm.faces if f.calc_center_median().y < -.01 and z0 - .03 < f.calc_center_median().z < z1 + .03 and abs(f.calc_center_median().x) < .13]
            geom = list({x for f in part for x in [*f.verts, *f.edges, f]}); bmesh.ops.bisect_plane(bm, geom=geom, plane_co=a, plane_no=(t.z, 0, -t.x))
    gone = [f for f in bm.faces if (c := f.calc_center_median()).y < -.01 and c.z > V_LOW and abs(c.x) < vee(c.z) - .0005]
    bmesh.ops.delete(bm, geom=gone, context='FACES'); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    # The skirt: cut as a flared panel with a few deep pleats, split in front.
    ring = [v for v in bm.verts if v.is_boundary and v.co.z < WAIST + .004 and abs(v.co.x) < .25]
    mid = np.array([0, np.mean([v.co.y for v in ring])]); ang = lambda v: math.atan2(v.co.x, -(v.co.y - mid[1]))     # 0 is the front.
    ring.sort(key=ang); front = min(range(len(ring)), key=lambda i: abs(ang(ring[i])))
    ring = ring[front:] + ring[:front + 1]
    rows = 40; prev = ring; A = [ang(v) for v in ring]; A[0], A[-1] = 0, 2 * math.pi; A = [a if a >= 0 else a + 2 * math.pi for a in A]
    r0 = [math.hypot(v.co.x, v.co.y - mid[1]) for v in ring]
    for k in range(1, rows + 1):
        t = k / rows; z = WAIST + (HEM - WAIST) * t; cur = []
        for a, r in zip(A, r0):
            pleat = .5 + .5 * math.cos(a * 7); back = .5 - .5 * math.cos(a)
            R = r * (1 + (.55 + .16 * back) * t ** .85 + .10 * t * pleat) + .015 * min(1, k / 5)
            gap = .03 + .42 * t ** .8                                            # The two edges part as they fall.
            aa = gap + a * (1 - gap / math.pi); cur.append(bm.verts.new((math.sin(aa) * R, mid[1] - math.cos(aa) * R * 1.02, z)))
        for i in range(len(ring) - 1): bm.faces.new((prev[i], cur[i], cur[i + 1], prev[i + 1]))
        prev = cur
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.to_mesh(o.data); bm.free()
    c, n = co(o), nor(o)
    if (n[:, 0] * c[:, 0]).sum() < 0: o.data.flip_normals()
    top = c[:, 2] > WAIST - .001
    put(o, c + nor(o) * (np.where(top, .0115, .010))[:, None]); smooth(o, 6, .5, top * 1.)
    subdivide(o, 1)
    c = co(o); z, x = c[:, 2], np.abs(c[:, 0]); arm = sm(x, .19, .27) * (z > 1.06)
    # Tailoring: held at the waist and the shoulders, free in the sleeves and the skirt.
    pin = np.where(z > WAIST - .012, 1 - .985 * arm, 0); pin = np.where((z > WAIST - .012) & (arm < .02), 1, pin)
    cloth(o, .45, 25, 5.0, np.clip(pin, 0, 1), -.010)
    print('coat', len(c), flush=True); return o


def trousers(p, g):
    fs = [f for f in g['helper-tights'] if .30 < p[[i for i, _ in f], 2].mean() < 1.12 and abs(p[[i for i, _ in f], 0].mean()) < .34]
    o = mesh('Trousers', p, fs); subdivide(o, 2); put(o, co(o) + nor(o) * .007); c = co(o)
    cloth(o, .3, 18, 1.6, (c[:, 2] > 1.02) * 1. + np.clip((.36 - c[:, 2]) / .03, 0, 1), -.045, 5); return o


def boots(p, g):
    fs = [f for f in g['helper-tights'] if p[[i for i, _ in f], 2].mean() < .47]
    o = mesh('Boots', p, fs); subdivide(o, 3); smooth(o, 14); c, n = co(o), nor(o); z = c[:, 2]
    a = np.arctan2(c[:, 0] - np.sign(c[:, 0]) * .165, c[:, 1])
    crease = lambda s: (1 - np.abs(np.sin(s))) ** 2.2
    ank = np.exp(-((z - .125) / .045) ** 2) * .0036 * (crease(z * 105 + 1.1 * np.sin(a * 2 + 1)) - .4) + np.exp(-((z - .27) / .08) ** 2) * .0016 * (crease(z * 62 + 1.6 * np.sin(a + 2)) - .4)
    cuff = .004 * sm(z, .425, .430); c = c + n * (.0080 + .003 * sm(z, .2, .4) + ank + cuff)[:, None]
    toe = np.clip((-.075 - c[:, 1]) / .12, 0, 1) * (z < .12); c[:, 1] -= .016 * toe ** 1.5; c[:, 0] -= (c[:, 0] - np.sign(c[:, 0]) * .205) * .22 * toe ** 2                 # A longer, narrower toe.
    c[:, 2] = np.maximum(c[:, 2], .016); put(o, c)
    # Soles with a heel, cut from the outline of the foot.
    from mathutils.geometry import convex_hull_2d
    for s in (1, -1):
        q = c[(np.sign(c[:, 0]) == s) & (z < .050)][:, :2]; h = q[convex_hull_2d([Vector(x) for x in q])]; m = h.mean(0)
        L = np.linalg.norm(np.diff(h, axis=0, append=h[:1]), axis=1); u = np.concatenate([[0], np.cumsum(L)]); T = np.linspace(0, u[-1], 121)[:-1]; hh = np.concatenate([h, h[:1]]); h = np.stack([np.interp(T, u, hh[:, k]) for k in (0, 1)], 1)
        for _ in range(5): h = h * .5 + (np.roll(h, 1, 0) + np.roll(h, -1, 0)) * .25
        d = h - m; d /= np.linalg.norm(d, axis=1, keepdims=True); y = h[:, 1]; heel = sm(y, m[1] + .035, m[1] + .042)
        V, F = [], []; N = len(h)
        for off, zz in ((.0045, None), (.0055, .012), (.0060, .021), (.0035, .025), (-.004, .026)):
            lo = np.where(heel > .5, 0, .0060 + .004 * np.clip((m[1] - .09 - y) / .05, 0, 1)); V.append(np.column_stack([h + d * off, lo if zz is None else np.full(N, zz)]))
        for k in range(4): F += [(k * N + i, k * N + (i + 1) % N, (k + 1) * N + (i + 1) % N, (k + 1) * N + i) for i in range(N)]
        V.append([[m[0], m[1], .006]]); F += [(i, 5 * N, (i + 1) % N) for i in range(N)]
        new(f'Sole {"LR"[s < 0]}', np.concatenate(V), F)
    return o


def gloves(p, g):
    out = []; W = {s: wrist(p, s) for s in (1, -1)}
    for f in g['body']:
        q = p[[i for i, _ in f]].mean(0)
        s = 1 if q[0] > 0 else -1; w, e = W[s]
        if abs(q[0]) > .22 and (q - w) @ e > -.045 and np.linalg.norm(q - w) < .26: out.append(f)
    o = mesh('Gloves', p, out); subdivide(o, 2); c, n = co(o), nor(o); put(o, c + n * .0016); return o


def turned(axis, deg):
    a = np.array(axis, float); a /= np.linalg.norm(a); t = math.radians(deg); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(t) * K + (1 - math.cos(t)) * K @ K


def pose(p, moves):
    """Bend the bare body on its own skeleton. moves: bone -> list of (axis, degrees), in world axes."""
    bones, joints, weights = H.rig(); done = {}
    def world(b):
        if b is None: return np.eye(3), np.zeros(3)
        if b not in done:
            R, T = world(bones[b]['parent']); h = H.joint(p, joints, bones[b]['head']); M = np.eye(3)
            for ax, d in moves.get(b, []): M = turned(ax, d) @ M
            done[b] = (R @ M, R @ (h - M @ h) + T)
        return done[b]
    out, tot = np.zeros_like(p), np.zeros(len(p))
    for b, w in weights.items():
        i = np.array([x[0] for x in w]); a = np.array([x[1] for x in w]); R, T = world(b); out[i] += a[:, None] * (p[i] @ R.T + T); tot[i] += a
    ok = tot > .01; q = p.copy(); q[ok] = out[ok] / tot[ok][:, None]; return q


def relaxed():
    m = {}
    for s, k in (('L', 1), ('R', -1)):
        m[f'upperarm01.{s}'] = [((0, 1, 0), k * 27), ((0, 0, 1), -k * 5)]; m[f'clavicle.{s}'] = [((0, 1, 0), k * 2)]
        m[f'lowerarm01.{s}'] = [((1, 0, 0), -4)]
        for f in range(2, 6):
            for j, d in ((1, 16 + 3 * f), (2, 22), (3, 14)): m[f'finger{f}-{j}.{s}'] = [((-.35, 1, .15 * k), k * d)]
        m[f'finger1-2.{s}'] = [((0, 0, 1), -k * 12)]
        m[f'upperleg01.{s}'] = [((0, 1, 0), k * 3.5)]
    return m


if __name__ == '__main__':
    from look import portrait
    bpy.ops.wm.read_factory_settings(use_empty=True)
    p, vt, g = body(); p = pose(p, relaxed()); t = time.time(); np.save(os.path.join(WORK, 'p.npy'), p)
    c, tr = coat(p, g), trousers(p, g); bt = boots(p, g); gl = gloves(p, g)
    vest = torso(p, g, 'Waistcoat', 1.0, 1.545, False); subdivide(vest, 2); put(vest, co(vest) + nor(vest) * .008); smooth(vest, 10)
    legs = mesh('Hit', p, [f for f in g['helper-tights']]); subdivide(legs, 1)
    simulate([tr], [legs], 26); print('trousers', time.time() - t, flush=True)
    simulate([c], [legs, tr], int(sys.argv[1]) if len(sys.argv) > 1 else 50); print('coat', time.time() - t, flush=True)
    bpy.data.objects.remove(legs); b = mesh('Body', p, g['body']); subdivide(b, 1)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, 'drape.blend'))
    if 'look' in sys.argv: portrait(os.path.join(WORK, 'c_a.png'), (0, 0, .95), 4.6, 24, (460, 700), samples=16, span=1.5, lens=80); portrait(os.path.join(WORK, 'c_b.png'), (0, 0, .95), 4.6, 160, (460, 700), samples=16, span=1.5, lens=80)
    if 'look' in sys.argv: portrait(os.path.join(WORK, 'c_c.png'), (0, 0, 1.25), 2.2, 10, (600, 700), samples=16, span=1.5, lens=80)
