"""look.py SHEET.png OUT.png [every]: some frames of a sheet in the colours of the game."""
import sys, numpy as np
from PIL import Image
a = np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(np.float32) / 255; e = int(sys.argv[3]) if len(sys.argv) > 3 else 5
W, H = a.shape[1] // 8, a.shape[0] // 8; pick = range(0, 64, e); res = []
deep, bright, hot = [np.array(c, np.float32) for c in ((.16, .02, .004), (1.0, .34, .05), (1.0, .86, .52))]
s = lambda lo, hi, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - lo) / (hi - lo), 0, 1))
for i in pick:
    f = a[(i // 8) * H:(i // 8 + 1) * H, (i % 8) * W:(i % 8 + 1) * W]; r, g, b = f[..., :1], f[..., 1:2], f[..., 2:]
    c = deep + (bright - deep) * s(.02, .5, r); c = c + (hot - c) * s(.55, 1, r)
    bg = np.array((.03, .035, .05), np.float32); soot = np.array((.012, .010, .010)) + b * np.array((.32, .10, .025))
    res.append(1 - np.exp(-(bg * (1 - g) + soot * g + c * r * 1.7) * 1.5))
im = np.concatenate(res, 1); Image.fromarray((np.clip(im, 0, 1) ** (1 / 2.0) * 255).astype(np.uint8)).save(sys.argv[2]); print(im.shape)
