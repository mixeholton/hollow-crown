"""Gisela, the Alewife (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/gisela.py -- <folder for pictures and the game's file> [--film]

The cellar under the court was the last of it to be found, and she had the key. She has never let a jug go empty since, and
has found that nobody who drinks with her asks how the war ended.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

DRESS, DRESS_LIGHT, DRESS_DARK, ALE, ALE_LIGHT, FROTH, FROTH_DARK, OAK, OAK_LIGHT, OAK_DARK, LINEN, LINEN_DARK, ROSY, SKIN, HAIR, HAIR_LIGHT, HOP, HOP_DARK, CLAY, CLAY_LIGHT = '#8E6440', '#AE845C', '#5E4028', '#D8A44E', '#ECC27A', '#FBF5E4', '#DCD0B0', '#A67C4C', '#C49A64', '#6E4E30', '#EFE6D0', '#C8BA9A', '#D8806A', '#E8BEA4', '#B8602E', '#D07E44', '#8EA05A', '#64763C', '#8A5A44', '#AC7A5C'
X, Y = people.GRIP
SLING, HINGE = (.330, .060, .985), (X, Y + .016, 1.062)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('lid', HINGE, (X, HINGE[1], 1.25), 'tool'), ('cask', SLING, (SLING[0], SLING[1], .60), 'hips'), ('jug', (0, .010, 1.700), (0, .010, 2.0), 'head')]


def model():
    m = hc.Model(seed=211)
    people.legs(m, LINEN_DARK, LEATHER_DARK, thick=1.12)
    people.coat(m, DRESS, SIDE, DRESS_DARK, hem=.13, wide=.400, gap=0, folds=9, waist=.232)
    people.trunk(m, DRESS_DARK, DRESS_LIGHT, front=LINEN, wide=1.36, deep=1.38)
    for side in (1, -1):
        people.arm(m, side, LINEN, LINEN_DARK, SKIN, wide=1.26, bell=.80, bare=SKIN, top=.80)
        s = '_L' if side > 0 else '_R'
        m.tube([(.284 * side, .018, 1.095), (.300 * side, .016, 1.060), (.318 * side, .006, 1.022)], [.088, .102, .090], 9, SIDE, {'upper_arm' + s: .6, 'forearm' + s: .4})
    people.mantle(m, DRESS_DARK, reach=.375, drop=1.135, segs=20, points=.045)
    shawl(m)
    bodice(m)
    head(m)
    jug(m)
    cask(m)
    tankard(m)
    return m


def shawl(m):
    # Down her back to a point, fringed.
    drop = lambda a: -.30 * max(0, 1 - abs(a - math.pi / 2) / 1.05)
    fall = lambda i, a: (1, drop(a) if i in (2, 3) else drop(a) * .45 if i in (1, 4) else 0)
    m.upright([(1.290, .290, .205), (1.100, .335, .275, 0, .030), (.960, .330, .310, 0, .050), (.965, .315, .295, 0, .050), (1.100, .318, .258, 0, .030), (1.280, .272, .190)], 16, lambda band, a: SIDE if band < 2 else DRESS_DARK, {'chest': .6, 'spine': .4}, shape=fall, arc=(.25, math.pi - .25))
    for k in range(9):
        a = .45 + (math.pi - .9) * k / 8
        z = .965 + drop(a)
        x, y = .325 * math.cos(a), .050 + .303 * math.sin(a)
        m.tube([(x, y, z + .012), (x * 1.02, y * 1.03, z - .052)], [.013, .008], 4, ALE, {'chest': .5, 'spine': .5})


def bodice(m):
    m.upright([(.925, .238, .212), (.990, .222, .196), (1.120, .232, .202), (1.190, .236, .200)], 14, lambda band, a: DRESS_LIGHT if band % 2 else DRESS, ['hips', 'spine', 'spine', 'chest'], arc=(FRONT + .30, FRONT + 2 * math.pi - .30))
    for k in range(4):  # laced over the linen
        z = .955 + .060 * k
        for s in (-1, 1):
            m.tube([(.066 * s, -.206, z), (-.066 * s, -.206, z + .050)], .008, 4, SIDE, 'spine')
    # An apron with a towel in its string.
    m.upright([(.925, .242, .216), (.900, .262, .236), (.600, .345, .335, 0, .012), (.300, .398, .392, 0, .022), (.305, .380, .374, 0, .022)], 10, lambda band, a: LINEN if band < 2 else LINEN_DARK if band == 2 else SIDE, hc.skirt_weight, arc=(FRONT - .62, FRONT + .62))
    m.upright([(.905, .240, .214), (.910, .258, .232), (.955, .248, .222), (.960, .225, .20)], 14, LINEN_DARK, 'hips')
    m.loft([((-.150, -.215, .940), (.040, 0, 0), (0, .016, 0)), ((-.165, -.275, .820), (.052, 0, 0), (0, .014, 0)), ((-.175, -.315, .660), (.056, 0, 0), (0, .012, 0))], 6, lambda band, a: LINEN if band else SIDE, {'skirt_F': .7, 'hips': .3}, caps=(True, True))


def head(m):
    people.face(m, skin=SKIN, wide=1.10, nose=.95, mouth=None)
    m.tube([(-.046, -.140, 1.478), (-.024, -.152, 1.462), (.024, -.152, 1.462), (.046, -.140, 1.478)], [.004, .011, .011, .004], 5, '#A0403C', 'head')  # she laughs
    for s in (-1, 1):
        m.tube([(.090 * s, -.130, 1.512), (.096 * s, -.146, 1.512)], [.034, .026], 7, ROSY, 'head')
        # Two plaits, each as thick as a rope, with hops in them.
        m.tube([(.140 * s, -.020, 1.600), (.182 * s, -.045, 1.520), (.196 * s, -.090, 1.430), (.176 * s, -.170, 1.340), (.160 * s, -.225, 1.240), (.150 * s, -.240, 1.150), (.146 * s, -.238, 1.080)], [.040, .050, .046, .044, .040, .034, .006], 7, lambda band, a: HAIR if band % 2 else HAIR_LIGHT, {'head': .4, 'chest': .6})
        m.tube([(.155 * s, -.234, 1.180), (.148 * s, -.240, 1.145)], .043, 7, SIDE, {'head': .3, 'chest': .7})
    m.upright([(1.405, .100, .100, 0, -.030), (1.425, .114, .112, 0, -.034), (1.455, .110, .110, 0, -.028)], 10, SKIN, 'head')
    m.upright([(1.47, .132, .128, 0, .034), (1.56, .166, .166, 0, .016), (1.65, .170, .172, 0, .008), (1.705, .148, .150, 0, .008), (1.72, .01, .01, 0, .01)], 12, HAIR, 'head', arc=(FRONT + .86, FRONT + 2 * math.pi - .86))
    m.upright([(1.650, .162, .166, 0, .002), (1.705, .146, .150, 0, .006), (1.72, .01, .01, 0, .01)], 12, HAIR_LIGHT, 'head')


def jug(m):
    # Worn as another would a bonnet, and never spilt: ale to the brim, and more froth than that.
    m.upright([(1.690, .130, .130, 0, .010), (1.700, .176, .176, 0, .010), (1.735, .196, .196, 0, .010), (1.740, .198, .198, 0, .010), (1.795, .206, .206, 0, .010), (1.800, .204, .204, 0, .010), (1.850, .190, .190, 0, .010), (1.905, .170, .170, 0, .010), (1.935, .186, .186, 0, .010), (1.930, .160, .160, 0, .010)], 14,
              lambda band, a: SIDE if band in (3, ) else CLAY_LIGHT if band in (2, 4, 7) else CLAY, 'jug')
    m.loft([((0, -.165, 1.945), (.062, 0, 0), (0, 0, .030)), ((0, -.225, 1.955), (.034, 0, 0), (0, 0, .018))], 7, CLAY_LIGHT, 'jug', caps=(True, True))  # its lip
    m.tube([(0, .185, 1.900), (0, .262, 1.895), (0, .290, 1.835), (0, .262, 1.765), (0, .200, 1.745)], .020, 6, CLAY, 'jug')
    lump = lambda i, a: (1 + .06 * math.cos(5 * a + i), .012 * math.cos(3 * a + 2 * i))
    m.upright([(1.925, .172, .172, 0, .010), (1.955, .196, .196, 0, .010), (1.995, .180, .180, 0, .012), (2.030, .110, .110, .010, .016), (2.045, .01, .01, .012, .018)], 13, lambda band, a: FROTH if band != 1 else FROTH_DARK, 'jug', shape=lump, caps=(False, True))
    for x, y, z, s in ((-.085, -.070, 2.015, .062), (.090, .020, 2.025, .058), (-.010, .085, 2.030, .060), (.030, -.060, 2.050, .056)):
        m.upright([(z - s * .7, s * .5, s * .5, x, y), (z - s * .2, s, s, x, y), (z + s * .4, s * .75, s * .75, x, y), (z + s * .75, .008, .008, x, y)], 7, FROTH, 'jug', caps=(False, True))
    for a, low in ((-2.2, 1.840), (-.5, 1.800), (.9, 1.830), (2.7, 1.815)):  # and over the side of it
        c, s = math.cos(a), math.sin(a)
        m.tube([(.184 * c, .010 + .184 * s, 1.945), (.204 * c, .010 + .204 * s, 1.915), (.208 * c, .010 + .208 * s, low + .03), (.210 * c, .010 + .210 * s, low)], [.034, .032, .024, .028], 6, FROTH, 'jug', caps=(True, True))
    for k in range(5):  # hops about its foot
        a = FRONT + (k - 2) * .55 + math.pi
        m.upright([(1.680, .008, .008, .200 * math.cos(a), .010 + .200 * math.sin(a)), (1.705, .034, .034, .202 * math.cos(a), .010 + .202 * math.sin(a)), (1.740, .026, .026, .196 * math.cos(a), .010 + .196 * math.sin(a)), (1.765, .005, .005, .190 * math.cos(a), .010 + .190 * math.sin(a))], 6, HOP if k % 2 else HOP_DARK, 'jug')


def cask(m):
    # Slung at her left side, the tap ahead.
    x, y, z = .420, .060, .800
    m.loft([((x, y + d, z), (r0, 0, 0), (0, 0, r0)) for d, r0 in ((.215, .110), (.205, .128), (.075, .156), (-.075, .156), (-.205, .128), (-.215, .110))], 12, lambda band, a: OAK_LIGHT if round(a * 12 / 6.2832) % 2 else OAK, 'cask', caps=(True, True))
    for d, r0, paint in ((.165, .144, IRON), (.0, .162, SIDE), (-.165, .144, IRON)):
        w = .034 if paint == SIDE else .016
        m.loft([((x, y + d + w, z), (r0, 0, 0), (0, 0, r0)), ((x, y + d - w, z), (r0, 0, 0), (0, 0, r0))], 12, paint, 'cask')
    m.tube([(x, y - .210, z - .040), (x, y - .290, z - .040)], [.020, .016], 6, PEWTER, 'cask', caps=(True, True))
    m.tube([(x, y - .272, z - .040), (x, y - .276, z - .090)], [.014, .012], 6, PEWTER, 'cask', caps=(True, True))
    m.box((x, y - .262, z - .008), (.060, .014, .016), PEWTER, 'cask')
    m.tube([(x, y - .276, z - .094), (x, y - .277, z - .118), (x, y - .278, z - .140)], [.007, .016, .003], 6, LIGHT, 'cask')
    m.upright([(z + .150, .024, .024, x, y), (z + .185, .020, .020, x, y), (z + .188, .01, .01, x, y)], 7, OAK_DARK, 'cask')
    for d in (-.10, .10):
        m.tube([(x - .010, y + d, z + .150), (.345, y + d * .5, .955), (.250, y + d * .3, .985)], .014, 5, LEATHER, {'cask': .7, 'hips': .3})


def tankard(m):
    # As big as her head. Staves and hoops, the handle at +Y, and a lid that lifts when she throws.
    z0, z1 = .700, 1.050
    m.tube([(X, Y - .100, z0 - .012), (X, Y - .100, z0), (X, Y - .100, z0 + .030), (X, Y - .100, z1), (X, Y - .100, z1 + .006), (X, Y - .100, z1 - .050)], [.118, .134, .132, .112, .098, .094], 12, lambda band, a: OAK_DARK if band < 2 else ALE_LIGHT if band == 4 else (OAK_LIGHT if round(a * 12 / 6.2832) % 2 else OAK), 'tool', caps=(True, False))
    for z, r0, paint in ((z0 + .055, .137, PEWTER), (z0 + .165, .134, SIDE), (z1 - .050, .122, PEWTER)):
        w = .030 if paint == SIDE else .014
        m.tube([(X, Y - .100, z - w), (X, Y - .100, z + w)], [r0, r0 - .003], 12, paint, 'tool')
    m.tube([(X, Y + .012, .985), (X, Y + .050, .960), (X, Y + .034, .860), (X, Y + .034, .780), (X, Y + .010, .735)], .022, 6, OAK_DARK, 'tool')
    # The lid stands open: there is always more than goes in.
    m.tube([(X, Y + .012, 1.172), (X, Y + .028, 1.172), (X, Y + .042, 1.172)], [.108, .104, .060], 12, PEWTER, 'lid', caps=(True, True))
    m.tube([(X, Y + .040, 1.172), (X, Y + .066, 1.172)], [.020, .028], 7, SIDE, 'lid', caps=(True, True))
    m.box((X, Y + .018, 1.066), (.050, .030, .030), IRON, 'lid')
    m.upright([(z1 - .040, .092, .092, X, Y - .100), (z1 - .030, .088, .088, X, Y - .100), (z1 + .012, .090, .090, X, Y - .100), (z1 + .040, .050, .050, X, Y - .100), (z1 + .044, .01, .01, X, Y - .100)], 10, FROTH, 'tool', shape=lambda i, a: (1 + .07 * math.cos(4 * a + i), 0), caps=(False, True))


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, lid=0, cask=0, jug=(0, 0, 0), **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.75, .30, -.8), **more), {'lid': (lid, 0, 0), 'cask': (cask, 0, 0), 'jug': jug})
MERRY = {'thigh_L': (-5, -6, 0), 'shin_L': (8, 3, 0), 'thigh_R': (-3, 6, 0), 'shin_R': (6, -3, 0), 'at': (0, 0, -.012)}
FROTHY = ('jug', (.150, -.040, 2.000))
HOLD = P(mix(MERRY, {'chest': (-3, 0, -4), 'head': (2, 4, 4)}), (-.46, -.32, 1.02), (6, -8, 0), (.60, -.14, .98))
CARRY = P({'chest': (2, 0, 0)}, (-.50, -.34, 1.12), (8, -8, 0), lid=20)
UP = P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-8, 0, -26), 'head': (4, 0, 20)}), (-.56, .02, 1.30), (-24, -14, 0), (.52, -.40, 1.10), lid=70, cask=-8, jug=(-5, 0, 0))
FLING = P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (10, 0, 20), 'head': (-14, 0, -16)}), (-.20, -.66, 1.18), (96, 0, 0), (.58, .0, 1.04), lid=-30, cask=16, jug=(8, 0, 0))
LOB = lambda y, z, tip, chest, lid: P(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (2, 0, chest), 'head': (-6, 0, -chest * .8)}), (-.40, y, z), (tip, 0, 0), (.58, -.10, 1.02), lid=lid, cask=chest * .4)
DRINK = lambda tip, nod: P(mix(MERRY, {'spine': (-4, 0, 0), 'chest': (-6, 0, 0), 'head': (nod, 0, 0)}), (-.10, -.36, 1.34), (tip, 0, 180), (.56, -.10, 1.00), lid=-10, jug=(-nod * .5, 0, 0))

ALL = [
    moves.idle(HOLD, glance=12, seconds=2.6, sway={'cask': 3, 'jug': 2, 'lid': 6}),
    moves.run(CARRY, seconds=.5667, lean=.6, reach=.85, bob=.055, sway={'cask': 9, 'jug': 4, 'lid': 16}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, FLING), (.42, mix(FLING, {'lid': (60, 0, 0), 'chest': (3, 0, 4), 'cask': (-14, 0, 0)})), (.75, mix(HOLD, {'cask': (6, 0, 0), 'lid': (20, 0, 0)})), (1.0667, HOLD)),
    # Q: from below, a round for whoever stands there.
    moves.act('q', (0, HOLD), (.0667, LOB(.10, .84, -30, -18, 60)), (.1667, LOB(-.62, 1.36, 50, 14, -30)), (.3, LOB(-.52, 1.56, 26, 16, 40)), (.8333, HOLD)),
    # W: out of the cask, and it is the cask that she swings.
    moves.act('w', (0, HOLD), (.1, P(mix(moves.CROUCH, {'spine': (4, 0, 0), 'chest': (0, 0, 34), 'head': (-4, 0, -28), 'at': (0, 0, .07)}), (-.42, -.42, 1.04), (4, 0, 0), (.62, .10, .88), cask=36, jug=(0, 6, 0))),
              (.2, P(mix(moves.STEP, {'hips': (0, 0, -16), 'spine': (2, 0, -6), 'chest': (2, 0, -16), 'head': (-4, 0, 30)}), (-.58, -.08, 1.10), (0, -14, 0), (.52, -.44, 1.02), lid=30, cask=-74, jug=(0, -6, 0))),
              (.3667, P(mix(moves.STEP, {'hips': (0, 0, -16), 'chest': (0, 0, -12), 'head': (-4, 0, 22)}), (-.58, -.10, 1.08), (0, -12, 0), (.54, -.40, 1.00), cask=-46)), (.8667, HOLD)),
    # E: a handful of froth off the top of her head.
    moves.act('e', (0, P(mix(MERRY, {'chest': (-2, 0, 14), 'head': (0, -8, -10)}), (-.50, -.26, 1.02), (6, -10, 0), FROTHY)), (.1, P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (6, 0, -22), 'head': (-8, 0, 18)}), (-.52, -.12, 1.04), (4, -12, 0), (.22, -.68, 1.34), jug=(10, 0, 0), cask=8)),
              (.3, P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (6, 0, -26), 'head': (-8, 0, 22)}), (-.52, -.10, 1.04), (4, -12, 0), (.14, -.66, 1.24), jug=(-6, 0, 0), cask=-6)), (.7667, HOLD)),
    # R: on the house.
    moves.act('r', (0, HOLD), (.1667, P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (-14, 0, 0)}), (-.44, -.46, .88), (10, 0, 0), (.46, -.44, .88), lid=70, cask=-12, jug=(6, 0, 0))),
              (.3, P(mix(MERRY, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-8, 0, 0), 'foot_L': (20, 0, 0), 'foot_R': (20, 0, 0), 'at': (0, 0, .055)}), (-.44, -.22, 1.62), (-10, -16, 0), (.44, -.22, 1.68), lid=-30, cask=20, jug=(-12, 0, 0))),
              (.45, P(mix(MERRY, {'spine': (-4, 8, 0), 'chest': (-8, 0, 0), 'head': (-8, 6, 0)}), (-.46, -.22, 1.60), (-6, -24, 0), (.44, -.22, 1.66), lid=50, cask=-10, jug=(4, 8, 0))),
              (.75, P(mix(MERRY, {'spine': (-4, -8, 0), 'chest': (-8, 0, 0), 'head': (-8, -6, 0)}), (-.46, -.22, 1.58), (-6, -4, 0), (.44, -.22, 1.64), lid=10, cask=8, jug=(-2, -8, 0))), (1.2667, HOLD)),
    moves.stunned(P({}, (-.44, -.22, .90), (30, 20, 0), (.52, -.10, .90), lid=40), sway={'cask': 8, 'jug': 9, 'lid': 20}),
    moves.claim((-.50, -.36, .78), r, tool=(6, -6, 0)),
    # Home: one for herself.
    moves.act('recall', (0, HOLD), (.35, DRINK(24, -4)), (.7, DRINK(58, -20)), (1.2, DRINK(74, -26)), (1.55, P(mix(MERRY, {'chest': (-4, 0, 0), 'head': (-4, 0, 0)}), (-.44, -.34, 1.24), (4, -8, 60), (.58, -.12, .98), lid=30)), (2.0, HOLD)),
    moves.death(HOLD, P({}, (-.46, -.28, .86), (90, 0, 0), (.44, -.22, .84), lid=-40, jug=(10, 0, 0)), P({}, (-.44, -.42, 1.10), (74, 0, 0), (.36, -.40, 1.0), lid=60, cask=-20, jug=(24, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Gisela', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1667), ('w', .1), ('w', .2), ('e', 0), ('e', .1), ('r', .3), ('recall', 1.2), ('claim', 0), ('death', 1.3)])
