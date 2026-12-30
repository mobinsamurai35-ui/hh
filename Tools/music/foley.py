"""The sound effects of Lamplit, built in layers the way a foley stage would: what touches first, what the thing is made of, what it
weighs, what is left in the air. Several takes of everything. python3 foley.py OUTDIR [keys]"""
import sys, os, wave, zlib
import numpy as np
from scipy.signal import butter, sosfilt, sosfiltfilt, fftconvolve
R = 44100
g = np.random.default_rng(1)
T = lambda s: np.arange(round(s * R)) / R
U = lambda a, b: g.uniform(a, b)


def noise(s): return g.standard_normal(round(s * R))
def band(x, lo, hi, order=2): return sosfilt(butter(order, [max(20, lo), min(hi, 20500)], 'band', fs=R, output='sos'), x)
def low(x, hz, order=2): return sosfilt(butter(order, hz, fs=R, output='sos'), x)
def high(x, hz, order=2): return sosfilt(butter(order, hz, 'high', fs=R, output='sos'), x)
def unit(x): return x / (np.abs(x).max() + 1e-9)
def drive(x, k): return np.tanh(x * k) / np.tanh(k)


def lay(*parts, tail=0.0):
    """(sound, start, gain) ... on one tape."""
    n = max(round(at * R) + len(x) for x, at, _ in parts) + round(tail * R); y = np.zeros(n)
    for x, at, k in parts: i = round(max(0, at) * R); y[i:i + len(x)] += x * k * U(.78, 1.22)
    return y


def env(n, *pts):
    p = np.array(pts, float); return np.interp(np.arange(n) / R, p[:, 0], p[:, 1])


def wander(n, hz, depth=1.0):
    m = max(4, int(n / R * hz) + 4); y = np.interp(np.linspace(0, m - 2, n), np.arange(m), g.standard_normal(m)); return 1 + depth * y


def sweep(x, hz, q=1.2):
    """Noise through a band that moves: hz is a curve as long as x."""
    f = 2 * np.sin(np.pi * np.minimum(hz, R * .22) / R); l = b = 0.0; out = np.empty(len(x)); d = 1 / q
    for i in range(len(x)):
        l += f[i] * b; h = x[i] - l - d * b; b += f[i] * h; out[i] = b
    return out


def modes(s, freqs, amps, decays, strike=None):
    """A struck body: each part of it rings at its own pitch for its own time."""
    t = T(s); y = np.zeros(len(t))
    for f, a, d in zip(freqs, amps, decays):
        if f < 19000: y += a * np.exp(-t / d) * np.sin(2 * np.pi * f * t + U(0, 6.28))
    if strike is not None: y = fftconvolve(y, strike)[:len(t)]
    return y


def steel(s, base, bright=1.0, ring=1.0, n=22):
    """A bar of steel, free at both ends, a little uneven: no two parts agree, so it grinds instead of singing."""
    k = np.arange(1, n + 1); f = base * ((2 * k + 1) / 3.0) ** 2 / (1 + .012 * k * k) * g.normal(1, .012, n)
    f = np.concatenate([f, f * g.normal(1, .006, n)]); a = np.tile(np.exp(-((np.log2(f[:n] / (2600 * bright))) / 1.5) ** 2) + .15 / k, 2) * g.uniform(.4, 1, 2 * n)
    d = ring * .55 / (1 + (f / 2400) ** 1.1) * g.uniform(.6, 1.4, 2 * n)
    return unit(modes(s, f, a, d, noise(.0016) * np.linspace(1, 0, round(.0016 * R))))


def scrape(s, base, rough, bright=1.0):
    """Edge dragged on edge: hundreds of tiny catches, each ringing the same steel."""
    n = round(s * R); hits = np.zeros(n); i = 0
    while i < n: hits[i] = g.normal() * U(.3, 1); i += int(R / (rough * U(.5, 1.6)))
    body = steel(.16, base, bright, .18); y = fftconvolve(hits, body)[:n]; return unit(y + .25 * band(noise(s), 3500, 12000))


def thump(f0, f1, s, k=2.0):
    t = T(s); f = f1 + (f0 - f1) * np.exp(-t * 34); y = np.sin(2 * np.pi * np.cumsum(f) / R) * np.exp(-t / (s * .24)); y[:24] *= np.linspace(0, 1, 24)
    return drive(y, k)


def click(hz, s=.012, q=1.0): n = round(s * R); return unit(band(noise(s + .004), hz * .6, hz * 1.7)[:n] * np.exp(-np.linspace(0, 7 * q, n)))


