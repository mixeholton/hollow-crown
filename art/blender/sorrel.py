"""Sorrel, the Dead Queen's Gardener (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/sorrel.py -- <folder for pictures and the game's file> [--film]

A straw hat that is a perfect circle, with the queen's pale rose still alive on it; a long hoe; a satchel of seed that glows
as embers do under ash.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

ROSE, ROSE_LIGHT, ROSE_DARK, LEAF, LEAF_DARK, STRAW, STRAW_DARK, LINEN, EARTH, TAN = '#C98A94', '#E9C9CC', '#8E5560', '#7FA05A', '#4B6636', '#D2BA7E', '#A58E57', '#DDD2B8', '#4E3B2C', '#B98B6C'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('satchel', (.21, .02, .95), (.23, .02, .60), 'hips')]


def model():
    m = hc.Model(seed=23)
    people.legs(m, EARTH, WOOD, calf=LINEN, thick=1.0)
    people.coat(m, LEAF, LEAF_DARK, LEAF_DARK, hem=.36, wide=.33, gap=0, folds=10, waist=.18)
    people.trunk(m, LEAF, LEAF, front=LINEN, wide=1.04, deep=1.1)
    apron(m)
    for side in (1, -1):
        people.arm(m, side, LINEN, LINEN, TAN, wide=1.1, bell=.85, fingers=EARTH)
    people.mantle(m, LEAF_DARK, reach=.345, drop=1.09, segs=20, points=.03)
    people.cape(m, LEAF_DARK, hem=.56, width=.30, flare=.42, folds=8)
    people.face(m, skin=TAN, nose=1.35)
    head(m)
    people.belt(m, LEATHER, None)
    people.strap(m, LEATHER, side=-1)
    satchel(m)
    hoe(m)
    return m


def apron(m):
    cloth = lambda p: {'hips': max(0, min(1, (p.z - .5) / .4)), 'skirt_F': max(0, min(1, (.92 - p.z) / .4))} if p.z < 1.0 else {'spine': 1.0} if p.z < 1.15 else {'chest': 1.0}
    m.loft([((0, -.140, 1.24), (.085, 0, 0), (0, .01, 0)), ((0, -.152, 1.08), (.115, 0, 0), (0, .01, 0)), ((0, -.172, .94), (.145, 0, 0), (0, .01, 0)), ((0, -.235, .66), (.185, 0, 0), (0, .012, 0)), ((0, -.300, .40), (.185, 0, 0), (0, .012, 0))],
           6, lambda band, a: ROSE_DARK if band == 3 else ROSE, cloth, caps=(True, True))
    m.loft([((0, -.222, .80), (.10, 0, 0), (0, .012, 0)), ((0, -.250, .66), (.105, 0, 0), (0, .022, 0))], 6, ROSE_DARK, cloth, caps=(True, True))
    for x, lean in ((-.05, -8), (.0, 6), (.045, 12)):  # cuttings in its pocket
        m.box((x, -.235, .845), (.012, .012, .12), LEAF_DARK, 'hips', turn=(0, lean, 0))
        m.box((x + lean * .0012, -.24, .905), (.04, .012, .035), LEAF, 'hips', turn=(20, lean, 0), taper=.3)


def head(m):
    m.upright([(1.66, .148, .15), (1.57, .166, .164, 0, .012), (1.49, .16, .155, 0, .025), (1.45, .12, .12, 0, .04), (1.64, .13, .13)], 12, '#C9C2B6', 'head', arc=(FRONT + 1.0, FRONT + 2 * math.pi - 1.0))
    m.tube([(0, .17, 1.50), (0, .215, 1.50), (0, .235, 1.50)], [.05, .06, .03], 8, '#C9C2B6', 'head')
    # The hat: rings of straw, each a little darker than the last; nothing in the world is rounder.
    weave = lambda band, a: SIDE if band == 4 else STRAW_DARK if band in (0, 2) else STRAW
    m.upright([(1.635, .15, .15, 0, .01), (1.625, .455, .455, 0, .01), (1.640, .460, .460, 0, .01), (1.652, .375, .375, 0, .01), (1.668, .29, .29, 0, .01), (1.685, .20, .20, 0, .01), (1.70, .165, .165, 0, .01)], 28, weave, 'head')
    m.upright([(1.695, .172, .172, 0, .01), (1.735, .166, .166, 0, .01)], 20, SIDE, 'head')
    m.upright([(1.69, .163, .163, 0, .01), (1.76, .155, .155, 0, .01), (1.815, .125, .125, 0, .012), (1.835, .07, .07, 0, .014), (1.838, .01, .01, 0, .014)], 20, lambda band, a: STRAW if band % 2 == 0 else STRAW_DARK, 'head')
    for a, long in ((1.35, .34), (1.75, .40)):  # the ribbon's ends, over the brim behind
        c, s = math.cos(a), math.sin(a)
        m.loft([((.27 * c, .01 + .27 * s, 1.690), (-.05 * s, .05 * c, 0), (0, 0, .006)), ((.44 * c, .01 + .44 * s, 1.66), (-.055 * s, .055 * c, 0), (0, 0, .006)), ((.49 * c, .01 + .49 * s, 1.60), (-.055 * s, .055 * c, 0), (.006 * c, .006 * s, 0)),
                ((.47 * c, .01 + .47 * s, 1.62 - long), (-.05 * s, .05 * c, 0), (.006 * c, .006 * s, 0))], 4, SIDE, 'head', caps=(True, True))
    for i, (a, d) in enumerate(((-1.95, .205), (-1.62, .235))):  # leaves, then the rose
        m.box((d * math.cos(a), .01 + d * math.sin(a), 1.705), (.14, .06, .012), LEAF if i else LEAF_DARK, 'head', turn=(0, -14, math.degrees(a)), taper=.4)
    rose(m, (.215 * math.cos(-1.05), .01 + .215 * math.sin(-1.05), 1.70), .085, 'head')


def rose(m, at, size, bone):
    x, y, z = at
    for ring, (count, out, up, colour) in enumerate(((5, 1.0, .0, ROSE), (5, .72, .22, ROSE_LIGHT), (4, .42, .42, ROSE_LIGHT))):
        for i in range(count):
            a = 2 * math.pi * i / count + ring * .6
            c, s = math.cos(a), math.sin(a)
            m.box((x + c * size * out * .62, y + s * size * out * .62, z + size * (.28 + up)), (size * .16, size * (1.05 - .22 * ring), size * .72), colour, bone, turn=(0, 34 - 11 * ring, math.degrees(a)), taper=.72)
    m.upright([(z + size * .4, size * .12, size * .12, x, y), (z + size * 1.0, size * .22, size * .22, x, y), (z + size * 1.2, size * .05, size * .05, x, y)], 6, LIGHT, bone, caps=(True, True))


def satchel(m):
    x, y = .245, .02
    m.box((x, y, .77), (.13, .25, .22), LEATHER, 'satchel', taper=1.08)
    m.box((x + .012, y, .885), (.145, .265, .035), LEATHER_DARK, 'satchel')
    m.box((x + .075, y, .81), (.014, .25, .12), LEATHER_DARK, 'satchel', turn=(0, 0, 0), taper=1.1)
    m.box((x + .085, y, .765), (.012, .035, .035), PEWTER, 'satchel')
    for i, (dx, dy) in enumerate(((-.02, -.09), (.02, -.05), (-.01, .0), (.025, .05), (-.02, .09))):  # seed, awake already
        m.upright([(.895, .012, .012, x + dx, y + dy), (.915, .022, .022, x + dx, y + dy), (.935 + .008 * (i % 2), .006, .006, x + dx, y + dy)], 5, LIGHT if i % 2 == 0 else STRAW, 'satchel', caps=(True, True))
    m.tube([(.16, -.02, 1.0), (x, y - .10, .885)], .012, 4, LEATHER, ['hips', 'satchel'])
    m.tube([(.15, .08, 1.0), (x, y + .10, .885)], .012, 4, LEATHER, ['hips', 'satchel'])


def hoe(m):
    m.tube([(X, Y, .06), (X, Y, 1.0), (X + .008, Y, 1.96)], [.022, .021, .019], 7, WOOD, 'tool')
    m.tube([(X, Y, .03), (X, Y, .08)], .028, 7, IRON, 'tool')
    for z in (.72, .78, .84):
        m.tube([(X, Y, z - .018), (X, Y, z + .018)], .026, 6, LINEN, 'tool')
    m.tube([(X + .008, Y, 1.90), (X + .008, Y, 2.0)], .03, 7, IRON, 'tool')
    m.tube([(X + .008, Y, 1.98), (X + .008, Y - .08, 2.035), (X + .008, Y - .17, 2.0)], [.018, .016, .014], 5, IRON, 'tool')
    m.loft([((X + .008, Y - .165, 2.01), (.05, 0, 0), (0, .010, .004)), ((X + .008, Y - .20, 1.90), (.115, 0, 0), (0, .008, .003)), ((X + .008, Y - .215, 1.80), (.13, 0, 0), (0, .003, .001))], 4, lambda band, a: IRON if band == 0 else PEWTER, 'tool', caps=(True, True))
    m.tube([(X, Y, 1.42), (X + .03, Y - .02, 1.55), (X - .02, Y + .02, 1.68), (X + .03, Y - .01, 1.80)], [.007, .008, .008, .004], 4, LEAF_DARK, 'tool')  # it has taken root again
    for z, dx in ((1.50, .05), (1.62, -.04), (1.74, .045)):
        m.box((X + dx, Y - .01, z), (.05, .012, .035), LEAF, 'tool', turn=(20, 30 if dx > 0 else -30, 0), taper=.4)


r = Reach(EXTRA)
BENT = {'spine': (6, 0, 0), 'chest': (8, 0, 0), 'head': (-6, 0, 0)}
HOLD = r(mix(BENT, {'chest': (0, 0, -6), 'head': (0, 0, 6)}), right=(-.38, -.36, 1.10), tool=(-6, 8, 0), left=(.30, -.18, .96))
CARRY = r({'spine': (12, 0, 0), 'chest': (10, 0, 0)}, right=(-.38, -.28, 1.06), tool=(-34, 0, 0), left=(.36, -.14, .96))
LOW_END, HIGH_END = ('tool', (X, Y, .42)), ('tool', (X, Y, 1.22))
UP = r(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -20), 'head': (4, 0, 14)}), right=(-.28, -.14, 1.48), tool=(-24, 0, 0), left=LOW_END)
CHOP = r(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (16, 0, 14), 'head': (-18, 0, -10), 'cape': (16, 0, 0)}), right=(-.12, -.48, 1.06), tool=(92, 0, 6), left=LOW_END)
SOW = lambda arm, turned: r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, turned), 'head': (0, 0, -turned * .6)}), right=(-.42, -.24, 1.04), tool=(-4, 6, 0), left=arm)

ALL = [
    moves.idle(HOLD, sway={'satchel': 5}, glance=12, seconds=2.8),
    moves.run(CARRY, sway={'satchel': 14}, reach=.9, bob=.045, lean=1.1),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, CHOP), (.42, mix(CHOP, {'chest': (3, 0, 0)})), (.78, HOLD), (1.0667, HOLD)),
    # Q: the hoe swept level, and the thorn runs on where it stops.
    moves.act('q', (0, r(mix(moves.STEP, {'chest': (4, 0, -34), 'head': (0, 0, 28)}), right=(-.42, -.22, 1.10), tool=(84, 0, -50), left=LOW_END)),
              (.09, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 22), 'head': (-8, 0, -18), 'cape': (14, 0, 0)}), right=(-.12, -.50, 1.10), tool=(88, 0, 4), left=LOW_END)),
              (.24, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 34), 'head': (-8, 0, -26)}), right=(-.02, -.48, 1.08), tool=(92, 0, 22), left=LOW_END)), (.7, HOLD)),
    # W: a hand of seed thrown underarm.
    moves.act('w', (0, SOW((.34, .06, .84), 18)), (.1, SOW((.14, -.60, 1.24), -20)), (.32, SOW((.12, -.54, 1.32), -22)), (.75, HOLD)),
    # E: the hoe's foot driven into the ground, and it answers.
    moves.act('e', (0, r(mix(moves.BACK, {'spine': (-4, 0, 0)}), right=(-.10, -.38, 1.46), tool=(6, 0, 0), left=('tool', (X, Y, .50)))),
              (.08, r(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (-12, 0, 0), 'cape': (16, 0, 0)}), right=(-.08, -.44, .86), tool=(4, 0, 0), left=('tool', (X, Y, .56)))),
              (.36, r(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (-12, 0, 0)}), right=(-.08, -.44, .87), tool=(4, 0, 0), left=('tool', (X, Y, .56)))), (.8, HOLD)),
    # R: a hand laid on the earth, then everything up, as if one could lift a garden.
    moves.act('r', (0, r(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (18, 0, 0), 'head': (-10, 0, 0)}), right=(-.44, -.28, .94), tool=(0, 6, 0), left=(.12, -.48, .32))),
              (.18, r(mix(moves.CROUCH, {'spine': (26, 0, 0), 'chest': (20, 0, 0), 'head': (-10, 0, 0)}), right=(-.44, -.28, .92), tool=(0, 6, 0), left=(.12, -.48, .30))),
              (.45, r({'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-14, 0, 0), 'cape': (10, 0, 0), 'at': (0, 0, .02)}, right=(-.50, -.10, 1.40), tool=(-6, -22, 0), left=(.46, -.12, 1.66))),
              (.8, r({'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-14, 0, 0), 'cape': (12, 0, 0), 'at': (0, 0, .025)}, right=(-.51, -.10, 1.42), tool=(-6, -24, 0), left=(.48, -.10, 1.70))), (1.25, HOLD)),
    moves.stunned(r({}, right=(-.40, -.24, .90), tool=(6, 10, 0), left=(.36, -.18, .84)), sway={'satchel': 12}),
    moves.claim((-.42, -.26, .72), r, tool=(4, 8, 0)),
    moves.recall(r({'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (14, 0, 0), 'cape': (4, 0, 0)}, right=(-.10, -.36, 1.16), tool=(0, 0, 0), left=('tool', (X, Y, .92))), sway={'satchel': 7}),
    moves.death(HOLD, r({}, right=(-.42, -.30, .86), tool=(10, 10, 0), left=(.34, -.20, .84)), r({}, right=(-.40, -.42, 1.10), tool=(16, 0, 0), left=(.30, -.38, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Sorrel', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .09), ('w', .1), ('e', .08), ('r', .18), ('r', .45), ('stunned', 0), ('claim', 0), ('death', 1.3)])
