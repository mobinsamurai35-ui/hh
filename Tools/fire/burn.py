"""Real fire, simulated. A small 3D fluid solver (air, fuel, heat, soot) and a camera that looks through the volume.

    python3 burn.py KIND OUT.png [seed] [--quick]

KIND: tower (one blast that stands up and dies), loop (a flame that goes on for ever), blast (an explosion in the air).
The picture is a sheet of 64 frames, 8 by 8, read row by row from the top. Red: how hot. Green: how much of it covers what is behind.
Blue: how much light falls on the soot. Colours are given in the game, so every being can burn in its own."""
import sys, numpy as np, numba as nb, scipy.fft as fft
from PIL import Image

kind, out = sys.argv[1], sys.argv[2]
seed = int(sys.argv[3]) if len(sys.argv) > 3 and sys.argv[3].isdigit() else 1
quick = '--quick' in sys.argv
rng = np.random.default_rng(seed)
N = 56 if quick else 104                       # Cells across.
TALL = {'tower': 2.0, 'loop': 2.0, 'blast': 1.0}[kind]
nx, ny, nz = int(N * 1.3), int(N * 1.05), int(N * TALL * 1.18)      # A little sky above and beside that the camera does not see.
nx, ny, nz = [fft.next_fast_len(k, True) for k in (nx, ny, nz)]
FRAMES, SUB = 64, 2
dt = {'tower': 1 / 40, 'loop': 1 / 40, 'blast': 1 / 62}[kind] / SUB
h = 1.0 / N
f4 = np.float32


@nb.njit(parallel=True, fastmath=True, cache=True)
def sample(f, X, Y, Z, res):
    nx, ny, nz = f.shape
    for i in nb.prange(nx):
        for j in range(ny):
            for k in range(nz):
                x, y, z = X[i, j, k], Y[i, j, k], Z[i, j, k]
                x0, y0, z0 = int(np.floor(x)), int(np.floor(y)), int(np.floor(z))
                a, b, c = x - x0, y - y0, z - z0
                i0, i1, j0, j1 = x0 % nx, (x0 + 1) % nx, y0 % ny, (y0 + 1) % ny
                k0, k1 = min(max(z0, 0), nz - 1), min(max(z0 + 1, 0), nz - 1)
                res[i, j, k] = ((f[i0, j0, k0] * (1 - a) + f[i1, j0, k0] * a) * (1 - b) + (f[i0, j1, k0] * (1 - a) + f[i1, j1, k0] * a) * b) * (1 - c) + \
                               ((f[i0, j0, k1] * (1 - a) + f[i1, j0, k1] * a) * (1 - b) + (f[i0, j1, k1] * (1 - a) + f[i1, j1, k1] * a) * b) * c


@nb.njit(parallel=True, fastmath=True, cache=True)
def back(u, v, w, s, X, Y, Z):
    nx, ny, nz = u.shape
    for i in nb.prange(nx):
        for j in range(ny):
            for k in range(nz):
                X[i, j, k] = i - s * u[i, j, k]; Y[i, j, k] = j - s * v[i, j, k]; Z[i, j, k] = k - s * w[i, j, k]


@nb.njit(parallel=True, fastmath=True, cache=True)
def sharpen(f, one, two, res):
    """MacCormack: what the simple step lost is put back, but never beyond its neighbours' reach."""
    nx, ny, nz = f.shape
    for i in nb.prange(nx):
        for j in range(ny):
            for k in range(nz):
                r = one[i, j, k] + 0.5 * (f[i, j, k] - two[i, j, k])
                lo, hi = one[i, j, k], one[i, j, k]
                for d in (-1, 1):
                    a = one[(i + d) % nx, j, k]; b = one[i, (j + d) % ny, k]; c = one[i, j, min(max(k + d, 0), nz - 1)]
                    lo = min(lo, a, b, c); hi = max(hi, a, b, c)
                res[i, j, k] = min(max(r, lo), hi)


def noise(shape, scale, r):
    g = r.standard_normal([max(2, int(np.ceil(s / scale)) + 2) for s in shape]).astype(f4)
    from scipy.ndimage import zoom
    z = zoom(g, [(s + 2 * scale) / q for s, q in zip(shape, g.shape)], order=3)
    return z[:shape[0], :shape[1], :shape[2]] if len(shape) == 3 else z[:shape[0], :shape[1]]


