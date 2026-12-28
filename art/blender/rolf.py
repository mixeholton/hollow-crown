"""Rolf, the Butcher (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/rolf.py -- <folder for pictures and the game's file> [--film]

There is nothing left in the larder, and he has gone on sharpening. All neck and forearms, a long hide apron, sausages worn
as a soldier wears powder, a cleaver as broad as a shield, and in the other hand the hook they used to hang from.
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

SHIRT, SHIRT_LIGHT, SHIRT_DARK, HIDE, HIDE_LIGHT, STAIN, TROUSER, SKIN, SKIN_DARK, HAIR, STEEL, EDGE, SAUSAGE, SAUSAGE_DARK, CAP, CAP_DARK = '#BDB09E', '#D6CBB8', '#8C8070', '#B79F7C', '#CDB896', '#6B4436', '#5A5048', '#D8A98C', '#B98468', '#4A3A30', '#9AA0A8', '#D8DCE2', '#A4664A', '#7C4834', '#6E6456', '#4C443A'
X, Y = people.GRIP
FIST = (-X, Y, .80)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('hook', FIST, (FIST[0], FIST[1], .45), 'hand_L')]


def model():
    m = hc.Model(seed=109)
    people.legs(m, TROUSER, LEATHER_DARK, calf=LEATHER, thick=1.28)
    people.coat(m, SHIRT_DARK, SHIRT, TROUSER, hem=.66, wide=.30, gap=0, folds=8, waist=.226)
    people.trunk(m, SHIRT, SHIRT_LIGHT, wide=1.56, deep=1.50)
    for side in (1, -1):
        people.arm(m, side, SHIRT, SHIRT_LIGHT, SKIN, wide=1.32, bell=.95, bare=SKIN, top=1.0)
        s = '_L' if side > 0 else '_R'
        # The forearms nobody else has, and the sleeve in a roll above them.
        m.tube([(.312 * side, .012, 1.04), (.335 * side, -.030, .98), (.358 * side, -.075, .905), (.378 * side, -.108, .86)], [.090, .122, .102, .068], 9, SKIN, 'forearm' + s)
        m.tube([(.292 * side, .018, 1.095), (.318 * side, .008, 1.030)], [.118, .122], 9, SHIRT_LIGHT, {'upper_arm' + s: .6, 'forearm' + s: .4})
        m.tube([(.366 * side, -.090, .885), (.378 * side, -.110, .850)], [.088, .080], 8, LEATHER_DARK, 'forearm' + s)
    people.cape(m, HIDE, hem=.56, width=.44, flare=.42, folds=6, around=1.32)
    people.mantle(m, LEATHER_DARK, reach=.405, drop=1.13, segs=18, points=.04)
    head(m)
    apron(m)
    belt(m)
    sausages(m)
    cleaver(m)
    hook(m)
    return m


def head(m):
    m.upright([(1.27, .200, .165, 0, .010), (1.36, .172, .160, 0, .0), (1.44, .150, .152, 0, -.010), (1.50, .14, .14, 0, -.008)], 11, SKIN_DARK, ['chest', 'chest', 'head', 'head'])  # the neck
    people.face(m, skin=SKIN, nose=1.75, wide=1.16, mouth=None)
    m.upright([(1.405, .070, .075, 0, -.070), (1.425, .120, .105, 0, -.062), (1.475, .140, .110, 0, -.055), (1.50, .10, .08, 0, -.05)], 9, SKIN, 'head', caps=(True, True))  # and the jaw
    for s in (-1, 1):
        m.tube([(.006 * s, -.186, 1.502), (.070 * s, -.190, 1.480), (.130 * s, -.165, 1.425), (.142 * s, -.150, 1.355)], [.024, .034, .028, .004], 6, HAIR, 'head')
        m.box((.060 * s, -.165, 1.622), (.082, .036, .026), HAIR, 'head', turn=(0, 14 * s, 0))
        m.tube([(.168 * s, .010, 1.60), (.182 * s, .010, 1.55), (.170 * s, .005, 1.51)], [.018, .026, .014], 5, SKIN_DARK, 'head')
        m.box((.158 * s, .02, 1.635), (.036, .10, .06), HAIR, 'head')
    # A flat cap, pulled forward.
    m.upright([(1.660, .176, .180, 0, .0), (1.690, .184, .190, 0, .0)], 13, SIDE, 'head')
    m.upright([(1.688, .182, .188), (1.715, .236, .240, 0, .005), (1.750, .238, .240, 0, .010), (1.790, .150, .150, 0, .012), (1.796, .01, .01, 0, .012)], 13, lambda band, a: CAP_DARK if band == 0 or round(a * 13 / 6.28) % 4 == 0 else CAP, 'head')
    m.loft([((0, -.150, 1.678), (.145, 0, 0), (0, .016, .010)), ((0, -.250, 1.660), (.110, 0, 0), (0, .012, .008)), ((0, -.290, 1.650), (.03, 0, 0), (0, .004, .004))], 7, CAP_DARK, 'head', caps=(True, True))


CLOTH = lambda p: {'chest': 1.0} if p.z > 1.15 else {'spine': 1.0} if p.z > .99 else {'hips': max(0, min(1, (p.z - .45) / .45)), 'skirt_F': max(0, min(1, (.95 - p.z) / .45))}


def apron(m):
    m.loft([((0, -.190, 1.25), (.140, 0, 0), (0, .014, 0)), ((0, -.222, 1.20), (.165, 0, 0), (0, .014, 0)), ((0, -.232, 1.02), (.205, 0, 0), (0, .014, 0)), ((0, -.252, .90), (.225, 0, 0), (0, .014, 0)), ((0, -.322, .60), (.245, 0, 0), (0, .014, 0)), ((0, -.392, .28), (.250, 0, 0), (0, .014, 0))], 4, HIDE, CLOTH, caps=(True, True))
    m.loft([((0, -.392, .285), (.254, 0, 0), (0, .018, 0)), ((0, -.400, .245), (.250, 0, 0), (0, .018, 0))], 4, HIDE_LIGHT, 'skirt_F', caps=(True, True))
    # Where he wipes the blade; old, and brown.
    for x, z, w, h, lean in ((-.07, .70, .11, .17, 12), (.05, .56, .13, .14, -8), (-.03, .43, .07, .12, 4), (.11, .80, .05, .09, -14)):
        m.box((x, -.309 - (.70 - z) * .22 + (.02 if z > .75 else 0), z), (w, .012, h), STAIN, CLOTH, turn=(-12, 0, lean), taper=.6)


def belt(m):
    m.upright([(.895, .238, .226), (.905, .256, .262), (.965, .252, .258), (.98, .232, .22)], 14, LEATHER_DARK, 'hips')
    m.box((0, -.268, .935), (.085, .03, .075), IRON, 'hips')
    # Knives in a block at one hip, a steel at the other.
    m.box((.245, -.080, .85), (.085, .15, .17), WOOD, 'hips', turn=(6, 0, 8))
    for k in range(3):
        y = -.125 + .045 * k
        m.tube([(.245, y, .93), (.243, y - .005, 1.02)], .013, 5, LEATHER_DARK, 'hips')
    m.tube([(-.248, -.060, .95), (-.262, -.070, .62)], [.013, .008], 6, PEWTER, 'hips')
    m.ring((-.248, -.060, .965), .024, .007, IRON, 'hips', axis=(0, 1, 0), segs=7)


def sausages(m):
    # From his right shoulder to the left hip and round behind.
    front = [(-.205, -.075, 1.375), (-.165, -.225, 1.285), (-.085, -.268, 1.195), (.005, -.272, 1.115), (.095, -.268, 1.045), (.180, -.225, .985)]
    behind = [(-.205, -.075, 1.375), (-.150, .175, 1.330), (-.040, .235, 1.215)]
    for line in (front, behind):
        for i in range(len(line) - 1):
            a, b = hc.Vector(line[i]), hc.Vector(line[i + 1])
            at = lambda k: a + (b - a) * k + hc.Vector((0, -.012 if line is front else .012, -.014)) * math.sin(math.pi * k)
            m.tube([at(.02), at(.16), at(.50), at(.84), at(.98)], [.008, .034, .040, .034, .008], 7, SAUSAGE if i % 2 else SAUSAGE_DARK, 'chest' if a.z > 1.18 else 'spine')


def cleaver(m):
    m.tube([(X, Y, .64), (X, Y, .67), (X, Y, .80), (X, Y, .97)], [.030, .036, .029, .034], 8, WOOD, 'tool')
    m.tube([(X, Y, .665), (X, Y, .715)], .040, 8, SIDE, 'tool')
    m.tube([(X, Y, .92), (X, Y, .985)], .041, 8, IRON, 'tool')
    back, edge = Y + .085, Y - .300
    people.slab(m, [(back, .985), (back + .015, 1.10), (back + .015, 1.50), (back - .03, 1.545), (edge + .02, 1.520), (edge, 1.49), (edge, 1.045), (edge + .06, .985)], X, .034, STEEL, 'tool')
    m.loft([((X, edge + .004, 1.045), (.017, 0, 0), (0, 0, .001)), ((X, edge + .004, 1.49), (.017, 0, 0), (0, 0, .001))], 4, STEEL, 'tool')
    for s in (-1, 1):  # ground on both faces
        ids = [m._vert(p, 'tool') for p in ((X + .0172 * s, edge, 1.045), (X, edge - .075, 1.030), (X, edge - .075, 1.500), (X + .0172 * s, edge, 1.49))]
        m._face(ids if s < 0 else ids[::-1], EDGE)
        m.box((X + .019 * s, Y - .02, 1.42), (.008, .15, .022), SIDE, 'tool')
        # The hole to hang it by, and what is behind it.
        disc = lambda dx, r0: ((X + dx * s, back - .055, 1.475), (0, r0, 0), (0, 0, r0))
        m.loft([disc(.015, .036), disc(.022, .032), disc(.022, .024)], 9, IRON, 'tool')
        m.loft([disc(.019, .025), disc(.0195, .003)], 9, LIGHT, 'tool')
    ends = [m._vert(p, 'tool') for z in (1.04, 1.495) for p in ((X - .017, edge, z), (X + .017, edge, z), (X, edge - .075, z))]
    m._face([ends[0], ends[1], ends[2]], EDGE)
    m._face([ends[5], ends[4], ends[3]], EDGE)


def hook(m):
    x, y, _ = FIST
    m.tube([(x - .055, y, .80), (x + .055, y, .80)], .020, 6, WOOD, 'hook')
    people.chain(m, [(x, y, .765 - .034 * i) for i in range(7)], 'hook', size=.024)
    m.tube([(x, y, .545), (x, y, .47), (x, y - .030, .400), (x, y - .100, .375), (x, y - .165, .410), (x, y - .180, .480), (x, y - .165, .530)], [.013, .018, .020, .020, .018, .013, .002], 6, PEWTER, 'hook')
    m.tube([(x, y, .50), (x, y, .455)], .026, 6, SIDE, 'hook')


r = Reach(EXTRA)
BROAD = {'thigh_L': (-8, -7, 0), 'shin_L': (12, 3, 0), 'thigh_R': (-4, 7, 0), 'shin_R': (8, -3, 0), 'at': (0, 0, -.015)}
B = lambda body, right, tool, left, hook=(0, 0, 0), **more: r(body, right=right, tool=tool, left=left, hook=hook, **more)
HOLD = B(mix(BROAD, {'spine': (4, 0, 0), 'chest': (6, 0, 6), 'head': (-8, 0, -6)}), (-.56, -.26, .94), (62, -24, 56), (.50, -.22, .98))
CARRY = B({'spine': (10, 0, 0), 'chest': (8, 0, 0)}, (-.48, -.16, .96), (96, 0, 0), (.46, -.22, 1.0), (20, 0, 0))
UP = B(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-8, 0, -26), 'head': (2, 0, 22)}), (-.42, .00, 1.64), (-50, 0, 0), (.40, -.42, 1.12), (-10, 0, 0))
DOWN = B(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (18, 0, 22), 'head': (-20, 0, -16)}), (-.14, -.62, 1.00), (100, 0, 0), (.52, -.02, 1.04), (24, 0, 0))
WIDE = lambda yaw, right: B(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (10, 0, yaw * .5), 'head': (-14, 0, -yaw * .4)}), right, (92, 90, yaw), (.54, .02, 1.12), (20, -14, 0))
CAST = B(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, -34), 'head': (-16, 0, 28)}), (-.54, .06, 1.10), (30, -20, 0), (.10, -.66, 1.26), (-84, 0, 0))
DRAGGED = B(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-6, 0, 22), 'head': (-2, 0, -20), 'at': (0, .05, -.03)}), (-.46, -.10, 1.50), (-20, 0, 0), (.48, -.02, 1.16), (-66, 0, 0))

ALL = [
    moves.idle(HOLD, sway={'hook': 9}, glance=14, seconds=2.8),
    moves.run(CARRY, sway={'hook': 14}, seconds=.6, lean=.9, reach=.95, bob=.045, free_left=False),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: across, as one parts a side.
    moves.act('q', (0, HOLD), (.1, WIDE(-80, (-.60, .00, 1.22))), (.2, WIDE(20, (-.16, -.64, 1.10))), (.3, WIDE(78, (.12, -.54, 1.04))), (.8, HOLD)),
    # W: the apron pulled straight, a slap of the flat on it.
    moves.act('w', (0, B(mix(BROAD, {'spine': (10, 0, 0), 'chest': (8, 0, 0), 'head': (8, 0, 0)}), (-.30, -.44, .98), (60, 0, 0), (.22, -.44, .94))), (.13, B(mix(BROAD, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-10, 0, 0)}), (-.10, -.46, 1.10), (30, 0, 50), (.44, -.32, 1.14), (-12, 0, 0))),
              (.32, B(mix(BROAD, {'spine': (-2, 0, 0), 'chest': (-6, 0, 0), 'head': (-10, 0, 0)}), (-.56, -.26, 1.18), (10, -20, 0), (.54, -.24, 1.12))), (.8, HOLD)),
    # E: head down, after them.
    moves.act('e', (0, B(mix(moves.STEP, {'spine': (26, 0, 0), 'chest': (20, 0, -10), 'head': (-34, 0, 8), 'thigh_L': (-26, 0, 0), 'thigh_R': (18, 0, 0)}), (-.52, .10, 1.10), (80, 0, 0), (.40, -.50, 1.04), (50, 0, 0))),
              (.14, B(mix(moves.STEP, {'spine': (28, 0, 0), 'chest': (20, 0, 12), 'head': (-36, 0, -10), 'thigh_L': (30, 0, 0), 'thigh_R': (-40, 0, 0), 'shin_R': (30, 0, 0)}), (-.44, -.24, 1.30), (10, 0, 0), (.48, -.10, 1.0), (60, 0, 0))),
              (.3, B(mix(moves.CROUCH, {'spine': (16, 0, 0), 'chest': (12, 0, 0), 'head': (-22, 0, 0), 'at': (0, 0, .06)}), (-.46, -.36, 1.10), (40, 0, 0), (.52, -.16, .96), (10, 0, 0))), (.6667, HOLD)),
    # R: on the hook, and to him.
    moves.act('r', (0, HOLD), (.2, B(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-4, 0, 34), 'head': (0, 0, -30)}), (-.40, -.40, 1.10), (30, 0, 0), (.52, .16, 1.42), (70, 0, 0))), (.3667, CAST), (.5, CAST), (.7, DRAGGED), (.85, DOWN), (1.05, DOWN), (1.4, HOLD)),
    moves.stunned(B({}, (-.46, -.20, .84), (150, 0, 0), (.42, -.16, .92)), sway={'hook': 14}),
    moves.claim((-.48, -.34, .70), r, tool=(20, -10, 0)),
    # Home: a thumb along the edge.
    moves.recall(B({'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (16, 0, 0)}, (-.24, -.44, 1.06), (30, 0, 30), (.18, -.50, 1.24)), sway={'hook': 8}),
    moves.death(HOLD, B({}, (-.44, -.26, .84), (120, 0, 0), (.40, -.22, .84)), B({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), (-70, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Rolf', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .2), ('w', .13), ('e', .14), ('r', .367), ('r', .7), ('recall', 0), ('claim', 0), ('death', 1.3)])
