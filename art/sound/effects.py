"""What is heard once: blows, falls, coins, bells, and every ability in its Claimant's material (docs/THEME.md §6).
A recipe is a function of the chances of its variant; SOUNDS says how loud each is, and in how many variants."""
from instruments import *

SOUNDS = {}


def sound(name, variants=1, loud=-18.0, wet=0.12, hall=0.7):
    def keep(recipe):
        SOUNDS[name] = (recipe, variants, loud, wet, hall)
        return recipe
    return keep


def ability(name, wet=0.2, hall=1.0, loud=-16.0):
    return sound(name, 1, loud, wet, hall)


# ---------------------------------------------------------------- the household's tools

def coins(rg, n=3):
    return mix(*[(i * 0.045 + rg.uniform(0, 0.02), rg.uniform(0.5, 1), rung(rg, rg.uniform(3600, 5200), 0.4, (1, 1.48, 2.3), 0.09, 0.4)) for i in range(n)])


def keys(rg, n=5):
    return mix(*[(i * 0.05 + rg.uniform(0, 0.03), rg.uniform(0.3, 0.9), rung(rg, rg.uniform(2300, 4300), 0.3, STEEL, 0.06, 0.6)) for i in range(n)])


def shears(rg):
    blade = band(sweep(rg, 0.16, 2600, 6200, 0.35, curve(0.16, (0, 0), (0.05, 0.6), (0.14, 1), (0.16, 0))), 1500, 12000)
    return mix((0, 0.6, blade), (0.15, 1, steel(rg, 2900, 0.10)), (0.155, 0.5, wood(rg, 900, 0.02)))


def slash(rg, f=900, seconds=0.24):
    return sweep(rg, seconds, f * 0.6, f * 2.6, 0.5, curve(seconds, (0, 0), (seconds * 0.45, 1), (seconds, 0)))


def seal(rg):
    """Wax stamped: a soft press, the weight, and a sizzle."""
    return mix((0, 0.9, thud(rg, 95, 0.25, 0.2)), (0, 0.5, wood(rg, 240, 0.03)), (0.03, 0.18, noise(rg, 0.3, 3000, 9000) * curve(0.3, (0, 1), (0.3, 0))))


def nib(rg, seconds=0.3):
    strokes = np.abs(band(rg.standard_normal(len(clock(seconds))), 5, 16)) * 25
    return noise(rg, seconds, 2800, 8500) * np.clip(strokes, 0, 1.5) * curve(seconds, (0, 0), (0.02, 1), (seconds, 0.2))


def nail(rg, f=1900):
    return mix((0, 1, steel(rg, f, 0.12)), (0, 0.8, wood(rg, 420, 0.04)), (0, 0.5, thud(rg, 110, 0.15, 0.1)))


def split(rg):
    """Wood that splits."""
    return mix((0, 1, wood(rg, 520, 0.05)), (0.02, 0.9, grains(rg, 0.3, 120, wood(rg, 700, 0.02), curve(0.3, (0, 1), (0.3, 0)))))


def ratchet(rg, n=3, gap=0.055):
    return mix(*[(i * gap, 0.7 + 0.1 * i, mix((0, 1, wood(rg, 780 + 60 * i, 0.018)), (0, 0.5, steel(rg, 2300, 0.03)))) for i in range(n)])


def clunk(rg, f=170):
    return mix((0, 1, wood(rg, f, 0.07)), (0, 0.7, thud(rg, 82, 0.3, 0.2)), (0.01, 0.3, steel(rg, 900, 0.08)))


def twang(rg, f, seconds=0.6, dull=3.0):
    return string(rg, f, seconds, 0.9, 0.1, dull)


def arrow(rg, f=A3, wide=1.0):
    return mix((0, 0.9, twang(rg, f, 0.45, 5)), (0.01, 0.7 * wide, slash(rg, 1500, 0.22)))


def leaves(rg, seconds=0.5, often=160):
    shape = curve(seconds, (0, 0.2), (seconds * 0.3, 1), (seconds, 0))
    return mix((0, 0.8, grains(rg, seconds, often, tick(rg, 5200, 0.003), shape)), (0, 0.6, noise(rg, seconds, 2500, 8000) * shape / 3))


def earth(rg, f=75):
    return mix((0, 1, thud(rg, f, 0.4, 0.5)), (0.02, 0.4, grains(rg, 0.35, 90, tick(rg, 900, 0.01), curve(0.35, (0, 1), (0.35, 0)))))


def cloth(rg, seconds=0.25):
    return noise(rg, seconds, 500, 3800) * curve(seconds, (0, 0), (seconds * 0.3, 1), (seconds * 0.5, 0.35), (seconds * 0.7, 0.7), (seconds, 0))


def gone_dark(rg, seconds=0.7, f=2400):
    """The room's sound sucked out: everything runs down into nothing, then nothing."""
    grow = curve(seconds, (0, 0), (seconds * 0.9, 1), (seconds, 0))
    return mix((0, 1, sweep(rg, seconds, f, 130, 0.9, grow)), (0, 0.5, hum(rg, D3, seconds, seconds * 0.8, 0.03, 4)))


def breath(rg, seconds=0.6, up=True):
    a, b = (500, 1500) if up else (1500, 450)
    return sweep(rg, seconds, a, b, 0.55, curve(seconds, (0, 0), (seconds * 0.5, 1), (seconds, 0)))


def squeaks(rg, seconds=0.6, often=16):
    """Many small animals: each a short slide upwards, thin and high."""
    def one(r):
        f = r.uniform(2600, 4200)
        return sweep(r, 0.06, f, f * r.uniform(1.15, 1.5), 0.05, curve(0.06, (0, 0), (0.015, 1), (0.06, 0)))
    return mix(*[(rg.uniform(0, seconds), rg.uniform(0.4, 1), one(rg)) for _ in range(max(1, int(often * seconds)))])


def feet(rg, seconds=0.6):
    """Claws running over flagstones."""
    return grains(rg, seconds, 45, wood(rg, 1500, 0.008), curve(seconds, (0, 0.4), (0.3 * seconds, 1), (seconds, 0)))


def bubbles(rg, seconds=0.6, f=400):
    def one(r):
        g = f * r.uniform(0.7, 1.8)
        return sweep(r, 0.05, g, g * 1.7, 0.08, curve(0.05, (0, 0), (0.01, 1), (0.05, 0)))
    return mix(*[(rg.uniform(0, seconds), rg.uniform(0.3, 1), one(rg)) for _ in range(max(1, int(22 * seconds)))])


def hiss(rg, seconds=0.8):
    """Acid at work: a thin breath that dies away, and small spitting."""
    return mix((0, 1, sweep(rg, seconds, 6200, 3600, 0.7, curve(seconds, (0, 0), (0.04, 1), (seconds, 0)))), (0.05, 0.6, bubbles(rg, seconds * 0.7, 900)))


def shards(rg, seconds=0.4):
    """Fired clay that breaks: duller than glass, sharper than stone."""
    return mix((0, 1, stone(rg, 700, 0.03)), (0, 0.6, glass(rg, 1100, 0.06)), (0.02, 0.9, grains(rg, seconds, 70, stone(rg, 1500, 0.012), curve(seconds, (0, 1), (seconds, 0)))))


def sawn(rg, seconds=0.35, teeth=62, down=False):
    """A long saw drawn once through oak: its teeth one after the other, and the blade singing behind them."""
    t = clock(seconds)
    pace = teeth * (1.15 - 0.4 * t / seconds if down else 0.8 + 0.4 * t / seconds)
    bite = 0.25 + 0.75 * np.abs(np.sin(np.pi * np.cumsum(pace) / SR)) ** 3
    pull = curve(seconds, (0, 0), (seconds * 0.25, 1), (seconds * 0.7, 0.8), (seconds, 0))
    return noise(rg, seconds, 700, 5200) * bite * pull + 0.25 * rung(rg, 540, seconds, STEEL, seconds, 0.3)[:len(t)] * pull


def crackle(rg, seconds=0.4):
    """Lightning close by: torn cloth without the cloth."""
    torn = np.abs(band(rg.standard_normal(len(clock(seconds))), 25, 90)) * 14
    return noise(rg, seconds, 1200, 10000) * np.clip(torn, 0, 1.6) * curve(seconds, (0, 1), (seconds * 0.3, 0.6), (seconds, 0))


def whet(rg, seconds=0.2):
    """A blade drawn over the stone."""
    shape = curve(seconds, (0, 0), (seconds * 0.6, 1), (seconds, 0))
    return mix((0, 1, noise(rg, seconds, 2600, 9000) * shape), (0, 0.5, sweep(rg, seconds, 2300, 3400, 0.08, shape)))


def splash(rg, seconds=0.5):
    """A bucket emptied on flagstones."""
    shape = curve(seconds, (0, 0), (seconds * 0.12, 1), (seconds, 0))
    return mix((0, 1, noise(rg, seconds, 350, 5200) * shape), (0, 0.6, thud(rg, 120, 0.2, 0.4)), (0.05, 0.7, bubbles(rg, seconds, 700)))


def anvil(rg, f=1750, ring=0.7):
    """A hammer on the anvil: the ring stays when the blow is gone."""
    return mix((0, 1, steel(rg, f, ring)), (0, 0.5, steel(rg, f * 1.52, ring * 0.6)), (0, 0.8, thud(rg, 110, 0.18, 0.3)))


def spadeful(rg):
    """In, and thrown aside."""
    return mix((0, 0.8, scrape(rg, 0.16, 900)), (0.02, 0.5, steel(rg, 1500, 0.08)), (0.18, 1, earth(rg, 78)), (0.2, 0.7, grains(rg, 0.3, 90, earth(rg, 160)[:1500], curve(0.3, (0, 1), (0.3, 0)))))


def buzz(rg, seconds=0.6, bees=5, shape=None):
    """So many bees, none quite in tune with the next, each coming nearer and going off again."""
    t, x = clock(seconds), 0
    for _ in range(bees):
        f = rg.uniform(195, 250) * (1 + 0.05 * np.sin(2 * np.pi * rg.uniform(2, 6) * t + rg.uniform(0, 6)))
        turn = 2 * np.pi * np.cumsum(f) / SR
        near = 0.6 + 0.4 * np.sin(2 * np.pi * rg.uniform(1, 4) * t + rg.uniform(0, 6))
        x = x + near * sum(np.sin(k * turn + rg.uniform(0, 6)) / k ** 0.8 for k in range(1, 9))
    return band(x, 180, 3500) / bees * (curve(seconds, (0, 0), (seconds * 0.25, 1), (seconds, 0)) if shape is None else shape)


def wings(rg, beats=3, gap=0.11):
    return mix(*[(gap * i, 1 - 0.15 * i, noise(rg, 0.13, 160, 1500) * curve(0.13, (0, 0), (0.05, 1), (0.13, 0))) for i in range(beats)])


def cry(rg, seconds=0.45):
    """A hawk's, falling."""
    shape = curve(seconds, (0, 0), (seconds * 0.12, 1), (seconds * 0.6, 0.7), (seconds, 0))
    return mix((0, 1, sweep(rg, seconds, 3100, 2100, 0.05, shape)), (0, 0.4, sweep(rg, seconds, 6200, 4200, 0.05, shape)))


def shuttle(rg):
    """Through the warp, and the batten after it."""
    return mix((0, 0.8, sweep(rg, 0.16, 700, 2200, 0.4, curve(0.16, (0, 0), (0.08, 1), (0.16, 0)))), (0.14, 1, wood(rg, 520, 0.04)), (0.15, 0.6, wood(rg, 250, 0.06)))


def chord(rg, make, notes, gap=0.0, seconds=1.6):
    return mix(*[(i * gap, 0.85 ** i, make(rg, f, seconds)) for i, f in enumerate(notes)])


def plucked(rg, *notes, gap=0.07, seconds=1.0):
    return chord(rg, lambda r, f, s: string(r, f, s, 0.7), notes, gap, seconds)


# ---------------------------------------------------------------- blows

@sound("hit.levy", 4, -24)
def _(rg): return mix((0, 1, wood(rg, rg.uniform(300, 420), 0.04)), (0, 0.6, thud(rg, 120, 0.12, 0.4)), (0, 0.15, steel(rg, 2100, 0.05)))


@sound("hit.claimant", 4, -19)
def _(rg): return mix((0, 1, thud(rg, rg.uniform(95, 120), 0.2, 0.5)), (0, 0.45, steel(rg, rg.uniform(1100, 1700), 0.09)), (0, 0.4, cloth(rg, 0.12)))


@sound("hit.stone", 3, -21)
def _(rg): return mix((0, 1, stone(rg, rg.uniform(380, 520))), (0.02, 0.35, grains(rg, 0.25, 70, stone(rg, 900, 0.01), curve(0.25, (0, 1), (0.25, 0)))))


@sound("hit.monster", 3, -22)
def _(rg): return mix((0, 1, thud(rg, rg.uniform(75, 95), 0.22, 0.6)), (0, 0.4, wood(rg, 200, 0.03)))


@sound("hit.big", 3, -14.5, 0.2)
def _(rg): return mix((0, 1, thud(rg, 68, 0.4, 0.5)), (0, 0.7, steel(rg, rg.uniform(800, 1000), 0.25)), (0, 0.5, split(rg)))


@sound("hurt.me", 4, -17)
def _(rg): return mix((0, 1, thud(rg, rg.uniform(80, 95), 0.25, 0.7)), (0, 0.6, wood(rg, 190, 0.05)), (0.01, 0.25, breath(rg, 0.2, False)))


@sound("swing.bulwark", 2, -18, 0.3, 1.2)
def _(rg): return mix((0, 1, clunk(rg, 130)), (0.02, 0.8, twang(rg, D2, 0.6, 3)), (0.03, 0.6, slash(rg, 500, 0.4)))


@sound("step", 5, -31, 0.05)
def _(rg): return mix((0, 0.6, thud(rg, rg.uniform(105, 135), 0.09, 0.8)), (0.01, 0.7, grains(rg, 0.09, 260, tick(rg, 2400, 0.004), curve(0.09, (0, 1), (0.09, 0)))))


# ---------------------------------------------------------------- danger to me

@sound("danger.aimed", 1, -13)
def _(rg): return mix(*[(i * 0.16, 1 - 0.15 * i, mix((0, 1, string(rg, 415.3, 0.5, 1.0, 0.1, 3)), (0, 0.8, wood(rg, 620, 0.04)))) for i in range(3)])


@sound("beat", 1, -24)
def _(rg): return mix((0, 1, wood(rg, 540, 0.05)), (0, 0.35, wood(rg, 1080, 0.03)), (0.004, 0.3, thud(rg, 150, 0.06, 0.1)))  # the ferrule of a cane


@sound("rally", 1, -15, 0.3, 1.2)
def _(rg): return mix((0, 0.7, breath(rg, 0.35, True)), (0.1, 0.5, noise(rg, 0.7, 500, 2600) * curve(0.7, (0, 0), (0.12, 1), (0.7, 0))), (0.16, 1, string(rg, A3, 1.1, 0.9, 0.1, 3)), (0.24, 0.8, string(rg, A3 * 1.5, 1.0, 0.9, 0.1, 3)))  # an ember blown on until it burns


@sound("danger.heart", 1, -16, 0.05)
def _(rg): return mix((0, 1, thud(rg, 58, 0.25, 0.15)), (0.19, 0.7, thud(rg, 50, 0.25, 0.1)), (0, 0.2, wood(rg, 150, 0.03)))


@sound("danger.spell", 2, -16)
def _(rg): return mix((0, 0.8, breath(rg, 0.28, True)), (0, 0.7, string(rg, 622.3, 0.4, 0.9, 0.1, 4)))


# ---------------------------------------------------------------- falls

@sound("fall.levy", 5, -23, 0.12)
def _(rg): return mix((0, 0.6, breath(rg, 0.16, False)), (0.3, 1, thud(rg, 105, 0.2, 0.6)), (0.31, 0.6, wood(rg, 260, 0.05)), (0.36, 0.35, keys(rg, 3)))


@sound("fall.monster", 3, -20, 0.15)
def _(rg): return mix((0, 0.7, sung(rg, rg.uniform(62, 80), 0.5, 0.05, 0.3, lambda g: _throat(g), 2, 0.02, 0.2)), (0.4, 1, thud(rg, 62, 0.4, 0.7)))


def _throat(g): return 0.4 + 1.2 * np.exp(-0.5 * (np.log2(g / 380) / 0.6) ** 2)


@sound("fall.claimant", 2, -15, 0.35, 1.6)
def _(rg): return mix((0, 0.8, steel(rg, 700, 0.3)), (0.05, 0.7, breath(rg, 0.35, False)), (0.4, 1, thud(rg, 70, 0.4, 0.6)), (0.42, 0.5, keys(rg, 6)))


@sound("fall.likeness", 3, -19, 0.2)
def _(rg): return mix((0, 1.1, scrape(rg, 0.32, 1500, curve(0.32, (0, 0.3), (0.06, 1), (0.32, 0)))), (0.02, 0.9, grains(rg, 0.4, 130, cloth(rg, 0.05), curve(0.4, (0, 1), (0.4, 0)))), (0.05, 0.5, wood(rg, 340, 0.05)), (0.22, 0.4, breath(rg, 0.3, False)))


