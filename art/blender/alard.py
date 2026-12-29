"""Alard, the Fisherman (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/alard.py -- <folder for pictures and the game's file> [--film]

A heron out of the margin of a psalter, from under the words about the great waters. The sea went out when the king died and
has not come in; he stands where it stood, twice a day the tide turns in him all the same, and he casts by it.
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
from people import IRON, LEATHER_DARK, PEWTER, SIDE, WOOD
from reach import Reach

FEATHER, FEATHER_LIGHT, FEATHER_DARK, WHITE, BLACK, BILL, BILL_DARK, SHANK, SMOCK, SMOCK_LIGHT, SMOCK_DARK, NET, WICKER, WICKER_LIGHT, FISH, FISH_LIGHT, CORK = '#7E8A92', '#A4AEB2', '#525C66', '#E2E0D6', '#24262C', '#C89A4C', '#8E6A34', '#8A7A4A', '#8C7C5E', '#AC9A78', '#5E523E', '#B8A67E', '#94744A', '#B89460', '#7C8A8C', '#C4CCCA', '#B07A4C'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('line', (X, Y - .270, 2.010), (X, Y - .300, 1.50), 'tool'), ('net', (.150, .160, 1.200), (.200, .260, .760), 'chest'), ('fish', (.250, -.100, .900), (.250, -.100, .62), 'hips')] + beasts.TUFT


def model():
    m = hc.Model(seed=317)
    beasts.wading(m, SHANK, SMOCK_DARK, thick=1.06)
    people.trunk(m, SMOCK, SMOCK_LIGHT, front=FEATHER_LIGHT, wide=1.06, deep=1.10)
    people.coat(m, SMOCK, SIDE, SMOCK_DARK, hem=.520, wide=.275, gap=.36, folds=6, waist=.170)
    for side in (1, -1):
        s = '_L' if side > 0 else '_R'
        people.arm(m, side, SMOCK, SIDE, FEATHER_DARK, wide=1.02, bell=1.22)
        # Quills along the arm: three long ones hang from the elbow.
        for k in range(3):
            x, y, z = (.300 + .022 * k) * side, .050 - .026 * k, 1.055 - .052 * k
            m.loft([((x, y, z), (.010, 0, 0), (0, .020, 0)), ((x + .016 * side, y + .070, z - .100), (.009, 0, 0), (0, .034, .012)), ((x + .030 * side, y + .130, z - .235 + .03 * k), (.008, 0, 0), (0, .030, .014)), ((x + .036 * side, y + .160, z - .320 + .03 * k), (.004, 0, 0), (0, .006, .004))], 5,
                   FEATHER_DARK if k % 2 else FEATHER, 'forearm' + s, caps=(True, True))
    people.mantle(m, FEATHER_DARK, reach=.360, drop=1.100, segs=22, points=.075)
    people.mantle(m, FEATHER_DARK, reach=.285, drop=1.215, segs=22, points=.070, colour=FEATHER)
    beasts.heron(m, FEATHER, WHITE, BLACK, BILL, BILL_DARK)
    hat(m)
    tail(m)
    people.belt(m, LEATHER_DARK, PEWTER, z=.950)
    net(m)
    creel(m)
    rod(m)
    return m


def hat(m):
    # A straw hat with corks round it, tied on at the back of a head it was never made for.
    m.upright([(1.812, .100, .108, 0, .006), (1.806, .170, .180, 0, .012), (1.816, .182, .192, 0, .012), (1.826, .160, .170, 0, .012), (1.832, .096, .104, 0, .010)], 16, lambda band, a: WICKER if band != 1 else WICKER_LIGHT, 'head')
    m.upright([(1.824, .098, .106, 0, .010), (1.852, .096, .104, 0, .012)], 12, SIDE, 'head')
    m.upright([(1.850, .090, .098, 0, .012), (1.905, .078, .084, 0, .018), (1.925, .040, .044, 0, .020), (1.928, .006, .006, 0, .020)], 12, lambda band, a: WICKER_LIGHT if round(a * 3) % 2 else WICKER, 'head')
    for k in range(5):
        a = FRONT + .55 + k * (2 * math.pi - 1.1) / 4
        x, y = .172 * math.cos(a), .012 + .182 * math.sin(a)
        m.tube([(x, y, 1.812), (x * 1.02, y * 1.02, 1.775)], .0045, 3, NET, 'head')
        m.tube([(x * 1.02, y * 1.02, 1.778), (x * 1.02, y * 1.02, 1.742)], .015, 6, CORK, 'head')


def tail(m):
    for k in range(5):
        a = (k - 2) * .20
        m.loft([((.030 * (k - 2), .130, .930), (.030, 0, 0), (0, .008, .010)), ((.044 * (k - 2), .230, .840), (.040, 0, 0), (0, .008, .008)), ((.044 * (k - 2) + .10 * a, .340, .700 + .02 * abs(k - 2)), (.034, 0, 0), (0, .008, .006)), ((.044 * (k - 2) + .15 * a, .390, .640 + .03 * abs(k - 2)), (.008, 0, 0), (0, .004, .002))], 5,
               FEATHER_DARK if k % 2 else FEATHER, {'hips': .4, 'skirt_B': .6}, caps=(True, True))


def net(m):
    # Folded over the left shoulder and down the back, with lead along its foot: cloth of his side's colour is knotted into it.
    hang = lambda p: 'net' if p.z < 1.26 else 'chest'
    for k in range(5):
        x = .060 + .042 * k
        m.tube([(x, -.150 - .006 * k, 1.060 + .02 * k), (x + .010, -.172, 1.200), (x + .016, -.110, 1.330), (x + .020, .020, 1.372), (x + .022, .130, 1.320), (x + .026, .205, 1.140), (x + .030, .255, .930 - .02 * k), (x + .032, .280, .760 - .03 * (k % 2))], [.014, .021, .023, .023, .023, .024, .024, .014], 5,
               SIDE if k in (1, 3) else NET, hang, caps=(True, True))
        m.tube([(x + .032, .284, .770 - .03 * (k % 2)), (x + .032, .288, .725 - .03 * (k % 2))], .017, 5, IRON, 'net')
    for z, y in ((.880, .272), (1.010, .246), (1.150, .212)):  # what ties the folds across
        m.tube([(.066, y - .008, z), (.165, y + .022, z - .018), (.268, y - .006, z)], .009, 4, NET, 'net')


def creel(m):
    x, y, z = -.232, -.020, .800
    m.upright([(z - .120, .058, .088, x, y), (z - .108, .078, .116, x, y), (z + .020, .084, .126, x, y), (z + .088, .062, .100, x, y), (z + .096, .072, .110, x, y), (z + .112, .040, .070, x, y)], 10, lambda band, a: SIDE if band == 3 else WICKER if (round(a * 3) + band) % 2 else WICKER_LIGHT, 'hips', caps=(True, True))
    m.tube([(x + .020, y - .060, z + .100), (-.060, -.142, 1.090), (.060, -.150, 1.215), (.128, -.095, 1.340)], .014, 4, LEATHER_DARK, ['hips', 'spine', 'chest', 'chest'])
    # The last two fish anybody took here, on a string at his left. They are not getting any fresher.
    for k in range(2):
        fx, fy, fz = .238 + .030 * k, -.110 + .052 * k, .905 - .025 * k
        m.tube([(fx - .030, fy, fz + .010), (fx, fy, fz)], .006, 4, NET, 'hips')
        m.loft([((fx, fy, fz), (.010, 0, 0), (0, .014, 0)), ((fx, fy, fz - .055), (.018, 0, 0), (0, .036, 0)), ((fx, fy, fz - .130), (.018, 0, 0), (0, .040, 0)), ((fx, fy, fz - .210), (.008, 0, 0), (0, .014, 0)), ((fx, fy, fz - .250), (.005, 0, 0), (0, .046, 0))], 7, lambda band, a: FISH_LIGHT if math.sin(a) < 0 else FISH, 'fish', caps=(True, True))


def rod(m):
    # Ash and whalebone, bowed by a weight that is not there, a reel, and a hook at the end of the line.
    m.tube([(X, Y + .010, .560), (X, Y + .008, .590), (X, Y, .800), (X, Y, 1.200), (X, Y - .030, 1.560), (X, Y - .110, 1.830), (X, Y - .270, 2.010)], [.020, .027, .022, .020, .015, .011, .006], 7, lambda band, a: IRON if band < 1 else LEATHER_DARK if band == 1 else WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, 1.000), (X, Y, 1.120)], .031, 7, SIDE, 'tool')
    for dy in (-.030, .030):
        m.loft([((X + .045 + dy, Y, .905), (0, .052, 0), (0, 0, .052)), ((X + .055 + dy, Y, .905), (0, .052, 0), (0, 0, .052))], 10, IRON, 'tool', caps=(True, True))
    m.tube([(X + .018, Y, .905), (X + .082, Y, .905)], .034, 8, NET, 'tool')
    m.box((X + .096, Y - .036, .905), (.026, .018, .018), WOOD, 'tool')
    m.tube([(X + .040, Y - .030, .930), (X + .008, Y - .024, 1.250), (X + .004, Y - .050, 1.580), (X + .002, Y - .124, 1.836), (X, Y - .274, 2.012)], .0035, 3, WHITE, 'tool')
    m.tube([(X, Y - .272, 2.012), (X, Y - .290, 1.760), (X, Y - .300, 1.560)], .0035, 3, WHITE, 'line')
    m.upright([(1.700, .004, .004, X, Y - .294), (1.715, .018, .018, X, Y - .294), (1.745, .024, .024, X, Y - .293), (1.775, .014, .014, X, Y - .291), (1.790, .004, .004, X, Y - .290)], 8, lambda band, a: SIDE if band < 2 else WHITE, 'line')
    m.tube([(X, Y - .300, 1.565), (X, Y - .302, 1.510), (X, Y - .322, 1.482), (X, Y - .346, 1.492), (X, Y - .350, 1.520)], [.007, .007, .007, .006, .002], 5, PEWTER, 'line')


r = Reach(EXTRA)


def P(body, right, tool, left=None, line=(0, 0, 0), net=0, fish=0, tuft=0, **more):
    return mix(r(body, right=right, tool=tool, left=left, line=line, **more), {'net': (net, 0, 0), 'fish': (fish, 0, 0), 'tuft': (tuft, 0, 0)})


STILL = {'thigh_L': (-6, -4, 0), 'shin_L': (8, 0, 0), 'thigh_R': (2, 4, 0), 'shin_R': (4, 0, 0)}
ONE_LEG = {'thigh_L': (-58, -4, 0), 'shin_L': (104, 0, 0), 'foot_L': (30, 0, 0), 'hips': (0, -3, 0), 'at': (-.05, 0, 0)}
HOLD = P(mix(STILL, {'chest': (4, 0, -8), 'head': (4, 0, 8)}), (-.46, -.28, 1.00), (22, -8, 0), (.36, -.26, .98))
CARRY = P({'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (-4, 0, 0)}, (-.46, -.20, 1.02), (50, -14, 0), line=(-24, 0, 0), net=12, tuft=-16)
CAST = lambda chest, right, tool, line, **more: P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (6, 0, chest), 'head': (-8, 0, -chest * .85)}), right, tool, (.42, .00, 1.06), line, 8, 10, **more)
DRAWN = P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-6, 0, -22), 'head': (8, 0, 18)}), (-.40, .02, 1.42), (-54, -8, 0), (.40, -.30, 1.10), (70, 0, 0), -6, tuft=10)
NETS = lambda chest, right, left, **more: P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, chest), 'head': (-10, 0, -chest * .8)}), right, (30, -26, 0), left, (-6, 0, 0), **more)
WADE = {'spine': (20, 0, 0), 'chest': (6, 0, 0), 'head': (-22, 0, 0), 'thigh_L': (-72, 0, 0), 'shin_L': (58, 0, 0), 'thigh_R': (34, 0, 0), 'shin_R': (18, 0, 0), 'cape': (26, 0, 0), 'skirt_B': (20, 0, 0), 'at': (0, 0, .02)}

ALL = [
    # He stands as herons do: on one leg, for as long as it takes.
    moves.idle(mix(HOLD, ONE_LEG), glance=5, seconds=3.2, sway={'line': 5, 'fish': 3, 'tuft': 2}),
    moves.run(CARRY, seconds=.6, lean=.9, reach=1.12, bob=.055, free_left=True, sway={'line': 12, 'net': 6, 'fish': 14, 'tuft': 6}),
    moves.act('attack', (0, HOLD), (.167, DRAWN), (.267, CAST(16, (-.22, -.62, 1.18), (62, 0, 4), (-64, 0, 0), tuft=-14)), (.4, CAST(20, (-.20, -.60, 1.10), (76, 0, 6), (-20, 0, 0), tuft=-4)), (.75, mix(HOLD, {'line': (16, 0, 0)})), (1.0667, HOLD)),
    # Q: the net off his shoulder, open in the air.
    moves.act('q', (0, NETS(30, (-.48, -.20, 1.02), (.30, .16, 1.26), net=-10)), (.1333, NETS(-6, (-.52, -.10, 1.04), (.36, -.52, 1.52), net=24, tuft=-8)), (.2, NETS(-24, (-.54, -.04, 1.02), (.10, -.72, 1.24), net=30, fish=16, tuft=-16)), (.3667, NETS(-30, (-.54, -.02, 1.0), (.02, -.62, 1.04), net=6)), (.8667, HOLD)),
    # W: he looks up, and it turns.
    moves.act('w', (0, P(mix(STILL, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-22, 0, 0)}), (-.44, -.30, 1.02), (16, -6, 0), (.40, -.44, 1.16), (0, 0, 0), tuft=14)), (.1333, P(mix(STILL, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-26, 0, 0), 'at': (0, 0, .03)}), (-.46, -.28, 1.06), (10, -8, 0), (.46, -.36, 1.46), (10, 0, 0), tuft=20)),
              (.3333, P(mix(STILL, {'chest': (0, 0, -20), 'head': (-10, 0, 12)}), (-.48, -.24, 1.02), (18, -10, 0), (.10, -.44, 1.34), (-10, 0, 0))), (.7667, HOLD)),
    # E: two long steps through water nobody else sees.
    moves.act('e', (0, P(WADE, (-.44, -.34, 1.16), (60, -10, 0), (.44, -.24, 1.20), (-30, 0, 0), 14, 14, -20)), (.1333, P(mix(WADE, {'thigh_L': (30, 0, 0), 'thigh_R': (-70, 0, 0), 'shin_R': (40, 0, 0), 'shin_L': (-20, 0, 0), 'at': (0, 0, .03)}), (-.46, -.28, 1.12), (56, -10, 0), (.44, -.20, 1.16), (-20, 0, 0), 10, 8, -14)), (.3, P(mix(moves.CROUCH, {'at': (0, 0, .09)}), (-.46, -.28, 1.0), (36, -8, 0), (.42, -.26, 1.02), (10, 0, 0), -4)), (.7, HOLD)),
    # R: all of it comes in at once, and he is the only one who knew.
    moves.act('r', (0, HOLD), (.2, P(mix(moves.BACK, {'spine': (-10, 0, 0), 'chest': (-14, 0, 0), 'head': (-14, 0, 0), 'at': (0, 0, .05)}), (-.48, .06, 1.50), (-44, -10, 0), (.48, .06, 1.50), (60, 0, 0), -10, -10, 24)),
              (.3, P(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (16, 0, 0), 'head': (-26, 0, 0)}), (-.30, -.64, 1.12), (74, 0, 6), (.30, -.66, 1.12), (-66, 0, 0), 26, 20, -26)),
              (.6, P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (12, 0, 0), 'head': (-22, 0, 0)}), (-.32, -.60, 1.04), (80, 0, 8), (.36, -.58, 1.02), (-20, 0, 0), 8, -8, -8)), (1.2667, HOLD)),
    moves.stunned(P({}, (-.42, -.22, .90), (46, 0, 0), (.36, -.20, .90)), sway={'line': 16, 'fish': 8, 'tuft': 10}),
    moves.claim((-.46, -.36, .78), r, tool=(20, -8, 0)),
    moves.recall(P(mix(STILL, {'spine': (4, 0, 0), 'chest': (8, 0, 0), 'head': (22, 0, 0)}), (-.34, -.38, 1.00), (40, 6, 0), (-.24, -.40, .92), (-10, 0, 0)), sway={'line': 4, 'fish': 3, 'tuft': 2}),
    moves.death(HOLD, P({}, (-.42, -.28, .86), (56, 0, 0), (.36, -.22, .86), (-20, 0, 0)), P({}, (-.42, -.42, 1.08), (76, 0, 0), (.34, -.40, 1.0), (-40, 0, 0), 10, 20)),
]

if __name__ == '__main__':
    rig, body = people.make('Alard', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .1333), ('q', .2), ('w', .1333), ('e', 0), ('r', .2), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
