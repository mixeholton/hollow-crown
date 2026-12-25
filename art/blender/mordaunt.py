"""Mordaunt, the Headsman (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/mordaunt.py -- <folder for pictures and the game's file> [--film]

A tall wedge of black leather under a hood, a bone mask, and a broad sword with no point: it was never meant for a fight.
There is a slot down its middle where the weight should be.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE
from reach import Reach

BLACK, BLACK_LIGHT, BLACK_DARK, BONE, BONE_DARK, STEEL, ROPE = '#3A353A', '#524B52', '#232024', '#D9CFB4', '#A2977B', '#A4A8A8', '#B49A6A'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('chain', (.19, -.06, .93), (.21, -.06, .60), 'hips')]


def model():
    m = hc.Model(seed=17)
    people.legs(m, BLACK_DARK, BLACK_DARK, thick=1.12)
    people.coat(m, BLACK, BLACK_DARK, BLACK_DARK, hem=.16, wide=.36, gap=.24, folds=7, waist=.185)
    people.trunk(m, BLACK, BLACK_LIGHT, front=LEATHER_DARK, wide=1.2, deep=1.12)
    for side in (1, -1):
        people.arm(m, side, BLACK_LIGHT, LEATHER_DARK, BLACK_DARK, wide=1.22, bell=1.1)
        s = '_L' if side > 0 else '_R'
        for i, (x, z) in enumerate(((.25, 1.345), (.30, 1.285))):  # leather on leather, sewn with rope
            m.box((x * side, .0, z), (.20, .27 - .02 * i, .035), BLACK_DARK if i else BLACK_LIGHT, {'chest': .7, 'upper_arm' + s: .3}, turn=(0, 24 * side, 0))
    people.mantle(m, BLACK_DARK, reach=.335, drop=1.13, segs=8, points=.10)
    people.cape(m, BLACK_DARK, hem=.13, width=.36, flare=.48, folds=6, rise=lambda a: .10 * abs(math.sin(5 * a)))
    hooded(m)
    stole(m)
    people.belt(m, LEATHER, IRON)
    people.strap(m, LEATHER, side=-1)
    office(m)
    sword(m)
    return m


def stole(m):
    # The one thing on him that says whom he works for today: two bands down the front.
    cloth = lambda p: {'chest': 1.0} if p.z > 1.1 else {'spine': 1.0} if p.z > 1.0 else {'hips': max(0, min(1, (p.z - .4) / .45)), 'skirt_F': max(0, min(1, (.85 - p.z) / .45))}
    for s in (-1, 1):
        m.loft([((.095 * s, -.175, 1.20), (.045, 0, 0), (0, .010, 0)), ((.10 * s, -.185, 1.0), (.048, 0, 0), (0, .010, 0)), ((.115 * s, -.225, .82), (.052, 0, 0), (0, .010, 0)), ((.15 * s, -.305, .50), (.058, 0, 0), (0, .010, 0)), ((.15 * s, -.315, .46), (.052, 0, 0), (0, .010, 0))],
               4, lambda band, a: BONE if band == 3 else SIDE, cloth, caps=(True, True))


def hooded(m):
    # Low and flat on top, sewn from four pieces, and it falls over the shoulders. Never a peak.
    m.upright([(1.33, .235, .215, 0, .02), (1.40, .185, .175, 0, .012), (1.50, .185, .185, 0, .010), (1.62, .19, .195, 0, .010), (1.735, .182, .19, 0, .012), (1.785, .150, .158, 0, .02), (1.79, .08, .09, 0, .025),
               (1.765, .13, .14, 0, .02), (1.62, .172, .178, 0, .010), (1.40, .165, .155, 0, .012), (1.34, .215, .195, 0, .02)], 14, lambda band, a: BLACK_DARK if band >= 6 or band == 4 else BLACK, 'head',
              arc=(FRONT + .60, FRONT + 2 * math.pi - .60))
    m.upright([(1.675, .186, .205, 0, .008), (1.735, .184, .198, 0, .010), (1.785, .150, .158, 0, .02), (1.79, .08, .09, 0, .025)], 5, lambda band, a: BLACK_DARK if band == 1 else BLACK, 'head', arc=(FRONT - .62, FRONT + .62))
    m.upright([(1.786, .09, .10, 0, .025), (1.79, .01, .01, 0, .025)], 10, BLACK, 'head')
    for a in (-2.35, -.79, .79, 2.35):  # its seams
        c, s = math.cos(a), math.sin(a)
        m.tube([(.045 * c, .025 + .05 * s, 1.791), (.142 * c, .019 + .150 * s, 1.788), (.182 * c, .012 + .190 * s, 1.735), (.186 * c, .010 + .194 * s, 1.68)], .009, 4, ROPE, 'head')
    people.face(m, skin=BLACK_DARK, eyes=None, nose=.1, mouth=None)
    # The mask: a smooth face of bone with nobody's features, and light behind its eyes.
    m.upright([(1.40, .05, .065, 0, -.06), (1.43, .088, .10, 0, -.045), (1.50, .118, .14, 0, -.03), (1.58, .132, .152, 0, -.026), (1.66, .128, .146, 0, -.026), (1.725, .09, .11, 0, -.03)], 12, BONE, 'head', arc=(FRONT - 1.05, FRONT + 1.05))
    for x in (-.05, .05):
        m.box((x, -.166, 1.590), (.050, .022, .026), BLACK_DARK, 'head', turn=(0, 14 if x > 0 else -14, 0))
        m.box((x, -.174, 1.588), (.036, .016, .013), LIGHT, 'head', turn=(0, 14 if x > 0 else -14, 0))
    m.box((0, -.180, 1.545), (.018, .03, .11), BONE, 'head', taper=.6)
    for z in (1.475, 1.455):
        m.box((0, -.166 + (1.475 - z) * .6, z), (.055, .012, .007), BONE_DARK, 'head')
    m.box((0, -.150, 1.695), (.012, .03, .06), BONE_DARK, 'head')  # a crack


def office(m):
    # A noose nobody has asked for lately, a whetstone, and the shackle's chain.
    m.ring((-.205, -.05, .80), .065, .013, ROPE, 'hips', axis=(1, .3, 0))
    m.tube([(-.195, -.06, .95), (-.205, -.06, .87)], .021, 6, ROPE, 'hips')
    people.chain(m, [(.20, -.06, .90 - .034 * i) for i in range(8)], 'chain', .022)
    m.ring((.20, -.06, .57), .058, .016, IRON, 'chain', axis=(0, 1, 0), segs=9)
    m.box((.20, -.06, .635), (.04, .035, .035), PEWTER, 'chain')
    m.box((.075, -.155, .865), (.045, .03, .12), PEWTER, 'hips')


def sword(m):
    m.tube([(X, Y, .44), (X, Y, .50)], .04, 8, BONE_DARK, 'tool')
    m.tube([(X, Y, .49), (X, Y, .92)], .023, 7, LEATHER, 'tool')
    m.tube([(X - .17, Y, .935), (X + .17, Y, .935)], .026, 6, BONE_DARK, 'tool')
    for x in (-.17, .17):
        m.tube([(X + x, Y, .92), (X + x, Y, .985)], .02, 6, BONE_DARK, 'tool')
    # Broad, flat and square at the end: two edges with nothing between them, and a line of light far in.
    flat = lambda x0, x1, z0, z1, thick, paint: m.loft([(((x0 + x1) / 2, Y, z0), ((x1 - x0) / 2, 0, 0), (0, thick, 0)), (((x0 + x1) / 2, Y, z1), ((x1 - x0) / 2, 0, 0), (0, thick, 0))], 4, paint, 'tool', caps=(True, True))
    for s in (-1, 1):
        m.loft([((X + s * .072, Y, .95), (.050, 0, 0), (0, .014, 0)), ((X + s * .080, Y, 1.72), (.054, 0, 0), (0, .012, 0))], 4, lambda band, a: STEEL if math.cos(a) * s > 0 else '#7C8182', 'tool', caps=(True, True))
    flat(X - .12, X + .12, .945, 1.05, .016, IRON)
    flat(X - .134, X + .134, 1.66, 1.80, .013, STEEL)
    m.tube([(X, Y, 1.05), (X, Y, 1.66)], .008, 4, LIGHT, 'tool')
    flat(X - .135, X + .135, 1.80, 1.83, .006, '#D5D8D6')


r = Reach(EXTRA)
TALL = {'spine': (-1, 0, 0), 'chest': (2, 0, 0), 'head': (7, 0, 0)}
# The sword behind him, its end on the ground.
HOLD = r(mix(TALL, {'chest': (0, 0, -8), 'head': (0, 0, 8)}), right=(-.44, -.02, .86), tool=(-128, 0, 14), left=(.38, -.14, .82))
CARRY = r({'spine': (9, 0, 0), 'chest': (10, 0, 0)}, right=(-.43, .06, .88), tool=(-122, 0, 12), left=(.40, -.10, .84))
WOUND = r(mix(moves.BACK, {'spine': (0, 0, 0), 'chest': (-4, 0, -46), 'head': (4, 0, 38)}), right=(-.44, .04, 1.16), tool=(-60, -40, 0), left=('tool', (X, Y, .56)))
CLEFT = r(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (12, 0, 34), 'head': (-10, 0, -26), 'cape': (16, 0, 0)}), right=(-.04, -.50, 1.02), tool=(92, 0, 26), left=('tool', (X, Y, .56)))
HIGH = r({'spine': (-8, 0, 0), 'chest': (-14, 0, 0), 'head': (10, 0, 0), 'cape': (12, 0, 0), 'at': (0, .03, .03)}, right=(-.09, -.12, 1.80), tool=(-28, 0, 0), left=('tool', (X, Y, .56)))
FALLEN = r(mix(moves.CROUCH, {'spine': (18, 0, 0), 'chest': (22, 0, 0), 'head': (-10, 0, 0), 'cape': (26, 0, 0)}), right=(-.09, -.56, .66), tool=(100, 0, 0), left=('tool', (X, Y, .56)))
PLANT = lambda body, z=1.12: r(body, right=(-.05, -.36, z), tool=(180, 0, 0), left=(.08, -.36, z + .06))

ALL = [
    moves.idle(HOLD, sway={'chain': 5}, glance=5, seconds=3.0),
    moves.run(CARRY, sway={'chain': 14}, seconds=.7333, lean=.7, reach=.85, bob=.03),
    moves.act('attack', (0, HOLD), (.167, WOUND), (.267, CLEFT), (.45, mix(CLEFT, {'chest': (2, 0, 8)})), (.8, HOLD), (1.0667, HOLD)),
    # Q: level, from one side to the other, and he does not hurry.
    moves.act('q', (0, WOUND), (.09, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 10), 'head': (-8, 0, -4)}), right=(-.22, -.48, 1.08), tool=(90, 0, -20), left=('tool', (X, Y, .56)))),
              (.18, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 52), 'head': (-8, 0, -40), 'cape': (14, 0, 0)}), right=(.14, -.42, 1.08), tool=(90, 0, 66), left=('tool', (X, Y, .56)))),
              (.36, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 56), 'head': (-8, 0, -44)}), right=(.16, -.40, 1.06), tool=(92, 0, 74), left=('tool', (X, Y, .56)))), (.8, HOLD)),
    # W: the shackle thrown from the left hand.
    moves.act('w', (0, r(mix(moves.STEP, {'chest': (0, 0, 26), 'head': (0, 0, -20)}), right=(-.44, .04, .88), tool=(-124, 0, 14), left=(.42, .02, 1.12))),
              (.09, r(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, -30), 'head': (-8, 0, 24), 'chain': (-40, 0, 0), 'cape': (12, 0, 0)}), right=(-.44, .10, .90), tool=(-120, 0, 14), left=(.10, -.60, 1.28))),
              (.35, r(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (2, 0, -20), 'head': (-4, 0, 16), 'chain': (10, 0, 0)}), right=(-.44, .08, .88), tool=(-122, 0, 14), left=(.16, -.44, 1.18))), (.75, HOLD)),
    # E: the sword struck on the ground once: walk.
    moves.act('e', (0, PLANT({'spine': (-4, 0, 0)}, 1.26)), (.08, PLANT({'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (4, 0, 0)}, 1.10)), (.3, PLANT({'spine': (2, 0, 0), 'chest': (2, 0, 0), 'head': (8, 0, 0)}, 1.11)), (.7, HOLD)),
    # R: raised, held, and let fall; the blow at 0.4 of a second.
    moves.act('r', (0, HOLD), (.22, HIGH), (.32, mix(HIGH, {'chest': (-2, 0, 0)})), (.4, FALLEN), (.8, mix(FALLEN, {'chest': (2, 0, 0)})), (1.4, HOLD)),
    moves.stunned(r({}, right=(-.42, -.10, .84), tool=(-150, 0, 0), left=(.36, -.18, .82)), sway={'chain': 14}),
    moves.claim((-.40, -.12, .74), r, tool=(-108, 0, 0)),
    moves.recall(PLANT({'chest': (4, 0, 0), 'head': (16, 0, 0), 'cape': (4, 0, 0)}), sway={'chain': 7}),
    moves.death(HOLD, r({}, right=(-.42, -.20, .86), tool=(-110, 0, 0), left=(.34, -.20, .84)), r({}, right=(-.38, -.42, 1.12), tool=(60, 0, 0), left=(.30, -.38, 1.0)), seconds=1.4),
]

if __name__ == '__main__':
    rig, body = people.make('Mordaunt', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1833), ('attack', .167), ('attack', .267), ('q', .18), ('w', .09), ('e', .08), ('r', .32), ('r', .4), ('stunned', 0), ('claim', 0), ('death', 1.4)])
