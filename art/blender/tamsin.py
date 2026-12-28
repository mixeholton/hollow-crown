"""Tamsin, the Tinker (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/tamsin.py -- <folder for pictures and the game's file> [--film]

There is nothing left in the palace that wants mending, so she has taken it with her: the pans, the kettles and the lid of the
great pot. You hear her before you see her, and then it is too late, for the nails are quicker than the noise.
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

COAT, COAT_LIGHT, COAT_DARK, COPPER, COPPER_LIGHT, COPPER_DARK, BRASS, HAIR, HAIR_LIGHT, HOSE, STEEL, OAK, SOOT = '#7E6478', '#A08A9C', '#4C3A48', '#C27C4A', '#DE9E6C', '#8A5230', '#C8A854', '#8A3E22', '#AE5A30', '#B6A888', '#C6CCD0', '#8A6844', '#2A2426'
X, Y = people.GRIP
PEG = (.300, .330, 1.390)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('pans_L', PEG, (PEG[0], PEG[1], 1.1), 'chest'), ('pans_R', (-PEG[0], PEG[1], PEG[2]), (-PEG[0], PEG[1], 1.1), 'chest')]


def model():
    m = hc.Model(seed=179)
    people.legs(m, COAT_DARK, LEATHER_DARK, calf=HOSE, thick=1.0)
    for side, s in ((1, '_L'), (-1, '_R')):  # hose in rings of her side's colour
        for z in (.40, .30, .20):
            m.tube([(.10 * side, .004, z - .024), (.10 * side, .006, z + .024)], .066, 8, SIDE, 'shin' + s)
    people.coat(m, COAT, SIDE, COAT_DARK, hem=.56, wide=.270, gap=.45, folds=9, waist=.165)
    people.trunk(m, COAT, COAT_LIGHT, front=HOSE, wide=1.0)
    for side in (1, -1):
        people.arm(m, side, COAT, COAT_LIGHT, LEATHER, wide=1.02, bell=.90, fingers=SKIN, top=.82)
        m.box((.318 * side, .055, 1.050), (.075, .045, .085), LEATHER, 'forearm_L' if side > 0 else 'forearm_R', turn=(20, 0, 0))
    people.mantle(m, COAT_DARK, reach=.315, drop=1.130, segs=16, points=.05)
    head(m)
    pack(m)
    pans(m)
    belt(m)
    gun(m)
    return m


def pan(m, at, r0, deep, paint, inside, bone, tilt=0.0, handle=None):
    """A pan hung with its hollow to -Y; `handle` is how far it reaches up."""
    x, y, z = at
    disc = lambda dy, k: ((x, y + dy, z), (k, 0, 0), (0, 0, k))
    m.loft([disc(deep, .01), disc(deep, r0 * .78), disc(0, r0), disc(-.006, r0 * 1.03), disc(0, r0 * .92), disc(deep * .75, r0 * .70), disc(deep * .75, .01)], 12, lambda band, a: paint if band < 3 else inside, bone)
    if handle:
        m.tube([(x, y, z + r0 * .95), (x, y + .004, z + r0 + handle * .5), (x, y, z + r0 + handle)], [.014, .011, .015], 5, IRON, bone)


def head(m):
    people.face(m, nose=.9, wide=.95, eyes=None)
    # Goggles, for the sparks.
    for s in (-1, 1):
        m.tube([(.060 * s, -.130, 1.575), (.063 * s, -.178, 1.576)], [.050, .046], 9, BRASS, 'head')
        m.tube([(.062 * s, -.165, 1.576), (.064 * s, -.184, 1.576)], [.036, .034], 9, LIGHT, 'head')
    m.box((0, -.160, 1.578), (.050, .020, .020), BRASS, 'head')
    m.upright([(1.560, .152, .160, 0, .002), (1.592, .153, .161, 0, .002)], 12, LEATHER_DARK, 'head')
    # Red hair, in two plaits that stand out.
    m.upright([(1.44, .122, .124, 0, .030), (1.54, .154, .160, 0, .016), (1.63, .158, .166, 0, .008), (1.70, .140, .150, 0, .008)], 12, lambda band, a: HAIR_LIGHT if round(a * 12 / 6.2832) % 3 == 0 else HAIR, 'head', arc=(FRONT + .98, FRONT + 2 * math.pi - .98))
    m.upright([(1.632, .155, .166, 0, .004), (1.70, .138, .150, 0, .006)], 12, HAIR, 'head')
    for s in (-1, 1):
        m.tube([(.130 * s, .045, 1.535), (.195 * s, .050, 1.500), (.250 * s, .040, 1.440), (.268 * s, .025, 1.365), (.262 * s, .015, 1.330)], [.034, .042, .038, .028, .006], 6, lambda band, a: HAIR_LIGHT if band % 2 else HAIR, 'head')
        m.tube([(.262 * s, .032, 1.402), (.267 * s, .028, 1.372)], .040, 6, SIDE, 'head')
    # A copper pan for a hat, its handle over her left ear.
    m.upright([(1.672, .150, .158), (1.668, .246, .250), (1.690, .254, .258), (1.700, .246, .250), (1.768, .205, .210), (1.790, .160, .165), (1.796, .01, .01)], 14, lambda band, a: SOOT if band == 0 else COPPER_LIGHT if band in (1, 2) else COPPER_DARK if band == 3 and round(a * 14 / 6.2832) % 5 == 0 else COPPER, 'head')
    m.upright([(1.704, .247, .251), (1.708, .251, .255), (1.738, .230, .234), (1.742, .219, .224)], 14, SIDE, 'head')
    m.tube([(.235, .020, 1.735), (.330, .040, 1.790), (.480, .060, 1.850), (.530, .065, 1.865)], [.022, .019, .021, .024], 6, lambda band, a: IRON if band < 1 else OAK, 'head')
    m.tube([(.055, .0, 1.79), (.055, .0, 1.815)], [.020, .012], 6, BRASS, 'head')


def pack(m):
    # A frame of ash with the great pot's lid on it, and her bed rolled on top.
    y = .300
    for s in (-1, 1):
        m.tube([(.205 * s, y - .035, .72), (.205 * s, y - .035, 1.40), (.300 * s, y + .015, 1.430)], [.021, .021, .017], 6, OAK, 'chest')
        m.tube([(.115 * s, y - .06, 1.28), (.118 * s, .120, 1.345), (.122 * s, .0, 1.360), (.125 * s, -.105, 1.325), (.130 * s, -.180, 1.240), (.135 * s, -.205, 1.140)], .016, 5, LEATHER_DARK, 'chest')
    for z in (.78, 1.00, 1.22):
        m.tube([(-.225, y - .035, z), (.225, y - .035, z)], .017, 5, OAK, 'chest')
    m.box((0, y + .035, .985), (.370, .130, .440), LEATHER, 'chest', taper=.92)
    m.box((0, y + .038, 1.195), (.385, .145, .060), LEATHER_DARK, 'chest')
    disc = lambda dy, k: ((0, y + .100 + dy, .985), (k, 0, 0), (0, 0, k))
    m.loft([disc(-.010, .192), disc(.012, .196), disc(.020, .182), disc(.052, .110), disc(.062, .01)], 14, lambda band, a: COPPER_LIGHT if band < 1 else SIDE if band == 2 else COPPER, 'chest')
    m.tube([(-.045, y + .150, .985), (-.040, y + .185, .985), (.040, y + .185, .985), (.045, y + .150, .985)], .012, 5, IRON, 'chest')
    roll = lambda x, k: ((x, y + .010, 1.335), (0, k, 0), (0, 0, k))
    m.loft([roll(-.290, .02), roll(-.288, .074), roll(-.170, .086), roll(-.168, .092), roll(-.130, .092), roll(-.128, .086), roll(.128, .086), roll(.130, .092), roll(.168, .092), roll(.170, .086), roll(.288, .074), roll(.290, .02)], 10,
           lambda band, a: COAT_LIGHT if band in (0, 10) else LEATHER_DARK if band in (3, 7) else SIDE, 'chest')


def pans(m):
    for s, bone in ((1, 'pans_L'), (-1, 'pans_R')):
        x, y, z = PEG[0] * s, PEG[1], PEG[2]
        m.ring((x, y, z), .024, .006, IRON, bone, axis=(0, 1, 0), segs=7)
        if s > 0:
            pan(m, (x + .020, y + .020, z - .300), .110, .035, COPPER, COPPER_LIGHT, bone, handle=.165)
            m.tube([(x - .035, y - .030, z - .020), (x - .040, y - .040, z - .300)], .009, 4, PEWTER, bone)
            m.tube([(x - .040, y - .040, z - .295), (x - .040, y - .042, z - .330), (x - .040, y - .042, z - .365)], [.012, .044, .012], 7, PEWTER, bone)
        else:
            pan(m, (x - .010, y - .020, z - .235), .086, .030, IRON, SOOT, bone, handle=.120)
            # A kettle under it, with nothing in it but light.
            p = lambda dz, k: (z - dz, k, k, x + .010, y + .035)
            m.tube([(x + .010, y + .035, z - .01), (x + .010, y + .035, z - .235)], .007, 4, IRON, bone)
            m.tube([(x - .055, y + .035, z - .335), (x - .050, y + .035, z - .255), (x + .010, y + .035, z - .225), (x + .070, y + .035, z - .255), (x + .075, y + .035, z - .335)], .008, 4, IRON, bone)
            m.upright([p(.500, .060), p(.490, .080), p(.420, .094), p(.350, .072), p(.330, .040), p(.315, .012)], 10, lambda band, a: COPPER_LIGHT if band == 1 else BRASS, bone, caps=(True, True))
            m.tube([(x - .065, y + .035, z - .430), (x - .130, y + .030, z - .390), (x - .150, y + .028, z - .345)], [.024, .017, .013], 6, BRASS, bone)
            m.tube([(x - .148, y + .028, z - .350), (x - .152, y + .028, z - .342)], .011, 6, LIGHT, bone)


def belt(m):
    people.belt(m, LEATHER_DARK, BRASS, z=.940)
    m.box((.175, -.020, .850), (.070, .130, .130), LEATHER, 'hips', turn=(0, -6, 0))
    for k in range(3):  # shears, a file, tongs
        m.tube([(.185, -.055 + .036 * k, .88), (.192, -.058 + .036 * k, .985 + .015 * (k % 2))], [.011, .008], 4, (STEEL, OAK, IRON)[k], 'hips')
    m.box((-.175, -.040, .860), (.060, .110, .100), COPPER_DARK, 'hips', turn=(0, 6, 0))
    for k in range(4):
        m.tube([(-.178, -.075 + .024 * k, .90), (-.186, -.078 + .026 * k, .955)], [.005, .008], 4, STEEL, 'hips')


def gun(m):
    # Stood on its butt; the box of nails at +Y, which is up when it lies level.
    m.loft([((X, Y - .030, .500), (.022, 0, 0), (0, .056, 0)), ((X, Y - .022, .610), (.026, 0, 0), (0, .044, 0)), ((X, Y, .740), (.026, 0, 0), (0, .028, 0)), ((X, Y, .900), (.034, 0, 0), (0, .036, 0))], 6, OAK, 'tool', caps=(True, True))
    m.tube([(X, Y, .885), (X, Y, .900), (X, Y, 1.050), (X, Y, 1.065)], [.040, .058, .058, .040], 9, lambda band, a: COPPER_DARK if band == 1 and round(a * 9 / 6.2832) % 3 == 0 else COPPER, 'tool')
    m.tube([(X, Y, .940), (X, Y, .985)], .062, 9, SIDE, 'tool')
    m.tube([(X, Y, 1.060), (X, Y, 1.440)], [.036, .030], 8, BRASS, 'tool')
    for k in range(5):  # the spring
        m.ring((X, Y, 1.110 + .034 * k), .047, .009, STEEL, 'tool', axis=(.16, .1, 1), segs=9)
    m.tube([(X, Y, 1.400), (X, Y, 1.415), (X, Y, 1.455), (X, Y, 1.485)], [.036, .050, .052, .062], 9, lambda band, a: COPPER_LIGHT if band == 2 else SIDE if band == 1 else COPPER, 'tool')
    m.tube([(X, Y, 1.470), (X, Y, 1.489)], .040, 8, LIGHT, 'tool')
    m.loft([((X, Y + .040, 1.000), (.030, 0, 0), (0, 0, .034)), ((X, Y + .090, 1.000), (.052, 0, 0), (0, 0, .062)), ((X, Y + .180, 1.000), (.066, 0, 0), (0, 0, .080)), ((X, Y + .178, 1.000), (.052, 0, 0), (0, 0, .064)), ((X, Y + .150, 1.000), (.01, 0, 0), (0, 0, .01))], 4, lambda band, a: COPPER_LIGHT if band < 2 else SOOT, 'tool')
    for k in range(6):
        dx, dz, long = (-.030, .0, .030, -.018, .016, .0)[k], (-.030, -.036, -.018, .020, .030, .006)[k], (.075, .055, .090, .065, .080, .100)[k]
        m.tube([(X + dx * .6, Y + .150, 1.0 + dz * .6), (X + dx, Y + .165 + long, 1.0 + dz), (X + dx, Y + .170 + long, 1.0 + dz)], [.007, .007, .014], 4, STEEL, 'tool')
    # The crank, and what it lets go.
    m.tube([(X + .055, Y, .965), (X + .095, Y, .965), (X + .095, Y - .060, .930), (X + .135, Y - .060, .930)], [.012, .012, .010, .018], 5, IRON, 'tool')
    m.tube([(X, Y - .030, .880), (X, Y - .070, .830), (X, Y - .066, .740)], [.009, .010, .008], 4, IRON, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, **more: r(body, right=right, tool=tool, left=left, **more)
CLATTER = lambda x, y=0: {'pans_L': (x, -y, 0), 'pans_R': (-x * .7, y, 0)}
STAND = {'thigh_L': (-8, -5, 0), 'shin_L': (12, 2, 0), 'thigh_R': (2, 6, 0), 'shin_R': (6, -2, 0), 'at': (0, 0, -.012)}
STOCK = ('tool', (X + .01, Y - .034, 1.13))
HOLD = P(mix(STAND, {'spine': (2, 0, 0), 'chest': (2, 0, -10), 'head': (-2, 0, 10)}), (-.36, -.34, 1.02), (60, 0, 34), STOCK)
CARRY = P({'spine': (6, 0, 0), 'chest': (2, 0, 0)}, (-.38, -.24, 1.02), (54, 0, 30), STOCK)
AIM = lambda up, back=0.0, body=(): P(mix(STAND, {'spine': (4, 0, 0), 'chest': (2, 0, -26), 'head': (0, 6, 24)}, dict(body)), (-.22 - .02 * back, -.42 + .08 * back, 1.24), (90 - up, 0, 0), STOCK)
SHAKE = lambda k: P(mix(STAND, {'spine': (2, 0, 0), 'chest': (0, 6 * k, 8 * k), 'head': (0, -8 * k, 0), 'hips': (0, -4 * k, 0), 'at': (0, 0, .02 if k else 0)}, CLATTER(30 * k, 26)), (-.46, -.32, 1.22), (30, -24, 0), (.44, -.30, 1.32))

ALL = [
    moves.idle(HOLD, glance=14, seconds=2.4, sway={'pans_L': 6, 'pans_R': 6}),
    moves.run(CARRY, seconds=.5, lean=.8, reach=1.0, free_left=False, sway={'pans_L': 20, 'pans_R': 20}),
    moves.act('attack', (0, HOLD), (.167, AIM(0)), (.2333, AIM(0)), (.267, mix(AIM(10, 1), CLATTER(12))), (.42, mix(AIM(2, .3), CLATTER(-10))), (.75, HOLD), (1.0667, HOLD)),
    # Q: wound right up, both feet braced, and it knocks her back.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (4, 0, 0), 'chest': (0, 0, -20), 'head': (4, 0, 18)}), (-.30, -.24, 1.12), (84, 0, 8), (-.06, -.40, .98))), (.1667, AIM(-4, -.2, moves.STEP)), (.2, mix(AIM(16, 1.6, moves.STEP), CLATTER(-24, 10))), (.34, mix(AIM(12, 1.3, moves.STEP), {'spine': (-6, 0, 0)}, CLATTER(20))), (.8, HOLD)),
    # W: she shakes the whole of it.
    moves.act('w', (0, SHAKE(1)), (.1, SHAKE(-1)), (.2, SHAKE(1)), (.3, SHAKE(-1)), (.4, SHAKE(.6)), (.7333, HOLD)),
    # E: up with it and away.
    moves.act('e', (0, mix(P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (8, 0, 0), 'head': (-14, 0, 0), 'at': (0, 0, .05)}), (-.30, -.36, .98), (50, 0, 40), STOCK), CLATTER(10))),
              (.1, mix(P({'spine': (10, 0, 0), 'chest': (6, 0, 0), 'head': (-14, 0, 0), 'thigh_L': (-58, -6, 0), 'shin_L': (60, 0, 0), 'thigh_R': (26, 6, 0), 'shin_R': (50, 0, 0), 'skirt_F': (-30, 0, 0), 'skirt_B': (30, 0, 0), 'at': (0, 0, .20)}, (-.38, -.24, 1.06), (50, 0, 34), STOCK), CLATTER(56, 34))),
              (.2333, mix(P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (6, 0, 0), 'head': (-12, 0, 0), 'at': (0, 0, .04)}), (-.38, -.28, 1.00), (56, 0, 30), STOCK), CLATTER(-30, 12))), (.7, HOLD)),
    # R: the whole box into it, and she does not count them.
    moves.act('r', (0, P(mix(STAND, {'spine': (2, 0, 0), 'chest': (2, 0, -8), 'head': (12, 0, 6)}), (-.22, -.40, 1.04), (62, 0, 0), (.18, -.40, 1.46))), (.1333, mix(P(mix(STAND, {'spine': (4, 0, 0), 'chest': (6, 0, -8), 'head': (16, 0, 6)}), (-.22, -.40, 1.02), (62, 0, 0), (-.12, -.56, 1.36)), CLATTER(14))),
              (.2667, P(mix(STAND, {'spine': (0, 0, 0), 'chest': (-4, 0, -8), 'head': (-4, 0, 6)}), (-.28, -.34, 1.16), (74, 0, 0), (.02, -.36, 1.02))), (.4667, mix(P(mix(moves.STEP, {'spine': (-6, 0, 0), 'chest': (-8, 0, -20), 'head': (-6, 0, 18)}), (-.34, -.26, 1.40), (26, 0, 0), STOCK), CLATTER(-26, 20))), (.7, mix(P(mix(moves.STEP, {'spine': (-4, 0, 0), 'chest': (-6, 0, -20), 'head': (-6, 0, 18)}), (-.34, -.28, 1.38), (32, 0, 0), STOCK), CLATTER(12, 8))), (1.2, HOLD)),
    moves.stunned(P({}, (-.42, -.18, .84), (120, 0, 0), (.36, -.16, .84)), sway={'pans_L': 14, 'pans_R': 14}),
    moves.claim((-.46, -.36, .74), r, tool=(20, -10, 0)),
    # Home: she looks down the barrel, which one ought not to.
    moves.recall(P({'spine': (2, 0, 0), 'chest': (4, 0, 0), 'head': (14, 0, 0)}, (-.12, -.40, .92), (-6, 0, 0), (.08, -.44, 1.16)), sway={'pans_L': 5, 'pans_R': 5}),
    moves.death(HOLD, P(CLATTER(-20), (-.42, -.26, .84), (110, 0, 0), (.36, -.20, .84)), P(CLATTER(-10, 20), (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Tamsin', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1667), ('q', .2), ('w', .1), ('e', .1), ('r', .1333), ('r', .4667), ('recall', 0), ('claim', 0), ('death', 1.3)])
