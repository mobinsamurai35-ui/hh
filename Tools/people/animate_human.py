"""Clips for every human-sized body, with a coat that swings and a pole that is really held.

  python Tools/people/animate_human.py GAME.blend OUT_FOLDER SET [--sheet] [only=Idle,Walk]      SET: keeper, husk, brute, needle, citizen, court

Character space: +X is his left, -Y is forward, Z is up. Pitch + leans forward, yaw + turns left, roll + leans left.
Blows: the coil peaks at 0.30, the hit is at 0.42 (CombatMotion's hit moment), the body settles from 0.54.
"""
import json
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

FPS = int(os.environ.get("KEYS", 60))            # Pictures a second. Kian and the husks: 165. The crowd: 60, there are many of them.
SPEED = {"Walk": 1.75, "Run": 4.6, "Sprint": 7.4}
# Hands are measured from the shoulder in arm lengths: x outwards, y back (- is forward), z up.
READY = dict(px=0, py=0, pz=-.030, pp=3, pw=-4, pr=0, sp=2, sw=1, sr=0, cp=2, cw=2, cr=0, hp=-4, hw=1, hr=0,
             lfx=.015, lfy=-.10, lfz=0, lfp=0, lfw=6, rfx=.02, rfy=.11, rfz=0, rfp=0, rfw=16,
             lx=.20, ly=-.16, lz=-.93, le=.55, lc=0, lt=0, rx=.20, ry=-.10, rz=-.94, re=.55, rc=0, rt=0,
             g=0, ga=0, ge=60, gs=.55, b=0, bs=-.30, ku=0)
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


class Smooth:
    """A key curve whose speed has no corners either. The bell is about 14 ms wide, so a blow keeps its snap."""

    def __init__(self, times, values, seconds):
        x = np.linspace(0, 1, 601)
        y = PchipInterpolator(times, values)(x)
        wide = max(1, round(.014 / seconds * 600))
        bell = np.exp(-.5 * (np.arange(-3 * wide, 3 * wide + 1) / wide) ** 2)
        padded = np.concatenate([2 * y[0] - y[3 * wide:0:-1], y, 2 * y[-1] - y[-2:-3 * wide - 2:-1]])
        self.y = np.convolve(padded, bell / bell.sum(), "valid")

    def __call__(self, t):
        return np.interp(t * 600, np.arange(601), self.y)


def keyed(seconds, *keys):
    times = [k[0] for k in keys]
    curves = {n: Smooth(times, [k[1][n] for k in keys], seconds) for n in READY}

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


def recorded_gait(name, speed, **how):
    """A real person's step (recorded.py), in Kian's body."""
    from recorded import stride
    seconds, at, loop = stride(os.path.join(HERE, "steps", name + ".bvh"), speed, **how)
    return seconds, lambda t: at(t, pose), loop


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


# Who leads: hips first, then the waist, the chest, the hands, and the pole comes last. Shares of the clip.
CHAIN = dict(p=.050, s=.034, c=.018, h=.030, r=-.002, l=-.002, g=-.012)


def blow_of(seconds, keys, travel, left, right):
    """A blow that walks. travel: (time, metres forward). Feet: (time, x outwards, metres forward on the ground, turn outwards, heel up).
    A foot that is down stays where it is on the ground while the body passes over it."""
    times = [k[0] for k in keys]
    curves = {n: Smooth(times, [k[1][n] for k in keys], seconds) for n in READY}
    way = PchipInterpolator([k[0] for k in travel], [k[1] for k in travel])

    def foot(steps, t):
        for a, b in zip(steps, steps[1:]):
            if t <= b[0]:
                u = min(1, max(0, (t - a[0]) / (b[0] - a[0])))
                far = abs(a[2] - b[2]) + abs(a[1] - b[1])
                e = u * u * (3 - 2 * u)
                return [m + (n - m) * e for m, n in zip(a[1:], b[1:])] + [min(.16, .05 + .12 * far) * math.sin(math.pi * u) ** .8 if far > .02 and 0 < u < 1 else 0]
        return list(steps[-1][1:]) + [0]

    def at(t):
        out = {}
        for n, c in curves.items():
            lead = CHAIN.get(n[0], 0) if len(n) == 2 and n not in ("gs", "bs") else 0
            out[n] = float(c(min(max(t + lead, 0), 1)))
        d = float(way(t))
        for k, steps in (("l", left), ("r", right)):
            x, y, turned, heel, up = foot(steps, t)
            out[k + "fx"], out[k + "fy"], out[k + "fw"], out[k + "fp"], out[k + "fz"] = x, d - y, turned, heel + 26 * min(1, up / .1), up
        return out
    at.travel = lambda t: float(way(t))
    return seconds, at, False


def draw(p):
    return {**p, **dict(g=0, b=0, rx=.02, ry=.10, rz=.16, re=1.2, ga=30, ge=66)}


def P(base, **k):
    return {**base, **k}


# The first blow: a long step through with the back foot, the pole from high right to low left.
A0 = P(REST, ga=-40, ge=52, rx=.10, ry=-.34, rz=-.36, pw=-30, cw=-18, hw=44)
A1 = P(C1, px=-.07, py=.07, pz=-.17, pw=-56, sw=-18, cw=-36, pp=5, cp=4, hw=100, ga=-172, ge=34, rx=.26, ry=.06, rz=.06)
A1b = P(A1, pw=-62, cw=-42, hw=110, pz=-.185, ga=-184, ge=26)
A2 = P(W1, pw=-14, sw=-8, cw=-24, pz=-.16, ga=-84, ge=24, rx=.20, ry=-.62, rz=.10, hw=42)
A3 = P(H1, px=.04, py=-.10, pz=-.20, pw=24, sw=10, cw=6, pp=15, cp=11, hw=-34, ga=2, ge=2, rx=-.04, ry=-.82, rz=-.16)
A4 = P(P1, px=.05, py=-.10, pz=-.235, pw=56, sw=22, cw=38, pp=17, cp=14, hw=-100, ga=128, ge=-20, rx=-.40, ry=-.40, rz=-.44)
A5 = P(A4, pw=62, cw=42, hw=-108, ga=146, ge=-12, pz=-.21)
# The second: he goes on round. A whole turn on the front foot, the pole out flat, the coat standing.
B0 = P(A5, ga=150, ge=-8)
B1 = P(A5, pw=108, sw=26, cw=40, hw=-60, pz=-.17, pp=9, cp=6, ga=196, ge=-4, rx=-.36, ry=-.46, rz=-.34)
B2 = P(H2, pw=235, sw=4, cw=-14, hw=40, pz=-.11, pp=4, cp=2, ga=262, ge=2, rx=.20, ry=-.72, rz=-.12)
B3 = P(H2, pw=338, sw=-4, cw=-16, hw=24, pz=-.17, pp=9, cp=5, ga=356, ge=4, rx=.10, ry=-.84, rz=-.10)
B4 = P(P1, pw=398, sw=16, cw=30, hw=-68, pz=-.215, pp=13, cp=9, ga=476, ge=2, rx=-.36, ry=-.44, rz=-.24)
B5 = P(B4, pw=402, cw=34, hw=-74, ga=492, ge=8, pz=-.20)
# The third: up off both feet, and the hook comes down with all of him behind it.
D0 = P(B5, pw=42, ga=132)
D1 = P(C3, pw=-10, pz=-.25, pp=10, cp=2, sp=4, hw=16, hp=-10, ga=-168, ge=30, rx=.16, ry=-.16, rz=.20)
D2 = P(C3, pw=-16, pz=.20, py=.02, pp=-8, sp=-12, cp=-18, cw=-10, hw=22, hp=16, ga=-176, ge=64, rx=.02, ry=-.04, rz=.66)
D3 = P(W3, pz=.10, pp=8, sp=2, cp=0, pw=-4, hp=-8, ga=0, ge=70, rx=-.02, ry=-.60, rz=.46)
D4 = P(H3, pz=-.30, pp=27, sp=17, cp=18, hp=-38, ga=0, ge=-20, rx=-.10, ry=-.80, rz=-.42)
D5 = P(P3, pz=-.37, pp=31, sp=19, cp=22, hp=-36, ga=0, ge=-30, rz=-.56)
D6 = P(D5, pz=-.34, pp=28, cp=19, ge=-27)
# The heavy one: the pole goes once round over his head while he sinks, then a lunge and a flat cut from the hip.
E0 = P(REST, ga=16, ge=30)
E1 = P(CH, b=0, pw=-20, cw=-10, sw=-6, hw=30, pz=-.10, pp=2, cp=-4, ga=-90, ge=12, rx=.24, ry=-.20, rz=.66, lx=.10, ly=-.50, lz=-.30, gs=.80)
E2 = P(E1, pw=-44, cw=-26, sw=-14, hw=70, pz=-.20, ga=-300, ge=10, rx=.30, ry=-.04, rz=.60)
E3 = P(CH, pw=-74, sw=-24, cw=-42, hw=130, pz=-.33, pp=14, ga=-528, ge=-8, rx=.34, ry=.12, rz=-.28)
E4 = P(WH, pw=-20, cw=-28, sw=-10, hw=50, pz=-.27, ga=-446, ge=-4, rx=.26, ry=-.66, rz=-.20)
E5 = P(HH, pw=34, sw=12, cw=8, hw=-44, py=-.08, pz=-.31, pp=17, cp=11, ga=-354, ge=0, rx=-.02, ry=-.88, rz=-.20)
E6 = P(PH, pw=78, sw=28, cw=46, hw=-128, py=-.06, pz=-.32, pp=15, cp=12, ga=-196, ge=8, rx=-.40, ry=-.34, rz=-.24)
E7 = P(E6, pw=84, cw=50, hw=-134, ga=-178, ge=14, pz=-.29)
FEET = ((0, .015, .24, 6, 0), (0, .02, -.20, 34, 0))


