"""Clips for every human-sized body, with a coat that swings and a pole that is really held.

  python Tools/people/animate_human.py GAME.blend OUT_FOLDER SET [--sheet] [only=Idle,Walk]      SET: keeper, husk, brute, needle, citizen

Character space: +X is his left, -Y is forward, Z is up. Pitch + leans forward, yaw + turns left, roll + leans left.
Blows: the coil peaks at 0.30, the hit is at 0.42 (CombatMotion's hit moment), the body settles from 0.54.
"""
import math
import os
import pathlib
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import bpy                                                                   # noqa: E402
import numpy as np                                                           # noqa: E402
from mathutils import Matrix, Quaternion, Vector                             # noqa: E402
from scipy.interpolate import PchipInterpolator                              # noqa: E402

from animate_tollwarden import about, between, frame, step, turn, wave      # noqa: E402

FPS = 60
SPEED = {"Walk": 1.45, "Run": 5.0, "Sprint": 7.4}
# Hands are measured from the shoulder in arm lengths: x outwards, y back (- is forward), z up.
READY = dict(px=0, py=0, pz=-.030, pp=3, pw=-4, pr=0, sp=2, sw=1, sr=0, cp=2, cw=2, cr=0, hp=-4, hw=1, hr=0,
             lfx=.015, lfy=-.10, lfz=0, lfp=0, lfw=6, rfx=.02, rfy=.11, rfz=0, rfp=0, rfw=16,
             lx=.20, ly=-.16, lz=-.93, le=.55, lc=0, lt=0, rx=.20, ry=-.10, rz=-.94, re=.55, rc=0, rt=0,
             g=0, ga=0, ge=60, gs=.55, b=0, bs=-.30)
# g: 1 when the pole is in the right hand. ga, ge: where its hook points (turn to the left, height). gs: where the right hand
# holds it, metres from the foot of the pole. b: 1 when the left hand holds it too, bs metres further up.
LAG = dict(p=.026, s=.014, c=0, h=-.026)


def pose(**k):
    return {**READY, **k}


def swap(p):
    q = dict(p)
    for k in p:
        if k[0] in "lr" and len(k) > 1:
            q[k] = p[("r" if k[0] == "l" else "l") + k[1:]]
    for k in ("px", "pw", "pr", "sw", "sr", "cw", "cr", "hw", "hr", "ga"):
        q[k] = -p[k]
    return q


def keyed(seconds, *keys):
    times = [k[0] for k in keys]
    curves = {n: PchipInterpolator(times, [k[1][n] for k in keys]) for n in READY}

    def at(t):
        return {n: float(c(min(max(t + (LAG.get(n[0], 0) if len(n) == 2 and n[0] in "psch" else 0), 0), 1))) for n, c in curves.items()}
    return seconds, at, False


# ---------------------------------------------------------------- Shared loops

def gait(speed, seconds, down, lift, strike, push, sink, bounce, lean, swing_arm, base, twist=9, elbow=.45):
    def at(t):
        length = speed * seconds * down
        ly, lz, lp = step(t, down, length, lift, strike, push)
        ry, rz, rp = step(t + .5, down, length, lift, strike, push)
        side, sw = wave(t, 1, -.05), wave(t, 1, .25)
        bob = math.cos(2 * math.pi * (2 * t - (.20 if down > .5 else .36)))
        arm = swing_arm
        return pose(px=.022 * side, pz=-sink - bounce * bob, pp=lean, pr=2.6 * side, pw=-twist * .7 * sw, sp=lean * .5, sr=-1.6 * side, sw=twist * .5 * sw,
                    cp=lean * .5 + 1.0 * bob, cw=twist * sw, cr=-1.6 * side, hp=-lean * 1.7, hw=-twist * .75 * sw, lfx=-.035, rfx=-.035, lfy=ly, lfz=lz, lfp=lp, lfw=3, rfy=ry, rfz=rz, rfp=rp, rfw=3,
                    lx=base[0], ly=base[1] + arm * wave(t, 1, .24), lz=base[2] + base[3] * max(0, -wave(t, 1, .24)), le=elbow, lc=base[4],
                    rx=base[0], ry=base[1] - arm * wave(t, 1, .24), rz=base[2] + base[3] * max(0, wave(t, 1, .24)), re=elbow, rc=base[4])
    return seconds, at, True


def idle(t):
    breath, sway = wave(t, 2), wave(t, 1)
    return pose(px=.016 * sway, pz=-.030 - .003 * breath, pr=1.2 * sway, sr=-1.0 * sway, cr=-1.0 * sway, sp=2 - .4 * breath, cp=2 - 1.3 * breath,
                hp=-4 + .9 * wave(t, 2, -.08), hw=1 + 7 * wave(t, 1, -.18), hr=-.8 * sway, lz=-.93 + .010 * wave(t, 2, -.07), rz=-.94 + .010 * wave(t, 2, -.09),
                ly=-.16 + .014 * sway, ry=-.10 - .014 * sway, lc=4 * wave(t, 1, .2), rc=4 * wave(t, 1, .55))


HURT = keyed(.6, (0, pose()), (.22, pose(px=-.03, py=.11, pz=-.07, pp=-6, pw=-9, sp=-10, sw=-7, cp=-15, cw=-13, cr=-5, hp=14, hw=-13, hr=-8, rfy=.24, rfp=8, lx=.40, ly=-.42, lz=-.55, rx=.44, ry=-.30, rz=-.62, lc=-10, rc=-10)),
             (.48, pose(py=.07, pz=-.10, pp=9, sp=8, cp=12, cw=-4, hp=-4, hw=5, rfy=.20)), (1, pose()))
