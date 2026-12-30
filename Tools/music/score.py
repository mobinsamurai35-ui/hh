"""The score of Lamplit. One theme, five faces: python3 score.py OUTDIR [names]"""
import sys, os, wave, subprocess
import numpy as np
from band import *

D = 146.832
CENTS = {'D': 0, 'Eb': 100, 'Ek': 150, 'E': 200, 'F': 300, 'F#': 400, 'G': 500, 'G#': 600, 'A': 700, 'Bb': 800, 'B': 900, 'C': 1000, 'C#': 1100}
def hz(name):
    """D3 is the lowest open string of the piece."""
    p, o = name[:-1], int(name[-1]); c = CENTS[p]; up = o - 3 if c < 1000 else o - 4
    return D * 2 ** (up + c / 1200)
def line(text): return [(None if a == '-' else hz(a), float(b)) for a, b in (w.split(':') for w in text.split())]

THEME_A = 'D4:3 A4:3 Bb4:1 A4:5 G4:3 F4:2 G4:1 A4:6 D4:3 A4:3 C5:2 Bb4:1 A4:3 G4:2 F4:1 Eb4:3 D4:5 -:1'
THEME_A2 = 'D4:3 A4:3 Bb4:1 A4:5 G4:2 A4:1 G4:1 F4:1 G4:1 A4:6 D4:3 A4:3 C5:2 D5:1 C5:1 Bb4:1 A4:1 G4:2 F4:1 Eb4:3 D4:5 -:1'
THEME_B = 'D5:3 C5:1 Bb4:2 C5:3 A4:3 Bb4:3 A4:1 G4:2 A4:5 -:1 D5:3 F5:3 E5:2 D5:1 C5:3 Bb4:2 A4:1 G4:3 A4:5 -:1'
CHORDS_A = [('D2', 'A3 D4 F4'), ('Bb1', 'F3 Bb3 D4'), ('G2', 'G3 Bb3 D4'), ('F2', 'F3 A3 C4'), ('Bb1', 'F3 Bb3 D4'), ('F2', 'F3 A3 C4'), ('Eb2', 'G3 Bb3 Eb4'), ('D2', 'A3 D4 A4')]
CHORDS_B = [('G2', 'G3 Bb3 D4'), ('F2', 'F3 A3 C4'), ('Eb2', 'G3 Bb3 Eb4'), ('A1', 'A3 D4 F4'), ('Bb1', 'F3 Bb3 D4'), ('C2', 'G3 C4 E4'), ('G2', 'G3 Bb3 D4'), ('A1', 'A3 C#4 E4')]
DAWN_A = [('F2', 'A3 C4 F4'), ('F2', 'A3 C4 F4'), ('C2', 'G3 C4 E4'), ('F2', 'A3 C4 F4'), ('Bb1', 'F3 Bb3 D4'), ('F2', 'A3 C4 F4'), ('C2', 'G3 C4 E4'), ('Bb1', 'F3 Bb3 D4')]
DAWN_THEME = 'D4:3 A4:3 Bb4:1 A4:5 G4:3 F4:2 G4:1 A4:6 D4:3 A4:3 C5:2 Bb4:1 A4:3 G4:2 F4:1 E4:3 D4:3 F4:2 -:1'
DAWN_B = [('Bb1', 'F3 Bb3 D4'), ('F2', 'F3 A3 C4'), ('G2', 'G3 Bb3 D4'), ('D2', 'A3 D4 F4'), ('Bb1', 'F3 Bb3 D4'), ('C2', 'G3 C4 E4'), ('Bb1', 'F3 Bb3 D4'), ('F2', 'F3 A3 C4')]
# Chords for the tune at half its pace, and for the two running solos: under every long note one that holds it.
WALK = [('D2', 'A3 D4 F4'), ('F2', 'F3 A3 C4'), ('Bb1', 'F3 Bb3 D4'), ('D2', 'A3 D4 F4'), ('G2', 'G3 Bb3 D4'), ('Eb2', 'G3 Bb3 Eb4'), ('F2', 'F3 A3 C4'), ('A1', 'A3 C#4 E4'),
        ('Bb1', 'F3 Bb3 D4'), ('F2', 'F3 A3 C4'), ('F2', 'F3 A3 C4'), ('D2', 'A3 D4 F4'), ('G2', 'G3 Bb3 D4'), ('Eb2', 'G3 Bb3 Eb4'), ('G2', 'G3 Bb3 D4'), ('D2', 'A3 D4 A4')]
