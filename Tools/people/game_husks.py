"""The three common enemies: sculpted around the shared skeleton, baked light, skinned.

  python Tools/people/game_husks.py raider|brute|needle POSED_BODY.npy OUT_FOLDER [picture size]

They follow the rule of the beings: black all over, and one light. All shapes are original.
"""
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.dirname(HERE)]
import bpy                                                                   # noqa: E402
import numpy as np                                                           # noqa: E402

import game_kian as G                                                        # noqa: E402
import human as H                                                            # noqa: E402
import rigging as R                                                          # noqa: E402
from sculpt_beings import add, bend, finish, glow, hide, lamp, rope, sheet   # noqa: E402
from sculpt_kit import Clay, ball, cracks, fbm, limb, noise                  # noqa: E402

A = np.array
BUILD = {"raider": ((1.0, 1.0, 1.02), 18000, "husk"), "brute": ((1.62, 1.55, 1.36), 22000, "brute"), "needle": ((.98, .98, 1.26), 18000, "needle")}


def places(p):
    j = {k: (A(a), A(b)) for k, (a, b) in R.joints(p).items()}
    bones, spots, _ = H.rig()
    for f in range(1, 6):
        for s in "LR":
            j[f"f{f}{s}"] = [H.joint(p, spots, bones[f"finger{f}-{k}.{s}"]["head"]) for k in (1, 2, 3)] + [H.joint(p, spots, bones[f"finger{f}-3.{s}"]["tail"])]
    return j


def legs(c, j, r, blend=.04):
    for s in ("_L", "_R"):
        a, b = j["Thigh" + s]
        k, d = j["Shin" + s]
        c.add(limb(a, b, r[0], r[1]), blend)
        c.add(limb(k, d, r[1] * .95, r[2]), blend * .7)
        c.add(ball(k + (0, -r[1] * .45, .01), (r[1] * .75, r[1] * .55, r[1] * .95)), blend * .4)
        c.add(ball(k * .62 + d * .38 + (0, r[1] * .42, 0), (r[1] * .80, r[1] * .85, r[1] * 2.0)), blend * .5)
        t = j["Toes" + s][1]
        side = 1 if s == "_L" else -1
        c.add(limb(d + (0, .03, -.02), (d + t) / 2 + (0, 0, .0), r[2] * 1.1, r[2] * .85), blend * .5)
        for x in (-.045, 0, .045):
            e = t + (x * 1.15 * r[2] / .03 * .8 + .004 * side, -.035 + abs(x) * .5, -.002)
            c.add(limb((d * .35 + t * .65) + (x * .6, 0, .008), e, r[2] * .55, r[2] * .22), .012)


def arms(c, j, r, blend=.03, claws=1.0, thin=.012, skip=()):
    for s in ("_L", "_R"):
        a, b = j["UpperArm" + s]
        e, w = j["Forearm" + s]
        c.add(limb(j["Shoulder" + s][0] + (0, .02, 0), a, r[0] * .9, r[0]), blend * 1.4)
        c.add(ball(a, (r[0] * 1.15,) * 3), blend)
        c.add(limb(a, b, r[0] * .85, r[1]), blend)
        c.add(limb(e, w, r[1] * 1.05, r[2]), blend * .8)
        c.add(ball(e * .75 + w * .25, (r[1] * 1.1,) * 3), blend * .6)
        if s in skip:
            continue
        c.add(limb(w, j["Hand" + s][1], r[2] * .95, r[2] * 1.05), blend * .4)
        for f in range(1, 6):
            q = j[f"f{f}{s[1]}"]
            tip = q[3] + (q[3] - q[2]) * claws
            for m, n, u, v in ((q[0], q[1], 1.25, 1.1), (q[1], q[2], 1.1, .95), (q[2], tip, .95, .18)):
                c.add(limb(m, n, thin * u, thin * v), .006)


