"""Lenore, the Bloodletter (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/lenore.py -- <folder for pictures and the game's file> [--film]

She bled the court for whatever ailed it, and it ailed a great deal. A linen mask with a crane's beak, a small crossbow
that throws lancets, cupping glasses across her breast with a flame in each, and at her hip the bowl it all went into.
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

WINE, WINE_LIGHT, WINE_DARK, LINEN, LINEN_DARK, BRASS, BRASS_DARK, GLOVE, STEEL, HAIR = '#5E2C3E', '#7E4056', '#3A1B28', '#D9CFC4', '#A99C90', '#A08A5C', '#6C5B3A', '#7A2E3A', '#C6CAD0', '#3B2226'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('bowl', (-.17, -.06, .93), (-.17, -.06, .70), 'hips')]
FORE, STRING = ('tool', (X, Y - .01, 1.13)), ('tool', (X, Y + .07, 1.04))


def model():
    m = hc.Model(seed=67)
    people.legs(m, WINE_DARK, LEATHER_DARK, calf=LEATHER_DARK, thick=.84)
    people.coat(m, WINE, WINE_LIGHT, WINE_DARK, hem=.36, wide=.265, gap=.34, folds=9, waist=.150)
    people.trunk(m, WINE, WINE_LIGHT, front=LINEN, wide=.90, deep=.94)
    apron(m)
    for side in (1, -1):
        people.arm(m, side, WINE, LINEN_DARK, GLOVE, wide=.86, bell=.86, bare=LINEN)
    # Swallow's tails: long at the sides, cut away in the middle.
    people.cape(m, WINE_DARK, hem=.12, width=.34, flare=.44, folds=8, rise=lambda a: .50 * max(0, math.sin(a)) ** 14)
    people.mantle(m, WINE_DARK, reach=.325, drop=1.12, segs=20, points=.045)
    collar(m)
    people.face(m, skin=LINEN, nose=.5, wide=.95, mouth=None)
    beak(m)
    hat(m)
    people.belt(m, LEATHER_DARK, BRASS)
    cups(m)
    bowl(m)
    case(m)
    crossbow(m)
    return m


def apron(m):
    cloth = lambda p: {'hips': max(0, min(1, (p.z - .5) / .4)), 'skirt_F': max(0, min(1, (.95 - p.z) / .4))}
    m.loft([((0, -.150, .94), (.085, 0, 0), (0, .010, 0)), ((0, -.200, .74), (.100, 0, 0), (0, .010, 0)), ((0, -.262, .50), (.110, 0, 0), (0, .010, 0))], 4, LINEN, cloth, caps=(True, True))
    for x, z, w, h in ((.03, .60, .07, .10), (-.05, .70, .035, .05), (.0, .55, .03, .07)):
        m.box((x, -.166 - (.94 - z) * .235, z), (w, .008, h), GLOVE, cloth, turn=(-14, 0, 0))


def collar(m):
    m.upright([(1.35, .105, .105, 0, .005), (1.43, .135, .135, 0, .015), (1.50, .165, .165, 0, .025), (1.49, .150, .150, 0, .025), (1.40, .115, .115, 0, .012)], 14, lambda band, a: WINE if band < 2 else WINE_DARK, 'chest', arc=(FRONT + .75, FRONT + 2 * math.pi - .75))


def beak(m):
    line = [((0, -.120, 1.530), .070, .070), ((0, -.200, 1.520), .052, .056), ((0, -.300, 1.485), .034, .038), ((0, -.390, 1.430), .018, .020), ((0, -.430, 1.392), .003, .004)]
    m.loft([(p, (w, 0, 0), (0, .25 * h, h)) for p, w, h in line], 8, lambda band, a: LINEN if band < 2 else LINEN_DARK if band < 3 else IRON, 'head', caps=(True, True))
    m.tube([(0, -.176, 1.590), (0, -.300, 1.527), (0, -.392, 1.452)], .006, 4, GLOVE, 'head')  # its seam
    for s in (-1, 1):
        m.ring((.053 * s, -.158, 1.574), .034, .010, BRASS, 'head', axis=(.12 * s, -1, 0), segs=9)
        m.box((.036 * s, -.262, 1.500), (.010, .030, .008), WINE_DARK, 'head', turn=(18, 0, 10 * s))
        m.tube([(.085 * s, -.140, 1.535), (.150 * s, .0, 1.545), (.10 * s, .13, 1.55)], .012, 4, LEATHER_DARK, 'head')


def hat(m):
    m.upright([(1.68, .150, .155, 0, .006), (1.56, .162, .165, 0, .014), (1.46, .135, .135, 0, .028), (1.43, .09, .09, 0, .045), (1.60, .13, .13)], 14, HAIR, 'head', arc=(FRONT + 1.15, FRONT + 2 * math.pi - 1.15))
    m.tube([(0, .150, 1.52), (0, .200, 1.44), (.02, .215, 1.33), (.03, .215, 1.22)], [.05, .042, .034, .010], 7, lambda band, a: HAIR, ['head', 'head', 'chest', 'chest'])
    dip = lambda i, a: (1, -.028 * math.cos(a) ** 2 if i in (1, 2) else 0)
    m.upright([(1.655, .150, .155), (1.662, .275, .290, 0, .005), (1.678, .278, .293, 0, .005), (1.695, .150, .155)], 18, lambda band, a: WINE_DARK if band == 0 else WINE_LIGHT if band == 1 else WINE, 'head', shape=dip)
    m.upright([(1.685, .146, .150), (1.735, .140, .144)], 14, SIDE, 'head')
    m.upright([(1.735, .139, .143), (1.835, .118, .124, 0, .006), (1.850, .10, .105, 0, .006), (1.838, .01, .01, 0, .006)], 14, WINE, 'head')
    # A lancet through the band.
    m.loft([((.150, -.03, 1.70), (.010, 0, 0), (0, .010, 0)), ((.165, -.01, 1.80), (.004, 0, 0), (0, .014, 0)), ((.185, .02, 1.93), (.001, 0, 0), (0, .001, 0))], 4, STEEL, 'head', caps=(True, True))


def cups(m):
    people.strap(m, LEATHER, side=1, wide=.034)
    # Glass bells on the strap, a flame under each.
    for x, y, z, bone in ((.012, -.172, 1.125, 'chest'), (-.050, -.160, 1.060, 'spine'), (-.112, -.142, .995, 'spine')):
        m.loft([((x, y, z), (.036, 0, 0), (0, 0, .036)), ((x, y - .012, z), (.038, 0, 0), (0, 0, .038))], 8, BRASS, bone, caps=(True, True))
        m.loft([((x, y - .012, z), (.030, 0, 0), (0, 0, .030)), ((x, y - .040, z), (.031, 0, 0), (0, 0, .031)), ((x, y - .058, z), (.018, 0, 0), (0, 0, .018)), ((x, y - .064, z), (.004, 0, 0), (0, 0, .004))], 8, lambda band, a: LIGHT if band < 2 else LINEN, bone, caps=(False, True))


def bowl(m):
    # A barber's bowl, a bite out of its rim for a neck or an arm; it hangs flat against her.
    c = (-.225, -.075, .80)
    ring = lambda out, w: ((c[0] - .85 * out, c[1] - .52 * out, c[2]), (-.52 * w, .85 * w, 0), (0, 0, w))
    bite = lambda i, a: (.72 if i in (1, 2) and abs((a - math.pi / 2 + math.pi) % (2 * math.pi) - math.pi) < .4 else 1, 0)
    m.loft([ring(-.02, .070), ring(.030, .125), ring(.040, .125), ring(.005, .070)], 14, lambda band, a: BRASS if band != 2 else BRASS_DARK, 'bowl', shape=bite, caps=(True, False))
    m.loft([ring(.012, .066), ring(.014, .010)], 10, GLOVE, 'bowl')


def case(m):
    # Lancets, points up, in a case on the other hip.
    m.tube([(.185, -.05, .66), (.200, -.06, .90)], [.040, .052], 7, LEATHER, 'hips')
    m.tube([(.198, -.058, .875), (.200, -.06, .905)], .058, 7, BRASS, 'hips')
    for dx, dy, h in ((-.022, -.018, .10), (.020, -.020, .13), (.0, .022, .11)):
        m.loft([((.200 + dx, -.06 + dy, .89), (.008, 0, 0), (0, .008, 0)), ((.206 + dx, -.064 + dy, .89 + h), (.002, 0, 0), (0, .004, 0))], 4, STEEL, 'hips', caps=(True, True))


def crossbow(m):
    # Its muzzle is up as it is modelled; what is behind it here lies on top when it is level.
    s = Y + .030
    m.loft([((X, s - .030, .555), (.022, 0, 0), (0, .050, 0)), ((X, s - .015, .66), (.024, 0, 0), (0, .036, 0)), ((X, s, .76), (.024, 0, 0), (0, .026, 0)), ((X, s, 1.0), (.026, 0, 0), (0, .030, 0)), ((X, s, 1.33), (.024, 0, 0), (0, .026, 0))], 6, WOOD, 'tool', caps=(True, True))
    m.box((X, s - .005, .545), (.052, .115, .022), BRASS_DARK, 'tool')
    m.tube([(X, Y - .012, .90), (X, Y - .050, .875), (X, Y - .058, .82)], .008, 4, IRON, 'tool')
    for z in (1.0, 1.16):
        m.box((X, s, z), (.060, .070, .022), BRASS, 'tool')
    m.box((X, s + .008, 1.30), (.085, .075, .060), IRON, 'tool')
    arm = lambda k: [(X + k * d, s + .010, z) for d, z in ((.02, 1.305), (.13, 1.320), (.24, 1.290), (.325, 1.215))]
    for k in (-1, 1):
        m.tube(arm(k), [.022, .020, .015, .008], 5, STEEL, 'tool')
        m.tube([arm(k)[-1], (X, s + .040, 1.045)], .0055, 4, LINEN, 'tool')
    m.box((X, s + .036, 1.035), (.030, .030, .034), BRASS, 'tool')
    m.ring((X, s, 1.385), .040, .009, IRON, 'tool', axis=(0, 1, 0), segs=8)
    # The lancet in it, and a cup's flame to keep it clean.
    m.loft([((X, s + .042, 1.05), (.007, 0, 0), (0, .007, 0)), ((X, s + .042, 1.30), (.007, 0, 0), (0, .007, 0)), ((X, s + .042, 1.345), (.030, 0, 0), (0, .004, 0)), ((X, s + .042, 1.41), (.021, 0, 0), (0, .004, 0)), ((X, s + .042, 1.52), (.001, 0, 0), (0, .001, 0))], 4, '#E4E6E8', 'tool', caps=(True, True))
    m.upright([(1.105, .008, .008, X, s + .050), (1.125, .019, .019, X, s + .052), (1.165, .003, .003, X, s + .050)], 6, LIGHT, 'tool', caps=(True, True))


r = Reach(EXTRA)
EASE = {'thigh_L': (-8, -3, 0), 'shin_L': (10, 0, 0), 'thigh_R': (4, 4, 0), 'shin_R': (4, 0, 0)}
SIGHT = {'thigh_L': (-16, -4, 0), 'shin_L': (14, 0, 0), 'thigh_R': (12, 4, 0), 'shin_R': (8, 0, 0), 'foot_R': (6, 0, 0), 'at': (0, -.01, -.02)}
AIM = lambda body, right, tool, left=FORE: r(body, right=right, tool=tool, left=left, elbow=(1, .2, -.5), elbow_left=(.4, .1, -1))
HOLD = AIM(mix(EASE, {'chest': (0, 0, -10), 'head': (4, 0, 8)}), (-.26, -.30, 1.02), (122, 0, 26))
CARRY = AIM({'spine': (6, 0, 0), 'chest': (6, 0, 0)}, (-.28, -.30, 1.04), (62, 0, 34))
SIGHTED = AIM(mix(SIGHT, {'spine': (2, 0, 0), 'chest': (0, 0, -26), 'head': (6, 6, 24)}), (-.13, -.30, 1.37), (90, 0, 0))
LOOSED = AIM(mix(SIGHT, {'spine': (-4, 0, 0), 'chest': (-4, 0, -24), 'head': (0, 2, 22), 'at': (0, .03, 0)}), (-.14, -.27, 1.42), (74, 0, 0))
CRANKED = AIM(mix(EASE, {'spine': (4, 0, 0), 'chest': (6, 0, -12), 'head': (14, 0, 6)}), (-.24, -.32, 1.02), (76, 0, 20), left=STRING)
KNEEL = {'thigh_L': (-72, -6, 0), 'shin_L': (76, 0, 0), 'foot_L': (-4, 0, 0), 'thigh_R': (6, 6, 0), 'shin_R': (84, 0, 0), 'foot_R': (30, 0, 0), 'at': (0, .02, -.36), 'skirt_F': (-40, 0, 0), 'skirt_B': (20, 0, 0), 'cape': (12, 0, 0)}
DOWN_AT = dict(right=(-.42, -.16, .92), tool=(140, -10, 0))

ALL = [
    moves.idle(HOLD, sway={'bowl': 4}, glance=16, seconds=2.8),
    moves.run(CARRY, sway={'bowl': 10}, seconds=.5667, reach=1.0, bob=.035, lean=1.0, free_left=False),
    moves.act('attack', (0, HOLD), (.167, SIGHTED), (.267, LOOSED), (.38, SIGHTED), (.65, CRANKED), (.85, mix(CRANKED, {'chest': (-6, 0, 0)})), (1.0667, HOLD)),
    # Q: down on one knee for it: this one is to go through.
    moves.act('q', (0, HOLD), (.1, AIM(mix(KNEEL, {'spine': (4, 0, 0), 'chest': (2, 0, -24), 'head': (6, 6, 22)}), (-.13, -.30, 1.0), (90, 0, 0))), (.2, AIM(mix(KNEEL, {'spine': (-4, 0, 0), 'chest': (-6, 0, -22), 'head': (0, 0, 20), 'at': (0, .03, 0)}), (-.14, -.26, 1.07), (70, 0, 0))),
              (.45, AIM(mix(KNEEL, {'spine': (2, 0, 0), 'chest': (0, 0, -22), 'head': (4, 4, 20)}), (-.14, -.28, 1.0), (88, 0, 0))), (.85, HOLD)),
    # W: her own arm first.
    moves.act('w', (0, r(mix(EASE, {'chest': (6, 0, 14), 'head': (16, 0, -14)}), right=(-.20, -.40, 1.08), tool=(120, 0, 40), left=(-.04, -.36, 1.18))), (.12, r(mix(EASE, {'chest': (2, 0, 4), 'head': (6, 0, -10)}), right=(-.24, -.42, 1.10), tool=(110, 0, 30), left=(.30, -.42, 1.36))),
              (.3, r(mix(EASE, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-14, 0, 0), 'at': (0, 0, .02)}), right=(-.46, -.20, 1.04), tool=(110, -10, -10), left=(.52, -.16, 1.40))), (.75, HOLD)),
    # E: a glass set on somebody, turned, and drawn.
    moves.act('e', (0, r(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (4, 0, -30), 'head': (-4, 0, 26)}), left=(.02, -.62, 1.36), **DOWN_AT)), (.12, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, -34), 'head': (-4, 0, 28)}), left=(-.02, -.64, 1.34), **DOWN_AT)),
              (.32, r(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, 10), 'head': (0, 0, -6)}), left=(.34, -.26, 1.40), **DOWN_AT)), (.8, HOLD)),
    # R: straight up; and then she waits, with her hand out, for it to run.
    moves.act('r', (0, HOLD), (.25, AIM(mix(SIGHT, {'spine': (-8, 0, 0), 'chest': (-14, 0, -18), 'head': (-16, 4, 16)}), (-.15, -.24, 1.52), (34, 0, 0))), (.4, AIM(mix(SIGHT, {'spine': (-10, 0, 0), 'chest': (-16, 0, -16), 'head': (-16, 2, 14), 'at': (0, .02, -.03)}), (-.16, -.20, 1.50), (22, 0, 0))),
              (.65, r(mix(EASE, {'chest': (0, 0, -16), 'head': (4, 0, 14)}), left=(.16, -.58, 1.30), **DOWN_AT)), (1.0, r(mix(EASE, {'chest': (2, 0, -16), 'head': (10, 0, 14)}), left=(.16, -.54, 1.12), **DOWN_AT)), (1.4, HOLD)),
    moves.stunned(r({}, right=(-.38, -.18, .84), tool=(150, 0, 0), left=(.36, -.16, .84)), sway={'bowl': 12}),
    moves.claim((-.38, -.28, .64), r, tool=(100, 0, 0)),
    # Home: two fingers on her own wrist, counting.
    moves.recall(r({'chest': (4, 0, 0), 'head': (18, 0, 0)}, right=(-.10, -.38, 1.14), tool=(128, 0, 44), left=(.02, -.40, 1.20)), sway={'bowl': 4}),
    moves.death(HOLD, r({}, right=(-.40, -.24, .84), tool=(130, 0, 0), left=(.34, -.22, .84)), r({}, right=(-.38, -.42, 1.12), tool=(80, 0, 0), left=(.30, -.38, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Lenore', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('attack', .65), ('q', .2), ('w', .12), ('e', .12), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
