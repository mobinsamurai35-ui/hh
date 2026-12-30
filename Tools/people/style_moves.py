"""What each way of fighting does with its own weapon. Names in the game: Edge1.., EdgeRush, EdgeStance, EdgeWalk, EdgeRun and so on.

The weapon hangs on the Pole bone: its grip is GRIP metres up the pole. ga turns it to the left, ge lifts its point.
"""
GRIP = .62


def make(H):
    """H is animate_human: its poses, its keyed blows and its gaits."""
    P, pose, blow_of, wave, armed, step_of, between, SPEED = H.P, H.pose, H.blow_of, H.wave, H.armed, H.recorded_gait, H.between, H.SPEED
    out = {}

    def feet(kind, far):
        """R: the back foot comes through. L: the front foot lunges and the back one is dragged. J: both leave the ground."""
        if kind == "R" and far > 1.3:             # A dash: the foot left behind leaves the ground before the leg runs out.
            return ((0, .015, .24, 6, 0), (.24, .015, .24, 6, 30), (.33, .015, .24, 6, 46), (.56, .03, far - .44, 18, 36), (.76, .03, far - .44, 18, 24), (1, .015, far + .24, 6, 0)), \
                   ((0, .02, -.20, 34, 0), (.17, .02, -.20, 40, 20), (.40, .05, far + .22, 4, 0), (.74, .05, far + .22, 4, 0), (.98, .02, far - .20, 34, 0))
        if kind == "L" and far > 1.3:
            return ((0, .015, .24, 6, 0), (.21, .015, .24, 6, 10), (.41, .03, far + .44, 4, 0), (.78, .03, far + .44, 4, 0), (1, .015, far + .24, 6, 0)), \
                   ((0, .02, -.20, 34, 0), (.20, .02, -.20, 36, 30), (.27, .02, -.20, 36, 46), (.49, .04, far - .40, 30, 38), (.84, .04, far - .40, 32, 20), (1, .02, far - .20, 34, 0))
        if kind == "R":
            return ((0, .015, .24, 6, 0), (.70, .015, .24, 6, 34), (.94, .015, far + .24, 6, 0)), \
                   ((0, .02, -.20, 34, 0), (.20, .02, -.20, 40, 12), (.40, .05, far + .20, 4, 0), (.72, .05, far + .20, 4, 0), (.97, .02, far - .20, 34, 0))
        if kind == "J":
            return ((0, .015, .24, 6, 0), (.17, .015, .24, 6, 40), (.405, .03, far + .36, 6, 0), (.84, .03, far + .36, 6, 0), (1, .015, far + .24, 6, 0)), \
                   ((0, .02, -.20, 34, 0), (.19, .04, -.20, 26, 44), (.415, .06, far - .34, 18, 28), (.84, .06, far - .34, 28, 22), (1, .02, far - .20, 34, 0))
        return ((0, .015, .24, 6, 0), (.21, .015, .24, 6, 6), (.41, .03, far + .44, 4, 0), (.78, .03, far + .44, 4, 0), (1, .015, far + .24, 6, 0)), \
               ((0, .02, -.20, 34, 0), (.30, .02, -.20, 36, 22), (.50, .04, far - .36, 30, 38), (.84, .04, far - .36, 32, 20), (1, .02, far - .20, 34, 0))

    def strike(seconds, rest, coil, held, mid, hit, past, settle, far, kind="R", late=.80):
        keys = ((0, rest), (.17, coil), (.285, held), (.36, mid), (.42, hit), (.52, past), (.65, settle), (late, between(settle, rest, .55)), (1, rest))
        return blow_of(seconds, keys, ((0, 0), (.20, .03 * far), (.31, .20 * far), (.42, .80 * far), (.53, .95 * far), (1, far)), *feet(kind, far))

    def more(p, **k):
        """Adds to a pose instead of replacing it."""
        return {**p, **{n: p[n] + v for n, v in k.items()}}

    def guard(name, rest, hold, breath=1.0):
        out[name + "Stance"] = (2.4, lambda t: more(rest, px=.012 * wave(t, 1, .1), pz=-.010 * wave(t), pp=.8 * wave(t), cp=-1.6 * breath * wave(t), hw=3 * wave(t, 1, -.2), hp=1.0 * wave(t),
                                                    rz=.014 * wave(t, 1, -.1), lz=.012 * wave(t, 1, -.16), ga=3 * wave(t, 1, -.15), ge=2.5 * wave(t)), True)
        out[name + "Walk"] = armed(step_of("08_01", twist=(.9, .7, .7), speed=SPEED["Walk"], lean=(6, 3, 3, -8), sink=.055), hold)
        out[name + "Run"] = armed(step_of("35_22", twist=(-1.1, 1, .1), speed=SPEED["Run"], lean=(11, 6, 5, -18), sink=.050, waves=9), {**hold, **dict(ga=hold["ga"] - 4, ge=hold["ge"] + 8)})

    legs = dict(lfy=-.24, rfy=.20, rfw=34)
    two = dict(g=1, b=1, gs=GRIP, bs=-.17)
    one = dict(g=1, b=0, gs=GRIP)

    # ------------------------------------------------------------ Ronin: one long blade, both hands. Nothing wasted.
    rest = pose(**legs, **two, pz=-.105, pp=7, pw=-20, sp=4, cp=4, cw=-8, hw=26, hp=-9, rx=-.12, ry=-.50, rz=-.50, re=.7, ga=6, ge=36)
    guard("Edge", rest, dict(ga=236, ge=-24, x=.27, y=.0, z=-.82))
    high = P(rest, px=-.05, py=.07, pz=-.13, pw=-46, sw=-14, cw=-28, pp=2, cp=-2, sp=0, hw=80, hp=-6, rx=.12, ry=-.16, rz=.40, re=1.2, ga=-158, ge=46)
    through = P(rest, px=.05, py=-.12, pz=-.19, pw=16, sw=8, cw=8, pp=15, cp=11, hw=-26, hp=-18, rx=-.10, ry=-.78, rz=-.12, re=.8, ga=-2, ge=4)
    low = P(rest, px=.06, py=-.12, pz=-.215, pw=44, sw=18, cw=32, pp=15, cp=13, hw=-82, hp=-14, rx=-.38, ry=-.42, rz=-.50, re=.7, ga=112, ge=-26)
    out["Edge1"] = strike(1.10, rest, high, more(high, pw=-6, cw=-5, hw=9, pz=-.015, ga=-10), P(between(high, through, .5), rx=.10, ry=-.60, rz=.30, ga=-72, ge=40), through, low, more(low, pw=4, cw=3, hw=-6, ga=10), 1.0)
    dig = more(low, pw=8, cw=8, hw=-12, pz=-.03, ga=30, ge=-4)
    rising = P(rest, px=-.03, py=-.12, pz=-.13, pw=4, sw=0, cw=-6, pp=8, cp=3, hw=4, hp=-10, rx=.02, ry=-.80, rz=.02, re=.8, ga=-4, ge=22)
    open_ = P(rest, px=-.06, py=-.10, pz=-.10, pw=-30, sw=-16, cw=-32, pp=3, cp=-4, hw=64, hp=-4, rx=.44, ry=-.40, rz=.40, re=1.1, ga=-118, ge=44)
    out["Edge2"] = strike(1.10, rest, dig, more(dig, pw=6, cw=5, hw=-9, pz=-.02, ga=8), P(between(dig, rising, .5), rx=-.22, ry=-.68, rz=-.24, ga=66, ge=-12), rising, open_, more(open_, pw=-4, hw=5, ga=-8), .85)
    aim = P(rest, px=-.06, py=.13, pz=-.21, pw=-62, sw=-16, cw=-26, pp=8, cp=4, hw=100, hp=-10, rx=.10, ry=.16, rz=-.26, re=1.0, ga=2, ge=3)
    lunge = P(rest, px=.04, py=-.16, pz=-.27, pw=-6, sw=6, cw=10, pp=20, cp=10, hw=-6, hp=-26, rx=-.16, ry=-.95, rz=-.02, re=.5, ga=0, ge=1)
    out["Edge3"] = strike(1.25, rest, aim, more(aim, py=.03, pz=-.03, pw=-5, hw=6), P(between(aim, lunge, .45), rx=.0, ry=-.30, rz=-.18, ga=1, ge=2), lunge, more(lunge, pz=-.02, pp=2), more(lunge, pz=-.01, ry=.04), 1.6, "L", .84)
    # The last cut leaves from the left hip, as if from a sheath: stillness, then he is already past.
    hip = P(rest, b=1, px=.04, py=.10, pz=-.28, pw=52, sw=16, cw=26, pp=16, cp=10, hw=-86, hp=-22, rx=-.52, ry=-.10, rz=-.46, re=.6, ga=178, ge=-14)
    flash = P(rest, b=0, px=.0, py=-.16, pz=-.25, pw=8, sw=2, cw=2, pp=16, cp=8, hw=-10, hp=-18, rx=.02, ry=-.92, rz=-.06, re=.6, ga=14, ge=3, lx=.30, ly=.22, lz=-.62)
    wide = P(rest, b=0, px=-.04, py=-.14, pz=-.24, pw=-44, sw=-16, cw=-32, pp=12, cp=5, hw=86, hp=-12, rx=.72, ry=-.34, rz=.06, re=.7, ga=-116, ge=8, lx=.40, ly=.30, lz=-.55)
    out["Edge4"] = strike(1.55, rest, hip, more(hip, pz=-.02, pw=4, hw=-5), P(between(hip, flash, .5), b=.4, rx=-.30, ry=-.66, rz=-.24, ga=98, ge=-4), flash, wide, more(wide, pw=-5, hw=6, ga=-10), 2.4, "L", .86)
    out["EdgeRush"] = strike(1.10, rest, hip, hip, P(between(hip, flash, .5), b=.4, rx=-.30, ry=-.66, rz=-.24, ga=98, ge=-4), flash, wide, more(wide, ga=-10), 1.9, "R", .84)

    # ------------------------------------------------------------ Titan: the weight does the work, he only decides where it goes.
    haft = dict(g=1, b=1, gs=.70, bs=-.38)
    rest = pose(**{**legs, **haft}, pz=-.12, pp=8, pw=-22, sp=5, cp=6, cw=-10, hw=30, hp=-12, lfx=.05, rfx=.06, rx=.16, ry=-.26, rz=-.10, re=.9, ga=-166, ge=42)
    guard("Colossus", rest, dict(ga=-168, ge=44, x=.18, y=-.16, z=-.14), 1.6)
    wind = P(rest, px=-.08, py=.08, pz=-.24, pw=-72, sw=-20, cw=-36, pp=10, cp=4, hw=122, hp=-10, rx=.44, ry=.10, rz=-.30, re=.9, ga=-196, ge=2)
    sweep = P(rest, px=.07, py=-.12, pz=-.25, pw=22, sw=8, cw=6, pp=17, cp=10, hw=-32, hp=-20, rx=-.02, ry=-.84, rz=-.26, re=.7, ga=2, ge=-4)
    gone = P(rest, px=.12, py=-.08, pz=-.23, pw=74, sw=24, cw=42, pp=13, cp=8, hw=-124, hp=-8, rx=-.50, ry=-.26, rz=-.10, re=.7, ga=158, ge=14)
    out["Colossus1"] = strike(1.75, rest, wind, more(wind, pw=-6, cw=-5, hw=10, pz=-.02, ga=-10), P(between(wind, sweep, .5), rx=.36, ry=-.62, rz=-.30, ga=-88, ge=-2), sweep, gone, more(gone, pw=8, hw=-8, ga=16, ge=6), 1.15, "R", .84)
    back = more(gone, pw=10, cw=6, hw=-14, pz=-.03, ga=22, ge=-10)
    lift = P(rest, px=-.05, py=-.12, pz=-.17, pw=0, sw=-2, cw=-6, pp=8, cp=0, hw=10, hp=-10, rx=.02, ry=-.84, rz=-.02, re=.8, ga=-2, ge=20)
    shoulder = P(rest, px=-.09, py=-.04, pz=-.13, pw=-52, sw=-20, cw=-38, pp=2, cp=-6, hw=96, hp=-2, rx=.48, ry=-.16, rz=.36, re=1.1, ga=-158, ge=50)
    out["Colossus2"] = strike(1.80, rest, back, more(back, pw=5, cw=4, hw=-8, ga=8), P(between(back, lift, .5), rx=-.36, ry=-.62, rz=-.28, ga=84, ge=-14), lift, shoulder, more(shoulder, pw=-4, ga=-8), 1.0, "R", .84)
    heave = P(rest, py=.08, pz=-.26, pp=16, sp=8, cp=6, pw=-14, cw=-10, hw=22, hp=-20, rx=.12, ry=-.10, rz=-.20, re=1.0, ga=-172, ge=20)
    above = P(rest, py=.06, pz=.10, pp=-10, sp=-12, cp=-18, pw=-6, cw=-4, hw=8, hp=20, rx=.0, ry=-.06, rz=.74, re=1.1, ga=-178, ge=48)
    fall = P(rest, py=-.06, pz=.02, pp=8, sp=2, cp=-2, pw=0, cw=0, hw=0, hp=-6, rx=-.04, ry=-.62, rz=.50, re=1.0, ga=0, ge=72)
    quake = P(rest, py=-.12, pz=-.42, pp=32, sp=19, cp=20, pw=2, cw=2, hw=-2, hp=-42, rx=-.10, ry=-.74, rz=-.60, re=.8, ga=0, ge=-26)
    for name, far, how in (("Colossus3", 1.0, "J"), ("ColossusRush", 2.0, "J")):
        out[name] = blow_of(2.2 if far < 1.5 else 1.7, ((0, rest), (.12, heave), (.27, above), (.31, more(above, pz=.02, ga=-4)), (.372, fall), (.42, quake), (.50, more(quake, pz=-.03, pp=3)), (.70, more(quake, pz=-.01)), (.88, between(quake, rest, .5)), (1, rest)),
                            ((0, 0), (.15, .05), (.42, far * .92), (.50, far), (1, far + .04)), *feet(how, far))

    # ------------------------------------------------------------ Phantom: two short blades. A hand is always already leaving.
    rest = pose(**legs, **one, pz=-.14, pp=13, pw=-14, sp=8, cp=8, cw=-6, hw=18, hp=-22, rx=.10, ry=-.42, rz=-.46, re=.9, ga=58, ge=26, lx=.06, ly=-.52, lz=-.34, le=.9, lc=30, lt=-10)
    guard("Swift", rest, dict(ga=-196, ge=-8, x=.30, y=.10, z=-.78))
    r0 = P(rest, px=-.04, pz=-.17, pw=-40, sw=-12, cw=-26, hw=68, rx=.46, ry=-.04, rz=.02, ga=-120, ge=24, lx=.0, ly=-.50, lz=-.30)
    r1 = P(rest, px=.04, py=-.12, pz=-.19, pw=14, sw=6, cw=10, hw=-22, pp=18, rx=-.02, ry=-.88, rz=-.10, re=.7, ga=4, ge=4, lx=.26, ly=-.18, lz=-.48)
    r2 = P(rest, px=.05, py=-.12, pz=-.19, pw=38, sw=16, cw=28, hw=-72, pp=16, rx=-.42, ry=-.46, rz=-.30, ga=104, ge=-10, lx=.42, ly=.02, lz=-.46)
    l0 = P(r2, pw=46, cw=32, hw=-86, lx=.50, ly=-.02, lz=.06, lc=34, le=1.1)
    l1 = P(rest, px=-.04, py=-.12, pz=-.19, pw=-16, sw=-6, cw=-10, hw=24, pp=18, lx=-.02, ly=-.90, lz=-.08, le=.7, lc=34, rx=.26, ry=-.16, rz=-.50, ga=40, ge=14)
    l2 = P(rest, px=-.05, py=-.12, pz=-.19, pw=-38, sw=-16, cw=-28, hw=72, pp=16, lx=-.42, ly=-.46, lz=-.34, lc=34, rx=.44, ry=.04, rz=-.44, ga=-30, ge=10)
    out["Swift1"] = strike(.66, rest, r0, r0, between(r0, r1, .55), r1, r2, r2, .75)
    out["Swift2"] = strike(.66, rest, l0, l0, between(l0, l1, .55), l1, l2, l2, .60, "L")
    b0 = P(l2, pw=34, sw=14, cw=30, hw=-66, rx=-.46, ry=-.36, rz=.10, ga=150, ge=12, lx=.20, ly=-.30, lz=-.40)
    b1 = P(rest, px=-.03, py=-.12, pz=-.18, pw=-4, sw=-4, cw=-6, hw=10, pp=16, rx=.10, ry=-.88, rz=.04, ga=2, ge=8, lx=.24, ly=-.20, lz=-.46)
    b2 = P(rest, px=-.05, py=-.10, pz=-.17, pw=-40, sw=-14, cw=-30, hw=74, pp=12, rx=.62, ry=-.32, rz=.14, ga=-112, ge=16, lx=.10, ly=-.44, lz=-.30)
    out["Swift3"] = strike(.68, rest, b0, b0, between(b0, b1, .55), b1, b2, b2, .70)
    x0 = P(rest, pz=-.24, pp=22, sp=12, cp=16, pw=0, cw=0, hw=0, hp=-34, rx=-.30, ry=-.40, rz=-.06, ga=112, ge=30, lx=-.26, ly=-.46, lz=-.12, lc=34)
    x1 = P(rest, py=-.10, pz=-.15, pp=10, sp=2, cp=0, pw=0, cw=0, hw=0, hp=-10, rx=.18, ry=-.84, rz=.0, ga=-10, ge=10, lx=.18, ly=-.84, lz=.0, lc=34)
    x2 = P(rest, py=-.08, pz=-.11, pp=4, sp=-4, cp=-10, pw=0, cw=0, hw=0, hp=6, rx=.72, ry=-.16, rz=.12, ga=-108, ge=14, lx=.72, ly=-.16, lz=.12, lc=34)
    out["Swift4"] = strike(.76, rest, x0, x0, between(x0, x1, .5), x1, x2, x2, .85, "L")
    # Out of sight for one turn: low, once round, and both points arrive together.
    s0 = P(rest, pz=-.34, pp=24, pw=-58, sw=-18, cw=-32, hw=104, hp=-30, rx=.40, ry=.18, rz=-.40, ga=-150, ge=-8, lx=-.10, ly=-.48, lz=-.30, lc=34)
    s1 = P(rest, pz=-.10, pp=10, pw=-230, sw=-10, cw=-14, hw=30, rx=.34, ry=-.40, rz=-.16, ga=-280, ge=6, lx=.34, ly=-.40, lz=-.16, lc=34)
    s2 = P(rest, py=-.16, pz=-.28, pp=22, pw=-360, cw=0, hw=0, hp=-28, rx=.04, ry=-.95, rz=-.06, re=.5, ga=-362, ge=2, lx=.04, ly=-.95, lz=-.06, le=.5, lc=34)
    s3 = more(s2, pz=-.03, pp=3)
    end = P(rest, pw=-374, ga=-302)
    for name, far in (("Swift5", 2.2), ("SwiftRush", 2.8)):
        out[name] = blow_of(1.10, ((0, rest), (.15, s0), (.22, s0), (.33, s1), (.42, s2), (.54, s3), (.70, s2), (.86, between(s2, end, .5)), (1, end)), ((0, 0), (.20, .08), (.42, far * .90), (.52, far), (1, far + .03)),
                            ((0, .015, .24, 6, 0), (.20, .015, .24, -40, 40), (.40, .05, far + .40, -352, 0), (.80, .05, far + .40, -352, 0), (1, .015, far + .27, -354, 0)),
                            ((0, .02, -.20, 34, 0), (.16, .04, -.20, 60, 20), (.37, .06, far - .30, 390, 20), (.84, .06, far - .30, 392, 34), (1, .02, far - .17, 394, 0)))

    # ------------------------------------------------------------ Berserker: iron over the knuckles.
    fist = dict(lc=62, rc=62, g=0, b=0)
    rest = pose(**legs, **fist, pz=-.13, pp=11, pw=-20, sp=7, cp=8, cw=-8, hw=26, hp=-18, rx=.06, ry=-.42, rz=-.10, re=.5, lx=.04, ly=-.56, lz=-.06, le=.5)
    out["BrawlerStance"] = (1.5, lambda t: more(rest, pz=-.016 * wave(t, 2), px=.016 * wave(t), pp=1.2 * wave(t, 2, .1), rz=.02 * wave(t, 2, -.1), lz=.02 * wave(t, 2, .15), hw=2 * wave(t)), True)
    for name, base in (("BrawlerWalk", step_of("08_01", twist=(.9, .7, .7), speed=SPEED["Walk"], lean=(9, 4, 4, -12), sink=.070)), ("BrawlerRun", step_of("35_22", twist=(-1.1, 1, .1), speed=SPEED["Run"], lean=(12, 7, 5, -20), sink=.055, waves=9, arms=1.15))):
        seconds, at, loop = base
        out[name] = (seconds, (lambda at, walks: lambda t: {**at(t), **dict(lc=62, rc=62), **(dict(lx=.08, ly=-.46 + .05 * wave(t), lz=-.16, rx=.08, ry=-.40 - .05 * wave(t), rz=-.18, le=.5, re=.5) if walks else {})})(at, name == "BrawlerWalk"), loop)
    j0 = P(rest, px=-.02, pz=-.15, pw=6, cw=8, hw=-10, lx=.16, ly=-.26, lz=-.16)
    j1 = P(rest, px=.04, py=-.10, pz=-.16, pw=-34, sw=-10, cw=-20, hw=62, pp=14, lx=-.10, ly=-1.0, lz=.02, le=.4, lt=30, rx=.06, ry=-.32, rz=-.02)
    out["Brawler1"] = strike(.80, rest, j0, j0, between(j0, j1, .5), j1, more(j1, ly=.06), between(j1, rest, .5), .70, "L", .82)
    c0 = P(rest, px=-.05, py=.05, pz=-.19, pw=-52, sw=-16, cw=-30, hw=92, rx=.24, ry=.06, rz=-.10, lx=.0, ly=-.48, lz=.0)
    c1 = P(rest, px=.06, py=-.16, pz=-.21, pw=34, sw=14, cw=26, hw=-68, pp=18, cp=10, rx=-.16, ry=-1.0, rz=.02, re=.5, lx=.08, ly=-.26, lz=-.02)
    out["Brawler2"] = strike(.84, rest, c0, more(c0, pw=-5, hw=5), between(c0, c1, .5), c1, more(c1, pw=5, cw=4, hw=-8, ry=.06, rx=-.05), between(c1, rest, .4), .90, "L", .82)
    u0 = P(rest, px=.05, pz=-.30, pp=20, pw=44, sw=14, cw=28, hw=-76, hp=-28, lx=.30, ly=-.04, lz=-.74, rx=.02, ry=-.40, rz=.0)
    u1 = P(rest, px=-.03, py=-.12, pz=-.06, pp=0, sp=-4, cp=-8, pw=-22, sw=-10, cw=-20, hw=48, hp=4, lx=-.06, ly=-.66, lz=.34, le=.7, rx=.06, ry=-.26, rz=-.10)
    u2 = P(u1, pz=-.03, pw=-34, cw=-28, hw=66, cp=-13, lz=.62, ly=-.46)
    out["Brawler3"] = strike(.92, rest, u0, more(u0, pz=-.02), P(between(u0, u1, .5), ly=-.62, lz=-.36), u1, u2, more(u2, pz=-.02), .70, "R", .82)
    h0 = P(rest, py=.08, pz=-.20, pp=8, pw=-20, rx=.12, ry=-.10, rz=.10, lx=.12, ly=-.14, lz=.10)
    h1 = P(rest, py=.06, pz=.18, pp=-10, sp=-12, cp=-18, pw=0, cw=0, hw=0, hp=18, rx=-.12, ry=-.04, rz=.84, re=1.1, lx=-.12, ly=-.04, lz=.84, le=1.1)
    h2 = P(rest, py=-.04, pz=.04, pp=10, sp=2, cp=0, pw=0, cw=0, hw=0, hp=-10, rx=-.16, ry=-.70, rz=.50, re=1.0, lx=-.16, ly=-.70, lz=.50, le=1.0)
    h3 = P(rest, py=-.12, pz=-.40, pp=34, sp=20, cp=20, pw=0, cw=0, hw=0, hp=-44, rx=-.16, ry=-.80, rz=-.40, re=.8, lx=-.16, ly=-.80, lz=-.40, le=.8)
    for name, far, long in (("Brawler4", 1.1, 1.35), ("BrawlerRush", 2.2, 1.25)):
        out[name] = blow_of(long, ((0, rest), (.12, h0), (.27, h1), (.31, h1), (.37, h2), (.42, h3), (.52, more(h3, pz=-.03, pp=3)), (.68, h3), (.86, between(h3, rest, .5)), (1, rest)),
                            ((0, 0), (.15, .05), (.42, far * .92), (.50, far), (1, far + .03)), *feet("J", far))

    # ------------------------------------------------------------ Shinobi: a short straight blade, and a hand that never stops writing.
    seal = dict(lx=-.10, ly=-.50, lz=-.06, le=.8, lc=8, lt=-24)
    rest = pose(**{**legs, **one, **seal}, pz=-.11, pp=8, pw=-26, sp=4, cp=4, cw=-12, hw=36, hp=-10, rx=.26, ry=-.10, rz=-.46, re=.8, ga=-28, ge=22)
    guard("Signhand", rest, dict(ga=238, ge=-18, x=.28, y=.02, z=-.79))
    k0 = P(rest, **seal, px=.03, pz=-.15, pw=30, sw=12, cw=24, hw=-56, rx=-.42, ry=-.34, rz=.04, ga=146, ge=16)
    k1 = P(rest, px=-.02, py=-.12, pz=-.17, pw=-6, cw=-6, hw=10, pp=13, rx=.10, ry=-.88, rz=.0, re=.7, ga=2, ge=6, lx=.10, ly=-.36, lz=-.30)
    k2 = P(rest, px=-.05, py=-.10, pz=-.16, pw=-42, sw=-14, cw=-28, hw=74, pp=10, rx=.62, ry=-.30, rz=.08, ga=-110, ge=12, lx=-.02, ly=-.50, lz=-.10)
    out["Signhand1"] = strike(.92, rest, k0, k0, between(k0, k1, .5), k1, k2, k2, .80)
    t0 = P(rest, px=-.05, py=.08, pz=-.20, pw=-56, sw=-14, cw=-24, hw=90, rx=.16, ry=.18, rz=-.24, ga=0, ge=3, lx=-.06, ly=-.62, lz=.0)
    t1 = P(rest, px=.05, py=-.16, pz=-.24, pw=22, sw=10, cw=18, hw=-46, pp=19, rx=-.12, ry=-1.0, rz=-.02, re=.5, ga=0, ge=1, lx=.30, ly=.08, lz=-.50)
    out["Signhand2"] = strike(.96, rest, t0, t0, P(between(t0, t1, .45), ga=0, ge=2), t1, more(t1, pz=-.01), more(t1, ry=.05), 1.15, "L", .82)
    m2 = P(rest, py=-.14, pz=-.22, pw=-364, sw=-4, cw=-10, hw=16, pp=14, rx=.30, ry=-.80, rz=-.08, ga=-370, ge=2, lx=-.04, ly=-.70, lz=.10, lc=0, lt=-60)
    m1 = P(rest, pz=-.12, pw=-190, sw=-8, cw=-18, hw=24, rx=.52, ry=-.50, rz=-.10, ga=-250, ge=4)
    m0 = P(rest, pz=-.25, pp=14, pw=-30, sw=-8, cw=-14, hw=40, rx=-.30, ry=-.36, rz=-.20, ga=60, ge=0, lx=-.12, ly=-.46, lz=.04)
    out3 = P(rest, pw=-386, ga=-388)
    for name, far in (("Signhand3", 1.2), ("SignhandRush", 2.1)):
        out[name] = blow_of(1.20, ((0, rest), (.15, m0), (.24, m0), (.34, m1), (.42, m2), (.53, more(m2, pw=-10, ga=-34)), (.68, more(m2, pw=-10, ga=-40)), (.86, between(more(m2, pw=-10, ga=-30), out3, .6)), (1, out3)),
                            ((0, 0), (.20, .06), (.42, far * .90), (.52, far), (1, far + .02)),
                            ((0, .015, .24, 6, 0), (.21, .015, .24, -60, 34), (.40, .05, far + .36, -352, 0), (.80, .05, far + .36, -352, 0), (1, .015, far + .26, -354, 0)),
                            ((0, .02, -.20, 34, 0), (.17, .04, -.20, 60, 24), (.38, .06, far - .30, 390, 20), (.84, .06, far - .30, 392, 30), (1, .02, far - .18, 420, 0)))
    return out
