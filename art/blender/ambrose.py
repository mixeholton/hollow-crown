"""Ambrose, the Moneylender (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/ambrose.py -- <folder for pictures and the game's file> [--film]

Everybody at court owed him, and then everybody was gone, and nothing had been paid. He carries the box himself now, and
the scales on his shoulders have not stood level since. What he shoots with is what he is owed; he expects it back.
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

COAT, COAT_LIGHT, COAT_DARK, VEST, VEST_LIGHT, BRASS, BRASS_LIGHT, BRASS_DARK, FELT, FELT_LIGHT, LINEN, PALE, GREY, OAK, OAK_DARK, HOLLOW = '#5E5C48', '#7E7A60', '#3C3A30', '#9A7E54', '#B89A6A', '#C8A864', '#DEC488', '#8E7440', '#3A353E', '#544E58', '#E4DAC6', '#DCC6B0', '#A8A4A0', '#7C5638', '#543824', '#1A161A'
X, Y = people.GRIP
BEAM = (0, .165, 1.440)
ARM = .400
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('beam', BEAM, (0, BEAM[1], 1.60), 'chest'), ('pan_L', (ARM, BEAM[1], 1.470), (ARM, BEAM[1], 1.20), 'beam'), ('pan_R', (-ARM, BEAM[1], 1.470), (-ARM, BEAM[1], 1.20), 'beam')]


def model():
    m = hc.Model(seed=199)
    people.legs(m, VEST, LEATHER_DARK, calf=LINEN, thick=.86)
    for s in (-1, 1):
        m.box((.10 * s, -.135, .085), (.060, .020, .050), BRASS, 'foot' + ('_L' if s > 0 else '_R'))
    people.coat(m, COAT, SIDE, COAT_DARK, hem=.24, wide=.270, gap=.55, folds=8, waist=.158)
    people.trunk(m, COAT, COAT_LIGHT, wide=.88, deep=.92)
    waistcoat(m)
    for side in (1, -1):
        people.arm(m, side, COAT, SIDE, PALE, wide=.90, bell=1.10, top=.64)
        s = '_L' if side > 0 else '_R'
        m.tube([(.352 * side, -.066, .912), (.374 * side, -.102, .862)], [.046, .060], 8, LINEN, 'forearm' + s)
    people.mantle(m, COAT_DARK, reach=.330, drop=1.150, segs=20, points=.045)
    head(m)
    hat(m)
    strongbox(m)
    scales(m)
    cannon(m)
    return m


def coin(m, at, axis, size, paint, bone, thick=.012):
    x, y, z = at
    d = tuple(a * thick / 2 for a in axis)
    m.tube([(x - d[0], y - d[1], z - d[2]), (x + d[0], y + d[1], z + d[2])], size, 9, paint, bone, caps=(True, True))


def waistcoat(m):
    m.upright([(.860, .140, .128, 0, -.010), (.930, .146, .130, 0, -.012), (1.020, .136, .124, 0, -.012), (1.130, .146, .132, 0, -.008), (1.235, .150, .124, 0, -.006)], 14, lambda band, a: VEST_LIGHT if band % 2 else VEST, ['hips', 'hips', 'spine', 'spine', 'chest'], arc=(FRONT - 1.05, FRONT + 1.05))
    for k in range(5):
        coin(m, (0, -.146 - .002 * (k % 2), .895 + .070 * k), (0, 1, 0), .021, BRASS_LIGHT, 'hips' if k < 2 else 'spine')
    # A watch chain, and a purse of what he could not get into the box.
    people.chain(m, [(-.105, -.118, .985), (-.080, -.138, .962), (-.050, -.150, .950), (-.022, -.154, .960)], 'hips', size=.013, colour=BRASS)
    m.upright([(.690, .01, .01, .150, -.165), (.705, .050, .046, .150, -.165), (.760, .062, .058, .150, -.165), (.815, .028, .028, .146, -.156), (.845, .044, .042, .144, -.152), (.850, .02, .02, .144, -.152)], 9, lambda band, a: LEATHER if band != 3 else SIDE, {'hips': .6, 'skirt_F': .4})
    m.tube([(.144, -.140, .845), (.140, -.110, .945)], .009, 4, LEATHER_DARK, 'hips')


def head(m):
    people.face(m, skin=PALE, wide=.90, nose=1.55, mouth='#7A4A44')
    m.tube([(0, -.180, 1.550), (0, -.226, 1.512), (0, -.216, 1.488)], [.020, .024, .006], 6, PALE, 'head')
    m.tube([(0, -.115, 1.440), (0, -.158, 1.425), (0, -.190, 1.400)], [.036, .028, .006], 6, GREY, 'head')  # a beard to a point
    for s in (-1, 1):
        m.tube([(.112 * s, -.080, 1.570), (.130 * s, -.070, 1.500), (.118 * s, -.078, 1.430)], [.024, .034, .010], 6, GREY, 'head')
        m.box((.050 * s, -.142, 1.618), (.058, .022, .014), GREY, 'head', turn=(0, 16 * s, 8 * s))
    m.upright([(1.45, .110, .110, 0, .036), (1.55, .144, .152, 0, .014), (1.66, .144, .154, 0, .004)], 12, GREY, 'head', arc=(FRONT + 1.05, FRONT + 2 * math.pi - 1.05))
    # An eyeglass, to see what a thing is worth.
    m.ring((.048, -.162, 1.572), .040, .008, BRASS_LIGHT, 'head', axis=(0, 1, 0), segs=10)
    m.tube([(.086, -.158, 1.560), (.112, -.150, 1.480), (.100, -.165, 1.360), (.060, -.170, 1.260)], .0055, 4, BRASS, {'head': .5, 'chest': .5})
    m.upright([(1.335, .080, .080, 0, -.010), (1.350, .100, .098, 0, -.014), (1.385, .094, .092, 0, -.016), (1.395, .07, .07, 0, -.016)], 10, LINEN, 'chest')


def hat(m):
    # As tall as a debt: narrow, straight, a little crooked at the top.
    m.upright([(1.655, .130, .140, 0, .000), (1.668, .228, .240, 0, -.002), (1.690, .232, .244, 0, -.002), (1.695, .150, .160, 0, .0)], 16, lambda band, a: FELT if band == 0 else SIDE, 'head', shape=lambda i, a: (1, .022 * math.cos(2 * a) if i in (1, 2) else 0))
    m.upright([(1.685, .148, .156), (1.700, .142, .150), (1.775, .138, .146), (1.780, .136, .144), (1.920, .134, .142, .006, .012), (2.060, .146, .154, .020, .030), (2.075, .138, .146, .022, .032), (2.078, .01, .01, .022, .032)], 14,
              lambda band, a: SIDE if band == 1 else FELT_LIGHT if band > 5 else FELT, 'head', caps=(False, True))
    m.box((.030, -.146, 1.738), (.060, .018, .064), BRASS, 'head')
    m.box((.095, -.118, 1.800), (.070, .008, .110), LINEN, 'head', turn=(0, 12, 40))  # an account, tucked in the band


def strongbox(m):
    # On his back, by straps; its lid does not quite shut on what is in it.
    y = .300
    m.box((0, y, 1.010), (.350, .200, .300), OAK, {'chest': .5, 'spine': .5})
    m.box((0, y, 1.166), (.330, .184, .016), LIGHT, {'chest': .5, 'spine': .5})
    m.loft([((-.185, y, 1.176), (0, .110, 0), (0, 0, .075)), ((.185, y, 1.176), (0, .110, 0), (0, 0, .075))], 10, SIDE, {'chest': .5, 'spine': .5}, arc=(0, math.pi), caps=(True, True))
    m.box((0, y, 1.180), (.372, .222, .014), OAK_DARK, {'chest': .5, 'spine': .5})
    for x in (-.115, .115):
        m.box((x, y, 1.005), (.036, .214, .316), IRON, {'chest': .5, 'spine': .5})
        m.loft([((x - .018, y, 1.180), (0, .118, 0), (0, 0, .083)), ((x + .018, y, 1.180), (0, .118, 0), (0, 0, .083))], 10, IRON, {'chest': .5, 'spine': .5}, arc=(0, math.pi), caps=(True, True))
    m.box((0, y + .112, 1.120), (.082, .026, .100), BRASS, {'chest': .5, 'spine': .5})
    m.box((0, y + .127, 1.115), (.018, .008, .040), HOLLOW, {'chest': .5, 'spine': .5})
    m.box((0, y + .104, .955), (.200, .010, .120), SIDE, {'chest': .5, 'spine': .5})
    for s in (-1, 1):
        m.tube([(.130 * s, .200, 1.140), (.128 * s, .165, 1.270), (.124 * s, .090, 1.352), (.120 * s, .000, 1.372), (.118 * s, -.095, 1.342), (.118 * s, -.170, 1.262), (.130 * s, -.175, 1.150)], .019, 5, LEATHER, 'chest')


def scales(m):
    # A balance behind his neck; its pans hang out over his shoulders.
    x, y, z = BEAM
    m.tube([(0, .200, 1.230), (0, y + .010, 1.360), (0, y, 1.470)], [.022, .018, .018], 6, BRASS_DARK, 'chest')
    m.tube([(-ARM, y, 1.478), (-.20, y, 1.462), (0, y, 1.452), (.20, y, 1.462), (ARM, y, 1.478)], [.012, .016, .024, .016, .012], 6, BRASS, 'beam')
    for s, bone in ((1, 'pan_L'), (-1, 'pan_R')):
        cx = ARM * s
        m.ring((cx, y, 1.478), .024, .008, BRASS_DARK, bone, axis=(0, 1, 0), segs=7)
        for k in range(3):
            a = 2 * math.pi * k / 3 + .5
            m.tube([(cx, y, 1.458), (cx + .098 * math.cos(a), y + .098 * math.sin(a), 1.268)], .0045, 4, BRASS_DARK, bone)
        m.upright([(1.238, .012, .012, cx, y), (1.246, .070, .070, cx, y), (1.272, .108, .108, cx, y), (1.278, .100, .100, cx, y), (1.258, .062, .062, cx, y), (1.256, .01, .01, cx, y)], 11, lambda band, a: BRASS if band < 2 else BRASS_DARK, bone)
    # In one of them coins; in the other, somebody's heart, which weighs less.
    for k, (dx, dy) in enumerate(((-.022, .0), (.030, .016), (.004, -.034), (.004, .004))):
        coin(m, (ARM + dx, y + dy, 1.272 + .010 * (k % 3)), (.10 * (k - 1), .06, 1), .036, BRASS_LIGHT, 'pan_L', thick=.016)
        coin(m, (ARM + dx * .4, y + dy * .4, 1.306 + .012 * k), (.05, .04 * (k - 1), 1), .034, BRASS_LIGHT if k % 2 else BRASS, 'pan_L', thick=.012)
    m.tube([(-ARM, y, 1.262), (-ARM, y, 1.300), (-ARM + .010, y, 1.325)], [.010, .038, .016], 7, SIDE, 'pan_R', caps=(True, True))


def cannon(m):
    # A hand cannon with a mouth as wide as a purse; a pillar of coins feeds it from above (+Y, when it lies level).
    m.loft([((X, Y - .012, .800), (.028, 0, 0), (0, .040, 0)), ((X, Y - .055, .700), (.026, 0, 0), (0, .038, 0)), ((X, Y - .115, .610), (.030, 0, 0), (0, .044, 0)), ((X, Y - .150, .575), (.022, 0, 0), (0, .030, 0))], 8, OAK, 'tool', caps=(True, True))
    m.tube([(X, Y, .755), (X, Y, .775), (X, Y, .960), (X, Y, 1.000)], [.030, .052, .050, .044], 9, IRON, 'tool')
    m.tube([(X, Y, .985), (X, Y, 1.180), (X, Y, 1.270), (X, Y, 1.330)], [.040, .044, .062, .104], 10, BRASS, 'tool', caps=(True, False))
    m.upright([(1.318, .102, .102, X, Y), (1.345, .120, .120, X, Y), (1.354, .098, .098, X, Y), (1.300, .064, .064, X, Y), (1.220, .01, .01, X, Y)], 10, lambda band, a: BRASS_LIGHT if band < 2 else HOLLOW, 'tool')
    for z in (1.010, 1.160):
        m.tube([(X, Y, z - .018), (X, Y, z + .018)], .052, 10, SIDE, 'tool')
    m.box((X, Y - .040, .940), (.040, .060, .130), OAK_DARK, 'tool')
    m.ring((X, Y - .072, .850), .034, .007, BRASS_DARK, 'tool', axis=(1, 0, 0), segs=8)
    for k in range(7):
        coin(m, (X + .004 * (k % 2), Y + .060 + .021 * k, .880 + .003 * (k % 3)), (0, 1, 0), .040, BRASS_LIGHT if k % 2 else BRASS, 'tool', thick=.017)
    for dx, dz in ((.045, 0), (-.045, 0), (0, -.046)):
        m.tube([(X + dx, Y + .040, .880 + dz), (X + dx, Y + .220, .880 + dz)], .007, 4, IRON, 'tool')


r = Reach(EXTRA)
# The pans hang down, whatever he does; the beam tips (`tip` > 0: to his left, where the money lies).
def P(body, right, tool, left=None, tip=8, swing=0, **more):
    pose = r(body, right=right, tool=tool, left=left, **more)
    return mix(r(mix(pose, {'beam': (0, tip, 0)}), pan_L=(swing, 0, 0), pan_R=(swing * .8, 0, 0)))


THIN = {'thigh_L': (-8, -3, 0), 'shin_L': (10, 0, 0), 'thigh_R': (4, 3, 0), 'shin_R': (4, 0, 0), 'spine': (4, 0, 0), 'chest': (6, 0, 0), 'head': (-8, 0, 0)}
HOLD = P(mix(THIN, {'chest': (0, 0, -6), 'head': (0, 0, 6)}), (-.46, -.26, .92), (42, -8, 0), (.32, -.30, .92))
CARRY = P({'spine': (4, 0, 0), 'chest': (4, 0, 0)}, (-.34, -.34, 1.02), (30, 30, 0), swing=12)
AIM = lambda back=0.0, up=0, tip=4, swing=0: P(mix(moves.STEP, {'spine': (2, 0, 0), 'chest': (2, 0, 14), 'head': (-2, 0, -14)}), (-.16, -.56 + back, 1.24 + back * .3), (90 - up, 0, 0), (.02, -.60 + back, 1.16), tip, swing)
COUNT = lambda x, y, z, tip, nod=8: P(mix(THIN, {'head': (nod, 0, 0)}), (-.42, -.22, .92), (40, -10, 0), (x, y, z), tip)

ALL = [
    moves.idle(HOLD, glance=12, seconds=2.8, sway={'pan_L': 5, 'pan_R': -5}),
    moves.run(CARRY, seconds=.5333, lean=.9, reach=.95, sway={'pan_L': 14, 'pan_R': -14}),
    moves.act('attack', (0, HOLD), (.167, AIM(.06, 4)), (.2333, AIM()), (.267, AIM(.02, 3)), (.3667, AIM(.15, 24, 12, -16)), (.75, mix(HOLD, {'pan_L': (6, 0, 0), 'pan_R': (6, 0, 0)})), (1.0667, HOLD)),
    # Q: the hand held out, and closed.
    moves.act('q', (0, HOLD), (.1, P(mix(THIN, {'chest': (0, 0, -18), 'head': (4, 0, 14)}), (-.46, -.14, .96), (30, -16, 0), (.18, -.70, 1.22), -10)), (.2, P(mix(THIN, {'spine': (-6, 0, 0), 'chest': (-6, 0, 16), 'head': (4, 0, -12)}), (-.46, -.20, .96), (30, -16, 0), (.24, -.34, 1.24), 24)),
              (.45, P(mix(THIN, {'spine': (-4, 0, 0), 'chest': (-4, 0, 14), 'head': (10, 0, -18)}), (-.46, -.20, .96), (30, -16, 0), (.24, -.32, 1.26), 18)), (.8333, HOLD)),
    # W: a handful, sown.
    moves.act('w', (0, HOLD), (.1, P(mix(moves.BACK, {'chest': (0, 0, 32), 'head': (0, 0, -26)}), (-.40, -.32, .98), (30, 0, 0), (.46, .10, 1.30), 2)), (.2, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, -22), 'head': (-10, 0, 18)}), (-.48, -.10, .98), (30, 0, 0), (.20, -.70, 1.12), 16, -10)),
              (.3333, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (6, 0, -34), 'head': (-10, 0, 28)}), (-.48, -.06, .98), (30, 0, 0), (-.16, -.62, 1.14), 4, 8)), (.8333, HOLD)),
    # E: gone, with one hand on his hat.
    moves.act('e', (0, P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (6, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .06)}), (-.36, -.24, .92), (60, 20, 0), ('head', (.170, -.040, 1.700)), swing=10)),
              (.1333, P({'spine': (18, 0, 0), 'chest': (10, 0, 0), 'head': (-20, 0, 0), 'thigh_L': (-56, 0, 0), 'shin_L': (30, 0, 0), 'thigh_R': (40, 0, 0), 'shin_R': (30, 0, 0), 'skirt_B': (40, 0, 0), 'at': (0, 0, .02)}, (-.38, -.10, .96), (80, 20, 0), ('head', (.170, -.040, 1.700)), 0, 40)),
              (.2667, P(mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (4, 0, 0), 'head': (-8, 0, 0), 'skirt_B': (14, 0, 0), 'at': (0, 0, .08)}), (-.36, -.24, .96), (50, 20, 0), ('head', (.170, -.040, 1.700)), 0, -24)), (.7, HOLD)),
    # R: the whole purse at once.
    moves.act('r', (0, HOLD), (.1333, P(mix(moves.BACK, {'chest': (0, 0, 14), 'head': (8, 0, -14)}), (-.20, -.36, 1.06), (40, 0, 0), (-.04, -.40, 1.24), 30)), (.2667, P(mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (4, 0, 14), 'head': (-10, 0, -14), 'at': (0, 0, .08)}), (-.16, -.50, 1.18), (88, 0, 0), (.02, -.58, 1.10), 30)),
              (.4, P(mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (4, 0, 14), 'head': (-10, 0, -14), 'at': (0, 0, .08)}), (-.16, -.56, 1.18), (90, 0, 0), (.02, -.62, 1.10), 26)),
              (.5, P(mix(moves.BACK, {'spine': (-14, 0, 0), 'chest': (-10, 0, 14), 'head': (4, 0, -10), 'at': (0, .10, -.02)}), (-.18, -.34, 1.40), (40, 0, 0), (.02, -.40, 1.32), -14, -40)), (.7667, P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-4, 0, 8)}), (-.24, -.36, 1.20), (40, 0, 0), (.16, -.40, 1.12), 6, 18)), (1.3, HOLD)),
    moves.stunned(P({}, (-.38, -.20, .84), (130, 0, 0), (.36, -.16, .84)), sway={'pan_L': 14, 'pan_R': 14}),
    moves.claim((-.46, -.36, .74), r, tool=(40, -8, 0), pan_L=(0, 0, 0), pan_R=(0, 0, 0)),
    # Home: he counts it once more.
    moves.act('recall', (0, COUNT(.10, -.36, 1.12, 10)), (.25, COUNT(.14, -.38, 1.20, 4, 2)), (.5, COUNT(.10, -.36, 1.12, 14)), (.75, COUNT(.14, -.38, 1.20, 8, 2)), (1.0, COUNT(.10, -.36, 1.12, 18)), (1.5, COUNT(.22, -.34, 1.06, 0, -4)), (2.0, COUNT(.10, -.36, 1.12, 10))),
    moves.death(HOLD, P({}, (-.40, -.26, .84), (110, 0, 0), (.36, -.20, .84), -20, 20), P({}, (-.40, -.42, 1.10), (74, 0, 0), (.32, -.40, 1.0), -10, 60)),
]

if __name__ == '__main__':
    rig, body = people.make('Ambrose', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .2333), ('attack', .3667), ('q', .1), ('q', .2), ('w', .2), ('e', .1333), ('r', .4), ('r', .5), ('recall', 0), ('claim', 0), ('death', 1.3)])
