"""Wat, the Miller (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/wat.py -- <folder for pictures and the game's file> [--film]

The palace mill has had nothing to grind for years, and he will not stop it. A small millstone on a haft, a sack for a
hood with one corner tied up, a full one on his shoulder, and flour in every fold of him.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Quaternion

import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

FLOUR, FLOUR_LIGHT, FLOUR_DARK, SACK, SACK_DARK, STONE, STONE_LIGHT, STONE_DARK, WHEAT, BROWN, BROWN_DARK = '#CFC4A6', '#ECE5D2', '#A3977A', '#BBA67E', '#8E7B58', '#9A9283', '#BDB6A6', '#6A6458', '#C29A4E', '#7A6248', '#54422F'
X, Y = people.GRIP
HEART = 1.52  # the stone's middle, up the haft
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('sack', (.26, .06, 1.36), (.30, .10, 1.62), 'chest')]
LOW, NEAR = ('tool', (X, Y, .50)), ('tool', (X, Y, 1.12))


def model():
    m = hc.Model(seed=83)
    people.legs(m, BROWN, LEATHER_DARK, calf=FLOUR_DARK, thick=1.3)
    people.coat(m, FLOUR_DARK, FLOUR, BROWN_DARK, hem=.52, wide=.35, gap=0, folds=9, waist=.238)
    people.trunk(m, FLOUR_DARK, FLOUR, wide=1.52, deep=1.62)
    for side in (1, -1):
        people.arm(m, side, FLOUR, FLOUR_DARK, SKIN, wide=1.46, bell=.74, fingers=FLOUR_LIGHT, bare='#DDBB9E')
    apron(m)
    people.cape(m, FLOUR, hem=.42, width=.42, flare=.50, folds=7, around=1.32)
    people.mantle(m, FLOUR_DARK, reach=.42, drop=1.09, segs=20, points=.035)
    people.face(m, skin='#DDBB9E', nose=1.6, wide=1.1)
    head(m)
    belt(m)
    sack(m)
    maul(m)
    return m


def apron(m):
    cloth = lambda p: {'chest': 1.0} if p.z > 1.15 else {'spine': 1.0} if p.z > .99 else {'hips': max(0, min(1, (p.z - .5) / .4)), 'skirt_F': max(0, min(1, (.95 - p.z) / .4))}
    m.loft([((0, -.195, 1.22), (.14, 0, 0), (0, .014, 0)), ((0, -.230, 1.08), (.175, 0, 0), (0, .014, 0)), ((0, -.250, .94), (.200, 0, 0), (0, .014, 0)), ((0, -.312, .70), (.225, 0, 0), (0, .014, 0)), ((0, -.372, .44), (.235, 0, 0), (0, .014, 0))], 4, FLOUR_LIGHT, cloth, caps=(True, True))
    for x, z in ((-.10, .62), (.08, .58)):  # two hands wiped there
        m.box((x, -.334 - (.62 - z) * .2, z), (.07, .012, .09), FLOUR_DARK, cloth, turn=(-13, 0, 10 if x > 0 else -10))


def head(m):
    m.upright([(1.505, .155, .155, 0, -.008), (1.445, .160, .165, 0, -.030), (1.375, .115, .135, 0, -.080), (1.35, .05, .07, 0, -.095), (1.44, .09, .09, 0, -.02)], 10, lambda band, a: FLOUR_LIGHT if band != 1 else FLOUR, 'head', arc=(FRONT - 1.35, FRONT + 1.35))
    for s in (-1, 1):  # a moustache as wide as his face
        m.tube([(.008 * s, -.182, 1.495), (.070 * s, -.182, 1.482), (.135 * s, -.150, 1.500), (.160 * s, -.130, 1.530)], [.022, .026, .018, .003], 6, FLOUR_LIGHT, 'head')
        m.box((.054 * s, -.160, 1.628), (.075, .032, .024), FLOUR_LIGHT, 'head', turn=(0, -8 * s, 0))
    # The sack: square at the top, one corner tied up and fallen over.
    arc = (FRONT + .85, FRONT + 2 * math.pi - .85)
    m.upright([(1.36, .175, .165, 0, .02), (1.45, .200, .190, 0, .02), (1.60, .200, .198, 0, .014), (1.72, .185, .185, 0, .010), (1.60, .178, .178, 0, .014), (1.45, .17, .165, 0, .02)], 14, lambda band, a: SACK if band < 3 else SACK_DARK, 'head', arc=arc)
    square = lambda i, a: (1 + .10 * abs(math.sin(2 * a)) * (i in (1, 2)), .035 * math.cos(2 * a) * (i == 2))
    m.upright([(1.655, .182, .186), (1.73, .188, .186), (1.815, .178, .120, 0, .01), (1.850, .150, .030, 0, .015)], 16, lambda band, a: SIDE if band == 0 else SACK, 'head', shape=square, caps=(False, True))
    m.tube([(-.135, .012, 1.815), (-.190, .015, 1.865), (-.215, .015, 1.880)], [.050, .026, .020], 7, SACK, 'head')
    m.tube([(-.198, .015, 1.866), (-.214, .015, 1.876)], .030, 7, WHEAT, 'head')
    m.tube([(-.214, .015, 1.878), (-.265, .015, 1.890), (-.300, .010, 1.850)], [.022, .045, .030], 7, SACK_DARK, 'head')


def belt(m):
    m.upright([(.925, .245, .222), (.935, .258, .236), (.985, .254, .230), (1.0, .235, .21)], 14, BROWN_DARK, 'hips')
    m.box((0, -.238, .960), (.09, .03, .075), IRON, 'hips')
    # A scoop, and three ears of wheat: the last.
    m.tube([(.215, -.135, .96), (.230, -.155, .80)], .016, 5, WOOD, 'hips')
    m.upright([(.68, .02, .02, .235, -.160), (.70, .055, .045, .235, -.160), (.79, .060, .050, .235, -.160), (.785, .045, .035, .235, -.160)], 7, PEWTER, 'hips')
    for dx, lean in ((-.02, -.05), (.0, .0), (.02, .06)):
        x = -.205 + dx
        m.tube([(x, -.165, .93), (x + lean, -.185, 1.07)], .006, 4, WHEAT, 'hips')
        m.tube([(x + lean, -.185, 1.06), (x + lean * 1.4, -.190, 1.11), (x + lean * 1.9, -.194, 1.18)], [.010, .020, .003], 5, WHEAT, 'hips')


def sack(m):
    # Lies over his left shoulder, its neck in front.
    line = [((.335, .335, 1.36), .055, .06), ((.325, .300, 1.42), .165, .140), ((.310, .150, 1.500), .185, .155), ((.300, -.010, 1.505), .165, .140), ((.300, -.130, 1.440), .095, .085), ((.300, -.170, 1.405), .045, .045), ((.302, -.225, 1.365), .080, .070)]
    lumpy = lambda i, a: (1 + .06 * math.sin(3 * a + 2 * i) * (0 < i < 5), 0)
    m.loft([(c, (w, 0, 0), (0, .45 * h, h)) for c, w, h in line], 11, lambda band, a: SIDE if band == 2 else SACK if band % 2 else FLOUR, 'sack', shape=lumpy, caps=(True, True))
    m.ring((.300, -.160, 1.412), .052, .013, WHEAT, 'sack', axis=(0, -.8, -.6), segs=8)
    m.loft([((.303, -.226, 1.366), (.060, 0, 0), (0, .030, .045)), ((.304, -.250, 1.350), (.004, 0, 0), (0, .002, .003))], 7, FLOUR_LIGHT, 'sack')


def maul(m):
    m.tube([(X, Y, .28), (X, Y, .33), (X, Y, .90), (X, Y, 1.80)], [.034, .030, .028, .030], 8, WOOD, 'tool')
    m.tube([(X, Y, .27), (X, Y, .33)], .040, 8, IRON, 'tool')
    for z in (.48, .80):
        m.tube([(X, Y, z - .08), (X, Y, z + .08)], .035, 7, LEATHER, 'tool')
    disc = lambda dx, r0: ((X + dx, Y, HEART), (0, r0, 0), (0, 0, r0))
    m.loft([disc(-.105, .07), disc(-.100, .235), disc(-.075, .270), disc(.075, .270), disc(.100, .235), disc(.105, .07)], 18, lambda band, a: STONE_LIGHT if band in (0, 4) else STONE_DARK if band == 2 else STONE, 'tool', caps=(True, True))
    m.loft([disc(-.015, .275), disc(.015, .275)], 18, IRON, 'tool')
    for s in (-1, 1):
        m.loft([disc(.104 * s, .075), disc(.128 * s, .055)], 8, IRON, 'tool', caps=(True, True))
        m.loft([disc(.128 * s, .032), disc(.140 * s, .012)], 6, LIGHT, 'tool', caps=(True, True))
        for k in range(8):  # its furrows, bent the way it turns
            a = k * math.pi / 4
            p = lambda r0, da: (X + .102 * s, Y + r0 * math.cos(a + da), HEART + r0 * math.sin(a + da))
            m.tube([p(.085, 0), p(.150, .12), p(.222, .34)], [.010, .012, .012], 4, STONE_DARK, 'tool')
    m.box((X, Y, 1.815), (.085, .085, .05), IRON, 'tool', taper=.7)


def held(tip, roll=0, yaw=0):
    """The maul's angles: `tip` degrees over from upright to ahead, `roll` about its own haft, `yaw` to his left."""
    turned = Quaternion((0, 0, 1), math.radians(yaw)) @ Quaternion((1, 0, 0), math.radians(tip)) @ Quaternion((0, 0, 1), math.radians(roll))
    return tuple(math.degrees(a) for a in turned.to_euler('XYZ'))


