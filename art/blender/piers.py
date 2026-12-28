"""Piers, the Fletcher (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/piers.py -- <folder for pictures and the game's file> [--film]

He feathered the arrows for a war that did not come, and has them all still. They stand out of the barrel on his back like
the tail of a peacock; his bow is short and held flat, and takes three heads at once: a needle, a leaf and a knob.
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

JERKIN, JERKIN_LIGHT, JERKIN_DARK, GOOSE, GOOSE_DARK, FOX, MOSS, ASH, STAVE, STAVE_DARK, HAIR, LINEN = '#7C6A44', '#A08C5E', '#4E4229', '#E4DECE', '#B0A890', '#A05A42', '#76836A', '#B99A68', '#8A5A34', '#5C3A22', '#A8522E', '#D8CDB4'
X, Y = people.GRIP
Z0, HALF, BACK = .80, .56, .17
EXTRA = [('tool', (X, Y, Z0), (X, Y, 1.10), 'hand_R'), ('string', (X, Y + BACK, Z0 + 1.1), (X, Y + BACK, Z0 + .3), 'tool'), ('quiver', (.0, .20, 1.0), (.0, .24, 1.4), 'chest')]
NOCK = (X, Y + BACK, Z0)


def model():
    m = hc.Model(seed=89)
    people.legs(m, JERKIN_DARK, LEATHER_DARK, calf=LINEN, thick=.86)
    people.coat(m, JERKIN, JERKIN_LIGHT, JERKIN_DARK, hem=.62, wide=.255, gap=.30, folds=8, waist=.158, torn=lambda a: -.03 if math.sin(8 * a) > 0 else .02)
    people.trunk(m, JERKIN, JERKIN_LIGHT, front=LINEN, wide=.92, deep=.96)
    for side in (1, -1):
        people.arm(m, side, LINEN, LEATHER, LEATHER, wide=.88, bell=.92, fingers=SKIN)
    people.cape(m, JERKIN_DARK, hem=.50, width=.44, flare=.36, folds=8, rise=lambda a: .10 * abs(math.sin(4 * a)))
    people.mantle(m, JERKIN_DARK, reach=.325, drop=1.13, segs=20, points=.075)
    people.face(m, skin='#E6BE9C', nose=1.15, wide=.96)
    head(m)
    people.belt(m, LEATHER_DARK, PEWTER)
    bench(m)
    quiver(m)
    bow(m)
    return m


def feather(m, foot, tip, wide, colour, bone, quill=GOOSE):
    """One feather from its foot to its tip, standing out to both sides."""
    f, t = hc.Vector(foot), hc.Vector(tip)
    along = (t - f).normalized()
    out = along.cross(hc.Vector((0, 1, 0))).normalized()
    flat = along.cross(out) * .006
    at = lambda k: f + (t - f) * k
    m.loft([(at(0), out * .006, flat), (at(.25), out * wide, flat), (at(.70), out * wide * .85, flat), (at(1), out * .006, flat)], 4, colour, bone, caps=(True, True))


def head(m):
    m.upright([(1.68, .148, .152, 0, .002), (1.58, .166, .164, 0, .010), (1.50, .158, .150, 0, .022), (1.45, .12, .11, 0, .035), (1.62, .13, .13)], 13, HAIR, 'head', arc=(FRONT + .95, FRONT + 2 * math.pi - .95),
              shape=lambda i, a: (1 + (.06 if round(a * 13 / 6.28) % 2 else 0) * (i in (1, 2, 3)), 0))
    m.upright([(1.47, .070, .060, 0, -.105), (1.42, .040, .045, 0, -.125), (1.375, .006, .008, 0, -.150)], 7, HAIR, 'head', caps=(True, True))  # a pointed beard
    for s in (-1, 1):
        m.box((.050 * s, -.152, 1.612), (.052, .022, .014), HAIR, 'head', turn=(0, -10 * s, 0))
    # A small cap in his side's colour, a brim like a bill, and the best feather he ever had.
    m.upright([(1.660, .160, .164), (1.700, .162, .166), (1.760, .130, .140, .010, .015), (1.800, .060, .075, .020, .030), (1.808, .01, .01, .020, .030)], 12, lambda band, a: SIDE if band else JERKIN_DARK, 'head')
    m.loft([((0, -.130, 1.672), (.125, 0, 0), (0, .016, .010)), ((0, -.215, 1.660), (.085, 0, 0), (0, .010, .008)), ((0, -.262, 1.652), (.012, 0, 0), (0, .004, .004))], 6, JERKIN_DARK, 'head', caps=(True, True))
    m.tube([(.148, -.02, 1.690), (.215, .06, 1.80), (.250, .15, 1.93)], [.009, .008, .004], 4, GOOSE_DARK, 'head')
    m.loft([((.158, -.008, 1.705), (0, .010, .004), (.004, 0, 0)), ((.205, .050, 1.785), (-.010, .050, -.030), (.005, 0, 0)), ((.240, .125, 1.895), (-.008, .058, -.030), (.005, 0, 0)), ((.262, .205, 2.005), (0, .010, -.004), (.002, 0, 0))], 4, GOOSE, 'head', caps=(True, True))


def bench(m):
    # A glue pot with a brush in it, a knife, and a hank of waxed thread.
    m.upright([(.74, .03, .03, .195, -.075), (.75, .052, .048, .195, -.075), (.83, .056, .052, .195, -.075), (.825, .044, .040, .195, -.075)], 8, IRON, 'hips', caps=(True, False))
    m.upright([(.815, .046, .042, .195, -.075), (.820, .01, .01, .195, -.075)], 8, ASH, 'hips')
    m.tube([(.190, -.075, .82), (.215, -.095, .95)], .008, 4, WOOD, 'hips')
    m.tube([(-.170, -.085, .93), (-.190, -.110, .80)], [.020, .014], 5, LEATHER, 'hips')
    m.tube([(-.165, -.080, .99), (-.170, -.085, .93)], .014, 5, STAVE, 'hips')
    for i in range(4):
        m.tube([(.045 + .012 * i, -.152, .94), (.05 + .016 * i, -.175, .80 + .008 * i)], .006, 4, LINEN, 'hips')


ARROWS = [(k, row) for row, n in ((0, 7), (1, 6)) for k in [i - (n - 1) / 2 for i in range(n)]]


def quiver(m):
    y = .275
    people.strap(m, LEATHER_DARK, side=1, wide=.040)
    at = lambda z, w, d, dy=0.0: (z, w, d, 0, y + dy)
    m.upright([at(.74, .06, .05), at(.76, .115, .085), at(1.00, .150, .100, .005), at(1.24, .175, .110, .010), at(1.23, .145, .080, .010)], 12, lambda band, a: LEATHER if band != 3 else LEATHER_DARK, 'quiver', caps=(True, False))
    for z, w, d in ((.80, .124, .092), (1.02, .155, .104)):
        m.upright([at(z - .02, w - .004, d - .002, .003), at(z, w + .008, d + .008, .003), at(z + .02, w, d, .003)], 12, SIDE, 'quiver')
    m.upright([at(1.21, .178, .113, .010), at(1.245, .186, .120, .010), at(1.262, .172, .106, .010)], 12, LEATHER_DARK, 'quiver')
    m.upright([at(1.20, .15, .085, .010), at(1.201, .01, .01, .010)], 12, JERKIN_DARK, 'quiver')
    for k, row in ARROWS:
        lean = math.radians(k * (15 if row == 0 else 13))
        foot = hc.Vector((.030 * k, y + .045 - .055 * row, 1.18))
        up = hc.Vector((math.sin(lean), .16 - .16 * row, math.cos(lean))).normalized()
        long = .62 - .05 * row - .010 * k * k
        m.tube([foot, foot + up * long], .0085, 4, ASH, 'quiver')
        colour = (SIDE, GOOSE, FOX)[(int(k * 2) + 20 + row) % 3]
        a, b = foot + up * (long - .23), foot + up * (long - .015)
        feather(m, a, b, .040, colour, 'quiver')
        m.loft([(a, (.004, 0, 0), (0, .006, 0)), (a + (b - a) * .3, (.004, 0, 0), (0, .036, 0)), (b, (.003, 0, 0), (0, .006, 0))], 4, GOOSE_DARK, 'quiver')


def bow(m):
    # As Ilse's it is modelled standing; he holds it flat. Its middle looks along -Y, the tips turn forward again.
    curve = lambda d: Y + BACK * (abs(d) / HALF) ** 1.7
    for s in (-1, 1):
        points = [(X, curve(d), Z0 + d * s) for d in (.04, .18, .34, .47)] + [(X, curve(HALF), Z0 + HALF * s), (X, curve(HALF) - .055, Z0 + (HALF + .085) * s)]
        m.tube(points, [.026, .034, .030, .024, .017, .008], 6, lambda band, a: STAVE if math.sin(a) > .2 else STAVE_DARK, 'tool')
        m.tube([(X, curve(.26), Z0 + .25 * s), (X, curve(.28), Z0 + .28 * s)], .038, 6, SIDE, 'tool')
        m.tube([(X, curve(HALF) + .004, Z0 + (HALF - .004) * s), NOCK], .0065, 4, GOOSE, ['tool', 'string'])
    m.tube([(X, Y, Z0 - .075), (X, Y - .004, Z0), (X, Y, Z0 + .075)], .034, 7, LEATHER, 'tool')
    # Three on the string: bodkin, broadhead, blunt.
    tail = NOCK[1] - .004
    for k, long in ((-1, .56), (0, .62), (1, .56)):
        a = math.radians(13 * k)
        way = hc.Vector((0, -math.cos(a), math.sin(a)))
        foot = hc.Vector((X, tail, Z0 + .012 * k))
        tip = foot + way * long
        side = hc.Vector((0, math.sin(a), math.cos(a)))
        m.tube([foot, tip], .0085, 4, ASH, 'string')
        p = lambda d, w, t=.008: (tip + way * d, side * w, hc.Vector((t, 0, 0)))
        if k < 0:
            m.loft([p(-.02, .014, .014), p(.04, .016, .016), p(.16, .001, .001)], 4, '#D3D6DA', 'string', caps=(True, True))
        elif k == 0:
            m.loft([p(-.02, .012), p(-.01, .050), p(.05, .038), p(.125, .001, .001)], 4, LIGHT, 'string', caps=(True, True))
        else:
            m.loft([p(-.02, .014, .014), p(.02, .036, .036), p(.075, .038, .038), p(.085, .026, .026)], 7, STAVE, 'string', caps=(True, True))
        for b in (0, 2.094, 4.189):
            out = side * math.cos(b) + hc.Vector((1, 0, 0)) * math.sin(b)
            m.loft([(foot + way * .03 + out * .020, out * .018, way.cross(out) * .002), (foot + way * .13 + out * .012, out * .006, way.cross(out) * .002)], 4, SIDE if k == 0 else GOOSE, 'string', caps=(True, True))


r = Reach(EXTRA)
OUT = (.9, .5, -.3)


def drawn(body, grip, tool, pull):
    """The bow in the right fist at `grip`, and the string `pull` degrees back in the left."""
    pose = r(body, right=grip, tool=tool)
    pose['string'] = (pull, 0, 0)
    out = r(pose, left=('string', NOCK), elbow_left=OUT)
    out['string'] = (pull, 0, 0)
    return out


FLAT = (0, 90, 0)  # the stave level across, the arrows ahead
ASIDE = {'chest': (2, 0, 30), 'spine': (0, 0, 10), 'head': (0, 0, -36), 'thigh_L': (12, -4, 0), 'shin_L': (12, 0, 0), 'foot_L': (8, 0, 0), 'thigh_R': (-24, 4, 0), 'shin_R': (20, 0, 0), 'at': (0, 0, -.035), 'skirt_F': (-8, 0, 0)}
AIM = (-.08, -.62, 1.20)
HOLD = drawn({'chest': (4, 0, 10), 'head': (-2, 0, -10), 'thigh_L': (-4, -4, 0), 'thigh_R': (-8, 4, 0), 'shin_R': (12, 0, 0), 'shin_L': (6, 0, 0), 'at': (0, 0, -.012)}, (-.18, -.50, 1.02), (24, 78, 0), 2)
CARRY = r({'spine': (8, 0, 0), 'chest': (8, 0, 0)}, right=(-.40, -.24, 1.0), tool=(38, 62, 0), left=(.36, -.10, .92))
HALF_DRAWN, FULL = drawn(ASIDE, AIM, FLAT, 8), drawn(ASIDE, AIM, FLAT, 18)
LET_GO = lambda grip=AIM, tool=(-8, 90, 0), body=ASIDE: r(mix(body, {'chest': (0, 0, 6)}), right=grip, tool=tool, left=(.42, .02, 1.24), elbow_left=OUT)
LOW = mix(ASIDE, moves.CROUCH, {'thigh_L': (40, 0, 0), 'shin_L': (-10, 0, 0), 'thigh_R': (0, 0, 0), 'at': (0, 0, .02)})

ALL = [
    moves.idle(HOLD, sway={'quiver': 1.5}, glance=18, seconds=2.6),
    moves.run(CARRY, sway={'quiver': 4}, seconds=.5333, reach=1.0, bob=.045, lean=.9),
    moves.act('attack', (0, HOLD), (.12, HALF_DRAWN), (.233, FULL), (.267, LET_GO()), (.45, LET_GO()), (.62, r(mix(ASIDE, {'chest': (0, 0, -14)}), right=(-.16, -.54, 1.08), tool=(10, 84, 0), left=(.16, .10, 1.52), elbow_left=OUT)), (.85, HOLD), (1.0667, HOLD)),
    # Q: five from the hip, all over the place.
    moves.act('q', (0, HALF_DRAWN), (.133, drawn(LOW, (-.08, -.62, 1.0), (-4, 90, 0), 20)), (.167, LET_GO((-.06, -.66, 1.0), (-14, 90, 0), LOW)), (.4, LET_GO((-.08, -.64, 1.02), (-10, 90, 0), LOW)), (.8, HOLD)),
    # W: a feather through his lips, and on with it.
    moves.act('w', (0, r({'chest': (4, 0, 0), 'head': (16, 0, 0)}, right=(-.16, -.44, 1.18), tool=(60, 60, 0), left=(.04, -.34, 1.44))), (.14, r({'chest': (4, 0, 0), 'head': (18, 0, 8)}, right=(-.18, -.44, 1.18), tool=(60, 60, 0), left=(.26, -.36, 1.46))),
              (.32, r({'chest': (4, 0, 0), 'head': (18, 0, 0)}, right=(-.14, -.44, 1.18), tool=(60, 60, 0), left=(-.02, -.44, 1.26))), (.7, HOLD)),
    # E: a hop to the side, loosing as he goes.
    moves.act('e', (0, drawn(mix(ASIDE, {'thigh_L': (-40, -10, 0), 'shin_L': (50, 0, 0), 'thigh_R': (30, 0, 0), 'shin_R': (30, 0, 0), 'at': (0, 0, .13), 'spine': (0, -10, 0)}), AIM, FLAT, 14)), (.1, LET_GO(AIM, (-10, 90, 0), mix(ASIDE, {'thigh_L': (-30, -14, 0), 'shin_L': (60, 0, 0), 'thigh_R': (36, 0, 0), 'shin_R': (20, 0, 0), 'at': (0, 0, .15), 'spine': (0, -12, 0)}))),
              (.24, LET_GO((-.08, -.62, 1.06), (-6, 90, 0), LOW)), (.6, HOLD)),
    # R: all three. He shows them first.
    moves.act('r', (0, drawn({'spine': (-4, 0, 0), 'chest': (-8, 0, 6), 'head': (-8, 0, -4)}, (-.14, -.46, 1.40), (-44, 90, 0), 4)), (.2, drawn({'spine': (-6, 0, 0), 'chest': (-12, 0, 6), 'head': (-14, 0, -4), 'at': (0, 0, .03)}, (-.12, -.44, 1.52), (-64, 90, 0), 12)),
              (.45, drawn(ASIDE, AIM, FLAT, 20)), (.7, drawn(ASIDE, AIM, FLAT, 22)), (1.2, HOLD)),
    moves.stunned(r({}, right=(-.36, -.20, .86), tool=(30, 50, 0), left=(.34, -.16, .84)), sway={'quiver': 6}),
    moves.claim((-.36, -.32, .66), r, tool=(20, 70, 0)),
    # Home: he runs a thumb along the fletching.
    moves.recall(r({'chest': (4, 0, 0), 'head': (18, 0, 0)}, right=(-.16, -.42, 1.10), tool=(30, 80, 0), left=(.02, -.40, 1.16)), sway={'quiver': 2}),
    moves.death(HOLD, r({}, right=(-.38, -.24, .84), tool=(40, 40, 0), left=(.34, -.22, .84)), r({}, right=(-.36, -.42, 1.12), tool=(10, 60, 0), left=(.30, -.38, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Piers', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .233), ('attack', .267), ('q', .167), ('w', .14), ('e', .1), ('r', .2), ('r', .7), ('recall', 0), ('claim', 0), ('death', 1.3)])
