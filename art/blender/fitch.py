"""Fitch, the Firework-maker (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/fitch.py -- <folder for pictures and the game's file> [--film]

He was let into the cellars to make one evening of fireworks for the king's birthday. There was no birthday after that, and
the cellars are still half full.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

SKIN, SKIN_LIGHT, SKIN_DARK, NAIL = '#A08A52', '#C2AC76', '#4C3C22', '#C9BE98'
APRON, APRON_LIGHT, APRON_DARK, SOOT, SHIRT, PAPER, PAPER_LIGHT, GLASS, BRASS, CORD, STICK = '#6E4A2C', '#8E6440', '#46301C', '#2E2A28', '#8C8068', '#B09468', '#D8C294', '#4E6A62', '#A88848', '#C8B88C', '#9A7A4C'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('match', (-X, Y, .80), (-X, Y, 1.10), 'hand_L'), ('rockets', (0, .160, 1.000), (0, .260, 1.500), 'chest')] + goblins.EARS


def model():
    m = hc.Model(seed=337)
    people.legs(m, SOOT, SKIN, thick=.86, heel=False)
    goblins.feet(m, SKIN, NAIL)
    people.trunk(m, SHIRT, SHIRT, front=APRON_LIGHT, wide=1.02, deep=1.02)
    people.coat(m, SOOT, SIDE, APRON_DARK, hem=.520, wide=.300, gap=.80, folds=7, waist=.186)
    for side in (1, -1):
        people.arm(m, side, SHIRT, LEATHER, SKIN, wide=1.0, top=.70, fingers=SKIN)
        s = '_L' if side > 0 else '_R'
        m.tube([(.335 * side, -.035, .975), (.372 * side, -.098, .868)], [.074, .086], 8, LEATHER, 'forearm' + s)  # gauntlets, singed
    apron(m)
    people.mantle(m, APRON_DARK, reach=.335, drop=1.125, segs=18, points=.07)
    m.upright([(1.310, .130, .124), (1.340, .164, .156), (1.385, .150, .144), (1.394, .104, .100)], 14, SIDE, 'chest')
    goblins.head(m, SKIN, SKIN_LIGHT, SKIN_DARK, wide=1.04, nose=.95, ear=1.10, droop=-.10, grin=1.4)
    cap(m)
    rockets(m)
    fork(m)
    linstock(m)
    return m


def apron(m):
    m.loft([((0, -.150, 1.270), (.110, 0, 0), (0, .012, 0)), ((0, -.176, 1.100), (.140, 0, 0), (0, .014, 0)), ((0, -.172, .960), (.170, 0, 0), (0, .014, 0)), ((0, -.200, .740), (.190, 0, 0), (0, .014, 0)), ((0, -.230, .500), (.170, 0, 0), (0, .012, 0))], 8,
           lambda band, a: APRON if band % 2 else APRON_LIGHT, ['chest', 'spine', 'hips', {'hips': .4, 'skirt_F': .6}, 'skirt_F'], caps=(True, True))
    m.upright([(.925, .176, .156, 0, 0), (.930, .190, .176, 0, -.004), (.978, .184, .170, 0, -.004), (.984, .164, .148, 0, 0)], 14, SIDE, 'hips')
    for k in range(5):  # what is to go off next, in his belt
        x = -.110 + .055 * k
        m.tube([(x, -.186, .885), (x, -.196, 1.000)], [.019, .019], 6, (PAPER, SIDE)[k % 2], 'hips', caps=(True, True))
        m.tube([(x, -.196, 1.000), (x + .010, -.204, 1.030)], .005, 3, CORD, 'hips')
    m.box((.060, -.204, .640), (.110, .016, .090), APRON_DARK, 'skirt_F', turn=(6, 0, 4))
    m.box((-.075, -.232, .560), (.060, .012, .050), SOOT, 'skirt_F', turn=(6, 0, -14))  # a hole


def cap(m):
    # A leather skullcap with its brim burnt off, and two smoked glasses pushed up on it.
    m.upright([(1.690, .206, .192, 0, .014), (1.720, .204, .192, 0, .014), (1.780, .168, .162, 0, .018), (1.825, .090, .088, 0, .020), (1.835, .010, .010, 0, .020)], 14, lambda band, a: APRON_DARK if round(a * 1.9) % 3 == 0 else LEATHER, 'head')
    m.upright([(1.700, .212, .198, 0, .014), (1.732, .210, .196, 0, .014)], 14, SIDE, 'head')
    for s in (-1, 1):
        m.loft([((.072 * s, -.160, 1.750), (.050, 0, 0), (0, .026, .044)), ((.074 * s, -.198, 1.768), (.054, 0, 0), (0, .028, .046))], 9, BRASS, 'head', caps=(True, False))
        m.loft([((.074 * s, -.194, 1.766), (.045, 0, 0), (0, .024, .039)), ((.074 * s, -.204, 1.772), (.030, 0, 0), (0, .016, .026))], 9, GLASS, 'head', caps=(True, True))
    m.tube([(-.030, -.190, 1.756), (.030, -.190, 1.756)], .009, 4, BRASS, 'head')
    for k in range(4):  # what hair is left smokes
        a = 1.0 + .38 * k
        m.tube([(.110 * math.cos(a), .020 + .150 * math.sin(a), 1.720), (.160 * math.cos(a), .020 + .235 * math.sin(a), 1.760 + .02 * (k % 2)), (.170 * math.cos(a), .020 + .270 * math.sin(a), 1.830)], [.014, .011, .003], 4, SOOT, 'head')


def rocket(m, x, y, z, long, thick, colour, bone, lean=0, stick=.40):
    """Upright: a paper case with a pointed nose, a fuse, and the stick it flies by."""
    tip = lambda up: (x + math.sin(lean) * up, y, z + math.cos(lean) * up)
    m.tube([tip(0), tip(long)], [thick, thick], 7, lambda band, a: colour, bone, caps=(True, True))
    m.tube([tip(long * .35), tip(long * .50)], [thick * 1.10, thick * 1.10], 7, PAPER_LIGHT, bone)
    m.tube([tip(long - .004), tip(long + thick * 1.5), tip(long + thick * 3.2)], [thick * 1.32, thick * .8, .003], 7, SOOT if colour != PAPER else SIDE, bone, caps=(True, True))
    m.tube([(x + thick * 1.1, y, z + long * .7), (x + thick * 1.1 - math.sin(lean) * stick, y, z - stick)], .006, 3, STICK, bone)


def rockets(m):
    # As many as he can carry, in a basket that was meant for bread.
    m.upright([(.880, .120, .092, 0, .230), (.900, .134, .104, 0, .230), (1.080, .146, .112, 0, .236), (1.250, .156, .122, 0, .240), (1.270, .150, .116, 0, .240), (1.250, .138, .104, 0, .240)], 12, lambda band, a: STICK if (round(a * 2) + band) % 2 else LEATHER, 'rockets', caps=(True, False))
    m.upright([(1.170, .162, .126, 0, .238), (1.215, .166, .130, 0, .239)], 12, SIDE, 'rockets')
    for k, (dx, dy, up, lean, colour) in enumerate(((-.105, .02, .30, -.24, SIDE), (-.045, .05, .40, -.08, PAPER), (.030, .04, .34, .05, SIDE), (.095, .01, .42, .20, PAPER), (-.060, -.04, .24, -.12, PAPER), (.050, -.04, .22, .12, SIDE))):
        rocket(m, dx, .238 + dy, 1.250 + up * .30, .190, .030, colour, 'rockets', lean, stick=.16)
    for s in (-1, 1):
        m.tube([(.120 * s, .150, 1.220), (.140 * s, .060, 1.375), (.140 * s, -.080, 1.350), (.130 * s, -.160, 1.200), (.150 * s, -.060, 1.000), (.120 * s, .140, .930)], .019, 4, LEATHER_DARK, 'chest')


def fork(m):
    # A crutch to lay a rocket in and point it with: it was half of a rake.
    m.tube([(X, Y, .520), (X, Y, .560), (X, Y, .800), (X, Y, 1.300)], [.018, .026, .025, .022], 7, lambda band, a: IRON if band < 1 else WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, .990), (X, Y, 1.090)], .036, 7, SIDE, 'tool')
    for s in (-1, 1):
        m.tube([(X, Y, 1.270), (X + .062 * s, Y, 1.330), (X + .066 * s, Y, 1.440)], [.018, .016, .012], 5, IRON, 'tool')
    m.tube([(X, Y - .012, 1.300), (X, Y - .012, 1.420)], .010, 4, IRON, 'tool')
    rocket(m, X, Y, 1.320, .290, .044, SIDE, 'tool', stick=.10)


def linstock(m):
    # And what sets it off: a cord that has not gone out since that evening.
    x = -X
    m.tube([(x, Y, .640), (x, Y, .800), (x, Y, 1.080)], [.014, .017, .015], 6, WOOD, 'match', caps=(True, True))
    m.tube([(x, Y, 1.060), (x + .030, Y, 1.100), (x + .034, Y, 1.140), (x, Y, 1.160)], [.012, .012, .011, .010], 5, IRON, 'match')
    m.tube([(x, Y, .860), (x + .026, Y - .010, .930), (x - .022, Y - .010, 1.000), (x + .020, Y - .010, 1.080), (x + .006, Y - .004, 1.160), (x, Y, 1.205)], .010, 4, CORD, 'match')
    m.upright([(1.195, .014, .014, x, Y), (1.215, .024, .024, x, Y), (1.240, .018, .018, x, Y), (1.258, .003, .003, x, Y)], 6, LIGHT, 'match', caps=(True, True))


r = Reach(EXTRA)


def P(body, right, tool, left, match=(0, 0, 0), ear=(0, 0, 0), back=0, **more):
    return mix(r(body, right=right, tool=tool, left=left, match=match, **more), goblins.ears(*ear), {'rockets': (back, 0, 0)})


STOOP = mix(goblins.STOOP, {'chest': (0, 0, -10), 'head': (0, 0, 10)})
HOLD = P(STOOP, (-.50, -.30, .98), (16, -6, 0), (.44, -.28, .92), (24, 14, 0), (0, 0, 8))
CARRY = P(goblins.SCUTTLE, (-.48, -.22, 1.00), (50, -10, 0), (.44, -.18, .98), (10, 14, 0), (30, 0, 0), back=5)
AIMS = lambda chest, right, tool, left, match, low=0, ear=(10, 0, 0), back=0: P(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (2, 0, chest), 'head': (-8, 0, -chest * .8), 'at': (0, 0, low)}), right, tool, left, match, ear, back)
HOP = {'spine': (6, 0, 0), 'chest': (4, 0, 0), 'head': (-12, 0, 0), 'thigh_L': (-70, -14, 0), 'shin_L': (84, 0, 0), 'thigh_R': (-44, 14, 0), 'shin_R': (92, 0, 0), 'foot_R': (-20, 0, 0), 'at': (0, 0, .16)}
GLEE = {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .03)}

ALL = [
    moves.idle(HOLD, glance=22, seconds=2.4, veer={'ear_L': 10, 'ear_R': 14}, sway={'rockets': 1.5, 'match': 5}),
    moves.run(CARRY, seconds=13 / 30, lean=1.0, reach=1.12, bob=.06, free_left=False, sway={'ear_L': 10, 'ear_R': 10, 'rockets': 5}),
    # The match to the fuse, and look away.
    moves.act('attack', (0, HOLD), (.167, AIMS(14, (-.24, -.46, 1.10), (72, 0, 4), (.02, -.44, 1.14), (60, -30, 0), .01, (14, 0, 0))), (.267, AIMS(4, (-.24, -.44, 1.14), (78, 0, 2), (.20, -.30, 1.10), (20, 0, 0), 0, (44, 0, 0), 8)), (.4, AIMS(-6, (-.28, -.34, 1.22), (34, -4, 0), (.36, -.22, 1.04), (20, 14, 0), 0, (30, 0, 0), 4)), (.76, mix(HOLD, {'rockets': (-3, 0, 0)})), (1.0667, HOLD)),
    # Q: from the hip, and it hops along the ground.
    moves.act('q', (0, HOLD), (.1, AIMS(-20, (-.40, -.14, .92), (86, 0, 0), (.02, -.36, .96), (70, -30, 0), -.05)), (.2, AIMS(10, (-.24, -.56, .94), (94, 0, 0), (.30, -.26, 1.00), (20, 0, 0), -.05, (40, 0, 0), 8)), (.3667, AIMS(0, (-.30, -.40, 1.02), (70, 0, 0), (.38, -.24, 1.0), (20, 10, 0), -.01, (20, 0, 0))), (.7667, HOLD)),
    # W: new fuses, bitten to length.
    moves.act('w', (0, P(mix(STOOP, {'spine': (4, 0, 0), 'head': (8, 0, -4)}), (-.10, -.36, .98), (30, 0, 30), (.14, -.34, 1.02), (40, -20, 0), (0, 0, 10))), (.1333, P(mix(STOOP, {'head': (-6, 0, 10)}), (-.14, -.36, 1.26), (30, 0, 36), (.24, -.30, 1.06), (30, 0, 0), (-10, 0, 16))),
              (.3, P(mix(GLEE, moves.BACK), (-.46, -.30, 1.24), (6, -10, 0), (.44, -.28, 1.20), (0, 14, 0), (-14, 0, 18), back=-4)), (.7333, HOLD)),
    # E: one under himself.
    moves.act('e', (0, P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'head': (-12, 0, 0), 'at': (0, 0, .04)}), (-.46, -.20, .90), (40, -10, 0), (.24, -.30, .60), (150, 0, 0), (20, 0, 0))), (.1, P(HOP, (-.54, -.24, 1.22), (10, -30, 0), (.54, -.24, 1.22), (0, 30, 0), (50, 0, 0), back=-10)),
              (.2333, P(mix(HOP, {'at': (0, 0, -.06), 'head': (0, 0, 16)}), (-.52, -.24, 1.14), (16, -24, 0), (.52, -.24, 1.14), (0, 24, 0), (20, 0, 14), back=6)), (.3667, P(mix(moves.CROUCH, {'spine': (8, 0, 0), 'at': (0, 0, .06)}), (-.50, -.28, .98), (20, -10, 0), (.46, -.26, .96), (20, 14, 0), (-10, 0, 0), back=8)), (.7, HOLD)),
    # R: all of them.
    moves.act('r', (0, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .05)}), (-.42, -.30, .86), (40, 0, 0), (.20, -.10, 1.10), (-60, 0, 0), (30, 0, 0), back=10)), (.1333, P(mix(moves.CROUCH, {'spine': (16, 0, 0), 'head': (-12, 0, 20), 'at': (0, 0, .02)}), (-.44, -.26, .84), (44, 0, 0), (.26, .06, 1.26), (-80, 0, 0), (54, 0, 0), back=14)),
              (.2667, P(mix(GLEE, {'at': (0, 0, .05)}), (-.48, -.26, 1.50), (-6, -20, 0), (.50, -.24, 1.48), (-6, 20, 0), (-26, 0, 20), back=-14)), (.6667, P(mix(GLEE, {'chest': (0, 0, 12), 'at': (0, 0, -.02)}), (-.50, -.26, 1.42), (-4, -26, 0), (.50, -.24, 1.40), (-4, 26, 0), (-10, 0, 10), back=4)), (1.2667, HOLD)),
    moves.stunned(P({}, (-.44, -.22, .86), (34, 0, 0), (.38, -.20, .86), (40, 0, 0), (30, 30, 0)), sway={'ear_L': 16, 'ear_R': 12, 'rockets': 5}),
    moves.claim((-.46, -.36, .78), r, tool=(24, -8, 0), match=(20, 40, 0)),
    # Home: he blows on the match, so that it is not out when he comes back.
    moves.recall(P(mix(STOOP, {'spine': (-8, 0, 0), 'head': (10, 0, -8)}), (-.50, -.26, .98), (10, -6, 0), (.08, -.40, 1.10), (-20, -10, 0), (0, 0, 8)), sway={'ear_L': 6, 'ear_R': 8, 'rockets': 2}),
    moves.death(HOLD, P({}, (-.42, -.30, .80), (40, 0, 0), (.36, -.24, .84), (40, 0, 0), (40, 0, 0), back=8), P({}, (-.42, -.42, 1.04), (74, 0, 0), (.34, -.40, 1.0), (60, 0, 0), (50, 0, 0), back=14)),
]

if __name__ == '__main__':
    rig, body = people.make('Fitch', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1), ('attack', .167), ('attack', .267), ('q', .2), ('w', .1333), ('e', .1), ('r', .1333), ('r', .2667), ('recall', 0), ('claim', 0), ('death', 1.3)])
