"""Ingram, the Night Watchman (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/ingram.py -- <folder for pictures and the game's file> [--film]

He was told to shut the wicket at nine and let nobody by before it was light. It has not been light since. The wall fell in,
and he took the wicket on his back rather than leave his post: wherever he puts it down is the gate.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

COAT, COAT_LIGHT, COAT_DARK, OAK, OAK_LIGHT, OAK_DARK, FELT, FELT_LIGHT, SKIN, BEARD, BEARD_LIGHT, BRASS, STEEL = '#4A5260', '#626C7C', '#2E343E', '#7A5C3C', '#96744E', '#523C28', '#33302E', '#4C4844', '#CDA68C', '#5A5450', '#78716A', '#A88848', '#868A92'
X, Y = people.GRIP
HOOK = (.330, -.170, 1.010)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('gate', (0, .230, 1.00), (0, .260, 1.50), 'chest'), ('lantern', HOOK, (.330, -.170, .72), 'hips'), ('keys', (-.250, -.120, .900), (-.250, -.120, .68), 'hips')]


def model():
    m = hc.Model(seed=307)
    people.legs(m, COAT_DARK, LEATHER_DARK, calf=LEATHER_DARK, thick=1.40)
    people.coat(m, COAT, SIDE, COAT_DARK, hem=.215, wide=.375, gap=.26, folds=7, waist=.256)
    people.trunk(m, COAT, COAT_LIGHT, wide=1.62, deep=1.52)
    for side in (1, -1):
        people.arm(m, side, COAT, COAT_LIGHT, LEATHER, wide=1.66, bell=.92, top=.90)
        s = '_L' if side > 0 else '_R'
        m.tube([(.344 * side, -.046, .952), (.360 * side, -.078, .898)], [.104, .108], 9, SIDE, 'forearm' + s)
    # A watchman's cape in three falls, one over the other.
    people.mantle(m, COAT_DARK, reach=.455, drop=1.040, segs=22, points=.012)
    people.mantle(m, COAT_DARK, reach=.385, drop=1.155, segs=22, points=.012, colour=COAT)
    people.mantle(m, COAT_DARK, reach=.300, drop=1.245, segs=22, points=.012)
    for z in (1.010, .930, .850):
        for s in (-1, 1):
            m.box((.060 * s, -.258 - .10 * (1.01 - z), z), (.034, .022, .034), BRASS, 'spine' if z > .95 else 'hips')
    belt(m)
    head(m)
    gate(m)
    lantern(m)
    catcher(m)
    return m


def belt(m):
    m.upright([(.905, .268, .250), (.912, .284, .266), (.966, .276, .258), (.974, .256, .238)], 16, LEATHER, 'hips')
    m.box((0, -.272, .938), (.086, .026, .080), BRASS, 'hips')
    x, y, z = -.250, -.120, .900
    m.ring((x, y - .030, z - .070), .066, .010, IRON, 'keys', axis=(1, .4, 0), segs=10)
    for k, a in enumerate((-.5, 0, .5)):  # every one of them to a door that fell in
        px, py = x + .020 * math.sin(a * 3), y - .030 + .05 * a
        m.box((px, py, z - .190), (.014, .014, .140), (PEWTER, BRASS, IRON)[k], 'keys', turn=(14 * a, 0, 0))
        m.box((px, py - .016, z - .246), (.012, .040, .030), (PEWTER, BRASS, IRON)[k], 'keys')


def head(m):
    people.face(m, skin=SKIN, wide=1.08, nose=1.35, mouth=None)
    m.upright([(1.330, .150, .150, 0, .004), (1.400, .168, .165, 0, .004), (1.455, .160, .158, 0, .002), (1.440, .130, .128, 0, .002)], 14, SIDE, ['chest', 'neck', 'head', 'head'])  # a muffler up to the ears
    beard = lambda band, a: BEARD if round(a * 5) % 2 else BEARD_LIGHT
    m.upright([(1.545, .166, .160, 0, -.006), (1.470, .168, .182, 0, -.022), (1.390, .142, .196, 0, -.050), (1.310, .094, .150, 0, -.080), (1.240, .030, .050, 0, -.110)], 12, beard, 'head', arc=(FRONT - 1.25, FRONT + 1.25))
    for s in (-1, 1):
        m.loft([((.012 * s, -.178, 1.492), (0, .022, 0), (0, 0, .018)), ((.060 * s, -.186, 1.482), (0, .024, 0), (0, 0, .022)), ((.118 * s, -.158, 1.446), (0, .008, 0), (0, 0, .008))], 6, BEARD_LIGHT, 'head', caps=(True, True))
        m.box((.056 * s, -.160, 1.606), (.070, .026, .022), BEARD, 'head', turn=(0, 10 * s, 0))
    # A broad hat pinched up in front with a candle end on its brim, to see whom he sends away.
    brim = lambda i, a: (1, .040 * math.cos(a * 2) if i in (1, 2, 3) else 0)
    m.upright([(1.660, .158, .160, 0, .004), (1.652, .305, .295, 0, .010), (1.668, .322, .312, 0, .010), (1.682, .300, .292, 0, .010), (1.690, .170, .172, 0, .006)], 20, lambda band, a: FELT_LIGHT if band == 1 else FELT, 'head', shape=brim)
    m.upright([(1.676, .172, .176, 0, .006), (1.738, .174, .178, 0, .008)], 14, SIDE, 'head')
    m.upright([(1.734, .162, .166, 0, .008), (1.830, .146, .150, 0, .014), (1.900, .128, .130, 0, .024), (1.915, .070, .072, 0, .026), (1.905, .010, .010, 0, .026)], 14, lambda band, a: FELT_LIGHT if band == 1 and round(a * 2) % 3 == 0 else FELT, 'head')
    people.candle(m, (0, -.236, 1.650), 'head', .060, size=.024)


def gate(m):
    # The wicket of the south gate: five oak boards, two iron bands, the ring, and the little window with its bars.
    y = .372
    wide, low, high = .108, .400, 1.640
    for k in range(5):
        x = (k - 2) * wide
        top = high - .075 * abs(k - 2) ** 1.5
        paint = (OAK, OAK_LIGHT, OAK_DARK, OAK_LIGHT, OAK)[k]
        if k == 2:  # the window
            m.box((x, y, (low + 1.190) / 2), (wide - .008, .058, 1.190 - low), paint, 'gate')
            m.box((x, y, (1.400 + top) / 2), (wide - .008, .058, top - 1.400), paint, 'gate')
            for dx in (-.026, .006, .038):
                m.box((x + dx - .006, y, 1.295), (.012, .014, .220), IRON, 'gate')
        else:
            m.box((x, y, (low + top) / 2), (wide - .008, .058, top - low), paint, 'gate')
    for z, w in ((.560, .560), (1.120, .560), (1.440, .500)):
        m.box((0, y + .036, z), (w, .018, .060), IRON, 'gate')
        for k in range(4):
            m.box(((k - 1.5) * w * .27, y + .050, z), (.028, .018, .028), PEWTER, 'gate', turn=(0, 45, 0))
    m.ring((.110, y + .062, .860), .066, .013, IRON, 'gate', axis=(0, 1, 0), segs=12)
    m.box((.110, y + .044, .925), (.060, .026, .050), IRON, 'gate')
    # The city's colours, nailed across it: torn, and still up.
    m.loft([((-.262, y + .046, .800), (0, 0, .165), (0, .006, 0)), ((-.120, y + .056, .790), (0, 0, .185), (0, .008, 0)), ((.020, y + .052, .800), (0, 0, .170), (0, .008, 0)), ((.052, y + .050, .790), (0, 0, .120), (0, .006, 0))], 6, SIDE, 'gate', caps=(True, True))
    m.box((0, y + .046, 1.285 + .235), (.470, .016, .072), SIDE, 'gate')
    m.box((0, y + .046, .478), (.540, .016, .070), SIDE, 'gate')
    for s in (-1, 1):  # two straps to his shoulders
        m.tube([(.165 * s, y - .030, 1.30), (.172 * s, .240, 1.392), (.176 * s, .090, 1.420), (.180 * s, -.060, 1.392), (.184 * s, -.186, 1.300), (.186 * s, -.232, 1.215)], .026, 5, LEATHER_DARK, 'chest')


def lantern(m):
    x, y, z = HOOK
    m.tube([(.262, -.120, 1.000), (.300, -.150, 1.030), (x, y, z)], .012, 5, IRON, 'hips')
    m.tube([(x, y, z), (x, y, z - .070)], .008, 4, IRON, 'lantern')
    m.upright([(z - .070, .012, .012, x, y), (z - .092, .072, .072, x, y), (z - .104, .078, .078, x, y), (z - .108, .050, .050, x, y)], 6, IRON, 'lantern')
    m.upright([(z - .106, .058, .058, x, y), (z - .250, .058, .058, x, y)], 6, lambda band, a: LIGHT, 'lantern')
    for k in range(6):
        a = math.pi / 3 * k
        m.box((x + .062 * math.cos(a), y + .062 * math.sin(a), z - .178), (.013, .013, .148), IRON, 'lantern')
    m.upright([(z - .246, .076, .076, x, y), (z - .270, .080, .080, x, y), (z - .282, .040, .040, x, y)], 6, IRON, 'lantern', caps=(True, True))


def catcher(m):
    # A staff as long as he is, and on its end the iron fork that takes a man round the middle.
    m.tube([(X, Y, .10), (X, Y, .14), (X, Y, .80), (X, Y, 1.72)], [.026, .036, .031, .029], 7, lambda band, a: IRON if band < 1 else WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, 1.00), (X, Y, 1.14)], .041, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.62), (X, Y, 1.76)], [.042, .038], 7, IRON, 'tool')
    for s in (-1, 1):
        arc = [(X, Y + s * .150 * math.sin(t) * 1.06, 1.905 - .155 * math.cos(t)) for t in (0, .5, 1.0, 1.55, 2.1, 2.62)]
        m.tube(arc, [.026, .024, .022, .021, .019, .012], 6, lambda band, a: STEEL if band > 1 else IRON, 'tool')
        for t in (1.0, 1.55, 2.1):  # teeth, turned inwards
            y, z = Y + s * .150 * math.sin(t) * 1.06, 1.905 - .155 * math.cos(t)
            m.tube([(X, y, z), (X, y - s * .052 * math.sin(t), z + .052 * math.cos(t))], [.013, .002], 4, STEEL, 'tool')
    m.loft([((X, Y + .010, 1.665), (0, 0, .040), (.006, 0, 0)), ((X, Y + .110, 1.610), (0, 0, .066), (.007, 0, 0)), ((X, Y + .200, 1.560), (0, 0, .046), (.006, 0, 0)), ((X, Y + .262, 1.500), (0, 0, .010), (.004, 0, 0))], 5, SIDE, 'tool', caps=(True, True))


r = Reach(EXTRA)
P = lambda body, right, tool=(0, 0, 0), left=None, gate=0, lantern=0, keys=0, **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.85, .30, -.7), **more), {'gate': (gate, 0, 0), 'lantern': (0, lantern, 0), 'keys': (keys, 0, 0)})
ON = lambda z: ('tool', (X, Y, z))
WIDE = {'thigh_L': (-8, -10, 0), 'shin_L': (10, 0, 0), 'thigh_R': (4, 10, 0), 'shin_R': (6, 0, 0), 'at': (0, 0, -.015)}
HOLD = P(mix(WIDE, {'chest': (2, 0, -6), 'head': (0, 0, 7)}), (-.54, -.24, 1.02), (0, 0, 0), (.44, -.18, .92))
CARRY = P({'chest': (2, 0, 0)}, (-.52, -.24, 1.02), (24, -4, 0), gate=3)
TWO = lambda body, right, tool, **more: P(body, right, tool, ON(1.36), **more)
AIM = mix(moves.BACK, {'spine': (-2, 0, 0), 'chest': (-2, 0, -26), 'head': (4, 0, 22), 'at': (0, 0, -.02)})
THRUST = mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (12, 0, 14), 'head': (-14, 0, -12)})
UPRIGHT = mix(moves.CROUCH, {'spine': (6, 0, 0), 'chest': (4, 0, 0), 'head': (-8, 0, 0), 'at': (0, 0, .07)})

ALL = [
    moves.idle(HOLD, sway={'lantern': 5, 'keys': 4, 'gate': .8}, glance=16, seconds=3.2),
    moves.run(CARRY, seconds=.7, lean=.6, reach=.90, bob=.05, sway={'lantern': 14, 'keys': 14, 'gate': 2.5}),
    moves.act('attack', (0, HOLD), (.167, TWO(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-8, 0, -30), 'head': (6, 0, 26)}), (-.48, .02, 1.16), (-40, -24, 0), gate=-3)),
              (.267, TWO(THRUST, (-.26, -.50, 1.06), (66, 0, 14), gate=5, lantern=12)), (.42, TWO(mix(THRUST, {'chest': (4, 0, 8)}), (-.24, -.48, .98), (78, 0, 18), gate=2)), (.78, mix(HOLD, {'lantern': (0, -8, 0), 'gate': (-1, 0, 0)})), (1.0667, HOLD)),
    # Q: the long end of the staff, swept across whoever is before him.
    moves.act('q', (0, HOLD), (.1, TWO(mix(moves.BACK, {'spine': (2, 0, 0), 'chest': (0, 0, -44), 'head': (4, 0, 36)}), (-.52, .04, 1.02), (66, 0, -70), gate=-2)),
              (.2, TWO(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, 20), 'head': (-12, 0, -16)}), (-.26, -.50, .98), (80, 0, 10), gate=4, lantern=14)),
              (.3667, TWO(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, 42), 'head': (-8, 0, -34)}), (-.10, -.52, .98), (78, 0, 52), gate=0, lantern=-10)), (.9, HOLD)),
    # W: the fork goes out over their heads and comes back with somebody.
    moves.act('w', (0, HOLD), (.1, TWO(AIM, (-.46, .06, 1.10), (74, 0, -4), gate=-2)), (.2667, TWO(mix(THRUST, {'spine': (4, 0, 0)}), (-.24, -.62, 1.10), (84, 0, 4), gate=5, lantern=10)),
              (.4333, TWO(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-8, 0, -20), 'head': (4, 0, 16), 'at': (0, .03, -.03)}), (-.40, -.10, 1.02), (72, 0, -4), gate=-5, lantern=-12)), (.9333, HOLD)),
    # E: butt on the stones, and there he stands.
    moves.act('e', (0, P(mix(WIDE, {'spine': (-4, 0, 0), 'chest': (-4, 0, 0), 'at': (0, 0, .03)}), (-.36, -.42, 1.26), (0, 0, 0), ON(1.34), gate=-3)), (.1333, P(UPRIGHT, (-.30, -.44, .98), (4, 0, 0), ON(1.20), gate=6, lantern=16, keys=14)),
              (.4, P(mix(UPRIGHT, {'at': (0, 0, .03)}), (-.30, -.44, 1.0), (2, 0, 0), ON(1.20), gate=0, lantern=-8)), (.8667, HOLD)),
    # R: the wicket slams, wherever that is.
    moves.act('r', (0, HOLD), (.2, P(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .05)}), (-.34, -.30, 1.50), (-6, 0, 0), ON(1.30), gate=-8)),
              (.3, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (12, 0, 0), 'head': (-20, 0, 0), 'at': (0, 0, .03)}), (-.26, -.50, .84), (6, 0, 0), ON(1.18), gate=16, lantern=20, keys=20)),
              (.6, P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (8, 0, 0), 'head': (-18, 0, 0), 'at': (0, 0, .04)}), (-.26, -.50, .87), (4, 0, 0), ON(1.18), gate=4, lantern=-10)), (1.3333, HOLD)),
    moves.stunned(P({}, (-.48, -.26, .92), (16, 8, 0), (.42, -.18, .86), gate=5), sway={'gate': 0, 'lantern': 14, 'keys': 10}),
    moves.claim((-.50, -.34, .84), r, tool=(0, -4, 0)),
    # Home: the lantern up, and who goes there?
    moves.recall(P(mix(WIDE, {'chest': (-2, 0, 10), 'head': (4, 0, -14)}), (-.54, -.22, 1.02), (0, 0, 0), (.36, -.40, 1.36)), sway={'lantern': 6, 'keys': 4}),
    moves.death(HOLD, P({}, (-.48, -.36, .78), (20, 6, 0), (.42, -.22, .82), gate=10), P({}, (-.44, -.40, 1.10), (60, 0, 0), (.32, -.40, 1.0), gate=4)),
]

if __name__ == '__main__':
    rig, body = people.make('Ingram', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .175), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .2667), ('e', .1333), ('r', .2), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
