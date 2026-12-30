"""Kian, dressed: collar, lapels, belt, scarf, lantern and pole on the draped clothes, real materials, and his head."""
import sys; import os; HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('KIAN_WORK', os.path.join(HERE, 'work')); os.makedirs(WORK, exist_ok=True); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import math, bpy, numpy as np
from mathutils import Vector
import head as Hd, clothes as C
from head import Nodes, co, nor, strands, scatter, apply_all
from clothes import new, put, subdivide, smooth, tree, vee, sm, WAIST, HEM, V_LOW
RNG = np.random.default_rng(5)


# ---------------------------------------------------------------- What things are made of

def fabric(name, dark, light, thread=1500., rough=.88, sheen=.25, bump=.00035, worn=(.16, .145, .125), dust=.35, folds=.5):
    s = Nodes(name); b = s.bsdf; big = s.noise(7, 6, .62); mid = s.noise(60, 5, .65); fine = s.noise(420, 4, .7)
    P = s.n('SeparateXYZ', ins={'Vector': s.pos()})
    c = s.mix(s.ramp(big, (.32, 0.), (.70, 1.)), dark, light); c = s.mix(s.math('MULTIPLY', s.ramp(fine, (.35, 0.), (.75, 1.)), .35), c, tuple(x * 1.7 for x in light))
    edge = s.ramp(s.n('NewGeometry').outputs['Pointiness'], (.545, 0.), (.60, 1.))
    c = s.mix(s.math('MULTIPLY', s.math('MULTIPLY', edge, s.ramp(mid, (.35, .2), (.65, 1.))), .55), c, worn)
    low = s.ramp(P.outputs['Z'], (.30, 1.), (.62, 0.)); c = s.mix(s.math('MULTIPLY', s.math('MULTIPLY', low, s.ramp(s.noise(24, 8, .72), (.40, 0.), (.62, 1.))), dust), c, (.20, .165, .125))
    s.put(b, 'Base Color', c); s.put(b, 'Roughness', s.math('ADD', rough - .06, s.math('MULTIPLY', mid, .12))); s.put(b, 'Specular IOR Level', .25)
    s.put(b, 'Sheen Weight', sheen); s.put(b, 'Sheen Roughness', .45); s.put(b, 'Sheen Tint', (.75, .78, .85))
    v = s.n('Mapping', ins={'Vector': s.pos(), 'Rotation': (0, .78, 0), 'Scale': (thread, thread, thread * .22)}).outputs[0]; weave = s.voro(1.0, vec=v)
    n = s.bump(weave, bump, .7); n = s.bump(fine, .0009, .55, n); n = s.bump(mid, .0035, .35, n); n = s.bump(s.noise(16, 4, .55, distortion=.8), .012, folds * .5, n); s.put(b, 'Normal', n); return s.mat


def leather(name, dark, light, rough=.42, crack=1.0, grain=520., dust=.4, worn=(.22, .13, .075)):
    s = Nodes(name); b = s.bsdf; big = s.noise(9, 6, .6); mid = s.noise(75, 6, .68); g = s.voro(grain); g2 = s.voro(grain * .42, 'DISTANCE_TO_EDGE'); P = s.n('SeparateXYZ', ins={'Vector': s.pos()})
    c = s.mix(s.ramp(big, (.3, 0.), (.7, 1.)), dark, light)
    edge = s.ramp(s.n('NewGeometry').outputs['Pointiness'], (.53, 0.), (.59, 1.)); wear = s.math('MULTIPLY', edge, s.ramp(mid, (.38, .1), (.62, 1.)))
    c = s.mix(s.math('MULTIPLY', wear, .7), c, worn); scuff = s.ramp(s.noise(30, 9, .78, distortion=1.6), (.58, 0.), (.66, 1.)); c = s.mix(s.math('MULTIPLY', scuff, .28), c, worn)
    low = s.ramp(P.outputs['Z'], (.0, 1.), (.16, 0.)); d = s.math('MULTIPLY', s.math('MULTIPLY', low, s.ramp(s.noise(38, 8, .7), (.36, 0.), (.62, 1.))), dust); c = s.mix(d, c, (.19, .155, .115))
    s.put(b, 'Base Color', c); r = s.math('ADD', rough - .10, s.math('MULTIPLY', mid, .28)); r = s.math('ADD', r, s.math('MULTIPLY', scuff, .18)); s.put(b, 'Roughness', s.math('ADD', r, s.math('MULTIPLY', d, .4), clamp=True)); s.put(b, 'Specular IOR Level', .34)
    n = s.bump(s.math('POWER', g, .7), .0005, .55 * crack); n = s.bump(s.ramp(g2, (.0, 0.), (.10, 1.)), .0006, .5 * crack, n); n = s.bump(mid, .0022, .4, n); s.put(b, 'Normal', n); return s.mat


def metal(name, color, rough=.32, dirt=(.03, .022, .016)):
    s = Nodes(name); b = s.bsdf; m = s.noise(90, 7, .7); k = s.ramp(m, (.42, 1.), (.62, 0.)); s.put(b, 'Base Color', s.mix(s.math('MULTIPLY', k, .75), color, dirt))
    s.put(b, 'Metallic', s.math('SUBTRACT', 1., s.math('MULTIPLY', k, .5))); s.put(b, 'Roughness', s.math('ADD', rough, s.math('MULTIPLY', k, .35))); s.put(b, 'Normal', s.bump(m, .0008, .5)); return s.mat


def light(name, color, power):
    s = Nodes(name); f = s.ramp(s.noise(45, 3), (.3, .45), (.7, 1.)); s.put(s.bsdf, 'Emission Color', color); s.put(s.bsdf, 'Emission Strength', s.math('MULTIPLY', f, power)); s.put(s.bsdf, 'Base Color', color); return s.mat


# ---------------------------------------------------------------- Shapes

