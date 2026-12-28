"""Cecily, the Organist (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/cecily.py -- <folder for pictures and the game's file> [--film]

She was playing when the king died, and nobody has told her that she may stop. The pipes stand about her head like a ruff; they
open as she plays, and there is light in the mouth of each.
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
from people import LIGHT, SIDE, WOOD
from reach import Reach

GOWN, GOWN_LIGHT, GOWN_DARK, TIN, TIN_LIGHT, TIN_DARK, IVORY, EBONY, PALE, HAIR, HAIR_LIGHT, WALNUT, LACE = '#4A4458', '#6C6480', '#2C2836', '#C8BE9C', '#E4DCC0', '#948A6C', '#F0E8D4', '#1E1A24', '#E8D4C6', '#C9C4C8', '#E6E2E4', '#6A4630', '#E6DCD0'
X, Y = people.GRIP
FOOT = (.085, .245, 1.150)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('fan_L', FOOT, (.16, FOOT[1], 1.50), 'chest'), ('fan_R', (-FOOT[0], FOOT[1], FOOT[2]), (-.16, FOOT[1], 1.50), 'chest')]


def model():
    m = hc.Model(seed=173)
    people.legs(m, GOWN_DARK, EBONY, thick=.9)
    people.coat(m, GOWN, SIDE, GOWN_DARK, hem=.05, wide=.385, gap=0, folds=12, waist=.162)
    people.trunk(m, GOWN, GOWN_LIGHT, front=LACE, wide=.92)
    for side in (1, -1):
        people.arm(m, side, GOWN, LACE, PALE, wide=.92, bell=1.55, top=.70)
        s = '_L' if side > 0 else '_R'
        m.tube([(.290 * side, .018, 1.085), (.312 * side, .012, 1.040)], [.070, .070], 9, SIDE, {'upper_arm' + s: .6, 'forearm' + s: .4})
    people.cape(m, GOWN_DARK, hem=.13, width=.46, flare=.43, folds=11)
    people.mantle(m, GOWN_DARK, reach=.300, drop=1.140, segs=24, points=.04)
    head(m)
    keys(m)
    organ(m)
    portative(m)
    return m


def head(m):
    people.face(m, skin=PALE, wide=.93, nose=.95, mouth='#8A5058')
    # Grey hair in two rolls over the ears; a flat black cap, and a ruff.
    m.upright([(1.47, .118, .126, 0, .035), (1.56, .152, .162, 0, .020), (1.65, .158, .168, 0, .010), (1.715, .134, .146, 0, .012), (1.750, .080, .09, 0, .018), (1.757, .01, .01, 0, .02)], 12, lambda band, a: HAIR_LIGHT if round(a * 12 / 6.2832) % 3 == 0 else HAIR, 'head', arc=(FRONT + .95, FRONT + 2 * math.pi - .95))
    m.upright([(1.660, .146, .160, 0, .006), (1.715, .134, .148, 0, .012), (1.752, .078, .090, 0, .018), (1.758, .01, .01, 0, .02)], 12, HAIR, 'head')
    for s in (-1, 1):
        m.tube([(.140 * s, -.050, 1.590), (.168 * s, .010, 1.585), (.150 * s, .080, 1.580)], [.030, .056, .034], 8, HAIR_LIGHT, 'head')
        m.tube([(.166 * s, -.030, 1.527), (.166 * s, -.030, 1.480)], [.010, .014], 5, LIGHT, 'head')
    m.upright([(1.715, .148, .158, 0, .012), (1.745, .166, .176, 0, .012), (1.775, .160, .170, 0, .014), (1.790, .110, .12, 0, .018), (1.795, .01, .01, 0, .02)], 12, lambda band, a: SIDE if band == 1 else EBONY, 'head')
    m.upright([(1.360, .110, .110, 0, -.008), (1.352, .188, .178, 0, -.010), (1.402, .192, .182, 0, -.012), (1.405, .105, .105, 0, -.012)], 24, LACE, 'chest', shape=lambda i, a: (1 + (.07 * math.cos(12 * a) if i in (1, 2) else 0), .012 * math.cos(12 * a) if i in (1, 2) else 0))


def keys(m):
    # A keyboard down the front of her, from the girdle to the hem.
    down = [(.88, -.150), (.50, -.283), (.12, -.392)]
    front = lambda z: down[0][1] + (down[1][1] - down[0][1]) * (.88 - z) / .38 if z > .50 else down[1][1] + (down[2][1] - down[1][1]) * (.50 - z) / .38
    hung = lambda p: {'hips': max(0, min(1, (p.z - .25) / .60)), 'skirt_F': max(0, min(1, (.88 - p.z) / .60))}
    m.loft([((0, front(z) + .010, z), (.108, 0, 0), (0, .020, 0)) for z in (.875, .70, .50, .30, .125)], 4, EBONY, hung, shape=lambda i, a: (1, 0), caps=(True, True))
    for k in range(10):
        z = .835 - .073 * k
        m.box((.008, front(z) - .010, z), (.180, .030, .062), IVORY, hung, turn=(-18, 0, 0))
        if k % 7 not in (2, 6) and k < 9:
            m.box((.052, front(z - .036) - .026, z - .036), (.092, .030, .030), EBONY, hung, turn=(-18, 0, 0))
    m.upright([(.925, .160, .136), (.932, .176, .152), (.985, .164, .142), (.992, .142, .122)], 14, WALNUT, 'hips')


def pipe(m, x, y, foot, mouth, top, r0, bone, lean=0.0, bright=TIN):
    at = lambda z: (x + lean * (z - foot), y, z)
    m.tube([at(foot), at(mouth - .02)], [r0 * .30, r0], 8, TIN_DARK, bone)
    m.tube([at(mouth - .02), at(top)], r0, 8, bright, bone, caps=(False, False))
    m.tube([at(top - .03), at(top), at(top + .001), at(top - .006)], [r0 * 1.10, r0 * 1.10, r0 * .80, r0 * .1], 8, lambda band, a: TIN_LIGHT if band < 2 else EBONY, bone, caps=(False, False))
    middle = mouth + (top - mouth) * .52
    m.tube([at(middle - .035), at(middle + .035)], r0 * 1.07, 8, SIDE, bone, caps=(False, False))
    for s in (-1, 1):  # its mouth, to the front and to the back
        px, py, pz = at(mouth + .020)
        m.box((px, py + s * r0 * .93, pz), (r0 * 1.15, .016, .036), LIGHT, bone)
        m.box((px, py + s * r0 * .98, pz + .034), (r0 * 1.2, .016, .030), TIN_LIGHT, bone)


def organ(m):
    # The chest the pipes stand on, worn like a pack.
    m.box((0, .235, 1.120), (.500, .110, .075), WALNUT, 'chest')
    m.box((0, .235, 1.165), (.530, .130, .022), WOOD, 'chest')
    m.box((0, .296, 1.120), (.420, .012, .050), SIDE, 'chest')
    for s in (-1, 1):
        m.tube([(.105 * s, .200, 1.17), (.112 * s, .105, 1.350), (.120 * s, .0, 1.368), (.125 * s, -.100, 1.325), (.130 * s, -.180, 1.240), (.135 * s, -.215, 1.140)], .014, 5, WALNUT, 'chest')
    for i in range(-4, 5):
        k = abs(i)
        bone = 'chest' if k < 2 else 'fan_L' if i > 0 else 'fan_R'
        pipe(m, .058 * i, FOOT[1] + .012 * (k % 2), 1.165, 1.44 + .030 * k - .02 * (k % 2), 2.150 - .078 * k, .045 - .0025 * k, bone, lean=.095 * i, bright=TIN if i % 2 else TIN_LIGHT)


def portative(m):
    # Three pipes to play out of her hand: the low, the middle and the high.
    m.tube([(X, Y, .64), (X, Y, .665), (X, Y, .92)], [.018, .027, .022], 7, WALNUT, 'tool')
    m.box((X, Y, .955), (.250, .095, .070), WALNUT, 'tool')
    m.box((X, Y, .955), (.258, .103, .024), SIDE, 'tool')
    for dx, r0, top in ((-.080, .040, 1.600), (.006, .034, 1.440), (.078, .027, 1.300)):
        pipe(m, X + dx, Y, .985, 1.085, top, r0, 'tool', bright=TIN_LIGHT)
    m.box((X, Y - .044, 1.215), (.215, .014, .026), WALNUT, 'tool', turn=(0, 0, 0))


r = Reach(EXTRA)
STAND = {'thigh_L': (-4, -3, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 3, 0), 'shin_R': (4, 0, 0)}
OPEN = lambda by: {'fan_L': (0, by, 0), 'fan_R': (0, -by, 0)}
P = lambda body, right, tool, left=None, fan=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), OPEN(fan))
HOLD = P(mix(STAND, {'chest': (-2, 0, 6), 'head': (2, 0, -6)}), (-.38, -.38, 1.04), (14, -14, 10), (.36, -.34, 1.06))
CARRY = P({'spine': (4, 0, 0)}, (-.42, -.24, 1.00), (40, -10, 0))
UP = P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -30), 'head': (2, 0, 24)}), (-.48, .0, 1.38), (-14, 0, -10), (.20, -.52, 1.22), -4)
CAST = P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, 28), 'head': (-10, 0, -22)}), (-.12, -.66, 1.20), (78, 0, 0), (.44, .0, 1.12), 16)
RAISED = lambda up, fan, back=0, toes=0: P(mix(STAND, {'spine': (-4 - back, 0, 0), 'chest': (-8 - back, 0, 0), 'head': (-6, 0, 0), 'cape': (10, 0, 0), 'at': (0, 0, toes)}), (-.44, -.24, up), (0, -18, 0), (.44, -.24, up + .02), fan)
STRUCK = lambda low, fan: P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (12, 0, 0), 'head': (-14, 0, 0)}), (-.24, -.58, low), (58, 0, 0), (.24, -.58, low), fan)

ALL = [
    lambda rig: moves.clip(rig, 'idle', [(0, HOLD), (.7, mix(HOLD, moves.BREATH, OPEN(5), {'cape': (2, 0, 0)})), (1.4, mix(HOLD, OPEN(1), {'head': (0, 0, -8)})), (2.1, mix(HOLD, moves.BREATH, OPEN(6), {'cape': (3, 0, 0)})), (2.8, None)], loop=True),
    moves.run(CARRY, seconds=.6, lean=.6, reach=.9, bob=.03),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, CAST), (.42, mix(CAST, {'chest': (2, 0, 3)}, OPEN(-6))), (.75, HOLD), (1.0667, HOLD)),
    # Q: the low one. She bends to it.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-8, 0, -16), 'head': (-4, 0, 12)}), (-.40, -.16, 1.44), (-6, 0, 0), (.36, -.24, 1.40), -4)), (.2, P(mix(moves.STEP, {'spine': (20, 0, 0), 'chest': (14, 0, 8), 'head': (-20, 0, -6)}), (-.16, -.64, .98), (86, 0, 0), (.20, -.58, 1.06), 22)),
              (.38, P(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (12, 0, 8), 'head': (-18, 0, -6)}), (-.16, -.62, 1.0), (84, 0, 0), (.20, -.56, 1.08), 15)), (.8333, HOLD)),
    # W: the middle one, with the left hand: a finger put down over there.
    moves.act('w', (0, HOLD), (.0667, P(mix(moves.BACK, {'chest': (-6, 0, 16), 'head': (0, 0, -12)}), (-.42, -.26, 1.04), (16, -20, 0), (.34, -.30, 1.66), 4)), (.1667, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (6, 0, -20), 'head': (-10, 0, 16)}), (-.46, -.10, 1.02), (16, -26, 0), (.12, -.66, 1.08), 20)),
              (.34, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, -20), 'head': (-10, 0, 16)}), (-.46, -.10, 1.02), (16, -26, 0), (.12, -.64, 1.12), 12)), (.7667, HOLD)),
    # E: the high one, on her toes.
    moves.act('e', (0, RAISED(1.28, 6)), (.1, RAISED(1.62, 26, 4, .04)), (.3, RAISED(1.58, 18, 3, .03)), (.7333, HOLD)),
    # R: every stop drawn, a breath, and all of it at once.
    moves.act('r', (0, HOLD), (.2, P(mix(STAND, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (8, 0, 0)}), (-.18, -.42, 1.10), (0, 40, 0), (.18, -.42, 1.10), -4)), (.3667, RAISED(1.72, 30, 6, .05)), (.4667, STRUCK(.96, 40)), (.62, STRUCK(1.02, 32)), (.76, STRUCK(.96, 40)), (.92, STRUCK(1.02, 30)), (1.4333, HOLD)),
    moves.stunned(P({}, (-.40, -.20, .86), (120, 0, 0), (.36, -.16, .84)), sway={'fan_L': 6, 'fan_R': 6}),
    moves.claim((-.46, -.34, .76), r, tool=(16, -8, 0)),
    # Home: the last bars, softly.
    moves.recall(P({'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (12, 0, 0)}, (-.12, -.44, 1.08), (4, 0, 0), (.12, -.48, 1.24), 6), sway={'fan_L': 3, 'fan_R': 3}),
    moves.death(HOLD, P({}, (-.42, -.26, .86), (100, 0, 0), (.36, -.20, .84), 10), P({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), 24)),
]

if __name__ == '__main__':
    rig, body = people.make('Cecily', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .1667), ('e', .1), ('r', .3667), ('r', .4667), ('recall', 0), ('claim', 0), ('death', 1.3)])
