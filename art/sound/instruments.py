"""The instruments of docs/THEME.md §6, reckoned from nothing but numbers: strings, viols, a cracked bell, a choir on
closed mouths, and the household's tools. Every sound is an array of samples; every chance comes from its name, so the
same script always makes the same files."""
import wave
import zlib

import numpy as np

SR = 44100
D2, A2, D3, E3, G3, A3, C4, D4, E4, G4, A4, C5, D5, A5, D6 = (
    73.42, 110.0, 146.83, 164.81, 196.0, 220.0, 261.63, 293.66, 329.63, 392.0, 440.0, 523.25, 587.33, 880.0, 1174.66)


def chance(name):
    return np.random.default_rng(zlib.crc32(name.encode()))


def clock(seconds):
    return np.arange(max(1, int(seconds * SR))) / SR


def curve(seconds, *points):
    """An envelope through (second, height) points."""
    return np.interp(clock(seconds), [p[0] for p in points], [p[1] for p in points])


def mix(*parts):
    """Sums (at second, gain, sound) parts."""
    end = max(int(at * SR) + len(s) for at, _, s in parts)
    out = np.zeros(end)
    for at, gain, s in parts:
        i = int(at * SR)
        out[i:i + len(s)] += gain * s
    return out


def band(x, low, high, order=2):
    """Keeps what lies between two pitches, softly."""
    n = len(x) * 2
    f = np.fft.rfftfreq(n, 1 / SR)
    f[0] = 1e-3
    keep = 1 / np.sqrt(1 + (low / f) ** (2 * order)) / np.sqrt(1 + (f / high) ** (2 * order))
    return np.fft.irfft(np.fft.rfft(x, n) * keep, n)[:len(x)]


def convolve(x, y):
    n = len(x) + len(y) - 1
    size = 1 << (n - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(y, size), size)[:n]


def noise(rg, seconds, low=20, high=20000, order=2):
    return band(rg.standard_normal(len(clock(seconds))), low, high, order)