def dress(o, mat, thick=0., offset=0., bevel=0.):
    o.data.materials.clear(); o.data.materials.append(mat)
    if thick: s = o.modifiers.new('t', 'SOLIDIFY'); s.thickness, s.offset = thick, offset
    if bevel: s = o.modifiers.new('b', 'BEVEL'); s.width, s.segments, s.limit_method, s.angle_limit = bevel, 2, 'ANGLE', .7
    return o


def sheet(name, P, closed=False):
    """A grid of points (rows, columns, 3) as a surface."""
    r, c = P.shape[:2]; F = []
    for i in range(r - 1 + (1 if closed else 0)):
        for j in range(c - 1): a, b = i, (i + 1) % r; F.append((a * c + j, a * c + j + 1, b * c + j + 1, b * c + j))
    return new(name, P.reshape(-1, 3), F)


def tube(name, path, r, sides=12, closed=False, cap=True):
    path = np.asarray(path, float); n = len(path); r = np.broadcast_to(np.asarray(r, float), (n,)); T = np.gradient(path, axis=0) if not closed else np.roll(path, -1, 0) - np.roll(path, 1, 0)
    T /= np.linalg.norm(T, axis=1, keepdims=True); u = np.cross(T[0], [.3, .2, 1.]); u /= np.linalg.norm(u); V = []
    for k in range(n):
        u = u - T[k] * (u @ T[k]); u /= np.linalg.norm(u); w = np.cross(T[k], u); a = np.arange(sides) * 2 * math.pi / sides; V.append(path[k] + r[k] * (np.cos(a)[:, None] * u + np.sin(a)[:, None] * w))
    F = [(k * sides + i, k * sides + (i + 1) % sides, ((k + 1) % n) * sides + (i + 1) % sides, ((k + 1) % n) * sides + i) for k in range(n if closed else n - 1) for i in range(sides)]
    if cap and not closed: F += [tuple(range(sides))[::-1], tuple((n - 1) * sides + i for i in range(sides))]
    return new(name, np.concatenate(V), F)


def lathe(name, at, prof, sides=32):
    a = np.arange(sides) * 2 * math.pi / sides; P = np.array([[(math.cos(t) * r + at[0], math.sin(t) * r + at[1], z + at[2]) for r, z in prof] for t in a]); return sheet(name, P, True)


def front(t, x, z, y0=-1.): h = t.ray_cast(Vector((x, y0, z)), Vector((0, 1, 0))); return None if h[0] is None else np.array(h[0])


def lapels(ct):
    """Collar and lapels in one turn of cloth from the button, round the neck, and back to the button."""
    out = []
    for s in (1, -1):
        zs = np.linspace(V_LOW - .004, 1.475, 44); rows = []
        for z in zs:
            t = (z - zs[0]) / (zs[-1] - zs[0]); x0 = float(vee(z)); w = .112 * math.sin(min(1, t * 1.12) * math.pi / 2) ** .8 * (1 if t < .93 else 1 - (t - .93) * 1.2) + .004
            row = []
            for k in range(11):
                u = k / 10; x = x0 - .004 + w * u; zz = z + w * u * (.10 + .30 * t) * 1.0 - .004 * math.sin(u * 3.1)
                h = front(ct, s * x, zz); y = h[1] if h is not None else row[-1][1]
                roll = .0130 * math.exp(-(u / .16) ** 2) * min(1, t * 6) + .0055 + .0035 * u * t; row.append((s * x, y - roll, zz))
            rows.append(row)
        P = np.array(rows); u_ = (zs - zs.mean()) / np.ptp(zs)
        for k in range(P.shape[1]): P[:, k, 1] = np.polyval(np.polyfit(u_, P[:, k, 1], 4), u_)                                  # Cloth has no nicks in its edge.
        for _ in range(3): P[:, 1:-1, 1] = P[:, 1:-1, 1] * .5 + (P[:, :-2, 1] + P[:, 2:, 1]) * .25
        turnin = P[:, :1] + np.array([-s * .007, .017, 0]); P = np.concatenate([turnin, P], 1)                                   # It folds over the coat's own edge.
        o = sheet('Lapel ' + 'LR'[s < 0], P if s > 0 else P[:, ::-1]); subdivide(o, 1); smooth(o, 3); out.append(o)
    # The collar is turned up: high at the nape, opening outwards to two points in front.
    n = 81; A = np.linspace(-1, 1, n) * math.radians(152); rows = []
    for a in A:
        d = np.array([math.sin(a), math.cos(a), 0.]); f = abs(a) / A[-1]                      # 0 at the nape, 1 at the points.
        base = np.array([0, -.022, 1.590 - .112 * f ** 2.3]) + d * np.array([.090 + .004 * f, .086 + .012 * f, 0]); tall = .082 + .020 * f ** 2 - .030 * sm(f, .93, 1.); lean = .012 + .044 * f ** 2.2
        rows.append([base + d * (lean * u ** 1.6 + .003 * math.sin(a * 5) * u) + np.array([0, 0, -.022 + (tall + .022) * u]) for u in np.linspace(0, 1, 11)])
    c = sheet('Collar', np.array(rows)); subdivide(c, 1); smooth(c, 4); out.append(c); return out


def around(ct, z, n=160, up=0., gap=.004, middle=(0, -.02)):
    P = []
    for k in range(n):
        a = k * 2 * math.pi / n; d = Vector((math.sin(a), -math.cos(a), 0)); o = Vector((middle[0], middle[1], z)) + d * .6; hit = None
        for _ in range(6):
            h = ct.ray_cast(o, -d)
            if h[0] is None: break
            if abs(h[0].x) < .23: hit = h[0]; break
            o = h[0] - d * .002
        P.append(np.array(hit) if hit is not None else P[-1])
    P = np.array(P); r = np.linalg.norm(P[:, :2] - middle, axis=1); r = np.max([np.roll(r, k) for k in range(-3, 4)], 0)
    for _ in range(6): r = r * .5 + (np.roll(r, 1) + np.roll(r, -1)) * .25
    a = np.arange(n) * 2 * math.pi / n; return np.stack([middle[0] + np.sin(a) * (r + gap), middle[1] - np.cos(a) * (r + gap), np.full(n, z)], 1)


