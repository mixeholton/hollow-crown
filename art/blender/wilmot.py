"""Wilmot, the Gravedigger (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/wilmot.py -- <folder for pictures and the game's file> [--film]

He buried everybody, and there was nobody left to bury him. He carries his own stone, with nothing on it yet; from its top
hangs the lantern he dug by, and the spade has gone thin and bright with use.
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

COAT, COAT_LIGHT, COAT_DARK, EARTH, EARTH_LIGHT, EARTH_DARK, STONE, STONE_LIGHT, STONE_DARK, MOSS, BEARD, STEEL, HANDS = '#5E574A', '#7C7464', '#3C372F', '#6E5A46', '#8E775E', '#463829', '#98948A', '#B6B2A6', '#6C6961', '#6E7A4E', '#B9B4A8', '#C2C8CC', '#B99A82'
X, Y = people.GRIP
HOOK = (.445, .10, 1.905)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('lantern', HOOK, (HOOK[0], HOOK[1], HOOK[2] - .25), 'chest')]


def model():
    m = hc.Model(seed=139)
    people.legs(m, COAT_DARK, LEATHER_DARK, calf=EARTH, thick=1.50)
    people.coat(m, COAT, EARTH, COAT_DARK, hem=.24, wide=.44, gap=.30, folds=9, waist=.255, torn=lambda a: .035 * math.sin(5 * a) + .025 * math.sin(11 * a))
    people.trunk(m, COAT, COAT_LIGHT, wide=1.62, deep=1.72)
    for side in (1, -1):
        people.arm(m, side, COAT, COAT_LIGHT, HANDS, wide=1.6, bell=.86, fingers=EARTH_LIGHT, top=1.2)
    people.cape(m, COAT_DARK, hem=.30, width=.36, flare=.50, folds=7, around=1.45, rise=lambda a: .05 * math.sin(6 * a))
    people.mantle(m, COAT_DARK, reach=.445, drop=1.085, segs=20, points=.07)
    head(m)
    stone(m)
    lantern(m)
    belt(m)
    spade(m)
    return m


def head(m):
    people.face(m, skin=HANDS, wide=1.12, nose=1.7, mouth=None)
    # A beard he could be buried in.
    m.upright([(1.04, .012, .010, 0, -.300), (1.14, .062, .040, 0, -.292), (1.27, .110, .064, 0, -.250), (1.40, .142, .085, 0, -.165), (1.49, .158, .098, 0, -.085), (1.57, .160, .10, 0, -.045), (1.585, .150, .09, 0, -.04)], 9,
              lambda band, a: STONE_LIGHT if round(a * 9 / 6.2832) % 3 == 0 else BEARD, lambda p: {'head': max(0, min(1, (p.z - 1.15) / .2)), 'chest': max(0, min(1, (1.35 - p.z) / .2))}, caps=(True, True))
    for s in (-1, 1):
        m.tube([(.006 * s, -.188, 1.508), (.070 * s, -.186, 1.482), (.125 * s, -.165, 1.40)], [.022, .026, .005], 5, STONE_LIGHT, 'head')
        m.box((.060 * s, -.164, 1.606), (.072, .036, .026), BEARD, 'head', turn=(0, 12 * s, 0))
    # A broad hat that has been rained on for forty years.
    sag = lambda i, a: (1, (-.045 * abs(math.cos(a)) + .018 * math.sin(3 * a)) if i in (1, 2) else 0)
    m.upright([(1.655, .175, .180, 0, .005), (1.640, .345, .335, 0, .010), (1.655, .348, .338, 0, .010), (1.690, .170, .176, 0, .008)], 16, lambda band, a: EARTH_DARK if band == 0 else EARTH, 'head', shape=sag)
    m.upright([(1.672, .176, .182, 0, .008), (1.735, .168, .174, 0, .010)], 12, SIDE, 'head')
    m.upright([(1.730, .164, .170, 0, .010), (1.815, .148, .155, 0, .022), (1.875, .115, .125, 0, .048), (1.885, .060, .070, 0, .060), (1.862, .01, .01, 0, .055)], 12, lambda band, a: EARTH_LIGHT if band == 0 else EARTH, 'head')


def stone(m):
    # In the x-z plane: half its width at a height; an arched top.
    line = [(.66, .275), (.70, .290), (1.36, .290), (1.45, .272), (1.53, .225), (1.585, .150), (1.605, .050)]
    y = .405
    m.loft([((0, y, z), (w, 0, 0), (0, .062, 0)) for z, w in line], 4, STONE, 'chest', shape=lambda i, a: (1.0, 0), caps=(True, True))
    flat = lambda y0, thick, inset, paint: m.loft([((0, y0, z), (max(.02, w - inset), 0, 0), (0, thick, 0)) for z, w in line], 12, paint, 'chest', caps=(True, True))
    flat(y, .064, -.004, lambda band, a: STONE_LIGHT if band == 5 else MOSS if band == 0 else STONE_DARK if round(a * 12 / 6.2832) % 5 == 0 else STONE)
    # What the household could pay for: a crown cut out of it, and no name.
    m.box((0, y + .066, 1.33), (.230, .018, .034), STONE_DARK, 'chest')
    for k in (-1, 0, 1):
        m.box((.090 * k, y + .066, 1.385), (.032, .018, .085), STONE_DARK, 'chest', taper=.3)
    for k in range(3):
        m.box((0, y + .066, 1.23 - .070 * k), (.300 - .05 * k, .014, .016), STONE_DARK, 'chest')
    # A cloth of his side's round it, knotted, that keeps it on his back.
    m.loft([((0, y, .905), (.302, 0, 0), (0, .082, 0)), ((0, y, .915), (.312, 0, 0), (0, .090, 0)), ((0, y, 1.045), (.312, 0, 0), (0, .090, 0)), ((0, y, 1.055), (.302, 0, 0), (0, .082, 0))], 12, SIDE, 'chest', caps=(True, True))
    m.box((.05, y + .098, .975), (.085, .055, .085), SIDE, 'chest')
    for s, long in ((-1, .30), (1, .38)):
        m.loft([((.05 + .02 * s, y + .100, .955), (.022, 0, 0), (0, .009, 0)), ((.05 + .065 * s, y + .110, .955 - long * .6), (.050, 0, 0), (0, .009, 0)), ((.05 + .075 * s, y + .105, .955 - long), (.038, 0, 0), (0, .009, 0))], 4, SIDE, 'cape', caps=(True, True))
    for s in (-1, 1):
        m.tube([(.200 * s, .335, 1.30), (.200 * s, .15, 1.372), (.200 * s, .0, 1.382), (.200 * s, -.14, 1.352), (.202 * s, -.232, 1.275), (.208 * s, -.305, 1.150), (.212 * s, -.305, 1.080)], .024, 5, LEATHER_DARK, 'chest')


def lantern(m):
    # An iron crook out of the stone's shoulder.
    m.tube([(.235, .405, 1.44), (.275, .400, 1.70), (.310, .345, 1.875), (.375, .220, 1.945), HOOK], [.017, .016, .015, .014, .012], 6, IRON, 'chest')
    x, y, top = HOOK
    p = lambda dz, r0: (top - dz, r0, r0, x, y)
    m.tube([(x, y, top), (x, y, top - .085)], .007, 4, IRON, 'lantern')
    m.upright([p(.075, .012), p(.095, .060), p(.135, .082), p(.140, .060)], 8, IRON, 'lantern', caps=(True, True))
    m.upright([p(.140, .058), p(.265, .062)], 8, LIGHT, 'lantern', caps=(True, True))
    m.upright([p(.262, .066), p(.268, .082), p(.300, .080), p(.305, .05)], 8, IRON, 'lantern', caps=(True, True))
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        m.tube([(x + .068 * math.cos(a), y + .068 * math.sin(a), top - .135), (x + .072 * math.cos(a), y + .072 * math.sin(a), top - .270)], .009, 4, IRON, 'lantern')


def belt(m):
    # A rope, twice round, a sexton's bell, and earth on everything.
    for z in (.905, .950):
        m.upright([(z - .020, .262, .242), (z, .282, .262), (z + .020, .262, .242)], 14, lambda band, a: EARTH_LIGHT if round(a * 14 / 6.2832) % 2 else LEATHER, 'hips')
    m.tube([(.050, -.268, .92), (.070, -.300, .80), (.062, -.330, .66)], [.020, .017, .013], 5, EARTH_LIGHT, {'hips': .6, 'skirt_F': .4})
    m.tube([(-.030, -.268, .92), (-.045, -.300, .82), (-.040, -.320, .72)], [.020, .017, .013], 5, EARTH_LIGHT, {'hips': .6, 'skirt_F': .4})
    p = lambda z, r0: (z, r0, r0, -.215, -.215)
    m.upright([p(.70, .058), p(.715, .060), p(.79, .036), p(.82, .030), p(.835, .010)], 8, PEWTER, 'hips', caps=(True, True))
    m.tube([(-.215, -.215, .83), (-.205, -.205, .90)], .009, 4, IRON, 'hips')


def spade(m):
    m.tube([(X, Y, .34), (X, Y, .62), (X, Y, 1.30)], [.024, .026, .030], 7, WOOD, 'tool')
    m.tube([(X - .105, Y, .335), (X + .105, Y, .335)], .026, 6, WOOD, 'tool')
    m.tube([(X, Y, .355), (X - .080, Y, .345)], .018, 5, WOOD, 'tool')
    m.tube([(X, Y, 1.02), (X, Y, 1.09)], .037, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.16), (X, Y, 1.42)], [.036, .030], 7, IRON, 'tool')
    # The blade is flat to the front, a little hollow, its edge worn bright.
    blade = [(1.330, .120), (1.345, .138), (1.52, .142), (1.60, .122), (1.665, .072), (1.695, .012)]
    m.loft([((X, Y + .012 - .035 * math.sin(math.pi * (z - 1.33) / .5), z), (w, 0, 0), (0, .015, 0)) for z, w in blade], 6, lambda band, a: STEEL if band > 2 else PEWTER, 'tool', caps=(True, True))
    m.box((X, Y + .004, 1.345), (.285, .050, .030), IRON, 'tool')
    for k, (dx, z) in enumerate(((-.05, 1.44), (.045, 1.49), (.0, 1.41))):
        m.box((X + dx, Y - .035, z), (.055, .020, .045), EARTH, 'tool', turn=(0, 0, 0), taper=.6)


r = Reach(EXTRA)
BROAD = {'thigh_L': (-8, -8, 0), 'shin_L': (14, 4, 0), 'thigh_R': (-6, 8, 0), 'shin_R': (12, -4, 0), 'at': (0, 0, -.02)}
STOOP = mix(BROAD, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (-12, 0, 0)})
HAFT = ('tool', (X, Y, .46))
P = lambda body, right, tool, left=None, **more: r(body, right=right, tool=tool, left=left, **more)
HOLD = P(STOOP, (-.52, -.34, 1.02), (174, 0, 0), (.48, -.22, .90))
CARRY = P(mix({'spine': (10, 0, 0), 'chest': (6, 0, 0)}), (-.48, -.26, 1.00), (58, -24, 0))
UP = P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -28), 'head': (0, 0, 24)}), (-.40, -.16, 1.52), (-40, 0, 0), HAFT)
DOWN = P(mix(moves.STEP, {'spine': (20, 0, 0), 'chest': (16, 0, 14), 'head': (-20, 0, -10)}), (-.18, -.62, 1.04), (92, 0, 0), HAFT)
DIG = lambda deep: P(mix(moves.STEP, {'spine': (20, 0, 0), 'chest': (16, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, -.03 * deep)}), (-.20, -.54, .98 - .12 * deep), (152, 0, 0), HAFT)
SUNK = lambda deep, turned=0: mix(P(mix({'spine': (6, 0, 0), 'chest': (4, 0, 0), 'head': (-4, 0, 0)}), (-.36, -.36, 1.36), (8, -20, 0), (.36, -.30, 1.30)), {'at': (0, 0, -deep), 'root': (0, 0, turned)})

ALL = [
    moves.idle(HOLD, sway={'lantern': 6}, glance=12, seconds=3.2),
    moves.run(CARRY, sway={'lantern': 14}, seconds=.6667, lean=.4, reach=.9, bob=.045),
    moves.act('attack', (0, HOLD), (.167, mix(UP, {'lantern': (12, 0, 0)})), (.267, mix(DOWN, {'lantern': (-30, 0, 0)})), (.42, mix(DOWN, {'chest': (3, 0, 0), 'lantern': (-10, 0, 0)})), (.75, mix(HOLD, {'lantern': (10, 0, 0)})), (1.0667, HOLD)),
    # Q: the flat of it, round from the right.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (4, 0, 0), 'chest': (0, 0, -52), 'head': (0, 0, 42), 'lantern': (0, 14, 0)}), (-.56, .06, 1.10), (88, 0, -84), (-.14, -.42, 1.12))),
              (.2, P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (8, 0, 30), 'head': (-14, 0, -24), 'lantern': (0, -30, 0)}), (-.14, -.64, 1.02), (90, 0, 12), HAFT)), (.34, P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (8, 0, 48), 'head': (-14, 0, -42), 'lantern': (0, 16, 0)}), (.08, -.60, 1.04), (90, 0, 50), HAFT)), (.8667, HOLD)),
    # W: in with a foot on it, and the earth over his shoulder.
    moves.act('w', (0, HOLD), (.1333, P(mix(BROAD, {'spine': (-2, 0, 0), 'chest': (-4, 0, 0), 'head': (6, 0, 0)}), (-.24, -.40, 1.36), (166, 0, 0), HAFT)), (.2667, DIG(1)), (.40, mix(DIG(1), {'chest': (4, 0, 0)})),
              (.60, P(mix(BROAD, {'spine': (-4, 0, 0), 'chest': (-6, 0, -30), 'head': (0, 0, 24)}), (-.40, -.22, 1.46), (-10, -30, 0), HAFT)), (.95, HOLD)),
    # E: down here, and up over there.
    moves.act('e', (0, HOLD), (.1, mix(SUNK(-.06), {'at': (0, 0, 0)})), (.3, SUNK(1.75, 80)), (.4667, mix(P(mix(BROAD, {'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-4, 0, 0), 'cape': (24, 0, 0)}), (-.52, -.26, 1.56), (-8, -34, 0), (.52, -.22, 1.44)), {'at': (0, 0, .14), 'root': (0, 0, 360)})),
              (.6, mix(P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (6, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .05)}), (-.56, -.30, 1.10), (30, -50, 0), (.54, -.26, 1.0)), {'root': (0, 0, 360)})), (1.0, mix(HOLD, {'root': (0, 0, 360)}))),
    # R: once, straight down; it opens all round.
    moves.act('r', (0, HOLD), (.2, P(mix(BROAD, {'spine': (-10, 0, 0), 'chest': (-14, 0, 0), 'head': (2, 0, 0), 'cape': (12, 0, 0), 'lantern': (16, 0, 0), 'at': (0, 0, .07)}), (-.18, -.30, 1.74), (176, 0, 0), (.14, -.30, 1.66))),
              (.3667, P(mix(moves.CROUCH, {'spine': (20, 0, 0), 'chest': (16, 0, 0), 'head': (-22, 0, 0), 'lantern': (-26, 0, 0), 'at': (0, 0, .02)}), (-.14, -.52, .92), (174, 0, 0), (.12, -.52, .98))), (.8, P(mix(moves.CROUCH, {'spine': (18, 0, 0), 'chest': (14, 0, 0), 'head': (-24, 0, 0), 'lantern': (8, 0, 0), 'at': (0, 0, .03)}), (-.14, -.52, .94), (174, 0, 0), (.12, -.52, 1.0))), (1.4, HOLD)),
    moves.stunned(P({}, (-.48, -.22, .92), (166, 0, 0), (.42, -.16, .84)), sway={'lantern': 14}),
    moves.claim((-.52, -.34, .80), r, tool=(174, 0, 0)),
    # Home: he leans on it, and waits to be told where.
    moves.recall(P(mix(BROAD, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (6, 0, 0)}), (-.09, -.46, 1.10), (178, 0, 0), (.10, -.46, 1.14)), sway={'lantern': 6}),
    moves.death(HOLD, P({}, (-.46, -.26, .84), (130, 0, 0), (.40, -.22, .84)), P({}, (-.44, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Wilmot', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .2667), ('w', .6), ('e', .4667), ('r', .2), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