FALL = keyed(2.4, (0, pose()), (.10, pose(py=.08, pz=-.06, pp=-5, sp=-9, cp=-13, cw=-8, hp=13, lx=.42, ly=-.40, lz=-.55, rx=.42, ry=-.38, rz=-.58)),
             (.25, pose(pz=-.18, py=.03, pp=12, sp=11, cp=15, hp=8, hr=6)),
             (.42, pose(pz=-.46, py=.05, pp=15, sp=12, cp=14, hp=12, lfy=.24, rfy=.30, lfp=62, rfp=62, lx=.22, ly=-.30, lz=-.78, rx=.24, ry=-.26, rz=-.80)),
             (.52, pose(pz=-.485, py=.05, pp=20, sp=18, cp=22, hp=4, lfy=.24, rfy=.30, lfp=64, rfp=64, lx=.20, ly=-.45, lz=-.70, rx=.24, ry=-.42, rz=-.70)),
             (.74, pose(pz=-.50, py=.07, pp=26, sp=24, cp=27, hp=16, hr=6, lfy=.24, rfy=.30, lfp=64, rfp=64, lx=.16, ly=-.55, lz=-.55, rx=.22, ry=-.50, rz=-.55)),
             (1, pose(pz=-.51, py=.08, pp=28, sp=27, cp=31, hp=26, hr=8, lfy=.24, rfy=.30, lfp=64, rfp=64, lx=.14, ly=-.52, lz=-.50, rx=.20, ry=-.48, rz=-.50)))


# ---------------------------------------------------------------- The lamp keeper and his pole

HOLD = dict(g=1, b=1, gs=.62, bs=-.36)
REST = pose(**{**HOLD, **dict(pz=-.085, pp=7, pw=-24, sp=4, cp=4, cw=-10, hw=30, hp=-9, lfy=-.24, rfy=.20, rfw=34, rx=.02, ry=-.42, rz=-.50, re=.7, ga=16, ge=38)})
C1 = pose(**{**HOLD, **dict(px=-.05, py=.08, pz=-.11, pw=-44, pp=2, sw=-14, cw=-26, cp=0, cr=-4, hw=74, hp=-6, lfy=-.24, rfy=.22, rfw=40, rx=.12, ry=-.10, rz=.12, re=1.1, ga=-150, ge=42)})
H1 = pose(**{**HOLD, **dict(px=.05, py=-.16, pz=-.15, pw=4, pp=11, sw=6, sp=7, cw=10, cp=9, hw=-14, hp=-16, lfy=-.36, rfy=.24, rfp=26, rfw=14, rx=-.10, ry=-.74, rz=-.18, re=.9, ga=-6, ge=4)})
P1 = pose(**{**HOLD, **dict(px=.07, py=-.18, pz=-.17, pw=34, pp=12, sw=18, sp=9, cw=30, cp=12, hw=-66, hp=-14, lfy=-.36, rfy=.20, rfp=34, rfw=4, rx=-.34, ry=-.40, rz=-.52, re=.7, ga=108, ge=-24)})
W1 = {**between(C1, H1, .5), **dict(rx=.10, ry=-.56, rz=.12, ga=-70, ge=26)}
C2 = {**P1, **dict(pw=42, cw=36, sw=20, hw=-80, ga=140, ge=-6, rx=-.42, ry=-.34, rz=-.30, pz=-.13, py=-.10)}
H2 = pose(**{**HOLD, **dict(px=-.03, py=-.16, pz=-.13, pw=8, pp=8, sw=0, cw=-4, cp=5, hw=-2, hp=-12, lfy=-.30, rfy=.26, rfp=22, rfw=20, rx=.06, ry=-.80, rz=-.10, re=.8, ga=4, ge=6)})
P2 = pose(**{**HOLD, **dict(px=-.06, py=-.14, pz=-.13, pw=-26, pp=5, sw=-16, cw=-30, cp=2, hw=60, hp=-8, lfy=-.30, rfy=.26, rfw=36, rx=.44, ry=-.40, rz=.02, re=1.0, ga=-110, ge=22)})
W2 = {**between(C2, H2, .5), **dict(rx=-.16, ry=-.66, rz=-.16, ga=72, ge=0)}
C3 = pose(**{**HOLD, **dict(py=.10, pz=-.05, pw=-14, pp=-4, sp=-8, cp=-13, cw=-12, hw=24, hp=10, lfy=-.16, rfy=.18, rfp=6, rfw=30, rx=-.04, ry=-.06, rz=.52, re=1.0, ga=-172, ge=48)})
H3 = pose(**{**HOLD, **dict(py=-.18, pz=-.22, pw=2, pp=20, sp=14, cp=16, cw=4, hw=-4, hp=-30, lfy=-.42, rfy=.26, rfp=34, rx=-.12, ry=-.78, rz=-.34, re=.8, ga=0, ge=-12)})
P3 = {**H3, **dict(pz=-.25, pp=24, sp=17, cp=20, hp=-28, rz=-.58, ry=-.70, ge=-30)}
W3 = {**between(C3, H3, .5), **dict(ry=-.52, rz=.44, ga=0, ge=74)}
CH = pose(**{**HOLD, **dict(py=.10, pz=-.24, pw=-62, pp=10, sw=-20, sp=6, cw=-34, cp=6, hw=108, hp=-10, lfy=-.28, rfy=.24, rfw=50, rx=.30, ry=.06, rz=-.34, re=1.0, ga=-168, ge=-6)})
HH = pose(**{**HOLD, **dict(py=-.20, pz=-.20, pw=16, pp=12, sw=10, sp=9, cw=16, cp=10, hw=-30, hp=-16, lfy=-.40, rfy=.26, rfp=36, rfw=8, rx=-.10, ry=-.80, rz=-.20, re=.8, ga=8, ge=0)})
PH = {**P1, **dict(pw=64, sw=26, cw=42, hw=-104, ga=176, ge=10, pz=-.20, rz=-.26)}
WH = {**between(CH, HH, .5), **dict(rx=.22, ry=-.66, rz=-.22, ga=-84, ge=-4)}
SIGN0 = pose(pz=-.07, pw=22, cw=18, sw=8, hw=-40, lfy=-.10, rfy=.16, lx=.05, ly=-.20, lz=-.10, le=.9, lc=20, rx=.26, ry=-.10, rz=-.85)
SIGN1 = pose(pz=-.10, py=-.08, pw=-20, pp=6, cw=-22, sw=-8, cp=4, hw=44, hp=-8, lfy=-.30, rfy=.20, rfw=30, lx=-.02, ly=-.93, lz=.10, le=.5, lc=-34, lt=-50, rx=.36, ry=.16, rz=-.72)


