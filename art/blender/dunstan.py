"""Dunstan, the Ploughman (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/dunstan.py -- <folder for pictures and the game's file> [--film]

The oxen were eaten the first winter. He put the yoke on himself, hung a lantern on either end to see the furrow by, and has
been ploughing the palace grounds ever since.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

SMOCK, SMOCK_LIGHT, SMOCK_DARK, EARTH, EARTH_LIGHT, STRAW, STRAW_LIGHT, STRAW_DARK, MADDER, HANDS, HORN, HORN_TIP, STEEL, YOKE = '#93886A', '#B6AC8C', '#5C5442', '#5E4630', '#806244', '#CDB068', '#E4CC8A', '#9A8048', '#A85048', '#B9866A', '#E0D4B8', '#5A4A3C', '#C6CCD0', '#7E5A38'
X, Y = people.GRIP
END = (.585, .185, 1.395)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('lamp_L', END, (END[0], END[1], END[2] - .3), 'chest'), ('lamp_R', (-END[0], END[1], END[2]), (-END[0], END[1], END[2] - .3), 'chest')]


def model():
    m = hc.Model(seed=167)
    people.legs(m, EARTH, LEATHER_DARK, calf=EARTH_LIGHT, thick=1.32)
    people.coat(m, SMOCK, SIDE, SMOCK_DARK, hem=.42, wide=.345, gap=0, folds=10, waist=.212)
    people.trunk(m, SMOCK, SMOCK_LIGHT, wide=1.36, deep=1.42)
    for side in (1, -1):
        people.arm(m, side, SMOCK, SMOCK_LIGHT, HANDS, wide=1.42, bell=.80, bare=HANDS, top=.90)
        s = '_L' if side > 0 else '_R'
        m.tube([(.288 * side, .018, 1.090), (.316 * side, .008, 1.028)], [.104, .102], 9, SMOCK_LIGHT, {'upper_arm' + s: .6, 'forearm' + s: .4})
        for z in (.32, .20):  # rags bound round the shin
            m.tube([(.10 * side, .008, z - .028), (.10 * side, .010, z + .028)], .086, 8, STRAW_DARK, 'shin' + s)
    people.cape(m, EARTH, hem=.52, width=.44, flare=.37, folds=6, around=1.2, rise=lambda a: .06 * math.sin(7 * a))
    people.mantle(m, SMOCK_DARK, reach=.390, drop=1.105, segs=18, points=.06)
    head(m)
    yoke(m)
    lamps(m)
    belt(m)
    plough(m)
    return m


def head(m):
    people.face(m, skin=HANDS, wide=1.08, nose=1.35, mouth='#6E3E34')
    # Two days' beard, and a red cloth at the neck.
    m.upright([(1.405, .080, .085, 0, -.040), (1.435, .122, .124, 0, -.030), (1.485, .148, .146, 0, -.014), (1.515, .150, .150, 0, -.008)], 12, EARTH_LIGHT, 'head', arc=(FRONT - 1.5, FRONT + 1.5))
    m.upright([(1.325, .150, .140, 0, -.010), (1.375, .142, .138, 0, -.015), (1.415, .100, .10, 0, -.020)], 12, MADDER, 'chest')
    m.box((.045, -.165, 1.335), (.075, .045, .085), MADDER, 'chest', turn=(10, 0, -14), taper=1.4)
    for s in (-1, 1):
        m.box((.060 * s, -.158, 1.608), (.066, .030, .020), EARTH, 'head', turn=(0, -6 * s, 0))
    # A hat of straw, as wide as a gate, gnawed at the edge, and bound there in his side's colour: from above it hides the rest of him.
    gnawed = lambda i, a: ((1 + .035 * math.sin(5 * a) + .030 * math.sin(13 * a)) if i in (1, 2, 3) else 1, (-.030 * math.cos(2 * a) + .012 * math.sin(5 * a)) if i in (1, 2, 3) else 0)
    m.upright([(1.655, .170, .176, 0, .004), (1.625, .425, .425, 0, .006), (1.642, .427, .427, 0, .006), (1.657, .362, .363, 0, .006), (1.700, .176, .182, 0, .006)], 20, lambda band, a: STRAW_DARK if band == 0 else SIDE if band == 2 else STRAW if round(a * 20 / 6.2832) % 3 else STRAW_LIGHT, 'head', shape=gnawed)
    m.upright([(1.680, .178, .184, 0, .006), (1.738, .172, .178, 0, .008)], 12, SIDE, 'head')
    m.upright([(1.735, .168, .174, 0, .008), (1.800, .150, .158, 0, .012), (1.875, .095, .105, 0, .022), (1.905, .040, .045, 0, .030), (1.908, .01, .01, 0, .03)], 12, lambda band, a: STRAW_LIGHT if band == 1 else STRAW, 'head')
    # Three ears of the last corn in the band.
    for k in range(3):
        a = .5 + .20 * k
        p = lambda t, up: (.180 * math.cos(a) + t * math.cos(a), .180 * math.sin(a) + t * math.sin(a), 1.70 + up)
        m.tube([p(0, 0), p(.03, .14), p(.05, .20), p(.085, .30), p(.10, .345)], [.006, .006, .017, .015, .002], 5, lambda band, b: STRAW_DARK if band < 1 else STRAW_LIGHT, 'head')


def yoke(m):
    x, y, z = END
    m.tube([(-.62, y, z + .010), (-.40, y + .010, z - .010), (-.16, y + .020, z + .030), (0, y + .025, z + .045), (.16, y + .020, z + .030), (.40, y + .010, z - .010), (.62, y, z + .010)], [.042, .054, .064, .066, .064, .054, .042], 8, YOKE, 'chest')
    for s in (-1, 1):
        # The horns of those who bore it before him.
        m.tube([(.600 * s, y, z + .008), (.660 * s, y - .010, z + .028), (.735 * s, y - .040, z + .110), (.755 * s, y - .070, z + .220), (.735 * s, y - .090, z + .310)], [.050, .046, .037, .024, .004], 8, lambda band, a: IRON if band == 0 else HORN if band < 3 else HORN_TIP, 'chest')
        m.tube([(.235 * s, y + .017, z + .012), (.305 * s, y + .014, z + .002)], .071, 8, SIDE, 'chest')
        m.tube([(.470 * s, y + .008, z), (.510 * s, y + .006, z)], .058, 8, IRON, 'chest')
    # The bow that should go round an ox's neck.
    m.tube([(.150, y + .02, z + .10), (.158, y + .01, z - .02), (.200, .020, 1.375), (.172, -.165, 1.350), (.100, -.285, 1.265), (0, -.325, 1.225), (-.100, -.285, 1.265), (-.172, -.165, 1.350), (-.200, .020, 1.375), (-.158, y + .01, z - .02), (-.150, y + .02, z + .10)], .021, 6, WOOD, 'chest')
    m.ring((0, -.340, 1.175), .040, .010, IRON, 'chest', axis=(0, 1, 0), segs=8)
    people.chain(m, [(0, -.340, 1.108 - .034 * k) for k in range(4)], 'chest', size=.024)


def lamps(m):
    for s, bone in ((1, 'lamp_L'), (-1, 'lamp_R')):
        x, y, z = END[0] * s, END[1], END[2]
        people.chain(m, [(x, y, z - .055 - .034 * k) for k in range(3)], bone, size=.022)
        p = lambda dz, r0: (z - .15 - dz, r0, r0, x, y)
        m.upright([p(0, .014), p(.020, .062), p(.055, .080), p(.060, .060)], 8, IRON, bone, caps=(True, True))
        m.upright([p(.058, .058), p(.165, .062)], 8, LIGHT, bone, caps=(True, True))
        m.upright([p(.162, .066), p(.168, .080), p(.196, .076), p(.200, .05)], 8, SIDE, bone, caps=(True, True))
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            m.tube([(x + .066 * math.cos(a), y + .066 * math.sin(a), z - .205), (x + .070 * math.cos(a), y + .070 * math.sin(a), z - .320)], .008, 4, IRON, bone)


def belt(m):
    for z in (.905, .945):
        m.upright([(z - .018, .216, .192), (z, .236, .212), (z + .018, .216, .192)], 14, lambda band, a: STRAW if round(a * 14 / 6.2832) % 2 else STRAW_DARK, 'hips')
    # The seed bag, open: there is still some.
    m.upright([(.660, .03, .03, .225, -.120), (.675, .080, .070, .225, -.120), (.760, .096, .084, .225, -.120), (.830, .070, .062, .222, -.115), (.845, .084, .074, .222, -.115), (.838, .060, .052, .222, -.115), (.828, .01, .01, .222, -.115)], 9, lambda band, a: STRAW_LIGHT if band >= 5 else LEATHER, 'hips', caps=(True, False))
    m.tube([(.215, -.095, .82), (.190, -.070, .93)], .012, 4, LEATHER_DARK, 'hips')
    m.tube([(-.120, -.205, .92), (-.140, -.250, .80), (-.130, -.275, .69)], [.016, .015, .012], 5, STRAW, {'hips': .6, 'skirt_F': .4})


def plough(m):
    # Held like a pole: his two handles at the foot of it, the share at the top, its edge at -Y, which is down when it lies level.
    m.tube([(X, Y, .56), (X, Y, .80), (X, Y, 1.20), (X, Y - .010, 1.46)], [.030, .028, .034, .040], 7, WOOD, 'tool')
    for s in (-1, 1):
        m.tube([(X, Y, .66), (X + .055 * s, Y + .010, .56), (X + .115 * s, Y + .050, .42), (X + .125 * s, Y + .085, .36)], [.022, .023, .022, .020], 6, WOOD, 'tool')
    m.tube([(X - .085, Y + .020, .49), (X + .085, Y + .020, .49)], .014, 5, WOOD, 'tool')
    m.tube([(X, Y, 1.04), (X, Y, 1.12)], .042, 7, SIDE, 'tool')
    # The frame, the share, and the board that turns the earth over.
    people.slab(m, [(Y + .035, 1.24), (Y + .035, 1.47), (Y - .060, 1.50), (Y - .175, 1.70), (Y - .190, 1.42), (Y - .150, 1.26)], X, .036, IRON, 'tool')
    m.loft([((X, Y - .165, 1.34), (.055, 0, 0), (0, .020, 0)), ((X, Y - .185, 1.42), (.165, 0, 0), (0, .016, 0)), ((X, Y - .188, 1.58), (.110, 0, 0), (0, .016, 0)), ((X, Y - .190, 1.80), (.006, 0, 0), (0, .006, 0))], 6, STEEL, 'tool', caps=(True, True))
    m.loft([((X - .030, Y - .100, 1.56), (.012, .010, 0), (0, .070, .010)), ((X - .070, Y - .075, 1.42), (.014, .010, .004), (0, .110, .010)), ((X - .150, Y - .030, 1.28), (.014, .012, .010), (0, .115, .010)), ((X - .235, Y + .010, 1.18), (.010, .010, .010), (0, .085, .010))], 6, lambda band, a: PEWTER if band else STEEL, 'tool', caps=(True, True))
    m.tube([(X, Y + .030, 1.40), (X, Y - .040, 1.62), (X, Y - .110, 1.74)], [.016, .020, .004], 4, IRON, 'tool')
    for x, y, z in ((-.05, -.21, 1.47), (.06, -.212, 1.52), (-.17, -.075, 1.27)):
        m.box((X + x, Y + y, z), (.055, .024, .045), EARTH, 'tool', taper=.6)


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, **more: r(body, right=right, tool=tool, left=left, **more)
SWING = lambda x, y=0: {'lamp_L': (x, y, 0), 'lamp_R': (x, y, 0)}
BROAD = {'thigh_L': (-6, -8, 0), 'shin_L': (10, 4, 0), 'thigh_R': (-4, 8, 0), 'shin_R': (8, -4, 0), 'at': (0, 0, -.015)}
HAFT = ('tool', (X, Y, .60))
HOLD = P(mix(BROAD, {'spine': (4, 0, 0), 'chest': (4, 0, 6), 'head': (-6, 0, -6)}), (-.46, -.34, 1.00), (22, -26, 0), (.44, -.24, .92))
CARRY = P({'spine': (6, 0, 0), 'chest': (4, 0, 0)}, (-.46, -.28, 1.00), (66, -16, 0))
UP = P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, -22), 'head': (4, 0, 18)}, SWING(10)), (-.38, -.16, 1.54), (-44, 0, 0), HAFT)
DOWN = P(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (14, 0, 12), 'head': (-20, 0, -8)}, SWING(-26)), (-.18, -.60, 1.00), (100, 0, 0), HAFT)
PUSH = lambda deep, far: P(mix(moves.STEP, {'spine': (24, 0, 0), 'chest': (16, 0, 6), 'head': (-28, 0, -4), 'at': (0, -.02, -.03)}, SWING(-14)), (-.20, -.30 - far, .84), (102 + deep, 0, 0), (.16, -.30 - far, .86))
ROUND = lambda turned, out: mix(P(mix(BROAD, {'spine': (8, 0, 0), 'chest': (4, 0, 0), 'head': (-8, 0, 0), 'cape': (26, 0, 0), 'at': (0, 0, -.02)}, SWING(0, 0)), (-.40, -.52, .94), (100, 30, 0), (.04, -.52, 1.00)), {'root': (0, 0, turned), 'lamp_L': (0, -out, 0), 'lamp_R': (0, out, 0)})

ALL = [
    moves.idle(HOLD, sway={'lamp_L': 5, 'lamp_R': 5}, glance=12, seconds=3.0),
    moves.run(CARRY, sway={'lamp_L': 13, 'lamp_R': 13}, seconds=.6333, lean=.6, reach=.95, bob=.045),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0)}, SWING(20))), (.75, mix(HOLD, SWING(8))), (1.0667, HOLD)),
    # Q: he leans into it, and the ground opens before him.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (8, 0, 0), 'chest': (4, 0, -10), 'head': (-12, 0, 8)}, SWING(12)), (-.40, -.02, 1.08), (112, 0, 0), (.10, -.24, 1.06))), (.2, PUSH(6, .22)), (.36, PUSH(2, .32)), (.8667, HOLD)),
    # W: once about him, low.
    moves.act('w', (0, HOLD), (.0667, ROUND(-40, 0)), (.1667, ROUND(60, 30)), (.2667, ROUND(190, 46)), (.3667, ROUND(310, 34)), (.4667, ROUND(360, 10)), (.8, mix(HOLD, {'root': (0, 0, 360)}))),
    # E: into the traces, head down.
    moves.act('e', (0, PUSH(4, .04)), (.1333, mix(PUSH(2, .20), {'cape': (24, 0, 0)}, SWING(40))), (.3, mix(PUSH(4, .16), {'cape': (18, 0, 0)}, SWING(28))), (.7333, HOLD)),
    # R: the whole field with one blow.
    moves.act('r', (0, HOLD), (.2, P(mix(BROAD, {'spine': (-10, 0, 0), 'chest': (-16, 0, 0), 'head': (2, 0, 0), 'cape': (14, 0, 0), 'at': (0, 0, .05)}, SWING(16)), (-.22, -.10, 1.72), (-60, 0, 0), HAFT)), (.2667, P(mix(BROAD, {'spine': (-12, 0, 0), 'chest': (-16, 0, 0), 'head': (2, 0, 0), 'cape': (14, 0, 0), 'at': (0, 0, .06)}, SWING(16)), (-.22, -.10, 1.73), (-66, 0, 0), HAFT)),
              (.3667, P(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (20, 0, 0), 'head': (-30, 0, 0), 'at': (0, -.05, .04)}, SWING(-34)), (-.14, -.62, .74), (108, 0, 0), HAFT)), (.7, P(mix(moves.CROUCH, {'spine': (22, 0, 0), 'chest': (18, 0, 0), 'head': (-28, 0, 0), 'at': (0, -.05, .05)}, SWING(14)), (-.14, -.60, .76), (106, 0, 0), HAFT)), (1.4, HOLD)),
    moves.stunned(P({}, (-.46, -.20, .86), (150, 0, 0), (.40, -.16, .84)), sway={'lamp_L': 12, 'lamp_R': 12}),
    moves.claim((-.50, -.34, .74), r, tool=(10, -10, 0)),
    # Home: the share put down, both hands on the handles.
    moves.recall(P(mix(BROAD, {'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (6, 0, 0)}), (-.14, -.46, 1.06), (168, 0, 0), (.14, -.46, 1.08)), sway={'lamp_L': 5, 'lamp_R': 5}),
    moves.death(HOLD, P(SWING(-20), (-.46, -.26, .84), (110, 0, 0), (.40, -.22, .84)), P(SWING(-10), (-.44, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Dunstan', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .1667), ('w', .2667), ('e', .1333), ('r', .2667), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