def scarf(ct, vt, lt):
    """A long knitted scarf: once round the neck, both ends down the front."""
    path, wide, thick = [], [], []
    for a in np.linspace(-2.55, 2.55, 90):                                                   # Behind the neck to the front.
        f = abs(a) / 2.55; path.append((math.sin(a) * (.073 + .008 * f), -.022 + math.cos(a) * (.070 + .024 * f), 1.606 - .098 * f ** 1.7)); wide.append(.034 + .008 * (1 - f)); thick.append(.016)
    def end(s, low, sway):
        q = []
        for k, z in enumerate(np.linspace(1.478, low, 70)):
            t = k / 69; x = s * (.050 - .046 * math.sin(min(1, t * 1.15) * 1.57)); h = front(vt, x, z); y = h[1] if h is not None else -.12
            q.append((x, y - (.016 + (.010 if s > 0 else 0)) * (1 - sm(t, .45, .95)) + .010 * sm(t, .6, 1.), z))
        q = np.array(q)
        for _ in range(10): q[1:-1] = q[1:-1] * .5 + (q[:-2] + q[2:]) * .25
        return q
    A, B = end(1, 1.262, .0), end(-1, 1.262, .0); path = np.concatenate([B[::-1], np.array(path), A]); wide = np.concatenate([np.linspace(.018, .044, len(B)), wide, np.linspace(.044, .018, len(A))]); thick = np.concatenate([np.full(len(B), .0125), thick, np.full(len(A), .0125)])
    for _ in range(26): path[1:-1] = path[1:-1] * .5 + (path[:-2] + path[2:]) * .25
    n = len(path); T = np.gradient(path, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]); V = []; m = 84
    for k in range(n):
        out = path[k] - np.array([0, -.02, path[k][2]]); out[2] = .25 * (np.linalg.norm(out)); hang = k < len(B) or k >= n - len(A)
        if hang: out = np.array([0, -1., 0])
        out = out - T[k] * (out @ T[k]); out /= np.linalg.norm(out); w = np.cross(T[k], out); a = np.arange(m) * 2 * math.pi / m
        lob = 1 + .30 * np.abs(np.sin(a * 3.5 + .9 * math.sin(s[k] * 9) + s[k] * 1.5)) ** .7 + .10 * np.sin(a * 7 - s[k] * 23) + .05 * np.sin(a * 11 + s[k] * 41)
        flat = 1.0; V.append(path[k] + (np.sign(np.cos(a)) * np.abs(np.cos(a)) ** .8 * wide[k])[:, None] * w + (np.sin(a) * thick[k] * lob * flat)[:, None] * out)
    o = sheet('Scarf', np.array(V)); 
    P = np.array(V); wrap = np.concatenate([P, P[:, :1]], 1); bpy.data.objects.remove(o); o = sheet('Scarf', wrap); round_ = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(wrap[n // 2], axis=0), axis=1))]); cols = round(round_[-1] / .0068)
    K = np.zeros((n, m + 1, 3)); K[..., 0] = (round_ / round_[-1] * cols)[None]; K[..., 1] = (s / .0062)[:, None]; o.data.attributes.new('knit', 'FLOAT_VECTOR', 'POINT').data.foreach_set('vector', K.reshape(-1, 3).astype(np.float32).ravel()); subdivide(o, 1)
    # Fringe.
    F = []
    for e, dirn in ((P[0], 1), (P[-1], 1)):
        for i in range(0, m // 1, 2): L = RNG.uniform(.045, .065); t = np.linspace(0, 1, 9)[:, None]; F.append(e[i] + np.array([0, 0, -1.]) * L * t + np.array([RNG.normal(0, .006), RNG.normal(0, .003), 0]) * t ** 2 + np.sin(t * 9 + i) * .0008)
    return o, np.array(F)


def knit():
    s = Nodes('Wool'); b = s.bsdf; big = s.noise(12, 5, .6); fine = s.noise(500, 3, .7)
    c = s.mix(s.ramp(big, (.3, 0.), (.7, 1.)), (.030, .0065, .0075), (.060, .013, .013)); c = s.mix(s.math('MULTIPLY', fine, .35), c, (.13, .036, .030)); s.put(b, 'Base Color', c); s.put(b, 'Roughness', .95); s.put(b, 'Specular IOR Level', .15); s.put(b, 'Sheen Weight', .5); s.put(b, 'Sheen Roughness', .5); s.put(b, 'Sheen Tint', (.9, .6, .5))
    uv = s.n('SeparateXYZ', ins={'Vector': s.n('Attribute', attribute_name='knit').outputs['Vector']}); x = s.math('MULTIPLY', s.math('ABSOLUTE', s.math('SUBTRACT', s.math('FRACT', uv.outputs[0]), .5)), 2.)      # Two slanting legs to a stitch.
    leg = s.math('SINE', s.math('MULTIPLY', x, math.pi)); y = s.math('SINE', s.math('MULTIPLY', s.math('FRACT', s.math('ADD', uv.outputs[1], s.math('MULTIPLY', x, .55))), math.pi)); hgt = s.math('MULTIPLY', leg, s.math('ADD', .35, s.math('MULTIPLY', s.math('POWER', y, .5), .65)))
    s.put(b, 'Base Color', s.mix(s.ramp(hgt, (.0, 1.), (.45, 0.)), c, (.012, .004, .004))); n = s.bump(hgt, .0030, 1.); n = s.bump(fine, .0008, .5, n); s.put(b, 'Normal', n); return s.mat


def fibres(o, count, length, color, name, r=.00003):
    s = Nodes(name); s.put(s.bsdf, 'Base Color', color); s.put(s.bsdf, 'Roughness', .9); s.put(s.bsdf, 'Specular IOR Level', .1)
    p, n = scatter(o, np.ones(len(o.data.vertices)), count, RNG); d = RNG.normal(0, 1, p.shape); d -= n * (d * n).sum(1, keepdims=True); d /= np.linalg.norm(d, axis=1, keepdims=True)
    t = np.linspace(0, 1, 5)[None, :, None]; L = (length * RNG.uniform(.4, 1, count))[:, None, None]; c = RNG.normal(0, .5, (count, 1, 3)); return strands(name, p[:, None] + (n[:, None] * t * .7 + d[:, None] * t + c * t ** 2 * .5) * L, r, r * .5, s.mat)


def stitches(points, normal, mat, gap=.0052, r=.00055, name='Stitch'):
    points = np.asarray(points); L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1))]); N = int(L[-1] / gap); P = []
    for k in range(N): a, b = k * gap + .0008, k * gap + gap * .72; e = [np.array([np.interp(x, L, points[:, j]) for j in range(3)]) for x in (a, (a + b) / 2, b)]; e[1] = e[1] + normal * .0005; P.append(e)
    if P: return strands(name, np.array(P), r, r, mat)


