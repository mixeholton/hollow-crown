"""Bram, the Tanner (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/bram.py -- <folder for pictures and the game's file> [--film]

He made leather of whatever the king had killed. A whole raw hide lies over him, the beast's scalp and horns over his own
head and a light behind its empty eyes; before him, in both fists, the two-handled knife that takes the flesh from a skin.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Euler, Quaternion

import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

TAN, TAN_LIGHT, TAN_DARK, BARK, BARK_DARK, RAW, BONE, BONE_DARK, STAIN, SALT = '#A67B4E', '#C49A68', '#7A5836', '#5F452E', '#3E2D20', '#D8C3A0', '#D9CFB4', '#A89C80', '#6E4429', '#EFE9DC'
X, Y = people.GRIP
LONG = .84  # from one fist to the other
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R')]
FAR = ('tool', (X, Y, .80 + LONG))


def model():
    m = hc.Model(seed=61)
    people.legs(m, BARK_DARK, LEATHER_DARK, calf=TAN_DARK, thick=1.3)
    people.coat(m, BARK, TAN_DARK, BARK_DARK, hem=.47, wide=.33, gap=0, folds=8, waist=.225, torn=lambda a: .03 * math.sin(7 * a))
    people.trunk(m, BARK, TAN_DARK, wide=1.48, deep=1.48)
    for side in (1, -1):
        people.arm(m, side, BARK, STAIN, STAIN, wide=1.38, bell=.72, bare='#A06E48')
    apron(m)
    sash(m)
    people.cape(m, TAN, hem=.24, width=.40, flare=.56, folds=6, rise=lambda a: .13 * abs(math.sin(3.5 * a)) - .05, around=1.34)
    people.mantle(m, TAN_DARK, reach=.435, drop=1.07, segs=20, points=.09)
    people.face(m, skin='#C08E6C', nose=1.5, wide=1.08)
    beard(m)
    scalp(m)
    fleece(m)
    bags(m)
    knife(m)
    return m


def apron(m):
    cloth = lambda p: {'chest': 1.0} if p.z > 1.15 else {'spine': 1.0} if p.z > .99 else {'hips': max(0, min(1, (p.z - .5) / .4)), 'skirt_F': max(0, min(1, (.95 - p.z) / .4))}
    m.loft([((0, -.175, 1.24), (.115, 0, 0), (0, .014, 0)), ((0, -.205, 1.08), (.155, 0, 0), (0, .014, 0)), ((0, -.232, .94), (.185, 0, 0), (0, .014, 0)), ((0, -.290, .70), (.205, 0, 0), (0, .014, 0)), ((0, -.350, .43), (.215, 0, 0), (0, .014, 0))], 4, TAN_DARK, cloth, caps=(True, True))
    # Tenterhooks along its breast, points up: what a skin is stretched on.
    for i in range(4):
        x = -.075 + .05 * i
        m.tube([(x, -.208, 1.165), (x, -.222, 1.135), (x, -.236, 1.145), (x, -.236, 1.185)], [.007, .007, .006, .001], 4, PEWTER, 'chest')
    m.box((0, -.200, 1.165), (.20, .022, .022), LEATHER, 'chest')


def sash(m):
    m.upright([(.915, .232, .206), (.925, .250, .224), (1.0, .244, .216), (1.03, .222, .196)], 14, SIDE, 'hips')
    m.box((-.12, -.225, .965), (.085, .055, .10), SIDE, 'hips', turn=(0, 0, -20))
    for dx, z1 in ((-.02, .62), (.05, .68)):
        m.loft([((-.13 + dx, -.245, .94), (.028, 0, 0), (0, .010, 0)), ((-.14 + dx, -.300, .80), (.045, 0, 0), (0, .010, 0)), ((-.145 + dx, -.335, z1), (.050, 0, 0), (0, .010, 0))], 4, SIDE, ['hips', 'skirt_F', 'skirt_F'], caps=(True, True))


def beard(m):
    m.upright([(1.500, .150, .150, 0, -.008), (1.445, .135, .150, 0, -.020), (1.385, .085, .105, 0, -.055), (1.37, .05, .06, 0, -.07), (1.44, .09, .09, 0, -.02)], 9, BARK_DARK, 'head', arc=(FRONT - 1.4, FRONT + 1.4))
    m.box((0, -.166, 1.490), (.115, .030, .026), BARK_DARK, 'head')


def scalp(m):
    # The beast's head over his: its muzzle is the peak of his hood, its ears hang.
    arc = (FRONT + 1.0, FRONT + 2 * math.pi - 1.0)
    m.upright([(1.36, .16, .15, 0, .03), (1.46, .185, .180, 0, .025), (1.60, .195, .195, 0, .016), (1.71, .165, .172, 0, .012), (1.60, .170, .172, 0, .016), (1.46, .155, .15, 0, .025)], 14, lambda band, a: TAN if band < 3 else RAW, 'head', arc=arc,
              shape=lambda i, a: (1 + (.035 if round(a * 14 / (2 * math.pi)) % 2 else 0), 0))
    m.upright([(1.655, .176, .180), (1.72, .160, .172, 0, .0), (1.80, .115, .135, 0, -.005), (1.835, .06, .08, 0, -.005), (1.842, .01, .01, 0, -.005)], 12, lambda band, a: TAN_LIGHT if from_front(a) < .5 else TAN, 'head')
    m.loft([((0, -.105, 1.765), (.095, 0, 0), (0, .026, .056)), ((0, -.190, 1.755), (.074, 0, 0), (0, .016, .046)), ((0, -.280, 1.730), (.060, 0, 0), (0, .010, .034)), ((0, -.300, 1.722), (.042, 0, 0), (0, .006, .022))], 8, lambda band, a: TAN_LIGHT if band < 1 else TAN if band < 2 else TAN_DARK, 'head', caps=(False, True))
    for s in (-1, 1):
        m.box((.026 * s, -.302, 1.730), (.016, .012, .014), BARK_DARK, 'head')
        m.box((.084 * s, -.150, 1.780), (.016, .046, .030), LIGHT, 'head', turn=(18, 0, 10 * s))  # behind its empty eyes
        m.box((.095 * s, -.147, 1.807), (.030, .070, .016), TAN_DARK, 'head', turn=(18, 0, 10 * s))
        m.loft([((.165 * s, -.02, 1.735), (.0, .040, 0), (.012, 0, .012)), ((.235 * s, -.015, 1.695), (0, .052, 0), (.012, 0, .014)), ((.300 * s, -.01, 1.625), (0, .010, 0), (.006, 0, .006))], 5, TAN_DARK, 'head', caps=(True, True))
        horn = [(.11, .005, 1.79), (.215, .005, 1.825), (.310, -.005, 1.870), (.355, -.035, 1.955), (.340, -.080, 2.045)]
        m.tube([(x * s, y, z) for x, y, z in horn], [.052, .046, .038, .026, .003], 7, lambda band, a: BONE_DARK if band == 0 else BONE if band < 3 else BARK_DARK, 'head')
        m.tube([(.135 * s, .005, 1.798), (.160 * s, .005, 1.806)], .056, 7, TAN_DARK, 'head')


def fleece(m):
    # The neck of the hide, thick, and its forelegs knotted on his breast.
    ragged = lambda i, a: (1 + (.10 if round(a * 18 / (2 * math.pi)) % 2 else -.02) * (i in (2, 3)), 0)
    m.upright([(1.435, .125, .125, 0, .01), (1.41, .195, .175, 0, .01), (1.335, .275, .225, 0, .01), (1.265, .300, .235, 0, .01), (1.285, .24, .18, 0, .01)], 18, lambda band, a: TAN_LIGHT if band == 0 else TAN if band < 3 else RAW, people.arms_too, shape=ragged)
    for s in (-1, 1):
        m.tube([(.155 * s, -.185, 1.33), (.085 * s, -.245, 1.27), (.015 * s, -.272, 1.235)], [.050, .040, .034], 6, TAN, 'chest')
        m.tube([(-.010 * s, -.278, 1.235), (.055 * s, -.285, 1.17), (.070 * s, -.285, 1.095)], [.034, .030, .026], 6, TAN, 'chest')
        m.box((.072 * s, -.288, 1.065), (.044, .052, .050), BARK_DARK, 'chest', taper=1.15)  # hooves
    m.tube([(-.085, -.300, 1.245), (.085, -.300, 1.235)], [.012, .009], 5, BONE, 'chest')


def bags(m):
    m.upright([(.72, .04, .04, .255, -.10), (.74, .075, .068, .255, -.10), (.84, .080, .072, .255, -.10), (.90, .040, .038, .250, -.10), (.925, .056, .052, .250, -.10)], 8, RAW, 'hips', caps=(True, False))
    m.upright([(.905, .012, .012, .250, -.10), (.918, .050, .046, .250, -.10)], 8, SALT, 'hips', caps=(True, True))


def knife(m):
    at = lambda z: Y - .030 - .085 * (1 - ((z - .80 - LONG / 2) / .34) ** 2)
    for z0, z1 in ((.705, .885), (.80 + LONG - .085, .80 + LONG + .095)):
        m.tube([(X, Y, z0), (X, Y, (z0 + z1) / 2), (X, Y, z1)], [.024, .030, .024], 7, WOOD, 'tool')
        for z in (z0, z1):
            m.tube([(X, Y, z - .012), (X, Y, z + .012)], .033, 7, IRON, 'tool')
    blade = [.885, .93, 1.02, 1.12, 1.22, 1.32, 1.42, 1.51, 1.555]
    mid = [(X, Y if i in (0, len(blade) - 1) else at(z), z) for i, z in enumerate(blade)]
    deep = [.022, .058, .078, .086, .088, .086, .078, .058, .022]
    m.loft([(p, (.013, 0, 0), (0, d, 0)) for p, d in zip(mid, deep)], 4, '#A6A6A8', 'tool', caps=(True, True))
    m.loft([((p[0], p[1] - d * .80, p[2]), (.0045, 0, 0), (0, d * .42, 0)) for p, d in zip(mid[1:-1], deep[1:-1])], 4, '#D3D3D0', 'tool', caps=(True, True))
    m.loft([((p[0], p[1] + d * .55, p[2]), (.019, 0, 0), (0, d * .22, 0)) for p, d in zip(mid[1:-1], deep[1:-1])], 4, IRON, 'tool', caps=(True, True))


def across(roll=30, tip=0, yaw=0):
    """The knife's angles, held from the right fist over to the left: its edge `roll` degrees below ahead, the far end `tip` lower and `yaw` further back."""
    turned = Quaternion((0, 0, 1), math.radians(yaw)) @ Quaternion((0, 1, 0), math.radians(90 + tip)) @ Quaternion((0, 0, 1), math.radians(roll))
    return tuple(math.degrees(a) for a in turned.to_euler('XYZ'))


