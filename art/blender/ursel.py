"""Ursel, the Cook (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/ursel.py -- <folder for pictures and the game's file> [--film]

Four hundred sat down to her table every noon. Nobody has since, and she keeps the fire in, the fat clear and the salt dry.
The pot goes where she goes; there has been nothing in it for years, and she still tastes it.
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

DRESS, DRESS_LIGHT, DRESS_DARK, LINEN, LINEN_DARK, SKIN, FLUSH, HAIR, HAIR_LIGHT, POT, POT_LIGHT, SOOT, COPPER, COPPER_DARK, SALT, FAT = '#8A4A34', '#A8634A', '#5C3026', '#E8DCC4', '#C2B296', '#D8A88C', '#C4745C', '#8E8A88', '#ACA8A4', '#3C3E46', '#565964', '#17151A', '#C07A48', '#8E5636', '#EFEBE2', '#E2C67C'
X, Y = people.GRIP
PAN = (.285, -.150, .905)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('pot', (0, .285, 1.02), (0, .365, 1.36), 'chest'), ('pan', PAN, (PAN[0] + .03, PAN[1], .60), 'hips'), ('braid', (.05, .150, 1.50), (.10, .200, 1.20), 'head')]
BROAD = 1.62


def model():
    m = hc.Model(seed=211)
    people.legs(m, LINEN_DARK, LEATHER_DARK, thick=1.34)
    people.coat(m, DRESS, SIDE, DRESS_DARK, hem=.185, wide=.420, gap=0, folds=9, waist=.268)
    people.trunk(m, DRESS, DRESS_LIGHT, front=LINEN, wide=BROAD, deep=1.62)
    for side in (1, -1):
        # Sleeves turned up over arms that lift a pot for four hundred.
        people.arm(m, side, DRESS_LIGHT, LINEN, SKIN, wide=1.62, bell=.86, bare=SKIN, top=.92)
        s = '_L' if side > 0 else '_R'
        m.tube([(.284 * side, .018, 1.105), (.300 * side, .018, 1.070), (.318 * side, .008, 1.030)], [.112, .128, .112], 9, LINEN, {'upper_arm' + s: .6, 'forearm' + s: .4})
        m.tube([(.344 * side, -.050, .952), (.356 * side, -.070, .915)], [.080, .076], 8, SIDE, 'forearm' + s)  # a cloth round each wrist, for hot handles
    people.mantle(m, DRESS_DARK, reach=.400, drop=1.135, segs=20, points=.030)
    head(m)
    apron(m)
    pot(m)
    belt(m)
    ladle(m)
    return m


def head(m):
    people.face(m, skin=SKIN, wide=1.10, nose=1.20, mouth='#8E4438')
    for s in (-1, 1):
        m.tube([(.090 * s, -.130, 1.520), (.094 * s, -.147, 1.519)], [.036, .026], 7, FLUSH, 'head')
        m.box((.056 * s, -.152, 1.605), (.062, .020, .013), HAIR, 'head', turn=(0, 9 * s, 0))
    m.upright([(1.395, .108, .108, 0, -.026), (1.420, .126, .122, 0, -.032), (1.452, .116, .116, 0, -.026)], 10, SKIN, 'head')
    # Grey hair under a kerchief knotted over the brow, and a braid down over the shoulder.
    m.upright([(1.470, .142, .138, 0, .028), (1.560, .168, .166, 0, .016), (1.640, .168, .168, 0, .010)], 12, lambda band, a: HAIR if round(a * 4) % 2 else HAIR_LIGHT, 'head', arc=(FRONT + .95, FRONT + 2 * math.pi - .95))
    m.upright([(1.625, .160, .164, 0, .004), (1.632, .178, .184, 0, .004), (1.700, .176, .182, 0, .006), (1.770, .138, .146, 0, .016), (1.805, .070, .080, 0, .026), (1.812, .01, .01, 0, .028)], 14, lambda band, a: LINEN if band == 1 else SIDE, 'head')
    for s in (-1, 1):  # the knot's two ends stand up like a hare's
        m.loft([((.012 * s, -.178, 1.690), (0, .020, 0), (0, 0, .020)), ((.066 * s, -.190, 1.752), (0, .026, 0), (0, 0, .046)), ((.118 * s, -.184, 1.812), (0, .014, 0), (0, 0, .034))], 6, SIDE, 'head', caps=(True, True))
    m.box((0, -.186, 1.692), (.050, .042, .046), SIDE, 'head')
    path = [(.050, .160, 1.500), (.085, .185, 1.430), (.108, .188, 1.350), (.112, .170, 1.270), (.108, .160, 1.200), (.110, .164, 1.150)]
    m.tube(path, [.046, .050, .046, .042, .034, .010], 7, lambda band, a: HAIR if band % 2 else HAIR_LIGHT, 'braid', caps=(True, True))
    m.tube([(.108, .160, 1.205), (.109, .162, 1.180)], .044, 7, SIDE, 'braid')


def apron(m):
    hung = lambda p: {'hips': max(0, min(1, (p.z - .25) / .55)), 'skirt_F': max(0, min(1, (.80 - p.z) / .55))}
    m.loft([((0, -.264, .850), (.205, 0, 0), (0, .016, 0)), ((0, -.336, .62), (.232, 0, 0), (0, .016, 0)), ((0, -.396, .42), (.246, 0, 0), (0, .016, 0)), ((0, -.434, .275), (.236, 0, 0), (0, .016, 0))], 6, lambda band, a: LINEN, hung, caps=(True, True))
    m.loft([((0, -.434, .300), (.242, 0, 0), (0, .021, 0)), ((0, -.450, .235), (.234, 0, 0), (0, .021, 0))], 6, SIDE, 'skirt_F', caps=(True, True))
    m.loft([((0, -.240, .990), (.150, 0, 0), (0, .014, 0)), ((0, -.226, 1.120), (.142, 0, 0), (0, .014, 0)), ((0, -.196, 1.225), (.118, 0, 0), (0, .014, 0))], 6, LINEN, {'spine': .6, 'chest': .4}, caps=(True, True))
    for x, z, w in ((-.11, .56, .10), (.08, .46, .08), (-.02, .68, .07), (.13, .64, .05)):  # what four hundred dinners leave
        m.box((x, -.268 - .31 * (.850 - z) - .012, z), (w, .012, w * .7), (FAT, COPPER, LINEN_DARK)[int(z * 100) % 3], hung, turn=(-16, 0, 14))
    m.upright([(.812, .290, .280), (.820, .306, .294), (.872, .292, .280), (.880, .276, .264)], 16, SIDE, 'hips')
    for s in (-1, 1):
        m.loft([((.030 * s, .300, .835), (0, .028, 0), (0, 0, .030)), ((.120 * s, .335, .850), (0, .034, 0), (0, 0, .066)), ((.205 * s, .322, .840), (0, .018, 0), (0, 0, .048))], 6, SIDE, 'hips', caps=(True, True))
        m.loft([((.032 * s, .306, .820), (.036, 0, 0), (0, .012, 0)), ((.080 * s, .372, .60), (.062, 0, 0), (0, .012, 0)), ((.125 * s, .432, .38), (.082, 0, 0), (0, .012, 0))], 4, SIDE, {'hips': .4, 'skirt_B': .6}, caps=(True, True))
    m.box((0, .318, .838), (.066, .056, .066), SIDE, 'hips')


def pot(m):
    # Round, black, on its three feet, as wide as she is; open to the sky, and nothing in it.
    x, y = 0, .400
    paint = lambda band, a: SOOT if band > 7 else SIDE if band == 4 else POT_LIGHT if band in (6, 7) or (band == 3 and round(a * 3) % 3 == 0) else POT
    m.upright([(.925, .060, .050, x, y), (.940, .150, .130, x, y), (1.010, .240, .205, x, y), (1.110, .285, .240, x, y), (1.200, .286, .240, x, y), (1.262, .268, .226, x, y), (1.300, .238, .200, x, y), (1.322, .276, .234, x, y),
               (1.345, .272, .230, x, y), (1.340, .232, .194, x, y), (1.200, .246, .204, x, y), (1.040, .190, .160, x, y), (1.020, .02, .02, x, y)], 18, paint, 'pot', caps=(True, True))
    for k in range(3):
        a = FRONT + math.pi / 3 + 2 * math.pi / 3 * k
        dx, dy = math.cos(a), math.sin(a)
        m.tube([(x + .150 * dx, y + .128 * dy, .965), (x + .195 * dx, y + .166 * dy, .880), (x + .215 * dx, y + .184 * dy, .835)], [.034, .024, .030], 6, POT, 'pot', caps=(True, True))
    for s in (-1, 1):  # ears, and the hoop it hangs by, laid back
        m.ring((x + .285 * s, y, 1.240), .046, .014, POT_LIGHT, 'pot', axis=(0, 1, 0), segs=8)
    hoop = [(x + .292 * math.cos(math.pi * k / 10), y + .06 + .175 * math.sin(math.pi * k / 10), 1.262 + .055 * math.sin(math.pi * k / 10)) for k in range(11)]
    m.tube(hoop, .013, 5, PEWTER, 'pot')
    # A cloth over the rim: she wipes it out every evening.
    m.loft([((x + .060, y + .180, 1.335), (.105, 0, 0), (0, .014, 0)), ((x + .060, y + .246, 1.352), (.108, 0, 0), (0, .016, 0)), ((x + .062, y + .262, 1.250), (.112, 0, 0), (0, .014, 0)), ((x + .066, y + .268, 1.120), (.118, 0, 0), (0, .012, 0)), ((x + .070, y + .254, 1.030), (.112, 0, 0), (0, .012, 0))],
           6, lambda band, a: LINEN if band == 3 else SIDE, 'pot', caps=(True, True))
    for s in (-1, 1):  # it hangs from her shoulders
        m.tube([(.170 * s, .235, 1.18), (.172 * s, .165, 1.330), (.175 * s, .070, 1.398), (.180 * s, -.050, 1.388), (.186 * s, -.165, 1.325), (.192 * s, -.245, 1.205), (.196 * s, -.262, 1.080)], .024, 5, LEATHER_DARK, 'chest')


def belt(m):
    m.upright([(.895, .284, .268), (.902, .298, .282), (.944, .288, .272), (.952, .270, .254)], 16, LEATHER_DARK, 'hips')
    # Salt in a box with a lid, at her right; a horn of fat; a copper pan at her left that swings.
    m.box((-.235, -.200, .842), (.130, .100, .120), WOOD, 'hips', turn=(0, 0, -44))
    m.box((-.238, -.203, .912), (.142, .112, .022), '#83603F', 'hips', turn=(8, 0, -44))
    m.box((-.232, -.197, .902), (.112, .084, .022), SALT, 'hips', turn=(0, 0, -44))
    m.upright([(.760, .030, .030, -.075, -.300), (.768, .052, .048, -.075, -.300), (.860, .054, .050, -.075, -.300), (.880, .036, .034, -.075, -.300), (.896, .040, .038, -.075, -.300), (.892, .01, .01, -.075, -.300)], 8, lambda band, a: FAT if band > 3 else COPPER_DARK, 'hips', caps=(True, True))
    x, y, z = PAN
    m.tube([(x, y, z), (x + .012, y - .004, z - .15)], [.013, .018], 5, IRON, 'pan')
    disc = lambda t, k: ((x + .024 + .050 * t, y - .008 - .024 * t, z - .262), (.040 * k, .092 * k, 0), (0, 0, .108 * k))
    m.loft([disc(-.1, .82), disc(-.1, 1.0), disc(.75, 1.10), disc(.70, 1.0), disc(.05, .84), disc(.05, .02)], 11, lambda band, a: COPPER_DARK if band > 2 else COPPER, 'pan', caps=(True, True))


def ladle(m):
    # As long as a halberd; the bowl holds one helping, by her measure.
    m.tube([(X, Y, .34), (X, Y, .37), (X, Y, .80), (X, Y, 1.42)], [.024, .031, .026, .022], 7, lambda band, a: PEWTER if band < 1 else WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, 1.02), (X, Y, 1.12)], .036, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.36), (X, Y, 1.47), (X, Y - .012, 1.56), (X, Y - .050, 1.625)], [.030, .024, .021, .021], 6, IRON, 'tool')
    c = (X, Y - .150, 1.640)
    bowl = lambda dz, k: ((c[0], c[1] - .30 * dz, c[2] + dz), (.128 * k, 0, 0), (0, .122 * k, .037 * k))
    m.loft([bowl(-.105, .10), bowl(-.096, .48), bowl(-.060, .84), bowl(-.010, 1.0), bowl(.018, 1.06), bowl(.016, .93), bowl(-.040, .78)], 12, lambda band, a: COPPER if band < 3 else SIDE if band == 3 else COPPER_DARK, 'tool', caps=(True, False))
    # Embers in it: the fire goes with her.
    m.loft([bowl(-.030, .84), bowl(-.008, .46), bowl(.004, .06)], 10, LIGHT, 'tool')
    for k, (dx, dy, size) in enumerate(((0, .01, 1.5), (-.050, -.02, 1.05), (.046, .015, 1.15), (.010, -.055, .95))):
        people.flame(m, (c[0] + dx, c[1] + dy, c[2] - .010), 'tool', size)
    m.tube([(X - .016, Y + .030, 1.60), (X, Y + .052, 1.635), (X, Y + .026, 1.665)], .010, 5, IRON, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool=(0, 0, 0), left=None, pot=0, pan=0, **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.8, .30, -.8), **more), {'pot': (pot, 0, 0), 'pan': (0, pan, 0)})
STAND = {'thigh_L': (-4, -7, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 7, 0), 'shin_R': (4, 0, 0)}
HOLD = P(mix(STAND, {'chest': (3, 0, -4), 'head': (0, 0, 5)}), (-.50, -.24, .96), (-4, -5, 0), (.42, -.20, .92))
CARRY = P({'chest': (2, 0, 0)}, (-.50, -.22, 1.02), (26, -8, 0), pot=4)
SCOOP = P(mix(moves.BACK, {'spine': (-2, 0, 0), 'chest': (-5, 0, -26), 'head': (4, 0, 22)}), (-.54, .02, 1.26), (-52, -16, 0), (.34, -.42, 1.10), pot=-4, pan=-8)
SWING = P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (10, 0, 22), 'head': (-12, 0, -18)}), (-.20, -.66, 1.14), (70, 4, 0), (.48, .02, 1.02), pot=8, pan=14)
THROW = P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, -20), 'head': (-10, 0, 16)}), (-.54, -.10, 1.06), (-6, -14, 0), (.12, -.68, 1.14), pot=8, pan=10)
DIP = P(mix(STAND, {'chest': (8, 0, 20), 'head': (16, 0, -14)}), (-.50, -.26, 1.00), (0, -8, 0), (-.06, -.40, .92))
TASTE = P(mix(STAND, {'chest': (-2, 0, 6), 'head': (6, 0, -8)}), (-.20, -.38, 1.06), (6, 20, 0), (.30, -.30, .98))

ALL = [
    moves.idle(HOLD, sway={'pan': 4, 'pot': 1.2, 'braid': 2}, glance=7, seconds=3.0),
    moves.run(CARRY, seconds=.6667, lean=.7, reach=.95, bob=.055, sway={'pot': 4, 'pan': 12, 'braid': 8}),
    moves.act('attack', (0, HOLD), (.167, SCOOP), (.267, SWING), (.42, mix(SWING, {'tool': (8, 0, 0), 'pot': (-5, 0, 0)})), (.75, mix(HOLD, {'pan': (0, -8, 0), 'pot': (3, 0, 0)})), (1.0667, HOLD)),
    # Q: a ladleful of fire, thrown from the hip.
    moves.act('q', (0, HOLD), (.1, mix(SCOOP, {'at': (0, 0, -.04)})), (.2, SWING), (.3333, mix(SWING, {'tool': (16, 0, 0), 'chest': (4, 0, 8)})), (.8333, HOLD)),
    # W: fat, out of the horn at her belt.
    moves.act('w', (0, HOLD), (.0667, DIP), (.1667, THROW), (.3333, mix(THROW, {'chest': (4, 0, -6), 'pan': (0, -14, 0)})), (.8667, HOLD)),
    # E: a pinch of salt, and off it goes.
    moves.act('e', (0, DIP), (.0667, THROW), (.25, mix(THROW, {'chest': (0, 0, -8), 'hand_L': (0, 0, 24)})), (.8, HOLD)),
    # R: the ladle over her head, down on the ground, and every ring takes light.
    moves.act('r', (0, HOLD), (.2, P(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-12, 0, 0), 'head': (-8, 0, 0), 'at': (0, 0, .02)}), (-.24, -.24, 1.62), (-46, 0, 0), (.24, -.26, 1.60), pot=-8)),
              (.3667, P(mix(moves.CROUCH, {'spine': (16, 0, 0), 'chest': (16, 0, 0), 'head': (-20, 0, 0), 'at': (0, 0, .05)}), (-.10, -.66, .84), (76, 0, 0), (.16, -.62, .92), pot=16, pan=20)),
              (.6, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (14, 0, 0), 'head': (-24, 0, 0), 'at': (0, 0, .06)}), (-.10, -.64, .86), (72, 0, 0), (.16, -.60, .94), pot=6, pan=-10)), (1.3, HOLD)),
    moves.stunned(P({}, (-.46, -.26, .86), (24, 16, 0), (.42, -.20, .84), pot=6), sway={'pot': 8, 'pan': 12, 'braid': 8}),
    moves.claim((-.52, -.34, .84), r, tool=(4, -8, 0)),
    moves.recall(TASTE, sway={'pan': 6, 'braid': 3}),
    moves.death(HOLD, P({}, (-.48, -.36, .74), (30, 10, 0), (.40, -.24, .80), pot=10), P({}, (-.42, -.40, 1.10), (60, 0, 0), (.32, -.40, 1.0), pot=20)),
]

if __name__ == '__main__':
    rig, body = people.make('Ursel', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1667), ('attack', .167), ('attack', .267), ('q', .2), ('w', .0667), ('w', .1667), ('e', .0667), ('r', .2), ('r', .3667), ('recall', 0), ('claim', 0), ('death', 1.3)])