@sound("fall.bulwark", 1, -13, 0.4, 2.0)
def _(rg): return mix((0, 1, scrape(rg, 1.6, 180)), (0.3, 1.2, thud(rg, 48, 0.8, 0.8)), (0.75, 1, thud(rg, 55, 0.7, 0.8)), (1.1, 1.3, thud(rg, 42, 1.0, 0.9)),
                      (0.2, 0.9, grains(rg, 2.0, 60, stone(rg, 300, 0.03), curve(2.0, (0, 0.4), (0.8, 1), (2.0, 0)))))


# ---------------------------------------------------------------- the player's own news

@sound("gold", 4, -19, 0.08)
def _(rg): return coins(rg, 3)


@sound("level", 1, -15, 0.3, 1.6)
def _(rg): return mix((0, 0.5, flame(rg, 0.7, 900)), (0.05, 1, plucked(rg, D4, A4, D5, gap=0.09, seconds=1.4)), (0.1, 0.4, hum(rg, D4, 1.2, 0.2, 0.6)))


@sound("learn", 1, -17)
def _(rg): return mix((0, 0.7, nib(rg, 0.22)), (0.2, 1, seal(rg)))


@sound("ready", 1, -20, 0.25)
def _(rg): return mix((0, 1, glass(rg, D6 * 2, 0.35)), (0.07, 0.8, glass(rg, A5 * 2, 0.4)))


@sound("buy", 2, -17)
def _(rg): return mix((0, 1, coins(rg, 5)), (0.2, 0.8, keys(rg, 4)), (0.3, 0.5, wood(rg, 260, 0.05)))


@sound("sell", 1, -18)
def _(rg): return mix((0, 0.7, wood(rg, 260, 0.05)), (0.08, 1, coins(rg, 6)))


@sound("drink", 1, -19)
def _(rg): return mix((0, 0.6, glass(rg, 1900, 0.15)), *[(0.12 + 0.12 * i, 0.8, rung(rg, 420 + 70 * i, 0.12, (1, 1.8), 0.03)) for i in range(3)])


@sound("recall", 1, -19, 0.35, 1.6)
def _(rg): return mix((0, 1, hum(rg, D3, 2.4, 0.9, 1.2)), (0.4, 0.8, hum(rg, A3, 2.0, 0.8, 1.0)), (0.1, 0.3, string(rg, D4, 1.5)))


@sound("home", 1, -17, 0.4, 1.6)
def _(rg): return mix((0, 0.8, breath(rg, 0.5, True)), (0.35, 1, clunk(rg, 120)), (0.4, 0.4, hum(rg, D3, 1.0, 0.1, 0.8)))


# Somebody is about to come out here: three slow knocks from behind the wainscot, and a latch.
@sound("knock", 1, -16, 0.4, 1.6)
def _(rg): return mix(*[(0.34 * i, 1 - 0.12 * i, mix((0, 1, wood(rg, 150, 0.09)), (0, 0.8, thud(rg, 74, 0.25, 0.2)))) for i in range(3)], (1.02, 0.35, wood(rg, 420, 0.04)))


@sound("return", 1, -16, 0.4, 1.8)
def _(rg): return mix((0, 0.9, flame(rg, 0.9, 700, curve(0.9, (0, 0), (0.5, 1), (0.9, 0)))), (0.3, 0.8, chord(rg, lambda r, f, s: hum(r, f, s, 0.3, 0.8, 5), (D3, A3, D4), 0.1, 1.5)))


@sound("claim", 1, -16, 0.4, 1.8)
def _(rg): return mix((0, 1, viol(rg, D3, 3.0, 1.8, 0.6)), (0.5, 0.8, viol(rg, A3, 2.5, 1.5, 0.6)), (0, 0.4, scrape(rg, 1.0, 900)))


# ---------------------------------------------------------------- news for all

@sound("kill.mine", 1, -14, 0.35, 1.8)
def _(rg): return mix((0, 0.8, drum(rg, 66)), (0, 1, bell(rg, D4, 2.2, 0.2)), (0.14, 0.8, bell(rg, A4, 2.0, 0.15)))


@sound("kill.ours", 1, -18, 0.35, 1.6)
def _(rg): return mix((0, 1, bell(rg, D4, 1.6, 0.2)), (0.12, 0.6, string(rg, A4, 1.0)))


@sound("kill.theirs", 1, -18, 0.35, 1.6)
def _(rg): return mix((0, 0.8, bell(rg, A3, 1.7, 0.5)), (0.16, 1, bell(rg, D3, 2.0, 0.6)))


@sound("death", 1, -13, 0.5, 2.4)
def _(rg): return mix((0, 0.7, gone_dark(rg, 0.9)), (0.85, 1.2, drum(rg, 48, 1.4)), (0.87, 0.9, bell(rg, D3, 4.0, 0.9)))


@sound("event", 1, -16, 0.45, 2.2)
def _(rg): return mix((0, 1, bell(rg, D3, 3.6, 0.5)), (0.9, 0.7, bell(rg, D3, 3.2, 0.4)))


@sound("event.ours", 1, -15, 0.4, 2.0)
def _(rg): return mix((0, 1, chord(rg, lambda r, f, s: viol(r, f, s, 0.12, 0.9, 3), (D3, A3, D4), 0.13, 1.8)), (0, 0.6, drum(rg, 73)), (0.39, 0.6, bell(rg, D4, 2.4, 0.2)))


@sound("event.theirs", 1, -15, 0.4, 2.0)
def _(rg): return mix((0, 1, chord(rg, lambda r, f, s: viol(r, f, s, 0.12, 0.9, 3), (D4, A3, D3), 0.16, 1.8)), (0, 0.6, drum(rg, 55)), (0.45, 0.7, bell(rg, D3, 2.6, 0.8)))


@sound("ping", 1, -16, 0.18, 0.8)
def _(rg): return mix((0, 1, bell(rg, A4, 0.7, 0.1)), (0.11, 1, bell(rg, D5, 0.9, 0.1)))


@sound("ping.danger", 1, -15, 0.18, 0.8)
def _(rg): return mix((0, 1, bell(rg, D4, 0.5, 0.8)), (0.13, 1, bell(rg, D4, 0.5, 0.8)), (0.26, 1, bell(rg, D4, 0.9, 0.9)))


# ---------------------------------------------------------------- winding up, one for each

@sound("cast.brakka", 2, -22)
def _(rg): return scrape(rg, 0.28, 420)
@sound("cast.grael", 2, -22)
def _(rg): return mix((0, 0.6, cloth(rg, 0.2)), (0.08, 0.8, keys(rg, 3)))
@sound("cast.kesh", 2, -23)
def _(rg): return mix((0, 0.8, cloth(rg, 0.22)), (0.1, 0.5, slash(rg, 2600, 0.12)))
@sound("cast.mordaunt", 2, -21)
def _(rg): return mix((0, 0.7, cloth(rg, 0.3)), (0.05, 0.8, drum(rg, 70, 0.4)))
@sound("cast.quill", 2, -22)
def _(rg): return nib(rg, 0.28)
@sound("cast.vesper", 3, -22)
def _(rg): return flame(rg, 0.35, 700, curve(0.35, (0, 0), (0.25, 1), (0.35, 0)))
@sound("cast.ilse", 2, -22)
def _(rg): return mix((0, 0.8, ratchet(rg, 2, 0.05)), (0.05, 0.5, sweep(rg, 0.22, 700, 1500, 0.3, curve(0.22, (0, 0), (0.18, 1), (0.22, 0)))))
@sound("cast.rook", 2, -21)
def _(rg): return ratchet(rg, 3, 0.05)
@sound("cast.sorrel", 2, -23)
def _(rg): return leaves(rg, 0.35)
@sound("cast.wren", 2, -22, 0.3)
def _(rg): return hum(rg, A3, 0.45, 0.2, 0.2, 3)
@sound("cast.tobias", 2, -22, 0.3)
def _(rg): return mix((0, 0.7, cloth(rg, 0.2)), (0.05, 0.8, rung(rg, D3 * 2, 0.5, BELL, 0.15)))
@sound("cast.linnet", 2, -25)
def _(rg): return cloth(rg, 0.2)
@sound("cast.ysolt", 2, -23, 0.35)
def _(rg): return mix((0, 0.7, glass(rg, D6, 0.3)), (0.08, 0.6, glass(rg, D6 * 1.5, 0.3)))
@sound("cast.gawen", 2, -22)
def _(rg): return mix((0, 0.8, grains(rg, 0.35, 90, wood(rg, 420, 0.012), curve(0.35, (0, 0.2), (0.3, 1), (0.35, 0)))), (0, 0.2, cloth(rg, 0.2)))
@sound("cast.blaise", 2, -22)
def _(rg): return mix((0, 0.8, cloth(rg, 0.35)), (0.05, 0.4, breath(rg, 0.3)))
@sound("cast.bram", 2, -21)
def _(rg): return mix((0, 0.8, cloth(rg, 0.35)), (0.05, 0.5, scrape(rg, 0.2, 420)))
@sound("cast.maud", 2, -23)
def _(rg): return mix((0, 0.5, cloth(rg, 0.25)), (0.03, 0.7, squeaks(rg, 0.3, 14)))
@sound("cast.aldous", 2, -22)
def _(rg): return mix((0, 0.7, glass(rg, 1900, 0.12)), (0.05, 0.6, bubbles(rg, 0.35, 380)))
@sound("cast.lenore", 2, -23)
def _(rg): return mix((0, 0.7, steel(rg, 2100, 0.12)), (0.03, 0.5, cloth(rg, 0.2)))
@sound("cast.perrin", 2, -23, 0.3)
def _(rg): return mix((0, 0.8, glass(rg, 3100, 0.3)), (0.06, 0.5, glass(rg, 4100, 0.3)))
@sound("cast.wat", 2, -21)
def _(rg): return mix((0, 0.8, scrape(rg, 0.35, 170)), (0.1, 0.4, cloth(rg, 0.25)))
@sound("cast.corvin", 2, -23)
def _(rg): return mix((0, 0.7, cloth(rg, 0.25)), (0.05, 0.6, noise(rg, 0.25, 900, 3200) * curve(0.25, (0, 0), (0.1, 1), (0.25, 0))))
@sound("cast.lambert", 2, -22)
def _(rg): return mix((0, 0.8, ratchet(rg, 3, 0.045)), (0.14, 0.5, tick(rg, 2600, 0.02)))
@sound("cast.piers", 2, -22)
def _(rg): return mix((0, 0.8, wood(rg, 520, 0.03)), (0.05, 0.6, twang(rg, A4, 0.3, 4)))
@sound("cast.edith", 2, -22)
def _(rg): return mix((0, 0.9, cloth(rg, 0.4)), (0.12, 0.4, shears(rg)))

@sound("cast.hob", 2, -21)
def _(rg): return mix((0, 0.8, scrape(rg, 0.3, 260)), (0.08, 0.5, stone(rg, 420)))
@sound("cast.rolf", 2, -22)
def _(rg): return mix((0, 0.7, whet(rg, 0.2)), (0.05, 0.5, cloth(rg, 0.25)))
@sound("cast.emeric", 2, -22)
def _(rg): return mix((0, 0.8, steel(rg, 1200, 0.25)), (0.04, 0.5, crackle(rg, 0.2)))
@sound("cast.rafe", 2, -23)
def _(rg): return whet(rg, 0.28)
@sound("cast.joan", 2, -22)
def _(rg): return mix((0, 0.8, splash(rg, 0.25)), (0.06, 0.5, bubbles(rg, 0.3, 480)))


# ---------------------------------------------------------------- Brakka: stone on stone

@ability("brakka.chisel_strike")
def _(rg): return mix((0, 1, steel(rg, 1500, 0.15)), (0, 1, stone(rg, 480)), (0.03, 0.5, grains(rg, 0.3, 80, stone(rg, 900, 0.01), curve(0.3, (0, 1), (0.3, 0)))))
@ability("brakka.mortar_skin", loud=-18)
def _(rg): return mix((0, 1, scrape(rg, 0.5, 260)), (0.4, 0.9, stone(rg, 260, 0.05)), (0.42, 0.6, thud(rg, 80, 0.3)))
@ability("brakka.raise_wall", loud=-14)
def _(rg): return mix((0, 1, scrape(rg, 0.85, 230)), (0.8, 1.3, thud(rg, 52, 0.7, 0.7)), (0.8, 0.7, stone(rg, 210, 0.07)))
@ability("brakka.collapse", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.7, scrape(rg, 0.5, 200)), (0.05, 1.3, thud(rg, 45, 0.9, 0.9)), (0.25, 1, thud(rg, 52, 0.7, 0.9)), (0.1, 0.9, grains(rg, 1.4, 90, stone(rg, 330, 0.03), curve(1.4, (0, 1), (1.4, 0)))))


# ---------------------------------------------------------------- Grael: plate and nails

@ability("grael.shield_bash")
def _(rg): return mix((0, 1, rung(rg, 330, 0.8, (1, 1.7, 2.9, 4.4), 0.12, 0.3)), (0, 1, thud(rg, 85, 0.3, 0.5)), (0.02, 0.4, keys(rg, 3)))
@ability("grael.oath_of_advance")
def _(rg): return mix((0, 0.8, nail(rg, 1700)), (0.17, 1.1, nail(rg, 1900)), (0.2, 0.5, viol(rg, D4, 0.9, 0.08, 0.5)))
@ability("grael.oath_of_guard")
def _(rg): return mix((0, 0.8, nail(rg, 1500)), (0.17, 1.1, nail(rg, 1500)), (0.2, 0.5, viol(rg, A3, 0.9, 0.08, 0.5)))
@ability("grael.last_stand", loud=-13, wet=0.35, hall=1.8)
def _(rg): return mix(*[(0.13 * i, 0.8 + 0.2 * i, nail(rg, 1500 + 130 * i)) for i in range(4)], (0.4, 0.9, chord(rg, lambda r, f, s: viol(r, f, s, 0.15, 0.9, 3), (D3, A3), 0, 1.8)), (0.4, 0.8, drum(rg, 60)))


# ---------------------------------------------------------------- Kesh: cloth and thin steel

@ability("kesh.knife_flurry")
def _(rg): return mix(*[(0.07 * i, 0.8, mix((0, 0.7, slash(rg, 2000 + 250 * i, 0.09)), (0.05, 0.6, steel(rg, 3000 + 200 * i, 0.05)))) for i in range(4)])
@ability("kesh.smoke_step", loud=-18)
def _(rg): return mix((0, 1, cloth(rg, 0.3)), (0, 0.8, sweep(rg, 0.45, 1500, 280, 0.8, curve(0.45, (0, 1), (0.45, 0)))))
@ability("kesh.turncloak", loud=-18)
def _(rg): return mix((0, 1, cloth(rg, 0.35)), (0.18, 0.6, shears(rg)))
@ability("kesh.betrayal", loud=-12, wet=0.35, hall=1.6)
def _(rg): return mix((0, 1.2, shears(rg)), (0.17, 1, thud(rg, 70, 0.4, 0.6)), (0.17, 0.5, viol(rg, 155.56, 0.9, 0.02, 0.6)), (0.17, 0.5, viol(rg, D3, 0.9, 0.02, 0.6)))


# ---------------------------------------------------------------- Mordaunt: leather and a heavy blade

@ability("mordaunt.cleave")
def _(rg): return mix((0, 0.9, slash(rg, 450, 0.28)), (0.13, 1, thud(rg, 78, 0.3, 0.6)), (0.13, 0.6, steel(rg, 760, 0.2)))
@ability("mordaunt.shackle")
def _(rg): return mix((0, 0.7, slash(rg, 700, 0.2)), (0, 1, grains(rg, 0.55, 45, rung(rg, 1500, 0.2, STEEL, 0.05), curve(0.55, (0, 1), (0.55, 0.2)))))
@ability("mordaunt.march_to_the_block")
def _(rg): return mix(*[(0.21 * i, 1, drum(rg, 64, 0.6)) for i in range(3)], (0, 0.4, keys(rg, 5)))
@ability("mordaunt.execution", loud=-11, wet=0.4, hall=2.0)
def _(rg): return mix((0, 0.8, slash(rg, 380, 0.35)), (0.2, 1.4, thud(rg, 46, 0.9, 0.7)), (0.2, 1, steel(rg, 520, 0.6)), (0.21, 0.8, split(rg)), (0.25, 0.6, bell(rg, D2, 2.6, 0.8)))


# ---------------------------------------------------------------- Quill: nib, paper, wax

@ability("quill.glyph_of_fire")
def _(rg): return mix((0, 0.7, nib(rg, 0.2)), (0.15, 1, flame(rg, 0.6, 650)), (0.15, 0.5, seal(rg)))
@ability("quill.glyph_of_binding")
def _(rg): return mix((0, 0.7, nib(rg, 0.2)), (0.15, 1, seal(rg)), (0.17, 0.5, viol(rg, A3, 0.6, 0.05, 0.4)), (0.17, 0.4, keys(rg, 3)))
@ability("quill.blot")
def _(rg): return mix((0, 0.7, slash(rg, 800, 0.2)), *[(0.04 * i, 0.7, rung(rg, rg.uniform(280, 620), 0.1, (1, 1.9), 0.025)) for i in range(5)])
@ability("quill.final_edict", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.6, nib(rg, 0.35)), (0.25, 1.4, seal(rg)), (0.25, 1.1, thud(rg, 50, 0.8, 0.5)), (0.27, 1, flame(rg, 1.2, 420)), (0.27, 0.6, bell(rg, A2, 2.2, 0.5)))


# ---------------------------------------------------------------- Vesper: flame, glass, iron

