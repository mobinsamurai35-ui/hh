"""Iron that has not cooled, thrown up out of the ground: some thousands of drops, each with its own size, path and heat.

    python3 pour.py OUT.png [seed]

Same sheet as burn.py: 64 frames, red how hot, green how much it covers, blue the glow on what is black."""
import sys, numpy as np, numba as nb
from PIL import Image

out, seed = sys.argv[1], int(sys.argv[2]) if len(sys.argv) > 2 else 1
r = np.random.default_rng(seed)
W, H, UP = 256, 512, 2                       # The frame is one unit wide and two high; drawn at twice the size.
DT, G, FRAMES = 1 / 42, 5.6, 64

jets = [(0.0, 0.0, 4.4, 1.0)] + [(x, x * 1.5 + r.normal(0, .12), v, w) for x, v, w in zip(r.uniform(-.22, .22, 7), r.uniform(2.2, 4.0, 7), r.uniform(.3, .8, 7))]
share = np.array([j[3] for j in jets]); share /= share.sum()
n = 11000
which = r.choice(len(jets), n, p=share)
J = np.array(jets)[which]
size = np.where(r.random(n) < .022, r.uniform(.007, .015, n), .0011 + .0046 * r.random(n) ** 4)
beat = r.uniform(5, 9, len(jets))[which]
born = np.sort(r.uniform(-.10, .50, n) ** 1) * FRAMES * DT
keep = r.random(n) < .45 + .55 * np.clip(np.sin(born * beat * 2 + which), 0, 1)
slow = np.clip(1 - np.clip(born / (FRAMES * DT) - .25, 0, 1) * 2.4, .25, 1)
wild = .10 + .9 * r.random(n) ** 5
vx, vz = J[:, 1] + r.normal(0, .55, n) * wild, J[:, 2] * slow * (1 - .55 * wild * r.random(n))
x0 = J[:, 0] + r.normal(0, .018, n)
hot = r.uniform(.85, 1.25, n)
cool = .45 + .0060 / size * .30               # Small drops go dark first.


@nb.njit(fastmath=True)
def streak(heat, cover, ax, ay, bx, by, s, h, c):
    lo_x, hi_x = int(min(ax, bx) - 3.2 * s) - 1, int(max(ax, bx) + 3.2 * s) + 2
    lo_y, hi_y = int(min(ay, by) - 3.2 * s) - 1, int(max(ay, by) + 3.2 * s) + 2
    dx, dy = bx - ax, by - ay; l2 = dx * dx + dy * dy + 1e-6
    thin = min(1.0, (2.2 * s) / (np.sqrt(l2) * .35 + 2.2 * s)) ** .6
    for y in range(max(lo_y, 0), min(hi_y, heat.shape[0])):
        for x in range(max(lo_x, 0), min(hi_x, heat.shape[1])):
            t = ((x - ax) * dx + (y - ay) * dy) / l2; t = min(max(t, 0.0), 1.0)
            d2 = (x - ax - t * dx) ** 2 + (y - ay - t * dy) ** 2
            g = np.exp(-d2 / (s * s))
            heat[y, x] += h * thin * (g + .05 * np.exp(-d2 / (7 * s * s)))
            if d2 < s * s * 2.2: cover[y, x] = max(cover[y, x], c * thin)


def at(age):
    """Where a drop is after 'age' seconds: up, over, down, and one low hop on the ground."""
    x, z = x0 + vx * age, .01 + vz * age - .5 * G * age * age
    land = (vz + np.sqrt(vz * vz + 2 * G * .01)) / G
    over = np.maximum(age - land, 0); vb = np.abs(vz - G * land) * .30
    z = np.where(age > land, np.maximum(vb * over - .5 * G * over * over, .004), z)
    x = np.where(age > land, x0 + vx * land + vx * .45 * np.minimum(over, 2 * vb / G), x)
    return x, z, np.maximum(age - land, 0)


sheet = Image.new('RGB', (W * 8, H * 8)); s = W * UP
for f in range(FRAMES):
    now = f * DT; heat = np.zeros((H * UP, W * UP), np.float32); cover = np.zeros_like(heat)
    age = now - born; live = (age > 0) & keep
    xb, zb, down = at(np.maximum(age, 0)); xa, za, _ = at(np.maximum(age - DT * 1.5, 0))
    temp = hot * np.exp(-np.maximum(age, 0) * cool - down * 6)
    for i in np.nonzero(live & (temp > .05))[0]:
        streak(heat, cover, (xa[i] + .5) * s, H * UP - za[i] * s - 2, (xb[i] + .5) * s, H * UP - zb[i] * s - 2, max(size[i] * s, .7), min(1.6, temp[i] ** 1.7 * 1.25), min(1.0, .4 + 30 * size[i]))
    from scipy.ndimage import gaussian_filter
    q = heat[::2, ::2] + heat[1::2, ::2] + heat[::2, 1::2] + heat[1::2, 1::2]; c = (cover[::2, ::2] + cover[1::2, ::2] + cover[::2, 1::2] + cover[1::2, 1::2]) * .25
    q *= .25; glow = gaussian_filter(np.minimum(q, 2), 14)
    q = q + gaussian_filter(np.minimum(q, 3), 3) * .5
    im = np.stack([1 - np.exp(-q * .62), np.clip(c, 0, 1), 1 - np.exp(-glow * 2)], -1)
    e = np.linspace(-1, 1, W); m = np.clip((1 - np.abs(e)) / .12, 0, 1)[None, :, None] * np.clip(np.linspace(0, 1, H) / .08, 0, 1)[:, None, None]
    sheet.paste(Image.fromarray((np.clip(im * m, 0, 1) * 255 + .5).astype(np.uint8)), ((f % 8) * W, (f // 8) * H))
sheet.save(out); print('DONE', sheet.size)