def stance(t):
    b = wave(t, 1)
    return P(REST, px=.012 * wave(t, 1, .1), pz=-.115 - .010 * b, pp=9 + .8 * b, cp=6 - 1.6 * b, sp=5, hw=34 + 3 * wave(t, 1, -.2), hp=-13 + 1.0 * b, rx=.06, ry=-.40, rz=-.50 + .014 * wave(t, 1, -.1), ga=20 + 3 * wave(t, 1, -.15), ge=34 + 2.5 * b,
             lfy=-.27, rfy=.24, rfw=38, rfp=5)


def armed(clip, hold):
    """The same legs, with the pole out and trailing from the right hand."""
    seconds, at, looped = clip

    def go(t):
        p = at(t)
        return {**p, **dict(g=1, b=0, gs=.78, ga=hold["ga"] + 5 * wave(t, 1, .1), ge=hold["ge"] + 3 * wave(t, 2, .2), rx=hold["x"], ry=hold["y"] + .06 * wave(t, 1, .24), rz=hold["z"] + .02 * wave(t, 2, .1), re=.6), "cw": p["cw"] - 8, "hw": p["hw"] + 6}
    return seconds, go, looped


KEEPER = {
    "Idle": (4.0, idle, True),
    "Walk": recorded_gait("08_01", twist=(.9, .7, .7), speed=SPEED["Walk"], lean=(2, 1, 1, -3), arms=.95),
    "Run": recorded_gait("35_22", twist=(-1.1, 1, .1), speed=SPEED["Run"], lean=(6, 4, 3, -11), waves=9),
    "Sprint": recorded_gait("35_22", twist=(-1.1, 1, .1), speed=SPEED["Sprint"], lean=(10, 6, 4, -17), waves=9, reach=1.30, lift=1.25, turn=1.25, arms=1.25),
    "Guard": (2.0, lambda t: {**REST, **dict(pz=-.12 - .003 * wave(t), rx=-.06, ry=-.60, rz=-.18 + .008 * wave(t), ga=84, ge=16, bs=.52, gs=.50, cp=6 - 1.0 * wave(t))}, True),
    "Stance": (2.4, stance, True),
    "WalkArmed": armed(recorded_gait("08_01", twist=(.9, .7, .7), speed=SPEED["Walk"], lean=(6, 3, 3, -8), sink=.055), dict(ga=236, ge=-24, x=.28, y=.0, z=-.82)),
    "RunArmed": armed(recorded_gait("35_22", twist=(-1.1, 1, .1), speed=SPEED["Run"], lean=(11, 6, 5, -18), sink=.050, waves=9), dict(ga=240, ge=-16, x=.36, y=.10, z=-.72)),
    "Attack1": blow_of(1.2, ((0, A0), (.16, A1), (.27, A1b), (.355, A2), (.42, A3), (.52, A4), (.64, A5), (.80, between(A5, REST, .55)), (1, REST)),
                       ((0, 0), (.20, .02), (.30, .16), (.42, .74), (.52, .92), (.70, .95), (1, 1.0)),
                       (FEET[0], (.70, .015, .24, 6, 34), (.94, .015, 1.24, 6, 0)), (FEET[1], (.20, .02, -.20, 40, 12), (.40, .05, 1.20, 4, 0), (.72, .05, 1.20, 4, 0), (.97, .02, .80, 34, 0))),
    "Attack2": blow_of(1.2, ((0, B0), (.13, B1), (.28, B2), (.42, B3), (.53, B4), (.66, B5), (.82, between(B5, P(REST, pw=336, ga=376), .55)), (1, P(REST, pw=336, ga=376))),
                       ((0, 0), (.16, .10), (.42, .62), (.55, .74), (1, .80)),
                       ((0, .015, -.72, 6, 34), (.12, .10, -.60, 40, 30), (.29, .05, .36, 200, 0), (.42, .03, .98, 366, 0), (1, .015, 1.04, 366, 0)),
                       ((0, .05, .25, 4, 0), (.16, .05, .25, -120, 14), (.30, .05, .25, -250, 20), (.44, .05, .25, -326, 18), (.62, .05, .25, -326, 30), (.90, .02, .60, -326, 0))),
    "Attack3": blow_of(1.35, ((0, D0), (.15, D1), (.29, D2), (.365, D3), (.42, D4), (.50, D5), (.64, D6), (.80, between(D6, REST, .5)), (1, REST)),
                       ((0, 0), (.15, .08), (.42, 1.12), (.50, 1.20), (1, 1.25)),
                       ((0, .015, .24, 6, 0), (.17, .015, .24, 6, 40), (.405, .03, 1.62, 6, 0), (.84, .03, 1.62, 6, 0), (1, .015, 1.49, 6, 0)),
                       ((0, .02, -.20, 34, 0), (.14, .06, .30, 20, 0), (.18, .06, .30, 20, 44), (.415, .06, .92, 16, 30), (.84, .06, .92, 26, 24), (1, .02, 1.05, 34, 0))),
    "Heavy": blow_of(1.7, ((0, E0), (.10, E1), (.20, E2), (.31, E3), (.368, E4), (.42, E5), (.52, E6), (.66, E7), (.82, between(E7, P(REST, ga=-344), .5)), (1, P(REST, ga=-344))),
                     ((0, 0), (.20, -.10), (.31, -.04), (.42, 1.15), (.52, 1.42), (1, 1.50)),
                     ((0, .015, .24, 6, 0), (.30, .015, .24, 6, 0), (.405, .05, 1.78, 2, 0), (.80, .05, 1.78, 2, 0), (1, .015, 1.74, 6, 0)),
                     ((0, .02, -.20, 34, 0), (.10, .02, -.20, 40, 0), (.20, .06, -.42, 50, 0), (.36, .06, -.42, 50, 40), (.60, .06, .20, 30, 40), (.92, .02, 1.30, 34, 0))),
    "Cast": keyed(1.0, (0, pose()), (.26, SIGN0), (.32, SIGN0), (.44, SIGN1), (.66, {**SIGN1, **dict(ly=-.90, pz=-.095)}), (1, pose())),
    "Dodge": keyed(.55, (0, pose()), (.22, pose(py=-.10, pz=-.26, pp=26, pw=24, sp=16, sw=10, cp=14, cw=22, hp=-38, hw=-44, lfy=-.44, rfy=.34, rfp=46, lx=.10, ly=-.55, lz=-.42, le=.9, rx=.30, ry=.30, rz=-.70, lc=20, rc=20)),
                   (.52, pose(py=-.06, pz=-.27, pp=27, pw=18, sp=16, sw=8, cp=15, cw=16, hp=-38, hw=-36, lfy=-.36, rfy=.38, rfp=48, lx=.10, ly=-.52, lz=-.45, le=.9, rx=.30, ry=.26, rz=-.72, lc=20, rc=20)), (1, pose())),
    "Hit": HURT, "Death": FALL,
    "HitArmed": armed(HURT, dict(ga=60, ge=24, x=.34, y=-.24, z=-.62)), "DodgeArmed": None,
    # He kneels and lifts the flame from his lantern to the dead lamp.
    "Kindle": keyed(3.2, (0, pose()), (.18, pose(pz=-.36, pp=14, sp=8, cp=6, hp=-20, lfy=-.30, rfy=.30, rfp=58, lx=.02, ly=-.34, lz=-.62, rx=.10, ry=-.30, rz=-.70)),
                    (.38, pose(pz=-.37, pp=12, sp=6, cp=2, hp=-26, lfy=-.30, rfy=.30, rfp=58, lx=-.02, ly=-.80, lz=.10, lc=-10, lt=-20, rx=.12, ry=-.30, rz=-.70)),
                    (.62, pose(pz=-.365, pp=11, sp=5, cp=0, hp=-30, lfy=-.30, rfy=.30, rfp=58, lx=-.02, ly=-.82, lz=.16, lc=-20, lt=-26, rx=.12, ry=-.30, rz=-.70)),
                    (.80, pose(pz=-.20, pp=8, sp=4, cp=2, hp=-16, lfy=-.24, rfy=.24, rfp=36, lx=.10, ly=-.45, lz=-.50)), (1, pose())),
}


