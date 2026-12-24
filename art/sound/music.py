"""The music (docs/THEME.md §6): layers of one length that are played together and brought in and out by what happens.
All of it stands on D and A with the third left out; only who wears the crown sounds it, F or F sharp."""
from instruments import *

BEAT = 60 / 66
BEATS = 64
LONG = BEATS * BEAT
F3, F4, FS3, FS4 = 174.61, 349.23, 185.0, 369.99


def loop(parts):
    """Two channels; what sounds on past the end is heard at the beginning, so it goes round without a seam."""
    n = int(LONG * SR)
    out = np.zeros((2, n))
    for at, gain, side, s in parts:
        i = int(at * BEAT * SR) % n
        for c, share in enumerate((np.sqrt((1 - side) / 2), np.sqrt((1 + side) / 2))):
            late = i + (0 if c == 0 else int(0.0004 * SR * side))
            where = (late + np.arange(len(s))) % n
            np.add.at(out[c], where, gain * share * s)
    return out


def hall(x, wet, seconds=2.4, dark=2600):
    """A big empty hall, another in each ear."""
    n = x.shape[1]
    t = clock(seconds)
    out = []
    for c in range(2):
        rg = chance(f"hall {c}")
        echo = noise(rg, seconds, 160, dark, 1) * np.exp(-t / (seconds * 0.2)) * np.clip(t / 0.02, 0, 1)
        echo /= np.sqrt(np.sum(echo ** 2))
        ring = np.zeros(n)
        ring[:len(echo)] = echo[:n]
        out.append(x[c] + wet * np.fft.irfft(np.fft.rfft(x[c]) * np.fft.rfft(ring), n))
    return np.array(out)


def level(x, target):
    x = x * 10 ** ((target - loudness(x.mean(axis=0))) / 20)
    return np.tanh(x * 1.05) / 1.05


def drone(rg):
    parts = []
    for i in range(4):  # each breath of the wheel overlaps the next
        at = 16 * i
        parts += [(at, 1, -0.25, gurdy(rg, D2, 19 * BEAT, 2.5, 3)), (at + 1, 0.55, 0.3, gurdy(rg, A2, 18 * BEAT, 3, 3))]
    for at, f, side in ((8, D3, -0.5), (24, A2, 0.5), (40, D3, 0.4), (52, E3, -0.4)):
        parts.append((at, 0.35, side, hum(rg, f, 9 * BEAT, 2.5, 3)))
    return level(hall(loop(parts), 0.5), -25)


def plucks(rg):
    """A lute that remembers half a song."""
    phrases = [(0, (D4, 0), (A3, 1.5), (D4, 2), (E4, 3), (G4, 4)), (8, (A4, 0), (G4, 1.5), (E4, 2.5), (D4, 4)),
               (18, (C5, 0), (A4, 1), (G4, 2), (A4, 3.5)), (26, (E4, 0), (D4, 1), (A3, 2.5)),
               (34, (D4, 0), (E4, 1), (G4, 1.5), (A4, 2), (D5, 4)), (42, (C5, 0), (A4, 1.5), (E4, 2.5), (G4, 3.5)),
               (50, (A4, 0), (G4, 1), (E4, 2), (D4, 3), (A3, 4.5)), (58, (D4, 0), (A3, 2))]
    parts = []
    for start, *notes in phrases:
        for f, at in notes:
            parts.append((start + at + rg.uniform(-0.03, 0.03), rg.uniform(0.6, 1), 0.25, string(rg, f, 3.2, 0.55)))
        parts.append((start, 0.7, -0.35, string(rg, notes[0][0] / 2 if notes[0][0] < 400 else D3, 4.0, 0.4)))
    return level(hall(loop(parts), 0.45), -25)


