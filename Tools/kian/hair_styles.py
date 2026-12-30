"""Other ways to wear the same length of hair, to choose from.   python hair_styles.py [letters] [count of hairs]"""
import sys; import os; HERE = os.path.dirname(os.path.abspath(__file__)); WORK = os.environ.get('KIAN_WORK', os.path.join(HERE, 'work')); os.makedirs(WORK, exist_ok=True); sys.path[:0] = [HERE, os.path.dirname(HERE)]
import math
import bpy, numpy as np
import head, kian as K

# part: where it divides (None: nowhere). back/side/down: which way it leaves the scalp. lift: how high it stands first.
# fringe: how much of the front falls over the forehead. locks: how many strands it breaks into. mess: how much they disagree.
STYLES = {
    'a': dict(part=None, back=1.0, side=.16, down=.05, lift=.62, fringe=.10, fall=.16, locks=120, mess=.13, wide=.012, clump=.72, tuck=.7),     # swept back, a few strands loose
    'b': dict(part=.002, back=.28, side=.95, down=.12, lift=.60, fringe=0., fall=.27, locks=100, mess=.12, wide=.013, clump=.72, tuck=.0),      # curtain: open in the middle, frames the face
    'c': dict(part=None, back=.45, side=.70, down=.22, lift=.26, fringe=.34, fall=.30, locks=130, mess=.24, wide=.010, clump=.84, tuck=.0),      # wild: heavy broken locks, over the brow
    'd': dict(part=-.030, back=.55, side=.75, down=.05, lift=.26, fringe=.06, fall=.23, locks=120, mess=.14, wide=.013, clump=.76, tuck=.35),   # rough side sweep with height
    'e': dict(part=None, back=1.15, side=.02, down=.0, lift=.46, fringe=.07, fall=.05, locks=130, mess=.10, wide=.015, clump=.70, tuck=1.0, knot=True),  # tied low at the back
}
S = None


def comb(skull, eye, ear, count=3400, steps=52, seed=3):
    rng = np.random.default_rng(seed); ef, eb, et, elow = ear; p, n = skull.p, skull.n
    ok = np.where(head.hairline(p, eye, ear) > 0)[0]; pick = rng.permutation(len(ok))[:count]
    root, rn = p[ok][pick].copy(), n[ok][pick].copy(); rel = root - eye; N = len(root)
    # Locks: neighbours that move as one. This is what keeps hair from looking like a cap.
    seeds = rel[rng.permutation(N)[:S['locks']]]; lock = np.argmin(((rel[:, None] - seeds[None]) ** 2).sum(2), 1); L = S['locks']
    own = lambda s: rng.normal(0, s, (L, 3))[lock]
    high = np.clip((rel[:, 2] - .050) / .06, 0, 1); front = np.clip((.045 - rel[:, 1]) / .06, 0, 1) * high; behind = np.clip((rel[:, 1] - .100) / .06, 0, 1)
    part = S['part']; side = np.sign(rel[:, 0] + 1e-6) if part is None else np.where(rel[:, 0] > part, 1., -1.)
    outward = np.clip(np.abs(rel[:, 0]) / .055, 0, 1) if part is None else 1
    way = np.stack([side * S['side'] * outward * (1 - .8 * behind), np.full(N, S['back']) * (1 - .4 * behind) + .35 * (1 - high), -S['down'] - .75 * behind - .45 * (1 - high)], 1)
    loose = (rng.random(L)[lock] < S['fringe']) & (front > .62)                       # These locks fall forward.
    if loose.any():
        way[loose] = np.stack([np.sign(rel[loose, 0] - .004) * (.35 + .5 * rng.random(L)[lock][loose]), np.full(loose.sum(), -.75), np.full(loose.sum(), .10)], 1)
    way += own(S['mess']) + rng.normal(0, .03, (N, 3)); way -= rn * (way * rn).sum(1, keepdims=True); way /= np.linalg.norm(way, axis=1, keepdims=True)
    lift = (.12 + S['lift'] * high * (.45 + .55 * front)) * (.65 + .7 * rng.random(L)[lock]); lift[loose] = .16
    d = way + rn * lift[:, None]; d /= np.linalg.norm(d, axis=1, keepdims=True)
    even = .35 * rng.random(N) + .65 * rng.random(L)[lock]
    arc = (.122 + .115 * high - .055 * np.clip((.03 - rel[:, 2]) / .09, 0, 1)) * (.80 + .24 * even); arc[loose] = .078 + .046 * even[loose]
    if S.get('knot'):
        dist = np.linalg.norm(rel - np.array([0, .190, .012]), axis=1); arc = np.where(loose, .13, dist * 1.12 + .012)
    step = arc / (steps - 1)
    layer = .0016 + .0025 * rng.random(N) + S['wide'] * rng.random(L)[lock] * (.30 + .70 * high); layer[loose] = .006 + .010 * rng.random(L)[lock][loose]
    crest = (.024 * S['lift']) * front * (.6 + .8 * rng.random(L)[lock])
    curl = own(.055 + .10 * S['mess']); wave = rng.random(L)[lock] * 6.28; swing = own(.5)
    q = root - rn * .002; path = [q.copy()]
    for k in range(1, steps):
        t = k / (steps - 1); r = q - eye
        g = np.where(loose, .10 + .42 * t, S['fall'] * (.25 + 1.15 * t) + .12 * np.clip((r[:, 1] - .10) / .05, 0, 1))
        if S.get('knot'): g = np.where(loose, g, .015)
        d[:, 2] -= g
        if S['tuck']:                                                                 # Drawn to a place behind the ear, or into the knot.
            to = np.array([0, .186, .010]) if S.get('knot') else None
            aim = (to - r) if to is not None else np.stack([np.zeros(N), eb + .016 + .012 * even - r[:, 1], et - .012 - .03 * even - r[:, 2]], 1); aim /= np.linalg.norm(aim, axis=1, keepdims=True) + 1e-6
            w = np.full(N, .10 + .25 * t) if to is not None else S['tuck'] * np.clip((et + .115 - r[:, 2]) / .08, 0, 1) * (r[:, 1] < eb + .004) * (np.abs(r[:, 0]) > .035) * (r[:, 2] > et - .02)
            w = np.where(loose, 0, w * (1 if to is not None else .22)); d = d * (1 - w[:, None]) + aim * w[:, None]
        d += curl * (.05 + .16 * t) + swing * (.035 * S['mess'] / .2 * math.cos(t * 5) * np.sin(wave + t * 6))[:, None]; d /= np.linalg.norm(d, axis=1, keepdims=True)
        q = q + d * step[:, None]; r = q - eye
        # Nothing may hang across the eyes: a lock that comes that low goes out to the temple.
        low = np.clip((.030 - r[:, 2]) / .03, 0, 1) * (r[:, 1] < .035) * (np.abs(r[:, 0]) < .056); q[:, 0] += np.sign(r[:, 0]) * low * step * 1.0
        grow = min(1, k / 7); gap = (layer + crest * math.sin(math.pi * min(1, t * 2.2)) * (t < .45)) * grow; tight = (q[:, 2] > eye[2] + elow - .02) & ~loose if S.get('knot') or S['tuck'] > .5 else np.zeros(N, bool)
        q = skull.out(q, gap, tight); d = q - path[-1]; d /= np.linalg.norm(d, axis=1, keepdims=True) + 1e-9; path.append(q.copy())
    path = np.stack(path, 1)
    # A few strands on the crown fight their neighbours and stand up in a loop. They go.
    far = np.array([max((skull.tree.find_nearest(v)[3] or 0) for v in h[2:26:3]) for h in path]); print("strays", (far >= .027).sum(), np.percentile(far, [50, 90, 97, 99]).round(4)); flat = (far < .027) | (rel[:, 2] < .045)
    return path[flat], root[flat]


