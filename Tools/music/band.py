"""The players: every instrument is calculated, nothing is sampled. Notes wrap round the end, so every piece loops without a seam."""
import numpy as np
from scipy.signal import fftconvolve, butter, sosfilt, sosfiltfilt
R = 44100
rng = np.random.default_rng(11)


class Tape:
    """A mono track of fixed length that is a circle."""
    def __init__(s, seconds): s.n = int(round(seconds * R)); s.x = np.zeros(s.n, np.float64)
    def add(s, at, y, gain=1.0):
        i = int(round(at * R)) % s.n
        while len(y):
            m = min(len(y), s.n - i); s.x[i:i + m] += y[:m] * gain; y = y[m:]; i = 0


def ring(x, h):
    """Convolution round the circle."""
    n = len(x); y = fftconvolve(np.concatenate([x[-len(h):], x]), h)[len(h):len(h) + n]
    return y


def curve(points, n):
    t = np.linspace(0, 1, n); p = np.array(points); return np.interp(t, p[:, 0], p[:, 1])


def slow_noise(n, hz):
    m = max(4, int(n / R * hz) + 3); return np.interp(np.linspace(0, m - 1, n), np.arange(m), rng.standard_normal(m))


def saw(f, phase=None):
    """Band-limited saw that follows a pitch curve."""
    dt = f / R; p = (np.cumsum(dt) + (rng.random() if phase is None else phase)) % 1.0; y = 2 * p - 1
    a = p < dt; t = p[a] / dt[a]; y[a] -= t + t - t * t - 1
    a = p > 1 - dt; t = (p[a] - 1) / dt[a]; y[a] -= t * t + t + t + 1
    return y


