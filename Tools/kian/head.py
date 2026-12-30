"""Kian's head: skin with pores and stubble, wet eyes, lashes, brows and hair made of strands. Look version, for Cycles."""
import sys; import os; HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('KIAN_WORK', os.path.join(HERE, 'work')); os.makedirs(WORK, exist_ok=True); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import math, bpy, numpy as np, human as H
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from recipe import KIAN
RNG = np.random.default_rng(7)
PART = -.020                      # Where the hair is parted, from the middle of the face
TALL = 1.83
GAZE = (.0, -1, -.045)
IRIS = ((.006, .003, .002), (.040, .017, .007), (.115, .055, .020), (.070, .030, .010))      # Dark, middle and pale threads, and the glow round the pupil.
BROW = (.0080, .0135, .0036, .0056)                                          # Height at the nose, rise, drop at the tail, half thickness.
PUPIL = .185


def body():
    """Everything in metres, standing on zero."""
    KIAN.pop("asym/asym-nose-1-l", 0)
    raw, vt, g = H.load()
    v = H.shape(raw.copy(), KIAN)
    p = H.turn(v)
    used = np.unique([i for f in g['body'] for i, _ in f])
    p[:, 2] -= p[used, 2].min()
    p *= TALL / p[used, 2].max()
    return p, vt, g


def region(paths, power=1.0):       # Where a face shape acts is a map of that part of the face.
    v = np.zeros((19158, 3))
    for q in paths:
        d = np.zeros_like(v); H.target(d, q, 1.0); v = np.maximum(v, np.abs(d))
    w = np.linalg.norm(v, axis=1)
    return np.clip(w / np.percentile(w[w > 0], 92), 0, 1) ** power


def regions():
    return {
        'lips': region(['mouth/mouth-upperlip-volume-incr', 'mouth/mouth-lowerlip-volume-incr']),
        'nose': region(['nose/nose-volume-incr', 'nose/nose-point-width-incr']),
        'cheek': region(['cheek/l-cheek-volume-incr', 'cheek/r-cheek-volume-incr']),
        'ear': region(['ears/l-ear-scale-incr', 'ears/r-ear-scale-incr']),
        'bag': region(['eyes/l-eye-bag-incr', 'eyes/r-eye-bag-incr']),
        'chin': region(['chin/chin-jaw-drop-incr', 'chin/chin-width-incr', 'chin/chin-height-incr']),
    }


def mesh(name, p, faces, attrs=None, uv=None):
    ids = np.unique([i for f in faces for i, _ in f])
    re = np.full(len(p), -1); re[ids] = range(len(ids))
    m = bpy.data.meshes.new(name)
    m.from_pydata(p[ids].tolist(), [], [[int(re[i]) for i, _ in f] for f in faces])
    m.polygons.foreach_set('use_smooth', [True] * len(m.polygons))
    for k, a in (attrs or {}).items():
        m.attributes.new(k, 'FLOAT', 'POINT').data.foreach_set('value', a[ids].astype(np.float32))
    if uv is not None:
        m.uv_layers.new(name='UV').data.foreach_set('uv', np.array([uv[t] for f in faces for _, t in f], np.float32).ravel())
    o = bpy.data.objects.new(name, m); bpy.context.collection.objects.link(o)
    return o


def apply_all(o):
    d = bpy.context.evaluated_depsgraph_get(); m = bpy.data.meshes.new_from_object(o.evaluated_get(d)); o.modifiers.clear(); o.data = m


def co(o):
    a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3).astype(float)


def nor(o):
    a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get('normal', a); return a.reshape(-1, 3).astype(float)


def attr(o, k):
    a = np.empty(len(o.data.vertices), np.float32); o.data.attributes[k].data.foreach_get('value', a); return a.astype(float)