def rags(name, points, width, seed, mat, n=46, flat=(1, 0, 0)):
    path = bend(points, n)

    def f(u, w):
        i = np.minimum((u * (n - 1)).astype(int), n - 1)
        return path[i] + np.outer((w - .5) * width * (1 - .4 * u), flat) + np.outer(.014 * np.sin(u * 11 + w * 5 + seed) * u, (.3, 1, 0))
    return sheet(name, f, n, 14, mat, .004, lambda u, w, p: noise(p, .030, seed) * .5 + noise(p, .010, seed + 3) * .25 + 2.0 * np.clip(u - .62, 0, 1) + 3 * np.clip(np.abs(w - .5) - .40, 0, 1) > .70)


def raider(j):
    """A scavenger the dark hollowed out. It wears what it stole, tied on with rope, and its face is a door left ajar."""
    skin = hide("Husk", (.012, .011, .011), .62, bump=.9, scale=110, pale=(.045, .042, .040))
    cloth = hide("Rag", (.014, .013, .013), .86, bump=.8, scale=300, pale=(.045, .041, .038))
    iron = hide("Old iron", (.020, .018, .017), .46, .7, bump=.7, scale=90, pale=(.10, .085, .070))
    hips, chest, neck, head = j["Hips"][0], j["Chest"][0], j["Chest"][1], j["Head"][0]
    c = Clay((-.62, -.60, -.01), (.62, .42, 2.02), .0062)
    legs(c, j, (.068, .046, .030))
    c.add(ball(hips + (0, .01, .02), (.115, .085, .080)), .04)
    c.add(limb(hips, chest, .072, .070), .05)
    c.add(limb(chest, neck - (0, 0, .10), .078, .100), .05)
    c.add(ball(chest + (0, -.015, .16), (.135, .098, .165)), .04)
    for k in range(5):
        z = chest[2] + .26 - .045 * k
        c.both(lambda s: limb((s * .022, -.115, z), (s * .125, -.045, z - .030), .0095, .0095), .008)
        c.both(lambda s: limb((s * .125, -.045, z - .030), (s * .110, .060, z + .005), .0095, .007), .008)
    for k in range(7):       # Spine knuckles.
        z = hips[2] + .05 + .075 * k
        c.add(ball((0, .085 + .02 * math.sin(k * .55), z), (.018, .022, .020)), .012)
    c.add(limb(neck - (0, 0, .05), head + (0, -.02, .02), .042, .040), .03)
    c.add(ball(head + (0, -.020, .090), (.078, .095, .110)), .03)
    c.add(limb(head + (0, -.075, .06), head + (0, -.090, -.015), .046, .026), .03)
    arms(c, j, (.050, .034, .024), claws=1.7, thin=.0105)
    c.cut(limb(head + (.018, -.125, .150), head + (-.004, -.130, .010), .0065, .0045), .006)      # The door left ajar.
    c.both(lambda s: ball(head + (s * .040, -.100, .085), (.022, .020, .013), (0, s * 14, 0)), .012, True)
    finish(c, "Raider", skin, lambda v: .0042 * fbm(v * [1, 1, .4], .035, 4, 3) - .0040 * cracks(v, .060, 8, (1, 1, 2.0)), 1)
    c = Clay(tuple(head + (-.05, -.16, -.02)), tuple(head + (.05, -.04, .19)), .0028)
    c.add(limb(head + (.018, -.098, .148), head + (-.004, -.104, .012), .0052, .0038), .004)
    finish(c, "Light", glow("Ajar", (1, .38, .08), 9))
    # Hood, shoulder cloth and a pack of doors' iron.
    def hood(u, w):
        a = (w - .5) * 2 * math.radians(148)
        r = .112 + .030 * u + .012 * np.sin(a * 5 + u * 7) * u
        z = .205 - .33 * u ** 1.3 + .03 * np.cos(a) * (1 - u)
        front = np.where(np.abs(a) > 2.2, .02, 0)
        top = np.minimum(1, u / .16) ** .5
        return head + np.stack([np.sin(a) * r * (.45 + .65 * np.sqrt(u)) * top, np.cos(a) * r * (.45 + .75 * np.sqrt(u)) * top - .012 - front, z], 1) + np.outer(.010 * fbm(np.stack([a, u * 3, u * 0], 1), .5, 3, 4), (1, 1, 0))
    sheet("Hood", hood, 60, 90, cloth, .005, lambda u, w, p: noise(p, .05, 3) * .4 + noise(p, .014, 5) * .25 + 3 * np.clip(u - .82, 0, 1) > .62)
    for k in range(13):
        a = math.radians(-170 + 28 * k)
        x, y = math.sin(a) * .125, math.cos(a) * .095 - .01
        z = neck[2] - .02
        rags("Mantle", [(x, y, z), (x * 1.55, y * 1.5, z - .08), (x * 1.75, y * 1.8, z - .20), (x * 1.70, y * 1.9, z - .30 - .06 * (k % 3))], .095, k, cloth, flat=(math.cos(a), -math.sin(a), 0))
    for k in range(12):
        a = math.radians(-165 + 30 * k)
        x, y, z = math.sin(a) * .125, math.cos(a) * .100 + .01, hips[2] + .075
        rags("Skirt", [(x, y, z), (x * 1.25, y * 1.3, z - .14), (x * 1.35, y * 1.45, z - .30), (x * 1.42, y * 1.5, z - .42 - .07 * (k % 3))], .090, 30 + k, cloth, flat=(math.cos(a), -math.sin(a), 0))
    for k in range(4):
        q = np.linspace(0, 2 * math.pi, 50)
        z = hips[2] + .070 + .016 * k
        rope("Rope", np.stack([np.sin(q) * (.128 + .002 * k), np.cos(q) * .102 + .010, z + .008 * np.sin(q * 2 + k)], 1), .0080, cloth, 7)
    q = np.linspace(0, 1, 40)
    rope("Sling", bend([neck + (.10, .02, -.02), (.05, -.125, chest[2] + .22), (-.09, -.115, chest[2] + .06), (-.12, .04, hips[2] + .13)], 40), .0095, cloth, 7)
    for k, (x, z, w, h, t) in enumerate(((.02, .20, .085, .17, 5), (-.07, .10, .055, .13, -12), (.09, .06, .050, .11, 17))):      # Lock plates on its back.
        a = math.radians(t)

        def plate(u, v, x=x, z=z, w=w, h=h, a=a, k=k):
            px, pz = (u - .5) * 2 * w, (v - .5) * 2 * h
            return np.stack([x + px * math.cos(a) - pz * math.sin(a), .125 + .012 * k - .9 * px ** 2 + .004 * noise(np.stack([px, pz, px * 0], 1), .05, k), chest[2] + z + px * math.sin(a) + pz * math.cos(a)], 1)
        sheet("Plate", plate, 16, 22, iron, .014, lambda u, v, p, k=k: ((u - .5) ** 2 * 1.2 + (v - .62) ** 2 * 3 < .012) | (noise(p, .03, k) * .3 + np.maximum(abs(u - .5), abs(v - .5)) > .60))
    return j["Head"][1][2]