r = Reach(EXTRA)
BROAD = {'thigh_L': (-8, -7, 0), 'shin_L': (12, 3, 0), 'thigh_R': (-4, 7, 0), 'shin_R': (10, -3, 0), 'at': (0, 0, -.02)}
BOTH = lambda body, right, tool: r(body, right=right, tool=tool, left=FAR)
HOLD = BOTH(mix(BROAD, {'spine': (4, 0, 0), 'chest': (6, 0, 0), 'head': (-6, 0, 0)}), (-.43, -.38, .97), across(35, 0, 0))
CARRY = BOTH({'spine': (8, 0, 0), 'chest': (10, 0, 0)}, (-.42, -.40, 1.02), across(20, 0, 0))
UP = BOTH(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, -12), 'head': (4, 0, 8)}), (-.42, -.06, 1.82), across(-20, 0, 0))
DOWN = BOTH(mix(moves.STEP, {'spine': (20, 0, 0), 'chest': (20, 0, 10), 'head': (-20, 0, -6)}), (-.40, -.66, .92), across(50, 0, 0))
DRAWN = BOTH(mix(moves.BACK, {'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (-4, 0, 0), 'thigh_L': (-16, 0, 0), 'shin_L': (26, 0, 0), 'shin_R': (20, 0, 0), 'at': (0, .04, -.06)}), (-.42, -.30, 1.14), across(8, 0, 0))
SHOVED = BOTH(mix(moves.STEP, {'spine': (22, 0, 0), 'chest': (16, 0, 0), 'head': (-24, 0, 0), 'thigh_L': (-14, 0, 0), 'shin_L': (16, 0, 0), 'thigh_R': (16, 0, 0), 'at': (0, -.10, -.09)}), (-.42, -.78, .98), across(24, 0, 0))
GROUND = BOTH(mix(moves.CROUCH, {'spine': (34, 0, 0), 'chest': (26, 0, 0), 'head': (-36, 0, 0), 'cape': (10, 0, 0), 'at': (0, -.02, -.05)}), (-.42, -.66, .40), across(74, 0, 0))
SIDE_ARM = dict(right=(-.56, -.20, .94), tool=(150, 0, 0))  # the knife let down in one fist

ALL = [
    moves.idle(HOLD, glance=10, seconds=2.8),
    moves.run(CARRY, seconds=.6667, lean=.7, reach=.85, bob=.045, free_left=False),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: along the beam, as he has scraped ten thousand skins: all his weight behind it, and back.
    moves.act('q', (0, HOLD), (.133, DRAWN), (.267, SHOVED), (.4, mix(SHOVED, {'chest': (2, 0, 0)})), (.6, BOTH(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (-10, 0, 0)}), (-.42, -.42, 1.0), across(40, 0, 0))), (.9, HOLD)),
    # W: salt, by the fistful, rubbed into the hide he has on.
    moves.act('w', (0, r(mix(BROAD, {'chest': (4, 0, -14), 'head': (10, 0, 8)}), left=(.16, -.36, 1.30), **SIDE_ARM)), (.133, r(mix(BROAD, {'chest': (6, 0, -20), 'head': (12, 0, 10)}), left=(-.10, -.36, 1.34), **SIDE_ARM)),
              (.3, r(mix(BROAD, {'chest': (6, 0, -6), 'head': (12, 0, 4)}), left=(.18, -.38, 1.10), **SIDE_ARM)), (.45, r(mix(BROAD, {'chest': (-4, 0, 0), 'head': (-10, 0, 0)}), left=(.44, -.30, 1.10), **SIDE_ARM)), (.8, HOLD)),
    # E: a fistful of hooks, low, along the ground.
    moves.act('e', (0, r(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -26), 'head': (-10, 0, 20)}), left=(.24, -.58, 1.02), **SIDE_ARM)), (.1, r(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, -34), 'head': (-12, 0, 26)}), left=(-.06, -.64, 1.16), **SIDE_ARM)),
              (.34, r(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (8, 0, -34), 'head': (-10, 0, 26)}), left=(-.12, -.58, 1.24), **SIDE_ARM)), (.8, HOLD)),
    # R: the knife into the ground, and everything drawn off it towards him.
    moves.act('r', (0, HOLD), (.233, mix(UP, {'at': (0, 0, .05)})), (.4, GROUND), (.6, mix(GROUND, {'head': (4, 0, 0)})),
              (.85, BOTH(mix(moves.CROUCH, {'spine': (6, 0, 0), 'chest': (4, 0, 0), 'head': (-10, 0, 0), 'at': (0, .05, .03)}), (-.42, -.40, .66), across(60, 0, 0))), (1.3333, HOLD)),
    moves.stunned(r({}, right=(-.50, -.20, .82), tool=(165, 0, 0), left=(.42, -.18, .82))),
    moves.claim((-.50, -.34, .62), r, tool=(98, 0, 10)),
    # Home: the knife stood on its end, his brow to it.
    moves.recall(r({'spine': (4, 0, 0), 'chest': (6, 0, 0), 'head': (16, 0, 0)}, right=(-.10, -.44, .96), tool=(4, 0, 0), left=('tool', (X + .02, Y, .90)))),
    moves.death(HOLD, r({}, right=(-.48, -.26, .84), tool=(130, 0, 0), left=(.40, -.22, .84)), r({}, right=(-.44, -.42, 1.10), tool=(70, 0, 0), left=(.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Bram', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .133), ('q', .267), ('w', .133), ('e', .1), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
