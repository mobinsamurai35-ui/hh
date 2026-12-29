"""Eleven clips for Tollwarden, written as weight: hips lead, chest follows, hands arrive last.

  python Tools/animate_tollwarden.py GAME.blend OUT_FOLDER [--sheet] [--film]

Feet are solved to the floor, so they stay put while they carry him. The input file is only read.
Character space: +X is his left, -Y is forward, Z is up. Pitch + leans forward, yaw + turns left, roll + leans left.
Attack clips: the coil peaks at 0.30, the blow lands at 0.42 (CombatMotion's hit moment), the body settles from 0.54.
"""
import math
import os
import pathlib
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from scipy.interpolate import PchipInterpolator

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))

FPS = 60
WALK_SPEED, WALK_TIME, WALK_DOWN = 1.35, 1.2, .62     # m/s, seconds per cycle, share of the cycle on the floor
RUN_SPEED, RUN_TIME, RUN_DOWN = 3.9, .80, .37
BALL, HEEL, ANKLE = Vector((.385, -.24, .02)), Vector((.37, .15, .02)), Vector((.37, .05, .17))

READY = dict(px=0, py=.02, pz=-.075, pp=5, pw=-6, pr=0, sp=6, sw=2, sr=0, cp=9, cw=3, cr=0, hp=-13, hw=2, hr=0,
             lfx=.05, lfy=-.13, lfz=0, lfp=0, lfw=8, rfx=.05, rfy=.13, rfz=0, rfp=0, rfw=14,
             lx=1.03, ly=-.34, lz=1.20, le=.55, lc=22, lt=0, rx=1.03, ry=-.30, rz=1.17, re=.55, rc=22, rt=0, world=0)
# l/r + x,y,z: wrist, in the chest's own space unless world = 1. e: how far the elbow points out. c: finger curl. t: wrist bend.
LAG = dict(p=.030, s=.016, c=0, h=-.030, l=0, r=0, w=0)   # Hips move first, the head last.


def pose(**changes):
    return {**READY, **changes}


def between(a, b, s):
    return {k: a[k] + (b[k] - a[k]) * s for k in a}


def swap(p):
    """The same pose on the other side."""
    q = dict(p)
    for k in p:
        if k[0] in "lr" and len(k) > 1:
            q[k] = p[("r" if k[0] == "l" else "l") + k[1:]]
    for k in ("px", "pw", "pr", "sw", "sr", "cw", "cr", "hw", "hr"):
        q[k] = -p[k]
    return q


def keyed(seconds, *keys):
    """Smooth through every key without overshooting any of them."""
    times = [k[0] for k in keys]
    curves = {name: PchipInterpolator(times, [k[1][name] for k in keys]) for name in READY}

    def at(t):
        return {name: float(c(min(max(t + (LAG[name[0]] if name != "world" else 0), 0), 1))) for name, c in curves.items()}
    return seconds, at, False


# ---------------------------------------------------------------- Loops

def wave(t, turns=1, shift=0.0):
    return math.sin(2 * math.pi * (t * turns + shift))


def idle(t):
    """Four seconds: two slow breaths, one shift of all that weight from foot to foot."""
    breath, sway = wave(t, 2), wave(t, 1)
    return pose(px=.035 * sway, pz=-.075 - .008 * breath, pr=1.6 * sway, sr=-1.2 * sway, cr=-1.6 * sway, sp=6 - .8 * breath, cp=9 - 2.0 * breath,
                hp=-13 + 1.4 * wave(t, 2, -.08), hw=2 + 5 * wave(t, 1, -.18), hr=-1.5 * sway,
                lz=1.20 + .022 * wave(t, 2, -.07), rz=1.17 + .022 * wave(t, 2, -.09), ly=-.34 + .02 * sway, ry=-.30 - .02 * sway, lx=1.03 + .012 * breath, rx=1.03 + .012 * breath,
                lc=22 + 7 * wave(t, 1, .2), rc=22 + 7 * wave(t, 1, .55))


def step(phase, down, length, lift, strike, push):
    """One foot through a cycle: heel lands, sole rolls flat, heel peels, leg swings through."""
    phase %= 1
    if phase < down:
        s = phase / down
        y = -length / 2 + length * s
        pitch = -strike * max(0, 1 - s / .16) ** 1.5 + push * max(0, (s - .58) / .42) ** 1.7
        return y, 0.0, pitch
    s = (phase - down) / (1 - down)
    ease = s * s * (3 - 2 * s)
    y = length / 2 - length * (ease + .06 * math.sin(math.pi * s))
    pitch = push * (1 - s) ** 2 * (1 - .2 * s) - strike * s ** 3
    return y, lift * math.sin(math.pi * s) ** .85, pitch


