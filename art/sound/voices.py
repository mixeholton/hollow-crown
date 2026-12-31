"""Every Claimant's own voice (docs/THEME.md §6): no words, only what a throat does by itself when it lifts, is hit, falls or
is pleased. Reckoned like the rest: folds that open and shut at a pitch, breath between them, and a mouth that goes from one
vowel to the next, longer in a big body and shorter in a small one."""
from effects import SOUNDS
from instruments import *

# The four lowest rings of a grown man's mouth at each vowel, in Hz.
MOUTH = {
    "a": (730, 1090, 2440, 3400), "o": (570, 840, 2410, 3300), "u": (310, 870, 2240, 3200), "e": (530, 1840, 2480, 3500),
    "i": (280, 2250, 2950, 3600), "r": (490, 1350, 1700, 3300), "m": (240, 1000, 2100, 3100),
}
WIDE = (80, 100, 140, 220)


class Voice:
    """pitch: Hz at rest; size: how long the mouth, 1 a man's; rough and breath 0 to 1; body: man, beast, wood (a made one)."""

    def __init__(self, pitch, size=1.0, rough=0.2, breath=0.2, body="man", mood="calm"):
        self.pitch, self.size, self.rough, self.breath, self.body, self.mood = pitch, size, rough, breath, body, mood