RUN = [('G2', 'G3 Bb3 D4'), ('Eb2', 'G3 Bb3 Eb4'), ('D2', 'A3 D4 F4'), ('F2', 'F3 A3 C4'), ('D2', 'A3 D4 F4'), ('F2', 'F3 A3 C4'), ('D2', 'A3 D4 F4'), ('D2', 'A3 D4 A4')]
RACE = [('G2', 'G3 Bb3 D4'), ('Eb2', 'G3 Bb3 Eb4'), ('G2', 'G3 Bb3 D4'), ('F2', 'F3 A3 C4'), ('D2', 'A3 D4 F4'), ('Bb1', 'F3 Bb3 D4'), ('G2', 'G3 Bb3 D4'), ('D2', 'A3 D4 A4')]
def lean(low, step): return step if step != 1 or low[0] in 'DA' else 2       # The half step only bites on D and A.


class Room:
    def __init__(s, bars, eighth):
        s.e = eighth; s.bar = eighth * 6; s.seconds = bars * s.bar; s.t = {}
    def __getitem__(s, k):
        if k not in s.t: s.t[k] = Tape(s.seconds)
        return s.t[k]
    def at(s, bar, eighth=0.0): return bar * s.bar + eighth * s.e
    def pad(s, bar, chords, vel, name='strings', players=5, bars=1, swell=None, tops=None, **k):
        for i, (low, tones) in enumerate(chords):
            for j, w in enumerate(tones.split()[:tops]): section(s[f'{name}{j % 3}'], s.at(bar + i * bars), s.bar * bars, hz(w), vel, players, swell=swell, **k)
    def bass(s, bar, chords, vel, players=4, bars=1, octave=True, **k):
        for i, (low, _) in enumerate(chords):
            section(s['low'], s.at(bar + i * bars), s.bar * bars, hz(low), vel, players, spread=4, vib=.002, **k)
            if octave: section(s['cello'], s.at(bar + i * bars), s.bar * bars, hz(low) * 2, vel * .7, players, vib=.003, **k)


PAN = {'strings0': -.55, 'strings1': .15, 'strings2': .5, 'low': .12, 'cello': .3, 'ah0': -.45, 'ah1': .4, 'ah2': 0, 'oh0': -.4, 'oh1': .45, 'oh2': .05, 'oo0': -.5, 'oo1': .5, 'oo2': 0, 'horn0': -.3, 'horn1': .3, 'horn2': 0,
       'bow': -.16, 'bowh': -.16, 'santur': .32, 'santur2': -.42, 'ney': .2, 'drum': 0, 'daf': -.22, 'daf2': .3, 'air': 0, 'boom': 0}
BODIES = {'strings': 'strings', 'low': 'low', 'cello': 'cello', 'ah': 'ah', 'oh': 'oh', 'oo': 'oo', 'horn': 'horn', 'bowh': 'kamancheh', 'bow': 'cello'}