# What he does when nobody needs him. Each begins and ends in the plain Idle.
_I = idle(0)
KEEPER.update({
    # He heard something. A look over one shoulder, the weight goes with it, then slowly over the other.
    "Idle2": keyed(5.2, (0, _I), (.14, pose(px=-.02, pz=-.034, pw=-10, sw=-9, cw=-16, hw=-46, hp=-6, hr=-4, rfw=22, lx=.18, ly=-.24, lz=-.90, rx=.22, ry=.02, rz=-.93)),
                   (.34, pose(px=-.022, pz=-.036, pw=-11, sw=-10, cw=-17, hw=-50, hp=-3, hr=-4, rfw=22, lx=.18, ly=-.24, lz=-.90, rx=.22, ry=.02, rz=-.93)),
                   (.52, pose(px=.018, pz=-.032, pw=5, sw=6, cw=11, hw=34, hp=-7, hr=3, lx=.21, ly=-.08, lz=-.93, rx=.19, ry=-.20, rz=-.92)),
                   (.72, pose(px=.020, pz=-.032, pw=6, sw=6, cw=12, hw=38, hp=-10, hr=3, lx=.21, ly=-.08, lz=-.93, rx=.19, ry=-.20, rz=-.92)), (1, _I)),
    # The left glove pulled tight, the fingers worked once.
    "Idle3": keyed(4.6, (0, _I), (.20, pose(pz=-.032, cp=6, cw=5, hp=14, hw=8, lx=-.02, ly=-.50, lz=-.36, le=.7, lc=-10, lt=10, rx=-.12, ry=-.46, rz=-.40, re=.8, rc=16)),
                   (.32, pose(pz=-.034, cp=8, cw=2, hp=17, hw=8, lx=.02, ly=-.56, lz=-.30, le=.7, lc=-22, lt=30, rx=-.04, ry=-.40, rz=-.46, re=.8, rc=24)),
                   (.44, pose(pz=-.032, cp=6, cw=5, hp=16, hw=7, lx=-.02, ly=-.50, lz=-.35, le=.7, lc=-10, lt=4, rx=-.12, ry=-.46, rz=-.40, re=.8, rc=16)),
                   (.56, pose(pz=-.034, cp=8, cw=2, hp=17, hw=8, lx=.02, ly=-.57, lz=-.29, le=.7, lc=-24, lt=34, rx=-.03, ry=-.39, rz=-.47, re=.8, rc=24)),
                   (.72, pose(pz=-.030, cp=3, cw=8, hp=4, hw=2, lx=.10, ly=-.50, lz=-.52, le=.6, lc=4, lt=20, rx=.18, ry=-.16, rz=-.92)), (1, _I)),
    # He bends to the lantern on his belt and looks whether it still burns.
    "Idle4": keyed(5.0, (0, _I), (.22, pose(pz=-.050, pp=9, pw=-6, sp=8, cp=12, cw=-10, hp=24, hw=-16, hr=-6, rfw=20, lx=-.10, ly=-.34, lz=-.62, le=.7, lc=20, rx=.02, ry=-.36, rz=-.66, re=.7, rc=10)),
                   (.40, pose(pz=-.056, pp=10, pw=-6, sp=9, cp=14, cw=-11, hp=28, hw=-18, hr=-7, rfw=20, lx=-.14, ly=-.37, lz=-.58, le=.7, lc=26, rx=-.02, ry=-.40, rz=-.60, re=.7, rc=14)),
                   (.58, pose(pz=-.054, pp=10, pw=-5, sp=8, cp=13, cw=-10, hp=26, hw=-16, hr=-5, rfw=20, lx=-.10, ly=-.36, lz=-.60, le=.7, lc=20, rx=.0, ry=-.38, rz=-.62, re=.7, rc=12)),
                   (.78, pose(pz=-.028, pp=2, sp=0, cp=-5, hp=-12, hw=4, lx=.16, ly=-.20, lz=-.90, rx=.20, ry=-.10, rz=-.93)), (1, _I)),
    # Over the shoulder and home. The eyes stay in front.
    "Sheathe": keyed(1.15, (0, pose(pz=-.06, cp=4)), (.24, pose(pz=-.055, pp=1, pw=9, sp=-3, sw=7, cp=-7, cw=14, hp=3, hw=-24, lx=.24, ly=-.12, lz=-.90, rx=.22, ry=-.10, rz=.74, re=1.1, rc=-20)),
                     (.44, pose(pz=-.050, pp=4, pw=6, sp=1, sw=5, cp=1, cw=8, hp=1, hw=-16, hr=-6, lx=.24, ly=-.14, lz=-.90, rx=.02, ry=.34, rz=.34, re=1.35, rc=-46)),
                     (.54, pose(pz=-.052, pp=5, pw=5, sp=2, sw=4, cp=3, cw=6, hp=0, hw=-12, hr=-4, lx=.24, ly=-.14, lz=-.90, rx=.02, ry=.36, rz=.28, re=1.35, rc=-46)),
                     (.72, pose(pz=-.040, pw=0, cp=1, cw=0, hw=-4, lx=.21, ly=-.15, lz=-.92, rx=.34, ry=-.12, rz=-.10, re=1.0)), (1, _I)),
})


KEEPER["DodgeArmed"] = armed(KEEPER["Dodge"], dict(ga=186, ge=4, x=.36, y=.22, z=-.62))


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


def blow(seconds, start, c, w, h, p, end, right=True, far=.80):
    """A claw with a step behind it: the foot of the striking hand comes through."""
    deep = {**h, **dict(pz=h["pz"] - .05)}
    keys = ((0, between(start, c, .25)), (.18, c), (.29, {**c, **dict(pz=c["pz"] - .03, cw=c["cw"] * 1.15, pw=c["pw"] * 1.12)}), (.362, w), (.42, deep), (.53, {**p, **dict(pz=p["pz"] - .04)}), (.66, p), (.82, between(p, end, .5)), (1, end))
    near = ((0, .05, .10, 14, 0), (.72, .05, .10, 14, 36), (.96, .05, .10 + far, 14, 0))
    through = ((0, .06, -.11, 20, 0), (.20, .06, -.11, 26, 14), (.405, .07, .24 + far * .72, 6, 0), (.74, .07, .24 + far * .72, 6, 0), (.99, .06, far - .11, 20, 0))
    return blow_of(seconds, keys, ((0, 0), (.22, .02), (.31, far * .2), (.42, far * .82), (.54, far * .96), (1, far)), near if right else through, through if right else near)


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
        # It has found him: a jerk of the head, the arms thrown wide, the whole ribcage opens, and a scream that shakes it.
        "Notice": keyed(1.35, (0, rest), (.10, loose(pz=-.14, cp=24, hp=-30, hw=18, hr=12)), (.20, loose(pz=-.20, pp=20, sp=18, cp=26, hp=-16, lx=.10, ly=-.40, lz=-.60, rx=.10, ry=-.40, rz=-.60)),
                        (.36, loose(pz=-.05, py=.05, pp=-6, sp=-14, cp=-24, hp=-30, hr=-8, lx=.86, ly=.18, lz=.12, rx=.86, ry=.18, rz=.14, le=.6, re=.6, lfy=-.16, rfy=.16)),
                        (.46, loose(pz=-.06, py=.05, pp=-5, sp=-13, cp=-22, hp=-26, hr=9, lx=.88, ly=.14, lz=.20, rx=.84, ry=.20, rz=.06, le=.6, re=.6, lfy=-.16, rfy=.16)),
                        (.56, loose(pz=-.05, py=.05, pp=-6, sp=-14, cp=-25, hp=-31, hr=-9, lx=.84, ly=.20, lz=.08, rx=.88, ry=.14, rz=.20, le=.6, re=.6, lfy=-.16, rfy=.16)),
                        (.68, loose(pz=-.07, py=.04, pp=-3, sp=-10, cp=-18, hp=-24, hr=6, lx=.80, ly=.10, lz=.0, rx=.80, ry=.10, rz=.0, le=.7, re=.7, lfy=-.16, rfy=.16)), (1, rest)),
        # Alone it listens to something in the ground.
        "Idle2": keyed(4.4, (0, rest), (.22, loose(pz=-.30, pp=26, sp=20, cp=22, hp=-8, hw=-30, hr=-26, lx=.26, ly=-.52, lz=-.70, rx=.34, ry=-.40, rz=-.72)), (.34, loose(pz=-.305, pp=26, sp=20, cp=23, hp=-8, hw=-34, hr=-34, lx=.26, ly=-.52, lz=-.70, rx=.34, ry=-.40, rz=-.72)),
                       (.50, loose(pz=-.30, pp=25, sp=20, cp=22, hp=-10, hw=26, hr=22, lx=.30, ly=-.48, lz=-.72, rx=.30, ry=-.46, rz=-.72)), (.66, loose(pz=-.30, pp=25, sp=20, cp=23, hp=-10, hw=30, hr=30, lx=.30, ly=-.48, lz=-.72, rx=.30, ry=-.46, rz=-.72)), (1, rest)),
        "Guard": (2.0, lambda t: loose(pz=-.16 - .004 * wave(t), lx=-.06, ly=-.52, lz=.06, rx=-.02, ry=-.62, rz=-.12, le=1, re=1, lc=20, rc=20, pw=-10, hw=10), True),
        "Attack1": blow(1.3 * pace, rest, *a, rest), "Attack2": blow(1.3 * pace, a[3], *b, rest, right=False),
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


