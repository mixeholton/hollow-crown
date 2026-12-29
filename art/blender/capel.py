"""Capel, the Scapegoat (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/capel.py -- <folder for pictures and the game's file> [--film]

Once a year the city wrote down what it had done, tied it to a goat, and drove the goat out of the gate. Then came the year
with too much on the list. He is still carrying it, and he has begun to give it back.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import beasts
import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, PEWTER, SIDE, WOOD
from reach import Reach

FUR, PALE, SHAG, DARK, HORN, HORN_DARK, SACK, SACK_LIGHT, SACK_DARK, PAPER, PAPER_DARK, INK, WAX, ROPE, BRASS = '#A89C8C', '#E4DCCC', '#8C8070', '#38302A', '#8A7658', '#5E4E38', '#7C6A4C', '#9A8864', '#544630', '#E8DEC4', '#C4B690', '#3C342C', '#8A5A40', '#B8A478', '#A88848'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('load', (0, .180, 1.050), (0, .330, 1.500), 'chest'), ('bell', (0, -.170, 1.290), (0, -.190, 1.180), 'chest')] + beasts.EARS


def model():
    m = hc.Model(seed=347)
    people.legs(m, SHAG, DARK, thick=1.16, heel=False)
    beasts.hooves(m, SHAG, DARK, thick=1.05)
    people.trunk(m, SACK, SACK_LIGHT, front=SACK_LIGHT, wide=1.16, deep=1.14)
    people.coat(m, SACK, SIDE, SACK_DARK, hem=.470, wide=.330, gap=.34, folds=7, waist=.196, torn=lambda a: .050 * math.sin(a * 6))
    for side in (1, -1):
        people.arm(m, side, SACK, SACK_LIGHT, DARK, wide=1.14, bell=1.24, top=.80, bare=None)
    people.mantle(m, SACK_DARK, reach=.385, drop=1.120, segs=22, points=.085)
    people.belt(m, ROPE, None)
    beasts.goat(m, FUR, PALE, DARK, HORN, HORN_DARK)
    ribbons(m)
    load(m)
    slips(m)
    bell(m)
    crook(m)
    return m


def ribbons(m):
    # Whoever led him out tied something round his horns, so that everybody would know him.
    for s in (-1, 1):
        m.tube([(.066 * s, .030, 1.738), (.074 * s, .050, 1.772)], [.054, .054], 8, SIDE, 'head')
        m.tube([(.128 * s, .200, 1.848), (.150 * s, .250, 1.828)], [.050, .049], 8, SIDE, 'head')
        m.loft([((.150 * s, .250, 1.790), (.020, 0, 0), (0, .006, 0)), ((.170 * s, .310, 1.690), (.034, 0, 0), (0, .006, 0)), ((.176 * s, .330, 1.560), (.036, 0, 0), (0, .006, 0)), ((.190 * s, .380, 1.440), (.022, 0, 0), (0, .005, 0))], 5, SIDE, 'cape', caps=(True, True))


def bundle(m, at, wide, deep, high, paint, bone, turn=0):
    x, y, z = at
    c, s = math.cos(turn), math.sin(turn)
    ring = lambda k, h: ((x, y, z + h * high), (wide * k * c, wide * k * s, 0), (-deep * k * s, deep * k * c, 0))
    m.loft([ring(.55, -.5), ring(.92, -.38), ring(1.0, 0), ring(.90, .36), ring(.50, .5)], 9, paint, bone, caps=(True, True))
    m.tube([(x - wide * 1.02 * c, y - wide * 1.02 * s, z), (x, y, z + high * .54), (x + wide * 1.02 * c, y + wide * 1.02 * s, z)], .013, 4, ROPE, bone)
    m.tube([(x + deep * 1.03 * s, y - deep * 1.03 * c, z), (x, y, z + high * .54), (x - deep * 1.03 * s, y + deep * 1.03 * c, z)], .013, 4, ROPE, bone)


def load(m):
    # Everybody's: sacks, a rolled carpet, somebody's candlestick, and the ledger it is all written in.
    bundle(m, (0, .330, 1.000), .200, .150, .260, lambda band, a: SACK_LIGHT if round(a) % 2 else SACK, 'load')
    bundle(m, (.035, .330, 1.250), .170, .135, .230, lambda band, a: SIDE, 'load', turn=.2)
    bundle(m, (-.030, .320, 1.440), .120, .105, .160, lambda band, a: SACK_DARK if round(a) % 2 else SACK, 'load', turn=-.3)
    m.tube([(-.300, .300, 1.135), (.300, .330, 1.130)], [.066, .066], 9, lambda band, a: PAPER_DARK if round(a * 1.6) % 2 else SACK_DARK, 'load', caps=(True, True))
    for s in (-1, 1):
        m.tube([(.180 * s, .310, 1.133), (.205 * s, .311, 1.133)], [.073, .073], 9, SIDE, 'load')
    m.box((.215, .330, 1.330), (.060, .170, .220), LEATHER_DARK, 'load', turn=(0, 10, 8))
    m.box((.226, .330, 1.332), (.046, .156, .204), PAPER, 'load', turn=(0, 10, 8))
    m.tube([(-.190, .330, 1.230), (-.215, .335, 1.440)], [.016, .013], 5, PEWTER, 'load')
    m.upright([(1.438, .044, .044, -.216, .335), (1.452, .050, .050, -.216, .335), (1.460, .018, .018, -.216, .335)], 8, PEWTER, 'load', caps=(True, True))
    for s in (-1, 1):
        m.tube([(.130 * s, .200, 1.290), (.160 * s, .080, 1.402), (.160 * s, -.080, 1.376), (.160 * s, -.168, 1.230), (.165 * s, -.130, 1.040), (.150 * s, .160, .920)], .024, 5, LEATHER, 'chest')


def slips(m):
    """What it is, each on a slip of its own, pinned wherever there was room."""
    for k, (x, y, z, bone, tilt, wide) in enumerate(((-.050, -.196, .900, 'hips', -8, .072), (.090, -.214, .840, 'skirt_F', 10, .064), (-.120, -.232, .740, 'skirt_F', 16, .060),
                                                    (.250, -.100, .800, 'skirt_L', -8, .060), (-.262, -.080, .820, 'skirt_R', 12, .060), (.160, .485, 1.260, 'load', 6, .070), (-.120, .492, 1.010, 'load', -10, .080), (.080, .490, .960, 'load', 14, .066))):
        away = math.degrees(math.atan2(y, x)) + 90 if abs(x) > .2 else 0
        m.box((x, y, z), (wide, .010, .110), PAPER if k % 3 else PAPER_DARK, bone, turn=(-8 if y < 0 else 0, tilt, away))
        out = Vec(x, y)
        m.box((x + out[0] * .008, y + out[1] * .008, z + .010), (wide * .6, .006, .007), INK, bone, turn=(-8 if y < 0 else 0, tilt, away))
        m.box((x + out[0] * .008, y + out[1] * .008, z - .014), (wide * .7, .006, .007), INK, bone, turn=(-8 if y < 0 else 0, tilt, away))
        m.box((x + out[0] * .010, y + out[1] * .010, z + .046), (.020, .012, .020), WAX, bone, turn=(0, 45, away))


def Vec(x, y):
    long = math.hypot(x, y) or 1
    return x / long, y / long


def bell(m):
    m.upright([(1.330, .100, .098), (1.345, .120, .118), (1.372, .116, .114), (1.380, .090, .088)], 12, LEATHER, 'chest')
    m.upright([(1.290, .012, .012, 0, -.182), (1.276, .036, .034, 0, -.184), (1.220, .046, .044, 0, -.186), (1.185, .062, .058, 0, -.188), (1.190, .044, .042, 0, -.188)], 9, BRASS, 'bell')
    m.upright([(1.196, .014, .014, 0, -.188), (1.172, .020, .020, 0, -.188), (1.158, .006, .006, 0, -.188)], 6, IRON, 'bell', caps=(True, True))
    m.tube([(0, -.130, 1.340), (0, -.176, 1.312), (0, -.182, 1.285)], .010, 4, LEATHER, 'bell')


def crook(m):
    # The herdsman's crook they drove him with. He kept it.
    m.tube([(X, Y, .060), (X, Y, .110), (X, Y, .800), (X, Y, 1.560), (X, Y - .030, 1.700), (X, Y - .110, 1.800), (X, Y - .210, 1.790), (X, Y - .260, 1.700), (X, Y - .235, 1.620), (X, Y - .170, 1.600)],
           [.020, .030, .027, .025, .026, .027, .026, .024, .020, .010], 7, lambda band, a: IRON if band < 1 else HORN_DARK if band > 3 else WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, .980), (X, Y, 1.090)], .038, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.520), (X, Y, 1.580)], .034, 7, SIDE, 'tool')
    for k, (dy, z) in enumerate(((.030, 1.470), (-.024, 1.430))):
        m.box((X + .012, Y + dy, z), (.008, .060, .100), PAPER if k else PAPER_DARK, 'tool', turn=(12 * (1 - 2 * k), 0, 0))


r = Reach(EXTRA)


def P(body, right, tool=(0, 0, 0), left=None, ears=0, load=0, bell=0, **more):
    return mix(r(body, right=right, tool=tool, left=left, **more), {'ear_L': (0, 0, ears), 'ear_R': (0, 0, -ears), 'load': (load, 0, 0), 'bell': (bell, 0, 0)})


ON = lambda z: ('tool', (X, Y, z))
BENT = {'spine': (10, 0, 0), 'chest': (8, 0, -6), 'head': (-14, 0, 8), 'thigh_L': (-20, -6, 0), 'shin_L': (30, 0, 0), 'foot_L': (-10, 0, 0), 'thigh_R': (-10, 6, 0), 'shin_R': (30, 0, 0), 'foot_R': (-20, 0, 0), 'at': (0, .02, -.04)}
HOLD = P(BENT, (-.50, -.32, 1.02), (2, -4, 0), (.40, -.24, .92))
CARRY = P({'spine': (8, 0, 0), 'chest': (4, 0, 0), 'head': (-8, 0, 0)}, (-.50, -.24, 1.02), (26, -8, 0), ears=14, load=4)
BUTT = {'spine': (34, 0, 0), 'chest': (26, 0, 0), 'head': (28, 0, 0), 'thigh_L': (-58, -4, 0), 'shin_L': (40, 0, 0), 'thigh_R': (40, 4, 0), 'shin_R': (20, 0, 0), 'foot_R': (26, 0, 0), 'at': (0, -.02, -.10), 'skirt_B': (20, 0, 0)}
OPEN = {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .015)}

ALL = [
    moves.idle(HOLD, glance=12, seconds=3.0, veer={'ear_L': 10, 'ear_R': 6}, sway={'load': 1.5, 'bell': 5}),
    moves.run(CARRY, seconds=17 / 30, lean=.8, reach=1.05, bob=.06, sway={'ear_L': 0, 'load': 4, 'bell': 16}),
    moves.act('attack', (0, HOLD), (.167, P(mix(moves.BACK, {'spine': (-2, 0, 0), 'chest': (-6, 0, -28), 'head': (2, 0, 22)}), (-.50, -.02, 1.24), (-30, -18, 0), (.42, -.30, 1.02), load=-4)), (.267, P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (8, 0, 20), 'head': (-14, 0, -16)}), (-.20, -.58, 1.10), (70, 0, 8), (.46, -.02, 1.02), 16, 8, 20)),
              (.4, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (6, 0, 26), 'head': (-12, 0, -20)}), (-.14, -.54, 1.00), (84, 0, 18), (.46, .0, 1.0), 6, 2)), (.76, mix(HOLD, {'load': (-3, 0, 0)})), (1.0667, HOLD)),
    # Q: with everything there is behind it.
    moves.act('q', (0, P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (8, 0, 0), 'head': (16, 0, 0), 'at': (0, .04, .06)}), (-.50, .02, .98), (50, -16, 0), (.46, .06, .96), 20, -6)), (.0833, P(mix(BUTT, {'at': (0, .06, .03)}), (-.48, .10, .90), (70, -16, 0), (.46, .12, .90), 40, 6, -10)),
              (.1667, P(BUTT, (-.46, .14, .84), (80, -14, 0), (.44, .16, .84), 50, 16, 20)), (.3333, P(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (-4, 0, 0), 'head': (-20, 0, 0)}), (-.50, -.10, .98), (30, -10, 0), (.44, -.06, .96), -10, -10, -20)), (.7667, HOLD)),
    # W: give it here.
    moves.act('w', (0, P(mix(moves.STEP, {'chest': (0, 0, -16), 'head': (-4, 0, 12)}), (-.52, -.14, 1.02), (6, -8, 0), (.24, -.62, 1.16))), (.1667, P(mix(moves.BACK, {'spine': (6, 0, 0), 'chest': (6, 0, 14), 'head': (14, 0, -10)}), (-.50, -.24, 1.02), (4, -6, 0), (.06, -.26, 1.12), 20, 10, 14)),
              (.3667, P(mix(BENT, {'spine': (6, 0, 0), 'at': (0, 0, -.03)}), (-.48, -.30, 1.00), (4, -4, 0), (.10, -.26, 1.06), 10, 6)), (.8, HOLD)),
    # E: the staff down, and it comes up out of the stones.
    moves.act('e', (0, P(mix(OPEN, moves.BACK), (-.36, -.30, 1.34), (-4, 0, 0), ON(1.30), 0, -6)), (.2, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (10, 0, 0), 'head': (-16, 0, 0), 'at': (0, 0, .06)}), (-.28, -.50, .90), (8, 0, 0), ON(1.14), 24, 12, 24)),
              (.4333, P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (8, 0, 0), 'head': (-14, 0, 0), 'at': (0, 0, .08)}), (-.28, -.50, .92), (6, 0, 0), ON(1.14), 6, 4)), (.8333, HOLD)),
    # R: all of it, all at once; and he straightens his back.
    moves.act('r', (0, P(mix(BENT, {'spine': (10, 0, 0), 'head': (14, 0, 0)}), (-.44, -.32, .98), (8, 0, 0), (.36, -.30, .94), 20, 10)), (.2, P(mix(OPEN, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-14, 0, 0), 'at': (0, 0, .03)}), (-.58, -.22, 1.40), (-4, -16, 0), (.58, -.22, 1.40), -16, -16, -24)),
              (.6333, P(mix(OPEN, {'head': (-12, 0, 0)}), (-.58, -.24, 1.34), (-2, -14, 0), (.58, -.24, 1.34), -8, -6, 14)), (1.2667, HOLD)),
    moves.stunned(P({}, (-.46, -.26, .92), (20, 6, 0), (.38, -.20, .86), 30, 6), sway={'load': 4, 'bell': 20}),
    moves.claim((-.48, -.36, .82), r, tool=(8, -6, 0)),
    # Home: he reads one of them, and folds it up again.
    moves.recall(P(mix(BENT, {'head': (24, 0, -12)}), (-.52, -.26, 1.02), (0, -4, 0), (.04, -.38, 1.16)), sway={'load': 1.5, 'bell': 5}),
    moves.death(HOLD, P({}, (-.46, -.36, .80), (24, 6, 0), (.40, -.22, .82), 20, 10, 20), P({}, (-.42, -.42, 1.06), (70, 0, 0), (.34, -.40, 1.0), 20, 14)),
]

if __name__ == '__main__':
    rig, body = people.make('Capel', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1417), ('attack', .167), ('attack', .267), ('q', .1667), ('w', 0), ('w', .1667), ('e', .2), ('r', .2), ('recall', 0), ('claim', 0), ('death', 1.3)])