class Nodes:
    """Short hand for building a shader."""
    def __init__(s, name):
        s.mat = bpy.data.materials.new(name); s.mat.use_nodes = True
        s.t = s.mat.node_tree; s.out = s.t.nodes['Material Output']; s.bsdf = s.t.nodes['Principled BSDF']

    def n(s, kind, **kw):
        x = s.t.nodes.new('ShaderNode' + kind)
        ins = kw.pop('ins', {})
        for k, a in kw.items(): setattr(x, k, a)
        for k, a in ins.items(): s.put(x, k, a)
        return x

    def put(s, node, key, a):
        i = node.inputs[key]
        if isinstance(a, bpy.types.NodeSocket): s.t.links.new(a, i)
        elif isinstance(a, bpy.types.Node): s.t.links.new(a.outputs[0], i)
        else: i.default_value = (*a, 1) if isinstance(a, tuple) and len(a) == 3 and i.type == 'RGBA' else a

    def math(s, op, a, b=0.0, c=None, clamp=False):
        x = s.n('Math', operation=op, use_clamp=clamp); s.put(x, 0, a); s.put(x, 1, b)
        if c is not None: s.put(x, 2, c)
        return x.outputs[0]

    def mix(s, f, a, b, blend='MIX'):
        x = s.n('Mix', data_type='RGBA', blend_type=blend)
        for k, val in ((0, f), (6, a), (7, b)): s.put(x, k, val)
        return x.outputs[2]

    def attr(s, name): return s.n('Attribute', attribute_name=name).outputs['Fac']

    def noise(s, scale, detail=4, rough=.55, vec=None, distortion=0):
        x = s.n('TexNoise', ins={'Scale': scale, 'Detail': detail, 'Roughness': rough, 'Distortion': distortion})
        s.put(x, 'Vector', vec or s.pos()); return x.outputs[0]

    def voro(s, scale, feature='F1', vec=None, rnd=1.0):
        x = s.n('TexVoronoi', feature=feature, ins={'Scale': scale, 'Randomness': rnd}); s.put(x, 'Vector', vec or s.pos()); return x.outputs[0]

    def pos(s):
        if not hasattr(s, '_p'): s._p = s.n('TexCoord').outputs['Object']
        return s._p

    def ramp(s, f, *stops):
        x = s.n('ValToRGB'); s.put(x, 0, f); e = x.color_ramp.elements
        while len(e) < len(stops): e.new(.5)
        for k, (at, col) in enumerate(stops): e[k].position = at; e[k].color = (*col, 1) if isinstance(col, tuple) else (col, col, col, 1)
        return x.outputs[0]

    def bump(s, height, dist, strength=1.0, normal=None):
        x = s.n('Bump', ins={'Height': height, 'Distance': dist, 'Strength': strength})
        if normal is not None: s.put(x, 'Normal', normal)
        return x.outputs[0]


def skin_material():
    s = Nodes('Skin'); b = s.bsdf
    big, mid, fine = s.noise(38, 5, .6), s.noise(160, 4, .6), s.noise(900, 3, .6)
    c = s.mix(s.ramp(big, (.35, 0.), (.68, 1.)), (.47, .275, .180), (.415, .232, .148))                                     # olive, uneven
    c = s.mix(s.math('MULTIPLY', s.ramp(mid, (.40, 0.), (.70, 1.)), .14), c, (.33, .165, .105))
    red = s.math('ADD', s.math('MULTIPLY', s.attr('nose'), .10), s.math('ADD', s.math('MULTIPLY', s.attr('cheek'), .10), s.math('MULTIPLY', s.attr('ear'), .16)), clamp=True)
    c = s.mix(red, c, (.44, .135, .085))
    c = s.mix(s.math('MULTIPLY', s.attr('bag'), .06), c, (.20, .105, .085))
    c = s.mix(s.math('MULTIPLY', s.attr('beard'), .34), c, (.150, .112, .092))
    lips = s.math('MULTIPLY', s.math('SUBTRACT', s.attr('lips'), .22), 1.7, clamp=True)
    c = s.mix(s.math('MULTIPLY', lips, .60), c, (.36, .135, .110))
    c = s.mix(s.math('MULTIPLY', s.attr('dirt'), s.ramp(s.noise(70, 8, .7), (.42, 0.), (.62, 1.))), c, (.055, .038, .030))
    c = s.mix(s.ramp(s.voro(95), (.0, .7), (.040, 0.)), c, (.12, .055, .035))                                             # moles, few
    c = s.mix(s.math('MULTIPLY', s.ramp(s.voro(780), (.0, 1.), (.32, 0.)), .30), c, (.20, .095, .060))        # Pores hold a little shade.
    c = s.mix(s.math('MULTIPLY', s.ramp(s.noise(260, 5, .7), (.52, 0.), (.72, 1.)), .22), c, (.38, .150, .100))
    c = s.mix(s.math('MULTIPLY', s.attr('rim'), .92), c, (.020, .009, .007))
    s.put(b, 'Base Color', c)
    s.put(b, 'Subsurface Weight', s.math('SUBTRACT', 1., s.attr('rim'), clamp=True)); s.put(b, 'Subsurface Radius', (1.0, .30, .14)); s.put(b, 'Subsurface Scale', .0036)
    pores = s.voro(1150); pores2 = s.voro(2300)
    r = s.math('ADD', .37, s.math('MULTIPLY', s.ramp(mid, (.3, 0.), (.75, 1.)), .20))
    r = s.math('SUBTRACT', r, s.math('MULTIPLY', s.attr('nose'), .09)); r = s.math('SUBTRACT', r, s.math('MULTIPLY', lips, .10))
    s.put(b, 'Roughness', r); s.put(b, 'Specular IOR Level', s.math('SUBTRACT', .42, s.math('MULTIPLY', s.attr('beard'), .34)))
    n = s.bump(s.math('POWER', pores, .6), .00050, .85); n = s.bump(pores2, .00022, .6, n); n = s.bump(fine, .00070, .65, n); n = s.bump(s.noise(330, 4, .6, distortion=1.2), .00080, .5, n); n = s.bump(mid, .0016, .5, n)
    s.put(b, 'Normal', n)
    return s.mat