def dress_all(ct_obj):
    t_ = bpy.data.objects['Trousers'].data; import bmesh; bm = bmesh.new(); bm.from_mesh(t_); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z < .455], context='FACES'); bm.to_mesh(t_); bm.free()
    coat, vest, tr, bt, gl = [bpy.data.objects[n] for n in ('Coat', 'Waistcoat', 'Trousers', 'Boots', 'Gloves')]
    ct, vt = tree(coat), tree(vest)
    wool = fabric('Coat wool', (.0125, .0125, .0150), (.030, .030, .035)); hide = leather('Boot leather', (.0070, .0066, .0068), (.0150, .0140, .0140), .50, .6, 700, dust=.0, worn=(.021, .018, .017)); black = leather('Glove leather', (.010, .009, .009), (.022, .019, .018), .38, .8, 700, 0.)
    strap = leather('Belt leather', (.030, .016, .009), (.070, .037, .020), .45, .8, 480, 0., (.30, .18, .10)); canvas = fabric('Trouser cloth', (.020, .019, .018), (.042, .039, .036), 1100, .9, .1, .0004, dust=.2); vestm = fabric('Waistcoat cloth', (.016, .013, .013), (.034, .028, .027), 900, .82, .2, .0004, dust=0., folds=.2)
    brass, iron = metal('Brass', (.62, .42, .18)), metal('Iron', (.20, .19, .185), .42); thread = Nodes('Thread'); thread.put(thread.bsdf, 'Base Color', (.060, .056, .054)); thread = thread.mat
    wool = leather('Coat hide', (.0080, .0080, .0088), (.0185, .0180, .0190), .40, .5, 950, 0., (.050, .047, .044)); gun, horn = metal('Gunmetal', (.085, .085, .092), .30), leather('Horn', (.010, .008, .007), (.030, .024, .019), .25, .2, 200, 0.)
    turn = lapels(ct); over = [tree(o) for o in turn[:2]]
    q = co(coat).copy(); x, z = np.abs(q[:, 0]), q[:, 2]; v_ = vee(z)          # Under the lapels the coat sinks a little, so it can never poke through them.
    q[:, 1] += .0075 * ((q[:, 1] < -.01) & (z > V_LOW - .002) & (z < 1.474)) * np.clip((x - v_ + .012) / .006, 0, 1) * np.clip((v_ + .088 * np.clip((z - V_LOW) / .09, .0, 1) - x) / .015, 0, 1); put(coat, q)
    for o in turn: dress(o, wool, .0042, 0., .0012)
    for o in (coat,): dress(o, wool, .0032, -1.)
    dress(vest, vestm, .002, -1.); dress(tr, canvas, .002, -1.); dress(bt, hide, .003, -1.); dress(gl, black, .0012, -1.)
    for s in 'LR': dress(bpy.data.objects['Sole ' + s], leather('Sole ' + s, (.010, .008, .006), (.022, .016, .012), .6, .5, dust=.2))
    def button(at, n, r=.0115, m=None):
        n = np.array(n, float); n /= np.linalg.norm(n); o = lathe('Button', (0, 0, 0), [(0, .0035), (r * .55, .0032), (r * .78, .0045), (r, .0036), (r, .0012), (r * .8, 0)], 28); R = Vector((0, 0, 1)).rotation_difference(Vector(n)).to_matrix(); put(o, co(o) @ np.array(R).T + at); dress(o, m or horn)
    # Belt.
    ring = around(ct, WAIST + .006, gap=.0045); prof = [(-.0, -.024), (.0022, -.0225), (.0030, -.018), (.0032, 0), (.0030, .018), (.0022, .0225), (0, .024)]; mid = np.array([0, -.02, 0]); d = ring - mid; d[:, 2] = 0; d /= np.linalg.norm(d, axis=1, keepdims=True)
    tilt = -.006 * np.cos(np.arange(len(ring)) * 2 * math.pi / len(ring)); P = np.stack([ring + d * a + np.array([0, 0, 1.]) * (b + tilt)[:, None] if False else ring + d * a + np.column_stack([np.zeros(len(ring)), np.zeros(len(ring)), b + tilt]) for a, b in prof], 1)
    belt = sheet('Belt', P, True); subdivide(belt, 1); dress(belt, wool, .0042, -1.); f = P[0, 3]
    for w, h, r in ((.030, .032, .0034),): q = [(math.copysign(abs(math.cos(a)) ** .35 * w, math.cos(a)), 0, math.copysign(abs(math.sin(a)) ** .35 * h, math.sin(a))) for a in np.linspace(0, 2 * math.pi, 48, endpoint=False)]; dress(tube('Buckle', np.array(q) + f + np.array([.0, -.0045, 0]), r, 10, True), gun)
    dress(tube('Prong', np.linspace(f + np.array([.028, -.006, 0]), f + np.array([-.030, -.0085, 0]), 6), .0021, 8), gun)
    # The loose end of the belt, tucked through and hanging.
    T_ = []
    for k in range(26):
        t = k / 25; x = -.055 - .012 * t; z = WAIST - .004 - .235 * t; h_ = front(ct, x, z); y = min((h_[1] if h_ is not None else -.15) - .011, (P[8, 3][1] - .012) + .02 * t); T_.append([(x + w_ * (.0235 if t < .93 else .0235 * (1 - (t - .93) * 9)), y - .004 * math.sin(t * 7 + w_), z - .006 * w_) for w_ in np.linspace(-1, 1, 7)])
    tl = sheet('Belt end', np.array(T_)); smooth(tl, 4); dress(tl, wool, .0036, 0.); lp = around(ct, WAIST + .006, gap=.0085)[-9:-5]
    # Epaulettes and the storm flap on the right shoulder.
    for s in (1, -1):
        G = []
        for k in range(18):
            t = k / 17; x = s * (.098 + .082 * t); w_ = (.0215 + .003 * t) * (1 if t > .12 else math.sqrt(max(.02, 1 - ((.12 - t) / .12) ** 2))); row = []
            for j in np.linspace(-1, 1, 7):
                hh = ct.ray_cast(Vector((x, -.022 + j * w_, 1.8)), Vector((0, 0, -1))); row.append((x, -.022 + j * w_, (hh[0].z if hh[0] is not None else row[-1][2]) + .0052 + .0012 * (1 - j * j)))
            G.append(row)
        ep = sheet('Epaulette', np.array(G) if s < 0 else np.array(G)[::-1]); subdivide(ep, 1); smooth(ep, 2); dress(ep, wool, .0034, 0., .0008); at = np.array(G)[3, 3]; button(at + np.array([0, 0, .002]), (0, -.15, 1), .0082, horn)
    G = []
    for a_ in np.linspace(0, 1, 26):
        x = -.050 - .118 * a_; low = 1.352 - .030 * math.sin(a_ * math.pi) ** 1.5 + .035 * a_ ** 3; G.append([(x, (h_[1] if (h_ := front(ct, x, z)) is not None else -.1) - .0062, z) for z in np.linspace(1.505 - .012 * a_, low, 16)])
    for row in (-.0195, .0195): pts = P[:, 3] + np.array([0, 0, row]) + d * .0006; stitches(np.concatenate([pts, pts[:1]]), np.zeros(3), thread, name='Belt stitch')
    # Buttons on the lapel side, cuffs.
    for z in (1.145, 1.205, 1.262, 1.000):
        for s in (1, -1):
            x = s * (.066 + .16 * max(0, z - 1.17)); h = front(ct, x, z)
            if h is not None: button(h + np.array([0, -.003, 0]), (s * .25, -1, .05))
    # Turned-back cuffs, and straps with small buckles on the boots.
    P_ = np.load(os.path.join(WORK, 'p.npy'))
    for s in (1, -1):
        w0, e = C.wrist(P_, s); u = np.cross(e, [0, 0, 1.]); u /= np.linalg.norm(u); v = np.cross(e, u); A = np.linspace(0, 2 * math.pi, 64, endpoint=False); rows = []
        for a in A:
            d = u * math.cos(a) + v * math.sin(a); R = [.040]
            for z in (-.050, -.030, -.014):
                h = ct.ray_cast(Vector(w0 + e * z + d * .10), -Vector(d))
                if h[0] is not None: R.append(np.linalg.norm(np.array(h[0]) - (w0 + e * z)))
            rows.append(min(max(R), .062))
        R = np.array(rows)
        for _ in range(12): R = R * .5 + (np.roll(R, 1) + np.roll(R, -1)) * .25
        prof = [(-.005, .008), (-.002, .012), (.0015, .011), (.0026, .004), (.0028, -.020), (.0030, -.045), (.0030, -.066), (.0010, -.069)]
        G = np.array([[w0 + (u * math.cos(a) + v * math.sin(a)) * (q + x) + e * z for x, z in prof] for a, q in zip(A, R)]); dress(sheet('Cuff ' + 'LR'[s < 0], G if s > 0 else G[::-1], True), wool, .0035, 0.)
        G = np.array([[w0 + (u * math.cos(a) + v * math.sin(a)) * (q + x) + e * z for x, z in ((.0030, -.056), (.0062, -.0545), (.0066, -.042), (.0062, -.0295), (.0030, -.028))] for a, q in zip(A, R)]); dress(sheet('Sleeve strap', G if s > 0 else G[::-1], True), wool, .002, 0.)
        for z in (-.042,): at = w0 + (u * math.cos(2.4 if s > 0 else .7) + v * math.sin(2.4 if s > 0 else .7)) * (float(np.mean(R)) + .0085) + e * z; button(at, at - (w0 + e * z), .0075, gun)
        bw = tree(bt)
        for z, tilt in ((.108, .10),):
            m = np.array([s * .001, 0, z]); q = co(bt); near = q[(np.sign(q[:, 0]) == s) & (np.abs(q[:, 2] - z) < .02)]; m[:2] = near[:, :2].mean(0); L = []
            for a in A:
                d = Vector((math.sin(a), -math.cos(a), tilt * math.cos(a))); h = bw.ray_cast(Vector(m) + d * .16, -d); L.append(np.array(h[0]) + np.array(d) * .0055 if h[0] is not None else L[-1])
            L = np.array(L)
            for _ in range(6): L = L * .5 + (np.roll(L, 1, 0) + np.roll(L, -1, 0)) * .25
            nd = L - m; nd[:, 2] = 0; nd /= np.linalg.norm(nd, axis=1, keepdims=True); G = np.stack([L + nd * x + np.array([0, 0, y]) for x, y in ((0, -.011), (.0022, -.0095), (.0026, 0), (.0022, .0095), (0, .011))], 1); dress(sheet('Boot strap', G, True), hide, .002, -1.)
            k = 14 if s > 0 else 50; f_ = L[k] + nd[k] * .004; sd = np.cross([0, 0, 1.], nd[k]); dress(tube('Boot buckle', [f_ + sd * math.copysign(abs(math.cos(a)) ** .4 * .011, math.cos(a)) + np.array([0, 0, math.copysign(abs(math.sin(a)) ** .4 * .014, math.sin(a))]) for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)], .0016, 8, True), gun)
    # Laces: the shafts are laced up the front, with a stitched guard on each side.
    lace = fabric('Lace', (.016, .015, .015), (.050, .047, .045), 1500, .8, .1, .0002, dust=0.); bw2 = tree(bt); qb = co(bt)
    for s in (1, -1):
        rows = []; zz = np.linspace(.158, .418, 13); toe = qb[(np.sign(qb[:, 0]) == s) & (qb[:, 2] < .06)]; fwd = toe[toe[:, 1].argmin()][:2] - toe[:, :2].mean(0); fwd = Vector((*fwd, 0)).normalized(); across = Vector((-fwd.y, fwd.x, 0))
        for z in zz:
            near = qb[(np.sign(qb[:, 0]) == s) & (np.abs(qb[:, 2] - z) < .012)]; m = Vector((*((near.max(0) + near.min(0)) / 2)[:2], z)); row = []
            for w in (-.040, -.030, -.019, -.009, 0, .009, .019, .030, .040):
                h = bw2.ray_cast(m + across * w + fwd * .2, -fwd); row.append((np.array(h[0]), np.array(h[1])))
            rows.append(row)
        for side in ((0, 1, 2), (6, 7, 8)):
            G = np.array([[r[i][0] + r[i][1] * (.0030 if i in (1, 7) else .0014) for i in side] for r in rows]); o = sheet('Guard', G); subdivide(o, 2); smooth(o, 2); dress(o, hide, .0030, 0., .0008)
            edge = np.array([r[side[1]][0] + r[side[1]][1] * .0050 for r in rows]); dress(tube('Guard stitch', edge, .0006, 6), thread)
        L_, R_ = [[r[i][0] + r[i][1] * .0052 for r in rows] for i in (2, 6)]; ridge = [r[4][0] + r[4][1] * .0062 for r in rows]
        for k in range(len(rows)):
            for P_, i in ((L_, 2), (R_, 6)):
                n_ = rows[k][i][1]; t1 = np.cross(n_, (0, 0, 1.)); t1 /= np.linalg.norm(t1); t2 = np.cross(n_, t1); dress(tube('Eyelet', [P_[k] + (t1 * math.cos(a) + t2 * math.sin(a)) * .0036 for a in np.linspace(0, 2 * math.pi, 14, endpoint=False)], .0011, 6, True), gun)
            if k + 1 < len(rows):
                for a_, b_, up in ((L_[k], R_[k + 1], .0016), (R_[k], L_[k + 1], .0002)):
                    mid = (ridge[k] + ridge[k + 1]) / 2; mid = mid + np.array(fwd) * up; t_ = np.linspace(0, 1, 9)[:, None]; dress(tube('Lace', a_ * (1 - t_) ** 2 + (2 * mid - (a_ + b_) / 2) * 2 * t_ * (1 - t_) + b_ * t_ ** 2, .0019, 7), lace)
    # Seams: shoulders to hem.
    for s in (1, -1):
        pts = []
        for z in np.linspace(1.47, WAIST + .035, 60):
            h = front(ct, s * (.125 + .03 * math.sin((z - 1.1) * 7)), z)
            if h is not None: pts.append(h + np.array([0, -.0009, 0]))
        if len(pts) > 4: stitches(pts, np.array([0, -1., 0]), thread, name='Seam')
    # Scarf.
    sc, fringe = scarf(ct, vt, over); w = knit(); dress(sc, w); fm = Nodes('Fringe'); fm.put(fm.bsdf, 'Base Color', (.060, .014, .014)); fm.put(fm.bsdf, 'Roughness', .95); fibres(sc, 42000, .0045, (.115, .032, .028), 'Wool fibres')
    pass
    # The lantern on his left hip, and its chain.
    h = around(ct, WAIST - .02)[int(160 * .115)]; at = h + np.array([.012, -.036, -.115]); glow = light('Ember', (1., .42, .10), 34.)
    dress(lathe('Lamp foot', at, [(0, 0), (.030, 0), (.031, .006), (.026, .010), (.025, .014)]), brass); dress(lathe('Lamp cap', at, [(.026, .074), (.032, .078), (.031, .084), (.018, .098), (.009, .102), (.009, .110), (.0, .112)]), brass)
    dress(lathe('Flame', at, [(0, .018), (.007, .022), (.0095, .032), (.006, .046), (.0015, .060), (0, .064)], 20), glow)
    g = Nodes('Lamp glass'); g.put(g.bsdf, 'Transmission Weight', 1.); g.put(g.bsdf, 'Roughness', .06); g.put(g.bsdf, 'Base Color', (1., .85, .62)); dress(lathe('Lamp glass', at, [(.0225, .012), (.0245, .030), (.0245, .058), (.0225, .076)]), g.mat)
    for k in range(6): a = k * math.pi / 3; e = np.array([math.cos(a), math.sin(a), 0]) * .0265; dress(tube('Lamp bar', [at + e + np.array([0, 0, .010]), at + e * 1.05 + np.array([0, 0, .044]), at + e + np.array([0, 0, .078])], .0016, 8), brass)
    t = np.linspace(0, 2 * math.pi, 24, endpoint=False); dress(tube('Lamp ring', at + np.stack([np.cos(t) * .012, 0 * t, .121 + np.sin(t) * .012], 1), .0015, 8, True), iron); dress(tube('Lamp hook', [at + np.array([0, 0, .131]), at + np.array([0, .012, .142]), h + np.array([0, -.010, .0])], .0022, 8), iron)
    lamp = bpy.data.lights.new('Lantern', 'POINT'); lamp.energy, lamp.color, lamp.shadow_soft_size = 1.6, (1, .52, .20), .012; q = bpy.data.objects.new('Lantern', lamp); q.location = at + np.array([0, 0, .036]); bpy.context.collection.objects.link(q)
    # The lamplighter's pole across his back, and the strap that holds it.
    a, b = np.array([-.30, .195, .66]), np.array([.29, .215, 1.92]); ax = (b - a) / np.linalg.norm(b - a); dress(tube('Pole', np.linspace(a, b, 40), .0105, 16), leather('Pole wood', (.018, .011, .007), (.050, .029, .017), .5, .3, 300, 0.))
    for t0, L in ((.0, .05), (.42, .10), (.90, .16)): dress(tube('Pole iron', np.linspace(a + (b - a) * t0, a + (b - a) * t0 + ax * L, 8), [.0125, .0135, .0135, .0135, .0135, .0135, .0135, .0125], 18), brass if t0 > .8 else iron)
    side = np.array([ax[2], 0, -ax[0]]); hk = [b + ax * (.02 + .11 * (1 - math.cos(u))) + side * (.055 * math.sin(u * 1.15)) for u in np.linspace(0, 2.5, 30)]; dress(tube('Hook', hk, np.linspace(.0085, .0028, 30), 12), iron)
    N, o_ = 120, Vector((.01, -.02, 1.27)); nrm = Vector((-.60, 0, .80)); e1 = Vector((.80, 0, .60)); e2 = Vector((0, -1, 0)); S = []       # Right hip to left shoulder.
    for k in range(N):
        ang = k * 2 * math.pi / N; dd = e1 * math.cos(ang) + e2 * math.sin(ang); hh = vt.ray_cast(o_ + dd * .6, -dd); S.append((hh[0] - o_).length if hh[0] is not None else np.nan)
    r = np.array(S); ok = ~np.isnan(r); r = np.interp(np.arange(N), np.nonzero(ok)[0], r[ok], period=N); ang = np.arange(N) * 2 * math.pi / N; dv = np.cos(ang)[:, None] * np.array(e1) + np.sin(ang)[:, None] * np.array(e2)
    for _ in range(14): r = np.maximum(r, (np.roll(r, 1) + np.roll(r, -1)) / 2)
    for _ in range(4): r = r * .5 + (np.roll(r, 1) + np.roll(r, -1)) * .25
    for k in range(N):                      # Over the coat wherever the coat stands further out.
        hh = ct.ray_cast(o_ + Vector(dv[k]) * (r[k] + .045), -Vector(dv[k])); r[k] = max(r[k] + .012, (hh[0] - o_).length if hh[0] is not None else 0)
    for _ in range(4): r = r * .5 + (np.roll(r, 1) + np.roll(r, -1)) * .25
    c = np.array(o_) + dv * (r + .005)[:, None]; nr = np.array(nrm); P = np.stack([c + nr * w + dv * h for w, h in ((-.017, 0), (-.0155, .002), (0, .0025), (.0155, .002), (.017, 0))], 1); st = sheet('Strap', P, True); subdivide(st, 1); dress(st, black, .003, -1.)
    for e in (-.0125, .0125): stitches(np.concatenate([c, c[:1]]) + nr * e + np.concatenate([dv, dv[:1]]) * .0026, np.zeros(3), thread, name='Strap stitch')
    # The band on his left wrist that lets the dark in: iron with one thin seam of light.
    w0, e = C.wrist(np.load(os.path.join(WORK, 'p.npy')), 1); c0 = w0 + e * .020; u = np.cross(e, [0, 0, 1.]); u /= np.linalg.norm(u); v = np.cross(e, u); t = np.linspace(0, 2 * math.pi, 48, endpoint=False)
    R = np.array([[c0 + e * z + (u * math.cos(k) * (r + .004) + v * math.sin(k) * r) for r, z in ((.030, -.014), (.0365, -.013), (.0375, -.003), (.0360, -.0015), (.0360, .0015), (.0375, .003), (.0365, .013), (.030, .014))] for k in t]); bo = sheet('Band', R, True); dress(bo, iron, .002, -1.)
    dress(tube('Band light', [c0 + (u * math.cos(k) * .0402 + v * math.sin(k) * .0362) for k in t], .0011, 8, True), light('Seam light', (1., .55, .20), 9.))


