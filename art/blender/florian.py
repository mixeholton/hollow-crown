"""Florian, the Dancing Master (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/florian.py -- <folder for pictures and the game's file> [--film]

A clockmaker made him to teach the king's daughters their steps. He has been wound once a day ever since, he does not know by
whom, and he counts aloud: a dancing master who loses the beat is a cupboard.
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
from people import IRON, LIGHT, PEWTER, SIDE
from reach import Reach

LIME, LIME_LIGHT, LIME_DARK, CHEEK, LIPS, BRASS, BRASS_DARK, SILK, SILK_LIGHT, SILK_DARK, WIG, WIG_DARK, LACE, SHOE, CANE = '#E4D8BE', '#F2EAD6', '#A8987A', '#D09A84', '#9A4A44', '#A88848', '#6E5830', '#8E7A94', '#B2A0B6', '#54465C', '#D8D4CC', '#A8A49E', '#F0EADC', '#3A3030', '#4A3226'
X, Y = people.GRIP
KEY = (0, .175, 1.190)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('key', KEY, (0, .330, 1.190), 'chest'), ('queue', (0, .130, 1.560), (0, .230, 1.250), 'head')]


def model():
    m = hc.Model(seed=341)
    legs(m)
    people.trunk(m, SILK, SILK_LIGHT, front=LACE, wide=1.02, deep=1.04)
    # A coat with skirts for turning in: they stand out by themselves.
    people.coat(m, SILK, SIDE, SILK_DARK, hem=.500, wide=.430, gap=.46, folds=13, waist=.170)
    m.upright([(1.060, .150, .126), (.985, .158, .138), (.930, .176, .156), (.922, .150, .130)], 14, SIDE, 'hips')
    for side in (1, -1):
        arm(m, side)
    people.mantle(m, SILK_DARK, reach=.330, drop=1.155, segs=22, points=.05)
    m.upright([(1.290, .170, .150), (1.330, .205, .180), (1.352, .196, .172), (1.360, .120, .110)], 18, lambda band, a: LACE, 'chest', shape=lambda i, a: (1 + (.07 * math.cos(9 * a) if i in (1, 2) else 0), 0))
    m.loft([((0, -.150, 1.330), (.050, 0, 0), (0, .016, 0)), ((0, -.184, 1.250), (.074, 0, 0), (0, .020, 0)), ((0, -.196, 1.170), (.054, 0, 0), (0, .016, 0)), ((0, -.196, 1.110), (.078, 0, 0), (0, .014, 0))], 8, LACE, 'chest', caps=(True, True))
    m.box((0, -.206, 1.300), (.034, .018, .034), BRASS, 'chest', turn=(0, 45, 0))
    head(m)
    key(m)
    cane(m)
    return m


def legs(m):
    """Turned limewood, with a brass ball for a knee; breeches above and a dancer's shoe below, always on his toes."""
    for side, s in ((1, '_L'), (-1, '_R')):
        x, thigh, shin, foot = .10 * side, 'thigh' + s, 'shin' + s, 'foot' + s
        m.tube([(.085 * side, 0, .93), (.095 * side, -.005, .74), (x, -.012, .575)], [.092, .090, .076], 9, SILK_DARK, [{'hips': .5, thigh: .5}, thigh, thigh])
        m.tube([(x, -.012, .600), (x, -.012, .565)], [.084, .084], 9, SIDE, thigh)
        m.upright([(.455, .020, .020, x, -.010), (.470, .040, .040, x, -.010), (.502, .050, .050, x, -.010), (.534, .040, .040, x, -.010), (.550, .020, .020, x, -.010)], 8, BRASS, shin, caps=(True, True))
        m.tube([(x, -.008, .475), (x, .008, .360), (x, .018, .220), (x, .020, .130)], [.044, .058, .036, .028], 9, lambda band, a: LIME_LIGHT if math.cos(a) > .5 else LIME, shin)
        m.upright([(.085, .016, .016, x, .020), (.105, .036, .036, x, .020), (.135, .034, .034, x, .020), (.150, .016, .016, x, .020)], 7, BRASS, shin, caps=(True, True))
        m.loft([((x, .066, .062), (.028, 0, 0), (0, 0, .030)), ((x, .010, .068), (.042, 0, 0), (0, 0, .044)), ((x, -.090, .042), (.046, 0, 0), (0, 0, .036)), ((x, -.180, .028), (.028, 0, 0), (0, 0, .022)), ((x, -.210, .034), (.006, 0, 0), (0, 0, .008))], 8, SHOE, foot, caps=(True, True))
        m.box((x, .056, .020), (.036, .036, .046), LIPS, foot, taper=1.3)
        m.box((x, -.062, .092), (.056, .024, .040), BRASS, foot, turn=(-24, 0, 0))