def grains(s, rate, lo, hi, size=(.001, .006), shape=None, q=.5):
    """Many small breaks: grit, bark, fibres, ash."""
    n = round(s * R); y = np.zeros(n + R // 10); i = 0.0
    while i < n:
        r = rate * (shape(i / n) if shape else 1); i += R / max(r, 1) * g.exponential(1)
        if i >= n: break
        m = round(U(*size) * R); f = np.exp(U(np.log(lo), np.log(hi))); t = np.arange(m) / R
        y[int(i):int(i) + m] += (np.sin(2 * np.pi * f * t + U(0, 6)) * q + g.standard_normal(m) * (1 - q)) * np.exp(-np.linspace(0, 6, m)) * U(.2, 1) ** 2
    return unit(band(y, lo * .7, min(hi * 1.8, 19000)))[:n]


def crack(size=1.0):
    """Something dry gives way."""
    y = lay(*[(click(U(900, 4200), U(.004, .016)), U(0, .028) * size, U(.3, 1)) for _ in range(int(5 + 5 * size))])
    b = modes(.12, [U(260, 420), U(600, 900), U(1300, 2100)], [1, .6, .35], [.018 * size, .012, .008]); return unit(lay((y, 0, 1), (b, 0, .7)))


def wet(s, k=14):
    """Bubbles and skin."""
    parts = []
    for _ in range(k):
        m = U(.010, .05); t = T(m); f = U(180, 900) * np.exp(t * U(4, 22)); parts.append((np.sin(2 * np.pi * np.cumsum(f) / R) * np.hanning(len(t)), U(0, s - m), U(.2, 1)))
    y = lay(*parts); return unit(y + .5 * low(noise(len(y) / R), 900)[:len(y)] * np.exp(-np.linspace(0, 5, len(y))))


def air(s, f0, f1, peak=.45, q=1.1, power=2.2, flutter=.25, hiss=.35):
    """Something passes: the pitch comes up as it nears, falls as it leaves, and the air is never smooth."""
    n = round(s * R); u = np.linspace(0, 1, n); e = np.where(u < peak, (u / peak) ** power, ((1 - u) / (1 - peak)) ** (power * .75)) * np.clip(wander(n, 34, flutter), .1, 2)
    hz = f0 + (f1 - f0) * np.exp(-((u - peak) / .22) ** 2); y = sweep(noise(s)[:n], hz * wander(n, 9, .06), q)
    return unit(y * e + hiss * high(noise(s)[:n], 3800) * e ** 2.2 * .5)


def song(s, f0, f1, peak=.45, width=.045):
    """The thin note an edge draws out of the air."""
    n = round(s * R); u = np.linspace(0, 1, n); hz = (f0 + (f1 - f0) * np.exp(-((u - peak) / .16) ** 2)) * wander(n, 12, .02); jit = low(noise(s)[:n], 90) * 60
    y = np.sin(2 * np.pi * np.cumsum(hz * (1 + width * unit(jit))) / R) + .35 * np.sin(4 * np.pi * np.cumsum(hz) / R); return unit(y * np.exp(-((u - peak) / .17) ** 2) * wander(n, 40, .3))


_rooms = {}
def room(x, s=.9, k=.16, bright=5200, pre=.012):
    """The street answers."""
    key = (round(s, 2), bright)
    if key not in _rooms:
        r = np.random.default_rng(7); n = round(s * R); t = np.arange(n) / R; h = r.standard_normal(n) * 10 ** (-3 * t / s); h = sosfilt(butter(1, [160, bright], 'band', fs=R, output='sos'), h)
        for d in (.011, .019, .031, .044, .068): h[round(d * R)] += r.choice([-1, 1]) * np.abs(h).max() * 2.2
        _rooms[key] = h / np.sqrt((h ** 2).sum())
    y = np.concatenate([x, np.zeros(round(s * R))]); w = fftconvolve(y, _rooms[key])[:len(y)]; p = round(pre * R); y[p:] += w[:-p] * k; return y


def done(x, peak, fade=.02, start=.0008, weight=.75):
    x = np.asarray(x, float); deep = sosfiltfilt(butter(2, 140, fs=R, output='sos'), x); rest = x - deep          # Weight is felt, not heard over everything: no more of it than of the thing itself.
    share = np.sqrt((deep ** 2).sum() / ((rest ** 2).sum() + 1e-12)); x = rest + deep * min(1, weight / max(share, 1e-6)); e = np.abs(x); lim = e.max() * 10 ** (-62 / 20); last = np.nonzero(e > lim)[0]; x = x[:last[-1] + 1] if len(last) else x
    x = high(x, 28); a = round(start * R); x[:a] *= np.linspace(0, 1, a); m = min(len(x) // 3, round(fade * R)); x[-m:] *= np.linspace(1, 0, m) ** 2; return x / np.abs(x).max() * peak


# ------------------------------------------------------------ Feet and coat
def step(kind):
    k = U(.85, 1.15); roll = U(.045, .075)
    heel = lay((click(U(1500, 2300) * k, .010), 0, .55), (modes(.09, [U(170, 215), U(340, 420), U(760, 900)], [1, .5, .3], [.016, .011, .007]), 0, .8), (thump(130 * k, 62, .11, 1.4), 0, .8))
    toe = lay((band(noise(.07), 700, 5200) * np.hanning(round(.07 * R)), 0, .28), (thump(105, 58, .07, 1.2), 0, .35))
    creak = band(noise(.09), 380, 1300) * np.clip(wander(round(.09 * R), 70, .8), 0, 3) * np.hanning(round(.09 * R))      # Boot leather.
    if kind == 'step': y = lay((heel, 0, 1), (toe, roll, .8), (grains(.13, 420, 1800, 9000), .004, .30), (creak, .02, .10))
    if kind == 'step_stone': y = lay((heel, 0, 1.05), (modes(.16, [U(620, 760), U(1500, 1750), U(2900, 3400)], [.5, .4, .2], [.024, .016, .009]), 0, .45), (toe, roll, .7), (grains(.10, 260, 2500, 11000), .01, .18))
    if kind == 'step_grass': y = lay((thump(95, 50, .12, 1.2), 0, .7), (grains(.22, 900, 1500, 9500, (.002, .010), lambda u: np.exp(-((u - .25) / .25) ** 2), .15), 0, .75), (band(noise(.16), 300, 1700) * np.hanning(round(.16 * R)), .01, .35))
    if kind == 'step_wet': y = lay((heel, 0, .75), (toe, roll, .6), (wet(.16, 16), .006, .42), (grains(.26, 300, 1800, 8000, (.003, .014), lambda u: (1 - u) ** 2, .75), .02, .30), (high(noise(.09), 2600) * np.exp(-T(.09) * 42), .002, .30))
    return done(room(y, .5 if kind != 'step_grass' else .3, .10 if kind != 'step_grass' else .03), .8)


def cloth():
    s = U(.20, .36); n = round(s * R); e = np.hanning(n) ** .7 * np.clip(wander(n, 26, .55), 0, 3); flap = lay(*[(low(noise(.030), 700) * np.hanning(round(.030 * R)), U(.02, s - .05), U(.3, 1)) for _ in range(g.integers(1, 4))])
    return done(lay((band(noise(s)[:n], 420, 3600) * e, 0, .8), (band(noise(s)[:n], 3600, 9000) * e ** 2, 0, .22), (unit(flap), 0, .5)), .6)


# ------------------------------------------------------------ Through the air
def swing(kind):
    k = U(.92, 1.08)
    if kind == 'swing_blade': y = lay((air(.27 * k, 500, 2700 * k, .46, 1.5, 3), 0, .9), (song(.27 * k, 900, 2300 * k, .46), 0, .16), (air(.32 * k, 180, 620, .42, .9, 2), 0, .5))
    if kind == 'swing_blade_heavy': y = lay((air(.46 * k, 260, 1900 * k, .52, 1.4, 3.4), 0, 1), (song(.46 * k, 520, 1500 * k, .52), 0, .22), (air(.52 * k, 90, 330, .5, .9, 2.4), 0, .8), (cloth(), .05, .25))
    if kind == 'swing_short': y = lay((air(.15 * k, 900, 4300 * k, .45, 1.6, 2.6, .2, .6), 0, 1), (song(.15 * k, 1900, 3900 * k, .45), 0, .10), (air(.17 * k, 260, 900, .4), 0, .35))
    if kind == 'swing_great': y = lay((air(.72 * k, 70, 420 * k, .60, 1.0, 3.0, .35, .15), 0, 1.1), (air(.60 * k, 140, 980, .62, 1.1, 4), .06, .55), (thump(70, 38, .5, 1.2) * env(round(.5 * R), (0, 0), (.16, 1), (.5, 0)), .16, .6), (steel(.5, 95, .35, .5), .02, .06), (cloth(), .1, .3))
    if kind == 'swing_fist': y = lay((air(.17 * k, 180, 1150 * k, .5, .9, 2.4, .3, .2), 0, 1), (cloth()[:round(.16 * R)], .01, .5))
    if kind == 'swing_claw': y = lay(*[(air(.20 * k, 600 + 250 * i, 2100 + 500 * i, .4 + .05 * i, 1.7, 2.6), .016 * i, .6) for i in range(3)], (grains(.18, 260, 500, 3000), .02, .22))
    if kind == 'swing': y = lay((air(.34 * k, 260, 1500 * k, .48, 1.1), 0, 1), (air(.36 * k, 120, 430, .45), 0, .6), (cloth(), .03, .3))
    if kind == 'swing_heavy': y = lay((air(.55 * k, 150, 1000 * k, .55, 1.1, 3), 0, 1), (air(.60 * k, 70, 300, .52), 0, .9), (cloth(), .08, .35))
    if kind == 'dodge': y = lay((air(.38 * k, 160, 900, .35, .9, 1.6, .4, .2), 0, .8), (cloth(), 0, .8), (cloth(), .11, .6), (thump(90, 48, .12, 1.2), .24, .45), (grains(.16, 500, 1600, 8000), .25, .25))
    return done(room(y, .4, .05), .75)


# ------------------------------------------------------------ Into something. The husks are ash over dry wood over something that is still wet.
def bite(size=1.0): return click(U(3200, 5200), .008 * size)
def fibres(s): return grains(s, 1500, 900, 7000, (.0012, .006), lambda u: np.exp(-((u - .2) / .28) ** 2) + .05, .3)


def hit(kind):
    k = U(.92, 1.08); ash = grains(.42, 700, 1200, 7000, (.002, .012), lambda u: (1 - u) ** 2.5, .12)
    if kind == 'hit_blade': y = lay((bite(), 0, .9), (steel(.25, 420 * k, 1.1, .22), 0, .34), (scrape(.10, 520 * k, 2400), .004, .34), (fibres(.17), .006, .85), (crack(.8), .012, .5), (wet(.16, 9), .03, .45), (thump(150 * k, 58, .22, 2.4), .002, .95), (ash, .03, .3))
    if kind == 'hit_blade_heavy': y = lay((bite(1.4), 0, 1), (steel(.4, 300 * k, 1, .32), 0, .36), (scrape(.18, 380 * k, 1900), .006, .42), (fibres(.30), .008, .95), (crack(1.6), .016, .8), (crack(1.2), .07, .5), (wet(.28, 18), .04, .6), (thump(140 * k, 44, .42, 3), .002, 1.25), (ash, .05, .42))
    if kind == 'hit_short': y = lay((bite(.7), 0, .9), (steel(.14, 720 * k, 1.3, .13), 0, .26), (fibres(.09), .003, .9), (wet(.08, 5), .012, .4), (thump(190 * k, 82, .11, 2), .001, .65), (ash[:round(.2 * R)], .02, .2))
    if kind == 'hit_great': y = lay((click(1500, .02), 0, .9), (steel(.7, 88 * k, .35, .7), 0, .34), (thump(120, 33, .75, 3.4), 0, 1.5), (thump(210, 70, .16, 2.4), .003, .8), (crack(2.4), .008, .9), (crack(2), .05, .7), (grains(.7, 520, 300, 3800, (.004, .03), lambda u: (1 - u) ** 2, .3), .03, .6), (low(noise(.5), 240) * np.exp(-T(.5) * 8), .01, .9), (ash, .08, .5))
    if kind == 'hit_fist': y = lay((click(1100, .014), 0, .8), (steel(.10, 610 * k, .7, .10), 0, .20), (band(noise(.07), 250, 1700) * np.exp(-T(.07) * 60), 0, 1), (thump(175 * k, 66, .20, 2.8), 0, 1.15), (crack(.7), .008, .45), (ash[:round(.25 * R)], .02, .25))
    if kind == 'hit': y = lay((bite(), 0, .8), (band(noise(.09), 300, 2300) * np.exp(-T(.09) * 45), 0, .8), (thump(150 * k, 58, .24, 2.4), 0, 1), (crack(1), .008, .6), (wet(.14, 8), .02, .35), (ash, .03, .3))
    if kind == 'hit_heavy': y = lay((click(1700, .018), 0, .9), (thump(130 * k, 40, .55, 3.2), 0, 1.35), (band(noise(.14), 180, 1500) * np.exp(-T(.14) * 26), 0, 1), (crack(2), .01, .8), (crack(1.4), .06, .5), (wet(.25, 14), .03, .4), (ash, .05, .45))
    if kind == 'hurt': y = lay((click(1300, .012), 0, .6), (thump(160 * k, 60, .26, 2.6), 0, 1.2), (band(noise(.10), 220, 1300) * np.exp(-T(.10) * 38), 0, .9), (cloth(), .01, .7), (steel(.2, 900, 1.2, .1), .012, .08))
    big = kind in ('hit_great', 'hit_heavy', 'hit_blade_heavy'); return done(room(drive(y * .75, 1.5), 1.1 if big else .6, .16 if big else .10), .92, weight=1.3 if kind == 'hit_great' else 1.0 if big else .75)


def parry():
    """The best sound in the game belongs to the best thing a player can do."""
    b = U(330, 380); f = np.array([1, 2.41, 3.9, 5.43]) * U(690, 730); t = T(1.5)
    glow = sum(a * np.sin(2 * np.pi * x * t + U(0, 6)) * np.exp(-t / d) * (1 + .25 * np.sin(2 * np.pi * U(4, 7) * t)) for x, a, d in zip(f, (.5, 1, .6, .3), (.55, .42, .28, .16)))
    y = lay((click(4200, .006), 0, 1.1), (steel(1.3, b, 1.15, 1.25), 0, 1), (steel(1.1, b * 1.47, 1.3, .9), .004, .7), (scrape(.16, b * 1.2, 3200, 1.3), .006, .55), (thump(185, 52, .38, 3), 0, 1.15), (unit(glow), .004, .34),
            (grains(.5, 480, 3500, 14000, (.001, .005), lambda u: (1 - u) ** 2, .6), .01, .30))
    return done(room(drive(y * .8, 1.7), 1.7, .24, 7500), .95, .2)


def draw():
    s = U(.24, .32); a = scrape(s, U(520, 640), 1500) * env(round(s * R), (0, .2), (s * .8, 1), (s, .1)); wood = grains(.08, 200, 300, 1500)
    return done(room(lay((wood, 0, .5), (a, .02, .7), (steel(.6, U(420, 470), 1.1, .6), .02 + s * .85, .35), (air(.2, 500, 2100, .4), s * .8, .4)), .8, .12), .6, .1)


def tell():
    """Before it strikes: a breath the wrong way round, and one spark."""
    s = U(.42, .56); n = round(s * R); u = np.linspace(0, 1, n); inn = sweep(noise(s)[:n], 260 + 900 * u ** 2, 1.6) * u ** 2.4
    throat = np.sin(2 * np.pi * np.cumsum(U(44, 58) * wander(n, 22, .10)) / R); throat = band(np.sign(throat) * np.clip(wander(n, 45, .8), 0, 2), 110, 1200) * u ** 1.6 * (1 - u ** 12)
    return done(room(lay((unit(inn), 0, .8), (unit(throat), 0, .55), (steel(.25, U(1500, 1750), 1.7, .28), s * .97, .30)), .8, .14), .7, .08)


def fall():
    y = lay((thump(110, 38, .5, 2.6), .20, 1), (cloth(), 0, .5), (crack(1.6), .18, .6), (crack(1.2), .30, .5), (grains(1.5, 900, 500, 6000, (.003, .02), lambda u: np.exp(-((u - .25) / .22) ** 2) + .12 * (1 - u), .12), .1, .8), (band(noise(1.4), 180, 1100) * env(round(1.4 * R), (0, 0), (.3, 1), (1.4, 0)) ** 2, .1, .4), (unit(low(noise(.6), 160)) * np.exp(-T(.6) * 6), .2, .5))
    return done(room(y, 1.2, .14), .85, .2)


# ------------------------------------------------------------ Light and dark
def flame(s, body=1.0, spit=60, rise=.1):
    n = round(s * R); e = env(n, (0, 0), (rise, 1), (s, 0)); r = low(noise(s)[:n], 190) * np.clip(wander(n, 13, .7), 0, 3); m = band(noise(s)[:n], 260, 1700) * np.clip(wander(n, 21, .6), 0, 3)
    return lay((unit(r) * e, 0, .9 * body), (unit(m) * e, 0, .55), (grains(s, spit, 900, 7000, (.001, .008), None, .45) * e ** .5, 0, .5))


def hollow(s, hz, k=6, up=0.0):
    """A dark tone, beating against itself."""
    t = T(s); y = sum(np.sin(2 * np.pi * np.cumsum(hz * (i + 1) * (1 + up * t / s) * (1 + d)) / R + U(0, 6) if np.ndim(up * t) else 0) / (i + 1) ** 1.3 for i in range(k) for d in (0, .006, -.0045)); return unit(y)


def kindle(): return done(room(lay((click(2600, .01), 0, .3), (air(.35, 200, 900, .3), .02, .4), (flame(1.9, 1, 70, .16), .04, 1), (hollow(1.9, 146.8, 5) * env(round(1.9 * R), (0, 0), (.5, 1), (1.9, 0)), .1, .20), (hollow(1.6, 220, 4) * env(round(1.6 * R), (0, 0), (.6, 1), (1.6, 0)), .3, .14)), 2.0, .25), .8, .3)
def revive(): s = 3.0; n = round(s * R); return done(room(lay((hollow(s, 73.4, 7) * env(n, (0, 0), (1.6, 1), (s, 0)), 0, .6), (air(1.7, 120, 1400, .95, 1.2, 2.6), 0, .7), (thump(80, 36, .7, 2), 1.6, 1), (flame(1.3, .7), 1.6, .7)), 2.6, .3), .85, .5)
def change(big): s = 1.0 * big; n = round(s * R); return done(room(lay((air(.7 * big, 90, 1300, .93, 1.3, 3), 0, .8), (hollow(s, 49 / big ** .3, 8) * env(n, (0, 0), (s * .7, 1), (s, .2)), 0, .5), (thump(150, 30, .9, 3), .66 * big, 1.3), (crack(2.2), .66 * big, .6), (flame(1.2 * big, 1, 120, .04), .66 * big, .9), (steel(1.2, 150, .5, 1.1), .66 * big, .20 * big)), 1.8 * big, .24), .92, .4)
def revert(): return done(room(lay((air(.8, 1100, 140, .2, 1.1, 1.4), 0, .8), (thump(70, 38, .4, 1.6), .1, .6), (grains(.8, 300, 1200, 6000, (.002, .01), lambda u: 1 - u, .2), .05, .35)), 1.2, .2), .7, .2)
def tick(): return done(lay((click(U(2100, 2700), .006), 0, .8), (modes(.08, [U(880, 960), U(2100, 2400), U(3900, 4300)], [.7, .5, .3], [.014, .009, .005]), 0, .7), (thump(170, 95, .04, 1.2), 0, .4)), .5)
def dial(): return done(room(lay((scrape(.22, 260, 420, .7), 0, .4), (tick(), .20, .8), (steel(.7, 240, .7, .6), .20, .30), (air(.35, 180, 700, .5), 0, .5), (thump(110, 55, .2, 1.6), .20, .8)), 1.0, .2), .7, .1)
def ui_move(): return done(lay((click(U(1500, 1900), .005), 0, .5), (grains(.05, 240, 2000, 6000), 0, .3), (modes(.05, [U(520, 580), U(1240, 1330)], [.6, .4], [.012, .008]), 0, .5)), .32)
def ui_accept(): return done(room(lay((tick(), 0, .7), (steel(.5, U(300, 330), .8, .5), .004, .32), (thump(140, 70, .14, 1.4), 0, .6), (flame(.35, .4, 60, .03), .02, .25)), .9, .16), .55, .1)
def beep(): h = thump(74, 40, .22, 1.8); y = lay((h, .0, 1), (h, .21, .65), (np.zeros(round(1.05 * R)), 0, 1)); return y / np.abs(y).max() * .7


# ------------------------------------------------------------ What each being is made of: throw (e), great power (q), and the moment it lands (burst)
def el(kind, part):
    k = U(.93, 1.07); big = part == 'q'; s = .5 if part == 'e' else 1.5 if big else .55
    boom_ = (thump(130 * k, 32, .9, 3.2), .10, 1.2) if big else (thump(150 * k, 60, .16, 2), 0, .5 if part == 'e' else .8)
    if kind == 'flame':
        p = [(air(.30, 300, 1700, .3), 0, .6), (flame(s, 1.1, 110, .03), .01, 1), (click(1900, .01), 0, .4)] + ([(air(.9, 140, 900, .15), .1, .9)] if big else [])
    elif kind == 'silk':
        p = [(cloth(), 0, .7), (air(.34, 700, 3300, .4, 2.0, 2.6), 0, .7), (song(.36, 420, 980 * k, .5), 0, .22)] + [(cloth(), .06 * i, .5) for i in range(1, 9 if big else 3)] + ([(air(1.5, 160, 780, .4, 1.6, 1.4, .5), 0, 1), (song(1.4, 260, 620, .45), 0, .25)] if big else [])
        if part == 'burst': p += [(crack(.5), 0, .5), (unit(np.sin(2 * np.pi * np.cumsum(U(150, 190) * (1 + .6 * np.exp(-T(.3) * 20))) / R) * np.exp(-T(.3) * 12)), 0, .5)]
    elif kind == 'coral':
        p = [(crack(1.1), 0, .8), (wet(.28 if not big else 1.0, 20 if not big else 60), .01, .7), (grains(s, 300, 700, 5000, (.002, .01), lambda u: (1 - u) ** 1.5, .6), .02, .5), (air(.3, 160, 900, .35), 0, .5)] + ([(crack(2), .1 * i, .6) for i in range(1, 6)] if big else [])
    elif kind == 'paper':
        def sheet(): m = U(.05, .11); n = round(m * R); return band(noise(m)[:n], 1300, 9500) * np.hanning(n) * np.clip(wander(n, 130, .9), 0, 4)
        p = [(unit(sheet()), U(0, .30 if not big else 1.1), U(.3, 1)) for _ in range(9 if not big else 44)] + [(air(.28, 500, 2400, .4), 0, .5), (flame(s, .4, 120, .05), .03, .35)]
    elif kind == 'slag':
        p = [(steel(.9 if not big else 1.8, 74 * k, .32, 1.0), 0, .5), (scrape(.22, 120, 260, .5), 0, .5), (flame(s, 1, 150, .04), .02, .7), (thump(110, 36, .5, 3), 0, 1), (grains(s, 160, 1800, 9000, (.004, .02), lambda u: 1 - u, .5), .04, .3)]
    elif kind == 'ice':
        def shard(): f = U(1900, 5200); return modes(.35, [f, f * 1.51, f * 2.27], [1, .5, .3], [U(.04, .13), .05, .03])
        p = [(unit(shard()), U(0, .06 if part != 'q' else .9), U(.2, .8)) for _ in range(7 if not big else 34)] + [(crack(.9), .0, .5), (air(.4, 900, 200, .15, 1.4), 0, .4)] + ([(hollow(1.6, 98, 5) * env(round(1.6 * R), (0, 0), (.5, 1), (1.6, 0)), 0, .5)] if big else [])
    elif kind == 'pull':
        n = round((s + .3) * R); u = np.linspace(0, 1, n); suck = sweep(noise(s + .3)[:n], 1200 * (1 - u) ** 1.5 + 60, 1.4) * u ** 1.2 * (1 - u ** 14)
        p = [(unit(suck), 0, .8), (hollow(s + .3, 41, 8, -.35)[:n] * u, 0, .8), (thump(90, 24, 1.0 if big else .5, 3), s + .22, 1.3), (grains(.5, 260, 300, 3000, (.004, .02), lambda u: 1 - u, .3), s + .24, .5)] if part != 'burst' else [(thump(120, 28, .8, 3.4), 0, 1.4), (crack(2.4), 0, .8), (grains(.7, 420, 250, 3200, (.004, .03), lambda u: (1 - u) ** 1.6, .3), .02, .7)]
    elif kind == 'night':
        n = round((s + .4) * R); u = np.linspace(0, 1, n)
        p = [(hollow(s + .4, 36.7, 10, .06)[:n] * np.sin(np.pi * u) ** .6, 0, .9), (air(s + .3, 60, 420, .3, 1.8, 1.6, .5, .05), 0, .8), (unit(band(noise(s + .4)[:n], 500, 1300) * np.clip(wander(n, 9, .8), 0, 3)) * np.sin(np.pi * u) ** 2, 0, .16)] + ([(thump(70, 22, 1.4, 3), .08, 1.4)] if big else [])
    elif kind == 'ink':
        p = [(wet(.2 if not big else .9, 10 if not big else 34), 0, .5), (air(.26, 240, 1500, .35, 1.7), 0, .7), (hollow(s, 55, 6) * np.exp(-T(s) * 3), 0, .5), (scrape(.08, 900, 900, .8), 0, .14)]
    else:                                     # The arc lamp: a spark that knows where it is going.
        t = T(s); buzz = np.sign(np.sin(2 * np.pi * np.cumsum(U(96, 118) * wander(len(t), 60, .25)) / R)); p = [(high(buzz * np.clip(wander(len(t), 170, 1), 0, 4), 700) * np.exp(-t * (9 if part == 'e' else 4)), 0, .5), (click(5200, .008), 0, 1), (grains(s, 420, 3000, 13000, (.0006, .003), lambda u: (1 - u) ** 2, .3), 0, .6), (air(.22, 700, 3000, .2), 0, .5)]
    y = lay(*[(unit(x), a, v) for x, a, v in p + [boom_]]); return done(room(drive(y * .55, 1.6), 1.9 if big else .9, .2 if big else .13), .9 if big else .75, .15, weight=1.5 if kind in ('pull', 'night') else 1.1 if big else .8)


def loop(x, cross=1.0):
    c = round(cross * R); a = np.linspace(0, 1, c); y = x[c:].copy(); y[-c:] = y[-c:] * np.sqrt(1 - a) + x[:c] * np.sqrt(a); return y


def wind_():
    s = 25; n = s * R; gust = np.clip(wander(n, .22, .35), .25, 2); y = unit(sweep(noise(s), 230 * gust, 1.1)) * gust ** 1.6 + .30 * unit(sweep(noise(s), 640 * gust ** 1.4, 9)) * np.clip(gust - .7, 0, 2) + .22 * unit(sweep(noise(s), 415 * gust, 12)) * np.clip(wander(n, .3, .8), 0, 2)      # A flute played badly.
    x = loop(y, 2); return x / np.abs(x).max() * .7


def rain_():
    s = 14; y = .5 * unit(band(noise(s), 700, 9500)) + .7 * grains(s, 1500, 1400, 9000, (.0008, .004), None, .5) + .5 * grains(s, 60, 500, 2200, (.006, .02), None, .85) + .25 * unit(low(noise(s), 400)); x = loop(y); return x / np.abs(x).max() * .6


def fire_(): s = 11; n = s * R; y = unit(low(noise(s), 170) * np.clip(wander(n, 9, .6), 0, 3)) * .8 + unit(band(noise(s), 250, 1500) * np.clip(wander(n, 15, .6), 0, 3)) * .35 + grains(s, 26, 700, 6000, (.001, .010), None, .4) * .8; x = loop(y); return x / np.abs(x).max() * .7
def hum_(): s = 6.0; t = T(s); y = sum(np.sin(2 * np.pi * round(f * s) / s * t) * a for f, a in ((49, 1), (98, .6), (98.5, .5), (147, .3), (196.3, .16))) * (1 + .2 * np.sin(2 * np.pi * t / s * 3)); return y / np.abs(y).max() * .5
def thunder(): s = U(3.5, 5.5); n = round(s * R); return done(lay((crack(2.4), 0, .6), (band(noise(.4), 300, 5000) * np.exp(-T(.4) * 9), 0, U(.2, .8)), (unit(low(noise(s)[:n], U(70, 130)) * np.clip(wander(n, 3.2, .9), 0, 4)) * env(n, (0, .2), (U(.1, .7), 1), (s, 0)) ** 1.6, .02, 1.2), (thump(60, 24, 1.8, 2.4), .05, .9)), .95, .8)


BOOK = {k: (8, lambda k=k: step(k)) for k in ('step', 'step_stone', 'step_grass', 'step_wet')}
BOOK.update({k: (8, lambda k=k: swing(k)) for k in ('swing', 'swing_heavy', 'swing_blade', 'swing_blade_heavy', 'swing_short', 'swing_great', 'swing_fist', 'swing_claw', 'dodge')})
BOOK.update({k: (8, lambda k=k: hit(k)) for k in ('hit', 'hit_heavy', 'hit_blade', 'hit_blade_heavy', 'hit_short', 'hit_great', 'hit_fist', 'hurt')})
BOOK.update(cloth=(8, cloth), parry=(8, parry), draw=(4, draw), tell=(7, tell), fall=(7, fall), kindle=(4, kindle), revive=(1, revive), transform=(3, lambda: change(1.0)), awaken=(2, lambda: change(1.7)), revert=(3, revert), dial_tick=(6, tick), dial_open=(3, dial),
            ui_move=(6, ui_move), ui_accept=(4, ui_accept), timeout_beep=(1, beep), dial_hum=(1, hum_), wind=(1, wind_), rain=(1, rain_), fire=(1, fire_), thunder=(6, thunder))
OF = dict(flicker='flame', kitewright='silk', reefbound='coral', palimpsest='paper', tollwarden='slag', stillheron='ice', orrery='pull', oldnight='night', human='arc')
for who, what in OF.items():
    for part in 'eq': BOOK[f'ability_{who}_{part}'] = (4 if part == 'e' else 2, lambda a=what, b=part: el(a, b))
for what in list(OF.values()) + ['ink']: BOOK['burst_' + what] = (4, lambda a=what: el(a, 'burst'))
for word, (what, part) in dict(wd=('ink', 'e'), dds=('silk', 'e'), wws=('flame', 'e'), ada=('ink', 'q'), sasd=('pull', 'q'), wasd=('night', 'q'), **{'as': ('ink', 'e')}).items(): BOOK['ability_sign_' + word] = (2, lambda a=what, b=part: el(a, b))

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); index = []
    for key in sys.argv[2:] or BOOK:
        takes, make = BOOK[key]; info = []
        for i in range(takes):
            g = np.random.default_rng(zlib.crc32(f'{key}{i}'.encode())); x = make(); info.append(len(x) / R)
            p = (np.clip(x, -1, 1) * 32767).astype('<i2')
            with wave.open(f'{out}/{key}_{i}.wav', 'wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes(p.tobytes())
        index.append(f'{key} {takes}'); print(key, takes, ' '.join(f'{v:.2f}' for v in info), flush=True)
    if not sys.argv[2:]: open(f'{out}/index.txt', 'w').write('\n'.join(index) + '\n')
