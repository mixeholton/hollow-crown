"""Emeric, the Steeplejack (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/emeric.py -- <folder for pictures and the game's file> [--film]

He put the rods on the palace's spires, and was up there when the king died. Long and lean, rope across him, irons on his
boots, the cock of the chapel on his hat: it turns before the weather does. A rod in the hand, two more on his back.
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

COAT, COAT_LIGHT, COAT_DARK, BREECH, ROPE, ROPE_DARK, GREEN, GREEN_DARK, SKIN, STUBBLE, SHIRT, STONE = '#4B5560', '#71808C', '#2E353D', '#6A6258', '#C2A870', '#8E7648', '#7FB09A', '#4C7A68', '#D2A88C', '#8C8078', '#CFC6B2', '#8E8A80'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('cock', (0, .0, 1.93), (0, .0, 2.12), 'head')]


def model():
    m = hc.Model(seed=113)
    people.legs(m, BREECH, LEATHER_DARK, calf=LEATHER, thick=.88)
    people.coat(m, COAT, COAT_LIGHT, COAT_DARK, hem=.62, wide=.235, gap=.50, folds=7, waist=.150)
    people.trunk(m, COAT, COAT_LIGHT, front=SHIRT, wide=.92, deep=.95)
    for side in (1, -1):
        people.arm(m, side, COAT, SHIRT, SKIN, wide=.90, bell=.80, fingers=LEATHER_DARK)
        irons(m, side)
    # Two long tails, as a swallow has.
    people.cape(m, COAT_LIGHT, hem=.20, width=.46, flare=.40, folds=7, rise=lambda a: .34 * abs(math.cos(math.pi * (a - math.pi / 2) / 1.8)) ** 3)
    people.mantle(m, COAT_DARK, reach=.315, drop=1.13, segs=18, points=.05)
    head(m)
    hat(m)
    ropes(m)
    for x, top, lean in ((-.09, 2.02, -.20), (.07, 1.92, .17)):
        rod(m, (x, .20, .60), (x + lean, .325, top), 'chest', .82)
    m.tube([(-.16, .185, 1.20), (.0, .215, 1.215), (.14, .185, 1.20)], .020, 5, LEATHER_DARK, 'chest')
    rod(m, (X, Y, -.16), (X, Y, 1.80), 'tool', 1.0)
    m.tube([(X, Y, .70), (X, Y, .90)], .027, 7, ROPE, 'tool')
    return m


def irons(m, side):
    # What he climbs with: a spike inside each boot, strapped on.
    s = '_L' if side > 0 else '_R'
    m.tube([(.040 * side, .01, .34), (.042 * side, .0, .10), (.030 * side, -.02, .02)], [.012, .013, .003], 5, IRON, 'shin' + s)
    for z in (.31, .18):
        m.tube([(.10 * side, .010, z - .012), (.10 * side, .010, z + .012)], .066, 7, IRON, 'shin' + s)


def head(m):
    people.face(m, skin=SKIN, nose=1.55, wide=.90, mouth=None)
    m.upright([(1.405, .02, .02, 0, -.075), (1.425, .070, .060, 0, -.075), (1.475, .115, .085, 0, -.070), (1.510, .118, .078, 0, -.058)], 9, STUBBLE, 'head', caps=(True, True))
    m.box((0, -.158, 1.480), (.062, .012, .010), '#5A3C34', 'head')
    for s in (-1, 1):
        m.box((.050 * s, -.158, 1.604), (.060, .028, .018), COAT_DARK, 'head', turn=(0, -10 * s, 0))
        m.loft([((.100 * s, .040, 1.62), (.036, 0, 0), (0, .085, 0)), ((.125 * s, .055, 1.50), (.030, 0, 0), (0, .070, 0)), ((.115 * s, .070, 1.41), (.012, 0, 0), (0, .035, 0))], 6, '#A8A296', 'head', caps=(True, True))
    m.upright([(1.335, .135, .125, 0, -.005), (1.375, .110, .105, 0, -.010), (1.415, .085, .085, 0, -.012)], 9, SIDE, 'chest')  # a neckerchief


def hat(m):
    # The brim is blown up on one side, and stayed so.
    m.upright([(1.655, .155, .160), (1.660, .275, .275), (1.675, .278, .278), (1.690, .150, .155)], 15, lambda band, a: COAT_DARK if band == 0 else COAT, 'head', shape=lambda i, a: (1, .095 * max(0, math.cos(a - .35)) ** 2 if i in (1, 2) else 0))
    m.upright([(1.675, .150, .155), (1.735, .143, .148)], 11, SIDE, 'head')
    m.upright([(1.733, .142, .147), (1.83, .120, .125), (1.90, .095, .10, 0, .012), (1.915, .04, .045, 0, .014), (1.918, .005, .005, 0, .014)], 11, lambda band, a: COAT if band != 1 else COAT_LIGHT, 'head')
    # The cock of the chapel, green with weather.
    m.tube([(0, 0, 1.88), (0, 0, 2.06)], .010, 5, IRON, 'cock')
    m.tube([(0, .155, 1.985), (0, -.150, 1.985)], .009, 4, IRON, 'cock')
    m.loft([((0, -.150, 1.985), (.010, 0, 0), (0, 0, .032)), ((0, -.215, 1.985), (.003, 0, 0), (0, 0, .004))], 4, IRON, 'cock', caps=(True, True))
    people.slab(m, [(-.115, 2.150), (-.070, 2.135), (-.030, 2.100), (.030, 2.090), (.075, 2.120), (.095, 2.195), (.150, 2.235), (.200, 2.205), (.205, 2.130), (.165, 2.055), (.085, 2.025), (.0, 2.015), (-.055, 2.045), (-.085, 2.100)], 0, .018, GREEN, 'cock')
    people.slab(m, [(-.120, 2.165), (-.100, 2.200), (-.085, 2.175), (-.065, 2.195), (-.055, 2.155), (-.075, 2.130)], 0, .022, GREEN_DARK, 'cock')
    people.slab(m, [(-.105, 2.150), (-.145, 2.135), (-.100, 2.125)], 0, .016, IRON, 'cock')
    people.slab(m, [(.070, 2.085), (.105, 2.110), (.145, 2.170), (.155, 2.105), (.110, 2.055)], 0, .026, GREEN_DARK, 'cock')


def ropes(m):
    # Coiled from his left shoulder to the right hip, three turns.
    for turn in range(3):
        o = .034 * turn
        for y, n in ((-1, .165), (1, .160)):
            m.tube([(.150 - o * .4, .040 * y, 1.315 - o * .3), (.105 - o, (n - .04) * y, 1.255 - o * .3), (-.010 - o, (n + .010) * y, 1.135 + o * .2), (-.110 - o, n * y, 1.00 + o * .4), (-.185 - o * .4, .05 * y, .93 + o * .5)], .020, 5, ROPE if turn % 2 == 0 else ROPE_DARK, ['chest', 'chest', 'spine', 'hips', 'hips'])
    people.belt(m, LEATHER, IRON)
    # Its hook at one hip, his hammer at the other.
    m.tube([(-.20, -.05, .92), (-.215, -.065, .78), (-.215, -.115, .745), (-.21, -.135, .79)], [.013, .013, .012, .004], 5, PEWTER, 'hips')
    m.tube([(.185, -.045, .93), (.215, -.055, .68)], .014, 5, WOOD, 'hips')
    m.box((.184, -.047, .945), (.050, .125, .050), IRON, 'hips')


def rod(m, foot, top, bone, k):
    a, b = hc.Vector(foot), hc.Vector(top)
    way = (b - a).normalized()
    x = way.cross(hc.Vector((0, 1, 0))).normalized()
    y = x.cross(way)
    at = lambda up, out=0, turn=0: b + way * up * k + (x * math.cos(turn) + y * math.sin(turn)) * out * k
    m.tube([a, a + way * .10, b], [.004, .017 * k, .015 * k], 6, IRON, bone)
    m.tube([at(-.36), at(-.33), at(-.29), at(-.26)], [.022 * k, .046 * k, .046 * k, .022 * k], 8, SIDE, bone)  # what keeps the lightning off his hand
    m.tube([at(-.24), at(-.21), at(-.17), at(-.14)], [.020 * k, .038 * k, .038 * k, .020 * k], 8, SIDE, bone)
    m.tube([at(-.02), at(.06), at(.24)], [.026 * k, .024 * k, .002], 6, GREEN, bone)
    for i in range(3):
        t = 2 * math.pi * i / 3 + .5
        m.tube([at(-.08), at(-.02, .070, t), at(.05, .085, t), at(.16, .080, t)], [.012 * k, .013 * k, .014 * k, .001], 5, GREEN_DARK, bone)
    m.tube([at(.005, .0), at(.025, .0), at(.065, .0), at(.085, .0)], [.026 * k, .036 * k, .036 * k, .026 * k], 7, LIGHT, bone)  # some of it is still in there


r = Reach(EXTRA)
E = lambda body, right, tool, left=None, **more: r(body, right=right, tool=tool, left=left, **more)
STAND = {'thigh_L': (-4, -3, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 5, 0), 'shin_R': (3, 0, 0)}
HOLD = E(mix(STAND, {'chest': (-2, 0, -5), 'head': (0, 0, 5)}), (-.44, -.24, 1.02), (4, -4, 0), (.24, -.12, .96))
CARRY = E({'spine': (4, 0, 0)}, (-.42, -.12, .96), (66, 0, 8))
BACK = E(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -30), 'head': (0, 0, 26)}), (-.46, .10, 1.26), (74, 0, 0), (.24, -.46, 1.20))
JAB = E(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, 28), 'head': (-14, 0, -24)}), (-.12, -.62, 1.22), (86, 0, 0), (.44, .04, 1.00))
SKY = lambda lean, z=1.86: E(mix(STAND, {'spine': (-lean, 0, 0), 'chest': (-lean, 0, 0), 'head': (-lean, 0, 0), 'cape': (12, 0, 0)}), (-.24, -.16, z), (0, 0, 0), (.42, -.18, 1.34))
WIND = lambda turned: {'cock': (0, 0, turned)}

ALL = [
    moves.idle(HOLD, glance=18, seconds=2.6, veer={'cock': 46}),
    moves.run(CARRY, seconds=.5333, lean=.9, reach=1.05),
    moves.act('attack', (0, HOLD), (.167, BACK), (.267, JAB), (.40, mix(JAB, {'chest': (2, 0, 0)}, WIND(50))), (.75, HOLD), (1.0667, HOLD)),
    # Q: the rod goes, point first, into the ground out there.
    moves.act('q', (0, HOLD), (.08, E(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-8, 0, -34), 'head': (0, 0, 28)}), (-.42, .10, 1.62), (110, 0, 0), (.26, -.48, 1.30))),
              (.1667, E(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (12, 0, 30), 'head': (-16, 0, -24)}), (-.12, -.60, 1.34), (128, 0, 0), (.44, .06, 1.02))), (.35, E(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (14, 0, 32), 'head': (-18, 0, -26)}), (-.14, -.58, 1.12), (136, 0, 0), (.44, .06, 1.02))), (.7333, HOLD)),
    # W: up with it, and it comes.
    moves.act('w', (0, HOLD), (.12, E(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (8, 0, 0), 'at': (0, 0, .07)}), (-.36, -.34, 1.02), (10, 0, 0), (.26, -.36, 1.02))), (.2667, mix(SKY(5), WIND(120))), (.4, mix(SKY(6, 1.88), WIND(220))), (.55, mix(SKY(5), WIND(320))), (.9333, mix(HOLD, WIND(360)))),
    # E: its foot on the stone, and nobody sees a thing.
    moves.act('e', (0, HOLD), (.08, E(mix(STAND, {'spine': (-4, 0, 0), 'chest': (-4, 0, 0), 'at': (0, 0, .03)}), (-.34, -.30, 1.34), (0, 0, 0), (.10, -.36, 1.42))),
              (.1667, E(mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (12, 0, 0), 'at': (0, 0, .06)}), (-.32, -.36, .96), (0, 0, 0), (.16, -.34, 1.50))), (.36, mix(E(mix(moves.CROUCH, {'spine': (6, 0, 0), 'chest': (6, 0, 0), 'head': (10, 0, 0), 'at': (0, 0, .07)}), (-.32, -.36, .97), (0, 0, 0), (.16, -.34, 1.50)), WIND(-60))), (.7333, HOLD)),
    # R: he calls all of it down.
    moves.act('r', (0, HOLD), (.15, mix(E(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (10, 0, 0), 'at': (0, 0, .04)}), (-.38, -.32, .98), (6, 0, 0), (.36, -.30, .92)), WIND(100))),
              (.3, mix(E(mix(STAND, {'spine': (-8, 0, 0), 'chest': (-10, 0, 0), 'head': (-14, 0, 0), 'cape': (30, 0, 0), 'at': (0, 0, .04)}), (-.34, -.10, 1.86), (0, -10, 0), (.36, -.10, 1.84)), WIND(220))),
              (.5, mix(E(mix(STAND, {'spine': (-8, 0, 0), 'chest': (-10, 0, 0), 'head': (-14, 0, 0), 'cape': (22, 0, 0), 'at': (0, 0, .03)}), (-.36, -.10, 1.84), (0, -14, 0), (.38, -.10, 1.82)), WIND(360))),
              (.75, mix(E(mix(STAND, {'spine': (-6, 0, 0), 'chest': (-8, 0, 0), 'head': (-12, 0, 0), 'cape': (26, 0, 0), 'at': (0, 0, .04)}), (-.34, -.12, 1.86), (0, -8, 0), (.36, -.12, 1.84)), WIND(500))), (1.0, mix(SKY(3, 1.62), WIND(620))), (1.3333, mix(HOLD, WIND(720)))),
    moves.stunned(E({}, (-.42, -.22, .92), (12, 0, 0), (.32, -.14, .84)), sway={'cock': 0}),
    moves.claim((-.44, -.34, .80), r, tool=(8, 0, 0)),
    # Home: he leans on it, a hand up to feel where the wind is.
    moves.recall(E({'spine': (-2, 0, 0), 'head': (-14, 0, 0)}, (-.34, -.30, 1.10), (4, 4, 0), (.26, -.36, 1.66)), sway={'cock': 0}),
    moves.death(HOLD, E({}, (-.42, -.30, .82), (24, 0, 0), (.36, -.20, .84)), E({}, (-.42, -.42, 1.10), (82, 0, 0), (.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Emeric', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .08), ('q', .1667), ('w', .2667), ('e', .1667), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