def sweep(rg, seconds, f0, f1, width=0.6, shape=None):
    """Noise whose pitch glides from f0 to f1: a blade through air, a breath, flame drawn in."""
    n, size, hop = len(clock(seconds)), 1024, 256
    x = rg.standard_normal(n + 2 * size)
    window = np.hanning(size + 1)[:size]
    starts = np.arange(0, n + size, hop)
    frames = np.fft.rfft(x[starts[:, None] + np.arange(size)] * window, axis=1)
    f = np.maximum(np.fft.rfftfreq(size, 1 / SR), 20)
    centre = np.exp(np.interp(starts / max(1, n), [0, 1], [np.log(f0), np.log(f1)]))
    frames *= np.exp(-0.5 * (np.log2(f[None, :] / centre[:, None]) / width) ** 2)
    back = np.fft.irfft(frames, size, axis=1) * window
    out = np.zeros(n + 3 * size)
    for i, s in enumerate(starts):
        out[s:s + size] += back[i]
    out = out[size // 2:size // 2 + n]
    out /= np.max(np.abs(out)) + 1e-9
    return out if shape is None else out * shape


def let_go(x, share=0.35):
    """What still rings at its end dies away instead of stopping."""
    n = max(1, int(len(x) * share))
    x[-n:] *= np.cos(np.linspace(0, np.pi / 2, n)) ** 2
    return x


def rung(rg, f, seconds, ratios, decay, high=0.5, loose=0.01):
    """Something struck that rings: its parts at these ratios, the higher ones dying sooner (decay in seconds)."""
    t = clock(seconds)
    out = np.zeros(len(t))
    for i, r in enumerate(ratios):
        g = f * r * (1 + loose * rg.uniform(-1, 1))
        if g > SR * 0.45:
            continue
        out += (1 / (1 + i) ** high) * np.sin(2 * np.pi * g * t + rg.uniform(0, 0.4)) * np.exp(-t / (decay / (1 + 0.6 * i)))
    return let_go(out / (np.max(np.abs(out)) + 1e-9))


STEEL, WOOD, STONE = (1, 2.76, 5.4, 8.93), (1, 2.1, 3.4, 4.9), (1, 1.62, 2.35, 3.3, 4.7, 6.1)
BELL = (0.5, 1.0, 1.19, 1.5, 2.0, 2.52, 2.67, 3.01, 4.17, 5.43)


def steel(rg, f=1400, ring=0.35):
    return mix((0, 0.8, rung(rg, f, ring * 4, STEEL, ring, 0.4)), (0, 0.5, tick(rg, 3500)))


def wood(rg, f=320, ring=0.05):
    return mix((0, 1, rung(rg, f, ring * 7, WOOD, ring, 0.8)), (0, 0.35, tick(rg, 1200)))


def stone(rg, f=420, ring=0.035):
    return mix((0, 1, rung(rg, f, ring * 8, STONE, ring, 0.35, 0.05)), (0, 0.8, tick(rg, 2600)))


def glass(rg, f=2600, ring=0.5):
    return rung(rg, f, ring * 4, (1, 2.32, 4.25, 6.63), ring, 0.7)


def bell(rg, f, seconds=4.0, cracked=0.35):
    """The cracked bell: each part doubled a little apart, and an edge that buzzes while it is loud."""
    t = clock(seconds)
    out = np.zeros(len(t))
    for i, r in enumerate(BELL):
        g, fade = f * r, seconds * 0.36 / (0.7 + 0.45 * i)
        for apart in (1, 1 + 0.004 + 0.003 * cracked * rg.uniform(0.5, 1)):
            out += (0.9 ** i) * np.sin(2 * np.pi * g * apart * t + rg.uniform(0, 1)) * np.exp(-t / fade)
    out /= np.max(np.abs(out))
    buzz = band(np.clip(out * 4, -1, 1) - out, 1200, 5200) * np.exp(-t / 0.35)
    return let_go(out + cracked * buzz + mix((0, 0.25, tick(rg, 2200)), (0, 0, out))[:len(t)])


def tick(rg, f=2000, seconds=0.012):
    n = noise(rg, seconds * 6, f * 0.5, f * 2)
    out = n * np.exp(-clock(seconds * 6) / seconds)
    return out / (np.max(np.abs(out)) + 1e-9)


def thud(rg, f=70, seconds=0.35, dirt=0.3):
    """Something heavy that lands: a pitch that drops, and the ground's dirt."""
    t = clock(seconds)
    fall = f * (1 + 1.6 * np.exp(-t / 0.025))
    low = np.sin(2 * np.pi * np.cumsum(fall) / SR) * np.exp(-t / (seconds * 0.27))
    return low + dirt * noise(rg, seconds, 120, 1500) * np.exp(-t / 0.05)


def drum(rg, f=62, seconds=0.9):
    return mix((0, 1, thud(rg, f, seconds, 0.1)), (0, 0.35, rung(rg, f * 1.6, seconds, (1, 1.59, 2.14, 2.65), 0.12, 0.8)))


def grains(rg, seconds, often, kernel, shape=None):
    """Many small knocks, so many a second: stone on stone, a ratchet's teeth, embers."""
    n = len(clock(seconds))
    x = np.where(rg.random(n) < often / SR, rg.uniform(0.2, 1, n) * rg.choice([-1, 1], n), 0.0)
    if shape is not None:
        x = x * shape
    out = convolve(x, kernel)
    return out / (np.max(np.abs(out)) + 1e-9)


def scrape(rg, seconds, f=500, shape=None):
    shape = curve(seconds, (0, 0), (seconds * 0.15, 1), (seconds * 0.8, 0.8), (seconds, 0)) if shape is None else shape
    rough = grains(rg, seconds, 900, stone(rg, f, 0.012), shape)
    return mix((0, 1, rough), (0, 0.5, noise(rg, seconds, f * 0.4, f * 3) * shape / 3))


def embers(rg, seconds, often=40):
    return grains(rg, seconds, often, tick(rg, 3800, 0.004), curve(seconds, (0, 1), (seconds, 0.1)))


def flame(rg, seconds, f=500, shape=None):
    shape = curve(seconds, (0, 0), (0.04, 1), (seconds * 0.4, 0.5), (seconds, 0)) if shape is None else shape
    flutter = 1 + 0.45 * band(rg.standard_normal(len(clock(seconds))), 4, 22) * 30
    body = noise(rg, seconds, f * 0.3, f * 2.2) * np.clip(flutter, 0.2, 2.2)
    return mix((0, 1, body / (np.max(np.abs(body)) + 1e-9) * shape), (0, 0.25, embers(rg, seconds)))


def string(rg, f, seconds, bright=0.6, at=0.18, dull=1.0):
    """A plucked gut or wire string."""
    t = clock(seconds)
    out = np.zeros(len(t))
    for k in range(1, 40):
        g = f * k * np.sqrt(1 + 0.00012 * k * k)
        if g > 12000:
            break
        a = np.sin(np.pi * k * at) / k ** (1.9 - bright)
        out += a * np.sin(2 * np.pi * g * t) * np.exp(-t * dull * (1.6 + 0.09 * k * k * (1.3 - bright)) * (f / 220) ** 0.4)
    out /= np.max(np.abs(out)) + 1e-9
    return mix((0, 1, let_go(out)), (0, 0.12, tick(rg, 2500, 0.006)))


def sung(rg, f, seconds, attack, release, tone, voices=1, trill=0.003, breath=0.02):
    """A held note of one or more voices: tone(f) says how loud each part is at its pitch."""
    t = clock(seconds)
    out = np.zeros(len(t))
    for v in range(voices):
        sway = trill * np.sin(2 * np.pi * rg.uniform(4.4, 5.8) * t + rg.uniform(0, 6)) * np.clip(t / 0.8, 0, 1)
        drift = 0.0015 * np.interp(t, np.linspace(0, max(seconds, 0.1), 9), rg.standard_normal(9))
        phase = 2 * np.pi * np.cumsum(f * (1 + rg.uniform(-0.003, 0.003) * (voices > 1) + sway + drift)) / SR
        late = rg.uniform(0, 0.09) * (voices > 1)
        note = np.zeros(len(t))
        for k in range(1, 36):
            if f * k > 9000:
                break
            note += tone(f * k) / k * np.sin(k * phase + rg.uniform(0, 6))
        out += note * np.clip((t - late) / attack, 0, 1) ** 1.3
    out /= np.max(np.abs(out)) + 1e-9
    out += breath * noise(rg, seconds, 600, 5000) * np.clip(t / attack, 0, 1)
    return out * np.clip((seconds - t) / release, 0, 1) ** 1.2


def _peaks(f, *at):
    return sum(h * np.exp(-0.5 * (np.log2(f / c) / w) ** 2) for c, h, w in at)


def viol(rg, f, seconds, attack=0.25, release=0.4, voices=2):
    return sung(rg, f, seconds, attack, release, lambda g: 0.25 + _peaks(g, (290, 1, 0.4), (480, 0.8, 0.3), (1100, 0.7, 0.5), (2600, 0.35, 0.4)), voices, 0.0035, 0.03)


def gurdy(rg, f, seconds, attack=1.0, release=1.0):
    """The hurdy-gurdy: a wheel that never stops, and the little bridge that buzzes with its turns."""
    t = clock(seconds)
    out = sung(rg, f, seconds, attack, release, lambda g: 0.5 + _peaks(g, (400, 1, 0.5), (1500, 1.1, 0.5), (3200, 0.6, 0.4)), 2, 0.0008, 0.02)
    turn = 0.5 + 0.5 * np.sin(2 * np.pi * 1.0 * t + rg.uniform(0, 6))
    return out * (0.82 + 0.18 * turn) + 0.10 * band(np.clip(out * 5, -1, 1), 1500, 4500) * turn ** 3


def hum(rg, f, seconds, attack=0.5, release=0.7, voices=6):
    """A small choir on closed mouths."""
    return sung(rg, f, seconds, attack, release, lambda g: _peaks(g, (240, 1, 0.7), (620, 0.25, 0.4), (2100, 0.05, 0.4)) + 0.02, voices, 0.006, 0.015)


def room(x, seconds=0.9, wet=0.2, dark=3200, seed="court"):
    """The stone court round it."""
    rg = chance(seed)
    t = clock(seconds)
    echo = noise(rg, seconds, 180, dark, 1) * np.exp(-t / (seconds * 0.2)) * np.clip(t / 0.006, 0, 1)
    echo /= np.sqrt(np.sum(echo ** 2))
    return mix((0, 1, x), (0.012, wet, convolve(x, echo)))


def loudness(x):
    """How loud the loudest twentieth of a second is to an ear, in dB: pitches weighed as the ear weighs them (A)."""
    f = np.fft.rfftfreq(len(x), 1 / SR)
    f2 = f * f
    weigh = 1.26 * 12194 ** 2 * f2 ** 2 / ((f2 + 20.6 ** 2) * np.sqrt((f2 + 107.7 ** 2) * (f2 + 737.9 ** 2)) * (f2 + 12194 ** 2) + 1e-9)
    y = np.fft.irfft(np.fft.rfft(x) * weigh, len(x)) ** 2
    n = min(len(y), SR // 20)
    total = np.cumsum(np.concatenate([[0], y]))
    return 10 * np.log10(np.max(total[n:] - total[:-n]) / n + 1e-12)


def finish(x, target=-17.0, longest=None):
    """As loud as asked, never past full scale, no click at either end, and no silence kept."""
    x = band(x, 32, 17000)
    loud = np.nonzero(np.abs(x) > np.max(np.abs(x)) * 0.0016)[0]
    x = x[max(0, loud[0] - 30):loud[-1] + 1]
    if longest is not None:
        x = x[:int(longest * SR)]
    x = x * 10 ** ((target - loudness(x)) / 20)
    x = np.where(np.abs(x) < 0.6, x, np.sign(x) * (0.6 + 0.34 * np.tanh((np.abs(x) - 0.6) / 0.34)))
    edge, tail = min(len(x), 60), min(len(x) // 3, int(0.03 * SR))
    x[:edge] *= np.linspace(0, 1, edge)
    x[-tail:] *= np.linspace(1, 0, tail)
    return x


def save(path, x, rate=SR):
    """One channel, or two as rows of an array."""
    x = np.atleast_2d(x)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(x.shape[0])
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes((np.clip(x.T, -1, 1) * 32767).astype("<i2").tobytes())