def shape(peaks, tilt=0.0, low=0.0, top=9000, n=4096):
    """A resonant body: peaks of (hertz, gain, width in octaves) over a slope of so many dB per octave."""
    f = np.fft.rfftfreq(n, 1 / R); f[0] = 1; g = np.full(len(f), 0.0)
    for hz, gain, width in peaks: g += gain * np.exp(-0.5 * (np.log2(f / hz) / width) ** 2)
    g *= 10 ** (tilt * np.log2(np.maximum(f, 60) / 440) / 20)
    if low: g *= 1 / np.sqrt(1 + (low / f) ** 6)
    g *= 1 / np.sqrt(1 + (f / top) ** 8)
    h = np.roll(np.fft.irfft(g, n), n // 2) * np.hanning(n); return h


BODY = {
    'cello': shape([(110, .8, .5), (230, 1.0, .35), (420, .9, .3), (900, .55, .35), (2300, .30, .4)], -1.0, 55, 6500),
    'low': shape([(75, 1.0, .6), (160, 1.0, .45), (330, .7, .4), (800, .35, .5)], -2.5, 34, 3600),
    'strings': shape([(290, 1.0, .5), (480, .9, .35), (1000, .7, .4), (2600, .38, .5), (4500, .12, .5)], -1.6, 140, 8000),
    'kamancheh': shape([(300, .7, .35), (560, 1.1, .25), (980, .8, .22), (1750, .75, .25), (3100, .42, .3)], -1.2, 170, 7800),
    'ah': shape([(260, .35, .6), (680, 1.2, .24), (1120, .85, .18), (2650, .36, .16), (3400, .24, .16)], -2.0, 90, 6000),
    'oh': shape([(240, .55, .5), (440, 1.2, .26), (800, .60, .2), (2500, .16, .18), (3200, .10, .16)], -2.5, 70, 5200),
    'oo': shape([(210, .8, .5), (320, 1.1, .3), (700, .25, .22), (2300, .06, .2)], -3.0, 60, 4000),
    'horn': shape([(180, .9, .6), (420, 1.0, .5), (900, .55, .5), (1700, .22, .5)], -2.6, 48, 4200),
}


def arc(n, rise, fall, power=1.0):
    e = np.ones(n); a = min(n // 2, int(rise * R)); b = min(n - a, int(fall * R))
    e[:a] = np.sin(np.linspace(0, np.pi / 2, a)) ** 2; e[n - b:] *= np.cos(np.linspace(0, np.pi / 2, b)) ** 2
    return e ** power


def section(tape, at, long, hertz, vel, players, rise=.35, fall=.5, swell=None, spread=6.0, vib=.0035, rate=5.2):
    """Several players on one note: each a little late, a little out, with a vibrato of his own."""
    n = int((long + fall) * R); out = np.zeros(n)
    for p in range(players):
        t = np.arange(n) / R
        cents = rng.normal(0, spread) + slow_noise(n, 3.0) * 2.4 + slow_noise(n, .7) * 2.0
        v = vib * np.clip((t - .25) / .6, 0, 1) * np.sin(2 * np.pi * (rate * rng.uniform(.9, 1.1)) * t + rng.uniform(0, 6.28))
        f = hertz * 2 ** (cents / 1200) * (1 + v)
        late = int(abs(rng.normal(0, .018)) * R); y = saw(f) * arc(n, rise * rng.uniform(.8, 1.25), fall) * (1 + .10 * slow_noise(n, 2.5))
        out[late:] += y[:n - late]
    if swell is not None: out *= curve(swell, n)
    tape.add(at, out, vel / np.sqrt(players))


def solo(tapes, at, line, beat, vel, octave=1.0, vib=.009, rate=5.6, noise=.05, glide=.07, orn=True, breath=None):
    """One bow, one phrase. line: (hertz or None, beats). tapes: soft and bright; he plays into the bright one as he presses."""
    soft, hard = tapes; total = sum(b for _, b in line) * beat; n = int((total + .5) * R)
    lf = np.zeros(n); amp = np.zeros(n); i = 0; last = None; t = np.arange(n) / R; vibr = np.zeros(n); scratch = np.zeros(n)
    first = next(h for h, _ in line if h)
    lf[:] = np.log2(first * octave)
    for k, (h, b) in enumerate(line):
        m = int(b * beat * R); j = min(n, i + m)
        if h:
            goal = np.log2(h * octave); lf[i:] = goal
            if last is not None:
                g = min(m // 2, int(glide * rng.uniform(.7, 1.4) * (1.5 if abs(goal - last) > .3 else 1) * R)); lf[i:i + g] = last + (goal - last) * (1 - np.cos(np.linspace(0, np.pi, g))) / 2
            else:
                g = int(.09 * R); lf[i:i + g] = goal - .04 * (1 - np.linspace(0, 1, g)) ** 2
            if orn and b >= 3 and last is not None and rng.random() < .55:      # A turn, as the voice of a kamancheh does.
                o = int(.055 * R); lf[i + g:i + g + o] = goal + 1.6 / 12; lf[i + g:i + g + 2 * o] = np.convolve(lf[i + g:i + g + 2 * o], np.ones(400) / 400, 'same') if 2 * o > 800 else lf[i + g:i + g + 2 * o]
                lf[i + g + 2 * o - 260:i + g + 2 * o] = goal
                lf[i + g:i + g + 200] = goal
            s = np.linspace(0, 1, j - i); lng = b * beat
            top = min(1.0, .72 + .1 * b) * rng.uniform(.92, 1.05)
            amp[i:j] = top * (.62 + .38 * np.sin(np.pi * np.clip(s * .92 + .06, 0, 1)) ** .8)
            vibr[i:j] = np.clip((s * lng - .22) / .5, 0, 1) * min(1, lng / .7)
            q = min(j - i, int(.05 * R)); scratch[i:i + q] += np.linspace(1, 0, q)
            last = goal; end = j
        else: last = None
        i = j
    amp[end:] = 0
    k = np.hanning(int(.055 * R)); k /= k.sum(); amp = np.convolve(amp, k, 'same')
    tail = min(n - end, int(.4 * R)); amp[end:end + tail] = np.maximum(amp[end:end + tail], amp[end - 1200] * np.exp(-np.linspace(0, 7, tail)))
    k = np.hanning(700); k /= k.sum(); lf = np.convolve(np.pad(lf, 350, 'edge'), k, 'same')[350:-350]
    r = rate * (1 + .07 * slow_noise(n, 1.2)); f = 2 ** lf * (1 + vib * vibr * np.sin(2 * np.pi * np.cumsum(r) / R) + .0012 * slow_noise(n, 14) + .0015 * slow_noise(n, 3))
    if breath is None:
        y = saw(f) + .35 * saw(f * 1.0008); hiss = rng.standard_normal(n) * (noise + .5 * scratch) * (.6 + .4 * (y > 0))
        z = (y * .75 + hiss) * amp; press = np.clip((amp - .35) / .65, 0, 1)
        soft.add(at, z * (1 - .65 * press), vel); hard.add(at, z * press, vel); return
    # A reed flute: few overtones, much air, the second octave leaning in as he blows harder.
    p = 2 * np.pi * np.cumsum(f) / R; b = np.clip(amp, 0, 1.1); wob = 1 + .16 * vibr * np.sin(2 * np.pi * np.cumsum(r) / R + .8)
    y = np.sin(p) + (.30 + .35 * b) * np.sin(2 * p + .4) + .34 * b * np.sin(3 * p + 1) + .13 * b * b * np.sin(4 * p) + .10 * b * b * np.sin(5 * p + 2) + .04 * b * np.sin(7 * p)
    air = rng.standard_normal(n); c = 2 ** np.median(lf); sos = butter(2, [c * .9, min(c * 3.6, 5200)], 'band', fs=R, output='sos'); air = sosfilt(sos, air)
    tune = sosfilt(butter(2, [c * .92, c * 1.15], 'band', fs=R, output='sos'), rng.standard_normal(n))
    soft.add(at, (y * .60 + air * (.42 * breath * amp + .7 * scratch) + tune * breath * 1.5) * amp * wob, vel)


_plucks = {}
def santur(tape, at, hertz, vel, long=3.2, dark=1.0):
    """Four thin strings struck by a light hammer."""
    key = (round(hertz, 2), int(vel * 5), long, dark, rng.integers(3))
    if key not in _plucks:
        n = int(long * R); t = np.arange(n) / R; y = np.zeros(n); hard = .35 + .65 * min(1, vel)
        for s in range(3):
            f0 = hertz * 2 ** (rng.normal(0, 2.2) / 1200)
            for k in range(1, 34):
                f = f0 * k * np.sqrt(1 + 3.2e-4 * k * k)
                if f > 15000: break
                a = abs(np.sin(np.pi * k * .115)) / k ** (.55 + .75 * (1 - hard) + .25 * dark) * np.exp(-f / (5200 * hard + 1500))
                d = (.55 + .0009 * f * dark ** .5 + .10 * k ** .5) * (1.0 + .3 * s)
                y += a * np.exp(-t * d) * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28))
        c = int(.012 * R); y[:c] += rng.standard_normal(c) * np.exp(-np.linspace(0, 7, c)) * .5 * hard
        y[:60] *= np.linspace(0, 1, 60); y *= arc(n, 0.0005, .3); _plucks[key] = y / np.abs(y).max()
    tape.add(at, _plucks[key], vel)


def skin(tape, at, hertz, vel, decay=.32, bend=.5, rattle=0.0, slap=.25, long=1.0):
    """A stretched skin: the pitch falls as it calms down; rings on the frame answer."""
    n = int(long * R); t = np.arange(n) / R; y = np.zeros(n); hertz *= rng.uniform(.985, 1.015)
    for r, a, d in ((1, 1, 1), (1.594, .55, .62), (2.136, .42, .5), (2.296, .25, .42), (2.653, .25, .36), (2.918, .18, .3), (3.6, .12, .24)):
        f = hertz * r * (1 + bend * np.exp(-t * 26) * (.4 + .6 * vel)); y += a * np.exp(-t / (decay * d)) * np.sin(2 * np.pi * np.cumsum(f) / R + rng.uniform(0, 1))
    c = int(.03 * R); s = rng.standard_normal(c) * np.exp(-np.linspace(0, 8, c)); y[:c] += np.convolve(s, np.ones(6) / 6, 'same') * slap * 4
    if rattle:
        z = rng.standard_normal(n); z = sosfilt(butter(2, [4200, 11000], 'band', fs=R, output='sos'), z)
        y += z * rattle * np.exp(-t / .11) * (.45 + .55 * np.abs(np.sin(2 * np.pi * 31 * t + rng.uniform(0, 3)))) * np.clip(t / .006, 0, 1)
    tape.add(at, y * arc(n, .0004, .1), vel)


def boom(tape, at, vel, hertz=41, long=3.5):
    n = int(long * R); t = np.arange(n) / R; f = hertz * (1 + 1.3 * np.exp(-t * 17))
    y = np.sin(2 * np.pi * np.cumsum(f) / R) * np.exp(-t * 1.5); y = np.tanh(y * 1.6)
    z = rng.standard_normal(n); z = sosfilt(butter(2, 240, fs=R, output='sos'), z) * np.exp(-t * 7) * 2.2
    tape.add(at, (y + z) * arc(n, .002, .6), vel)


def breath_in(tape, at, long, vel, low=300, high=6000):
    """Air that rushes towards a moment."""
    n = int(long * R); z = rng.standard_normal(n); a = sosfilt(butter(2, [low, low * 3], 'band', fs=R, output='sos'), z); b = sosfilt(butter(2, [high * .4, high], 'band', fs=R, output='sos'), z)
    s = np.linspace(0, 1, n); tape.add(at - long, (a * (1 - s) + b * s) * s ** 3.2 * arc(n, .01, .02), vel)


def hall(seconds, bright, pre=.02, seed=3):
    g = np.random.default_rng(seed); n = int(seconds * 1.15 * R); t = np.arange(n) / R; out = []
    for ch in (0, 1):
        h = np.zeros(n); z = g.standard_normal(n)
        for lo, hi, t60 in ((60, 250, 1.05), (250, 900, 1.0), (900, 2800, .78), (2800, 6000, .5 * bright), (6000, 12000, .28 * bright)):
            h += sosfiltfilt(butter(2, [lo, hi], 'band', fs=R, output='sos'), z) * 10 ** (-3 * t / (seconds * t60))
        h *= np.clip(t / .05, .15, 1); p = int(pre * R); h = np.concatenate([np.zeros(p), h])
        for k in range(9):
            i = int((.009 + .075 * g.random() ** 1.3) * R); h[i] += g.choice([-1, 1]) * .9 * np.sqrt(n) * .012 * (1 - k / 14)
        out.append(h / np.sqrt((h ** 2).sum()))
    return out


def place(x, pan):
    a = (pan + 1) * np.pi / 4; d = int(abs(pan) * .00055 * R); l, r = x * np.cos(a) * 1.414, x * np.sin(a) * 1.414
    return (np.roll(l, d), r) if pan > 0 else (l, np.roll(r, d))


def cut(x, lo=None, hi=None, order=2):
    n = len(x); f = np.fft.rfftfreq(n, 1 / R); X = np.fft.rfft(x)
    if lo: X *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** (2 * order))
    if hi: X *= 1 / np.sqrt(1 + (f / hi) ** (2 * order))
    return np.fft.irfft(X, n)


