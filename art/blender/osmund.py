"""Osmund, the Drover (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/osmund.py -- <folder for pictures and the game's file> [--film]

He brought four hundred head of cattle up to the palace for the coronation, and was told to wait at the gate. He is still
paid by the head, and he has found that people go where they are wanted as easily as oxen, if they hear it behind them.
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

COAT, COAT_LIGHT, COAT_DARK, HIDE, HIDE_LIGHT, HIDE_DARK, HORN, HORN_DARK, BRASS, BRASS_LIGHT, BRASS_DARK, BEARD, BEARD_LIGHT, BREECH, HAT, HAT_LIGHT = '#6A4A32', '#8C6646', '#452F22', '#E0CDB0', '#F0E4CC', '#8A5234', '#EADFC4', '#5A4A3C', '#B8924E', '#D8B470', '#7C6232', '#C8B69A', '#E2D4BC', '#4C4A44', '#4A382A', '#6A5240'
X, Y = people.GRIP
TIP, SEG = 1.130, .500
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R')] + [(f'lash_{k}', (X, Y - SEG * k, TIP), (X, Y - SEG * (k + 1), TIP), 'tool' if k == 0 else f'lash_{k - 1}') for k in range(3)] + [('bell', (0, -.205, 1.225), (0, -.23, 1.0), 'chest')]


def model():
    m = hc.Model(seed=233)
    people.legs(m, BREECH, LEATHER_DARK, calf=LEATHER, thick=1.06)
    people.coat(m, COAT, SIDE, COAT_DARK, hem=.20, wide=.345, gap=.50, folds=7, waist=.176)
    people.trunk(m, COAT, COAT_LIGHT, front=HIDE_DARK, wide=1.12, deep=1.08)
    for side in (1, -1):
        people.arm(m, side, COAT, COAT_DARK, SKIN, wide=1.14, bell=1.0, fingers=LEATHER, top=.78)
        s = '_L' if side > 0 else '_R'
        m.tube([(.350 * side, -.060, .925), (.366 * side, -.086, .885)], [.086, .080], 8, HIDE_LIGHT, 'forearm' + s, caps=(True, True))
    people.cape(m, HIDE_DARK, hem=.44, width=.40, flare=.40, folds=8, rise=lambda a: .035 * math.sin(6 * a) + .03 * math.cos(3 * a))
    people.mantle(m, COAT_DARK, reach=.355, drop=1.120, segs=20, points=.045)
    hide(m)
    head(m)
    hat(m)
    bell(m)
    belt(m)
    whip(m)
    return m


def hide(m):
    # A cow's, piebald, across his shoulders with the hair on.
    spots = lambda band, a: HIDE_DARK if (int(a * 2.2 + 3 * band) % 3) == 0 else HIDE if band != 1 else HIDE_LIGHT
    m.upright([(1.415, .100, .100, 0, .010), (1.395, .180, .160, 0, .010), (1.330, .262, .212, 0, .010), (1.255, .315, .248, 0, .010), (1.252, .298, .234, 0, .010), (1.330, .24, .19, 0, .010)], 20, spots, people.arms_too, shape=lambda i, a: (1, .030 * math.sin(7 * a) if i in (3, 4) else 0))
    for s in (-1, 1):  # two of its feet, tied before
        m.tube([(.090 * s, -.170, 1.345), (.045 * s, -.215, 1.290), (.020 * s, -.232, 1.250)], [.036, .030, .026], 6, HIDE, 'chest')
        m.tube([(.030 * s, -.228, 1.262), (.055 * s, -.246, 1.190)], [.024, .030], 6, HORN_DARK, 'chest', caps=(True, True))


def head(m):
    people.face(m, skin=SKIN, wide=1.04, nose=1.35, mouth=None)
    m.upright([(1.300, .024, .030, 0, -.176), (1.350, .064, .056, 0, -.158), (1.430, .110, .086, 0, -.100), (1.500, .140, .108, 0, -.064), (1.545, .148, .126, 0, -.036)], 10, lambda band, a: BEARD_LIGHT if band % 2 else BEARD, 'head', arc=(FRONT - 1.25, FRONT + 1.25), shape=lambda i, a: (1 + .05 * math.cos(9 * a), 0))
    for s in (-1, 1):  # moustaches as long as his cattle's horns
        m.tube([(.008 * s, -.172, 1.500), (.060 * s, -.172, 1.488), (.110 * s, -.150, 1.462), (.150 * s, -.140, 1.480)], [.020, .022, .016, .004], 6, BEARD_LIGHT, 'head')
        m.box((.054 * s, -.150, 1.616), (.062, .024, .018), BEARD_LIGHT, 'head', turn=(0, 10 * s, 8 * s))
    m.upright([(1.44, .118, .115, 0, .040), (1.55, .154, .156, 0, .016), (1.66, .154, .158, 0, .006)], 12, BEARD, 'head', arc=(FRONT + 1.0, FRONT + 2 * math.pi - 1.0))


def hat(m):
    # As broad as a trough, and the horns of the first he ever lost.
    roll = lambda i, a: (1, .050 * math.cos(2 * a) if i in (1, 2) else 0)
    m.upright([(1.665, .140, .148), (1.675, .305, .290, 0, .004), (1.697, .310, .295, 0, .004), (1.705, .215, .215, 0, .004), (1.707, .154, .162, 0, .004)], 18, lambda band, a: HAT if band == 0 else SIDE if band < 3 else HAT_LIGHT, 'head', shape=roll)
    m.upright([(1.700, .156, .164, 0, .004), (1.755, .150, .158, 0, .006), (1.760, .146, .154, 0, .006), (1.880, .130, .142, 0, .012), (1.915, .096, .112, 0, .014), (1.895, .040, .080, 0, .014)], 14, lambda band, a: LEATHER_DARK if band == 0 else HAT if band < 4 else HAT_LIGHT, 'head', caps=(False, True))
    for s in (-1, 1):
        m.tube([(.130 * s, .0, 1.745), (.165 * s, -.002, 1.762)], [.054, .056], 8, BRASS, 'head', caps=(False, True))
        m.tube([(.150 * s, 0, 1.755), (.270 * s, -.004, 1.775), (.375 * s, -.020, 1.835), (.415 * s, -.050, 1.935), (.390 * s, -.085, 2.030), (.360 * s, -.105, 2.080)], [.046, .046, .040, .030, .018, .003], 8, lambda band, a: HORN if band < 3 else HORN_DARK, 'head')
        m.tube([(.255 * s, -.003, 1.771), (.300 * s, -.007, 1.784)], [.050, .048], 8, SIDE, 'head')


def bell(m):
    # The lead ox's own. What swings in it is a light.
    z = 1.215
    m.tube([(0, -.232, 1.245), (0, -.238, z - .012)], .022, 6, LEATHER_DARK, 'bell')
    lip = [(z - .010, .040, .034, 0, -.246), (z - .030, .068, .052, 0, -.250), (z - .150, .086, .068, 0, -.264), (z - .215, .112, .086, 0, -.270), (z - .232, .116, .090, 0, -.270), (z - .230, .096, .072, 0, -.270), (z - .120, .070, .052, 0, -.260)]
    m.upright(lip, 10, lambda band, a: BRASS_LIGHT if band == 0 else BRASS if band < 3 else BRASS_LIGHT if band == 3 else BRASS_DARK, 'bell', caps=(True, True))
    m.upright([(z - .082, .080, .062, 0, -.257), (z - .108, .083, .065, 0, -.260)], 10, SIDE, 'bell')
    m.upright([(z - .275, .008, .008, 0, -.270), (z - .255, .034, .034, 0, -.270), (z - .215, .030, .030, 0, -.270), (z - .190, .010, .010, 0, -.270)], 7, LIGHT, 'bell', caps=(True, True))


def belt(m):
    people.belt(m, LEATHER_DARK, BRASS)
    m.upright([(.925, .178, .156), (.930, .190, .168), (.972, .182, .160), (.976, .165, .142)], 12, LEATHER_DARK, 'hips')
    m.box((0, -.170, .950), (.070, .020, .060), BRASS, 'hips')
    for k in range(3):  # another whip, for Sundays
        m.ring((.246 + .014 * k, -.010, .820), .100 - .014 * k, .013, HIDE_DARK if k != 1 else HIDE, {'hips': .7, 'skirt_L': .3}, axis=(1, 0, -.18), segs=11)
    m.box((.232, -.010, .925), (.024, .040, .070), LEATHER, 'hips')
    # A flask, on the other side; it is a long way behind four hundred head.
    m.upright([(.720, .01, .01, -.235, -.030), (.724, .048, .034, -.235, -.030), (.800, .062, .044, -.235, -.030), (.856, .046, .034, -.225, -.028), (.880, .020, .020, -.220, -.026), (.905, .020, .020, -.216, -.024)], 8, lambda band, a: SIDE if band == 2 else HIDE_DARK, {'hips': .7, 'skirt_R': .3}, caps=(False, True))


def whip(m):
    # Modelled with the lash level ahead (-Y) from the end of the stock, so that its angles say where it points.
    m.tube([(X, Y, .640), (X, Y, .655), (X, Y, .700), (X, Y, .720), (X, Y, 1.060), (X, Y, 1.125)], [.022, .034, .032, .022, .017, .014], 7, lambda band, a: BRASS if band < 2 else WOOD, 'tool', caps=(True, True))
    for z in (.735, .905):
        m.tube([(X, Y, z - .022), (X, Y, z + .022)], .0285, 7, SIDE, 'tool')
    m.tube([(X, Y, .765), (X, Y, .870)], .0265, 7, LEATHER, 'tool')
    points, radii, weights = [], [], []
    n = 21
    for i in range(n):
        d = SEG * 3 * i / (n - 1)
        points.append((X, Y - d, TIP))
        radii.append(.0235 - .0125 * i / (n - 1))
        k, t = min(2, int(d / SEG)), d / SEG - min(2, int(d / SEG))
        name = f'lash_{k}'
        if t < .16 and k:
            weights.append({name: .5 + t / .32, f'lash_{k - 1}': .5 - t / .32})
        elif t > .84 and k < 2:
            weights.append({name: .5 + (1 - t) / .32, f'lash_{k + 1}': .5 - (1 - t) / .32})
        else:
            weights.append(name)
    m.tube(points, radii, 5, lambda band, a: HIDE_DARK if band % 2 else HIDE, weights)
    end = Y - SEG * 3
    m.tube([(X, end + .010, TIP), (X, end - .012, TIP), (X, end - .034, TIP)], [.012, .026, .012], 6, SIDE, 'lash_2', caps=(True, True))
    m.tube([(X, end - .030, TIP), (X, end - .060, TIP), (X, end - .110, TIP)], [.010, .024, .003], 6, LIGHT, 'lash_2', caps=(True, True))


r = Reach(EXTRA)


# Where each third of the lash points: 0 ahead, 90 down, -90 up, 180 (or -180) behind. `side` turns the whole of it about the
# room. What would go into the ground lies on it.
def P(body, right, tool, lash=(50, 92, 50), left=None, side=0, bell=0, over=.05, **more):
    pose = r(body, right=right, tool=tool, left=left, **more)
    ends = {}
    for k, a in enumerate(lash):
        z = r.point({**pose, **r(pose, **ends)}, f'lash_{k}', (X, Y - SEG * k, TIP)).z - over
        long = SEG if k < 2 else SEG + .11
        if 0 < a % 360 < 180 and z < long * math.sin(math.radians(a)):
            flat = math.degrees(math.asin(max(-.5, z / long)))
            a = flat if a % 360 < 90 else 180 - flat
        ends[f'lash_{k}'] = (a, 0, side)
    return mix(r(pose, **ends), {'bell': (bell, 0, 0)})


def round_head(pose, right, turn, left, chest=0):
    """The lash level over his head, on its way round; each third a little behind the last."""
    ends = {f'lash_{k}': (-14 + 6 * k, 0, turn - 34 * k) for k in range(3)}
    return r(mix(pose, {'chest': (-4, 0, chest)}), right=right, tool=(0, 0, 0), left=left, **ends)


BROAD = {'thigh_L': (-8, -8, 0), 'shin_L': (10, 4, 0), 'thigh_R': (2, 8, 0), 'shin_R': (6, -4, 0), 'at': (0, 0, -.012)}
HOLD = P(mix(BROAD, {'chest': (-2, 0, -8), 'head': (0, 0, 8)}), (-.46, -.30, 1.02), (34, -10, 0), left=(.34, -.22, .92), over=.09)
CARRY = P({'chest': (2, 0, 0)}, (-.52, -.10, 1.16), (-20, -14, 0), (126, 142, 152), bell=10)
BEHIND = P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-8, 0, -30), 'head': (4, 0, 24)}), (-.48, -.02, 1.60), (-60, -10, 0), (-166, -186, -206), left=(.40, -.46, 1.16))
CRACK = lambda lash, lean=10, chest=18, right=(-.18, -.62, 1.34), tool=(76, 0, 0): P(mix(moves.STEP, {'spine': (lean, 0, 0), 'chest': (6, 0, chest), 'head': (-lean - 2, 0, -chest * .8)}), right, tool, lash, left=(.48, -.02, 1.02), bell=-14)
SHOUT = {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-10, 0, 0)}
LEFT_OUT = (.46, -.46, 1.28)

ALL = [
    moves.idle(HOLD, glance=14, seconds=3.0, sway={'lash_0': 1.5, 'lash_1': 2, 'lash_2': 2, 'bell': 4}),
    moves.run(CARRY, seconds=.6, lean=.9, reach=1.0, bob=.05, sway={'lash_0': 4, 'lash_1': 5, 'lash_2': 6, 'bell': 12}),
    # Over the shoulder, and the end of it arrives last and loudest.
    moves.act('attack', (0, HOLD), (.167, BEHIND), (.2333, CRACK((-88, -140, -176), 6, 10, (-.28, -.50, 1.56), (20, 0, 0))), (.267, CRACK((-14, -34, -60))), (.3333, CRACK((8, 2, -4))), (.5, CRACK((34, 40, 30), 6, 14, (-.24, -.54, 1.20), (80, 0, 0))), (.8, mix(HOLD, {'lash_2': (10, 0, 0)})), (1.0667, HOLD)),
    # Q: low and from the side, about the legs, so that they turn.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'chest': (0, 0, -40), 'head': (0, 0, 32)}), (-.58, .04, 1.20), (30, -50, 0), (10, 14, 10), left=(.40, -.40, 1.10), side=-130)), (.2, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (6, 0, 18), 'head': (-12, 0, -14)}), (-.16, -.62, 1.10), (84, 0, 0), (12, 8, 2), left=(.50, .0, 1.04), side=-6, bell=-12)),
              (.3333, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, 40), 'head': (-10, 0, -30)}), (.10, -.54, 1.04), (80, 0, 40), (24, 30, 26), left=(.50, .02, 1.04), side=60)), (.5667, P(mix(BROAD, {'chest': (0, 0, 10)}), (-.30, -.42, 1.04), (50, 0, 10), (50, 80, 60), left=(.40, -.16, .96), side=20)), (.8667, HOLD)),
    # W: twice round his head, and everybody walks a little faster.
    moves.act('w', (0, round_head(mix(BROAD, SHOUT), (-.34, -.18, 1.70), -60, LEFT_OUT)), (.0667, round_head(mix(BROAD, SHOUT), (-.36, -.10, 1.72), -180, LEFT_OUT)), (.1333, round_head(mix(BROAD, SHOUT), (-.28, -.14, 1.74), -300, LEFT_OUT)), (.2, round_head(mix(BROAD, SHOUT), (-.32, -.20, 1.72), -420, LEFT_OUT)),
              (.2667, round_head(mix(BROAD, SHOUT), (-.36, -.10, 1.72), -540, LEFT_OUT)), (.3333, round_head(mix(BROAD, SHOUT), (-.28, -.14, 1.72), -660, LEFT_OUT)), (.4333, P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (4, 0, 10), 'head': (-8, 0, -8)}), (-.24, -.56, 1.30), (70, 0, 0), (6, 0, -6), left=(.46, -.10, 1.06), bell=-12)), (.8, HOLD)),
    # E: round them, bent low, the lash streaming.
    moves.act('e', (0, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (6, 0, -14), 'head': (-14, 0, 12), 'at': (0, 0, .06)}), (-.52, -.06, 1.10), (0, -30, 0), (120, 140, 150), left=(.44, -.36, 1.12))),
              (.1333, P({'spine': (20, 0, 0), 'chest': (10, 0, 0), 'head': (-24, 0, 0), 'thigh_L': (-58, 0, 0), 'shin_L': (34, 0, 0), 'thigh_R': (42, 0, 0), 'shin_R': (30, 0, 0), 'skirt_B': (40, 0, 0), 'cape': (34, 0, 0), 'at': (0, 0, .02)}, (-.56, .06, 1.22), (-40, -30, 0), (168, 178, 186), left=(.40, -.44, 1.20), bell=20)),
              (.2667, P(mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (4, 0, 14), 'head': (-10, 0, -12), 'at': (0, 0, .08)}), (-.50, -.20, 1.12), (10, -20, 0), (120, 150, 160), left=(.46, -.16, 1.04), bell=-14)), (.7, HOLD)),
    # R: three times round, his arm goes down, and they come.
    moves.act('r', (0, HOLD), (.0667, round_head(mix(BROAD, SHOUT), (-.36, -.12, 1.70), -90, LEFT_OUT)), (.1333, round_head(mix(BROAD, SHOUT), (-.36, -.10, 1.72), -210, LEFT_OUT)), (.2, round_head(mix(BROAD, SHOUT), (-.28, -.14, 1.74), -330, LEFT_OUT)), (.2667, round_head(mix(BROAD, SHOUT), (-.32, -.20, 1.72), -450, LEFT_OUT)),
              (.3333, r(mix(moves.BACK, {'chest': (-8, 0, -20), 'head': (-4, 0, 16)}), right=(-.44, .0, 1.66), tool=(-40, 0, 0), left=LEFT_OUT, lash_0=(-30, 0, -540), lash_1=(-20, 0, -550), lash_2=(-10, 0, -560))),
              (.4, P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, 14), 'head': (-20, 0, -12), 'at': (0, -.04, -.04)}), (-.16, -.64, 1.20), (92, 0, 0), (-10, -30, -50), left=(.16, -.62, 1.24), side=-360, bell=-24)),
              (.4667, P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, 14), 'head': (-20, 0, -12), 'at': (0, -.04, -.04)}), (-.16, -.64, 1.16), (94, 0, 0), (10, 4, 0), left=(.18, -.62, 1.22), side=-360, bell=10)),
              (.8, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, 6), 'head': (-14, 0, -4)}), (-.30, -.46, 1.10), (70, 0, 0), (46, 60, 40), left=(.36, -.40, 1.10), side=-360)), (1.3667, mix(HOLD, {}))),
    moves.stunned(P({}, (-.44, -.20, .88), (40, -10, 0), (30, 10, -20), left=(.40, -.16, .86)), sway={'lash_0': 3, 'lash_1': 2, 'bell': 12}),
    moves.claim((-.50, -.34, .84), r, tool=(20, -20, 0), lash_0=(30, 0, -20), lash_1=(20, 0, -30), lash_2=(-2, 0, -40), bell=(-10, 0, 0)),
    # Home: he calls them in, one hand at his mouth.
    moves.recall(P(mix(BROAD, {'chest': (-4, 0, 10), 'head': (-10, 0, 0)}), (-.48, -.24, 1.00), (30, -14, 0), left=(.110, -.270, 1.47), over=.10), sway={'lash_0': 1.5, 'lash_1': 2, 'bell': 8}),
    moves.death(HOLD, P({}, (-.42, -.28, .86), (80, 0, 0), (-14, -28, -30), left=(.36, -.20, .84), bell=20), r({}, right=(-.42, -.42, 1.10), tool=(74, 0, 0), left=(.34, -.40, 1.0), lash_0=(0, 0, 56), lash_1=(0, 0, 16), lash_2=(0, 0, -4), bell=(30, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Osmund', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .2333), ('attack', .267), ('attack', .3333), ('q', .1), ('q', .2), ('w', .1333), ('e', .1333), ('r', .4667), ('recall', 0), ('death', 1.3)])
