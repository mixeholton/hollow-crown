"""Rafe, the Knife-grinder (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/rafe.py -- <folder for pictures and the game's file> [--film]

He went from door to door until there was one door left. The stone and its frame ride on his back and turn as he goes; the
knives nobody came back for are across his chest, and whichever he holds was ground this minute: it still glows.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

VEST, VEST_LIGHT, VEST_DARK, SHIRT, SHIRT_DARK, BREECH, STONE, STONE_LIGHT, STONE_DARK, STEEL, BEARD, CLOTH, WOOD_DARK = '#7A6644', '#A08A5E', '#4E4028', '#CDBFA2', '#A39678', '#5C5044', '#A9A396', '#C6C0B2', '#7E786C', '#C8CED4', '#8A6242', '#A85E3C', '#4C3624'
X, Y = people.GRIP
HUB = (0, .455, 1.215)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('wheel', HUB, (0, HUB[1], HUB[2] + .20), 'chest')]


def model():
    m = hc.Model(seed=127)
    people.legs(m, BREECH, LEATHER_DARK, calf=SHIRT_DARK, thick=1.0)
    people.coat(m, VEST, SIDE, VEST_DARK, hem=.50, wide=.27, gap=.46, folds=8, waist=.165)
    people.trunk(m, VEST, VEST_LIGHT, front=SHIRT, wide=1.04)
    for side in (1, -1):
        people.arm(m, side, SHIRT, SHIRT_DARK, SKIN, wide=1.12, bell=.80, bare=LEATHER, fingers=LEATHER_DARK, top=.95)
    people.mantle(m, VEST_DARK, reach=.335, drop=1.12, segs=20, points=.05)
    head(m)
    frame(m)
    wheel(m)
    knives(m)
    sash(m)
    knife(m, (X, Y, .80), (0, 0, 1), 'tool', 1.0, held=True)
    return m


def head(m):
    people.face(m, nose=1.45, mouth=None)
    m.upright([(1.285, .010, .010, 0, -.175), (1.350, .050, .036, 0, -.150), (1.425, .098, .070, 0, -.110), (1.485, .132, .088, 0, -.076), (1.560, .150, .092, 0, -.045), (1.575, .140, .08, 0, -.04)], 9, BEARD, 'head', caps=(True, True))
    for s in (-1, 1):
        m.tube([(.004 * s, -.184, 1.500), (.050 * s, -.184, 1.480), (.082 * s, -.172, 1.425)], [.018, .022, .004], 5, VEST_DARK, 'head')
        m.box((.055 * s, -.160, 1.606), (.068, .028, .022), BEARD, 'head', turn=(0, 8 * s, 0))
        m.ring((.155 * s, -.005, 1.515), .018, .005, PEWTER, 'head', axis=(1, 0, 0), segs=7)
    # A kerchief, knotted behind, and its two ends.
    m.upright([(1.630, .158, .164), (1.665, .163, .170), (1.735, .135, .142, 0, .010), (1.785, .075, .082, 0, .020), (1.800, .01, .01, 0, .022)], 12, SIDE, 'head')
    m.upright([(1.622, .160, .166), (1.650, .166, .172)], 12, CLOTH, 'head')
    m.box((0, .176, 1.640), (.055, .045, .050), CLOTH, 'head')
    for s in (-1, 1):
        m.loft([((.015 * s, .185, 1.640), (.016, 0, 0), (0, .006, 0)), ((.060 * s, .215, 1.560), (.036, 0, 0), (0, .008, 0)), ((.080 * s, .205, 1.480), (.024, 0, 0), (0, .006, 0))], 4, SIDE, 'head', caps=(True, True))


def frame(m):
    # Two uprights and two stays carry the axle; a trough below catches the water, a can above lets it drip.
    x, y, z = HUB
    for s in (-1, 1):
        m.tube([(.135 * s, .165, .74), (.135 * s, .185, 1.40)], .021, 6, WOOD, 'chest')
        m.tube([(.135 * s, .180, 1.34), (.135 * s, y, z)], .019, 6, WOOD, 'chest')
        m.tube([(.135 * s, .170, .80), (.135 * s, y, z)], .019, 6, WOOD, 'chest')
        m.box((.135 * s, y, z), (.045, .085, .085), WOOD_DARK, 'chest')
        m.tube([(.115 * s, .165, 1.36), (.115 * s, .02, 1.40), (.115 * s, -.115, 1.325)], .018, 5, LEATHER_DARK, 'chest')
        # The boards at either side, in his colours: who follows him sees whose he is.
        people.slab(m, [(.190, .800), (.200, 1.330), (.300, 1.290), (.400, 1.215), (.300, .960)], .160 * s, .018, SIDE, 'chest')
    m.box((0, .185, 1.375), (.36, .045, .045), WOOD, 'chest')
    m.box((0, .175, .77), (.36, .045, .045), WOOD, 'chest')
    m.box((0, .335, .775), (.245, .30, .10), WOOD_DARK, 'chest')
    m.box((0, .335, .780), (.262, .315, .035), SIDE, 'chest')
    m.box((0, .335, .828), (.205, .26, .012), '#6C8A92', 'chest')
    m.tube([(0, .185, 1.38), (0, .215, 1.62)], .016, 5, IRON, 'chest')
    m.upright([(1.615, .050, .050, 0, .270), (1.735, .062, .062, 0, .270), (1.745, .066, .066, 0, .270), (1.735, .050, .050, 0, .270), (1.70, .01, .01, 0, .270)], 9, PEWTER, 'chest', caps=(True, False))
    m.tube([(0, .320, 1.635), (0, .375, 1.620), (0, .395, 1.595)], [.013, .011, .008], 5, PEWTER, 'chest')


def wheel(m):
    x, y, z = HUB
    disc = lambda dx, r0: ((x + dx, y, z), (0, r0, 0), (0, 0, r0))
    # One wedge is lighter and the rim is chipped: so it is seen to turn.
    m.loft([disc(-.050, .060), disc(-.062, .100), disc(-.058, .325), disc(-.042, .345), disc(.042, .345), disc(.058, .325), disc(.062, .100), disc(.050, .060)], 20,
           lambda band, a: STONE_DARK if band in (0, 6) else STONE_LIGHT if round(a * 20 / 6.2832) % 10 in (0, 1) else STONE_DARK if round(a * 20 / 6.2832) % 10 == 5 else STONE, 'wheel')
    m.tube([(-.185, y, z), (.215, y, z)], .020, 6, IRON, 'wheel')
    m.tube([(.205, y, z), (.205, y, z - .135)], .015, 5, IRON, 'wheel')
    m.tube([(.200, y, z - .130), (.285, y, z - .130)], .020, 6, WOOD, 'wheel')


def knife(m, at, way, bone, size, held=False):
    p, w = hc.Vector(at), hc.Vector(way).normalized()
    k = size
    m.tube([p - w * .085 * k, p - w * .070 * k, p + w * .060 * k], [.020 * k, .025 * k, .019 * k], 6, SIDE if held else WOOD_DARK, bone)
    m.tube([p + w * .055 * k, p + w * .078 * k], .027 * k, 6, IRON, bone)
    if not held:
        m.tube([p + w * .075 * k, p + w * .12 * k, p + w * .27 * k], [.019 * k, .024 * k, .001], 4, STEEL, bone)
        return
    x, y, z = at
    people.slab(m, [(y + .030, z + .070), (y + .034, z + .42), (y + .020, z + .54), (y - .045, z + .66), (y - .085, z + .50), (y - .085, z + .16), (y - .055, z + .075)], x, .020, STEEL, bone)
    people.slab(m, [(y - .086, z + .15), (y - .086, z + .50), (y - .046, z + .665), (y - .068, z + .655), (y - .108, z + .50), (y - .106, z + .15)], x, .012, LIGHT, bone)  # fresh from the stone


def knives(m):
    # A bandolier from his right shoulder to the left hip.
    m.tube([(-.150, -.045, 1.385), (-.125, -.165, 1.325), (-.045, -.262, 1.205), (.055, -.262, 1.075), (.160, -.150, .970)], .026, 4, LEATHER, ['chest', 'chest', 'chest', 'spine', 'hips'])
    for i in range(5):
        t = i / 4
        knife(m, (-.130 + .240 * t, -.262 - .030 * math.sin(math.pi * t) + .030 * t, 1.300 - .225 * t), (.28, -.02, -1), 'chest' if t < .6 else 'spine', .62)


def sash(m):
    m.upright([(.905, .160, .135), (.915, .176, .152), (.975, .172, .146), (.99, .150, .125)], 12, CLOTH, 'hips')
    m.loft([((-.150, -.095, .95), (.032, 0, 0), (0, .014, 0)), ((-.185, -.140, .80), (.048, 0, 0), (0, .012, 0)), ((-.195, -.175, .64), (.042, 0, 0), (0, .010, 0))], 5, CLOTH, {'hips': .6, 'skirt_F': .4}, caps=(True, True))
    m.box((.185, -.050, .90), (.06, .10, .11), LEATHER_DARK, 'hips', turn=(0, 0, 8))
    m.box((.190, -.052, .955), (.036, .070, .05), STONE_LIGHT, 'hips', turn=(0, 0, 8))


r = Reach(EXTRA)
F = lambda body, right, tool, left=None, **more: r(body, right=right, tool=tool, left=left, **more)
SPIN = lambda turned: {'wheel': (turned, 0, 0)}
STAND = {'thigh_L': (-8, -5, 0), 'shin_L': (12, 2, 0), 'thigh_R': (2, 5, 0), 'shin_R': (6, -2, 0), 'at': (0, 0, -.012)}
HOLD = F(mix(STAND, {'spine': (4, 0, 0), 'chest': (4, 0, -8), 'head': (-6, 0, 8)}), (-.42, -.34, 1.06), (48, 0, 38), (.34, -.28, 1.02))
CARRY = F({'spine': (8, 0, 0), 'chest': (4, 0, 0)}, (-.42, -.20, 1.00), (78, 0, 10))
BACK = F(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -34), 'head': (0, 0, 28)}), (-.46, .10, 1.58), (-46, 0, 0), (.20, -.52, 1.26))
THROW = F(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (12, 0, 30), 'head': (-14, 0, -24)}), (-.10, -.64, 1.26), (84, 0, 0), (.44, .06, 1.02))
WHET = lambda along: F(mix(STAND, {'spine': (8, 0, 0), 'chest': (6, 0, 0), 'head': (16, 0, 0)}), (-.24, -.46, 1.06), (24, 0, 60), ('tool', (X, Y - .06, along)))
GREAT = lambda up, bend: F(mix(STAND, {'spine': (-4, 0, 0), 'chest': (-6, 0, bend), 'head': (0, 0, -bend)}), (-.34, .04, up), (-124, 0, 10), (.42, -.36, 1.16))

ALL = [
    moves.idle(HOLD, glance=12, seconds=2.6, turns={'wheel': (1, 0, 0)}),
    moves.run(CARRY, seconds=.5667, lean=.8, reach=1.0, turns={'wheel': (1, 0, 0)}),
    moves.act('attack', (0, HOLD), (.167, mix(BACK, SPIN(60))), (.267, mix(THROW, SPIN(150))), (.40, mix(THROW, {'chest': (3, 0, 4)}, SPIN(230))), (.75, mix(HOLD, SPIN(330))), (1.0667, mix(HOLD, SPIN(360)))),
    # Q: one that goes through.
    moves.act('q', (0, HOLD), (.1, mix(F(mix(moves.BACK, {'spine': (0, 0, 0), 'chest': (0, 0, -52), 'head': (0, 0, 42)}), (-.52, .16, 1.24), (88, 0, -70), (.12, -.56, 1.22)), SPIN(80))),
              (.2, mix(F(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (8, 0, 36), 'head': (-14, 0, -30)}), (-.16, -.66, 1.20), (88, 0, 10), (.46, .10, 1.06)), SPIN(180))), (.35, mix(F(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (8, 0, 44), 'head': (-14, 0, -38)}), (.0, -.62, 1.16), (88, 0, 34), (.46, .10, 1.06)), SPIN(270))), (.8, mix(HOLD, SPIN(360)))),
    # W: three strokes along the edge.
    moves.act('w', (0, WHET(.98)), (.1, WHET(1.28)), (.2, WHET(1.00)), (.3, WHET(1.32)), (.4, WHET(1.02)), (.5, WHET(1.34)), (.8, HOLD)),
    # E: struck off the stone, into their faces.
    moves.act('e', (0, HOLD), (.0667, mix(F(mix(moves.BACK, {'spine': (2, 0, 0), 'chest': (2, 0, -40), 'head': (0, 0, 34)}), (-.50, .06, .92), (110, 0, -50), (.24, -.46, 1.10)), SPIN(90))),
              (.1667, mix(F(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, 36), 'head': (-10, 0, -30)}), (-.02, -.60, 1.44), (54, 0, 30), (.46, .04, 1.06)), SPIN(220))), (.3, mix(F(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (2, 0, 44), 'head': (-8, 0, -36)}), (.10, -.50, 1.54), (30, 0, 40), (.46, .04, 1.06)), SPIN(330))), (.7, mix(HOLD, SPIN(360)))),
    # R: over the shoulder and onto the great stone.
    moves.act('r', (0, mix(GREAT(1.50, -10), SPIN(0))), (.12, mix(GREAT(1.44, -14), SPIN(130))), (.24, mix(GREAT(1.48, -10), SPIN(270))), (.36, mix(GREAT(1.43, -14), SPIN(410))), (.48, mix(GREAT(1.48, -10), SPIN(550))), (.60, mix(GREAT(1.44, -14), SPIN(690))),
              (.78, mix(F(mix(STAND, {'spine': (-4, 0, 0), 'chest': (-6, 0, 10), 'head': (-6, 0, -8)}), (-.34, -.34, 1.70), (10, 0, 40), (.44, -.20, 1.10)), SPIN(850))), (1.0, mix(F(mix(STAND, {'spine': (-4, 0, 0), 'chest': (-6, 0, 10), 'head': (-6, 0, -8)}), (-.34, -.34, 1.70), (10, 0, 40), (.44, -.20, 1.10)), SPIN(970))), (1.3333, mix(HOLD, SPIN(1080)))),
    moves.stunned(F({}, (-.42, -.18, .84), (120, 0, 0), (.38, -.14, .84))),
    moves.claim((-.46, -.36, .60), r, tool=(70, 0, 20)),
    # Home: he holds it to the light.
    moves.recall(F({'spine': (2, 0, 0), 'chest': (0, 0, 0), 'head': (2, 0, 12)}, (-.22, -.46, 1.34), (20, 40, 70), ('tool', (X, Y - .04, 1.36)))),
    moves.death(HOLD, F({}, (-.42, -.26, .82), (110, 0, 0), (.36, -.20, .84)), F({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Rafe', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .3), ('e', .1667), ('r', .24), ('recall', 0), ('claim', 0), ('death', 1.3)])