def walk(t):
    length = WALK_SPEED * WALK_TIME * WALK_DOWN
    ly, lz, lp = step(t, WALK_DOWN, length, .15, 16, 34)
    ry, rz, rp = step(t + .5, WALK_DOWN, length, .15, 16, 34)
    side, bob = wave(t, 1, -.06), math.cos(2 * math.pi * (2 * t - .20))       # Lowest just after each landing.
    swing = wave(t, 1, .25)                                                    # + when the left foot is in front.
    return pose(px=.060 * side, py=.0, pz=-.105 - .030 * bob, pp=7, pr=3.4 * side, pw=-7 * swing, sp=5 + 1.4 * bob, sr=-2.5 * side, sw=4 * swing,
                cp=9 + 2.0 * math.cos(2 * math.pi * (2 * t - .27)), cw=10 * swing, cr=-3.0 * side, hp=-15 - 1.6 * bob, hw=-6 * swing, hr=-1.5 * side,
                lfx=.02, rfx=.02, lfy=ly, lfz=lz, lfp=lp, lfw=6, rfy=ry, rfz=rz, rfp=rp, rfw=6,
                lx=1.00, ly=-.20 + .30 * wave(t, 1, .22), lz=1.17 + .05 * abs(swing), rx=1.00, ry=-.20 - .30 * wave(t, 1, .22), rz=1.17 + .05 * abs(swing), lc=26, rc=26)


def run(t):
    """A charge: shoulders low, the ground hit hard, a short moment with both feet in the air."""
    length = RUN_SPEED * RUN_TIME * RUN_DOWN
    ly, lz, lp = step(t, RUN_DOWN, length, .34, 6, 46)
    ry, rz, rp = step(t + .5, RUN_DOWN, length, .34, 6, 46)
    side, swing = wave(t, 1, .02), wave(t, 1, .30)
    bob = math.cos(2 * math.pi * (2 * t - .36))
    return pose(px=.045 * side, py=-.05, pz=-.135 - .055 * bob, pp=15, pr=3 * side, pw=-11 * swing, sp=11 + 3 * bob, sr=-2 * side, sw=7 * swing, cp=13 + 3 * math.cos(2 * math.pi * (2 * t - .44)),
                cw=16 * swing, cr=-3 * side, hp=-31 - 3 * bob, hw=-12 * swing, hr=0, lfx=-.02, rfx=-.02, lfy=ly, lfz=lz, lfp=lp, lfw=4, rfy=ry, rfz=rz, rfp=rp, rfw=4,
                lx=.93, ly=-.32 + .52 * wave(t, 1, .27), lz=1.32 + .16 * max(0, -wave(t, 1, .27)), le=.8, lc=70, rx=.93, ry=-.32 - .52 * wave(t, 1, .27), rz=1.32 + .16 * max(0, wave(t, 1, .27)), re=.8, rc=70)


def guard(t):
    b = wave(t)
    return pose(py=.07, pz=-.17 - .006 * b, pp=9, pw=-12, sp=9, cp=13 - 1.2 * b, cw=-4, hp=-10, hw=13, lfy=-.24, rfy=.22, lfx=.10, rfx=.10,
                lx=.30, ly=-.62, lz=2.06 + .010 * b, le=1.0, lc=78, rx=.24, ry=-.76, rz=1.82 + .012 * b, re=1.0, rc=78)


# ---------------------------------------------------------------- Blows

COIL1 = pose(px=-.10, py=.10, pz=-.15, pw=-26, pp=2, pr=-4, sw=-14, sp=4, cw=-24, cp=5, cr=-5, hw=48, hp=-10, lfy=-.20, rfy=.20, rfx=.10, rfw=26,
             lx=.70, ly=-.62, lz=1.72, le=.9, lc=60, rx=1.18, ry=.34, rz=1.78, re=1.1, rc=88, rt=-10)