def master(l, r, loud):
    """Glue, a little warmth, and an even loudness. Works round the circle."""
    n = len(l); f = np.maximum(np.fft.rfftfreq(n, 1 / R), 1); s = lambda hz, w: 1 / (1 + (hz / f) ** w)
    eq = 10 ** ((5.0 * s(1500, 2.2) + 6.5 * s(4200, 2.4) - 2.2 * np.exp(-.5 * (np.log2(f / 300) / .6) ** 2)) / 20) / np.sqrt(1 + (24 / f) ** 6)
    l, r = (np.fft.irfft(np.fft.rfft(x) * eq, n) for x in (l, r)); m = np.sqrt(np.maximum(ring((l * l + r * r) / 2, np.hanning(int(.18 * R)) / np.hanning(int(.18 * R)).sum()), 1e-12)); m = np.roll(m, -int(.09 * R))
    ref = np.sqrt(np.mean(m ** 2)) * 1.15; g = np.minimum(1, (m / ref) ** (-.38)); l, r = l * g, r * g
    k = 10 ** (loud / 20) / np.sqrt(np.mean(cut(l, 55) ** 2 + cut(r, 55) ** 2) / 2); l, r = l * k, r * k
    f = lambda x: np.tanh(x * .95) / .95
    l, r = f(l), f(r); top = max(np.abs(l).max(), np.abs(r).max()); s = min(1, .93 / top); return l * s, r * s