def eye_material():
    s = Nodes('Eyeball'); b = s.bsdf
    a = s.attr('angle')                      # 0 at the middle of the pupil, in radians.
    v = s.n('Attribute', attribute_name='polar').outputs['Vector']
    fib = s.noise(1.0, 5, .65, vec=s.n('Mapping', ins={'Vector': v, 'Scale': (13, 1.6, 1)}).outputs[0])
    iris = s.ramp(fib, (.32, IRIS[0]), (.50, IRIS[1]), (.72, IRIS[2]))
    iris = s.mix(s.ramp(a, (.17, .6), (.30, 0.)), iris, IRIS[3])
    iris = s.mix(s.ramp(a, (.425, 0.), (.52, .97)), iris, (.008, .005, .004))
    c = s.mix(s.ramp(a, (PUPIL, 0.), (PUPIL + .018, 1.)), (.0006, .0006, .0007), iris)
    vein = s.math('MULTIPLY', s.ramp(s.voro(520, 'DISTANCE_TO_EDGE', vec=s.n('Mapping', ins={'Vector': s.pos(), 'Scale': (1, 1, 1)}).outputs[0]), (.0, 1.), (.045, 0.)), s.ramp(a, (.6, 0.), (1.25, .55)))
    white = s.mix(s.math('MULTIPLY', vein, .35), (.50, .47, .445), (.50, .20, .16)); white = s.mix(s.ramp(a, (.75, 0.), (1.45, .45)), white, (.42, .26, .21))
    s.put(b, 'Base Color', s.mix(s.ramp(a, (.525, 0.), (.585, 1.)), c, white))
    s.put(b, 'Specular IOR Level', 0.); s.put(b, 'Roughness', .6); s.put(b, 'Subsurface Weight', .08); s.put(b, 'Subsurface Scale', .002)
    g = Nodes('Cornea'); g.put(g.bsdf, 'Transmission Weight', 1.0); g.put(g.bsdf, 'Roughness', .015); g.put(g.bsdf, 'IOR', 1.25); g.put(g.bsdf, 'Base Color', (1., 1., 1.))
    tr = g.n('BsdfTransparent'); lp = g.n('LightPath'); mx = g.n('MixShader'); g.t.links.new(lp.outputs['Is Shadow Ray'], mx.inputs[0]); g.t.links.new(g.bsdf.outputs[0], mx.inputs[1]); g.t.links.new(tr.outputs[0], mx.inputs[2]); g.t.links.new(mx.outputs[0], g.out.inputs[0])
    return s.mat, g.mat