r = Reach(EXTRA)
BROAD = {'thigh_L': (-6, -7, 0), 'shin_L': (10, 3, 0), 'thigh_R': (-4, 7, 0), 'shin_R': (8, -3, 0), 'at': (0, 0, -.015)}
ON_SACK = (.34, -.27, 1.36)
HOLD = r(mix(BROAD, {'spine': (2, 0, 0), 'chest': (4, 0, 6), 'head': (-4, 0, -6)}), right=(-.54, -.30, .94), tool=held(6, 55, 4), left=ON_SACK)
CARRY = r({'spine': (6, 0, 0), 'chest': (8, 0, 0)}, right=(-.40, -.34, 1.10), tool=held(-46, 40), left=ON_SACK)
BOTH = lambda body, right, tool, left=LOW: r(body, right=right, tool=tool, left=left)
UP = BOTH(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, -18), 'head': (4, 0, 14)}), (-.32, -.10, 1.66), held(-42))
DOWN = BOTH(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (20, 0, 14), 'head': (-20, 0, -8)}), (-.16, -.66, .98), held(108))
BOWLED = BOTH(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (16, 0, 10), 'head': (-30, 0, -6)}), (-.20, -.68, .62), held(98))
MILL = lambda turned, z=1.12: mix(r(mix(BROAD, {'spine': (0, 0, 0), 'chest': (-2, 0, 0), 'head': (-4, 0, 0), 'cape': (26, 0, 0), 'at': (0, 0, .02)}), right=(-.40, -.58, z), tool=held(92, 90), left=(.62, .10, 1.24)), {'root': (0, 0, turned)})
GRIND = lambda roll, z=1.08: BOTH(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 6), 'head': (4, 0, -4)}), (-.18, -.42, z), held(70, roll), left=NEAR)

