"""Osric, the Smith (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/osric.py -- <folder for pictures and the game's file> [--film]

He shod the king's horses, then the king's men. The bellows on his back breathe for him, the fire they blow on burns behind an
iron door in his chest, and the hammer is hot on the side it strikes with.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import people
from clips import mix
from hc import from_front
from people import IRON, LIGHT, SIDE, WOOD
from reach import Reach

HIDE, HIDE_LIGHT, HIDE_DARK, SOOT, SOOT_LIGHT, IRON_LIGHT, IRON_DARK, ARM, OAK_DARK = '#7A5638', '#9A7450', '#4A3424', '#3A3836', '#55504C', '#83868F', '#34363D', '#A47C62', '#4C3624'
X, Y = people.GRIP
HINGE = (0, .235, .80)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('bellows', HINGE, (0, .36, 1.40), 'chest')]


def model():
    m = hc.Model(seed=137)
    people.legs(m, SOOT_LIGHT, IRON_DARK, calf=HIDE_DARK, thick=1.45)
    people.coat(m, HIDE, SIDE, HIDE_DARK, hem=.46, wide=.36, gap=.55, folds=8, waist=.245)
    people.trunk(m, SOOT, SOOT_LIGHT, wide=1.30, deep=1.36)
    for side in (1, -1):
        people.arm(m, side, SOOT_LIGHT, HIDE, HIDE_DARK, wide=1.45, bell=.80, bare=ARM, top=.92)
        gauntlet(m, side)
    people.mantle(m, HIDE_DARK, reach=.440, drop=1.160, segs=20, points=.05)
    head(m)
    apron(m)
    door(m)
    bellows(m)
    hammer(m)
    return m


def gauntlet(m, side):
    s = '_L' if side > 0 else '_R'
    m.tube([(.342 * side, -.040, .965), (.360 * side, -.078, .900), (.382 * side, -.115, .845)], [.112, .092, .074], 9, lambda band, a: HIDE_LIGHT if band == 0 else HIDE, 'forearm' + s)
    m.tube([(.340 * side, -.036, .972), (.345 * side, -.046, .955)], [.116, .115], 9, SIDE, 'forearm' + s)
    m.tube([(.285 * side, .018, 1.10), (.318 * side, .006, 1.025)], [.112, .112], 9, SOOT, {'upper_arm' + s: .6, 'forearm' + s: .4})


def head(m):
    m.upright([(1.30, .095, .095, 0, -.005), (1.44, .085, .09, 0, -.015)], 10, ARM, 'chest')
    # The mask he looks into the fire with, riveted, and never puts up.
    m.upright([(1.375, .120, .125, 0, -.015), (1.385, .165, .172, 0, -.015), (1.48, .188, .196, 0, -.012), (1.62, .192, .200, 0, -.008), (1.72, .172, .180, 0, .0), (1.80, .110, .118, 0, .012), (1.825, .01, .01, 0, .015)], 12,
              lambda band, a: IRON if band != 2 else IRON_LIGHT if from_front(a) < .9 else IRON, 'head', caps=(True, True))
    m.upright([(1.655, .186, .194, 0, -.006), (1.662, .200, .208, 0, -.006), (1.705, .190, .198, 0, -.003), (1.71, .17, .18, 0, -.002)], 12, SIDE, 'head')
    m.box((0, -.196, 1.585), (.250, .040, .062), IRON_DARK, 'head')
    m.box((0, -.214, 1.585), (.205, .016, .026), LIGHT, 'head')
    m.box((0, -.200, 1.475), (.030, .030, .150), IRON_LIGHT, 'head')
    for s in (-1, 1):
        m.tube([(.185 * s, -.008, 1.600), (.222 * s, -.008, 1.600)], .038, 8, IRON_LIGHT, 'head')
        for z in (1.43, 1.52):
            m.box((.095 * s, -.182, z), (.020, .020, .020), IRON_DARK, 'head')
    # A ridge over it, like a helmet's, of what was left of a horseshoe.
    m.tube([(0, -.165, 1.72), (0, -.085, 1.825), (0, .040, 1.865), (0, .150, 1.79), (0, .185, 1.68)], [.018, .026, .030, .026, .018], 5, IRON_LIGHT, 'head')


CLOTH = lambda p: {'chest': 1.0} if p.z > 1.17 else {'spine': 1.0} if p.z > 1.0 else {'hips': max(0, min(1, (p.z - .35) / .55)), 'skirt_F': max(0, min(1, (.90 - p.z) / .55))}


def apron(m):
    m.loft([((0, -.232, 1.20), (.150, 0, 0), (0, .016, 0)), ((0, -.245, 1.08), (.190, 0, 0), (0, .016, 0)), ((0, -.240, .95), (.205, 0, 0), (0, .016, 0)), ((0, -.262, .82), (.215, 0, 0), (0, .016, 0)), ((0, -.345, .55), (.225, 0, 0), (0, .016, 0)), ((0, -.395, .30), (.205, 0, 0), (0, .016, 0))],
           6, lambda band, a: HIDE_LIGHT if band in (0, 3) else HIDE, CLOTH, caps=(True, True))
    m.loft([((0, -.392, .325), (.212, 0, 0), (0, .021, 0)), ((0, -.405, .262), (.200, 0, 0), (0, .021, 0))], 6, SIDE, 'skirt_F', caps=(True, True))
    for k in range(3):  # where sparks have been
        m.box((-.10 + .10 * k, -.335 - .012 * k, .60 - .07 * k), (.034, .022, .034), SOOT, {'hips': .4, 'skirt_F': .6}, turn=(0, 0, 0))
    m.upright([(.860, .258, .238), (.870, .278, .258), (.925, .272, .252), (.935, .25, .23)], 14, HIDE_DARK, 'hips')
    # Tongs and a punch in the belt.
    for s in (-1, 1):
        m.tube([(.250 + .012 * s, -.115, .93), (.262 - .012 * s, -.120, .80), (.262 + .030 * s, -.125, .66), (.262 + .006 * s, -.128, .58)], .013, 5, IRON_LIGHT, 'hips')
    m.tube([(-.240, -.140, .97), (-.245, -.150, .76)], [.020, .012], 6, IRON, 'hips')


def door(m):
    y = -.305
    m.box((0, y, 1.045), (.300, .065, .265), IRON_DARK, 'spine')
    m.box((0, y - .034, 1.045), (.245, .010, .205), LIGHT, 'spine')
    for k in range(-2, 3):  # bars; the fire shows between them
        m.box((0, y - .042, 1.045 + .049 * k), (.262, .022, .021), IRON, 'spine')
    for s in (-1, 1):
        m.box((.134 * s, y - .040, 1.045), (.034, .030, .262), IRON, 'spine')
    m.box((0, y - .040, 1.170), (.300, .034, .036), IRON_LIGHT, 'spine')
    m.box((0, y - .040, .920), (.300, .034, .036), IRON_LIGHT, 'spine')
    for z in (.97, 1.12):
        m.tube([(.165, y - .030, z - .026), (.165, y - .030, z + .026)], .020, 6, IRON_LIGHT, 'spine')
    m.box((-.168, y - .045, 1.045), (.055, .024, .024), IRON_LIGHT, 'spine')


def bellows(m):
    x, y, z = HINGE
    wide = [(.02, .060), (.10, .135), (.26, .225), (.42, .262), (.55, .235), (.64, .130)]
    board = lambda y0, slope, thick: [((0, y0 + slope * dz, z + dz), (w, 0, 0), (0, thick, 0)) for dz, w in wide]
    m.loft(board(.250, .0, .020), 10, OAK_DARK, 'chest', caps=(True, True))
    m.loft(board(.285, .30, .022), 10, SIDE, 'bellows', caps=(True, True))
    # Pleats of hide between the boards, following both.
    for k, share in ((0, .25), (1, .5), (2, .75)):
        m.loft([((0, .250 + (.035 + .30 * dz) * share, z + dz), (w * .90, 0, 0), (0, .022 + .045 * dz, 0)) for dz, w in wide], 10, HIDE_LIGHT if k % 2 else HIDE, {'chest': 1 - share, 'bellows': share}, caps=(True, True))
    # Ribs on the outer board, a grip, and the valve.
    for dz, w in ((.17, .17), (.50, .235)):
        m.box((0, .312 + .30 * dz, z + dz), (w * 2, .020, .045), OAK_DARK, 'bellows', turn=(-16, 0, 0))
    m.tube([(0, .420, z + .30), (0, .432, z + .31)], .070, 9, IRON, 'bellows')
    m.tube([(0, .470, z + .61), (0, .505, z + .74)], [.030, .036], 6, WOOD, 'bellows')
    # The pipe from its foot goes to the fire; the smoke comes out over his left shoulder.
    m.tube([(.150, .215, 1.10), (.200, .235, 1.34), (.200, .235, 1.62)], [.042, .042, .046], 8, IRON_DARK, 'chest')
    m.upright([(1.615, .058, .058, .200, .235), (1.655, .062, .062, .200, .235), (1.66, .046, .046, .200, .235), (1.64, .01, .01, .200, .235)], 8, lambda band, a: LIGHT if band == 2 else IRON, 'chest')


def hammer(m):
    m.tube([(X, Y, .40), (X, Y, .43), (X, Y, .80), (X, Y, 1.36)], [.028, .036, .027, .031], 7, WOOD, 'tool')
    m.tube([(X, Y, .60), (X, Y, .98)], .034, 7, HIDE_DARK, 'tool')
    m.tube([(X, Y, 1.02), (X, Y, 1.08)], .040, 7, SIDE, 'tool')
    at = lambda y, r0, z=1.36: ((X, Y + y, z), (r0, 0, 0), (0, 0, r0))
    m.loft([at(-.265, .118), at(-.250, .138), at(-.165, .138), at(-.150, .108), at(.100, .108), at(.115, .124), at(.215, .100), at(.235, .070)], 8,
           lambda band, a: IRON_LIGHT if band in (0, 1, 5) else IRON, 'tool', caps=(True, True))
    m.loft([at(-.292, .100), at(-.262, .112)], 8, LIGHT, 'tool', caps=(True, True))  # still hot
    m.box((X, Y - .02, 1.36), (.250, .085, .085), IRON_DARK, 'tool')
    m.tube([(X, Y, 1.45), (X, Y, 1.50)], [.045, .030], 6, IRON_LIGHT, 'tool')


r = Reach(EXTRA)
BROAD = {'thigh_L': (-6, -8, 0), 'shin_L': (10, 4, 0), 'thigh_R': (-4, 8, 0), 'shin_R': (8, -4, 0), 'at': (0, 0, -.015)}
BLOW = lambda by: {'bellows': (by, 0, 0)}  # below nought they open
P = lambda body, right, tool, left=None, blow=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), BLOW(blow))
HAFT = ('tool', (X, Y, .56))
HOLD = P(mix(BROAD, {'spine': (4, 0, 0), 'chest': (4, 0, 8), 'head': (-4, 0, -8)}), (-.40, -.44, 1.00), (18, -52, 16), HAFT)
CARRY = P({'spine': (6, 0, 0), 'chest': (4, 0, 0)}, (-.46, -.24, 1.08), (-42, -14, 0))
UP = P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, -24), 'head': (4, 0, 20)}), (-.36, -.14, 1.58), (-48, 0, 0), HAFT, -10)
DOWN = P(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (16, 0, 14), 'head': (-18, 0, -10)}), (-.16, -.60, .98), (96, 0, 0), HAFT, 8)
HIGH = lambda lift, back: P(mix(BROAD, {'spine': (-10, 0, 0), 'chest': (-14, 0, 0), 'head': (4, 0, 0), 'cape': (12, 0, 0), 'at': (0, .02, lift)}), (-.18, -.10, 1.76), (back, 0, 0), HAFT, -14)
STRUCK = P(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (20, 0, 0), 'head': (-28, 0, 0), 'at': (0, -.05, .05)}), (-.12, -.64, .70), (100, 0, 0), HAFT, 10)
PUMP = lambda up, blow: P(mix(BROAD, {'spine': (2 + 8 * (1 - up), 0, 0), 'chest': (-4 + 10 * (1 - up), 0, 0), 'head': (-2, 0, 0), 'at': (0, 0, .03 * up - .02)}), (-.50, -.24, .98 + .10 * up), (150, 0, 0), (.50, -.20, .98 + .10 * up), blow)

ALL = [
    # The bellows breathe with him.
    lambda rig: moves.clip(rig, 'idle', [(0, mix(HOLD, BLOW(5))), (.75, mix(HOLD, moves.BREATH, BLOW(-9))), (1.5, mix(HOLD, BLOW(5), {'head': (0, 0, -8)})), (2.25, mix(HOLD, moves.BREATH, BLOW(-9))), (3.0, None)], loop=True),
    moves.run(CARRY, seconds=.6333, lean=.6, reach=.9, bob=.045, sway={'bellows': 5}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: from over the head, flat on whatever stands before him.
    moves.act('q', (0, HOLD), (.1, HIGH(.03, -74)), (.2, STRUCK), (.34, mix(STRUCK, {'chest': (-3, 0, 0)})), (.8667, HOLD)),
    # W: two long breaths, and it glows.
    moves.act('w', (0, PUMP(1, -16)), (.1667, PUMP(0, 11)), (.3333, PUMP(1, -16)), (.5, PUMP(0, 11)), (.8, HOLD)),
    # E: the apron up before him, iron and all; what is behind the door comes out.
    moves.act('e', (0, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (12, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .07)}), (-.26, -.50, 1.20), (0, 66, 0), (.28, -.48, 1.22), -12)),
              (.1333, P(mix(BROAD, {'spine': (-6, 0, 0), 'chest': (-12, 0, 0), 'head': (-4, 0, 0), 'cape': (18, 0, 0)}), (-.56, -.26, 1.16), (0, -70, 0), (.56, -.26, 1.16), 11)), (.3, P(mix(BROAD, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-4, 0, 0)}), (-.56, -.26, 1.12), (0, -66, 0), (.56, -.26, 1.12), 6)), (.7, HOLD)),
    # R: the ground itself for an anvil: a leap, and down on it.
    moves.act('r', (0, HOLD), (.1333, P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (4, 0, 0), 'at': (0, .02, .03)}), (-.38, -.20, 1.20), (-20, 0, 0), HAFT, -8)), (.2667, HIGH(.34, -96)), (.3667, mix(STRUCK, {'at': (0, 0, -.03)})), (.62, mix(STRUCK, {'chest': (-3, 0, 0), 'spine': (-2, 0, 0)}, BLOW(-20))), (.85, mix(STRUCK, BLOW(4))), (1.4, HOLD)),
    moves.stunned(P({}, (-.48, -.20, .84), (170, 0, 0), (.42, -.16, .84)), sway={'bellows': 3}),
    moves.claim((-.50, -.34, .70), r, tool=(8, -6, 0)),
    # Home: the hammer on his shoulder, the fire banked.
    moves.recall(P({'chest': (-2, 0, 0), 'head': (4, 0, 0)}, (-.34, -.36, 1.12), (-46, -14, 0), (.40, -.24, .96)), sway={'bellows': 4}),
    moves.death(HOLD, P({}, (-.46, -.26, .84), (110, 0, 0), (.40, -.22, .84)), P({}, (-.44, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), -14)),
]

if __name__ == '__main__':
    rig, body = people.make('Osric', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .1667), ('e', .1333), ('r', .2667), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
