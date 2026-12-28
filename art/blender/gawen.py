"""Gawen, the Longbowman (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/gawen.py -- <folder for pictures and the game's file> [--film]

Forty years on the wall, and the same bow: yew, taller than he is, bent by his own weight more than his arm. A sheaf of goose
feathers over his shoulder is wider than the shoulder. He holds the bow in his left hand and draws to the ear with the right.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import people
from clips import mirrored, mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN
from reach import Reach

RUSSET, RUSSET_LIGHT, RUSSET_DARK, YEW, YEW_LIGHT, YEW_DARK, GOOSE, GOOSE_DARK, WOOL, BEARD = '#8A5A3A', '#A87650', '#5C3B26', '#B8A06A', '#D3C08C', '#8A7345', '#E4DFD0', '#B9B2A0', '#6E6A58', '#C9C4B8'
X, Y = -people.GRIP[0], people.GRIP[1]  # in the left hand
GRIP_Z, HALF, BACK = .80, 1.0, .17
# The string's bone turns about a point far up the bow: a small turn draws its middle straight back.
EXTRA = [('tool', (X, Y, GRIP_Z), (X, Y, 1.10), 'hand_L'), ('string', (X, Y + BACK, GRIP_Z + 1.6), (X, Y + BACK, GRIP_Z + .8), 'tool')]
NOCK = (X, Y + BACK, GRIP_Z)


def model():
    m = hc.Model(seed=53)
    people.legs(m, WOOL, LEATHER_DARK, calf=RUSSET_DARK, thick=1.05)
    slits = lambda a: .13 if from_front(a) > 2.75 else -.02 if int((a + 10) * 4) % 2 else .02
    people.coat(m, RUSSET, RUSSET_LIGHT, RUSSET_DARK, hem=.52, wide=.29, gap=.26, folds=8, waist=.180, torn=slits)
    people.trunk(m, RUSSET, RUSSET, front=GOOSE_DARK, wide=1.10, deep=1.12)
    for z in (1.03, 1.10, 1.17):
        m.tube([(-.055, -.142, z), (.055, -.142, z)], .008, 4, LEATHER_DARK, 'chest' if z > 1.15 else 'spine')
    for side in (1, -1):
        people.arm(m, side, RUSSET_LIGHT if side > 0 else RUSSET, LEATHER if side > 0 else RUSSET_DARK, SKIN, wide=1.10, bell=.92, fingers=LEATHER_DARK if side < 0 else None)
    bracer(m)
    people.mantle(m, RUSSET_DARK, reach=.36, drop=1.105, segs=20, points=.06)
    people.cape(m, RUSSET_DARK, hem=.58, width=.40, flare=.38, folds=7, rise=lambda a: .05 * abs(math.sin(3 * a)))
    people.face(m, skin='#D9B296', nose=1.35, wide=1.02)
    head(m)
    people.belt(m, LEATHER_DARK, PEWTER)
    horn(m)
    quiver(m)
    bow(m)
    return m


def bracer(m):
    m.tube([(.334, -.028, .985), (.362, -.086, .882)], [.082, .076], 8, LEATHER, 'forearm_L')
    for t in (.2, .5, .8):
        x, y, z = .334 + .028 * t, -.028 - .058 * t, .985 - .103 * t
        m.ring((x, y, z), .080, .007, PEWTER, 'forearm_L', axis=(.23, -.48, -.85), segs=8)


def head(m):
    m.upright([(1.66, .150, .152, 0, .004), (1.57, .166, .164, 0, .012), (1.48, .158, .152, 0, .024), (1.44, .12, .12, 0, .035), (1.64, .13, .13)], 12, BEARD, 'head', arc=(FRONT + 1.05, FRONT + 2 * math.pi - 1.05))
    # A beard cut square, so that a string does not catch in it.
    m.upright([(1.505, .142, .148, 0, -.012), (1.455, .125, .150, 0, -.022), (1.385, .088, .115, 0, -.062), (1.37, .055, .07, 0, -.09), (1.44, .08, .08, 0, -.03)], 8, BEARD, 'head', arc=(FRONT - 1.25, FRONT + 1.25))
    for s in (-1, 1):
        m.box((.040 * s, -.166, 1.490), (.070, .030, .026), BEARD, 'head', turn=(0, 14 * s, 0))
        m.box((.055 * s, -.150, 1.612), (.060, .025, .018), BEARD, 'head', turn=(0, -8 * s, 0))
    # A bycocket: turned up behind, and drawn to a beak ahead.
    beak = lambda i, a: (1 + (.62 * max(0, math.cos(from_front(a))) ** 4 if i in (1, 2) else 0), (.085 * max(0, -math.cos(from_front(a))) if i in (1, 2) else 0))
    m.upright([(1.645, .152, .154, 0, .006), (1.632, .215, .215, 0, .01), (1.650, .220, .220, 0, .01), (1.672, .168, .170, 0, .008), (1.76, .148, .155, 0, .018), (1.825, .085, .105, 0, .045), (1.845, .02, .03, 0, .06)], 18,
              lambda band, a: RUSSET_LIGHT if band < 3 else RUSSET_DARK, 'head', shape=beak, caps=(False, True))
    m.upright([(1.662, .180, .182, 0, .008), (1.700, .172, .174, 0, .010)], 14, SIDE, 'head')
    for turned, long, colour in ((0, 1.0, GOOSE), (.16, .80, GOOSE_DARK)):
        at = lambda y, z, x=.165: (x + turned * .3, y, z)
        m.loft([(at(-.03, 1.675), (0, .012, 0), (.004, 0, 0)), (at(.08 * long, 1.79), (-.028, .032, -.015), (.003, .003, 0)), (at(.26 * long, 1.91), (-.030, .030, -.030), (.003, .003, 0)), (at(.44 * long, 1.94), (-.022, .022, -.030), (.003, .003, 0)), (at(.53 * long, 1.90), (0, .004, 0), (.003, 0, 0))],
               4, colour, 'head', caps=(True, True))


def horn(m):
    # A watchman's horn on the right hip, its mouth lit.
    m.tube([(-.165, -.12, .80), (-.205, -.08, .77), (-.230, -.01, .79), (-.235, .06, .86)], [.010, .020, .032, .048], 7, lambda band, a: GOOSE_DARK if band < 2 else GOOSE, 'hips', caps=(True, False))
    m.tube([(-.2345, .045, .845), (-.235, .058, .858)], [.030, .036], 7, LIGHT, 'hips')


def quiver(m):
    way = hc.Vector((-.42, .12, .90)).normalized()  # over the right shoulder
    foot = hc.Vector((.12, .215, .84))
    at = lambda d: foot + way * d
    m.tube([at(0), at(.02), at(.46), at(.49)], [.06, .074, .092, .098], 9, lambda band, a: RUSSET_DARK if band == 0 else LEATHER, 'chest')
    for d in (.10, .40):
        m.tube([at(d - .014), at(d + .014)], .098, 9, PEWTER if d > .3 else LEATHER_DARK, 'chest')
    people.strap(m, LEATHER_DARK, side=-1, wide=.034)
    # The sheaf: nine shafts, spread as a hand of cards is.
    aside = hc.Vector((0, 1, 0)).cross(way).normalized()
    deep = way.cross(aside)
    for i in range(9):
        lean = (i - 4) * .105
        out = (way + aside * lean + deep * (.10 if i % 2 else -.05)).normalized()
        p = at(.44) + aside * (.015 * (i - 4)) + deep * (.022 if i % 2 else -.022)
        tip = p + out * (.27 + .025 * (i % 2))
        m.tube([p, tip], .0065, 4, YEW_DARK, 'chest')
        colour = SIDE if i == 4 else GOOSE_DARK if i % 2 else GOOSE
        across = out.cross(hc.Vector((0, 1, 0))).normalized()
        for turned in (across, out.cross(across)):
            m.loft([(p + out * .12, turned * .010, out.cross(turned) * .003), (p + out * .16, turned * .036, out.cross(turned) * .003), (tip - out * .02, turned * .030, out.cross(turned) * .003), (tip, turned * .010, out.cross(turned) * .003)], 4, colour, 'chest', caps=(True, True))


def bow(m):
    # One stave, belly to the archer: thick at the grip, horn at the nocks; its middle looks along -Y.
    curve = lambda d: Y + BACK * (abs(d) / HALF) ** 2
    for s in (-1, 1):
        points = [(X, curve(d), GRIP_Z + d * s) for d in (.05, .25, .48, .70, .90)]
        m.tube(points, [.029, .034, .030, .023, .015], 7, lambda band, a: YEW_LIGHT if math.sin(a) > .2 else YEW, 'tool')
        m.tube([(X, curve(.89), GRIP_Z + .89 * s), (X, curve(HALF), GRIP_Z + HALF * s), (X, curve(HALF) - .045, GRIP_Z + (HALF + .07) * s)], [.018, .015, .004], 5, GOOSE, 'tool')
        for d in (.36, .60):  # bound where it began to split
            m.tube([(X, curve(d - .016), GRIP_Z + (d - .016) * s), (X, curve(d + .016), GRIP_Z + (d + .016) * s)], .036, 7, LEATHER_DARK, 'tool')
        m.tube([(X, curve(HALF) + .004, GRIP_Z + (HALF - .005) * s), NOCK], .0065, 4, GOOSE, ['tool', 'string'])
    m.tube([(X, Y, GRIP_Z - .10), (X, Y - .004, GRIP_Z), (X, Y, GRIP_Z + .10)], .036, 7, LEATHER, 'tool')
    # A cloth yard of ash, and a coal in the head of it.
    tail, tip = NOCK[1] - .005, NOCK[1] - .84
    m.tube([(X, tail, GRIP_Z), (X, tip, GRIP_Z)], .0085, 5, YEW_DARK, 'string')
    m.loft([((X, tip + .02, GRIP_Z), (.012, 0, 0), (0, 0, .012)), ((X, tip - .02, GRIP_Z), (.030, 0, 0), (0, 0, .010)), ((X, tip - .11, GRIP_Z), (.002, 0, 0), (0, 0, .002))], 4, LIGHT, 'string', caps=(True, True))
    for a in range(3):
        c, s = math.cos(a * 2.094 + 1.57), math.sin(a * 2.094 + 1.57)
        m.loft([((X + .022 * c, tail - .03, GRIP_Z + .022 * s), (.022 * c, 0, .022 * s), (-.002 * s, 0, .002 * c)), ((X + .013 * c, tail - .17, GRIP_Z + .013 * s), (.008 * c, 0, .008 * s), (-.002 * s, 0, .002 * c))], 4, GOOSE if a else SIDE, 'string', caps=(True, True))


r = Reach(EXTRA)
WIDE_ELBOW = (1, .6, .1)


def drawn(body, grip, bow_at, pull):
    """Bow in the left fist at `grip`, its angles `bow_at`, and the string `pull` degrees back in the right."""
    pose = r(body, left=grip, tool=bow_at)
    pose['string'] = (pull, 0, 0)
    out = r(pose, right=('string', NOCK), elbow=WIDE_ELBOW)
    out['string'] = (pull, 0, 0)
    return out


SIDEWAYS = mirrored({'chest': (2, 0, 42), 'spine': (0, 0, 14), 'head': (0, 0, -50), 'thigh_L': (14, -4, 0), 'shin_L': (12, 0, 0), 'foot_L': (8, 0, 0), 'thigh_R': (-24, 4, 0), 'shin_R': (20, 0, 0), 'at': (0, 0, -.035), 'skirt_F': (-8, 0, 0)})
AIM, EASED = (.10, -.64, 1.32), (.12, -.62, 1.28)
HOLD = r({'chest': (3, 0, -6), 'head': (-3, 0, 6)}, left=(.42, -.30, 1.10), tool=(4, -6, 0), right=(-.32, -.24, .96))
CARRY = r({'spine': (9, 0, 0), 'chest': (10, 0, 0)}, left=(.44, -.18, 1.02), tool=(52, 0, 0), right=(-.36, -.16, .96))
HALF_DRAWN = drawn(SIDEWAYS, AIM, (0, -16, -6), 9)
FULL = drawn(SIDEWAYS, AIM, (0, -16, -6), 18)
LET_GO = lambda grip, bow_at, body=SIDEWAYS: r(mix(body, {'chest': (0, 0, -6)}), left=grip, tool=bow_at, right=(-.46, .14, 1.36), elbow=WIDE_ELBOW)
LOOSED = LET_GO(AIM, (6, -14, -6))
KNEEL = mix(SIDEWAYS, {'at': (0, 0, -.06), 'thigh_R': (6, 0, 0), 'chest': (-4, 0, 0)})
SKY = mix(SIDEWAYS, {'spine': (-10, 0, 0), 'chest': (-14, 0, 6), 'head': (-16, 0, -4)})
UPWARD = (.10, -.50, 1.70)


def round_him(turned, up=0.0):
    """The bow held by its middle in both hands, level, and he turns with it."""
    return mix(r(mix(moves.CROUCH, {'spine': (6, 0, 0), 'chest': (4, 0, -14), 'head': (-6, 0, 10), 'cape': (24, 0, 0), 'at': (0, 0, .08)}), left=(.14, -.56, 1.10 + up), tool=(0, 84, 0), right=(-.16, -.54, 1.10 + up)), {'root': (0, 0, turned)})


ALL = [
    moves.idle(HOLD, glance=30, seconds=3.0),
    moves.run(CARRY, seconds=.6, reach=.95, bob=.045, lean=.8, free_left=False),
    moves.act('attack', (0, HOLD), (.12, HALF_DRAWN), (.233, FULL), (.267, LOOSED), (.45, LOOSED), (.8, HOLD), (1.0667, HOLD)),
    # Q: the long one, leaned into.
    moves.act('q', (0, HALF_DRAWN), (.1, drawn(KNEEL, AIM, (0, -8, -6), 15)), (.233, drawn(KNEEL, AIM, (0, -8, -6), 21)), (.267, LET_GO((.10, -.68, 1.30), (12, -8, -6), KNEEL)), (.55, LET_GO((.10, -.66, 1.28), (16, -8, -6), KNEEL)), (1.0, HOLD)),
    # W: the stave is a stave.
    moves.act('w', (0, round_him(100)), (.08, round_him(-10)), (.17, round_him(-130)), (.27, round_him(-250)), (.40, round_him(-360)), (.75, mix(HOLD, {'root': (0, 0, -360)}))),
    # E: drawn past the ear, and held to see whether it still can be.
    moves.act('e', (0, HALF_DRAWN), (.14, drawn(mix(SIDEWAYS, {'chest': (-4, 0, -4)}), (.10, -.66, 1.34), (-4, -16, -6), 23)), (.45, drawn(mix(SIDEWAYS, {'chest': (-5, 0, -5)}), (.10, -.66, 1.35), (-4, -16, -6), 24)), (.65, HALF_DRAWN), (1.0, HOLD)),
    # R: over the roofs. One leaves the string; the whole wall looses with him.
    moves.act('r', (0, HOLD), (.2, drawn(SKY, UPWARD, (-46, -8, -6), 10)), (.367, drawn(SKY, UPWARD, (-48, -8, -6), 20)), (.4, LET_GO(UPWARD, (-42, -8, -6), SKY)), (.75, LET_GO((.11, -.50, 1.68), (-38, -8, -6), SKY)),
              (1.0, r({'chest': (4, 0, -10), 'head': (-10, 0, 8)}, left=(.40, -.36, 1.24), tool=(6, -6, 0), right=(-.06, -.58, 1.24))), (1.4, HOLD)),
    moves.stunned(r({}, left=(.42, -.24, 1.06), tool=(10, -10, 0), right=(-.36, -.18, .84))),
    moves.claim((-.38, -.24, .60), r, left=(.34, -.42, .70), tool=(74, 0, 0)),
    moves.recall(r({'chest': (4, 0, 0), 'head': (12, 0, 0)}, left=(.10, -.40, 1.12), tool=(4, 0, 0), right=(-.02, -.38, 1.26))),
    moves.death(HOLD, r({}, left=(.40, -.24, 1.0), tool=(30, -20, 0), right=(-.36, -.22, .84)), r({}, left=(.32, -.40, 1.05), tool=(8, 0, 0), right=(-.38, -.38, 1.10))),
]

if __name__ == '__main__':
    rig, body = people.make('Gawen', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .233), ('attack', .267), ('q', .233), ('w', .17), ('e', .14), ('r', .367), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