# ---------------------------------------------------------------- People under the King, people at his court, people who are free

# Sat down on the ground, knees up. The hips are a hand above the stone. Under these the breath is all that moves.
SEAT = dict(ku=1, pz=-.80, py=.10, pp=-14, sp=16, cp=20, lfy=-.44, rfy=-.40, lfx=.03, rfx=.05, lfw=10, rfw=14)
# On one side, curled up. The whole body turns about the hips; the legs are folded in front of it.
SIDE = dict(ku=.22, pz=-.845, py=.0, pr=86, pp=8, sp=10, cp=12, lfw=0, rfw=0)


def grieve(t):
    """On the ground, forehead on the knees, arms round them. Now and then a breath catches."""
    b, sob = wave(t, 2), max(0, wave(t, 1, .1)) ** 6 * wave(t, 14)
    return pose(**{**SEAT, **dict(cp=27 - 1.6 * b + 1.2 * sob, sp=22, hp=20 - 1.2 * b + 1.6 * sob, hw=5, hr=3, lx=-.18, ly=-.60, lz=-.38 + .01 * b, le=.75, lc=36, rx=-.22, ry=-.56, rz=-.34 + .01 * b, re=.75, rc=36, pz=-.80 + .003 * b)})


def slumped(t):
    """Sat against whatever is behind, legs out, hands open in the lap, looking at nothing."""
    b, slow = wave(t, 2), wave(t, 1)
    return pose(ku=1, pz=-.81, py=.05, pp=-24, sp=12 - .8 * b, cp=15 - 1.6 * b, hp=9 + 3 * slow, hw=13 + 5 * wave(t, 1, .3), hr=8 + 1.2 * slow, lfy=-.78, rfy=-.62, lfx=.05, rfx=.10, lfp=-8, rfp=0, lfw=24, rfw=20,
                lx=.06, ly=-.36, lz=-.66, le=.5, lc=30, lt=60, rx=.16, ry=-.30, rz=-.68, re=.6, rc=24, rt=60)


def rock(t):
    """Sat with the head held in both hands, rocking a little."""
    r = wave(t, 2)
    return pose(**{**SEAT, **dict(pp=-10 + 2.4 * r, sp=20 + 1.4 * r, cp=25 + 1.6 * r, hp=15, hr=2 * wave(t, 1), lx=-.16, ly=-.36, lz=.20, le=.55, lc=-30, lt=-30, rx=-.16, ry=-.36, rz=.20, re=.55, rc=-30, rt=-30, py=.10 + .006 * r)})


def begging(t):
    """On both knees, one hand held out. The head stays down."""
    b, up = wave(t, 2), max(0, wave(t, 1))
    return pose(pz=-.548 + .003 * b, py=.06, pp=8, sp=12, cp=16 - 1.4 * b, hp=14 - 20 * up ** 2, hw=6 * wave(t, 1, .2), lfy=.26, rfy=.30, lfp=64, rfp=64, lx=.08, ly=-.60 - .05 * up, lz=-.34 + .05 * up, le=.5, lc=10, lt=70, rx=-.12, ry=-.38, rz=-.50, re=.7, rc=30)


def lying(t):
    """On the side on the stones, knees drawn up, one arm under the head. Asleep, or not caring to get up."""
    b = wave(t, 3)
    return pose(**{**SIDE, **dict(cp=14 - 1.5 * b, hp=16 - .8 * b, lfy=-.40, lfz=.22, lfx=-.10, rfy=-.52, rfz=.06, rfx=.12, lfp=0, rfp=0, lx=-.22, ly=-.46, lz=-.18, le=.6, lc=20, rx=-.10, ry=-.40, rz=.34, re=.8, rc=0)})


def on_back(t):
    """Fallen on the back, one knee up, an arm thrown over the eyes."""
    b = wave(t, 2)
    return pose(ku=1, pz=-.855, py=.05, pp=-86, sp=-2, cp=-2 - 1.2 * b, hp=-6, hw=9, hr=0, lfy=-.72, lfz=.0, lfx=.05, lfw=8, rfy=-.44, rfz=.0, rfx=.06, rfw=10, lx=.46, ly=.02, lz=-.70, le=.5, lc=10, rx=.12, ry=-.22, rz=-.60, re=.9, rc=20)


def lean_(t):
    """Standing, but only just: weight on one leg, arms wrapped round himself, chin on the chest."""
    b, s = wave(t, 2), wave(t, 1)
    return pose(px=.045 + .008 * s, pz=-.050, pp=7, pr=5, sp=9, sr=-3, cp=15 - 1.2 * b, cr=-3, hp=17 + 2 * s, hw=-7 + 4 * wave(t, 1, .2), hr=4, lfy=-.05, rfy=.07, lfw=10, rfw=24, rfp=5, lx=-.26, ly=-.38, lz=-.52, le=.8, lc=44, rx=-.30, ry=-.40, rz=-.46, re=.8, rc=44)


def shiver(t):
    """Cold, rubbing the arms, looking over the shoulder."""
    r, q = wave(t, 5), wave(t, 26) * .5
    look = max(0, wave(t, 1, .1)) ** 2
    return pose(pz=-.055 + .001 * q, pp=6, sp=8, cp=12 + .5 * q, hp=9 - 9 * look, hw=30 * look - 4, lfy=-.06, rfy=.05, lx=-.24, ly=-.40, lz=-.42 + .05 * r, le=.8, lc=50, rx=-.24, ry=-.40, rz=-.42 - .05 * r, re=.8, rc=50)


def burdened(clip):
    """A walk with nothing left in it: the feet hardly leave the ground, the arms only hang."""
    seconds, at, looped = clip

    def go(t):
        p = at(t)
        return {**p, "sp": p["sp"] + 9, "cp": p["cp"] + 17, "hp": 19 + 1.5 * wave(t, 2, .1), "hr": 2.5 * wave(t, 1), "pz": p["pz"] - .035, "lx": .13, "rx": .13, "lz": -.93, "rz": -.93, "ly": p["ly"] - .06, "ry": p["ry"] - .06}
    return seconds, go, looped


# The court. Straight backs, slow hands. They have what was taken from everyone else.
def proud(t):
    """Hands folded behind the back, chin up, weight going slowly from one foot to the other."""
    b, s = wave(t, 2), wave(t, 1)
    return pose(px=.020 * s, pz=-.018, pp=-1, pr=1.8 * s, sp=-2, sr=-1.4 * s, cp=-7 - 1.0 * b, cr=-.6 * s, hp=3, hw=16 * wave(t, 1, -.2), hr=-1.5 * s, lfy=-.06, rfy=.05, lfw=14, rfw=20, lx=.10, ly=.40, lz=-.80, le=.9, lc=-30, rx=.04, ry=.42, rz=-.76, re=.9, rc=-30)


def courtly(t):
    """Talking with one turned hand; the other rests on the sash."""
    k, n, s = max(0, wave(t, 1)) ** 1.4, max(0, wave(t, 2, .2)) ** 2, wave(t, 1, .1)
    return pose(px=.014 * s, pz=-.018, pp=0, sp=-1, cp=-5 + 2 * n, cw=5 * s, hp=1 + 5 * n, hw=-8 + 9 * s, hr=3 * wave(t, 1, .3), lfy=-.05, rfy=.06, lfw=16, rfw=14, lx=.02, ly=-.36, lz=-.42, le=.9, lc=30, rx=.22 - .16 * k, ry=-.30 - .26 * k, rz=-.62 + .40 * k, re=.7, rc=-10 - 16 * k, rt=40 * k)


def bow(t):
    """A deep, slow bow with a hand on the heart, held, and up again."""
    k = max(0, math.sin(math.pi * min(1, max(0, (t - .12) / .62)))) ** .7 if .12 < t < .74 else 0
    b = wave(t, 2)
    return pose(py=.10 * k, pz=-.020 - .03 * k, pp=26 * k, sp=16 * k - 1, cp=14 * k - 5 - b, hp=12 * k + 2, lfy=-.08 - .10 * k, rfy=.06, rfw=20, lx=.20 + .24 * k, ly=.05, lz=-.90 + .2 * k, le=.6, rx=-.16, ry=-.36, rz=-.24 - .30 * (1 - k), re=.8, rc=30)


def sip(t):
    """A cup in the hand: held at the chest, sometimes to the lips."""
    k, s = max(0, wave(t, 1, .05)) ** 3, wave(t, 1, .3)
    return pose(px=.016 * s, pz=-.020, pp=-1, sp=-1, cp=-6 - 3 * k, hp=1 - 8 * k, hw=11 * s, lfy=-.05, rfy=.05, lfw=16, rfw=18, lx=.08, ly=.36, lz=-.82, le=.9, lc=-30, rx=.02 - .08 * k, ry=-.42, rz=-.36 + .52 * k, re=.8, rc=10 - 26 * k)


