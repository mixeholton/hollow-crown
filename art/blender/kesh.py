"""Kesh, the Turncloak (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/kesh.py -- <folder for pictures and the game's file> [--film]

A pair of tailor's shears taken apart, one half in each fist, and a coat worn inside out: the seams and the sour lining show.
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

MOTH, MOTH_DARK, SOUR, SOUR_DARK, CLOTH, THREAD, STEEL = '#7C7466', '#4B463F', '#8C9A3C', '#5E6A2A', '#5D5348', '#D8CDB0', '#B4B8B8'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('blade', (-X, Y, .80), (-X, Y, 1.10), 'hand_L')]


def model():
    m = hc.Model(seed=13)
    people.legs(m, MOTH_DARK, LEATHER_DARK, calf=THREAD, thick=.88, heel=False)
    ragged = lambda a: .15 * (1 - abs(math.sin(2 * a)) ** .8) * (1 if math.sin(a) < .2 else -.6) + (.05 if int(a * 7) % 2 else 0)
    people.coat(m, SOUR, SOUR_DARK, MOTH_DARK, hem=.42, wide=.33, gap=.46, folds=9, waist=.165, torn=ragged)
    people.trunk(m, SOUR, SOUR_DARK, front=CLOTH, wide=.98)
    for side in (1, -1):
        people.arm(m, side, SOUR, MOTH, LEATHER_DARK, wide=.92, bell=1.12)
    patches(m)
    shoulders(m)
    people.hood(m, MOTH, MOTH_DARK, peak=(.34, 1.70), deep=1.06, gap=.66)
    people.face(m, skin='#3A342F', nose=.8, mouth=None)
    m.upright([(1.43, .13, .135, 0, -.02), (1.50, .152, .162, 0, -.014), (1.55, .150, .165, 0, -.006)], 10, SIDE, 'head', arc=(FRONT - 1.3, FRONT + 1.3))  # a scarf over the mouth: whose, one asks today
    people.belt(m, LEATHER_DARK, None)
    trade(m)
    for side, bone in ((-1, 'tool'), (1, 'blade')):
        half_shears(m, side, bone)
    return m


def patches(m):
    for x, z, lean in ((-.09, 1.17, 8), (.10, 1.08, -12)):  # seams, on the outside where nobody wears them
        m.box((x, -.128, z), (.075, .012, .085), MOTH, 'chest' if z > 1.1 else 'spine', turn=(0, lean, 0))
        for i in (-1, 0, 1):
            m.box((x + .038, -.136, z + i * .026), (.022, .008, .007), THREAD, 'chest' if z > 1.1 else 'spine')
    cloth = lambda p: hc.skirt_weight(p)
    for a, z in ((-2.45, .66), (-.75, .60), (1.1, .62), (2.2, .70), (.2, .68)):
        d = .245 + (.72 - z) * .30
        x, y = d * math.cos(a), d * math.sin(a) + .02
        m.box((x, y, z), (.085, .014, .10), MOTH, cloth, turn=(8, 0, math.degrees(a) + 90))
        for i in (-1, 0, 1):
            m.box((x + .012 * math.cos(a), y + .012 * math.sin(a), z + .05 + .004 * i), (.008, .008, .03), THREAD, cloth, turn=(0, 0, math.degrees(a) + 90 + 20 * i))


def shoulders(m):
    # The diamond: a short cloak in four torn corners, in the cloth of the side it is on for now.
    corner = lambda a: abs(math.cos(2 * (a - FRONT))) ** 1.6
    m.upright([(1.38, .08, .08), (1.355, .165, .14), (1.28, .262, .20), (1.15, .30, .24, 0, .01), (1.06, .32, .265, 0, .02), (1.065, .30, .245, 0, .02), (1.27, .21, .16)], 32,
              lambda band, a: MOTH_DARK if band >= 4 else SIDE, people.arms_too, shape=lambda i, a: (1 + (.34 * corner(a) if i in (3, 4, 5) else 0), (-.20 * corner(a) + (.02 if int(a * 9) % 2 else 0)) if i in (4, 5) else 0))
    m.upright([(1.345, .115, .115), (1.385, .15, .15, 0, .005), (1.42, .135, .135, 0, .012), (1.40, .10, .10, 0, .012)], 12, MOTH, 'neck')


def trade(m):
    # Reels of thread on the belt, a pincushion with the light of a coal in it, and a tape round the neck.
    for i, (x, colour) in enumerate(((.13, THREAD), (.175, SOUR))):
        y = -.115 + .05 * i
        m.tube([(x, y, .90), (x, y, .91)], .03, 8, LEATHER, 'hips')
        m.tube([(x, y, .85), (x, y, .90)], .024, 8, colour, 'hips')
        m.tube([(x, y, .84), (x, y, .85)], .03, 8, LEATHER, 'hips')
    m.upright([(.83, .02, .02, -.17, -.09), (.85, .042, .042, -.17, -.09), (.89, .042, .042, -.17, -.09), (.91, .018, .018, -.17, -.09)], 8, ('#FFFFFF', people.GLOW), 'hips', caps=(True, True))
    for a in range(5):
        c, s = math.cos(a * 1.3), math.sin(a * 1.3)
        m.tube([(-.17 + .03 * c, -.09 + .03 * s, .87), (-.17 + .07 * c, -.09 + .07 * s, .885)], .0045, 3, STEEL, 'hips')
    m.tube([(-.085, -.05, 1.41), (-.105, -.155, 1.27), (-.10, -.145, 1.10), (-.115, -.165, .92), (-.12, -.20, .80)], .011, 4, THREAD, ['chest', 'chest', 'spine', 'hips', 'skirt_F'])


def half_shears(m, side, bone):
    x = X * -side
    # A ring for the fingers, hollow as they are, and a long blade with one edge.
    m.ring((x, Y, .745), .062, .015, IRON, bone, axis=(1, 0, 0), segs=9)
    m.tube([(x, Y, .80), (x, Y, .90)], [.018, .024], 6, IRON, bone)
    m.tube([(x - .022, Y, .925), (x + .022, Y, .925)], .034, 8, PEWTER, bone)
    m.loft([((x, Y, .92), (.012, 0, 0), (0, .034, 0)), ((x, Y - .012, 1.02), (.011, 0, 0), (0, .048, 0)), ((x, Y - .002, 1.28), (.008, 0, 0), (0, .032, 0)), ((x, Y + .022, 1.47), (.002, 0, 0), (0, .003, 0))], 4,
           lambda band, a: STEEL if math.sin(a) > 0 else '#D5D8D6', bone, caps=(True, True))


r = Reach(EXTRA)
LOW = {'thigh_L': (-34, -6, 0), 'shin_L': (46, 0, 0), 'foot_L': (-12, 0, 0), 'thigh_R': (-14, 8, 0), 'shin_R': (48, 0, 0), 'foot_R': (-34, 0, 0), 'at': (0, 0, -.085), 'spine': (12, 0, 0), 'chest': (12, 0, -16), 'head': (-16, 0, 14), 'skirt_F': (-10, 0, 0), 'skirt_B': (8, 0, 0)}
HOLD = r(LOW, right=(-.42, -.20, .84), left=(.38, -.34, .96), tool=(118, 0, -8), blade=(66, 0, 22))
CARRY = r({'spine': (9, 0, 0), 'chest': (10, 0, 0)}, right=(-.40, .20, .92), left=(.40, .20, .92), tool=(140, 0, 14), blade=(140, 0, -14))
FAN = r(mix(moves.BACK, {'spine': (6, 0, 0), 'chest': (0, 0, -30), 'head': (0, 0, 26)}), right=(-.46, .06, 1.28), left=(.34, -.32, 1.02), tool=(20, -30, 0), blade=(80, 0, 20))
CUT = r(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (12, 0, 36), 'head': (-16, 0, -30), 'cape': (12, 0, 0)}), right=(.04, -.56, 1.04), left=(.46, .0, 1.04), tool=(96, 0, 38), blade=(110, 0, -30))
OTHER = r(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (12, 0, -36), 'head': (-16, 0, 30)}), right=(-.46, .0, 1.04), left=(-.04, -.56, 1.08), tool=(110, 0, 30), blade=(96, 0, -38))
OPEN = r(mix(moves.BACK, {'spine': (2, 0, 0), 'chest': (-4, 0, 0), 'at': (0, .02, -.04)}), right=(-.46, -.30, 1.24), left=(.46, -.30, 1.24), tool=(84, 0, -46), blade=(84, 0, 46))
SHUT = r(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (16, 0, 0), 'head': (-20, 0, 0), 'skirt_B': (20, 0, 0), 'at': (0, -.10, -.05)}), right=(-.06, -.62, 1.10), left=(.06, -.62, 1.06), tool=(90, 0, 24), blade=(90, 0, -24))

ALL = [
    moves.idle(HOLD, glance=30, seconds=2.0),
    moves.run(CARRY, seconds=.5333, lean=1.9, reach=1.1, bob=.045, free_left=False),
    moves.act('attack', (0, HOLD), (.167, FAN), (.267, CUT), (.42, mix(CUT, {'chest': (2, 0, 6)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: snip, snip, snip.
    moves.act('q', (0, FAN), (.07, CUT), (.18, OTHER), (.29, CUT), (.38, mix(CUT, {'chest': (2, 0, 5)})), (.7, HOLD)),
    # W: gone low through the smoke, arms over the face.
    moves.act('w', (0, r(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (18, 0, 0)}), right=(-.12, -.40, 1.12), left=(.12, -.40, 1.12), tool=(60, 40, 0), blade=(60, -40, 0))),
              (.07, r(mix(moves.STEP, {'spine': (30, 0, 0), 'chest': (24, 0, 0), 'head': (-30, 0, 0), 'skirt_B': (34, 0, 0), 'skirt_F': (20, 0, 0), 'at': (0, -.06, -.12)}), right=(-.40, .26, .90), left=(.40, .26, .90), tool=(130, 0, 14), blade=(130, 0, -14))),
              (.22, r(mix(moves.STEP, {'spine': (28, 0, 0), 'chest': (22, 0, 0), 'head': (-28, 0, 0), 'skirt_B': (28, 0, 0), 'at': (0, -.06, -.12)}), right=(-.40, .24, .90), left=(.40, .24, .90), tool=(130, 0, 14), blade=(130, 0, -14))), (.55, HOLD)),
    # E: turns the cloak round, and is somebody else.
    moves.act('e', (0, r({'chest': (6, 0, 30), 'head': (10, 0, 0)}, right=(.12, -.34, 1.34), left=(-.12, -.34, 1.24), tool=(20, 50, 0), blade=(20, -50, 0))),
              (.12, r({'chest': (-8, 0, -40), 'head': (-4, 0, 30), 'root': (0, 0, 60), 'skirt_L': (0, -24, 0), 'skirt_R': (0, 24, 0)}, right=(-.50, .06, 1.36), left=(.50, .06, 1.36), tool=(0, -80, 0), blade=(0, 80, 0))),
              (.3, r(mix(moves.CROUCH, {'chest': (16, 0, 0), 'spine': (16, 0, 0), 'head': (10, 0, 0)}), right=(-.10, -.34, 1.06), left=(.10, -.34, 1.06), tool=(30, 40, 0), blade=(30, -40, 0))), (.7, HOLD)),
    # R: both halves through the same hole; the blow at 0.2 of a second.
    moves.act('r', (0, HOLD), (.12, OPEN), (.2, SHUT), (.5, mix(SHUT, {'chest': (3, 0, 0)})), (1.0, HOLD)),
    moves.stunned(r({}, right=(-.40, -.16, .82), left=(.40, -.16, .82), tool=(150, 0, 0), blade=(150, 0, 0))),
    moves.claim((-.40, -.10, .62), r, tool=(100, 0, 0), blade=(140, 0, 0)),
    moves.recall(r({'spine': (6, 0, 0), 'chest': (6, 0, 0), 'head': (12, 0, 0)}, right=(-.10, -.32, 1.14), left=(.10, -.32, 1.14), tool=(12, 34, 0), blade=(12, -34, 0))),
    moves.death(HOLD, r({}, right=(-.40, -.20, .84), left=(.34, -.22, .84), tool=(110, 0, 0), blade=(110, 0, 0)), r({}, right=(-.36, -.42, 1.12), left=(.30, -.38, 1.0), tool=(80, 0, 0), blade=(80, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Kesh', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .18), ('w', .07), ('e', .12), ('r', .12), ('r', .2), ('stunned', 0), ('claim', 0), ('death', 1.3)])
