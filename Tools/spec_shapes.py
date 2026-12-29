"""Shapes used by the *_parts.json files. Metres, X = width, Y = depth (front is -Y), Z = up, ground = 0.

  box       size [x, y, z], at = centre, optional rot [x, y, z] in degrees
  cylinder  size [diameter, length], axis "x" | "y" | "z", at = centre
  limb      from, to, r [start, end]: a tapered capsule for arms, legs, horns
  ball      size [x, y, z] radii, at = centre
  ring      size [ring radius, tube radius], axis, at = centre, optional squash [x, y, z]
"mirror": true adds a copy on the other side of X = 0, named with _R in place of _L (or added at the end).
"""
import json
import math


def rotation(degrees):
    x, y, z = (math.radians(d) for d in degrees)
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    return [[cy * cz, sx * sy * cz - cx * sz, cx * sy * cz + sx * sz],
            [cy * sz, sx * sy * sz + cx * cz, cx * sy * sz - sx * cz],
            [-sy, sx * cy, cx * cy]]


def _apply(m, v):
    return [sum(m[i][k] * v[k] for k in range(3)) for i in range(3)]


def _undo(m, v):
    return [sum(m[k][i] * v[k] for k in range(3)) for i in range(3)]


def twin(name):
    return name[:-2] + "_R" if name.endswith("_L") else name + "_R"


def load(path):
    spec = json.load(open(path, encoding="utf-8"))
    mirrored = {p["name"] for p in spec["parts"] if p.get("mirror")}
    parts = []
    for part in spec["parts"]:
        parts.append(part)
        if part.get("mirror"):
            copy = json.loads(json.dumps(part))
            copy["name"] = twin(part["name"])
            for key in ("at", "from", "to"):
                if key in copy:
                    copy[key][0] = -copy[key][0]
            if "rot" in copy:
                copy["rot"] = [copy["rot"][0], -copy["rot"][1], -copy["rot"][2]]
            if copy.get("on") in mirrored:
                copy["on"] = twin(copy["on"])
            parts.append(copy)
    spec["parts"] = parts
    return spec


AXES = {"x": 0, "y": 1, "z": 2}


def distance(part, point):
    """Signed distance in metres. Negative is inside. Balls and squashed rings are close estimates."""
    shape = part["shape"]
    if shape == "limb":
        a, b = part["from"], part["to"]
        ab = [b[i] - a[i] for i in range(3)]
        ap = [point[i] - a[i] for i in range(3)]
        t = max(0.0, min(1.0, sum(ab[i] * ap[i] for i in range(3)) / max(1e-9, sum(c * c for c in ab))))
        return math.dist(point, [a[i] + ab[i] * t for i in range(3)]) - (part["r"][0] * (1 - t) + part["r"][1] * t)
    p = _undo(rotation(part.get("rot", [0, 0, 0])), [point[i] - part["at"][i] for i in range(3)])
    size = part["size"]
    if shape == "box":
        q = [abs(p[i]) - size[i] / 2 for i in range(3)]
        return math.hypot(*(max(c, 0.0) for c in q)) + min(max(q), 0.0)
    if shape == "ball":
        k = math.hypot(*(p[i] / size[i] for i in range(3)))
        return (k - 1.0) * min(size)
    axis = AXES[part.get("axis", "z")]
    flat = [p[i] for i in range(3) if i != axis]
    if shape == "cylinder":
        d = [math.hypot(*flat) - size[0] / 2, abs(p[axis]) - size[1] / 2]
        return math.hypot(max(d[0], 0.0), max(d[1], 0.0)) + min(max(d), 0.0)
    squash = part.get("squash", [1, 1, 1])
    p = [p[i] / squash[i] for i in range(3)]
    flat = [p[i] for i in range(3) if i != axis]
    return (math.hypot(math.hypot(*flat) - size[0], p[axis]) - size[1]) * min(squash)


def surface(part, n=14):
    """Points on the surface, dense enough to find where two parts touch."""
    shape = part["shape"]
    out = []
    if shape == "limb":
        a, b = part["from"], part["to"]
        for k in range(n + 1):
            t = k / n
            c = [a[i] + (b[i] - a[i]) * t for i in range(3)]
            r = part["r"][0] * (1 - t) + part["r"][1] * t
            out.append(c)
            out += [[c[i] + r * d[i] for i in range(3)] for d in _sphere(6)]
        return out
    size = part["size"]
    if shape == "box":
        steps = [-1 + 2 * i / n for i in range(n + 1)]
        local = [[u, v, s] for u in steps for v in steps for s in (-1, 1)]
        local = [q for a, b, s in local for q in ([a, b, s], [a, s, b], [s, a, b])]
        local = [[q[i] * size[i] / 2 for i in range(3)] for q in local]
    elif shape == "ball":
        local = [[d[i] * size[i] for i in range(3)] for d in _sphere(n)]
    else:
        axis = AXES[part.get("axis", "z")]
        others = [i for i in range(3) if i != axis]
        local = []
        squash = part.get("squash", [1, 1, 1])
        for k in range(n * 4):
            angle = k * 2 * math.pi / (n * 4)
            ring = (math.cos(angle), math.sin(angle))
            if shape == "cylinder":
                spots = [(size[0] / 2 * f, s * size[1] / 2) for f in (0.0, 0.5, 1.0) for s in (-1, -0.5, 0, 0.5, 1)]
            else:
                spots = [(size[0] + size[1] * math.cos(j), size[1] * math.sin(j)) for j in [i * math.pi / 4 for i in range(8)]]
            for radius, along in spots:
                q = [0.0, 0.0, 0.0]
                q[others[0]], q[others[1]], q[axis] = ring[0] * radius, ring[1] * radius, along
                local.append([q[i] * squash[i] for i in range(3)] if shape == "ring" else q)
    m = rotation(part.get("rot", [0, 0, 0]))
    return [[r[i] + part["at"][i] for i in range(3)] for r in (_apply(m, q) for q in local)]


def _sphere(n):
    points = [[0, 0, 1], [0, 0, -1]]
    for i in range(1, n):
        lat = math.pi * i / n
        points += [[math.sin(lat) * math.cos(a), math.sin(lat) * math.sin(a), math.cos(lat)]
                   for a in (k * math.pi / n for k in range(2 * n))]
    return points


def bounds(part):
    points = surface(part)
    return [min(p[i] for p in points) for i in range(3)], [max(p[i] for p in points) for i in range(3)]


def gap(a, b):
    """Metres of air between two parts. Zero or less means they touch or overlap."""
    return min(min(distance(b, p) for p in surface(a)), min(distance(a, p) for p in surface(b)))