def draw(p):
    return {**p, **dict(g=0, b=0, rx=.02, ry=.10, rz=.16, re=1.2, ga=30, ge=66)}


KEEPER = {
    "Idle": (4.0, idle, True),
    "Walk": gait(SPEED["Walk"], 1.06, .62, .085, 20, 34, .045, .014, 3, .30, (.17, -.10, -.94, .05, 6)),
    "Run": gait(SPEED["Run"], .62, .33, .26, 4, 50, .085, .034, 11, .52, (.10, -.10, -.66, .24, 26), 13, .5),
    "Sprint": gait(SPEED["Sprint"], .54, .27, .36, 0, 56, .10, .040, 17, .62, (.08, -.08, -.58, .30, 30), 16, .4),
    "Guard": (2.0, lambda t: {**REST, **dict(pz=-.12 - .003 * wave(t), rx=-.06, ry=-.60, rz=-.18 + .008 * wave(t), ga=84, ge=16, bs=.52, gs=.50, cp=6 - 1.0 * wave(t))}, True),
    "Attack1": keyed(1.2, (0, draw(between(REST, C1, .3))), (.07, {**draw(C1), **dict(g=.1)}), (.13, {**C1, **dict(b=0, ge=60)}), (.24, C1), (.300, between(C1, REST, -.04)), (.365, W1), (.425, H1), (.53, P1), (.72, between(P1, REST, .30)), (1, REST)),
    "Attack2": keyed(1.2, (0, between(P1, C2, .5)), (.22, C2), (.300, between(C2, REST, -.03)), (.365, W2), (.425, H2), (.53, P2), (.72, between(P2, REST, .30)), (1, REST)),
    "Attack3": keyed(1.35, (0, between(P2, C3, .4)), (.24, C3), (.300, between(C3, REST, -.05)), (.365, W3), (.425, H3), (.52, P3), (.70, between(P3, H3, .3)), (1, REST)),
    "Heavy": keyed(1.7, (0, draw(between(REST, CH, .2))), (.06, {**draw(CH), **dict(g=.1)}), (.12, {**CH, **dict(b=0, ge=40, rz=0)}), (.24, CH), (.305, between(CH, REST, -.05)), (.370, WH), (.425, HH), (.54, PH), (.74, between(PH, REST, .30)), (1, REST)),
    "Cast": keyed(1.0, (0, pose()), (.26, SIGN0), (.32, SIGN0), (.44, SIGN1), (.66, {**SIGN1, **dict(ly=-.90, pz=-.095)}), (1, pose())),
    "Dodge": keyed(.55, (0, pose()), (.22, pose(py=-.10, pz=-.26, pp=26, pw=24, sp=16, sw=10, cp=14, cw=22, hp=-38, hw=-44, lfy=-.44, rfy=.34, rfp=46, lx=.10, ly=-.55, lz=-.42, le=.9, rx=.30, ry=.30, rz=-.70, lc=20, rc=20)),
                   (.52, pose(py=-.06, pz=-.27, pp=27, pw=18, sp=16, sw=8, cp=15, cw=16, hp=-38, hw=-36, lfy=-.36, rfy=.38, rfp=48, lx=.10, ly=-.52, lz=-.45, le=.9, rx=.30, ry=.26, rz=-.72, lc=20, rc=20)), (1, pose())),
    "Hit": HURT, "Death": FALL,
    # He kneels and lifts the flame from his lantern to the dead lamp.
    "Kindle": keyed(3.2, (0, pose()), (.18, pose(pz=-.36, pp=14, sp=8, cp=6, hp=-20, lfy=-.30, rfy=.30, rfp=58, lx=.02, ly=-.34, lz=-.62, rx=.10, ry=-.30, rz=-.70)),
                    (.38, pose(pz=-.37, pp=12, sp=6, cp=2, hp=-26, lfy=-.30, rfy=.30, rfp=58, lx=-.02, ly=-.80, lz=.10, lc=-10, lt=-20, rx=.12, ry=-.30, rz=-.70)),
                    (.62, pose(pz=-.365, pp=11, sp=5, cp=0, hp=-30, lfy=-.30, rfy=.30, rfp=58, lx=-.02, ly=-.82, lz=.16, lc=-20, lt=-26, rx=.12, ry=-.30, rz=-.70)),
                    (.80, pose(pz=-.20, pp=8, sp=4, cp=2, hp=-16, lfy=-.24, rfy=.24, rfp=36, lx=.10, ly=-.45, lz=-.50)), (1, pose())),
}


