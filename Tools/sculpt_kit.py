"""Smooth sculpting in code. Volumes melt into each other like clay, then become one dense, even surface.

A Clay holds a distance field on a grid. add() and cut() blend with a soft radius "k", so there are never hard joins.
Lathe and tube make crisp turned metal. Metres, front is -Y, Z is up.
"""
import math

import numpy as np
from scipy.spatial import cKDTree
from skimage import measure


def ball(center, radii, tilt=None):
    c, r = np.array(center, float), np.array(radii, float)
    m = np.eye(3) if tilt is None else euler(tilt)

    def f(p):
        q = (p - c) @ m
        k0 = np.linalg.norm(q / r, axis=-1)
        k1 = np.linalg.norm(q / (r * r), axis=-1)
        return k0 * (k0 - 1.0) / np.maximum(k1, 1e-9)
    return f, c - r.max(), c + r.max()


def limb(a, b, ra, rb):
    a, b = np.array(a, float), np.array(b, float)
    ab = b - a
    n = ab @ ab

    def f(p):
        t = np.clip(((p - a) @ ab) / n, 0, 1)
        return np.linalg.norm(p - a - t[..., None] * ab, axis=-1) - (ra + (rb - ra) * t)
    r = max(ra, rb)
    return f, np.minimum(a, b) - r, np.maximum(a, b) + r


def euler(deg):
    x, y, z = np.radians(deg)
    rx = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]])
    ry = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]])
    rz = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]])
    return rz @ ry @ rx


class Clay:
    def __init__(self, low, high, voxel):
        self.low, self.voxel = np.array(low, float), voxel
        self.shape = np.ceil((np.array(high) - self.low) / voxel).astype(int) + 1
        self.field = np.full(self.shape, 0.25, np.float32)

    def _block(self, low, high, pad):
        i = np.clip(np.floor((low - pad - self.low) / self.voxel).astype(int), 0, self.shape - 1)
        j = np.clip(np.ceil((high + pad - self.low) / self.voxel).astype(int) + 1, 1, self.shape)
        axes = [self.low[d] + self.voxel * np.arange(i[d], j[d]) for d in range(3)]
        grid = np.stack(np.meshgrid(*axes, indexing="ij"), -1).astype(np.float32)
        return tuple(slice(i[d], j[d]) for d in range(3)), grid

    def add(self, shape, k=0.05):
        f, low, high = shape
        where, grid = self._block(low, high, k + 0.03)
        old, new = self.field[where], f(grid).astype(np.float32)
        h = np.clip(0.5 + 0.5 * (old - new) / k, 0, 1)
        self.field[where] = old * (1 - h) + new * h - k * h * (1 - h)

    def cut(self, shape, k=0.02):
        f, low, high = shape
        where, grid = self._block(low, high, k + 0.03)
        old, new = self.field[where], -f(grid).astype(np.float32)
        h = np.clip(0.5 - 0.5 * (old - new) / k, 0, 1)
        self.field[where] = old * (1 - h) + new * h + k * h * (1 - h)

    def both(self, shape_of, k=0.05, cut=False):
        for side in (1, -1):
            (self.cut if cut else self.add)(shape_of(side), k)

    def mesh(self):
        v, t, n, _ = measure.marching_cubes(self.field, 0.0, spacing=(self.voxel,) * 3)
        v = v + self.low
        t = t[:, ::-1] if np.einsum("ij,ij->i", np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), v[t].mean(1) - v.mean(0)).sum() < 0 else t
        return v, t


def normals(v, t):
    face = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    out = np.zeros_like(v)
    for i in range(3):
        for d in range(3):
            out[:, d] += np.bincount(t[:, i], face[:, d], len(v))
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)


def relax(v, t, rounds=3, amount=0.5):
    """Evens out the grid's sliver triangles, which otherwise show up as pinholes."""
    edges = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
    edges = np.concatenate([edges, edges[:, ::-1]])
    count = np.bincount(edges[:, 0], minlength=len(v))[:, None]
    for step in range(rounds * 2):   # Taubin: shrink, then grow back, so volume is kept.
        mean = np.stack([np.bincount(edges[:, 0], v[edges[:, 1], d], len(v)) for d in range(3)], 1) / np.maximum(count, 1)
        v = v + (mean - v) * (amount if step % 2 == 0 else -amount * 1.04)
    return v


