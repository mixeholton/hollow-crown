"""Griselda, the Dollmaker (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/griselda.py -- <folder for pictures and the game's file> [--film]

She made one of everybody at court, so that nobody should be forgotten. When the court was gone she made one more, of
herself, and the likeness was so good that she has not found out since which of the two put down the needle.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hc
import moves
import people
from clips import clip, mix
from hc import FRONT, from_front
from people import IRON, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

DRESS, DRESS_LIGHT, DRESS_DARK, LACE, LACE_DARK, CHINA, CHINA_DARK, CLOTH, HAIR, HAIR_LIGHT, ROSE, CRACK, WOOD_LIGHT, BOOT = '#7A5C7C', '#9C7C9E', '#4C3850', '#EDE4DA', '#C4B6BC', '#F0E6DC', '#CDBEB4', '#D8BE9A', '#4E3830', '#6E5044', '#D07A78', '#2A2026', '#A67C52', '#38282E'
X, Y = people.GRIP
HANG, HEM = (X, Y - .06, .740), .230
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('doll', HANG, (HANG[0], HANG[1], .40), 'tool'), ('legs', (HANG[0], HANG[1], .330), (HANG[0], HANG[1], .15), 'doll'), ('sleeves', (HANG[0], HANG[1], .455), (HANG[0], HANG[1], .60), 'doll'),
         ('knot', (0, .045, 1.735), (0, .060, 1.95), 'head')]


def model():
    m = hc.Model(seed=197)
    people.legs(m, LACE, BOOT, calf=CHINA, thick=.88)
    for side in (1, -1):  # striped stockings, and knees with a joint in them
        s = '_L' if side > 0 else '_R'
        for z in (.40, .30, .20):
            m.tube([(.10 * side, .012, z + .022), (.10 * side, .014, z - .022)], [.058, .055], 9, DRESS, 'shin' + s)
    skirt(m)
    people.trunk(m, DRESS, DRESS_LIGHT, front=LACE, wide=.88, deep=.90)
    for side in (1, -1):
        people.arm(m, side, DRESS, LACE, CHINA, wide=.90, bell=.78, bare=CHINA, top=.68)
        s = '_L' if side > 0 else '_R'
        m.tube([(.255 * side, .012, 1.165), (.272 * side, .015, 1.120), (.296 * side, .018, 1.070), (.312 * side, .018, 1.045)], [.060, .092, .088, .058], 10, DRESS_LIGHT, 'upper_arm' + s)  # puffed
        m.tube([(.306 * side, .020, 1.062), (.318 * side, .012, 1.034)], [.072, .070], 10, SIDE, 'upper_arm' + s)
        m.tube([(.322 * side, -.008, 1.022), (.334 * side, -.028, .985)], [.052, .050], 8, CHINA_DARK, 'forearm' + s)
    people.mantle(m, LACE_DARK, reach=.325, drop=1.165, segs=20, points=.060)
    bow(m)
    head(m)
    cross(m)
    puppet(m)
    return m


def skirt(m):
    # A doll's: stiff, round, and short enough to see how the legs are put on.
    line = [(1.03, .125, .110), (.93, .148, .130), (.86, .225, .215), (.74, .310, .305), (.60, .365, .362), (.50, .385, .385), (.42, .396, .396)]
    colours = [DRESS, DRESS, DRESS, DRESS_LIGHT, DRESS, SIDE]
    m.upright([(z, a, b, 0, .010) for z, a, b in line], 20, lambda band, a: LACE if band > 1 and from_front(a) < .52 and band < 5 else colours[band], hc.skirt_weight, shape=lambda i, a: (1 + .008 * i * math.cos(10 * a) * (i > 2), 0))
    m.upright([(.425, .394, .394, 0, .010), (.385, .404, .404, 0, .010), (.390, .370, .370, 0, .010), (.46, .20, .20, 0, .010)], 20, lambda band, a: LACE if band == 0 else LACE_DARK, hc.skirt_weight, shape=lambda i, a: (1, .016 * math.cos(20 * a) if i == 1 else 0))
    m.upright([(.915, .150, .132), (.922, .170, .150), (.975, .154, .136), (.982, .13, .115)], 14, SIDE, 'hips')
    # Two that are not yet done, on her apron strings.
    for s, hair, dress in ((1, '#C89850', '#8A5A4A'), (-1, '#8E4A34', '#5C6A54')):
        x, y = .165 * s, -.300
        worn = {'skirt_F': .75, 'hips': .25}
        m.tube([(.100 * s, -.150, .945), (x, y + .02, .800)], .007, 4, LACE, {'hips': .6, 'skirt_F': .4})
        m.upright([(.560, .012, .012, x, y - .052), (.565, .062, .045, x, y - .052), (.660, .034, .026, x, y - .036), (.705, .030, .024, x, y - .030), (.712, .01, .01, x, y - .030)], 8, dress, worn)
        m.upright([(.705, .024, .022, x, y - .034), (.735, .042, .040, x, y - .034), (.775, .040, .038, x, y - .030), (.800, .012, .012, x, y - .026)], 8, lambda band, a, h=hair: h if band == 2 or from_front(a) > 1.2 else CLOTH, worn)
        for e in (-1, 1):
            m.box((x + .016 * e, y - .075, .752), (.012, .008, .012), CRACK, worn)
            m.tube([(x + .028 * e, y - .034, .695), (x + .070 * e, y - .044, .640)], [.013, .010], 5, CLOTH, worn)


def bow(m):
    # Tied behind, as large as her back; its ends hang to the hem.
    for s in (-1, 1):
        m.loft([((.030 * s, .190, 1.000), (0, .034, 0), (0, 0, .036)), ((.140 * s, .235, 1.055), (0, .056, 0), (0, 0, .100)), ((.265 * s, .250, 1.085), (0, .050, 0), (0, 0, .135)), ((.318 * s, .240, 1.080), (0, .022, 0), (0, 0, .100))], 8, SIDE, 'spine', caps=(True, True))
        m.loft([((.030 * s, .200, .985), (.034, 0, 0), (0, .016, 0)), ((.080 * s, .335, .800), (.062, 0, 0), (0, .014, 0)), ((.125 * s, .420, .580), (.080, 0, 0), (0, .014, 0)), ((.145 * s, .455, .400), (.088, 0, 0), (0, .012, 0))], 6, lambda band, a: SIDE, {'skirt_B': .8, 'hips': .2}, caps=(True, True))
    m.box((0, .215, .998), (.075, .070, .085), SIDE, 'spine', taper=.9)


def head(m):
    # China, with a joint at the neck.
    m.tube([(0, -.002, 1.350), (0, -.012, 1.375), (0, -.018, 1.400)], [.074, .080, .062], 10, CHINA_DARK, 'chest')
    people.face(m, skin=CHINA, eyes=None, wide=1.06, nose=.62, mouth=None)
    m.box((0, -.146, 1.462), (.034, .014, .020), '#B04A50', 'head', taper=.6)
    for s in (-1, 1):
        m.box((.094 * s, -.128, 1.505), (.040, .012, .036), ROSE, 'head', turn=(0, 0, 34 * s))
        m.box((.024 * s, -.140, 1.446), (.006, .012, .034), CRACK, 'head')  # the lines beside a puppet's jaw
    # One eye she had made; the other is a button.
    m.box((-.058, -.150, 1.575), (.052, .020, .044), LIGHT, 'head', turn=(0, 0, -10))
    m.box((-.060, -.156, 1.608), (.060, .016, .010), CRACK, 'head', turn=(0, 14, -10))
    m.tube([(.060, -.140, 1.575), (.063, -.166, 1.575)], .036, 10, '#A83E44', 'head', caps=(True, True))
    for dx, dz in ((-.010, -.010), (.010, .010), (-.010, .010), (.010, -.010)):
        m.box((.063 + dx, -.168, 1.575 + dz), (.009, .008, .009), LACE, 'head')
    # The crack: from the button up under her hair.
    for a, b in (((.070, -.147, 1.612), (.052, -.146, 1.640)), ((.052, -.146, 1.640), (.082, -.136, 1.662)), ((.052, -.146, 1.640), (.030, -.146, 1.668)), ((.082, -.142, 1.545), (.100, -.128, 1.522))):
        m.tube([a, b], .0055, 4, CRACK, 'head')
    # Hair parted in the middle, in rolls over the ears, and a knot stuck full of pins.
    m.upright([(1.500, .150, .138, 0, .040), (1.570, .172, .168, 0, .016), (1.650, .172, .172, 0, .008), (1.700, .156, .158, 0, .004)], 14, lambda band, a: HAIR, 'head', arc=(FRONT + .72, FRONT + 2 * math.pi - .72))
    m.upright([(1.660, .158, .160, 0, .000), (1.705, .150, .154, 0, .002), (1.745, .105, .110, 0, .010), (1.760, .01, .01, 0, .012)], 14, lambda band, a: HAIR_LIGHT if abs(math.cos(a)) < .28 and a > math.pi else HAIR, 'head')
    for s in (-1, 1):
        m.tube([(.150 * s, -.055, 1.560), (.180 * s, -.040, 1.545), (.200 * s, -.020, 1.545)], [.050, .062, .030], 8, HAIR_LIGHT, 'head', caps=(True, True))
        for k in range(3):
            m.tube([(.158 * s, .010 + .045 * k, 1.500), (.164 * s, .015 + .045 * k, 1.420), (.158 * s, .020 + .045 * k, 1.365)], [.030, .032, .010], 6, HAIR if k % 2 else HAIR_LIGHT, 'head')
    m.upright([(1.690, .164, .168, 0, .004), (1.700, .172, .176, 0, .004), (1.725, .164, .166, 0, .006), (1.730, .14, .145, 0, .006)], 14, SIDE, 'head')
    for s in (-1, 1):  # a bow in it, over the brow
        m.loft([((.012 * s, -.150, 1.735), (0, .018, 0), (0, 0, .020)), ((.075 * s, -.150, 1.765), (0, .024, 0), (0, 0, .052)), ((.125 * s, -.140, 1.775), (0, .016, 0), (0, 0, .062))], 6, SIDE, 'head', caps=(True, True))
    m.upright([(1.735, .060, .060, 0, .045), (1.775, .108, .108, 0, .050), (1.835, .112, .112, 0, .055), (1.890, .070, .070, 0, .058), (1.905, .01, .01, 0, .058)], 10, lambda band, a: HAIR if band % 2 else HAIR_LIGHT, 'knot', caps=(False, True))
    for a, up, paint in ((.3, .55, PEWTER), (1.7, .30, SIDE), (2.7, .60, PEWTER), (4.0, .75, SIDE), (5.3, .50, PEWTER)):
        out = lambda t: (math.cos(a) * math.cos(up) * t, .055 + math.sin(a) * math.cos(up) * t, 1.830 + math.sin(up) * t)
        m.tube([out(.05), out(.205)], .0065, 4, PEWTER, 'knot')
        m.tube([out(.200), out(.216), out(.232)], [.012, .022, .010], 6, paint, 'knot', caps=(True, True))


def cross(m):
    # What a marionette is led by: two bars, one across the other, flat in her hand.
    m.box((X, Y - .060, .800), (.034, .400, .030), WOOD, 'tool')
    for y, half in ((Y - .190, .150), (Y + .060, .095)):
        m.box((X, y, .822), (2 * half, .034, .026), WOOD_LIGHT, 'tool')
        for s in (-1, 1):
            m.box((X + half * s, y, .822), (.026, .046, .040), SIDE, 'tool')
    m.box((X, Y - .265, .800), (.044, .030, .044), SIDE, 'tool')


def puppet(m):
    x, y, _ = HANG
    for s in (-1, 1):
        m.tube([(x + .150 * s, Y - .190, .810), (x + .120 * s, y - .012, .485)], .0042, 4, LACE, {'doll': 1})
        m.tube([(x + .095 * s, Y + .060, .810), (x + .028 * s, y + .020, .470)], .0042, 4, LACE, 'doll')
    m.tube([(x, Y - .250, .795), (x, y, .600)], .0042, 4, LACE, 'doll')
    # A king, or somebody dressed as one.
    m.upright([(.470, .040, .036, x, y), (.500, .066, .062, x, y), (.555, .070, .066, x, y), (.590, .044, .042, x, y), (.600, .01, .01, x, y)], 9, lambda band, a: HAIR if band > 2 or from_front(a) > 1.5 else CHINA, 'doll')
    for s in (-1, 1):
        m.box((x + .026 * s, y - .062, .535), (.018, .012, .018), LIGHT, 'doll')
    m.upright([(.585, .046, .044, x, y), (.590, .056, .054, x, y), (.628, .062, .060, x, y), (.625, .046, .044, x, y), (.592, .036, .034, x, y)], 10, PEWTER, 'doll', shape=lambda i, a: (1, .018 * math.cos(5 * a) if i in (2, 3) else 0))
    m.upright([(.300, .02, .02, x, y), (.302, .098, .084, x, y), (.380, .070, .060, x, y), (.450, .058, .046, x, y), (.478, .034, .030, x, y)], 10, lambda band, a: LACE if band == 1 and from_front(a) < .5 else SIDE, 'doll')
    for s in (-1, 1):
        m.tube([(x + .048 * s, y, .455), (x + .090 * s, y - .006, .470), (x + .125 * s, y - .012, .490)], [.024, .020, .016], 6, SIDE, 'sleeves')
        m.box((x + .132 * s, y - .012, .494), (.028, .026, .028), CHINA, 'sleeves')
        m.tube([(x + .034 * s, y, .320), (x + .038 * s, y - .004, .250), (x + .038 * s, y, .185)], [.020, .017, .015], 6, CLOTH, 'legs')
        m.box((x + .038 * s, y - .014, .170), (.034, .062, .030), CRACK, 'legs')


r = Reach(EXTRA)
# The cross lies as it is held; the doll hangs down whatever the hand does, unless it is swung.
P = lambda body, right, tool=(0, 0, 0), left=None, doll=(0, 0, 0), limbs=(0, 0, 0), **more: mix(r(body, right=right, tool=tool, left=left, doll=doll, **more), {'legs': (limbs[0], 0, limbs[2]), 'sleeves': (limbs[1], 0, 0)})
STIFF = {'thigh_L': (-6, -2, 0), 'thigh_R': (2, 2, 0), 'foot_L': (6, 0, 0), 'foot_R': (-2, 0, 0)}
HOLD = P(mix(STIFF, {'chest': (-2, 0, 0), 'head': (2, 9, 0)}), (-.38, -.42, 1.06), left=(.40, -.24, .94))
CARRY = P({'chest': (2, 0, 0)}, (-.42, -.32, 1.12), (0, 0, -10), doll=(30, 0, 0), limbs=(24, -20, 0))
UP = P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -20), 'head': (4, -8, 16)}), (-.46, -.16, 1.36), (-20, 0, 0), (.34, -.40, 1.10), (50, 0, 0), (40, 30, 0))
FLING = P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 18), 'head': (-10, 8, -14)}), (-.16, -.66, 1.20), (16, 0, 0), (.44, .02, 1.02), (-82, 0, 0), (-46, -60, 0))
NEEDLE = lambda chest, left, doll=0: P(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (4, 0, chest), 'head': (-6, 6, -chest * .8)}), (-.42, -.30, 1.12), left=left, doll=(doll, 0, 0), limbs=(doll * .5, 0, 0))
DANCE = lambda x, y, lift: P(mix(STIFF, {'chest': (2, 0, 0), 'head': (10, 6, 8)}), (-.20, -.48, 1.20 + lift), (x, y, 0), (.14, -.52, 1.30), (y, x, 0), (24 * (1 if y > 0 else -1), -20 * (1 if x > 0 else -1), 0))


def still_life(rig):
    """She stands as a doll does: a long time not at all, and then her head is somewhere else."""
    return clip(rig, 'idle', [(0, HOLD), (.7, mix(HOLD, {'chest': (2, 0, 0), 'doll': (6, 0, 10), 'legs': (12, 0, 0), 'sleeves': (-14, 0, 0)})), (.8333, mix(HOLD, {'head': (0, -18, -14), 'doll': (0, 0, 24), 'legs': (-14, 0, 0), 'sleeves': (18, 0, 0)})),
                                    (1.6, mix(HOLD, {'head': (0, -18, -14), 'chest': (2, 0, 0), 'doll': (-6, 0, 4), 'legs': (12, 0, 0)})), (1.7333, mix(HOLD, {'head': (0, 4, 16), 'doll': (4, 0, -18), 'legs': (-16, 0, 0), 'sleeves': (-20, 0, 0)})),
                                    (2.5, mix(HOLD, {'head': (0, 4, 16), 'doll': (-3, 0, -8), 'legs': (8, 0, 0)})), (2.8, None)], loop=True)


def dance(rig):
    """Home: it dances for her."""
    return clip(rig, 'recall', [(0, DANCE(10, 14, 0)), (.5, DANCE(-10, 14, .05)), (1.0, DANCE(-10, -14, 0)), (1.5, DANCE(10, -14, .05)), (2.0, None)], loop=True)


ALL = [
    still_life,
    moves.run(CARRY, seconds=.5333, lean=.7, reach=.9, bob=.045, sway={'doll': 10, 'legs': 26, 'sleeves': 20, 'knot': 4}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, FLING), (.42, mix(FLING, {'doll': (14, 0, 0), 'legs': (40, 0, 0)})), (.75, mix(HOLD, {'doll': (16, 0, 0), 'legs': (12, 0, 0)})), (1.0667, HOLD)),
    # Q: drawn from her hair, and thrown from the shoulder.
    moves.act('q', (0, HOLD), (.1, NEEDLE(26, (.26, .02, 1.72), 10)), (.2, NEEDLE(-26, (.08, -.72, 1.34), -16)), (.3333, NEEDLE(-30, (.04, -.70, 1.26), -8)), (.8333, HOLD)),
    # W: lifted by its strings, and it takes somebody's place.
    moves.act('w', (0, HOLD), (.1, P(mix(moves.BACK, {'chest': (4, 0, 0), 'head': (12, 0, 10)}), (-.26, -.40, 1.02), left=(.10, -.46, .82), doll=(10, 0, 0))), (.2, P(mix(moves.STEP, {'spine': (-2, 0, 0), 'chest': (-4, 0, 10), 'head': (-4, 10, -6)}), (-.18, -.62, 1.50), (10, 0, 0), (.30, -.52, 1.20), (-16, 0, 0), (-20, -50, 0))),
              (.45, P(mix(moves.STEP, {'spine': (-2, 0, 0), 'chest': (-4, 0, 10), 'head': (-4, -8, -6)}), (-.18, -.60, 1.46), (-6, 0, 0), (.30, -.52, 1.16), (6, 0, 60), (20, 30, 0))), (.9, HOLD)),
    # E: a handful, pressed down into the ground.
    moves.act('e', (0, HOLD), (.0667, NEEDLE(20, (.38, -.18, 1.60), 8)), (.1667, P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (12, 0, -14), 'head': (-14, 8, 10)}), (-.48, -.24, 1.12), left=(.10, -.62, .78), doll=(-22, 0, 0), limbs=(-20, 0, 0))),
              (.35, P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (12, 0, -14), 'head': (-14, -8, 10)}), (-.48, -.24, 1.12), left=(.10, -.60, .82), doll=(8, 0, 0))), (.8, HOLD)),
    # R: every string at once, and up.
    moves.act('r', (0, HOLD), (.1667, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (12, 0, 0), 'head': (-14, 12, 0), 'at': (0, 0, .06)}), (-.34, -.56, 1.00), (20, 0, 0), (.34, -.56, .74), (-30, 0, 0))),
              (.3667, P({'spine': (-8, 0, 0), 'chest': (-14, 0, 0), 'head': (-12, 0, 0), 'thigh_L': (-4, 0, 0), 'foot_L': (26, 0, 0), 'foot_R': (26, 0, 0), 'at': (0, 0, .05)}, (-.40, -.34, 1.74), (-20, 0, 0), (.40, -.34, 1.74), (20, 0, 0), (40, 60, 0))),
              (.7, P({'spine': (-6, 0, 0), 'chest': (-12, 0, 0), 'head': (-10, -14, 0), 'foot_L': (14, 0, 0), 'foot_R': (14, 0, 0), 'at': (0, 0, .025)}, (-.38, -.36, 1.68), (-10, 0, 0), (.38, -.36, 1.68), (-10, 0, 40), (-20, -20, 0))), (1.3333, HOLD)),
    moves.stunned(P({}, (-.42, -.24, .98), (20, 20, 0), (.36, -.16, .84), limbs=(20, 40, 0)), sway={'doll': 12, 'legs': 10}),
    moves.claim((-.46, -.38, .92), r, tool=(0, 0, 0), doll=(0, 0, 0)),
    dance,
    moves.death(HOLD, P({}, (-.42, -.30, .94), (20, 10, 0), (.36, -.20, .84), (20, 0, 0), (40, 0, 0)), P({}, (-.40, -.44, 1.10), (60, 0, 0), (.32, -.40, 1.0), (70, 0, 0), (30, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Griselda', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .2), ('e', .1667), ('r', .1667), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