@ability("vesper.wick_bolt")
def _(rg): return mix((0, 1, flame(rg, 0.4, 1000)), (0, 0.7, sweep(rg, 0.3, 600, 2200, 0.5, curve(0.3, (0, 1), (0.3, 0)))), (0, 0.35, glass(rg, D6, 0.25)))
@ability("vesper.lantern", loud=-18, wet=0.3)
def _(rg): return mix((0, 0.8, rung(rg, 900, 0.5, STEEL, 0.12)), (0.06, 0.8, glass(rg, D6, 0.6)), (0.1, 0.5, glass(rg, A5, 0.7)), (0.05, 0.7, flame(rg, 0.6, 600)))
@ability("vesper.snuff", loud=-17)
def _(rg): return mix((0, 1, gone_dark(rg, 0.45)), (0.43, 0.6, rung(rg, 640, 0.4, STEEL, 0.07)))
@ability("vesper.lights_out", loud=-13, wet=0.0)
def _(rg): return mix((0, 1.1, gone_dark(rg, 0.75, 4200)), (0.74, 0.35, glass(rg, D6, 0.25)), (0.74, 0.5, rung(rg, 420, 0.6, STEEL, 0.1)), (0.78, 0.3, hum(rg, D3, 1.2, 0.3, 0.8, 4)))


# ---------------------------------------------------------------- Ilse: taut wire

@ability("ilse.piercing_arrow")
def _(rg): return mix((0, 1, arrow(rg, D4, 1.4)), (0, 0.5, twang(rg, D5, 0.5, 4)))
@ability("ilse.slip_the_line")
def _(rg): return mix((0, 1, twang(rg, A4, 0.8)), (0.05, 0.7, sweep(rg, 0.35, 900, 3000, 0.4, curve(0.35, (0, 0.3), (0.3, 1), (0.35, 0)))), (0.1, 0.8, twang(rg, D5, 0.7)))
@ability("ilse.reel_in")
def _(rg): return mix((0, 0.8, ratchet(rg, 7, 0.035)), (0, 0.9, twang(rg, D4, 0.7)), (0.12, 0.8, twang(rg, A4, 0.7)))
@ability("ilse.grand_hunt", loud=-14, wet=0.35, hall=1.8)
def _(rg): return mix((0, 1, chord(rg, lambda r, f, s: twang(r, f, s, 1.2), (D4, G4, A4, D5), 0.08, 1.4)), (0.3, 0.8, viol(rg, D3, 1.6, 0.2, 0.8, 3)), (0.3, 0.6, drum(rg, 66)))


# ---------------------------------------------------------------- Rook: ratchet and oak

@ability("rook.bolt")
def _(rg): return mix((0, 1, clunk(rg, 210)), (0.01, 0.9, arrow(rg, 130, 1.5)))
@ability("rook.caltrops")
def _(rg): return grains(rg, 0.6, 38, rung(rg, 2500, 0.2, STEEL, 0.05), curve(0.6, (0, 1), (0.6, 0.1)))
@ability("rook.recoil")
def _(rg): return mix((0, 1.2, clunk(rg, 150)), (0, 0.8, thud(rg, 75, 0.35, 0.6)), (0.04, 0.6, slash(rg, 550, 0.35)))
@ability("rook.deploy", loud=-14, wet=0.25)
def _(rg): return mix((0, 1, ratchet(rg, 3, 0.13)), (0.42, 1.4, clunk(rg, 120)), (0.43, 0.8, thud(rg, 58, 0.5, 0.5)))


# ---------------------------------------------------------------- Sorrel: earth and leaves

@ability("sorrel.thornwhip")
def _(rg): return mix((0, 0.8, leaves(rg, 0.3, 220)), (0.02, 1, slash(rg, 1300, 0.2)), (0.14, 0.8, tick(rg, 2600, 0.02)))
@ability("sorrel.seed", loud=-18)
def _(rg): return mix((0, 1, earth(rg, 110)), (0.15, 0.6, breath(rg, 0.6, True)), (0.2, 0.3, string(rg, D5, 0.8)))
@ability("sorrel.bramble")
def _(rg): return mix((0, 0.9, earth(rg, 85)), (0.02, 1, grains(rg, 0.7, 70, wood(rg, 900, 0.012), curve(0.7, (0, 0.4), (0.3, 1), (0.7, 0)))), (0, 0.7, leaves(rg, 0.7, 240)))
@ability("sorrel.dead_queens_garden", loud=-14, wet=0.4, hall=2.0)
def _(rg): return mix((0, 0.9, earth(rg, 60)), (0.05, 0.9, leaves(rg, 1.4, 260)), (0.1, 0.8, breath(rg, 1.2, True)), (0.2, 0.8, chord(rg, lambda r, f, s: hum(r, f, s, 0.4, 0.9), (D3, A3, E4), 0.12, 2.0)))


# ---------------------------------------------------------------- Wren: bell and humming

@ability("wren.rebuke", wet=0.3)
def _(rg): return mix((0, 1, bell(rg, D5, 1.0, 0.4)), (0, 0.5, thud(rg, 110, 0.2, 0.3)))
@ability("wren.vow", wet=0.35, hall=1.4)
def _(rg): return mix((0, 1, bell(rg, D4, 1.6, 0.1)), (0.16, 0.9, bell(rg, A4, 1.6, 0.1)), (0.1, 0.5, hum(rg, D4, 1.2, 0.2, 0.6)))
@ability("wren.sanctuary", wet=0.35, hall=1.4)
def _(rg): return mix((0, 1, chord(rg, lambda r, f, s: hum(r, f, s, 0.12, 0.8), (A3, D4), 0.05, 1.3)), (0, 0.5, bell(rg, A4, 1.2, 0.05)))
@ability("wren.last_rites", loud=-13, wet=0.45, hall=2.2)
def _(rg): return mix((0, 1, bell(rg, D3, 3.0, 0.2)), (0.1, 1.1, chord(rg, lambda r, f, s: hum(r, f, s, 0.25, 1.2, 8), (D3, A3, D4, A4), 0.1, 2.4)))


# ---------------------------------------------------------------- Tobias: a great bell and its clapper

@ability("tobias.clapper", wet=0.3)
def _(rg): return mix((0, 1, bell(rg, A3, 1.3, 0.7)), (0, 0.8, thud(rg, 85, 0.3, 0.4)))
@ability("tobias.bronze_hymn", wet=0.35, hall=1.4)
def _(rg): return mix((0, 0.7, bell(rg, D4, 1.8, 0.1)), (0, 0.9, hum(rg, D3, 1.4, 0.15, 0.8, 8)))
@ability("tobias.toll", loud=-14, wet=0.4, hall=1.8)
def _(rg): return mix((0, 1, bell(rg, D3, 2.6, 0.6)), (0, 0.6, thud(rg, 60, 0.5, 0.3)))
@ability("tobias.last_bell", loud=-12, wet=0.45, hall=2.4)
def _(rg): return mix((0, 1, bell(rg, D2 * 1.0, 4.0, 1.0)), (0, 0.6, bell(rg, D3, 3.2, 0.7)), (0, 0.9, thud(rg, 48, 0.8, 0.5)))


# ---------------------------------------------------------------- Linnet: felt soles, a stiletto, a pinched wick

@ability("linnet.stiletto", loud=-18)
def _(rg): return mix((0, 0.6, slash(rg, 2700, 0.1)), (0.06, 1, steel(rg, 3600, 0.08)), (0.06, 0.5, cloth(rg, 0.12)))
@ability("linnet.slip_away", loud=-20)
def _(rg): return mix((0, 1, cloth(rg, 0.28)), (0.02, 0.7, breath(rg, 0.35, False)))
@ability("linnet.pinch_the_wick", loud=-18)
def _(rg): return mix((0, 0.7, tick(rg, 3000, 0.01)), (0.01, 1, noise(rg, 0.35, 3500, 10000) * curve(0.35, (0, 1), (0.35, 0))), (0.02, 0.7, gone_dark(rg, 0.35)))
@ability("linnet.word_in_the_dark", loud=-14, wet=0.35, hall=1.6)
def _(rg): return mix((0, 0.8, breath(rg, 0.3, True)), (0.2, 0.9, steel(rg, 3300, 0.12)), (0.21, 1, gone_dark(rg, 0.6)), (0.25, 0.5, hum(rg, 155.56, 0.9, 0.05, 0.6, 3)))


# ---------------------------------------------------------------- Ysolt: the orrery

@ability("ysolt.falling_star", wet=0.35, hall=1.4)
def _(rg): return mix((0, 0.8, sweep(rg, 0.6, 5200, 700, 0.35, curve(0.6, (0, 0), (0.4, 1), (0.6, 0)))), (0, 0.5, chord(rg, lambda r, f, s: glass(r, f, 0.4), (D6 * 2, D6 * 1.5, D6), 0.12)), (0.55, 0.8, thud(rg, 90, 0.3, 0.5)))
@ability("ysolt.foretell", loud=-18, wet=0.4, hall=1.6)
def _(rg): return mix((0, 0.8, chord(rg, lambda r, f, s: glass(r, f, 0.7), (D6, E4 * 4, A5 * 2), 0.11)), (0, 0.4, ratchet(rg, 4, 0.07)))
@ability("ysolt.solar_wind", wet=0.3)
def _(rg): return mix((0, 1, sweep(rg, 0.7, 350, 1900, 0.9, curve(0.7, (0, 0), (0.08, 1), (0.7, 0)))), (0, 0.8, thud(rg, 75, 0.4, 0.4)), (0, 0.4, glass(rg, D6, 0.5)))
@ability("ysolt.conjunction", loud=-13, wet=0.45, hall=2.2)
def _(rg): return mix((0, 0.8, chord(rg, lambda r, f, s: glass(r, f, 0.9), (D5, A5, D6, A5 * 2), 0.16)), (0, 0.8, chord(rg, lambda r, f, s: viol(r, f, s, 0.6, 0.8), (D3, A3), 0.2, 2.2)), (0, 0.4, ratchet(rg, 8, 0.1)))


# ---------------------------------------------------------------- Gawen: yew and hemp

@ability("gawen.clothyard_shaft")
def _(rg): return mix((0, 1, arrow(rg, 147, 1.8)), (0, 0.5, wood(rg, 300, 0.05)))
@ability("gawen.stave")
def _(rg): return mix((0, 0.7, slash(rg, 600, 0.22)), (0.1, 1, wood(rg, 230, 0.08)), (0.1, 0.7, thud(rg, 90, 0.25, 0.5)))
@ability("gawen.draw_to_the_ear", loud=-17)
def _(rg): return mix((0, 1, grains(rg, 0.7, 110, wood(rg, 380, 0.014), curve(0.7, (0, 0.2), (0.6, 1), (0.7, 0)))), (0, 0.5, sweep(rg, 0.7, 250, 600, 0.4, curve(0.7, (0, 0), (0.6, 1), (0.7, 0)))), (0.62, 0.5, string(rg, D4, 0.6)))
@ability("gawen.arrow_storm", loud=-13, wet=0.3, hall=1.6)
def _(rg): return mix(*[(0.05 * i + rg.uniform(0, 0.03), rg.uniform(0.5, 1), arrow(rg, rg.uniform(150, 260), 1.5)) for i in range(12)])


# ---------------------------------------------------------------- Blaise: parchment, a staff, a standard

@ability("blaise.proclamation")
def _(rg): return mix((0, 0.7, cloth(rg, 0.2)), (0.02, 1, chord(rg, lambda r, f, s: viol(r, f, s, 0.03, 0.3, 3), (D4, A4), 0.06, 0.55)), (0.02, 0.5, slash(rg, 900, 0.3)))
@ability("blaise.standard")
def _(rg): return mix((0, 1, wood(rg, 180, 0.09)), (0, 0.8, thud(rg, 75, 0.35, 0.5)), (0.08, 0.9, cloth(rg, 0.5)), (0.1, 0.5, viol(rg, D4, 0.9, 0.1, 0.5)))
@ability("blaise.to_me", loud=-17)
def _(rg): return mix((0, 1, chord(rg, lambda r, f, s: viol(r, f, s, 0.04, 0.35, 3), (A3, D4, A4), 0.11, 0.6)), (0, 0.5, drum(rg, 80, 0.5)))
@ability("blaise.kings_silence", loud=-13, wet=0.4, hall=1.8)
def _(rg): return mix((0, 1, wood(rg, 160, 0.1)), (0, 1.1, thud(rg, 55, 0.7, 0.4)), (0.22, 1, wood(rg, 160, 0.1)), (0.22, 1.1, thud(rg, 50, 0.8, 0.4)), (0.3, 0.7, gone_dark(rg, 0.9)))


# ---------------------------------------------------------------- Bram: hide, a two-handled knife, bark

@ability("bram.fleshing_beam")
def _(rg): return mix((0, 0.9, scrape(rg, 0.35, 620)), (0.02, 1, slash(rg, 620, 0.3)), (0.16, 0.8, thud(rg, 85, 0.3)))
@ability("bram.salt_cure", loud=-18)
def _(rg): return mix((0, 1, grains(rg, 0.6, 260, stone(rg, 3200, 0.006), curve(0.6, (0, 0.3), (0.2, 1), (0.6, 0)))), (0.1, 0.7, cloth(rg, 0.4)))
@ability("bram.tenterhooks")
def _(rg): return mix((0, 0.8, keys(rg, 3)), (0.1, 1, steel(rg, 900, 0.2)), (0.16, 0.8, scrape(rg, 0.35, 380)), (0.18, 0.7, thud(rg, 75, 0.35)))
@ability("bram.strip_the_bark", loud=-12, wet=0.3, hall=1.5)
def _(rg): return mix((0, 1, grains(rg, 0.5, 120, wood(rg, 260, 0.02), curve(0.5, (0, 0.2), (0.35, 1), (0.5, 0)))), (0.3, 1.2, wood(rg, 130, 0.14)), (0.32, 1.1, thud(rg, 52, 0.7, 0.5)), (0.34, 0.8, scrape(rg, 0.6, 500)))


# ---------------------------------------------------------------- Maud: small feet, small teeth, a pipe

@ability("maud.sack_of_rats", loud=-17)
def _(rg): return mix((0, 0.8, cloth(rg, 0.35)), (0.08, 1, squeaks(rg, 0.6, 16)), (0.15, 0.8, feet(rg, 0.7)))
@ability("maud.tainted_knife")
def _(rg): return mix((0, 1, slash(rg, 1300, 0.2)), (0.05, 0.6, steel(rg, 2400, 0.12)), (0.12, 0.6, bubbles(rg, 0.35, 700)))
@ability("maud.scurry", loud=-19)
def _(rg): return mix((0, 1, feet(rg, 0.6)), (0.02, 0.6, cloth(rg, 0.3)), (0.1, 0.5, squeaks(rg, 0.3, 12)))
@ability("maud.the_reckoning", loud=-13, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.9, chord(rg, lambda r, f, s: viol(r, f, s, 0.05, 0.3, 2), (D4 * 2, A4 * 2), 0.18, 0.5)), (0.25, 1, feet(rg, 1.1)), (0.25, 1, squeaks(rg, 1.0, 26)), (0.3, 0.8, thud(rg, 60, 0.6, 0.6)))


# ---------------------------------------------------------------- Aldous: glass that breaks and what was in it

@ability("aldous.vitriol")
def _(rg): return mix((0, 1, glass(rg, 2200, 0.12)), (0.02, 0.8, grains(rg, 0.2, 90, glass(rg, 3600, 0.05), curve(0.2, (0, 1), (0.2, 0)))), (0.05, 0.9, hiss(rg, 0.6)))
@ability("aldous.fire_pot")
def _(rg): return mix((0, 0.8, clunk(rg, 240)), (0.04, 1.1, flame(rg, 0.8, 520)), (0.05, 0.8, thud(rg, 65, 0.4, 0.6)))
@ability("aldous.fumes", loud=-18)
def _(rg): return mix((0, 0.6, wood(rg, 700, 0.03)), (0.03, 1, hiss(rg, 1.0)), (0.1, 0.6, bubbles(rg, 0.8, 260)))
@ability("aldous.aqua_regia", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 1, glass(rg, 1300, 0.25)), (0.05, 1, grains(rg, 0.4, 120, glass(rg, 2900, 0.06), curve(0.4, (0, 1), (0.4, 0)))), (0.1, 1.1, thud(rg, 50, 0.8, 0.6)), (0.12, 1, hiss(rg, 1.4)), (0.2, 0.8, bubbles(rg, 1.3, 180)))


# ---------------------------------------------------------------- Lenore: a string, a lancet, a glass over a flame

@ability("lenore.lancet")
def _(rg): return mix((0, 0.9, clunk(rg, 420)), (0.01, 1, slash(rg, 1900, 0.16)), (0.03, 0.6, steel(rg, 3000, 0.12)))
@ability("lenore.open_vein", loud=-17)
def _(rg): return mix((0, 1, steel(rg, 2600, 0.1)), (0.06, 0.8, drum(rg, 70, 0.4)), (0.28, 0.6, drum(rg, 64, 0.4)), (0.05, 0.5, breath(rg, 0.5)))
@ability("lenore.cupping_glass", loud=-17)
def _(rg): return mix((0, 0.9, glass(rg, 1500, 0.35)), (0.03, 0.8, flame(rg, 0.4, 800)), (0.2, 0.9, gone_dark(rg, 0.5, 1800)))
@ability("lenore.bleed_white", loud=-13, wet=0.4, hall=1.8)
def _(rg): return mix((0, 1, slash(rg, 700, 0.35)), (0.05, 0.9, chord(rg, lambda r, f, s: viol(r, f, s, 0.08, 0.5, 3), (D3, A3), 0.05, 1.0)), (0.1, 1, drum(rg, 52, 0.7)), (0.5, 0.8, drum(rg, 48, 0.7)), (0.1, 0.8, bubbles(rg, 0.9, 210)))