def brute(j):
    """A furnace that kept walking after the house around it burned. The fire is still in, behind the grate."""
    skin = hide("Slag", (.013, .012, .012), .66, bump=1.0, scale=50, pale=(.060, .055, .052))
    iron = hide("Kiln iron", (.020, .018, .017), .50, .6, bump=.8, scale=60, pale=(.11, .09, .075))
    hips, chest, neck, head = j["Hips"][0], j["Chest"][0], j["Chest"][1], j["Head"][0]
    c = Clay((-1.05, -.95, -.01), (1.05, .80, 2.75), .0100)
    legs(c, j, (.190, .140, .100), .07)
    c.add(ball(hips + (0, .02, .03), (.29, .23, .19)), .08)
    c.add(ball((0, .0, chest[2] - .02), (.33, .30, .34)), .10)
    c.add(ball((0, .06, chest[2] + .34), (.44, .33, .34)), .10)
    c.both(lambda s: ball((s * .20, -.17, chest[2] + .38), (.22, .13, .17), (6, 0, 0)), .06)
    c.both(lambda s: ball((s * .20, .28, chest[2] + .40), (.22, .14, .26)), .06)
    c.add(limb(neck - (0, 0, .12), head + (0, -.06, -.02), .15, .12), .08)
    c.add(ball(head + (0, -.07, .02), (.120, .130, .125)), .05)
    arms(c, j, (.160, .135, .105), .06, claws=.25, thin=.040)
    c.both(lambda s: ball(j["Forearm_L"][0] * (s, 1, 1) * .45 + j["Forearm_L"][1] * (s, 1, 1) * .55, (.150, .165, .150)), .05)
    gate = A([0, -.285, chest[2] - .04])
    c.cut(ball(gate, (.150, .16, .175)), .03)
    finish(c, "Brute", skin, lambda v: .0100 * fbm(v * [1, 1, .7], .09, 5, 3) - .0120 * np.clip(cracks(v, .16, 8) - .25, 0, 1) + .004 * fbm(v, .02, 2, 5), 1)
    c = Clay((-.17, -.34, chest[2] - .22), (.17, -.02, chest[2] + .13), .0060)
    c.add(ball(gate + (0, .10, 0), (.135, .060, .155)), .02)
    finish(c, "Light", glow("Fire", (1, .30, .05), 7), lambda v: .018 * fbm(v, .05, 3, 2))
    q = np.linspace(0, 2 * math.pi, 60)
    for r, t in ((1.0, .021), (1.13, .017)):
        rope("Frame", np.stack([np.sin(q) * .155 * r, np.full(60, -.300) + .10 * np.sin(q) ** 2 * r * .6, gate[2] + np.cos(q) * .180 * r], 1), t, iron, 10)
    for k in range(5):
        x = -.10 + .05 * k
        h = .180 * math.sqrt(max(.05, 1 - (x / .155) ** 2))
        rope("Bar", bend([(x, -.292, gate[2] - h), (x * 1.04, -.325, gate[2]), (x, -.292, gate[2] + h)], 14), .0115, iron, 8)
    def helm(u, w):       # No face: a stove lid with three vents.
        a, b = (w - .5) * 2 * math.radians(168), u * 1.75
        q = head + np.stack([np.sin(a) * np.sin(b) * .165, -.085 - np.cos(a) * np.sin(b) * .175, .025 + np.cos(b) * .165], 1)
        return q + np.outer(.004 * noise(q, .05, 2), (1, -1, 1))
    sheet("Helm", helm, 60, 120, iron, .016, lambda u, w, p: (np.abs((w - .5) * 2 * 168) < 4 + 0 * u) & (u > .42) & (u < .80) | (np.abs(np.abs((w - .5) * 2 * 168) - 19) < 3.5) & (u > .48) & (u < .76))
    ember = Clay(tuple(head + (-.10, -.24, -.10)), tuple(head + (.10, -.10, .10)), .005)
    ember.add(ball(head + (0, -.170, .045), (.066, .036, .046)), .01)
    finish(ember, "Light", bpy.data.materials["Fire"])
    for k in range(9):       # An apron of oven plates.
        a = math.radians(-100 + 25 * k)
        def flap(u, v, a=a, k=k):
            t = a + (u - .5) * .50
            r = .305 + .05 * v + .010 * (k % 2)
            q = np.stack([np.sin(t) * r, .02 - np.cos(t) * r * .84, hips[2] + .06 - v * (.42 + .05 * (k % 3))], 1)
            return q + np.outer(.006 * noise(q, .06, k), (1, 1, 0))
        sheet("Flap", flap, 14, 26, iron, .014, lambda u, v, p, k=k: noise(p, .05, k) * .3 + 1.9 * np.clip(v - .70, 0, 1) + np.abs(u - .5) * .4 > .62)
    for k, (x, y, h, r) in enumerate(((.17, .34, .50, .062), (-.12, .36, .33, .050), (.03, .42, .24, .040))):       # Flues in the back.
        z = chest[2] + .46
        path = bend([(x, y - .06, z), (x * 1.05, y, z + h * .5), (x * 1.18, y + .03, z + h)], 24)
        rope("Flue", path, r, iron, 18, lambda t: 1 + .10 * (np.abs(t - .97) < .04) + .08 * (np.abs(t - .5) < .03))
        rope("Mouth", path[-3:] + (0, 0, .004), r * .72, skin, 14)
    for s in (1, -1):
        def pad(u, w, s=s):
            a, b = (u - .5) * 2.5, (w - .5) * 2.1
            q = j["UpperArm_L"][0] * (s, 1, 1) + np.stack([s * np.cos(a) * np.cos(b) * .235, np.sin(b) * .235, np.sin(a) * .215 + .05], 1)
            return q + np.outer(.010 * noise(q, .08, 4), (s, 0, 1))
        sheet("Pauldron", pad, 30, 30, iron, .024, lambda u, w, p: noise(p, .07, 6) * .35 + 1.25 * np.maximum(abs(u - .5), abs(w - .5)) > .62)
        for k in range(3):
            q2 = np.linspace(0, 2 * math.pi, 40)
            a, b = j["Forearm_L"][0] * (s, 1, 1), j["Forearm_L"][1] * (s, 1, 1)
            d = (b - a) / np.linalg.norm(b - a)
            e1 = np.cross(d, (0, 0, 1.))
            e1 /= np.linalg.norm(e1)
            e2 = np.cross(d, e1)
            m = a + (b - a) * (.45 + .17 * k)
            r = .158 - .012 * k
            rope("Band", m + np.outer(np.cos(q2) * r, e1) + np.outer(np.sin(q2) * r, e2), .015, iron, 8)
    lamp(gate + (0, -.10, 0), (1, .38, .10), 9, .08)
    return head[2] + .20