# ---------------------------------------------------------------- Bodies without a weapon

def loose(**k):
    """What the dark leaves standing: hung forward, arms longer than its patience."""
    return pose(**{**dict(pz=-.10, pp=14, sp=14, cp=18, hp=-26, lx=.30, ly=-.34, lz=-.86, rx=.30, ry=-.26, rz=-.88, lc=-14, rc=-14, lfw=14, rfw=20, lfx=.05, rfx=.06, le=.9, re=.9), **k})


def husk_idle(t):
    b, s = wave(t, 1), wave(t, 3, .1) * max(0, wave(t, 1, .3)) ** 3
    return loose(px=.03 * b, pr=2.5 * b, cr=-3 * b, cp=18 - 2 * wave(t, 2), hw=14 * wave(t, 1, -.2) + 9 * s, hr=8 * b + 7 * s, hp=-26 + 3 * b, lz=-.86 + .02 * wave(t, 2, .1), rz=-.88 + .02 * wave(t, 2, .2), lc=-14 + 12 * s)


def stoop(clip, **add):
    seconds, at, looped = clip
    return seconds, (lambda t: {k: v + add.get(k, 0) for k, v in at(t).items()}), looped


def claw(reach, seconds, low=0.0, power=1.0):
    coil = loose(px=-.05, py=.10, pz=-.16, pw=-30 * power, sw=-14, cw=-30, hw=60, hp=-22, lfy=-.18, rfy=.22, rfw=34, rx=.52, ry=.28, rz=.10 + low, re=1.2, rc=-24, lx=.10, ly=-.46, lz=-.55)
    wide = loose(py=-.06, pz=-.16, pw=-4, sw=-2, cw=-6, hw=6, rx=.60, ry=-.50, rz=.10 + low * .5, re=1.2, rc=-20, lfy=-.30, rfy=.20)
    hit = loose(px=.05, py=-.20, pz=-.19, pp=20, pw=16, sw=8, cw=12, hw=-26, hp=-30, lfy=-.36, rfy=.24, rfp=26, rx=-.02, ry=-reach, rz=-.10, re=1.0, rc=4, lx=.40, ly=.10, lz=-.70)
    past = loose(px=.07, py=-.22, pz=-.21, pp=22, pw=34, sw=18, cw=32, hw=-64, hp=-26, lfy=-.36, rfy=.20, rfp=34, rx=-.44, ry=-.42, rz=-.56, re=.8, rc=16, lx=.44, ly=.20, lz=-.66)
    return coil, wide, hit, past


def blow(seconds, start, c, w, h, p, end):
    return keyed(seconds, (0, between(start, c, .25)), (.24, c), (.300, between(c, end, -.05)), (.362, w), (.425, h), (.54, p), (.74, between(p, end, .3)), (1, end))


def husk_set(heavy=1.0, reach=.90, pace=1.0, low=0.0):
    a = claw(reach, 1.3, low, heavy)
    b = tuple(swap(x) for x in a)
    up = loose(py=.08, pz=-.06, pp=-2, sp=-8, cp=-14, hp=8, lx=.16, ly=-.10, lz=.80, rx=.16, ry=-.10, rz=.80, lfp=8, rfp=8, le=1.2, re=1.2)
    arc = loose(pz=-.08, pp=8, sp=4, cp=2, lx=.16, ly=-.74, lz=.45, rx=.16, ry=-.74, rz=.45, le=1.1, re=1.1)
    slam = loose(py=-.10, pz=-.34, pp=34, sp=20, cp=22, hp=-44, lfy=-.28, rfy=.22, rfp=30, lx=.02, ly=-.78, lz=-.40, rx=.02, ry=-.78, rz=-.40)
    sunk = {**slam, **dict(pz=-.38, pp=37, cp=25, hp=-40)}
    rest = loose()
    return {
        "Idle": (5.0, husk_idle, True),
        "Walk": stoop(gait(1.15, 1.30, .66, .05, 8, 24, .10, .016, 12, .20, (.28, -.30, -.90, .04, -14), 11, .9), hp=2, pr=0),
        "Run": stoop(gait(4.4, .60, .36, .22, 2, 46, .15, .034, 24, .46, (.26, -.38, -.68, .20, -18), 16, 1.0), hp=4),
        "Guard": (2.0, lambda t: loose(pz=-.16 - .004 * wave(t), lx=-.06, ly=-.52, lz=.06, rx=-.02, ry=-.62, rz=-.12, le=1, re=1, lc=20, rc=20, pw=-10, hw=10), True),
        "Attack1": blow(1.3 * pace, rest, *a, rest), "Attack2": blow(1.3 * pace, a[3], *b, rest),
        "Attack3": blow(1.4 * pace, b[3], *[{**x, **dict(pz=x["pz"] - .05)} for x in a], rest),
        "Heavy": keyed(1.8 * pace, (0, between(rest, up, .1)), (.24, up), (.30, between(up, rest, -.05)), (.362, arc), (.43, slam), (.54, sunk), (.72, between(sunk, slam, .5)), (1, rest)),
        "Hit": stoop(HURT, cp=10, sp=6, hp=-12), "Death": FALL,
        "Dodge": keyed(.6, (0, rest), (.3, loose(py=.10, pz=-.24, pp=4, pw=16, cw=14, lfy=-.16, rfy=.34, rfp=20)), (1, rest)),
    }


