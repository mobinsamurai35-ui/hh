"""Real steps. Reads a recording of a person walking or running and turns one clean stride of it into the controls of animate_human.py.

The recordings are data of the CMU motion capture database (mocap.cs.cmu.edu), which may be copied, changed and used freely. Only numbers
are taken: where hips, chest, head, hands and feet were. They are averaged over all steady strides of the take, fitted to Kian's legs and
arms, and the standing foot is nailed to the ground again.

Character space as in animate_human.py: +X is his left, -Y is forward, Z is up."""
import math
import numpy as np

LEG = .985                       # Kian: hip joint to ankle, thigh and shin together with the little bend he keeps.
ANKLE, BALL, HEEL = np.array((-.013, .072)), np.array((-.163, .012)), np.array((.049, .012))       # Side view, at rest: y, z.
HIP = 1.006


def _rot(ax, a):
    c, s = np.cos(a), np.sin(a); z = np.zeros_like(a); o = np.ones_like(a)
    m = {'X': [[o, z, z], [z, c, -s], [z, s, c]], 'Y': [[c, z, s], [z, o, z], [-s, z, c]], 'Z': [[c, -s, z], [s, c, z], [z, z, o]]}[ax]
    return np.stack([np.stack(r, -1) for r in m], -2)


def load(path):
    """Joint places and turns of a .bvh file. Text in, numbers out."""
    lines = open(path).read().split('\n'); names, par, off, ch, st, i = [], [], [], [], [], 0
    while 'MOTION' not in lines[i]:
        w = lines[i].split()
        if w and w[0] in ('ROOT', 'JOINT'):
            names.append(w[1]); par.append(st[-1] if st else -1); st.append(len(names) - 1); off.append(None); ch.append([])
        elif w and w[0] == 'End': st.append(-9)
        elif w and w[0] == 'OFFSET' and st[-1] != -9: off[st[-1]] = np.array(w[1:4], float)
        elif w and w[0] == 'CHANNELS': ch[st[-1]] = w[2:]
        elif w and w[0] == '}': st.pop()
        i += 1
    n, dt = int(lines[i + 1].split()[1]), float(lines[i + 2].split()[2])
    data = np.array([q.split() for q in lines[i + 3:i + 3 + n]], float); k, P, R = 0, [], []
    for j in range(len(names)):
        T, M = np.tile(off[j], (n, 1)), np.tile(np.eye(3), (n, 1, 1))
        for c in ch[j]:
            v = data[:, k]; k += 1
            if 'position' in c: T[:, 'XYZ'.index(c[0])] = v
            else: M = M @ _rot(c[0], np.radians(v))
        if par[j] < 0: P.append(T); R.append(M)
        else: P.append(P[par[j]] + np.einsum('nij,nj->ni', R[par[j]], T)); R.append(R[par[j]] @ M)
    P, R = np.stack(P, 1), np.stack(R, 1)
    return names, P[1:], R[1:], dt                    # The first frame is the pose of the calibration.


def _angles(M):
    """Pitch, yaw, roll of turn(): Rz(yaw) Rx(pitch) Ry(roll), degrees."""
    pitch = np.arcsin(np.clip(M[:, 2, 1], -1, 1)); yaw = np.arctan2(-M[:, 0, 1], M[:, 1, 1]); roll = np.arctan2(-M[:, 2, 0], M[:, 2, 2])
    return np.degrees(np.stack([pitch, yaw, roll], 1))


class Curve:
    """A closed curve through one stride, kept as a few waves: no seam, no jitter."""

    def __init__(self, y, waves):
        f = np.fft.rfft(np.asarray(y, float)) / len(y)
        self.f = f[:waves + 1]; self.k = np.arange(len(self.f))

    def __call__(self, t):
        w = np.exp(2j * np.pi * self.k * t) * self.f
        return float(w[0].real + 2 * w[1:].real.sum())


