"""Rook, the Siege Engineer (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/rook.py -- <folder for pictures and the game's file> [--film]

She carries a folding ballista on her back and shoots it over her own head: a square frame that opens to a cross. The crank
in her hand winds it, looses it, and is what she hits it with when it jams.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN_DARK, WOOD
from reach import Reach

OAK, OAK_LIGHT, OAK_DARK, VERD, VERD_DARK, CANVAS, SOOT = '#8A6238', '#A67C4C', '#5A3E22', '#4F9A86', '#2F6457', '#B5A585', '#3A332C'
X, Y = people.GRIP
DECK = 1.98  # how high the trough lies: clear of her cap
HINGE = .13, -.02
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('frame', (0, .22, 1.70), (0, .22, 2.0), 'chest'),
         ('wing_L', (HINGE[0], HINGE[1], DECK), (HINGE[0] + .3, HINGE[1], DECK), 'frame'), ('wing_R', (-HINGE[0], HINGE[1], DECK), (-HINGE[0] - .3, HINGE[1], DECK), 'frame'),
         ('sledge', (0, .30, DECK), (0, .50, DECK), 'frame')]


def model():
    m = hc.Model(seed=29)
    people.legs(m, CANVAS, LEATHER_DARK, calf=LEATHER, thick=1.12)
    people.coat(m, OAK_DARK, SOOT, SOOT, hem=.56, wide=.27, gap=.52, folds=6, waist=.18)
    people.trunk(m, OAK_DARK, LEATHER, front=CANVAS, wide=1.12, deep=1.12)
    for side in (1, -1):
        people.arm(m, side, CANVAS, LEATHER_DARK, SKIN_DARK, wide=1.08, bell=.9, fingers=LEATHER_DARK)
        m.box((.235 * side, 0, 1.335), (.15, .20, .035), VERD, {'chest': .6, 'upper_arm' + ('_L' if side > 0 else '_R'): .4}, turn=(0, 26 * side, 0))
    for s in (-1, 1):  # the harness
        m.tube([(.115 * s, .13, 1.34), (.125 * s, .0, 1.395), (.12 * s, -.125, 1.30), (.10 * s, -.155, 1.10), (.12 * s, -.14, .97)], .022, 5, LEATHER, ['chest', 'chest', 'chest', 'spine', 'hips'])
    m.box((0, -.155, 1.19), (.23, .02, .04), LEATHER, 'chest')
    m.box((0, -.168, 1.19), (.05, .015, .055), PEWTER, 'chest')
    people.mantle(m, SOOT, reach=.325, drop=1.15, segs=16, points=0)
    people.face(m, skin=SKIN_DARK, eyes=None)
    head(m)
    people.belt(m, LEATHER, IRON)
    belongings(m)
    ballista(m)
    crank(m)
    return m


def head(m):
    m.upright([(1.66, .148, .15), (1.57, .168, .166, 0, .012), (1.50, .16, .155, 0, .025), (1.47, .12, .12, 0, .04), (1.64, .13, .13)], 10, SOOT, 'head', arc=(FRONT + 1.0, FRONT + 2 * math.pi - 1.0))
    m.upright([(1.615, .166, .168, 0, .004), (1.65, .172, .174, 0, .004), (1.74, .155, .158, 0, .01), (1.80, .10, .105, 0, .014), (1.825, .02, .02, 0, .014)], 12, lambda band, a: VERD_DARK if band == 0 else VERD, 'head', caps=(False, True))
    m.box((0, -.01, 1.80), (.03, .27, .05), VERD_DARK, 'head')
    for x in (-.17, .17):
        m.box((x, .01, 1.55), (.025, .09, .13), LEATHER, 'head')
    # Goggles; she has seen what comes back when a rope goes.
    m.upright([(1.545, .158, .16), (1.61, .162, .164)], 12, LEATHER_DARK, 'head')
    for x in (-.058, .058):
        m.tube([(x, -.13, 1.578), (x * 1.04, -.195, 1.578)], [.05, .048], 9, IRON, 'head')
        m.tube([(x * 1.04, -.19, 1.578), (x * 1.04, -.200, 1.578)], .036, 9, LIGHT, 'head')


def belongings(m):
    m.box((.205, .0, .87), (.10, .19, .15), LEATHER, 'hips', taper=.92)
    m.box((.21, .0, .955), (.115, .205, .03), LEATHER_DARK, 'hips')
    for i, (dx, dy) in enumerate(((-.02, -.06), (.02, -.02), (-.01, .04))):  # caltrops
        for a in range(3):
            t = a * 1.05 + i
            m.tube([(.21 + dx - .03 * math.cos(t), dy - .03 * math.sin(t), .98), (.21 + dx + .03 * math.cos(t), dy + .03 * math.sin(t), 1.0)], .005, 3, PEWTER, 'hips')
    m.box((-.20, -.02, .86), (.03, .05, .20), IRON, 'hips', turn=(6, 0, 0))
    m.box((-.20, -.03, .965), (.04, .09, .035), PEWTER, 'hips')


def ballista(m):
    beam = lambda a, b, thick, colour, bone: m.tube([a, b], thick, 4, colour, bone)
    # The square on her back: four beams round nothing.
    for s in (-1, 1):
        beam((.26 * s, .24, .96), (.26 * s, .24, 1.66), .036, OAK, 'chest')
        m.box((.26 * s, .24, .96), (.10, .10, .10), VERD, 'chest')
        m.box((.26 * s, .24, 1.66), (.10, .10, .10), VERD, 'chest')
        beam((.26 * s, .24, 1.66), (.075 * s, .22, DECK - .05), .03, OAK, ['chest', 'frame'])
    for z in (.96, 1.66):
        beam((-.26, .24, z), (.26, .24, z), .032, OAK, 'chest')
    beam((-.24, .235, 1.0), (.24, .235, 1.62), .018, OAK_DARK, 'chest')
    beam((.24, .235, 1.0), (-.24, .235, 1.62), .018, OAK_DARK, 'chest')
    # Her side's banner: over the frame like an awning, and down behind on the cape's bone, so that it flies when she runs.
    m.loft([((0, .05, 1.625), (.235, 0, 0), (0, 0, .008)), ((0, .24, 1.715), (.265, 0, 0), (0, .006, .006)), ((0, .345, 1.60), (.265, 0, 0), (0, .008, .003)), ((0, .39, 1.20), (.27, 0, 0), (0, .008, 0)), ((0, .45, .76), (.275, 0, 0), (0, .008, 0)), ((0, .46, .70), (.26, 0, 0), (0, .008, 0))],
           8, lambda band, a: SOOT if band == 4 else SIDE, lambda p: {'chest': max(0, min(1, (p.z - 1.0) / .5)), 'cape': max(0, min(1, (1.5 - p.z) / .5))}, caps=(True, True))
    # Bolts to go on with, between the beams.
    for x in (-.13, -.05, .05, .13):
        m.tube([(x, .285, 1.02), (x, .285, 1.50)], .012, 5, OAK_LIGHT, 'chest')
        m.tube([(x, .285, 1.50), (x, .285, 1.60)], [.024, .003], 4, PEWTER, 'chest')
    # The trough over her head.
    m.box((0, .13, DECK - .03), (.13, .92, .05), OAK, 'frame')
    for s in (-1, 1):
        m.box((.055 * s, .13, DECK + .012), (.022, .92, .045), OAK_LIGHT, 'frame')
        m.box((.115 * s, HINGE[1], DECK), (.11, .15, .15), VERD, 'frame')
        m.tube([(HINGE[0] * s, HINGE[1], DECK - .10), (HINGE[0] * s, HINGE[1], DECK + .11)], .046, 9, VERD_DARK, 'frame')
        # An arm, straight out when it is open; it lies back along the trough else.
        m.tube([(HINGE[0] * s, HINGE[1], DECK), (.34 * s, HINGE[1] + .012, DECK), (.60 * s, HINGE[1] + .045, DECK)], [.036, .030, .020], 6, lambda band, a: OAK if band == 0 else OAK_LIGHT, 'wing_L' if s > 0 else 'wing_R')
        m.box((.60 * s, HINGE[1] + .045, DECK), (.045, .05, .065), VERD, 'wing_L' if s > 0 else 'wing_R')
        m.tube([(.60 * s, HINGE[1] + .06, DECK), (0, .30, DECK + .02)], .0075, 4, CANVAS, ['wing_L' if s > 0 else 'wing_R', 'sledge'])
    m.box((0, .30, DECK + .02), (.075, .05, .055), IRON, 'sledge')
    # The bolt, with the light in its head; and the wheel that winds.
    m.tube([(0, .28, DECK + .035), (0, -.28, DECK + .035)], .015, 6, OAK_LIGHT, 'sledge')
    m.tube([(0, -.27, DECK + .035), (0, -.33, DECK + .035), (0, -.45, DECK + .035)], [.034, .038, .003], 5, LIGHT, 'sledge')
    m.box((0, .24, DECK + .035), (.09, .10, .008), SIDE, 'sledge')
    m.box((0, .24, DECK + .035), (.008, .10, .09), SIDE, 'sledge')
    for s in (-1, 1):
        m.ring((.095 * s, .52, DECK - .02), .085, .014, VERD, 'frame', axis=(1, 0, 0), segs=10)
        for i in range(3):
            c, q = math.cos(i * math.pi / 3), math.sin(i * math.pi / 3)
            m.tube([(.095 * s, .52 - .08 * c, DECK - .02 - .08 * q), (.095 * s, .52 + .08 * c, DECK - .02 + .08 * q)], .008, 4, VERD_DARK, 'frame')
    m.tube([(-.095, .52, DECK - .02), (.095, .52, DECK - .02)], .032, 7, CANVAS, 'frame')


def crank(m):
    m.tube([(X, Y, .70), (X, Y, .92)], .024, 7, WOOD, 'tool')
    m.tube([(X, Y, .92), (X, Y, 1.20), (X, Y - .03, 1.24)], [.018, .018, .02], 6, IRON, 'tool')
    m.tube([(X, Y - .02, 1.24), (X, Y - .17, 1.24)], [.022, .024], 6, IRON, 'tool')
    m.box((X, Y - .20, 1.24), (.075, .07, .075), VERD, 'tool')
    m.box((X, Y - .245, 1.24), (.04, .03, .04), PEWTER, 'tool')
    m.tube([(X, Y, .68), (X, Y, .71)], .033, 7, IRON, 'tool')


r = Reach(EXTRA)
FOLD = 62  # how far back its arms lie when nobody is being shot at
folded = lambda by=1.0, drawn=0: {'wing_L': (0, 0, FOLD * by), 'wing_R': (0, 0, -FOLD * by)}


def shooter(body, wings, right, tool, left=None, tip=0, **more):
    """The pose of her, the ballista level to the ground but for `tip`, its arms `wings` of the way folded."""
    pose = r(body, right=right, tool=tool, left=left, frame=(tip, 0, 0), **more)
    pose.update(folded(wings))
    return pose


STAND = {'spine': (3, 0, 0), 'chest': (4, 0, 0), 'head': (-4, 0, 0), 'thigh_L': (0, -4, 0), 'thigh_R': (0, 4, 0)}
HOLD = shooter(STAND, 1, (-.42, -.20, .84), (30, 0, 0), (.36, -.18, .90))
CARRY = shooter({'spine': (12, 0, 0), 'chest': (12, 0, 0)}, 1.1, (-.40, -.24, .98), (34, 0, 0), (.38, -.10, .96), tip=6)
BRACED = {'thigh_L': (-30, -8, 0), 'shin_L': (40, 0, 0), 'foot_L': (-10, 0, 0), 'thigh_R': (12, 8, 0), 'shin_R': (22, 0, 0), 'foot_R': (6, 0, 0), 'at': (0, .0, -.07)}
COCKED = shooter(mix(BRACED, {'spine': (4, 0, 0), 'chest': (2, 0, 0), 'head': (-2, 0, 0)}), .55, (-.36, -.10, 1.66), (-20, 0, 0), (.36, -.14, 1.62), tip=2)
SHOT = shooter(mix(BRACED, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (-10, 0, 0)}), -.18, (-.24, -.52, 1.22), (70, 0, 0), (.30, -.44, 1.36), tip=6)
KICK = shooter(mix(BRACED, {'spine': (-4, 0, 0), 'chest': (-6, 0, 0), 'head': (4, 0, 0), 'at': (0, .05, -.02)}), .1, (-.28, -.44, 1.18), (66, 0, 0), (.32, -.36, 1.34), tip=-12)
KNEEL = {'thigh_L': (-78, -10, 0), 'shin_L': (84, 0, 0), 'foot_L': (-6, 0, 0), 'thigh_R': (2, 8, 0), 'shin_R': (86, 0, 0), 'foot_R': (0, 0, 0), 'at': (0, .02, -.36), 'skirt_F': (-26, 0, 0), 'skirt_B': (20, 0, 0)}

ALL = [
    moves.idle(HOLD, glance=14),
    moves.run(CARRY, seconds=.6333, reach=.88, bob=.045, lean=.6),
    moves.act('attack', (0, HOLD), (.2, COCKED), (.267, SHOT), (.36, KICK), (.7, HOLD), (1.0667, HOLD)),
    # Q: the heavy bolt: the same, and it nearly has her over.
    moves.act('q', (0, SHOT), (.09, mix(KICK, {'spine': (-7, 0, 0), 'head': (8, 0, 0), 'thigh_L': (-14, 0, 0), 'at': (0, .05, 0)})), (.26, mix(KICK, {'spine': (-4, 0, 0)})), (.48, COCKED), (.85, HOLD)),
    # W: a handful of iron, thrown low and wide.
    moves.act('w', (0, shooter(mix(moves.STEP, {'chest': (4, 0, 30), 'head': (0, 0, -20)}), 1, (-.42, -.16, .88), (30, 0, 0), (.42, .02, .98), tip=4)),
              (.1, shooter(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (10, 0, -28), 'head': (-10, 0, 20)}), 1, (-.44, .06, .94), (30, 0, 0), (.02, -.60, 1.10), tip=4)),
              (.3, shooter(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, -40), 'head': (-8, 0, 28)}), 1, (-.44, .08, .92), (30, 0, 0), (-.14, -.52, 1.14), tip=4)), (.7, HOLD)),
    # E: shot at the ground, and thrown by it.
    moves.act('e', (0, shooter(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (10, 0, 0), 'head': (-10, 0, 0)}), -.18, (-.30, -.46, 1.10), (70, 0, 0), (.32, -.42, 1.10), tip=30)),
              (.1, shooter({'spine': (-14, 0, 0), 'chest': (-14, 0, 0), 'head': (18, 0, 0), 'thigh_L': (-50, 0, 0), 'shin_L': (30, 0, 0), 'thigh_R': (-34, 0, 0), 'shin_R': (40, 0, 0), 'at': (0, .10, .12), 'skirt_F': (-40, 0, 0)}, .2, (-.42, -.34, 1.40), (20, 0, 0), (.44, -.32, 1.40), tip=6)),
              (.3, shooter({'spine': (-8, 0, 0), 'chest': (-8, 0, 0), 'head': (12, 0, 0), 'thigh_L': (-44, 0, 0), 'shin_L': (40, 0, 0), 'thigh_R': (-20, 0, 0), 'shin_R': (40, 0, 0), 'at': (0, .06, .06), 'skirt_F': (-30, 0, 0)}, .8, (-.42, -.30, 1.30), (20, 0, 0), (.44, -.28, 1.30), tip=2)), (.6, HOLD)),
    # R: three turns of the crank and it is a cross; she kneels under it.
    moves.act('r', (0, shooter(STAND, 1, (-.30, .06, 1.70), (-10, 0, 0), (.36, -.10, 1.64))), (.13, shooter(mix(BRACED, {'spine': (4, 0, 0)}), .7, (-.30, -.16, 1.78), (10, 0, 0), (.36, -.10, 1.60))),
              (.27, shooter(mix(KNEEL, {'spine': (4, 0, 0)}), .3, (-.32, .02, 1.36), (-10, 0, 0), (.36, -.14, 1.26))), (.5, shooter(mix(KNEEL, {'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (-8, 0, 0)}), 0, (-.38, -.24, .84), (170, 0, 0), (.34, -.30, 1.18))),
              (1.0, shooter(mix(KNEEL, {'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (-8, 0, 0)}), 0, (-.38, -.24, .84), (170, 0, 0), (.34, -.30, 1.18))), (1.5, HOLD)),
    moves.stunned(mix(HOLD, {'frame': (10, 0, 0)}), sway={'frame': 6}),
    moves.claim((-.42, -.22, .58), r, tool=(80, 0, 0), frame=(8, 0, 0), wing_L=(0, 0, FOLD), wing_R=(0, 0, -FOLD)),
    moves.recall(shooter({'chest': (-2, 0, 0), 'head': (-12, 0, 0)}, 1, (-.36, .02, 1.66), (-10, 0, 0), (.30, -.24, 1.10)), sway={'frame': 2}),
    moves.death(HOLD, shooter({}, 1, (-.42, -.24, .84), (60, 0, 0), (.34, -.20, .84), tip=10), shooter({}, 1.2, (-.38, -.40, 1.10), (70, 0, 0), (.30, -.38, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Rook', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1583), ('attack', .2), ('attack', .267), ('attack', .36), ('w', .1), ('e', .1), ('r', .13), ('r', .5), ('stunned', 0), ('claim', 0), ('death', 1.3)])
