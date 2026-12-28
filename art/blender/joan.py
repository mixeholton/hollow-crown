"""Joan, the Laundress (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/joan.py -- <folder for pictures and the game's file> [--film]

She did the palace's washing, and knows what each of them had to hide. Wide skirts and a white cap, the full tub on her back
with a sheet over its rim in her side's colour, pegs along the apron, and the paddle that beats the dirt out of anything.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, SIDE, SKIN, SKIN_DARK, WOOD
from reach import Reach

DRESS, DRESS_LIGHT, DRESS_DARK, LINEN, LINEN_DARK, SOAP, FOAM, WATER, HAIR, CHEEK, OAK, OAK_LIGHT, OAK_DARK = '#7E9490', '#A6B8B2', '#52655F', '#EDE9DC', '#D6D0BE', '#D9C27E', '#F4F7F2', '#8FB4BC', '#A0582E', '#C97F68', '#8A6844', '#AE8A60', '#5E452C'
X, Y = people.GRIP
TUB = (0, .425, 1.08)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('tub', (0, .20, 1.33), (0, .42, 1.33), 'chest')]


def model():
    m = hc.Model(seed=131)
    people.legs(m, LINEN, LEATHER_DARK, calf=LINEN_DARK, thick=1.05)
    people.coat(m, DRESS, DRESS_LIGHT, DRESS_DARK, hem=.14, wide=.43, gap=0, folds=9, waist=.185)
    people.trunk(m, DRESS, DRESS_LIGHT, front=LINEN, wide=1.20, deep=1.22)
    for side in (1, -1):
        people.arm(m, side, DRESS_LIGHT, LINEN, SKIN, wide=1.30, bell=.72, bare=SKIN, fingers=CHEEK, top=.95)
        s = '_L' if side > 0 else '_R'
        m.tube([(.285 * side, .018, 1.10), (.318 * side, .006, 1.025)], [.100, .104], 9, LINEN, {'upper_arm' + s: .6, 'forearm' + s: .4})
    people.mantle(m, DRESS_DARK, reach=.365, drop=1.12, segs=20, points=.045)
    head(m)
    apron(m)
    tub(m)
    paddle(m)
    return m


def head(m):
    people.face(m, nose=1.05, wide=1.08)
    for s in (-1, 1):
        m.box((.095 * s, -.128, 1.515), (.052, .030, .036), CHEEK, 'head', turn=(0, 0, 22 * s), taper=.6)
        m.tube([(.050 * s, -.150, 1.660), (.120 * s, -.120, 1.640), (.158 * s, -.045, 1.560), (.150 * s, -.020, 1.480)], [.020, .030, .026, .008], 6, HAIR, 'head')
    # A mob cap: a frill, a band, and room in it for all her hair.
    m.upright([(1.655, .170, .176, 0, .010), (1.640, .225, .230, 0, .012), (1.655, .228, .233, 0, .012), (1.690, .165, .172, 0, .008)], 20, lambda band, a: LINEN_DARK if band == 0 else LINEN, 'head',
              shape=lambda i, a: (1 + (.045 * math.cos(10 * a) if i in (1, 2) else 0), .012 * math.sin(10 * a) if i in (1, 2) else 0))
    m.upright([(1.680, .164, .170, 0, .008), (1.712, .166, .172, 0, .008)], 14, SIDE, 'head')
    m.upright([(1.708, .166, .172, 0, .008), (1.755, .222, .226, 0, .020), (1.830, .218, .224, 0, .030), (1.890, .130, .138, 0, .038), (1.908, .01, .01, 0, .040)], 14, lambda band, a: LINEN if round(a * 14 / 6.2832) % 3 else LINEN_DARK, 'head')
    m.box((.165, -.080, 1.700), (.065, .05, .055), SIDE, 'head', turn=(0, 20, 30))


CLOTH = lambda p: {'chest': 1.0} if p.z > 1.17 else {'spine': 1.0} if p.z > 1.0 else {'hips': max(0, min(1, (p.z - .35) / .55)), 'skirt_F': max(0, min(1, (.90 - p.z) / .55))}


def apron(m):
    m.loft([((0, -.158, 1.24), (.095, 0, 0), (0, .014, 0)), ((0, -.176, 1.12), (.115, 0, 0), (0, .014, 0)), ((0, -.176, .99), (.130, 0, 0), (0, .014, 0)), ((0, -.215, .84), (.165, 0, 0), (0, .014, 0)), ((0, -.340, .50), (.205, 0, 0), (0, .014, 0)), ((0, -.425, .26), (.215, 0, 0), (0, .014, 0))], 4, LINEN, CLOTH, caps=(True, True))
    m.loft([((0, -.425, .268), (.219, 0, 0), (0, .018, 0)), ((0, -.438, .222), (.215, 0, 0), (0, .018, 0))], 4, SIDE, 'skirt_F', caps=(True, True))
    m.upright([(.935, .178, .158), (.945, .192, .172), (.990, .186, .166), (1.0, .168, .148)], 12, SIDE, 'hips')
    for s in (-1, 1):  # the bow behind
        m.loft([((.02 * s, .175, .965), (.012, 0, 0), (0, .010, .02)), ((.085 * s, .195, .985), (.016, 0, 0), (0, .012, .045)), ((.120 * s, .190, .965), (.006, 0, 0), (0, .006, .02))], 5, SIDE, 'hips', caps=(True, True))
    # Pegs on a line across it, a cake of soap, the washboard at her hip.
    m.tube([(-.165, -.245, .800), (0, -.268, .775), (.165, -.245, .800)], .007, 4, OAK_DARK, 'hips')
    for i in range(5):
        x = -.120 + .060 * i
        m.box((x, -.272 + .10 * abs(x) * 1.2, .765 + .25 * x * x * 4), (.020, .024, .078), OAK_LIGHT, 'hips', taper=.75)
    m.box((.235, -.065, .74), (.030, .190, .270), OAK, 'hips', turn=(8, -14, 0))
    for i in range(5):
        m.box((.257 + .010 * (2 - i), -.065 + .006 * i, .655 + .042 * i), (.018, .150, .016), '#A9B2B4', 'hips', turn=(8, -14, 0))
    m.box((-.215, -.110, .845), (.050, .085, .060), SOAP, 'hips', turn=(0, 0, 24))


def tub(m):
    x, y, z = TUB
    p = lambda dz, r0: (z + dz, r0, r0, x, y)
    m.upright([p(-.20, .185), p(.0, .212), p(.21, .240), p(.225, .240), p(.225, .212), p(.165, .205)], 16, lambda band, a: OAK_DARK if band > 2 else (OAK, OAK_LIGHT)[round(a * 16 / 6.2832) % 2], 'tub', caps=(True, False))
    for dz, r0 in ((-.13, .198), (.12, .232)):
        m.upright([p(dz, r0), p(dz + .004, r0 + .010), p(dz + .036, r0 + .014), p(dz + .040, r0 + .004)], 16, IRON, 'tub')
    m.upright([p(.180, .208), p(.182, .01)], 14, WATER, 'tub')
    for i in range(9):
        a = 2 * math.pi * i / 9
        r0, big = (.135, .064) if i % 2 else (.150, .080)
        blob(m, (x + r0 * math.cos(a), y + r0 * math.sin(a), z + .205), big)
    blob(m, (x + .02, y, z + .245), .100)
    blob(m, (x - .06, y - .03, z + .315), .056)
    for s in (-1, 1):
        m.tube([(.110 * s, .200, 1.18), (.120 * s, .130, 1.36), (.120 * s, -.02, 1.395), (.118 * s, -.140, 1.285), (.112 * s, -.160, 1.16)], .020, 5, LEATHER, 'chest')
        m.box((.255 * s, y, z + .225), (.05, .095, .045), OAK_DARK, 'tub')
    # A sheet over the rim, hanging down behind her.
    m.loft([((0, y + .125, z + .235), (.150, 0, 0), (0, .012, .010)), ((0, y + .235, z + .245), (.190, 0, 0), (0, .012, .012)), ((0, y + .275, z + .170), (.205, 0, 0), (0, .014, 0)), ((0, y + .262, z - .10), (.215, 0, 0), (0, .014, 0)), ((0, y + .265, z - .38), (.235, 0, 0), (0, .014, 0)), ((0, y + .285, z - .66), (.250, 0, 0), (0, .014, 0))], 6, SIDE,
           lambda q: {'tub': max(0, min(1, (q.z - .55) / .5)), 'cape': max(0, min(1, (1.05 - q.z) / .5))} if q.z < 1.05 else {'tub': 1.0}, caps=(True, True))
    m.loft([((0, y + .284, z - .64), (.253, 0, 0), (0, .018, 0)), ((0, y + .288, z - .685), (.250, 0, 0), (0, .018, 0))], 6, LINEN, 'cape', caps=(True, True))


def blob(m, at, big):
    x, y, z = at
    m.upright([(z - big * .7, big * .6, big * .6, x, y), (z - big * .1, big, big, x, y), (z + big * .5, big * .74, big * .74, x, y), (z + big * .85, big * .2, big * .2, x, y)], 7, FOAM, 'tub', caps=(False, True))


def paddle(m):
    m.tube([(X, Y, .46), (X, Y, .49), (X, Y, .80), (X, Y, 1.10)], [.026, .034, .025, .030], 7, OAK_DARK, 'tool')
    m.tube([(X, Y, .56), (X, Y, .62)], .034, 7, SIDE, 'tool')
    m.tube([(X, Y, .98), (X, Y, 1.03)], .036, 7, SIDE, 'tool')
    people.slab(m, [(Y - .035, 1.06), (Y - .115, 1.14), (Y - .125, 1.46), (Y - .095, 1.52), (Y + .095, 1.52), (Y + .125, 1.46), (Y + .115, 1.14), (Y + .035, 1.06)], X, .046, OAK_LIGHT, 'tool')
    for k in range(5):  # ribs, to beat with
        for s in (-1, 1):
            m.box((X + .028 * s, Y, 1.17 + .072 * k), (.016, .200, .026), OAK, 'tool')
    # Her candle is a stub in the blade's end; she washes at night.
    m.box((X, Y, 1.525), (.040, .060, .030), IRON, 'tool')
    people.flame(m, (X, Y, 1.535), 'tool', 1.3)


r = Reach(EXTRA)
J = lambda body, right, tool, left=('tool', (X, Y, .56)), **more: r(body, right=right, tool=tool, left=left, **more)
TIP = lambda over: {'tub': (over, 0, 0)}
STAND = {'thigh_L': (-4, -4, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 4, 0), 'shin_R': (4, 0, 0)}
HOLD = J(mix(STAND, {'spine': (2, 0, 0), 'chest': (2, 0, 6), 'head': (-2, 0, -6)}), (-.30, -.44, 1.00), (22, -58, 24))
CARRY = J({'spine': (4, 0, 0)}, (-.40, -.24, 1.00), (40, -20, 0), None)
UP = J(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-8, 0, -26), 'head': (2, 0, 22)}), (-.36, -.12, 1.52), (-36, 0, 0))
DOWN = J(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (14, 0, 16), 'head': (-16, 0, -12)}), (-.14, -.58, 1.12), (86, 0, 0))
RAISED = lambda turned, z=1.74: J(mix(STAND, {'spine': (-4, 0, 0), 'chest': (-6, 0, 0), 'head': (-8, 0, 0), 'cape': (14, 0, 0), 'at': (0, 0, .02)}), (-.20, -.22, z), (0, -78, turned), (.20, -.26, z - .02))

ALL = [
    moves.idle(HOLD, glance=10, seconds=2.8, sway={'tub': 1.5}),
    moves.run(CARRY, seconds=.5667, lean=.6, reach=.8, bob=.04, sway={'tub': 2.5}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: a deep bow, and the tub goes over her head.
    moves.act('q', (0, HOLD), (.2, mix(J(mix(moves.CROUCH, {'spine': (-6, 0, 0), 'chest': (-8, 0, 0), 'head': (4, 0, 0), 'at': (0, 0, .05)}), (-.34, -.34, 1.02), (30, 0, 0), (.20, -.08, 1.36)), TIP(-10))),
              (.4, mix(J(mix(moves.STEP, {'spine': (34, 0, 0), 'chest': (34, 0, 0), 'head': (-34, 0, 0), 'cape': (-20, 0, 0)}), (-.36, -.52, .82), (70, 0, 0), (.30, -.50, 1.00)), TIP(52))), (.6, mix(J(mix(moves.STEP, {'spine': (34, 0, 0), 'chest': (32, 0, 0), 'head': (-34, 0, 0), 'cape': (-10, 0, 0)}), (-.36, -.52, .84), (70, 0, 0), (.30, -.50, 1.02)), TIP(46))), (.8, mix(J(mix(STAND, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (-10, 0, 0)}), (-.34, -.42, .98), (40, -10, 0)), TIP(8))), (1.0667, HOLD)),
    # W: two quick ones, as on a shirt that is worth it.
    moves.act('w', (0, HOLD), (.0667, J(mix(STAND, {'spine': (0, 0, 0), 'chest': (-4, 0, -14), 'head': (2, 0, 12)}), (-.32, -.30, 1.34), (4, 0, 0))), (.1667, J(mix(STAND, {'spine': (14, 0, 0), 'chest': (12, 0, 8), 'head': (-6, 0, -6)}), (-.20, -.54, 1.02), (72, 0, 0))),
              (.2667, J(mix(STAND, {'spine': (4, 0, 0), 'chest': (0, 0, -8), 'head': (0, 0, 8)}), (-.30, -.36, 1.28), (14, 0, 0))), (.3667, J(mix(STAND, {'spine': (14, 0, 0), 'chest': (12, 0, 8), 'head': (-6, 0, -6)}), (-.20, -.54, 1.02), (74, 0, 0))), (.7667, HOLD)),
    # E: a sheet snapped straight between her and them.
    moves.act('e', (0, J(mix(STAND, {'spine': (8, 0, 0), 'chest': (6, 0, 0)}), (-.30, -.42, 1.00), (60, -30, 0), (.26, -.42, .98))), (.12, J(mix(STAND, {'spine': (-4, 0, 0), 'chest': (-6, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .02)}), (-.50, -.36, 1.42), (0, -30, 0), (.48, -.38, 1.44))),
              (.24, J(mix(STAND, {'spine': (2, 0, 0), 'chest': (0, 0, 0), 'head': (-4, 0, 0)}), (-.54, -.36, 1.28), (0, -40, 0), (.52, -.38, 1.28))), (.7, HOLD)),
    # R: everybody's.
    moves.act('r', (0, HOLD), (.1333, J(mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (6, 0, 0), 'at': (0, 0, .07)}), (-.24, -.40, 1.14), (0, -70, 0), (.18, -.42, 1.14))), (.2667, mix(RAISED(0), TIP(-14))), (.4, mix(RAISED(110), TIP(-6))), (.5333, mix(RAISED(220, 1.78), TIP(-12))), (.6667, mix(RAISED(330), TIP(-6))), (.8, mix(RAISED(360), TIP(-8))), (1.3333, HOLD)),
    moves.stunned(J({}, (-.40, -.24, .84), (130, 0, 0), (.34, -.18, .84)), sway={'tub': 3}),
    moves.claim((-.46, -.32, .72), r, tool=(24, -14, 0)),
    # Home: the paddle on her shoulder; that's done.
    moves.recall(J({'chest': (-2, 0, 0), 'head': (-4, 0, 0)}, (-.30, -.36, 1.14), (-40, -20, 0), (.24, -.14, .96)), sway={'tub': 1.5}),
    moves.death(HOLD, J({}, (-.42, -.28, .84), (100, 0, 0), (.36, -.22, .84)), J({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Joan', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .2), ('q', .4), ('w', .1667), ('e', .12), ('r', .2667), ('recall', 0), ('claim', 0), ('death', 1.3)])