def eyeball(name, c, r, look, mats):
    nr, ns = 90, 96
    look = np.array(look) / np.linalg.norm(look); side = np.cross([0, 0, 1], look); side /= np.linalg.norm(side); up = np.cross(look, side)
    th = np.concatenate([np.linspace(0, .62, 50), np.linspace(.64, math.pi, nr - 50)]); ph = np.arange(ns) * 2 * math.pi / ns
    T, P = np.meshgrid(th, ph, indexing='ij')
    for part, mat in (('ball', mats[0]), ('wet', mats[1])):
        if part == 'ball': rad = r * (1 - .085 * np.clip((.56 - T) / .10, 0, 1) + .02 * np.clip((.2 - T) / .2, 0, 1))    # The iris sits back.
        else: rad = r * (1.002 + .070 * np.clip(1 - (T / .62) ** 2, 0, 1) ** .9)
        q = c + (look * np.cos(T)[..., None] + (side * np.cos(P)[..., None] + up * np.sin(P)[..., None]) * np.sin(T)[..., None]) * rad[..., None]
        idx = np.arange(nr * ns).reshape(nr, ns); n = np.roll(idx, -1, 1)
        f = np.stack([idx[:-1], idx[1:], n[1:], n[:-1]], -1).reshape(-1, 4)
        if part == 'wet': f = f[T.ravel()[f].max(1) < .60]                      # Only over the iris, never over the lids.
        m = bpy.data.meshes.new(name + part); m.from_pydata(q.reshape(-1, 3).tolist(), [], f.tolist()); m.polygons.foreach_set('use_smooth', [True] * len(f))
        m.attributes.new('angle', 'FLOAT', 'POINT').data.foreach_set('value', T.ravel().astype(np.float32))
        m.attributes.new('polar', 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', np.stack([np.cos(P), np.sin(P) * 1.0, T * 6], -1).ravel().astype(np.float32))
        m.materials.append(mat); o = bpy.data.objects.new(name + part, m); bpy.context.collection.objects.link(o)


def strands(name, paths, r0, r1, mat):
    """paths: (count, points, 3)."""
    n, k = paths.shape[:2]
    h = bpy.data.hair_curves.new(name); h.add_curves([k] * n)
    h.attributes['position'].data.foreach_set('vector', paths.reshape(-1, 3).astype(np.float32).ravel())
    t = np.linspace(0, 1, k); w = np.broadcast_to(np.asarray(r0).reshape(-1, 1), (n, 1)) * (1 - t ** 3) + r1 * t ** 3
    a = h.attributes.get('radius') or h.attributes.new('radius', 'FLOAT', 'POINT'); a.data.foreach_set('value', w.astype(np.float32).ravel())
    h.materials.append(mat); o = bpy.data.objects.new(name, h); bpy.context.collection.objects.link(o); return o


def hair_material(name='Hair', melanin=1.0, rough=.24):
    s = Nodes(name); x = s.n('BsdfHairPrincipled', parametrization='MELANIN')
    for k, a in (('Melanin', melanin), ('Melanin Redness', .0), ('Roughness', rough), ('Radial Roughness', .42), ('Coat', .08), ('IOR', 1.55), ('Random Roughness', .25), ('Random Color', .06)):
        if k in x.inputs: x.inputs[k].default_value = a
    s.t.links.new(x.outputs[0], s.out.inputs[0]); return s.mat


class Skull:
    """The scalp as something to lie on."""
    def __init__(s, o, eye):
        s.p, s.n = co(o), nor(o); q = s.p - eye; x = np.abs(q[:, 0])
        # Without the ears: hair runs behind them.
        box = (q[:, 1] > .076) & (q[:, 1] < .136) & (q[:, 2] > -.058) & (q[:, 2] < .016)
        rim = x[(q[:, 1] > .066) & (q[:, 1] < .076) & (np.abs(q[:, 2]) < .03)].max(); print('half head', rim, 'ear', x[box].max())
        s.p[:, 0] = np.where(box & (x > rim - .001), np.sign(q[:, 0]) * (rim - .001), s.p[:, 0])
        s.f = [tuple(f.vertices) for f in o.data.polygons]; s.tree = BVHTree.FromPolygons(s.p.tolist(), s.f)

    def out(s, q, gap, hold=None):
        """Push points out to 'gap' over the surface. Where 'hold' is set they may not stand further off either."""
        for i in range(len(q)):
            hit, nn, _, d = s.tree.find_nearest(q[i])
            if hit is None: continue
            away = (Vector(q[i]) - hit).dot(nn)
            if away < gap[i]: q[i] = np.array(hit + nn * gap[i])
            elif hold is not None and hold[i] and away > gap[i] * 1.15: q[i] = q[i] + (np.array(hit + nn * gap[i] * 1.15) - q[i]) * .75
        return q


def hairline(p, eye, ear):
    """Above zero is scalp. ear: (front, back, top, bottom) in the frame of the eyes."""
    q = p - eye; x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]
    ef, eb, et, elow = ear
    front = z - (.064 - .010 * (x / .05) ** 2 + .007 * np.clip((x - .026) / .02, 0, 1))
    edge = ef - .036 + .55 * np.clip(.030 - z, 0, .1) - .62 * np.clip(z - .034, 0, .1)                   # The temple corner, rounded.
    temple = np.minimum(y - edge, np.where(y < ef + .004, z + .006, z - (et + .003)))
    behind = np.minimum(y - (eb + .004), z - (elow - .034 + .10 * np.clip((x - .035) / .03, 0, 1) * 0))
    top = np.maximum(np.minimum(front, .05), temple)
    return np.maximum(top, behind)


