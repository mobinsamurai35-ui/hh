"""A shaded relief map of the country.  python map.py FOLDER OUT.jpg"""
import sys
import numpy as np
from PIL import Image
d, out = sys.argv[1:3]
h = np.fromfile(f"{d}/height.raw", "<u2").reshape(2049, 2049)[:2048, :2048] / 40. - 60
up = lambda a: a.repeat(2, 0).repeat(2, 1)
m = np.fromfile(f"{d}/mask.raw", "u1").reshape(1024, 1024, 4) / 255.
w = up(np.fromfile(f"{d}/water.raw", "<u2").reshape(1024, 1024) / 40. - 60)
gy, gx = np.gradient(h, 3.0)
n = np.stack([-gx, -gy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
sun = np.array([-.55, .55, .62]); light = np.clip((n * sun).sum(-1), 0, 1)
steep = np.sqrt(gx ** 2 + gy ** 2)
sm = lambda a, b, v: np.clip((v - a) / (b - a), 0, 1) ** 2 * (3 - 2 * np.clip((v - a) / (b - a), 0, 1))
c = np.zeros(h.shape + (3,)) + [.36, .40, .22]
def lay(k, colour): c[:] = c * (1 - k[..., None]) + np.array(colour) * k[..., None]
lay(up(m[..., 1]) * .75, (.52, .50, .24)); lay(up(m[..., 2]), (.58, .33, .20)); lay(up(m[..., 0]) * .9, (.13, .23, .13))
lay(sm(.55, 1.0, steep), (.38, .35, .33)); lay(sm(330, 520, h + 60 * (n[..., 2] - .7)) * (1 - sm(.9, 1.6, steep)), (.93, .94, .97)); lay(sm(-9, -11.5, h) * (h > -13), (.80, .72, .53))
c *= (.35 + 1.0 * light)[..., None]
wet = (w > -59) & (h < w); deep = np.clip((w - h) / 24, 0, 1)
c[wet] = (np.array([.16, .42, .46]) * (1 - deep[wet][:, None]) + np.array([.04, .13, .22]) * deep[wet][:, None])
lay(sm(.3, .8, up(m[..., 3])) * ~wet, (.86, .80, .66))
Image.fromarray((np.clip(c, 0, 1) ** .85 * 255).astype("u1")[::-1]).save(out, quality=90)