def stride(path, speed, waves=7, sink=.030, lean=(3, 2, 2, -5), more=1.0, turn=1.0, arms=1.0, reach=1.0, lift=1.0, out=.15, steady=.12, twist=(1, 1, 0), show=False):
    """(seconds, at, True) for animate_human. 'speed' is how fast the clip has to go; the recording is played faster or slower for it.

    more: how much of the sway and bob. turn: how much of the twist. arms: swing of the hands. reach, lift: size of the step.
    twist: (hips, chest, against): how much of the hips' own turn and of the chest's, and how much of the hips' turn the chest gives back the
    other way. Hips and shoulders turning against each other is what makes a step look driven; not everyone who was recorded does it."""
    names, P, R, dt = load(path); ix = names.index
    path_ = P[:, 0].copy(); path_[:, 1] = 0
    # Steady strides only: from one landing of the left foot to the next.
    way = path_[-1] - path_[0]; way /= np.linalg.norm(way)
    A = np.stack([np.cross((0, 1, 0), way), -way, (0, 1, 0)]); rest = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float)
    Q = np.einsum('ij,nkj->nki', A, P); turns = np.einsum('ij,njk,lk->nil', A, np.concatenate([R[:, ix(n)] for n in ('Hips', 'Spine1', 'Head')]).reshape(3, -1, 3, 3).reshape(-1, 3, 3), rest).reshape(3, -1, 3, 3)
    hips = (Q[:, ix('LeftUpLeg')] + Q[:, ix('RightUpLeg')]) / 2
    leg = np.linalg.norm(Q[0, ix('LeftUpLeg')] - Q[0, ix('LeftLeg')]) + np.linalg.norm(Q[0, ix('LeftLeg')] - Q[0, ix('LeftFoot')])
    k = LEG / leg; ahead = -(Q[:, ix('LeftFoot'), 1] - hips[:, 1])
    smooth = np.convolve(ahead, np.hanning(9) / np.hanning(9).sum(), 'same')
    land = [i for i in range(6, len(smooth) - 6) if smooth[i] == smooth[i - 6:i + 7].max() and smooth[i] > .5 * smooth.max()]
    gaps = np.diff(land); mid = np.median(gaps); pairs = [(a, b) for a, b in zip(land, land[1:]) if abs(b - a - mid) < steady * mid]
    N = 128; u = np.arange(N) / N
    pick = lambda a, b, y: np.interp(a + u * (b - a), np.arange(len(y)), y)
    period = np.mean([b - a for a, b in pairs]) * dt
    gone = np.mean([-(hips[b, 1] - hips[a, 1]) / ((b - a) * dt) for a, b in pairs]) * k          # Metres a second, at Kian's size.
    seconds = period * gone * reach / speed
    if show: print(path.split('/')[-1], 'strides', len(pairs), 'period %.2f s, %.2f m/s -> %.2f s at %.2f m/s, stride %.2f m' % (period, gone, seconds, speed, speed * seconds))

    def mean(fn): return np.mean([fn(a, b) for a, b in pairs], 0)
    curves = {}

    def put(name, y): curves[name] = Curve(y, waves)
    def level(a, b, y):                                                                     # Without the slow drift from one step to the next.
        q = pick(a, b, y); return q - (y[b] - y[a]) * u
    x0 = mean(lambda a, b: level(a, b, hips[:, 0])); z = mean(lambda a, b: level(a, b, hips[:, 2]))
    y = mean(lambda a, b: pick(a, b, hips[:, 1]) - (hips[a, 1] + (hips[b, 1] - hips[a, 1]) * u))
    put('px', (x0 - x0.mean()) * k * more); put('pz', (z - z.mean()) * k * more - sink); put('py', (y - y.mean()) * k * more)
    # Turns: the recording's own way of moving, about the bearing chosen here.
    rel = [turns[0], np.einsum('nji,njk->nik', turns[0], turns[1]), np.einsum('nji,njk->nik', turns[1], turns[2])]
    for m, parts, base in ((rel[0], (('p', 1.0),), lean[0]), (rel[1], (('s', .4), ('c', .6)), None), (rel[2], (('h', 1.0),), lean[3])):
        a3 = _angles(m); a3 = np.degrees(np.unwrap(np.radians(a3), axis=0))
        for j, axis in enumerate('pwr'):
            v = mean(lambda a, b: level(a, b, a3[:, j])); v = (v - v.mean()) * turn * (.7 if parts[0][0] == 'h' else 1)
            for key, share in parts:
                put(key + axis, v * share + ((lean[1] if key == 's' else lean[2] if key == 'c' else base) if axis == 'p' else 0))
    face = [mean(lambda a, b: level(a, b, np.degrees(np.unwrap(np.radians(_angles(turns[i])[:, 1]))))) for i in (0, 1)]
    hy, cy = (v - v.mean() for v in face); hips_, chest_ = hy * twist[0], cy * twist[1] - hy * twist[0] * twist[2]
    put('pw', hips_ * turn); put('sw', (chest_ - hips_) * .4 * turn); put('cw', (chest_ - hips_) * .6 * turn); put('hw', -chest_ * .8 * turn)
    for tag, side, s, phase in (('l', 'Left', 1, 0), ('r', 'Right', -1, 0)):
        foot, toe = Q[:, ix(side + 'Foot')], Q[:, ix(side + 'ToeBase')]
        sole = np.degrees(np.arctan2(foot[:, 2] - toe[:, 2], -(toe[:, 1] - foot[:, 1])))
        fy = mean(lambda a, b: pick(a, b, foot[:, 1] - hips[:, 1])) * k * reach; fz = mean(lambda a, b: pick(a, b, foot[:, 2])) * k
        fx = mean(lambda a, b: pick(a, b, foot[:, 0] - hips[:, 0])) * k * s
        # When does it stand? While it goes back as fast as the ground does, and is low.
        going = np.gradient(np.concatenate([fy, fy, fy]))[N:2 * N] * N / period / (gone * reach); low = fz - fz.min()
        stands = (going > .62) & (low < .11 * LEG)
        run_ = max((list(g) for g in _runs(stands)), key=len); first, length = run_[0], len(run_)
        q = (np.arange(N) - first) % N; inside = np.clip(np.minimum(q, length - 1 - q) / (.12 * length) + .15, 0, 1) * (q < length)
        flat = np.median(np.array([mean(lambda a, b: pick(a, b, sole))[(first + int(length * w)) % N] for w in (.35, .42, .5, .55)]))
        pitch = mean(lambda a, b: pick(a, b, sole)) - flat
        # The place of the foot that brings the ankle where it was, turned about the ball or the heel.
        rad = np.radians(np.abs(pitch)); up = pitch > 0; piv = np.where(up[:, None], BALL, HEEL); d = ANKLE - piv; sg = np.where(up, 1, -1)
        ay = piv[:, 0] + d[:, 0] * np.cos(rad) - sg * d[:, 1] * np.sin(rad); az = piv[:, 1] + sg * d[:, 0] * np.sin(rad) + d[:, 1] * np.cos(rad)
        hipz = (z - z.mean()) * k * more - sink
        py_, pz_ = fy + .003 + (y - y.mean()) * k * more - ay, (fz - np.median(fz[run_])) * lift + ANKLE[1] - az
        t_ = q / N; ground = gone * reach * period * t_; c = np.average(py_[run_] - ground[run_], weights=inside[run_] + 1e-3)
        py_ = py_ + (ground + c - py_) * inside; pz_ = np.maximum(pz_ * (1 - inside), 0)
        put(tag + 'fy', py_); put(tag + 'fz', pz_); put(tag + 'fp', pitch); put(tag + 'fx', np.clip(fx - fx.mean(), -.05, .05) - .030)
        # Hands, measured from the shoulder in the space of the chest, in arm lengths.
        up_, el, hand = Q[:, ix(side + 'Arm')], Q[:, ix(side + 'ForeArm')], Q[:, ix(side + 'Hand')]
        arm = np.linalg.norm(el[0] - up_[0]) + np.linalg.norm(hand[0] - el[0]); C = turns[1]
        h = np.einsum('nji,nj->ni', C, hand - up_) / arm; e = np.einsum('nji,nj->ni', C, el - (up_ + hand) / 2) / arm
        h = np.stack([mean(lambda a, b: pick(a, b, h[:, j])) for j in range(3)], 1); e = np.stack([mean(lambda a, b: pick(a, b, e[:, j])) for j in range(3)], 1)
        m = h.mean(0); h = m + (h - m) * arms; ox = np.maximum(h[:, 0] * s, out)
        put(tag + 'x', ox + (out - ox.min()) * 0); put(tag + 'y', h[:, 1]); put(tag + 'z', np.minimum(h[:, 2], -.2) * 1.0)
        put(tag + 'qx', e[:, 0] + s * .06); put(tag + 'qy', e[:, 1] + .02); put(tag + 'qz', e[:, 2] - .02)

    fixed = dict(lfw=4, rfw=4, lc=8, rc=8)

    def at(t, pose):
        t %= 1
        return pose(**{n: c(t) for n, c in curves.items()}, **fixed)
    return seconds, at, True


def _runs(mask):
    """Stretches of True, round the corner too."""
    n = len(mask); start = next((i for i in range(n) if not mask[i]), 0); run = []
    for i in range(n):
        j = (start + i) % n
        if mask[j]: run.append(j)
        elif run: yield run; run = []
    if run: yield run