def needle(j):
    """The Court's seamstress of last things. One arm has become its needle, and a thread of cold light runs down it."""
    skin = hide("Lacquer", (.010, .011, .013), .34, bump=.4, scale=150, pale=(.040, .044, .052))
    cloth = hide("Veil", (.011, .012, .014), .80, bump=.7, scale=360, pale=(.034, .037, .043))
    steel = hide("Needle steel", (.030, .032, .036), .24, .9, bump=.25, scale=200, pale=(.13, .14, .16))
    hips, chest, neck, head = j["Hips"][0], j["Chest"][0], j["Chest"][1], j["Head"][0]
    c = Clay((-.62, -.70, -.01), (.62, .42, 2.52), .0070)
    legs(c, j, (.056, .038, .024), .03)
    c.add(ball(hips + (0, .01, .02), (.100, .078, .085)), .04)
    c.add(limb(hips, chest, .056, .050), .05)
    c.add(limb(chest, neck - (0, 0, .10), .056, .078), .05)
    c.add(ball(chest + (0, -.01, .26), (.115, .085, .175)), .04)
    for k in range(6):
        z = chest[2] + .36 - .046 * k
        c.both(lambda s: limb((s * .016, -.098, z), (s * .100, -.045, z - .040), .0075, .0065), .007)
    c.add(limb(neck - (0, 0, .06), head + (0, -.01, .02), .034, .032), .025)
    c.add(ball(head + (0, -.020, .100), (.066, .082, .135)), .03)
    c.add(limb(head + (0, -.070, .04), head + (0, -.080, -.060), .030, .010), .03)
    arms(c, j, (.040, .027, .019), claws=1.9, thin=.0088, skip=("_R",))
    c.cut(limb(head + (0, -.115, .190), head + (0, -.112, .000), .0045, .0045), .005)
    finish(c, "Needle", skin, lambda v: .0022 * fbm(v * [1, 1, .3], .04, 3, 3) - .0026 * cracks(v, .110, 8, (1, 1, 3.0)), 1)
    cold = (.50, .74, 1)
    c = Clay(tuple(head + (-.03, -.14, -.03)), tuple(head + (.03, -.04, .22)), .0028)
    c.add(limb(head + (0, -.093, .188), head + (0, -.092, .002), .0040, .0040), .004)
    finish(c, "Light", glow("Cold thread", cold, 9))
    e, w = j["Forearm_R"]
    d = (w - e) / np.linalg.norm(w - e)
    tip = w + d * .95
    rope("Lance", bend([e + d * .12, w + d * .10, w + d * .55, tip], 60), .030, steel, 14, lambda t: (1 - t) ** .75 * (1 + .25 * np.exp(-((t - .22) / .04) ** 2)) + .02)
    up = np.cross(d, (1, 0, 0))
    up /= np.linalg.norm(up)
    q = np.linspace(0, 1, 90)
    rope("Thread", w[None] + d[None] * (q * .80 + .02)[:, None] + np.outer(np.cos(q * 34) * (.034 * (1 - q) + .004), up) + np.outer(np.sin(q * 34) * (.034 * (1 - q) + .004), np.cross(d, up)), .0026, bpy.data.materials["Cold thread"], 5)
    for k in range(5):       # Spare needles stand in the shoulders like a pincushion.
        for s in (1, -1):
            a = j["UpperArm_L"][0] * (s, 1, 1) + (s * (-.03 + .018 * k), .03 - .02 * k, .03)
            way = A([s * (.15 + .16 * k), .22 - .10 * k, 1.0])
            rope("Pin", np.linspace(a, a + way / np.linalg.norm(way) * (.30 - .035 * abs(k - 2)), 8), .0052, steel, 7, lambda t: 1.0 - .8 * t)
    def veil(u, w):
        a = (w - .5) * 2 * math.radians(150)
        r = (.088 + .012 * np.sqrt(u) + .15 * np.clip(u - .25, 0, 1) ** 1.3) * (1 + .10 * np.sin(a * 7 + u * 3) * u) * np.minimum(1, u / .12) ** .5
        return head + np.stack([np.sin(a) * r, np.cos(a) * r * 1.02 - .012, .255 - .70 * u ** 1.25 - .02 * (1 - np.cos(a)) * (1 - u)], 1)
    sheet("Veil", veil, 80, 100, cloth, .0035, lambda u, w, p: noise(p, .06, 3) * .4 + noise(p, .016, 5) * .25 + 2.2 * np.clip(u - .72, 0, 1) > .60)
    for k in range(16):
        a = math.radians(-176 + 23.4 * k)
        x, y, z = math.sin(a) * .100, math.cos(a) * .085 + .01, hips[2] + .10
        rags("Train", [(x, y, z), (x * 1.35, y * 1.4, z - .24), (x * 1.75, y * 1.9 + .02, z - .60), (x * 2.0, y * 2.3 + .05, z - .92 - .06 * (k % 3))], .078, 60 + k, cloth, 60, (math.cos(a), -math.sin(a), 0))
    return head[2] + .26