def fight(rg):
    """The household's tools as drums, and viols that do not let go."""
    parts = []
    for bar in range(BEATS // 4):
        b = 4 * bar
        parts += [(b, 1.1, 0, drum(rg, 58, 0.8)), (b + 2.5, 0.7, 0, drum(rg, 66, 0.6)), (b + 3, 0.8, 0.1, drum(rg, 58, 0.6))]
        parts += [(b + 1, 0.5, -0.5, stone(rg, 460)), (b + 3, 0.5, -0.5, stone(rg, 430)), (b + 1, 0.35, -0.5, steel(rg, 1500, 0.1))]
        for k in range(8):  # a broom, and keys on the off beats
            swish = noise(rg, 0.16, 1800, 7000) * curve(0.16, (0, 0), (0.05, 1), (0.16, 0))
            parts.append((b + k / 2 + rg.uniform(-0.01, 0.01), 0.10 if k % 2 else 0.17, 0.5, swish))
        if bar % 2:
            parts.append((b + 3.5, 0.22, 0.6, rung(rg, 3200, 0.4, STEEL, 0.08)))
        line = (D3, D3, A3, D3, G3, D3, A3, C4) if bar % 4 != 3 else (D3, D3, A3, C4, A3, G3, E3, C4)
        for k, f in enumerate(line):
            parts.append((b + k / 2, 0.42 if k % 2 else 0.6, -0.2, viol(rg, f, 0.40, 0.03, 0.15, 2)))
        parts.append((b, 0.5, 0.2, viol(rg, D2 if bar % 4 != 3 else A2 / 2 * 1.0, 4.2 * BEAT, 0.3, 0.5, 2)))
    return level(hall(loop(parts), 0.25, 1.4), -22)


def late(rg):
    """From minute 20: the bell."""
    parts = []
    for i in range(4):
        parts += [(16 * i, 1, 0.0, bell(rg, D3, 9.0, 0.35)), (16 * i + 8, 0.45, 0.3, bell(rg, A2, 8.0, 0.3))]
        parts.append((16 * i + 2, 0.45, -0.3, hum(rg, A2 if i % 2 else D3, 12 * BEAT, 3, 4, 8)))
    return level(hall(loop(parts), 0.6, 3.0), -25)


def crown(rg, low, high, seventh):
    """The third, at last."""
    parts = []
    for i in range(4):
        at = 16 * i
        parts += [(at, 0.9, -0.3, viol(rg, low, 15.5 * BEAT, 2.0, 2.5, 3)), (at, 0.5, 0.3, viol(rg, D3, 15.5 * BEAT, 2.0, 2.5, 2))]
        for f, start, long in ((D4, 0, 3), (high, 3, 5), (E4, 8, 2), (high, 10, 3), (A4 if i % 2 else seventh, 13, 3)):
            parts.append((at + start, 0.8, 0.15, hum(rg, f, long * BEAT * 1.15, 0.4, 0.8, 7)))
    return level(hall(loop(parts), 0.55, 2.8), -23)


def wind(rg):
    """Not music: the night over the court. An owl nobody sees, once."""
    n = int(LONG * SR)
    t = np.arange(n) / SR
    out = []
    for c in range(2):
        x = rg.standard_normal(n)
        layers = np.zeros(n)
        for f, w in ((260, 1.0), (520, 0.6), (1100, 0.25)):
            f_ = np.fft.rfftfreq(n, 1 / SR)
            f_[0] = 1e-3
            part = np.fft.irfft(np.fft.rfft(x) * np.exp(-0.5 * (np.log2(f_ / f) / 0.5) ** 2), n)
            slow = sum(np.sin(2 * np.pi * k / LONG * t + rg.uniform(0, 6)) / 2 for k in rg.integers(2, 9, 3))
            layers += w * part / np.std(part) * (0.55 + 0.3 * slow)
        out.append(layers)
    out = np.array(out) * 0.1
    hoot = lambda f, s: sung(rg, f, s, 0.06, 0.12, lambda g: np.exp(-g / 500), 1, 0.004, 0.05)
    out += 0.05 * hall(loop([(30, 1, 0.7, hoot(392, 0.35)), (30.7, 0.7, 0.7, hoot(370, 0.2)), (31.0, 1, 0.7, hoot(370, 0.7))]), 1.2)
    return level(out, -33)


LAYERS = {
    "drone": drone, "plucks": plucks, "fight": fight, "late": late, "wind": wind,
    "crown.theirs": lambda rg: crown(rg, F3, F4, C4 * 2), "crown.ours": lambda rg: crown(rg, FS3, FS4, 554.37),
}