HIT1 = pose(px=.08, py=-.17, pz=-.16, pw=11, pp=12, pr=4, sw=7, sp=9, cw=9, cp=11, cr=4, hw=-24, hp=-20, lfy=-.24, rfy=.16, rfp=26, rfw=2,
            lx=.98, ly=.16, lz=1.52, le=1.0, lc=50, rx=.40, ry=-1.10, rz=2.16, re=1.0, rc=95)
PAST1 = pose(px=.11, py=-.20, pz=-.18, pw=30, pp=13, pr=6, sw=20, sp=11, cw=31, cp=15, cr=7, hw=-58, hp=-19, lfy=-.24, rfy=.12, rfp=34, rfw=-6,
             lx=1.02, ly=.22, lz=1.46, le=1.0, lc=45, rx=.06, ry=-.70, rz=1.96, re=.95, rc=85)

# The fist goes around the shoulder, not through it: out wide first, then across.
WIDE1 = {**between(COIL1, HIT1, .42), **dict(rx=1.42, ry=-.34, rz=1.98, re=1.2, rc=95, hw=-4)}

COIL2 = {**swap(COIL1), **dict(pz=-.11, lz=2.02, cp=2)}
HIT2 = {**swap(HIT1), **dict(lz=1.88, lx=.40, ly=-1.02, cp=18, sp=12, cr=-8, pz=-.20)}       # The left comes down across the body.
PAST2 = {**swap(PAST1), **dict(lz=1.52, lx=.14, ly=-.68, cp=21, sp=14, pz=-.22)}

WIDE2 = {**between(COIL2, HIT2, .42), **dict(lx=1.40, ly=-.36, lz=2.10, le=1.2, lc=95, hw=4)}

COIL3 = pose(py=.12, pz=-.26, pw=-18, pp=20, sw=-10, sp=14, cw=-16, cp=17, cr=-14, hw=32, hp=-34, lfy=-.24, rfy=.20, rfx=.10, rfw=20,
             lx=.72, ly=-.60, lz=1.70, le=.9, lc=60, rx=.98, ry=.12, rz=1.02, re=.7, rc=92)
HIT3 = pose(py=-.16, pz=-.02, pw=12, pp=-2, sw=6, sp=-6, cw=9, cp=-8, cr=8, hw=-24, hp=-4, lfy=-.24, rfy=.12, rfp=36, rfw=0,
            lx=1.00, ly=.12, lz=1.44, le=1.0, lc=50, rx=.36, ry=-.86, rz=2.28, re=.55, rc=95, rt=-14)
PAST3 = pose(py=-.15, pz=.00, pw=26, pp=-5, sw=14, sp=-9, cw=24, cp=-14, cr=10, hw=-46, hp=2, lfy=-.24, rfy=.10, rfp=42, rfw=-4,
             lx=1.04, ly=.16, lz=1.40, le=1.0, lc=45, rx=.22, ry=-.52, rz=2.62, re=.5, rc=90, rt=-10)

# The uppercut swings low past the hip on its way up.
WIDE3 = {**between(COIL3, HIT3, .45), **dict(rx=1.02, ry=-.62, rz=1.34, re=.8, rc=95)}

RISE = pose(py=.10, pz=-.02, pw=0, pp=-7, sw=0, sp=-12, cw=0, cp=-17, hw=0, hp=12, lfy=-.10, rfy=.12, lfx=.14, rfx=.14, lfp=12, rfp=16, lfw=14, rfw=14,
            lx=.22, ly=-.02, lz=2.90, le=1.2, lc=95, rx=.22, ry=-.02, rz=2.90, re=1.2, rc=95)
# Both hands come up in front of the face, not through the shoulders.
LIFT = {**between(pose(), RISE, .5), **dict(lx=.62, rx=.62, ly=-.78, ry=-.78, lz=2.12, rz=2.12, le=1.1, re=1.1)}
SLAM = pose(py=.04, pz=-.42, pw=0, pp=32, sw=0, sp=17, cw=0, cp=18, hw=0, hp=-38, lfy=-.16, rfy=.10, lfx=.20, rfx=.20, lfw=20, rfw=20,
            lx=.20, ly=-.97, lz=.258, le=.8, lc=98, rx=.20, ry=-.97, rz=.258, re=.8, rc=98, world=1)
# On the way down the fists swing wide of the chest: straight arms, an arc from above the head to the floor.
ARC = {**between(RISE, SLAM, .42), **dict(world=0, lx=.26, rx=.26, ly=-.98, ry=-.98, lz=2.42, rz=2.42, le=1.1, re=1.1)}
SUNK = {**SLAM, **dict(pz=-.45, pp=35, cp=21, hp=-33, ly=-.95, ry=-.95, lz=.243, rz=.243)}


