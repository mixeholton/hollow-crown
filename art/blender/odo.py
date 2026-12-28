"""Odo of the Sawyers (docs/THEME.md §4); Fen, at the other end, is fen.py.

    blender --background --factory-startup --python art/blender/odo.py -- <folder for pictures and the game's file> [--film]

A giant and a dwarf with one saw between them. They cut the beams of the great hall, and then its coffins, and there was
always somebody at the other end. Odo pulls. He carries the wood too; nobody has asked for any in years.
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
from people import IRON, LEATHER, LEATHER_DARK, PEWTER, SIDE, WOOD
from reach import Reach

SHIRT, SHIRT_LIGHT, SHIRT_DARK, HIDE, HIDE_LIGHT, HOSE, SKIN, FLUSH, BEARD, BEARD_LIGHT, BARK, BARK_DARK, CUT, RING, DUST, STEEL, STEEL_LIGHT = '#5E6E4A', '#7C8C62', '#3E4A34', '#7A5638', '#9A7450', '#4A4238', '#CFA184', '#B8745C', '#8A4A2C', '#AC6840', '#5A4636', '#40322A', '#D8B47E', '#A87E4C', '#E4C894', '#868C92', '#BCC2C6'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('beard', (0, -.150, 1.42), (0, -.230, 1.12), 'head'), ('load', (0, .200, 1.10), (0, .300, 1.40), 'chest')]


def model():
    m = hc.Model(seed=233)
    people.legs(m, HOSE, LEATHER_DARK, calf=HIDE, thick=1.52)
    for s, x in (('_L', .10), ('_R', -.10)):  # straps round the calves
        for z in (.38, .26):
            m.tube([(x, .010, z + .016), (x, .012, z - .016)], [.098, .094], 9, SIDE if z > .3 else LEATHER_DARK, 'shin' + s)
    people.coat(m, SHIRT, SIDE, SHIRT_DARK, hem=.52, wide=.345, gap=0, folds=8, waist=.268)
    people.trunk(m, SHIRT, SHIRT_LIGHT, front=HIDE, wide=1.66, deep=1.58)
    jerkin(m)
    for side in (1, -1):
        people.arm(m, side, SHIRT, SHIRT_LIGHT, SKIN, wide=1.78, bell=.80, bare=SKIN, top=1.0)
        s = '_L' if side > 0 else '_R'
        m.tube([(.284 * side, .018, 1.110), (.300 * side, .018, 1.070), (.318 * side, .006, 1.026)], [.120, .138, .118], 9, SHIRT_LIGHT, {'upper_arm' + s: .6, 'forearm' + s: .4})  # rolled up, for good
        m.tube([(.342 * side, -.046, .958), (.356 * side, -.072, .910)], [.092, .086], 8, SIDE, 'forearm' + s)
    people.mantle(m, HIDE, reach=.425, drop=1.120, segs=18, points=.03)
    head(m)
    load(m)
    saw(m, 1.0)
    return m


def saw(m, long, x=X, y=Y):
    """One end of it: the tiller, and as much of the blade as each keeps when they are apart. The rest is between them."""
    top = .98 + .82 * long
    m.tube([(x, y, .60), (x, y, .62), (x, y, .96)], [.024, .031, .028], 8, WOOD, 'tool', caps=(True, True))
    m.tube([(x, y + .115, .965), (x, y + .095, .965), (x, y - .175, .965), (x, y - .195, .965)], [.018, .032, .032, .018], 8, lambda band, a: '#83603F' if band == 1 else WOOD, 'tool', caps=(True, True))  # a hand for each of his
    m.box((x, y - .035, .995), (.052, .120, .070), IRON, 'tool')
    n = max(4, round(7 * long))
    tooth = lambda k: 1.03 + (top - 1.03) * k / n
    front = [(y + .075, 1.02), (y - .130, 1.02)]
    for k in range(n):
        front += [(y - .195 + .02 * (k % 2), tooth(k + .30)), (y - .128 + .03 * k / n, tooth(k + 1))]
    people.slab(m, front + [(y + .030, top - .015), (y + .085, top - .12)], x, .020, STEEL, 'tool')
    people.slab(m, [(y + .092, 1.02), (y + .052, 1.02), (y + .055, top - .13), (y + .096, top - .13)], x, .034, STEEL_LIGHT, 'tool')  # its back
    for z in (1.10, 1.10 + .30 * long):
        people.slab(m, [(y + .046, z), (y - .100, z), (y - .100, z + .060), (y + .046, z + .060)], x, .030, SIDE, 'tool')


def jerkin(m):
    # Hide, open at the sides, laced; and what a day leaves on it.
    for f in (-1, 1):
        y = f * 1.0
        m.loft([((0, y * .286, .760), (.200, 0, 0), (0, .018, 0)), ((0, y * .264, .900), (.205, 0, 0), (0, .018, 0)), ((0, y * .214, 1.060), (.200, 0, 0), (0, .018, 0)), ((0, y * .216, 1.200), (.196, 0, 0), (0, .018, 0)), ((0, y * .172, 1.300), (.150, 0, 0), (0, .016, 0))],
               6, HIDE_LIGHT if f < 0 else HIDE, lambda p: {'hips': max(0, min(1, (1.06 - p.z) / .2)), 'chest': max(0, min(1, (p.z - 1.06) / .2)), 'spine': .2}, caps=(True, True))
    m.upright([(.905, .278, .268), (.912, .296, .286), (.985, .286, .274), (.992, .27, .255)], 16, LEATHER_DARK, 'hips')
    m.box((0, -.288, .948), (.105, .030, .090), PEWTER, 'hips')
    m.box((0, -.302, .948), (.060, .012, .050), LEATHER_DARK, 'hips')
    m.loft([((.150, -.270, .930), (.062, 0, 0), (0, .014, 0)), ((.175, -.330, .74), (.082, 0, 0), (0, .014, 0)), ((.185, -.365, .56), (.074, 0, 0), (0, .014, 0))], 5, SIDE, {'hips': .55, 'skirt_F': .45}, caps=(True, True))  # a cloth in his belt
    # A maul for the wedges, at his left.
    m.tube([(.300, -.040, .97), (.330, -.020, .62)], .018, 6, WOOD, 'hips', caps=(True, True))
    m.tube([(.312, -.150, .955), (.312, -.140, .955), (.312, .070, .955), (.312, .080, .955)], [.052, .070, .070, .052], 9, lambda band, a: IRON if band != 1 else BARK, 'hips', caps=(True, True))


def head(m):
    people.face(m, skin=SKIN, wide=1.10, nose=1.75, mouth=None)
    m.upright([(1.35, .128, .118, 0, .004), (1.42, .132, .126, 0, -.004), (1.48, .120, .116, 0, .000)], 10, SKIN, 'head')  # as wide as his head
    m.tube([(0, -.176, 1.512), (0, -.198, 1.508)], [.034, .020], 7, FLUSH, 'head', caps=(True, True))
    for s in (-1, 1):
        m.box((.058 * s, -.156, 1.612), (.082, .034, .028), BEARD, 'head', turn=(0, -8 * s, 0))
        m.loft([((.012 * s, -.168, 1.492), (0, .018, 0), (0, 0, .022)), ((.070 * s, -.176, 1.480), (0, .024, 0), (0, 0, .034)), ((.140 * s, -.150, 1.440), (0, .018, 0), (0, 0, .024)), ((.180 * s, -.140, 1.462), (0, .006, 0), (0, 0, .008))], 6, BEARD_LIGHT, 'head', caps=(True, True))
        m.box((.166 * s, -.004, 1.565), (.034, .052, .074), SKIN, 'head', taper=.8)
    # The beard to his belt, plaited at the end, and never quite free of sawdust.
    m.loft([((0, -.070, 1.530), (.150, 0, 0), (0, .076, 0)), ((0, -.092, 1.450), (.168, 0, 0), (0, .094, 0)), ((0, -.140, 1.360), (.160, 0, 0), (0, .092, 0)), ((0, -.196, 1.260), (.128, 0, 0), (0, .070, 0)), ((0, -.236, 1.170), (.080, 0, 0), (0, .052, 0)), ((0, -.250, 1.120), (.044, 0, 0), (0, .040, 0))],
           10, lambda band, a: BEARD if (band + round(a * 2)) % 3 else BEARD_LIGHT, lambda p: {'head': max(0, min(1, (p.z - 1.38) / .1)), 'beard': max(0, min(1, (1.48 - p.z) / .1))}, caps=(True, True))
    m.tube([(0, -.250, 1.130), (0, -.252, 1.100)], .052, 8, SIDE, 'beard')
    m.tube([(0, -.252, 1.105), (0, -.262, 1.060), (0, -.258, 1.000)], [.040, .050, .008], 7, BEARD_LIGHT, 'beard', caps=(True, True))
    for x, z, w in ((-.070, 1.385, .030), (.082, 1.345, .026), (.020, 1.300, .028), (-.040, 1.240, .024), (.050, 1.215, .020)):
        m.box((x, -.235 - .30 * (1.385 - z), z), (w, .010, w * .8), DUST, 'beard', turn=(20, 0, 40))
    # A cloth tied over a bald head, its two ends behind.
    m.upright([(1.606, .152, .162, 0, .006), (1.614, .172, .182, 0, .006), (1.655, .170, .180, 0, .006), (1.735, .134, .146, 0, .010), (1.785, .066, .076, 0, .014), (1.792, .01, .01, 0, .014)], 14, lambda band, a: SHIRT_DARK if band == 1 else SIDE, 'head')
    for s in (-1, 1):
        m.loft([((.014 * s, .182, 1.640), (.018, 0, 0), (0, 0, .024)), ((.050 * s, .232, 1.580), (.030, .006, 0), (0, .006, .036)), ((.072 * s, .250, 1.480), (.034, .004, 0), (0, .010, .022))], 5, SIDE, 'head', caps=(True, True))


def log(m, at, half, thick, bone='load'):
    x, y, z = at
    end = lambda s, k: (x + s * half * k, y, z)
    m.tube([end(-1, 1), end(-1, .99), end(-.3, 1), end(.4, 1), end(1, .99), end(1, 1)], [thick * .90, thick, thick * 1.03, thick * .98, thick, thick * .90], 9, lambda band, a: BARK if (band + round(a * 1.6)) % 2 else BARK_DARK, bone, caps=(False, False))
    for s in (-1, 1):
        m.tube([end(s, .995), end(s, 1.005)], thick * .90, 9, CUT, bone, caps=(True, True))
        m.tube([end(s, 1.0), end(s, 1.012)], thick * .55, 9, RING, bone, caps=(True, True))
        m.tube([end(s, 1.0), end(s, 1.020)], thick * .32, 8, CUT, bone, caps=(True, True))


def load(m):
    # Four lengths of oak, roped on a frame, across a back that is wide enough for them.
    for at, half, thick in (((.01, .330, 1.070), .360, .092), ((-.02, .345, 1.250), .400, .096), ((.02, .330, 1.425), .370, .088), ((0, .470, 1.165), .330, .080)):
        log(m, at, half, thick)
    for s in (-1, 1):
        m.tube([(.185 * s, .235, .960), (.185 * s, .242, 1.530)], .020, 5, WOOD, 'load', caps=(True, True))
        m.tube([(.190 * s, .230, 1.535), (.190 * s, .400, 1.525), (.190 * s, .530, 1.250), (.190 * s, .550, 1.120), (.190 * s, .430, .990), (.190 * s, .240, .970)], .016, 5, SIDE, 'load')
        m.tube([(.170 * s, .200, 1.10), (.178 * s, .140, 1.330), (.182 * s, .050, 1.400), (.186 * s, -.070, 1.385), (.190 * s, -.180, 1.300), (.196 * s, -.250, 1.160), (.210 * s, -.265, 1.020)], .026, 5, LEATHER, 'chest')


r = Reach(EXTRA)
P = lambda body, right, tool=(0, 0, 0), left=None, load=0, beard=0, **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.85, .30, -.75), **more), {'load': (load, 0, 0), 'beard': (beard, 0, 0)})
TILLER = ('tool', (X, Y - .130, .965))  # the left hand, on the saw as well
WIDE = {'thigh_L': (-6, -9, 0), 'shin_L': (8, 0, 0), 'thigh_R': (2, 9, 0), 'shin_R': (6, 0, 0), 'at': (0, 0, -.012)}
HOLD = P(mix(WIDE, {'chest': (4, 0, -8), 'head': (0, 0, 8)}), (-.46, -.30, .96), (10, -10, 0), (.40, -.24, .90))
CARRY = P({'chest': (4, 0, 0)}, (-.50, -.22, 1.02), (34, -10, 0), load=4)
PULL = lambda chest, right, tool, left=TILLER, load=0, beard=0, step=moves.STEP, **body: P(mix(step, {'spine': (8, 0, 0), 'chest': (8, 0, chest), 'head': (-10, 0, -chest * .8)}, body), right, tool, left, load, beard)
FELL = lambda deep, right, tool, load: P(mix(moves.CROUCH, {'spine': (14 + deep, 0, 0), 'chest': (14, 0, 0), 'head': (-22, 0, 0), 'at': (0, 0, .05)}), right, tool, TILLER, load, 10)

ALL = [
    moves.idle(HOLD, sway={'load': 1.4, 'beard': 3}, glance=9, seconds=3.2),
    moves.run(CARRY, seconds=.7, lean=.8, reach=.92, bob=.055, sway={'load': 4, 'beard': 8}),
    # From the shoulder, teeth first.
    moves.act('attack', (0, HOLD), (.167, PULL(-34, (-.50, .06, 1.24), (-40, -20, 0), (.30, -.44, 1.08), -5, step=moves.BACK)), (.267, PULL(26, (-.10, -.66, 1.10), (84, 10, 0), (.42, -.02, 1.04), 8, -14)), (.42, PULL(22, (-.06, -.60, 1.04), (92, 20, 0), (.44, .02, 1.02), -5, 8)), (.75, mix(HOLD, {'load': (3, 0, 0)})), (1.0667, HOLD)),
    # Q: both hands on it, and back.
    moves.act('q', (0, HOLD), (.1, PULL(18, (-.26, -.60, 1.02), (80, 0, 0), step=moves.STEP)), (.2, PULL(-26, (-.44, -.02, 1.04), (76, 0, 0), step=moves.BACK, load=-8, beard=-16, spine=(-14, 0, 0))), (.3333, PULL(-22, (-.42, -.06, 1.03), (78, 0, 0), step=moves.BACK, load=6, beard=8, spine=(-10, 0, 0))), (.8667, HOLD)),
    # W is Fen's. He holds still for it.
    moves.act('w', (0, HOLD), (.2, mix(HOLD, {'head': (6, 0, -20), 'chest': (2, 0, -4)})), (.8, HOLD)),
    # E: where Fen was.
    moves.act('e', (0, PULL(0, (-.20, -.46, 1.24), (6, 40, 0), step=moves.CROUCH, load=8)), (.1, PULL(-14, (-.46, -.20, 1.14), (24, -14, 0), (.44, -.24, 1.10), -8, -14)), (.3, mix(HOLD, {'load': (5, 0, 0), 'at': (0, 0, -.03)})), (.8, HOLD)),
    # R: once through, and the tree comes down.
    moves.act('r', (0, HOLD), (.1667, PULL(20, (-.24, -.62, 1.04), (80, 0, 0), step=moves.STEP)), (.3333, PULL(-30, (-.46, .02, 1.08), (74, 0, 0), step=moves.BACK, load=-8, beard=-14, spine=(-14, 0, 0))),
              (.5, FELL(8, (-.20, -.60, .80), (92, 0, 0), 14)), (.75, FELL(2, (-.22, -.56, .84), (86, 0, 0), -4)), (1.4, HOLD)),
    moves.stunned(P({}, (-.44, -.28, .84), (30, 20, 0), (.42, -.18, .82), load=8), sway={'load': 6, 'beard': 10}),
    moves.claim((-.52, -.34, .84), r, tool=(4, -10, 0)),
    moves.recall(P(mix(WIDE, {'chest': (-3, 0, 0), 'head': (-8, 0, 0)}), (-.34, -.40, .98), (0, 0, 0), ('tool', (X, Y - .10, 1.0))), sway={'load': 2, 'beard': 4}),
    moves.death(HOLD, P({}, (-.48, -.36, .74), (34, 10, 0), (.40, -.24, .80), load=10), P({}, (-.42, -.40, 1.10), (64, 0, 0), (.32, -.40, 1.0), load=18)),
]

if __name__ == '__main__':
    rig, body = people.make('Odo', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('e', 0), ('e', .1), ('r', .3333), ('r', .5), ('recall', 0), ('death', 1.3)])