def arm(m, side):
    s = '_L' if side > 0 else '_R'
    up, fore, palm = 'upper_arm' + s, 'forearm' + s, 'hand' + s
    at = lambda x, y, z: (x * side, y, z)
    m.tube([at(.13, 0, 1.29), at(.20, 0, 1.25), at(.27, .015, 1.12), at(.300, .02, 1.07)], [.050, .062, .066, .060], 9, SILK, [{'chest': 1}, {'chest': .3, up: .7}, up, up])
    m.tube([at(.292, .018, 1.085), at(.306, .020, 1.055), at(.300, .016, 1.030)], [.072, .096, .100], 10, lambda band, a: SIDE if band else LACE, up)  # a wide cuff at the elbow, and lace out of it
    m.upright([(1.012, .014, .014, .312 * side, .018), (1.028, .036, .036, .312 * side, .018), (1.056, .036, .036, .312 * side, .018), (1.070, .014, .014, .312 * side, .018)], 7, BRASS, fore, caps=(True, True))
    m.tube([at(.314, .012, 1.035), at(.334, -.030, .975), at(.362, -.085, .890)], [.034, .042, .027], 8, lambda band, a: LIME_LIGHT if math.cos(a) > .5 else LIME, fore)
    m.tube([at(.362, -.085, .892), at(.372, -.100, .868)], [.032, .032], 7, BRASS, fore)
    m.box(at(.395, -.142, .806), (.060, .078, .092), LIME_LIGHT, palm, turn=(-22, -8 * side, 0), taper=.9)
    for k in range(3):
        m.box(at(.402 + .004 * k, -.196 + .024 * k, .742), (.052, .018, .064), LIME, palm, turn=(-22, -8 * side, 0))
    m.box(at(.362, -.170, .796), (.020, .064, .026), LIME, palm, turn=(0, 0, 20 * side))


