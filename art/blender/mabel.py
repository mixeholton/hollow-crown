"""Mabel, the Chandler (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/mabel.py -- <folder for pictures and the game's file> [--film]

When the lights went out she lit one on her own head, so as to have both hands free, and then forgot it. It has burnt since,
and is no shorter; what runs down has made her a hood and a collar. She knows by the flame who is about to need another.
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

DRESS, DRESS_LIGHT, DRESS_DARK, WAX, WAX_LIGHT, WAX_DARK, APRON, APRON_DARK, BRASS, BRASS_LIGHT, BRASS_DARK, ASH, ASH_LIGHT, HONEY, ROSY = '#6A5A74', '#8C7A96', '#443A4C', '#EFDDAC', '#FBF1D4', '#D2B878', '#B89A76', '#8A6E50', '#B8964E', '#DCBC78', '#7E6432', '#9A7850', '#C09A6A', '#DDA83E', '#D89080'
X, Y = people.GRIP
FIST, TOP = (.402, -.172, .765), (X, Y - .170, 1.700)
CROWN = (0, .010, 2.075)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('cone', TOP, (TOP[0], TOP[1], 1.45), 'tool'), ('rod', FIST, (FIST[0], FIST[1], 1.0), 'hand_L'), ('tapers', (FIST[0], FIST[1], .752), (FIST[0], FIST[1], .45), 'rod'), ('flame', CROWN, (0, .010, 2.25), 'head')]


def model():
    m = hc.Model(seed=239)
    people.legs(m, DRESS_DARK, LEATHER_DARK, thick=1.02)
    people.coat(m, DRESS, SIDE, DRESS_DARK, hem=.09, wide=.400, gap=0, folds=10, waist=.214)
    people.trunk(m, DRESS, DRESS_LIGHT, wide=1.24, deep=1.24)
    for side in (1, -1):
        people.arm(m, side, DRESS, DRESS_LIGHT, SKIN, wide=1.16, bell=.80, bare=SKIN, top=.76)
        s = '_L' if side > 0 else '_R'
        m.tube([(.284 * side, .018, 1.095), (.300 * side, .016, 1.060), (.318 * side, .006, 1.022)], [.082, .098, .084], 9, SIDE, {'upper_arm' + s: .6, 'forearm' + s: .4})
    people.mantle(m, DRESS_DARK, reach=.385, drop=1.085, segs=20, points=.035)
    apron(m)
    collar(m)
    head(m)
    hood(m)
    tapers(m)
    snuffer(m)
    return m


def drip(m, a, reach, top, low, size, bone, centre=(0, 0), squash=.80, paint=WAX):
    """A run of wax, down and a little out, with its drop at the end."""
    c, s = math.cos(a), math.sin(a)
    at = lambda grow, z: (centre[0] + (reach + grow) * c, centre[1] + (reach + grow) * s * squash, z)
    m.tube([at(-.030, top), at(.004, (top * .75 + low * .25)), at(.012, low + size * 1.5), at(.016, low + size * .6), at(.012, low - size * .2)], [size * .8, size, size * .72, size * 1.05, size * .25], 6, paint, bone, caps=(True, True))


def apron(m):
    m.upright([(.905, .226, .206), (.880, .240, .222), (.600, .325, .320, 0, .010), (.230, .404, .400, 0, .024), (.235, .386, .382, 0, .024)], 10, lambda band, a: APRON if band < 2 else APRON_DARK if band == 2 else LEATHER_DARK, hc.skirt_weight, arc=(FRONT - .66, FRONT + .66))
    m.upright([(.925, .214, .194), (1.040, .206, .184), (1.170, .214, .184), (1.250, .196, .162)], 10, APRON, ['hips', 'spine', 'chest', 'chest'], arc=(FRONT - .62, FRONT + .62))
    m.upright([(.910, .218, .198), (.915, .234, .214), (.962, .226, .206), (.967, .20, .18)], 14, LEATHER_DARK, 'hips')
    for x, y, z, k in ((-.090, -.300, .740, 1.0), (.050, -.322, .640, .8), (.120, -.330, .420, 1.1), (-.060, -.372, .380, .7)):  # what has not come out
        m.tube([(x, y + .012, z + .040 * k), (x, y - .004, z), (x * 1.02, y - .016, z - .060 * k)], [.012, .024 * k, .006], 5, WAX, {'skirt_F': .8, 'hips': .2})
    # A bow behind, its ends down to her heels.
    m.tube([(0, .200, .945), (0, .240, .945)], .032, 7, SIDE, 'hips', caps=(True, True))
    for s in (-1, 1):
        m.loft([((.015 * s, .222, .945), (0, .014, 0), (0, 0, .018)), ((.085 * s, .236, .975), (0, .024, 0), (0, 0, .052)), ((.150 * s, .230, .960), (0, .014, 0), (0, 0, .056))], 6, SIDE, 'hips', caps=(True, True))
        m.loft([((.014 * s, .226, .930), (.026, 0, 0), (0, .010, 0)), ((.060 * s, .300, .700), (.040, 0, 0), (0, .010, 0)), ((.090 * s, .372, .440), (.048, 0, 0), (0, .008, 0))], 5, SIDE, {'skirt_B': .7, 'hips': .3}, caps=(True, True))


def collar(m):
    # It ran down over her shoulders, and set.
    n = 11
    m.upright([(1.420, .095, .095), (1.400, .150, .140), (1.350, .215, .185), (1.290, .262, .212), (1.262, .270, .218), (1.262, .250, .198)], 18, lambda band, a: WAX_LIGHT if band < 2 else WAX, people.arms_too, shape=lambda i, a: (1 + .03 * math.cos(5 * a), .014 * math.sin(4 * a) if i > 2 else 0))
    for k in range(n):
        a = FRONT + 2 * math.pi * (k + .5) / n
        drip(m, a, .268, 1.300, 1.195 - .055 * (k * 5 % 4), .025 + .004 * (k % 3), people.arms_too, squash=.82, paint=WAX if k % 3 else WAX_LIGHT)
    for s in (-1, 1):
        x, y = .238 * s, .030
        bone = {'chest': .5, 'upper_arm' + ('_L' if s > 0 else '_R'): .5}
        m.upright([(1.290, .066, .066, x, y), (1.330, .052, .052, x, y), (1.430, .046, .046, x, y), (1.436, .034, .034, x, y), (1.424, .01, .01, x, y)], 8, WAX_LIGHT, bone)
        m.upright([(1.350, .0535, .0535, x, y), (1.385, .052, .052, x, y)], 8, SIDE, bone)
        people.flame(m, (x, y, 1.430), bone, 1.35)
        x, y = .165 * s, .130
        m.upright([(1.320, .050, .050, x, y), (1.350, .038, .038, x, y), (1.410 - .02 * s, .034, .034, x, y), (1.406 - .02 * s, .01, .01, x, y)], 7, WAX, 'chest')
        people.flame(m, (x, y, 1.408 - .02 * s), 'chest', 1.1)


def head(m):
    people.face(m, skin=SKIN, wide=1.04, nose=.85, mouth=None)
    m.tube([(-.036, -.142, 1.472), (-.018, -.150, 1.462), (.018, -.150, 1.462), (.036, -.142, 1.472)], [.004, .009, .009, .004], 5, '#94524A', 'head')
    for s in (-1, 1):
        m.tube([(.086 * s, -.128, 1.516), (.091 * s, -.142, 1.515)], [.028, .020], 7, ROSY, 'head')


def hood(m):
    # Wax for hair: smooth over the crown of her head, in long runs down the sides and behind.
    m.upright([(1.400, .110, .090, 0, .052), (1.500, .158, .150, 0, .030), (1.600, .172, .172, 0, .010), (1.690, .162, .168, 0, .008)], 14, lambda band, a: WAX if band % 2 else WAX_DARK, 'head', arc=(FRONT + .92, FRONT + 2 * math.pi - .92))
    m.upright([(1.648, .164, .172, 0, .006), (1.655, .180, .188, 0, .006), (1.710, .172, .180, 0, .008), (1.765, .130, .136, 0, .010), (1.800, .094, .096, 0, .010), (1.830, .078, .078, 0, .010)], 14, lambda band, a: WAX_LIGHT if band > 1 else WAX, 'head', shape=lambda i, a: (1, .016 * math.cos(5 * a) if i < 2 else 0))
    for a, low, size in ((-.85, 1.560, .024), (-2.35, 1.500, .026), (-.25, 1.440, .030), (.35, 1.380, .030), (.95, 1.330, .034), (1.55, 1.290, .034), (2.15, 1.350, .032), (2.75, 1.420, .030), (3.40, 1.450, .028)):
        drip(m, a, .172, 1.690, low, size, 'head', centre=(0, .008), squash=1.02, paint=WAX_LIGHT if size > .031 else WAX)
    # The one she lit.
    m.upright([(1.800, .086, .086, 0, .010), (1.840, .070, .070, 0, .010), (1.980, .066, .066, 0, .010), (2.040, .068, .068, 0, .010), (2.060, .062, .062, 0, .010), (2.052, .048, .048, 0, .010), (2.030, .01, .01, 0, .010)], 10, lambda band, a: WAX_LIGHT if band != 4 else WAX, 'head')
    m.upright([(1.880, .0725, .0725, 0, .010), (1.925, .072, .072, 0, .010)], 10, SIDE, 'head')
    for a, low in ((-1.2, 1.955), (.5, 1.900), (2.4, 1.940), (3.9, 1.985)):
        drip(m, a, .066, 2.055, low, .016, 'head', centre=(0, .010), squash=1.0)
    x, y, z = CROWN
    m.tube([(0, y, 2.030), (0, y, z + .012)], .007, 4, '#2A2020', 'head')
    m.upright([(z - .010, .012, .012, x, y), (z + .022, .038, .038, x, y), (z + .062, .042, .042, x, y), (z + .115, .024, .024, x, y), (z + .175, .003, .003, x, y)], 7, LIGHT, 'flame', caps=(True, True))
    for s, back, tall in ((-1, -.020, 1.855), (1, .045, 1.880)):  # and two that caught from it
        x, y = .108 * s, .010 + back
        m.upright([(1.730, .046, .046, x, y), (1.760, .034, .034, x, y), (tall - .006, .031, .031, x, y), (tall, .024, .024, x, y), (tall - .010, .01, .01, x, y)], 7, WAX, 'head')
        people.flame(m, (x, y, tall - .006), 'head', 1.1)


def tapers(m):
    # Dipped and not yet dry: a rod with six on it, by their wicks.
    x, y, z = FIST
    m.tube([(x, y - .330, z), (x, y - .320, z), (x, y + .250, z), (x, y + .260, z)], [.010, .016, .016, .010], 6, ASH, 'rod', caps=(True, True))
    for k, d in enumerate((-.285, -.205, -.125, .060, .135, .210)):
        m.tube([(x, y + d - .010, z), (x, y + d + .010, z)], .020, 6, ASH_LIGHT, 'rod')
        m.tube([(x, y + d, z), (x, y + d, z - .070)], .005, 4, ASH_LIGHT, 'tapers')
        low = z - .330 - .025 * (k % 3)
        m.upright([(low - .020, .010, .010, x, y + d), (low, .026, .026, x, y + d), (low + .040, .024, .024, x, y + d), (z - .080, .012, .012, x, y + d), (z - .062, .005, .005, x, y + d)], 7, SIDE if k in (1, 4) else HONEY if k in (2, 5) else WAX, 'tapers', caps=(True, True))


def snuffer(m):
    # As long as it must be to reach the chandeliers. The cone hangs from its hook.
    m.tube([(X, Y, .130), (X, Y, .145), (X, Y, 1.100), (X, Y, 1.600)], [.016, .022, .019, .017], 7, lambda band, a: BRASS_DARK if band == 0 else ASH, 'tool', caps=(True, True))
    for z in (.560, .980, 1.380):
        m.tube([(X, Y, z - .030), (X, Y, z + .030)], .025, 7, SIDE if z != .980 else LEATHER, 'tool')
    m.tube([(X, Y, 1.570), (X, Y, 1.590), (X, Y - .010, 1.680), (X, Y - .055, 1.745), (X, Y - .115, 1.750), (X, Y - .160, 1.720), (TOP[0], TOP[1], 1.700)], [.026, .020, .015, .014, .013, .012, .011], 6, BRASS, 'tool', caps=(True, True))
    x, y, z = TOP
    m.ring((x, y, z - .014), .018, .006, BRASS_DARK, 'cone', axis=(1, 0, 0), segs=7)
    m.upright([(z - .030, .010, .010, x, y), (z - .040, .026, .026, x, y), (z - .120, .054, .054, x, y), (z - .125, .060, .060, x, y), (z - .160, .070, .070, x, y), (z - .165, .068, .068, x, y), (z - .250, .098, .098, x, y), (z - .262, .112, .112, x, y), (z - .268, .108, .108, x, y), (z - .250, .080, .080, x, y), (z - .110, .02, .02, x, y)], 11,
              lambda band, a: SIDE if band == 4 else BRASS_LIGHT if band in (3, 5, 7, 8) else BRASS_DARK if band > 8 else BRASS, 'cone', caps=(True, True))
    m.upright([(z - .285, .006, .006, x, y), (z - .262, .022, .022, x, y), (z - .230, .030, .030, x, y), (z - .200, .006, .006, x, y)], 7, LIGHT, 'cone', caps=(True, True))  # what she put out goes on burning in there


r = Reach(EXTRA)
# The cone and the tapers hang down, whatever she does, unless they are swung.
P = lambda body, right, tool, left=None, cone=0, tapers=0, rod=(0, 0, 0), flame=(0, 0, 0), **more: mix(r(body, right=right, tool=tool, left=left, cone=(cone, 0, 0), rod=rod, elbow=(.75, .30, -.8), **more), {'tapers': (tapers, 0, 0), 'flame': flame})
SOFT = {'thigh_L': (-4, -4, 0), 'shin_L': (6, 0, 0), 'thigh_R': (-2, 4, 0), 'shin_R': (4, 0, 0)}
HOLD = P(mix(SOFT, {'chest': (0, 0, -4), 'head': (4, 5, 4)}), (-.48, -.28, .94), (6, -4, 0), (.44, -.30, 1.00))
CARRY = P({'chest': (2, 0, 0)}, (-.50, -.26, 1.02), (12, -8, 0), (.46, -.30, 1.04), cone=10, tapers=14, flame=(-34, 0, 0))
SWING = lambda chest, right, tool, cone, flame, **body: P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (6, 0, chest), 'head': (-10, 0, -chest * .8)}, body), right, tool, (.50, -.10, 1.04), cone, -cone * .4, flame=(flame, 0, 0))
GIVE = lambda y, z, chest, tapers, flame=0: P(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (2, 0, chest), 'head': (-4, 6, -chest * .8)}), (-.50, -.14, .94), (4, -8, 0), (.24, y, z), 0, tapers, flame=(flame, 0, 0))
ALOFT = lambda up, flame, swing: P({'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-8, 0, 0), 'foot_L': (18, 0, 0), 'foot_R': (18, 0, 0), 'at': (0, 0, .035)}, (-.42, -.26, 1.34 + up), (0, -10, 0), (.42, -.24, 1.52 + up), swing, -swing, flame=(flame, 0, 0))

ALL = [
    moves.idle(HOLD, glance=8, seconds=3.0, sway={'cone': 3, 'tapers': 4, 'flame': 9}),
    moves.run(CARRY, seconds=.5667, lean=.6, reach=.8, bob=.045, free_left=False, sway={'cone': 9, 'tapers': 9, 'flame': 8}),
    moves.act('attack', (0, HOLD), (.167, SWING(-26, (-.52, .02, 1.16), (-16, -6, 0), 26, 16)), (.267, SWING(16, (-.24, -.56, 1.14), (52, 0, 0), -56, -24)), (.42, SWING(18, (-.26, -.52, 1.10), (48, 0, 0), 24, 14)), (.75, mix(HOLD, {'cone': (-8, 0, 0), 'tapers': (6, 0, 0)})), (1.0667, HOLD)),
    # Q: a coneful, thrown underhand and far.
    moves.act('q', (0, HOLD), (.0667, SWING(-24, (-.54, .06, 1.00), (34, 0, 0), 60, 14)), (.1667, SWING(20, (-.22, -.60, 1.22), (40, 0, 0), -100, -26)), (.3, SWING(22, (-.24, -.58, 1.26), (30, 0, 0), 30, 16)), (.8333, HOLD)),
    # W: one of them, already lit, held out.
    moves.act('w', (0, P(mix(SOFT, {'chest': (0, 0, 14), 'head': (4, 0, -10)}), (-.50, -.20, .94), (4, -8, 0), (.34, -.36, 1.12), tapers=16)), (.1, GIVE(-.68, 1.44, -22, -34, -18)), (.3, GIVE(-.68, 1.48, -24, 16, 8)), (.5, GIVE(-.62, 1.40, -18, -8)), (.8667, HOLD)),
    # E: the cone over somebody else's light.
    moves.act('e', (0, HOLD), (.1, SWING(-18, (-.50, -.06, 1.24), (20, 0, 0), 30, 14)), (.2, SWING(18, (-.16, -.62, 1.30), (66, 0, 0), -30, -26, at=(0, -.03, 0))), (.3, SWING(20, (-.16, -.60, 1.10), (80, 0, 0), 0, 10)), (.8, HOLD)),
    # R: hers goes up, and every other one with it.
    moves.act('r', (0, HOLD), (.1333, P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (12, 0, 0), 'at': (0, 0, .06)}), (-.44, -.36, .98), (8, 0, 0), (.38, -.44, .88), 16, -20, flame=(20, 0, 0))), (.2667, ALOFT(.10, -20, -26)), (.4, ALOFT(.12, 16, 20)), (.55, ALOFT(.12, -14, -14)), (.75, ALOFT(.08, 10, 8)), (1.3, HOLD)),
    moves.stunned(P({}, (-.44, -.24, .84), (18, -12, 0), (.42, -.20, .90)), sway={'cone': 14, 'tapers': 12, 'flame': 24}),
    moves.claim((-.50, -.34, .72), r, tool=(6, -6, 0), cone=(0, 0, 0), rod=(0, 0, 70)),
    # Home: she shields the flame, and it leans towards the hand.
    moves.recall(P(mix(SOFT, {'head': (10, 0, 0), 'chest': (4, 0, 0)}), (-.44, -.32, .98), (6, -4, 0), (.30, -.42, 1.28)), sway={'cone': 6, 'tapers': 9, 'flame': 14}),
    moves.death(HOLD, P({}, (-.44, -.28, .84), (60, 0, 0), (.40, -.22, .84), 20, 20, flame=(40, 0, 0)), P({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), -40, 40, flame=(-60, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Mabel', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .0667), ('q', .1667), ('w', .1), ('e', .1), ('e', .2), ('r', .2667), ('recall', 0), ('claim', 0), ('death', 1.3)])