CLIPS = {
    "Idle": (4.0, idle, True), "Walk": (WALK_TIME, walk, True), "Run": (RUN_TIME, run, True), "Guard": (2.0, guard, True),
    "Attack1": keyed(1.6, (0, between(pose(), COIL1, .15)), (.24, COIL1), (.295, between(COIL1, pose(), -.05)), (.358, WIDE1), (.432, HIT1), (.54, PAST1), (.70, between(PAST1, pose(), .22)), (1, pose())),
    # The second blow starts where the first one ended, so a combo reads as one movement.
    "Attack2": keyed(1.6, (0, between(PAST1, COIL2, .35)), (.24, COIL2), (.295, between(COIL2, pose(), -.05)), (.358, WIDE2), (.432, HIT2), (.54, PAST2), (.70, between(PAST2, pose(), .22)), (1, pose())),
    "Attack3": keyed(1.6, (0, between(PAST2, COIL3, .40)), (.24, COIL3), (.295, between(COIL3, pose(), -.05)), (.358, WIDE3), (.432, HIT3), (.54, PAST3), (.72, between(PAST3, pose(), .25)), (1, pose())),
    "Heavy": keyed(2.0, (0, between(pose(), RISE, .08)), (.125, LIFT), (.25, RISE), (.285, between(RISE, pose(), -.05)), (.352, ARC), (.435, SLAM), (.52, SUNK), (.68, between(SUNK, SLAM, .6)), (1, pose())),
    "Hit": keyed(.7, (0, pose()), (.24, pose(px=-.05, py=.17, pz=-.13, pp=-8, pw=-10, sp=-12, sw=-8, cp=-17, cw=-14, cr=-6, hp=16, hw=-14, hr=-8, rfy=.30, rfp=8, lx=1.10, ly=-.50, lz=1.52, rx=1.14, ry=-.40, rz=1.44, lc=10, rc=10)),
                 (.45, pose(py=.12, pz=-.19, pp=11, sp=10, cp=15, cw=-4, hp=-4, hw=6, rfy=.26)), (1, pose())),
    "Dodge": keyed(.7, (0, pose()), (.25, pose(py=-.10, pz=-.34, pp=30, pw=22, sp=16, sw=10, cp=14, cw=20, hp=-44, hw=-40, lfy=-.46, rfy=.42, rfp=44, lx=.62, ly=-.46, lz=1.50, le=1.0, lc=80, rx=.70, ry=-.50, rz=1.62, re=1.0, rc=80)),
                   (.55, pose(py=-.06, pz=-.36, pp=32, pw=18, sp=16, sw=8, cp=15, cw=17, hp=-44, hw=-34, lfy=-.40, rfy=.44, rfp=46, lx=.62, ly=-.46, lz=1.48, le=1.0, lc=80, rx=.70, ry=-.50, rz=1.60, re=1.0, rc=80)), (1, pose())),
    # He does not topple. He kneels, and the head goes down last.
    "Death": keyed(3.0, (0, pose()), (.10, pose(py=.12, pz=-.12, pp=-6, sp=-10, cp=-14, cw=-8, hp=14, lx=1.1, ly=-.4, lz=1.5, rx=1.1, ry=-.4, rz=1.46)),
                   (.24, pose(pz=-.20, py=.06, pp=14, sp=12, cp=16, hp=6, hr=6)),
                   (.40, pose(pz=-.50, py=.10, pp=18, sp=12, cp=14, hp=10, lfy=.38, rfy=.42, lfp=62, rfp=62, lfx=.02, rfx=.02, lx=.98, ly=-.34, lz=1.30, rx=.98, ry=-.34, rz=1.32)),
                   (.48, pose(pz=-.52, py=.10, pp=24, sp=18, cp=22, hp=2, lfy=.38, rfy=.42, lfp=64, rfp=64, lfx=.02, rfx=.02, lx=.94, ly=-.48, lz=1.56, rx=.94, ry=-.48, rz=1.64)),
                   (.66, pose(pz=-.54, py=.12, pp=27, sp=21, cp=23, hp=12, hr=4, lfy=.38, rfy=.42, lfp=64, rfp=64, lfx=.02, rfx=.02, world=1, lx=.58, ly=-.70, lz=.235, lt=-20, lc=6, le=.9, rx=.60, ry=-.64, rz=.190, rt=-20, rc=6, re=.9)),
                   (.80, pose(pz=-.56, py=.13, pp=30, sp=23, cp=25, hp=20, hr=5, lfy=.38, rfy=.42, lfp=64, rfp=64, lfx=.02, rfx=.02, world=1, lx=.60, ly=-.70, lz=.218, lt=-20, lc=4, le=1.0, rx=.62, ry=-.64, rz=.172, rt=-20, rc=4, re=1.0)),
                   (1, pose(pz=-.57, py=.13, pp=31, sp=24, cp=26, hp=26, hr=6, lfy=.38, rfy=.42, lfp=64, rfp=64, lfx=.02, rfx=.02, world=1, lx=.61, ly=-.70, lz=.208, lt=-20, lc=3, le=1.0, rx=.63, ry=-.64, rz=.158, rt=-20, rc=3, re=1.0))),
}


