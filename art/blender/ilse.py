"""Ilse, the Huntmistress (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/ilse.py -- <folder for pictures and the game's file> [--film]

A bow strung with trap wire, a reel at the hip to wind it on, and a collar of antlers. She draws with the left hand.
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
from reach import Reach

BARK, BARK_DARK, MOSS, MOSS_DARK, HORN, HORN_DARK, HAIR, FLETCH = '#6B4E35', '#46331F', '#6F8248', '#46542E', '#D9CFB4', '#A2977B', '#8A4B2A', '#EFE6CC'
X, Y = people.GRIP
GRIP_Z = .80
# The string's bone turns about a point a metre up the bow: a small turn draws its middle straight back.
EXTRA = [('tool', (X, Y, GRIP_Z), (X, Y, 1.10), 'hand_R'), ('string', (X, Y + .15, GRIP_Z + 1.0), (X, Y + .15, GRIP_Z), 'tool'), ('reel', (-.205, -.02, .86), (-.30, -.02, .86), 'hips')]
NOCK = (X, Y + .15, GRIP_Z)


def model():
    m = hc.Model(seed=19)
    people.legs(m, BARK_DARK, LEATHER_DARK, calf=BARK, thick=.95)
    leaves = lambda a: -.05 if int((a + 10) * 5.5) % 2 else .03
    people.coat(m, MOSS, MOSS_DARK, MOSS_DARK, hem=.52, wide=.28, gap=.34, folds=10, waist=.165, torn=leaves)
    people.trunk(m, MOSS, MOSS, front=BARK, wide=.98)
    for z in (1.04, 1.11, 1.18):
        m.tube([(-.045, -.128, z), (.045, -.128, z + .03)], .006, 4, FLETCH, 'chest' if z > 1.15 else 'spine')
    for side in (1, -1):
        people.arm(m, side, MOSS_DARK if side > 0 else MOSS, BARK, SKIN, wide=.94, fingers=LEATHER_DARK)
        m.tube([(.336 * side, -.032, .98), (.36 * side, -.082, .885)], [.074, .070], 8, BARK, 'forearm' + ('_L' if side > 0 else '_R'))
    people.mantle(m, MOSS_DARK, reach=.335, drop=1.12, segs=18, points=.075)
    people.cape(m, BARK_DARK, hem=.40, width=.46, flare=.40, folds=8, rise=lambda a: .07 * abs(math.sin(4 * a)))
    people.face(m)
    head(m)
    antlers(m)
    people.belt(m, LEATHER, PEWTER)
    people.strap(m, LEATHER, side=1)
    quiver(m)
    reel(m)
    bow(m)
    return m


def head(m):
    m.upright([(1.68, .15, .152), (1.58, .168, .168, 0, .01), (1.49, .165, .16, 0, .02), (1.44, .14, .14, 0, .03), (1.46, .12, .12, 0, .03), (1.66, .13, .13)], 12, HAIR, 'head', arc=(FRONT + .95, FRONT + 2 * math.pi - .95))
    m.tube([(.06, .15, 1.50), (.10, .20, 1.40), (.12, .19, 1.28), (.13, .20, 1.15)], [.045, .048, .04, .014], 6, lambda band, a: HAIR, ['head', 'head', 'neck', 'chest'])  # a braid
    m.ring((.128, .197, 1.19), .026, .009, HORN, 'chest')
    # A hunter's cap: a bark brim pulled to a point ahead, a feather behind.
    beak = lambda i, a: (1 + (.42 * max(0, math.cos(from_front(a))) ** 5 if i in (1, 2) else 0), (-.02 * max(0, math.cos(from_front(a))) if i in (1, 2) else 0))
    m.upright([(1.645, .15, .152), (1.632, .205, .205, 0, .012), (1.648, .208, .208, 0, .012), (1.67, .168, .168, 0, .008), (1.75, .155, .16, 0, .02), (1.82, .095, .115, 0, .05), (1.84, .02, .03, 0, .07)], 16,
              lambda band, a: BARK_DARK if band < 3 else BARK, 'head', shape=beak, caps=(False, True))
    m.upright([(1.655, .176, .176, 0, .008), (1.69, .170, .171, 0, .010)], 14, SIDE, 'head')
    m.loft([((-.14, .06, 1.69), (0, .012, 0), (.004, 0, 0)), ((-.18, .16, 1.79), (0, .035, -.02), (.004, 0, 0)), ((-.21, .30, 1.90), (0, .03, -.03), (.004, 0, 0)), ((-.22, .40, 1.96), (0, .004, 0), (.003, 0, 0))], 4, lambda band, a: FLETCH if band < 2 else BARK_DARK, 'head', caps=(True, True))


def antlers(m):
    # The collar: they rise from her shoulders, open to the front, and hold nothing.
    for s in (-1, 1):
        beam = [(.12 * s, .10, 1.36), (.23 * s, .15, 1.46), (.34 * s, .13, 1.60), (.40 * s, .03, 1.74), (.38 * s, -.07, 1.86)]
        m.tube(beam, [.034, .030, .026, .020, .005], 6, lambda band, a: HORN_DARK if band == 0 else HORN, 'chest')
        for root, tip, thick in (((.24, .15, 1.47), (.30, .02, 1.56), .017), ((.33, .135, 1.59), (.46, .20, 1.72), .018), ((.385, .07, 1.70), (.52, .06, 1.82), .015)):
            mid = tuple((a + b) / 2 + (.02 if k == 2 else 0) for k, (a, b) in enumerate(zip(root, tip)))
            m.tube([(p[0] * s, p[1], p[2]) for p in (root, mid, tip)], [thick, thick * .8, .004], 5, HORN, 'chest')
    m.upright([(1.34, .10, .10), (1.375, .16, .15, 0, .01), (1.42, .145, .14, 0, .015), (1.41, .10, .10, 0, .015)], 12, BARK, 'chest')


def quiver(m):
    way = hc.Vector((-.36, .10, .93)).normalized()  # over the right shoulder
    foot = hc.Vector((.06, .19, .92))
    at = lambda d: tuple(foot + way * d)
    m.tube([at(0), at(.02), at(.42), at(.44)], [.05, .062, .072, .076], 8, lambda band, a: BARK_DARK if band != 1 else LEATHER, 'chest')
    for i, (dx, dy) in enumerate(((-.03, .02), (.025, .03), (.0, -.03), (.035, -.01))):
        p = foot + way * .42 + hc.Vector((dx, dy, 0))
        m.tube([p, p + way * (.12 + .02 * (i % 2))], .006, 4, HORN_DARK, 'chest')
        m.tube([p + way * .08, p + way * (.16 + .02 * (i % 2))], [.022, .016], 3, SIDE if i == 0 else FLETCH, 'chest')


def reel(m):
    # An iron wheel with a crank, the wire on it: a coal burns in the hub.
    for x in (-.205, -.27):
        m.ring((x, -.02, .86), .088, .012, IRON, 'reel', axis=(1, 0, 0), segs=12)
        for i in range(3):
            c, s = math.cos(i * math.pi / 3), math.sin(i * math.pi / 3)
            m.tube([(x, -.02 - .085 * c, .86 - .085 * s), (x, -.02 + .085 * c, .86 + .085 * s)], .007, 4, IRON, 'reel')
    m.tube([(-.21, -.02, .86), (-.265, -.02, .86)], .055, 9, PEWTER, 'reel')
    m.tube([(-.268, -.02, .86), (-.285, -.02, .86)], .024, 7, LIGHT, 'reel')
    m.tube([(-.285, -.02, .86), (-.29, -.07, .82), (-.33, -.07, .82)], .009, 5, PEWTER, 'reel')


def bow(m):
    # Two limbs with a gap at the grip's back, horn at the tips; its belly looks along -Y.
    curve = lambda d: Y + .15 * (d / .72) ** 2 - .03 * math.sin(math.pi * min(1, abs(d) / .72)) * 1.4
    for s in (-1, 1):
        points = [(X, curve(d * s), GRIP_Z + d * s) for d in (.05, .20, .38, .55, .67)]
        m.tube(points, [.024, .030, .025, .018, .013], 6, lambda band, a: BARK if band < 3 else BARK_DARK, 'tool')
        m.tube([(X, curve(.66), GRIP_Z + .66 * s), (X, curve(.72) - .005, GRIP_Z + .72 * s), (X, curve(.72) - .05, GRIP_Z + .79 * s)], [.017, .014, .004], 5, HORN, 'tool')
        for d in (.24, .42):
            m.tube([(X, curve(d - .012), GRIP_Z + (d - .012) * s), (X, curve(d + .012), GRIP_Z + (d + .012) * s)], .032, 6, HORN_DARK, 'tool')
        # The wire: fast at the limb, drawn back in the middle; it glows as wire does that has just been drawn.
        end = (X, curve(.72) + .003, GRIP_Z + .715 * s)
        m.tube([end, NOCK], .0055, 4, LIGHT, ['tool', 'string'])
    m.tube([(X, Y - .008, GRIP_Z - .09), (X, Y - .012, GRIP_Z), (X, Y - .008, GRIP_Z + .09)], .031, 7, LEATHER_DARK, 'tool')
    # An arrow always on it.
    tail, tip = NOCK[1] - .005, NOCK[1] - .66
    m.tube([(X, tail, GRIP_Z), (X, tip, GRIP_Z)], .0075, 5, HORN_DARK, 'string')
    m.loft([((X, tip + .02, GRIP_Z), (.026, 0, 0), (0, 0, .008)), ((X, tip - .09, GRIP_Z), (.002, 0, 0), (0, 0, .002))], 4, PEWTER, 'string', caps=(True, True))
    for a in range(3):
        c, s = math.cos(a * 2.094 + 1.57), math.sin(a * 2.094 + 1.57)
        m.loft([((X + .02 * c, tail - .03, GRIP_Z + .02 * s), (.02 * c, 0, .02 * s), (-.002 * s, 0, .002 * c)), ((X + .012 * c, tail - .14, GRIP_Z + .012 * s), (.008 * c, 0, .008 * s), (-.002 * s, 0, .002 * c))], 4, FLETCH if a else SIDE, 'string', caps=(True, True))


r = Reach(EXTRA)


def drawn(body, grip, bow_at, pull):
    """Bow in the right fist at `grip`, its angles `bow_at`, and the string `pull` degrees back in the left."""
    pose = r(body, right=grip, tool=bow_at)
    pose['string'] = (pull, 0, 0)
    out = r(pose, left=('string', NOCK), elbow_left=(1, .6, .1))
    out['string'] = (pull, 0, 0)
    return out


SIDEWAYS = {'chest': (2, 0, 44), 'spine': (0, 0, 14), 'head': (0, 0, -52), 'thigh_L': (12, -4, 0), 'shin_L': (12, 0, 0), 'foot_L': (8, 0, 0), 'thigh_R': (-22, 4, 0), 'shin_R': (20, 0, 0), 'at': (0, 0, -.035), 'skirt_F': (-8, 0, 0)}
HOLD = r({'chest': (4, 0, 8), 'head': (-2, 0, -10)}, right=(-.34, -.36, .96), tool=(24, 58, 10), left=(.30, -.30, .98))
CARRY = r({'spine': (9, 0, 0), 'chest': (10, 0, 0)}, right=(-.42, -.16, .90), tool=(70, 20, 0), left=(.36, -.16, .96))
AIM = (-.10, -.62, 1.36)
FULL = drawn(SIDEWAYS, AIM, (0, 26, 6), 22)
LOOSED = mix(drawn(mix(SIDEWAYS, {'chest': (0, 0, 6)}), (-.10, -.63, 1.35), (6, 24, 6), 0), {})
LOOSED = r(LOOSED, right=(-.10, -.63, 1.35), tool=(6, 24, 6), left=(.42, .16, 1.38), elbow_left=(1, .6, .1))
RAKED = drawn(mix(SIDEWAYS, {'at': (0, 0, -.05)}), AIM, (0, 62, 6), 26)


def wind(turned, back, body):
    """Winding the wire in: the right hand on the reel, the bow with it; the left hauls the line."""
    pose = r(body, right=(-.40, -.16 - .05 * math.cos(math.radians(turned)), .92 + .05 * math.sin(math.radians(turned))), tool=(60, 30, 0), left=(.14, -.56 + back, 1.16))
    pose['reel'] = (turned, 0, 0)
    return pose


ALL = [
    moves.idle(HOLD, glance=34, seconds=2.8),
    moves.run(CARRY, seconds=.5667, reach=1.08, bob=.065),
    moves.act('attack', (0, HOLD), (.13, mix(FULL, {'chest': (0, 0, -8)})), (.233, FULL), (.267, LOOSED), (.45, LOOSED), (.8, HOLD), (1.0667, HOLD)),
    # Q: a flat bow and a long arrow, from the blow on.
    moves.act('q', (0, RAKED), (.05, r(mix(SIDEWAYS, {'at': (0, 0, -.06), 'chest': (4, 0, 8)}), right=(-.10, -.64, 1.34), tool=(4, 62, 6), left=(.44, .20, 1.38), elbow_left=(1, .6, .1))),
              (.3, r(mix(SIDEWAYS, {'at': (0, 0, -.06), 'chest': (4, 0, 8)}), right=(-.10, -.62, 1.32), tool=(12, 62, 6), left=(.44, .20, 1.36), elbow_left=(1, .6, .1))), (.7, HOLD)),
    # W: she goes along the wire herself, feet first off the ground.
    moves.act('w', (0, wind(0, 0, mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (10, 0, -10), 'head': (-14, 0, 0)}))),
              (.1, wind(-160, .02, {'spine': (24, 0, 0), 'chest': (22, 0, -10), 'head': (-34, 0, 0), 'thigh_L': (24, 0, 0), 'shin_L': (40, 0, 0), 'thigh_R': (6, 0, 0), 'shin_R': (62, 0, 0), 'at': (0, -.04, .08), 'cape': (40, 0, 0), 'skirt_B': (30, 0, 0)})),
              (.3, wind(-520, .06, {'spine': (20, 0, 0), 'chest': (18, 0, -10), 'head': (-30, 0, 0), 'thigh_L': (10, 0, 0), 'shin_L': (40, 0, 0), 'thigh_R': (-10, 0, 0), 'shin_R': (50, 0, 0), 'at': (0, -.02, .05), 'cape': (30, 0, 0)})), (.65, mix(HOLD, {'reel': (-720, 0, 0)}))),
    # E: heels in, and somebody else comes along it.
    moves.act('e', (0, wind(0, 0, mix(moves.STEP, {'spine': (8, 0, 0)}))),
              (.12, wind(-140, .26, mix(moves.BACK, {'spine': (-12, 0, 0), 'chest': (-14, 0, 24), 'head': (14, 0, -16), 'thigh_L': (-26, 0, 0), 'shin_L': (10, 0, 0), 'at': (0, .10, -.08)}))),
              (.24, wind(-320, .10, mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-8, 0, 6), 'head': (10, 0, 0), 'thigh_L': (-26, 0, 0), 'shin_L': (10, 0, 0), 'at': (0, .10, -.08)}))),
              (.38, wind(-520, .30, mix(moves.BACK, {'spine': (-14, 0, 0), 'chest': (-14, 0, 24), 'head': (16, 0, -16), 'thigh_L': (-26, 0, 0), 'shin_L': (10, 0, 0), 'at': (0, .11, -.09)}))), (.8, mix(HOLD, {'reel': (-720, 0, 0)}))),
    # R: a horn call: the hand to her mouth, the bow up.
    moves.act('r', (0, r({'spine': (4, 0, 0)}, right=(-.40, -.30, 1.10), tool=(10, 20, 0), left=(.10, -.26, 1.40))),
              (.13, r({'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-16, 0, 0), 'cape': (12, 0, 0), 'at': (0, 0, .03)}, right=(-.42, -.14, 1.84), tool=(-10, 34, 0), left=(.05, -.22, 1.52))),
              (.6, r({'spine': (-9, 0, 0), 'chest': (-13, 0, 0), 'head': (-18, 0, 0), 'cape': (14, 0, 0), 'at': (0, 0, .035)}, right=(-.43, -.12, 1.86), tool=(-12, 38, 0), left=(.05, -.22, 1.54))), (1.0, HOLD)),
    moves.stunned(r({}, right=(-.40, -.18, .82), tool=(60, 20, 0), left=(.36, -.18, .84))),
    moves.claim((-.42, -.24, .56), r, tool=(78, 60, 0)),
    moves.recall(r({'chest': (-2, 0, 6), 'head': (-10, 0, 0), 'cape': (4, 0, 0)}, right=(-.42, -.24, 1.02), tool=(0, 6, 0), left=(.05, -.25, 1.50))),
    moves.death(HOLD, r({}, right=(-.42, -.24, .86), tool=(60, 30, 0), left=(.34, -.20, .84)), r({}, right=(-.40, -.40, 1.10), tool=(20, 0, 0), left=(.30, -.38, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Ilse', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1417), ('attack', .233), ('attack', .267), ('q', 0), ('w', .1), ('e', .12), ('r', .13), ('recall', 0), ('stunned', 0), ('claim', 0), ('death', 1.3)])
