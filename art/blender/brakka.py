"""Brakka, the Royal Mason (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/brakka.py -- <folder for pictures and the game's file> [--film]

Two coping stones for shoulders, a maul whose head is a hollow stone with a candle in it, a plumb line at the belt.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import people
from clips import mix
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

LIME, LIME_DARK, CLAY, CLAY_DARK, DUST = '#C9BC9F', '#9C917A', '#A8703F', '#6E4527', '#E2DAC6'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('plumb', (.20, -.09, .92), (.20, -.09, .62), 'hips')]


def model():
    m = hc.Model(seed=3)
    people.legs(m, CLAY_DARK, LEATHER_DARK, calf=LIME_DARK, thick=1.45)
    people.coat(m, CLAY, CLAY_DARK, CLAY_DARK, hem=.48, wide=.33, gap=0, folds=8, waist=.215)
    people.trunk(m, CLAY, CLAY, front=LEATHER, wide=1.42, deep=1.3)
    apron(m)
    for side in (1, -1):
        people.arm(m, side, CLAY, LEATHER, SKIN, wide=1.38, bell=1.0, fingers=DUST)
        slab(m, side)
    people.mantle(m, CLAY_DARK, reach=.37, drop=1.12, segs=16, points=0)
    people.cape(m, CLAY_DARK, hem=.55, width=.24, flare=.44, folds=6)
    people.face(m, wide=1.14, nose=1.5)
    head(m)
    people.belt(m, LEATHER_DARK, IRON)
    m.upright([(.905, .222, .19), (.985, .212, .18)], 14, LEATHER_DARK, 'hips')
    plumb(m)
    maul(m)
    return m


def apron(m):
    cloth = lambda p: {'hips': max(0, min(1, (p.z - .55) / .35)), 'skirt_F': max(0, min(1, (.92 - p.z) / .35))} if p.z < .95 else {'spine': 1.0} if p.z < 1.15 else {'chest': 1.0}
    m.loft([((0, -.162, 1.27), (.11, 0, 0), (0, .012, 0)), ((0, -.192, 1.12), (.15, 0, 0), (0, .012, 0)), ((0, -.20, .95), (.17, 0, 0), (0, .014, 0)), ((0, -.255, .68), (.205, 0, 0), (0, .014, 0)), ((0, -.315, .40), (.20, 0, 0), (0, .014, 0))],
           6, lambda band, a: DUST if band == 3 else LEATHER, cloth, caps=(True, True))
    for x, long in ((-.09, .13), (-.045, .16)):  # chisels in its pocket
        m.box((x, -.232, .82 + long / 2), (.022, .022, long), IRON, 'hips')
        m.box((x, -.232, .82 + long), (.034, .034, .03), WOOD, 'hips')


def slab(m, side):
    s = '_L' if side > 0 else '_R'
    hold = {'chest': .78, 'upper_arm' + s: .22}
    m.box((.375 * side, .0, 1.375), (.35, .46, .13), LIME, hold, turn=(0, 9 * side, 0), taper=.93)
    m.box((.385 * side, .0, 1.285), (.30, .40, .06), LIME_DARK, hold, turn=(0, 9 * side, 0))
    m.box((.545 * side, .0, 1.27), (.05, .42, .19), SIDE, hold, turn=(0, 9 * side, 0))
    m.box((.40 * side, .0, 1.441), (.16, .435, .012), SIDE, hold, turn=(0, 9 * side, 0))
    for y in (-.13, .13):  # the iron that holds it on
        m.box((.37 * side, y, 1.449), (.20, .035, .02), IRON, hold, turn=(0, 9 * side, 0))


def head(m):
    # A beard cut square, white with mortar.
    m.upright([(1.545, .165, .155, 0, -.004), (1.48, .172, .172, 0, -.02), (1.38, .15, .165, 0, -.05), (1.27, .115, .13, 0, -.085), (1.265, .09, .10, 0, -.085)], 12,
              lambda band, a: DUST if band % 2 else LIME, 'head', arc=(hc.FRONT - 1.35, hc.FRONT + 1.35), shape=lambda i, a: (1 + (.05 * math.cos(9 * a) if i in (1, 2, 3) else 0), 0))
    m.box((0, -.172, 1.49), (.13, .03, .035), DUST, 'head')
    for x in (-.055, .055):
        m.box((x, -.163, 1.612), (.075, .03, .024), DUST, 'head', turn=(0, 12 if x > 0 else -12, 0))
    # A leather cap with the trowel stuck through its band, and a candle on the brow to see by.
    m.upright([(1.60, .178, .178, 0, .004), (1.64, .19, .19, 0, .004), (1.67, .182, .182, 0, .004), (1.75, .165, .17, 0, .01), (1.83, .10, .105, 0, .02), (1.845, .03, .03, 0, .02)], 12,
              lambda band, a: LEATHER_DARK if band < 2 else LEATHER, 'head', caps=(False, True))
    m.box((0, -.185, 1.70), (.07, .03, .055), IRON, 'head')
    people.candle(m, (0, -.198, 1.715), 'head', .06, .02)
    m.loft([((.17, .03, 1.70), (0, .012, 0), (.006, 0, 0)), ((.205, .05, 1.80), (0, .075, 0), (.008, 0, 0)), ((.25, .10, 1.96), (0, .006, 0), (.005, 0, 0))], 4, PEWTER, 'head', caps=(True, True))
    m.tube([(.165, .02, 1.68), (.145, -.01, 1.58)], .016, 6, WOOD, 'head')


def plumb(m):
    m.tube([(.20, -.105, .93), (.20, -.105, .66)], .005, 4, DUST, 'plumb')
    m.upright([(.67, .014, .014, .20, -.105), (.645, .034, .034, .20, -.105), (.60, .03, .03, .20, -.105), (.53, .003, .003, .20, -.105)], 7, PEWTER, 'plumb', caps=(True, True))


def maul(m):
    m.tube([(X, Y, .36), (X, Y, .40)], .036, 8, IRON, 'tool')
    m.tube([(X, Y, .38), (X, Y, .95), (X, Y, 1.62)], [.028, .026, .03], 8, WOOD, 'tool')
    m.tube([(X, Y, .70), (X, Y, .90)], .032, 8, LEATHER_DARK, 'tool')
    # Four stones round nothing: the light is where the weight should be.
    z = 1.50
    for y in (-.20, .20):
        m.box((X, Y + y, z), (.31, .10, .31), LIME, 'tool')
        m.box((X, Y + y * 1.36, z), (.335, .045, .335), LIME_DARK, 'tool', taper=.96)
    for dz in (-.115, .115):
        m.box((X, Y, z + dz), (.29, .32, .075), LIME, 'tool')
    for x in (-.128, .128):
        m.box((X + x, Y - .10, z), (.03, .025, .16), IRON, 'tool')
        m.box((X + x, Y + .10, z), (.03, .025, .16), IRON, 'tool')
    m.box((X, Y, z), (.17, .20, .15), LIGHT, 'tool')


r = Reach(EXTRA)
WIDE = {'thigh_L': (0, -7, 0), 'thigh_R': (0, 7, 0), 'foot_L': (0, 7, 0), 'foot_R': (0, -7, 0), 'at': (0, 0, -.01)}
# The maul on the right shoulder stone, the left fist at the belt.
HOLD = r(mix(WIDE, {'chest': (3, 0, -5), 'head': (2, 0, 6)}), right=(-.36, -.27, 1.20), tool=(-62, 0, 6), left=(.36, -.20, .92))
CARRY = r({}, right=(-.36, -.27, 1.20), tool=(-66, 0, 6), left=(.38, -.22, .96))
RAISED = r(mix(moves.BACK, WIDE, {'spine': (-6, 0, 0), 'chest': (-10, 0, -18), 'head': (6, 0, 14), 'cape': (8, 0, 0)}), right=(-.24, -.10, 1.60), tool=(-60, 0, 0), left=('tool', (X, Y, .50)))
STRUCK = r(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (16, 0, 12), 'head': (-14, 0, -10), 'cape': (20, 0, 0)}), right=(-.12, -.46, .86), tool=(104, 0, 0), left=('tool', (X, Y, .52)))
OVERHEAD = r(mix(WIDE, {'spine': (-10, 0, 0), 'chest': (-14, 0, 0), 'head': (-6, 0, 0), 'cape': (10, 0, 0), 'at': (0, .04, .03)}), right=(-.12, -.14, 1.72), tool=(-48, 0, 0), left=('tool', (X, Y, .54)))
SLAMMED = r(mix(moves.CROUCH, {'spine': (20, 0, 0), 'chest': (20, 0, 0), 'head': (-16, 0, 0), 'cape': (30, 0, 0)}), right=(-.10, -.50, .56), tool=(108, 0, 0), left=('tool', (X, Y, .54)))
CROSSED = dict(tool=(90, -90, 0))  # the maul level before the chest


def lift(body, height, out=.46):
    return r(body, right=(-.24, -out, height), left=(.26, -out, height), **CROSSED)


ALL = [
    moves.idle(HOLD, sway={'plumb': 5}, glance=6),
    moves.run(CARRY, sway={'plumb': 14}, reach=.85, bob=.045),
    moves.act('attack', (0, HOLD), (.167, RAISED), (.267, STRUCK), (.42, mix(STRUCK, {'chest': (3, 0, 4)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: a short blow from the side, as one takes a corner off a block.
    moves.act('q', (0, r(mix(moves.STEP, {'chest': (4, 0, -34), 'head': (0, 0, 26)}), right=(-.42, -.20, 1.10), tool=(10, -70, 0), left=('tool', (X, Y, .55)))),
              (.1, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (10, 0, 30), 'head': (-8, 0, -24), 'cape': (14, 0, 0)}), right=(-.02, -.48, 1.00), tool=(84, 0, 30), left=('tool', (X, Y, .55)))),
              (.28, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (10, 0, 40), 'head': (-8, 0, -30)}), right=(.08, -.44, .98), tool=(84, 0, 52), left=('tool', (X, Y, .55)))), (.7, HOLD)),
    # W: the maul set down, both fists on its butt, and stone runs over the skin.
    moves.act('w', (0, r(mix(moves.CROUCH, {'spine': (8, 0, 0)}), right=(-.06, -.34, .92), tool=(180, 0, 0), left=(.10, -.34, .96))),
              (.15, r(mix(WIDE, {'spine': (-5, 0, 0), 'chest': (-10, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .02)}), right=(-.06, -.32, 1.14), tool=(180, 0, 0), left=(.10, -.32, 1.18))),
              (.45, r(mix(WIDE, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0)}), right=(-.06, -.32, 1.13), tool=(180, 0, 0), left=(.10, -.32, 1.17))), (.85, HOLD)),
    # E: lifts with the legs, and the wall comes up with it.
    moves.act('e', (0, lift(mix(moves.CROUCH, {'spine': (18, 0, 0), 'chest': (14, 0, 0), 'head': (-14, 0, 0)}), .50)),
              (.22, lift(mix(WIDE, {'spine': (-6, 0, 0), 'chest': (-8, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .03), 'cape': (8, 0, 0)}), 1.86, .16)),
              (.45, lift(mix(WIDE, {'spine': (-5, 0, 0), 'chest': (-7, 0, 0), 'head': (-8, 0, 0), 'at': (0, 0, .02)}), 1.82, .16)), (.85, HOLD)),
    moves.act('r', (0, HOLD), (.15, OVERHEAD), (.2667, SLAMMED), (.6, mix(SLAMMED, {'chest': (3, 0, 0)})), (1.2, HOLD)),
    moves.stunned(r({}, right=(-.40, -.22, .82), tool=(150, 0, 0), left=(.36, -.22, .84)), sway={'plumb': 16}),
    moves.claim((-.40, -.20, .82), r, tool=(178, 0, 0)),
    moves.recall(r({'chest': (-4, 0, 0), 'head': (-10, 0, 0), 'cape': (4, 0, 0)}, right=(-.05, -.33, 1.13), tool=(180, 0, 0), left=(.10, -.33, 1.17)), sway={'plumb': 10}),
    moves.death(HOLD, r({}, right=(-.40, -.30, .92), tool=(120, 0, 0), left=(.34, -.18, .84)), r({}, right=(-.36, -.46, 1.12), tool=(60, 0, 0), left=(.30, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Brakka', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .1), ('w', .15), ('e', 0), ('e', .22), ('r', .15), ('r', .25), ('claim', 0), ('death', 1.3)])