# Free. The arms leave the body again.
def laugh(t):
    h, s = wave(t, 8) * max(0, wave(t, 1)) ** .6, max(0, wave(t, 1)) ** .6
    return pose(pz=-.030 - .006 * h, pp=2 - 5 * s, sp=2 - 5 * s, cp=3 - 11 * s + 2.4 * h, hp=-4 - 11 * s + 2 * h, hw=9 * wave(t, 1, .3), lfy=-.09, rfy=.06, lx=-.06, ly=-.40, lz=-.48 + .02 * h, le=.8, lc=20, rx=.28 + .08 * s, ry=-.24, rz=-.78 + .2 * s, re=.6, rc=-10)


def greet(t):
    """An arm right up over the head, waving to someone across the street."""
    w, b = wave(t, 5), wave(t, 1)
    return pose(px=.012 * b, pz=-.022, pp=0, sp=-2, sr=-3, cp=-5, cr=-4, hp=-9, hw=6 * b, lfy=-.10, rfy=.08, rfp=6, lx=.22, ly=-.14, lz=-.92, rx=.30 + .13 * w, ry=-.12, rz=.86, re=.5, rc=0)


def bask(t):
    """Face to the sky, eyes shut, arms a little open: it is warm again."""
    b = wave(t, 2)
    return pose(pz=-.022 - .003 * b, pp=-4, sp=-6, cp=-11 - 2.2 * b, hp=-25 - 1.5 * b, hw=5 * wave(t, 1), lfy=-.05, rfy=.04, lfw=12, rfw=14, lx=.42 + .02 * b, ly=-.06, lz=-.82, le=.5, lc=-10, lt=70, rx=.42 + .02 * b, ry=-.06, rz=-.82, re=.5, rc=-10, rt=70)


def dance(t):
    """Two beats to the left, two to the right, and the shoulders in it: how people dance at a street wedding."""
    s, d = wave(t, 1), wave(t, 4)
    q = wave(t, 1, .25)
    return pose(px=.075 * s, pz=-.055 - .028 * abs(d), pp=3, pr=4 * s, pw=12 * q, sp=1, sr=-5 * s, cp=-4, cw=-10 * q, cr=-5 * s, hp=-7, hw=10 * q, hr=6 * s, lfx=.05, rfx=.05, lfy=-.06, rfy=.05, lfz=.055 * max(0, -s) * abs(d), rfz=.055 * max(0, s) * abs(d), lfw=12, rfw=14,
                lx=.52, ly=-.26, lz=.44 + .12 * s, le=.6, lc=0, lt=40 * d, rx=.52, ry=-.26, rz=.44 - .12 * s, re=.6, rc=0, rt=-40 * d)


def brisk(clip):
    seconds, at, looped = clip

    def go(t):
        p = at(t)
        return {**p, "cp": p["cp"] - 5, "hp": p["hp"] - 4, "hw": p["hw"] + 11 * wave(t, 1, .1)}
    return seconds, go, looped


PEOPLE = {
    "SadWalk": burdened(gait(.62, 1.62, .70, .028, 6, 20, .055, .008, 7, .10, (.13, -.06, -.95, .01, 2), 6, .3)),
    "Grieve": (7.0, grieve, True), "Slumped": (8.0, slumped, True), "Rock": (6.0, rock, True), "Beg": (7.0, begging, True),
    "Lying": (6.0, lying, True), "OnBack": (7.0, on_back, True), "Lean": (7.0, lean_, True), "Shiver": (5.0, shiver, True),
    "ProudWalk": brisk(recorded_gait("35_01", 1.00, lean=(-2, -1, -2, 1), reach=.72, arms=.45, sink=.036)),
    "Proud": (8.0, proud, True), "Courtly": (6.0, courtly, True), "Bow": (4.6, bow, True), "Sip": (7.0, sip, True),
    "HappyWalk": brisk(recorded_gait("07_01", 1.45, lean=(1, 0, 0, -1), arms=1.1, sink=.040)),
    "Laugh": (4.0, laugh, True), "Greet": (3.0, greet, True), "Bask": (6.0, bask, True), "Dance": (2.4, dance, True),
}
COURT = ("ProudWalk", "Proud", "Courtly", "Bow", "Sip")


import style_moves                                                          # noqa: E402
KEEPER.update(style_moves.make(sys.modules[__name__]))

SETS = {
    "keeper": KEEPER,
    "husk": husk_set(), "brute": husk_set(1.3, .92, 1.15, .18), "needle": husk_set(.8, .96, .9, .1),
    "citizen": {"Idle": (4.0, idle, True), "Walk": recorded_gait("35_01", 1.35, lean=(2, 1, 1, -3), sink=.036),
                "Run": recorded_gait("35_22", twist=(-1.1, 1, .1), speed=4.2, lean=(7, 4, 3, -12), waves=9), "Talk": (4.4, talk, True), "Cower": (3.0, cower, True), "Hit": HURT, "Death": FALL, **{k: v for k, v in PEOPLE.items() if k not in COURT}},
}
SETS["court"] = {**{k: SETS["citizen"][k] for k in ("Idle", "Walk", "Run", "Talk", "Cower", "Hit", "Death")}, **{k: PEOPLE[k] for k in COURT}}


# ---------------------------------------------------------------- Solving

CUTS = Vector((.6, -.3, -.29))                 # The cutting side of the weapons in the rest pose (arm_kian.py).