# ---------------------------------------------------------------- Perrin: light through glass

@ability("perrin.shaft_of_light")
def _(rg): return mix((0, 1, glass(rg, 2600, 0.4)), (0.02, 0.8, sweep(rg, 0.3, 1500, 5200, 0.25, curve(0.3, (0, 0), (0.08, 1), (0.3, 0)))), (0.03, 0.5, hum(rg, D4 * 2, 0.4, 0.05, 0.3, 3)))
@ability("perrin.looking_glass", loud=-18)
def _(rg): return mix((0, 0.8, wood(rg, 240, 0.06)), (0.05, 1, glass(rg, 1200, 0.7)), (0.05, 0.5, glass(rg, 1804, 0.6)))
@ability("perrin.dazzle", loud=-16)
def _(rg): return mix((0, 1, chord(rg, lambda r, f, s: glass(r, f, 0.6), (D6, D6 * 1.26, D6 * 1.5), 0.02, 0.6)), (0, 0.7, sweep(rg, 0.35, 900, 7000, 0.3, curve(0.35, (0, 1), (0.35, 0)))))
@ability("perrin.burning_glass", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, hum(rg, D4, 0.9, 0.5, 0.3, 5)), (0.1, 0.8, sweep(rg, 0.8, 800, 5000, 0.2, curve(0.8, (0, 0), (0.7, 1), (0.8, 0)))), (0.75, 1.2, flame(rg, 0.9, 620)), (0.75, 1, thud(rg, 55, 0.7, 0.5)), (0.75, 0.7, glass(rg, 3300, 0.4)))


# ---------------------------------------------------------------- Wat, the Miller

@ability("wat.millstone", loud=-15)
def _(rg): return mix((0, 1, scrape(rg, 0.9, 140)), (0, 0.8, thud(rg, 62, 0.4, 0.6)), (0.05, 0.6, grains(rg, 0.8, 40, stone(rg, 300, 0.03), curve(0.8, (0, 1), (0.8, 0.2)))))
@ability("wat.sackcloth", loud=-18)
def _(rg): return mix((0, 1, thud(rg, 90, 0.3, 0.8)), (0.02, 0.9, cloth(rg, 0.4)), (0.05, 0.5, breath(rg, 0.4, False)))
@ability("wat.grind", loud=-18)
def _(rg): return mix(*[(0.2 * i, 0.8 + 0.1 * i, scrape(rg, 0.22, 210 + 40 * i)) for i in range(3)], (0, 0.5, thud(rg, 80, 0.3, 0.4)))
@ability("wat.the_mill_turns", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, ratchet(rg, 5, 0.1)), *[(0.8 * i, 1.1, mix((0, 1, thud(rg, 50, 0.6, 0.7)), (0, 0.8, scrape(rg, 0.7, 160)), (0, 0.6, sweep(rg, 0.7, 200, 700, 0.6, curve(0.7, (0, 0), (0.3, 1), (0.7, 0)))))) for i in range(3)])

# ---------------------------------------------------------------- Corvin, the Chimney Sweep

@ability("corvin.flue_brush")
def _(rg): return mix((0, 1, scrape(rg, 0.22, 1400)), (0.02, 0.9, slash(rg, 900, 0.22)), (0.12, 0.6, wood(rg, 260, 0.05)))
@ability("corvin.soot", loud=-17)
def _(rg): return mix((0, 1, thud(rg, 70, 0.4, 0.8)), (0.02, 0.9, breath(rg, 0.8, False)), (0.05, 0.7, gone_dark(rg, 0.7, 1600)))
@ability("corvin.up_the_flue", loud=-18)
def _(rg): return mix((0, 1, sweep(rg, 0.4, 300, 1800, 0.6, curve(0.4, (0, 0.3), (0.3, 1), (0.4, 0)))), (0, 0.7, cloth(rg, 0.3)), (0.05, 0.5, stone(rg, 420)))
@ability("corvin.chimney_fire", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, gone_dark(rg, 0.8, 1800)), (0.3, 0.6, breath(rg, 1.6, True)), (1.95, 1.4, thud(rg, 46, 0.9, 0.8)), (1.95, 1.3, flame(rg, 1.3, 380)))

# ---------------------------------------------------------------- Lambert, the Clockmaker

@ability("lambert.pendulum")
def _(rg): return mix((0, 1, sweep(rg, 0.45, 900, 350, 0.5, curve(0.45, (0, 0), (0.2, 1), (0.45, 0)))), (0, 0.6, tick(rg, 1900, 0.02)), (0.46, 0.8, sweep(rg, 0.45, 350, 900, 0.5, curve(0.45, (0, 0), (0.2, 1), (0.45, 0)))), (0.46, 0.6, tick(rg, 1500, 0.02)))
@ability("lambert.mark_the_hour", loud=-17)
def _(rg): return mix((0, 1, bell(rg, A4, 0.9, 0.1)), *[(0.3 + 0.3 * i, 0.5 + 0.06 * i, tick(rg, 1900 if i % 2 else 1500, 0.02)) for i in range(7)], (2.45, 1, bell(rg, D4, 1.4, 0.4)))
@ability("lambert.wind_the_spring", loud=-18)
def _(rg): return mix((0, 1, ratchet(rg, 9, 0.05)), (0.45, 0.7, twang(rg, D4, 0.5, 3)))
@ability("lambert.the_clock_stops", loud=-12, wet=0.4, hall=1.8)
def _(rg): return mix(*[(0.2 * i, 0.7, tick(rg, 1900 if i % 2 else 1500, 0.02)) for i in range(4)], (0.8, 1.2, bell(rg, D3, 2.4, 0.9)), (0.8, 0.9, rung(rg, 640, 0.5, STEEL, 0.1)), (0.82, 0.8, gone_dark(rg, 0.8)))

# ---------------------------------------------------------------- Piers, the Fletcher

@ability("piers.fan_of_five")
def _(rg): return mix(*[(0.018 * i, 0.8, arrow(rg, 180 + 22 * i, 1.4)) for i in range(5)], (0, 0.6, wood(rg, 340, 0.04)))
@ability("piers.fletch", loud=-18)
def _(rg): return mix((0, 0.9, nib(rg, 0.22)), (0.12, 0.8, cloth(rg, 0.2)), (0.25, 0.9, nib(rg, 0.22)), (0.4, 0.7, twang(rg, A4, 0.5, 3)))
@ability("piers.side_step", loud=-19)
def _(rg): return mix((0, 1, cloth(rg, 0.25)), (0.03, 0.7, breath(rg, 0.25)), (0.18, 0.6, wood(rg, 210, 0.05)))
@ability("piers.three_on_a_string", loud=-14, wet=0.3, hall=1.4)
def _(rg): return mix(*[(0.14 * i, 0.8, mix((0, 1, wood(rg, 420 + 90 * i, 0.04)), (0.02, 0.6, steel(rg, 2300 + 300 * i, 0.08)))) for i in range(3)], (0.45, 1, chord(rg, lambda r, f, s: twang(r, f, s, 1.5), (D4, A4, D5), 0.03, 1.2)))

# ---------------------------------------------------------------- Edith, the Draper

@ability("edith.pin")
def _(rg): return mix((0, 1, slash(rg, 2600, 0.14)), (0.05, 0.9, steel(rg, 3400, 0.1)), (0.06, 0.4, cloth(rg, 0.15)))
@ability("edith.curtain", loud=-17)
def _(rg): return mix((0, 0.8, grains(rg, 0.45, 40, rung(rg, 2300, 0.08, STEEL, 0.03), curve(0.45, (0, 0.4), (0.4, 1), (0.45, 0)))), (0.05, 1, cloth(rg, 0.7)), (0.5, 0.6, thud(rg, 90, 0.3, 0.6)))
@ability("edith.bolster", loud=-18)
def _(rg): return mix((0, 1, thud(rg, 110, 0.25, 0.9)), (0.02, 0.9, cloth(rg, 0.35)), (0.1, 0.5, hum(rg, A3, 0.6, 0.1, 0.4, 4)))
@ability("edith.drop_cloth", loud=-13, wet=0.35, hall=1.8)
def _(rg): return mix((0, 1, cloth(rg, 0.9)), (0.25, 1, thud(rg, 60, 0.7, 0.8)), (0.25, 0.9, gone_dark(rg, 0.9, 2000)), (0.3, 0.7, chord(rg, lambda r, f, s: hum(r, f, s, 0.2, 0.9, 5), (D3, A3), 0.08, 1.3)))

# ---------------------------------------------------------------- Hob, the Potter: wet clay, and clay that breaks

@ability("hob.thrown_pot")
def _(rg): return mix((0, 0.7, slash(rg, 700, 0.2)), (0.12, 1, shards(rg, 0.35)), (0.12, 0.7, thud(rg, 95, 0.25, 0.5)))
@ability("hob.kiln", loud=-18)
def _(rg): return mix((0, 0.9, scrape(rg, 0.25, 300)), (0.2, 0.8, stone(rg, 330)), (0.22, 1, flame(rg, 0.8, 420)))
@ability("hob.potters_wheel")
def _(rg): return mix((0, 0.9, sweep(rg, 0.45, 180, 620, 0.5, curve(0.45, (0, 0), (0.3, 1), (0.45, 0)))), (0.05, 0.6, scrape(rg, 0.35, 240)), (0.3, 1, thud(rg, 85, 0.3, 0.7)))
@ability("hob.shatter", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, scrape(rg, 0.35, 420)), (0.33, 1.2, thud(rg, 52, 0.7, 0.8)), *[(0.33 + 0.05 * i, 1 - 0.15 * i, shards(rg, 0.5)) for i in range(4)])

# ---------------------------------------------------------------- Rolf, the Butcher

@ability("rolf.cleaver", loud=-15)
def _(rg): return mix((0, 0.8, slash(rg, 800, 0.2)), (0.16, 1, wood(rg, 190, 0.09)), (0.16, 0.8, steel(rg, 1500, 0.14)), (0.16, 0.8, thud(rg, 88, 0.3, 0.6)))
@ability("rolf.leather_apron", loud=-18)
def _(rg): return mix((0, 1, cloth(rg, 0.3)), (0.05, 0.7, scrape(rg, 0.25, 520)), (0.3, 0.8, sweep(rg, 0.2, 2200, 4200, 0.2, curve(0.2, (0, 0), (0.1, 1), (0.2, 0)))))
@ability("rolf.after_them", loud=-18)
def _(rg): return mix(*[(0.1 * i, 0.9, earth(rg, 82)) for i in range(3)], (0, 0.6, breath(rg, 0.35)))
@ability("rolf.on_the_hook", loud=-12, wet=0.3, hall=1.4)
def _(rg): return mix((0, 0.9, grains(rg, 0.4, 45, steel(rg, 1300, 0.05), curve(0.4, (0, 0.5), (0.35, 1), (0.4, 0)))), (0.36, 1.2, clunk(rg, 150)), (0.36, 1, thud(rg, 58, 0.6, 0.7)), (0.38, 0.8, steel(rg, 900, 0.35)))

# ---------------------------------------------------------------- Emeric, the Steeplejack: iron, and what comes down it

@ability("emeric.rod", loud=-17)
def _(rg): return mix((0, 1, steel(rg, 1100, 0.3)), (0, 0.8, stone(rg, 300)), (0.16, 0.9, steel(rg, 1240, 0.4)))
@ability("emeric.lightning", loud=-13, wet=0.3, hall=1.4)
def _(rg): return mix((0, 1.2, crackle(rg, 0.4)), (0.02, 0.8, noise(rg, 0.12, 1500, 9000) * curve(0.12, (0, 1), (0.12, 0))), (0.06, 1, thud(rg, 60, 0.6, 0.7)), (0.04, 0.4, rung(rg, 900, 0.5, STEEL, 0.12)))
@ability("emeric.flash", loud=-15)
def _(rg): return mix((0, 1, noise(rg, 0.2, 2200, 11000) * curve(0.2, (0, 1), (0.2, 0))), (0.01, 0.7, crackle(rg, 0.25)), (0.02, 0.7, thud(rg, 90, 0.3, 0.5)))
@ability("emeric.thunderhead", loud=-11, wet=0.45, hall=2.2)
def _(rg): return mix(*[(0.05 * i, 0.8, steel(rg, 1000 + 130 * i, 0.3)) for i in range(3)], (0.2, 0.6, breath(rg, 0.6)), (0.7, 1.4, thud(rg, 42, 1.2, 0.9)), (0.7, 1.2, crackle(rg, 0.7)), (0.8, 0.8, noise(rg, 1.6, 40, 260) * curve(1.6, (0, 1), (0.5, 0.6), (1.6, 0))))

# ---------------------------------------------------------------- Rafe, the Knife-grinder

@ability("rafe.thrown_blade")
def _(rg): return mix((0, 1, slash(rg, 2000, 0.24)), (0.02, 0.8, sweep(rg, 0.3, 2600, 3800, 0.1, curve(0.3, (0, 0), (0.06, 1), (0.3, 0)))), (0.05, 0.5, steel(rg, 3100, 0.2)))
@ability("rafe.whetstone", loud=-18)
def _(rg): return mix(*[(0.17 * i, 0.9, whet(rg, 0.16)) for i in range(3)], (0.5, 0.7, steel(rg, 3600, 0.35)))
@ability("rafe.sparks")
def _(rg): return mix((0, 1, whet(rg, 0.4)), (0.02, 0.9, grains(rg, 0.4, 150, tick(rg, 4200, 0.006), curve(0.4, (0, 1), (0.4, 0)))), (0.05, 0.5, flame(rg, 0.3, 1100)))
@ability("rafe.the_great_wheel", loud=-13, wet=0.3, hall=1.4)
def _(rg): return mix((0, 0.8, scrape(rg, 1.0, 330)), (0.1, 0.9, sweep(rg, 1.0, 300, 1500, 0.35, curve(1.0, (0, 0), (0.8, 1), (1.0, 0)))), (0.45, 1, whet(rg, 0.6)), (1.0, 0.9, steel(rg, 3300, 0.6)))

# ---------------------------------------------------------------- Joan, the Laundress: water and linen

@ability("joan.slops")
def _(rg): return mix((0, 0.6, wood(rg, 230, 0.05)), (0.08, 1.1, splash(rg, 0.6)), (0.2, 0.7, bubbles(rg, 0.5, 230)))
@ability("joan.wash", loud=-17)
def _(rg): return mix((0, 0.9, splash(rg, 0.35)), (0.12, 0.8, bubbles(rg, 0.6, 520)), (0.2, 0.6, hum(rg, A4, 0.7, 0.1, 0.4, 3)))
@ability("joan.starch", loud=-18)
def _(rg): return mix((0, 1, cloth(rg, 0.2)), (0.16, 0.9, slash(rg, 1500, 0.1)), (0.17, 0.7, wood(rg, 600, 0.02)), (0.2, 0.6, hiss(rg, 0.4)))
@ability("joan.great_wash_day", loud=-13, wet=0.4, hall=1.8)
def _(rg): return mix((0, 1.1, splash(rg, 0.9)), (0.15, 0.8, bubbles(rg, 1.0, 420)), (0.1, 0.8, chord(rg, lambda r, f, s: hum(r, f, s, 0.2, 0.9, 4), (D4, A4, D5), 0.1, 1.4)), (0.3, 0.7, cloth(rg, 0.5)))


# ---------------------------------------------------------------- what is carried and set down

@ability("device.watch_candle", loud=-19, wet=0.2)
def _(rg): return mix((0, 0.8, wood(rg, 340, 0.04)), (0.08, 1, flame(rg, 0.5, 900)), (0.1, 0.4, glass(rg, D6, 0.4)))
@ability("device.rusty_shackle", loud=-19)
def _(rg): return mix((0, 0.8, scrape(rg, 0.25, 1100)), (0.2, 1, keys(rg, 4)), (0.24, 0.7, clunk(rg, 260)))


# ---------------------------------------------------------------- The spells of one's choice

