"""The beings for the game: light meshes, baked detail, a skeleton of their own and every move they need.

  python Tools/people/game_beings.py NAME SCULPT.blend OUT_FOLDER [picture size] [--sheet]

NAME: flicker, kitewright, reefbound, palimpsest, stillheron, orrery, oldnight. The sculpts are only read. Front is -Y, left is +X.
Writes NAME.fbx, NAME_Color.jpg, NAME_Normal.jpg and NAME_Mask.png (red metal, green occlusion, alpha smoothness).
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import bpy                                                                   # noqa: E402
import numpy as np                                                           # noqa: E402
from mathutils import Matrix, Vector                                         # noqa: E402
from PIL import Image                                                        # noqa: E402

import game_kian as G                                                        # noqa: E402

FPS, HIT = 60, .42
ARM = ("Shoulder", "UpperArm", "Forearm", "Hand")
LEG = ("Thigh", "Shin", "Foot", "Toes")


def spine(*points):
    """Hips, Spine, Chest, Neck, Head through six points."""
    keys = ("Hips", "Spine", "Chest", "Neck", "Head")
    return {k: ("Root" if i == 0 else keys[i - 1], points[i], points[i + 1], False) for i, k in enumerate(keys)}


def limb(keys, parent, *points):
    return {k: (parent if i == 0 else keys[i - 1], points[i], points[i + 1], True) for i, k in enumerate(keys)}


SPECS = {
    "flicker": dict(label="Flicker", budget=14000, stride=.34, crouch=.05, quick=1.25, bones={
        **spine((0, .03, .68), (0, .055, .80), (0, .035, .96), (0, 0, 1.06), (0, -.01, 1.13), (0, -.01, 1.40)),
        **limb(ARM, "Chest", (.03, .01, 1.03), (.135, .02, 1.015), (.235, .075, .83), (.265, -.075, .665), (.275, -.13, .58)),
        **limb(LEG, "Hips", (.075, .03, .66), (.115, -.075, .42), (.110, .055, .20), (.115, -.005, .045), (.125, -.11, .02))}),
    "kitewright": dict(label="Kitewright", budget=26000, stride=.50, crouch=.04, quick=1.0, wings=True, bones={
        **spine((0, .02, 1.15), (0, .035, 1.36), (0, .02, 1.62), (0, .015, 1.80), (0, -.02, 1.95), (0, -.02, 2.30)),
        **limb(ARM, "Chest", (.04, .02, 1.79), (.222, .03, 1.72), (.315, .07, 1.42), (.335, -.10, 1.13), (.34, -.15, 1.0)),
        **limb(LEG, "Hips", (.085, .02, 1.12), (.108, -.045, .63), (.102, .040, .17), (.104, -.03, .045), (.108, -.17, .02)),
        "Wing": ("Chest", (.05, .12, 1.72), (.52, .26, 1.86), True), "WingTip": ("Wing", (.52, .26, 1.86), (1.0, .36, 2.0), True),
        "Streamer": ("Hips", (0, .16, 1.25), (0, .34, .70), False)}),
    "reefbound": dict(label="Reefbound", budget=24000, stride=.42, crouch=.05, quick=.85, heavy="_R", bones={
        **spine((0, .02, 1.05), (0, .03, 1.26), (0, .02, 1.52), (0, .01, 1.74), (0, -.02, 1.84), (0, -.04, 2.12)),
        **limb(ARM, "Chest", (.08, .03, 1.66), (.30, .04, 1.62), (.405, .06, 1.28), (.425, -.08, .98), (.43, -.12, .82)),
        **limb(LEG, "Hips", (.13, .02, .98), (.175, -.045, .54), (.18, .04, .14), (.18, -.02, .05), (.19, -.18, .03))},
        right={"UpperArm": ((-.32, .04, 1.62), (-.46, .015, 1.30)), "Forearm": ((-.46, .015, 1.30), (-.575, -.06, .98)), "Hand": ((-.575, -.06, .98), (-.585, -.09, .70))}),
    "stillheron": dict(label="Stillheron", budget=18000, stride=.60, crouch=.05, quick=.9, beak=True, bones={
        "Hips": ("Root", (0, .05, 1.42), (0, .075, 1.66), False), "Spine": ("Hips", (0, .075, 1.66), (0, .05, 1.84), False), "Chest": ("Spine", (0, .05, 1.84), (0, .03, 2.02), False),
        "Neck": ("Chest", (0, .03, 2.02), (0, .10, 2.30), False), "NeckTop": ("Neck", (0, .10, 2.30), (0, -.07, 2.52), False), "Head": ("NeckTop", (0, -.07, 2.52), (0, -.32, 2.50), False),
        **limb(ARM, "Chest", (.06, .05, 2.0), (.205, .06, 1.99), (.300, .16, 1.60), (.255, -.06, 1.27), (.24, -.13, 1.18)),
        **limb(LEG, "Hips", (.095, .04, 1.36), (.115, -.05, .74), (.106, .012, .20), (.105, .02, .05), (.105, -.12, .02))}),
    "orrery": dict(label="Orrery", budget=20000, floats=.10, quick=.9, moons=5, bones={
        **spine((0, .03, 1.18), (0, .05, 1.42), (0, .04, 1.70), (0, .035, 1.98), (0, .01, 2.08), (0, -.01, 2.36)),
        **limb(ARM, "Chest", (.10, .04, 1.96), (.30, .04, 1.94), (.50, .06, 1.66), (.545, -.17, 1.48), (.55, -.30, 1.53)),
        "Tail1": ("Hips", (0, .04, 1.20), (0, .05, .88), False), "Tail2": ("Tail1", (0, .05, .88), (0, .05, .54), False), "Tail3": ("Tail2", (0, .05, .54), (0, .05, .14), False)}),
    "oldnight": dict(label="Oldnight", budget=26000, floats=.03, quick=.7, bones={
        **spine((0, 0, 1.1), (0, 0, 1.75), (0, 0, 2.25), (0, -.01, 2.70), (0, -.02, 2.86), (0, -.04, 3.60)),
        **limb(ARM, "Chest", (.20, 0, 2.55), (.52, -.02, 2.46), (.80, -.42, 1.66), (.74, -.70, 1.40), (.70, -.80, 1.16)),
        "Tail1": ("Hips", (0, 0, 1.1), (0, .02, .72), False), "Tail2": ("Tail1", (0, .02, .72), (0, .03, .34), False), "Tail3": ("Tail2", (0, .03, .34), (0, .04, .02), False)}),
    "palimpsest": dict(label="Palimpsest", budget=26000, stride=.46, crouch=.03, quick=1.0, beast=True, bones={
        "Hips": ("Root", (0, .52, 1.10), (0, .16, 1.06), False), "Spine": ("Hips", (0, .16, 1.06), (0, -.16, 1.08), False), "Chest": ("Spine", (0, -.16, 1.08), (0, -.50, 1.22), False),
        "Neck": ("Chest", (0, -.50, 1.24), (0, -.74, 1.46), False), "Head": ("Neck", (0, -.74, 1.46), (0, -.98, 1.60), False), "Tail1": ("Hips", (0, .60, 1.12), (0, .86, .92), False), "Tail2": ("Tail1", (0, .86, .92), (0, 1.0, .50), False),
        **limb(LEG, "Hips", (.12, .46, 1.04), (.175, .33, .74), (.150, .60, .46), (.150, .50, .11), (.150, .42, .02)),
        **limb(("FThigh", "FShin", "FFoot", "FToes"), "Chest", (.13, -.36, 1.04), (.160, -.29, .70), (.145, -.38, .40), (.145, -.36, .11), (.145, -.43, .02))}),
}


# ---------------------------------------------------------------- Skeleton and skin

def bones_of(spec):
    out = {"Root": (None, Vector((0, 0, 0)), Vector((0, 0, .25)))}
    paired = {k for k, v in spec["bones"].items() if v[3]}
    for k, (parent, a, b, pair) in spec["bones"].items():
        for side in (("_L", "_R") if pair else ("",)):
            s = -1 if side == "_R" else 1
            p, q = a, b
            if side == "_R" and k in spec.get("right", {}):
                (p, q), s = spec["right"][k], 1
            out[k + side] = (parent + (side if parent in paired else ""), Vector((p[0] * s, p[1], p[2])), Vector((q[0] * s, q[1], q[2])))
    for i in range(spec.get("moons", 0)):
        out[f"Moon{i}"] = ("Chest", Vector((0, .02, 1.74)), Vector((0, .02, 1.94)))
    return out


def skeleton(label, places):
    data = bpy.data.armatures.new(label + " Rig")
    rig = bpy.data.objects.new(label + " Rig", data)
    bpy.context.collection.objects.link(rig)
    G.only(rig)
    bpy.ops.object.mode_set(mode="EDIT")
    for k, (_, a, b) in places.items():
        e = data.edit_bones.new(k)
        e.head, e.tail = a, b
    for k, (parent, _, _) in places.items():
        if parent:
            data.edit_bones[k].parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    data.bones["Root"].use_deform = False
    return rig


def distance(v, a, b):
    a, b = np.array(a), np.array(b)
    t = np.clip(((v - a) @ (b - a)) / max(1e-9, (b - a) @ (b - a)), 0, 1)
    return np.linalg.norm(v - a - t[:, None] * (b - a), axis=1)


def wear(o, rig, places, only=None, leave=(), cloak=0.):
    v = G.points(o)
    keys = [k for k in places if k != "Root" and (only(k) if only else not k.startswith(("Moon", "Wing", "Streamer")) and k not in leave)]
    d = np.stack([distance(v, places[k][1], places[k][2]) for k in keys], 1)
    for i, k in enumerate(keys):          # A left bone never pulls the right side.
        if k.endswith("_L"):
            d[:, i] += np.clip(-v[:, 0] - .015, 0, 1) * 5
        elif k.endswith("_R"):
            d[:, i] += np.clip(v[:, 0] - .015, 0, 1) * 5
        if k.startswith(("Shoulder", "Neck")):
            d[:, i] += .015
        if cloak and k.startswith(ARM):        # A sleeve goes with the arm. The cloak stays on the shoulders.
            d[:, i] += np.clip(d[:, i] - cloak, 0, 9) * 5
    w = 1 / (d + .012) ** 5
    small = np.argsort(-w, 1)[:, 4:]
    np.put_along_axis(w, small, 0, 1)
    w /= w.sum(1, keepdims=True)
    for i, k in enumerate(keys):
        who = np.nonzero(w[:, i] > .01)[0]
        if len(who):
            g = o.vertex_groups.new(name=k)
            for j in who:
                g.add((int(j),), float(w[j, i]), "REPLACE")
    bind(o, rig)


def bind(o, rig):
    o.parent = rig
    o.modifiers.new("Rig", "ARMATURE").object = rig


# ---------------------------------------------------------------- Moves

def mix(a, b, t):
    keys = set(a) | set(b)
    zero = (0., 0., 0.)
    return {k: tuple(x + (y - x) * t for x, y in zip(a.get(k, zero), b.get(k, zero))) for k in keys}


def ease(t):
    t = min(1., max(0., t))
    return t * t * (3 - 2 * t)


def keyed(*keys):
    """Snaps into the blow, eases everywhere else."""
    def at(t):
        for (a, p, _), (b, q, how) in zip(keys, keys[1:]):
            if t <= b:
                u = (t - a) / (b - a)
                return mix(p, q, u ** 2.2 if how == "snap" else 1 - (1 - u) ** 2.6 if how == "land" else ease(u))
        return keys[-1][1]
    return at


def arm(side, f=0., o=0., e=0., h=0.):
    """Degrees: forward, outward, elbow, wrist."""
    s = 1 if side == "_L" else -1
    return {"UpperArm" + side: (-f, -o * s, 0), "Forearm" + side: (-e, 0, 0), "Hand" + side: (-h, 0, 0)}


def moves(spec):
    q, big = spec["quick"], spec.get("heavy")
    floats, beast, beak, wings = spec.get("floats"), spec.get("beast"), spec.get("beak"), spec.get("wings")
    tau = 2 * math.pi

    def extras(t, turns=1, force=1.):
        """Cloth, wings, moons: what goes on moving whatever the body does. t runs 0 to 1 and joins up."""
        out = {}
        w = math.sin(t * tau * turns)
        c = math.cos(t * tau * turns)
        if wings:
            for s, side in ((1, "_L"), (-1, "_R")):
                out["Wing" + side] = (3 * c * force, (-7 * w - 2) * force * s, 6 * c * s * force)
                out["WingTip" + side] = (0, -11 * math.sin(t * tau * turns - .9) * force * s, 5 * w * s * force)
            out["Streamer"] = (10 * w * force, 0, 5 * c)
        for i, lag in enumerate((.0, .8, 1.6)):
            out[f"Tail{i + 1}"] = (5 * math.sin(t * tau * turns - lag) * force, 3 * math.cos(t * tau * turns - lag) * force, (8 if floats and spec.get("moons") else 0) * w * force)
        for i in range(spec.get("moons", 0)):
            out[f"Moon{i}"] = (0, 0, 360 * t * (1 + i % 2) * (1 if i % 3 else -1))
        return out

    ready = {**arm("_L", 14, 9, 26, 6), **arm("_R", 14, 9, 26, 6), "Spine": (5, 0, 0), "Chest": (4, 0, 0), "Head": (-6, 0, 0), "drop": (0, 0, -spec.get("crouch", 0))}
    if beast:
        ready = {"Neck": (2, 0, 0), "Head": (0, 0, 0)}
    if beak:
        ready = {**arm("_L", 4, 5, 10), **arm("_R", 4, 5, 10), "Neck": (4, 0, 0), "drop": (0, 0, -.03)}
    if floats:
        ready = {**arm("_L", 8, 6, 10), **arm("_R", 8, 6, 10)}

    def plus(*poses):
        out = {}
        for p in poses:
            for k, v in p.items():
                out[k] = tuple(a + b for a, b in zip(out.get(k, (0, 0, 0)), v))
        return out

    def idle(t):
        b = math.sin(t * tau)
        s = math.sin(t * tau - .8)
        lift = {"drop": (0, 0, (floats or 0) * b * .6 - (.008 * b if not floats else 0))}
        return plus(ready, lift, extras(t), {"Spine": (1.4 * b, 0, 1.2 * s), "Chest": (1.8 * s, 0, 0), "Head": (-2 * s, 0, 5 * math.sin(t * tau + 1.2)), "UpperArm_L": (2 * s, 0, 0), "UpperArm_R": (2.4 * math.sin(t * tau - .4), 0, 0)})

    def gait(t, run):
        out, st = dict(ready), spec.get("stride", 0) * (2. if run else 1.2)
        amp = 1.8 if run else 1.
        a = t * tau
        if floats:
            return plus(ready, extras(t, 1, 1.6 * amp), {"Spine": (9 * amp, 0, 0), "Head": (-7 * amp, 0, 0), "drop": (0, 0, floats * .5 * math.sin(a)), **{k: v for k, v in arm("_L", -14 * amp, 6, 14).items()}, **arm("_R", -14 * amp, 6, 14)})
        out = plus(ready, extras(t, 1, amp), {"drop": (0, 0, -.02 * amp + (.05 if run else .018) * math.cos(2 * a) * spec["stride"] * 2), "Hips": (0, 3 * math.sin(a), 7 * amp * math.sin(a)), "Chest": (6 * (amp - 1), 0, -11 * amp * math.sin(a)), "Spine": (5 * (amp - 1) * 2, 0, 0), "Head": (-5 * (amp - 1) * 2, 0, 4 * amp * math.sin(a))})
        feet = [("_L", 0., ""), ("_R", .5, "")]
        if beast:
            feet = [("_L", 0., ""), ("_R", .5, ""), ("_L", .30 if run else .25, "F"), ("_R", .80 if run else .75, "F")]
            out = plus(out, {"Neck": (6 * math.sin(2 * a), 0, 0), "Head": (-5 * math.sin(2 * a), 0, 0)})
        for side, off, front in feet:
            u = (t + off) % 1
            down = .28 if run else .60           # Share of the stride the foot stands.
            if u < down:
                y, z, pitch = -st * .5 + st * u / down, 0., 0 if u < down * .7 else -26 * ease((u / down - .7) / .3)
            else:
                k = (u - down) / (1 - down)
                y, z = st * .5 - st * ease(k), math.sin(k * math.pi) * (.20 if run else .10) * spec["stride"] * 2
                pitch = -26 * (1 - k) + 16 * k * (1 - k) * 4 * .5
            out["leg" + front + side] = (0, y, z)
            out["pitch" + front + side] = (pitch, 0, 0)
        if not beast:
            sw = 24 * amp * (1 if not beak else .25)
            for side, s in (("_L", 1), ("_R", -1)):
                g = .55 if big == side else 1.
                out = plus(out, {"UpperArm" + side: (sw * g * math.sin(a) * s * -1, 0, 0), "Forearm" + side: (-(10 + 14 * (amp - 1) * 2) * g, 0, 0)})
        return out

    folded = 0.                                # How far the elbow is bent in the sculpt itself: blows are told as true angles.
    if "UpperArm" in spec["bones"]:
        (_, s0, e0, _), (_, _, w0, _) = spec["bones"]["UpperArm"], spec["bones"]["Forearm"]
        pitch = lambda p, q: math.degrees(math.atan2(-(q[1] - p[1]), -(q[2] - p[2])))
        folded = pitch(e0, w0) - pitch(s0, e0)

    def to(side, f=0., o=0., e=0., h=0.):
        return arm(side, f, o, e - folded, h)

    if beast:
        rear = plus(ready, {"drop": (0, .10, -.05), "Neck": (-14, 0, 0), "Head": (34, 0, 0), "Chest": (-5, 0, 0)})
        butt = plus(ready, {"drop": (0, -.34, .02), "Neck": (26, 0, 0), "Head": (30, 0, 0), "Chest": (7, 0, 0)})
        toss = plus(ready, {"drop": (0, -.26, .05), "Neck": (-26, 0, 0), "Head": (-24, 0, 0), "Chest": (-8, 0, 0)})
        up = plus(ready, {"Hips": (-30, 0, 0), "drop": (0, .05, .04), "Neck": (-10, 0, 0), "Head": (22, 0, 0), "legF_L": (0, -.12, .52), "legF_R": (.0, -.06, .44), "pitchF_L": (-50, 0, 0), "pitchF_R": (-60, 0, 0)})
        stamp = plus(ready, {"Hips": (5, 0, 0), "drop": (0, -.30, -.07), "Neck": (24, 0, 0), "Head": (12, 0, 0), "legF_L": (0, -.30, 0), "legF_R": (0, -.26, 0)})
        side = lambda p, z: plus(p, {"Neck": (0, 0, z), "Head": (0, 0, z * .8), "Chest": (0, 0, z * .3)})
        blows = [(rear, butt, toss), (side(rear, -34), side(butt, 26), side(toss, 40)), (side(rear, 30), side(butt, -10), toss)]
        heavy = (up, stamp, plus(stamp, {"drop": (0, 0, -.03)}))
    elif beak:
        back = plus(ready, {"Neck": (-26, 0, 0), "NeckTop": (-22, 0, 0), "Head": (30, 0, 0), "Spine": (-8, 0, 0), "drop": (0, .08, -.06), **arm("_L", -20, 22, 20), **arm("_R", -20, 22, 20)})
        stab = plus(ready, {"Neck": (50, 0, 0), "NeckTop": (12, 0, 0), "Head": (-84, 0, 0), "Spine": (22, 0, 0), "Chest": (12, 0, 0), "drop": (0, -.20, -.12), **arm("_L", -46, 30, 6), **arm("_R", -46, 30, 6)})
        side = lambda p, z: plus(p, {"Spine": (0, 0, z), "Neck": (0, 0, z * .7)})
        blows = [(back, stab, stab), (side(back, -26), side(stab, 16), side(stab, 26)), (side(back, 24), side(stab, -14), side(stab, -20))]
        heavy = (plus(back, {"drop": (0, .05, .08), "Spine": (-8, 0, 0)}), plus(stab, {"drop": (0, -.18, -.16), "Spine": (10, 0, 0)}), plus(stab, {"drop": (0, -.16, -.12)}))
    else:
        def swing(side):
            s = 1 if side == "_L" else -1
            o = "_R" if side == "_L" else "_L"
            coil = plus({k: v for k, v in ready.items() if not k.startswith(("UpperArm", "Forearm"))}, {"Hips": (0, 0, 14 * s), "Spine": (-4, 0, 16 * s), "Chest": (-6, 0, 24 * s), "Head": (0, 0, -30 * s), "drop": (0, .05, -.05), **to(side, -28, 62, 88, -20), **to(o, 44, 14, 54)})
            hit = plus({k: v for k, v in ready.items() if not k.startswith(("UpperArm", "Forearm"))}, {"Hips": (0, 0, -14 * s), "Spine": (12, 0, -16 * s), "Chest": (10, 0, -26 * s), "Head": (-10, 0, 30 * s), "drop": (0, -.16, -.09), **to(side, 88, -4, 14, 16), **to(o, -26, 24, 40)})
            end = plus(hit, {"Chest": (4, 0, -16 * s), "UpperArm" + side: (6, 24 * s, -18 * s)})
            return coil, hit, end
        over = plus({k: v for k, v in ready.items() if not k.startswith(("UpperArm", "Forearm"))}, {"Spine": (-14, 0, 0), "Chest": (-14, 0, 0), "Head": (12, 0, 0), "drop": (0, .06, .02), **to("_L", 166, 14, 52), **to("_R", 166, 14, 52)})
        down = plus({k: v for k, v in ready.items() if not k.startswith(("UpperArm", "Forearm"))}, {"Spine": (26, 0, 0), "Chest": (20, 0, 0), "Head": (-26, 0, 0), "drop": (0, -.18, -.16), **to("_L", 46, 4, 10), **to("_R", 46, 4, 10)})
        first = big or "_R"
        blows = [swing(first), swing("_L" if first == "_R" else "_R"), (over, down, plus(down, {"drop": (0, 0, -.03)}))]
        heavy = (plus(over, {"drop": (0, .06, .10), "Spine": (-6, 0, 0)}), plus(down, {"drop": (0, -.14, -.12), "Spine": (8, 0, 0)}), plus(down, {"drop": (0, -.12, -.16)}))
        if floats:                             # A push of the open hands, then of everything.
            pull = plus(ready, {"Spine": (-8, 0, 0), "Head": (8, 0, 0), "drop": (0, .08, .06), **to("_L", 26, 40, 96, -30), **to("_R", 26, 40, 96, -30)})
            push = plus(ready, {"Spine": (12, 0, 0), "Chest": (8, 0, 0), "Head": (-10, 0, 0), "drop": (0, -.20, -.02), **to("_L", 74, 8, 4, 30), **to("_R", 74, 8, 4, 30)})
            blows[2] = (pull, push, push)

    def blow(set_, force=1.):
        c, h, e = set_
        path = keyed((0, ready, ""), (.24, c, ""), (.32, plus(c, {"drop": (0, .015, -.01)}), ""), (HIT, h, "snap"), (.54, e, "land"), (.70, mix(e, ready, .25), ""), (1, ready, ""))
        return lambda t: plus(path(t), extras(t, 1, 1.6 * force))
    flinch = plus(ready, {"Spine": (-16, 0, 8), "Chest": (-14, 0, 6), "Head": (18, 0, -10), "drop": (0, .16, -.05), "Neck": (-12, 0, 0)})
    fall = plus(ready, {"Spine": (38, 0, 6), "Chest": (30, 0, 8), "Head": (34, 0, 0), "drop": (0, -.05, -(places_height(spec) * (.30 if not floats else .16)))})
    gone = plus(fall, {"Hips": (24 if not beast else 0, 0 if not beast else 62, 0), "drop": (0, -.10, -(places_height(spec) * (.12 if not floats else .10)))})
    tuck = plus(ready, {"Spine": (30, 0, 0), "Chest": (22, 0, 0), "Head": (10, 0, 0), "drop": (0, 0, -.18)})
    wall = plus(ready, {"Spine": (8, 0, 0), "Chest": (6, 0, 0), "drop": (0, .04, -.07)}, {} if beast or beak else {**to("_L", 52, -8, 100), **to("_R", 52, -8, 100)})
    return {
        "Idle": (3.2 / q, idle, True), "Walk": (1.15 / q, lambda t: gait(t, False), True), "Run": (.62 / q, lambda t: gait(t, True), True),
        "Attack1": (1.05 / q, blow(blows[0]), False), "Attack2": (1.05 / q, blow(blows[1]), False), "Attack3": (1.15 / q, blow(blows[2]), False), "Heavy": (1.5 / q, blow(heavy, 1.4), False),
        "Hit": (.5, lambda t: plus(keyed((0, ready, ""), (.22, flinch, "land"), (1, ready, ""))(t), extras(t, 1, 1.8)), False),
        "Guard": (1.6, lambda t: plus(wall, extras(t), {"Chest": (1.4 * math.sin(t * tau), 0, 0)}), True),
        "Dodge": (.6, lambda t: plus(keyed((0, ready, ""), (.35, tuck, "land"), (.7, tuck, ""), (1, ready, ""))(t), extras(t, 1, 2.)), False),
        "Death": (1.9, lambda t: plus(keyed((0, ready, ""), (.14, flinch, "land"), (.55, fall, ""), (.86, gone, "snap"), (1, gone, ""))(t), extras(min(t, .86), 1, 1.5 * (1 - t))), False),
    }


def places_height(spec):
    return max(b[2] for _, _, b, _ in spec["bones"].values())


class Body:
    def __init__(self, rig, places):
        self.rig, self.places = rig, places
        self.rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
        self.order = []
        while len(self.order) < len(places):
            for k, (p, _, _) in places.items():
                if k not in self.order and (p is None or p in self.order):
                    self.order.append(k)
        self.off = 0.

    def turn(self, eul):
        x, y, z = (math.radians(a) for a in eul)
        return Matrix.Rotation(z, 4, "Z") @ Matrix.Rotation(y, 4, "Y") @ Matrix.Rotation(x, 4, "X")

    def solve(self, pose):
        D = {}
        for k in self.order:
            parent, head, _ = self.places[k]
            if parent is None:
                D[k] = Matrix.Identity(4)
                continue
            D[k] = D[parent] @ Matrix.Translation(head) @ self.turn(pose.get(k, (0, 0, 0))) @ Matrix.Translation(-head)
            if k == "Hips":
                D[k] = Matrix.Translation(Vector(pose.get("drop", (0, 0, 0)))) @ D[k]
        for front in ("", "F"):                # Legs reach for the ground wherever the hips have gone.
            for side in ("_L", "_R"):
                if front + "Thigh" + side in self.places:
                    self.reach(D, front, side, pose)
        return D

    def reach(self, D, front, side, pose):
        T, S, F, O = (front + k + side for k in LEG)
        hip, knee, ankle, ball = self.places[T][1], self.places[S][1], self.places[F][1], self.places[O][1]
        parent = D[self.places[T][0]]
        start = parent @ hip
        pitch = self.turn((pose.get("pitch" + front + side, (0, 0, 0))[0], 0, 0))
        goal_ball = ball + Vector(pose.get("leg" + front + side, (0, 0, 0)))
        goal = goal_ball + pitch.to_3x3() @ (ankle - ball)
        a, b = (knee - hip).length, (ankle - knee).length
        way = goal - start
        far = min(way.length, (a + b) * .999)
        self.off = max(self.off, way.length - far)
        way.normalize()
        # The knee bends to the side it was built to bend to.
        straight = (ankle - hip).normalized()
        bend = (knee - hip) - straight * (knee - hip).dot(straight)
        bend = straight.rotation_difference(way) @ bend
        bend = (bend - way * bend.dot(way)).normalized()
        c = max(-1., min(1., (a * a + far * far - b * b) / (2 * a * far)))
        mid = start + way * a * c + bend * a * math.sqrt(1 - c * c)
        end = start + way * far
        for k, p, q, u, v in ((T, hip, knee, start, mid), (S, knee, ankle, mid, end)):
            D[k] = Matrix.Translation(u) @ (q - p).normalized().rotation_difference((v - u).normalized()).to_matrix().to_4x4() @ Matrix.Translation(-p)
        D[F] = Matrix.Translation(end) @ pitch @ Matrix.Translation(-ankle)
        D[O] = D[F] @ Matrix.Translation(ball) @ pitch.inverted() @ Matrix.Translation(-ball)

    def key(self, D, frame):
        for k in self.order[1:]:
            parent = self.places[k][0]
            now, up = D[k] @ self.rest[k], D[parent] @ self.rest[parent]
            basis = (self.rest[parent].inverted() @ self.rest[k]).inverted() @ (up.inverted() @ now)
            b = self.rig.pose.bones[k]
            q = basis.to_quaternion()
            if b.rotation_quaternion.dot(q) < 0:
                q.negate()
            b.rotation_quaternion, b.location = q, basis.translation
            b.keyframe_insert("rotation_quaternion", frame=frame)
            if k == "Hips":
                b.keyframe_insert("location", frame=frame)


# Who leads, in seconds before the moment the blow lands: the hips turn first and the hand comes last.
LEAD = {"drop": .055, "Hips": .055, "Spine": .042, "Chest": .030, "Shoulder": .018, "UpperArm": .014, "Forearm": .006, "Hand": -.008, "Neck": .020, "NeckTop": .010, "Head": -.012}
# What hangs or balances follows on a spring: beats per second and how soon it calms down.
SPRING = {"Head": (4.6, .62), "Hand": (6.0, .55), "NeckTop": (5.0, .6), "Wing": (3.2, .42), "WingTip": (2.4, .36), "Streamer": (1.7, .3), "Tail1": (2.6, .42), "Tail2": (2.1, .36), "Tail3": (1.7, .32)}


def bare(k):
    return k[:-2] if k.endswith(("_L", "_R")) else k


def flowing(at, seconds, loop):
    """Samples a move at four times the frame rate, sets the joints off one after the other, rounds the corners of the speed
    and lets loose parts swing after the body. Returns the pose for every frame."""
    fine = FPS * 4
    n = round(seconds * FPS)
    times = np.arange(n * 4 + 1) / (n * 4)
    raw = [at(float(t % 1 if loop else t)) for t in times]
    if loop:
        raw[-1] = raw[0]
    keys = sorted({k for p in raw for k in p})
    out = {}
    for k in keys:
        x = np.array([p.get(k, (0, 0, 0)) for p in raw], float)
        if k.startswith("Moon"):               # Whole turns: nothing to round off.
            out[k] = np.stack([np.zeros(len(times)), np.zeros(len(times)), times * at(.999)[k][2] / .999], 1) if loop else x
            continue
        lead = 0 if loop or k.startswith(("leg", "pitch")) else round(LEAD.get(bare(k), 0) * fine)
        wide = 3 * round(.016 * fine) if not k.startswith(("leg", "pitch")) else 3 * round(.008 * fine)
        bell = np.exp(-.5 * (np.arange(-wide, wide + 1) / (wide / 3)) ** 2)
        if loop:
            ring = x[:-1]
            pad = np.concatenate([ring[-wide:], ring, ring[:wide + 1]])
        else:
            x = x[np.clip(np.arange(len(x)) + lead, 0, len(x) - 1)]
            pad = np.concatenate([np.repeat(x[:1], wide, 0), x, np.repeat(x[-1:], wide, 0)])
        x = np.stack([np.convolve(pad[:, c], bell / bell.sum(), "valid") for c in range(3)], 1)
        if bare(k) in SPRING:
            beat, calm = SPRING[bare(k)]
            w, dt = 2 * math.pi * beat, 1 / fine
            p, v, soft = x[0].copy(), np.zeros(3), np.empty_like(x)
            for run in range(4 if loop else 1):
                for i, goal in enumerate(x):
                    v += (w * w * (goal - p) - 2 * calm * w * v) * dt
                    p = p + v * dt
                    soft[i] = p
            if not loop:                       # Ends exactly where the next move begins.
                fade = np.clip((times - .80) / .20, 0, 1)[:, None]
                fade = fade * fade * (3 - 2 * fade)
                soft = soft + (x - soft) * fade
            x = soft
        out[k] = x
    return [{k: tuple(v[i * 4]) for k, v in out.items()} for i in range(n + 1)]


def record(rig, places, clips):
    body = Body(rig, places)
    rig.animation_data_create()
    for name, (seconds, at, loop) in clips.items():
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        for b in rig.pose.bones:
            b.rotation_quaternion = (1, 0, 0, 0)
        body.off, last, jerk = 0., None, 0.
        poses = flowing(at, seconds, loop)
        for f, p in enumerate(poses):
            D = body.solve(p)
            body.key(D, f)
        seam = max(abs(a - b) for k in poses[0] if not k.startswith("Moon") for a, b in zip(poses[0][k], poses[-1][k])) if loop else 0
        print(f"CLIP {name:8} {seconds:.2f}s {len(poses)} frames  out of reach {body.off * 1000:.0f} mm  seam {seam:.2f}", flush=True)


# ---------------------------------------------------------------- Build

def shines(o):
    for m in o.data.materials:
        if m and m.node_tree:
            for n in m.node_tree.nodes:
                if n.type == "EMISSION" or n.type == "BSDF_PRINCIPLED" and n.inputs["Emission Strength"].default_value > .01 and max(n.inputs["Emission Color"].default_value[:3]) > .01:
                    return True
    return False


def two_legs(o):
    """The heron was sculpted on one leg. In the game it walks, so the standing leg is there twice."""
    import bmesh
    b = bmesh.new()
    b.from_mesh(o.data)
    leg = lambda v, s: .02 < v.co.x * s < .19 and v.co.z < 1.30 and (s > 0 or True)
    bmesh.ops.delete(b, geom=[v for v in b.verts if leg(v, -1)], context="VERTS")
    faces = [f for f in b.faces if all(.012 < v.co.x < .20 and v.co.z < 1.36 for v in f.verts)]
    copy = bmesh.ops.duplicate(b, geom=faces + list({e for f in faces for e in f.edges}) + list({v for f in faces for v in f.verts}))["geom"]
    for v in [g for g in copy if isinstance(g, bmesh.types.BMVert)]:
        v.co.x *= -1
    bmesh.ops.reverse_faces(b, faces=[g for g in copy if isinstance(g, bmesh.types.BMFace)])
    b.to_mesh(o.data)
    b.free()


def main():
    kind, source, out = sys.argv[1], sys.argv[2], sys.argv[3]
    size = int(sys.argv[4]) if len(sys.argv) > 4 and sys.argv[4].isdigit() else 1024
    spec = SPECS[kind]
    label = spec["label"]
    os.makedirs(out, exist_ok=True)
    if "--moves" in sys.argv:                  # Only the moves again, on the body made before.
        bpy.ops.wm.open_mainfile(filepath=os.path.join(out, f"{kind}_game_v01.blend"))
        rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
        for action in list(bpy.data.actions):
            bpy.data.actions.remove(action)
        return finish(rig, bones_of(spec), spec, out, kind)
    G.OUT = out
    bpy.ops.wm.open_mainfile(filepath=source)
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)
    made = list(bpy.data.objects)
    if kind == "stillheron":
        two_legs(bpy.data.objects["Stillheron"])
    lights = [o for o in made if shines(o)]
    dark = [o for o in made if o not in lights]
    places = bones_of(spec)
    base = lambda o: o.name.split(".")[0]
    groups = {}                                # What moves by itself keeps its own bones.
    for o in dark:
        key = "Body"
        if kind == "kitewright" and base(o) in ("Sail", "Spar", "Seam"):
            key = "Wings"
        elif kind == "kitewright" and base(o) == "Streamer":
            key = "Streamers"
        elif kind == "orrery" and base(o) in ("Dead Moon", "Grit"):
            key = "Moons"
        groups.setdefault(key, []).append(o)
    total = sum(sum(len(o.data.polygons) for o in g) for g in groups.values())
    pairs, kinds = [], {}
    for key, group in groups.items():
        high, low = G.joined("High " + key, group), G.joined(f"{label} {key}", group)
        share = max(.12, sum(len(o.data.polygons) for o in group) / total) if key != "Body" else 1 - .22 * (len(groups) - 1)
        G.slim(low, int(spec["budget"] * share))
        pairs.append((low, high))
        kinds[key] = low
    G.unwrap([a for a, _ in pairs])
    for o in made:
        o.hide_render = True
    images, mat = G.bake(pairs, label, size, .008, .030)
    lin = lambda i: G.pixels(i)[..., :3]
    ao = np.clip(lin(images["AO"])[..., :1] * 1.15, 0, 1)
    G.save(label + "_Color.jpg", lin(images["DIFFUSE"]) * (.6 + .4 * ao))
    G.save(label + "_Normal.jpg", lin(images["NORMAL"]))
    rough = np.clip(lin(images["ROUGHNESS"])[..., :1], 0, 1)
    metal = {"orrery": .25, "stillheron": .15, "oldnight": .0, "flicker": .0, "palimpsest": .1}.get(kind, .1)
    mask = np.concatenate([rough * 0 + metal, ao, rough * 0, 1 - rough], -1)
    Image.fromarray((mask[::-1] * 255 + .5).astype(np.uint8), "RGBA").save(os.path.join(out, label + "_Mask.png"))
    fire = G.joined(label + " Light", lights)
    G.slim(fire, 2200)
    glow = bpy.data.materials.new(label + " Light")
    fire.data.materials.clear()
    fire.data.materials.append(glow)
    fire.data.polygons.foreach_set("material_index", np.zeros(len(fire.data.polygons), np.int32))
    mat.name = label + " Body"
    rig = skeleton(label, places)
    for key, o in kinds.items():
        if key == "Wings":
            wear(o, rig, places, lambda k: k.startswith("Wing"))
        elif key == "Streamers":
            wear(o, rig, places, lambda k: k in ("Hips", "Streamer"))
        elif key == "Moons":                   # Each stone with the orbit it is nearest to in size of circle.
            v = G.points(o)
            r = np.hypot(v[:, 0], v[:, 1] - .02)
            a = np.degrees(np.arctan2(v[:, 1], v[:, 0])) % 360
            which = ((a // 72).astype(int)) % spec["moons"]
            for i in range(spec["moons"]):
                g = o.vertex_groups.new(name=f"Moon{i}")
                g.add([int(j) for j in np.nonzero(which == i)[0]], 1., "REPLACE")
            bind(o, rig)
        else:
            wear(o, rig, places, cloak=.15 if kind == "oldnight" else 0.)
    wear(fire, rig, places, (lambda k: k.startswith("Wing") or k in ("Head", "Chest")) if kind == "kitewright" else (lambda k: k == "Head") if kind in ("flicker", "stillheron", "orrery", "oldnight") else None)
    keep = set(kinds.values()) | {fire, rig}
    for o in list(bpy.data.objects):
        if o not in keep:
            bpy.data.objects.remove(o, do_unlink=True)
    print("GAME TRIANGLES", sum(G.tris(o) for o in keep if o.type == "MESH"), flush=True)
    finish(rig, places, spec, out, kind)


def finish(rig, places, spec, out, kind):
    label = spec["label"]
    bpy.context.scene.render.fps = FPS
    clips = moves(spec)
    record(rig, places, clips)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, f"{kind}_game_v01.blend"))
    if "--sheet" in sys.argv:
        picture_sheet(rig, clips, out, kind, spec)
    rig.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(0)
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA") or o.name == "Studio":
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, label + ".fbx"), use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, bake_anim=True,
                             bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0, bake_anim_step=1,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", path_mode="STRIP", mesh_smooth_type="FACE")
    print("EXPORTED", label, flush=True)


def picture_sheet(rig, clips, out, kind, spec):
    """Small pictures of the moves, to look at before anything goes into the game."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples, sc.cycles.use_denoising = 10, False
    h = places_height(spec)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    bpy.context.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = h * 1.45
    a = math.radians(52)
    cam.location = (math.sin(a) * 9, -math.cos(a) * 9, h * .62)
    cam.rotation_euler = (math.radians(87), 0, a)
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
    sun.data.energy, sun.rotation_euler = 9, (math.radians(50), 0, math.radians(70))
    bpy.context.collection.objects.link(sun)
    w = bpy.data.worlds.new("W")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.32, .35, .42, 1)
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name.endswith("Light"):
            m = o.data.materials[0]
            m.use_nodes = True
            m.node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (1, .45, .1, 1)
            m.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 3
        elif o.type == "MESH":
            m = o.data.materials[0]
            m.use_nodes = True
            m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.09, .09, .10, 1)
            for l in list(m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].links):
                m.node_tree.links.remove(l)
    sc.render.resolution_x, sc.render.resolution_y = 170, 190
    shots = [("Idle", 0), ("Idle", .5), ("Walk", .0), ("Walk", .25), ("Walk", .5), ("Run", .1), ("Run", .35), ("Run", .6), ("Attack1", .30), ("Attack1", .42), ("Attack1", .56), ("Attack2", .30), ("Attack2", .42), ("Attack3", .30), ("Attack3", .42), ("Heavy", .30), ("Heavy", .42), ("Hit", .22), ("Guard", 0), ("Death", .55), ("Death", 1.)]
    cells = []
    for i, (name, t) in enumerate(shots):
        rig.animation_data.action = bpy.data.actions[name]
        sc.frame_set(round(clips[name][0] * FPS * t))
        sc.render.filepath = f"/tmp/cell_{kind}.png"
        bpy.ops.render.render(write_still=True)
        cells.append(np.asarray(Image.open(sc.render.filepath).convert("RGB")))
    rows = [np.concatenate(cells[i:i + 7], 1) for i in range(0, 21, 7)]
    Image.fromarray(np.concatenate(rows, 0)).save(os.path.join(out, kind + "_moves.png"))


if __name__ == "__main__":
    main()
    sys.stdout.flush()
    os._exit(0)