def head(m):
    # Painted to please at a distance; the jaw is on a pin, for the counting.
    m.tube([(0, 0, 1.320), (0, -.008, 1.440)], [.044, .040], 8, BRASS, ['chest', 'head'])
    m.upright([(1.420, .060, .066, 0, -.030), (1.440, .098, .106, 0, -.022), (1.490, .126, .134, 0, -.012), (1.545, .140, .146), (1.610, .144, .150), (1.700, .118, .124)], 14, lambda band, a: LIME_LIGHT if from_front(a) < 1.0 else LIME, 'head', caps=(True, True))
    m.box((0, -.158, 1.532), (.026, .044, .060), LIME_LIGHT, 'head', taper=.45)
    for s in (-1, 1):
        m.box((.054 * s, -.146, 1.578), (.050, .016, .026), LIGHT, 'head', turn=(0, 6 * s, 14 * s))
        m.tube([(.026 * s, -.156, 1.618), (.058 * s, -.150, 1.634), (.092 * s, -.126, 1.616)], [.005, .008, .003], 4, SHOE, 'head')
        m.loft([((.074 * s, -.130, 1.514), (.028, .012 * s, 0), (0, 0, .026)), ((.078 * s, -.136, 1.514), (.022, .010 * s, 0), (0, 0, .020))], 8, CHEEK, 'head', caps=(True, True))
        m.box((.034 * s, -.120, 1.452), (.007, .024, .036), LIME_DARK, 'head')  # the slots of the jaw
        m.upright([(1.505, .012, .012, .146 * s, .004), (1.520, .022, .022, .146 * s, .004), (1.540, .012, .012, .146 * s, .004)], 6, BRASS, 'head', caps=(True, True))
    m.loft([((0, -.140, 1.482), (.030, 0, 0), (0, .010, .012)), ((0, -.152, 1.482), (.022, 0, 0), (0, .006, .009))], 8, LIPS, 'head', caps=(True, True))
    m.box((.060, -.138, 1.480), (.012, .010, .012), SHOE, 'head')  # a beauty spot
    # A wig, combed up, in three rolls on either side; the queue swings.
    m.upright([(1.560, .160, .160, 0, .030), (1.640, .172, .176, 0, .026), (1.730, .164, .172, 0, .026), (1.810, .124, .134, 0, .034), (1.845, .060, .066, 0, .040), (1.852, .008, .008, 0, .040)], 16, lambda band, a: WIG_DARK if round(a * 3) % 4 == 0 else WIG, 'head',
              shape=lambda i, a: (1, .080 * max(0, math.cos(a - FRONT)) if i == 0 else 0))
    for s in (-1, 1):
        for k in range(3):
            m.tube([(.168 * s, -.060 + .012 * k, 1.640 - .062 * k), (.176 * s, .060 + .012 * k, 1.640 - .062 * k)], [.032, .032], 8, WIG if k % 2 else WIG_DARK, 'head', caps=(True, True))
    m.tube([(0, .160, 1.600), (0, .200, 1.500), (0, .215, 1.360), (0, .220, 1.230), (0, .224, 1.180)], [.044, .040, .034, .026, .006], 7, WIG, 'queue')
    m.tube([(0, .194, 1.525), (0, .204, 1.480)], [.052, .052], 7, SIDE, 'queue')
    for s in (-1, 1):
        m.loft([((.010 * s, .235, 1.505), (.010, 0, 0), (0, 0, .014)), ((.070 * s, .245, 1.525), (.008, .010, 0), (0, 0, .040)), ((.120 * s, .240, 1.505), (.006, .006, 0), (0, 0, .030))], 5, SIDE, 'queue', caps=(True, True))


def key(m):
    # Between his shoulders, where he cannot reach it; as large as a plate.
    x, y, z = KEY
    m.upright([(z - .044, .030, .010, x, .140), (z, .050, .012, x, .140), (z + .044, .030, .010, x, .140)], 10, BRASS_DARK, 'chest', caps=(True, True))
    m.tube([(x, .120, z), (x, .310, z)], .020, 8, BRASS, 'key', caps=(True, True))
    for s in (-1, 1):
        m.loft([((.012 * s, .305, z), (0, .014, 0), (0, 0, .018)), ((.060 * s, .312, z), (0, .013, 0), (0, 0, .052)), ((.120 * s, .314, z), (0, .012, 0), (0, 0, .068)), ((.170 * s, .312, z), (0, .011, 0), (0, 0, .046)), ((.188 * s, .310, z), (0, .008, 0), (0, 0, .012))], 8, BRASS, 'key', caps=(True, True))
        m.box((.110 * s, .314, z), (.044, .034, .050), BRASS_DARK, 'key')


def cane(m):
    # The master's staff: he beats time with it, and his pupils.
    m.tube([(X, Y, .060), (X, Y, .120), (X, Y, .800), (X, Y, 1.480)], [.018, .026, .021, .026], 8, lambda band, a: BRASS if band < 1 else CANE, 'tool', caps=(True, True))
    m.tube([(X, Y, .980), (X, Y, 1.090)], .034, 8, SIDE, 'tool')
    m.tube([(X, Y, 1.300), (X, Y, 1.325)], .034, 8, BRASS, 'tool')
    m.upright([(1.470, .034, .034, X, Y), (1.495, .050, .050, X, Y), (1.530, .058, .058, X, Y), (1.575, .042, .042, X, Y), (1.592, .010, .010, X, Y)], 10, BRASS, 'tool', caps=(True, True))
    for s in (-1, 1):  # two ribbons
        m.loft([((X, Y + .020 * s, 1.465), (.004, 0, 0), (0, .014, 0)), ((X + .016, Y + .060 * s, 1.360), (.005, 0, 0), (0, .026, 0)), ((X + .010, Y + .052 * s, 1.250), (.005, 0, 0), (0, .024, 0)), ((X + .022, Y + .084 * s, 1.160), (.004, 0, 0), (0, .018, 0))], 4, SIDE, 'tool', caps=(True, True))