@ability("spell.servants_door", loud=-16, wet=0.3)
def _(rg): return mix((0, 0.8, keys(rg, 3)), (0.12, 0.9, scrape(rg, 0.5, 300)), (0.55, 1.1, thud(rg, 85, 0.35, 0.6)), (0.56, 0.6, wood(rg, 210, 0.06)))
@ability("spell.candle_step", loud=-17)
def _(rg): return mix((0, 0.9, gone_dark(rg, 0.2, 3200)), (0.16, 1, flame(rg, 0.4, 1300)), (0.18, 0.5, glass(rg, D6, 0.35)))
@ability("spell.kings_brand")
def _(rg): return mix((0, 1, steel(rg, 800, 0.2)), (0.03, 1, flame(rg, 0.9, 1500, curve(0.9, (0, 1), (0.25, 0.6), (0.9, 0)))), (0.1, 0.5, embers(rg, 0.8)))
@ability("spell.mending_prayer", loud=-17, wet=0.35, hall=1.6)
def _(rg): return mix((0, 1, chord(rg, lambda r, f, s: hum(r, f, s, 0.15, 0.8, 5), (D3, A3, D4), 0.08, 1.4)), (0.1, 0.4, glass(rg, A5, 0.8)))
@ability("spell.funeral_bells", loud=-15, wet=0.35, hall=1.8)
def _(rg): return mix((0, 1, bell(rg, D3, 2.2, 0.5)), (0.22, 0.8, bell(rg, A3, 1.8, 0.4)), (0.44, 0.6, bell(rg, D3, 1.6, 0.6)))
@ability("spell.gaolers_grip")
def _(rg): return mix((0, 0.9, keys(rg, 5)), (0.1, 1, clunk(rg, 150)), (0.1, 0.8, steel(rg, 900, 0.3)))
@ability("spell.fallen_stones", loud=-14)
def _(rg): return mix((0, 0.7, scrape(rg, 0.3, 240)), (0.22, 1.2, thud(rg, 58, 0.6, 0.8)), (0.24, 0.9, stone(rg, 230, 0.06)), (0.36, 0.7, stone(rg, 310, 0.05)), (0.5, 0.5, stone(rg, 390, 0.04)))
@ability("spell.riders_haste", loud=-17)
def _(rg): return mix(*[(0.13 * i, 0.9 - 0.12 * i, mix((0, 1, thud(rg, 100 + 14 * (i % 2), 0.1, 0.7)), (0, 0.5, wood(rg, 300, 0.03)))) for i in range(5)], (0, 0.6, breath(rg, 0.6, True)))
@ability("spell.second_skin", loud=-18)
def _(rg): return mix((0, 0.9, cloth(rg, 0.35)), (0.08, 0.9, hum(rg, A3, 0.8, 0.15, 0.5, 4)), (0.1, 0.4, steel(rg, 620, 0.25)))
@ability("spell.headsmans_due", loud=-14)
def _(rg): return mix((0, 0.8, slash(rg, 600, 0.22)), (0.14, 1.2, thud(rg, 66, 0.45, 0.6)), (0.14, 0.9, split(rg)), (0.15, 0.5, steel(rg, 1000, 0.3)))

@sound("cast.osric", 2, -21)
def _(rg): return mix((0, 0.7, anvil(rg, rg.uniform(1600, 1900), 0.25)), (0.02, 0.4, scrape(rg, 0.2, 400)))
@sound("cast.wilmot", 2, -21)
def _(rg): return mix((0, 0.8, spadeful(rg)))
@sound("cast.isolde", 2, -22)
def _(rg): return shuttle(rg)
@sound("cast.fulk", 2, -23)
def _(rg): return wings(rg, 2)
@sound("cast.agnes", 2, -24)
def _(rg): return buzz(rg, 0.35, 3)

# ---------------------------------------------------------------- Osric, the Smith: iron while it is hot

@ability("osric.hammer", loud=-14)
def _(rg): return mix((0, 0.7, slash(rg, 480, 0.22)), (0.18, 1.1, anvil(rg)), (0.18, 0.9, thud(rg, 68, 0.4, 0.5)), (0.2, 0.5, embers(rg, 0.5, 60)))
@ability("osric.bellows", loud=-18)
def _(rg): return mix((0, 1, breath(rg, 0.45)), (0.4, 0.8, breath(rg, 0.4, False)), (0.1, 0.9, flame(rg, 0.8, 520)), (0.02, 0.4, scrape(rg, 0.3, 300)))
@ability("osric.leather_and_iron", loud=-17)
def _(rg): return mix((0, 0.8, cloth(rg, 0.25)), (0.08, 0.9, steel(rg, 780, 0.3)), (0.12, 0.6, anvil(rg, 1300, 0.3)))
@ability("osric.the_forge", loud=-11, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, breath(rg, 0.35)), (0.33, 1.3, thud(rg, 48, 0.9, 0.8)), (0.33, 1, anvil(rg, 1500, 1.2)), (0.36, 1, flame(rg, 1.3, 380)), (0.4, 0.6, embers(rg, 1.2, 70)))

# ---------------------------------------------------------------- Wilmot, the Gravedigger: spade and earth

@ability("wilmot.spade")
def _(rg): return mix((0, 0.8, slash(rg, 620, 0.22)), (0.16, 0.9, steel(rg, 1150, 0.22)), (0.16, 1, thud(rg, 84, 0.3, 0.7)))
@ability("wilmot.dig", loud=-17)
def _(rg): return mix((0, 1, spadeful(rg)), (0.3, 0.9, spadeful(rg)))
@ability("wilmot.up_again", loud=-15)
def _(rg): return mix((0, 0.8, spadeful(rg)), (0.25, 1.1, thud(rg, 62, 0.5, 0.9)), (0.27, 0.9, grains(rg, 0.5, 80, stone(rg, 420, 0.02), curve(0.5, (0, 1), (0.5, 0)))), (0.3, 0.5, breath(rg, 0.4)))
@ability("wilmot.open_ground", loud=-11, wet=0.4, hall=2.0)
def _(rg): return mix((0, 0.9, scrape(rg, 0.4, 170)), (0.33, 1.4, thud(rg, 40, 1.1, 0.9)), *[(0.36 + 0.12 * i, 1, spadeful(rg)) for i in range(3)], (0.4, 0.5, bell(rg, D3, 1.8)))

# ---------------------------------------------------------------- Isolde, the Weaver: wood, and thread under strain

@ability("isolde.shuttle")
def _(rg): return mix((0, 0.9, slash(rg, 1300, 0.26)), (0.03, 1, shuttle(rg)))
@ability("isolde.thread", loud=-17)
def _(rg): return mix((0, 0.8, shuttle(rg)), (0.14, 0.9, string(rg, A4, 0.6)), (0.2, 0.7, string(rg, D5, 0.7)))
@ability("isolde.draw_tight", loud=-14)
def _(rg): return mix((0, 0.8, sweep(rg, 0.2, 400, 1700, 0.15, curve(0.2, (0, 0), (0.18, 1), (0.2, 0)))), (0.18, 1, twang(rg, D3, 0.5)), (0.24, 1, thud(rg, 80, 0.35, 0.6)), (0.24, 0.6, wood(rg, 330, 0.07)))
@ability("isolde.the_loom", loud=-12, wet=0.4, hall=1.8)
def _(rg): return mix(*[(0.13 * i, 0.8, shuttle(rg)) for i in range(4)], (0.55, 1.2, thud(rg, 56, 0.7, 0.6)), (0.55, 1, chord(rg, lambda r, f, s: string(r, f, s), (D4, A4, D5, A5), 0.04, 1.3)))

# ---------------------------------------------------------------- Fulk, the Falconer: wings, and what falls from them

@ability("fulk.loose")
def _(rg): return mix((0, 1, wings(rg, 3)), (0.08, 0.6, cry(rg, 0.3)), (0.3, 0.7, slash(rg, 1700, 0.15)))
@ability("fulk.aloft", loud=-18)
def _(rg): return mix((0, 1, wings(rg, 4, 0.13)), (0.35, 0.8, cry(rg, 0.6)))
@ability("fulk.lure", loud=-18)
def _(rg): return mix(*[(0.14 * i, 0.8, sweep(rg, 0.14, 500, 1300, 0.4, curve(0.14, (0, 0), (0.07, 1), (0.14, 0)))) for i in range(3)], (0.05, 0.6, cloth(rg, 0.3)))
@ability("fulk.the_stoop", loud=-12, wet=0.3, hall=1.4)
def _(rg): return mix((0, 0.9, cry(rg, 0.4)), (0.08, 1, sweep(rg, 0.36, 2600, 500, 0.5, curve(0.36, (0, 0), (0.3, 1), (0.36, 0)))), (0.42, 1.2, thud(rg, 64, 0.5, 0.7)), (0.42, 0.9, slash(rg, 1500, 0.2)))

# ---------------------------------------------------------------- Agnes, the Beekeeper

@ability("agnes.jar")
def _(rg): return mix((0, 0.8, slash(rg, 700, 0.2)), (0.18, 0.8, glass(rg, 1500, 0.15)), (0.18, 0.5, stone(rg, 700)), (0.22, 1, buzz(rg, 0.9, 7)))
@ability("agnes.guards", loud=-18)
def _(rg): return mix((0, 1, buzz(rg, 0.7, 6)), (0.05, 0.4, hum(rg, D4, 0.7, 0.1, 0.4, 3)))
@ability("agnes.honey", loud=-18)
def _(rg): return mix((0, 0.6, bubbles(rg, 0.4, 260)), (0.1, 1, hum(rg, A4, 0.8, 0.12, 0.5, 4)), (0.15, 0.3, buzz(rg, 0.5, 2)))
@ability("agnes.the_whole_hive", loud=-12, wet=0.35, hall=1.6)
def _(rg): return mix((0, 0.7, wood(rg, 170, 0.09)), (0.05, 1.2, buzz(rg, 1.6, 14)), (0.2, 0.8, chord(rg, lambda r, f, s: hum(r, f, s, 0.25, 0.9, 4), (D3, A3, D4), 0.08, 1.4)))

def pipe(rg, f, seconds=0.8, attack=0.05):
    """An organ pipe: it chuffs, speaks and stops when the key is let go."""
    t, x = clock(seconds), 0
    for k, a in ((1, 1), (2, 0.55), (3, 0.3), (4, 0.22), (6, 0.1), (8, 0.06)):
        x = x + a * np.sin(2 * np.pi * f * k * (1 + 0.0006 * rg.uniform(-1, 1)) * t + rg.uniform(0, 6))
    shape = curve(seconds, (0, 0), (attack, 1), (seconds * 0.75, 0.9), (seconds, 0))
    return mix((0, 0.5, x * shape), (0, 0.25, noise(rg, 0.09, f * 2, f * 7) * curve(0.09, (0, 0), (0.02, 1), (0.09, 0))))


def cask(rg, f=95):
    """An empty barrel struck."""
    return mix((0, 1, thud(rg, f, 0.3, 0.4)), (0, 0.8, wood(rg, f * 2.6, 0.12)), (0.01, 0.5, wood(rg, f * 4.1, 0.07)))


def pan(rg, f=900, ring=0.35):
    return mix((0, 1, steel(rg, f, ring)), (0, 0.5, steel(rg, f * 1.34, ring * 0.7)))


@sound("cast.cuthbert", 2, -21)
def _(rg): return mix((0, 0.8, cask(rg, rg.uniform(95, 115))), (0.05, 0.4, cloth(rg, 0.2)))
@sound("cast.dunstan", 2, -21)
def _(rg): return mix((0, 0.8, scrape(rg, 0.3, 330)), (0.06, 0.5, earth(rg, 90)))
@sound("cast.cecily", 2, -23)
def _(rg): return mix((0, 0.7, breath(rg, 0.25)), (0.05, 0.6, wood(rg, 640, 0.03)))
@sound("cast.tamsin", 2, -22)
def _(rg): return mix(*[(0.05 * i, 0.7, pan(rg, rg.uniform(900, 1700), 0.12)) for i in range(3)])
@sound("cast.beatrice", 2, -22)
def _(rg): return mix((0, 0.7, cloth(rg, 0.25)), (0.05, 0.6, noise(rg, 0.2, 500, 2600) * curve(0.2, (0, 0), (0.05, 1), (0.2, 0))))

# ---------------------------------------------------------------- Cuthbert, the Cooper: staves and hoops, and what is inside

@ability("cuthbert.barrel", loud=-15)
def _(rg): return mix((0, 0.8, cask(rg)), *[(0.09 + 0.085 * i, 0.75 - 0.08 * i, cask(rg, 85 + 9 * (i % 3))) for i in range(6)])
@ability("cuthbert.stave_in", loud=-13)
def _(rg): return mix((0, 1.1, thud(rg, 70, 0.4, 0.7)), (0, 0.9, split(rg)), (0.03, 0.8, grains(rg, 0.35, 70, wood(rg, 420, 0.03), curve(0.35, (0, 1), (0.35, 0)))), (0.06, 1, splash(rg, 0.7)))
@ability("cuthbert.hoops", loud=-17)
def _(rg): return mix(*[(0.13 * i, 0.9, mix((0, 1, steel(rg, 620 + 90 * i, 0.3)), (0, 0.6, wood(rg, 260, 0.05)))) for i in range(3)])
@ability("cuthbert.the_great_tun", loud=-11, wet=0.35, hall=1.8)
def _(rg): return mix((0, 1.3, thud(rg, 44, 1.0, 0.7)), (0, 1, cask(rg, 58)), (0.05, 0.7, steel(rg, 420, 0.8)), (0.2, 0.9, bubbles(rg, 1.1, 210)), (0.15, 0.6, splash(rg, 0.9)))

# ---------------------------------------------------------------- Dunstan, the Ploughman: iron through earth

@ability("dunstan.furrow")
def _(rg): return mix((0, 0.6, steel(rg, 900, 0.12)), (0.03, 1, scrape(rg, 0.55, 190)), (0.05, 0.9, grains(rg, 0.6, 90, earth(rg, 130)[:1600], curve(0.6, (0, 1), (0.6, 0)))))
@ability("dunstan.harrow", loud=-15)
def _(rg): return mix((0, 0.8, keys(rg, 4)), *[(0.08 + 0.05 * i, 0.9, mix((0, 0.6, steel(rg, 1100 + 80 * i, 0.08)), (0.01, 0.8, earth(rg, 88)))) for i in range(4)])
@ability("dunstan.put_to_the_plough", loud=-17)
def _(rg): return mix((0, 0.7, feet(rg, 0.5)), (0, 1, scrape(rg, 0.5, 240)), (0.1, 0.6, earth(rg, 80)))
@ability("dunstan.break_the_field", loud=-11, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, scrape(rg, 0.35, 300)), *[(0.32 + 0.09 * i, 1.1, mix((0, 1, thud(rg, 50 + 6 * i, 0.7, 0.8)), (0, 0.8, scrape(rg, 0.6, 160 + 30 * i)))) for i in range(3)], (0.4, 0.9, grains(rg, 1.1, 80, earth(rg, 120)[:1800], curve(1.1, (0, 1), (1.1, 0)))))

# ---------------------------------------------------------------- Cecily, the Organist: a low, a middle and a high note, and all of them

@ability("cecily.deep_pipe", wet=0.3, hall=1.6)
def _(rg): return mix((0, 1, pipe(rg, D2, 0.8)), (0, 0.7, pipe(rg, D3, 0.7)), (0.02, 0.5, thud(rg, 73, 0.4, 0.2)))
@ability("cecily.middle_voice", wet=0.3, hall=1.6)
def _(rg): return mix((0, 1, pipe(rg, A3, 0.75)), (0.03, 0.4, pipe(rg, A3 * 1.005, 0.7)))
@ability("cecily.high_reed", loud=-18, wet=0.3, hall=1.6)
def _(rg): return mix((0, 0.8, pipe(rg, D5, 0.6, 0.03)), (0.06, 0.4, pipe(rg, D6, 0.5, 0.03)))
@ability("cecily.full_organ", loud=-11, wet=0.45, hall=2.6)
def _(rg): return mix((0, 0.6, breath(rg, 0.4)), (0.4, 1.1, thud(rg, 46, 0.8, 0.4)), *[(0.4 + 0.012 * i, 0.8, pipe(rg, f, 1.8)) for i, f in enumerate((D2, D3, A3, D4, A4, D5))])

# ---------------------------------------------------------------- Tamsin, the Tinker: tin and brass

@ability("tamsin.punch")
def _(rg): return mix((0, 0.9, clunk(rg, 300)), (0.01, 1, slash(rg, 2100, 0.16)), (0.12, 0.8, pan(rg, 1500, 0.2)))
@ability("tamsin.clatter", loud=-18)
def _(rg): return mix(*[(0.06 * i + rg.uniform(0, 0.02), rg.uniform(0.5, 0.9), pan(rg, rg.uniform(800, 2200), 0.16)) for i in range(7)])
@ability("tamsin.pack_up", loud=-18)
def _(rg): return mix((0, 0.8, cloth(rg, 0.3)), (0.02, 0.7, feet(rg, 0.4)), (0.12, 0.7, pan(rg, 1100, 0.2)), (0.25, 0.5, pan(rg, 1600, 0.15)))
@ability("tamsin.a_whole_box", loud=-13, wet=0.3, hall=1.3)
def _(rg): return mix((0, 0.8, wood(rg, 220, 0.09)), (0.05, 1.1, grains(rg, 0.9, 60, steel(rg, 2600, 0.06), curve(0.9, (0, 0.3), (0.3, 1), (0.9, 0)))), (0.1, 0.8, ratchet(rg, 8, 0.05)), (0.5, 0.9, pan(rg, 1300, 0.6)))

# ---------------------------------------------------------------- Beatrice, the Baker: crust, coals and flour

@ability("beatrice.loaf", loud=-18)
def _(rg): return mix((0, 0.8, thud(rg, 130, 0.12, 0.3)), (0.02, 0.8, grains(rg, 0.4, 50, crackle(rg, 0.03), curve(0.4, (0, 1), (0.4, 0)))), (0.05, 0.6, hum(rg, A4, 0.6, 0.1, 0.4, 3)))
@ability("beatrice.hot_coals")
def _(rg): return mix((0, 0.7, scrape(rg, 0.18, 700)), (0.06, 1, flame(rg, 0.5, 900)), (0.08, 0.9, embers(rg, 0.7, 80)), (0.2, 0.7, grains(rg, 0.3, 40, stone(rg, 700, 0.02), curve(0.3, (0, 1), (0.3, 0)))))
@ability("beatrice.flour", loud=-17)
def _(rg): return mix((0, 0.8, thud(rg, 95, 0.25, 0.6)), (0.02, 1, noise(rg, 0.7, 400, 3200) * curve(0.7, (0, 0), (0.04, 1), (0.25, 0.4), (0.7, 0))), (0.05, 0.5, cloth(rg, 0.3)))
@ability("beatrice.the_long_table", loud=-13, wet=0.35, hall=1.6)
def _(rg): return mix((0, 0.8, cloth(rg, 0.4)), *[(0.15 + 0.09 * i, 0.9, wood(rg, 240 + 22 * i, 0.06)) for i in range(5)], (0.2, 1, chord(rg, lambda r, f, s: hum(r, f, s, 0.15, 0.8, 5), (D3, A3, D4, G4), 0.09, 1.5)))

