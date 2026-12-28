"""Hedda, the Furrier (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/hedda.py -- <folder for pictures and the game's file> [--film]

She sewed the court's winter coats, and then there was no court, only winter. She wears what she takes now, head and all; and
when she pulls it down over her eyes, it is no longer she who looks out.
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
from people import IRON, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

HIDE, HIDE_LIGHT, HIDE_DARK, FUR, FUR_LIGHT, FUR_DARK, WOLF, WOLF_LIGHT, FOX, CREAM, BONE, HAIR, STEEL, TAN, HOLLOW = '#8A6446', '#B08A64', '#5A4030', '#A8825A', '#CCA87C', '#70523A', '#96928E', '#C4C0BA', '#B8622E', '#F0E6D4', '#E8DEC8', '#C89850', '#C6CCD0', '#D8B090', '#1C1618'
X, Y = people.GRIP
NAPE, TAIL = (0, .085, 1.600), (.235, .040, .920)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('beast', NAPE, (0, NAPE[1], 1.90), 'head'), ('tail_L', TAIL, (TAIL[0], TAIL[1], .60), 'hips'), ('tail_R', (-TAIL[0], TAIL[1], TAIL[2]), (-TAIL[0], TAIL[1], .60), 'hips')]


def model():
    m = hc.Model(seed=193)
    people.legs(m, HIDE_DARK, LEATHER_DARK, calf=HIDE, thick=1.12)
    people.coat(m, HIDE, SIDE, HIDE_DARK, hem=.52, wide=.305, gap=.35, folds=8, waist=.185, torn=lambda a: .035 * math.sin(9 * a))
    people.trunk(m, HIDE, HIDE_LIGHT, front=TAN, wide=1.14, deep=1.12)
    for side in (1, -1):
        people.arm(m, side, HIDE, HIDE_LIGHT, TAN, wide=1.16, bell=.80, bare=TAN, top=.84)
        s = '_L' if side > 0 else '_R'
        m.tube([(.280 * side, .018, 1.095), (.308 * side, .012, 1.040)], [.084, .082], 9, SIDE, {'upper_arm' + s: .6, 'forearm' + s: .4})
        tufts(m, 9, lambda a: ((.352 * side + .040 * math.cos(a), -.062 + .040 * math.sin(a), .915), (.362 * side + .100 * math.cos(a), -.080 + .100 * math.sin(a), .945 + .01 * math.cos(3 * a))), .032, 'forearm' + s, (FUR, FUR_DARK, FUR_LIGHT))
        tufts(m, 9, lambda a: ((.10 * side + .055 * math.cos(a), .008 + .055 * math.sin(a), .400), (.10 * side + .125 * math.cos(a), .008 + .125 * math.sin(a), .440 + .012 * math.cos(3 * a))), .036, 'shin' + s, (FUR, FUR_LIGHT, FUR_DARK))
    people.cape(m, FUR_DARK, hem=.36, width=.44, flare=.40, folds=7, around=1.1, rise=lambda a: .07 * math.sin(5 * a) + .03 * math.sin(11 * a))
    people.mantle(m, HIDE_DARK, reach=.405, drop=1.105, segs=18, points=.08)
    tufts(m, 18, lambda a: ((.120 * math.cos(a), -.010 + .115 * math.sin(a), 1.385), (.292 * math.cos(a), -.010 + .240 * math.sin(a), 1.330 + .018 * math.cos(3 * a))), .058, 'chest', (FUR, FUR_DARK, FUR_LIGHT))
    head(m)
    beast(m)
    tails(m)
    knife(m)
    return m


def tufts(m, count, line, thick, bone, colours):
    """Fur: a ring of points. `line` f(angle) gives where each begins and ends."""
    for k in range(count):
        root, tip = line(2 * math.pi * (k + .5) / count)
        half = tuple(p * .5 + q * .5 + (.018 if i == 2 else 0) for i, (p, q) in enumerate(zip(root, tip)))
        m.tube([root, half, tip], [thick * .8, thick, thick * .08], 5, colours[k % len(colours)], bone)


def head(m):
    people.face(m, skin=TAN, wide=.98, nose=1.05, mouth='#8A4A40')
    for s in (-1, 1):  # her side's colour drawn under the eyes, and two plaits
        m.box((.072 * s, -.142, 1.528), (.056, .016, .020), SIDE, 'head', turn=(0, 14 * s, 16 * s))
        m.tube([(.128 * s, -.050, 1.580), (.150 * s, -.105, 1.480), (.135 * s, -.190, 1.390), (.120 * s, -.262, 1.290), (.115 * s, -.285, 1.200)], [.030, .036, .034, .028, .006], 6, lambda band, a: HAIR if band % 2 else '#A87838', {'head': .4, 'chest': .6})
        m.tube([(.124 * s, -.246, 1.312), (.120 * s, -.262, 1.282)], .036, 6, SIDE, {'head': .3, 'chest': .7})
    m.upright([(1.46, .128, .124, 0, .032), (1.56, .156, .160, 0, .014), (1.66, .156, .162, 0, .006)], 12, HAIR, 'head', arc=(FRONT + .85, FRONT + 2 * math.pi - .85))
    m.upright([(1.655, .146, .152, 0, .0), (1.70, .130, .136, 0, .004), (1.72, .01, .01, 0, .01)], 12, HAIR, 'head')


def beast(m):
    # A great wolf's, worn on the brow: the muzzle juts out over her face.
    m.upright([(1.640, .172, .178, 0, .012), (1.700, .188, .192, 0, .010), (1.780, .172, .180, 0, .016), (1.850, .112, .125, 0, .030), (1.872, .01, .01, 0, .040)], 12, lambda band, a: WOLF_LIGHT if abs(a - FRONT) < .9 and band > 1 else WOLF, 'beast', caps=(False, True))
    m.loft([((0, -.100, 1.770), (.128, 0, 0), (0, .030, .088)), ((0, -.205, 1.748), (.092, 0, 0), (0, .018, .062)), ((0, -.320, 1.728), (.062, 0, 0), (0, .010, .042)), ((0, -.385, 1.722), (.044, 0, 0), (0, .006, .030))], 8, lambda band, a: WOLF_LIGHT if math.sin(a) < .3 else WOLF, 'beast', caps=(True, True))
    m.box((0, -.388, 1.742), (.052, .036, .034), HOLLOW, 'beast')
    for s in (-1, 1):
        m.tube([(.112 * s, .010, 1.815), (.142 * s, .012, 1.900), (.160 * s, .018, 2.010)], [.058, .046, .004], 5, lambda band, a: WOLF, 'beast')
        m.tube([(.116 * s, -.030, 1.835), (.146 * s, -.016, 1.905), (.158 * s, -.004, 1.975)], [.032, .026, .003], 4, FOX, 'beast')
        m.box((.076 * s, -.178, 1.800), (.040, .034, .020), LIGHT, 'beast', turn=(0, 20 * s, 14 * s))
        for y, long in ((-.355, .070), (-.290, .042), (-.235, .048)):  # its teeth hang at her brow
            m.tube([(.046 * s + (.018 * s if y > -.33 else 0), y, 1.700), (.046 * s + (.018 * s if y > -.33 else 0), y - .004, 1.700 - long)], [.013, .002], 5, BONE, 'beast')
        tufts(m, 4, lambda a, s=s: ((.150 * s, .02 + .06 * math.cos(a), 1.690 + .03 * math.sin(a)), (.225 * s, .06 + .10 * math.cos(a), 1.610 + .05 * math.sin(a))), .044, 'beast', (WOLF, WOLF_LIGHT))
    # The scruff of it, down her neck.
    m.loft([((0, .175, 1.780), (.120, 0, 0), (0, .030, .010)), ((0, .215, 1.640), (.145, 0, 0), (0, .030, .010)), ((0, .240, 1.500), (.110, 0, 0), (0, .026, .010)), ((0, .262, 1.400), (.030, 0, 0), (0, .010, .006))], 7, lambda band, a: WOLF if band % 2 else '#7E7A78', 'beast', caps=(True, True))


def tails(m):
    m.upright([(.905, .186, .162), (.912, .206, .180), (.965, .196, .172), (.972, .170, .148)], 14, LEATHER_DARK, 'hips')
    m.box((0, -.186, .938), (.080, .030, .070), BONE, 'hips', taper=.8)
    m.tube([(-.040, -.200, .915), (-.055, -.235, .800), (-.050, -.262, .690)], [.034, .040, .012], 6, SIDE, {'hips': .6, 'skirt_F': .4})
    for s, bone in ((1, 'tail_L'), (-1, 'tail_R')):
        x, y, z = TAIL[0] * s, TAIL[1], TAIL[2]
        for dx, dy, long, thick, colours in ((.020, -.060, .46, .052, (FOX, FOX, FOX, CREAM)), (.030, .050, .52, .056, (WOLF, WOLF, WOLF, WOLF_LIGHT))) if s > 0 else ((.020, -.050, .50, .052, (FUR_DARK, FUR_LIGHT, FUR_DARK, FUR_LIGHT)), (.030, .055, .42, .054, (FOX, FOX, FOX, CREAM))):
            p = lambda t, out=0: (x + (dx + out) * s, y + dy, z - long * t)
            m.tube([p(0), p(.12), p(.35, .010), p(.62, .016), p(.82, .014), p(1, .006)], [.014, .024, thick * .9, thick, thick * .8, .004], 7, lambda band, a, c=colours: c[max(0, band - 1)], bone)


def knife(m):
    # For flensing: a bent blade as long as her arm, its edge at -Y.
    m.tube([(X, Y + .010, .560), (X, Y + .004, .590), (X, Y, .80), (X, Y, 1.020)], [.024, .036, .026, .030], 7, lambda band, a: BONE if band == 0 else WOOD, 'tool')
    m.tube([(X, Y, .690), (X, Y, .910)], .033, 7, LEATHER_DARK, 'tool')
    m.tube([(X, Y, .950), (X, Y, 1.005)], .040, 7, SIDE, 'tool')
    m.tube([(X, Y - .030, .965), (X + .020, Y + .050, .900), (X + .030, Y + .070, .760)], [.012, .016, .020], 4, SIDE, 'tool')
    m.box((X, Y, 1.030), (.060, .100, .036), IRON, 'tool')
    back = [(Y + .030, 1.045), (Y + .055, 1.180), (Y + .050, 1.320), (Y + .010, 1.460), (Y - .070, 1.590), (Y - .200, 1.690)]
    edge = [(Y - .180, 1.560), (Y - .165, 1.440), (Y - .120, 1.310), (Y - .080, 1.180), (Y - .035, 1.045)]
    people.slab(m, back + edge, X, .020, STEEL, 'tool')
    people.slab(m, [(Y + .062, 1.080), (Y + .078, 1.190), (Y + .072, 1.320), (Y + .032, 1.460), (Y - .004, 1.445), (Y + .034, 1.310), (Y + .040, 1.190), (Y + .022, 1.080)], X, .038, IRON, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, beast=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), {'beast': (beast, 0, 0)})
TAILS = lambda x, y=0: {'tail_L': (x, y, 0), 'tail_R': (x, y, 0)}
SNOUT = ('beast', (.055, -.330, 1.760))
WIDE = {'thigh_L': (-12, -9, 0), 'shin_L': (18, 4, 0), 'thigh_R': (4, 9, 0), 'shin_R': (10, -4, 0), 'at': (0, 0, -.025)}
HOLD = P(mix(WIDE, {'spine': (4, 0, 0), 'chest': (4, 0, -8), 'head': (-6, 0, 8)}), (-.46, -.32, .96), (34, -14, 0), (.42, -.24, .92))
CARRY = P({'spine': (8, 0, 0), 'chest': (4, 0, 0)}, (-.46, -.10, .94), (124, 0, 30))
UP = P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -34), 'head': (2, 0, 28)}, TAILS(10)), (-.54, .02, 1.44), (-30, 0, -20), (.24, -.50, 1.10), -4)
DOWN = P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (12, 0, 26), 'head': (-16, 0, -22)}, TAILS(-24)), (-.10, -.64, 1.00), (96, 0, 16), (.48, .06, 1.02), 8)
PULL = lambda beast, nod: P(mix(WIDE, {'spine': (6, 0, 0), 'chest': (6, 0, 0), 'head': (nod, 0, 0)}), (-.52, -.18, .98), (30, -30, 0), SNOUT, beast)

ALL = [
    moves.idle(HOLD, glance=16, seconds=2.6, sway={'tail_L': 5, 'tail_R': 5}),
    moves.run(CARRY, seconds=.5333, lean=1.1, reach=1.1, sway={'tail_L': 22, 'tail_R': 22}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (2, 0, 4)}, TAILS(16))), (.75, HOLD), (1.0667, HOLD)),
    # Q: drawn across, low to high, as one opens a skin.
    moves.act('q', (0, HOLD), (.0667, P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (8, 0, 34), 'head': (-14, 0, -26), 'at': (0, 0, .05)}, TAILS(8)), (.10, -.46, .86), (100, 0, 76), (.50, .0, 1.00))),
              (.1667, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, -24), 'head': (-10, 0, 18)}, TAILS(-14, -24)), (-.42, -.58, 1.24), (80, 0, -30), (.46, -.02, 1.04), 6)),
              (.3, P(mix(moves.STEP, {'spine': (2, 0, 0), 'chest': (-2, 0, -42), 'head': (-4, 0, 36)}, TAILS(6, -14)), (-.66, -.24, 1.42), (50, 0, -70), (.44, -.10, 1.04))), (.7333, HOLD)),
    # W: down over her eyes with it.
    moves.act('w', (0, PULL(0, 0)), (.1333, PULL(34, 12)), (.2333, mix(PULL(40, 8), {'head': (0, 0, 14)}, TAILS(0, 16))), (.3333, mix(PULL(40, 8), {'head': (0, 0, -14)}, TAILS(0, -16))), (.5, P(mix(WIDE, {'spine': (2, 0, 0), 'chest': (0, 0, 0), 'head': (-10, 0, 0)}), (-.52, -.24, 1.00), (30, -24, 0), (.48, -.24, 1.00), 30)), (.9, HOLD)),
    # E: on all but fours.
    moves.act('e', (0, P(mix(moves.CROUCH, {'spine': (26, 0, 0), 'chest': (16, 0, 0), 'head': (-36, 0, 0), 'at': (0, 0, .03)}), (-.52, .08, .84), (118, 0, 30), (.30, -.52, .62), 12)),
              (.1333, mix(P({'spine': (34, 0, 0), 'chest': (14, 0, 0), 'head': (-42, 0, 0), 'thigh_L': (-64, -6, 0), 'shin_L': (50, 0, 0), 'thigh_R': (38, 6, 0), 'shin_R': (30, 0, 0), 'skirt_B': (34, 0, 0), 'cape': (34, 0, 0), 'at': (0, -.04, -.02)}, (-.52, .10, .92), (112, 0, 30), (.24, -.70, .90), 10), TAILS(56))),
              (.2667, mix(P(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (12, 0, 0), 'head': (-34, 0, 0), 'cape': (22, 0, 0), 'at': (0, 0, .04)}), (-.50, -.04, .90), (104, 0, 24), (.30, -.50, .80), 8), TAILS(30))), (.7, HOLD)),
    # R: the head thrown back, and all four of them at once.
    moves.act('r', (0, HOLD), (.1, P(mix(moves.CROUCH, {'spine': (20, 0, 0), 'chest': (16, 0, 0), 'head': (14, 0, 0), 'at': (0, 0, .03)}, TAILS(-10)), (-.36, -.42, .84), (60, 0, 0), (.32, -.44, .86), 40)),
              (.2, P(mix(WIDE, {'spine': (-12, 0, 0), 'chest': (-16, 0, 0), 'head': (-26, 0, 0), 'cape': (16, 0, 0), 'at': (0, 0, .03)}, TAILS(20, 30)), (-.66, -.06, 1.34), (10, -60, 0), (.66, -.06, 1.36), 22)),
              (.6, P(mix(WIDE, {'spine': (-12, 0, 0), 'chest': (-14, 0, 0), 'head': (-30, 0, 0), 'cape': (12, 0, 0), 'at': (0, 0, .02)}, TAILS(6, 12)), (-.66, -.08, 1.30), (12, -56, 0), (.66, -.08, 1.32), 26)), (1.2, HOLD)),
    moves.stunned(P({}, (-.44, -.18, .84), (130, 0, 0), (.38, -.16, .84), 18), sway={'tail_L': 12, 'tail_R': 12}),
    moves.claim((-.50, -.36, .72), r, tool=(14, -8, 0)),
    # Home: she looks along the edge of it.
    moves.recall(P(mix(WIDE, {'chest': (2, 0, 0), 'head': (12, 0, 10)}), (-.24, -.44, .98), (10, 0, 24), (-.06, -.50, 1.30)), sway={'tail_L': 4, 'tail_R': 4}),
    moves.death(HOLD, P(TAILS(-20), (-.44, -.26, .84), (110, 0, 0), (.38, -.20, .84), 14), P(TAILS(-10, 20), (-.44, -.42, 1.10), (74, 0, 0), (.36, -.40, 1.0), 30)),
]

if __name__ == '__main__':
    rig, body = people.make('Hedda', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .0667), ('q', .1667), ('w', .2333), ('e', .1333), ('r', .1), ('r', .2), ('recall', 0), ('claim', 0), ('death', 1.3)])