X, Y, Z = [np.zeros((nx, ny, nz), f4) for _ in range(3)]
A, C, D = [np.zeros((nx, ny, nz), f4) for _ in range(3)]
u, v, w, T, F, S = [np.zeros((nx, ny, nz), f4) for _ in range(6)]
gx, gy, gz = np.meshgrid((np.arange(nx) - nx / 2 + .5) * h, (np.arange(ny) - ny / 2 + .5) * h, np.arange(nz) * h, indexing='ij')
gx, gy, gz = gx.astype(f4), gy.astype(f4), gz.astype(f4)
kx, ky, kz = np.fft.fftfreq(nx) * nx, np.fft.fftfreq(ny) * ny, np.arange(nz // 2 + 1)
kx, ky, kz = np.meshgrid(kx / nx, ky / ny, kz / nz, indexing='ij')
kx, ky, kz = kx.astype(f4), ky.astype(f4), kz.astype(f4)
k2 = kx * kx + ky * ky + kz * kz; k2[0, 0, 0] = 1
damp = np.exp(-k2 * .5).astype(f4)


def step(fields, u, v, w):
    s = dt / h
    back(u, v, w, s, X, Y, Z)
    first = []
    for f in fields:
        sample(f, X, Y, Z, A); first.append(A.copy())
    back(u, v, w, -s, X, Y, Z)
    res = []
    for f, one in zip(fields, first):
        sample(one, X, Y, Z, C); r = np.empty_like(f); sharpen(f, one, C, r); res.append(r)
    return res


def project(u, v, w, swell):
    U, V, W = [fft.rfftn(q, workers=2) for q in (u, v, w)]
    q = (kx * U + ky * V + kz * W) + 1j * fft.rfftn(swell, workers=2) / (2 * np.pi)
    q /= k2
    return [fft.irfftn((a - k * q) * damp, s=(nx, ny, nz), workers=2).astype(f4) for a, k in ((U, kx), (V, ky), (W, kz))]


def curl(u, v, w, strength):
    d = lambda f, a: (np.roll(f, -1, a) - np.roll(f, 1, a)) * .5
    cx, cy, cz = d(w, 1) - d(v, 2), d(u, 2) - d(w, 0), d(v, 0) - d(u, 1)
    m = np.sqrt(cx * cx + cy * cy + cz * cz) + 1e-6
    a, b, c = d(m, 0), d(m, 1), d(m, 2); l = np.sqrt(a * a + b * b + c * c) + 1e-5
    a /= l; b /= l; c /= l
    return strength * (b * cz - c * cy), strength * (c * cx - a * cz), strength * (a * cy - b * cx)


r2 = np.sqrt(gx * gx + gy * gy)
WARM = {'tower': 34, 'loop': 44, 'blast': 0}[kind]      # It burns for a while before anyone looks: the first puff is a mushroom, not a flame.
BURNS = 30                                             # Frames until a tower gets no more fuel.
total = WARM + FRAMES + (24 if kind == 'loop' else 0)
shots = []
JETS = [(0, 0, .12, 9, 0, 1.0)] + [(float(a), float(b), float(c), float(d), float(e), float(f)) for a, b, c, d, e, f in zip(rng.uniform(-.21, .21, 8), rng.uniform(-.22, .22, 8), rng.uniform(.05, .10, 8), rng.uniform(8, 19, 8), rng.uniform(0, 6, 8), rng.uniform(.6, 1.2, 8))]
for frame in range(total):
    for sub in range(SUB):
        now = (frame - WARM + sub / SUB) / FRAMES
        u, v, w, T, F, S = step([u, v, w, T, F, S], u, v, w)
        if kind == 'tower':
            # Not one jet but many: each has its own place, its own moment and its own strength.
            push = np.clip((BURNS / FRAMES - now) * 9, 0, 1) * (1 + .5 * np.exp(-abs(now) * 16))
            wob = noise((nx, ny), 6, rng)[:, :, None]
            foot = np.zeros((nx, ny, 1), f4)
            for q, (px, py, pr, beat, shift, hard) in enumerate(JETS):
                pulse = np.clip(.55 + .75 * np.sin(now * FRAMES / 40 * beat + shift), 0, 1.3)
                foot += hard * pulse * np.clip(1.25 - np.sqrt((gx[:, :, :1] - px) ** 2 + (gy[:, :, :1] - py) ** 2) / (pr * (1 + .4 * wob)), 0, 1)
            foot = np.clip(foot, 0, 1.5) * (gz < .04)
            F += foot * dt * 30 * push
            w += foot * dt * 55 * push
        elif kind == 'loop':
            wob = noise((nx, ny), 8, rng)[:, :, None]
            foot = np.clip(1.15 - r2 / (.25 + .07 * wob), 0, 1) * (gz < .04)
            F += foot * dt * 26; w += foot * dt * 46
        else:
            if frame < 9:
                d = np.sqrt(gx * gx + gy * gy + (gz - .46 * TALL) ** 2) + 1e-4
                ball = np.clip(1.35 - d / (.15 + .05 * noise((nx, ny, nz), 9, np.random.default_rng(seed + frame // 3))), 0, 1)
                F += ball * dt * 24; T += ball * dt * 9
                push = ball * dt * 62 * (1 - frame / 9)
                u += push * gx / d; v += push * gy / d; w += push * (gz - .46 * TALL) / d
        # Fuel meets heat and air: it burns, swells, leaves soot.
        T += (F > .02) * (gz < .06) * .4 * (kind != 'blast')
        burnt = np.minimum(F, F * np.clip(T * 1.5, .10, 1.4) * dt * (7.5 if kind != 'blast' else 11))
        F -= burnt; T += burnt * 4.6; S += burnt * .55
        T -= T * dt * (3.4 if kind != "blast" else .9) + np.clip(T, 0, 4) ** 3 * dt * (1.6 if kind != "blast" else .55); np.clip(T, 0, 4, out=T)
        S *= 1 - dt * (2.2 if kind != 'blast' else .7)
        for q in (F, T, S): q[:, :, -max(4, nz // 14):] *= .9
        a, b, c = curl(u, v, w, 1.0)
        amount = 15 * dt * np.clip(.2 + T, 0, 1.4)
        shake = noise((nx, ny, nz), 8, rng) if sub == 0 else shake
        u += a * amount + shake * T * dt * 7; v += b * amount + np.roll(shake, 17, 2) * T * dt * 7; w += c * amount + (T * (21 if kind != 'blast' else 5.5) - S * .3) * dt
        u *= .999; v *= .999; w *= .998
        w[:, :, 0] = np.maximum(w[:, :, 0], 0)
        u, v, w = project(u, v, w, -burnt / dt * h * (.85 if kind != 'blast' else 1.9))
    if frame < WARM: continue

    # The camera looks along y, front to back. Hot gas shines, soot covers and catches the light.
    top = int(N * TALL)
    cut = (nx - N) // 2
    t_, s_ = T[cut:cut + N, :, :top], S[cut:cut + N, :, :top]
    glow = np.clip(t_ - .10, 0, None) ** 1.9 * 2.3
    from scipy.ndimage import gaussian_filter
    lit = gaussian_filter(glow, 5 * N / 104, mode='nearest')
    thick = (s_ * 16 + glow * 3.2) * h * 1.0
    heat = np.zeros((N, top), f4); cover = np.zeros((N, top), f4); shine = np.zeros((N, top), f4); clear = np.ones((N, top), f4)
    for j in range(ny):
        a = 1 - np.exp(-thick[:, j])
        heat += clear * glow[:, j] * h * 7.5; shine += clear * a * lit[:, j]; clear *= 1 - a * .92
    shots.append(np.stack([1 - np.exp(-heat * .62), 1 - clear, 1 - np.exp(-shine * .9)], -1).transpose(1, 0, 2)[::-1])
    if frame % 8 == 0: print(frame, 'T', round(float(T.max()), 2), 'w', round(float(np.abs(w).max()), 2), flush=True)

if kind == 'loop':
    body, tail = shots[:FRAMES], shots[FRAMES:]     # The end is melted into the beginning.
    for i, extra in enumerate(tail[:24]):
        a = (i + .5) / 24; body[i] = extra * (1 - a) + body[i] * a
    shots = body
ex, ey = np.linspace(-1, 1, shots[0].shape[1]), np.linspace(1, 0, shots[0].shape[0])
s_ = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
rim = (s_(1, .78, np.abs(ex))[None, :] * (s_(1, .80, ey)[:, None] if kind != 'blast' else s_(1, .78, np.abs(ey * 2 - 1))[:, None]))[..., None]
shots = [np.concatenate([q[..., :2] * rim, q[..., 2:]], -1) for q in shots]
W, H = (128, 256) if quick else (256, 512)
if kind == 'blast': H = W
sheet = Image.new('RGB', (W * 8, H * 8))
for i, s in enumerate(shots[:FRAMES]):
    im = Image.fromarray((np.clip(s, 0, 1) * 255 + .5).astype(np.uint8)).resize((W, H), Image.LANCZOS)
    sheet.paste(im, ((i % 8) * W, (i // 8) * H))
sheet.save(out)
print('DONE', sheet.size)