def talk(t):
    k = max(0, wave(t, 1, .05)) ** 1.5
    n = max(0, wave(t, 1, .55)) ** 1.5
    return {**idle(t), **dict(lx=.18 - .10 * k, ly=-.16 - .34 * k, lz=-.93 + .42 * k, lc=-20 * k, lt=-20 * k, rx=.20 - .06 * n, ry=-.10 - .32 * n, rz=-.94 + .34 * n, rc=-20 * n, hw=8 * wave(t, 1), hp=-4 + 4 * wave(t, 3), cw=2 + 5 * k - 5 * n)}


def cower(t):
    return pose(pz=-.34 - .004 * wave(t, 6), pp=24, sp=20, cp=24, hp=14, lfy=-.12, rfy=.16, rfp=40, lx=-.10, ly=-.34, lz=.26, rx=-.10, ry=-.34, rz=.26, le=1.0, re=1.0, lc=-6, rc=-6)


SETS = {
    "keeper": KEEPER,
    "husk": husk_set(), "brute": husk_set(1.3, .92, 1.15, .18), "needle": husk_set(.8, .96, .9, .1),
    "citizen": {"Idle": (4.0, idle, True), "Walk": gait(1.35, 1.10, .63, .075, 18, 30, .035, .012, 2, .26, (.17, -.08, -.95, .04, 4)),
                "Run": gait(4.2, .66, .35, .22, 4, 46, .075, .030, 9, .46, (.12, -.12, -.70, .20, 14), 12, .5), "Talk": (4.4, talk, True), "Cower": (3.0, cower, True), "Hit": HURT, "Death": FALL},
}


# ---------------------------------------------------------------- Solving

