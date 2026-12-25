"""Quill, the Court Scribe (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/quill.py -- <folder for pictures and the game's file> [--film]

He writes in the air with a pen as long as a staff, the nib still wet with lit ink, wears an inkwell for a hat and a ruff of
folded pages, and has everything he ever wrote down on a chain at his hip.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN

INK, INK_LIGHT, INK_DARK = '#4B3A78', '#67549A', '#2C2349'
PAPER, PAPER_DARK, WAX, HAIR = '#EFE6CC', '#C6B78F', '#A8642C', '#5B4A3C'
X, Y = people.GRIP


def model():
    m = hc.Model(seed=11)
    people.legs(m, INK_DARK, LEATHER_DARK, calf=PAPER_DARK, thick=.92)
    coat(m)
    torso(m)
    for side in (1, -1):
        people.arm(m, side, INK, PAPER, SKIN, wide=1.02, bell=1.35, fingers=INK_DARK if side < 0 else SKIN)
    people.face(m, nose=1.25)
    head(m)
    people.belt(m, LEATHER, PEWTER)
    belongings(m)
    pen(m)
    return m


def coat(m):
    people.coat(m, INK, INK_DARK, PAPER_DARK)
    # The page he is at, hung from the belt: written on from the top.
    sheet = lambda p: {'hips': max(0, min(1, (p.z - .5) / .4)), 'skirt_F': max(0, min(1, (.92 - p.z) / .4))}
    m.loft([((0, -.142, .95), (.085, 0, 0), (0, .006, 0)), ((0, -.165, .72), (.10, 0, 0), (0, .006, 0)), ((0, -.20, .47), (.105, 0, 0), (0, .006, 0)), ((0, -.225, .43), (.10, 0, 0), (0, .012, 0)), ((0, -.205, .405), (.09, 0, 0), (0, .01, 0))],
           4, lambda band, a: PAPER if band < 2 else PAPER_DARK, sheet, caps=(True, True))
    for i in range(6):
        z = .88 - .062 * i
        long = (.115, .13, .10, .135, .12, .06)[i]
        m.box((-.066 + long / 2, -.156 - (.92 - z) * .125, z), (long, .008, .014), INK_DARK, {'hips': max(0, min(1, (z - .5) / .4)), 'skirt_F': max(0, min(1, (.92 - z) / .4))})


def torso(m):
    m.upright([(.93, .135, .11), (1.02, .118, .10), (1.14, .15, .12), (1.25, .165, .12), (1.33, .11, .095)], 12,
              lambda band, a: PAPER if from_front(a) < .5 else INK_LIGHT if from_front(a) < .95 else INK, ['hips', 'spine', 'spine', 'chest', 'chest'], caps=(True, False))
    for z in (1.02, 1.08, 1.14, 1.20):
        m.box((0, -.118 - (z - 1.02) * .08, z), (.02, .016, .02), INK_DARK, 'chest' if z > 1.15 else 'spine')
    people.mantle(m, INK_DARK, reach=.35, drop=1.10, segs=20, points=.04)
    nib = lambda a: .30 * abs(math.cos(a)) ** 1.3  # the cape ends as a nib does, with its slit
    people.cape(m, INK, hem=.20, width=.50, flare=.44, folds=12, rise=nib)
    # The ruff: folded pages.
    fold = lambda i, a: (1, .022 * (1 if round(a / (math.pi / 14)) % 2 else -1) if 1 <= i <= 3 else 0)
    m.upright([(1.355, .07, .07, 0, -.01), (1.372, .165, .165, 0, -.01), (1.385, .182, .182, 0, -.01), (1.398, .165, .165, 0, -.01), (1.41, .07, .07, 0, -.01)], 28,
              lambda band, a: PAPER if band != 2 else PAPER_DARK, 'neck', shape=fold)


def head(m):
    # Hair to the jaw, thin on his chin.
    m.upright([(1.69, .148, .15), (1.60, .168, .168, 0, .01), (1.50, .17, .165, 0, .018), (1.44, .15, .15, 0, .03), (1.45, .13, .13, 0, .03), (1.66, .14, .14)],
              14, HAIR, 'head', shape=lambda i, a: (1 + (.05 * math.cos(14 * a) if i in (2, 3) else 0), 0), arc=(FRONT + 1.0, FRONT + 2 * math.pi - 1.0))
    m.box((0, -.135, 1.415), (.045, .035, .07), HAIR, 'head', turn=(180, 0, 0), taper=.25)
    for x in (-.054, .054):  # spectacles: two rings with a light behind each
        m.ring((x, -.172, 1.572), .038, .0065, PEWTER, 'head', axis=(0, 1, 0), segs=10)
        m.tube([(x * 1.7, -.17, 1.575), (x * 2.7, -.06, 1.58)], .005, 4, PEWTER, 'head')
    m.box((0, -.178, 1.578), (.034, .008, .008), PEWTER, 'head')
    # The brim, and the inkwell that stands on it.
    m.upright([(1.655, .15, .15), (1.622, .31, .30, 0, .005), (1.632, .318, .308, 0, .005), (1.655, .20, .195, 0, .01), (1.675, .16, .155, 0, .012)], 20,
              lambda band, a: INK_DARK if band == 0 else PEWTER if band == 1 else INK, 'head', shape=lambda i, a: (1, .018 * math.cos(2 * a) if i in (1, 2) else 0))
    m.upright([(1.66, .162, .158, 0, .012), (1.715, .164, .160, 0, .014)], 16, SIDE, 'head')
    m.upright([(1.71, .156, .152, 0, .014), (1.80, .172, .168, 0, .02), (1.87, .150, .147, 0, .026), (1.905, .090, .088, 0, .03), (1.945, .086, .084, 0, .032), (1.955, .112, .11, 0, .033), (1.985, .112, .11, 0, .035),
               (1.985, .084, .082, 0, .035), (1.95, .08, .078, 0, .033)], 14,
              lambda band, a: PEWTER if 4 <= band <= 6 else INK_DARK if band > 6 else INK_LIGHT if band == 1 else INK, 'head', caps=(False, True))
    for a, long in ((-2.1, .11), (-1.1, .065), (.4, .13), (2.2, .08)):  # it was filled in a hurry
        x, y = math.cos(a), math.sin(a)
        m.tube([(.113 * x, .033 + .111 * y, 1.972), (.122 * x, .03 + .12 * y, 1.94), (.128 * x, .03 + .126 * y, 1.94 - long)], [.014, .013, .017], 5, INK_DARK, 'head')


def belongings(m):
    # The ledger on its chain.
    people.chain(m, [(.205, -.075, .91 - .036 * i) for i in range(4)], 'ledger', .021)
    bx, by, bz = .235, -.075, .665
    for d in (-.031, .031):
        m.box((bx + d, by, bz), (.012, .165, .225), INK, 'ledger')
    m.box((bx, by + .078, bz), (.064, .012, .225), INK_DARK, 'ledger')
    m.box((bx, by - .004, bz), (.052, .15, .205), PAPER, 'ledger')
    for y in (-.072, .066):
        for z in (-.10, .10):
            m.box((bx, by + y, bz + z), (.079, .028, .032), PEWTER, 'ledger')
    m.tube([(bx + .036, by - .01, bz + .01), (bx + .049, by - .01, bz + .01)], [.034, .028], 8, WAX, 'ledger')
    # Rolled pages across the back, and ink to go on with.
    for i, (z, long) in enumerate(((.965, .34), (.915, .30), (.94, .26))):
        y = .165 + (.045 if i == 2 else 0)
        m.tube([(-long / 2, y, z), (long / 2, y, z)], .026, 7, PAPER if i != 1 else PAPER_DARK, 'hips')
        m.tube([(-.02 + .03 * i, y, z), (.01 + .03 * i, y, z)], .0285, 7, WAX, 'hips')
    m.upright([(.80, .032, .032, -.185, -.06), (.815, .044, .044, -.185, -.06), (.87, .04, .04, -.185, -.06), (.885, .018, .018, -.185, -.06), (.915, .022, .022, -.185, -.06)], 8,
              lambda band, a: INK_DARK if band < 2 else PEWTER, 'hips', caps=(True, True))


def pen(m):
    # The shaft, bone white, and the nib: two halves with a slit between them, and what drips from it is lit.
    m.tube([(X, Y, .20), (X, Y, .30), (X, Y, 1.0), (X, Y + .02, 1.75), (X, Y + .10, 2.18), (X, Y + .18, 2.36)], [.026, .024, .023, .017, .010, .004], 7, PAPER, 'tool')
    m.upright([(.33, .031, .031, X, Y), (.25, .034, .034, X, Y)], 8, PEWTER, 'tool', caps=(True, True))
    for s in (-1, 1):
        m.loft([((X + s * .017, Y, .26), (.016, 0, 0), (0, .024, 0)), ((X + s * .021, Y, .19), (.020, 0, 0), (0, .018, 0)), ((X + s * .010, Y, .09), (.009, 0, 0), (0, .009, 0)), ((X + s * .003, Y, .035), (.003, 0, 0), (0, .003, 0))],
               6, IRON, 'tool', caps=(True, True))
    m.upright([(.012, .003, .003, X, Y), (.03, .017, .017, X, Y), (.05, .015, .015, X, Y), (.085, .003, .003, X, Y)], 6, LIGHT, 'tool', caps=(True, True))
    # The feather, from above his hand to over his hat, curling back.
    along = hc.Vector((.80, .60, 0))
    thin = hc.Vector((-.60, .80, 0))
    zs = [1.12, 1.18, 1.30, 1.42, 1.55, 1.68, 1.82, 1.96, 2.10, 2.22, 2.33, 2.40]
    wide = [.012, .055, .095, .115, .128, .132, .128, .118, .100, .078, .045, .006]
    bend = lambda z: Y + .02 * max(0, (z - 1.0) / .75) ** 2 + .16 * max(0, (z - 1.75) / .6) ** 1.6
    for s in (-1, 1):
        rings = []
        for i, z in enumerate(zs):
            w = wide[i] * (1 if s > 0 else .72)
            droop = -.05 * w / .13 if i % 2 else 0  # the barbs stand apart a little
            c = hc.Vector((X, bend(z), z))
            rings.append((c + along * (s * w / 2) + hc.Vector((0, 0, droop / 2)), along * (w / 2) + hc.Vector((0, 0, s * droop / 2)), thin * .009))
        m.loft(rings, 4, lambda band, a: INK if band >= 8 else INK_LIGHT if band == 7 else PAPER if band % 2 else '#DDD2B4', 'tool', caps=(True, True))


HOLD = {'upper_arm_R': (-6, 6, 0), 'forearm_R': (-10, 0, 0), 'tool': (14, -7, 0), 'upper_arm_L': (-8, -4, 0), 'forearm_L': (-58, 0, -34), 'chest': (3, 0, -5), 'head': (5, 0, 7), 'spine': (2, 0, 0)}
# The nib goes ahead, the feather back over his shoulder.
CARRY = {'upper_arm_R': (-22, 8, 0), 'forearm_R': (-48, 0, 0), 'tool': (20, 0, 0), 'forearm_L': (-66, 0, 0)}
DRAWN = mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-7, 0, -30), 'head': (4, 0, 24), 'upper_arm_R': (-20, 30, 0), 'forearm_R': (-80, 0, 0), 'tool': (34, 0, 0), 'upper_arm_L': (-46, -10, 0), 'forearm_L': (-20, 0, 0), 'ledger': (-10, 0, 0)})
STAB = mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (12, 0, 30), 'head': (-10, 0, -26), 'upper_arm_R': (-74, 6, 0), 'forearm_R': (-14, 0, 0), 'tool': (12, 0, 0), 'upper_arm_L': (30, -24, 0), 'forearm_L': (-30, 0, 0),
                        'cape': (18, 0, 0), 'ledger': (22, 0, 0)})


def stroke(across, up=0, turned=0):
    """The nib in the air before him, `across` to his left (+) or right, in degrees; `up` lifts it."""
    return mix(moves.STEP, {'chest': (6, 0, across * .5), 'head': (-6, 0, -across * .2), 'upper_arm_R': (-70 - up, 0, across * .5), 'forearm_R': (-24, 0, across * .25), 'tool': (22 + up * .6, turned, 0),
                            'upper_arm_L': (-34, -8, 0), 'forearm_L': (-60, 0, -24), 'cape': (12, 0, 0)})


ALL = [
    moves.idle(HOLD, sway={'ledger': 6}),
    moves.run(CARRY, sway={'ledger': 14}),
    moves.act('attack', (0, HOLD), (.167, DRAWN), (.267, STAB), (.4, mix(STAB, {'chest': (3, 0, 6), 'tool': (-6, 0, 0)})), (.7, mix(HOLD, {'ledger': (-12, 0, 0)})), (1.0667, HOLD)),
    # Q and W: a sign written at one stroke, fire upwards and binding round.
    moves.act('q', (0, stroke(26, -20)), (.1, stroke(4, 24)), (.2, stroke(-24, 34)), (.34, mix(stroke(-30, 10), {'ledger': (10, 0, 0)})), (.7, HOLD)),
    moves.act('w', (0, stroke(-28, 10)), (.1, stroke(0, 36, 8)), (.2, stroke(30, 8)), (.3, stroke(2, -20, -8)), (.42, stroke(-22, 6)), (.8, HOLD)),
    # E: the pen flicked, and the blot flies.
    moves.act('e', (0, mix(STAB, {'chest': (-12, 0, -40), 'upper_arm_R': (20, 20, 0), 'forearm_R': (-50, 0, 0)})), (.067, STAB), (.2, mix(STAB, {'chest': (6, 0, 14), 'tool': (-22, 0, 0), 'upper_arm_R': (-14, 0, 0)})), (.6, HOLD)),
    # R: the pen raised in both hands and set down as one sets a seal; the blow at 0.6 of a second.
    moves.act('r', (0, HOLD),
              (.4, {'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-14, 0, 0), 'upper_arm_R': (-128, 0, 26), 'forearm_R': (-34, 0, 0), 'tool': (150, 0, 0), 'upper_arm_L': (-120, 0, -26), 'forearm_L': (-44, 0, 0), 'cape': (12, 0, 0), 'at': (0, .02, .03)}),
              (.5, {'spine': (-10, 0, 0), 'chest': (-14, 0, 0), 'head': (-12, 0, 0), 'upper_arm_R': (-134, 0, 26), 'forearm_R': (-30, 0, 0), 'tool': (154, 0, 0), 'upper_arm_L': (-126, 0, -26), 'forearm_L': (-40, 0, 0), 'cape': (12, 0, 0), 'at': (0, .02, .04)}),
              (.6, mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (14, 0, 0), 'head': (-6, 0, 0), 'upper_arm_R': (-66, 0, 24), 'forearm_R': (-14, 0, 0), 'tool': (52, 0, 0), 'upper_arm_L': (-62, 0, -24), 'forearm_L': (-22, 0, 0), 'cape': (26, 0, 0), 'ledger': (20, 0, 0)})),
              (.9, mix(moves.CROUCH, {'spine': (16, 0, 0), 'chest': (14, 0, 0), 'head': (0, 0, 0), 'upper_arm_R': (-62, 0, 24), 'forearm_R': (-14, 0, 0), 'tool': (48, 0, 0), 'upper_arm_L': (-58, 0, -24), 'forearm_L': (-22, 0, 0), 'cape': (14, 0, 0)})),
              (1.4, HOLD)),
    moves.stunned({'upper_arm_L': (-22, -4, 0), 'forearm_L': (-8, 0, 0), 'upper_arm_R': (-20, 4, 0), 'forearm_R': (-20, 0, 0), 'tool': (18, -12, 0)}, sway={'ledger': 14}),
    moves.claim({'upper_arm_R': (-34, 18, 0), 'forearm_R': (-30, 0, 0), 'tool': (36, -8, 0)}),
    moves.recall({'upper_arm_R': (-60, 0, 20), 'forearm_R': (-60, 0, 14), 'tool': (40, 0, 0), 'chest': (6, 0, 0), 'head': (18, 0, 8), 'upper_arm_L': (-46, 4, 0), 'forearm_L': (-64, 0, -40), 'cape': (5, 0, 0)}, sway={'ledger': 8}),
    moves.death(HOLD, {'upper_arm_L': (-10, -8, 0), 'upper_arm_R': (-24, 14, 0), 'forearm_R': (-26, 0, 0), 'tool': (40, -20, 0)},
                {'upper_arm_L': (-46, 8, 0), 'forearm_L': (-20, 0, 0), 'upper_arm_R': (-70, 0, 0), 'forearm_R': (-20, 0, 0), 'tool': (90, 0, 0)}),
]

if __name__ == '__main__':
    rig, body = people.make('Quill', [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('ledger', (.205, -.075, .92), (.235, -.075, .62), 'hips')], model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .2), ('w', .1), ('r', .5), ('r', .6), ('recall', 0), ('stunned', 0), ('claim', 0), ('death', 1.3)])
