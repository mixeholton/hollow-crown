"""Tibb, the Letter Carrier (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/tibb.py -- <folder for pictures and the game's file> [--film]

A hare out of the margin of the post-master's own book of hours. One bag of letters was sealed the evening the king died;
nobody has told him they need not be brought, and most of those they are for no longer have a door.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import beasts
import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, SIDE
from reach import Reach

FUR, PALE, DARK, INNER, JACKET, JACKET_LIGHT, JACKET_DARK, BREECHES, BAG, BAG_LIGHT, BAG_DARK, BRASS, PAPER, PAPER_DARK, WAX = '#A8845C', '#E2D2B4', '#4C3826', '#C49A84', '#7C4634', '#9A5C44', '#4E2C24', '#8E8468', '#8A5C34', '#A8764A', '#5E3E24', '#C09A50', '#EAE0C8', '#C8BA9A', '#A83A48'
X, Y = people.GRIP
BAGAT = (.250, .020, .930)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('bag', BAGAT, (.270, .010, .620), 'hips')] + beasts.EARS


def model():
    m = hc.Model(seed=311)
    people.legs(m, BREECHES, FUR, thick=1.10, heel=False)
    beasts.paws(m, FUR, DARK, long=1.35, thick=.98)
    for s in (-1, 1):
        m.tube([(.10 * s, -.010, .500), (.10 * s, -.004, .440)], [.078, .070], 8, SIDE, ['shin_L' if s > 0 else 'shin_R'] * 2)
    people.trunk(m, JACKET, JACKET_LIGHT, front=PAPER_DARK, wide=1.14, deep=1.12)
    people.coat(m, JACKET, SIDE, JACKET_DARK, hem=.560, wide=.270, gap=.62, folds=7, waist=.176)
    for side in (1, -1):
        people.arm(m, side, JACKET, SIDE, FUR, wide=1.10, bell=1.16)
    people.mantle(m, JACKET_DARK, reach=.368, drop=1.125, segs=20, points=.05)
    scarf(m)
    beasts.hare(m, FUR, PALE, DARK, INNER)
    cap(m)
    beasts.scut(m, FUR, PALE)
    people.belt(m, LEATHER_DARK, BRASS, z=.955)
    bag(m)
    horn(m)
    cudgel(m)
    return m


def scarf(m):
    m.upright([(1.335, .118, .112), (1.350, .140, .134), (1.395, .134, .128), (1.410, .104, .100)], 14, SIDE, 'chest')
    # Its two ends fly out behind him.
    for s, long in ((-1, 1.0), (1, .8)):
        m.loft([((.040 * s, .120, 1.375), (.032, 0, 0), (0, .010, 0)), ((.060 * s, .180, 1.260), (.050, 0, 0), (0, .010, 0)), ((.080 * s, .235, 1.375 - .30 * long), (.058, 0, 0), (0, .010, 0)), ((.095 * s, .285, 1.375 - .50 * long), (.060, 0, 0), (0, .008, 0))], 5, SIDE, 'cape', caps=(True, True))


def cap(m):
    # A post-boy's round cap between his ears, with the crown's horn on it in brass.
    m.upright([(1.640, .108, .116, 0, -.010), (1.652, .124, .132, 0, -.014), (1.690, .120, .126, 0, -.012), (1.716, .084, .090, 0, -.006), (1.722, .010, .010, 0, -.004)], 14, lambda band, a: SIDE if band < 2 else JACKET, 'head')
    m.loft([((0, -.110, 1.652), (.092, 0, 0), (0, .010, .012)), ((0, -.185, 1.640), (.076, 0, 0), (0, .010, .009)), ((0, -.216, 1.630), (.040, 0, 0), (0, .006, .006))], 8, LEATHER_DARK, 'head', caps=(True, True))
    m.ring((0, -.142, 1.690), .024, .008, BRASS, 'head', axis=(0, 1, .2), segs=9)


def bag(m):
    # As big as he is round; it was full, and it still is.
    x, y, z = BAGAT
    x += .030
    m.loft([((x, y, z - .010), (.070, 0, 0), (0, .150, 0)), ((x + .010, y, z - .060), (.094, 0, 0), (0, .186, 0)), ((x + .016, y, z - .200), (.110, 0, 0), (0, .200, 0)), ((x + .012, y, z - .310), (.094, 0, 0), (0, .180, 0)), ((x + .006, y, z - .340), (.050, 0, 0), (0, .130, 0))], 10,
           lambda band, a: BAG_DARK if band == 3 else BAG if round(a * 3) % 4 else BAG_LIGHT, 'bag', caps=(True, True))
    flap = [((x - .050, y, z + .012), (0, .150, 0), (.008, 0, .010)), ((x + .060, y, z + .018), (0, .176, 0), (.006, 0, .012)), ((x + .122, y, z - .060), (0, .190, 0), (.012, 0, .004)), ((x + .138, y, z - .190), (0, .160, 0), (.010, 0, 0)), ((x + .136, y, z - .215), (0, .110, 0), (.008, 0, 0))]
    m.loft(flap, 6, lambda band, a: SIDE if band > 1 else BAG_LIGHT, 'bag', caps=(True, True))
    m.box((x + .150, y, z - .170), (.016, .060, .060), BRASS, 'bag')
    for k, (dy, dz, lean) in enumerate(((-.120, .050, -16), (-.060, .070, -6), (.010, .062, 8), (.070, .076, -4), (.125, .048, 18))):  # what stands out at the top
        m.box((x - .006 + .014 * (k % 2), y + dy, z + dz), (.012, .090, .110), PAPER if k % 2 else PAPER_DARK, 'bag', turn=(lean, 0, 0))
    m.box((x + .002, y - .062, z + .100), (.016, .026, .026), WAX, 'bag', turn=(-6, 0, 0))
    for y0 in (-1, 1):
        m.tube([(.200, .020 + .080 * y0, .950), (.090, .142 * y0, 1.080), (-.050, .152 * y0, 1.225), (-.115, .090 * y0, 1.312)], .022, 5, BAG_DARK, ['hips', 'spine', 'chest', 'chest'])


def horn(m):
    # A post horn at his right hip.
    c = (-.215, -.060, .880)
    turn = [(c[0] - .012 * math.sin(a), c[1] + .072 * math.cos(a), c[2] + .072 * math.sin(a)) for a in (k * math.pi / 5 for k in range(11))]
    m.tube(turn, .013, 6, BRASS, 'hips')
    m.tube([(c[0], c[1] - .066, c[2] - .030), (c[0] - .004, c[1] - .120, c[2] - .070), (c[0] - .008, c[1] - .170, c[2] - .085), (c[0] - .010, c[1] - .190, c[2] - .088)], [.013, .020, .036, .052], 8, BRASS, 'hips')
    m.tube([(c[0], c[1] + .060, c[2] + .040), (c[0], c[1] + .110, c[2] + .070)], [.012, .015], 5, BRASS, 'hips')


def cudgel(m):
    # What he knocks with: a letter carrier's staff, short, with a brass knob, and the last letter tied to it.
    m.tube([(X, Y, .560), (X, Y, .590), (X, Y, .800), (X, Y, 1.230)], [.018, .024, .021, .026], 7, lambda band, a: BRASS if band < 1 else LEATHER, 'tool', caps=(True, True))
    m.upright([(1.215, .026, .026, X, Y), (1.240, .046, .046, X, Y), (1.285, .054, .054, X, Y), (1.330, .040, .040, X, Y), (1.345, .010, .010, X, Y)], 9, BRASS, 'tool', caps=(True, True))
    m.tube([(X, Y, 1.000), (X, Y, 1.090)], .033, 7, SIDE, 'tool')
    m.box((X + .004, Y + .060, 1.125), (.014, .150, .100), PAPER, 'tool', turn=(18, 0, 0))
    m.box((X + .012, Y + .064, 1.128), (.014, .032, .032), WAX, 'tool', turn=(18, 0, 0))


r = Reach(EXTRA)


def P(body, right, tool, left=None, ears=(0, 0), bag=0, **more):
    """`ears`: how far both lie back, and how far the left one goes off on its own."""
    return mix(r(body, right=right, tool=tool, left=left, **more), {'ear_L': (ears[0] + ears[1], 0, 0), 'ear_R': (ears[0], 0, 0), 'bag': (bag, 0, 0)})


SPRUNG = {'thigh_L': (-24, -5, 0), 'shin_L': (38, 0, 0), 'foot_L': (-14, 0, 0), 'thigh_R': (-12, 5, 0), 'shin_R': (38, 0, 0), 'foot_R': (-24, 0, 0), 'at': (0, 0, -.055), 'spine': (6, 0, 0), 'chest': (4, 0, 0), 'head': (-10, 0, 0)}
HOLD = P(mix(SPRUNG, {'chest': (0, 0, -8), 'head': (0, 0, 10)}), (-.46, -.26, .98), (22, -10, 0), (.40, -.30, .98), (0, -26))
CARRY = P({'spine': (10, 0, 0), 'chest': (6, 0, 0), 'head': (-12, 0, 0)}, (-.46, -.18, 1.00), (60, -12, 0), (.42, -.10, .98), (-46, 0), bag=10)
BLOW = lambda chest, right, tool, ears=(-10, 0), low=0: P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (6, 0, chest), 'head': (-14, 0, -chest * .8), 'at': (0, 0, low)}), right, tool, (.46, -.02, 1.04), ears, 12)
LEAP = {'spine': (22, 0, 0), 'chest': (12, 0, 0), 'head': (-28, 0, 0), 'thigh_L': (-66, 0, 0), 'shin_L': (36, 0, 0), 'thigh_R': (48, 0, 0), 'shin_R': (24, 0, 0), 'foot_R': (30, 0, 0), 'cape': (40, 0, 0), 'skirt_B': (30, 0, 0), 'at': (0, 0, .10)}

ALL = [
    moves.idle(HOLD, glance=26, seconds=2.2, sway={'bag': 3}, veer={'ear_L': 22, 'ear_R': 14}),
    moves.run(CARRY, seconds=.5, lean=1.3, reach=1.25, bob=.075, free_left=False, sway={'ear_L': 10, 'ear_R': 10, 'bag': 12}),
    moves.act('attack', (0, HOLD), (.167, BLOW(-34, (-.50, .04, 1.30), (-34, -20, 0), (8, 0), .03)), (.267, BLOW(24, (-.12, -.60, 1.06), (84, 0, 10), (-28, 0))), (.4, BLOW(36, (.06, -.52, .92), (104, 0, 34), (-10, 0))), (.72, mix(HOLD, {'bag': (-6, 0, 0)})), (1.0667, HOLD)),
    # Q: the whole bag, once round.
    moves.act('q', (0, P(mix(SPRUNG, {'chest': (0, 0, 30), 'head': (0, 0, -20)}), (-.40, -.30, 1.0), (40, 0, 0), (.44, .06, .96), (-10, 0), 20)),
              (.1, mix(P(mix(moves.STEP, {'root': (0, 0, -170), 'chest': (0, 0, -20)}), (-.52, -.10, 1.10), (70, 0, -30), (.56, -.06, 1.10), (-30, 0), 0), {'bag': (0, -66, 0)})),
              (.2, mix(P(mix(moves.STEP, {'root': (0, 0, -330)}), (-.50, -.16, 1.06), (60, 0, -20), (.54, -.14, 1.06), (-20, 0), 0), {'bag': (0, -50, 0)})),
              (.3333, mix(HOLD, {'root': (0, 0, -360), 'bag': (0, -10, 0)})), (.7667, mix(HOLD, {'root': (0, 0, -360)}))),
    # W: he does not like bringing these.
    moves.act('w', (0, P(mix(SPRUNG, {'chest': (0, 0, 26), 'head': (6, 0, -16)}), (-.44, -.24, .98), (24, -10, 0), (.34, -.02, 1.02), (-14, 0))),
              (.1667, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, -26), 'head': (-10, 0, 20)}), (-.50, -.02, 1.0), (30, -20, 0), (.16, -.68, 1.22), (-26, 0), 10)),
              (.3, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, -34), 'head': (-8, 0, 26)}), (-.50, .02, .98), (30, -20, 0), (.02, -.62, 1.10), (6, 0), -4)), (.7333, HOLD)),
    # E: over the hedge.
    moves.act('e', (0, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .04)}), (-.46, -.04, .92), (60, -10, 0), (.44, .06, .92), (-20, 0))), (.0667, P(LEAP, (-.44, -.40, 1.22), (80, -10, 0), (.40, -.46, 1.26), (-60, 0), 34)),
              (.2, P(mix(LEAP, {'at': (0, 0, -.04)}), (-.46, -.30, 1.14), (74, -10, 0), (.42, -.34, 1.16), (-50, 0), 24)), (.3333, P(mix(moves.CROUCH, {'spine': (8, 0, 0), 'at': (0, 0, .05)}), (-.48, -.24, .98), (40, -10, 0), (.44, -.24, .98), (14, 0), -14)), (.7, HOLD)),
    # R: the horn, and then nobody can keep up with him.
    moves.act('r', (0, P(mix(SPRUNG, {'spine': (-8, 0, 0), 'chest': (-10, 0, 0), 'head': (-8, 0, 0)}), (-.10, -.40, 1.42), (70, 0, 10), (.40, -.10, .98), (10, 0))), (.1, P(mix(moves.CROUCH, {'spine': (16, 0, 0), 'head': (-14, 0, 0), 'at': (0, 0, .03)}), (-.50, .02, 1.0), (70, -10, -10), (.46, .04, .94), (-24, 0))),
              (.2, P(mix(LEAP, {'at': (0, 0, .03)}), (-.20, -.66, 1.20), (92, 0, 6), (.46, -.10, 1.10), (-70, 0), 40)), (.4667, P(mix(LEAP, {'at': (0, 0, -.06), 'spine': (-6, 0, 0)}), (-.16, -.62, 1.10), (96, 0, 16), (.46, -.06, 1.06), (-60, 0), 30)),
              (.6667, P(mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (0, 0, 24), 'head': (-4, 0, -18), 'at': (0, 0, .04)}), (.02, -.50, .94), (100, 0, 40), (.44, -.14, 1.0), (16, 0), -14)), (1.2, HOLD)),
    moves.stunned(P({}, (-.42, -.20, .88), (50, 0, 0), (.38, -.18, .88), (-30, 40)), sway={'ear_L': 20, 'ear_R': 14, 'bag': 8}),
    moves.claim((-.46, -.36, .78), r, tool=(30, -8, 0)),
    # Home: he reads the direction on one, turns it over, and puts it back.
    moves.recall(P(mix(SPRUNG, {'thigh_L': (16, 0, 0), 'shin_L': (-26, 0, 0), 'thigh_R': (6, 0, 0), 'shin_R': (-24, 0, 0), 'at': (0, 0, .04), 'head': (18, 0, 0)}), (-.46, -.20, .96), (30, -10, 0), (.06, -.38, 1.16), (0, -20)), sway={'ear_L': 8, 'ear_R': 6, 'bag': 3}),
    moves.death(HOLD, P({}, (-.42, -.28, .84), (50, 0, 0), (.36, -.22, .86), (-40, 0)), P({}, (-.42, -.42, 1.08), (74, 0, 0), (.34, -.40, 1.0), (-50, 0), 20)),
]

if __name__ == '__main__':
    rig, body = people.make('Tibb', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .125), ('attack', .167), ('attack', .267), ('q', .1), ('w', .1667), ('e', .0667), ('r', 0), ('r', .2), ('recall', 0), ('claim', 0), ('death', 1.3)])