class Human:
    def __init__(self, rig):
        self.rig = rig
        bones = rig.data.bones
        self.rest = {b.name: b.matrix_local.copy() for b in bones}
        self.head = {b.name: b.head_local.copy() for b in bones}
        self.tail = {b.name: b.tail_local.copy() for b in bones}
        self.stretched = 0.0
        self.arm = {}
        self.reach = (self.tail["UpperArm_L"] - self.head["UpperArm_L"]).length + (self.tail["Forearm_L"] - self.head["Forearm_L"]).length
        a = self.head["Foot_L"]
        self.ankle, self.ball, self.heel = a, Vector((self.tail["Foot_L"].x, self.tail["Foot_L"].y, .012)), Vector((a.x, a.y + .062, .012))
        self.fist, self.knuckle = {}, {}
        for tag in ("_L", "_R"):
            self.fist[tag] = (self.head["Fingers" + tag] + self.tail["Tips" + tag] + self.tail["Thumb" + tag]) / 3
            self.knuckle[tag] = (self.tail["Fingers" + tag] - self.head["Fingers" + tag]).cross(self.tail["Tips" + tag] - self.head["Tips" + tag]).normalized()
        self.pole = "Pole" in self.head
        if self.pole:
            self.foot_of_pole, tip = Vector((-.306, .1935, .655)), Vector((.302, .214, 1.92))
            self.shaft = (tip - self.foot_of_pole).normalized()
        self.panels = [k for k in ("F", "S", "B")] if "SkirtF1_L" in self.head else []
        self.cloth = None

    def limb(self, upper, lower, start, goal, bend, rest_bend):
        a, b, c = self.head[upper], self.head[lower], self.tail[lower]
        la, lb = (b - a).length, (c - b).length
        way = goal - start
        far = way.length
        reach = min(max(far, abs(la - lb) + .02), (la + lb) * .997)
        self.stretched = max(self.stretched, far - reach)
        way.normalize()
        side = (bend - way * bend.dot(way)).normalized()
        cos = max(-1, min(1, (la * la + reach * reach - lb * lb) / (2 * la * reach)))
        knee = start + way * (la * cos) + side * (la * math.sqrt(1 - cos * cos))
        end = start + way * reach
        hinge = (knee - start).cross(end - knee)
        rest_hinge = (b - a).cross(c - b)
        if rest_hinge.dot((b - a).cross(-rest_bend)) < 0:
            rest_hinge = -rest_hinge
        up = Matrix.Translation(start) @ frame(knee - start, hinge) @ frame(b - a, rest_hinge).inverted() @ Matrix.Translation(-a)
        low = Matrix.Translation(knee) @ frame(end - knee, hinge) @ frame(c - b, rest_hinge).inverted() @ Matrix.Translation(-b)
        return up, low, end

    def solve(self, p):
        h, D = self.head, {"Root": Matrix.Identity(4)}
        D["Hips"] = Matrix.Translation((p["px"], p["py"], p["pz"])) @ about(h["Hips"], turn(p["pp"], p["pw"], p["pr"]))
        D["Spine"] = D["Hips"] @ about(h["Spine"], turn(p["sp"], p["sw"], p["sr"]))
        D["Chest"] = D["Spine"] @ about(h["Chest"], turn(p["cp"], p["cw"], p["cr"]))
        D["Neck"] = D["Chest"] @ about(h["Neck"], turn(p["hp"] * .4, p["hw"] * .4, p["hr"] * .4))
        D["Head"] = D["Neck"] @ about(h["Head"], turn(p["hp"] * .6, p["hw"] * .6, p["hr"] * .6))
        held = p["g"] if self.pole else 0
        shaft = None
        if held > .001:
            a, e = math.radians(p["ga"]), math.radians(p["ge"])
            shaft = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        for tag, s, k in (("_R", -1, "r"), ("_L", 1, "l")):
            def flip(v):
                return Vector((v[0] * s, v[1], v[2]))
            pitch, yaw = p[k + "fp"], p[k + "fw"] * s
            place = Matrix.Translation(Vector((p[k + "fx"] * s, p[k + "fy"], p[k + "fz"])))
            foot = place @ about(flip(self.ball), turn(0, yaw)) @ about(flip(self.ball if pitch > 0 else self.heel), turn(pitch))
            ankle = foot @ flip(self.ankle)
            hip = D["Hips"] @ h["Thigh" + tag]
            facing = D["Hips"].to_3x3() @ Vector((s * .14, -1, 0)) + foot.to_3x3() @ Vector((s * .06, -1, 0))
            facing.z = 0
            if (ankle - hip).normalized().z > -.75:      # Kneeling or a very long step: the knee points where the shin allows.
                facing.z = -.2
            D["Thigh" + tag], D["Shin" + tag], end = self.limb("Thigh" + tag, "Shin" + tag, hip, ankle, facing, Vector((0, -1, 0)))
            D["Foot" + tag] = Matrix.Translation(end - ankle) @ foot
            D["Toes" + tag] = D["Foot" + tag] @ about(h["Toes" + tag], turn(-max(0, pitch)))
            # Arms. The shoulder rides with the hand.
            L = self.reach
            local = h["UpperArm" + tag] + Vector((p[k + "x"] * s, p[k + "y"], p[k + "z"])) * L
            grips = p["b"] if k == "l" and shaft else 0
            if grips > .001:
                spot = self.grip + shaft * p["bs"]
                local_spot = D["Chest"].inverted() @ spot
                back = (local_spot - h["UpperArm" + tag]).normalized()
                local = local.lerp(local_spot - back * .085, min(1, grips))
            rise = max(-4, min(26, (local.z - h["UpperArm" + tag].z + L * .45) / L * 24))
            pull = max(-10, min(18, (-.35 * L - (local.y - h["UpperArm" + tag].y)) / L * 26))
            D["Shoulder" + tag] = D["Chest"] @ about(h["Shoulder" + tag], turn(0, -pull * s, -rise * s))
            joint = D["Shoulder" + tag] @ h["UpperArm" + tag]
            if k + "qx" in p:
                pole = Vector((p[k + "qx"], p[k + "qy"], p[k + "qz"]))
            else:
                high = max(0, min(1, (local.z - h["UpperArm" + tag].z) / (L * .7)))
                pole = Vector((s * p[k + "e"], .75 * (1 - high) - .3 * high, -.55 * (1 - high)))
            self.arm[k] = (pole, local - D["Chest"].inverted() @ joint)
            D["UpperArm" + tag], D["Forearm" + tag], _ = self.limb("UpperArm" + tag, "Forearm" + tag, joint, D["Chest"] @ local, D["Chest"].to_3x3() @ pole, Vector((0, 1, 0)))
            hand = D["Forearm" + tag] @ about(h["Hand" + tag], Quaternion(self.knuckle[tag], math.radians(-p[k + "t"])).to_matrix().to_4x4())
            tight = held if k == "r" else grips
            if tight > .001:              # Turn the fist so the shaft runs through it.
                axis = hand.to_3x3() @ self.knuckle[tag]
                aim = shaft if axis.dot(shaft) > 0 else -shaft
                q = axis.rotation_difference(aim)
                angle = min(q.angle, math.radians(75)) * min(1, tight)
                hand = about(hand @ h["Hand" + tag], Quaternion(q.axis, angle).to_matrix().to_4x4()) @ hand
            D["Hand" + tag] = hand
            curl = p[k + "c"] * (1 - tight) + 26 * tight
            bend = Quaternion(self.knuckle[tag], math.radians(curl)).to_matrix().to_4x4()
            D["Fingers" + tag] = hand @ about(h["Fingers" + tag], bend)
            D["Tips" + tag] = D["Fingers" + tag] @ about(h["Tips" + tag], bend)
            D["Thumb" + tag] = hand @ about(h["Thumb" + tag], Quaternion(self.knuckle[tag], math.radians(curl * .3)).to_matrix().to_4x4())
            if k == "r" and shaft:
                self.grip = hand @ self.fist[tag]
        if self.pole:
            back = D["Chest"].copy()
            if shaft:
                rest_grip = self.foot_of_pole + self.shaft * p["gs"]
                hold = Matrix.Translation(self.grip) @ self.shaft.rotation_difference(shaft).to_matrix().to_4x4() @ Matrix.Translation(-rest_grip)
                m = min(1, held)
                place, spin, _ = (back @ Matrix.Translation(rest_grip)).decompose()
                place2, spin2, _ = (hold @ Matrix.Translation(rest_grip)).decompose()
                back = Matrix.Translation(place.lerp(place2, m)) @ spin.slerp(spin2, m).to_matrix().to_4x4() @ Matrix.Translation(-rest_grip)
            D["Pole"] = back
        return D

    # ------------------------------------------------------------ The coat: six panels, each hung on two springs

    def drape(self, D, speed=0.0):
        if not self.panels:
            return
        hips, spin = D["Hips"], D["Hips"].to_3x3()
        level = spin.copy()
        fresh = self.cloth is None
        if fresh:
            self.cloth = {}
        legs = []
        for tag in ("_L", "_R"):
            hip, knee, foot = D["Thigh" + tag] @ self.head["Thigh" + tag], D["Shin" + tag] @ self.head["Shin" + tag], D["Shin" + tag] @ self.tail["Shin" + tag]
            legs += [(hip, knee, .098, .080), (knee, foot, .080, .072)]
        dt = 1 / FPS

        def clear(base, h, length, out, marks):
            """Swing a panel outwards until it no longer cuts through a leg."""
            for _ in range(2):
                for m in marks:
                    way = Vector((h.x, h.y, -math.sqrt(max(.1, 1 - h.length_squared))))
                    q = base + way * length * m
                    for a, b, ra, rb in legs:
                        t = max(0, min(1, (q - a).dot(b - a) / (b - a).length_squared))
                        off = q - (a + (b - a) * t)
                        r = ra + (rb - ra) * t + .034
                        if off.length < r:
                            k = off.dot(out)
                            push = -k + math.sqrt(max(0, k * k - off.length_squared + r * r))
                            h = h + Vector((out.x, out.y)) * push / (length * m)
            return h if h.length < .80 else h.normalized() * .80
        for k in self.panels:
            for tag in ("_L", "_R"):
                n = k + tag
                one, two = "Skirt" + k + "1" + tag, "Skirt" + k + "2" + tag
                top = hips @ self.head[one]
                l1, l2 = (self.tail[one] - self.head[one]).length, (self.tail[two] - self.head[two]).length
                first, second = (level @ (self.tail[one] - self.head[one])).normalized(), (level @ (self.tail[two] - self.head[two])).normalized()
                out = self.head[one] - Vector((0, -.02, self.head[one].z))
                out = spin @ out
                out.z = 0
                out.normalize()
                st = self.cloth.get(n)
                if st is None:
                    st = self.cloth[n] = dict(top=top.copy(), h1=Vector((first.x, first.y)), h2=Vector((second.x, second.y)), v1=Vector((0, 0)), v2=Vector((0, 0)), m=Vector((0, 0)))
                moved = (top - st["top"]) / dt
                st["top"] = top.copy()
                st["m"] = st["m"].lerp(Vector((moved.x, moved.y)), .35)
                drag = Vector((0, min(.42, speed * .050))) - st["m"] * .16
                if drag.length > .5:
                    drag = drag.normalized() * .5
                base = top
                for h, v, rest, stiff, damp, length, marks, share in (("h1", "v1", first, 150, 13, l1, (.45, .75, 1), .8), ("h2", "v2", second, 95, 9, l2, (.35, .7, 1), 1.25)):
                    goal = clear(base, Vector((rest.x, rest.y)) + drag * share, length, out, marks)
                    st[v] += ((goal - st[h]) * stiff - st[v] * damp) * dt
                    st[h] = st[h] + st[v] * dt
                    held = clear(base, st[h], length, out, marks)
                    if (held - st[h]).length > 1e-5:
                        way = Vector((out.x, out.y))
                        inward = st[v].dot(way)
                        st[v] -= way * min(0, inward)
                        st[h] = held
                    if st[h].length > .80:
                        st[h] = st[h].normalized() * .80
                    base = base + Vector((st[h].x, st[h].y, -math.sqrt(max(.1, 1 - st[h].length_squared)))) * length
                w1, w2 = (Vector((q.x, q.y, -math.sqrt(max(.1, 1 - q.length_squared)))) for q in (st["h1"], st["h2"]))
                m = first.rotation_difference(w1).to_matrix() @ spin
                D[one] = Matrix.Translation(top) @ m.to_4x4() @ Matrix.Translation(-self.head[one])
                second = (m @ (self.tail[two] - self.head[two])).normalized()
                m2 = second.rotation_difference(w2).to_matrix() @ m
                D[two] = Matrix.Translation(D[one] @ self.tail[one]) @ m2.to_4x4() @ Matrix.Translation(-self.head[two])

    def settle(self, at, loop, steps=240, spread=.030):
        """Elbows that swing instead of snapping: the whole clip is read first (see animate_tollwarden.py)."""
        if loop:
            return at
        grid = np.linspace(0, 1, steps + 1)
        seen = {"l": [], "r": []}
        for t in grid:
            self.solve(at(t))
            for k in "lr":
                seen[k].append(self.arm[k])
        curves = {}
        for k in "lr":
            ways = [w.normalized() for _, w in seen[k]]
            spins = [Matrix.Identity(3)]
            for a, b in zip(ways, ways[1:]):
                spins.append(a.rotation_difference(b).to_matrix() @ spins[-1])
            flat = np.array([s.transposed() @ (q.normalized() - w * q.normalized().dot(w)) for (q, _), w, s in zip(seen[k], ways, spins)])
            weight = np.linalg.norm(flat, axis=1, keepdims=True) ** 2 + 1e-4
            near = np.exp(-.5 * ((grid[:, None] - grid[None, :]) / spread) ** 2)
            calm = near @ (flat * weight) / (near @ weight)
            curves[k] = PchipInterpolator(grid, np.array([s @ Vector(v).normalized() for s, v in zip(spins, calm)]))
        return lambda t: {**at(t), **{k + "q" + x: float(v) for k in "lr" for x, v in zip("xyz", curves[k](min(max(t, 0), 1)))}}

    def apply(self, D, at):
        for bone in self.rig.pose.bones:
            up = bone.parent.name if bone.parent else None
            basis = self.rest[bone.name].inverted() @ (D[up].inverted() if up else Matrix.Identity(4)) @ D[bone.name] @ self.rest[bone.name]
            place, spin, _ = basis.decompose()
            bone.rotation_mode = "QUATERNION"
            if bone.rotation_quaternion.dot(spin) < 0:
                spin.negate()
            bone.rotation_quaternion, bone.location = spin, place
            bone.keyframe_insert("rotation_quaternion", frame=at)
            if bone.name in ("Root", "Hips", "Pole"):
                bone.keyframe_insert("location", frame=at)