r = Reach(EXTRA)
P = lambda body, right, tool=(0, 0, 0), left=None, key=0, queue=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), {'key': (0, key, 0), 'queue': (queue, 0, 0)})
# On the toes, one foot before the other and turned out.
POISED = {'thigh_L': (-16, -8, 14), 'shin_L': (10, 0, 0), 'foot_L': (26, 0, 6), 'thigh_R': (8, 6, -14), 'shin_R': (6, 0, 0), 'foot_R': (16, 0, -8), 'chest': (-6, 0, -10), 'spine': (-4, 0, 0), 'head': (4, 0, 14), 'at': (0, 0, .035)}
HOLD = P(POISED, (-.56, -.26, 1.02), (0, -4, 0), (.46, -.20, 1.10))
CARRY = P({'chest': (-6, 0, 0), 'spine': (-4, 0, 0), 'head': (4, 0, 0)}, (-.54, -.18, 1.04), (40, -20, 0), (.52, -.08, 1.14), queue=16)
LUNGE = {'thigh_L': (-52, -4, 0), 'shin_L': (40, 0, 0), 'foot_L': (12, 0, 0), 'thigh_R': (42, 4, 0), 'shin_R': (4, 0, 0), 'foot_R': (36, 0, 0), 'spine': (4, 0, 0), 'chest': (0, 0, 0), 'head': (-4, 0, 0), 'at': (0, -.05, -.10), 'skirt_B': (26, 0, 0), 'skirt_F': (-24, 0, 0)}
SPIN = lambda turn, up=0: {'root': (0, 0, turn), 'thigh_L': (-4, 0, 6), 'foot_L': (40, 0, 0), 'thigh_R': (-58, 34, -30), 'shin_R': (92, 0, 0), 'foot_R': (30, 0, 0), 'spine': (-4, 0, 0), 'chest': (-4, 0, 0), 'at': (0, 0, .07 + up),
                           'skirt_F': (-34, 0, 0), 'skirt_B': (34, 0, 0), 'skirt_L': (0, -34, 0), 'skirt_R': (0, 34, 0)}
BOW = {'spine': (30, 0, 0), 'chest': (26, 0, 0), 'head': (4, 0, 0), 'thigh_L': (-50, -4, 0), 'shin_L': (8, 0, 0), 'foot_L': (20, 0, 0), 'thigh_R': (-8, 8, 0), 'shin_R': (46, 0, 0), 'foot_R': (-38, 0, 0), 'at': (0, .10, -.11), 'skirt_B': (34, 0, 0)}

