"""What each Claimant's own attack sounds like, as the blow falls or what is thrown leaves the hand: the tool of their
trade (docs/THEME.md §4, §6). It is heard more than anything else they do, so it is short, soft, and never twice the same."""
from effects import *


def attack(name, struck, loud=-23.0):
    """One in three variants, with its swing under it: low and slow for what is heavy, high and quick for what is light."""
    return sound(f"attack.{name}", 3, loud, 0.1)(struck)


def swung(rg, f, seconds, *parts):
    """A tool on its way, and what is heard of it as it lands."""
    return mix((0, 0.55, slash(rg, f * rg.uniform(0.9, 1.1), seconds)), *[(seconds * 0.45 + at, how, x) for at, how, x in parts])


def flung(rg, f, *parts):
    """Something small thrown: the hand's part first, then the air."""
    return mix(*parts, (0.03, 0.4, slash(rg, f * rg.uniform(0.9, 1.1), 0.2)))


# ---------------------------------------------------------------- by hand

attack("brakka", lambda rg: swung(rg, 380, 0.3, (0, 1, stone(rg, rg.uniform(260, 340), 0.05)), (0, 0.8, thud(rg, 80, 0.22, 0.4))), -21)
attack("grael", lambda rg: swung(rg, 800, 0.2, (0, 0.9, nail(rg, rg.uniform(1700, 2100)))))
attack("kesh", lambda rg: mix((0, 0.8, slash(rg, rg.uniform(2100, 2700), 0.11)), (0.07, 0.8, slash(rg, rg.uniform(2500, 3100), 0.1)), (0.12, 0.6, steel(rg, 2900, 0.07))), -24)
attack("mordaunt", lambda rg: swung(rg, 330, 0.36, (0, 0.7, steel(rg, rg.uniform(620, 760), 0.28)), (0, 0.8, wood(rg, 170, 0.07))), -21.5)
attack("tobias", lambda rg: swung(rg, 520, 0.24, (0, 0.8, rung(rg, rg.uniform(280, 310), 0.45, BELL, 0.12)), (0, 0.6, thud(rg, 100, 0.15))))
attack("linnet", lambda rg: mix((0, 0.9, slash(rg, rg.uniform(3000, 3600), 0.09)), (0.04, 0.35, cloth(rg, 0.1))), -26)
attack("bram", lambda rg: swung(rg, 620, 0.26, (0, 0.8, scrape(rg, 0.16, rg.uniform(650, 800))), (0, 0.6, steel(rg, 1250, 0.1))))
attack("maud", lambda rg: mix((0, 0.7, slash(rg, rg.uniform(1500, 1900), 0.13)), (0.06, 0.6, scrape(rg, 0.1, 1500)), (0.08, 0.35, squeaks(rg, 0.12, 14))), -24)
attack("wat", lambda rg: swung(rg, 300, 0.32, (0, 1, stone(rg, rg.uniform(180, 230), 0.07)), (0.02, 0.6, scrape(rg, 0.2, 200))), -21)
attack("corvin", lambda rg: swung(rg, 1100, 0.2, (0, 0.9, noise(rg, 0.14, 1800, 5200) * curve(0.14, (0, 0), (0.02, 1), (0.14, 0))), (0, 0.5, wood(rg, 560, 0.03))))
attack("hob", lambda rg: swung(rg, 480, 0.24, (0, 0.9, thud(rg, 130, 0.16, 0.2)), (0, 0.7, shards(rg, 0.16)[:5000])))
attack("rolf", lambda rg: swung(rg, 900, 0.18, (0, 0.8, wood(rg, rg.uniform(360, 430), 0.05)), (0, 0.7, steel(rg, 1700, 0.08)), (0, 0.4, thud(rg, 120, 0.1))))
attack("osric", lambda rg: swung(rg, 600, 0.2, (0, 0.9, anvil(rg, rg.uniform(1650, 1850), 0.2)), (0.02, 0.3, embers(rg, 0.2, 60))))
attack("wilmot", lambda rg: swung(rg, 560, 0.24, (0, 0.7, steel(rg, rg.uniform(950, 1100), 0.18)), (0.02, 0.7, earth(rg, 95)[:9000])))
attack("cuthbert", lambda rg: swung(rg, 420, 0.26, (0, 1, cask(rg, rg.uniform(120, 145)))), -22)
attack("dunstan", lambda rg: swung(rg, 460, 0.26, (0, 0.8, clunk(rg, rg.uniform(200, 230))), (0.02, 0.4, links(rg, 2, 0.04))), -22)
attack("godwin", lambda rg: swung(rg, 540, 0.24, (0, 1, keys(rg, 4)), (0, 0.6, thud(rg, 95, 0.15, 0.4))))
attack("hedda", lambda rg: mix((0, 0.8, slash(rg, rg.uniform(1300, 1600), 0.12)), (0.05, 0.6, slash(rg, 1800, 0.12)), (0.06, 0.5, cloth(rg, 0.16)), (0.02, 0.35, breath(rg, 0.14, False))))
attack("hugh", lambda rg: swung(rg, 640, 0.22, (0, 1, wood(rg, rg.uniform(240, 290), 0.08)), (0, 0.35, steel(rg, 1100, 0.08))))
attack("ingram", lambda rg: swung(rg, 520, 0.25, (0, 1, wood(rg, rg.uniform(180, 215), 0.09)), (0, 0.6, thud(rg, 88, 0.18, 0.4))), -22)
attack("tibb", lambda rg: swung(rg, 1050, 0.17, (0, 0.8, thud(rg, 140, 0.12, 0.4)), (0, 0.7, paper(rg, 0.14))), -23.5)
attack("nell", lambda rg: swung(rg, 1250, 0.17, (0, 0.7, steel(rg, rg.uniform(1900, 2200), 0.07)), (0, 0.6, leaves(rg, 0.14, 120))))
attack("florian", lambda rg: swung(rg, 1250, 0.18, (0, 1, wood(rg, rg.uniform(400, 450), 0.05)), (0, 0.4, steel(rg, 2300, 0.06))), -24)
attack("duke", lambda rg: swung(rg, 980, 0.16, (0, 1, clunk(rg, rg.uniform(280, 380))), (0, 0.6, thud(rg, 140, 0.1, 0.4))), -25)