ALL = [
    moves.idle(HOLD, sway={'sack': 1.5}, glance=10, seconds=3.0),
    moves.run(CARRY, sway={'sack': 3}, seconds=.6667, lean=.6, reach=.85, bob=.045, free_left=False),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: swung back past his knee and let run.
    moves.act('q', (0, HOLD), (.1, BOTH(mix(moves.BACK, {'spine': (10, 0, 0), 'chest': (6, 0, -34), 'head': (-10, 0, 28)}), (-.56, .20, .84), held(196, 0), left=(-.20, -.30, .92))), (.2, BOWLED), (.36, mix(BOWLED, {'chest': (-6, 0, 0)})), (.8, HOLD)),
    # W: a fist on the sack, and the flour over him.
    moves.act('w', (0, r(mix(BROAD, {'spine': (8, 0, 0), 'chest': (10, 0, 6), 'head': (12, 0, 0)}), right=(-.50, -.30, .92), tool=held(8, 55), left=(.16, -.30, 1.52), sack=(24, -14, 0))),
              (.12, r(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (12, 0, 0), 'head': (14, 0, 0), 'at': (0, 0, .07)}), right=(-.48, -.32, .84), tool=held(10, 55), left=(.04, -.34, 1.42), sack=(34, -18, 0))),
              (.36, r(mix(BROAD, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-10, 0, 0)}), right=(-.54, -.24, 1.0), tool=held(4, 55), left=(.46, -.26, 1.20), sack=(-6, 0, 0))), (.8667, HOLD)),
    # E: stone against the palm of it, round and round, till it is sharp.
    moves.act('e', (0, GRIND(0)), (.1, GRIND(110, 1.10)), (.2, GRIND(220)), (.3, GRIND(330, 1.10)), (.4, GRIND(440)), (.5, GRIND(495, 1.10)), (.8667, HOLD)),
    # R: he is the mill.
    moves.act('r', (0, HOLD), (.2, MILL(-60, 1.0)), (.3, MILL(30)), (.4, MILL(140)), (.5, MILL(250)), (.6, MILL(360)), (.7, MILL(470)), (.8, MILL(580)), (.9, MILL(680)), (1.0, MILL(720, 1.0)), (1.4, mix(HOLD, {'root': (0, 0, 720)}))),
    moves.stunned(r({}, right=(-.50, -.22, .80), tool=held(172, 40), left=(.42, -.18, .82)), sway={'sack': 5}),
    moves.claim((-.50, -.34, .64), r, tool=held(4, 50)),
    # Home: he leans on it as on the wall of the mill.
    moves.recall(r({'spine': (6, 0, 0), 'chest': (6, 0, 0), 'head': (12, 0, 0)}, right=(-.14, -.46, 1.02), tool=held(180, 30), left=('tool', (X + .02, Y, .62)))),
    moves.death(HOLD, r({}, right=(-.48, -.26, .84), tool=held(130), left=(.40, -.22, .84)), r({}, right=(-.44, -.42, 1.10), tool=held(74), left=(.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Wat', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .12), ('e', .2), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
