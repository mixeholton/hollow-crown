"""Fulk, the Falconer (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/fulk.py -- <folder for pictures and the game's file> [--film]

The mews are empty but for one. He wears what the others left behind, and from the glove he holds out for the last of them
hangs the lure: two wings on a cord, and nothing between them.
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

COAT, COAT_LIGHT, COAT_DARK, FEATHER, FEATHER_LIGHT, FEATHER_DARK, GLOVE, GLOVE_LIGHT, BREECH, HORN, CORD, STEEL = '#626B4C', '#828C66', '#3E4532', '#A07C50', '#D2B88C', '#624830', '#8A5C3A', '#B07C50', '#4E463A', '#3C332A', '#E0D2AC', '#C2C8CC'
X, Y = people.GRIP
FIST = (.400, -.172, .742)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('lure', FIST, (FIST[0], FIST[1], FIST[2] - .30), 'hand_L')]


def model():
    m = hc.Model(seed=151)
    people.legs(m, BREECH, LEATHER_DARK, calf=LEATHER, thick=.98)
    people.coat(m, COAT, SIDE, COAT_DARK, hem=.52, wide=.265, gap=.42, folds=8, waist=.160)
    people.trunk(m, COAT, COAT_LIGHT, front=FEATHER_LIGHT, wide=1.0)
    people.arm(m, -1, COAT, COAT_LIGHT, LEATHER, wide=1.05, bell=.85, fingers=SKIN, top=.85)
    people.arm(m, 1, COAT, GLOVE, GLOVE, wide=1.05, bell=.85, fingers=GLOVE_LIGHT, top=.85)
    people.cape(m, FEATHER_DARK, hem=.42, width=.42, flare=.42, folds=9, rise=lambda a: .05 * math.cos(9 * a))
    people.mantle(m, COAT_DARK, reach=.325, drop=1.130, segs=20, points=.06)
    feathers(m)
    head(m)
    glove(m)
    lure(m)
    belt(m)
    crossbow(m)
    return m


def feather(m, at, down, wide, long, colour, bone, out=.05, side=0.0):
    x, y, z = at
    p = lambda t, w, lift: ((x + side * t, y + down * t + lift, z - long * t), (w, 0, 0), (0, .008, .003))
    m.loft([p(0, wide * .55, 0), p(.45, wide, .012), p(.8, wide * .72, .012), p(1.0, wide * .10, 0)], 4, colour, bone, caps=(True, True))


def feathers(m):
    # Three rows down the cape, as on a folded wing; every other one dyed.
    for row, (z, y, half, drop, bone) in enumerate(((1.265, .175, .155, .10, {'chest': .7, 'cape': .3}), (1.07, .275, .205, .13, {'chest': .2, 'cape': .8}), (.86, .345, .265, .13, 'cape'))):
        count = 5 + row
        for i in range(count):
            u = (i - (count - 1) / 2) / ((count - 1) / 2)
            colour = (FEATHER, SIDE, FEATHER_LIGHT, SIDE)[(i + row) % 4]
            feather(m, (half * u, y - .085 * u * u + .022, z), drop, .050 + .006 * row, .33, colour, bone, side=.055 * u)


def head(m):
    people.face(m, nose=1.0, mouth='#7C4A40', wide=.96)
    # The hood they put over a hawk's eyes, big enough for him, with a beak of horn and a plume.
    m.upright([(1.385, .125, .125, 0, .010), (1.46, .168, .172, 0, .015), (1.58, .186, .196, 0, .012), (1.69, .170, .182, 0, .012), (1.78, .112, .124, 0, .022), (1.815, .050, .060, 0, .032), (1.822, .01, .01, 0, .035)], 12,
              lambda band, a: SIDE if band == 1 else FEATHER if round(a * 12 / 6.2832) % 2 else FEATHER_DARK, 'head', arc=(FRONT + .72, FRONT + 2 * math.pi - .72))
    m.upright([(1.655, .176, .200, 0, .012), (1.70, .166, .186, 0, .012), (1.785, .110, .124, 0, .022), (1.818, .048, .06, 0, .032), (1.824, .01, .01, 0, .035)], 12, lambda band, a: FEATHER_LIGHT if band == 0 else FEATHER, 'head')
    m.loft([((0, -.150, 1.705), (.075, 0, 0), (0, .020, .045)), ((0, -.225, 1.690), (.052, 0, 0), (0, .016, .034)), ((0, -.290, 1.668), (.028, 0, 0), (0, .016, .016)), ((0, -.318, 1.622), (.005, 0, 0), (0, .005, .002))], 7, HORN, 'head', caps=(True, True))
    for s in (-1, 1):
        m.tube([(.125 * s, -.128, 1.715), (.140 * s, -.140, 1.715)], [.036, .030], 7, HORN, 'head')
        m.tube([(.135 * s, -.137, 1.715), (.146 * s, -.146, 1.715)], [.022, .018], 6, LIGHT, 'head')
    for k, (lean, long) in enumerate(((-.07, .17), (.0, .23), (.07, .17))):
        feather(m, (.2 * lean, .040, 1.800), .0, .028, .02, FEATHER_DARK, 'head')
        m.loft([((.2 * lean, .035, 1.805), (.012, 0, 0), (0, .007, 0)), ((lean * .7, .085, 1.805 + long * .55), (.034, 0, 0), (0, .007, 0)), ((lean, .165, 1.805 + long), (.004, 0, 0), (0, .004, 0))], 4, SIDE if k == 1 else FEATHER_LIGHT, 'head', caps=(True, True))
    for s in (-1, 1):  # the braces that draw it tight
        m.tube([(.05 * s, .195, 1.47), (.075 * s, .235, 1.40), (.065 * s, .240, 1.33)], [.008, .008, .012], 4, LEATHER, 'head')


def glove(m):
    m.tube([(.312, .015, 1.045), (.332, -.022, .985), (.358, -.072, .905), (.384, -.120, .838)], [.108, .094, .076, .062], 9, lambda band, a: GLOVE_LIGHT if band == 0 else GLOVE, 'forearm_L')
    m.tube([(.306, .020, 1.058), (.315, .010, 1.036)], [.114, .112], 9, SIDE, 'forearm_L')
    m.box((.402, -.150, .792), (.098, .112, .112), GLOVE, 'hand_L', turn=(-22, -8, 0), taper=.9)


def lure(m):
    x, y, z = FIST
    m.tube([(x, y, z + .02), (x, y, z - .30)], .008, 4, CORD, 'lure')
    m.tube([(x, y, z - .28), (x, y, z - .315), (x, y, z - .40), (x, y, z - .43)], [.012, .034, .030, .010], 6, LEATHER, 'lure')
    m.ring((x, y, z - .325), .036, .010, LIGHT, 'lure', segs=8)  # a ring that catches a hawk's eye
    for s in (-1, 1):
        for k in range(4):
            a = math.radians(24 + 24 * k)
            long = .27 - .03 * k
            way = hc.Vector((s * math.cos(a), 0, -math.sin(a)))
            across = hc.Vector((s * math.sin(a), 0, math.cos(a))) * .030
            at = hc.Vector((x + .018 * s, y + .010 * k - .015, z - .33))
            m.loft([(at, across * .5, (0, .007, 0)), (at + way * long * .6, across * 1.15, (0, .007, 0)), (at + way * long, across * .15, (0, .005, 0))], 4, (SIDE, FEATHER_LIGHT, FEATHER, FEATHER_DARK)[k], 'lure', caps=(True, True))


def belt(m):
    people.belt(m, LEATHER_DARK, PEWTER, z=.935)
    m.box((-.175, .030, .845), (.060, .120, .150), LEATHER, 'hips', turn=(0, 6, 0))
    m.box((-.180, .030, .915), (.074, .134, .030), LEATHER_DARK, 'hips', turn=(0, 6, 0))
    for k in range(4):  # bolts
        m.tube([(-.190, -.010 + .028 * k, .90), (-.200, -.014 + .028 * k, 1.015)], .008, 4, WOOD, 'hips')
        m.box((-.201, -.014 + .028 * k, 1.005), (.020, .010, .050), SIDE if k % 2 else FEATHER_LIGHT, 'hips')
    # Two bells, for a bird that has none now.
    for s in (-1, 1):
        m.upright([(.80, .006, .006, .150 + .024 * s, -.120), (.815, .022, .022, .150 + .024 * s, -.120), (.835, .020, .020, .150 + .024 * s, -.120), (.850, .005, .005, .150 + .024 * s, -.120)], 7, PEWTER, 'hips', caps=(True, True))
        m.tube([(.150 + .024 * s, -.120, .85), (.145, -.110, .93)], .005, 3, CORD, 'hips')


def crossbow(m):
    # Modelled standing on its butt; its groove is at +Y, which is up when it lies level.
    m.loft([((X, Y - .030, .47), (.022, 0, 0), (0, .058, 0)), ((X, Y - .024, .60), (.024, 0, 0), (0, .046, 0)), ((X, Y, .74), (.026, 0, 0), (0, .028, 0)), ((X, Y + .004, .92), (.030, 0, 0), (0, .034, 0)), ((X, Y + .004, 1.30), (.026, 0, 0), (0, .028, 0)), ((X, Y + .004, 1.33), (.018, 0, 0), (0, .020, 0))], 6,
           lambda band, a: HORN if band == 4 else WOOD, 'tool', caps=(True, True))
    for s in (-1, 1):
        m.tube([(X, Y + .010, 1.250), (X + .125 * s, Y + .010, 1.262), (X + .250 * s, Y + .010, 1.215), (X + .345 * s, Y + .010, 1.115), (X + .368 * s, Y + .010, 1.095)], [.034, .029, .023, .015, .012], 5, lambda band, a: SIDE if band == 1 else STEEL if band < 3 else HORN, 'tool')
        m.tube([(X + .355 * s, Y + .012, 1.105), (X, Y + .038, .935)], .007, 4, CORD, 'tool')
    m.box((X, Y + .038, .925), (.034, .034, .040), IRON, 'tool')
    m.tube([(X, Y - .030, .88), (X, Y - .070, .82), (X, Y - .072, .72)], [.009, .010, .008], 4, IRON, 'tool')
    m.ring((X, Y + .004, 1.375), .050, .010, IRON, 'tool', axis=(0, 1, 0), segs=8)
    m.tube([(X, Y + .044, .95), (X, Y + .044, 1.36)], .010, 5, FEATHER_LIGHT, 'tool')
    m.tube([(X, Y + .044, 1.355), (X, Y + .044, 1.375), (X, Y + .044, 1.435)], [.010, .020, .001], 4, STEEL, 'tool')
    for s in (-1, 1):
        m.box((X + .014 * s, Y + .052, .99), (.022, .008, .075), SIDE, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, lure=(0, 0, 0), **more: r(body, right=right, tool=tool, left=left, lure=lure, **more)
STAND = {'thigh_L': (-8, -4, 0), 'shin_L': (12, 2, 0), 'thigh_R': (2, 5, 0), 'shin_R': (6, -2, 0), 'at': (0, 0, -.012)}
STOCK = ('tool', (X + .01, Y - .030, 1.09))
HOLD = P(mix(STAND, {'spine': (2, 0, 0), 'chest': (0, 0, -6), 'head': (0, 0, 6)}), (-.50, -.32, 1.00), (62, 0, 16), (.42, -.42, 1.26))
CARRY = P({'spine': (6, 0, 0), 'chest': (2, 0, 0)}, (-.42, -.22, 1.02), (60, -14, 0), (.42, -.34, 1.16), lure=(34, 0, 0))
AIM = lambda up, back=0, body=(), more=0: P(mix(STAND, {'spine': (4, 0, 0), 'chest': (2, 0, -24), 'head': (2, 8, 22)}, dict(body)), (-.20 - .02 * back, -.42 + .07 * back, 1.36), (90 - up, 0, 0), STOCK, lure=(-8 + more, 0, 0))
WHIRL = lambda turned, lift: P(mix(STAND, {'spine': (0, 0, 0), 'chest': (-4, 0, 14), 'head': (-4, 0, -12)}), (-.44, -.18, .96), (46, -24, 0), (.34, -.24, 1.62 + lift), lure=(0, 78, turned))

ALL = [
    moves.idle(HOLD, glance=16, seconds=2.6, sway={'lure': 9}),
    moves.run(CARRY, seconds=.5667, lean=.9, reach=1.05, free_left=False, sway={'lure': 16}),
    # The bolt is off at the blow; the bow kicks.
    moves.act('attack', (0, HOLD), (.167, AIM(0)), (.2333, AIM(0)), (.267, AIM(7, 1)), (.42, AIM(2, .3)), (.75, HOLD), (1.0667, HOLD)),
    # Q: off the fist.
    moves.act('q', (0, HOLD), (.0667, P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, 34), 'head': (0, 0, -28)}), (-.46, -.12, .98), (50, -20, 0), (.44, .02, 1.40), lure=(-40, 0, 0))),
              (.1667, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (6, 0, -30), 'head': (-12, 0, 24)}), (-.46, -.02, .96), (50, -20, 0), (.16, -.64, 1.56), lure=(70, 0, 0))), (.32, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, -30), 'head': (-14, 0, 24)}), (-.46, -.02, .96), (50, -20, 0), (.16, -.62, 1.60), lure=(20, 0, 0))), (.8, HOLD)),
    # W: up, and he shades his eyes after it.
    moves.act('w', (0, P(mix(STAND, {'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (-4, 0, 0)}), (-.44, -.22, .98), (50, -20, 0), (.34, -.46, 1.20), lure=(-20, 0, 0))), (.1333, P(mix(STAND, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-16, 0, 0), 'at': (0, 0, .03)}), (-.46, -.20, .98), (50, -26, 0), (.30, -.28, 1.86), lure=(30, 0, 0))),
              (.35, P(mix(STAND, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-18, 0, 0)}), (-.46, -.20, .98), (50, -26, 0), (.30, -.28, 1.84), lure=(-10, 0, 0))), (.8, HOLD)),
    # E: twice round his head with the lure, on the run.
    moves.act('e', (0, WHIRL(0, 0)), (.0667, WHIRL(100, .03)), (.1333, WHIRL(200, .0)), (.2, WHIRL(300, .03)), (.2667, WHIRL(400, 0)), (.3333, WHIRL(500, .03)), (.4, WHIRL(600, 0)), (.4667, WHIRL(700, 0)), (.8, HOLD)),
    # R: the whistle, the hand up, and down it comes.
    moves.act('r', (0, HOLD), (.1667, P(mix(STAND, {'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-14, 0, 0), 'cape': (14, 0, 0), 'at': (0, 0, .03)}), (-.48, -.16, 1.00), (50, -30, 0), (.26, -.12, 1.88), lure=(-30, 0, 0))),
              (.2667, P(mix(STAND, {'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-14, 0, 0), 'cape': (14, 0, 0), 'at': (0, 0, .04)}), (-.48, -.16, 1.00), (50, -30, 0), (.26, -.10, 1.90), lure=(-20, 0, 0))),
              (.3667, P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (12, 0, -22), 'head': (-18, 0, 16)}), (-.50, .02, 1.02), (50, -40, 0), (.10, -.66, 1.00), lure=(80, 0, 0))), (.6, P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, -24), 'head': (-18, 0, 18)}), (-.50, .02, 1.02), (50, -40, 0), (.10, -.64, 1.02), lure=(-14, 0, 0))), (1.2667, HOLD)),
    moves.stunned(P({}, (-.42, -.18, .84), (120, 0, 0), (.36, -.16, .90)), sway={'lure': 10}),
    moves.claim((-.46, -.36, .74), r, tool=(20, -10, 0), lure=(88, 0, 0)),
    # Home: the fist held out, and he waits.
    moves.recall(P({'chest': (-2, 0, 10), 'head': (-6, 0, -6)}, (-.44, -.18, .92), (150, 0, 0), (.34, -.52, 1.40)), sway={'lure': 8}),
    moves.death(HOLD, P({}, (-.42, -.26, .84), (110, 0, 0), (.36, -.20, .90), lure=(70, 0, 0)), P({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), lure=(40, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Fulk', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .0667), ('q', .1667), ('w', .1333), ('e', .0667), ('e', .2), ('r', .2667), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