class Human:
    def __init__(self, rig):
        self.rig = rig
        bones = rig.data.bones
        self.rest = {b.name: b.matrix_local.copy() for b in bones}
        self.head = {b.name: b.head_local.copy() for b in bones}
        self.tail = {b.name: b.tail_local.copy() for b in bones}
        self.stretched = 0.0
        self.arm, self.slack, self.need = {}, {}, {}
        self.reach = (self.tail["UpperArm_L"] - self.head["UpperArm_L"]).length + (self.tail["Forearm_L"] - self.head["Forearm_L"]).length
        a = self.head["Foot_L"]
        self.ankle, self.ball, self.heel = a, Vector((self.tail["Foot_L"].x, self.tail["Foot_L"].y, .012)), Vector((a.x, a.y + .062, .012))
        self.fist, self.knuckle, self.thumb = {}, {}, {}
        for tag in ("_L", "_R"):
            self.fist[tag] = (self.head["Fingers" + tag] + self.tail["Tips" + tag] + self.tail["Thumb" + tag]) / 3
            # The fingers close towards the body, about an axis that runs across the palm. The thumb side of it is where a blade leaves the fist.
            along = (self.head["Fingers" + tag] - self.head["Hand" + tag]).normalized()
            inward = Vector((1 if tag == "_R" else -1, 0, 0))
            self.knuckle[tag] = along.cross(inward).normalized()
            self.thumb[tag] = self.knuckle[tag] * (1 if tag == "_R" else -1)
        self.pole = "Pole" in self.head
        if self.pole:
            self.foot_of_pole, tip = Vector((-.306, .1935, .655)), Vector((.302, .214, 1.92))
            self.shaft = (tip - self.foot_of_pole).normalized()
            # How far each weapon reaches along the shaft, from the foot of the pole.
            self.spans = {}
            for o in bpy.data.objects:
                if o.type == "MESH" and o.name.startswith("Weapon ") and not o.name.endswith("Left") and "Brawler" not in o.name:
                    along = [(o.matrix_world @ v.co - self.foot_of_pole).dot(self.shaft) for v in o.data.vertices]
                    self.spans[o.name.split()[1]] = (min(along), max(along))
        self.panels = [k for k in ("F", "S", "B")] if "SkirtF1_L" in self.head else []
        self.cloth = None

    def limb(self, upper, lower, start, goal, bend, rest_bend):
        a, b, c = self.head[upper], self.head[lower], self.tail[lower]
        la, lb = (b - a).length, (c - b).length
        way = goal - start
        far = way.length
        near = math.sqrt(la * la + lb * lb - 2 * la * lb * math.cos(math.radians(33)))         # No elbow and no knee closes further than this.
        reach = min(max(far, near), (la + lb) * .997)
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

    def forearm(self, D, tag):
        """Which way the forearm points, and where the thumb side of an unturned fist would be."""
        m = D["Forearm" + tag].to_3x3()
        along = (m @ (self.tail["Forearm" + tag] - self.head["Forearm" + tag])).normalized()
        axis = m @ self.thumb[tag]
        return along, (axis - along * axis.dot(along)).normalized()

    @staticmethod
    def wrist(along, axis, shaft):
        """Roll of the forearm and tilt of the wrist, in degrees, that lay the fist on the shaft."""
        flat = shaft - along * shaft.dot(along)
        roll = math.degrees(math.atan2(along.dot(axis.cross(flat)), axis.dot(flat))) if flat.length > .02 else 0
        return roll, math.degrees(math.asin(max(-1, min(1, shaft.dot(along)))))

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
            facing.z += (1.5 - facing.z) * p["ku"]          # Sitting or lying: the knees are above the ground, not in it.
            D["Thigh" + tag], D["Shin" + tag], end = self.limb("Thigh" + tag, "Shin" + tag, hip, ankle, facing, Vector((0, -1, 0)))
            D["Foot" + tag] = Matrix.Translation(end - ankle) @ foot
            D["Toes" + tag] = D["Foot" + tag] @ about(h["Toes" + tag], turn(-max(0, pitch)))
            # Arms. The shoulder rides with the hand.
            L = self.reach
            local = h["UpperArm" + tag] + Vector((p[k + "x"] * s, p[k + "y"], p[k + "z"])) * L
            grips = p["b"] if k == "l" and shaft else 0
            if k == "l":
                self.slide = (p["bs"], 0)
            if grips > .001:
                # The second hand slides along the pole to where the arm can really be, and lets go rather than stretch.
                near, full = D["Chest"] @ h["UpperArm" + tag], self.reach * 1.0
                along = np.linspace(-.60, .75, 55)
                along = along[(along <= -.15) & (along >= p["bs"] - .20)] if p["bs"] < 0 else along[along > .15]     # On the handle, never on the blade.
                far = np.linalg.norm(np.array(self.grip)[None] + np.array(shaft)[None] * along[:, None] - np.array(near)[None], axis=1)
                cost = (along - p["bs"]) ** 2 + 60 * np.maximum(0, far - full * .97) ** 2
                pick = int(cost.argmin())
                grips *= min(1, max(0, 1 - (far[pick] - full * 1.04) / .10))
                slide = float(along[pick])
                self.slide = (slide, grips)
                if "al" in p:
                    slide, grips = p["al"], p["gl"]
                spot = self.grip + shaft * slide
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
            self.need[k] = (joint.copy(), D["Chest"] @ local, D["Chest"].to_3x3(), shaft, held if k == "r" else grips)
            tight = held if k == "r" else grips
            for again in range(2 if k == "l" and tight > .001 else 1):
                D["UpperArm" + tag], D["Forearm" + tag], _ = self.limb("UpperArm" + tag, "Forearm" + tag, joint, D["Chest"] @ local, D["Chest"].to_3x3() @ pole, Vector((0, 1, 0)))
                hand = D["Forearm" + tag] @ about(h["Hand" + tag], Quaternion(self.knuckle[tag], math.radians(-p[k + "t"])).to_matrix().to_4x4())
                if tight <= .001:
                    break
                # The fist closes round the shaft, thumb towards the point. The forearm rolls, the wrist gives the rest, and neither
                # goes further than a real one: what they cannot do is left to the handle, which turns a little in the palm.
                along, axis = self.forearm(D, tag)
                if k + "tw" in p:
                    roll, tilt = p[k + "tw"], p[k + "dv"]
                else:
                    roll, tilt = self.wrist(along, axis, shaft)
                spin = Quaternion(along, math.radians(roll * tight))
                side = (spin @ axis).cross(along).normalized()
                hand = about(D["Forearm" + tag] @ h["Hand" + tag], (Quaternion(side, math.radians(tilt * tight)) @ spin).to_matrix().to_4x4()) @ hand
                D["Forearm" + tag] = about(D["Forearm" + tag] @ h["Forearm" + tag], Quaternion(along, math.radians(roll * tight * .55)).to_matrix().to_4x4()) @ D["Forearm" + tag]
                if k == "l" and again == 0:
                    miss = D["Chest"].inverted().to_3x3() @ (spot - hand @ self.fist[tag]) * min(1, grips) ** 2
                    local = local + miss * min(1, .09 / max(miss.length, 1e-6))
            if tight > .001:
                self.slack[k] = math.degrees((hand.to_3x3() @ self.thumb[tag]).angle(shaft)) * (tight > .6)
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
                self.shaft_now = shaft
                if "cut" in p:                # Roll the weapon in the fist until its edge leads the swing.
                    e = back.to_3x3() @ CUTS
                    want = Vector(p["cut"])
                    want = want - shaft * want.dot(shaft)
                    e = e - shaft * e.dot(shaft)
                    if want.length > 1e-4 and e.length > 1e-4:
                        roll = math.atan2(shaft.dot(e.cross(want)), e.dot(want))
                        back = about(self.grip, Quaternion(shaft, roll * m).to_matrix().to_4x4()) @ back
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
                if hips.to_translation().z < -.35 or (D["Hips"] @ self.head["Hips"]).z < .42:
                    # Sitting or lying: nothing hangs. The front goes with the thighs, the rest is spread on the ground.
                    def fall(at, way, length):
                        """The same way, but not through the ground: what is left of the length goes along it."""
                        flat = Vector((way.x, way.y, 0))
                        flat = flat.normalized() if flat.length > .05 else out.copy()
                        drop = max(-.97, min(.97, (.018 - at.z) / length))
                        return flat * math.sqrt(1 - drop * drop) + Vector((0, 0, drop))
                    hip, knee, foot = legs[0 if tag == "_L" else 2][0], legs[0 if tag == "_L" else 2][1], legs[1 if tag == "_L" else 3][1]
                    spine = (D["Hips"] @ self.head["Hips"]) - (D["Chest"] @ self.tail["Chest"])
                    if Vector((spine.x, spine.y)).length > abs(spine.z):          # Lying: the coat goes on down the body.
                        down = Vector((spine.x, spine.y, 0)).normalized()
                        w1 = fall(top, down + out * .30, l1)
                        w2 = fall(top + w1 * l1, down + out * .45, l2)
                    elif k == "F":
                        thigh = (knee - hip).normalized()
                        w1 = Vector((thigh.x + out.x * .75, thigh.y + out.y * .75, thigh.z * .42)).normalized()
                        w2 = fall(top + w1 * l1, out * .8 + thigh * .5, l2)
                    else:
                        w1 = fall(top, out, l1)
                        w2 = fall(top + w1 * l1, out, l2)
                m = first.rotation_difference(w1).to_matrix() @ spin
                D[one] = Matrix.Translation(top) @ m.to_4x4() @ Matrix.Translation(-self.head[one])
                second = (m @ (self.tail[two] - self.head[two])).normalized()
                m2 = second.rotation_difference(w2).to_matrix() @ m
                D[two] = Matrix.Translation(D[one] @ self.tail[one]) @ m2.to_4x4() @ Matrix.Translation(-self.head[two])

    def edge(self, at, loop, steps=360):
        """Which way the cutting side should face at every moment: where the point is going, or down while it rests."""
        if loop:
            return lambda t: {**at(t), **dict(cut=(0, -.35, -1))}
        grid = np.linspace(0, 1, steps + 1)
        ways = []
        for t in grid:
            self.solve(at(t))
            ways.append(np.array(self.shaft_now))
        ways = np.array(ways)
        speed = np.gradient(ways, grid, axis=0)
        near = np.exp(-.5 * ((grid[:, None] - grid[None, :]) / .022) ** 2)
        speed = near @ speed / near.sum(1, keepdims=True)
        fast = np.linalg.norm(speed, axis=1, keepdims=True)
        share = np.clip((fast - 1.2) / 5, 0, 1)
        goal = speed / np.maximum(fast, 1e-6) * share + np.array([0, -.35, -1.]) * (1 - share)
        # Between a coil and its blow the edge is already where the blow will need it.
        best, hit = goal[int(.40 * steps)], int(.40 * steps)
        for i in range(int(.16 * steps), hit):
            u = (i - .16 * steps) / (hit - .16 * steps)
            goal[i] = goal[i] * u ** 2 + best * (1 - u ** 2) * min(1, u * 5) + goal[i] * (1 - u ** 2) * (1 - min(1, u * 5))
        # Seen from the weapon itself, so that a blade that turns round with the arm does not also roll in the hand. The cut decides,
        # the moments around it follow.
        spins = [Matrix.Identity(3)]
        for a, b in zip(ways, ways[1:]):
            spins.append(Vector(a).rotation_difference(Vector(b)).to_matrix() @ spins[-1])
        flat = np.array([s.transposed() @ (Vector(g) - Vector(w) * Vector(g).dot(Vector(w))) for g, w, s in zip(goal, ways, spins)])
        flat /= np.maximum(np.linalg.norm(flat, axis=1, keepdims=True), 1e-4)
        one = Vector(flat[0]).normalized()
        two = Vector(ways[0]).cross(one).normalized()
        angle = np.unwrap(np.arctan2(flat @ np.array(two), flat @ np.array(one)))
        weight = share ** 2 + .015
        near = np.exp(-.5 * ((grid[:, None] - grid[None, :]) / .055) ** 2)
        angle = (near @ (angle[:, None] * weight) / (near @ weight))[:, 0]
        goal = np.array([s @ (one * math.cos(a) + two * math.sin(a)) for s, a in zip(spins, angle)])
        return lambda t: {**at(t), **dict(cut=tuple(np.interp(t, grid, goal[:, c]) for c in range(3)))}

    def clear(self, at, loop, kind, steps=240):
        """Keeps the weapon out of him. Where it would pass through the trunk, the head or a thigh, the hand carries it round, starting
        early and coming back late."""
        if kind not in getattr(self, "spans", {}):
            return at
        grid = np.linspace(0, 1, steps + 1)
        u = np.linspace(*self.spans[kind], 26)
        push = np.zeros((steps + 1, 5))            # Metres in the chest's own frame, then degrees of turn and height.
        h, was, left = self.head, 0, 0
        ring_ = (-1, 0, 1) if loop else (0,)
        near = sum(np.exp(-.5 * ((grid[:, None] - grid[None, :] + o) / .030) ** 2) for o in ring_)
        near /= near.max()
        poses = [at(t % 1 if loop else t) for t in grid]

        def moved(p, d):
            return {**p, **dict(rx=p["rx"] - d[0] / self.reach, ry=p["ry"] + d[1] / self.reach, rz=p["rz"] + d[2] / self.reach, ga=p["ga"] + d[3], ge=p["ge"] + d[4])}

        for _ in range(30):
            fix, left = np.zeros((steps + 1, 5)), 0
            for i, p in enumerate(poses):
                if p["g"] < .5:
                    continue
                q = moved(p, push[i])
                D = self.solve(q)
                at_ = lambda b, v: np.array(D[b] @ v)
                bars = [(at_("Hips", h["Hips"]), at_("Chest", h["Chest"]), .130), (at_("Chest", h["Chest"]), at_("Neck", h["Neck"]), .140), (at_("Head", h["Head"]), at_("Head", self.tail["Head"]), .10)]
                bars += [(at_("Thigh" + s, h["Thigh" + s]), at_("Thigh" + s, self.tail["Thigh" + s]), .075) for s in ("_L", "_R")]
                chest = np.array(D["Chest"].to_3x3())
                grip = np.array(self.grip)

                def deepest(d):
                    a, e = math.radians(q["ga"] + d[3]), math.radians(q["ge"] + d[4])
                    line = grip + chest @ d[:3] + np.array([math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)]) * (u - p["gs"])[:, None]
                    worst = 0
                    for a, b, r in bars:
                        ab = b - a
                        w = np.clip((line - a) @ ab / (ab @ ab), 0, 1)
                        worst = max(worst, float((r - np.linalg.norm(line - (a + ab * w[:, None]), axis=1)).max()))
                    return worst
                now = deepest(np.zeros(5))
                left = max(left, now)
                if now < .004:
                    continue
                # The smallest change that helps, counting ten centimetres of the hand like fourteen degrees of the blade. While it
                # cuts the blade keeps its line and only the hand gives way.
                free = 1 - .85 * math.exp(-.5 * ((grid[i] - .42) / .035) ** 2) * (not loop)
                scale = np.array([.10, .10, .10, 14 * free, 14 * free])
                slope = np.array([(deepest(np.eye(5)[c] * scale[c] * .15) - now) / .15 for c in range(5)])
                fix[i] = -slope / max(slope @ slope, 1e-5) * now * scale
                fix[i] *= min(1, .35 / max(np.abs(fix[i] / scale).max(), 1e-6))
            was = was or left
            if left < .008:
                break
            size = np.abs(fix / np.array([.1, .1, .1, 14, 14])).max(1)
            spread = near * size[None, :]                 # Every moment takes the correction of the neighbours that need it most.
            share = spread ** 3
            push += (share @ (fix / np.maximum(size[:, None], 1e-6))) / np.maximum(share.sum(1, keepdims=True), 1e-9) * spread.max(1)[:, None]
            push[:, :3] *= np.minimum(1, .20 / np.maximum(np.linalg.norm(push[:, :3], axis=1, keepdims=True), 1e-6))
            push[:, 3:] = np.clip(push[:, 3:], -50, 50)
        if np.abs(push).max() < .003:
            return at
        soft = sum(np.exp(-.5 * ((grid[:, None] - grid[None, :] + o) / .012) ** 2) for o in ring_)
        if loop:
            soft[:, -1] = 0
        held = soft @ push / soft.sum(1, keepdims=True)
        go = lambda t: moved(at(t), [float(np.interp(t, grid, held[:, c])) for c in range(5)])
        print(f"     {kind}: weapon was {was * 100:.0f} cm in the body, now {left * 100:.0f}; hand moved up to {np.linalg.norm(held[:, :3], axis=1).max() * 100:.0f} cm, blade turned up to {np.abs(held[:, 3:]).max():.0f} deg", flush=True)
        return go

    def settle(self, at, loop, steps=240, spread=.030):
        """Elbows that swing instead of snapping, and wrists that never turn over. The whole clip is read first. Where a hand holds a
        weapon the elbow may leave its usual place, out or in, if that lets the wrist stay easy; the best way through the whole clip is
        picked, not the best moment."""
        grid = np.linspace(0, 1, steps + 1)
        turns_round = (-1, 0, 1) if loop else (0,)

        def bell(width):
            near = sum(np.exp(-.5 * ((grid[:, None] - grid[None, :] + o) / width) ** 2) for o in turns_round)
            if loop:
                near[:, -1] = 0
            return near / near.sum(1, keepdims=True)

        # The second hand lets go early and slides, instead of jumping along the handle.
        slides = []
        for t in grid:
            self.slide = (0, 0)
            self.solve(at(t % 1 if loop else t))
            slides.append(self.slide)
        slides = np.array(slides)
        if slides[:, 1].max() > .05:
            wide = max(1, round(.03 * steps))
            low = np.array([slides[max(0, i - wide):i + wide + 1, 1].min() for i in range(steps + 1)])
            soft, firm = bell(.018), slides[:, 1] + 1e-3
            hold, place = soft @ low, (soft @ (slides[:, 0] * firm)) / (soft @ firm)
            loose_at = at
            at = lambda t: {**loose_at(t), **dict(al=float(np.interp(t, grid, place)), gl=float(np.interp(t, grid, hold)))}
        seen = {"l": [], "r": []}
        for t in grid:
            self.solve(at(t % 1 if loop else t))
            for k in "lr":
                seen[k].append((*self.arm[k], *self.need[k]))
        out = {}
        shifts = np.arange(-90, 91, 10)
        for k, tag in (("l", "_L"), ("r", "_R")):
            rows = seen[k]
            held = np.array([r[6] for r in rows])
            swivel = np.zeros(steps + 1)
            if held.max() > .5:
                cost = np.zeros((steps + 1, len(shifts)))
                for i, (pole, _, joint, goal, chest, shaft, tight) in enumerate(rows):
                    if tight < .05:
                        cost[i] = (shifts / 45.) ** 2
                        continue
                    way = (goal - joint).normalized()
                    base = chest @ pole
                    for j, a in enumerate(shifts):
                        D = {}
                        D["U"], D["Forearm" + tag], _ = self.limb("UpperArm" + tag, "Forearm" + tag, joint, goal, Quaternion(way, math.radians(float(a))) @ base, Vector((0, 1, 0)))
                        roll, tilt = self.wrist(*self.forearm(D, tag), shaft)
                        elbow = D["Forearm" + tag] @ self.head["Forearm" + tag]
                        inside = max(0, .12 - abs((chest.inverted() @ (elbow - joint)).x + self.head["UpperArm" + tag].x)) * 40        # Not through the ribs.
                        cost[i, j] = tight * ((roll - 15) / 60) ** 2 * (1 + (abs(roll) > 110) * 1.5) + (a / 75) ** 2 + inside
                walk = ((shifts[:, None] - shifts[None, :]) / 14.) ** 2 * .35
                lap = np.concatenate([cost, cost[1:], cost[1:]]) if loop else cost
                best, back = lap[0].copy(), []
                for row in lap[1:]:
                    total = best[:, None] + walk
                    back.append(total.argmin(0))
                    best = total.min(0) + row
                path = [int(best.argmin())]
                for b in reversed(back):
                    path.append(int(b[path[-1]]))
                path = shifts[np.array(path[::-1])].astype(float)
                swivel = path[steps:2 * steps + 1] if loop else path
            near = np.exp(-.5 * ((grid[:, None] - grid[None, :]) / spread) ** 2)
            if loop:
                near = sum(np.exp(-.5 * ((grid[:, None] - grid[None, :] + o) / spread) ** 2) for o in (-1, 0, 1))
                near[:, -1] = 0
            near /= near.sum(1, keepdims=True)
            swivel = near @ swivel
            ways = [r[1].normalized() for r in rows]
            poles = [Quaternion(chest.inverted() @ (goal - joint).normalized(), math.radians(float(a))) @ pole for (pole, _, joint, goal, chest, _s, _t), a in zip(rows, swivel)]
            spins = [Matrix.Identity(3)]
            for a, b in zip(ways, ways[1:]):
                spins.append(a.rotation_difference(b).to_matrix() @ spins[-1])
            if loop:
                calm = [p.normalized() for p in poles]
                calm = near @ np.array(calm)
                out[k + "q"] = PchipInterpolator(grid, calm)
            else:
                flat = np.array([s.transposed() @ (q.normalized() - w * q.normalized().dot(w)) for q, w, s in zip(poles, ways, spins)])
                weight = np.linalg.norm(flat, axis=1, keepdims=True) ** 2 + 1e-4
                calm = near @ (flat * weight) / (near @ weight)
                out[k + "q"] = PchipInterpolator(grid, np.array([s @ Vector(v).normalized() for s, v in zip(spins, calm)]))
        if not any(r[6] > .5 for k in "lr" for r in seen[k]):
            return at if loop else (lambda t: {**at(t), **{k + "q" + x: float(v) for k in "lr" for x, v in zip("xyz", out[k + "q"](min(max(t, 0), 1)))}})

        first = lambda t: {**at(t), **{k + "q" + x: float(v) for k in "lr" for x, v in zip("xyz", out[k + "q"](min(max(t, 0), 1)))}}
        turns = {"l": [], "r": []}
        for t in grid:                         # Now that the elbows are known: what is left for the wrists.
            D = self.solve(first(t))
            for k, tag in (("l", "_L"), ("r", "_R")):
                joint, goal, chest, shaft, tight = self.need[k]
                E = {}
                E["U"], E["Forearm" + tag], _ = self.limb("UpperArm" + tag, "Forearm" + tag, joint, goal, chest @ self.arm[k][0], Vector((0, 1, 0)))
                turns[k].append((*(self.wrist(*self.forearm(E, tag), shaft) if shaft else (0, 0)), tight))
        thins = dict(tw=bell(.021), dv=bell(.012))
        for k in "lr":
            x = np.array(turns[k])
            # A wrist at the end of its turn may only come back the way it went, unless staying there is worse.
            turns_of = x[:, 0][:, None] + np.array([-360, 0, 360])[None, :]
            bad = np.maximum(0, np.abs(turns_of) - 105) ** 2 / 900 * (x[:, 2:3] + .02)
            best, back = bad[0].copy(), []
            for i in range(1, steps + 1):
                total = best[:, None] + ((turns_of[i][None, :] - turns_of[i - 1][:, None]) / 26.) ** 2 * .25
                back.append(total.argmin(0))
                best = total.min(0) + bad[i]
            path = [int(best.argmin())]
            for b in reversed(back):
                path.append(int(b[path[-1]]))
            roll = turns_of[np.arange(steps + 1), path[::-1]]
            if loop:                           # A loop keeps to one side of the turn all the way round.
                mid = np.degrees(np.angle(np.sum(np.exp(1j * np.radians(x[:, 0])) * (x[:, 2] + 1e-6))))
                roll = mid + (x[:, 0] - mid + 180) % 360 - 180
            knee = lambda v, a, b: np.sign(v) * np.where(np.abs(v) < a, np.abs(v), a + (b - a) * np.tanh((np.abs(v) - a) / (b - a)))
            for name, v in (("tw", knee(roll, 85, 125)), ("dv", knee(x[:, 1], 40, 62))):
                w = x[:, 2] + 1e-3
                out[k + name] = (thins[name] @ (v * w)) / (thins[name] @ w)
        return lambda t: {**first(t), **{k + n: float(np.interp(t, grid, out[k + n])) for k in "lr" for n in ("tw", "dv")}}

    def free_arm(self, poses):
        """The arm that does not lead may never turn faster than an arm can. Where it would, the turn is spread over its neighbours."""
        chain = ("Shoulder_L", "UpperArm_L", "Forearm_L", "Hand_L")
        rest = ("Fingers_L", "Tips_L", "Thumb_L")
        n = len(poses)
        parts = {b: [] for b in chain[1:]}
        for D in poses:
            for a, b in zip(chain, chain[1:]):
                q = (D[a].to_3x3().inverted() @ D[b].to_3x3()).to_quaternion()
                if parts[b] and parts[b][-1].dot(q) < 0:
                    q.negate()
                parts[b].append(q)
        fast = np.zeros(n)
        for b in chain[1:]:
            q = np.array(parts[b])
            step = np.degrees(2 * np.arccos(np.clip(np.abs((q[1:] * q[:-1]).sum(1)), 0, 1)))
            fast[1:] = np.maximum(fast[1:], step)
            fast[:-1] = np.maximum(fast[:-1], step)
        need = np.array([fast[max(0, i - 4):i + 5].max() for i in range(n)])
        share = np.convolve(np.pad(np.clip((need - 24) / 16, 0, 1), 3, "edge"), np.ones(7) / 7, "valid")
        if share.max() <= 0:
            return
        i = np.arange(n)
        near = np.exp(-.5 * ((i[:, None] - i[None, :]) / 2.3) ** 2)
        near /= near.sum(1, keepdims=True)
        calm = {b: near @ np.array(parts[b]) for b in chain[1:]}
        for f, D in enumerate(poses):
            if share[f] <= 0:
                continue
            before = D["Hand_L"].copy()
            for a, b in zip(chain, chain[1:]):
                q = Quaternion(calm[b][f]).normalized()
                q = parts[b][f].slerp(q, float(share[f]))
                m = D[a].to_3x3() @ q.to_matrix()
                D[b] = about(D[a] @ self.head[b], (m @ D[a].to_3x3().inverted()).to_4x4()) @ D[a]
            for b in rest:
                D[b] = D["Hand_L"] @ before.inverted() @ D[b]

    def apply(self, D, at):
        for bone in self.rig.pose.bones:
            up = bone.parent.name if bone.parent else None
            if bone.name not in D:             # Hangs from its parent; the game moves it.
                D[bone.name] = D[up]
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
        if name.startswith(("Edge", "Colossus", "Swift", "Signhand")):
            at = body.clear(at, loop, next(k for k in ("Edge", "Colossus", "Swift", "Signhand") if name.startswith(k)))
            at = body.edge(at, loop)
        at = body.settle(at, loop)
        n = round(seconds * FPS)
        action = bpy.data.actions.new(name)
        action.use_fake_user = True
        rig.animation_data.action = action
        body.stretched, slack = 0.0, 0
        for b in rig.pose.bones:
            b.rotation_quaternion = (1, 0, 0, 0)
        speed = next((SPEED[k] for k in SPEED if name.endswith(k) or name == k + "Armed"), 0) if len(clips) > 30 else {"Walk": 1.35, "Run": 4.2}.get(name, 0)
        body.cloth = None
        for f in range(-(2 * n if loop else 40), 0):       # Let the coat find its swing before the first frame.
            body.drape(body.solve(at((f / n) % 1 if loop else 0)), speed)
        low, jump, last, first, seam = 9, 0, None, None, 0
        poses = []
        for f in range(n + 1):
            poses.append(body.solve(at((f / n) % 1 if loop else f / n)))
            slack = max([slack, *[(v, k, f) for k, v in body.slack.items() if v]]) if slack else max([(0, "", 0), *[(v, k, f) for k, v in body.slack.items() if v]])
            body.slack.clear()
        if not loop:
            body.free_arm(poses)
        for f, D in enumerate(poses):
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
        print(f"CLIP {name:8} {seconds:.2f}s {n + 1:3} frames  lowest foot {low * 1000:6.1f} mm  out of reach {body.stretched * 1000:5.1f} mm  seam {seam * 1000:4.1f} mm  fastest {jump * FPS:5.1f} m/s  handle in the palm {slack[0]:3.0f} deg {slack[1]} at {slack[2]}", flush=True)