def comb(skull, eye, ear, count=3000, steps=52, seed=3):
    """Swept back from the forehead, over the temple, behind the ear, down to the collar. Straight."""
    rng = np.random.default_rng(seed); ef, eb, et, elow = ear
    p, n = skull.p, skull.n
    ok = np.where(hairline(p, eye, ear) > 0)[0]
    pick = rng.permutation(len(ok))[:count]; root = p[ok][pick].copy(); rn = n[ok][pick].copy()
    rel = root - eye; N = len(root)
    side = np.where(rel[:, 0] > PART, 1., -1.)
    back = np.clip((rel[:, 1] - .110) / .06, 0, 1); high = np.clip((rel[:, 2] - .055) / .06, 0, 1); near = np.clip(1 - np.abs(rel[:, 0] - PART) / .05, 0, 1)
    way = np.stack([side * (.95 - .80 * back), .72 - .30 * back + .45 * (1 - high), -.15 - .75 * back - .30 * (1 - high)], 1) + rng.normal(0, .045, (N, 3))
    way -= rn * (way * rn).sum(1, keepdims=True); way /= np.linalg.norm(way, axis=1, keepdims=True)
    lift = .16 + .75 * high * np.clip(1 - (rel[:, 1] + .05) / .12, 0, 1)               # Height over the forehead.
    d = way + rn * lift[:, None]; d /= np.linalg.norm(d, axis=1, keepdims=True)
    fall = (rel[:, 2] < .078) & (rel[:, 1] < .0) & (rel[:, 0] > PART + .024) & (rel[:, 0] < PART + .036) & (rng.random(N) < .0)       # The strands that never stay.
    even, even2 = rng.random(N), rng.random(N)
    arc = .135 + .130 * high + .055 * np.clip((.10 - rel[:, 1]) / .14, 0, 1) - .070 * np.clip((.03 - rel[:, 2]) / .09, 0, 1); arc *= .84 + .16 * even
    arc[fall] = .150 + .03 * even[fall]
    step = arc / (steps - 1)
    layer = .0022 + .0100 * rng.random(N) * (.4 + .6 * high); crest = .019 * high * np.clip(1 - np.abs(rel[:, 1] + .005) / .10, 0, 1)
    q = root - rn * .002; path = [q.copy()]; bend = rng.normal(0, .035, (N, 3))
    for k in range(1, steps):
        t = k / (steps - 1); r = q - eye
        g = np.stack([np.zeros(N), np.zeros(N), np.full(N, -1.)], 1) * np.where(fall, .10 + .55 * t, .055 + .24 * t + .14 * np.clip((r[:, 1] - .10) / .05, 0, 1))[:, None]
        g[fall] += np.array([.30, .02, 0]) * max(0, .5 - t) * 2
        # Combed towards a place just behind the ear, more so the nearer it gets.
        aim = np.stack([np.zeros(N), eb + .012 + .010 * even - r[:, 1], et - .010 - .035 * even2 - r[:, 2]], 1); aim /= np.linalg.norm(aim, axis=1, keepdims=True) + 1e-6
        w = np.clip((et + .115 - r[:, 2]) / .080, 0, 1) * (r[:, 1] < eb + .004) * (np.abs(r[:, 0]) > .035) * (r[:, 2] > et - .02) * ~fall
        d = d * (1 - .22 * w[:, None]) + aim * (.22 * w)[:, None]
        d = d + g * (1 - .8 * w)[:, None] + bend * .10 * t + np.stack([np.zeros(N), np.zeros(N), -.34 * ((r[:, 1] > eb) & (r[:, 2] < et + .075) & (np.abs(r[:, 0]) > .03))], 1); d /= np.linalg.norm(d, axis=1, keepdims=True)
        q = q + d * step[:, None]; r = q - eye
        a = np.clip((et + .003 - r[:, 2]) / .008, 0, 1); lim = (ef - .05) * (1 - a) + (eb + .006 + .006 * even) * a              # Behind the ear, not across it.
        lack = np.clip(lim - r[:, 1], 0, None) * (a > 0) * (np.abs(r[:, 0]) > .040) * (~fall); go = np.minimum(lack, step * 1.1); q[:, 1] += go; q[:, 2] += np.where(lack > step, step * .6, 0)
        grow = min(1, k / 7); gap = (layer + crest * math.sin(math.pi * min(1, t * 2.4)) * (t < .42)) * grow
        q = skull.out(q, gap, (q[:, 2] > eye[2] + elow - .030) & ~fall)
        d = q - path[-1]; d /= np.linalg.norm(d, axis=1, keepdims=True) + 1e-9
        path.append(q.copy())
    return np.stack(path, 1), root


def children(guides, roots, skull, eye, ear, count, seed=5, clump=.55, frizz=.0009):
    from mathutils.kdtree import KDTree
    rng = np.random.default_rng(seed)
    kd = KDTree(len(roots)); [kd.insert(r, i) for i, r in enumerate(roots)]; kd.balance()
    p = skull.p; ok = np.where(hairline(p, eye, ear) > 0)[0]
    base = p[rng.choice(ok, count)] + rng.normal(0, .0011, (count, 3))
    k = guides.shape[1]; t = np.linspace(0, 1, k)[None, :, None]
    near = np.array([[i for _, i, _ in kd.find_n(b, 3)] for b in base])
    same = [np.linalg.norm(guides[near[:, j], -1] - guides[near[:, 0], -1], axis=1) < .035 for j in (1, 2)]       # Never between two ways of falling.
    w = np.stack([np.ones(count), .7 * rng.random(count) * same[0], .5 * rng.random(count) * same[1]], 1); w /= w.sum(1, keepdims=True)
    rel = guides - guides[:, :1]
    shape = sum(w[:, j, None, None] * rel[near[:, j]] for j in range(3))
    off = base[:, None] + shape
    lead = guides[near[:, 0]]
    c = clump * t ** 1.2 * (.4 + .9 * rng.random((count, 1, 1)))
    spread = rng.normal(0, 1, (count, 1, 3)) * .0024 * t
    out = off * (1 - c) + (lead + spread) * c
    ph = rng.random((count, 1, 3)) * 6.28; f = rng.uniform(1.5, 5, (count, 1, 3))
    out += np.sin(ph + f * t * 6.28) * frizz * t * rng.random((count, 1, 1)) ** 2
    cut = rng.uniform(.74, 1.0, count)                                     # Uneven ends.
    idx = np.linspace(0, 1, k)[None] * cut[:, None] * (k - 1); lo = np.clip(idx.astype(int), 0, k - 2); fr = (idx - lo)[..., None]
    a = np.take_along_axis(out, lo[..., None].repeat(3, 2), 1); b = np.take_along_axis(out, (lo + 1)[..., None].repeat(3, 2), 1)
    return a * (1 - fr) + b * fr