def noise(p, scale, seed=0):
    """Smooth value noise, about -1 to 1."""
    q = p / scale
    i = np.floor(q).astype(np.int64)
    f = q - i
    f = f * f * f * (f * (f * 6 - 15) + 10)
    total = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                h = (i[:, 0] + dx) * 374761393 + (i[:, 1] + dy) * 668265263 + (i[:, 2] + dz) * 2147483647 + seed * 97
                h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
                value = ((h ^ (h >> 16)) & 0xFFFF) / 32767.5 - 1
                total = total + value * np.where(dx, f[:, 0], 1 - f[:, 0]) * np.where(dy, f[:, 1], 1 - f[:, 1]) * np.where(dz, f[:, 2], 1 - f[:, 2])
    return total


def fbm(p, scale, octaves=4, seed=0):
    return sum(noise(p, scale / 2 ** o, seed + o) / 2 ** o for o in range(octaves)) / 1.8


def cracks(p, cell, seed=0, stretch=(1, 1, 1)):
    """0 on open skin, 1 along the seams between cells. Warped, so the lines wander like dried clay."""
    s = np.array(stretch)
    warp = np.stack([noise(p, cell * 0.8, seed + d) for d in range(3)], 1) * cell * 0.22
    q = (p + warp) / (cell * s)
    low, high = np.floor(q.min(0)).astype(int) - 1, np.ceil(q.max(0)).astype(int) + 1
    r = np.random.default_rng(seed)
    grid = np.stack(np.meshgrid(*[np.arange(low[d], high[d]) for d in range(3)], indexing="ij"), -1).reshape(-1, 3)
    d, _ = cKDTree(grid + r.random(grid.shape)).query(q, k=2, workers=-1)
    return np.clip(1 - (d[:, 1] - d[:, 0]) / 0.16, 0, 1)


def lathe(profile, segments=128, smooth=6):
    """Turned metal: (radius, height) pairs, spun around Z. Returns verts and quads."""
    pts = np.array(profile, float)
    dense = [pts[0]]
    for i in range(len(pts) - 1):   # Catmull-Rom between the points keeps the silhouette flowing.
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for s in range(1, smooth + 1):
            t = s / smooth
            dense.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    dense = np.array(dense)
    dense[:, 0] = np.maximum(dense[:, 0], 0.0004)
    a = np.arange(segments) * 2 * math.pi / segments
    v = np.stack([dense[:, 0, None] * np.cos(a), dense[:, 0, None] * np.sin(a), np.repeat(dense[:, 1, None], segments, 1)], -1).reshape(-1, 3)
    rows = len(dense)
    q = [(r * segments + s, r * segments + (s + 1) % segments, (r + 1) * segments + (s + 1) % segments, (r + 1) * segments + s)
         for r in range(rows - 1) for s in range(segments)]
    return v, q


def tube(path, section, closed=True, up=(0, 0, 1)):
    """Sweeps a closed 2D section (outward, up) along a path."""
    path, section, up = np.array(path, float), np.array(section, float), np.array(up, float)
    n, m = len(path), len(section)
    ahead = np.roll(path, -1, 0) - np.roll(path, 1, 0)
    if not closed:
        ahead[0], ahead[-1] = path[1] - path[0], path[-1] - path[-2]
    ahead /= np.linalg.norm(ahead, axis=1, keepdims=True)
    side = np.cross(ahead, up)
    side /= np.maximum(np.linalg.norm(side, axis=1, keepdims=True), 1e-9)
    top = np.cross(side, ahead)
    v = (path[:, None] + side[:, None] * section[None, :, 0, None] + top[:, None] * section[None, :, 1, None]).reshape(-1, 3)
    q = [(i * m + j, i * m + (j + 1) % m, ((i + 1) % n) * m + (j + 1) % m, ((i + 1) % n) * m + j)
         for i in range(n if closed else n - 1) for j in range(m)]
    return v, q


def rounded(width, height, radius, steps=5):
    """Section of a flat bar with soft edges."""
    out = []
    for cx, cy, start in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for s in range(steps + 1):
            a = math.radians(start + 90 * s / steps)
            out.append((cx * (width / 2 - radius) + radius * math.cos(a), cy * (height / 2 - radius) + radius * math.sin(a)))
    return out
