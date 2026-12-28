"""Beatrice, the Baker (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/beatrice.py -- <folder for pictures and the game's file> [--film]

The household went, and the oven was still hot. She could not bear to let it go out, so she carries it before her; and there is
bread every morning, for whoever is left to eat it.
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

DRESS, DRESS_LIGHT, DRESS_DARK, FLOUR, FLOUR_LIGHT, FLOUR_DARK, BRICK, BRICK_LIGHT, BRICK_DARK, CRUST, CRUST_LIGHT, CRUST_DARK, CRUMB, HANDS, ROSY, WICKER, BEECH = '#A07A5E', '#C09C80', '#6A4C3A', '#ECE4D0', '#FAF4E6', '#C8BCA2', '#A86248', '#C27E60', '#74402E', '#C88A48', '#E0AC68', '#94602E', '#F0DCB0', '#E0B49C', '#C87860', '#B08A54', '#C8A878'
X, Y = people.GRIP
HINGE = (.158, -.375, .945)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('door', HINGE, (HINGE[0], HINGE[1], HINGE[2] + .15), 'spine'), ('cap', (0, 0, 1.72), (0, .02, 1.98), 'head')]
WORN = {'hips': .4, 'spine': .6}


def model():
    m = hc.Model(seed=181)
    people.legs(m, FLOUR_DARK, LEATHER_DARK, thick=1.2)
    people.coat(m, DRESS, SIDE, DRESS_DARK, hem=.12, wide=.425, gap=0, folds=10, waist=.262)
    people.trunk(m, DRESS, DRESS_LIGHT, wide=1.58, deep=1.62)
    for side in (1, -1):
        people.arm(m, side, DRESS, FLOUR, HANDS, wide=1.44, bell=.80, bare=HANDS, top=.86)
        s = '_L' if side > 0 else '_R'
        m.tube([(.286 * side, .018, 1.095), (.300 * side, .016, 1.062), (.318 * side, .006, 1.022)], [.100, .114, .100], 9, FLOUR, {'upper_arm' + s: .6, 'forearm' + s: .4})
        m.tube([(.352 * side, -.062, .930), (.372 * side, -.096, .880)], [.068, .060], 8, FLOUR_LIGHT, 'forearm' + s)  # white to the elbow
    people.mantle(m, DRESS_DARK, reach=.395, drop=1.120, segs=20, points=.045)
    head(m)
    apron(m)
    oven(m)
    basket(m)
    peel(m)
    return m


def head(m):
    people.face(m, skin=HANDS, wide=1.12, nose=.95, mouth='#A04C44')
    for s in (-1, 1):
        m.tube([(.092 * s, -.132, 1.515), (.096 * s, -.146, 1.514)], [.032, .024], 7, ROSY, 'head')
    m.upright([(1.405, .100, .100, 0, -.030), (1.425, .118, .116, 0, -.034), (1.455, .112, .112, 0, -.028)], 10, HANDS, 'head')
    # Brown hair in a net; the cap has been a cloud for some time.
    m.upright([(1.47, .138, .136, 0, .030), (1.56, .168, .168, 0, .018), (1.65, .172, .172, 0, .010), (1.72, .150, .152, 0, .010)], 12, CRUST_DARK, 'head', arc=(FRONT + 1.0, FRONT + 2 * math.pi - 1.0))
    m.upright([(1.475, .052, .050, 0, .175), (1.530, .080, .070, 0, .185), (1.590, .052, .050, 0, .178)], 8, CRUST_DARK, 'head', caps=(True, True))
    m.upright([(1.645, .166, .168, 0, .002), (1.650, .182, .184, 0, .002), (1.715, .180, .182, 0, .002), (1.720, .166, .168, 0, .002)], 14, SIDE, 'head')
    puff = lambda i, a: (1 + (.055 * math.cos(7 * a) if 1 < i < 5 else 0), .014 * math.cos(7 * a + 1) if 1 < i < 6 else 0)
    m.upright([(1.705, .170, .172), (1.760, .172, .174), (1.800, .228, .230, 0, .004), (1.870, .268, .268, 0, .012), (1.940, .240, .240, 0, .022), (1.985, .150, .150, 0, .030), (1.995, .01, .01, 0, .034)], 14,
              lambda band, a: FLOUR_DARK if band == 1 else FLOUR if round(a * 14 / 6.2832) % 2 else FLOUR_LIGHT, 'cap', shape=puff)


def apron(m):
    hung = lambda p: {'hips': max(0, min(1, (p.z - .25) / .55)), 'skirt_F': max(0, min(1, (.80 - p.z) / .55))}
    m.loft([((0, -.262, .845), (.200, 0, 0), (0, .016, 0)), ((0, -.330, .62), (.225, 0, 0), (0, .016, 0)), ((0, -.392, .40), (.240, 0, 0), (0, .016, 0)), ((0, -.432, .235), (.232, 0, 0), (0, .016, 0))], 6, lambda band, a: FLOUR if band != 1 else FLOUR_LIGHT, hung, caps=(True, True))
    m.loft([((0, -.430, .262), (.238, 0, 0), (0, .021, 0)), ((0, -.446, .195), (.230, 0, 0), (0, .021, 0))], 6, SIDE, 'skirt_F', caps=(True, True))
    for x, z, w in ((-.10, .52, .09), (.09, .44, .07), (.02, .66, .06)):  # hands wiped on it
        m.box((x, -.268 - .30 * (.845 - z) - .012, z), (w, .012, w * .8), FLOUR_DARK, hung, turn=(-16, 0, 20))
    # Tied behind, with a bow that means it.
    m.upright([(.800, .285, .272), (.808, .300, .286), (.862, .286, .272), (.870, .270, .256)], 16, SIDE, 'hips')
    for s in (-1, 1):
        m.tube([(.020 * s, .300, .835), (.105 * s, .340, .885), (.165 * s, .335, .850), (.100 * s, .335, .795), (.020 * s, .300, .830)], [.022, .034, .038, .030, .020], 6, SIDE, 'hips')
        m.loft([((.030 * s, .305, .820), (.034, 0, 0), (0, .012, 0)), ((.075 * s, .365, .60), (.056, 0, 0), (0, .012, 0)), ((.115 * s, .425, .36), (.074, 0, 0), (0, .012, 0))], 4, SIDE, {'hips': .4, 'skirt_B': .6}, caps=(True, True))
    m.box((0, .312, .832), (.060, .060, .062), SIDE, 'hips')


def oven(m):
    # The arch of it: bricks round a mouth, on a sill, with the fire behind.
    y, z = -.292, .885
    ring = lambda r0, dy, n=13: [((r0 * math.cos(math.pi * k / n), y + dy, z + r0 * math.sin(math.pi * k / n))) for k in range(n + 1)]
    for k in range(9):
        a = math.pi * (k + .5) / 9
        m.box((.192 * math.cos(a), y, z + .192 * math.sin(a)), (.064, .150, .078), (BRICK, BRICK_LIGHT, BRICK_DARK)[k * 2 % 3], WORN, turn=(0, -math.degrees(a), 0))
    m.box((0, y + .030, z + .070), (.36, .09, .20), BRICK_DARK, WORN)
    m.box((0, y - .012, z - .030), (.480, .185, .055), BRICK_LIGHT, WORN)
    m.loft([((0, y - .022, z), (.165, 0, 0), (0, 0, .165)), ((0, y - .024, z), (.02, 0, 0), (0, 0, .02))], 14, LIGHT, WORN, arc=(0, math.pi))
    m.box((0, y - .024, z + .008), (.33, .008, .03), LIGHT, WORN)
    for k in range(4):  # what is in it now
        m.tube([(-.105 + .070 * k, y - .034, z + .012), (-.105 + .070 * k, y - .036, z + .048), (-.105 + .070 * k, y - .034, z + .062)], [.034, .032, .010], 7, (CRUST, CRUST_DARK)[k % 2], WORN)
    # The door hangs at her left, of iron, with slits.
    hx, hy, _ = HINGE
    plate = [((hx - .158 + .158 * math.cos(math.pi * k / 10)), z + .158 * math.sin(math.pi * k / 10)) for k in range(11)]
    near, far = ([m._vert((x, hy + s * .010, h), 'door') for x, h in plate] for s in (-1, 1))
    m._face(near, IRON)
    m._face(far[::-1], IRON)
    for k in range(11):
        n = (k + 1) % 11
        m._face([near[k], far[k], far[n], near[n]], PEWTER)
    for k in (-1, 0, 1):
        m.box((hx - .158 + .062 * k, hy - .012, z + .072), (.020, .012, .085 - .020 * abs(k)), LIGHT, 'door')
        m.box((hx - .158 + .062 * k, hy + .012, z + .072), (.020, .012, .085 - .020 * abs(k)), LIGHT, 'door')
    m.tube([(hx - .275, hy - .010, z + .035), (hx - .280, hy - .045, z + .045), (hx - .280, hy - .045, z + .085), (hx - .275, hy - .010, z + .095)], .010, 5, PEWTER, 'door')
    for h in (.030, .090):
        m.tube([(hx + .004, hy, z + h - .018), (hx + .004, hy, z + h + .018)], .018, 6, PEWTER, 'door')


def basket(m):
    y = .335
    m.upright([(.900, .150, .115, 0, y), (.910, .172, .134, 0, y), (1.000, .200, .152, 0, y), (1.150, .222, .166, 0, y), (1.165, .236, .178, 0, y), (1.195, .236, .178, 0, y), (1.200, .212, .156, 0, y), (1.150, .195, .142, 0, y), (1.145, .02, .02, 0, y)], 14,
              lambda band, a: CRUMB if band > 5 else SIDE if band in (2, ) else WICKER if (round(a * 14 / 6.2832) + band) % 2 else CRUST_DARK, 'chest', caps=(True, True))
    m.upright([(1.198, .222, .166, 0, y), (1.206, .246, .188, 0, y), (1.150, .252, .194, 0, y), (1.090, .246, .188, 0, y)], 16, SIDE, 'chest', shape=lambda i, a: (1, (-.045 if round(a * 16 / 6.2832) % 4 == 2 else .025) if i == 3 else 0))
    for k, (x, dy, long, lean) in enumerate(((-.110, .020, .36, -.09), (-.030, -.040, .44, -.02), (.055, .035, .40, .05), (.125, -.015, .32, .12))):
        p = lambda t: (x + lean * t, y + dy + .06 * t, 1.12 + long * t)
        m.tube([p(0), p(.25), p(.75), p(.94), p(1)], [.036, .042, .040, .026, .006], 7, lambda band, a, c=k: (CRUST, CRUST_LIGHT)[(band + c) % 2] if band < 3 else CRUST_DARK, 'chest')
    for x, dy in ((-.150, -.055), (.150, .075)):
        m.upright([(1.150, .070, .065, x * .75, y + dy), (1.200, .076, .070, x * .75, y + dy), (1.240, .050, .046, x * .75, y + dy), (1.252, .01, .01, x * .75, y + dy)], 8, lambda band, a: CRUMB if band == 2 else CRUST, 'chest')
    for s in (-1, 1):
        m.tube([(.150 * s, .245, 1.15), (.155 * s, .160, 1.320), (.160 * s, .070, 1.388), (.165 * s, -.050, 1.380), (.170 * s, -.160, 1.325), (.176 * s, -.250, 1.225), (.180 * s, -.292, 1.130)], .021, 5, LEATHER_DARK, 'chest')


def loaf(m, at, size, bone):
    """A round one, crossed; it lies on a board that faces -Y as it is modelled, with its top to +Y."""
    x, y, z = at
    disc = lambda dy, k: ((x, y + dy * size, z), (k * size, 0, 0), (0, 0, k * size))
    m.loft([disc(0, .092), disc(.035, .108), disc(.075, .088), disc(.098, .045), disc(.104, .006)], 11, lambda band, a: CRUST_DARK if band == 0 else CRUST if band == 1 else CRUST_LIGHT, bone, caps=(True, True))
    for turn in (45, -45):
        m.box((x, y + .092 * size, z), (.150 * size, .022 * size, .020 * size), CRUMB, bone, turn=(0, turn, 0))


def peel(m):
    m.tube([(X, Y, .36), (X, Y, .39), (X, Y, .80), (X, Y, 1.26)], [.022, .029, .023, .026], 7, WOOD, 'tool')
    m.tube([(X, Y, 1.02), (X, Y, 1.10)], .034, 7, SIDE, 'tool')
    board = [(1.215, .034), (1.265, .110), (1.310, .150), (1.480, .160), (1.600, .142), (1.625, .110)]
    m.loft([((X, Y, z), (w, 0, 0), (0, .014, 0)) for z, w in board], 6, BEECH, 'tool', caps=(True, True))
    for s in (-1, 1):
        m.box((X, Y + .013 * s, 1.300), (.270, .010, .026), SIDE, 'tool')
    loaf(m, (X, Y + .012, 1.455), 1.08, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, door=0, cap=0, **more: mix(r(body, right=right, tool=tool, left=left, elbow=(.8, .30, -.8), **more), {'door': (0, 0, door), 'cap': (cap, 0, 0)})
BROAD = {'thigh_L': (-4, -5, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 5, 0), 'shin_R': (4, 0, 0)}
HAFT = ('tool', (X, Y, .56))
HOLD = P(mix(BROAD, {'chest': (0, 0, 4), 'head': (2, 0, -4)}), (-.54, -.26, .98), (16, -10, 0), (.48, -.26, .92), 22)
CARRY = P({'spine': (4, 0, 0), 'chest': (2, 0, 0)}, (-.52, -.26, 1.00), (40, -14, 0), door=12)
UP = P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -28), 'head': (2, 0, 24)}), (-.50, -.06, 1.34), (-30, 0, 0), (.24, -.48, 1.18), 10, 8)
THROWN = P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (12, 0, 24), 'head': (-14, 0, -18)}), (-.18, -.66, 1.14), (80, 0, 0), (.50, .0, 1.08), 40, -14)
OPEN = lambda up, door, back=0, cap=0: P(mix(BROAD, {'spine': (-4 - back, 0, 0), 'chest': (-8 - back, 0, 0), 'head': (-6, 0, 0)}), (-.62, -.22, up), (4, -34, 0), (.62, -.22, up), door, cap)

ALL = [
    moves.idle(HOLD, glance=10, seconds=2.8, sway={'cap': 3}),
    moves.run(CARRY, seconds=.5667, lean=.6, reach=.8, bob=.045, sway={'cap': 8}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, THROWN), (.42, mix(THROWN, {'chest': (2, 0, 2), 'cap': (10, 0, 0)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: out of the oven and down on the cloth, mind your fingers.
    moves.act('q', (0, P(mix(BROAD, {'spine': (6, 0, 0), 'chest': (4, 0, -12), 'head': (12, 0, 8)}), (-.50, -.36, 1.02), (60, 0, 0), (.06, -.50, .98), 110)), (.1, P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (12, 0, 10), 'head': (-10, 0, -8)}), (-.24, -.60, 1.00), (108, 0, 0), HAFT, 120, -8)),
              (.3, P(mix(moves.STEP, {'spine': (20, 0, 0), 'chest': (14, 0, 10), 'head': (-14, 0, -8)}), (-.24, -.56, .92), (118, 0, 0), HAFT, 110)), (.8, HOLD)),
    # W: a shovelful from the back of it.
    moves.act('w', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (4, 0, 0), 'chest': (0, 0, -34), 'head': (4, 0, 28)}), (-.58, .02, 1.02), (96, 0, -30), (.04, -.46, 1.10), 125)), (.2, P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, 26), 'head': (-14, 0, -20)}), (-.16, -.66, 1.06), (74, 0, 0), (.52, -.04, 1.06), 130, -14)),
              (.34, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (6, 0, 34), 'head': (-12, 0, -28)}), (-.10, -.60, 1.30), (40, 0, 8), (.52, -.04, 1.06), 100, 6)), (.8333, HOLD)),
    # E: a handful of flour, and nobody sees anything.
    moves.act('e', (0, HOLD), (.0667, P(mix(moves.BACK, {'chest': (-4, 0, 28), 'head': (0, 0, -22)}), (-.56, -.22, 1.00), (16, -16, 0), (.52, .10, 1.30), 10)), (.1667, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -26), 'head': (-12, 0, 20)}), (-.60, -.06, 1.00), (16, -20, 0), (.14, -.66, 1.34), 40, -10)),
              (.32, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (6, 0, -32), 'head': (-12, 0, 26)}), (-.60, -.06, 1.00), (16, -20, 0), (-.02, -.62, 1.22), 30, 6)), (.7667, HOLD)),
    # R: the door wide open, and everybody to table.
    moves.act('r', (0, HOLD), (.1333, P(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (2, 0, 0), 'at': (0, 0, .06)}), (-.44, -.42, 1.00), (20, 0, 0), (.24, -.50, 1.00), 6, 8)), (.2667, OPEN(1.56, 150, 4, -10)), (.5, OPEN(1.62, 140, 5, 6)), (.8, OPEN(1.52, 146, 3)), (1.3333, HOLD)),
    moves.stunned(P({}, (-.54, -.20, .86), (30, 0, 0), (.48, -.16, .84), 60), sway={'cap': 10}),
    moves.claim((-.56, -.34, .70), r, tool=(10, -8, 0)),
    # Home: she looks whether it is done.
    moves.recall(P(mix(BROAD, {'spine': (6, 0, 0), 'chest': (6, 0, 0), 'head': (18, 0, 0)}), (-.54, -.30, 1.00), (14, -10, 0), (.40, -.46, .98), 105), sway={'cap': 3}),
    moves.death(HOLD, P({}, (-.52, -.26, .86), (110, 0, 0), (.46, -.22, .84), 40), P({}, (-.50, -.42, 1.10), (74, 0, 0), (.40, -.40, 1.0), 100)),
]

if __name__ == '__main__':
    rig, body = people.make('Beatrice', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('w', .1), ('w', .2), ('e', .1667), ('r', .1333), ('r', .2667), ('recall', 0), ('claim', 0), ('death', 1.3)])