def main():
    kind, body, out = sys.argv[1], sys.argv[2], sys.argv[3]
    size = int(sys.argv[4]) if len(sys.argv) > 4 and sys.argv[4].isdigit() else 2048
    os.makedirs(out, exist_ok=True)
    G.OUT = out
    label = {"raider": "Raider", "brute": "Brute", "needle": "Needle"}[kind]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scale, budget, _ = BUILD[kind]
    p = np.load(body) * A(scale)
    height = {"raider": raider, "brute": brute, "needle": needle}[kind](places(p))
    made = [o for o in bpy.data.objects if o.type == "MESH"]
    if "--look" in sys.argv:
        from look import portrait
        portrait(os.path.join(out, label + "_look.png"), (0, 0, height * .5), height * 2.7, 28, (520, 640), samples=14, span=height, lens=70)
        return
    lights = [o for o in made if any(m and m.name in ("Ajar", "Fire", "Cold thread") for m in o.data.materials)]
    cloths = [o for o in made if o not in lights and o.name.split(".")[0] in ("Hood", "Mantle", "Skirt", "Veil", "Train")]
    solid = [o for o in made if o not in lights and o not in cloths]
    pairs = []
    for name, group, share in (("Body", solid, .70), ("Cloth", cloths, .30)):
        if group:
            high, low = G.joined("High " + name, group), G.joined(label + " " + name, group, ("SOLIDIFY",) if name == "Cloth" else ())
            G.slim(low, int(budget * share))
            pairs.append((low, high))
    lows = [a for a, _ in pairs]
    G.unwrap(lows)
    for o in made:
        o.hide_render = True
    images, mat = G.bake(pairs, label, size, .010, .035)
    lin = lambda i: G.pixels(i)[..., :3]
    ao = np.clip(lin(images["AO"])[..., :1] * 1.15, 0, 1)
    c = lin(images["DIFFUSE"])
    G.save(label + "_Color.jpg", c * (.55 + .45 * ao))
    G.save(label + "_Normal.png", lin(images["NORMAL"]))
    G.save(label + "_ORM.jpg", np.concatenate([ao, lin(images["ROUGHNESS"])[..., :1], ao * 0 + (.0 if kind == "raider" else .15)], -1))
    fire = G.joined(label + " Light", lights)
    G.slim(fire, 900)
    colour = {"raider": (1, .38, .08), "brute": (1, .30, .05), "needle": (.50, .74, 1)}[kind]
    m = glow(label + " Light", colour, 8)
    fire.data.materials.clear()
    fire.data.materials.append(m)
    fire.data.polygons.foreach_set("material_index", np.zeros(len(fire.data.polygons), np.int32))
    mat.name = label + " Body"
    n, link = mat.node_tree.nodes, mat.node_tree.links.new
    for x in [x for x in n if x.type == "TEX_IMAGE"]:
        n.remove(x)
    s = n["Principled BSDF"]
    for file, socket, data in ((label + "_Color.jpg", "Base Color", False), (label + "_ORM.jpg", "Roughness", True), (label + "_Normal.png", "Normal", True)):
        i = n.new("ShaderNodeTexImage")
        i.image = bpy.data.images.load(os.path.join(out, file))
        if data:
            i.image.colorspace_settings.name = "Non-Color"
        if socket == "Roughness":
            part = n.new("ShaderNodeSeparateColor")
            link(i.outputs[0], part.inputs[0])
            link(part.outputs[1], s.inputs[socket])
            link(part.outputs[2], s.inputs["Metallic"])
        elif socket == "Normal":
            b = n.new("ShaderNodeNormalMap")
            link(i.outputs[0], b.inputs["Color"])
            link(b.outputs[0], s.inputs[socket])
        else:
            link(i.outputs[0], s.inputs[socket])
    _, _, g = H.load()
    rig = R.skeleton(label + " Rig", p)
    wear = R.Skin(p, {i for k in ("body", "helper-tights") for f in g[k] for i, _ in f})
    pieces = lows + [fire]
    for o in pieces:
        wear.wear(o, rig, "Head" if o is fire and kind == "raider" else "Spine" if o is fire and kind == "brute" else None)
    for o in list(bpy.data.objects):
        if o not in pieces and o is not rig:
            bpy.data.objects.remove(o, do_unlink=True)
    print("GAME TRIANGLES", sum(G.tris(o) for o in pieces), "HEIGHT", round(height, 2), flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, f"{kind}_game_v01.blend"))


main()
sys.stdout.flush()
os._exit(0)
