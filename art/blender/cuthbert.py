"""Cuthbert, the Cooper (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/cuthbert.py -- <folder for pictures and the game's file> [--film]

He made the casks for a feast that nobody came to. Now he wears one, and whatever is done to him runs into it and shines out
at the bung. Two hoops that never found their cask go round him as he walks.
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
from people import IRON, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

OAK, OAK_LIGHT, OAK_DARK, PITH, SHIRT, SHIRT_LIGHT, SHIRT_DARK, RUST, HANDS, BRASS, HOLLOW = '#A87C4C', '#C89C68', '#7A5632', '#E0C494', '#747058', '#969078', '#4A4636', '#A4562E', '#D0A488', '#C0A050', '#241C18'
X, Y = people.GRIP
LOOSE = (0, 0, .70)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('hoop', LOOSE, (0, 0, .95), 'hips')]
WORN = {'hips': .5, 'spine': .5}


def model():
    m = hc.Model(seed=163)
    people.legs(m, SHIRT_DARK, LEATHER_DARK, calf=SHIRT_LIGHT, thick=1.4)
    people.trunk(m, SHIRT, SHIRT_LIGHT, wide=1.42, deep=1.50)
    for side in (1, -1):
        people.arm(m, side, SHIRT_LIGHT, SHIRT, HANDS, wide=1.42, bell=.80, bare=HANDS, top=.90)
        s = '_L' if side > 0 else '_R'
        m.tube([(.285 * side, .018, 1.095), (.312 * side, .012, 1.035)], [.104, .102], 9, SIDE, {'upper_arm' + s: .6, 'forearm' + s: .4})
    people.mantle(m, SHIRT_DARK, reach=.405, drop=1.135, segs=20, points=.05)
    head(m)
    cask(m)
    keg(m)
    hoops(m)
    mallet(m)
    return m


def staves(band, a, count=16, hoops=(), side=()):
    return IRON if band in hoops else SIDE if band in side else OAK_LIGHT if round(a * count / 6.2832) % 5 == 0 else OAK if round(a * count / 6.2832) % 2 else OAK_DARK


def cask(m):
    line = [(.470, .300), (.545, .322), (.550, .334), (.600, .345), (.605, .334), (.700, .356), (.705, .368), (.860, .374), (.865, .362), (.965, .345), (.970, .356), (1.020, .342), (1.025, .330), (1.095, .300)]
    m.upright([(z, r0, r0 * .97) for z, r0 in line], 16, lambda band, a: staves(band, a, hoops=(2, 10), side=(6,)), WORN)
    m.upright([(1.095, .300, .291), (1.085, .270, .262), (1.050, .268, .260), (1.045, .12, .12)], 16, lambda band, a: PITH if band == 0 else OAK_DARK, WORN)
    m.upright([(.470, .300, .291), (.480, .275, .265), (.530, .270, .260), (.535, .05, .05)], 16, lambda band, a: PITH if band == 0 else HOLLOW, WORN)
    # The bung over his heart, and what gets out past it.
    for r0, y0, y1, paint in ((.075, -.325, -.385, OAK_DARK), (.056, -.380, -.392, LIGHT), (.040, -.385, -.440, OAK_LIGHT)):
        m.tube([(.06, y0, 1.000), (.06, y1, 1.000)], r0, 9, paint, WORN)
    for x, long, wide in ((.06, .30, .020), (.030, .17, .013), (.095, .20, .014)):
        m.tube([(x, -.368, .955), (x, -.384, .890), (x, -.384, .955 - long), (x, -.374, .935 - long)], [wide * .7, wide, wide * 1.15, wide * .3], 5, LIGHT, WORN)


def head(m):
    people.face(m, skin=HANDS, wide=1.10, nose=1.55, mouth='#8A4A3C')
    m.box((0, -.176, 1.515), (.050, .050, .045), '#C47A60', 'head')
    # Whiskers from the ears down, and none on the chin.
    for s in (-1, 1):
        m.tube([(.150 * s, -.040, 1.64), (.168 * s, -.065, 1.54), (.150 * s, -.105, 1.46), (.105 * s, -.140, 1.425)], [.026, .046, .048, .018], 7, RUST, 'head')
        m.box((.060 * s, -.158, 1.610), (.066, .030, .022), RUST, 'head', turn=(0, -10 * s, 0))
        m.tube([(.012 * s, -.180, 1.488), (.075 * s, -.168, 1.478)], [.020, .008], 5, RUST, 'head')
    m.upright([(1.50, .148, .150, 0, .025), (1.62, .168, .168, 0, .010), (1.70, .158, .160, 0, .005)], 12, RUST, 'head', arc=(FRONT + 1.35, FRONT + 2 * math.pi - 1.35))
    # A tub for a cap: two staves longer than the rest, to lift it by.
    m.upright([(1.655, .180, .184), (1.690, .186, .190), (1.695, .197, .201), (1.735, .202, .206), (1.740, .192, .196), (1.800, .204, .208), (1.805, .214, .218), (1.835, .217, .221), (1.840, .207, .211), (1.870, .212, .216), (1.868, .190, .194), (1.790, .182, .186), (1.785, .01, .01)], 14,
              lambda band, a: PITH if band == 9 else HOLLOW if band > 9 else staves(band, a, 14, hoops=(6,), side=(2,)), 'head')
    for s in (-1, 1):
        m.box((.203 * s, 0, 1.880), (.024, .095, .130), OAK_LIGHT, 'head', turn=(0, 4 * s, 0), taper=.8)
        m.tube([(.190 * s, 0, 1.905), (.222 * s, 0, 1.906)], .022, 6, HOLLOW, 'head')


def keg(m):
    # On his back, lying, with a tap to it.
    y, z = .405, 1.215
    disc = lambda x, r0: ((x, y, z), (0, r0, 0), (0, 0, r0))
    line = [(-.250, .100), (-.200, .118), (-.198, .128), (-.150, .133), (-.148, .124), (0, .136), (.148, .124), (.150, .133), (.198, .128), (.200, .118), (.250, .100)]
    m.loft([disc(x, r0) for x, r0 in line], 12, lambda band, a: staves(band, a, 12, side=(2, 7)), 'chest')
    for s in (-1, 1):
        m.loft([disc(.250 * s, .100), disc(.240 * s, .088), disc(.236 * s, .01)], 12, lambda band, a: PITH if band == 0 else OAK_DARK, 'chest')
        m.tube([(.115 * s, .300, 1.10), (.120 * s, .175, 1.34), (.150 * s, .080, 1.395), (.160 * s, -.050, 1.378), (.165 * s, -.160, 1.320), (.170 * s, -.245, 1.225), (.172 * s, -.292, 1.130)], .021, 5, LEATHER_DARK, 'chest')
    m.box((0, .285, 1.10), (.34, .10, .05), OAK_DARK, 'chest')
    m.tube([(.05, .520, 1.175), (.05, .600, 1.160)], [.022, .018], 6, BRASS, 'chest')
    m.tube([(.05, .590, 1.165), (.05, .595, 1.115)], [.016, .013], 6, BRASS, 'chest')
    m.box((.05, .575, 1.205), (.070, .016, .022), BRASS, 'chest')
    m.tube([(.05, .595, 1.110), (.05, .595, 1.070)], [.010, .002], 5, LIGHT, 'chest')


def hoops(m):
    # Too wide for him, and aslant: as their bone turns they reel like a dropped plate.
    for z, r0, axis, paint, wide in ((.665, .455, (.17, .05, 1), SIDE, .022), (.745, .440, (-.12, .13, 1), IRON, .017)):
        turn = hc.Vector((0, 0, 1)).rotation_difference(hc.Vector(axis))
        out = lambda a, r1, up: hc.Vector((0, 0, z)) + turn @ hc.Vector((r1 * math.cos(a), r1 * math.sin(a), up))
        rings = []
        for i in range(21):
            a = 2 * math.pi * i / 20
            rings.append((out(a, r0, 0), turn @ hc.Vector((math.cos(a), math.sin(a), 0)) * .010, turn @ hc.Vector((0, 0, 1)) * wide))
        m.loft(rings, 4, paint, 'hoop')
        m.box(tuple(out(FRONT + .6, r0 + .012, 0)), (.05, .012, .05), PEWTER, 'hoop', turn=(0, 0, 34))


def mallet(m):
    m.tube([(X, Y, .40), (X, Y, .43), (X, Y, .80), (X, Y, 1.30)], [.027, .034, .026, .030], 7, WOOD, 'tool')
    m.tube([(X, Y, .62), (X, Y, .97)], .033, 7, LEATHER_DARK, 'tool')
    at = lambda y, r0, z=1.35: ((X, Y + y, z), (r0, 0, 0), (0, 0, r0))
    line = [(-.240, .118), (-.200, .134), (-.198, .146), (-.150, .152), (-.148, .143), (-.060, .154), (-.058, .163), (.058, .163), (.060, .154), (.148, .143), (.150, .152), (.198, .146), (.200, .134), (.240, .118)]
    m.loft([at(y, r0) for y, r0 in line], 12, lambda band, a: staves(band, a, 12, hoops=(2, 10), side=(6,)), 'tool')
    for s in (-1, 1):
        m.loft([at(.240 * s, .118), at(.246 * s, .100), at(.246 * s, .01)], 12, lambda band, a: OAK_DARK if band == 0 else PITH, 'tool')
    m.tube([(X, Y, 1.49), (X, Y, 1.545)], [.036, .024], 7, WOOD, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, reel=0, **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.9, .30, -.7), **more), {'hoop': (0, 0, reel)})
BROAD = {'thigh_L': (-6, -8, 0), 'shin_L': (10, 4, 0), 'thigh_R': (-4, 8, 0), 'shin_R': (8, -4, 0), 'at': (0, 0, -.015)}
HAFT = ('tool', (X, Y, .56))
HOLD = P(mix(BROAD, {'chest': (2, 0, 4), 'head': (0, 0, -4)}), (-.56, -.26, 1.00), (6, -16, 10), (.52, -.22, .92))
CARRY = P({'spine': (4, 0, 0), 'chest': (4, 0, 0)}, (-.54, -.22, 1.06), (-36, -12, 0))
UP = P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, -24), 'head': (4, 0, 20)}), (-.42, -.12, 1.58), (-46, 0, 0), (.30, -.46, 1.16), 20)
DOWN = P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (16, 0, 16), 'head': (-16, 0, -12)}), (-.20, -.64, 1.04), (94, 0, 0), (.52, -.04, 1.02), 70)
SPIN = lambda reel, side: P(mix(BROAD, {'hips': (0, 5 * side, 0), 'spine': (0, -7 * side, 0), 'chest': (-3, -3 * side, 0), 'head': (0, 5 * side, 0)}), (-.62, -.14, 1.24), (10, -40, 0), (.62, -.14, 1.24), reel)

ALL = [
    moves.idle(HOLD, glance=10, seconds=3.0, turns={'hoop': (0, 0, 1)}),
    moves.run(CARRY, seconds=.6333, lean=.5, reach=.85, bob=.05, turns={'hoop': (0, 0, 1)}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 0), 'hoop': (0, 0, 60)})), (.75, mix(HOLD, {'hoop': (0, 0, 270)})), (1.0667, mix(HOLD, {'hoop': (0, 0, 360)}))),
    # Q: one of them down the lane, from below.
    moves.act('q', (0, HOLD), (.1333, P(mix(moves.BACK, {'spine': (8, 0, 0), 'chest': (4, 0, 34), 'head': (-6, 0, -28)}), (-.52, -.34, 1.00), (6, -16, 0), (.52, .22, .86), 40)),
              (.2667, P(mix(moves.CROUCH, {'spine': (20, 0, 0), 'chest': (14, 0, -26), 'head': (-24, 0, 22), 'at': (0, -.05, .03)}), (-.60, -.04, 1.02), (6, -30, 0), (.18, -.66, .70), 110)),
              (.42, P(mix(moves.CROUCH, {'spine': (16, 0, 0), 'chest': (10, 0, -30), 'head': (-22, 0, 24), 'at': (0, -.05, .05)}), (-.60, -.04, 1.02), (6, -30, 0), (.12, -.64, .96), 190)), (.9, mix(HOLD, {'hoop': (0, 0, 360)}))),
    # W: he staves himself in, and it goes over them.
    moves.act('w', (0, HOLD), (.1, P(mix(BROAD, {'spine': (-6, 0, 0), 'chest': (-8, 0, -30), 'head': (10, 0, 24)}), (-.70, -.16, 1.10), (0, -30, -40), (.56, -.14, 1.06), 20)),
              (.2, P(mix(BROAD, {'spine': (6, 0, 0), 'chest': (4, 0, 10), 'head': (12, 0, 0)}), (-.50, -.50, .98), (0, 84, 0), (.60, -.10, 1.10), 60)),
              (.3333, P(mix(BROAD, {'spine': (-12, 0, 0), 'chest': (-14, 0, 0), 'head': (-8, 0, 0)}), (-.64, -.22, 1.16), (10, 10, 0), (.64, -.18, 1.20), 160)), (.8, mix(HOLD, {'hoop': (0, 0, 360)}))),
    # E: the hoops, round and round.
    moves.act('e', (0, SPIN(0, 1)), (.1, SPIN(130, -1)), (.2, SPIN(260, 1)), (.3, SPIN(390, -1)), (.4, SPIN(520, 1)), (.5, SPIN(620, -1)), (.8, mix(HOLD, {'hoop': (0, 0, 720)}))),
    # R: he jumps, and it is a full cask that comes down.
    moves.act('r', (0, HOLD), (.1, P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (8, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .03)}), (-.58, -.20, .98), (10, -20, 0), (.56, -.18, .96), -20)),
              (.2, P({'spine': (-8, 0, 0), 'chest': (-10, 0, 0), 'head': (0, 0, 0), 'thigh_L': (-40, -10, 0), 'shin_L': (70, 0, 0), 'thigh_R': (-36, 10, 0), 'shin_R': (76, 0, 0), 'at': (0, 0, .42)}, (-.46, -.14, 1.66), (-30, -20, 0), (.52, -.16, 1.62), 40)),
              (.3, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (12, 0, 0), 'head': (-20, 0, 0), 'at': (0, 0, -.02)}), (-.60, -.36, .86), (70, -20, 0), (.62, -.24, .84), 120)),
              (.6, P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (8, 0, 0), 'head': (-18, 0, 0), 'at': (0, 0, .02)}), (-.60, -.34, .90), (60, -20, 0), (.62, -.22, .90), 300)), (1.2667, mix(HOLD, {'hoop': (0, 0, 720)}))),
    moves.stunned(P({}, (-.56, -.20, .86), (150, 0, 0), (.50, -.16, .86)), sway={'hoop': 6}),
    moves.claim((-.56, -.34, .66), r, tool=(8, -6, 0)),
    # Home: the mallet put down head first, and a hand on the bung.
    moves.recall(P(mix(BROAD, {'chest': (-2, 0, 0), 'head': (8, 0, 0)}), (-.58, -.26, .98), (172, 0, 0), (.16, -.46, 1.04)), sway={'hoop': 3}),
    moves.death(HOLD, P({}, (-.54, -.26, .86), (110, 0, 0), (.48, -.22, .86)), P({}, (-.52, -.42, 1.10), (74, 0, 0), (.44, -.40, 1.0), 60)),
]

if __name__ == '__main__':
    rig, body = people.make('Cuthbert', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .1333), ('q', .2667), ('w', .2), ('e', .1), ('r', .2), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