def stage(target, wide=False):
    """A dim street at night: one warm lamp, a cold sky, a little haze of light behind him."""
    sc = bpy.context.scene
    for o in [o for o in bpy.data.objects if o.name.startswith(('Light', 'Studio'))]: bpy.data.objects.remove(o)
    w = bpy.data.worlds.new('Night'); w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.055, .075, .13, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .40; sc.world = w
    s = Nodes('Wet stone'); b = s.bsdf; n1 = s.noise(1.6, 8, .65); brick = s.n('TexBrick', ins={'Scale': 3.2, 'Mortar Size': .022, 'Mortar Smooth': .4, 'Color1': (.045, .043, .042, 1), 'Color2': (.075, .070, .066, 1), 'Mortar': (.012, .011, .011, 1)}); s.put(brick, 'Vector', s.pos())
    s.put(b, 'Base Color', s.mix(s.ramp(n1, (.35, 0.), (.7, 1.)), brick.outputs[0], (.030, .028, .027), 'MIX')); s.put(b, 'Roughness', s.ramp(n1, (.36, .10), (.62, .62))); s.put(b, 'Normal', s.bump(s.math('ADD', s.math('MULTIPLY', brick.outputs[1], -.8), s.noise(24, 8, .7)), .010, .8))
    f = new('Studio floor', [(-14, -9, 0), (14, -9, 0), (14, 14, 0), (-14, 14, 0)], [(0, 1, 2, 3)]); f.data.materials.append(s.mat)
    t = Nodes('Dark'); t.put(t.bsdf, 'Base Color', (.012, .013, .017)); t.put(t.bsdf, 'Roughness', 1.); g = new('Studio wall', [(-14, 7, 0), (14, 7, 0), (14, 7, 9), (-14, 7, 9)], [(0, 1, 2, 3)]); g.data.materials.append(t.mat)
    for at, to, power, size, color in (((-1.55, -2.3, 2.75), 1.45, 92, .9, (1, .82, .63)), ((2.0, -1.7, 1.7), 1.3, 15, 1.6, (.62, .76, 1)), ((1.5, 1.7, 2.5), 1.5, 88, .5, (.55, .72, 1)), ((-1.7, 1.5, 2.1), 1.4, 95, .45, (1, .60, .32)), ((0, -2.6, .7), .6, 16, 1.6, (1, .85, .7))):
        L = bpy.data.lights.new('Light', 'AREA'); L.energy, L.size, L.color = power, size, color; q = bpy.data.objects.new('Light', L); q.location = at; q.visible_glossy = size < 1.5; q.rotation_euler = (Vector((0, 0, to)) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); bpy.context.collection.objects.link(q)
    q = Nodes('Street'); im = q.n('TexImage', image=bpy.data.images.load(os.path.join(HERE, 'back.jpg'))); q.put(q.bsdf, 'Base Color', (0., 0., 0.)); q.put(q.bsdf, 'Specular IOR Level', 0.); q.put(q.bsdf, 'Emission Color', im); q.put(q.bsdf, 'Emission Strength', .55)
    m = new('Studio street', [(-7.6, 6.9, -.9), (7.6, 6.9, -.9), (7.6, 6.9, 7.65), (-7.6, 6.9, 7.65)], [(0, 1, 2, 3)]); m.data.uv_layers.new(name='UV').data.foreach_set('uv', [0, 0, 1, 0, 1, 1, 0, 1]); m.data.materials.append(q.mat)

