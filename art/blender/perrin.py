"""Perrin, the Glazier (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/perrin.py -- <folder for pictures and the game's file> [--film]

When the great window fell he gathered it up, and carries what was whole. Leaded panes stand on his back like folded wings
and open when he works; his staff is a lens with a small flame caught behind it.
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

SMOCK, SMOCK_LIGHT, SMOCK_DARK, LEAD, LEAD_LIGHT, PALE, ROSE, SAGE, LINEN, HAIR, HAIR_DARK = '#8FA59A', '#B2C4BA', '#5E7068', '#4E5254', '#7D8385', '#CFE2DA', '#C98A94', '#7FA08A', '#E0D8C4', '#B98F58', '#8A6840'
X, Y = people.GRIP
HINGE = (.045, .245)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('wing_L', (HINGE[0], HINGE[1], 1.10), (HINGE[0], HINGE[1], 1.40), 'chest'), ('wing_R', (-HINGE[0], HINGE[1], 1.10), (-HINGE[0], HINGE[1], 1.40), 'chest')]
SWEPT = 36  # degrees behind straight across, as they are modelled


def model():
    m = hc.Model(seed=79)
    people.legs(m, SMOCK_DARK, LEATHER_DARK, calf=LINEN, thick=.88)
    people.coat(m, SMOCK, SMOCK_LIGHT, SMOCK_DARK, hem=.44, wide=.275, gap=0, folds=10, waist=.160)
    people.trunk(m, SMOCK, SMOCK_LIGHT, wide=.96, deep=1.0)
    for side in (1, -1):
        people.arm(m, side, SMOCK_LIGHT, LEATHER, LEATHER, wide=.88, bell=.92, fingers=SKIN)
    apron(m)
    people.mantle(m, SMOCK_DARK, reach=.330, drop=1.13, segs=20, points=.05)
    people.face(m, skin='#E3BC9E', nose=.95, wide=.97)
    head(m)
    people.belt(m, LEATHER_DARK, LEAD_LIGHT)
    tools(m)
    frame(m)
    staff(m)
    return m


def apron(m):
    cloth = lambda p: {'chest': 1.0} if p.z > 1.15 else {'spine': 1.0} if p.z > .99 else {'hips': max(0, min(1, (p.z - .5) / .4)), 'skirt_F': max(0, min(1, (.95 - p.z) / .4))}
    m.loft([((0, -.140, 1.20), (.085, 0, 0), (0, .010, 0)), ((0, -.160, 1.05), (.110, 0, 0), (0, .010, 0)), ((0, -.170, .94), (.125, 0, 0), (0, .010, 0)), ((0, -.220, .74), (.150, 0, 0), (0, .010, 0)), ((0, -.282, .50), (.165, 0, 0), (0, .010, 0))], 4, LEATHER, cloth, caps=(True, True))
    # Slivers of colour in its pocket: too good to throw away.
    m.box((0, -.212, .80), (.17, .022, .09), LEATHER_DARK, 'hips', turn=(-14, 0, 0))
    for x, h, lean, colour in ((-.055, .075, -14, ROSE), (-.012, .100, 6, PALE), (.040, .070, 18, SIDE)):
        m.box((x, -.200, .85 + h / 2), (.034, .010, h), colour, 'hips', turn=(-14, lean, 0), taper=.35)


def head(m):
    m.upright([(1.68, .148, .152, 0, .002), (1.58, .168, .166, 0, .010), (1.50, .165, .155, 0, .020), (1.455, .13, .12, 0, .03), (1.62, .13, .13)], 13, lambda band, a: HAIR if band != 2 else HAIR_DARK, 'head', arc=(FRONT + 1.0, FRONT + 2 * math.pi - 1.0),
              shape=lambda i, a: (1 + (.05 if round(a * 13 / 6.28) % 2 else 0) * (i in (1, 2)), 0))
    # A soft cap in the band of his side; his spectacles pushed up on it.
    m.upright([(1.650, .156, .160), (1.700, .152, .156)], 14, SIDE, 'head')
    m.upright([(1.695, .152, .156), (1.735, .185, .185, -.010, .020), (1.785, .165, .165, -.022, .034), (1.815, .09, .09, -.030, .040), (1.822, .01, .01, -.030, .040)], 12, SMOCK_DARK, 'head')
    for s in (-1, 1):
        m.ring((.058 * s, -.172, 1.690), .044, .012, LEAD_LIGHT, 'head', axis=(.18 * s, -1, .22), segs=9)
        m.loft([((.058 * s, -.168, 1.690), (.040, 0, 0), (0, .010, .040)), ((.058 * s, -.182, 1.693), (.020, 0, 0), (0, .005, .020))], 8, PALE, 'head', caps=(True, True))
        m.box((.052 * s, -.150, 1.612), (.050, .022, .014), HAIR_DARK, 'head', turn=(0, -8 * s, 0))
    # A cloth for the dust, let down from his mouth.
    m.upright([(1.345, .100, .110, 0, -.005), (1.39, .125, .140, 0, -.014), (1.435, .115, .128, 0, -.016), (1.44, .09, .10, 0, -.01)], 11, LINEN, 'chest')
    m.loft([((0, -.150, 1.405), (.070, 0, 0), (0, .020, .012)), ((0, -.205, 1.32), (.055, 0, 0), (0, .018, .006)), ((0, -.225, 1.235), (.006, 0, 0), (0, .008, 0))], 5, LINEN, 'chest', caps=(True, True))


def tools(m):
    m.tube([(.150, -.115, .95), (.165, -.135, .80), (.175, -.140, .70)], [.012, .012, .010], 5, IRON, 'hips')
    m.tube([(.175, -.105, .95), (.180, -.125, .80), (.176, -.138, .70)], [.012, .012, .010], 5, IRON, 'hips')
    m.box((.176, -.139, .685), (.040, .024, .040), IRON, 'hips')
    for i in range(3):  # a coil of lead came
        m.ring((-.175, -.085, .84 - .004 * i), .062 - .012 * i, .009, LEAD_LIGHT, 'hips', axis=(-.8, -.6, 0), segs=11)


def frame(m):
    # What carries the wings: a board on his back, two posts, straps.
    m.box((0, .185, 1.17), (.20, .045, .34), WOOD, 'chest')
    for s in (-1, 1):
        x, y = HINGE[0] * s, HINGE[1]
        m.tube([(x, y, .66), (x, y, 1.93)], .016, 6, LEAD, 'wing_L' if s > 0 else 'wing_R')
        m.tube([(.12 * s, .19, 1.33), (.135 * s, .04, 1.405), (.135 * s, -.09, 1.365), (.125 * s, -.205, 1.24), (.11 * s, -.175, 1.10), (.15 * s, -.06, .98)], .018, 5, LEATHER, ['chest'] * 4 + ['spine', 'spine'])
        wing(m, s)
    for z in (1.04, 1.31):
        m.box((0, .235, z), (.15, .06, .034), IRON, 'chest')


def wing(m, s):
    bone = 'wing_L' if s > 0 else 'wing_R'
    a = math.radians(SWEPT)
    at = lambda out, z, off=0.0: ((HINGE[0] + out * math.cos(a) - off * math.sin(a)) * s, HINGE[1] + out * math.sin(a) + off * math.cos(a), z)
    # Three lights, each lower than the last; in each two panes and a lead between.
    lights = [(.02, .20, .68, 1.86, 1.92, 1.30, SIDE, PALE), (.20, .37, .74, 1.92, 1.74, 1.14, PALE, SIDE), (.37, .53, .86, 1.74, 1.50, 1.24, SIDE, ROSE)]
    for x0, x1, foot, top0, top1, cut, high, low in lights:
        f0, f1 = foot, foot + .06
        panes = (((x0, cut), (x1, cut + .05), (x1, top1), (x0, top0), high), ((x0, f0), (x1, f1), (x1, cut + .05), (x0, cut), low))
        for *corners, colour in panes:
            near, far = ([m._vert(at(o, z, off), bone) for o, z in corners] for off in (-.006, .006))
            for face in [near, far[::-1]] + [[near[k], far[k], far[(k + 1) % 4], near[(k + 1) % 4]] for k in range(4)]:  # as thick as glass is, so it has two sides
                m._face(face, colour)
        for p, q in (((x0, cut), (x1, cut + .05)), ((x0, top0), (x1, top1)), ((x0, f0), (x1, f1)), ((x1, f1), (x1, top1)), ((x0, f0), (x1, cut + .05)), ((x0, top0), ((x0 + x1) / 2, cut + .025)), ((x1, top1), ((x0 + x1) / 2, cut + .025))):
            m.tube([at(*p), at(*q)], .0105 if p[0] != p[1] and abs(p[0] - q[0]) < .01 else .008, 4, LEAD, bone)
    # A round one where the leads meet, and a drop of light at the tip.
    c = at(.20, 1.545)
    n = (-math.sin(a) * s, math.cos(a), 0)
    m.ring(c, .058, .010, LEAD_LIGHT, bone, axis=n, segs=10)
    flat = lambda off, r0: (at(.20, 1.545, off), (r0 * math.cos(a) * s, r0 * math.sin(a), 0), (0, 0, r0))
    m.loft([flat(-.012, .054), flat(.012, .054)], 10, SAGE, bone, caps=(True, True))
    m.loft([flat(-.018, .022), flat(.018, .022)], 6, LIGHT, bone, caps=(True, True))
    top = at(.53, 1.52)
    m.upright([(1.500, .006, .006, top[0], top[1]), (1.520, .018, .018, top[0], top[1]), (1.565, .002, .002, top[0], top[1])], 6, LEAD_LIGHT, bone, caps=(True, True))


def staff(m):
    m.tube([(X, Y, .02), (X, Y, .07)], [.010, .026], 6, IRON, 'tool')
    m.tube([(X, Y, .06), (X, Y, .90), (X, Y, 1.52)], [.022, .021, .019], 7, WOOD, 'tool')
    for z in (.72, .90, 1.46):
        m.tube([(X, Y, z - .018), (X, Y, z + .018)], .028, 7, LEAD_LIGHT, 'tool')
    # A ring in a fork, a lens in the ring, and behind the lens what it gathers.
    c = 1.705
    m.tube([(X, Y, 1.50), (X - .10, Y, 1.555), (X - .165, Y, 1.655), (X - .165, Y, 1.72)], [.016, .015, .013, .011], 5, LEAD, 'tool')
    m.tube([(X, Y, 1.50), (X + .10, Y, 1.555), (X + .165, Y, 1.655), (X + .165, Y, 1.72)], [.016, .015, .013, .011], 5, LEAD, 'tool')
    m.ring((X, Y, c), .140, .017, LEAD_LIGHT, 'tool', axis=(0, 1, 0), segs=16)
    disc = lambda dy, r0: ((X, Y + dy, c), (r0, 0, 0), (0, 0, r0))
    m.loft([disc(-.032, .012), disc(-.022, .080), disc(-.004, .130), disc(.004, .130), disc(.018, .080), disc(.024, .012)], 14, lambda band, a: '#E6F0EA' if band == 0 else PALE, 'tool', caps=(True, True))
    m.loft([disc(-.046, .006), disc(-.036, .046), disc(-.028, .052)], 9, LIGHT, 'tool', caps=(True, True))
    m.loft([disc(.020, .050), disc(.034, .042), disc(.046, .006)], 9, LIGHT, 'tool', caps=(True, True))
    for i in range(4):
        b = math.pi / 4 + i * math.pi / 2
        m.box((X + .140 * math.cos(b), Y, c + .140 * math.sin(b)), (.034, .044, .034), LEAD, 'tool', turn=(0, 45, 0))


r = Reach(EXTRA)
LIGHTLY = {'thigh_L': (-8, -3, 0), 'shin_L': (10, 0, 0), 'thigh_R': (2, 3, 0), 'shin_R': (4, 0, 0)}


def spread(body, by):
    """Both wings `by` degrees further open than they are carried; 36 is straight across."""
    return mix(body, {'wing_L': (0, 0, -by), 'wing_R': (0, 0, by)})


W = lambda body, right, tool, left, by=0.0: spread(r(body, right=right, tool=tool, left=left), by)
HOLD = W(mix(LIGHTLY, {'chest': (0, 0, 4), 'head': (-2, 0, -4)}), (-.42, -.26, 1.02), (4, -4, 0), (.36, -.20, .90))
CARRY = W({'spine': (6, 0, 0), 'chest': (6, 0, 0)}, (-.42, -.16, 1.02), (34, 0, 0), (.38, -.10, .90), -28)
BACKED = W(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-4, 0, -24), 'head': (0, 0, 20)}), (-.44, .04, 1.30), (-24, -6, 0), (.28, -.44, 1.24), -14)
SHONE = W(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 20), 'head': (-8, 0, -16)}), (-.20, -.58, 1.16), (52, 0, 0), (.44, -.02, 1.04), 22)
LEVEL = lambda body, by: W(body, (-.16, -.44, 1.24), (84, 0, 0), ('tool', (X, Y, 1.16)), by)
SET = lambda left, by, body=None: W(body or mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (8, 0, -24), 'head': (-10, 0, 18)}), (-.46, -.10, 1.04), (6, -8, 0), left, by)

ALL = [
    moves.idle(HOLD, glance=14, seconds=3.0),
    moves.run(CARRY, seconds=.5667, lean=.8, reach=.95, bob=.04),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, SHONE), (.42, mix(SHONE, {'chest': (0, 0, 3)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: the staff levelled in both hands, and the light let through.
    moves.act('q', (0, LEVEL(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (2, 0, 16), 'head': (-4, 0, -12)}), 10)), (.1, LEVEL(mix(moves.STEP, {'spine': (0, 0, 0), 'chest': (-2, 0, 14), 'head': (-2, 0, -10), 'at': (0, .04, 0)}), 36)),
              (.3, LEVEL(mix(moves.STEP, {'spine': (2, 0, 0), 'chest': (0, 0, 14), 'head': (-2, 0, -10), 'at': (0, .02, 0)}), 28)), (.7667, HOLD)),
    # W: one is taken from his back and stood where he wants it, just so.
    moves.act('w', (0, SET((.20, -.60, .90), 30)), (.12, SET((.14, -.64, .78), 14)), (.35, SET((.20, -.60, 1.12), 4)), (.5, SET((.10, -.62, 1.16), 0)), (.8667, HOLD)),
    # E: all of it opened at once towards the sun.
    moves.act('e', (0, W(mix(LIGHTLY, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-4, 0, 0)}), (-.54, -.18, 1.32), (6, -26, 0), (.56, -.18, 1.36), 26)), (.08, W(mix(LIGHTLY, {'spine': (-6, 0, 0), 'chest': (-12, 0, 0), 'head': (-6, 0, 0), 'at': (0, 0, .03)}), (-.58, -.14, 1.40), (0, -34, 0), (.60, -.14, 1.44), 64)),
              (.32, W(mix(LIGHTLY, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-4, 0, 0), 'at': (0, 0, .02)}), (-.57, -.14, 1.38), (2, -30, 0), (.59, -.14, 1.42), 56)), (.8, HOLD)),
    # R: the lens held up until it has enough, and brought down on them.
    moves.act('r', (0, HOLD), (.267, W(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-12, 0, 0), 'head': (-22, 0, 0), 'at': (0, 0, .03)}), (-.12, -.20, 1.62), (-10, 6, 0), (.12, -.22, 1.50), 60)),
              (.4, W(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (12, 0, 0), 'head': (-12, 0, 0), 'at': (0, -.05, -.03)}), (-.10, -.56, 1.26), (60, 6, 0), (.10, -.54, 1.18), 44)),
              (.75, W(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (10, 0, 0), 'head': (-10, 0, 0), 'at': (0, -.05, -.03)}), (-.10, -.55, 1.27), (57, 6, 0), (.10, -.53, 1.19), 58)), (1.4, HOLD)),
    moves.stunned(W({}, (-.42, -.22, .94), (16, -10, 0), (.36, -.16, .84), -30), sway={'wing_L': 2, 'wing_R': 2}),
    moves.claim((-.42, -.34, .72), r, tool=(4, 0, 0)),
    # Home: he looks through it at where he is going.
    moves.recall(W({'chest': (0, 0, 0), 'head': (2, 0, 0)}, (-.20, -.36, .98), (6, 16, 0), (.24, -.38, 1.24), 30)),
    moves.death(HOLD, W({}, (-.42, -.26, .86), (120, 0, 0), (.36, -.22, .84), -20), W({}, (-.40, -.42, 1.10), (70, 0, 0), (.30, -.40, 1.0), -44)),
]

if __name__ == '__main__':
    rig, body = people.make('Perrin', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('w', .12), ('e', .08), ('r', .267), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