def record(body, clips, only=None):
    rig = body.rig
    rig.animation_data_create()
    for name, (seconds, at, loop) in clips.items():
        if only and name not in only:
            continue
        at = body.settle(at, loop)
        n = round(seconds * FPS)
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        body.stretched = 0.0
        for b in rig.pose.bones:
            b.rotation_quaternion = (1, 0, 0, 0)
        speed = {"Walk": 1.45, "Run": 5.0, "Sprint": 7.4}.get(name, 0)
        body.cloth = None
        for f in range(-(2 * n if loop else 40), 0):       # Let the coat find its swing before the first frame.
            body.drape(body.solve(at((f / n) % 1 if loop else 0)), speed)
        low, jump, last, first, seam = 9, 0, None, None, 0
        for f in range(n + 1):
            D = body.solve(at((f / n) % 1 if loop else f / n))
            body.drape(D, speed)
            body.apply(D, f)
            marks = [D["Hips"] @ body.head["Hips"], D["Head"] @ body.tail["Head"], D["Hand_L"] @ body.tail["Hand_L"], D["Hand_R"] @ body.tail["Hand_R"]]
            if body.panels:
                marks += [D["SkirtB2_L"] @ body.tail["SkirtB2_L"]]
            first = first or marks
            if last:
                jump = max(jump, max((a - b).length for a, b in zip(marks, last)))
            last = marks
            low = min(low, *[(D["Foot" + t] @ Vector((q.x * (1 if t == "_L" else -1), q.y, 0))).z for t in ("_L", "_R") for q in (body.ball, body.heel)])
        if loop:
            seam = max((a - b).length for a, b in zip(first, last))
        print(f"CLIP {name:8} {seconds:.2f}s {n + 1:3} frames  lowest foot {low * 1000:6.1f} mm  out of reach {body.stretched * 1000:5.1f} mm  seam {seam * 1000:4.1f} mm  fastest {jump * FPS:5.1f} m/s", flush=True)