def glint(eye):
    L = bpy.data.lights.new('Light', 'AREA'); L.energy, L.size, L.color = 5, .16, (1, .95, .88); q = bpy.data.objects.new('Light', L); q.location = (-.45, -1.5, eye[2] + .42); q.rotation_euler = (Vector((0, -.1, eye[2])) - q.location).to_track_quat('-Z', 'Y').to_euler(); bpy.context.collection.objects.link(q)


def shoot(path, target, dist, yaw, pixels, lens, samples, height=0., stop=2.8):
    sc = bpy.context.scene; cam = bpy.data.objects.get('Eye') or bpy.data.objects.new('Eye', bpy.data.cameras.new('Eye'))
    if cam.name not in bpy.context.collection.objects: bpy.context.collection.objects.link(cam)
    a = math.radians(yaw); cam.location = Vector(target) + Vector((math.sin(a) * dist, -math.cos(a) * dist, height)); cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens; cam.data.clip_start = .02
    cam.data.dof.use_dof = True; cam.data.dof.focus_distance = dist - .08; cam.data.dof.aperture_fstop = stop; sc.camera = cam; r = sc.render; r.engine = 'CYCLES'; c = sc.cycles; c.device, c.samples, c.use_denoising, c.max_bounces, c.transparent_max_bounces = 'CPU', samples, True, 6, 12; c.sample_clamp_indirect = 6; c.use_adaptive_sampling = True; c.adaptive_threshold = .012
    sc.view_settings.view_transform = 'AgX'; sc.view_settings.look = 'AgX - Medium High Contrast'; sc.view_settings.exposure = .05; r.resolution_x, r.resolution_y = pixels; r.filepath = path; bpy.ops.render.render(write_still=True); print('RENDERED', path, flush=True)


