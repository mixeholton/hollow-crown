"""Godwin, the Turnkey (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/godwin.py -- <folder for pictures and the game's file> [--film]

He locked the last cell, and there was nobody left to let him out. What stands in the coat now is a door, a cage and a
candle; it still goes its rounds, and it still counts.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE
from reach import Reach

COAT, COAT_LIGHT, COAT_DARK, DOOR, DOOR_LIGHT, DOOR_DARK, BRASS, BRASS_DARK, GLOVE, WAX, HOLLOW = '#62626E', '#848492', '#3E3E48', '#8E8880', '#ACA69C', '#605C58', '#BCA468', '#8A7444', '#4A3A30', '#F2EAD6', '#1C1820'
X, Y = people.GRIP
WRIST, HIP = (-X, Y, .80), (-.300, -.030, .915)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('chain', WRIST, (WRIST[0], WRIST[1], .50), 'hand_L'), ('keys', HIP, (HIP[0], HIP[1], .60), 'hips')]


def model():
    m = hc.Model(seed=191)
    people.legs(m, COAT_DARK, LEATHER_DARK, thick=1.4)
    people.coat(m, COAT, SIDE, COAT_DARK, hem=.21, wide=.395, gap=.30, folds=9, waist=.225)
    people.trunk(m, COAT, COAT_LIGHT, wide=1.42, deep=1.46)
    for side in (1, -1):
        people.arm(m, side, COAT, COAT_LIGHT, GLOVE, wide=1.44, bell=1.02, top=.88)
        s = '_L' if side > 0 else '_R'
        m.tube([(.286 * side, .018, 1.092), (.314 * side, .010, 1.030)], [.104, .102], 9, SIDE, {'upper_arm' + s: .6, 'forearm' + s: .4})
    people.cape(m, COAT_DARK, hem=.30, width=.46, flare=.43, folds=8, around=1.22)
    people.mantle(m, COAT_DARK, reach=.415, drop=1.120, segs=20, points=.045)
    cage(m)
    door(m)
    keys(m)
    manacle(m)
    great_key(m)
    return m


def plate(m, outline, y, thick, paint, edge, bone):
    """A plate that faces -Y, cut to `outline` [(x, z), …]."""
    near, far = ([m._vert((x, y + s * thick / 2, z), bone) for x, z in outline] for s in (-1, 1))
    m._face(near, paint)
    m._face(far[::-1], paint)
    for k in range(len(outline)):
        n = (k + 1) % len(outline)
        m._face([near[k], far[k], far[n], near[n]], edge)


def cage(m):
    # A collar, and where a head should be a cage with a candle in it.
    m.upright([(1.330, .150, .140), (1.400, .165, .160), (1.425, .120, .12)], 14, COAT_LIGHT, 'chest', arc=(FRONT + .35, FRONT + 2 * math.pi - .35))
    m.upright([(1.330, .110, .105), (1.405, .100, .100)], 12, HOLLOW, 'chest')
    m.upright([(1.405, .10, .10), (1.410, .205, .205), (1.450, .205, .205), (1.455, .16, .16), (1.457, .01, .01)], 14, lambda band, a: DOOR_DARK if band < 2 else IRON, 'head')
    for k in range(10):
        a = 2 * math.pi * (k + .5) / 10
        x, y = math.cos(a), math.sin(a)
        m.tube([(.190 * x, .190 * y, 1.44), (.205 * x, .205 * y, 1.60), (.185 * x, .185 * y, 1.76), (.120 * x, .120 * y, 1.86)], .0125, 5, DOOR_LIGHT if k % 2 else DOOR, 'head')
    for z, r0 in ((1.565, .206), (1.735, .194)):
        m.upright([(z - .013, r0, r0), (z - .012, r0 + .012, r0 + .012), (z + .012, r0 + .012, r0 + .012), (z + .013, r0, r0)], 14, DOOR_DARK, 'head')
    m.box((0, -.216, 1.650), (.085, .030, .110), DOOR_DARK, 'head')  # its lock
    m.box((0, -.233, 1.655), (.022, .010, .045), LIGHT, 'head')
    # The candle, run down on one side, with a flame as large as a face.
    m.upright([(1.455, .110, .105), (1.470, .078, .076), (1.560, .066, .066), (1.600, .070, .064), (1.596, .030, .030)], 10, WAX, 'head')
    for a, low in ((-1.2, 1.480), (.6, 1.520), (2.6, 1.470)):
        m.tube([(.064 * math.cos(a), .064 * math.sin(a), 1.600), (.074 * math.cos(a), .074 * math.sin(a), low + .03), (.074 * math.cos(a), .074 * math.sin(a), low)], [.012, .012, .016], 5, WAX, 'head')
    m.upright([(1.598, .018, .018), (1.625, .058, .055), (1.675, .066, .062), (1.735, .040, .038, .006), (1.810, .004, .004, .012)], 8, LIGHT, 'head')
    # A turnkey's cap on top of it.
    m.upright([(1.835, .150, .150), (1.850, .182, .186), (1.895, .186, .190), (1.900, .196, .200, 0, .010), (1.950, .222, .226, 0, .016), (1.985, .190, .19, 0, .02), (1.995, .01, .01, 0, .02)], 14, lambda band, a: COAT_DARK if band in (0, 1) else SIDE, 'head', caps=(False, True))
    m.loft([((0, -.165, 1.862), (.150, 0, 0), (0, .010, .012)), ((0, -.240, 1.842), (.130, 0, 0), (0, .008, .012)), ((0, -.285, 1.822), (.070, 0, 0), (0, .006, .010))], 6, HOLLOW, 'head', caps=(True, True))
    m.box((0, -.196, 1.905), (.045, .018, .050), BRASS, 'head')


def door(m):
    # A cell's door for a breastplate: arched, banded, with a barred window and a lock.
    y, worn = -.345, {'chest': .55, 'spine': .45}
    arch = lambda half, foot, spring, k: [(-half, foot), (half, foot)] + [(half * math.cos(math.pi * i / 8), spring + k * math.sin(math.pi * i / 8)) for i in range(9)]
    plate(m, arch(.215, .700, 1.150, .155), y, .050, DOOR_DARK, DOOR_DARK, worn)
    plate(m, arch(.185, .725, 1.150, .128), y - .022, .040, DOOR, DOOR_LIGHT, worn)
    for z in (.800, 1.005):
        m.box((0, y - .050, z), (.400, .022, .046), DOOR_DARK, worn)
        for x in (-.150, -.050, .050, .150):
            m.box((x, y - .064, z), (.022, .012, .022), DOOR_LIGHT, worn, turn=(0, 45, 0))
    m.box((0, y - .044, 1.150), (.215, .010, .120), HOLLOW, worn)
    m.box((0, y - .050, 1.150), (.190, .010, .096), LIGHT, worn)
    for x in (-.066, 0, .066):
        m.tube([(x, y - .064, 1.085), (x, y - .064, 1.215)], .011, 5, DOOR_DARK, worn)
    m.box((.125, y - .050, .905), (.075, .030, .085), BRASS_DARK, worn)
    m.box((.125, y - .067, .908), (.018, .010, .040), LIGHT, worn)
    for s in (-1, 1):  # it hangs from his shoulders
        m.tube([(.150 * s, y + .010, 1.255), (.165 * s, -.290, 1.300), (.175 * s, -.165, 1.362), (.170 * s, .0, 1.395), (.160 * s, .120, 1.365), (.140 * s, .205, 1.300)], .022, 5, LEATHER, 'chest')


def key(m, at, long, size, paint, bone, turn=0.0):
    """One that hangs from a ring by its bow."""
    x, y, z = at
    out = (math.cos(turn), math.sin(turn))
    m.ring((x, y, z - .028 * size), .026 * size, .008 * size, paint, bone, axis=(-out[1], out[0], 0), segs=7)
    m.tube([(x, y, z - .055 * size), (x, y, z - long)], .009 * size, 5, paint, bone)
    for k, w in ((.0, .040), (.026, .030)):
        m.box((x + out[0] * w * size / 2, y + out[1] * w * size / 2, z - long + .012 + k * size), (w * size, .012 * size, .015 * size), paint, bone, turn=(0, 0, math.degrees(turn)))


def keys(m):
    people.belt(m, LEATHER_DARK, None, z=.900)
    m.upright([(.875, .236, .212), (.880, .252, .228), (.925, .246, .222), (.930, .225, .20)], 14, LEATHER, 'hips')
    x, y, z = HIP
    m.ring((x - .020, y, z - .085), .092, .011, IRON, 'keys', axis=(1, 0, .1), segs=12)
    for k in range(5):
        a = -math.pi / 2 + (k - 2) * .50
        key(m, (x - .020, y + .092 * math.cos(a), z - .085 + .092 * math.sin(a)), (.21, .27, .24, .29, .20)[k], 1.25, (BRASS, PEWTER, BRASS_DARK, BRASS, IRON)[k], 'keys', turn=math.pi + .5 * (k - 2))


def manacle(m):
    # On his left wrist one end of it; the other is open, for whoever comes too near.
    x, y, z = WRIST
    m.tube([(.372, -.095, .885), (.390, -.130, .850)], [.058, .056], 9, DOOR_LIGHT, 'forearm_L')
    people.chain(m, [(x, y, z - .035 - .052 * k) for k in range(8)], 'chain', size=.036, colour=PEWTER)
    foot = z - .035 - .052 * 8 - .075
    m.ring((x, y, foot), .088, .020, DOOR_LIGHT, 'chain', axis=(0, 1, 0), segs=12)
    m.box((x, y, foot + .092), (.050, .044, .040), DOOR_DARK, 'chain')
    m.tube([(x, y - .024, foot), (x, y + .024, foot)], .100, 10, SIDE, 'chain', caps=(False, False))


def great_key(m):
    m.ring((X, Y, .345), .092, .024, BRASS, 'tool', axis=(1, 0, 0), segs=10)
    for z, r0 in ((.455, .042), (1.205, .048)):
        m.tube([(X, Y, z - .025), (X, Y, z - .012), (X, Y, z + .012), (X, Y, z + .025)], [.030, r0, r0, .030], 9, BRASS_DARK, 'tool')
    m.tube([(X, Y, .440), (X, Y, .80), (X, Y, 1.620)], [.030, .027, .034], 8, BRASS, 'tool')
    m.tube([(X, Y, .620), (X, Y, .985)], .034, 8, LEATHER_DARK, 'tool')
    m.tube([(X, Y, 1.060), (X, Y, 1.140)], .042, 8, SIDE, 'tool')
    m.tube([(X, Y, 1.610), (X, Y, 1.655)], [.045, .026], 8, BRASS_DARK, 'tool')
    # The bit: its teeth at -Y, which is down when it lies level.
    people.slab(m, [(Y - .020, 1.270), (Y - .235, 1.270), (Y - .235, 1.345), (Y - .150, 1.345), (Y - .150, 1.395), (Y - .265, 1.395), (Y - .265, 1.480), (Y - .175, 1.480), (Y - .175, 1.520), (Y - .245, 1.520), (Y - .245, 1.590), (Y - .020, 1.590)], X, .055, BRASS, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, chain=(0, 0, 0), **more: r(body, right=right, tool=tool, left=left, elbow=(.8, .32, -.8), chain=chain, **more)
BROAD = {'thigh_L': (-6, -8, 0), 'shin_L': (10, 4, 0), 'thigh_R': (-4, 8, 0), 'shin_R': (8, -4, 0), 'at': (0, 0, -.015)}
RATTLE = lambda x, y=0: {'keys': (x, y, 0)}
HOLD = P(mix(BROAD, {'chest': (2, 0, 4), 'head': (0, 0, -4)}), (-.55, -.28, .98), (8, -16, 0), (.54, -.18, .92))
CARRY = P({'spine': (4, 0, 0), 'chest': (4, 0, 0)}, (-.54, -.22, 1.04), (-34, -12, 0), chain=(26, 0, 0))
UP = P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, -26), 'head': (4, 0, 20)}, RATTLE(14)), (-.44, -.10, 1.58), (-46, 0, 0), (.42, -.44, 1.10), (-14, 0, 0))
DOWN = P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (16, 0, 18), 'head': (-16, 0, -14)}, RATTLE(-24)), (-.18, -.64, 1.06), (96, 0, 0), (.56, .02, 1.00), (30, 0, 0))
WHIRL = lambda turned, up=1.62: P(mix(BROAD, {'spine': (-4, 0, 0), 'chest': (-6, 0, 0), 'head': (-4, 0, 0), 'cape': (18, 0, 0)}, RATTLE(0, 24)), (-.60, -.26, .98), (10, -30, 0), (.24, -.16, up), (0, 84, turned))

ALL = [
    moves.idle(HOLD, glance=14, seconds=3.2, sway={'keys': 5, 'chain': 6}),
    moves.run(CARRY, seconds=.6667, lean=.6, reach=.95, bob=.045, sway={'keys': 14, 'chain': 10}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0)}, RATTLE(16))), (.75, mix(HOLD, RATTLE(8))), (1.0667, HOLD)),
    # Q: flat round before him, with all of them ringing.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (0, 0, -10), 'chest': (0, 0, -36), 'head': (0, 0, 36)}, RATTLE(20, 10)), (-.64, .04, 1.12), (90, 0, -70), (.40, -.42, 1.04))),
              (.2, P(mix(moves.STEP, {'spine': (10, 0, 6), 'chest': (8, 0, 14), 'head': (-10, 0, -14)}, RATTLE(-30)), (-.20, -.64, 1.06), (92, 0, 0), (.60, -.06, 1.02), (0, 30, 0))),
              (.3, P(mix(moves.STEP, {'spine': (8, 0, 12), 'chest': (6, 0, 38), 'head': (-8, 0, -40)}, RATTLE(-10, -20)), (.16, -.60, 1.06), (92, 0, 64), (.62, .06, 1.04), (0, 40, 0))), (.8333, HOLD)),
    # W: the open end thrown out before him, and then he leans back on it.
    moves.act('w', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, 34), 'head': (4, 0, -28)}, RATTLE(8)), (-.56, -.30, 1.00), (10, -16, 0), (.60, .16, 1.36), (70, 0, 0))),
              (.2, P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (8, 0, -26), 'head': (-14, 0, 20)}, RATTLE(-18)), (-.62, -.04, 1.00), (10, -26, 0), (.16, -.66, 1.16), (-88, 0, 0))),
              (.4, P(mix(moves.BACK, {'spine': (-10, 0, 0), 'chest': (-8, 0, 16), 'head': (4, 0, -12)}, RATTLE(12)), (-.60, -.10, 1.00), (10, -26, 0), (.44, -.34, 1.10), (-80, 0, 0))), (.9, HOLD)),
    # E: shut.
    moves.act('e', (0, P(mix(BROAD, {'spine': (-4, 0, 0), 'chest': (-6, 0, 0), 'head': (-4, 0, 0)}), (-.52, -.40, 1.14), (0, 40, 0), (.54, -.38, 1.12))), (.1, P(mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (4, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .07)}, RATTLE(-20)), (-.32, -.56, 1.02), (0, 80, 0), (.30, -.58, 1.06), (-10, 0, 0))),
              (.4, P(mix(moves.CROUCH, {'spine': (6, 0, 0), 'chest': (2, 0, 0), 'head': (-4, 0, 0), 'at': (0, 0, .08)}, RATTLE(8)), (-.32, -.56, 1.04), (0, 80, 0), (.30, -.58, 1.08), (6, 0, 0))), (.8333, HOLD)),
    # R: round and round over his head, and down among them.
    moves.act('r', (0, HOLD), (.0667, WHIRL(-20, 1.40)), (.1333, WHIRL(90)), (.2, WHIRL(200)), (.2667, WHIRL(310)), (.3667, P(mix(moves.CROUCH, {'spine': (18, 0, 0), 'chest': (16, 0, -8), 'head': (-24, 0, 6), 'at': (0, 0, .04)}, RATTLE(-34)), (-.62, -.24, .84), (20, -30, 0), (.20, -.62, .76), (-64, 0, 0))),
              (.7, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (12, 0, -8), 'head': (-20, 0, 6), 'at': (0, 0, .06)}, RATTLE(12)), (-.62, -.24, .88), (20, -30, 0), (.24, -.58, .86), (-40, 0, 0))), (1.3333, HOLD)),
    moves.stunned(P({}, (-.54, -.20, .86), (150, 0, 0), (.50, -.16, .84)), sway={'keys': 12, 'chain': 10}),
    moves.claim((-.56, -.34, .74), r, tool=(8, -6, 0)),
    # Home: the great key put to a lock that is not there.
    moves.recall(P(mix(BROAD, {'chest': (2, 0, 0), 'head': (12, 0, 0)}), (-.18, -.46, 1.08), (172, 0, 0), (.50, -.24, .92)), sway={'keys': 4, 'chain': 6}),
    moves.death(HOLD, P(RATTLE(-20), (-.52, -.26, .86), (110, 0, 0), (.46, -.22, .84), (-20, 0, 0)), P(RATTLE(-10, 16), (-.50, -.42, 1.10), (74, 0, 0), (.42, -.40, 1.0), (-60, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Godwin', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .2), ('e', .1), ('r', .2), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