def throat(rg, f, voice, tense):
    """The folds: a puff at each opening, no two alike."""
    n = len(f)
    wander = np.interp(np.arange(n), np.linspace(0, n, max(3, n // 900)), rg.standard_normal(max(3, n // 900)))
    phase = np.cumsum(f * (1 + 0.012 * wander)) / SR
    turn, at = np.floor(phase).astype(int), phase % 1
    open_ = 0.72 - 0.3 * tense
    rise = 0.62 * open_
    puff = np.where(at < rise, 0.5 - 0.5 * np.cos(np.pi * at / rise), np.where(at < open_, np.cos(0.5 * np.pi * (at - rise) / (open_ - rise)), 0))
    each = 1 + (0.06 + 0.35 * voice.rough) * rg.uniform(-1, 1, turn[-1] + 2)
    if voice.rough > 0.45:
        each[1::2] *= 1 - 0.5 * voice.rough  # every other one weaker: a growl an octave below
    puff = puff * each[turn]
    buzz = np.diff(puff, prepend=puff[0]) * SR / f / 6
    air = band(rg.standard_normal(n), 700, 7000) * (0.25 + puff)
    return buzz + (0.05 + 0.5 * voice.breath) * air


def mouth(x, vowels, voice):
    """Rings as the mouth does, gliding through (share of the time, vowel, how open) points."""
    size, hop = 1024, 128
    n = len(x)
    x = np.concatenate([np.zeros(size), x, np.zeros(2 * size)])
    window = np.hanning(size + 1)[:size]
    starts = np.arange(0, n + size, hop)
    frames = np.fft.rfft(x[starts[:, None] + np.arange(size)] * window, axis=1)
    f = np.fft.rfftfreq(size, 1 / SR)
    share = np.clip((starts - size / 2) / n, 0, 1)
    when = [v[0] for v in vowels]
    shape = np.zeros_like(frames)
    for k in range(4):
        centre = np.interp(share, when, [MOUTH[v[1]][k] for v in vowels]) / voice.size
        wide = WIDE[k] * (1.6 if voice.body == "beast" else 1.0)
        # A resonance as it is: it turns the phase too, so that each puff rings on and does not only sound louder.
        ring = centre[:, None] ** 2 / (centre[:, None] ** 2 - f[None, :] ** 2 + 1j * wide * f[None, :])
        shape += ring * (1, -0.7, 0.5, -0.3)[k]
    frames *= shape * np.interp(share, when, [v[2] for v in vowels])[:, None]
    back = np.fft.irfft(frames, size, axis=1) * window
    out = np.zeros(len(x) + size)
    for i, s in enumerate(starts):
        out[s:s + size] += back[i]
    return out[size:size + n]


def say(rg, voice, seconds, pitch, vowels, loud, tense=0.5):
    """One sound of it: pitch and loudness through (share of the time, height) points."""
    share = np.linspace(0, 1, len(clock(seconds)))
    f = voice.pitch * np.interp(share, *zip(*pitch))
    x = mouth(throat(rg, f, voice, tense), vowels, voice) * np.interp(share, *zip(*loud))
    if voice.body == "beast":
        x = x * (1 + 0.5 * np.sin(2 * np.pi * np.cumsum(np.full(len(x), 31.0)) / SR))
    if voice.body == "wood":  # it comes out of a hollow case: a box that rings, and a joint that knocks
        x = mix((0, 1, x), (0.004, 0.8, convolve(x, rung(rg, 210 / voice.size, 0.18, WOOD, 0.03))[:len(x)] / 40))
    return x / (np.max(np.abs(x)) + 1e-9)


def gasp(rg, voice, seconds, vowel, up=True):
    """Breath alone, in or out."""
    n = len(clock(seconds))
    x = band(rg.standard_normal(n), 500, 6500)
    x = mouth(x, ((0, vowel, 1), (1, "a" if up else "u", 1)), voice)
    return x / np.max(np.abs(x)) * curve(seconds, (0, 0), (seconds * (0.7 if up else 0.15), 1), (seconds, 0))


def effort(rg, voice):
    """A heavy blow, or a craft at its hardest: hup, hah, hngh."""
    v = rg.choice(["a", "o", "r", "e"])
    s = rg.uniform(0.17, 0.27) * (0.8 + 0.25 * voice.size)
    top = rg.uniform(1.35, 1.6)
    return mix((0, 0.22, gasp(rg, voice, 0.07, v, False)), (0.035, 1, say(rg, voice, s, ((0, top * 0.85), (0.2, top), (1, 0.85)),
               ((0, v, 0.7), (0.4, v, 1), (1, "u" if v != "e" else "r", 0.5)), ((0, 0), (0.08, 1), (0.45, 0.75), (1, 0)), 0.8)))


def hurt(rg, voice):
    """Hit hard: the air is knocked out of him."""
    v = rg.choice(["a", "r", "e"])
    s = rg.uniform(0.24, 0.34) * (0.8 + 0.25 * voice.size)
    top = rg.uniform(1.6, 2.0)
    return mix((0, 1, say(rg, voice, s, ((0, top), (0.25, top * 0.92), (1, 0.8)), ((0, "r", 0.8), (0.25, v, 1), (1, "m", 0.35)), ((0, 0), (0.05, 1), (0.35, 0.7), (1, 0)), 0.9)),
               (s * 0.8, 0.25, gasp(rg, voice, 0.16, v, False)))


def fall(rg, voice):
    """The last of it: down, and out."""
    s = 0.85 * (0.75 + 0.3 * voice.size)
    return mix((0, 1, say(rg, voice, s, ((0, 1.75), (0.15, 1.6), (0.6, 1.0), (1, 0.62)), ((0, "a", 1), (0.35, "o", 0.9), (0.8, "u", 0.6), (1, "m", 0.3)), ((0, 0), (0.05, 1), (0.4, 0.7), (1, 0)), 0.6)),
               (s * 0.75, 0.3, gasp(rg, voice, 0.5, "o", False)))


def proud(rg, voice):
    """Pleased: a kill, a level. Each by his mood."""
    p = lambda *points: points
    if voice.mood == "laughs":
        parts = [(0.15 * i, 1 - 0.13 * i, say(rg, voice, 0.11, p((0, 1.55 - 0.1 * i), (1, 1.2 - 0.08 * i)), p((0, "e", 0.6), (0.4, "a", 1), (1, "e", 0.4)), p((0, 0), (0.15, 1), (1, 0)), 0.6)) for i in range(5)]
        return mix(*parts, *[(0.15 * i + 0.1, 0.14, gasp(rg, voice, 0.06, "e", False)) for i in range(5)])
    if voice.mood == "roars":
        return say(rg, voice, 0.75, p((0, 1.0), (0.2, 1.5), (0.7, 1.35), (1, 0.8)), p((0, "o", 0.7), (0.25, "a", 1), (1, "o", 0.5)), p((0, 0), (0.12, 1), (0.6, 0.85), (1, 0)), 0.95)
    if voice.mood == "hums":
        return mix((0, 0.8, say(rg, voice, 0.24, p((0, 1.0), (1, 1.05)), p((0, "m", 1), (1, "m", 1)), p((0, 0), (0.2, 1), (1, 0)), 0.2)),
                   (0.27, 1, say(rg, voice, 0.5, p((0, 1.33), (0.4, 1.33), (1, 1.12)), p((0, "m", 1), (1, "m", 0.8)), p((0, 0), (0.12, 1), (0.6, 0.7), (1, 0)), 0.2)))
    return mix((0, 0.18, gasp(rg, voice, 0.1, "a", False)), (0.05, 1, say(rg, voice, 0.42, p((0, 1.05), (0.3, 1.3), (1, 0.85)), p((0, "a", 0.7), (0.4, "a", 1), (1, "m", 0.4)), p((0, 0), (0.12, 1), (0.5, 0.6), (1, 0)), 0.4)))


# pitch, size, rough, breath, body, mood. Big is low and long, small high and short, whatever they are; made ones sound out of a case.
VOICES = {name: Voice(*v) for name, v in {
    # the first ten
    "brakka": (118, 1.18, 0.35, 0.1, "man", "roars"), "grael": (104, 1.06, 0.25, 0.15), "kesh": (150, 0.96, 0.15, 0.5),
    "mordaunt": (84, 1.12, 0.5, 0.3), "quill": (146, 0.94, 0.1, 0.35, "man", "hums"), "vesper": (205, 0.86, 0.1, 0.35, "man", "hums"),
    "ilse": (232, 0.85, 0.1, 0.15), "rook": (122, 0.98, 0.4, 0.15, "man", "laughs"), "sorrel": (196, 0.88, 0.15, 0.45, "man", "hums"),
    "wren": (188, 0.86, 0.3, 0.4, "man", "hums"),
    # the forty after them
    "tobias": (88, 1.2, 0.25, 0.15, "man", "roars"), "linnet": (248, 0.82, 0.05, 0.75), "ysolt": (214, 0.88, 0.05, 0.3, "man", "hums"),
    "gawen": (126, 1.02, 0.15, 0.2), "blaise": (138, 1.02, 0.1, 0.05, "man", "roars"), "bram": (92, 1.12, 0.45, 0.2), "maud": (212, 0.84, 0.55, 0.25, "man", "laughs"),
    "aldous": (128, 0.95, 0.5, 0.25, "man", "laughs"), "lenore": (190, 0.9, 0.08, 0.35), "perrin": (156, 0.95, 0.08, 0.25), "wat": (90, 1.12, 0.3, 0.25, "man", "roars"),
    "corvin": (120, 1.04, 0.5, 0.45, "man", "laughs"), "lambert": (134, 0.88, 0.35, 0.3, "man", "hums"), "piers": (164, 0.92, 0.15, 0.15, "man", "laughs"),
    "edith": (178, 0.92, 0.1, 0.2), "hob": (100, 1.1, 0.3, 0.2, "man", "hums"), "rolf": (96, 1.1, 0.55, 0.15, "man", "roars"), "emeric": (144, 0.98, 0.2, 0.3),
    "rafe": (132, 0.96, 0.35, 0.2, "man", "laughs"), "joan": (200, 0.92, 0.25, 0.1, "man", "roars"), "osric": (82, 1.12, 0.45, 0.2, "wood", "roars"),
    "wilmot": (72, 1.22, 0.5, 0.4, "man", "hums"), "isolde": (208, 0.9, 0.05, 0.2, "man", "hums"), "fulk": (136, 0.97, 0.2, 0.2),
    "agnes": (194, 0.9, 0.2, 0.3, "man", "hums"), "cuthbert": (98, 1.08, 0.4, 0.15, "man", "laughs"), "dunstan": (94, 1.1, 0.3, 0.2, "man", "roars"),
    "cecily": (222, 0.9, 0.03, 0.1, "man", "hums"), "tamsin": (252, 0.78, 0.2, 0.12, "man", "laughs"), "beatrice": (206, 0.92, 0.2, 0.15, "man", "laughs"),
    "godwin": (74, 1.3, 0.5, 0.1, "wood", "hums"), "hedda": (176, 0.94, 0.6, 0.2, "beast", "roars"), "griselda": (286, 0.74, 0.1, 0.2, "wood", "laughs"),
    "ambrose": (140, 0.96, 0.45, 0.35, "man", "laughs"), "gisela": (198, 0.95, 0.3, 0.1, "man", "laughs"), "hugh": (102, 1.1, 0.25, 0.15, "man", "roars"),
    "nell": (238, 0.82, 0.25, 0.4), "pell": (190, 0.86, 0.3, 0.1, "man", "laughs"), "osmund": (106, 1.06, 0.35, 0.15, "man", "roars"), "mabel": (226, 0.8, 0.3, 0.3, "man", "hums"),
    # those of other races and sizes
    "ursel": (128, 1.2, 0.35, 0.15, "man", "roars"), "odo": (78, 1.24, 0.35, 0.2, "man", "laughs"), "sidony": (210, 0.9, 0.05, 0.25),
    "ingram": (70, 1.26, 0.4, 0.25, "man", "hums"), "tibb": (265, 0.78, 0.2, 0.25, "beast"), "gerta": (184, 0.84, 0.4, 0.1, "man", "roars"),
    "alard": (148, 0.86, 0.7, 0.4, "beast"), "barnaby": (172, 0.88, 0.4, 0.25, "beast", "laughs"), "florian": (180, 0.96, 0.05, 0.05, "wood", "laughs"),
    "duke": (300, 0.72, 0.6, 0.15, "man", "laughs"), "mags": (290, 0.74, 0.65, 0.3, "man", "laughs"), "fitch": (325, 0.7, 0.45, 0.1, "man", "roars"),
    "capel": (168, 0.94, 0.65, 0.2, "beast"),
}.items()}

# Which of a throat's sounds, how many of each, how loud. Softer than what they do with their hands: they are heard all match long.
KINDS = {"effort": (effort, 3, -23), "hurt": (hurt, 2, -22), "fall": (fall, 1, -20), "proud": (proud, 1, -21)}


def _of(voice, make):
    return lambda rg: make(rg, voice)


for _who, _voice in VOICES.items():
    for _kind, (_make, _times, _loud) in KINDS.items():
        SOUNDS[f"voice.{_who}.{_kind}"] = (_of(_voice, _make), _times, _loud, 0.16, 0.4)