def show(rig, name, f):
    rig.animation_data.action = bpy.data.actions[name]
    if rig.animation_data.action_suitable_slots:
        rig.animation_data.action_slot = rig.animation_data.action_suitable_slots[0]
    bpy.context.scene.frame_set(f)


def sheet(rig, clips, out, only=None, height=1.0, yaw=35, far=5.6):
    from look import portrait
    from PIL import Image
    rows = []
    for name, (seconds, _, loop) in clips.items():
        if only and name not in only:
            continue
        n = round(seconds * FPS)
        marks = (0, .17, .33, .5, .67, .83) if loop else (.06, .28, .37, .425, .52, .75) if name.startswith(("Att", "Hea")) else (.1, .25, .4, .55, .75, 1)
        row = []
        for i, m in enumerate(marks):
            show(rig, name, round(m * n))
            path = str(out / f"s_{i}.png")
            portrait(path, (0, -.05, height), far, yaw, (230, 270), samples=5, span=1.8, lens=70)
            row.append(Image.open(path).convert("RGB"))
        o = Image.new("RGB", (230 * 6, 270))
        for i, x in enumerate(row):
            o.paste(x, (230 * i, 0))
        rows.append(o)
        print("SHEET", name, flush=True)
    o = Image.new("RGB", (1380, 270 * len(rows)))
    for i, x in enumerate(rows):
        o.paste(x, (0, 270 * i))
    o.save(out / "sheet.png")


def export(rig, out, name):
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA") or o.name == "Studio":
            bpy.data.objects.remove(o, do_unlink=True)
    show(rig, "Idle", 0)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(out / f"{name}.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, bake_anim=True,
                             bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.2, bake_anim_step=2,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", path_mode="STRIP", mesh_smooth_type="FACE")
    print("EXPORTED", flush=True)


def main():
    source, out, kind = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]), sys.argv[3]
    wanted = [a[5:].split(",") for a in sys.argv if a.startswith("only=")]
    only = wanted[0] if wanted else None
    out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(source))
    bpy.context.scene.render.fps = FPS
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    record(Human(rig), SETS[kind], only)
    if "--sheet" in sys.argv:
        sheet(rig, SETS[kind], out, only)
        return
    name = rig.name.replace(" Rig", "")
    bpy.ops.wm.save_as_mainfile(filepath=str(out / f"{name.lower().replace(' ', '_')}_moves.blend"))
    export(rig, out, name)


if __name__ == "__main__":
    main()
    sys.stdout.flush()
    os._exit(0)