def knot(eye):
    """The tied end: a small tight coil with loose tips."""
    rng = np.random.default_rng(9); n, k = 7000, 40; t = np.linspace(0, 1, k)[None]; c = eye + np.array([0, .196, .010]); a = rng.random((n, 1)) * 6.28 + t * (5 + 3 * rng.random((n, 1))); tube = rng.random((n, 1)) * 6.28 + t * 5
    r1, r2 = .0125, .0095 * np.sqrt(rng.random((n, 1))); tail = np.clip((t - .86) / .14, 0, 1) * (rng.random((n, 1)) < .12)
    x = (r1 + r2 * np.cos(tube)) * np.cos(a); z = (r1 + r2 * np.cos(tube)) * np.sin(a); y = r2 * np.sin(tube)
    q = np.stack([x, y, z], 2) + c; q[..., 2] -= tail * .02; q[..., 1] += tail * .008; return q


def wear(k):
    """From here on every head is built with this style."""
    global S
    S = STYLES[k]; kids = head.children; head.comb = comb
    head.children = lambda *a, **kw: kids(*a, **{**kw, 'clump': S['clump']})


def main():
    global S
    want = sys.argv[1] if len(sys.argv) > 1 else 'abcde'; hairs = int(sys.argv[2]) if len(sys.argv) > 2 else 45000
    kids = head.children
    for k in want:
        S = STYLES[k]; head.comb = comb
        head.children = lambda *a, **kw: kids(*a, **{**kw, 'clump': S['clump']})
        bpy.ops.wm.read_factory_settings(use_empty=True); p, vt, g, eye, o = K.assemble(hairs)
        if S.get('knot'): head.strands('Knot', knot(eye), .00005, .00003, bpy.data.materials['Hair'])
        K.stage(eye); K.glint(eye)
        K.shoot(os.path.join(WORK, f'hair_{k}.png'), (.0, -.06, eye[2] + .012), 1.35, 22, (640, 700), 100, 26, .0, 4.)
        if 'side' in sys.argv: K.shoot(os.path.join(WORK, f'hair_{k}_side.png'), (.0, .02, eye[2] + .012), 1.35, 78, (640, 700), 100, 26, .0, 4.)


if __name__ == '__main__': main()