# ---------------------------------------------------------------- the seventh five

def links(rg, n=6, gap=0.05):
    """A chain paid out: heavy links, each on the last."""
    return mix(*[(gap * i + rg.uniform(0, 0.012), rg.uniform(0.6, 1), mix((0, 1, steel(rg, rg.uniform(480, 760), 0.09)), (0, 0.5, clunk(rg, 260)))) for i in range(n)])


def gurgle(rg, seconds=0.6):
    """What a jug says as it is emptied: lower and slower."""
    n = int(seconds * 11)
    return mix(*[(seconds * (i / n) ** 1.15, 0.9 - 0.4 * i / n, thud(rg, 210 - 80 * i / n, 0.09, 0.2)) for i in range(n)], (0, 0.5, bubbles(rg, seconds, 420)))


@sound("cast.godwin", 2, -21)
def _(rg): return mix((0, 0.8, keys(rg, 4)), (0.05, 0.4, cloth(rg, 0.2)))
@sound("cast.hedda", 2, -21)
def _(rg): return mix((0, 0.8, cloth(rg, 0.3)), (0.04, 0.6, breath(rg, 0.2)))
@sound("cast.griselda", 2, -23)
def _(rg): return mix((0, 0.6, cloth(rg, 0.2)), (0.05, 0.7, glass(rg, rg.uniform(1900, 2300), 0.12)))
@sound("cast.ambrose", 2, -22)
def _(rg): return coins(rg, 2)
@sound("cast.gisela", 2, -22)
def _(rg): return mix((0, 0.7, wood(rg, 330, 0.05)), (0.03, 0.7, splash(rg, 0.25)))

# ---------------------------------------------------------------- Godwin, the Turnkey: keys, a chain, a door that shuts

@ability("godwin.ring_of_keys")
def _(rg): return mix((0, 0.8, slash(rg, 700, 0.2)), (0.08, 1, keys(rg, 8)), (0.1, 0.9, thud(rg, 110, 0.2, 0.6)))
@ability("godwin.shackle", loud=-15)
def _(rg): return mix((0, 1, links(rg, 7, 0.045)), (0.34, 1, clunk(rg, 150)), (0.35, 0.8, steel(rg, 540, 0.35)))
@ability("godwin.iron_door", loud=-15, wet=0.3, hall=1.4)
def _(rg): return mix((0, 0.5, scrape(rg, 0.25, 420)), (0.22, 1.2, thud(rg, 62, 0.5, 0.6)), (0.22, 0.8, steel(rg, 320, 0.7)), (0.4, 0.6, clunk(rg, 210)))
@ability("godwin.nobody_leaves", loud=-11, wet=0.4, hall=2.2)
def _(rg): return mix(*[(0.02 + 0.03 * k, 0.7, links(rg, 9, 0.05)) for k in range(3)], (0.45, 1.3, thud(rg, 46, 0.9, 0.7)), (0.45, 0.9, steel(rg, 260, 1.2)), (0.7, 0.8, clunk(rg, 130)), (0.82, 0.6, keys(rg, 3)))

# ---------------------------------------------------------------- Hedda, the Furrier: a knife, hides, and what wore them

@ability("hedda.skinning_knife")
def _(rg): return mix((0, 0.6, whet(rg, 0.15)), (0.06, 1, slash(rg, 1200, 0.22)), (0.12, 0.7, split(rg)))
@ability("hedda.put_it_on", loud=-17)
def _(rg): return mix((0, 1, cloth(rg, 0.4)), (0.12, 0.8, thud(rg, 88, 0.25, 0.4)), (0.1, 0.6, breath(rg, 0.45, False)))
@ability("hedda.down_the_run", loud=-18)
def _(rg): return mix((0, 1, feet(rg, 0.5)), (0, 0.6, leaves(rg, 0.4)), (0.02, 0.5, breath(rg, 0.35)))
@ability("hedda.the_whole_hunt", loud=-11, wet=0.35, hall=1.8)
def _(rg): return mix((0, 1, sung(rg, 74, 1.1, 0.1, 0.5, lambda g: _throat(g), 3, 0.03, 0.25)), (0.05, 0.6, sung(rg, 196, 1.0, 0.25, 0.4, lambda g: _throat(g), 2, 0.05, 0.15)), (0.1, 0.8, wings(rg, 4)), (0.35, 1.1, thud(rg, 52, 0.7, 0.7)), (0.36, 0.7, stone(rg, 420)), (0.2, 0.6, cloth(rg, 0.6)))

# ---------------------------------------------------------------- Griselda, the Dollmaker: a needle, porcelain, thread

@ability("griselda.long_needle")
def _(rg): return mix((0, 1, slash(rg, 3100, 0.16)), (0.02, 0.6, steel(rg, 3400, 0.3)), (0.1, 0.5, cloth(rg, 0.1)))
@ability("griselda.likeness", loud=-17, wet=0.3, hall=1.5)
def _(rg): return mix(*[(0.07 * i, 0.7, mix((0, 1, twang(rg, 520 + 60 * i, 0.12, 4)), (0, 0.5, cloth(rg, 0.06)))) for i in range(4)], (0.3, 1, plucked(rg, D5, A4, D5, gap=0.11, seconds=0.9)), (0.3, 0.4, glass(rg, 2300, 0.4)))
@ability("griselda.pins")
def _(rg): return mix(*[(0.045 * i + rg.uniform(0, 0.015), 0.85, mix((0, 1, steel(rg, rg.uniform(2600, 3800), 0.08)), (0.01, 0.6, thud(rg, 170, 0.06, 0.5)))) for i in range(7)])
@ability("griselda.pull_the_strings", loud=-12, wet=0.4, hall=2.0)
def _(rg): return mix((0, 0.9, sweep(rg, 0.4, 300, 1500, 0.4, curve(0.4, (0, 0), (0.35, 1), (0.4, 0)))), *[(0.05 + 0.06 * i, 0.7, twang(rg, f, 0.5, 3)) for i, f in enumerate((A4, D4, A3, D3))], (0.42, 1, thud(rg, 62, 0.5, 0.5)), (0.42, 0.9, shards(rg, 0.5)), (0.45, 0.6, glass(rg, 1700, 0.6)))

# ---------------------------------------------------------------- Ambrose, the Moneylender: a book shut, coin thrown

@ability("ambrose.call_it_in", loud=-15)
def _(rg): return mix((0, 0.6, nib(rg, 0.15)), (0.14, 1, thud(rg, 120, 0.2, 0.7)), (0.14, 0.6, wood(rg, 300, 0.05)), (0.18, 1, coins(rg, 7)))
@ability("ambrose.handful_of_coin")
def _(rg): return mix((0, 0.8, slash(rg, 1500, 0.18)), (0.02, 1, coins(rg, 6)), (0.1, 0.6, grains(rg, 0.3, 60, steel(rg, 2900, 0.05), curve(0.3, (0, 1), (0.3, 0)))))
@ability("ambrose.out_of_the_back", loud=-18)
def _(rg): return mix((0, 0.7, scrape(rg, 0.18, 500)), (0.05, 1, feet(rg, 0.45)), (0.3, 0.8, thud(rg, 100, 0.18, 0.5)), (0.12, 0.4, coins(rg, 2)))
@ability("ambrose.foreclosure", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, nib(rg, 0.3)), (0.26, 1.2, seal(rg)), (0.28, 1.1, thud(rg, 56, 0.6, 0.6)), (0.32, 0.9, coins(rg, 9)), (0.34, 0.6, bell(rg, D3, 1.4, 0.5)))

# ---------------------------------------------------------------- Gisela, the Alewife: what is poured and what is thrown

@ability("gisela.small_ale", loud=-17)
def _(rg): return mix((0, 0.8, splash(rg, 0.5)), (0.05, 0.8, gurgle(rg, 0.4)), (0.1, 0.6, plucked(rg, D4, A4, gap=0.08, seconds=0.7)))
@ability("gisela.strong_ale")
def _(rg): return mix((0, 0.8, slash(rg, 600, 0.2)), (0.1, 1, cask(rg, 130)), (0.11, 0.7, shards(rg, 0.3)), (0.14, 1, gurgle(rg, 0.6)))
@ability("gisela.froth", loud=-18)
def _(rg): return mix((0, 1, bubbles(rg, 0.6, 700)), (0, 0.8, hiss(rg, 0.6)), (0.08, 0.5, hum(rg, A4, 0.7, 0.15, 0.45, 3)))
@ability("gisela.on_the_house", loud=-12, wet=0.35, hall=1.7)
def _(rg): return mix(*[(0.02 + 0.05 * i, 0.9, mix((0, 1, wood(rg, 240 + 30 * i, 0.07)), (0, 0.6, glass(rg, 1500 + 160 * i, 0.15)))) for i in range(4)], (0.2, 0.9, splash(rg, 0.8)), (0.22, 1, chord(rg, lambda r, f, s: viol(r, f, s, 0.06, 0.8, 3), (D3, A3, D4, A4), 0.06, 1.3)), (0.2, 0.9, thud(rg, 66, 0.5, 0.4)))

# ---------------------------------------------------------------- the last five

def rolling(rg, seconds=0.8, slow=False):
    """A wheel on flags: the rumble, and a knock for each spoke as it comes round."""
    n = int(seconds * 12)
    share = [(i / n) ** (0.7 if slow else 1.4) for i in range(n)]
    return mix((0, 1, noise(rg, seconds, 50, 260) * curve(seconds, (0, 0.2), (seconds * 0.7, 1), (seconds, 0))), *[(seconds * t, 0.5 + 0.4 * t, wood(rg, 210 + 30 * (i % 2), 0.035)) for i, t in enumerate(share)])


def crack(rg):
    """The lash runs out and breaks the air."""
    return mix((0, 0.5, sweep(rg, 0.16, 500, 5200, 0.4, curve(0.16, (0, 0), (0.15, 1), (0.16, 0)))), (0.155, 1.4, noise(rg, 0.035, 1200, 14000) * curve(0.035, (0, 1), (0.035, 0))), (0.158, 0.7, thud(rg, 190, 0.06, 0.8)))


def jingle(rg, n=5):
    return mix(*[(0.04 * i + rg.uniform(0, 0.02), rg.uniform(0.4, 0.9), rung(rg, rg.uniform(4200, 6400), 0.35, (1, 1.34, 2.1), 0.1, 0.4)) for i in range(n)])


def paper(rg, seconds=0.25):
    """Sheets that are turned over in a hurry."""
    return mix((0, 1, noise(rg, seconds, 1600, 9000) * curve(seconds, (0, 0), (seconds * 0.15, 1), (seconds * 0.4, 0.2), (seconds * 0.6, 0.8), (seconds, 0))), (0, 0.6, grains(rg, seconds, 120, tick(rg, 3600, 0.004), curve(seconds, (0, 1), (seconds, 0)))))


def wave(rg, seconds=0.8):
    """It draws back over the shingle, comes up and runs out."""
    return mix((0, 1, sweep(rg, seconds, 260, 1500, 1.1, curve(seconds, (0, 0.1), (seconds * 0.45, 1), (seconds, 0)))), (0, 0.8, noise(rg, seconds, 60, 420) * curve(seconds, (0, 0.2), (seconds * 0.5, 1), (seconds, 0))))


def creak(rg):
    """Boards that take a weight."""
    return mix(*[(0.018 * i + 0.0009 * i * i, 0.4 + 0.05 * i, wood(rg, 300 + 14 * i, 0.03)) for i in range(12)], (0, 0.4, scrape(rg, 0.3, 380)))


@sound("cast.hugh", 2, -21)
def _(rg): return mix((0, 0.8, wood(rg, 230, 0.06)), (0.04, 0.4, cloth(rg, 0.2)))
@sound("cast.nell", 2, -23)
def _(rg): return mix((0, 0.7, cloth(rg, 0.2)), (0.04, 0.5, twang(rg, 900, 0.12, 4)))
@sound("cast.pell", 2, -23)
def _(rg): return jingle(rg, 3)
@sound("cast.osmund", 2, -22)
def _(rg): return mix((0, 0.6, cloth(rg, 0.2)), (0.03, 0.8, pan(rg, rg.uniform(560, 640), 0.18)))
@sound("cast.mabel", 2, -23)
def _(rg): return mix((0, 0.7, flame(rg, 0.2, 1200)), (0.02, 0.4, cloth(rg, 0.15)))

# ---------------------------------------------------------------- Hugh, the Wheelwright: a wheel on stone, a mallet, an iron tyre

@ability("hugh.spoke")
def _(rg): return mix((0, 0.8, slash(rg, 480, 0.2)), (0.12, 1.1, wood(rg, 170, 0.1)), (0.12, 1, thud(rg, 82, 0.25, 0.6)), (0.15, 0.6, split(rg)))
@ability("hugh.grease", loud=-19)
def _(rg): return mix((0, 0.8, bubbles(rg, 0.35, 320)), (0.05, 0.6, cloth(rg, 0.3)), (0.18, 0.9, rolling(rg, 0.7)))
@ability("hugh.iron_tyre", loud=-16)
def _(rg): return mix((0, 0.9, steel(rg, 420, 0.6)), (0.03, 0.8, clunk(rg, 190)), (0.1, 0.8, hiss(rg, 0.5)), (0.16, 0.7, steel(rg, 560, 0.4)))
@ability("hugh.the_great_wheel", loud=-11, wet=0.35, hall=1.8)
def _(rg): return mix((0, 1, rolling(rg, 1.6)), (0, 0.9, thud(rg, 50, 0.7, 0.6)), (0.05, 0.7, steel(rg, 300, 0.9)), (0.3, 0.7, scrape(rg, 0.8, 300)))

# ---------------------------------------------------------------- Nell, the Poacher: wire, leaves, a billhook

@ability("nell.billhook")
def _(rg): return mix((0, 0.9, slash(rg, 1000, 0.2)), (0.12, 0.9, split(rg)), (0.12, 0.6, steel(rg, 1700, 0.12)))
@ability("nell.snare", loud=-20)
def _(rg): return mix((0, 0.6, leaves(rg, 0.25)), (0.08, 0.9, wood(rg, 380, 0.03)), (0.18, 0.8, twang(rg, 660, 0.2, 4)), (0.26, 0.6, tick(rg, 2600)))
@ability("nell.through_the_hedge", loud=-18)
def _(rg): return mix((0, 1, leaves(rg, 0.55)), (0.04, 0.8, feet(rg, 0.4)), (0.1, 0.5, split(rg)))
@ability("nell.wire_everywhere", loud=-13, wet=0.3, hall=1.4)
def _(rg): return mix((0, 0.8, leaves(rg, 0.6)), *[(0.08 + 0.075 * i, 0.9, mix((0, 1, twang(rg, 420 + 95 * i, 0.4, 4)), (0, 0.6, steel(rg, 2100 + 150 * i, 0.1)))) for i in range(5)], (0.1, 0.9, thud(rg, 78, 0.3, 0.5)))

# ---------------------------------------------------------------- Pell, the Jester: bells, a drum, a box that opens

@ability("pell.juggling_pin")
def _(rg): return mix((0, 0.8, slash(rg, 800, 0.2)), (0.02, 0.6, jingle(rg, 3)), (0.1, 0.9, wood(rg, 520, 0.07)))
@ability("pell.change_places", loud=-16, wet=0.3, hall=1.3)
def _(rg): return mix((0, 0.9, sweep(rg, 0.22, 500, 3000, 0.4, curve(0.22, (0, 0), (0.2, 1), (0.22, 0)))), (0.2, 0.9, sweep(rg, 0.26, 3000, 450, 0.4, curve(0.26, (0, 1), (0.26, 0)))), (0.2, 0.9, jingle(rg, 6)), (0.2, 0.7, thud(rg, 130, 0.12, 0.4)))
@ability("pell.jack_in_the_box", loud=-17)
def _(rg): return mix((0, 0.8, wood(rg, 260, 0.06)), (0.08, 0.8, ratchet(rg, 9, 0.095)), *[(0.1 + 0.19 * i, 0.55, plucked(rg, n, gap=0.05, seconds=0.35)) for i, n in enumerate((D5, A4, D5, G4, A4))], (1.1, 1.3, twang(rg, 190, 0.5, 3)), (1.1, 1, thud(rg, 105, 0.22, 0.7)), (1.12, 0.7, jingle(rg, 7)))
@ability("pell.everybody_change", loud=-11, wet=0.4, hall=1.9)
def _(rg): return mix((0, 1, drum(rg, 70, 0.7)), *[(0.06 + 0.1 * i, 0.8, sweep(rg, 0.2, 600 + 300 * (i % 2), 2600, 0.4, curve(0.2, (0, 0), (0.1, 1), (0.2, 0)))) for i in range(4)], (0.12, 1, jingle(rg, 14)), (0.46, 1, drum(rg, 58, 0.9)), (0.46, 0.8, plucked(rg, D5, A4, G4, D4, gap=0.07, seconds=0.9)))

# ---------------------------------------------------------------- Osmund, the Drover: a lash, cowbells, hooves