# ---------------------------------------------------------------- from afar

attack("quill", lambda rg: flung(rg, 1900, (0, 0.9, nib(rg, 0.12)), (0.05, 0.6, bubbles(rg, 0.09, 520))), -24)
attack("vesper", lambda rg: flung(rg, 1100, (0, 1, flame(rg, 0.22, rg.uniform(750, 950), curve(0.22, (0, 0), (0.03, 1), (0.22, 0)))), (0, 0.35, glass(rg, 2100, 0.06))))
attack("ilse", lambda rg: flung(rg, 1600, (0, 1, string(rg, rg.uniform(285, 305), 0.4, 1.0, 0.1, 4)), (0, 0.4, tick(rg, 2600, 0.01))))
attack("rook", lambda rg: flung(rg, 1300, (0, 1, clunk(rg, rg.uniform(210, 240))), (0.01, 0.6, twang(rg, 110, 0.3, 5))), -22)
attack("sorrel", lambda rg: flung(rg, 1200, (0, 0.8, leaves(rg, 0.2, 200)), (0.01, 0.6, grains(rg, 0.12, 90, tick(rg, 1700, 0.008)))), -24)
attack("wren", lambda rg: flung(rg, 900, (0, 1, rung(rg, rg.uniform(870, 890), 0.6, BELL, 0.16))), -24)
attack("ysolt", lambda rg: flung(rg, 2400, (0, 1, glass(rg, rg.uniform(3300, 3700), 0.22)), (0.04, 0.5, glass(rg, 4900, 0.18))), -25)
attack("gawen", lambda rg: arrow(rg, rg.uniform(120, 135), 1.2), -22.5)
attack("blaise", lambda rg: flung(rg, 700, (0, 1, cloth(rg, 0.22)), (0.02, 0.6, wood(rg, 410, 0.05))))
attack("lenore", lambda rg: flung(rg, 2700, (0, 0.9, steel(rg, rg.uniform(3300, 3800), 0.12))), -25)
attack("aldous", lambda rg: flung(rg, 900, (0, 0.8, glass(rg, rg.uniform(1500, 1700), 0.08)), (0.05, 0.7, bubbles(rg, 0.18, 420))), -24)
attack("perrin", lambda rg: flung(rg, 3000, (0, 1, glass(rg, rg.uniform(2700, 2900), 0.3)), (0, 0.3, sweep(rg, 0.2, 2000, 7000, 0.3, curve(0.2, (0, 0), (0.12, 1), (0.2, 0))))), -25)
attack("piers", lambda rg: arrow(rg, rg.uniform(225, 245)))
attack("lambert", lambda rg: flung(rg, 1500, (0, 1, tick(rg, 2300, 0.02)), (0.07, 0.8, tick(rg, 1900, 0.02)), (0.07, 0.4, steel(rg, 2600, 0.12))))
attack("edith", lambda rg: flung(rg, 2300, (0, 0.8, cloth(rg, 0.12)), (0.03, 0.6, steel(rg, rg.uniform(4200, 4700), 0.07))), -25)
attack("emeric", lambda rg: flung(rg, 2000, (0, 1, crackle(rg, 0.16)), (0, 0.4, steel(rg, 1300, 0.12))), -24)
attack("rafe", lambda rg: flung(rg, 2200, (0, 0.9, whet(rg, 0.13)), (0.08, 0.6, steel(rg, rg.uniform(2300, 2600), 0.14))))
attack("joan", lambda rg: flung(rg, 700, (0, 1, splash(rg, 0.24))), -24)
attack("isolde", lambda rg: flung(rg, 1400, (0, 1, shuttle(rg))), -24)
attack("fulk", lambda rg: mix((0, 0.8, arrow(rg, rg.uniform(175, 190))), (0.03, 0.5, wings(rg, 2, 0.08))))
attack("agnes", lambda rg: flung(rg, 1000, (0, 1, buzz(rg, 0.26, 4))), -24)
attack("cecily", lambda rg: flung(rg, 900, (0, 1, pipe(rg, rg.choice([440.0, 587.3, 659.3]), 0.24, 0.02))), -25)
attack("tamsin", lambda rg: flung(rg, 1900, (0, 0.8, tick(rg, 3000, 0.015)), (0, 0.7, pan(rg, rg.uniform(1500, 1800), 0.1))))
attack("beatrice", lambda rg: flung(rg, 600, (0, 0.5, noise(rg, 0.18, 400, 1600) * curve(0.18, (0, 0), (0.02, 1), (0.18, 0))), (0, 1.2, thud(rg, 150, 0.14, 0.2))), -24)
attack("griselda", lambda rg: flung(rg, 2800, (0, 0.8, steel(rg, rg.uniform(5000, 5600), 0.06)), (0.04, 0.7, steel(rg, 4600, 0.06)), (0, 0.3, cloth(rg, 0.1))), -26)
attack("ambrose", lambda rg: flung(rg, 1700, (0, 1, coins(rg, 1))), -24)
attack("gisela", lambda rg: flung(rg, 650, (0, 0.9, wood(rg, rg.uniform(300, 350), 0.06)), (0.03, 0.6, splash(rg, 0.16))))
attack("pell", lambda rg: flung(rg, 1500, (0, 1, jingle(rg, 2)), (0, 0.4, wood(rg, 700, 0.03))), -24)
attack("osmund", lambda rg: mix((0, 0.5, slash(rg, 1100, 0.16)), (0.1, 1, crack(rg))), -22.5)
attack("gerta", lambda rg: flung(rg, 700, (0, 0.8, clunk(rg, rg.uniform(300, 340))), (0.02, 0.8, splash(rg, 0.12)), (0.05, 0.6, hiss(rg, 0.16))), -23.5)
attack("alard", lambda rg: mix((0, 0.6, slash(rg, rg.uniform(1300, 1500), 0.2)), (0.02, 0.8, ratchet(rg, 4, 0.022)), (0.12, 0.8, tick(rg, 2700, 0.014)), (0.12, 0.6, splash(rg, 0.12))), -23.5)
attack("barnaby", lambda rg: flung(rg, 620, (0, 0.7, wood(rg, rg.uniform(250, 290), 0.06)), (0.02, 0.9, splash(rg, 0.18))), -24)
attack("ursel", lambda rg: flung(rg, 520, (0, 0.8, pan(rg, rg.uniform(560, 640), 0.14)), (0.02, 0.8, flame(rg, 0.2, 800, curve(0.2, (0, 0), (0.03, 1), (0.2, 0))))), -23)
attack("odo", lambda rg: mix((0, 0.5, slash(rg, 620, 0.2)), (0.05, 1, sawn(rg, 0.16, 70, True)), (0.06, 0.8, thud(rg, 92, 0.18, 0.5))), -23)
attack("sidony", lambda rg: flung(rg, 1300, (0, 0.7, cloth(rg, 0.12)), (0.01, 1, splash(rg, 0.14))), -25)
attack("mabel", lambda rg: flung(rg, 900, (0, 0.9, flame(rg, 0.16, 1300, curve(0.16, (0, 0), (0.02, 1), (0.16, 0)))), (0, 0.7, bubbles(rg, 0.06, 300))), -24)
attack("mags", lambda rg: flung(rg, 1700, (0, 0.8, wood(rg, rg.uniform(620, 720), 0.03)), (0.02, 0.7, splash(rg, 0.1)), (0.03, 0.4, wings(rg, 1, 0.07))), -24.5)
attack("fitch", lambda rg: mix((0, 0.8, rocket(rg, rg.uniform(0.22, 0.28))), (0, 0.6, crack(rg)), (0.02, 0.4, paper(rg, 0.08))), -23.5)
attack("capel", lambda rg: flung(rg, 900, (0, 0.7, paper(rg, 0.12)), (0.01, 0.6, rung(rg, rg.uniform(680, 740), 0.35, BELL, 0.1)), (0, 0.5, wood(rg, 300, 0.05))), -24.5)
