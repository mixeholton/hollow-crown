"""Nell, the Poacher (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/nell.py -- <folder for pictures and the game's file> [--film]

It was a hanging matter to take a hare from the king's wood. Now there is no king, and she still goes only by night, still
looks behind her, and still leaves one hare in three hanging on the gate, in case somebody should come and ask.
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

COAT, COAT_LIGHT, COAT_DARK, FELT, FELT_LIGHT, HARE, HARE_LIGHT, HARE_DARK, WIRE, STEEL, STEEL_LIGHT, SKIN, HAIR, BREECH = '#5A5E3E', '#7A7E56', '#3A3D2A', '#4C4030', '#6A5A44', '#A8845C', '#DCC8A4', '#6E5238', '#C8B078', '#8E969A', '#C6CCCE', '#D8B498', '#4A2E22', '#6A5842'
X, Y = people.GRIP
LANTERN, HOOK = (.205, .020, .940), (-.120, .200, 1.000)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('ears', (0, .020, 1.760), (0, .040, 2.1), 'head'), ('lantern', LANTERN, (LANTERN[0], LANTERN[1], .70), 'hips'), ('hare', HOOK, (HOOK[0], HOOK[1], .50), 'spine')]


def model():
    m = hc.Model(seed=227)
    people.legs(m, BREECH, LEATHER_DARK, calf=LEATHER, thick=.92, heel=False)
    people.coat(m, COAT, SIDE, COAT_DARK, hem=.34, wide=.300, gap=.55, folds=7, waist=.160, torn=lambda a: .035 * math.sin(5 * a) + .02 * math.cos(11 * a))
    people.trunk(m, COAT, COAT_LIGHT, front=BREECH, wide=.94, deep=.96)
    for side in (1, -1):
        people.arm(m, side, COAT, COAT_LIGHT, SKIN, wide=.94, bell=.92, fingers=LEATHER, top=.66)
    people.mantle(m, COAT_DARK, reach=.340, drop=1.085, segs=18, points=.085)
    head(m)
    hat(m)
    wires(m)
    lantern(m)
    hare(m)
    billhook(m)
    return m


def head(m):
    people.face(m, skin=SKIN, wide=.92, nose=.9, mouth=None)
    m.upright([(1.45, .108, .104, 0, .040), (1.55, .142, .148, 0, .016), (1.66, .142, .150, 0, .006)], 12, HAIR, 'head', arc=(FRONT + .80, FRONT + 2 * math.pi - .80))
    for s in (-1, 1):  # hair that she cuts herself
        m.tube([(.120 * s, -.060, 1.600), (.138 * s, -.075, 1.500), (.122 * s, -.100, 1.420)], [.026, .032, .008], 5, HAIR, 'head')
    # A kerchief up to the eyes, knotted behind.
    m.upright([(1.350, .088, .090, 0, -.030), (1.400, .118, .120, 0, -.040), (1.470, .138, .152, 0, -.022), (1.540, .142, .160, 0, -.008), (1.535, .130, .140, 0, -.006)], 12, SIDE, 'head', shape=lambda i, a: (1, -.05 * max(0, 1 - from_front(a) / .7) if i == 0 else 0))
    for s in (-1, 1):
        m.tube([(.010 * s, .140, 1.500), (.050 * s, .190, 1.470), (.070 * s, .215, 1.390)], [.020, .028, .010], 5, SIDE, 'head')


def hat(m):
    # Slouched, the brim down over one eye; and through the crown of it two long ears, which are not hers.
    dip = lambda i, a: (1, -.055 * math.cos(2 * a) - .030 * math.cos(a) if i in (1, 2) else 0)
    m.upright([(1.660, .130, .140), (1.665, .270, .285, 0, .006), (1.683, .274, .289, 0, .006), (1.695, .180, .190, 0, .004), (1.697, .148, .156, 0, .004)], 18, lambda band, a: FELT if band == 0 else SIDE if band < 3 else FELT_LIGHT, 'head', shape=dip)
    m.upright([(1.688, .150, .158, 0, .004), (1.725, .146, .154, 0, .006), (1.730, .142, .150, 0, .006), (1.810, .122, .132, 0, .020), (1.855, .080, .092, 0, .034), (1.850, .01, .01, 0, .036)], 12, lambda band, a: HARE_DARK if band == 0 else FELT if band < 4 else FELT_LIGHT, 'head', caps=(False, True))
    for s in (-1, 1):
        tip = [(.055 * s, .030, 1.800), (.085 * s, .046, 1.920), (.110 * s, .070, 2.060), (.125 * s, .095, 2.180), (.130 * s, .110, 2.240)] if s < 0 else [(.055, .030, 1.800), (.090, .040, 1.920), (.125, .050, 2.030), (.215, .070, 2.060), (.300, .090, 1.990)]
        for grow, paint, off in ((1, HARE, 0), (.62, HARE_LIGHT, -.012)):  # one of them bent
            rings = []
            for i, (p, w) in enumerate(zip(tip, (.026, .046, .054, .040, .006))):
                along = (hc.Vector(tip[min(i + 1, 4)]) - hc.Vector(tip[max(i - 1, 0)])).normalized()
                across = along.cross(hc.Vector((0, 1, 0))).normalized()
                rings.append(((p[0], p[1] + off, p[2]), across * w * grow, hc.Vector((0, .016, 0))))
            m.loft(rings, 6, paint, 'ears', caps=(True, True))


def wires(m):
    # Loops ready to be set, on the front of her coat and in her left hand; the rest in a coil from shoulder to hip.
    for k, (x, y, z) in enumerate(((-.155, -.165, .800), (-.185, -.190, .650), (.150, -.170, .790))):
        m.ring((x, y - .012, z), .052, .0065, WIRE, {'hips': .4, 'skirt_F': .6}, axis=(x, -.25, .06), segs=9)
        m.tube([(x, y - .010, z + .050), (x * .95, y + .012, z + .090)], .0065, 4, WIRE, {'hips': .6, 'skirt_F': .4})
    for k in range(3):
        rings = []
        for i in range(15):
            a = 2 * math.pi * i / 14
            rings.append(((.015 + (.245 + .010 * k) * math.cos(a) * .86, -.012 + (.246 + .010 * k) * math.sin(a), 1.180 + .014 * k + .185 * math.cos(a)), (.011, 0, .011), (0, .011, 0)))
        m.loft(rings, 4, WIRE if k != 1 else HARE_DARK, lambda p: {'chest': max(0, min(1, (p.z - 1.0) / .2)), 'spine': 1 - max(0, min(1, (p.z - 1.0) / .2))})
    m.ring((.405, -.175, .690), .098, .0075, WIRE, 'hand_L', axis=(.35, 1, 0), segs=12)
    m.tube([(.405, -.175, .790), (.405, -.175, .765)], .014, 5, WIRE, 'hand_L', caps=(True, True))
    m.upright([(.925, .172, .148), (.930, .184, .160), (.968, .176, .152), (.972, .16, .135)], 12, LEATHER, 'hips')
    m.box((0, -.160, .950), (.052, .018, .048), WIRE, 'hips')
    for x in (-.075, .075):
        m.box((x, -.160, .905), (.056, .036, .070), LEATHER_DARK, 'hips', turn=(6, 0, 0))


def lantern(m):
    # Dark on every side but one, and that one she keeps to herself.
    x, y, z = LANTERN
    m.ring((x + .050, y, z - .055), .036, .006, IRON, 'lantern', axis=(0, 1, 0), segs=8)
    m.upright([(.850, .010, .010, x + .050, y), (.848, .034, .034, x + .050, y), (.815, .062, .062, x + .050, y), (.808, .054, .054, x + .050, y), (.680, .054, .054, x + .050, y), (.676, .064, .064, x + .050, y), (.660, .064, .064, x + .050, y), (.658, .01, .01, x + .050, y)], 8, lambda band, a: SIDE if band == 1 else IRON if band != 3 else LEATHER_DARK, 'lantern')
    m.box((x + .050, y - .050, .745), (.044, .014, .092), LIGHT, 'lantern')
    m.box((x + .086, y - .066, .745), (.012, .044, .100), IRON, 'lantern', turn=(0, 0, 30))


def hare(m):
    # One in three, hung by the heels.
    x, y, z = HOOK
    for s in (-1, 1):
        m.tube([(x + .012 * s, y + .015, z), (x + .034 * s, y + .030, z - .110), (x + .040 * s, y + .034, z - .180)], [.012, .016, .034], 5, HARE, 'hare')
        m.tube([(x + .034 * s, y + .062, z - .360), (x + .044 * s, y + .078, z - .440), (x + .036 * s, y + .072, z - .480)], [.016, .013, .010], 5, HARE_LIGHT, 'hare', caps=(True, True))
        m.tube([(x + .022 * s, y + .030, z - .500), (x + .044 * s, y + .034, z - .580), (x + .052 * s, y + .040, z - .650)], [.012, .020, .003], 5, HARE_DARK, 'hare')
    m.tube([(x, y + .034, z - .130), (x, y + .045, z - .220), (x, y + .050, z - .340), (x, y + .046, z - .420)], [.030, .066, .060, .034], 8, lambda band, a: HARE if math.sin(a) < .5 else HARE_LIGHT, 'hare', caps=(True, True))
    m.tube([(x, y + .046, z - .410), (x, y + .040, z - .455), (x, y + .020, z - .510), (x, y + .008, z - .540)], [.032, .046, .034, .010], 7, HARE, 'hare', caps=(True, True))
    m.tube([(x, y + .012, z - .005), (x, y + .018, z - .045)], .026, 6, SIDE, 'hare', caps=(True, True))


def billhook(m):
    # For hedges, it says on the handle.
    m.tube([(X, Y + .008, .690), (X, Y + .004, .705), (X, Y, .800), (X, Y, .960)], [.026, .032, .023, .024], 7, WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, .930), (X, Y, .985)], .031, 7, SIDE, 'tool')
    edge = [(Y + .030, .975), (Y + .050, 1.080), (Y + .056, 1.220), (Y + .036, 1.340), (Y - .020, 1.420), (Y - .100, 1.445), (Y - .172, 1.400), (Y - .205, 1.310), (Y - .150, 1.340), (Y - .100, 1.330), (Y - .070, 1.270), (Y - .066, 1.160), (Y - .060, 1.050), (Y - .030, .975)]
    people.slab(m, edge, X, .020, STEEL, 'tool')
    bright = [(Y - .205, 1.310), (Y - .150, 1.340), (Y - .100, 1.330), (Y - .070, 1.270), (Y - .066, 1.160), (Y - .060, 1.050), (Y - .036, 1.050), (Y - .040, 1.160), (Y - .042, 1.285), (Y - .080, 1.356), (Y - .145, 1.366)]
    people.slab(m, bright, X, .025, STEEL_LIGHT, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, ears=(0, 0, 0), lantern=0, hare=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), {'ears': ears, 'lantern': (lantern, 0, 0), 'hare': (hare, 0, 0)})
LOW = {'thigh_L': (-26, -6, 0), 'shin_L': (36, 0, 0), 'foot_L': (-10, 0, 0), 'thigh_R': (-6, 6, 0), 'shin_R': (34, 0, 0), 'foot_R': (-20, 0, 0), 'at': (0, 0, -.055), 'spine': (10, 0, 0), 'chest': (8, 0, 0), 'head': (-14, 0, 0), 'skirt_F': (-8, 0, 0)}
HOLD = P(mix(LOW, {'chest': (0, 0, -10), 'head': (0, 6, 12)}), (-.44, -.30, .98), (40, -10, 0), (.40, -.36, .96))
CARRY = P({'spine': (8, 0, 0), 'chest': (6, 0, 0), 'head': (-10, 0, 0)}, (-.46, -.20, .98), (74, -10, 0), (.40, -.30, 1.04), ears=(-26, 0, 0), hare=14)
CUT = lambda chest, right, tool, ears=0, low=0: P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (8, 0, chest), 'head': (-16, 0, -chest * .8), 'at': (0, 0, low)}), right, tool, (.46, -.06, 1.02), (ears, 0, 0), 10, 14)
SET = P(mix(moves.CROUCH, {'spine': (22, 0, 0), 'chest': (16, 0, -20), 'head': (-22, 0, 16), 'at': (0, -.04, -.03)}), (-.50, -.14, .90), (60, -20, 0), (.12, -.66, .44), (14, 0, 0), 10, 20)
HANG = lambda y, z, nod: P(mix(LOW, {'thigh_L': (14, 0, 0), 'shin_L': (-18, 0, 0), 'shin_R': (-14, 0, 0), 'at': (0, 0, .03), 'head': (nod, 0, 0)}), (-.46, -.18, .92), (120, 0, 0), (.16, y, z))

ALL = [
    moves.idle(HOLD, glance=30, seconds=2.6, sway={'lantern': 5, 'hare': 5}, veer={'ears': 16}),
    moves.run(CARRY, seconds=.5333, lean=1.25, reach=1.1, bob=.045, free_left=False, sway={'ears': 9, 'lantern': 14, 'hare': 12}),
    moves.act('attack', (0, HOLD), (.167, CUT(-34, (-.54, .02, 1.36), (-10, -30, 0), 10, .03)), (.267, CUT(18, (-.18, -.62, 1.10), (84, 0, 10), -18)), (.4, CUT(34, (.10, -.52, .92), (110, 0, 40), -8)), (.75, mix(HOLD, {'hare': (-6, 0, 0)})), (1.0667, HOLD)),
    # Q: hooked round the knee, and drawn to her.
    moves.act('q', (0, HOLD), (.0667, CUT(-44, (-.58, -.04, 1.04), (70, 0, -60), 10, -.03)), (.1667, CUT(30, (-.02, -.62, .86), (96, 0, 24), -20, -.07)), (.3, CUT(-14, (-.34, -.34, .90), (84, 0, -8), 12, -.04)), (.7, HOLD)),
    # W: down with the peg, the loop open, and gone from there.
    moves.act('w', (0, HOLD), (.1, mix(SET, {'at': (0, 0, .06)})), (.1667, SET), (.3667, mix(SET, {'head': (0, 0, 22), 'ears': (0, 0, 20), 'at': (0, 0, .01)})), (.7333, HOLD)),
    # E: through the hedge, both arms before her face.
    moves.act('e', (0, P(mix(moves.CROUCH, {'spine': (20, 0, 0), 'chest': (10, 0, 0), 'head': (-14, 0, 0), 'at': (0, 0, .06)}), (-.20, -.44, 1.24), (20, 40, 0), (.20, -.46, 1.28), (-20, 0, 0))),
              (.1, P({'spine': (24, 0, 0), 'chest': (14, 0, 0), 'head': (-26, 0, 0), 'thigh_L': (-60, 0, 0), 'shin_L': (40, 0, 0), 'thigh_R': (44, 0, 0), 'shin_R': (30, 0, 0), 'skirt_B': (40, 0, 0), 'cape': (30, 0, 0), 'at': (0, 0, .03)}, (-.16, -.56, 1.34), (30, 50, 0), (.16, -.58, 1.38), (-50, 0, 0), 30, 40)),
              (.2667, P(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (8, 0, -16), 'head': (-14, 0, 14)}), (-.52, -.24, 1.02), (60, -30, 0), (.46, -.30, 1.02), (16, 0, 0), -10, -14)), (.6667, HOLD)),
    # R: every loop she has, out of both sleeves.
    moves.act('r', (0, HOLD), (.1667, P(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (6, 0, 0), 'head': (-8, 0, 0)}), (.10, -.36, 1.06), (40, 60, 0), (-.10, -.40, 1.12), (16, 0, 0))),
              (.3, P(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (-6, 0, 0), 'head': (-4, 0, 0)}), (-.56, -.40, 1.36), (60, 0, -50), (.56, -.40, 1.36), (-26, 0, 0), 20, 24)),
              (.5, P(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (-2, 0, 0), 'head': (-6, 0, 0)}), (-.60, -.24, 1.20), (70, 0, -70), (.60, -.24, 1.20), (6, 0, 0), -10, -10)), (.7333, P(mix(LOW, {'chest': (4, 0, 0)}), (-.34, -.40, 1.0), (60, 20, 0), (.30, -.42, 1.02), (-6, 0, 0))), (1.2333, HOLD)),
    moves.stunned(P({}, (-.40, -.18, .84), (110, 0, 0), (.38, -.18, .88), (20, 0, 0)), sway={'ears': 16, 'lantern': 10, 'hare': 8}),
    moves.claim((-.46, -.36, .74), r, tool=(70, -10, 0)),
    # Home: she holds the loop up and listens.
    moves.recall(HANG(-.50, 1.30, 0), sway={'ears': 8, 'lantern': 5, 'hare': 5}),
    moves.death(HOLD, P({}, (-.42, -.26, .84), (110, 0, 0), (.36, -.20, .86), (30, 0, 0)), P({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0), (40, 0, 0), 30, 20)),
]

if __name__ == '__main__':
    rig, body = people.make('Nell', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .0667), ('q', .1667), ('w', .1667), ('e', 0), ('e', .1), ('r', .1667), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
