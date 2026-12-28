"""Hob, the Potter (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/hob.py -- <folder for pictures and the game's file> [--film]

He fired the king's dinner service, and nobody dines. What he makes now he wears: tiles over the shoulders, a jug over the
head with the fire looking out of it, and the kiln itself for a belly. The last pot off the wheel hangs from his fist.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import people
from clips import mix
from hc import FRONT
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, SIDE
from reach import Reach

CLAY, CLAY_LIGHT, CLAY_DARK, RAW, RAW_LIGHT, RAW_DARK, GLAZE, SOOT, BRICK, HANDS = '#B06E48', '#CC9470', '#7C4A30', '#7C6656', '#9A8472', '#54443A', '#E2D6BC', '#2C2426', '#94573C', '#A98468'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('plate_L', (.16, .02, 1.42), (.46, .02, 1.26), 'chest'), ('plate_R', (-.16, .02, 1.42), (-.46, .02, 1.26), 'chest')]
KILN = (0, -.375, .985)


def model():
    m = hc.Model(seed=107)
    people.legs(m, RAW, RAW_DARK, calf=CLAY_DARK, thick=1.45)
    people.coat(m, RAW, RAW_LIGHT, RAW_DARK, hem=.50, wide=.36, gap=.42, folds=8, waist=.248)
    people.trunk(m, RAW, RAW_LIGHT, wide=1.62, deep=1.78)
    for side in (1, -1):
        people.arm(m, side, RAW, RAW_LIGHT, HANDS, wide=1.5, bell=.70, fingers=GLAZE)
        tile(m, [(.345, .30), (.360, .20), (.405, .12)], .080, CLAY, side)
    people.cape(m, RAW_DARK, hem=.38, width=.40, flare=.50, folds=7, around=1.36)
    people.mantle(m, RAW_DARK, reach=.43, drop=1.07, segs=20, points=.05)
    jug(m)
    plates(m)
    kiln(m)
    belt(m)
    pot(m)
    return m


def tile(m, line, half, colour, side):
    # A shard strapped to the shin: (x is the leg's) y from the front, z.
    x = .10 * side
    m.loft([((x, -.075 - .010 * (i == 1), z), (half * (1 - .25 * (i == 2)), 0, 0), (0, .016, 0)) for i, (z, _) in enumerate((((.47), 0), ((.32), 0), ((.17), 0)))], 6, colour, 'shin_L' if side > 0 else 'shin_R', caps=(True, True))


def jug(m):
    m.upright([(1.30, .10, .10), (1.42, .10, .10)], 9, SOOT, 'chest')
    m.upright([(1.375, .150, .150), (1.41, .205, .205), (1.50, .252, .250), (1.585, .262, .258), (1.665, .232, .230), (1.735, .160, .160), (1.775, .138, .138), (1.815, .138, .138), (1.875, .190, .190), (1.895, .188, .188), (1.880, .160, .160), (1.81, .112, .112)],
              16, lambda band, a: SIDE if band in (5, 6) else GLAZE if band in (8, 9) else CLAY_DARK if band > 9 else CLAY_LIGHT if band == 2 else CLAY, 'head', caps=(True, False))
    m.upright([(1.825, .118, .118), (1.835, .01, .01)], 12, LIGHT, 'head')  # the fire, seen from above
    # Glaze that ran as it was fired.
    for k in range(9):
        a = FRONT + .35 + k * .70
        long = (.10, .16, .07)[k % 3]
        p = lambda z, r0: (r0 * math.cos(a), r0 * math.sin(a), z)
        m.tube([p(1.745, .158), p(1.690, .222), p(1.665 - long, .262 if long < .12 else .264)], [.030, .028, .016], 5, SIDE, 'head')
    # A crack to look out of, and what looks out.
    m.box((0, -.248, 1.572), (.235, .035, .075), SOOT, 'head')
    for s in (-1, 1):
        m.box((.060 * s, -.266, 1.575), (.062, .018, .030), LIGHT, 'head', turn=(0, 10 * s, 0))
        m.tube([(.118 * s, -.236, 1.575), (.150 * s, -.225, 1.62), (.140 * s, -.222, 1.66), (.170 * s, -.190, 1.69)], [.009, .007, .006, .002], 4, SOOT, 'head')
    # The spout in front, the handle behind.
    m.loft([((0, -.115, 1.845), (.060, 0, 0), (0, .02, .050)), ((0, -.215, 1.900), (.045, 0, 0), (0, .02, .036)), ((0, -.262, 1.918), (.030, 0, 0), (0, .012, .018))], 7, CLAY, 'head', caps=(True, True))
    m.tube([(0, .150, 1.855), (0, .275, 1.850), (0, .345, 1.74), (0, .325, 1.60), (0, .235, 1.52)], [.028, .034, .036, .034, .030], 7, CLAY_DARK, 'head')


def plates(m):
    for s, bone in ((1, 'plate_L'), (-1, 'plate_R')):
        for line, half, colour in (([(.27, 1.335), (.42, 1.300), (.535, 1.200), (.575, 1.085)], (.170, .205, .205, .165), CLAY_DARK), ([(.20, 1.385), (.36, 1.375), (.485, 1.300), (.535, 1.205)], (.155, .200, .200, .155), CLAY),
                                   ([(.13, 1.415), (.27, 1.435), (.395, 1.385), (.455, 1.305)], (.120, .165, .165, .120), CLAY_LIGHT)):
            rings = []
            for i, (x, z) in enumerate(line):
                (x0, z0), (x1, z1) = line[max(0, i - 1)], line[min(len(line) - 1, i + 1)]
                out = hc.Vector((-(z1 - z0), 0, x1 - x0)).normalized() * .026
                rings.append(((x * s, .015, z), (0, half[i], 0), (out.x * s, 0, out.z)))
            m.loft(rings, 8, lambda band, a, c=colour: SIDE if band == 2 and c == CLAY else c, bone, caps=(True, True))
        m.tube([(.30 * s, -.09, 1.425), (.30 * s, -.09, 1.462)], .022, 6, GLAZE, bone)
        m.tube([(.30 * s, .12, 1.425), (.30 * s, .12, 1.462)], .022, 6, GLAZE, bone)


def kiln(m):
    x, y, z = KILN
    disc = lambda dy, r0: ((x, y + dy, z), (r0, 0, 0), (0, 0, r0))
    m.loft([disc(.16, .215), disc(.02, .205), disc(.0, .195), disc(-.02, .165), disc(.02, .148)], 14, lambda band, a: BRICK if round(a * 14 / 6.28) % 2 else CLAY_DARK, 'spine')
    m.loft([disc(.004, .152), disc(.002, .008)], 14, LIGHT, 'spine')
    for k in range(-2, 3):
        long = math.sqrt(.150 ** 2 - (.056 * k) ** 2)
        m.tube([(.056 * k, y - .022, z - long), (.056 * k, y - .022, z + long)], .010, 4, IRON, 'spine')
    m.tube([(-.150, y - .026, z), (.150, y - .026, z)], .011, 4, IRON, 'spine')
    m.box((.205, y + .02, z), (.05, .04, .06), IRON, 'spine')
    # Tiles over the chest, hung like a coat.
    for i in range(3):
        m.loft([((.112 * (i - 1), -.250, 1.315), (.052, 0, 0), (0, .014, .006)), ((.120 * (i - 1), -.305, 1.240), (.062, 0, 0), (0, .014, 0)), ((.120 * (i - 1), -.325, 1.185), (.040, 0, 0), (0, .012, 0))], 6, CLAY_LIGHT if i % 2 else CLAY, 'chest', caps=(True, True))


def belt(m):
    m.upright([(.795, .262, .245), (.805, .280, .262), (.850, .276, .258), (.86, .255, .24)], 14, LEATHER_DARK, 'hips')
    # His tools: a rib, a wire, a sponge.
    m.box((.245, -.150, .75), (.075, .018, .13), LEATHER, 'hips', turn=(0, 0, 32))
    m.tube([(.235, -.170, .76), (.240, -.180, .90)], .011, 5, GLAZE, 'hips')
    m.tube([(-.215, -.185, .79), (-.225, -.200, .70)], [.040, .034], 7, '#C9A35C', 'hips')
    m.ring((-.120, -.245, .765), .040, .006, IRON, 'hips', axis=(0, 1, 0), segs=8)
    for s in (-1, 1):  # two flaps of hide before the knees
        m.loft([((.105 * s, -.225, .80), (.085, 0, 0), (0, .012, 0)), ((.120 * s, -.290, .62), (.100, 0, 0), (0, .012, 0)), ((.125 * s, -.330, .46), (.080, 0, 0), (0, .012, 0))], 5, LEATHER, 'skirt_F', caps=(True, True))


def pot(m):
    # Held by the neck: its foot is up as it is modelled, and down as he carries it.
    p = lambda z, r0: (z, r0, r0, X, Y)
    m.upright([p(.690, .062), p(.670, .100), p(.655, .098), p(.700, .056), p(.880, .052), p(.940, .085), p(1.040, .168), p(1.160, .202), p(1.290, .180), p(1.400, .115), p(1.440, .100), p(1.465, .104), p(1.470, .088)],
              14, lambda band, a: GLAZE if band in (1, 6) else SIDE if band == 7 else CLAY_DARK if band > 9 else CLAY_LIGHT if band == 5 else CLAY, 'tool', caps=(False, True))
    for s in (-1, 1):
        m.tube([(X + .050 * s, Y, .72), (X + .130 * s, Y, .78), (X + .150 * s, Y, .92), (X + .110 * s, Y, 1.01)], [.016, .020, .020, .018], 6, CLAY_DARK, 'tool')


r = Reach(EXTRA)
BROAD = {'thigh_L': (-6, -8, 0), 'shin_L': (10, 4, 0), 'thigh_R': (-4, 8, 0), 'shin_R': (8, -4, 0), 'at': (0, 0, -.015)}
SHED = lambda by: {'plate_L': (0, -by, 0), 'plate_R': (0, by, 0)}
P = lambda body, right, tool, left, shed=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), SHED(shed))
HOLD = P(mix(BROAD, {'chest': (3, 0, 4), 'head': (-2, 0, -4)}), (-.52, -.22, .92), (176, 6, 0), (.46, -.22, .90))
CARRY = P({'spine': (6, 0, 0), 'chest': (6, 0, 0)}, (-.50, -.20, .96), (150, 0, 0), (.44, -.14, .92))
UP = P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, -22), 'head': (4, 0, 18)}), (-.42, -.08, 1.62), (-46, 0, 0), (.36, -.40, 1.14), 6)
DOWN = P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (18, 0, 18), 'head': (-18, 0, -12)}), (-.18, -.62, 1.02), (104, 0, 0), (.50, -.10, 1.0))
TURN = lambda turned, out=.0: mix(P(mix(BROAD, {'spine': (2, 0, 0), 'chest': (0, 0, 0), 'head': (-4, 0, 0), 'cape': (28, 0, 0), 'at': (0, 0, .02)}), (-.62, -.22 - out, 1.14), (84, 60, 0), (.62, -.16, 1.18), 16), {'root': (0, 0, turned)})

ALL = [
    moves.idle(HOLD, sway={'tool': 5}, glance=10, seconds=3.0),
    moves.run(CARRY, sway={'tool': 8}, seconds=.6667, lean=.5, reach=.85, bob=.045),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: a pot that did not turn out well.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-8, 0, -38), 'head': (4, 0, 32)}), (-.56, .14, 1.58), (-70, 0, 0), (.24, -.52, 1.28), 6)),
              (.2, P(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (14, 0, 30), 'head': (-18, 0, -24)}), (-.10, -.66, 1.22), (96, 0, 0), (.52, .06, 1.04))), (.4, P(mix(moves.STEP, {'spine': (20, 0, 0), 'chest': (16, 0, 32), 'head': (-20, 0, -26)}), (-.06, -.62, 1.06), (120, 0, 0), (.52, .06, 1.04))), (.8667, HOLD)),
    # W: he bends over the fire in his belly; what comes out of it he puts on.
    moves.act('w', (0, P(mix(BROAD, {'spine': (14, 0, 0), 'chest': (14, 0, 0), 'head': (14, 0, 0)}), (-.48, -.26, .92), (172, 0, 0), (.14, -.50, .98))),
              (.14, P(mix(BROAD, {'spine': (2, 0, 0), 'chest': (0, 0, -8), 'head': (0, 0, 16)}), (-.50, -.24, .96), (172, 0, 0), (.40, -.34, 1.42), 22)), (.28, P(mix(BROAD, {'spine': (0, 0, 0), 'chest': (0, 0, -4), 'head': (-4, 0, 8)}), (-.50, -.24, .94), (172, 0, 0), (.46, -.22, 1.36), -8)), (.8, HOLD)),
    # E: he is the wheel, and whoever is on it flies off.
    moves.act('e', (0, HOLD), (.1, TURN(-70)), (.1667, TURN(30, .04)), (.2667, TURN(170, .06)), (.3667, TURN(290, .04)), (.5, TURN(360)), (.9, mix(HOLD, {'root': (0, 0, 360)}))),
    # R: everything he wears goes at once.
    moves.act('r', (0, HOLD), (.2, P(mix(moves.CROUCH, {'spine': (18, 0, 0), 'chest': (18, 0, 0), 'head': (4, 0, 0), 'at': (0, 0, .05)}), (-.34, -.42, 1.06), (150, 0, 0), (.28, -.44, 1.08), -14)),
              (.3667, P(mix(BROAD, {'spine': (-10, 0, 0), 'chest': (-16, 0, 0), 'head': (-12, 0, 0), 'cape': (30, 0, 0), 'at': (0, 0, .05)}), (-.66, -.10, 1.46), (40, -60, 0), (.66, -.10, 1.46), 58)),
              (.6, P(mix(BROAD, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-8, 0, 0), 'cape': (14, 0, 0)}), (-.64, -.12, 1.36), (60, -60, 0), (.64, -.12, 1.36), 44)), (1.0, P(BROAD, (-.54, -.22, 1.0), (150, 0, 0), (.50, -.22, .98), 8)), (1.4, HOLD)),
    moves.stunned(P({}, (-.48, -.20, .84), (176, 0, 0), (.42, -.16, .84)), sway={'tool': 12}),
    moves.claim((-.50, -.34, .88), r, tool=(178, 0, 0)),
    # Home: both hands about the pot, to see whether it rings.
    moves.recall(P({'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (12, 0, 0)}, (-.12, -.48, 1.40), (180, 0, 0), ('tool', (X + .19, Y, 1.14)))),
    moves.death(HOLD, P({}, (-.46, -.26, .84), (140, 0, 0), (.40, -.22, .84)), P({}, (-.44, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), 20)),
]

if __name__ == '__main__':
    rig, body = people.make('Hob', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .14), ('e', .267), ('r', .367), ('recall', 0), ('claim', 0), ('death', 1.3)])
