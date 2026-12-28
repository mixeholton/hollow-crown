"""Linnet, the Whisperer (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/linnet.py -- <folder for pictures and the game's file> [--film]

She put the candles out at night and heard what was said once it was dark. A snuffer in the left hand with the last flame's
ember still in it, a hatpin in the right, an ear trumpet at the hip, and a cloak like a falling drop.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN
from reach import Reach

DUSK, DUSK_LIGHT, DUSK_DARK, FELT, SILVER, SILVER_DARK, BRASS, BRASS_DARK = '#57506A', '#756C8A', '#332F42', '#8B8794', '#C6CAD0', '#8E929B', '#A08A5C', '#6C5B3A'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('snuff', (-X, Y, .80), (-X, Y, 1.10), 'hand_L')]


def model():
    m = hc.Model(seed=43)
    people.legs(m, DUSK_DARK, FELT, calf=FELT, thick=.84, heel=False)
    petals = lambda a: .09 * abs(math.sin(2.5 * (a - FRONT)))
    people.coat(m, DUSK, DUSK_DARK, DUSK_DARK, hem=.50, wide=.26, gap=.30, folds=10, waist=.150, torn=petals)
    people.trunk(m, DUSK, DUSK_LIGHT, front=FELT, wide=.90, deep=.95)
    for side in (1, -1):
        people.arm(m, side, DUSK_LIGHT, FELT, DUSK_DARK, wide=.84, bell=1.0)
    people.mantle(m, DUSK_DARK, reach=.325, drop=1.10, segs=20, points=.085)
    # The drop: narrow where it is fast, longest and widest at the foot.
    people.cape(m, DUSK, hem=.10, width=.34, flare=.52, folds=7, rise=lambda a: .62 * (1 - math.sin(a)) ** .8)
    hood(m)
    people.face(m, skin='#D9C4C6', nose=.75, wide=.94)
    m.box((0, -.02, 1.385), (.17, .16, .03), DUSK_LIGHT, 'neck')
    people.belt(m, LEATHER_DARK, SILVER)
    trumpet(m)
    pin(m)
    snuffer(m)
    return m


def hood(m):
    # Close round the face, and behind it runs out into a long drop of its own.
    arc = (FRONT + .86, FRONT + 2 * math.pi - .86)
    m.upright([(1.345, .12, .12, 0, .005), (1.42, .150, .150, 0, .008), (1.55, .172, .178, 0, .010), (1.67, .158, .168, 0, .014), (1.755, .108, .118, 0, .03), (1.785, .05, .06, 0, .05), (1.75, .10, .108, 0, .03), (1.55, .156, .162, 0, .010), (1.40, .135, .135, 0, .008)],
              14, lambda band, a: DUSK_DARK if band >= 5 else DUSK, 'head', arc=arc)
    # The peak over the brow, and a pale seam where it is turned back.
    m.upright([(1.655, .168, .200, 0, .0), (1.70, .164, .205, 0, -.005), (1.765, .124, .150, 0, .018), (1.797, .066, .080, 0, .045), (1.803, .01, .01, 0, .06)], 12, lambda band, a: DUSK_LIGHT if band == 0 else DUSK, 'head', arc=(FRONT - 1.45, FRONT + 1.45))
    for s in (-1, 1):
        edge = lambda z, rx, ry, y: (rx * math.cos(FRONT + .84 * s), y + ry * math.sin(FRONT + .84 * s), z)
        m.tube([edge(1.385, .135, .135, .006), edge(1.46, .160, .160, .008), edge(1.56, .176, .182, .010), edge(1.665, .166, .182, .008)], .012, 4, DUSK_LIGHT, 'head')
        m.tube([(.085 * s, -.118, 1.655), (.118 * s, -.105, 1.54), (.108 * s, -.125, 1.43), (.095 * s, -.150, 1.33)], [.018, .022, .018, .004], 5, SILVER, ['head', 'head', 'neck', 'chest'])  # her hair
    m.tube([(0, .06, 1.735), (0, .17, 1.745), (0, .29, 1.70), (0, .375, 1.585), (0, .400, 1.44), (0, .402, 1.36), (0, .398, 1.30), (0, .395, 1.275)], [.090, .070, .048, .034, .032, .050, .044, .008], 8, lambda band, a: DUSK_LIGHT if band > 4 else DUSK, 'head')


def trumpet(m):
    # What she hears with: a horn of brass, its mouth up, for the words that fall.
    m.tube([(.150, -.05, .72), (.165, -.05, .80), (.185, -.055, .90), (.205, -.06, .965), (.215, -.062, .985)], [.010, .014, .024, .050, .066], 9, lambda band, a: BRASS if band < 3 else BRASS_DARK, 'hips', caps=(True, False))
    m.ring((.150, -.05, .705), .018, .006, BRASS, 'hips', axis=(0, 1, 0), segs=7)
    m.tube([(.205, -.06, .955), (.212, -.061, .975)], [.03, .045], 8, DUSK_DARK, 'hips')


def pin(m):
    m.upright([(.705, .008, .008, X, Y), (.72, .030, .030, X, Y), (.745, .034, .034, X, Y), (.77, .014, .014, X, Y)], 7, LIGHT, 'tool', caps=(True, True))  # a bead of amber
    m.tube([(X, Y, .765), (X, Y, .87)], [.015, .017], 6, IRON, 'tool')
    m.tube([(X - .055, Y, .875), (X + .055, Y, .875)], .010, 5, SILVER_DARK, 'tool')
    m.loft([((X, Y, .875), (.011, 0, 0), (0, .020, 0)), ((X, Y, 1.06), (.009, 0, 0), (0, .015, 0)), ((X, Y, 1.30), (.001, 0, 0), (0, .001, 0))], 4, SILVER, 'tool', caps=(True, True))


def snuffer(m):
    # A cone on a long handle; it opens ahead as it is modelled, so held level it opens to the ground.
    x = -X
    m.ring((x, Y, .655), .026, .008, SILVER_DARK, 'snuff', axis=(0, 1, 0), segs=8)
    m.tube([(x, Y, .68), (x, Y, 1.02), (x, Y - .012, 1.33)], [.012, .011, .010], 5, SILVER_DARK, 'snuff')
    m.tube([(x, Y, .74), (x, Y, .86)], .019, 6, LEATHER_DARK, 'snuff')
    ring = lambda y, r0: ((x, Y + y, 1.36), (r0, 0, 0), (0, 0, r0))
    m.loft([ring(-.075, .030), ring(-.085, .062), ring(-.095, .068), ring(-.03, .045), ring(.03, .022), ring(.062, .006)], 9, lambda band, a: DUSK_DARK if band == 0 else SILVER, 'snuff', caps=(False, True))
    m.loft([ring(-.092, .012), ring(-.070, .036), ring(-.045, .026)], 7, LIGHT, 'snuff', caps=(True, True))
    m.ring((x, Y - .015, 1.36), .037, .006, SILVER_DARK, 'snuff', axis=(0, 1, 0), segs=8)


r = Reach(EXTRA)
TOES = {'thigh_L': (-26, -3, 0), 'shin_L': (34, 0, 0), 'foot_L': (6, 0, 0), 'thigh_R': (-6, 4, 0), 'shin_R': (30, 0, 0), 'foot_R': (-4, 0, 0), 'at': (0, 0, -.045), 'skirt_F': (-8, 0, 0)}
SHH = (.02, -.215, 1.45)
HOLD = r(mix(TOES, {'spine': (8, 0, 0), 'chest': (8, 0, 14), 'head': (-8, 0, -12)}), right=(-.36, -.06, .92), tool=(140, -14, 0), left=(.34, -.40, 1.06), snuff=(38, 14, 0))
CARRY = r({'spine': (10, 0, 0), 'chest': (12, 0, 0), 'cape': (-34, 0, 0)}, right=(-.36, .16, .96), tool=(138, 0, 10), left=(.36, .10, .96), snuff=(118, 0, -10))
BACKED = r(mix(TOES, {'spine': (4, 0, 0), 'chest': (2, 0, -34), 'head': (-2, 0, 30)}), right=(-.40, .16, 1.22), tool=(86, 0, 0), left=(.20, -.46, 1.20), snuff=(60, 0, 20))
STAB = r(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (12, 0, 38), 'head': (-14, 0, -32), 'cape': (14, 0, 0), 'at': (0, -.08, -.04)}), right=(-.02, -.64, 1.20), tool=(88, 0, 0), left=(.44, .06, 1.02), snuff=(130, 0, -10))
DEEP = r(mix(moves.STEP, {'spine': (22, 0, 0), 'chest': (16, 0, 44), 'head': (-24, 0, -36), 'cape': (14, 0, 0), 'thigh_L': (-18, 0, 0), 'shin_L': (12, 0, 0), 'thigh_R': (16, 0, 0), 'at': (0, -.10, -.12)}), right=(.0, -.72, 1.08), tool=(90, 0, 0), left=(.44, .16, 1.06), snuff=(130, 0, -10))
LOW = r(mix(moves.CROUCH, {'spine': (28, 0, 0), 'chest': (22, 0, 0), 'head': (-26, 0, 0), 'cape': (4, 0, 0), 'skirt_B': (24, 0, 0)}), right=(-.36, .20, .86), tool=(140, 0, 10), left=(.12, -.40, 1.10), snuff=(20, -60, 0))

ALL = [
    moves.idle(HOLD, glance=26, seconds=2.6),
    moves.run(CARRY, seconds=.5333, lean=1.7, reach=1.1, bob=.04, free_left=False),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, STAB), (.4, mix(STAB, {'chest': (0, 0, 3)})), (.72, HOLD), (1.0667, HOLD)),
    # Q: all her length behind the pin, and out again.
    moves.act('q', (0, mix(BACKED, {'at': (0, -.04, 0)})), (.07, DEEP), (.22, mix(DEEP, {'chest': (0, 0, 2)})), (.4, BACKED), (.7, HOLD)),
    # W: under her own cloak and away.
    moves.act('w', (0, LOW), (.1, mix(LOW, {'at': (0, 0, .04), 'thigh_L': (-14, 0, 0), 'thigh_R': (34, 0, 0), 'cape': (12, 0, 0)})), (.24, LOW), (.6, HOLD)),
    # E: the snuffer over a flame that is not there: down, and a quarter turn.
    moves.act('e', (0, r(mix(TOES, {'spine': (4, 0, 0), 'chest': (2, 0, -16), 'head': (-4, 0, 12)}), right=(-.38, .0, .96), tool=(140, 0, 0), left=(.16, -.56, 1.50), snuff=(80, 0, 0))),
              (.1, r(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -24), 'head': (-6, 0, 18)}), right=(-.40, .06, .98), tool=(140, 0, 0), left=(.10, -.66, 1.22), snuff=(96, 0, 0))),
              (.36, r(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -24), 'head': (-4, 0, 18)}), right=(-.40, .06, .98), tool=(140, 0, 0), left=(.10, -.66, 1.20), snuff=(96, 24, 0))), (.75, HOLD)),
    # R: a leap, and one word at the end of it.
    moves.act('r', (0, LOW), (.167, r({'spine': (10, 0, 0), 'chest': (4, 0, -20), 'head': (-14, 0, 14), 'thigh_L': (-60, 0, 0), 'shin_L': (70, 0, 0), 'thigh_R': (24, 0, 0), 'shin_R': (60, 0, 0), 'foot_R': (30, 0, 0), 'at': (0, -.04, .16), 'cape': (44, 0, 0), 'skirt_B': (34, 0, 0), 'skirt_F': (-30, 0, 0)},
                                    right=(-.34, -.10, 1.66), tool=(120, 0, 0), left=(.40, -.30, 1.30), snuff=(60, 30, 0))),
              (.3, r(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (18, 0, 30), 'head': (-20, 0, -24), 'cape': (20, 0, 0), 'at': (0, -.06, 0)}), right=(-.04, -.64, .92), tool=(120, 0, 0), left=(.42, .10, 1.0), snuff=(130, 0, 0))),
              (.55, r(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (18, 0, 30), 'head': (-20, 0, -24), 'at': (0, -.06, 0)}), right=(-.04, -.64, .92), tool=(120, 0, 0), left=(.42, .10, 1.0), snuff=(130, 0, 0))),
              (.8, r(mix(TOES, {'head': (4, 0, 0)}), right=(-.36, -.10, .92), tool=(140, 0, 0), left=(.30, -.36, 1.02), snuff=(40, 14, 0))), (1.1, HOLD)),
    moves.stunned(r({}, right=(-.38, -.14, .82), tool=(160, 0, 0), left=(.38, -.14, .82), snuff=(150, 0, 0))),
    moves.claim((-.38, -.12, .62), r, tool=(140, 0, 0), snuff=(120, 30, 0)),
    # Home: the finger to the lips.
    moves.recall(r({'chest': (2, 0, 0), 'head': (6, 0, 0)}, right=SHH[:1] + (-.25, 1.44), tool=(8, 24, 0), left=(.30, -.34, 1.04), snuff=(10, 20, 0))),
    moves.death(HOLD, r({}, right=(-.38, -.20, .84), left=(.34, -.22, .84), tool=(130, 0, 0), snuff=(130, 0, 0)), r({}, right=(-.36, -.42, 1.12), left=(.30, -.38, 1.0), tool=(80, 0, 0), snuff=(80, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Linnet', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .07), ('w', .1), ('e', .1), ('r', .167), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
