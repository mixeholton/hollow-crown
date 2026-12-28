"""Agnes, the Beekeeper (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/agnes.py -- <folder for pictures and the game's file> [--film]

Nobody told the bees that the king was dead, and they have not forgiven it. She wears one hive and carries the other, and
some of them never leave her: they go round her as she stands, and round her still as she runs.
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

SMOCK, SMOCK_LIGHT, SMOCK_DARK, STRAW, STRAW_LIGHT, STRAW_DARK, VEIL, VEIL_LIGHT, LINEN, LINEN_DARK, OAK, SMOKE, WING, STRIPE = '#94906E', '#B8B28C', '#636048', '#CFA445', '#E6C56C', '#A07A2E', '#453E36', '#5C544A', '#EAE2CC', '#C8BC9C', '#7A5A3C', '#C9C4B8', '#E8EEF0', '#3A2E22'
X, Y = people.GRIP
HIVE = (0, .395, .84)
ROUND = (0, .02, 1.36)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('bees', ROUND, (0, ROUND[1], ROUND[2] + .3), 'spine')]


def model():
    m = hc.Model(seed=157)
    people.legs(m, LINEN_DARK, LEATHER_DARK, thick=1.05)
    people.coat(m, SMOCK, SIDE, SMOCK_DARK, hem=.15, wide=.41, gap=0, folds=9, waist=.190)
    people.trunk(m, SMOCK, SMOCK_LIGHT, wide=1.24, deep=1.26)
    for side in (1, -1):
        people.arm(m, side, SMOCK_LIGHT, LEATHER, LEATHER, wide=1.36, bell=.70, fingers=LEATHER_DARK, top=.80)
        s = '_L' if side > 0 else '_R'
        m.tube([(.336 * side, -.030, .975), (.358 * side, -.075, .905), (.380 * side, -.112, .850)], [.090, .076, .060], 8, LEATHER, 'forearm' + s)  # long gloves, tied at the elbow
        m.tube([(.326 * side, -.012, 1.000), (.336 * side, -.030, .972)], [.092, .093], 8, SIDE, 'forearm' + s)
    people.mantle(m, SMOCK_DARK, reach=.370, drop=1.115, segs=20, points=.05)
    head(m)
    apron(m)
    hive(m)
    bees(m)
    smoker(m)
    return m


def skep(m, at, radius, height, coils, bone, side_from=99, segs=14):
    """A hive of coiled straw: each coil bulges, and is narrower than the last."""
    x, y, z = at
    rings, colours = [], []
    for i in range(coils):
        lo = radius * math.sqrt(max(.01, 1 - (i / (coils + .25)) ** 2.4))
        hi = radius * math.sqrt(max(.01, 1 - ((i + 1) / (coils + .25)) ** 2.4))
        step = height / coils
        rings += [(z + step * i, lo * .955, lo * .955, x, y), (z + step * (i + .5), (lo + hi) / 2 * 1.03, (lo + hi) / 2 * 1.03, x, y)]
        colours += [i, i]
    rings += [(z + height, hi * .9, hi * .9, x, y), (z + height + .012, .01, .01, x, y)]
    paint = lambda band, a: STRAW_DARK if band >= 2 * coils else SIDE if colours[band] >= side_from else (STRAW, STRAW_LIGHT, STRAW)[colours[band] % 3] if round(a * segs / 6.2832) % 4 else STRAW_DARK
    m.upright(rings, segs, paint, bone, caps=(True, True))


def head(m):
    m.upright([(1.30, .09, .09), (1.44, .085, .085)], 9, VEIL, 'chest')
    # A veil of net under the hood; only the eyes come through it.
    m.upright([(1.365, .175, .170, 0, -.005), (1.385, .205, .200, 0, -.008), (1.48, .196, .200, 0, -.010), (1.63, .192, .200, 0, -.006)], 14, lambda band, a: VEIL_LIGHT if (round(a * 14 / 6.2832) + band) % 3 == 0 else VEIL, 'head', caps=(True, False))
    for s in (-1, 1):
        m.box((.062 * s, -.206, 1.540), (.054, .020, .030), LIGHT, 'head', turn=(0, 10 * s, 0))
    m.upright([(1.598, .215, .222, 0, -.004), (1.592, .258, .264, 0, -.004), (1.622, .262, .268, 0, -.004), (1.634, .22, .226, 0, -.002)], 16, STRAW_DARK, 'head')
    skep(m, (0, -.002, 1.622), .236, .300, 5, 'head')
    m.upright([(1.690, .226, .230, 0, -.002), (1.694, .243, .247, 0, -.002), (1.728, .238, .242, 0, -.002), (1.732, .21, .215, 0, -.002)], 14, SIDE, 'head')
    m.tube([(0, 0, 1.925), (0, 0, 1.960)], [.030, .022], 6, STRAW_DARK, 'head')
    m.ring((0, 0, 1.975), .028, .010, STRAW, 'head', axis=(0, 1, 0), segs=7)


CLOTH = lambda p: {'chest': 1.0} if p.z > 1.17 else {'spine': 1.0} if p.z > 1.0 else {'hips': max(0, min(1, (p.z - .35) / .55)), 'skirt_F': max(0, min(1, (.90 - p.z) / .55))}


def apron(m):
    m.loft([((0, -.168, 1.24), (.095, 0, 0), (0, .014, 0)), ((0, -.186, 1.12), (.120, 0, 0), (0, .014, 0)), ((0, -.186, .99), (.135, 0, 0), (0, .014, 0)), ((0, -.225, .84), (.170, 0, 0), (0, .014, 0)), ((0, -.340, .50), (.205, 0, 0), (0, .014, 0)), ((0, -.415, .27), (.215, 0, 0), (0, .014, 0))], 4, LINEN, CLOTH, caps=(True, True))
    m.loft([((0, -.414, .278), (.219, 0, 0), (0, .018, 0)), ((0, -.428, .222), (.215, 0, 0), (0, .018, 0))], 4, SIDE, 'skirt_F', caps=(True, True))
    m.upright([(.925, .184, .166), (.935, .200, .182), (.985, .194, .176), (.995, .172, .154)], 12, LEATHER, 'hips')
    # Two jars of it at the belt, and a wooden dipper between.
    for x, y, k in ((.175, -.165, 1.0), (.090, -.235, .85)):
        p = lambda dz, r0: (.84 + dz * k, r0 * k, r0 * k, x, y)
        m.upright([p(-.070, .040), p(-.062, .054), p(.030, .054), p(.044, .040)], 8, LIGHT, 'hips', caps=(True, True))
        m.upright([p(.040, .046), p(.044, .056), p(.066, .056), p(.072, .03)], 8, LINEN, 'hips', caps=(True, True))
        m.upright([p(-.022, .0555), p(-.004, .0575), p(.014, .0555)], 8, SIDE, 'hips')
    m.tube([(-.150, -.175, .96), (-.165, -.215, .74)], .011, 5, OAK, 'hips')
    for k in range(3):
        m.tube([(-.1655 - .002 * k, -.216 - .004 * k, .745 - .026 * k), (-.1665 - .002 * k, -.218 - .004 * k, .730 - .026 * k)], [.030, .030], 7, OAK if k % 2 else WOOD, 'hips')


def hive(m):
    x, y, z = HIVE
    # A stool to carry it on, by straps over the shoulders.
    m.tube([(x, y, z - .045), (x, y, z)], .285, 12, OAK, 'chest')
    for s in (-1, 1):
        m.tube([(.150 * s, .175, z - .03), (.150 * s, .150, 1.30)], .017, 5, OAK, 'chest')
        m.tube([(.150 * s, .175, 1.26), (.160 * s, .110, 1.338), (.165 * s, .0, 1.362), (.165 * s, -.110, 1.335), (.165 * s, -.192, 1.280), (.170 * s, -.252, 1.185), (.175 * s, -.268, 1.110)], .020, 5, LEATHER_DARK, 'chest')
    skep(m, HIVE, .255, .520, 7, 'chest', side_from=5)
    # The cloth over its top hangs down in corners.
    top = z + .52 * 5 / 7
    m.upright([(top + .02, .200, .200, x, y), (top - .005, .232, .232, x, y), (top - .060, .262, .262, x, y), (top - .058, .248, .248, x, y)], 16, SIDE, 'chest', shape=lambda i, a: (1, (-.055 if round(a * 16 / 6.2832) % 4 == 2 else .02) if i > 1 else 0))
    m.tube([(x, y + .235, z + .105), (x, y + .272, z + .105)], [.072, .066], 9, STRAW_DARK, 'chest')
    m.tube([(x, y + .268, z + .105), (x, y + .277, z + .105)], [.050, .048], 9, LIGHT, 'chest')
    for k, (dx, dz) in enumerate(((.10, .16), (-.09, .20), (.13, .06), (-.13, .08))):
        bee(m, (x + dx, y + .262 - abs(dx) * .35, z + dz), 40 * k, 'chest', .8)


def bee(m, at, turned, bone, size=1.0):
    a = math.radians(turned)
    way = hc.Vector((math.cos(a), math.sin(a), 0))
    p, k = hc.Vector(at), size
    m.tube([p - way * .036 * k, p - way * .012 * k, p + way * .012 * k, p + way * .034 * k], [.006 * k, .022 * k, .021 * k, .010 * k], 5, lambda band, b: STRIPE if band == 1 else LIGHT if band == 0 else STRAW_LIGHT, bone)
    out = hc.Vector((-way.y, way.x, 0))
    for s in (-1, 1):
        m.loft([(p + hc.Vector((0, 0, .016 * k)), way * .010 * k, (0, 0, .003)), (p + out * .040 * k * s - way * .010 * k + hc.Vector((0, 0, .036 * k)), way * .018 * k, (0, 0, .003))], 4, WING, bone, caps=(True, True))


def bees(m):
    x, y, z = ROUND
    for k in range(11):
        a = 2 * math.pi * (k * .382 % 1)
        r0 = .46 + .05 * (k % 3)
        bee(m, (x + r0 * math.cos(a), y + r0 * math.sin(a), z - .20 + .058 * k), math.degrees(a) + 90 + 12 * (k % 3 - 1), 'bees', 1.15)


def smoker(m):
    # Its bellows in her hand, the pot before it, a spout that points where the pot does.
    m.loft([((X, Y + .030, .68), (.052, 0, 0), (0, .016, 0)), ((X, Y + .040, .92), (.062, 0, 0), (0, .034, 0))], 4, LEATHER, 'tool', caps=(True, True))
    for dy in (-.002, .076):
        m.box((X, Y + dy, .80), (.120, .014, .270), OAK, 'tool', turn=(8 if dy > 0 else 0, 0, 0))
    q = lambda z, r0, dy=0: (z, r0, r0, X, Y - .115 + dy)
    m.upright([q(.655, .080), q(.660, .098), q(.700, .098), q(.705, .090), q(.930, .090), q(.935, .100), q(.975, .100), q(.985, .086)], 10, lambda band, a: IRON if band != 3 else LIGHT if round(a * 10 / 6.2832) % 2 else PEWTER, 'tool', caps=(True, True))
    m.upright([q(.980, .088), q(1.060, .062, -.018), q(1.130, .034, -.060), q(1.165, .030, -.095)], 9, PEWTER, 'tool')
    m.upright([q(1.162, .031, -.093), q(1.166, .01, -.095)], 9, IRON, 'tool')
    m.tube([(X, Y - .015, .955), (X, Y + .035, .965)], .012, 5, IRON, 'tool')
    m.upright([q(.800, .0905), q(.803, .097), q(.833, .097), q(.836, .0905)], 10, SIDE, 'tool')
    for dz, dy, big in ((.030, -.022, .032), (.085, -.050, .046), (.140, -.040, .034)):
        m.upright([q(1.165 + dz - big * .7, big * .5, -.095 + dy), q(1.165 + dz, big, -.095 + dy), q(1.165 + dz + big * .6, big * .7, -.095 + dy), q(1.165 + dz + big * .9, big * .15, -.095 + dy)], 7, SMOKE, 'tool', caps=(True, True))


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, bees=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), {'bees': (0, 0, bees)})
STAND = {'thigh_L': (-4, -4, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 4, 0), 'shin_R': (4, 0, 0)}
HOLD = P(mix(STAND, {'spine': (2, 0, 0), 'chest': (2, 0, 4), 'head': (0, 0, -4)}), (-.46, -.34, .92), (10, -8, 0), (.36, -.32, .98))
CARRY = P({'spine': (4, 0, 0)}, (-.40, -.28, 1.00), (10, 0, 0))
UP = P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-4, 0, -26), 'head': (2, 0, 22)}), (-.44, -.10, 1.34), (-24, 0, 0), (.22, -.48, 1.18), 30)
PUFF = P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, 22), 'head': (-14, 0, -18)}), (-.14, -.62, 1.20), (70, 0, 0), (.42, -.08, 1.02), 80)
SPREAD = lambda up, bees: P(mix(STAND, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .03)}), (-.52, -.20, up), (0, -34, 0), (.52, -.20, up), bees)

ALL = [
    moves.idle(HOLD, glance=10, seconds=2.8, turns={'bees': (0, 0, 1)}),
    moves.run(CARRY, seconds=.5667, lean=.6, reach=.8, bob=.04, turns={'bees': (0, 0, 1)}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, PUFF), (.42, mix(PUFF, {'chest': (2, 0, 2), 'bees': (0, 0, 70)})), (.75, mix(HOLD, {'bees': (0, 0, 260)})), (1.0667, mix(HOLD, {'bees': (0, 0, 360)}))),
    # Q: a jar of them, from below.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (2, 0, 0), 'chest': (0, 0, 34), 'head': (0, 0, -28)}), (-.40, -.24, 1.04), (6, 0, 0), (.46, .16, .92), 60)),
              (.2667, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, -30), 'head': (-10, 0, 24)}), (-.46, -.06, 1.00), (6, 0, 0), (.14, -.60, 1.50), 150)), (.42, P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (2, 0, -32), 'head': (-10, 0, 26)}), (-.46, -.06, 1.00), (6, 0, 0), (.14, -.52, 1.62), 220)), (.9, mix(HOLD, {'bees': (0, 0, 360)}))),
    # W: that one; go.
    moves.act('w', (0, P(mix(STAND, {'chest': (-2, 0, 16), 'head': (0, 0, -12)}), (-.38, -.32, 1.04), (6, 0, 0), (.40, -.18, 1.38))), (.1333, P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (2, 0, -26), 'head': (-8, 0, 20)}), (-.44, -.10, 1.00), (6, 0, 0), (.12, -.66, 1.36), 140)),
              (.3, P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (2, 0, -28), 'head': (-8, 0, 22)}), (-.44, -.10, 1.00), (6, 0, 0), (.12, -.64, 1.36), 260)), (.7667, mix(HOLD, {'bees': (0, 0, 360)}))),
    # E: honey, off the dipper.
    moves.act('e', (0, HOLD), (.0667, P(mix(STAND, {'spine': (4, 0, 0), 'chest': (4, 0, -10), 'head': (10, 0, 6)}), (-.40, -.26, 1.00), (6, 0, 0), (.14, -.34, .98), 40)), (.1667, P(mix(STAND, {'spine': (4, 0, 0), 'chest': (0, 0, -14), 'head': (-6, 0, 10)}), (-.44, -.16, 1.00), (6, 0, 0), (.26, -.62, 1.36), 110)), (.32, P(mix(STAND, {'spine': (4, 0, 0), 'chest': (0, 0, -14), 'head': (-6, 0, 10)}), (-.44, -.16, 1.00), (6, 0, 0), (.28, -.62, 1.32), 200)), (.7333, mix(HOLD, {'bees': (0, 0, 360)}))),
    # R: all of them.
    moves.act('r', (0, HOLD), (.1333, P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (0, 0, 0), 'at': (0, 0, .06)}), (-.28, -.42, 1.00), (10, 0, 0), (.26, -.42, 1.00), -30)), (.2667, SPREAD(1.62, 120)), (.5, SPREAD(1.68, 270)), (.75, SPREAD(1.64, 440)), (1.0, SPREAD(1.50, 610)), (1.3333, mix(HOLD, {'bees': (0, 0, 720)}))),
    moves.stunned(P({}, (-.40, -.20, .86), (20, 0, 0), (.36, -.16, .84)), sway={'bees': 6}),
    moves.claim((-.46, -.34, .62), r, tool=(8, 0, 0)),
    # Home: a little smoke, so that they come too.
    moves.recall(P({'spine': (2, 0, 0), 'chest': (0, 0, 0), 'head': (6, 0, 0)}, (-.16, -.44, 1.16), (0, 0, 0), (.24, -.36, 1.12))),
    moves.death(HOLD, P({}, (-.42, -.28, .84), (30, 0, 0), (.36, -.22, .84)), P({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), 180)),
]

if __name__ == '__main__':
    rig, body = people.make('Agnes', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2667), ('w', .1333), ('e', .1667), ('r', .2667), ('recall', 0), ('claim', 0), ('death', 1.3)])
