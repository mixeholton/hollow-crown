"""Hugh, the Wheelwright (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/hugh.py -- <folder for pictures and the game's file> [--film]

He was fitting a new wheel to the king's coach on the morning the king did not need it any more. The coach is gone and the
horses are gone, and the wheel is true to a hair, so he has kept on walking until he finds where it was going.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import people
from clips import clip, mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

SHIRT, SHIRT_LIGHT, SHIRT_DARK, ASH, ASH_LIGHT, ASH_DARK, TYRE, APRON, APRON_LIGHT, BEARD, BEARD_LIGHT, GREASE = '#5C5A4E', '#7C7966', '#3C3B34', '#B0885A', '#CFA978', '#74532F', '#6A6C74', '#8A5C38', '#A8784C', '#7A4A2C', '#9A6238', '#2A2622'
X, Y = people.GRIP
HUB = (0, .300, 1.100)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('wheel', HUB, (0, .300, 1.40), 'chest'), ('pot', (.200, -.040, .930), (.200, -.040, .70), 'hips')]


def model():
    m = hc.Model(seed=223)
    people.legs(m, SHIRT_DARK, LEATHER_DARK, calf=LEATHER, thick=1.16)
    people.coat(m, SHIRT, SIDE, SHIRT_DARK, hem=.50, wide=.300, gap=.50, folds=8, waist=.196)
    people.trunk(m, SHIRT, SHIRT_LIGHT, wide=1.30, deep=1.24)
    for side in (1, -1):
        people.arm(m, side, SHIRT, SHIRT_DARK, SKIN, wide=1.34, bell=.74, bare=SKIN, top=.82)
        s = '_L' if side > 0 else '_R'
        m.tube([(.284 * side, .018, 1.095), (.300 * side, .016, 1.060), (.318 * side, .006, 1.020)], [.092, .106, .094], 9, SHIRT_LIGHT, {'upper_arm' + s: .6, 'forearm' + s: .4})
        m.tube([(.345 * side, -.050, .935), (.362 * side, -.082, .885)], [.066, .062], 8, LEATHER, 'forearm' + s)
    people.mantle(m, SHIRT_DARK, reach=.380, drop=1.140, segs=20, points=.04)
    felloes(m)
    apron(m)
    head(m)
    helmet(m)
    wheel(m)
    mallet(m)
    return m


def felloes(m):
    # Half a rim over each shoulder, tyre and all.
    for s in (-1, 1):
        weight = {'chest': .5, 'upper_arm' + ('_L' if s > 0 else '_R'): .5}
        arch = lambda r0, x: [(x * s, r0 * math.cos(a) * 1.05, 1.235 + r0 * math.sin(a)) for a in (.15, .75, 1.3, 1.85, 2.4, 3.0)]
        m.tube(arch(.170, .285), .036, 6, lambda band, a: ASH if band % 2 else ASH_LIGHT, weight)
        m.tube(arch(.206, .288), .016, 5, TYRE, weight)


def apron(m):
    m.upright([(.900, .216, .196), (.960, .210, .186), (1.060, .204, .178), (1.170, .214, .180), (1.260, .196, .160)], 10, lambda band, a: APRON_LIGHT if band == 3 else APRON, ['hips', 'hips', 'spine', 'chest', 'chest'], arc=(FRONT - .72, FRONT + .72))
    m.upright([(.930, .214, .200), (.880, .236, .222), (.620, .290, .300, 0, .006), (.420, .315, .330, 0, .010), (.424, .298, .312, 0, .010)], 10, lambda band, a: APRON if band < 2 else APRON_LIGHT if band == 2 else LEATHER_DARK, hc.skirt_weight, arc=(FRONT - .66, FRONT + .66))
    m.upright([(.925, .214, .196), (.930, .230, .212), (.975, .222, .202), (.980, .20, .18)], 14, LEATHER_DARK, 'hips')
    m.box((0, -.212, .952), (.070, .022, .060), TYRE, 'hips')
    # A pocket with a spokeshave and a rule in it.
    m.box((-.075, -.196, 1.105), (.110, .030, .100), APRON_LIGHT, 'spine', turn=(4, 0, -10))
    m.box((-.055, -.206, 1.190), (.020, .012, .110), ASH_LIGHT, 'spine', turn=(4, 0, -10))
    m.tube([(-.105, -.188, 1.140), (-.105, -.196, 1.205)], [.012, .018], 6, WOOD, 'spine', caps=(True, True))
    # The pot of grease at his hip, and the brush in it.
    m.tube([(.215, -.040, .930), (.255, -.060, .880)], .009, 4, IRON, 'pot')
    m.upright([(.720, .060, .060, .270, -.070), (.726, .068, .068, .270, -.070), (.850, .074, .074, .270, -.070), (.866, .080, .080, .270, -.070), (.862, .062, .062, .270, -.070), (.845, .01, .01, .270, -.070)], 10, lambda band, a: SIDE if band == 1 else TYRE if band < 4 else GREASE, 'pot')
    m.tube([(.262, -.085, .840), (.232, -.120, .985)], [.012, .010], 5, ASH, 'pot', caps=(True, True))


def head(m):
    people.face(m, skin=SKIN, wide=1.10, nose=1.25, mouth=None)
    # A beard cut square, as he cuts everything.
    m.upright([(1.330, .092, .036, 0, -.168), (1.345, .100, .050, 0, -.160), (1.430, .126, .080, 0, -.110), (1.500, .150, .110, 0, -.070), (1.540, .158, .130, 0, -.036)], 10, lambda band, a: BEARD_LIGHT if band == 1 else BEARD, 'head', arc=(FRONT - 1.25, FRONT + 1.25), caps=(False, False))
    m.box((0, -.186, 1.385), (.190, .050, .110), BEARD, 'head', turn=(-14, 0, 0), taper=1.15)
    m.box((0, -.178, 1.492), (.120, .030, .026), BEARD_LIGHT, 'head')
    m.upright([(1.45, .130, .125, 0, .038), (1.56, .164, .162, 0, .016), (1.66, .162, .164, 0, .006)], 12, BEARD, 'head', arc=(FRONT + .95, FRONT + 2 * math.pi - .95))


def helmet(m):
    # The nave of a wheel, turned over and put on; light comes out where the spokes went in, and some have been left there.
    m.upright([(1.612, .150, .156), (1.618, .184, .190), (1.650, .192, .198), (1.655, .200, .206), (1.692, .200, .206), (1.697, .206, .212), (1.790, .204, .210), (1.795, .192, .198), (1.832, .180, .186), (1.837, .156, .160), (1.905, .118, .122), (1.910, .066, .066), (1.940, .058, .058), (1.942, .01, .01)], 16,
              lambda band, a: TYRE if band in (3, 7) else SIDE if band in (8, 9) else ASH_DARK if band > 10 else ASH if band != 5 else ASH_LIGHT, 'head', caps=(False, True))
    for k in range(8):
        a = FRONT + 2 * math.pi * k / 8
        c, s = math.cos(a), math.sin(a)
        m.tube([(.200 * c, .206 * s, 1.744), (.212 * c, .218 * s, 1.744)], .030, 4, LIGHT, 'head', caps=(True, True))
        if k % 2:
            m.tube([(.195 * c, .20 * s, 1.744), (.300 * c, .306 * s, 1.750), (.330 * c, .336 * s, 1.752)], [.022, .026, .030], 6, SIDE if k % 4 == 1 else ASH_LIGHT, 'head', caps=(True, True))


def wheel(m):
    # True to a hair. It hangs on its own axle, and goes round as he goes.
    x, y, z = HUB
    m.tube([(0, .150, z), (0, .420, z)], .030, 7, IRON, 'chest', caps=(True, True))
    for s in (-1, 1):
        m.tube([(.070 * s, .190, z + .02), (.130 * s, .195, 1.240), (.140 * s, .120, 1.345), (.142 * s, .0, 1.376), (.142 * s, -.105, 1.350), (.142 * s, -.196, 1.275), (.125 * s, -.225, 1.170)], .022, 5, LEATHER, 'chest')
    at = lambda a, r0, d=0.0: (x + r0 * math.cos(a), y + d, z + r0 * math.sin(a))
    n = 16
    for r0, r1, half, paint in ((.360, .424, .034, lambda k: SIDE if k // 2 % 2 else ASH), (.424, .444, .040, lambda k: TYRE)):
        turn = [2 * math.pi * k / n for k in range(n + 1)]
        rings = [((x + (r0 + r1) / 2 * math.cos(a), y, z + (r0 + r1) / 2 * math.sin(a)), (math.cos(a) * (r1 - r0) / 2 * 1.4142, 0, math.sin(a) * (r1 - r0) / 2 * 1.4142), (0, half * 1.4142, 0)) for a in turn]
        square = [(rings[k][0], rings[k][1], rings[k][2]) for k in range(n + 1)]
        ids = [[m._vert(hc.Vector(c) + hc.Vector(u) * sx / 1.4142 + hc.Vector(v) * sy / 1.4142, 'wheel') for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))] for c, u, v in square]
        for k in range(n):
            for e in range(4):
                m._face([ids[k][e], ids[k][(e + 1) % 4], ids[k + 1][(e + 1) % 4], ids[k + 1][e]], paint(k))
    for k in range(8):
        a = 2 * math.pi * (k + .5) / 8
        m.tube([at(a, .060), at(a, .200), at(a, .365)], [.024, .018, .020], 6, ASH_LIGHT if k % 2 else ASH, 'wheel')
    m.tube([(0, y - .070, z), (0, y - .064, z), (0, y + .070, z), (0, y + .110, z), (0, y + .118, z)], [.070, .084, .092, .062, .050], 12, lambda band, a: ASH_DARK, 'wheel', caps=(True, True))
    m.tube([(0, y + .040, z), (0, y + .066, z)], .098, 12, TYRE, 'wheel')
    m.tube([(0, y + .112, z), (0, y + .132, z)], .036, 9, LIGHT, 'wheel', caps=(True, True))


def mallet(m):
    # What a wheel is driven together with: a head as thick as his thigh.
    m.tube([(X, Y, .420), (X, Y, .430), (X, Y, .900), (X, Y, 1.345)], [.022, .030, .026, .030], 7, WOOD, 'tool', caps=(True, True))
    for z in (.56, .80, 1.02):
        m.tube([(X, Y, z - .035), (X, Y, z + .035)], .034, 7, LEATHER, 'tool')
    y0, y1, z = Y - .215, Y + .215, 1.420
    m.tube([(X, y0, z), (X, y0 + .008, z), (X, y0 + .120, z), (X, y1 - .120, z), (X, y1 - .008, z), (X, y1, z)], [.092, .108, .120, .120, .108, .092], 11, lambda band, a: ASH_LIGHT if band in (0, 4) else ASH, 'tool', caps=(True, True))
    for d in (.060, .370):
        m.tube([(X, y0 + d - .016, z), (X, y0 + d + .016, z)], [.120, .122], 11, TYRE, 'tool')
    m.tube([(X, Y - .050, z), (X, Y + .050, z)], .127, 11, SIDE, 'tool')


r = Reach(EXTRA)
FAR, NEAR = ('tool', (X, Y, 1.10)), ('tool', (X, Y, .58))
P = lambda body, right, tool, left=None, roll=0, pot=0, **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.8, .30, -.7), **more), {'wheel': (0, roll, 0), 'pot': (pot, 0, 0)})
WIDE = {'thigh_L': (-6, -8, 0), 'shin_L': (10, 4, 0), 'thigh_R': (-2, 8, 0), 'shin_R': (6, -4, 0), 'at': (0, 0, -.015)}
HOLD = P(mix(WIDE, {'spine': (4, 0, 0), 'chest': (4, 0, -8), 'head': (-6, 0, 8)}), (-.34, -.36, .90), (14, 58, 0), FAR)
CARRY = P({'chest': (2, 0, 0)}, (-.38, -.34, 1.10), (-44, -6, 0))
SWING = lambda chest, right, tool, roll=0, **body: P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, chest), 'head': (-10, 0, -chest * .8)}, body), right, tool, NEAR, roll)
UP = P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, -18), 'head': (6, 0, 14)}), (-.34, -.16, 1.60), (-52, -10, 0), NEAR, -20)
OUT = P(mix(moves.CROUCH, {'spine': (6, 0, 0), 'chest': (4, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .10)}), (-.62, -.24, 1.16), (90, 0, -70), (.46, -.34, 1.12))


def home(rig):
    """The mallet set down, his hands on it, and the wheel turned to see whether it still runs true."""
    lean = P(mix(WIDE, {'spine': (6, 0, 0), 'chest': (6, 0, 0), 'head': (4, 0, 0)}), (-.03, -.40, .76), (180, 0, 0), ('tool', (X, Y, .52)))
    at = lambda k, more={}: mix(lean, {'wheel': (0, 90 * k, 0)}, more)
    return clip(rig, 'recall', [(0, at(0)), (.5, at(1, {'chest': (-2, 0, 0), 'head': (0, 0, 10)})), (1.0, at(2)), (1.5, at(3, {'chest': (-2, 0, 0), 'head': (0, 0, -10)})), (2.0, None)], loop=True)


ALL = [
    moves.idle(HOLD, glance=10, seconds=3.0, sway={'pot': 4}),
    moves.run(CARRY, seconds=.6, lean=1.1, reach=1.0, bob=.05, sway={'pot': 12}, turns={'wheel': (0, 1, 0)}),
    # From the right shoulder and through, the wheel turned back by it.
    moves.act('attack', (0, HOLD), (.167, SWING(-44, (-.56, .06, 1.24), (20, -58, 0), -30)), (.267, SWING(16, (-.20, -.58, 1.12), (84, 0, 6), 20)), (.42, SWING(40, (.14, -.52, 1.06), (88, 0, 54), 45)), (.75, mix(HOLD, {'chest': (0, 0, 8)})), (1.0667, HOLD)),
    # Q: a spoke is driven home with one blow from above.
    moves.act('q', (0, HOLD), (.1, UP), (.2, P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (14, 0, 6), 'head': (-20, 0, -6), 'thigh_L': (-14, 0, 0), 'at': (0, -.04, -.05)}), (-.14, -.60, 1.02), (98, 0, 0), NEAR, 45)),
              (.4, P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (12, 0, 6), 'head': (-18, 0, -6), 'at': (0, -.02, -.04)}), (-.16, -.58, 1.04), (92, 0, 0), NEAR, 90)), (.8667, HOLD)),
    # W: a brush of grease thrown back over his shoulder, and the wheel is off.
    moves.act('w', (0, P(mix(WIDE, {'chest': (0, 0, 12), 'head': (4, 0, -12)}), (-.42, -.28, .96), (14, -10, 0), ('pot', (.232, -.120, .970)))), (.1333, P(mix(WIDE, {'spine': (-4, 0, 0), 'chest': (-4, 0, 26), 'head': (0, 0, -30)}), (-.44, -.24, .98), (14, -14, 0), (.42, .06, 1.44), 100, 20)),
              (.2667, P(mix(WIDE, {'spine': (4, 0, 0), 'chest': (4, 0, 10), 'head': (-4, 0, -10)}), (-.44, -.28, .98), (14, -14, 0), (.48, -.12, 1.10), 230, -14)), (.4333, mix(HOLD, {'wheel': (0, 350, 0), 'pot': (8, 0, 0)})), (.7667, mix(HOLD, {'wheel': (0, 450, 0)}))),
    # E: once round, with the mallet at the end of his arm.
    moves.act('e', (0, OUT), (.1, mix(OUT, {'root': (0, 0, 120), 'wheel': (0, 60, 0)})), (.2, mix(OUT, {'root': (0, 0, 240), 'wheel': (0, 120, 0)})), (.3, mix(OUT, {'root': (0, 0, 350), 'wheel': (0, 180, 0)})), (.4, mix(OUT, {'root': (0, 0, 360), 'chest': (0, 0, 14), 'wheel': (0, 225, 0)})), (.8, mix(HOLD, {'root': (0, 0, 360), 'wheel': (0, 270, 0)}))),
    # R: down with it, and nothing between him and there will be standing.
    moves.act('r', (0, HOLD), (.1, UP), (.2, P(mix(moves.CROUCH, {'spine': (16, 0, 0), 'chest': (12, 0, 0), 'head': (-22, 0, 0), 'at': (0, 0, .04)}), (-.10, -.56, .84), (108, 0, 0), NEAR, 90)),
              (.4, P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (8, 0, 0), 'head': (-16, 0, 0), 'at': (0, 0, .05)}), (-.10, -.54, .90), (96, 0, 0), NEAR, 240)), (.6, P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (12, 0, 0), 'head': (-22, 0, 0)}), (-.40, -.30, 1.06), (20, -20, 0), (.44, -.30, 1.04), 390)),
              (.8, mix(HOLD, {'wheel': (0, 530, 0)})), (1.2667, mix(HOLD, {'wheel': (0, 630, 0)}))),
    moves.stunned(P({}, (-.44, -.20, .82), (24, -16, 0), (.42, -.16, .86)), sway={'wheel': 14, 'pot': 8}),
    moves.claim((-.46, -.36, .74), r, tool=(8, -8, 0)),
    home,
    moves.death(HOLD, P({}, (-.44, -.28, .84), (80, 0, 0), (.42, -.20, .84), 60), P({}, (-.42, -.42, 1.10), (74, 0, 0), (.36, -.40, 1.0), 120)),
]

if __name__ == '__main__':
    rig, body = people.make('Hugh', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .1333), ('e', 0), ('e', .1), ('r', .2), ('recall', .5), ('claim', 0), ('death', 1.3)])