@ability("osmund.crack", loud=-14)
def _(rg): return crack(rg)
@ability("osmund.goad", loud=-17)
def _(rg): return mix((0, 0.7, pan(rg, 620, 0.25)), (0.11, 0.8, pan(rg, 560, 0.25)), (0.2, 0.7, breath(rg, 0.35)), (0.24, 0.6, feet(rg, 0.35)))
@ability("osmund.head_them_off", loud=-18)
def _(rg): return mix((0, 1, feet(rg, 0.5)), (0.02, 0.6, cloth(rg, 0.35)), (0.1, 0.5, pan(rg, 600, 0.2)))
@ability("osmund.stampede", loud=-10, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.7, crack(rg)), (0.2, 1.2, noise(rg, 1.6, 40, 200) * curve(1.6, (0, 0), (0.5, 1), (1.6, 0))), *[(0.2 + 0.055 * i + rg.uniform(0, 0.03), rg.uniform(0.5, 1.1), thud(rg, rg.uniform(60, 105), 0.14, 0.7)) for i in range(24)], *[(0.3 + 0.27 * i, 0.5, pan(rg, rg.uniform(480, 680), 0.25)) for i in range(4)], (0.35, 0.7, sung(rg, 98, 0.9, 0.12, 0.5, lambda g: _throat(g), 3, 0.03, 0.2)))

# ---------------------------------------------------------------- Mabel, the Chandler: wax, a wick that catches, a cone of brass

@ability("mabel.hot_wax")
def _(rg): return mix((0, 0.9, splash(rg, 0.3)), (0.05, 1, hiss(rg, 0.5)), (0.04, 0.8, thud(rg, 110, 0.15, 0.3)), (0.1, 0.5, embers(rg, 0.4, 60)))
@ability("mabel.taper", loud=-18, wet=0.3, hall=1.4)
def _(rg): return mix((0, 0.6, scrape(rg, 0.08, 2400)), (0.06, 1, flame(rg, 0.5, 1100)), (0.12, 0.8, hum(rg, D5, 1.1, 0.25, 0.7, 3)), (0.2, 0.4, bell(rg, A5, 1.0, 0.05)))
@ability("mabel.snuffer")
def _(rg): return mix((0, 0.8, slash(rg, 900, 0.18)), (0.1, 1, pan(rg, 900, 0.25)), (0.13, 1, breath(rg, 0.4, False)), (0.14, 0.7, hiss(rg, 0.35)))
@ability("mabel.every_candle", loud=-13, wet=0.45, hall=2.2)
def _(rg): return mix(*[(0.02 + 0.075 * i, 0.7, flame(rg, 0.35, 900 + 110 * i)) for i in range(6)], (0.15, 1, chord(rg, lambda r, f, s: hum(r, f, s, 0.35, 1.0, 5), (D4, A4, D5), 0.12, 1.9)), *[(0.2 + 0.12 * i, 0.5, bell(rg, f, 1.6, 0.05)) for i, f in enumerate((D5, A5))])

# ---------------------------------------------------------------- Ursel, the Cook: a pan, a fire, fat that spits, salt

@ability("ursel.flare_up")
def _(rg): return mix((0, 0.5, pan(rg, 620, 0.15)), (0.03, 1.2, flame(rg, 0.55, 700, curve(0.55, (0, 0), (0.05, 1), (0.2, 0.7), (0.55, 0)))), (0.05, 0.6, slash(rg, 420, 0.3)), (0.12, 0.4, embers(rg, 0.5, 70)))
@ability("ursel.spilt_dripping")
def _(rg): return mix((0, 0.5, cask(rg, 170)), (0.06, 0.9, splash(rg, 0.35)), (0.14, 0.9, bubbles(rg, 0.6, 220)), (0.1, 0.5, thud(rg, 95, 0.2, 0.2)))
@ability("ursel.packed_in_salt", loud=-18)
def _(rg): return mix((0, 0.6, wood(rg, 420, 0.04)), (0.03, 1.1, grains(rg, 0.5, 260, tick(rg, 5200, 0.004), curve(0.5, (0, 0), (0.08, 1), (0.5, 0)))), (0.12, 0.6, glass(rg, 1900, 0.5)), (0.1, 0.5, hum(rg, A4, 0.7, 0.1, 0.5, 3)))
@ability("ursel.fat_in_the_fire", loud=-15)
def _(rg): return mix((0, 0.8, splash(rg, 0.25)), (0.12, 1.4, flame(rg, 0.9, 480, curve(0.9, (0, 0), (0.06, 1), (0.3, 0.6), (0.9, 0)))), (0.12, 0.8, thud(rg, 70, 0.35, 0.4)), (0.15, 0.8, hiss(rg, 0.8)), (0.2, 0.5, embers(rg, 0.8, 90)))
@ability("ursel.spitting_pan", loud=-16)
def _(rg): return mix((0, 1, pan(rg, 480, 0.5)), (0, 0.8, thud(rg, 88, 0.25, 0.4)), (0.03, 1, hiss(rg, 0.4)), (0.04, 0.9, grains(rg, 0.45, 120, tick(rg, 2900, 0.008), curve(0.45, (0, 1), (0.45, 0)))))
@ability("ursel.broth", loud=-18, wet=0.25, hall=1.3)
def _(rg): return mix((0, 0.6, pan(rg, 760, 0.3)), (0.05, 1, bubbles(rg, 0.9, 260)), (0.1, 0.9, chord(rg, lambda r, f, s: hum(r, f, s, 0.3, 0.8, 4), (D4, A4), 0.1, 1.3)), (0.2, 0.4, breath(rg, 0.7)))
@ability("ursel.everything_on_the_stove", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, slash(rg, 300, 0.4)), (0.35, 1.2, thud(rg, 52, 0.7, 0.6)), (0.35, 0.9, pan(rg, 380, 0.9)), *[(0.38 + 0.09 * i, 1, flame(rg, 0.6, 500 + 130 * i, curve(0.6, (0, 0), (0.04, 1), (0.6, 0)))) for i in range(5)], (0.5, 0.6, embers(rg, 1.0, 80)), *[(0.4 + 0.12 * i, 0.4, bell(rg, f, 1.2, 0.1)) for i, f in enumerate((D4, A4, D5))])
@sound("cast.ursel", 2, -22)
def _(rg): return mix((0, 0.7, pan(rg, rg.uniform(680, 780), 0.12)), (0.03, 0.5, cloth(rg, 0.2)))

@ability("odo.crosscut", loud=-15)
def _(rg): return mix((0, 0.5, wood(rg, 210, 0.05)), (0.08, 1.3, sawn(rg, 0.42, 58)), (0.2, 0.5, thud(rg, 85, 0.22, 0.5)), (0.36, 0.4, grains(rg, 0.35, 70, tick(rg, 1800, 0.006), curve(0.35, (0, 1), (0.35, 0)))))
@ability("odo.wedge", loud=-16)
def _(rg): return mix((0, 0.5, slash(rg, 480, 0.2)), (0.19, 1.1, wood(rg, 300, 0.06)), (0.19, 0.7, steel(rg, 1150, 0.2)), (0.2, 1, thud(rg, 74, 0.35, 0.8)), (0.24, 0.8, crackle(rg, 0.3)))
@ability("odo.change_ends", loud=-18)
def _(rg): return mix((0, 0.8, slash(rg, 700, 0.22)), (0.07, 0.7, slash(rg, 1100, 0.2)), (0.04, 0.7, cloth(rg, 0.25)), (0.16, 0.7, thud(rg, 92, 0.2, 0.5)), (0.24, 0.5, thud(rg, 130, 0.16, 0.4)), (0.18, 0.35, rung(rg, 620, 0.6, STEEL, 0.25)))
@ability("odo.timber", loud=-11, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.9, sawn(rg, 0.4, 52)), (0.3, 1.1, crackle(rg, 0.5)), (0.34, 0.8, wood(rg, 140, 0.16)), (0.42, 0.8, slash(rg, 240, 0.45)), (0.62, 1.7, thud(rg, 44, 1.0, 1.0)), (0.62, 0.9, wood(rg, 95, 0.2)), (0.66, 0.6, grains(rg, 0.9, 60, tick(rg, 1100, 0.01), curve(0.9, (0, 1), (0.9, 0)))))
@sound("cast.odo", 2, -22)
def _(rg): return mix((0, 0.8, wood(rg, rg.uniform(180, 230), 0.05)), (0.03, 0.5, rung(rg, rg.uniform(560, 640), 0.4, STEEL, 0.14)), (0, 0.5, cloth(rg, 0.2)))

# ---------------------------------------------------------------- Sidony, the Court Painter: canvas, a brush, wet paint, a frame

@ability("sidony.self_portrait", loud=-17, wet=0.3, hall=1.4)
def _(rg): return mix((0, 0.7, cloth(rg, 0.25)), (0.05, 0.6, scrape(rg, 0.22, 1900)), (0.16, 0.7, wood(rg, 380, 0.06)), (0.18, 0.7, chord(rg, lambda r, f, s: hum(r, f, s, 0.2, 0.7, 3), (A4, D5), 0.1, 1.0)), (0.2, 0.7, thud(rg, 125, 0.16, 0.4)))
@ability("sidony.spatter", loud=-17)
def _(rg): return mix((0, 0.8, slash(rg, 900, 0.2)), (0.05, 1.1, splash(rg, 0.32)), (0.1, 0.8, grains(rg, 0.35, 90, tick(rg, 1500, 0.01), curve(0.35, (0, 1), (0.35, 0)))))
@ability("sidony.the_other_one", loud=-20, wet=0.35, hall=1.4)
def _(rg): return mix((0, 0.8, breath(rg, 0.18, True)), (0.14, 0.6, bell(rg, D5, 0.9, 0.05)), (0.2, 0.5, bell(rg, A5, 0.9, 0.05)), (0.12, 0.6, cloth(rg, 0.15)))
@ability("sidony.full_gallery", loud=-12, wet=0.4, hall=2.0)
def _(rg): return mix(*[(0.05 * i, 0.8, wood(rg, 300 + 45 * i, 0.07)) for i in range(4)], (0.1, 1.2, splash(rg, 0.6)), (0.1, 1.1, thud(rg, 62, 0.5, 0.5)), (0.08, 0.7, slash(rg, 380, 0.4)), (0.2, 0.9, chord(rg, lambda r, f, s: hum(r, f, s, 0.3, 1.0, 5), (D4, A4, D5), 0.12, 1.7)), (0.25, 0.5, cloth(rg, 0.35)))
@sound("cast.sidony", 2, -23)
def _(rg): return mix((0, 0.8, cloth(rg, 0.18)), (0.03, 0.6, wood(rg, rg.uniform(620, 720), 0.03)))

# ---------------------------------------------------------------- Ingram, the Night Watchman: a staff, an iron fork, the rattle and the hour bell

@ability("ingram.long_staff")
def _(rg): return mix((0, 0.8, slash(rg, 380, 0.26)), (0.13, 1.1, wood(rg, 190, 0.09)), (0.13, 0.9, thud(rg, 84, 0.25, 0.5)))
@ability("ingram.man_catcher")
def _(rg): return mix((0, 0.8, slash(rg, 620, 0.22)), (0.06, 0.7, scrape(rg, 0.2, 700)), (0.2, 1, clunk(rg, 210)), (0.21, 0.7, steel(rg, 1250, 0.3)), (0.24, 0.4, links(rg, 3, 0.05)))
@ability("ingram.stand_fast", loud=-17)
def _(rg): return mix((0, 0.9, thud(rg, 78, 0.25, 0.7)), (0.13, 1.1, thud(rg, 66, 0.35, 0.7)), (0.13, 0.7, wood(rg, 150, 0.08)), (0.16, 0.6, bell(rg, A3, 1.0, 0.3)))
@ability("ingram.nobody_passes", loud=-12, wet=0.4, hall=1.9)
def _(rg): return mix((0, 0.9, ratchet(rg, 14, 0.036)), (0.3, 1.3, thud(rg, 50, 0.8, 0.8)), (0.3, 0.9, clunk(rg, 120)), (0.32, 1, bell(rg, D3, 2.6, 0.4)), (0.6, 0.8, bell(rg, D3, 2.2, 0.4)), (0.34, 0.5, keys(rg, 5)))
@sound("cast.ingram", 2, -22)
def _(rg): return ratchet(rg, 6, 0.03)

# ---------------------------------------------------------------- Tibb, the Letter Carrier: leather, paper, quick feet, a post horn

@ability("tibb.satchel")
def _(rg): return mix((0, 0.9, slash(rg, 560, 0.24)), (0.08, 0.7, cloth(rg, 0.2)), (0.12, 1, thud(rg, 120, 0.18, 0.4)), (0.15, 0.6, paper(rg, 0.3)))
@ability("tibb.bad_news")
def _(rg): return mix((0, 1, paper(rg, 0.18)), (0.02, 0.8, slash(rg, 1500, 0.2)), (0.12, 0.7, seal(rg)))
@ability("tibb.short_cut", loud=-18)
def _(rg): return mix((0, 0.9, leaves(rg, 0.35)), (0.02, 1, feet(rg, 0.4)), (0.05, 0.5, slash(rg, 1100, 0.2)))
@ability("tibb.the_last_post", loud=-12, wet=0.4, hall=1.9)
def _(rg): return mix((0, 1, pipe(rg, D4, 0.16, 0.02)), (0.14, 1, pipe(rg, A4, 0.16, 0.02)), (0.28, 1.1, pipe(rg, D5, 0.7, 0.03)), (0.2, 0.9, slash(rg, 480, 0.35)), (0.24, 1, feet(rg, 0.6)), (0.3, 0.9, thud(rg, 72, 0.4, 0.5)), (0.3, 0.7, paper(rg, 0.6)))
@sound("cast.tibb", 2, -23)
def _(rg): return mix((0, 0.8, paper(rg, 0.16)), (0.03, 0.5, cloth(rg, 0.16)))

# ---------------------------------------------------------------- Gerta, the Founder: metal that runs, and each kind's own ring as it sets

@ability("gerta.copper")
def _(rg): return mix((0, 0.9, flame(rg, 0.4, 650, curve(0.4, (0, 0), (0.05, 1), (0.4, 0)))), (0.05, 0.8, splash(rg, 0.25)), (0.12, 0.8, steel(rg, 760, 0.4)), (0.14, 0.6, hiss(rg, 0.4)))
@ability("gerta.tin")
def _(rg): return mix((0, 0.6, splash(rg, 0.18)), *[(0.1 + 0.07 * i, 0.7, rung(rg, 2300 + 260 * i, 0.3, STEEL, 0.08)) for i in range(4)], (0.36, 0.8, crackle(rg, 0.2)), (0.4, 0.6, thud(rg, 130, 0.14, 0.3)))
@ability("gerta.lead")
def _(rg): return mix((0, 0.6, slash(rg, 300, 0.22)), (0.1, 1.3, thud(rg, 60, 0.4, 0.4)), (0.1, 0.9, rung(rg, 260, 0.2, (1, 1.6), 0.04)), (0.13, 0.4, scrape(rg, 0.25, 220)))
@ability("gerta.bronze", loud=-14, wet=0.35, hall=1.7)
def _(rg): return mix((0, 0.7, splash(rg, 0.2)), (0.05, 0.6, flame(rg, 0.3, 500)), (0.3, 1.2, bell(rg, D4, 2.0, 0.2)), (0.3, 0.8, bell(rg, D3, 1.8, 0.3)), (0.3, 0.8, thud(rg, 80, 0.25, 0.5)))
@ability("gerta.pot_metal")
def _(rg): return mix((0, 1, shards(rg, 0.35)), (0.02, 0.7, crackle(rg, 0.2)), *[(0.05 + 0.03 * i, 0.6, steel(rg, 1300 + 420 * i, 0.12)) for i in range(5)], (0, 0.7, thud(rg, 95, 0.2, 0.5)))
@ability("gerta.pewter", loud=-18, wet=0.25, hall=1.2)
def _(rg): return mix((0, 0.8, pan(rg, 520, 0.4)), (0.04, 0.5, splash(rg, 0.2)), (0.1, 0.8, hum(rg, A3, 1.0, 0.15, 0.6, 3)))
@ability("gerta.break_the_mould", loud=-11, wet=0.35, hall=1.8)
def _(rg): return mix((0, 0.8, anvil(rg, 1300, 0.4)), (0.67, 1, shards(rg, 0.6)), (0.7, 1.5, thud(rg, 46, 0.9, 0.8)), (0.72, 1.3, flame(rg, 1.3, 420, curve(1.3, (0, 0), (0.06, 1), (0.4, 0.6), (1.3, 0)))), (0.78, 0.8, splash(rg, 0.7)), (0.92, 0.7, hiss(rg, 0.9)))
@sound("cast.gerta", 2, -22)
def _(rg): return mix((0, 0.7, clunk(rg, rg.uniform(240, 280))), (0.03, 0.6, bubbles(rg, 0.25, 180)))

# ---------------------------------------------------------------- Alard, the Fisherman: a line, a net, and the sea that is not there