HAIR = 'd'          # The owner's choice from hair_styles.py.


def assemble(hairs=60000):
    p = np.load(os.path.join(WORK, 'p.npy')); keep = Hd.body
    Hd.body = lambda: (p, *keep()[1:])
    bpy.ops.wm.open_mainfile(filepath=os.path.join(WORK, 'drape.blend'))
    for o in list(bpy.data.objects):
        if o.name.startswith(('Body', 'Light', 'Studio', 'Eye')): bpy.data.objects.remove(o)
    dress_all(None); Hd.GAZE = (.26, -1, -.02)
    for o in bpy.data.objects:
        if o.type in ('MESH', 'CURVES'):
            b = np.array([o.matrix_world @ Vector(c) for c in o.bound_box]); e = b.max(0) - b.min(0)
            if e.max() > 1.3 or b.min() < -.8: print('BIG', o.name, b.min(0).round(2), b.max(0).round(2), flush=True)
    return Hd.build(hairs)


if __name__ == '__main__':
    import hair_styles; hair_styles.wear(HAIR)
    quick = 'final' not in sys.argv; p, vt, g, eye, o = assemble(30000 if quick else 90000)
    if not quick: bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, 'kian_v05.blend'))
    stage(eye); glint(eye); k, n = (1, 24) if quick else (2, 48)
    if 'legs' in sys.argv: shoot(os.path.join(WORK, 'k_legs.png'), (0, 0, .26), 2.6, 20, (600, 520), 85, 20, .12, 6.); shoot(os.path.join(WORK, 'k_chest.png'), (0, -.03, 1.42), 1.6, 24, (520, 520), 85, 20, .02, 4.); sys.exit()
    if 'body' in sys.argv: shoot(os.path.join(WORK, 'k_full.png'), (0, 0, .96), 5.2, 20, (520 * k, 780 * k), 85, n, .10, 1.4); sys.exit()
    if 'face' not in sys.argv:
        shoot(os.path.join(WORK, 'k_full.png'), (0, 0, .96), 5.2, 20, (520 * k, 780 * k), 85, n, .10, 1.4)
        shoot(os.path.join(WORK, 'k_bust.png'), (.0, -.03, 1.585), 1.75, 24, (640 * k, 780 * k), 85, n, .02, 2.2)
    shoot(os.path.join(WORK, 'k_face.png'), (.0, -.10, eye[2] - .02), 1.2, 14, (700 * k, 700 * k), 100, 40 * k, .0, 4.)