# ---------------------------------------------------------------- Solving a pose

def turn(pitch=0, yaw=0, roll=0):
    return (Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Rotation(math.radians(pitch), 4, "X") @ Matrix.Rotation(math.radians(roll), 4, "Y"))


def about(point, rotation):
    return Matrix.Translation(point) @ rotation @ Matrix.Translation(-Vector(point))


def frame(along, hint):
    z = along.normalized()
    x = z.cross(hint).normalized()
    return Matrix((x, z.cross(x), z)).transposed().to_4x4()


class Body:
    def __init__(self, rig):
        self.rig = rig
        self.rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
        self.head = {b.name: b.head_local.copy() for b in rig.data.bones}
        self.tail = {b.name: b.tail_local.copy() for b in rig.data.bones}
        self.stretched = 0.0
        self.arm = {}

    def limb(self, upper, lower, start, goal, bend, rest_bend):
        """Two bones to a goal. Returns how space moved for each, and the end point really reached."""
        a, b, c = self.head[upper], self.head[lower], self.tail[lower]
        la, lb = (b - a).length, (c - b).length
        way = goal - start
        far = way.length
        reach = min(max(far, abs(la - lb) + .02), (la + lb) * .996)
        self.stretched = max(self.stretched, far - reach)
        way.normalize()
        side = (bend - way * bend.dot(way)).normalized()
        cos = max(-1, min(1, (la * la + reach * reach - lb * lb) / (2 * la * reach)))
        knee = start + way * (la * cos) + side * (la * math.sqrt(1 - cos * cos))
        end = start + way * reach
        hinge = (knee - start).cross(end - knee)          # Both bones share the hinge, so the joint never twists.
        rest_hinge = (b - a).cross(c - b)
        if rest_hinge.dot((b - a).cross(-rest_bend)) < 0:
            rest_hinge = -rest_hinge
        up = Matrix.Translation(start) @ frame(knee - start, hinge) @ frame(b - a, rest_hinge).inverted() @ Matrix.Translation(-a)
        low = Matrix.Translation(knee) @ frame(end - knee, hinge) @ frame(c - b, rest_hinge).inverted() @ Matrix.Translation(-b)
        return up, low, end

    def solve(self, p):
        """D[bone] says where a point of the rest body goes. Parents come first."""
        h, D = self.head, {"Root": Matrix.Identity(4)}
        D["Hips"] = Matrix.Translation((p["px"], p["py"], p["pz"])) @ about(h["Hips"], turn(p["pp"], p["pw"], p["pr"]))
        D["Spine"] = D["Hips"] @ about(h["Spine"], turn(p["sp"], p["sw"], p["sr"]))
        D["Chest"] = D["Spine"] @ about(h["Chest"], turn(p["cp"], p["cw"], p["cr"]))
        D["Neck"] = D["Chest"] @ about(h["Neck"], turn(p["hp"] * .4, p["hw"] * .4, p["hr"] * .4))
        D["Head"] = D["Neck"] @ about(h["Head"], turn(p["hp"] * .6, p["hw"] * .6, p["hr"] * .6))
        for tag, s, k in (("_L", 1, "l"), ("_R", -1, "r")):
            def flip(v):
                return Vector((v[0] * s, v[1], v[2]))
            # Leg.
            pitch, yaw = p[k + "fp"], p[k + "fw"] * s
            place = Matrix.Translation(Vector((p[k + "fx"] * s, p[k + "fy"], p[k + "fz"])))
            roll_point = flip(BALL if pitch > 0 else HEEL)
            foot = place @ about(flip(BALL), turn(0, yaw)) @ about(roll_point, turn(pitch))
            ankle = foot @ flip(ANKLE)
            hip = D["Hips"] @ h["Thigh" + tag]
            facing = (D["Hips"].to_3x3() @ Vector((s * .22, -1, 0)) + foot.to_3x3() @ Vector((s * .10, -1, 0)))
            facing.z = 0
            D["Thigh" + tag], D["Shin" + tag], end = self.limb("Thigh" + tag, "Shin" + tag, hip, ankle, facing, Vector((0, -1, 0)))
            D["Foot" + tag] = Matrix.Translation(end - ankle) @ foot
            D["Toes" + tag] = D["Foot" + tag] @ about(h["Toes" + tag], turn(-max(0, pitch)))
            # Arm. The shoulder rides up with the hand.
            wrist = flip((p[k + "x"], p[k + "y"], p[k + "z"]))
            carried = D["Chest"] @ wrist
            goal = carried.lerp(wrist, p["world"])
            local = D["Chest"].inverted() @ goal
            lift = max(-6, min(30, (local.z - 1.35) * 17))
            pull = max(-14, min(20, (-.15 - local.y) * 15))
            place = D["Chest"].inverted() @ goal
            D["Shoulder" + tag] = D["Chest"] @ about(h["Shoulder" + tag], turn(0, -pull * s, -lift * s))
            joint = D["Shoulder" + tag] @ h["UpperArm" + tag]
            if k + "qx" in p:
                pole = Vector((p[k + "qx"], p[k + "qy"], p[k + "qz"]))
            else:
                high = max(0, min(1, (local.z - 2.0) / .7))
                pole = Vector((s * p[k + "e"], .75 * (1 - high) - .5 * high, -.45 * (1 - high)))
            self.arm[k] = (pole, place - D["Chest"].inverted() @ joint)
            elbow = D["Chest"].to_3x3() @ pole
            D["UpperArm" + tag], D["Forearm" + tag], _ = self.limb("UpperArm" + tag, "Forearm" + tag, joint, goal, elbow, Vector((0, 1, 0)))
            D["Hand" + tag] = D["Forearm" + tag] @ about(h["Hand" + tag], turn(p[k + "t"]))
            curl = p[k + "c"]
            D["Fingers" + tag] = D["Hand" + tag] @ about(h["Fingers" + tag], turn(0, 0, s * curl * .92))
            D["Thumb" + tag] = D["Hand" + tag] @ about(h["Thumb" + tag], turn(curl * .10, 0, s * curl * .25))
        return D

    def settle(self, at, loop, steps=320, spread=.030):
        """Gives a clip elbows that swing instead of snapping.

        Where a hand passes straight behind or in front of its shoulder, the elbow could point anywhere, and a
        rule that looks at one moment jumps from side to side. So the whole clip is read first. The elbow's
        direction is carried along the arm's own path and averaged over time, and moments where the direction
        is clear count for more than moments where it is not.
        """
        if loop:
            def steady(t):
                p = at(t)
                self.solve(p)
                return {**p, **{k + "q" + axis: v for k in "lr" for axis, v in zip("xyz", self.arm[k][0].normalized())}}
            return steady
        grid = np.linspace(0, 1, steps + 1)
        seen = {"l": [], "r": []}
        for t in grid:
            self.solve(at(t))
            for k in "lr":
                seen[k].append(self.arm[k])
        curves = {}
        for k in "lr":
            ways = [way.normalized() for _, way in seen[k]]
            spins = [Matrix.Identity(3)]
            for a, b in zip(ways, ways[1:]):
                spins.append(a.rotation_difference(b).to_matrix() @ spins[-1])
            flat = []
            for (pole, _), way, spin in zip(seen[k], ways, spins):
                pole = pole.normalized()
                flat.append(spin.transposed() @ (pole - way * pole.dot(way)))
            flat = np.array(flat)
            weight = np.linalg.norm(flat, axis=1, keepdims=True) ** 2 + 1e-4
            near = np.exp(-.5 * ((grid[:, None] - grid[None, :]) / spread) ** 2)
            calm = near @ (flat * weight) / (near @ weight)
            out = np.array([spin @ Vector(v).normalized() for spin, v in zip(spins, calm)])
            curves[k] = PchipInterpolator(grid, out)

        def smooth(t):
            t = min(max(t, 0), 1)
            return {**at(t), **{k + "q" + axis: float(v) for k in "lr" for axis, v in zip("xyz", curves[k](t))}}
        return smooth

    def settle_all(self):
        for name, (seconds, at, loop) in CLIPS.items():
            CLIPS[name] = (seconds, self.settle(at, loop, spread=.045 if name == "Heavy" else .030), loop)

    def apply(self, D, at):
        for bone in self.rig.pose.bones:
            up = bone.parent.name if bone.parent else None
            basis = self.rest[bone.name].inverted() @ (D[up].inverted() if up else Matrix.Identity(4)) @ D[bone.name] @ self.rest[bone.name]
            place, spin, _ = basis.decompose()
            bone.rotation_mode = "QUATERNION"
            if bone.rotation_quaternion.dot(spin) < 0:
                spin.negate()      # The short way round, so nothing spins between two frames.
            bone.rotation_quaternion = spin
            bone.location = place
            bone.keyframe_insert("rotation_quaternion", frame=at)
            if up is None or bone.name in ("Hips",):
                bone.keyframe_insert("location", frame=at)


