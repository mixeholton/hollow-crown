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


@sound("swing.blade", 4, -25)
def _(rg): return slash(rg, rg.uniform(700, 1000), 0.2)


@sound("swing.shot", 4, -23)
def _(rg): return arrow(rg, rg.uniform(190, 250))


@sound("swing.bulwark", 2, -18, 0.3, 1.2)
def _(rg): return mix((0, 1, clunk(rg, 130)), (0.02, 0.8, twang(rg, D2, 0.6, 3)), (0.03, 0.6, slash(rg, 500, 0.4)))


@sound("step", 5, -31, 0.05)
def _(rg): return mix((0, 0.6, thud(rg, rg.uniform(105, 135), 0.09, 0.8)), (0.01, 0.7, grains(rg, 0.09, 260, tick(rg, 2400, 0.004), curve(0.09, (0, 1), (0.09, 0)))))


# ---------------------------------------------------------------- danger to me

@sound("danger.aimed", 1, -13)
def _(rg): return mix(*[(i * 0.16, 1 - 0.15 * i, mix((0, 1, string(rg, 415.3, 0.5, 1.0, 0.1, 3)), (0, 0.8, wood(rg, 620, 0.04)))) for i in range(3)])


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