def dressed(name):
    kind = next((k for k in ("Edge", "Colossus", "Swift", "Signhand", "Brawler") if name.startswith(k)), None)
    for o in bpy.data.objects:
        if o.name.startswith("Weapon"):
            o.hide_render = kind is None or not o.name.startswith("Weapon " + kind)
        elif o.name.startswith("Worn"):
            o.hide_render = True
        elif o.name == "Kian Pole":
            o.hide_render = kind is not None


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
        dressed(name)
        marks = (0, .17, .33, .5, .67, .83) if loop else (.06, .28, .37, .425, .52, .75) if name[-1].isdigit() or name.endswith(("Rush", "Heavy")) else (.1, .25, .4, .55, .75, 1)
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


def export(rig, out, name, simple=0):
    for o in list(bpy.data.objects):
        if o.type in ("LIGHT", "CAMERA") or o.name == "Studio":
            bpy.data.objects.remove(o, do_unlink=True)
    show(rig, "Idle" if "Idle" in bpy.data.actions else bpy.data.actions[0].name, 0)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=str(out / f"{name}.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False, bake_anim=True,
                             bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=simple, bake_anim_step=1,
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
    # How far each blow walks: the game moves the body by this curve, so that the feet stay where they are put.
    walks = {k: [round(at.travel(i / 24), 4) for i in range(25)] for k, (_, at, _l) in SETS[kind].items() if hasattr(at, "travel")}
    if walks:
        (out / "travel.json").write_text(json.dumps(walks))
    bpy.ops.wm.save_as_mainfile(filepath=str(out / f"{name.lower().replace(' ', '_')}_moves.blend"))
    export(rig, out, name, 1.0 if kind in ("citizen", "court") else .35 if FPS > 100 else 0)      # A crowd: keys that lie on a straight line between their neighbours are left out.


if __name__ == "__main__":
    main()
    sys.stdout.flush()
    os._exit(0)