def short(points, normals, direction, length, k=5, curl=.5, rng=RNG):
    """Beard, brows: little hairs that lie down."""
    n = len(points); t = np.linspace(0, 1, k)[None, :, None]
    d = direction / np.linalg.norm(direction, axis=1, keepdims=True)
    L = length[:, None, None]
    return points[:, None] - normals[:, None] * .0004 + (normals[:, None] * (t * (1 - curl * t)) * .75 + d[:, None] * t ** 1.4) * L


def scatter(o, weight, count, rng):
    m = o.data; m.calc_loop_triangles(); tri = np.array([x.vertices for x in m.loop_triangles]); p, n = co(o), nor(o)
    a, b, c = p[tri[:, 0]], p[tri[:, 1]], p[tri[:, 2]]
    w = np.linalg.norm(np.cross(b - a, c - a), axis=1) * weight[tri].mean(1); w = np.clip(w, 0, None)
    i = rng.choice(len(tri), count, p=w / w.sum()); u = rng.random((count, 2)); fl = u.sum(1) > 1; u[fl] = 1 - u[fl]
    f = lambda x: x[tri[i, 0]] * (1 - u.sum(1))[:, None] + x[tri[i, 1]] * u[:, :1] + x[tri[i, 2]] * u[:, 1:]
    q, nn = f(p), f(n); return q, nn / np.linalg.norm(nn, axis=1, keepdims=True)


LIDS = (9., (-2.0, -1.3, -.4, .4, .7), (.0, .3, .5, .7, .7))      # The owner's choice, number 5 of eyes.py.
# (tilt in degrees, upper lid, lower lid): millimetres up at five places from the nose outwards.


def lids(c, ce, rad):
    """Move the lids over the eyeball. Everything near them follows; nothing sinks into the eye."""
    if LIDS is None: return c
    tilt, up, low = LIDS; c = c.copy(); at = np.array([-.0140, -.0070, .0, .0070, .0140])
    s_ = lambda a, lo, hi: np.clip((a - lo) / (hi - lo), 0, 1) ** 2 * (3 - 2 * np.clip((a - lo) / (hi - lo), 0, 1))
    for e, r, g in zip(ce, rad, (1, -1)):
        x, z = (c[:, 0] - e[0]) * g, c[:, 2] - e[2]; d0 = np.linalg.norm(c - e, axis=1); near = (1 - s_(np.abs(x), .0165, .0260)) * (c[:, 1] < e[1]) * (1 - s_(np.abs(z), .010, .022))
        u, l = np.interp(x, at, up) * .001, np.interp(x, at, low) * .001
        wu = np.where(z < .0045, s_(z, -.0010, .0040), np.exp(-((z - .0045) / .0072) ** 2)); wl = np.where(z > -.0045, s_(-z, -.0010, .0040), np.exp(-((z + .0045) / .0072) ** 2))
        c[:, 2] += near * (u * wu + l * wl + math.tan(math.radians(tilt)) * x)
        v = c - e; d1 = np.linalg.norm(v, axis=1); keep = (near > 0) & (d0 < r * 1.5); c[keep] = e + v[keep] * (np.maximum(d0, d1)[keep] / d1[keep])[:, None]
    return c