def record(body):
    rig = body.rig
    rig.animation_data_create()
    report = {}
    for name, (seconds, at, loop) in CLIPS.items():
        frames = round(seconds * FPS)
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        body.stretched = 0.0
        for bone in rig.pose.bones:
            bone.rotation_quaternion = (1, 0, 0, 0)
        low, slide, jump, previous, hand = 9.0, 0.0, 0.0, None, 9.0
        speed = {"Walk": WALK_SPEED, "Run": RUN_SPEED}.get(name, 0)
        planted = {}
        first = last = None
        for f in range(frames + 1):
            p = at((f / frames) % 1 if loop else f / frames)
            D = body.solve(p)
            body.apply(D, f)
            marks = [D["Hips"] @ body.head["Hips"], D["Head"] @ body.tail["Head"], D["Forearm_L"] @ body.tail["Forearm_L"], D["Forearm_R"] @ body.tail["Forearm_R"]]
            first, last = first or marks, marks
            if previous:
                jump = max(jump, max((a - b).length for a, b in zip(marks, previous)))
            previous = marks
            for tag, s in (("_L", 1), ("_R", -1)):
                hand = min(hand, (D["Fingers" + tag] @ body.head["Fingers" + tag]).z - .075, (D["Fingers" + tag] @ body.tail["Fingers" + tag]).z - .045)
                points = [D["Toes" + tag] @ Vector((.39 * s, -.40, .0)), D["Foot" + tag] @ Vector((BALL.x * s, BALL.y, 0)), D["Foot" + tag] @ Vector((HEEL.x * s, HEEL.y, 0))]
                low = min(low, min(q.z for q in points))
                ball = points[1]
                if ball.z < .012 and tag in planted:
                    slide = max(slide, abs((ball.y - planted[tag]) - speed / FPS))
                planted[tag] = ball.y
                if ball.z >= .012:
                    planted.pop(tag)
        seam = max((a - b).length for a, b in zip(first, last)) if loop else 0
        report[name] = f"{name:8} {seconds:.2f}s {frames + 1:3} frames  lowest foot {low * 1000:6.1f} mm  lowest hand {hand * 1000:5.0f} mm  out of reach {body.stretched * 1000:5.1f} mm  loop seam {seam * 1000:4.1f} mm  fastest point {jump * FPS:5.1f} m/s" + (
            f"  foot slip {slide * FPS / speed * 100:.1f} % of speed" if speed else "")
    return report


