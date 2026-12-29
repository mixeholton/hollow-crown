"""Mags, the Bird-catcher (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/mags.py -- <folder for pictures and the game's file> [--film]

She sold larks to the palace kitchens by the dozen, and one magpie, that nobody would eat, she kept. It says after her
whatever she says; there has been nobody else to talk to.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goblins
import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, SIDE, WOOD
from reach import Reach

SKIN, SKIN_LIGHT, SKIN_DARK, NAIL = '#93935A', '#B6B27E', '#46442A', '#C9BE98'
SKIRT, SKIRT_LIGHT, SKIRT_DARK, BODICE, STRAW, STRAW_LIGHT, STRAW_DARK, WICKER, WICKER_DARK, BLACK, WHITE, LIME, LINEN = '#5A6048', '#767C5E', '#383C2C', '#7A5230', '#B49A5C', '#CDB67A', '#80693A', '#A07C48', '#6A4E2C', '#2C3038', '#E6E0D0', '#C8D0A0', '#CFC4A8'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('rattle', (-X, Y, .80), (-X, Y, 1.00), 'hand_L'), ('cages', (0, .150, 1.250), (0, .300, 1.560), 'chest'), ('hat', (0, .010, 1.750), (0, .040, 1.980), 'head')] + goblins.EARS


def model():
    m = hc.Model(seed=331)
    people.legs(m, SKIRT_DARK, SKIN, thick=.80, heel=False)
    goblins.feet(m, SKIN, NAIL)
    people.trunk(m, BODICE, LINEN, front=LINEN, wide=1.05, deep=1.05)
    people.coat(m, SKIRT, SIDE, SKIRT_DARK, hem=.310, wide=.340, gap=0, folds=9, waist=.190)
    people.coat(m, SKIRT_LIGHT, SIDE, SKIRT_DARK, hem=.560, wide=.300, gap=0, folds=7, waist=.205, torn=lambda a: .05 * math.sin(a * 5))
    for side in (1, -1):
        people.arm(m, side, LINEN, LINEN, SKIN, wide=1.02, bell=1.15, top=.70)
    people.belt(m, LEATHER_DARK, None)
    # A shawl crossed over the front, its ends tied behind.
    people.mantle(m, SKIRT_DARK, reach=.350, drop=1.100, segs=20, points=.09)
    m.upright([(1.310, .130, .124), (1.340, .160, .150), (1.380, .146, .138), (1.388, .104, .100)], 14, SIDE, 'chest')
    goblins.head(m, SKIN, SKIN_LIGHT, SKIN_DARK, wide=1.0, nose=1.3, ear=1.0, droop=.24)
    hat(m)
    cages(m)
    pole(m)
    rattle(m)
    return m


def hat(m):
    # What the birds left of a straw hat; and in the band what one of them gave her for it.
    brim = lambda i, a: (1 + (.05 * math.cos(9 * a) if i in (1, 2) else 0), .035 * math.cos(2 * a) if i in (1, 2, 3) else 0)
    m.upright([(1.752, .176, .168, 0, .012), (1.735, .345, .330, 0, .016), (1.748, .350, .335, 0, .016), (1.768, .190, .182, 0, .012)], 22, lambda band, a: STRAW_DARK if band == 0 else STRAW_LIGHT if round(a * 3.3) % 2 else STRAW, 'hat', shape=brim)
    m.upright([(1.762, .186, .178, 0, .012), (1.812, .180, .172, 0, .014)], 16, SIDE, 'hat')
    m.upright([(1.806, .172, .164, 0, .014), (1.880, .150, .144, 0, .026), (1.950, .112, .108, 0, .046), (1.965, .010, .010, 0, .050)], 14, lambda band, a: STRAW if round(a * 2.4) % 2 else STRAW_LIGHT, 'hat')
    for k, (turn, long) in enumerate(((.5, .30), (.9, .36), (1.3, .26))):
        x, y = -.170 * math.cos(turn), .150 * math.sin(turn)
        m.loft([((x, y, 1.780), (.006, .006, 0), (0, 0, .010)), ((x * 1.35, y * 1.35, 1.780 + long * .5), (.018, .018, 0), (.004, 0, .004)), ((x * 1.8, y * 1.9, 1.780 + long), (.004, .004, 0), (.002, 0, .002))], 5, lambda band, a, k=k: WHITE if band == 0 and k % 2 else BLACK, 'hat', caps=(True, True))


def cage(m, x, y, z, wide, high, bone, door=False):
    """Wicker round a floor, and nobody in."""
    m.upright([(z, wide * .96, wide * .96, x, y), (z + .020, wide, wide, x, y), (z + .036, wide * .92, wide * .92, x, y)], 9, WICKER_DARK, bone, caps=(True, True))
    for k in range(9):
        a = 2 * math.pi * k / 9
        c, s = math.cos(a), math.sin(a)
        if door and k in (6, 7):
            continue
        m.tube([(x + wide * .92 * c, y + wide * .92 * s, z + .020), (x + wide * c, y + wide * s, z + high * .55), (x + wide * .72 * c, y + wide * .72 * s, z + high * .88), (x, y, z + high)], .0075, 3, WICKER, bone, caps=(False, False))
    m.ring((x, y, z + high * .56), wide * 1.0, .009, WICKER_DARK, bone, segs=9)
    m.ring((x, y, z + high + .022), .024, .007, IRON, bone, axis=(0, 1, 0), segs=6)


def cages(m):
    # A carrying frame, and three on it, one over the other. Every door is open: that was the last thing she did in the kitchen.
    for s in (-1, 1):
        m.tube([(.130 * s, .190, .860), (.135 * s, .190, 1.300), (.110 * s, .215, 1.640)], .014, 5, WOOD, 'cages')
        m.tube([(.130 * s, .180, 1.310), (.140 * s, .080, 1.400), (.142 * s, -.070, 1.372), (.150 * s, -.176, 1.250), (.150 * s, -.150, 1.080), (.140 * s, .110, .960)], .020, 4, LEATHER, 'chest')
    for z in (.900, 1.120, 1.340):
        m.box((0, .200, z), (.290, .024, .030), WOOD, 'cages')
    cage(m, 0, .330, .890, .150, .250, 'cages')
    cage(m, .030, .325, 1.170, .128, .220, 'cages', door=True)
    cage(m, -.020, .318, 1.420, .105, .190, 'cages')
    m.loft([((-.130, .355, .900), (.020, 0, 0), (0, .010, 0)), ((0, .505, .960), (.150, 0, 0), (0, .010, .020)), ((.010, .490, 1.060), (.120, 0, 0), (0, .010, .010)), ((.020, .455, 1.130), (.020, 0, 0), (0, .008, 0))], 6, SIDE, 'cages', caps=(True, True))  # a cloth over the lowest


def pole(m):
    # A bird-catcher's rod: long, thin at the end, and what is on its twigs does not let go again.
    m.tube([(X, Y, .160), (X, Y, .200), (X, Y, .800), (X, Y, 1.500), (X, Y, 1.900)], [.016, .024, .023, .019, .012], 6, lambda band, a: IRON if band < 1 else WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, .960), (X, Y, 1.080)], .034, 7, SIDE, 'tool')
    for k, (z, turn, long) in enumerate(((1.560, 0, .20), (1.640, 2.2, .19), (1.720, 4.2, .17), (1.790, 1.2, .15), (1.850, 3.3, .13))):
        c, s = math.cos(turn), math.sin(turn)
        m.tube([(X, Y, z), (X + long * .55 * c, Y + long * .55 * s, z + long * .50), (X + long * .75 * c, Y + long * .75 * s, z + long * 1.10)], [.010, .009, .007], 4, WOOD, 'tool')
        m.tube([(X + long * .50 * c, Y + long * .50 * s, z + long * .46), (X + long * .76 * c, Y + long * .76 * s, z + long * 1.14)], [.014, .013], 5, LIME, 'tool')
    m.tube([(X, Y, 1.860), (X, Y, 1.960)], [.018, .010], 5, LIME, 'tool')
    for k in range(2):  # it holds what flew into it
        m.loft([((X + .020, Y - .050 + .10 * k, 1.660 + .07 * k), (.004, 0, 0), (0, .010, 0)), ((X + .034, Y - .060 + .13 * k, 1.610 + .07 * k), (.004, 0, 0), (0, .024, 0)), ((X + .040, Y - .070 + .15 * k, 1.545 + .07 * k), (.003, 0, 0), (0, .006, 0))], 4, (BLACK, WHITE)[k], 'tool', caps=(True, True))


def rattle(m):
    # To put up a whole field of them at once.
    x = -X
    m.tube([(x, Y, .700), (x, Y, .800), (x, Y, .930)], [.022, .020, .018], 6, WOOD, 'rattle', caps=(True, True))
    m.upright([(.920, .036, .036, x, Y), (.950, .048, .048, x, Y), (1.000, .048, .048, x, Y), (1.030, .034, .034, x, Y)], 8, lambda band, a: WICKER_DARK if round(a * 4) % 2 else WICKER, 'rattle', caps=(True, True))
    m.box((x, Y - .110, .976), (.050, .200, .080), WOOD, 'rattle')
    m.box((x, Y - .150, 1.024), (.040, .150, .012), WICKER, 'rattle', turn=(4, 0, 0))


r = Reach(EXTRA)


def P(body, right, tool, left, rattle=(0, 0, 0), ear=(0, 0, 0), cage=0, hat=0, **more):
    return mix(r(body, right=right, tool=tool, left=left, rattle=rattle, **more), goblins.ears(*ear), {'cages': (cage, 0, 0), 'hat': (hat, 0, 0)})


STOOP = mix(goblins.STOOP, {'chest': (4, 0, -8), 'head': (-2, 0, 8)})
HOLD = P(STOOP, (-.50, -.30, .98), (6, -6, 0), (.42, -.28, .88), (60, 0, 0), (6, 0, 0))
CARRY = P(goblins.SCUTTLE, (-.48, -.20, 1.00), (52, -14, 0), (.40, -.28, .98), (40, 0, 0), (28, 0, 0), cage=4, hat=-4)
CAST = lambda chest, right, tool, low=0, ear=(16, 0, 0), left=(.46, .02, 1.00): P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (8, 0, chest), 'head': (-16, 0, -chest * .8), 'at': (0, 0, low)}), right, tool, left, (60, 0, 0), ear, cage=6)
CALL = {'spine': (-6, 0, 0), 'chest': (-12, 0, 0), 'head': (-14, 0, 0), 'at': (0, 0, .03)}

ALL = [
    moves.idle(HOLD, glance=26, seconds=2.6, veer={'ear_L': 14, 'ear_R': 10}, sway={'cages': 1.5, 'hat': 1.5}),
    moves.run(CARRY, seconds=14 / 30, lean=1.0, reach=1.12, bob=.055, free_left=False, sway={'ear_L': 10, 'ear_R': 10, 'cages': 5, 'hat': 3}),
    moves.act('attack', (0, HOLD), (.167, CAST(-30, (-.50, .04, 1.16), (-30, -20, 0), .03)), (.267, CAST(20, (-.18, -.58, 1.10), (74, 0, 8), 0, (-10, 0, 0))), (.4, CAST(26, (-.12, -.54, 1.00), (86, 0, 20))), (.76, mix(HOLD, {'cages': (-4, 0, 0)})), (1.0667, HOLD)),
    # Q: flicked, and what sticks to the twigs flies on without them.
    moves.act('q', (0, HOLD), (.1, CAST(-40, (-.52, .10, 1.24), (-64, -26, 0), .04, (-8, 0, 0))), (.2, CAST(26, (-.10, -.62, 1.14), (80, 0, 6), -.02)), (.3667, CAST(34, (.02, -.56, .98), (98, 0, 24))), (.8, HOLD)),
    # W: the rattle, over her head.
    moves.act('w', (0, HOLD), (.0833, P(mix(CALL, moves.BACK), (-.54, -.16, 1.02), (10, -14, 0), (.34, -.24, 1.52), (0, 0, 70), (0, 0, 14), cage=-6)), (.1667, P(mix(CALL, {'chest': (0, 0, 10)}), (-.54, -.16, 1.02), (10, -14, 0), (.30, -.26, 1.58), (0, 0, -60), (-20, 0, 0), cage=6)),
              (.2667, P(CALL, (-.54, -.16, 1.02), (10, -14, 0), (.34, -.24, 1.54), (0, 0, 80), (10, 0, 10), cage=-4)), (.3667, P(CALL, (-.54, -.18, 1.02), (10, -12, 0), (.32, -.26, 1.50), (0, 0, -40), (-10, 0, 0), cage=3)), (.8, HOLD)),
    # E: off you go.
    moves.act('e', (0, P(mix(STOOP, {'chest': (0, 0, 20), 'head': (0, 0, -10)}), (-.50, -.24, .98), (10, -6, 0), (.10, -.36, 1.06), (20, 0, 0), (0, 0, 8))), (.1333, P(mix(moves.STEP, {'spine': (2, 0, 0), 'chest': (-6, 0, -18), 'head': (-14, 0, 14)}), (-.52, -.06, 1.00), (16, -14, 0), (.30, -.62, 1.44), (-30, 0, 0), (-16, 0, 10), cage=-5)),
              (.3333, P(mix(moves.STEP, {'chest': (-4, 0, -14), 'head': (-16, 0, 12)}), (-.52, -.08, 1.00), (14, -12, 0), (.32, -.58, 1.36), (-20, 0, 0), (-8, 0, 0))), (.7333, HOLD)),
    # R: every cage there ever was.
    moves.act('r', (0, P(mix(STOOP, {'spine': (8, 0, 0)}), (-.44, -.30, .94), (20, 0, 0), (.40, -.30, .90), (40, 0, 0), (20, 0, 0), cage=8)), (.2333, P(mix(moves.CROUCH, {'spine': (20, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .03)}), (-.46, .04, .84), (70, -20, 0), (.44, .06, .84), (80, 0, 0), (50, 0, 0), cage=14, hat=8)),
              (.4, P(mix(moves.STEP, {'spine': (-6, 0, 0), 'chest': (-14, 0, 0), 'head': (-8, 0, 0), 'at': (0, 0, .06)}), (-.42, -.44, 1.52), (30, -16, 0), (.42, -.44, 1.52), (-20, 0, 0), (-30, 0, 14), cage=-22, hat=-10)), (.7333, P(mix(moves.STEP, {'chest': (-6, 0, 0), 'head': (-8, 0, 0)}), (-.44, -.46, 1.36), (36, -14, 0), (.44, -.46, 1.36), (0, 0, 0), (-14, 0, 0), cage=-8)), (1.3333, HOLD)),
    moves.stunned(P({}, (-.44, -.22, .86), (30, 0, 0), (.38, -.20, .84), (80, 0, 0), (30, 30, 0)), sway={'ear_L': 16, 'ear_R': 12, 'cages': 5, 'hat': 6}),
    moves.claim((-.46, -.36, .78), r, tool=(24, -8, 0), rattle=(80, 0, 0)),
    # Home: she whistles it back, and looks where from.
    moves.recall(P(mix(CALL, {'head': (0, 0, 16)}), (-.52, -.26, 1.00), (4, -6, 0), (.10, -.34, 1.30), (10, 0, 0), (0, 0, 16)), sway={'ear_L': 8, 'ear_R': 6, 'cages': 2}),
    moves.death(HOLD, P({}, (-.42, -.30, .80), (40, 0, 0), (.36, -.24, .82), (70, 0, 0), (40, 0, 0), cage=8), P({}, (-.42, -.42, 1.04), (74, 0, 0), (.34, -.40, 1.0), (60, 0, 0), (50, 0, 0), cage=14, hat=-20)),
]

if __name__ == '__main__':
    rig, body = people.make('Mags', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1167), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .1667), ('e', .1333), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
