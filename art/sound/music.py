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


def soft(rg, f, seconds, attack=4.0, release=5.0, voices=4):
    """Gut strings bowed at the very edge of being heard: no buzz and no edge."""
    return sung(rg, f, seconds, attack, release, lambda g: np.exp(-g / 420), voices, 0.002, 0.004)


def drone(rg):
    """Two long breaths in a minute, and nearly nothing between them."""
    parts = []
    for i, (low, high) in enumerate(((D3, A3), (A2, D3))):
        at = 32 * i
        parts += [(at + 1, 1, -0.25, soft(rg, low, 20 * BEAT, 6, 8)), (at + 5, 0.5, 0.3, soft(rg, high, 15 * BEAT, 5, 7)),
                  (at + 8, 0.35, 0.0, hum(rg, high, 12 * BEAT, 4, 5))]
    return level(hall(loop(parts), 0.6, 3.0, 1600), -32)


# Three tunes, each heard about once in nine minutes: a song somebody half remembers. All begin at beat 6, once they are up.
TUNES = (
    ((6, (D4, 0), (A3, 3), (E4, 5), (D4, 7)), (20, (G3, 0), (A3, 2), (D4, 5)), (34, (E4, 0), (D4, 3), (A3, 5), (G3, 7)), (48, (A3, 0), (E3, 3), (D3, 6))),
    ((6, (A3, 0), (C4, 3), (D4, 5)), (18, (E4, 0), (D4, 2), (A3, 5)), (32, (G4, 0), (E4, 3), (D4, 5), (C4, 8)), (48, (A3, 0), (G3, 3), (D3, 6))),
    ((6, (D3, 0), (A3, 2), (D4, 5)), (20, (C4, 0), (G3, 3), (A3, 5)), (32, (D4, 0), (E4, 2), (A4, 5)), (46, (G4, 0), (D4, 3), (A3, 6))),
)


def plucks(rg, tune):
    """A lute, one string at a time, with room for each to die away."""
    parts = []
    for start, *notes in tune:
        for f, at in notes:
            parts.append((start + at + rg.uniform(-0.05, 0.05), rg.uniform(0.6, 0.9), 0.2, string(rg, f, 5.0, 0.2, 0.32, 0.7)))
        parts.append((start, 0.5, -0.3, string(rg, D3 if notes[0][0] != A3 else A2, 6.0, 0.1, 0.4, 0.6)))
    return level(hall(loop(parts), 0.7, 3.0, 1900), -29)


def fight(rg):
    """The household's tools as drums, one slow beat and a low note under it. No tune: it is heard oftenest of all."""
    parts = []
    for bar in range(BEATS // 4):
        b = 4 * bar
        parts += [(b, 1, 0, drum(rg, 56, 0.9)), (b + 2.5 + 0.5 * (bar % 2), 0.55, 0, drum(rg, 62, 0.7))]
        parts.append((b + (1 if bar % 2 else 3), 0.22, -0.5, wood(rg, 210, 0.05)))
        if bar % 4 == 3:
            parts.append((b + 3.5, 0.3, 0.3, drum(rg, 66, 0.5)))
        if bar % 2 == 0:
            parts.append((b, 0.3, 0.15, soft(rg, D2 if bar % 8 != 6 else E3 / 2, 8.6 * BEAT, 1.2, 2.0, 3)))
    return level(hall(loop(parts), 0.3, 1.6, 1800), -29)


def late(rg):
    """From minute 20: the bell, twice in a minute and far away."""
    parts = []
    for i in range(2):
        parts += [(32 * i + 2, 0.6, 0.0, bell(rg, D3, 9.0, 0.1)), (32 * i + 6, 0.4, -0.3, hum(rg, A2 if i else D3, 14 * BEAT, 4, 5, 8))]
    return level(hall(loop(parts), 1.0, 3.4, 1700), -31)


def crown(rg, low, high, seventh):
    """The third, at last: a low held note, and voices over it that come and go."""
    parts = []
    for i in range(4):
        at = 16 * i
        parts += [(at, 0.8, -0.3, soft(rg, low, 16.5 * BEAT, 3, 4)), (at, 0.4, 0.3, soft(rg, D3, 16.5 * BEAT, 3, 4))]
        if i % 2 == 0:
            for f, start, long in ((D4, 2, 4), (high, 6, 6), (seventh / 2, 12, 5)):
                parts.append((at + start, 0.45, 0.15, hum(rg, f, long * BEAT * 1.2, 1.0, 1.6, 7)))
    return level(hall(loop(parts), 0.7, 3.0, 1900), -28)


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
    "drone": drone, **{f"plucks.{i + 1}": lambda rg, tune=tune: plucks(rg, tune) for i, tune in enumerate(TUNES)}, "fight": fight, "late": late, "wind": wind,
    "crown.theirs": lambda rg: crown(rg, F3, F4, C4 * 2), "crown.ours": lambda rg: crown(rg, FS3, FS4, 554.37),
}
