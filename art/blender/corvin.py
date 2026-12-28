"""Corvin, the Chimney Sweep (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/corvin.py -- <folder for pictures and the game's file> [--film]

He was up the great chimney when it happened, and came down into a house where nobody looked up any more. Long, thin and
black all over, a hat like a flue, a brush like a black sun; what one sees of him are two eyes and the ends of his scarf.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

SOOT, SOOT_LIGHT, SOOT_DARK, ASH, ASH_LIGHT, SKIN_SOOT, BRISTLE, BRISTLE_LIGHT, ROD, ROPE = '#3F3A3E', '#575157', '#27232A', '#6E6763', '#A29A92', '#8C7668', '#322E34', '#5C5660', '#7A5A3C', '#A08A66'
X, Y = people.GRIP
SUN = 1.72  # the brush's middle, up the rod
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('tail_L', (.055, .13, 1.37), (.09, .22, .95), 'chest'), ('tail_R', (-.055, .13, 1.37), (-.09, .22, .95), 'chest')]
LOW = ('tool', (X, Y, .46))


def model():
    m = hc.Model(seed=101)
    people.legs(m, SOOT_DARK, SOOT_DARK, calf=SOOT, thick=.80)
    # A tail coat, short in front, two long tails behind.
    people.coat(m, SOOT, SOOT_LIGHT, SOOT_DARK, hem=.30, wide=.225, gap=.62, folds=6, waist=.142, torn=lambda a: .34 * max(0, -math.sin(a) + .35) + .18 * max(0, math.sin(a)) ** 10)
    people.trunk(m, SOOT, SOOT_LIGHT, front=ASH, wide=.84, deep=.88)
    for side in (1, -1):
        people.arm(m, side, SOOT, SOOT_LIGHT, SOOT_DARK, wide=.78, bell=.84, fingers=SKIN_SOOT)
    for i in range(3):
        m.box((.030, -.116, 1.03 + .075 * i), (.016, .012, .016), PEWTER, 'spine' if i < 2 else 'chest')
    people.mantle(m, SOOT_DARK, reach=.300, drop=1.17, segs=18, points=.075)
    people.face(m, skin=SKIN_SOOT, nose=1.3, wide=.92, mouth=None)
    head(m)
    scarf(m)
    people.belt(m, ROPE, None)
    things(m)
    brush(m)
    return m


def head(m):
    m.upright([(1.69, .142, .148, 0, .004), (1.58, .156, .158, 0, .012), (1.48, .150, .140, 0, .028), (1.43, .11, .10, 0, .04), (1.62, .12, .12)], 12, SOOT_DARK, 'head', arc=(FRONT + 1.05, FRONT + 2 * math.pi - 1.05),
              shape=lambda i, a: (1 + (.08 if round(a * 12 / 6.28) % 2 else -.02) * (i in (2, 3)), .03 * (round(a * 12 / 6.28) % 2) * (i == 3)))
    for s in (-1, 1):  # where he has rubbed his eyes
        m.loft([((.050 * s, -.146, 1.572), (.040, .006 * s, 0), (0, .002, .032)), ((.050 * s, -.151, 1.572), (.034, .005 * s, 0), (0, .002, .026))], 8, '#C2A892', 'head')
        m.box((.050 * s, -.150, 1.618), (.054, .024, .016), SOOT_DARK, 'head', turn=(0, 12 * s, 0))
    # The hat: as high as a flue, bent where he forgot it once.
    m.upright([(1.670, .148, .154), (1.676, .218, .224, 0, .0), (1.690, .222, .228, 0, .0), (1.705, .145, .150)], 16, lambda band, a: SOOT_DARK if band == 0 else SOOT_LIGHT, 'head', shape=lambda i, a: (1, .018 * math.cos(2 * a) * (i in (1, 2))))
    m.upright([(1.695, .143, .148), (1.765, .140, .145)], 14, SIDE, 'head')
    m.upright([(1.763, .139, .144), (1.86, .138, .142, .004, .004), (1.90, .130, .136, .012, .014), (2.02, .148, .152, .040, .034), (2.035, .125, .13, .042, .036), (2.022, .01, .01, .042, .036)], 14, lambda band, a: SOOT_DARK if band == 1 else SOOT if band < 3 else SOOT_LIGHT, 'head')
    m.box((.110, -.110, 1.80), (.050, .012, .060), ASH, 'head', turn=(0, 12, 45))  # a patch on it


def scarf(m):
    m.upright([(1.345, .105, .115, 0, -.005), (1.385, .150, .165, 0, -.012), (1.440, .152, .168, 0, -.016), (1.475, .125, .145, 0, -.014), (1.45, .10, .11, 0, -.01)], 13, lambda band, a: SIDE, 'chest', shape=lambda i, a: (1 + .05 * math.sin(3 * a + i), 0))
    m.box((0, .165, 1.395), (.115, .07, .085), SIDE, 'chest', turn=(10, 0, 12))
    for s, long, bone in ((1, 1.0, 'tail_L'), (-1, .84, 'tail_R')):
        z = lambda k: 1.38 - k * .92 * long
        line = [(z(k), s * (.050 + .085 * k), .175 + .16 * math.sin(k * 2.0), .070 + .058 * k) for k in (0, .18, .40, .65, .88, 1.0)]
        m.loft([((x, y, h), (w, .02 * s * w, 0), (0, .011, 0)) for h, x, y, w in line], 4, lambda band, a: ASH if band == 3 and s < 0 else SIDE, bone, caps=(True, True))
        h, x, y, w = line[-1]
        for i in range(4):  # its fringe
            dx = w * (-.72 + .48 * i)
            m.loft([((x + dx, y, h + .004), (.026, 0, 0), (0, .008, 0)), ((x + dx * 1.08, y + .006, h - .075), (.012, 0, 0), (0, .004, 0))], 4, ASH_LIGHT, bone, caps=(True, True))


def things(m):
    # A coil of rope over one shoulder, a scraper, and a bag of the finest black there is.
    for k in range(3):
        o = .014 * k
        m.tube([(-.150 - o, -.02, 1.33 + o), (-.120, -.150 - o, 1.22), (.0, -.158 - o, 1.06 - o), (.135 + o, -.10, .965 - o), (.150 + o, .06, .960 - o), (.03, .150 + o, 1.08), (-.120, .120 + o, 1.26), (-.150 - o, -.02, 1.33 + o)], .014, 4, ROPE,
               ['chest', 'chest', 'spine', 'hips', 'hips', 'spine', 'chest', 'chest'])
    m.upright([(.66, .03, .03, -.195, -.045), (.68, .070, .060, -.195, -.045), (.78, .078, .068, -.195, -.045), (.85, .034, .030, -.190, -.045), (.875, .052, .046, -.190, -.045)], 9, lambda band, a: SOOT_LIGHT if band != 3 else ROPE, 'hips', caps=(True, False))
    m.upright([(.858, .010, .010, -.190, -.045), (.870, .044, .040, -.190, -.045)], 8, '#17141A', 'hips')
    m.tube([(.180, -.030, .93), (.192, -.045, .72)], .010, 4, IRON, 'hips')
    m.box((.193, -.047, .705), (.012, .090, .055), PEWTER, 'hips')


def brush(m):
    m.tube([(X, Y, .02), (X, Y, .90), (X, Y, 1.80)], [.018, .019, .017], 6, ROD, 'tool')
    for z in (.36, .80, 1.24):  # where the rods are screwed together
        m.tube([(X, Y, z - .026), (X, Y, z + .026)], .027, 6, PEWTER, 'tool')
    m.tube([(X, Y, SUN - .075), (X, Y, SUN - .03), (X, Y, SUN + .03), (X, Y, SUN + .085)], [.030, .062, .062, .034], 8, IRON, 'tool')
    m.tube([(X, Y, SUN + .075), (X, Y, SUN + .13)], [.032, .012], 6, SIDE, 'tool')
    # Two rows of bristles all round, every other one lighter.
    for row, count, up, long in ((0, 15, .10, .270), (1, 13, -.14, .245)):
        for i in range(count):
            a = 2 * math.pi * (i + .5 * row) / count
            out = hc.Vector((math.cos(a), math.sin(a), up)).normalized()
            side = hc.Vector((-math.sin(a), math.cos(a), 0))
            tall = out.cross(side)
            foot = hc.Vector((X, Y, SUN + .022 * (1 - 2 * row)))
            m.loft([(foot + out * .045, side * .014, tall * .014), (foot + out * long * .8, side * .040, tall * .020), (foot + out * long, side * .030, tall * .010)], 4, BRISTLE if (i + row) % 2 else BRISTLE_LIGHT, 'tool', caps=(False, True))


r = Reach(EXTRA)
LEAN = {'thigh_L': (-10, -6, 0), 'shin_L': (14, 0, 0), 'thigh_R': (4, 3, 0), 'shin_R': (2, 0, 0), 'hips': (0, 4, 0), 'chest': (0, -4, 6), 'at': (.01, 0, -.012)}
TAILS = lambda back, out=0: {'tail_L': (back, -out, 0), 'tail_R': (back * .85, out, 0)}
HOLD = r(mix(LEAN, {'head': (4, 4, -6)}), right=(-.36, -.32, 1.10), tool=(-40, -8, 0), left=(.24, -.13, .98), elbow_left=(1, .4, -.1))
CARRY = mix(r({'spine': (10, 0, 0), 'chest': (10, 0, 0)}, right=(-.42, -.06, .90), tool=(58, 0, 0), left=(.38, -.10, .92)), TAILS(48, 6))
BACKED = mix(r(mix(moves.BACK, {'spine': (-2, 0, 0), 'chest': (-2, 0, -40), 'head': (0, 0, 34)}), right=(-.48, .12, 1.30), tool=(76, 0, 10), left=('tool', (X, Y, 1.14))), TAILS(-6))
LUNGED = mix(r(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (10, 0, 34), 'head': (-16, 0, -28), 'thigh_L': (-14, 0, 0), 'thigh_R': (14, 0, 0), 'at': (0, -.10, -.06)}), right=(-.06, -.64, 1.16), tool=(94, 0, 0), left=(.44, .20, 1.14)), TAILS(40, 8))
SHAKE = lambda roll, z=1.66: mix(r(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-10, 0, 0)}), right=(-.14, -.24, z), tool=(6, roll, 0), left=LOW), TAILS(10, 18))
PLUNGED = mix(r(mix(moves.CROUCH, {'spine': (22, 0, 0), 'chest': (18, 0, 0), 'head': (-30, 0, 0), 'at': (0, -.04, -.03)}), right=(-.16, -.56, .98), tool=(150, 0, 0), left=LOW), TAILS(30, 10))

ALL = [
    moves.idle(HOLD, sway={'tail_L': 5, 'tail_R': -5}, glance=26, seconds=2.6),
    moves.run(CARRY, sway={'tail_L': 10, 'tail_R': 9}, seconds=.5333, reach=1.1, bob=.05, lean=1.3),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, LUNGED), (.40, mix(LUNGED, {'chest': (0, 0, 8)})), (.72, HOLD), (1.0667, HOLD)),
    # Q: straight up the flue with it, a twist, and out.
    moves.act('q', (0, BACKED), (.167, LUNGED), (.233, mix(LUNGED, {'tool': (0, 10, 0), 'at': (0, -.03, 0)})), (.3, mix(LUNGED, {'tool': (0, -10, 0)})), (.5, BACKED), (.7, HOLD)),
    # W: shaken over his own head.
    moves.act('w', (0, SHAKE(-18)), (.1, SHAKE(16, 1.60)), (.2, SHAKE(-16)), (.3, SHAKE(12, 1.60)), (.4, SHAKE(-6)), (.7333, HOLD)),
    # E: up, knees and elbows, and gone.
    moves.act('e', (0, mix(r(mix(moves.CROUCH, {'spine': (6, 0, 0), 'chest': (4, 0, 0), 'head': (-24, 0, 0), 'at': (0, 0, .20)}), right=(-.18, -.22, 1.60), tool=(4, 0, 0), left=('tool', (X, Y, 1.05))), TAILS(-4, 10))),
              (.12, mix(r({'spine': (-6, 0, 0), 'chest': (-8, 0, 0), 'head': (-16, 0, 0), 'thigh_L': (12, 0, 0), 'shin_L': (30, 0, 0), 'thigh_R': (-50, 0, 0), 'shin_R': (74, 0, 0), 'at': (0, 0, .34)}, right=(-.14, -.20, 1.76), tool=(0, 0, 0), left=('tool', (X, Y, 1.02))), TAILS(-14, 4))),
              (.3, mix(r(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (-16, 0, 0)}), right=(-.44, -.24, .92), tool=(40, -20, 0), left=(.44, -.30, .84)), TAILS(60, 20))), (.6333, HOLD)),
    # R: down into the hearth; and he is not there when it comes up.
    moves.act('r', (0, HOLD), (.1, mix(SHAKE(0, 1.74), {'at': (0, 0, .06)})), (.2, PLUNGED), (.36, mix(PLUNGED, {'spine': (4, 0, 0)})),
              (.55, mix(r(mix(moves.BACK, {'spine': (-10, 0, 0), 'chest': (-14, 0, 0), 'head': (4, 0, 0), 'at': (0, .10, .05)}), right=(-.60, -.10, 1.44), tool=(-10, -50, 0), left=(.60, -.10, 1.46)), TAILS(-10, 34))), (1.2, HOLD)),
    moves.stunned(r({}, right=(-.36, -.20, .84), tool=(30, -14, 0), left=(.34, -.16, .84)), sway={'tail_L': 9, 'tail_R': 9}),
    moves.claim((-.38, -.30, .68), r, tool=(8, -8, 0)),
    # Home: on the end of his rod, looking up for the hole.
    moves.recall(r({'chest': (-2, 0, 0), 'head': (-14, 0, 0)}, right=(-.10, -.34, 1.30), tool=(4, 0, 0), left=('tool', (X + .02, Y, .60))), sway={'tail_L': 6, 'tail_R': -6}),
    moves.death(HOLD, r({}, right=(-.38, -.24, .84), tool=(110, 0, 0), left=(.34, -.20, .84)), r({}, right=(-.38, -.42, 1.10), tool=(70, 0, 0), left=(.30, -.38, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Corvin', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .167), ('w', .1), ('e', .12), ('r', .2), ('r', .55), ('recall', 0), ('claim', 0), ('death', 1.3)])