def light(out, path, pixels, samples, spot=(0, 0, 1.25), far=7.6, yaw=38):
    from look import portrait
    portrait(str(path), spot, far, yaw, pixels, samples=samples)


def show(rig, action, frame_):
    rig.animation_data.action = bpy.data.actions[action]
    if rig.animation_data.action_suitable_slots:
        rig.animation_data.action_slot = rig.animation_data.action_suitable_slots[0]
    bpy.context.scene.frame_set(frame_)


def warp(phase, t):
    """The same curves as CombatMotion: coil, held beat, a drive that gathers speed into the blow, follow-through."""
    if phase == "windup":
        if t < .50:
            return .24 * (t / .50) ** 2 * (3 - 2 * t / .50)
        if t < .68:
            return .24 + .06 * (t - .50) / .18
        return .30 + .13 * ((t - .68) / .32) ** 1.3
    if phase == "strike":
        return .43 + .11 * (1 - (1 - t) ** 1.25)
    return .54 + .44 * t * t * (3 - 2 * t)


def film(rig, out, fps=60):
    """The clips as the game plays them: blows scrubbed by phase, a coil that is held, then everything at once."""
    body = Body(rig)
    body.settle_all()

    def loop(name, seconds):
        length, at, _ = CLIPS[name]
        return [at((k / fps / length) % 1) for k in range(round(seconds * fps))]

    def blow(name, windup, strike, recover):
        at, poses = CLIPS[name][1], []
        for k in range(round((windup + strike + recover) * fps)):
            t = k / fps
            m = warp("windup", t / windup) if t < windup else warp("strike", (t - windup) / strike) if t < windup + strike else warp("recover", (t - windup - strike) / recover)
            poses.append(at(m))
        return poses

    def once(name):
        length, at, _ = CLIPS[name]
        return [at(k / fps / length) for k in range(round(length * fps))]
    parts = [loop("Idle", .5), loop("Walk", 2.4), loop("Run", 1.6), loop("Idle", .3), blow("Attack1", .80, .15, .35), blow("Attack2", .80, .15, .35), blow("Attack3", .80, .15, .70),
             blow("Heavy", 1.0, .15, .90), loop("Idle", .4)]
    poses = []
    for part in parts:
        mix = min(round(.2 * fps), len(poses), len(part) - 1)
        for k in range(mix):
            s = (k + 1) / (mix + 1)
            part[k] = between(poses[-1], part[k], s * s * (3 - 2 * s))
        poses += part
    action = bpy.data.actions.new("Film")
    rig.animation_data_create()
    rig.animation_data.action = action
    for f, p in enumerate(poses):
        body.apply(body.solve(p), f)
    for o in bpy.data.objects:
        if o.name.startswith("Hollow_Eye"):
            o.hide_render = True
    bpy.context.scene.render.use_persistent_data = True
    for f in range(len(poses)):
        path = out / f"film_{f:04}.png"
        if not path.exists():
            bpy.context.scene.frame_set(f)
            scene = bpy.context.scene
            if "Studio" not in bpy.data.objects:
                light(out, path, (480, 500), 8, spot=(0, -.1, 1.28), far=7.4, yaw=40)
                scene.cycles.samples, scene.cycles.max_bounces = 6, 2
                scene.cycles.denoising_quality, scene.cycles.denoising_prefilter = "FAST", "NONE"
            scene.render.filepath = str(path)
            bpy.ops.render.render(write_still=True)
    print("FILM", len(poses), "frames", flush=True)


