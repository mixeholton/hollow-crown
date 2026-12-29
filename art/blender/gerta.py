"""Gerta, the Founder (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/gerta.py -- <folder for pictures and the game's file> [--film]

She cast every bell in the city, and the king's own face on the coin. The last thing in her furnace was to have been his
statue. She never poured it; she carries the furnace about with the fire in, for the day somebody tells her whose face to use.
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

DRESS, DRESS_LIGHT, DRESS_DARK, HIDE, HIDE_LIGHT, HIDE_DARK, SKIN, FLUSH, HAIR, HAIR_LIGHT, CLAY, CLAY_LIGHT, CLAY_DARK, COPPER, TIN, LEAD, SOOT = '#5A4650', '#7A606C', '#3A2C34', '#8C6A48', '#AC8660', '#644A32', '#D2A084', '#B86A54', '#A8502C', '#C86C3C', '#A8745A', '#C08E72', '#6E4838', '#C8794C', '#C2C6C8', '#6C7078', '#1C1A1E'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('furnace', (0, .260, 1.02), (0, .320, 1.40), 'chest'), ('ingots', (.270, -.120, .900), (.270, -.120, .66), 'hips'), ('plait_L', (.120, -.040, 1.440), (.190, -.130, 1.120), 'head'), ('plait_R', (-.120, -.040, 1.440), (-.190, -.130, 1.120), 'head')]


def model():
    m = hc.Model(seed=313)
    people.legs(m, DRESS_DARK, LEATHER_DARK, calf=HIDE_DARK, thick=1.44)
    people.coat(m, DRESS, SIDE, DRESS_DARK, hem=.230, wide=.390, gap=0, folds=8, waist=.262)
    people.trunk(m, DRESS, DRESS_LIGHT, front=HIDE, wide=1.62, deep=1.56)
    for side in (1, -1):
        people.arm(m, side, DRESS, HIDE_LIGHT, HIDE, wide=1.58, bell=1.10, top=.92)
        s = '_L' if side > 0 else '_R'
        # Gauntlets to the elbow, scorched at the ends.
        m.tube([(.306 * side, .020, 1.055), (.322 * side, .000, 1.015), (.346 * side, -.052, .945), (.362 * side, -.084, .892)], [.126, .112, .092, .088], 9, lambda band, a: SIDE if band == 0 else HIDE if band == 1 else HIDE_DARK, 'forearm' + s, caps=(True, True))
    people.mantle(m, DRESS_DARK, reach=.400, drop=1.130, segs=20, points=.020)
    head(m)
    apron(m)
    furnace(m)
    ingots(m)
    ladle(m)
    return m


def head(m):
    people.face(m, skin=SKIN, wide=1.12, nose=1.30, mouth='#8A4236')
    for s in (-1, 1):
        m.tube([(.092 * s, -.128, 1.520), (.096 * s, -.146, 1.519)], [.036, .026], 7, FLUSH, 'head')
        m.box((.058 * s, -.156, 1.612), (.066, .020, .016), HAIR, 'head', turn=(0, 12 * s, 0))
    m.upright([(1.470, .150, .142, 0, .028), (1.560, .174, .172, 0, .016), (1.660, .172, .172, 0, .010)], 12, lambda band, a: HAIR if round(a * 4) % 2 else HAIR_LIGHT, 'head', arc=(FRONT + .90, FRONT + 2 * math.pi - .90))
    # A felt cap with flaps, smoked black, and over it a visor of dark glass pushed up.
    m.upright([(1.640, .176, .178, 0, .004), (1.700, .176, .180, 0, .006), (1.770, .142, .148, 0, .012), (1.810, .080, .086, 0, .018), (1.818, .010, .010, 0, .018)], 14, lambda band, a: SIDE if band == 0 else SOOT if from_front(a) > 2.2 and band > 1 else HIDE_DARK, 'head')
    m.loft([((0, -.196, 1.735), (.128, 0, 0), (0, .014, .006)), ((0, -.232, 1.800), (.132, 0, 0), (0, .014, .006)), ((0, -.228, 1.862), (.110, 0, 0), (0, .014, .004))], 8, HIDE, 'head', caps=(True, True))
    m.box((0, -.248, 1.800), (.170, .018, .058), LIGHT, 'head', turn=(-6, 0, 0))  # the fire is still in the glass
    # Two plaits, each with a copper ring at its end.
    for s in (-1, 1):
        bone = 'plait_L' if s > 0 else 'plait_R'
        m.tube([(.138 * s, -.030, 1.500), (.172 * s, -.075, 1.420), (.184 * s, -.135, 1.330), (.186 * s, -.180, 1.230), (.184 * s, -.205, 1.130), (.182 * s, -.212, 1.070)], [.040, .048, .046, .042, .036, .030], 7, lambda band, a: HAIR if band % 2 else HAIR_LIGHT, bone, caps=(True, True))
        m.tube([(.184 * s, -.204, 1.135), (.183 * s, -.209, 1.100)], .043, 8, COPPER, bone)
        m.tube([(.182 * s, -.212, 1.080), (.180 * s, -.216, 1.020)], [.034, .010], 6, HAIR_LIGHT, bone)


def apron(m):
    hung = lambda p: {'hips': max(0, min(1, (p.z - .25) / .55)), 'skirt_F': max(0, min(1, (.80 - p.z) / .55))}
    m.loft([((0, -.262, .860), (.200, 0, 0), (0, .020, 0)), ((0, -.328, .64), (.222, 0, 0), (0, .020, 0)), ((0, -.386, .44), (.226, 0, 0), (0, .020, 0)), ((0, -.420, .310), (.196, 0, 0), (0, .020, 0))], 6, lambda band, a: HIDE if band < 2 else HIDE_DARK, hung, caps=(True, True))
    m.loft([((0, -.248, .990), (.160, 0, 0), (0, .018, 0)), ((0, -.226, 1.120), (.150, 0, 0), (0, .018, 0)), ((0, -.196, 1.230), (.120, 0, 0), (0, .018, 0))], 6, HIDE, {'spine': .6, 'chest': .4}, caps=(True, True))
    for x, z, w in ((-.10, .58, .05), (.09, .50, .06), (.02, .66, .04), (-.05, .46, .05)):  # splashes, long set
        m.box((x, -.268 - .30 * (.860 - z) - .020, z), (w, .014, w * 1.3), (COPPER, TIN, LEAD)[int(z * 100) % 3], hung, turn=(-16, 0, 30))
    m.upright([(.850, .284, .272), (.858, .300, .288), (.926, .290, .276), (.934, .270, .256)], 16, SIDE, 'hips')
    m.box((0, -.292, .892), (.090, .026, .086), COPPER, 'hips')


def furnace(m):
    # Of clay and iron hoops, with a door that shows the fire and a chimney that leans.
    x, y = 0, .395
    paint = lambda band, a: IRON if band in (2, 6) else CLAY_DARK if band > 8 else SIDE if band == 4 else CLAY_LIGHT if round(a * 2 + band) % 4 == 0 else CLAY
    m.upright([(.780, .120, .100, x, y), (.800, .206, .176, x, y), (.880, .226, .192, x, y), (.925, .232, .198, x, y), (1.020, .226, .194, x, y), (1.085, .222, .190, x, y), (1.200, .206, .176, x, y), (1.245, .206, .176, x, y),
               (1.350, .160, .138, x, y), (1.420, .104, .092, x, y), (1.440, .096, .086, x, y)], 16, paint, 'furnace', caps=(True, True))
    m.tube([(x, y, 1.400), (x + .010, y + .010, 1.560), (x + .040, y + .030, 1.700), (x + .078, y + .046, 1.830)], [.078, .070, .066, .074], 9, lambda band, a: CLAY_DARK if band else IRON, 'furnace')
    m.tube([(x + .072, y + .044, 1.800), (x + .088, y + .050, 1.862)], [.086, .092], 9, IRON, 'furnace')
    people.flame(m, (x + .082, y + .048, 1.846), 'furnace', 2.0)
    m.loft([((x, y + .196, .985), (.098, 0, 0), (0, 0, .098)), ((x, y + .214, .985), (.106, 0, 0), (0, 0, .106)), ((x, y + .218, .985), (.082, 0, 0), (0, 0, .082))], 10, IRON, 'furnace')
    m.loft([((x, y + .204, .985), (.084, 0, 0), (0, 0, .084)), ((x, y + .206, .985), (.004, 0, 0), (0, 0, .004))], 10, LIGHT, 'furnace')
    for dx in (-.040, 0, .040):
        m.box((x + dx, y + .216, .985), (.012, .014, .170), IRON, 'furnace')
    for s in (-1, 1):
        m.tube([(.150 * s, y - .150, 1.225), (.160 * s, .160, 1.350), (.166 * s, .060, 1.402), (.172 * s, -.060, 1.385), (.178 * s, -.175, 1.310), (.182 * s, -.250, 1.180), (.182 * s, -.262, 1.080)], .026, 5, HIDE_DARK, 'chest')


def ingots(m):
    # Three bars at her left: red, white and grey.
    x, y, z = .286, -.110, .880
    m.tube([(x - .030, y, z + .030), (x, y - .010, z - .030)], .014, 5, IRON, 'hips')
    for k, metal in enumerate((COPPER, TIN, LEAD)):
        m.box((x + .012, y - .060 + .062 * k, z - .110 - .014 * k), (.052, .046, .150), metal, 'ingots', turn=(8 * (1 - k), 0, 0), taper=.76)
        m.tube([(x + .004, y - .020 + .012 * k, z - .025), (x + .010, y - .060 + .062 * k, z - .045)], .007, 4, IRON, 'ingots')


def ladle(m):
    # A foundry ladle: a crucible held in an iron ring on a long shank, with a cross handle to tip it by.
    m.tube([(X, Y, .42), (X, Y, .46), (X, Y, .80), (X, Y, 1.32)], [.022, .029, .026, .024], 7, lambda band, a: IRON if band < 1 else WOOD, 'tool', caps=(True, True))
    m.tube([(X - .070, Y, .455), (X + .070, Y, .455)], .018, 6, WOOD, 'tool')
    m.tube([(X, Y, 1.00), (X, Y, 1.10)], .036, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.28), (X, Y, 1.40), (X, Y - .020, 1.470)], [.030, .024, .022], 6, IRON, 'tool')
    cx, cy = X, Y - .125
    m.ring((cx, cy, 1.545), .118, .017, IRON, 'tool', segs=12)
    m.tube([(X, Y - .016, 1.460), (X, Y + .010, 1.545)], .020, 5, IRON, 'tool')
    cup = [(1.400, .046, .046, cx, cy), (1.412, .078, .078, cx, cy), (1.500, .102, .102, cx, cy), (1.600, .112, .112, cx, cy), (1.622, .122, .122, cx, cy), (1.620, .094, .094, cx, cy), (1.580, .090, .090, cx, cy)]
    m.upright(cup, 12, lambda band, a: SIDE if band == 3 else CLAY_DARK if band > 3 else CLAY if band != 1 else CLAY_LIGHT, 'tool', caps=(True, False), shape=lambda i, a: (1 + (.26 if from_front(a) < .3 and i in (4, 5) else 0), 0))
    m.upright([(1.592, .098, .098, cx, cy), (1.600, .060, .060, cx, cy), (1.604, .006, .006, cx, cy)], 10, LIGHT, 'tool')
    people.flame(m, (cx + .020, cy + .015, 1.596), 'tool', 1.1)
    m.tube([(cx - .020, cy - .118, 1.605), (cx - .018, cy - .136, 1.560), (cx - .016, cy - .130, 1.500)], [.014, .013, .017], 5, LIGHT, 'tool', caps=(True, True))  # one drop always runs


r = Reach(EXTRA)
P = lambda body, right, tool=(0, 0, 0), left=None, furnace=0, ingots=0, plaits=0, **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.8, .30, -.8), **more), {'furnace': (furnace, 0, 0), 'ingots': (ingots, 0, 0), 'plait_L': (plaits, 0, 0), 'plait_R': (plaits, 0, 0)})
STAND = {'thigh_L': (-4, -9, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 9, 0), 'shin_R': (4, 0, 0)}
HOLD = P(mix(STAND, {'chest': (3, 0, -5), 'head': (0, 0, 6)}), (-.52, -.26, .98), (-2, -4, 0), (.44, -.20, .92))
CARRY = P({'chest': (3, 0, 0)}, (-.52, -.22, 1.02), (20, -8, 0), furnace=3)
BOTH = lambda body, right, tool, **more: P(body, right, tool, ('tool', (X, Y, .60)), **more)
SCOOP = P(mix(moves.BACK, {'spine': (-2, 0, 0), 'chest': (-4, 0, -30), 'head': (4, 0, 25)}), (-.54, .02, 1.22), (-46, -18, 0), (.36, -.40, 1.10), furnace=-3)
THROW = P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, 22), 'head': (-12, 0, -18)}), (-.20, -.64, 1.12), (72, 0, 0), (.50, .02, 1.02), furnace=5, ingots=14, plaits=-20)
POUR = BOTH(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, 0), 'head': (-14, 0, 0)}), (-.14, -.60, 1.04), (64, 0, 26), furnace=5, ingots=10, plaits=-14)

ALL = [
    moves.idle(HOLD, sway={'ingots': 4, 'furnace': .8, 'plait_L': 2, 'plait_R': 2}, glance=8, seconds=3.0),
    moves.run(CARRY, seconds=.6, lean=.75, reach=.95, bob=.05, sway={'ingots': 12, 'furnace': 2, 'plait_L': 8, 'plait_R': 8}),
    moves.act('attack', (0, HOLD), (.167, SCOOP), (.267, THROW), (.42, mix(THROW, {'tool': (10, 0, 0), 'furnace': (-3, 0, 0)})), (.75, mix(HOLD, {'ingots': (-8, 0, 0)})), (1.0667, HOLD)),
    # Q: copper, thrown while it runs.
    moves.act('q', (0, HOLD), (.1, mix(SCOOP, {'at': (0, 0, -.03)})), (.2, THROW), (.3333, mix(THROW, {'tool': (16, 0, 0), 'chest': (4, 0, 8)})), (.8333, HOLD)),
    # W: tin, poured where they will stand.
    moves.act('w', (0, HOLD), (.0667, BOTH(mix(moves.BACK, {'chest': (-6, 0, -10), 'head': (4, 0, 8)}), (-.32, -.30, 1.24), (-16, 0, 0), furnace=-3)), (.1667, POUR), (.4, mix(POUR, {'tool': (6, 0, 16), 'chest': (0, 0, 14)})), (.9, HOLD)),
    # E: lead, from the hand.
    moves.act('e', (0, P(mix(STAND, {'chest': (2, 0, 28), 'head': (0, 0, -20)}), (-.50, -.24, .98), (0, -8, 0), (.42, .10, 1.04))), (.1667, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -22), 'head': (-12, 0, 18)}), (-.54, -.06, 1.02), (-6, -14, 0), (.12, -.68, 1.10), furnace=4, ingots=16, plaits=-16)),
              (.3, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -30), 'head': (-10, 0, 24)}), (-.54, -.04, 1.0), (-6, -14, 0), (.02, -.60, .96), furnace=1, ingots=-8)), (.8, HOLD)),
    # R: the mould is under their feet, and she breaks it.
    moves.act('r', (0, HOLD), (.2, BOTH(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-14, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .04)}), (-.22, -.24, 1.56), (-34, 0, 0), furnace=-8, plaits=14)),
              (.3667, BOTH(mix(moves.CROUCH, {'spine': (18, 0, 0), 'chest': (16, 0, 0), 'head': (-22, 0, 0), 'at': (0, 0, .05)}), (-.12, -.62, .80), (84, 0, 0), furnace=12, ingots=20, plaits=-24)),
              (.6, BOTH(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (12, 0, 0), 'head': (-22, 0, 0), 'at': (0, 0, .06)}), (-.12, -.60, .84), (78, 0, 0), furnace=2, ingots=-8)), (1.3, HOLD)),
    moves.stunned(P({}, (-.46, -.26, .86), (22, 14, 0), (.42, -.20, .84), furnace=4), sway={'ingots': 10, 'plait_L': 8, 'plait_R': 8}),
    moves.claim((-.52, -.34, .84), r, tool=(4, -8, 0)),
    # Home: she blows on it and looks how it is coming on.
    moves.recall(P(mix(STAND, {'chest': (4, 0, 6), 'head': (14, 0, -4)}), (-.24, -.40, .92), (2, 14, 0), (.34, -.26, .96)), sway={'ingots': 4, 'plait_L': 3, 'plait_R': 3}),
    moves.death(HOLD, P({}, (-.48, -.36, .74), (28, 10, 0), (.40, -.24, .80), furnace=8), P({}, (-.42, -.40, 1.10), (60, 0, 0), (.32, -.40, 1.0), furnace=6, ingots=20)),
]

if __name__ == '__main__':
    rig, body = people.make('Gerta', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .2), ('w', .1667), ('e', .1667), ('r', .2), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
