"""Tobias, the Bellringer (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/tobias.py -- <folder for pictures and the game's file> [--film]

The great bell came down with the tower, and he carries it. It hangs mouth down from a yoke across his shoulders, cracked,
with light in the crack; its clapper is his hammer, bound in rags, and there is wool in his ears.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

SACK, SACK_LIGHT, SACK_DARK, BRONZE, BRONZE_LIGHT, BRONZE_DARK, RAG, HAIR = '#7D6A55', '#97836A', '#55483A', '#A07A42', '#BC9458', '#5E4A2E', '#CFC4AC', '#A9A296'
X, Y = people.GRIP
HANG = (0, .53, 1.50)  # what the bell hangs from, behind his neck
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('bell', HANG, (0, .53, 1.10), 'chest'), ('rope', (.16, -.13, .93), (.18, -.17, .45), 'hips')]


def model():
    m = hc.Model(seed=41)
    people.legs(m, SACK_DARK, RAG, calf=RAG, thick=1.25, heel=False)
    frayed = lambda a: .05 if int((a + 10) * 6) % 2 else -.03
    people.coat(m, SACK, SACK_DARK, SACK_DARK, hem=.42, wide=.31, gap=0, folds=9, waist=.215, torn=frayed)
    apron(m)
    people.trunk(m, SACK, SACK_LIGHT, front=SACK_LIGHT, wide=1.42, deep=1.45)
    for side in (1, -1):
        people.arm(m, side, SACK, RAG, SKIN, wide=1.35, bell=.80)
    people.mantle(m, SACK_DARK, reach=.43, drop=1.09, segs=20, points=.05)
    people.face(m, skin='#D3AE92', nose=1.7, wide=1.08)
    head(m)
    people.belt(m, RAG, None, z=.965)
    rope(m)
    yoke(m)
    bell(m)
    clapper(m)
    return m


def apron(m):
    cloth = lambda p: {'hips': max(0, min(1, (p.z - .5) / .4)), 'skirt_F': max(0, min(1, (.95 - p.z) / .4))}
    m.loft([((0, -.185, .95), (.13, 0, 0), (0, .012, 0)), ((0, -.255, .70), (.155, 0, 0), (0, .012, 0)), ((0, -.310, .50), (.165, 0, 0), (0, .012, 0))], 4, SIDE, cloth, caps=(True, True))


def head(m):
    m.upright([(1.62, .158, .155, 0, .008), (1.55, .168, .165, 0, .014), (1.47, .15, .145, 0, .022), (1.45, .12, .12, 0, .03), (1.60, .13, .13)], 14, HAIR, 'head', arc=(FRONT + 1.35, FRONT + 2 * math.pi - 1.35))
    m.upright([(1.695, .127, .13), (1.735, .10, .105, 0, .004), (1.758, .05, .055, 0, .006), (1.762, .01, .01, 0, .006)], 12, '#DDBCA2', 'head')  # bald on top
    m.box((0, -.150, 1.605), (.20, .035, .028), HAIR, 'head')  # brows
    for s in (-1, 1):
        m.box((.166 * s, .0, 1.545), (.045, .075, .085), '#C79E84', 'head')
        m.upright([(1.50, .02, .02, .20 * s, -.01), (1.525, .042, .042, .20 * s, -.01), (1.565, .042, .042, .20 * s, -.01), (1.59, .015, .015, .20 * s, -.01)], 7, RAG, 'head', caps=(True, True))  # wool


def rope(m):
    m.tube([(.15, -.150, .95), (.165, -.185, .80), (.175, -.205, .62), (.18, -.205, .50)], [.022, .022, .022, .024], 6, RAG, ['hips', 'rope', 'rope', 'rope'])
    m.tube([(.18, -.205, .53), (.18, -.205, .50), (.18, -.205, .40)], [.034, .036, .048], 7, lambda band, a: RAG if int(a * 3) % 2 else SACK_LIGHT, 'rope')


def yoke(m):
    m.tube([(-.50, .15, 1.39), (-.28, .165, 1.42), (0, .17, 1.425), (.28, .165, 1.42), (.50, .15, 1.39)], [.040, .048, .052, .048, .040], 7, WOOD, 'chest')
    for s in (-1, 1):
        m.tube([(.46 * s, .152, 1.394), (.42 * s, .155, 1.40)], .056, 7, IRON, 'chest')
        m.tube([(.10 * s, .17, 1.43), (.07 * s, .36, 1.52), (0, .53, 1.545)], [.026, .026, .024], 6, IRON, 'chest')
        m.tube([(.22 * s, .13, 1.40), (.23 * s, -.05, 1.40), (.215 * s, -.175, 1.28), (.17 * s, -.205, 1.10), (.14 * s, -.19, .98)], .030, 5, LEATHER, ['chest', 'chest', 'chest', 'spine', 'hips'])
        m.box((.20 * s, -.205, 1.20), (.07, .03, .05), IRON, 'chest')


OUTSIDE = [(.70, .365), (.725, .375), (.80, .325), (.95, .270), (1.15, .240), (1.30, .215), (1.375, .150), (1.40, .05)]


def wide(z):
    for (z0, r0), (z1, r1) in zip(OUTSIDE, OUTSIDE[1:]):
        if z <= z1:
            return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return OUTSIDE[-1][1]


def bell(m):
    x, y, _ = HANG
    at = lambda z, r0: (z, r0, r0, x, y)
    m.upright([at(1.30, .02), at(1.27, .165), at(1.10, .195), at(.92, .225), at(.78, .285), at(.705, .345)] + [at(z, r0) for z, r0 in OUTSIDE] + [at(1.402, .01)], 16,
              lambda band, a: BRONZE_DARK if band < 5 else BRONZE_LIGHT if band in (5, 6, 11) else BRONZE, 'bell')
    for z in (.875, 1.20):  # the rims it was cast with
        m.upright([at(z - .016, wide(z) + .002), at(z, wide(z) + .016), at(z + .016, wide(z) + .002)], 16, BRONZE_LIGHT, 'bell')
    # The cloth of his side, tied round it as one muffles a bell for the dead.
    m.upright([at(.94, wide(.94) + .014), at(1.03, wide(1.03) + .022), at(1.13, wide(1.13) + .014)], 16, SIDE, 'bell')
    for lean in (-1, 1):
        m.loft([((.245 * lean * .5, y + .285, 1.06), (.03, 0, 0), (0, .008, 0)), ((.30 * lean * .5, y + .33, .93), (.05, 0, 0), (0, .008, 0)), ((.40 * lean * .5, y + .36, .80), (.055, 0, 0), (0, .008, 0))], 4, SIDE, 'bell', caps=(True, True))
    m.ring((x, y, 1.445), .05, .015, BRONZE_DARK, 'bell', axis=(0, 1, 0), segs=8)
    # The crack, from the lip up, and what is in the bell.
    for turned in (1.05, -2.3):
        line = [(.71, 0), (.80, .10), (.88, -.04), (.97, .12), (1.10, .02), (1.19, .10)]
        m.tube([(x + (wide(z) + .012) * math.cos(turned + d), y + (wide(z) + .012) * math.sin(turned + d), z) for z, d in line], [.022, .020, .017, .030, .012, .003], 4, LIGHT, 'bell')
    m.upright([at(.80, .02), at(.83, .09), at(.90, .10), at(.98, .03)], 8, LIGHT, 'bell', caps=(True, True))


def clapper(m):
    m.ring((X, Y, .60), .042, .013, IRON, 'tool', axis=(0, 1, 0), segs=8)
    m.tube([(X, Y, .64), (X, Y, 1.0), (X, Y, 1.30)], [.024, .026, .034], 7, IRON, 'tool')
    m.tube([(X, Y, .70), (X, Y, .92)], .033, 7, LEATHER_DARK, 'tool')
    m.upright([(1.27, .045, .045, X, Y), (1.31, .105, .105, X, Y), (1.38, .135, .135, X, Y), (1.45, .125, .125, X, Y), (1.51, .07, .07, X, Y), (1.56, .05, .05, X, Y), (1.58, .03, .03, X, Y)], 9,
              lambda band, a: IRON if band > 3 else RAG if band % 2 else SACK_LIGHT, 'tool', caps=(True, True))
    m.tube([(X - .03, Y - .125, 1.44), (X + .02, Y - .14, 1.36), (X + .06, Y - .12, 1.30)], .014, 4, LEATHER, 'tool')


r = Reach(EXTRA)
BENT = {'spine': (10, 0, 0), 'chest': (13, 0, 0), 'head': (-16, 0, 0)}  # what one carries for years stays in the back
STRAP = (.20, -.36, 1.17)
HOLD = r(mix(BENT, {'thigh_L': (-6, -4, 0), 'thigh_R': (-2, 4, 0), 'shin_L': (8, 0, 0), 'shin_R': (6, 0, 0), 'at': (0, 0, -.015)}), right=(-.46, -.24, .84), tool=(158, 12, 0), left=STRAP, bell=(0, 0, 0))
CARRY = r({'spine': (12, 0, 0), 'chest': (12, 0, 0)}, right=(-.46, -.18, .92), tool=(122, 0, 8), left=(.22, -.44, 1.18), bell=(6, 0, 0))
TOLL = lambda body, right, tool, swing, left=STRAP: r(body, right=right, tool=tool, left=left, bell=swing)
UP = TOLL(mix(moves.BACK, {'spine': (0, 0, 0), 'chest': (0, 0, -22), 'head': (2, 0, 16)}), (-.38, -.06, 1.58), (-32, -8, 0), (-8, 0, 0), (.30, -.36, 1.06))
DOWN = TOLL(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (18, 0, 22), 'head': (-18, 0, -16)}), (-.14, -.60, .98), (100, 0, 10), (24, 0, 0), (.34, -.26, 1.02))
OVER = lambda swing, deep=0: TOLL(mix(moves.BACK, {'spine': (2 + deep, 0, 0), 'chest': (0 + deep, 0, -8), 'head': (-14, 0, 6)}), (-.20, -.02, 1.72), (-62, 14, 0), (swing, 0, 0), (.34, -.30, 1.20))

ALL = [
    moves.idle(HOLD, sway={'bell': 5, 'rope': 5}, glance=10, seconds=3.0),
    moves.run(CARRY, sway={'bell': 9, 'rope': 12}, seconds=.6667, reach=.85, bob=.04, lean=.5, free_left=False),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'bell': (-20, 0, 0)})), (.75, mix(HOLD, {'bell': (10, 0, 0)})), (1.0667, HOLD)),
    # Q: the clapper from below, up under the chin.
    moves.act('q', (0, TOLL(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (16, 0, -18), 'head': (-16, 0, 14)}), (-.40, -.44, .74), (126, 0, 10), (14, 0, 0), (.36, -.22, 1.0))),
              (.1, TOLL(mix(moves.STEP, {'spine': (-2, 0, 0), 'chest': (-4, 0, 26), 'head': (-4, 0, -18)}), (-.12, -.56, 1.40), (30, 0, 10), (-6, 0, 0), (.40, -.06, 1.0))),
              (.32, TOLL(mix(moves.STEP, {'spine': (-2, 0, 0), 'chest': (-4, 0, 28), 'head': (-4, 0, -18)}), (-.12, -.55, 1.44), (22, 0, 10), (26, 0, 0), (.40, -.06, 1.0))), (.8, HOLD)),
    # W: the bell is touched behind his back, and hums.
    moves.act('w', (0, OVER(0)), (.08, OVER(18, 3)), (.3, OVER(-4, 2)), (.5, OVER(9, 2)), (1.0, HOLD)),
    # E: all of it let out: he throws himself round, and the bell after him.
    moves.act('e', (0, HOLD), (.1, TOLL(mix(moves.CROUCH, {'spine': (14, 0, 10), 'chest': (10, 0, 26), 'head': (-12, 0, -20)}), (-.30, -.44, .92), (130, 0, 0), (-4, -14, 0), (.30, -.30, 1.0))),
              (.2, TOLL(mix(moves.BACK, {'spine': (-4, 0, -8), 'chest': (-6, 0, -24), 'head': (-4, 0, 16), 'at': (0, .03, .0)}), (-.58, -.02, 1.24), (60, -60, 0), (52, 16, 0), (.58, -.10, 1.24))),
              (.38, TOLL(mix(moves.BACK, {'spine': (0, 0, 4), 'chest': (0, 0, -8), 'head': (-6, 0, 6)}), (-.58, -.06, 1.18), (80, -50, 0), (-5, -10, 0), (.56, -.14, 1.18))),
              (.58, TOLL(mix(BENT, {'spine': (0, 0, 0)}), (-.52, -.16, 1.0), (120, -20, 0), (24, 6, 0), (.40, -.26, 1.12))), (1.0, HOLD)),
    # R: the last bell: he strikes it over his own shoulder, and again.
    moves.act('r', (0, HOLD), (.2, TOLL(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (16, 0, 14), 'head': (-12, 0, 0)}), (-.24, -.60, 1.24), (74, 0, 0), (-4, 0, 0), (.30, -.42, 1.10))),
              (.4, OVER(50, 6)), (.62, OVER(-5, 0)), (.8, TOLL(mix(moves.BACK, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (-14, 0, 0)}), (-.30, -.34, 1.64), (20, 0, 0), (20, 0, 0), (.34, -.34, 1.18))),
              (1.0, OVER(44, 6)), (1.25, OVER(-4, 0)), (1.6, HOLD)),
    moves.stunned(r({}, right=(-.46, -.20, .80), tool=(170, 0, 0), left=(.40, -.18, .84), bell=(0, 0, 0)), sway={'bell': 14, 'rope': 9}),
    moves.claim((-.46, -.34, .66), r, tool=(104, 0, 0), bell=(0, 0, 0)),
    moves.recall(r({'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (18, 0, 0)}, right=(-.07, -.42, 1.10), tool=(170, 0, 0), left=(.07, -.42, 1.16), bell=(0, 0, 0)), sway={'bell': 9, 'rope': 5}),
    moves.death(HOLD, r({}, right=(-.44, -.26, .84), tool=(140, 0, 0), left=(.36, -.22, .84)), r({}, right=(-.42, -.42, 1.10), tool=(70, 0, 0), left=(.30, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Tobias', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1), ('w', .08), ('e', .1), ('e', .2), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
