"""One skeleton for every human-sized body in the game, and the skin weights that go with it.

The weights come from the CC0 base body, so a coat bends where the arm inside it bends.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE), os.path.join(os.path.dirname(HERE), "kian")]
import bpy                                                                   # noqa: E402
import numpy as np                                                           # noqa: E402
from scipy.spatial import cKDTree                                            # noqa: E402

import human as H                                                            # noqa: E402

# Our bone: (parent, the base body's bones whose flesh it carries, joint it starts at, joint it ends at)
PLAN = {
    "Hips": ("Root", ("root", "pelvis"), "spine05:head", "spine04:head"),
    "Spine": ("Hips", ("spine05", "spine04"), "spine04:head", "spine02:head"),
    "Chest": ("Spine", ("spine03", "spine02", "spine01", "breast"), "spine02:head", "neck01:head"),
    "Neck": ("Chest", ("neck01", "neck02", "neck03"), "neck01:head", "head:head"),
    "Head": ("Neck", (), "head:head", "head:tail"),
    "Shoulder": ("Chest", ("clavicle", "shoulder01"), "clavicle:head", "upperarm01:head"),
    "UpperArm": ("Shoulder", ("upperarm01", "upperarm02"), "upperarm01:head", "lowerarm01:head"),
    "Forearm": ("UpperArm", ("lowerarm01", "lowerarm02"), "lowerarm01:head", "wrist:head"),
    "Hand": ("Forearm", ("wrist", "metacarpal"), "wrist:head", "finger3-1:head"),
    "Fingers": ("Hand", ("finger2-1", "finger3-1", "finger4-1", "finger5-1"), "finger3-1:head", "finger3-2:head"),
    "Tips": ("Fingers", ("finger2-", "finger3-", "finger4-", "finger5-"), "finger3-2:head", "finger3-3:tail"),
    "Thumb": ("Hand", ("finger1",), "finger1-1:head", "finger1-3:tail"),
    "Thigh": ("Hips", ("upperleg",), "upperleg01:head", "lowerleg01:head"),
    "Shin": ("Thigh", ("lowerleg",), "lowerleg01:head", "foot:head"),
    "Foot": ("Shin", ("foot",), "foot:head", "toe3-1:head"),
    "Toes": ("Foot", ("toe",), "toe3-1:head", "toe3-3:tail"),
}
PAIRED = tuple(n for n in PLAN if n not in ("Hips", "Spine", "Chest", "Neck", "Head"))
SKIRT = {"F": 24, "S": 88, "B": 150}      # Coat panels: degrees from the front, on each side.


def owner(name):
    """Which of our bones carries a bone of the base body."""
    base, side = (name[:-2], "_" + name[-1]) if name[-2:] in (".L", ".R") else (name, "")
    for ours, (_, prefixes, _, _) in PLAN.items():
        if base.startswith(prefixes) if prefixes else False:
            return ours + (side if ours in PAIRED else "")
    return "Head"


def joints(p):
    bones, places, _ = H.rig()

    def at(spec, side):
        name, end = spec.split(":")
        name = name + side if name + side in bones else name
        return H.joint(p, places, bones[name][end])
    out = {"Root": (np.zeros(3), np.array([0, 0, .25]))}
    for ours, (_, _, head, tail) in PLAN.items():
        for side in ((".L", ".R") if ours in PAIRED else ("",)):
            out[ours + side.replace(".", "_")] = (at(head, side), at(tail, side))
    return out


def skeleton(name, p, skirt=None):
    """skirt: (height of the belt, height of the hem, points of the coat) for bodies in long coats."""
    places = joints(p)
    data = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(rig)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for key, (head, tail) in places.items():
        b = data.edit_bones.new(key)
        b.head, b.tail = head, tail
    for ours, (parent, *_) in PLAN.items():
        for side in (("_L", "_R") if ours in PAIRED else ("",)):
            data.edit_bones[ours + side].parent = data.edit_bones[parent + (side if parent in PAIRED else "")]
    if skirt:
        top, hem, cloth = skirt
        spin = np.degrees(np.arctan2(cloth[:, 0], -(cloth[:, 1] + .02)))
        for key, angle in SKIRT.items():
            for side, s in (("_L", 1), ("_R", -1)):
                a = np.radians(angle)
                way = np.array([np.sin(a) * s, -np.cos(a), 0])
                points = []
                for t in (.02, .5, .97):      # On the cloth itself, so what holds the bone off the leg holds the cloth off it too.
                    z = top + (hem - top) * t
                    near = cloth[(np.abs(cloth[:, 2] - z) < .035) & (np.abs(spin - angle * s) < 16) & (np.abs(cloth[:, 0]) < .34)]
                    r = np.linalg.norm(near[:, :2] - [0, -.02], axis=1).mean()
                    points.append(way * r + np.array([0, -.02, z]))
                first = data.edit_bones.new("Skirt" + key + "1" + side)
                first.head, first.tail, first.parent = points[0], points[1], data.edit_bones["Hips"]
                second = data.edit_bones.new("Skirt" + key + "2" + side)
                second.head, second.tail, second.parent = points[1], points[2], first
    bpy.ops.object.mode_set(mode="OBJECT")
    data.bones["Root"].use_deform = False
    return rig


def body_weights(p):
    """One row of weights per vertex of the base body, in the order of names()."""
    _, _, w = H.rig()
    order = names()
    out = np.zeros((len(p), len(order)))
    for bone, rows in w.items():
        a = np.array(rows, float)
        if len(a):
            out[a[:, 0].astype(int), order.index(owner(bone))] += a[:, 1]
    total = out.sum(1, keepdims=True)
    return np.divide(out, total, out=np.zeros_like(out), where=total > .01)


def names():
    return [n + s for n in PLAN for s in (("_L", "_R") if n in PAIRED else ("",))]


class Skin:
    def __init__(self, p, use, skirt=None):
        self.w, self.use, self.skirt = body_weights(p), np.array(sorted(use)), skirt
        self.use = self.use[self.w[self.use].sum(1) > .5]
        self.tree = cKDTree(p[self.use])

    def at(self, v, soft=8):
        """Weights for any points near the body: a blend of the nearest places on it."""
        d, i = self.tree.query(v, soft)
        k = 1 / (d + .002) ** 2
        k /= k.sum(1, keepdims=True)
        return (self.w[self.use[i]] * k[..., None]).sum(1)

    def wear(self, o, rig, bone=None, loose=False):
        """bone: hard parts follow one bone. loose: cloth below the belt follows the coat panels."""
        v = np.empty(len(o.data.vertices) * 3)
        o.data.vertices.foreach_get("co", v)
        v = v.reshape(-1, 3)
        order = names()
        if bone:
            w = np.zeros((len(v), len(order)))
            w[:, order.index(bone)] = 1
        else:
            w = self.at(v)
        if loose and not bone:
            # In the rest pose the hands hang beside the hem. Cloth that is not sleeve must not follow them.
            near = np.full(len(v), 9.)
            for side in ("_L", "_R"):
                for part in ("UpperArm", "Forearm", "Hand"):
                    b = rig.data.bones[part + side]
                    a, c = np.array(b.head_local), np.array(b.tail_local)
                    t = np.clip(((v - a) @ (c - a)) / max(1e-9, (c - a) @ (c - a)), 0, 1)
                    near = np.minimum(near, np.linalg.norm(v - a - t[:, None] * (c - a), axis=1))
            body = np.clip((near - .062) / .020, 0, 1) * (v[:, 2] < rig.data.bones["Chest"].head_local.z)
            for i, name in enumerate(order):
                if name.startswith(("UpperArm", "Forearm", "Hand", "Fingers", "Tips", "Thumb")):
                    w[:, i] *= 1 - body
            w[:, order.index("Hips")] += np.maximum(0, 1 - w.sum(1)) * body
        extra = {}
        if loose and self.skirt:
            top, hem, _ = self.skirt
            t = np.clip((top - v[:, 2]) / (top - hem), 0, 1)
            free = np.clip(t / .10, 0, 1) * (np.abs(v[:, 0]) < .34)
            free = np.where(v[:, 2] < top, free, 0)
            a = np.degrees(np.arctan2(np.abs(v[:, 0]), -(v[:, 1] + .02)))
            keys, angles = list(SKIRT), np.array(list(SKIRT.values()), float)
            share = np.stack([np.interp(a, angles, np.eye(3)[k]) for k in range(3)], 1)
            left = np.clip(v[:, 0] / .05 * .5 + .5, 0, 1)
            left = np.where(a > 100, left, (v[:, 0] > 0) * 1.0)      # The coat is split in front, whole at the back.
            low = np.clip((t - .32) / .36, 0, 1)
            low = low * low * (3 - 2 * low)
            w = w * (1 - free)[:, None]
            w[:, order.index("Hips")] += 0
            for k, key in enumerate(keys):
                for side, part in (("_L", left), ("_R", 1 - left)):
                    extra["Skirt" + key + "1" + side] = free * share[:, k] * part * (1 - low)
                    extra["Skirt" + key + "2" + side] = free * share[:, k] * part * low
        every = order + list(extra)
        full = np.column_stack([w] + [extra[k] for k in extra]) if extra else w
        small = np.argsort(-full, 1)[:, 4:]
        np.put_along_axis(full, small, 0, 1)
        full /= np.maximum(full.sum(1, keepdims=True), 1e-9)
        o.vertex_groups.clear()
        for i, key in enumerate(every):
            who = np.nonzero(full[:, i] > .004)[0]
            if len(who):
                g = o.vertex_groups.new(name=key)
                for j in who:
                    g.add((int(j),), float(full[j, i]), "REPLACE")
        o.parent = rig
        for m in [m for m in o.modifiers if m.type == "ARMATURE"]:
            o.modifiers.remove(m)
        o.modifiers.new("Rig", "ARMATURE").object = rig
        return full
