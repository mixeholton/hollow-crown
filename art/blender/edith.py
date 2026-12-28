"""Edith, the Draper (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/edith.py -- <folder for pictures and the game's file> [--film]

She hung the palace in black when the queen died and had cloth left over. Tall, in three skirts one over the other, a whole
bolt across her back with its end trailing; in her hand a pin as long as a sword, and a flame's light in the eye of it.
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

PLUM, PLUM_LIGHT, PLUM_DARK, CREAM, CREAM_DARK, DUSK, DUSK_LIGHT, STEEL, BONE, HAIR, HAIR_LIGHT, ROSE = '#6B4C68', '#8C6A88', '#45304A', '#DACBB2', '#AB9A80', '#40364C', '#5C5068', '#CDD2D8', '#E6DCC4', '#5A4436', '#7A6050', '#A85868'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('bolt', (0, .22, 1.22), (0, .22, 1.50), 'chest'), ('trail', (-.06, .36, 1.12), (-.08, .46, .62), 'bolt')]


def model():
    m = hc.Model(seed=103)
    people.legs(m, DUSK, LEATHER_DARK, thick=.9)
    # Three skirts, each shorter than the one under it.
    people.coat(m, PLUM_DARK, DUSK_LIGHT, DUSK, hem=.07, wide=.385, gap=0, folds=12, waist=.150)
    people.coat(m, CREAM, CREAM_DARK, CREAM_DARK, hem=.36, wide=.345, gap=.30, folds=9, waist=.158, torn=lambda a: .05 * math.sin(4 * a))
    people.coat(m, PLUM, PLUM_LIGHT, PLUM_DARK, hem=.58, wide=.300, gap=.62, folds=8, waist=.166, torn=lambda a: .16 * max(0, -math.sin(a)) ** 2)
    people.trunk(m, PLUM, PLUM_LIGHT, front=CREAM, wide=.90, deep=.98)
    for i in range(4):
        m.tube([(-.036, -.128, 1.03 + .05 * i), (.036, -.128, 1.05 + .05 * i)], .005, 4, PLUM_DARK, 'spine' if i < 2 else 'chest')
    for side in (1, -1):
        people.arm(m, side, PLUM, CREAM, SKIN, wide=1.0, bell=1.30)
    people.mantle(m, PLUM_DARK, reach=.335, drop=1.12, segs=22, points=.045)
    people.face(m, skin='#DDBCA4', nose=1.0, wide=.93)
    head(m)
    people.belt(m, PLUM_DARK, None)
    trade(m)
    bolt(m)
    pin(m)
    return m


def head(m):
    m.upright([(1.735, .06, .07, 0, .02), (1.715, .125, .135, 0, .004), (1.64, .160, .160, 0, .010), (1.55, .160, .155, 0, .022), (1.47, .115, .105, 0, .045), (1.60, .13, .13)], 14, lambda band, a: HAIR_LIGHT if round(a * 14 / 6.28) % 3 == 0 else HAIR, 'head', arc=(FRONT + .95, FRONT + 2 * math.pi - .95))
    m.upright([(1.640, .150, .158), (1.700, .130, .138), (1.745, .07, .08, 0, .01), (1.755, .01, .01, 0, .01)], 14, HAIR, 'head', arc=(FRONT - 1.0, FRONT + 1.0))
    # Put up high, a band of her side's colour round it, three pins through.
    m.upright([(1.715, .080, .080, 0, .045), (1.745, .088, .088, 0, .050), (1.775, .080, .080, 0, .055)], 11, SIDE, 'head')
    m.upright([(1.770, .078, .078, 0, .055), (1.820, .118, .112, 0, .062), (1.880, .112, .106, 0, .066), (1.930, .060, .058, 0, .066), (1.938, .01, .01, 0, .066)], 11, lambda band, a: HAIR_LIGHT if round(a * 11 / 6.28) % 3 == 0 else HAIR, 'head')
    for x0, z0, x1, z1, knob in ((-.20, 1.79, .185, 1.905, ROSE), (.20, 1.78, -.185, 1.895, BONE), (-.02, 2.02, .02, 1.80, CREAM)):
        m.tube([(x0, .03, z0), (x1, .09, z1)], .007, 4, STEEL, 'head')
        m.upright([(z0 - .020, .004, .004, x0, .03), (z0, .020, .020, x0, .03), (z0 + .020, .004, .004, x0, .03)], 6, knob, 'head', caps=(True, True))
    for s in (-1, 1):
        m.box((.050 * s, -.146, 1.616), (.050, .020, .010), HAIR, 'head', turn=(0, 7 * s, 0))
    # A high collar, and the tape round her neck with its marks.
    m.upright([(1.345, .098, .102, 0, -.002), (1.43, .098, .108, 0, -.008), (1.47, .118, .128, 0, -.012), (1.462, .10, .11, 0, -.012)], 12, lambda band, a: PLUM_DARK if band else PLUM, 'chest', arc=(FRONT + .45, FRONT + 2 * math.pi - .45))
    for s, foot in ((-1, .98), (1, 1.06)):
        line = [((.105 * s, .02, 1.405), 0), ((.110 * s, -.130, 1.345), 0), ((.095 * s, -.245, 1.24), 0), ((.085 * s, -.275, 1.13), 0), ((.080 * s, -.262, foot), 0)]
        m.loft([(p, (.020, 0, 0), (0, .006, .004)) for p, _ in line], 4, CREAM, ['chest', 'chest', 'chest', 'chest', 'spine'], caps=(True, True))
        for i in range(3):
            m.box(((.088 + .003 * (2 - i)) * s, -.280 + .004 * abs(i - 1), 1.10 + .05 * i), (.030, .008, .008), ROSE, 'chest')


def trade(m):
    # Shears at her hip, a cushion on her wrist, thread.
    for s in (-1, 1):
        m.ring((.205 + .022 * s, -.115, .900), .026, .008, IRON, 'hips', axis=(.5, -1, 0), segs=8)
        m.loft([((.205 + .012 * s, -.118, .875), (.012, 0, 0), (0, .005, 0)), ((.205 - .004 * s, -.150, .800), (.016, 0, 0), (0, .005, 0)), ((.205 - .010 * s, -.185, .690), (.002, 0, 0), (0, .003, 0))], 4, STEEL, 'hips', caps=(True, True))
    m.loft([((.375, -.125, .925), (.050, .02, 0), (0, .04, .03)), ((.400, -.100, .955), (.052, .02, 0), (0, .04, .03)), ((.420, -.080, .975), (.020, .01, 0), (0, .016, .01))], 9, ROSE, 'forearm_L', caps=(True, True))
    for dx, dy in ((0, 0), (.022, -.018), (-.018, .016)):
        m.tube([(.405 + dx, -.095 + dy, .955), (.440 + dx * 1.6, -.060 + dy * 1.6, 1.010)], .004, 3, STEEL, 'forearm_L')
    for x, z, colour in ((-.150, .90, SIDE), (-.185, .86, ROSE), (-.120, .85, CREAM)):
        m.tube([(x - .024, -.135, z), (x + .024, -.150, z)], .024, 7, colour, 'hips')
        for k in (-1, 1):
            m.tube([(x + .026 * k, -.142 - .008 * k, z), (x + .034 * k, -.142 - .010 * k, z)], .031, 7, WOOD, 'hips')


def bolt(m):
    # A roll as long as she is wide, lying up to her left shoulder.
    a, b = hc.Vector((-.46, .335, 1.10)), hc.Vector((.44, .335, 1.42))
    at = lambda k: a + (b - a) * k
    m.tube([at(-.10), at(1.10)], .036, 7, WOOD, 'bolt')
    m.tube([at(0), at(.02), at(.98), at(1)], [.110, .128, .128, .110], 13, SIDE, 'bolt')
    for k in (0, 1):
        s = -1 if k == 0 else 1
        n = (b - a).normalized() * s
        for r0, colour, off in ((.108, CREAM, .002), (.082, SIDE, .005), (.056, CREAM, .008)):
            m.tube([at(k) + n * (off - .003), at(k) + n * off], [r0, r0], 13, colour, 'bolt')
    for k in (.30, .70):
        m.tube([at(k - .018), at(k + .018)], .134, 13, CREAM_DARK, 'bolt')
        m.tube([at(k) + hc.Vector((0, -.11, .04)), hc.Vector((.13 if k > .5 else -.13, .07, 1.40 if k > .5 else 1.33)), hc.Vector((.13 if k > .5 else -.13, -.10, 1.36)), hc.Vector((.12 if k > .5 else -.12, -.19, 1.22))], .016, 4, LEATHER, ['bolt', 'chest', 'chest', 'chest'])
    # The end of it, down to the ground and after her.
    line = [(1.22, .455, .30), (1.05, .480, .31), (.80, .500, .32), (.52, .535, .34), (.28, .590, .36), (.13, .665, .37)]
    cloth = lambda p: {'bolt': max(0, min(1, (p.z - 1.02) / .18)), 'trail': max(0, min(1, (1.20 - p.z) / .18))}
    fold = lambda i, x: .018 * math.sin(9 * x + .6 * i) * min(1, i / 2)
    n = 8
    rows = []
    for off in (0, .014):
        ids = []
        for i, (z, y, w) in enumerate(line):
            ids.append([m._vert((-.06 + w * (2 * k / n - 1), y + off + fold(i, 2 * k / n - 1), z + .14 * (2 * k / n - 1) * (1 - i / 5)), cloth) for k in range(n + 1)])
        rows.append(ids)
    inner, outer = rows
    last = len(line) - 1
    for i in range(last):
        for k in range(n):
            colour = CREAM if i == last - 1 else SIDE
            m._face([outer[i][k], outer[i + 1][k], outer[i + 1][k + 1], outer[i][k + 1]], colour)
            m._face([inner[i][k], inner[i][k + 1], inner[i + 1][k + 1], inner[i + 1][k]], colour)
        for k in (0, n):
            m._face([inner[i][k], inner[i + 1][k], outer[i + 1][k], outer[i][k]], CREAM)
    for k in range(n):
        m._face([inner[last][k], inner[last][k + 1], outer[last][k + 1], outer[last][k]], CREAM)
        m._face([inner[0][k], inner[0][k + 1], outer[0][k + 1], outer[0][k]], SIDE)


def pin(m):
    m.upright([(.560, .006, .006, X, Y), (.585, .044, .044, X, Y), (.625, .056, .056, X, Y), (.665, .042, .042, X, Y), (.690, .018, .018, X, Y)], 9, BONE, 'tool', caps=(True, True))
    m.loft([((X, Y, .68), (.018, 0, 0), (0, .018, 0)), ((X, Y, .90), (.019, 0, 0), (0, .019, 0)), ((X, Y, 1.45), (.015, 0, 0), (0, .015, 0)), ((X, Y, 1.78), (.001, 0, 0), (0, .001, 0))], 6, STEEL, 'tool', caps=(True, True))
    m.tube([(X, Y, .755), (X, Y, .845)], .024, 6, SIDE, 'tool')
    # An eye like a needle's, a light in it, and what is threaded there.
    m.loft([((X, Y, .93), (.012, 0, 0), (0, .012, 0)), ((X, Y, .965), (.036, 0, 0), (0, .013, 0)), ((X, Y, 1.04), (.036, 0, 0), (0, .013, 0)), ((X, Y, 1.08), (.012, 0, 0), (0, .012, 0))], 6, STEEL, 'tool', caps=(True, True))
    m.box((X, Y, 1.003), (.030, .034, .062), LIGHT, 'tool')
    for dx, foot in ((.030, .72), (.052, .80)):
        m.loft([((X + .02, Y + .016, 1.01), (.004, 0, 0), (0, .014, 0)), ((X + dx + .03, Y + .05, .93), (.004, 0, 0), (0, .022, 0)), ((X + dx + .035, Y + .075, foot), (.004, 0, 0), (0, .028, 0))], 4, SIDE, 'tool', caps=(True, True))


r = Reach(EXTRA)
TALL = {'thigh_L': (-4, -2, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 2, 0), 'shin_R': (2, 0, 0), 'spine': (-1, 0, 0), 'chest': (-2, 0, 0)}
D = lambda body, right, tool, left, trail=(0, 0, 0), **more: mix(r(body, right=right, tool=tool, left=left, **more), {'trail': trail})
HOLD = D(mix(TALL, {'chest': (0, 0, 6), 'head': (2, 0, -6)}), (-.38, -.36, 1.02), (52, 14, 0), (.32, -.26, 1.04))
CARRY = D({'spine': (4, 0, 0), 'chest': (4, 0, 0)}, (-.42, -.14, .96), (112, 0, 0), (.38, -.20, .94), (22, 0, 0))
BACKED = D(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-4, 0, -30), 'head': (2, 0, 26)}), (-.44, .10, 1.50), (82, 0, 0), (.24, -.52, 1.34))
THROWN = D(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (10, 0, 26), 'head': (-12, 0, -20)}), (-.12, -.64, 1.30), (88, 0, 0), (.46, .06, 1.06), (16, 0, 0))
FAR_BACK = D(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-8, 0, -40), 'head': (4, 0, 36), 'at': (0, .03, 0)}), (-.46, .22, 1.56), (84, 0, 0), (.16, -.60, 1.44))
FULL = D(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (14, 0, 34), 'head': (-20, 0, -28), 'at': (0, -.08, -.04)}), (-.04, -.68, 1.18), (92, 0, 0), (.48, .16, 1.10), (30, 0, 0))
SWEEP = lambda left, chest, trail: D(mix(moves.STEP, {'spine': (2, 0, 0), 'chest': (-2, 0, chest), 'head': (-4, 0, -chest * .7)}), (-.50, -.10, .96), (60, -10, 0), left, trail)

ALL = [
    moves.idle(HOLD, sway={'trail': 3}, glance=10, seconds=3.2),
    moves.run(CARRY, sway={'trail': 7}, seconds=.6, reach=.9, bob=.03, lean=.5),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, THROWN), (.42, mix(THROWN, {'chest': (2, 0, 2)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: the long one, from behind the ear.
    moves.act('q', (0, HOLD), (.1, FAR_BACK), (.2, FULL), (.38, mix(FULL, {'chest': (2, 0, 4)})), (.8667, HOLD)),
    # W: out with it across the room, as one lays a cloth.
    moves.act('w', (0, SWEEP((-.10, -.60, 1.10), -34, (20, 0, 0))), (.12, SWEEP((.26, -.58, 1.56), 4, (44, 18, 0))), (.26, SWEEP((.60, -.18, 1.50), 26, (58, 26, 0))), (.45, SWEEP((.58, -.10, 1.20), 22, (24, 10, 0))), (.8667, HOLD)),
    # E: a cushion, plumped and thrown.
    moves.act('e', (0, D(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, -20), 'head': (-10, 0, 16)}), (-.46, -.16, .98), (60, 0, 0), (.16, -.62, 1.10), (10, 0, 0))), (.12, D(mix(moves.STEP, {'spine': (2, 0, 0), 'chest': (0, 0, -26), 'head': (-8, 0, 20)}), (-.48, -.10, 1.0), (60, 0, 0), (.10, -.62, 1.46), (18, 0, 0))),
              (.3, D(mix(moves.STEP, {'spine': (2, 0, 0), 'chest': (0, 0, -24), 'head': (-8, 0, 18)}), (-.48, -.10, 1.0), (60, 0, 0), (.12, -.60, 1.50), (8, 0, 0))), (.8, HOLD)),
    # R: all of it, up under the ceiling; and let fall.
    moves.act('r', (0, HOLD), (.167, D(mix(moves.CROUCH, {'spine': (16, 0, 0), 'chest': (14, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .05)}), (-.40, -.44, .82), (90, 0, 0), (.40, -.44, .80), (-4, 0, 0))),
              (.3, D(mix(TALL, {'spine': (-6, 0, 0), 'chest': (-12, 0, 0), 'head': (-16, 0, 0), 'at': (0, 0, .05)}), (-.42, -.18, 1.78), (10, -16, 0), (.42, -.18, 1.78), (86, 0, 0))),
              (.55, D(mix(TALL, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .03)}), (-.60, -.12, 1.50), (10, -40, 0), (.60, -.12, 1.50), (52, 0, 0))),
              (.9, D(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (4, 0, 0)}), (-.52, -.34, .96), (70, -10, 0), (.52, -.34, .94), (4, 0, 0))), (1.4, HOLD)),
    moves.stunned(D({}, (-.38, -.20, .84), (130, 0, 0), (.36, -.16, .84)), sway={'trail': 6}),
    moves.claim((-.40, -.34, .66), r, tool=(74, 0, 0)),
    # Home: she threads it.
    moves.recall(D({'chest': (2, 0, 0), 'head': (12, 0, 0)}, (-.16, -.44, 1.20), (30, 40, 0), (.10, -.46, 1.40)), sway={'trail': 3}),
    moves.death(HOLD, D({}, (-.40, -.24, .84), (120, 0, 0), (.36, -.20, .84)), D({}, (-.38, -.42, 1.10), (74, 0, 0), (.30, -.38, 1.0), (10, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Edith', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .26), ('e', .12), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