def build(strand_count=60000):
    p, vt, g = body(); R = regions()
    eyes = [p[np.unique([i for f in g[f'helper-{s}-eye'] for i, _ in f])] for s in 'lr']
    ce = [e.mean(0) for e in eyes]; rad = [np.linalg.norm(e - c, axis=1).max() for e, c in zip(eyes, ce)]
    eye = (ce[0] + ce[1]) / 2; eye[0] = 0
    faces = [f for f in g['body'] if p[[i for i, _ in f], 2].mean() > eye[2] - .33 and abs(p[[i for i, _ in f], 0].mean()) < .20]
    lip = R['lips']
    q = p - eye; x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]
    sm = lambda a, lo, hi: np.clip((a - lo) / (hi - lo), 0, 1) ** 2 * (3 - 2 * np.clip((a - lo) / (hi - lo), 0, 1))
    line = -.050 - .017 * (1 - np.clip((x - .020) / .040, 0, 1)) + .034 * np.clip((x - .058) / .012, 0, 1)                                    # The cheek line of a beard.
    beard = sm(line - z, -.006, .012) * (1 - sm(-.128 - z, -.004, .03)) * sm(.078 - y + 0 * x, 0, .02)
    burn = sm(z, -.055, -.045) * (1 - sm(z, .004, .012)) * sm(y, .062, .069) * (1 - sm(y, .086, .092))
    must = sm(-.036 - z, 0, .006) * sm(.030 - x, 0, .008) * sm(z + .062, 0, .004)
    beard = np.clip(np.maximum(np.maximum(beard * sm(x, .0, .001), must), burn) * (1 - np.clip(lip * 1.6, 0, 1)), 0, 1)
    R['beard'] = beard; R['dirt'] = 0 * z
    o = mesh('Head', p, faces, R, vt); s = o.modifiers.new('s', 'SUBSURF'); s.levels = s.render_levels = 3; apply_all(o)
    o.data.polygons.foreach_set('use_smooth', [True] * len(o.data.polygons))
    # Lines a face earns: frown, forehead, corners of the eyes, and nothing left perfectly even.
    c = lids(co(o), ce, rad); o.data.vertices.foreach_set('co', c.astype(np.float32).ravel()); o.data.update(); n = nor(o); q = c - eye; ax = np.abs(q[:, 0]); wob = .0012 * np.sin(q[:, 2] * 160 + 1) + .0008 * np.sin(q[:, 2] * 330)
    d = np.zeros(len(c))
    face = 1 - sm(q[:, 1], .0, .05)
    for x0, dep in ((-.0080, .00085), (.0076, .00065)): d -= dep * np.exp(-((q[:, 0] - x0 - wob) / .0011) ** 2) * np.exp(-((q[:, 2] - .019) / .0085) ** 2) * face
    # Veins that stand when he is set on something: temple, forehead, the side of the neck.
    def vein(path, u, v, width, height, where):
        a = np.array(path); near = np.full(len(c), 9.)
        for (u0, v0), (u1, v1) in zip(a[:-1], a[1:]):
            e = np.array([u1 - u0, v1 - v0]); t = np.clip(((u - u0) * e[0] + (v - v0) * e[1]) / (e @ e), 0, 1); near = np.minimum(near, np.hypot(u - u0 - t * e[0], v - v0 - t * e[1]))
        return height * np.exp(-(near / width) ** 2) * where
    side = sm(ax, .050, .062)
    for sgn, k in ((1, 1.), (-1, .7)):
        d += vein([(.030, .060), (.034, .048), (.044, .043), (.047, .030), (.057, .022), (.061, .008)], q[:, 1], q[:, 2], .0017, .00095 * k, side * (q[:, 0] * sgn > 0))
        d += vein([(.044, .043), (.040, .034), (.045, .022)], q[:, 1], q[:, 2], .0013, .0006 * k, side * (q[:, 0] * sgn > 0))
        d += vein([(.062, -.135), (.060, -.160), (.050, -.185), (.045, -.215), (.034, -.245)], q[:, 1], q[:, 2], .0034, .0021 * k, sm(ax, .028, .040) * (q[:, 0] * sgn > 0))
    d += vein([(.010, .026), (.013, .038), (.010, .049), (.015, .060)], q[:, 0], q[:, 2], .0016, .00060, face)
    q2 = c * 1.0; d += .0004 * np.sin(q2[:, 0] * 95 + 1.7) * np.sin(q2[:, 2] * 83 + .6) * face                                   # Asymmetry.
    # A scar through the left brow.
    line_x = .031 + (q[:, 2] - .02) * .28; scar = np.exp(-((q[:, 0] - line_x) / .0010) ** 2) * sm(q[:, 2], .006, .010) * (1 - sm(q[:, 2], .030, .034)) * face
    c = c + n * d[:, None]; o.data.vertices.foreach_set('co', c.astype(np.float32).ravel()); o.data.update()
    o.data.attributes.new('scar', 'FLOAT', 'POINT').data.foreach_set('value', scar.astype(np.float32))
    rim = np.zeros(len(c))                                    # The lash line: dark where the lids meet the eye.
    for e, r in zip(ce, rad): t = np.linalg.norm(c - e, axis=1) / r; rim = np.maximum(rim, (1 - sm(t, 1.09, 1.27)) * (c[:, 1] < e[1]) * np.where(c[:, 2] > e[2] - .002, 1., .45))
    o.data.attributes.new('rim', 'FLOAT', 'POINT').data.foreach_set('value', rim.astype(np.float32))
    o.data.materials.append(skin_material())
    mats = eye_material()
    for e, r, nme in zip(ce, rad, 'LR'): eyeball('Eye' + nme, e, r * .985, GAZE, mats)
    skull = Skull(o, eye)
    hm = hair_material(); short_m = hair_material('Beard', 1.0, .36)
    ear = (.092, .126, .006, -.048)      # Measured on the render.
    guides, roots = comb(skull, eye, ear); print('guides', guides.shape, flush=True)
    kids = children(guides, roots, skull, eye, ear, strand_count)
    strands('Hair', kids, RNG.uniform(.00005, .00009, len(kids)), .00002, hm)
    # Beard
    rng = np.random.default_rng(11); w = attr(o, 'beard'); pts, nn = scatter(o, w ** 1.5, 15000, rng); rel = pts - eye
    way = np.stack([np.sign(rel[:, 0]) * .15 + rng.normal(0, .22, len(pts)), -.15 + rng.normal(0, .22, len(pts)), -1 + rng.normal(0, .25, len(pts))], 1); way -= nn * (way * nn).sum(1, keepdims=True)
    strands('Beard', short(pts, nn, way, rng.uniform(.0016, .0036, len(pts)) * (1 + .5 * np.clip((-.085 - rel[:, 2]) / .03, 0, 1))), rng.uniform(.00004, .00006, len(pts)), .00002, short_m)
    # Brows: a band along the ridge.
    verts = co(o); vn = nor(o); q = verts - eye; out = []
    for s in (1, -1):
        x = q[:, 0] * s; mid = BROW[0] + BROW[1] * np.clip((x - .010) / .038, 0, 1) - BROW[2] * np.clip((x - .044) / .016, 0, 1) ** 1.5; half = BROW[3] - .64 * BROW[3] * np.clip((x - .022) / .034, 0, 1)
        w = np.exp(-np.abs((q[:, 2] - mid) / half) ** 3) * sm(x, .0095, .015) * (1 - sm(x, .053, .060)) * (q[:, 1] < .02)
        if s > 0: w = w * (1 - .95 * np.clip(scar * 1.5, 0, 1))
        a, b = scatter(o, w, 1500, rng); r = a - eye; xx = r[:, 0] * s
        way = np.stack([s * (.45 + .7 * np.clip((xx - .012) / .02, 0, 1)), np.full(len(a), .25), .85 - 1.35 * np.clip((xx - .010) / .030, 0, 1)], 1) + rng.normal(0, .08, (len(a), 3)); way -= b * (way * b).sum(1, keepdims=True)
        out.append(short(a, b, way, rng.uniform(.0045, .0080, len(a)), 6, .85))
    strands('Brows', np.concatenate(out), .000055, .00002, short_m)
    # Lashes, from the strips the base body keeps for them.
    L = []
    for s in 'lr':
        for k, amount, long_ in ((1, 200, 0), (2, 260, 0)):
            fs = g[f'helper-{s}-eyelashes-{k}']; vs = np.unique([i for f in fs for i, _ in f]); ec = ce['lr'.index(s)]
            dist = np.linalg.norm(p[vs] - ec, axis=1); rt = vs[dist < np.median(dist)]; rt = rt[np.argsort(p[rt, 0])]; pr = p[rt]
            u = np.sort(rng.random(amount)) * (len(pr) - 1.001); i = u.astype(int); a = pr[i] * (1 - (u - i))[:, None] + pr[i + 1] * (u - i)[:, None]
            other = p[np.unique([i for f in g[f'helper-{s}-eyelashes-{3 - k}'] for i, _ in f]), 2].mean(); up = 1 if p[vs, 2].mean() > other else -1; long_ = .0070 if up > 0 else .0026; print('lash', s, k, up)
            o_ = a - ec; o_[:, 2] *= .3; o_ /= np.linalg.norm(o_, axis=1, keepdims=True)
            t = np.linspace(0, 1, 7)[None, :, None]; ln = (long_ * rng.uniform(.6, 1, amount))[:, None, None]
            L.append(a[:, None] + (o_[:, None] * (t * .9) + np.array([0, 0, .10 if up > 0 else -.55]) * t ** 2.0 + rng.normal(0, .07, (amount, 1, 3)) * t) * ln)
    L = [lids(a.reshape(-1, 3), ce, rad).reshape(a.shape) for a in L]
    strands('Lashes', np.concatenate(L), .00007, .000015, short_m)
    return p, vt, g, eye, o


if __name__ == '__main__':
    from look import portrait
    bpy.ops.wm.read_factory_settings(use_empty=True)
    p, vt, g, eye, o = build(); quick = 'final' not in sys.argv
    k, n = (1, 20) if quick else (2, 90)
    for name, yaw, dist, z in (('a', 24, 1.0, -.04), ('b', 80, 1.0, -.04), ('c', 3, .66, -.03))[:1 if quick else 3]: portrait(os.path.join(WORK, f'h_{name}.png'), (0, -.03, eye[2] + z), dist, yaw, (560 * k, 700 * k), samples=n, span=1.4, lens=85, height=.03)