def mix(room, levels, wets, verb, loud):
    n = next(iter(room.t.values())).n; L = np.zeros(n); Rr = np.zeros(n); SL = np.zeros(n); SR = np.zeros(n); tune = np.zeros(n)
    env = np.zeros(n)                     # Everybody else steps back a little while one is telling the tune.
    for k in ('bow', 'bowh', 'ney', 'horn0'):
        if k in room.t and not (k == 'horn0' and 'bow' not in room.t):
            e = np.abs(room.t[k].x); env = np.maximum(env, e / (np.sort(e[::97])[-len(e) // 970 - 1] + 1e-9))
    w = np.hanning(int(.5 * R)); env = np.clip(ring(env, w / w.sum()) * 2.2, 0, 1); env = np.roll(env, -int(.25 * R))
    for k, tape in room.t.items():
        x = tape.x; plain = k.rstrip('012') if k not in ('santur2', 'daf2') else k
        if plain in BODIES: x = ring(x, BODY[BODIES[plain]])
        if plain == 'santur' or plain == 'santur2': x = cut(x, 110)
        if plain not in ('low', 'boom', 'drum'): x = cut(x, 60)
        ref = np.sqrt(np.mean(x[np.abs(x) > np.abs(x).max() * .02] ** 2)) + 1e-9
        x = x / ref * .1 * 10 ** (levels.get(plain, -99) / 20)
        if plain in ('strings', 'ah', 'oh', 'oo', 'santur', 'santur2'): x = x * 10 ** (-4.5 * env / 20)
        if plain in ('bow', 'bowh', 'ney', 'horn'): tune += x
        l, r = place(x, PAN.get(k, 0)); w = wets.get(plain, .3); L += l; Rr += r; SL += l * w; SR += r * w
    a, rest = cut(tune, 330, 3600), cut((L + Rr) / 1.414 - tune, 330, 3600); on = env > .5
    if on.any(): print('  tune over the rest: %.1f dB' % (20 * np.log10(np.sqrt(np.mean(a[on] ** 2)) / np.sqrt(np.mean(rest[on] ** 2)))))
    mid = (SL + SR) * .5
    L += ring(SL * .7 + mid * .3, verb[0]); Rr += ring(SR * .7 + mid * .3, verb[1]); return master(L, Rr, loud)


def pluck_figure(room, bar, chords, vel, figure=(0, 1, 2, 3, 2, 1), up=1, tape='santur', skip=0.0, long=3.0):
    for i, (low, tones) in enumerate(chords):
        n = [hz(low) * 2] + [hz(w) for w in tones.split()]
        for k, f in enumerate(figure):
            if f is None or rng.random() < skip: continue
            santur(room[tape], room.at(bar + i, k) + rng.normal(0, .006), n[f % 4] * (2 if f > 3 else 1) * up, vel * (1.0 if k == 0 else .72 if k == 3 else .52) * rng.uniform(.85, 1.1), long)


def tremolo(room, bar, eighth, note, eighths, vel, tape='santur2', rate=13.5):
    n = int(eighths * room.e * rate)
    for i in range(n): santur(room[tape], room.at(bar, eighth) + i / rate + rng.normal(0, .004), hz(note), vel * (.35 + .65 * np.sin(np.pi * (i + 1) / (n + 1))), 1.2)


def city(tension=False, dawn=False):
    r = Room(48, 60 / 54 / 3); A, B = (DAWN_A, DAWN_B) if dawn else (CHORDS_A, CHORDS_B); ta, tb = (DAWN_THEME, THEME_B) if dawn else (THEME_A, THEME_B)
    if tension: return hunt(r)
    bow = (r['bow'], r['bowh'])
    form = [A, A, A, B, A, A]
    for s, ch in enumerate(form):
        b = s * 8; full = (.35, .55, .65, .9, 1.0, .45)[s]
        r.bass(b, ch, .5 + .4 * full, rise=.5, fall=.9)
        if s: r.pad(b, ch, (.0, .5, .6, .85, 1.0, .5)[s], rise=.7, fall=1.0, swell=[(0, .75), (.5, 1), (1, .8)])
        if s in (2, 3, 4): r.pad(b, ch, (0, 0, .5, .8, 1.0, 0)[s], 'ah' if s > 2 else 'oo', 5, rise=.8, fall=1.1, spread=11, vib=.006, rate=5.0)
        fig = [(0, None, 2, 3, None, 2), (0, 1, 2, 3, 2, 1), (0, 1, 2, 5, 2, 3), (0, 2, 3, 5, 3, 2), (0, 2, 5, 6, 5, 3), (0, None, 2, 3, None, 1)][s]
        pluck_figure(r, b, ch, (.55, .55, .6, .7, .8, .5)[s], fig)
        for i in range(8):                    # A slow heart under it all.
            v = (.45, .5, .6, .85, .95, .4)[s]
            skin(r['drum'], r.at(b + i), 52, .8 * v, .5, .5, 0, .10, 1.6)
            if s: skin(r['drum'], r.at(b + i, 2.75 if i % 2 else 5), 58, .42 * v, .4, .4, 0, .1, 1.2)
            if s in (3, 4):
                for k, w in ((0, .5), (2, .28), (3, .42), (4, .2), (5, .34)): skin(r['daf'], r.at(b + i, k) + rng.normal(0, .007), 150 if k in (0, 3) else 260, w * (.7 + .3 * (s == 4)), .10, .2, .55, .35, .5)
    # The voices of the tune.
    solo((r['ney'], None), r.at(1), line('D4:3 A4:3 Bb4:1 A4:8 -:6 G4:2 F4:1 Eb4:3 D4:6 -:4' if not dawn else 'D4:3 A4:3 Bb4:1 A4:8 -:6 G4:2 F4:1 E4:3 F4:6 -:4'), r.e, .8, 2, .012, 5.0, breath=.34)
    solo(bow, r.at(8), line(ta), r.e, .9, 1)
    solo((r['ney'], None), r.at(16), line(ta if dawn else THEME_A2), r.e, .85, 2, .012, 5.1, breath=.32)
    solo(bow, r.at(16), line('F3:6 D3:6 Bb3:5 A3:1 A3:6 F3:6 A3:6 Bb3:6 A3:5 -:1' if not dawn else 'F3:6 A3:6 G3:5 A3:1 A3:6 F3:6 A3:6 G3:6 F3:5 -:1'), r.e, .55, 1, orn=False)
    solo(bow, r.at(24), line(tb), r.e, 1.0, 1)
    for part, start in ((tb, 24), (ta, 32)):
        t = 0
        for h, n in line(part):
            if h: section(r['strings2' if start == 24 else 'strings0'], r.at(start, t), n * r.e, h * (1 if start == 24 else 2), 1.1, 6, .12, .35)
            t += n
    solo(bow, r.at(32), line(ta), r.e, 1.0, 2, .010, 5.8)
    t = 0
    for h, n in line(ta):
        if h: section(r['horn0'], r.at(32, t), n * r.e, h, 1, 4, .10, .3, spread=5, vib=.0015)
        t += n
    solo(bow, r.at(41), line('A4:2 Bb4:1 A4:3 G4:2 F4:1 G4:3 -:6 D4:3 A4:3 G4:1 F4:1 ' + ('Eb4:1 D4:9' if not dawn else 'E4:1 F4:9') + ' -:6'), r.e, .7, 1)
    for b, n in ((11, 'A4'), (15, 'D4'), (19, 'A4'), (23, 'D5'), (27, 'A4'), (31, 'A4'), (43, 'A4'), (47, 'D4')): tremolo(r, b, 0, n, 6, .5)
    for b in (24, 32): breath_in(r['air'], r.at(b), 2.6, .8)
    for b in (0, 24, 32): boom(r['boom'], r.at(b), .6 if b == 0 else .9)
    return r, dict(low=-3, cello=-6, strings=-6.5, oo=-10, ah=-7.5, bow=-3, bowh=-6.5, ney=-5.5, santur=-8, santur2=-15, drum=-4, daf=-15, horn=-10, air=-22, boom=-7), \
        dict(low=.12, cello=.3, strings=.55, oo=.9, ah=.85, bow=.42, bowh=.5, ney=.75, santur=.5, santur2=.8, drum=.25, daf=.4, horn=.8, air=.5, boom=.3), hall(3.4, 1.0), -18.5


def hunt(r):
    """Laid over the night when something has seen him. The same hour, the same chords: it can come in on any beat."""
    form = [CHORDS_A, CHORDS_A, CHORDS_A, CHORDS_B, CHORDS_A, CHORDS_A]
    for s, ch in enumerate(form):
        for i, (low, tones) in enumerate(ch):
            b = s * 8 + i; q = hz(low) * (2 if hz(low) < 60 else 1)
            for k in range(12):                                   # Short bows, twice as fast as the walk.
                f = q * (1 if k % 6 in (0, 1, 3, 4) else 2 ** (lean(low, 1) / 12) if k == 5 else 2 ** (7 / 12) if k in (2, 8) else 2)
                section(r['cello'], r.at(b, k * .5) + rng.normal(0, .004), .10, f, 1.0 if k % 3 == 0 else .62, 4, .012, .09, spread=7, vib=0)
            skin(r['drum'], r.at(b), 50, 1.0, .5, .7, 0, .25, 1.5); skin(r['drum'], r.at(b, 3), 62, .7, .36, .6, 0, .25, 1.2); skin(r['drum'], r.at(b, 4.5), 62, .5, .3, .6, 0, .2, 1.0)
            if i % 2: skin(r['drum'], r.at(b, 5.25), 70, .55, .26, .6, 0, .2, 1.0)
            for k in range(12):
                w = (.7, .2, .32, .55, .2, .4, .75, .2, .35, .6, .3, .5)[k]; edge = k % 3 != 0
                if rng.random() < .94: skin(r['daf' if k % 2 else 'daf2'], r.at(b, k * .5) + rng.normal(0, .005), 270 if edge else 130, w * rng.uniform(.8, 1.1), .08 if edge else .16, .3, .8 if edge else .5, .4, .5)
            if i % 4 == 3:
                for k in range(8): skin(r['daf'], r.at(b, 4 + k * .25), 118 + 9 * k, .25 + .08 * k, .13, .3, .6, .3, .5)
            if i % 4 == 0:
                for j, w in enumerate(('D2', 'A2', 'Eb3') if s % 2 else ('D2', 'A2', 'D3')): section(r[f'horn{j}'], r.at(b), r.bar * 1.7, hz(w), 1, 4, .9, .5, [(0, .2), (.75, 1), (1, .5)], 5, .001)
    return r, dict(cello=-2, drum=0, daf=-9, daf2=-9, horn=-8), dict(cello=.22, drum=.2, daf=.3, daf2=.3, horn=.6), hall(1.9, .9), -19


def chant(r, bar, notes, vel, body='ah'):
    for at, long, note in notes:
        for j, up in enumerate((.5, 1, 1.5 if note[0] == 'D' else 1)): section(r[f'{body}{j}'], r.at(bar, at), long * r.e, hz(note) * up, vel, 7, .05, .28, spread=14, vib=.004)


def boss(tempo=98, keen=False, seed=5):
    """The King's people. The theme walks in the brass at half its pace while everything else runs."""
    global rng
    r = Room(64, 60 / tempo / 3); dark = [('D2', 'A3 D4 F4'), ('Eb2', 'G3 Bb3 Eb4'), ('D2', 'A3 D4 F4'), ('Bb1', 'F3 Bb3 D4'), ('G2', 'G3 Bb3 D4'), ('Eb2', 'G3 Bb3 Eb4'), ('A1', 'A3 C#4 E4'), ('D2', 'A3 D4 A4')]
    plan = [dark[:4] * 2, RACE if keen else dark, WALK[:8], WALK[8:], dark, RUN, WALK[:8], WALK[8:]]
    if keen: plan[3] = CHORDS_B
    energy = [.55, .8, .9, 1.0, .25, .7, 1.0, 1.0]
    for s in range(8):
        for i in range(8):
            b = s * 8 + i; low, tones = plan[s][i]; e = energy[s]; q = hz(low) * (2 if hz(low) < 60 else 1); quiet = s == 4
            if not quiet:
                for k, step in enumerate((0, 0, 1, 0, 5 if i % 2 else 7, 1)):
                    f = q * 2 ** (lean(low, step) / 12); section(r['cello'], r.at(b, k) + rng.normal(0, .003), .10, f, 1.0 if k in (0, 3) else .7, 5, .01, .08, spread=7, vib=0)
                    if s in (3, 6, 7): section(r['strings1'], r.at(b, k), .08, f * 2, .7, 4, .01, .08, spread=8, vib=0)
                pat = ((0, 1.0, 46), (1.5, .55, 60), (3, .85, 52), (4, .5, 60), (5, .6, 64)) if i % 2 == 0 else ((0, 1.0, 46), (2, .6, 60), (3, .8, 52), (4.5, .65, 60), (5.25, .5, 66))
                for k, v, f in pat: skin(r['drum'], r.at(b, k) + rng.normal(0, .004), f, v * (.6 + .4 * e), .42, .8, 0, .35, 1.4)
                for k in range(6):
                    if s: skin(r['daf' if k % 2 else 'daf2'], r.at(b, k) + rng.normal(0, .004), 135 if k in (0, 3) else 290, (.75, .3, .45, .7, .32, .5)[k] * (.6 + .4 * e), .1, .3, .9, .45, .45)
                    if keen or s in (6, 7): skin(r['daf'], r.at(b, k + .5), 310, .24, .06, .2, .7, .3, .3)
            elif i % 2 == 0: skin(r['drum'], r.at(b), 44, .7, .7, .5, 0, .1, 2.0)
            section(r['low'], r.at(b), r.bar, hz(low), .9 * (.5 + .5 * e), 5, .06, .2, spread=4, vib=.001)
            if s in (2, 3, 6, 7) or quiet:
                for j, w in enumerate(tones.split()): section(r[f'strings{j}'], r.at(b), r.bar, hz(w) * (2 if s in (3, 7) else 1), .7, 5, .15 if not quiet else .6, .3)
            if keen and s in (1, 2, 3, 5, 6, 7): pluck_figure(r, b, [(low, tones)], .7, (0, 2, 3, 5, 3, 2) if i % 2 else (0, 3, 2, 5, 6, 5), long=1.2)
        if s in (0, 1, 5) and not keen:
            for i in (0,) if s == 5 else (0, 4): chant(r, s * 8 + i, ((0, 1.2, 'D4'), (3, .8, 'D4'), (6, 1.2, 'Eb4'), (9, 2.4, 'D4')), .9 * energy[s], 'ah')
        boom(r['boom'], r.at(s * 8), .9); breath_in(r['air'], r.at(s * 8), 1.5, .8)
        if s not in (3, 4):
            for k in range(12): skin(r['drum'], r.at(s * 8 + 7, 3 + k * .25), 58 + 3 * k, .3 + .05 * k, .22, .5, 0, .4, .8)
    bow = (r['bow'], r['bowh'])
    for start, octs in ((16, (1, .5)), (48, (1, .5))):       # Twice as slow: eight bars of tune over sixteen.
        t = 0
        for h, n in line(THEME_A):
            if keen and start == 16 and t >= 24: break       # The solo takes over.
            if h:
                for j, o in enumerate(octs): section(r[f'horn{j}'], r.at(start, t * 2), n * 2 * r.e, h * o, 1, 5, .05, .2, [(0, 1), (.2, .8), (1, .9)], 5, .001)
                if start == 48:
                    for j, o in enumerate((1, 2)): section(r[f'oh{j}'], r.at(start, t * 2), n * 2 * r.e, h * o, .9, 7, .12, .3, spread=12, vib=.005)
            t += n
    solo((r['ney'], None), r.at(32), line('D4:6 A4:6 Bb4:2 A4:10 G4:4 F4:2 Eb4:6 D4:10 -:2'), r.e, .9, 2, .014, 5.0, breath=.36)
    solo(bow, r.at(40), line('D4:1 Eb4:1 F4:1 G4:3 A4:1 Bb4:1 A4:1 G4:3 F4:1 G4:1 A4:1 D5:3 C5:1 Bb4:1 A4:4 G4:1 F4:1 Eb4:1 F4:3 G4:1 A4:1 Bb4:1 C5:3 Bb4:1 A4:1 G4:1 A4:6 -:1'), r.e, 1.0, 2, .010, 6.2, glide=.03)
    if keen:
        solo(bow, r.at(8), line('A4:1 Bb4:1 A4:1 G4:3 F4:1 G4:1 F4:1 Eb4:3 D4:1 Eb4:1 F4:1 G4:3 A4:5 -:1 D5:1 C5:1 Bb4:1 A4:3 Bb4:1 A4:1 G4:1 F4:3 G4:1 F4:1 Eb4:1 D4:3 D4:5 -:1'), r.e, 1.0, 2, .009, 6.4, glide=.03)
        solo(bow, r.at(24), line(THEME_B), r.e, 1.0, 2, .010, 6.0, glide=.04)
    return r, dict(low=-3, cello=-1.5 if not keen else -3, strings=-6, ah=-4.5 if not keen else -11, oh=-7, horn=-2 if not keen else -8, bow=-5 if not keen else -3, bowh=-6 if not keen else -4, ney=-5, santur=-6, drum=0, daf=-9.5, daf2=-9.5, air=-20, boom=-5), \
        dict(low=.1, cello=.2, strings=.4, ah=.6, oh=.7, horn=.5, bow=.4, bowh=.4, ney=.9, santur=.35, drum=.2, daf=.25, daf2=.25, air=.4, boom=.25), hall(2.3, .9), -15.5


def palace():
    """His house. The same tune, lying on its back: every step that rose now falls."""
    r = Room(32, 60 / 40 / 3); ch = [('D2', 'A3 D4 F4'), ('Eb2', 'Bb3 Eb4 G4'), ('D2', 'A3 D4 F4'), ('Bb1', 'F3 Bb3 D4'), ('G1', 'G3 Bb3 Eb4'), ('Bb1', 'F3 A3 D4'), ('Eb2', 'G3 Bb3 Eb4'), ('D2', 'A3 D4 A4')]
    turned = 'D5:3 A4:3 F#4:1 G4:5 A4:3 Bb4:2 A4:1 F4:6 D5:3 G4:3 D4:2 F4:1 A4:3 G4:2 Eb4:1 Bb4:3 A4:5 -:1'
    for s in range(4):
        b = s * 8; r.bass(b, ch, (.7, .8, 1, .8)[s], rise=1.0, fall=1.5)
        r.pad(b, ch, (.5, .8, 1.0, .6)[s], 'oh' if s % 2 == 0 else 'ah', 7, rise=1.2, fall=1.6, spread=13, vib=.006, rate=4.8)
        if s in (1, 2): r.pad(b, ch, .7, 'strings', 5, rise=1.3, fall=1.5)
        for i in range(8):
            skin(r['drum'], r.at(b + i), 40, .9 if i % 2 == 0 else .5, .9, .6, 0, .12, 2.6)
            if s in (1, 2) and i % 2: skin(r['drum'], r.at(b + i, 4), 48, .4, .6, .5, 0, .1, 2.0)
        boom(r['boom'], r.at(b), .9, 34, 5); breath_in(r['air'], r.at(b + 7, 5.9), 4.5, .7, 200, 4000)
        t = 0
        if s == 2:
            for h, n in line(turned):
                if h:
                    for j in (0, 1): section(r[f'horn{j}'], r.at(b, t), n * r.e, h * (.5 if j else 1), 1, 5, .25, .5, spread=5, vib=.001)
                t += n
    solo((r['bow'], r['bowh']), r.at(8), line('D4:3 A4:3 Bb4:6 -:6 G4:2 F4:1 D4:3 D4:3 G4:3 C5:2 Bb4:1 A4:3 G4:2 F4:1 Eb4:3 D4:5 -:1'), r.e, .8, 1, .010, 5.0, glide=.13)
    solo((r['ney'], None), r.at(25), line('Eb4:3 Bb4:3 Bb4:1 A4:5 -:6 G4:2 F4:1 Eb4:3 D4:6 -:3 G4:2 F4:1 D4:5 -:1'), r.e, .8, 2, .013, 4.8, breath=.42, glide=.1)
    for b, n in ((3, 'D4'), (6, 'Eb4'), (11, 'A4'), (15, 'D4'), (19, 'Bb4'), (24, 'D4'), (30, 'Eb4')): tremolo(r, b, 1, n, 5, .5)
    return r, dict(low=-1, cello=-5, strings=-9, oh=-4, ah=-5, horn=-5, bow=-2, bowh=-5.5, ney=-5, santur2=-14, drum=-3, air=-19, boom=-5), \
        dict(low=.2, cello=.4, strings=.8, oh=1.0, ah=1.0, horn=.9, bow=.8, bowh=.8, ney=1.1, santur2=1.0, drum=.45, air=.7, boom=.5), hall(5.0, .8, .035), -18


PIECES = {'city': city, 'city_hunt': lambda: city(True), 'city_free': lambda: city(False, True), 'boss': boss, 'rival_battle': lambda: boss(116, True), 'palace': palace}

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    for name in sys.argv[2:] or PIECES:
        room, levels, wets, verb, loud = PIECES[name](); l, r = mix(room, levels, wets, verb, loud)
        x = np.stack([l, r], 1); p = (x * 32767 + np.random.default_rng(1).uniform(-.5, .5, x.shape)).astype('<i2')
        with wave.open(f'{out}/{name}.wav', 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(R); w.writeframes(p.tobytes())
        print(name, round(len(l) / R, 2), 's  peak', round(float(np.abs(x).max()), 3), flush=True)