def main():
    source, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(source))
    bpy.context.scene.render.fps = FPS
    rig = bpy.data.objects["Tollwarden Rig"]
    if "--film" in sys.argv:
        film(rig, out)
        return
    body = Body(rig)
    body.settle_all()
    for line in record(body).values():
        print("CLIP", line, flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out / "tollwarden_game_v02.blend"))
    if "--sheet" in sys.argv:
        for o in bpy.data.objects:
            o.hide_render = o.name.startswith("Hollow_Eye")
        wanted = [a for a in sys.argv if a.startswith("only=")]
        names = wanted[0][5:].split(",") if wanted else list(CLIPS)
        for name in names:
            frames = round(CLIPS[name][0] * FPS)
            marks = (0, .125, .25, .375, .5, .75) if CLIPS[name][2] else (.12, .28, .34, .38, .43, .54) if name.startswith(("Att", "Hea")) else (0, .16, .35, .55, .75, 1)
            for i, m in enumerate(marks):
                show(rig, name, round(m * frames))
                light(out, out / f"sheet_{name}_{i}.png", (250, 280), 6)
        return
    export(rig, out)


def export(rig, out):
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA") or o.name == "Studio":
            bpy.data.objects.remove(o, do_unlink=True)
    show(rig, "Idle", 0)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(out / "Tollwarden.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, bake_anim=True,
                             bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0, bake_anim_step=1,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", path_mode="STRIP", mesh_smooth_type="FACE")
    print("EXPORTED", flush=True)


if __name__ == "__main__":
    main()
    sys.stdout.flush()
    os._exit(0)
