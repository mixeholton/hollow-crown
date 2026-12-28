"""Fen of the Sawyers (docs/THEME.md §4), the dwarf at the other end of Odo's saw (odo.py).

    blender --background --factory-startup --python art/blender/fen.py -- <folder for pictures and the game's file> [--film]

He sets the wedges, says where it will fall, and has been right every time but one. He does not talk about the one.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import odo
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

COAT, COAT_LIGHT, COAT_DARK, SMOCK, HOSE, SKIN, FLUSH, HAIR, HAIR_LIGHT, BRASS, DUST = '#B07A3C', '#CC9A58', '#7A5228', '#D8C49C', '#54483C', '#D6A78A', '#BC6E58', '#D8D2C6', '#F0ECE4', '#B89448', '#E4C894'
X, Y = people.GRIP
MALLET = (-X, Y, .80)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('mallet', MALLET, (MALLET[0], MALLET[1], 1.10), 'hand_L'), ('beard', (0, -.150, 1.42), (0, -.230, 1.12), 'head'), ('tip', (0, .060, 1.90), (0, .260, 2.02), 'head')]


def model():
    m = hc.Model(seed=239)
    people.legs(m, HOSE, LEATHER_DARK, calf=LEATHER, thick=1.42)
    for s, x in (('_L', .10), ('_R', -.10)):
        m.tube([(x, .000, .470), (x, .004, .420)], [.098, .100], 9, SIDE, 'shin' + s)
    people.coat(m, COAT, SIDE, COAT_DARK, hem=.40, wide=.375, gap=.42, folds=8, waist=.252)
    people.trunk(m, COAT, COAT_LIGHT, front=SMOCK, wide=1.55, deep=1.56)
    for side in (1, -1):
        people.arm(m, side, COAT, COAT_LIGHT, LEATHER, wide=1.52, bell=1.16, top=.95)
        s = '_L' if side > 0 else '_R'
        m.tube([(.280 * side, .018, 1.108), (.308 * side, .012, 1.040)], [.112, .108], 9, SIDE, {'upper_arm' + s: .7, 'forearm' + s: .3})
    people.mantle(m, COAT_DARK, reach=.395, drop=1.135, segs=18, points=.035)
    head(m)
    cap(m)
    wedges(m)
    mallet(m)
    odo.saw(m, .56)
    return m


def head(m):
    people.face(m, skin=SKIN, eyes=None, wide=1.14, nose=.1, mouth=None)
    m.upright([(1.35, .120, .112, 0, .000), (1.42, .126, .120, 0, -.004), (1.48, .120, .116, 0, .000)], 10, SKIN, 'head')
    m.loft([((0, -.150, 1.560), (.026, 0, 0), (0, .016, 0)), ((0, -.200, 1.520), (.046, 0, 0), (0, .036, .016)), ((0, -.206, 1.480), (.040, 0, 0), (0, .030, .010))], 7, FLUSH, 'head', caps=(True, True))
    m.upright([(1.420, .128, .122, 0, .020), (1.500, .158, .156, 0, .018), (1.580, .168, .172, 0, .010), (1.645, .166, .172, 0, .008)], 12, lambda band, a: HAIR if round(a * 4) % 2 else HAIR_LIGHT, 'head', arc=(FRONT + 1.55, FRONT + 2 * math.pi - 1.55))
    # Glasses against the dust, as thick as a bottle; his eyes are behind them somewhere.
    m.upright([(1.560, .162, .164, 0, .002), (1.566, .176, .178, 0, .002), (1.606, .176, .178, 0, .002), (1.612, .162, .164, 0, .002)], 14, LEATHER_DARK, 'head')
    for s in (-1, 1):
        m.tube([(.066 * s, -.150, 1.586), (.068 * s, -.196, 1.586)], [.056, .052], 10, BRASS, 'head')
        m.tube([(.0675 * s, -.180, 1.586), (.068 * s, -.193, 1.586), (.068 * s, -.202, 1.586)], [.044, .042, .018], 10, LIGHT, 'head', caps=(True, True))
        m.box((.066 * s, -.158, 1.650), (.088, .040, .026), HAIR, 'head', turn=(0, 10 * s, 0))
        # A moustache that he can tuck behind his ears, and does.
        m.loft([((.010 * s, -.182, 1.468), (0, .020, 0), (0, 0, .024)), ((.080 * s, -.194, 1.458), (0, .028, 0), (0, 0, .042)), ((.170 * s, -.164, 1.420), (0, .022, 0), (0, 0, .034)), ((.240 * s, -.130, 1.440), (0, .014, 0), (0, 0, .020)), ((.278 * s, -.115, 1.490), (0, .005, 0), (0, 0, .008))], 6, HAIR_LIGHT, 'head', caps=(True, True))
        m.box((.172 * s, -.004, 1.535), (.040, .058, .080), SKIN, 'head', taper=.8)
    paint = lambda band, a: HAIR if (band + round(a * 2)) % 3 else HAIR_LIGHT
    m.loft([((0, -.072, 1.500), (.150, 0, 0), (0, .074, 0)), ((0, -.100, 1.430), (.162, 0, 0), (0, .090, 0)), ((0, -.150, 1.340), (.146, 0, 0), (0, .084, 0)), ((0, -.204, 1.250), (.114, 0, 0), (0, .060, 0))], 10, paint, lambda p: {'head': max(0, min(1, (p.z - 1.38) / .1)), 'beard': max(0, min(1, (1.48 - p.z) / .1))}, caps=(True, True))
    for s in (-1, 1):  # two plaits, one a side of the saw
        m.tube([(.062 * s, -.205, 1.280), (.076 * s, -.248, 1.190), (.084 * s, -.262, 1.110), (.088 * s, -.268, 1.040), (.090 * s, -.262, .985)], [.054, .050, .044, .036, .008], 7, paint, 'beard', caps=(True, True))
        m.tube([(.0865 * s, -.266, 1.075), (.088 * s, -.268, 1.045)], .046, 7, SIDE, 'beard')


def cap(m):
    # Tall and pointed: from up on the log it is the first thing that anybody sees of him.
    m.upright([(1.632, .162, .170, 0, .006), (1.638, .186, .194, 0, .006), (1.690, .184, .192, 0, .008), (1.698, .160, .168, 0, .010)], 14, lambda band, a: SMOCK, 'head')
    m.upright([(1.690, .160, .168, 0, .010), (1.760, .140, .150, 0, .024), (1.840, .104, .112, 0, .046), (1.910, .070, .076, 0, .076), (1.920, .02, .02, 0, .080)], 12, lambda band, a: SIDE, 'head', caps=(False, True))
    m.tube([(0, .060, 1.880), (0, .110, 1.950), (0, .180, 1.985), (0, .250, 1.965), (0, .290, 1.900)], [.078, .064, .046, .032, .016], 8, SIDE, 'tip', caps=(True, True))
    m.upright([(1.855, .010, .010, 0, .296), (1.868, .032, .032, 0, .296), (1.898, .032, .032, 0, .296), (1.912, .010, .010, 0, .296)], 8, SMOCK, 'tip', caps=(True, True))
    m.box((-.120, -.135, 1.700), (.018, .018, .170), WOOD, 'head', turn=(16, 24, 0))  # what he marks the line with


def wedge(m, at, bone, size, turn, paint=PEWTER):
    m.box(at, (.050 * size, .036 * size, .090 * size), paint, bone, turn=turn, taper=.3)


def wedges(m):
    m.upright([(.880, .270, .262), (.888, .290, .282), (.958, .278, .270), (.965, .26, .245)], 16, LEATHER_DARK, 'hips')
    m.box((0, -.282, .922), (.092, .030, .080), BRASS, 'hips')
    # Iron ones, in loops from the shoulder to the hip, and the big one at his back.
    path = [(.190, -.110, 1.330), (.120, -.205, 1.240), (.030, -.224, 1.130), (-.070, -.222, 1.040), (-.180, -.205, .960)]
    m.tube(path, .034, 5, LEATHER_DARK, ['chest', 'chest', 'spine', 'spine', 'hips'])
    for k, (x, y, z) in enumerate(((.135, -.222, 1.262), (.075, -.246, 1.190), (.005, -.252, 1.112), (-.065, -.250, 1.050), (-.130, -.246, 1.000))):
        wedge(m, (x, y, z), 'chest' if k < 2 else 'spine', 1.15, (8, 180, 44), PEWTER if k % 2 else IRON)
    m.tube([(-.150, .200, 1.300), (.150, .230, .980)], .030, 5, LEATHER_DARK, 'chest')
    m.box((0, .270, 1.130), (.170, .110, .330), PEWTER, 'chest', turn=(4, 154, 0), taper=.22)
    m.box((.050, .275, 1.235), (.150, .125, .060), SIDE, 'chest', turn=(4, 154, 0))
    # A line on a reel, chalked.
    m.tube([(-.262, -.030, .860), (-.330, -.034, .860)], .070, 10, SIDE, 'hips', caps=(True, True))
    m.tube([(-.255, -.030, .860), (-.262, -.030, .860)], .084, 10, WOOD, 'hips', caps=(True, True))
    m.tube([(-.330, -.034, .860), (-.338, -.034, .860)], .084, 10, WOOD, 'hips', caps=(True, True))


def mallet(m):
    x, y, _ = MALLET
    m.tube([(x, y, .640), (x, y, .655), (x, y, 1.080)], [.016, .023, .021], 7, WOOD, 'mallet', caps=(True, True))
    m.tube([(x, y + .125, 1.105), (x, y + .115, 1.105), (x, y - .115, 1.105), (x, y - .125, 1.105)], [.066, .082, .082, .066], 10, lambda band, a: '#8A6440' if band == 1 else DUST, 'mallet', caps=(True, True))
    for d in (-.078, .078):
        m.tube([(x, y + d + .014, 1.105), (x, y + d - .014, 1.105)], .087, 10, SIDE if d < 0 else IRON, 'mallet')


r = Reach(EXTRA)
P = lambda body, right, tool=(0, 0, 0), left=None, mallet=(0, 0, 0), beard=0, tip=0, **more: mix(r(body, right=right, tool=tool, left=left, mallet=mallet, elbow=(.85, .30, -.75), **more), {'beard': (beard, 0, 0), 'tip': (tip, 0, 0)})
WIDE = {'thigh_L': (-8, -10, 0), 'shin_L': (12, 0, 0), 'thigh_R': (0, 10, 0), 'shin_R': (10, 0, 0), 'at': (0, 0, -.016)}
HOLD = P(mix(WIDE, {'chest': (2, 0, 6), 'head': (0, 0, -6)}), (-.44, -.30, .98), (12, -10, 0), (.44, -.26, .94), (30, 14, 0))
CARRY = P({'chest': (4, 0, 0)}, (-.48, -.22, 1.04), (34, -12, 0), (.46, -.26, 1.10), (-20, 14, 0))
PULL = lambda chest, right, tool, left=(.20, -.44, 1.02), mallet=(60, -20, 0), beard=0, tip=0, step=moves.STEP, **body: P(mix(step, {'spine': (8, 0, 0), 'chest': (8, 0, chest), 'head': (-10, 0, -chest * .8)}, body), right, tool, left, mallet, beard, tip)
SPLIT = lambda deep: P(mix(moves.CROUCH, {'spine': (16 + deep, 0, 0), 'chest': (14, 0, -22), 'head': (-20, 0, 12), 'at': (0, 0, .06)}), (-.50, -.10, .96), (20, -30, 0), (.02, -.64, .74), (88, 0, 0), 14, -20)

ALL = [
    moves.idle(HOLD, sway={'beard': 3, 'tip': 7}, glance=16, seconds=2.4),
    moves.run(CARRY, seconds=.5333, lean=.8, reach=1.05, bob=.06, sway={'beard': 9, 'tip': 14}),
    moves.act('attack', (0, HOLD), (.167, PULL(-30, (-.50, .04, 1.30), (-34, -20, 0), step=moves.BACK, tip=14)), (.267, PULL(26, (-.10, -.66, 1.10), (84, 10, 0), (.46, .02, 1.06), (0, 30, 0), 12, -18)), (.42, PULL(22, (-.06, -.60, 1.04), (92, 20, 0), (.46, .04, 1.04), (0, 30, 0), -8, 12)), (.75, mix(HOLD, {'tip': (-8, 0, 0)})), (1.0667, HOLD)),
    # Q: he gives when Odo pulls.
    moves.act('q', (0, HOLD), (.1, PULL(-26, (-.44, -.02, 1.04), (76, 0, 0), step=moves.BACK, beard=-10, tip=10, spine=(-12, 0, 0))), (.2, PULL(20, (-.24, -.62, 1.02), (82, 0, 0), beard=14, tip=-20)), (.3333, PULL(16, (-.26, -.58, 1.02), (80, 0, 0), beard=-6, tip=10)), (.8667, HOLD)),
    # W: a wedge, and one blow on it.
    moves.act('w', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-12, 0, 24), 'head': (6, 0, -12)}), (-.48, -.26, .96), (20, -24, 0), (.36, .02, 1.66), (-40, 0, 0), -10, 18)), (.2, SPLIT(8)), (.3667, SPLIT(0)), (.9, HOLD)),
    # E: where Odo was.
    moves.act('e', (0, PULL(0, (-.20, -.46, 1.24), (6, 40, 0), step=moves.CROUCH, tip=-20)), (.1, mix(PULL(14, (-.48, -.22, 1.20), (14, -20, 0), (.50, -.20, 1.24), (-20, 30, 0), 8, 24), {'at': (0, 0, .10)})), (.3, mix(HOLD, {'at': (0, 0, -.04), 'tip': (-12, 0, 0)})), (.8, HOLD)),
    # R: he calls it, and out of the way.
    moves.act('r', (0, HOLD), (.1667, PULL(-26, (-.44, -.02, 1.04), (76, 0, 0), step=moves.BACK, beard=-10, tip=10)), (.3333, PULL(22, (-.24, -.62, 1.02), (82, 0, 0), beard=12, tip=-20)),
              (.5, SPLIT(4)), (.75, P(mix(WIDE, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-10, 0, 0)}), (-.52, -.20, 1.02), (16, -30, 0), (.50, -.14, 1.66), (0, 10, 0), -8, 16)), (1.4, HOLD)),
    moves.stunned(P({}, (-.44, -.28, .84), (30, 20, 0), (.42, -.18, .82), (70, 0, 0), tip=-20), sway={'beard': 10, 'tip': 20}),
    moves.claim((-.52, -.34, .84), r, tool=(4, -10, 0), mallet=(80, 0, 0)),
    moves.recall(P(mix(WIDE, {'chest': (-2, 0, 0), 'head': (-4, 0, 0)}), (-.44, -.32, .98), (8, -10, 0), (.30, -.40, 1.26), (-10, 20, 0)), sway={'beard': 4, 'tip': 8}),
    moves.death(HOLD, P({}, (-.48, -.36, .74), (34, 10, 0), (.40, -.24, .80), (80, 0, 0), tip=-20), P({}, (-.42, -.40, 1.10), (64, 0, 0), (.32, -.40, 1.0), (70, 0, 0), tip=14)),
]

if __name__ == '__main__':
    rig, body = people.make('Fen', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .1), ('w', .2), ('e', .1), ('r', .3333), ('r', .75), ('death', 1.3)], unit='body.fen')