@ability("alard.cast_net")
def _(rg): return mix((0, 0.8, cloth(rg, 0.35)), (0.02, 0.7, slash(rg, 420, 0.35)), (0.44, 1, splash(rg, 0.3)), *[(0.45 + 0.03 * i, 0.6, thud(rg, 150 - 8 * i, 0.1, 0.3)) for i in range(4)])
@ability("alard.turn_of_the_tide", loud=-18, wet=0.35, hall=1.6)
def _(rg): return mix((0, 1, wave(rg, 0.8)), (0.1, 0.6, hum(rg, D4, 0.9, 0.3, 0.5, 3)))
@ability("alard.wade", loud=-18)
def _(rg): return mix((0, 1, splash(rg, 0.3)), (0.13, 0.9, splash(rg, 0.3)), (0.02, 0.6, bubbles(rg, 0.4, 340)), (0.05, 0.4, cloth(rg, 0.25)))
@ability("alard.spring_tide", loud=-10, wet=0.4, hall=2.0)
def _(rg): return mix((0, 1.2, wave(rg, 1.8)), (0.35, 1.2, thud(rg, 44, 0.9, 0.6)), (0.4, 1, splash(rg, 0.9)), (0.1, 0.6, cry(rg, 0.5)), (0.3, 0.6, chord(rg, lambda r, f, s: hum(r, f, s, 0.4, 1.0, 5), (D3, A3), 0.1, 1.8)))
@sound("cast.alard", 2, -23)
def _(rg): return mix((0, 0.8, ratchet(rg, 5, 0.026)), (0.02, 0.4, cloth(rg, 0.18)))

# ---------------------------------------------------------------- Barnaby, the Ferryman: a boat's boards, a pole, and water under them

@ability("barnaby.bow_wave")
def _(rg): return mix((0, 0.8, slash(rg, 340, 0.26)), (0.05, 1, wave(rg, 0.5)), (0.1, 0.9, splash(rg, 0.4)))
@ability("barnaby.ferry_over", loud=-17)
def _(rg): return mix((0, 0.9, creak(rg)), (0.06, 0.8, wave(rg, 0.6)), (0.1, 0.7, wood(rg, 160, 0.09)), (0.32, 0.6, thud(rg, 90, 0.2, 0.4)))
@ability("barnaby.oilskin", loud=-19)
def _(rg): return mix((0, 1, cloth(rg, 0.35)), (0.1, 0.8, grains(rg, 0.4, 70, tick(rg, 1900, 0.006), curve(0.4, (0, 1), (0.4, 0.2)))), (0.08, 0.5, hum(rg, A3, 0.7, 0.1, 0.5, 3)))
@ability("barnaby.everyone_aboard", loud=-11, wet=0.35, hall=1.8)
def _(rg): return mix((0, 1, bell(rg, A3, 1.4, 0.2)), (0.2, 0.9, bell(rg, A3, 1.4, 0.2)), (0.1, 0.9, creak(rg)), (0.32, 1.2, wave(rg, 1.4)), (0.36, 1, thud(rg, 54, 0.6, 0.6)), (0.42, 0.8, splash(rg, 0.8)), (0.6, 0.7, creak(rg)))
@sound("cast.barnaby", 2, -23)
def _(rg): return mix((0, 0.8, creak(rg)[:9000]), (0.04, 0.5, bubbles(rg, 0.2, 300)))

# ---------------------------------------------------------------- Florian, the Dancing Master: a musical clock, a cane on boards, wheels

def musical(rg, *notes, gap=0.11, seconds=0.9):
    """The comb of a musical clock, a tooth at a time."""
    return mix(*[(i * gap, 0.9, rung(rg, f, seconds, (1, 2.0, 5.4), 0.22, 0.3)) for i, f in enumerate(notes)], *[(i * gap, 0.25, tick(rg, 3000, 0.006)) for i in range(len(notes))])


@ability("florian.glissade", loud=-17)
def _(rg): return mix((0, 0.9, slash(rg, 1300, 0.22)), (0, 0.6, scrape(rg, 0.24, 900)), (0.04, 0.6, musical(rg, A4, D5, gap=0.07, seconds=0.5)))
@ability("florian.pirouette", loud=-17)
def _(rg): return mix((0, 0.7, slash(rg, 700, 0.3)), (0.08, 0.7, slash(rg, 1100, 0.3)), (0, 0.8, ratchet(rg, 7, 0.03)), (0.1, 0.5, cloth(rg, 0.3)))
@ability("florian.deep_bow", loud=-19, wet=0.3, hall=1.4)
def _(rg): return mix((0, 0.9, cloth(rg, 0.35)), (0.02, 0.6, creak(rg)), (0.12, 0.8, musical(rg, D5, A4, D4, gap=0.12, seconds=0.8)))
@ability("florian.the_last_waltz", loud=-12, wet=0.4, hall=2.0)
def _(rg): return mix((0, 1.2, wood(rg, 300, 0.09)), (0.13, 1.2, wood(rg, 300, 0.09)), (0.26, 1.3, thud(rg, 70, 0.4, 0.5)), (0.26, 0.9, ratchet(rg, 9, 0.028)),
                      *[(0.3 + 0.3 * bar, 1, musical(rg, low, high, high, gap=0.1, seconds=0.8)) for bar, (low, high) in enumerate(((D4, A4), (A3, D5), (D4, D5)))], (0.3, 0.5, hum(rg, D3, 1.6, 0.2, 0.9, 4)))
@ability("florian.in_step", loud=-23)
def _(rg): return mix((0, 1, musical(rg, D5, seconds=0.5)), (0, 0.6, wood(rg, 620, 0.04)))
@ability("florian.flourish", loud=-15, wet=0.3, hall=1.4)
def _(rg): return mix((0, 1, musical(rg, D4, A4, D5, gap=0.05)), (0.02, 0.9, slash(rg, 600, 0.3)), (0.1, 0.9, thud(rg, 90, 0.25, 0.4)))
@sound("cast.florian", 2, -24)
def _(rg): return mix((0, 0.8, ratchet(rg, 4, 0.03)), (0.05, 0.4, tick(rg, 1500, 0.01)))

# ---------------------------------------------------------------- the Duke of Nowhere: three throats, buttons, velvet, somebody's teeth

def yap(rg, f=520, seconds=0.13):
    """A goblin's word, the wrong half of it: they never do sing."""
    return sung(rg, f * rg.uniform(0.94, 1.06), seconds, 0.015, 0.06, lambda x: 0.12 + np.exp(-((x - 620) / 220) ** 2) + 0.8 * np.exp(-((x - 1900) / 420) ** 2), 1, 0.02, 0.15)


def three(rg, gap=0.05, seconds=0.13):
    return mix(*[(i * gap + rg.uniform(0, 0.02), 0.8, yap(rg, f, seconds)) for i, f in enumerate((560, 390, 680))])


@ability("duke.ankle_biters")
def _(rg): return mix(*[(0.02 + 0.045 * i, 0.9, slash(rg, 900 + 260 * i, 0.14)) for i in range(3)], *[(0.06 + 0.05 * i, 0.9, clunk(rg, 300 + 60 * i)) for i in range(3)], (0, 0.5, three(rg)))
@ability("duke.between_your_legs", loud=-17)
def _(rg): return mix((0, 1, feet(rg, 0.4)), (0.02, 0.7, cloth(rg, 0.25)), (0.1, 0.5, yap(rg, 700, 0.16)), (0.2, 0.8, thud(rg, 130, 0.14, 0.4)))
@ability("duke.loose_buttons", loud=-18)
def _(rg): return mix((0, 0.8, cloth(rg, 0.14)), *[(0.03 + 0.045 * i + rg.uniform(0, 0.02), rg.uniform(0.5, 1), rung(rg, rg.uniform(1500, 2600), 0.14, (1, 1.7, 2.9), 0.035, 0.5)) for i in range(11)])
@ability("duke.the_whole_duke", loud=-12, wet=0.35, hall=1.7)
def _(rg): return mix((0, 0.9, three(rg, 0.09, 0.18)), (0.08, 1, cloth(rg, 0.45)), *[(0.12 + 0.09 * i, 0.9, thud(rg, 130 - 22 * i, 0.2, 0.4)) for i in range(3)], (0.42, 1.4, thud(rg, 54, 0.7, 0.7)), (0.42, 0.8, cloth(rg, 0.4)), (0.46, 0.8, chord(rg, lambda r, f, s: gurdy(r, f, s, 0.08, 0.6), (D3, A3, D4), 0.0, 0.9)))
@sound("cast.duke", 2, -24)
def _(rg): return mix((0, 0.7, yap(rg, rg.uniform(420, 620), 0.1)), (0.03, 0.4, cloth(rg, 0.12)))

# ---------------------------------------------------------------- Mags, the Bird-catcher: lime, a rattle, wings, and a bird that repeats

@ability("mags.lime_twig")
def _(rg): return mix((0, 0.9, slash(rg, 1500, 0.2)), (0.06, 0.8, splash(rg, 0.16)), (0.08, 0.6, wings(rg, 2, 0.06)), (0.02, 0.4, wood(rg, 700, 0.03)))
@ability("mags.rattle")
def _(rg): return mix((0, 1, ratchet(rg, 11, 0.026)), (0.02, 0.9, ratchet(rg, 9, 0.031)), (0.12, 0.6, wings(rg, 3, 0.08)))
@ability("mags.off_you_go", loud=-19)
def _(rg): return mix((0, 1, wings(rg, 5, 0.085)), *[(0.08 + 0.055 * i, 0.6, scrape(rg, 0.035, 2300 - 120 * (i % 2))) for i in range(6)])
@ability("mags.every_cage_open", loud=-12, wet=0.35, hall=1.8)
def _(rg): return mix(*[(0.03 * i, 0.7, wood(rg, rg.uniform(480, 900), 0.04)) for i in range(9)], (0.24, 0.7, creak(rg)), *[(0.34 + 0.05 * i, 0.9, wings(rg, 6, rg.uniform(0.07, 0.11))) for i in range(6)], (0.36, 0.9, slash(rg, 380, 0.7)), *[(0.42 + 0.12 * i, 0.4, scrape(rg, 0.05, rg.uniform(1800, 3000))) for i in range(6)], (0.38, 0.9, thud(rg, 66, 0.5, 0.5)))
@sound("cast.mags", 2, -24)
def _(rg): return mix((0, 0.8, wood(rg, rg.uniform(560, 700), 0.03)), (0.03, 0.6, wings(rg, 1, 0.08)))

# ---------------------------------------------------------------- Fitch, the Firework-maker: fuses, paper, and what is in it

def rocket(rg, seconds=0.5):
    """It goes: a rush that climbs and thins out."""
    return mix((0, 0.9, sweep(rg, seconds, 900, 3600, 0.6, curve(seconds, (0, 0), (0.03, 1), (seconds, 0)))), (0, 0.5, embers(rg, seconds, 90)))


def burst(rg, f=90):
    return mix((0, 1, crack(rg)), (0, 1, thud(rg, f, 0.35, 0.6)), (0.05, 0.6, embers(rg, 0.6, 110)))


@ability("fitch.squib")
def _(rg): return mix((0, 1, rocket(rg, 0.35)), (0.05, 0.6, crackle(rg, 0.3)), *[(0.06 + 0.06 * i, 0.5, tick(rg, 900 + 200 * i, 0.012)) for i in range(4)])
@ability("fitch.fresh_fuses", loud=-19)
def _(rg): return mix((0, 0.8, paper(rg, 0.2)), (0.1, 0.6, shears(rg)), (0.22, 0.8, hiss(rg, 0.4)), (0.24, 0.5, embers(rg, 0.4, 70)))
@ability("fitch.jumping_jack")
def _(rg): return mix((0, 0.6, hiss(rg, 0.4)), (0, 0.5, slash(rg, 700, 0.25)), (0.4, 1, burst(rg, 100)), *[(0.44 + 0.05 * i, 0.6, crack(rg)) for i in range(3)])
@ability("fitch.grand_finale", loud=-11, wet=0.35, hall=1.9)
def _(rg): return mix((0, 0.8, hiss(rg, 0.3)), (0.18, 1, rocket(rg, 0.6)), (0.26, 0.9, rocket(rg, 0.5)), (0.34, 0.9, rocket(rg, 0.55)), *[(0.6 + 0.13 * i, 1 - 0.1 * i, burst(rg, 62 + 14 * i)) for i in range(4)], (0.7, 0.6, embers(rg, 1.2, 120)))
@ability("fitch.starburst", loud=-18)
def _(rg): return mix((0, 1, burst(rg, 120)), (0.04, 0.6, crackle(rg, 0.3)))
@sound("cast.fitch", 2, -24)
def _(rg): return mix((0, 0.9, hiss(rg, 0.2)), (0, 0.5, tick(rg, 2400, 0.01)))

# ---------------------------------------------------------------- Capel, the Scapegoat: a bell, hooves, paper, dry thorns

@ability("capel.butt")
def _(rg): return mix((0, 0.8, feet(rg, 0.25)), (0.02, 0.6, slash(rg, 380, 0.24)), (0.13, 1.2, wood(rg, 190, 0.1)), (0.13, 1, thud(rg, 80, 0.3, 0.5)), (0.15, 0.7, rung(rg, 640, 0.5, BELL, 0.14)))
@ability("capel.lay_it_on_me", loud=-19, wet=0.3, hall=1.3)
def _(rg): return mix((0, 0.8, paper(rg, 0.3)), (0.08, 0.9, rung(rg, 590, 0.9, BELL, 0.25)), (0.1, 0.7, hum(rg, A3, 0.8, 0.12, 0.5, 3)), (0.16, 0.6, thud(rg, 100, 0.2, 0.3)))
@ability("capel.thorn_patch")
def _(rg): return mix((0, 0.9, thud(rg, 85, 0.25, 0.5)), (0.03, 1, leaves(rg, 0.6, 220)), (0.06, 0.8, crackle(rg, 0.4)), (0.05, 0.5, creak(rg)))
@ability("capel.into_the_wilderness", loud=-12, wet=0.4, hall=2.0)
def _(rg): return mix((0, 0.9, paper(rg, 0.6)), (0.05, 1, bell(rg, D4, 2.0, 0.35)), (0.35, 0.9, bell(rg, A3, 1.8, 0.35)), (0.1, 0.8, slash(rg, 260, 0.8)), (0.2, 1, thud(rg, 56, 0.7, 0.5)), (0.25, 0.7, chord(rg, lambda r, f, s: hum(r, f, s, 0.3, 0.9, 5), (D3, A3, D4), 0.08, 1.6)))
@sound("cast.capel", 2, -24)
def _(rg): return mix((0, 0.8, rung(rg, rg.uniform(610, 660), 0.4, BELL, 0.12)), (0.02, 0.4, paper(rg, 0.12)))

# ---------------------------------------------------------------- what comes of itself: a third blow, an arrow's head, a skin put on

@ability("wat.third_blow", loud=-15)
def _(rg): return mix((0, 1, thud(rg, 70, 0.3, 0.7)), (0.01, 0.8, stone(rg, 260, 0.2)), (0.05, 0.6, scrape(rg, 0.25, 420)))
@ability("piers.bodkin", loud=-21)
def _(rg): return mix((0, 0.8, tick(rg, 3200)), (0.03, 0.7, steel(rg, 2400, 0.12)))
@ability("piers.broadhead", loud=-20)
def _(rg): return mix((0, 0.8, tick(rg, 2200)), (0.02, 0.8, slash(rg, 1300, 0.12)))
@ability("piers.blunt", loud=-20)
def _(rg): return mix((0, 0.8, tick(rg, 1500)), (0.02, 1, wood(rg, 240, 0.08)))
@ability("wilmot.grave", loud=-22)
def _(rg): return mix((0, 1, spadeful(rg)))
@ability("wilmot.fallen_in", loud=-15)
def _(rg): return mix((0, 0.9, earth(rg, 70)), (0.03, 1, thud(rg, 62, 0.3, 0.6)), (0.12, 0.6, spadeful(rg)))
@ability("fulk.talons", loud=-22)
def _(rg): return mix((0, 0.7, wings(rg, 1)), (0.04, 0.9, slash(rg, 1900, 0.1)))
@ability("beatrice.bread", loud=-20)
def _(rg): return mix((0, 0.9, crackle(rg, 0.2)), (0.08, 0.6, hum(rg, G4, 0.7, 0.2, 0.7, 3)))
@ability("hedda.homespun", loud=-20)
def _(rg): return mix((0, 1, cloth(rg, 0.4)), (0.16, 0.5, cloth(rg, 0.2)))
@ability("hedda.wolfskin", loud=-18)
def _(rg): return mix((0, 0.9, cloth(rg, 0.4)), (0.1, 0.8, sung(rg, 150, 0.6, 0.15, 0.5, lambda g: _throat(g), 3, 0.03, 0.2)))
@ability("hedda.stoneskin", loud=-18)
def _(rg): return mix((0, 0.8, cloth(rg, 0.3)), (0.08, 1, stone(rg, 190, 0.3)), (0.2, 0.8, stone(rg, 150, 0.35)))
@ability("hedda.feathers", loud=-18)
def _(rg): return mix((0, 0.7, cloth(rg, 0.3)), (0.05, 1, wings(rg, 4, 0.07)), (0.1, 0.7, slash(rg, 1500, 0.25)))
@ability("hedda.boarhide", loud=-18)
def _(rg): return mix((0, 0.9, cloth(rg, 0.4)), (0.08, 0.9, sung(rg, 82, 0.45, 0.08, 0.5, lambda g: _throat(g), 3, 0.05, 0.3)), (0.12, 0.6, thud(rg, 75, 0.2, 0.4)))
@ability("nell.caught", loud=-14)
def _(rg): return mix((0, 1, twang(rg, 300, 0.35, 3)), (0.01, 1, whet(rg, 0.12)), (0.05, 0.9, thud(rg, 95, 0.2, 0.6)), (0.09, 0.5, leaves(rg, 0.3)))
