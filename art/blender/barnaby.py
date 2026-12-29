"""Barnaby, the Ferryman (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/barnaby.py -- <folder for pictures and the game's file> [--film]

An otter out of the margin of the ferry's toll roll. When the river ran dry he put the boat on his back and walked: people
still want to get across, and he has found that it does not matter much across what.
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
from people import IRON, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

FUR, PALE, DARK, SKIN, SKIN_LIGHT, SKIN_DARK, WOOL, WOOL_DARK, PLANK, PLANK_LIGHT, PLANK_DARK, TAR, ROPE, BRASS = '#6E4E38', '#CDB692', '#32241C', '#B8924A', '#D2AE64', '#80622E', '#5C6660', '#3E4642', '#80664A', '#9C8060', '#5A4632', '#26221F', '#B49C70', '#B8924C'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('boat', (0, .220, 1.10), (0, .280, 1.60), 'chest'), ('lamp', (0, .330, 1.920), (0, .330, 1.80), 'boat'), ('purse', (-.240, -.100, .900), (-.240, -.100, .72), 'hips')] + beasts.OTTER_TAIL


def model():
    m = hc.Model(seed=331)
    people.legs(m, WOOL_DARK, FUR, thick=1.24, heel=False)
    beasts.paws(m, FUR, DARK, long=1.0, thick=1.24)
    for s in (-1, 1):
        m.tube([(.10 * s, -.010, .470), (.10 * s, -.002, .400)], [.088, .092], 8, WOOL, ['shin_L' if s > 0 else 'shin_R'] * 2)
    people.trunk(m, SKIN, SKIN_LIGHT, front=PALE, wide=1.44, deep=1.50)
    people.coat(m, SKIN, SIDE, SKIN_DARK, hem=.380, wide=.335, gap=.44, folds=6, waist=.240)
    for side in (1, -1):
        people.arm(m, side, SKIN, SIDE, FUR, wide=1.40, bell=1.10, top=.88)
    people.mantle(m, SKIN_DARK, reach=.400, drop=1.110, segs=20, points=.012)
    collar(m)
    beasts.otter(m, FUR, PALE, DARK)
    hat(m)
    beasts.otter_tail(m, FUR, DARK)
    belt(m)
    boat(m)
    pole(m)
    return m


def collar(m):
    m.upright([(1.340, .150, .144, 0, .002), (1.380, .172, .166, 0, .002), (1.420, .176, .170, 0, .004), (1.410, .146, .140, 0, .004)], 14, WOOL, 'chest')
    for z in (1.230, 1.130, 1.030):  # toggles of bone
        m.box((.010, -.196 - .02 * (1.23 - z) * 10 * .2, z), (.076, .024, .020), PALE, 'chest' if z > 1.16 else 'spine')


def hat(m):
    # An oilskin hat, long behind, so that what falls runs off.
    slope = lambda i, a: (1, (-.055 * max(0, math.sin(a)) if i in (1, 2) else 0) + .030 * max(0, -math.sin(a)) * (i in (1, 2)))
    m.upright([(1.640, .152, .158, 0, .012), (1.630, .245, .262, 0, .040), (1.644, .250, .268, 0, .040), (1.664, .160, .166, 0, .012)], 18, lambda band, a: SKIN_LIGHT if band == 1 else SKIN, 'head', shape=slope)
    m.upright([(1.655, .162, .168, 0, .010), (1.700, .160, .166, 0, .012)], 14, SIDE, 'head')
    m.upright([(1.698, .152, .158, 0, .012), (1.760, .132, .138, 0, .018), (1.796, .080, .086, 0, .022), (1.802, .010, .010, 0, .022)], 14, lambda band, a: SKIN_LIGHT if round(a * 2) % 3 == 0 else SKIN, 'head')


def belt(m):
    m.upright([(.905, .244, .228), (.914, .258, .242), (.958, .252, .236), (.966, .236, .220)], 14, ROPE, 'hips')
    m.tube([(.050, -.246, .930), (.070, -.268, .860), (.060, -.276, .780)], [.016, .018, .010], 5, ROPE, 'hips')
    # What he takes for it: a penny, from under the tongue or anywhere.
    x, y, z = -.250, -.105, .900
    m.upright([(z - .170, .030, .030, x, y), (z - .155, .058, .052, x, y), (z - .090, .060, .054, x, y), (z - .040, .028, .026, x, y), (z - .020, .036, .034, x, y)], 9, lambda band, a: LEATHER_DARK if band < 3 else SIDE, 'purse', caps=(True, True))
    for s in (-1, 1):  # a cork float at either hip
        m.upright([(.800, .036, .036, .262 * s, .060), (.815, .056, .056, .262 * s, .060), (.880, .056, .056, .262 * s, .060), (.895, .036, .036, .262 * s, .060)], 9, '#B07A4C', 'hips', caps=(True, True))


def boat(m):
    # A tarred cockle, bottom out, stem up over his head: its keel is what is seen of him from behind.
    y0 = .240
    stations = [(.330, .040, .020), (.420, .190, .075), (.620, .295, .135), (.900, .340, .165), (1.200, .335, .165), (1.480, .275, .135), (1.720, .165, .080), (1.860, .040, .020)]
    def hull(k, depth, inside=False):
        z, w, d = k
        n = 9
        return [(w * math.cos(math.pi * i / (n - 1)) * depth, y0 + (d * 1.25) * math.sin(math.pi * i / (n - 1)) * depth + (.012 if inside else 0) + .060 * ((z - 1.05) / .8) ** 2, z) for i in range(n)]
    rows = [[m._vert(p, 'boat') for p in hull(k, 1.0)] for k in stations]
    within = [[m._vert(p, 'boat') for p in hull(k, .90, False)] for k in stations]
    for i in range(len(rows) - 1):
        for j in range(8):
            strake = min(j, 7 - j)
            m._face([rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]], SIDE if strake == 0 else TAR if strake == 3 else PLANK_LIGHT if strake == 2 else PLANK)
            m._face([within[i][j + 1], within[i][j], within[i + 1][j], within[i + 1][j + 1]], PLANK_DARK)
        for j in (0, 8):
            m._face([rows[i][j], rows[i + 1][j], within[i + 1][j], within[i][j]], SIDE)
    keel = [(0, y0 + d * 1.25 + .060 * ((z - 1.05) / .8) ** 2 + .010, z) for z, w, d in stations]
    m.tube(keel, [.020] * len(keel), 5, TAR, 'boat', caps=(True, True))
    for z, w in ((.680, .275), (1.330, .290)):  # two thwarts, and the ribs' ends
        m.box((0, y0 + .030, z), (w * 1.9, .040, .085), PLANK_LIGHT, 'boat')
    # A lantern at the stem.
    m.tube([(0, y0 + .070, 1.850), (0, y0 + .062, 1.950), (0, y0 + .100, 1.985), (0, y0 + .130, 1.950)], .010, 5, IRON, 'boat')
    x, y, z = 0, y0 + .130, 1.950
    m.upright([(z - .010, .010, .010, x, y), (z - .030, .044, .044, x, y), (z - .038, .030, .030, x, y)], 6, IRON, 'lamp')
    m.upright([(z - .036, .034, .034, x, y), (z - .110, .034, .034, x, y)], 6, LIGHT, 'lamp')
    m.upright([(z - .108, .046, .046, x, y), (z - .124, .046, .046, x, y), (z - .130, .010, .010, x, y)], 6, IRON, 'lamp', caps=(True, True))
    # The city's mark on her bottom, painted by himself.
    m.box((.150, y0 + .196, 1.060), (.012, .110, .260), SIDE, 'boat', turn=(0, 0, 64))
    m.box((-.150, y0 + .196, 1.060), (.012, .110, .260), SIDE, 'boat', turn=(0, 0, -64))
    for s in (-1, 1):
        m.tube([(.170 * s, y0 + .020, 1.300), (.172 * s, .130, 1.395), (.174 * s, .020, 1.410), (.178 * s, -.110, 1.360), (.182 * s, -.215, 1.225), (.180 * s, -.232, 1.080), (.200 * s, -.100, .990)], .020, 5, ROPE, ['chest'] * 6 + ['spine'])


def pole(m):
    # Twelve feet of ash he poled her with, cut to seven, with an iron shoe and a hook.
    m.tube([(X, Y, .06), (X, Y, .15), (X, Y, .80), (X, Y, 1.900)], [.010, .030, .026, .022], 7, lambda band, a: IRON if band < 1 else WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, 1.020), (X, Y, 1.130)], .036, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.820), (X, Y, 1.900), (X, Y - .010, 2.000)], [.030, .028, .006], 6, PEWTER, 'tool')
    m.tube([(X, Y - .010, 1.860), (X, Y - .070, 1.900), (X, Y - .110, 1.870), (X, Y - .115, 1.815)], [.018, .016, .013, .003], 5, PEWTER, 'tool')
    for k in range(4):
        m.ring((X, Y, 1.560 + .024 * k), .029, .012, ROPE, 'tool', segs=7)
    m.loft([((X, Y + .012, 1.760), (0, 0, .030), (.006, 0, 0)), ((X, Y + .090, 1.720), (0, 0, .054), (.007, 0, 0)), ((X, Y + .170, 1.690), (0, 0, .044), (.006, 0, 0)), ((X, Y + .230, 1.650), (0, 0, .008), (.004, 0, 0))], 5, SIDE, 'tool', caps=(True, True))


r = Reach(EXTRA)
P = lambda body, right, tool=(0, 0, 0), left=None, boat=0, tail=(0, 0, 0), purse=0, **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.75, .30, -.8), **more), {'boat': (boat, 0, 0), 'tail': tail, 'purse': (purse, 0, 0)})
ON = lambda z: ('tool', (X, Y, z))
STAND = {'thigh_L': (-8, -8, 0), 'shin_L': (12, 0, 0), 'thigh_R': (-2, 8, 0), 'shin_R': (10, 0, 0), 'at': (0, 0, -.02)}
HOLD = P(mix(STAND, {'chest': (3, 0, -8), 'head': (0, 0, 9)}), (-.50, -.26, 1.02), (0, -4, 0), (.42, -.22, .94))
CARRY = P({'spine': (4, 0, 0), 'chest': (2, 0, 0), 'head': (-4, 0, 0)}, (-.50, -.22, 1.04), (30, -10, 0), boat=3, tail=(18, 0, 0))
POLE = lambda body, right, tool, **more: P(body, right, tool, ON(1.42), **more)
PUSH = mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, 12), 'head': (-18, 0, -10)})
SURGE = {'spine': (24, 0, 0), 'chest': (10, 0, 0), 'head': (-28, 0, 0), 'thigh_L': (-54, 0, 0), 'shin_L': (40, 0, 0), 'thigh_R': (40, 0, 0), 'shin_R': (18, 0, 0), 'foot_R': (26, 0, 0), 'cape': (30, 0, 0), 'skirt_B': (24, 0, 0), 'at': (0, 0, -.02)}

ALL = [
    moves.idle(HOLD, sway={'boat': .8, 'lamp': 5, 'purse': 4, 'tail': 5}, glance=12, seconds=2.8),
    moves.run(CARRY, seconds=.5667, lean=.8, reach=.95, bob=.055, sway={'boat': 2.5, 'lamp': 14, 'purse': 12, 'tail': 9}),
    moves.act('attack', (0, HOLD), (.167, POLE(mix(moves.BACK, {'spine': (0, 0, 0), 'chest': (0, 0, -34), 'head': (4, 0, 28)}), (-.50, .06, .92), (96, 0, -30), boat=-2, tail=(0, 0, -12))),
              (.267, POLE(mix(PUSH, {'spine': (-4, 0, 0)}), (-.26, -.56, 1.04), (58, 0, 10), boat=4, tail=(10, 0, 14))), (.42, POLE(mix(PUSH, {'spine': (-6, 0, 0), 'chest': (-4, 0, 10)}), (-.24, -.52, 1.14), (40, 0, 14), boat=1, tail=(4, 0, 18))), (.75, mix(HOLD, {'boat': (-1, 0, 0), 'purse': (-8, 0, 0)})), (1.0667, HOLD)),
    # Q: the pole along the ground, and what it pushes before it.
    moves.act('q', (0, HOLD), (.1, POLE(mix(moves.BACK, {'spine': (4, 0, 0), 'chest': (4, 0, -46), 'head': (2, 0, 38), 'at': (0, 0, -.03)}), (-.50, .08, .84), (104, 0, -56), boat=0, tail=(0, 0, -16))),
              (.2, POLE(PUSH, (-.20, -.58, .84), (94, 0, 14), boat=6, tail=(14, 0, 16))), (.3667, POLE(mix(PUSH, {'chest': (0, 0, 22)}), (-.06, -.56, .92), (84, 0, 44), boat=2, tail=(8, 0, 22))), (.8667, HOLD)),
    # W: all aboard who is coming.
    moves.act('w', (0, POLE(mix(SURGE, {'spine': (-6, 0, 0)}), (-.38, .00, 1.12), (-34, 0, 0), boat=4, tail=(24, 0, 0))), (.1333, POLE(SURGE, (-.36, .10, .98), (-48, 0, 0), boat=8, tail=(36, 0, 0), purse=20)), (.3333, POLE(mix(SURGE, {'at': (0, 0, .02)}), (-.36, .08, .94), (-52, 0, 0), boat=5, tail=(30, 0, 0), purse=14)), (.8, HOLD)),
    # E: his spare oilskin, over somebody's shoulders.
    moves.act('e', (0, P(mix(STAND, {'chest': (2, 0, 24), 'head': (0, 0, -16)}), (-.50, -.24, 1.02), (0, -6, 0), (.36, .06, 1.12), tail=(0, 0, 8))), (.1, P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (4, 0, -22), 'head': (-8, 0, 18)}), (-.54, -.08, 1.04), (4, -12, 0), (.18, -.62, 1.38), boat=3, tail=(8, 0, -10), purse=10)),
              (.2667, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, -26), 'head': (-8, 0, 22)}), (-.54, -.06, 1.02), (4, -12, 0), (.10, -.62, 1.10), boat=1, tail=(4, 0, -12))), (.7667, HOLD)),
    # R: he rings, he waits for nobody, and everybody comes.
    moves.act('r', (0, HOLD), (.1667, POLE(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-10, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .05)}), (-.34, -.30, 1.46), (-8, 0, 0), boat=-6, tail=(-6, 0, 0))), (.3667, POLE(mix(SURGE, {'at': (0, 0, -.05)}), (-.34, .10, 1.0), (-46, 0, 0), boat=12, tail=(44, 0, 0), purse=24)),
              (.5333, POLE(mix(SURGE, {'at': (0, 0, .03)}), (-.34, .08, .94), (-54, 0, 0), boat=6, tail=(34, 0, 0), purse=14)), (.7667, POLE(mix(moves.CROUCH, {'at': (0, 0, .06), 'spine': (4, 0, 0)}), (-.34, -.34, 1.06), (6, 0, 0), boat=-3, tail=(4, 0, 0), purse=-10)), (1.2667, HOLD)),
    moves.stunned(P({}, (-.44, -.24, .90), (16, 10, 0), (.40, -.20, .88), boat=4), sway={'lamp': 14, 'purse': 10, 'tail': 8}),
    moves.claim((-.48, -.36, .84), r, tool=(2, -8, 0)),
    # Home: he leans on the pole and looks out over the water.
    moves.recall(POLE(mix(STAND, {'spine': (8, 0, 0), 'chest': (6, 0, 0), 'head': (-10, 0, 10)}), (-.22, -.42, 1.12), (4, 4, 0)), sway={'lamp': 4, 'purse': 3, 'tail': 6}),
    moves.death(HOLD, P({}, (-.46, -.32, .80), (24, 8, 0), (.38, -.22, .84), boat=8, tail=(20, 0, 0)), P({}, (-.42, -.42, 1.08), (60, 0, 0), (.34, -.40, 1.0), boat=4, tail=(10, 0, 20))),
]

if __name__ == '__main__':
    rig, body = people.make('Barnaby', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1417), ('attack', .167), ('attack', .267), ('q', .2), ('w', .1333), ('e', .1), ('r', .1667), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