ALL = [
    moves.idle(HOLD, glance=10, seconds=3.0, turns={'key': (0, 1, 0)}, sway={'queue': 3}),
    moves.run(CARRY, seconds=17 / 30, lean=.35, reach=1.15, bob=.075, free_left=False, turns={'key': (0, 1, 0)}, sway={'queue': 12}),
    # A cut from above, another from the side, and back into position: all to the count.
    moves.act('attack', (0, HOLD), (.167, P(mix(POISED, {'chest': (-4, 0, -24), 'head': (0, 0, 18)}), (-.50, .02, 1.42), (-50, -24, 0), (.44, -.34, 1.14), 40)), (.267, P(mix(LUNGE, {'chest': (4, 0, 16), 'head': (-4, 0, -10)}), (-.18, -.62, 1.14), (86, 0, 6), (.52, .14, 1.16), 60, 14)),
              (.4, P(mix(LUNGE, {'chest': (2, 0, 26), 'head': (-2, 0, -18)}), (-.06, -.58, 1.10), (88, 0, 30), (.54, .16, 1.18), 70)), (.72, HOLD), (1.0667, HOLD)),
    # Q: a long slide, the point ahead of him.
    moves.act('q', (0, P(mix(POISED, {'chest': (0, 0, -20)}), (-.52, .02, 1.10), (80, 0, 0), (.44, -.30, 1.12))), (.1, P(LUNGE, (-.24, -.64, 1.16), (90, 0, 0), (.52, .16, 1.24), 90, 30)), (.3, P(mix(LUNGE, {'at': (0, 0, .02)}), (-.26, -.60, 1.16), (90, 0, 0), (.54, .12, 1.26), 160, 20)), (.8, mix(HOLD, {'key': (0, 180, 0)}))),
    # W: once round, on one foot, the skirts out.
    moves.act('w', (0, P(mix(POISED, {'chest': (0, 0, 34), 'head': (0, 0, -30)}), (-.36, -.42, 1.10), (30, 0, 0), (.50, -.10, 1.10))), (.0833, P(SPIN(-90), (-.60, -.12, 1.14), (84, 0, -90), (.60, -.12, 1.14), 45, -20)), (.1667, P(SPIN(-200, .02), (-.62, -.10, 1.16), (84, 0, -90), (.62, -.10, 1.16), 90, -20)),
              (.2667, P(SPIN(-300), (-.60, -.14, 1.14), (84, 0, -90), (.56, -.16, 1.14), 130, -14)), (.3667, mix(HOLD, {'root': (0, 0, -360), 'key': (0, 160, 0)})), (.8667, mix(HOLD, {'root': (0, 0, -360), 'key': (0, 180, 0)}))),
    # E: down to the shoe buckles, one hand out to the side; nobody hits a man who bows.
    moves.act('e', (0, HOLD), (.1333, P(BOW, (-.62, .02, .92), (30, -50, 0), (.16, -.42, .84), 30, -20)), (.4, P(mix(BOW, {'chest': (3, 0, 0)}), (-.62, .04, .90), (30, -52, 0), (.20, -.44, .80), 60, -16)), (.8667, mix(HOLD, {'key': (0, 90, 0)}))),
    # R: three raps, and it plays.
    moves.act('r', (0, P(mix(POISED, {'at': (0, 0, .02)}), (-.46, -.36, 1.30), (0, 0, 0), (.50, -.16, 1.36))), (.1333, P(mix(moves.CROUCH, {'at': (0, 0, .10)}), (-.46, -.36, .98), (0, 0, 0), (.50, -.14, 1.10), 40)), (.2667, P(SPIN(-150, .05), (-.52, -.10, 1.50), (0, -20, 0), (.52, -.10, 1.50), 180, -20)),
              (.4333, P(SPIN(-330, .03), (-.58, -.08, 1.36), (40, -30, 0), (.58, -.08, 1.40), 360, -20)), (.6333, P(mix(POISED, {'root': (0, 0, -360), 'chest': (-8, 0, 6)}), (-.60, -.14, 1.30), (0, -20, 0), (.58, -.12, 1.36), 450)), (1.4, mix(HOLD, {'root': (0, 0, -360), 'key': (0, 540, 0)}))),
    # Run down: he hangs, and comes up a tooth at a time.
    moves.stunned(P({}, (-.42, -.22, .88), (26, 0, 0), (.38, -.18, .84), queue=-20), sway={'key': 14, 'queue': 14}),
    moves.claim((-.48, -.34, .82), r, tool=(8, -6, 0)),
    # Home: he counts them in.
    moves.recall(P(mix(POISED, {'chest': (0, 0, 10), 'head': (4, 0, 4)}), (-.54, -.26, 1.02), (0, -4, 0), (.34, -.42, 1.40)), sway={'key': 40, 'queue': 5}),
    moves.death(HOLD, P({}, (-.44, -.34, .80), (30, 6, 0), (.40, -.22, .82), 60), P({}, (-.42, -.42, 1.06), (72, 0, 0), (.34, -.40, 1.0), 90)),
]

if __name__ == '__main__':
    rig, body = people.make('Florian', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1417), ('attack', .167), ('attack', .267), ('q', .1), ('w', .1667), ('e', .1333), ('r', .1333), ('r', .2667), ('recall', 0), ('claim', 0), ('death', 1.3)])
