"""Pell, the Jester (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/pell.py -- <folder for pictures and the game's file> [--film]

He was in the middle of a trick when the king died, and everybody thought that it was part of it. He has been waiting for
the laugh ever since. The face is painted on a mask; the one on the stick looks more like him, and gets angry sooner.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

PLUM, PLUM_LIGHT, PLUM_DARK, STRAW, STRAW_LIGHT, STRAW_DARK, MASK, MASK_DARK, INK, GLOVE, HAIR = '#6E3F66', '#93608A', '#452840', '#D8A848', '#ECC878', '#A07830', '#F2EAE0', '#D4C8BC', '#231A26', '#F0E8DC', '#4A3040'
X, Y = people.GRIP
RING, ROUND = (0, -.500, 1.130), .300
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('horn_L', (.060, .000, 1.730), (.300, .000, 1.90), 'head'), ('horn_R', (-.060, .000, 1.730), (-.300, .000, 1.90), 'head'), ('horn_B', (0, .060, 1.730), (0, .300, 1.90), 'head'),
         ('pins', RING, (RING[0], RING[1], 1.40), 'root')]


def model():
    m = hc.Model(seed=229)
    hose(m)
    tunic(m)
    for side in (1, -1):
        cloth, other = (STRAW, PLUM) if side > 0 else (PLUM, STRAW)
        people.arm(m, side, cloth, other, GLOVE, wide=1.02, bell=1.15, top=.70)
        s = '_L' if side > 0 else '_R'
        m.tube([(.262 * side, .014, 1.130), (.292 * side, .018, 1.080), (.312 * side, .012, 1.035)], [.074, .092, .070], 8, SIDE, {'upper_arm' + s: .8, 'forearm' + s: .2})
    people.mantle(m, PLUM_DARK, reach=.320, drop=1.150, segs=18, points=.02)
    ruff(m)
    mask(m)
    cap(m)
    pins(m)
    marotte(m)
    return m


def hose(m):
    # A leg of each colour, and shoes that turn up to a bell.
    for side, s, cloth, other in ((1, '_L', PLUM, STRAW), (-1, '_R', STRAW, PLUM)):
        x, thigh, shin = .10 * side, 'thigh' + s, 'shin' + s
        m.tube([(.085 * side, 0, .93), (.095 * side, -.005, .74), (x, -.012, .52), (x, -.005, .47)], [.080, .076, .056, .052], 8, cloth, [{'hips': .5, thigh: .5}, thigh, {thigh: .6, shin: .4}, shin])
        m.tube([(x, -.012, .50), (x, .002, .43), (x, .006, .36), (x, .014, .28), (x, .018, .20), (x, .02, .08)], [.050, .054, .056, .052, .044, .040], 8, lambda band, a: other if band % 2 else cloth, [{thigh: .5, shin: .5}, shin, shin, shin, shin, shin])
        m.tube([(x, .060, .050), (x, .000, .056), (x, -.110, .046), (x, -.190, .052), (x, -.235, .100), (x, -.222, .150)], [.040, .054, .050, .036, .020, .012], 7, other, 'foot' + s, caps=(True, True))
        bell(m, (x, -.212, .165), .024, 'foot' + s)


def bell(m, at, size, bone):
    x, y, z = at
    m.upright([(z - size, size * .3, size * .3, x, y), (z - size * .5, size * .9, size * .9, x, y), (z + size * .3, size * .95, size * .95, x, y), (z + size, size * .3, size * .3, x, y)], 7, LIGHT, bone, caps=(True, True))


def tunic(m):
    # Two halves of two different coats, and a hem in points.
    halves = lambda left, right: lambda band, a: left if math.cos(a) > 0 else right
    m.upright([(.93, .132, .108), (1.02, .118, .100), (1.14, .146, .118), (1.25, .160, .118), (1.33, .108, .093)], 12, halves(PLUM, STRAW), ['hips', 'spine', 'spine', 'chest', 'chest'], caps=(True, False))
    for k in range(4):
        m.upright([(.965 + .068 * k, .012, .012, 0, -.112 - .004 * k), (.985 + .068 * k, .024, .016, 0, -.118 - .004 * k), (1.005 + .068 * k, .008, .008, 0, -.112 - .004 * k)], 6, SIDE, 'spine')
    n = 10
    point = lambda i, a: (1 + .05 * math.cos(n * a) * (i > 1), (-.115 if math.cos(n * a - math.pi / 2 * 0) > 0 else .035) if i in (3, 4) else 0)
    m.upright([(1.000, .126, .106), (.900, .172, .150), (.740, .240, .226, 0, .012), (.640, .275, .262, 0, .018), (.644, .258, .245, 0, .018), (.900, .150, .130)], 20,
              lambda band, a: (SIDE if int((a % (2 * math.pi)) / (2 * math.pi) * n + .25) % 2 else (STRAW if math.cos(a) > 0 else PLUM)) if band < 3 else PLUM_DARK, hc.skirt_weight, shape=point)
    for k in range(n):
        a = 2 * math.pi * k / n
        bell(m, (.285 * math.cos(a), .018 + .272 * math.sin(a), .508), .020, {'skirt_L' if abs(math.cos(a)) > .7 and math.cos(a) > 0 else 'skirt_R' if abs(math.cos(a)) > .7 else 'skirt_B' if math.sin(a) > 0 else 'skirt_F': .8, 'hips': .2})
    m.upright([(.945, .150, .128), (.950, .166, .144), (.985, .158, .138), (.990, .14, .12)], 12, LEATHER_DARK, 'hips')


def ruff(m):
    # Long points over his shoulders, a colour each, a bell at every end.
    n = 9
    for k in range(n):
        a = FRONT + 2 * math.pi * (k + .5) / n
        c, s = math.cos(a), math.sin(a)
        paint = (SIDE, STRAW, PLUM)[k % 3]
        at = lambda r0, z: (r0 * c * 1.12, r0 * s * .92, z)
        m.loft([(at(.085, 1.400), (-s * .036, c * .036, 0), (0, 0, .012)), (at(.200, 1.390), (-s * .078, c * .078, 0), (0, 0, .014)), (at(.295, 1.300), (-s * .060, c * .060, 0), (0, 0, .012)), (at(.360, 1.190), (-s * .006, c * .006, 0), (0, 0, .006))], 5, paint, people.arms_too, caps=(True, True))
        bell(m, at(.366, 1.172), .024, people.arms_too)
    m.upright([(1.375, .090, .090, 0, -.010), (1.395, .150, .148, 0, -.014), (1.410, .152, .150, 0, -.014), (1.425, .085, .085, 0, -.014)], 18, lambda band, a: MASK if band != 1 else SIDE, 'neck', shape=lambda i, a: (1, .014 * math.cos(9 * a) if i in (1, 2) else 0))


def mask(m):
    m.upright([(1.33, .054, .056, 0, -.005), (1.42, .056, .058, 0, -.016), (1.44, .080, .090, 0, -.028), (1.49, .120, .130, 0, -.012), (1.60, .138, .146), (1.70, .118, .124), (1.74, .06, .06)], 12, HAIR, ['chest', 'head', 'head', 'head', 'head', 'head', 'head'], caps=(True, True))
    m.upright([(1.418, .040, .052, 0, -.066), (1.450, .086, .100, 0, -.044), (1.510, .124, .142, 0, -.018), (1.580, .142, .162, 0, -.004), (1.650, .138, .156, 0, -.002), (1.700, .122, .136, 0, .002)], 12, lambda band, a: MASK_DARK if band == 0 else MASK, 'head', arc=(FRONT - 1.35, FRONT + 1.35))
    for s in (-1, 1):
        m.box((.054 * s, -.152, 1.578), (.050, .020, .022), LIGHT, 'head', turn=(0, -14 * s, 8 * s))
        m.tube([(.054 * s, -.156, 1.545), (.056 * s, -.152, 1.510), (.057 * s, -.142, 1.488)], [.004, .012, .002], 4, SIDE, 'head')  # tears, or paint
        m.box((.056 * s, -.152, 1.632), (.056, .014, .010), INK, 'head', turn=(0, 20 * s, 10 * s))
        m.tube([(.088 * s, -.132, 1.516), (.092 * s, -.140, 1.514)], [.024, .018], 7, '#C8604E', 'head')
    m.tube([(0, -.150, 1.545), (0, -.196, 1.532), (0, -.224, 1.560)], [.018, .022, .010], 6, MASK, 'head', caps=(True, True))
    m.tube([(-.082, -.112, 1.515), (-.060, -.136, 1.482), (-.024, -.146, 1.462), (.024, -.146, 1.462), (.060, -.136, 1.482), (.082, -.112, 1.515)], [.004, .010, .012, .012, .010, .004], 5, INK, 'head', caps=(True, True))


def cap(m):
    # Three horns, a colour each, and a light in every bell.
    m.upright([(1.655, .150, .158, 0, .004), (1.662, .160, .168, 0, .004), (1.705, .156, .164, 0, .006), (1.710, .146, .154, 0, .006), (1.770, .118, .126, 0, .010), (1.800, .060, .066, 0, .012), (1.802, .01, .01, 0, .012)], 14, lambda band, a: MASK if band < 3 else SIDE, 'head', caps=(False, True), shape=lambda i, a: (1, -.035 * max(0, 1 - from_front(a) / .5) if i < 3 else 0))
    m.upright([(1.45, .104, .100, 0, .046), (1.55, .150, .150, 0, .020), (1.66, .152, .158, 0, .006)], 12, lambda band, a: STRAW if math.cos(a) > 0 else PLUM, 'head', arc=(FRONT + 1.15, FRONT + 2 * math.pi - 1.15))
    for bone, way, main, tip in (('horn_L', (1, 0), SIDE, STRAW), ('horn_R', (-1, 0), STRAW, PLUM_LIGHT), ('horn_B', (0, 1), PLUM, SIDE)):
        p = lambda out, z: (way[0] * out, .006 + way[1] * out, z)
        m.tube([p(.030, 1.735), p(.120, 1.840), p(.215, 1.910), p(.315, 1.915), p(.385, 1.850), p(.415, 1.760)], [.092, .092, .076, .056, .036, .014], 8, lambda band, a, main=main, tip=tip: main if band < 2 else tip if band < 4 else main, bone)
        x, y, z = p(.418, 1.725)
        bell(m, (x, y, z), .036, bone)


def pin(m, centre, way, bone, colour):
    # From its foot to its neck along `way`.
    c, w = hc.Vector(centre), hc.Vector(way).normalized()
    at = lambda t: tuple(c + w * t)
    m.tube([at(-.135), at(-.125), at(-.040), at(.010), at(.080), at(.112), at(.135)], [.022, .036, .058, .050, .022, .032, .018], 8, lambda band, a: SIDE if band == 2 else colour, bone, caps=(True, True))


def pins(m):
    # Three in the air at all times. They go round of themselves (this bone only turns), end over end, as a juggler's do.
    x, y, z = RING
    for k, colour in enumerate((STRAW_LIGHT, MASK, STRAW)):
        a = math.pi / 2 + 2 * math.pi * k / 3
        pin(m, (x + ROUND * math.cos(a), y - .02 * k, z + ROUND * math.sin(a)), (-math.sin(a + .5), 0, math.cos(a + .5)), 'pins', colour)


def marotte(m):
    # Himself, on a stick: a smaller cap, and a worse temper.
    m.tube([(X, Y, .560), (X, Y, .575), (X, Y, 1.120)], [.014, .020, .016], 7, lambda band, a: STRAW_DARK, 'tool', caps=(True, True))
    for k in range(7):
        m.tube([(X, Y, .600 + .070 * k), (X, Y, .635 + .070 * k)], .0215, 7, SIDE if k % 2 else MASK, 'tool')
    bell(m, (X, Y, .545), .024, 'tool')
    for k in range(6):
        a = 2 * math.pi * k / 6
        c, s = math.cos(a), math.sin(a)
        m.loft([((X + .02 * c, Y + .02 * s, 1.110), (-s * .014, c * .014, 0), (0, 0, .008)), ((X + .070 * c, Y + .070 * s, 1.100), (-s * .034, c * .034, 0), (0, 0, .008)), ((X + .118 * c, Y + .118 * s, 1.045), (-s * .004, c * .004, 0), (0, 0, .004))], 4, SIDE if k % 2 else STRAW, 'tool', caps=(True, True))
    m.upright([(1.100, .030, .030, X, Y), (1.125, .056, .058, X, Y), (1.175, .080, .084, X, Y), (1.225, .078, .082, X, Y), (1.262, .056, .060, X, Y)], 9, MASK, 'tool', caps=(True, True))
    for s in (-1, 1):
        m.box((X + .031 * s, Y - .082, 1.196), (.030, .014, .015), LIGHT, 'tool', turn=(0, 22 * s, 8 * s))
        m.box((X + .031 * s, Y - .082, 1.222), (.036, .012, .008), INK, 'tool', turn=(0, 28 * s, 8 * s))
    m.tube([(X - .046, Y - .064, 1.146), (X - .018, Y - .079, 1.160), (X + .018, Y - .079, 1.160), (X + .046, Y - .064, 1.146)], [.003, .007, .007, .003], 4, INK, 'tool')
    m.tube([(X, Y - .078, 1.190), (X, Y - .114, 1.176)], [.011, .004], 5, MASK, 'tool')
    m.upright([(1.232, .084, .088, X, Y), (1.252, .082, .086, X, Y), (1.300, .040, .044, X, Y), (1.302, .01, .01, X, Y)], 9, lambda band, a: SIDE if band else MASK, 'tool', caps=(False, True))
    for s, paint in ((-1, PLUM), (1, STRAW)):
        m.tube([(X + .030 * s, Y, 1.272), (X + .085 * s, Y + .005, 1.335), (X + .145 * s, Y + .008, 1.325), (X + .172 * s, Y + .008, 1.270)], [.048, .040, .024, .008], 6, paint, 'tool')
        bell(m, (X + .174 * s, Y + .008, 1.252), .020, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, pins=0, horns=0, wag=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), {'pins': (0, pins, 0), 'horn_L': (0, horns, wag), 'horn_R': (0, -horns, wag), 'horn_B': (-horns, wag, 0)})
POSED = {'thigh_L': (-14, -8, 0), 'shin_L': (10, 4, 0), 'foot_L': (4, 0, 14), 'thigh_R': (4, 6, 0), 'shin_R': (10, -4, 0), 'foot_R': (-12, 0, -16), 'at': (0, 0, -.02), 'hips': (0, 4, 0)}
HOLD = P(mix(POSED, {'chest': (-2, -4, -6), 'head': (4, 10, 6)}), (-.42, -.34, 1.02), (6, -20, 0), (.36, -.44, .98))
CARRY = P({'chest': (2, 0, 0)}, (-.44, -.26, 1.14), (-10, -16, 0), (.42, -.36, 1.10), horns=-12)
JAB = lambda chest, right, tool, spin, horns=0, left=(.50, -.10, 1.06), **body: P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (6, 0, chest), 'head': (-10, 4, -chest * .8)}, body), right, tool, left, spin, horns)
DUCK = lambda spin: P(mix(moves.CROUCH, {'spine': (26, 0, 0), 'chest': (20, 0, 0), 'head': (12, 0, 0), 'at': (0, 0, -.05)}), (-.24, -.30, .96), (10, 34, 0), (.24, -.30, .96), spin, 26)
OPEN = lambda spin, up=.10, horns=-24: P({'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-6, 0, 0), 'thigh_L': (-22, -22, 0), 'shin_L': (34, 0, 0), 'thigh_R': (-22, 22, 0), 'shin_R': (34, 0, 0), 'foot_L': (24, 0, 0), 'foot_R': (24, 0, 0), 'at': (0, 0, up)}, (-.56, -.18, 1.56), (0, -50, 0), (.56, -.18, 1.56), spin, horns)


def juggling(rig):
    """He never stops. Twice round in the time that he takes to look from one side to the other."""
    keys = []
    for k in range(8):
        side = math.cos(2 * math.pi * k / 8)
        beat = (k % 2) * 2 - 1
        keys.append((.3 * k, mix(HOLD, {'pins': (0, 90 * k, 0), 'head': (0, -6 + 6 * side, 14 * side), 'chest': (1, 2 * side, 0), 'upper_arm_L': (5 * beat, 0, 0), 'upper_arm_R': (-4 * beat, 0, 0), 'horn_L': (0, 5 * beat, 0), 'horn_R': (0, 5 * beat, 0), 'horn_B': (0, 7 * side, 0), 'at': (0, 0, -.006 * (1 + beat))})))
    return clip(rig, 'idle', keys + [(2.4, None)], loop=True)


def home(rig):
    """Home: he bows, and waits for it."""
    up = P(mix(POSED, {'head': (0, 0, 0)}), (-.44, -.36, 1.10), (10, -20, 0), (.48, -.34, 1.10))
    low = P(mix(moves.CROUCH, {'spine': (30, 0, 0), 'chest': (20, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .06)}), (-.60, -.14, .98), (20, -60, 0), (.10, -.50, .86))
    at = lambda pose, k, more={}: mix(pose, {'pins': (0, 90 * k, 0)}, more)
    return clip(rig, 'recall', [(0, at(up, 0)), (.25, at(mix(up, {'head': (0, 14, 0)}), 1)), (.6, at(low, 2, {'horn_L': (0, 24, 0), 'horn_R': (0, -24, 0)})), (1.2, at(low, 3, {'head': (-12, 0, 16), 'horn_L': (0, 16, 0), 'horn_R': (0, -16, 0)})), (1.6, at(up, 4, {'horn_L': (0, -14, 0), 'horn_R': (0, 14, 0)})), (1.8, at(mix(up, {'head': (0, -14, 0)}), 4.6)), (2.0, None)], loop=True)


ALL = [
    juggling,
    moves.run(CARRY, seconds=.5667, lean=.7, reach=1.0, bob=.07, free_left=False, sway={'horn_L': 8, 'horn_R': 8, 'horn_B': 10}, turns={'pins': (0, 1, 0)}),
    # The head on the stick says what it thinks.
    moves.act('attack', (0, HOLD), (.167, JAB(-30, (-.50, .04, 1.36), (-34, -10, 0), 80, 10)), (.267, JAB(20, (-.16, -.64, 1.28), (78, 0, 0), 120, -26)), (.42, JAB(16, (-.20, -.56, 1.26), (60, 0, 10), 170, 14)), (.75, mix(HOLD, {'pins': (0, 260, 0), 'horn_L': (0, -8, 0), 'horn_R': (0, 8, 0)})), (1.0667, mix(HOLD, {'pins': (0, 360, 0)}))),
    # Q: one of them does not come down again.
    moves.act('q', (0, HOLD), (.1, JAB(34, (-.46, -.28, 1.04), (10, -24, 0), 100, 8, (.44, .10, 1.46))), (.2, JAB(-30, (-.52, -.04, 1.06), (10, -34, 0), 200, -26, (.06, -.70, 1.26), at=(0, -.04, 0))), (.3667, JAB(-26, (-.50, -.08, 1.06), (10, -30, 0), 240, 12, (.12, -.62, 1.14))), (.8, mix(HOLD, {'pins': (0, 360, 0)}))),
    # W: look here. And he is there.
    moves.act('w', (0, HOLD), (.0667, P(mix(moves.BACK, {'chest': (0, 0, 20), 'head': (0, 8, -10)}), (-.20, -.40, 1.16), (6, 30, 0), (.30, -.20, 1.30), 60, 10)), (.1667, P(mix(moves.STEP, {'chest': (-2, 0, -20), 'head': (0, 12, 16)}), (-.54, -.10, 1.26), (0, -50, 0), (.10, -.66, 1.36), 120, -24)),
              (.3, mix(P(POSED, (-.36, -.30, 1.10), (6, 0, 0), (.36, -.30, 1.10), 180, -30), {'root': (0, 0, 150)})), (.4333, mix(P(POSED, (-.36, -.30, 1.10), (6, 0, 0), (.36, -.30, 1.10), 240, -30), {'root': (0, 0, 300)})), (.5667, mix(HOLD, {'root': (0, 0, 360), 'pins': (0, 290, 0), 'head': (0, -14, 0)})), (.8, mix(HOLD, {'root': (0, 0, 360), 'pins': (0, 360, 0)}))),
    # E: into the box; and out of it.
    moves.act('e', (0, DUCK(0)), (.1333, mix(DUCK(60), {'at': (0, 0, -.03)})), (.2333, DUCK(100)), (.3667, OPEN(170)), (.5, OPEN(230, .03, 16)), (.8, mix(HOLD, {'pins': (0, 360, 0)}))),
    # R: everybody.
    moves.act('r', (0, HOLD), (.1667, P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (-8, 0, 0)}), (.14, -.36, 1.18), (6, 50, 0), (-.14, -.42, 1.10), 150, 24)), (.3667, OPEN(330)), (.5333, OPEN(480, .02, 18)), (.7, P(mix(POSED, {'chest': (-8, 0, 0), 'head': (-10, 0, 0)}), (-.52, -.20, 1.50), (0, -30, 0), (.52, -.20, 1.50), 580, -10)), (1.2667, mix(HOLD, {'pins': (0, 720, 0)}))),
    moves.stunned(P({}, (-.42, -.20, .86), (60, 20, 0), (.36, -.20, .90), horns=20), sway={'horn_L': 14, 'horn_R': 14, 'horn_B': 10, 'pins': 20}),
    moves.claim((-.48, -.34, .82), r, tool=(6, -20, 0)),
    home,
    moves.death(HOLD, P({}, (-.42, -.28, .84), (90, 0, 0), (.36, -.22, .84), 40, 26), mix(P({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), 90, 34), {'pins': (0, 0, 0)})),
]

if __name__ == '__main__':
    rig, body = people.make('Pell', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .1667), ('e', .1333), ('e', .3667), ('r', .3667), ('recall', .6), ('claim', 0), ('death', 1.3)])
