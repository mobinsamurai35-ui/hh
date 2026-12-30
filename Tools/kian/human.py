"""The public-domain (CC0) MakeHuman base body: shape it, rig it. Only its data files are read, none of its code is run."""
import json, os
import numpy as np

DATA = os.environ.get("HUMAN_BASE", os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "human_base"))


def turn(p):                       # Their Y-up decimetres to our Z-up metres, front towards -Y.
    p = np.asarray(p, float)
    return np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1) * .1


def load():
    v, vt, groups, name = [], [], {}, None
    for line in open(f"{DATA}/3dobjs/base.obj"):
        c = line.split()
        if not c: continue
        if c[0] == "v": v.append([float(x) for x in c[1:4]])
        elif c[0] == "vt": vt.append([float(x) for x in c[1:3]])
        elif c[0] == "g": name = c[1]
        elif c[0] == "f": groups.setdefault(name, []).append([tuple(int(i or 0) - 1 for i in q.split("/")[:2]) for q in c[1:]])
    return np.array(v), np.array(vt), groups


def target(v, path, weight):
    if weight == 0: return
    for line in open(f"{DATA}/targets/{path}.target"):
        c = line.split()
        if len(c) == 4 and c[0][0] != "#": v[int(c[0])] += weight * np.array([float(x) for x in c[1:]])


def shape(v, recipe):
    for path, weight in recipe.items():
        if "@" in path:            # Both sides of the face.
            for s in "lr": target(v, path.replace("@", s), weight)
        else: target(v, path, weight)
    return v


def rig():
    r = json.load(open(f"{DATA}/rigs/default.mhskel"))
    w = json.load(open(f"{DATA}/rigs/default_weights.mhw"))["weights"]
    return r["bones"], r["joints"], w


def joint(v, joints, name): return v[joints[name]].mean(0)
