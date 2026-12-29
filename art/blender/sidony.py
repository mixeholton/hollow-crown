"""Sidony, the Court Painter (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/sidony.py -- <folder for pictures and the game's file> [--film]

She painted everybody at court and never herself, until they were gone and there was nobody else to sit for her. The frame on
her back is the one it hung in. It is empty, and half of her face is still bare canvas.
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
from people import LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

SMOCK, SMOCK_LIGHT, SMOCK_DARK, GOWN, GOWN_DARK, CANVAS, CANVAS_DARK, INK, HAIR, HAIR_LIGHT, GILT, GILT_LIGHT, GILT_DARK, SHOE = '#D8CBB2', '#EADFC8', '#A8997E', '#4A5648', '#343E34', '#E6DAC0', '#BFB294', '#3A3230', '#7E3E26', '#A85A34', '#8A6844', '#B08C5C', '#5C4430', '#38302C'
WET = ('#B0503A', '#3E6A5C', '#C08A3A', '#6A4A72', '#E8E0D0')
X, Y = people.GRIP
FRAME_LOW, FRAME_TOP, FRAME_HALF, BACK = .86, 2.02, .43, .285
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('frame', (0, BACK, 1.15), (0, BACK, 1.60), 'chest'), ('drape', (.34, BACK + .03, 1.95), (.40, BACK + .06, 1.20), 'frame'),
         ('palette', (.405, -.175, .84), (.405, -.42, .84), 'hand_L')]


def model():
    m = hc.Model(seed=211)
    people.legs(m, GOWN_DARK, SHOE, calf=CANVAS_DARK, thick=.92)
    gown(m)
    people.trunk(m, SMOCK, SMOCK_LIGHT, front=GOWN, wide=.90, deep=.92)
    for side in (1, -1):
        people.arm(m, side, SMOCK, SIDE, SKIN if side < 0 else CANVAS, wide=1.12, bell=1.0, bare=SKIN if side < 0 else CANVAS, top=.80)
        s = '_L' if side > 0 else '_R'
        m.tube([(.250 * side, .012, 1.180), (.275 * side, .015, 1.120), (.305 * side, .018, 1.050), (.318 * side, .016, 1.020)], [.066, .098, .100, .070], 10, SMOCK_LIGHT, 'upper_arm' + s)  # the smock's wide sleeve, pushed up
    collar(m)
    flecks(m)
    head(m)
    frame(m)
    brush(m)
    palette(m)
    return m


def gown(m):
    # The court dress she never changed, and over it the smock, tied with a sash.
    line = [(1.02, .135, .118), (.94, .160, .140), (.82, .205, .190), (.62, .262, .258), (.38, .318, .325), (.16, .356, .372)]
    m.upright([(z, a, b, 0, .012) for z, a, b in line], 18, lambda band, a: GOWN if band < 4 else GOWN_DARK, hc.skirt_weight, shape=lambda i, a: (1 + .010 * i * math.cos(9 * a), 0))
    m.upright([(.165, .358, .374, 0, .012), (.120, .366, .382, 0, .012), (.125, .330, .345, 0, .012), (.30, .20, .20, 0, .012)], 18, lambda band, a: SIDE if band == 0 else GOWN_DARK, hc.skirt_weight)
    m.upright([(1.00, .152, .134, 0, .006), (.90, .186, .166, 0, .008), (.76, .246, .232, 0, .010), (.60, .300, .296, 0, .012), (.50, .322, .322, 0, .012), (.505, .300, .300, 0, .012)], 18,
              lambda band, a: SMOCK_DARK if band == 4 else SIDE if from_front(a) < .50 and band > 0 else SMOCK_LIGHT if band == 1 else SMOCK, hc.skirt_weight, shape=lambda i, a: (1 + .012 * i * math.cos(7 * a + .6), .030 * math.cos(5 * a) if i > 3 else 0))
    m.upright([(.930, .166, .148), (.945, .184, .166), (1.005, .172, .154), (1.020, .142, .124)], 14, SIDE, 'hips')
    # The sash's ends, on her left hip, and in it the brushes she is not using.
    for k, x in ((0, .150), (1, .205)):
        m.loft([((x, -.110, .970), (.026, 0, 0), (0, .012, 0)), ((x + .035, -.185 - .02 * k, .760), (.044, 0, 0), (0, .012, 0)), ((x + .050, -.225 - .03 * k, .560 - .05 * k), (.056, 0, 0), (0, .010, 0))], 6, SIDE, {'skirt_F': .5, 'skirt_L': .3, 'hips': .2}, caps=(True, True))
    for k, (x, lean) in enumerate(((-.150, -.05), (-.115, -.02), (-.085, .02))):
        foot, top = (x, -.140, .900), (x + lean, -.185, 1.150 + .025 * k)
        m.tube([foot, top], .0085, 5, WOOD if k % 2 else GILT_DARK, 'hips')
        m.tube([top, (top[0] + lean * .12, top[1] - .004, top[2] + .020), (top[0] + lean * .35, top[1] - .012, top[2] + .062)], [.012, .017, .003], 6, WET[k], 'hips')


def collar(m):
    m.upright([(1.205, .205, .160, 0, .006), (1.225, .222, .176, 0, .004), (1.300, .150, .124, 0, -.002), (1.345, .096, .090, 0, -.006)], 16, lambda band, a: SIDE if band < 2 else SMOCK_LIGHT, 'chest', shape=lambda i, a: (1, .020 * math.cos(8 * a) if i < 2 else 0))
    m.box((0, -.150, 1.265), (.050, .030, .044), GILT_DARK, 'chest')
    m.box((0, -.166, 1.265), (.026, .012, .024), LIGHT, 'chest')


def flecks(m):
    # Twenty years of wiping her hands.
    for k, (a, z, r, size) in enumerate(((.35, .84, .222, .040), (-.55, .70, .278, .052), (.95, .74, .262, .034), (-1.25, .62, .306, .046), (.62, .56, .318, .050), (2.4, .70, .276, .044), (-2.3, .82, .230, .036), (3.0, .60, .308, .048))):
        way = FRONT + a
        m.box((math.cos(way) * r, .010 + math.sin(way) * r, z), (size, size * .5, size * .8), WET[k % 5], lambda p: hc.skirt_weight(p), turn=(0, 20 * (-1) ** k, math.degrees(way) + 90))


def head(m):
    people.face(m, skin=SKIN, eyes=LIGHT, wide=.98, nose=.92, mouth='#9C4A42')
    # Her left half was never painted: canvas laid on, and the lines she meant to go by.
    m.upright([(1.405, .062, .100, 0, -.036), (1.440, .102, .136, 0, -.022), (1.520, .124, .146, 0, -.012), (1.600, .128, .146, 0, -.008), (1.665, .118, .134, 0, -.004)], 12, lambda band, a: CANVAS, 'head', arc=(FRONT + .06, FRONT + 1.55))
    for z, rx, ry in ((1.470, .114, .142), (1.545, .130, .148), (1.620, .130, .146)):
        m.tube([(math.cos(FRONT + t) * rx, math.sin(FRONT + t) * ry - .014, z) for t in (.10, .50, .95, 1.40)], .0045, 4, INK, 'head')
    m.tube([(.060, -.146, 1.655), (.068, -.158, 1.545), (.052, -.150, 1.430)], .0045, 4, INK, 'head')
    m.box((.052, -.156, 1.578), (.040, .016, .030), LIGHT, 'head')
    for r in (.034,):  # an eye drawn, and only its light put in
        m.tube([(.052 + math.cos(t) * r, -.160, 1.578 + math.sin(t) * r * .8) for t in [k * math.pi / 4 for k in range(9)]], .0045, 4, INK, 'head')
    # Red hair in a loose knot, with a brush through it.
    m.upright([(1.480, .140, .124, 0, .040), (1.560, .156, .150, 0, .018), (1.650, .158, .160, 0, .008), (1.705, .140, .145, 0, .004)], 14, lambda band, a: HAIR_LIGHT if band == 1 else HAIR, 'head', arc=(FRONT + .86, FRONT + 2 * math.pi - .80))
    m.upright([(1.440, .02, .02, 0, .150), (1.470, .078, .070, 0, .160), (1.540, .092, .082, 0, .170), (1.605, .060, .056, 0, .160), (1.625, .01, .01, 0, .155)], 9, lambda band, a: HAIR if band % 2 else HAIR_LIGHT, 'head')
    m.tube([(-.170, .150, 1.480), (.150, .185, 1.600)], .008, 5, GILT_LIGHT, 'head')
    m.tube([(.150, .185, 1.600), (.170, .187, 1.608), (.215, .192, 1.624)], [.012, .018, .003], 6, WET[0], 'head')
    for s, long in ((-1, 1.330), (1, 1.390)):
        m.tube([(.128 * s, -.072, 1.620), (.150 * s, -.070, 1.500), (.134 * s, -.082, long)], [.024, .020, .006], 5, HAIR_LIGHT, 'head')
    # The cap: soft, wide, and pulled over to one side.
    m.upright([(1.655, .158, .162, 0, .002), (1.690, .166, .170, 0, .002), (1.700, .160, .164, 0, .002)], 14, GOWN_DARK, 'head')
    m.loft([((0, .002, 1.690), (.160, 0, .010), (0, .164, 0)), ((-.030, .010, 1.725), (.228, 0, .046), (0, .226, 0)), ((-.050, .016, 1.775), (.232, 0, .062), (0, .230, 0)), ((-.062, .018, 1.822), (.158, 0, .046), (0, .160, 0)), ((-.066, .018, 1.838), (.012, 0, .003), (0, .012, 0))], 14, SIDE, 'head',
           shape=lambda i, a: (1 + (.035 * math.cos(6 * a) if i in (1, 2) else 0), 0))
    m.tube([(-.066, .018, 1.832), (-.074, .018, 1.870)], [.011, .008], 5, GOWN_DARK, 'head')


def frame(m):
    # As wide as she can carry through a door. Nothing is in it.
    corners = [(-FRAME_HALF, FRAME_LOW), (FRAME_HALF, FRAME_LOW), (FRAME_HALF, FRAME_TOP), (-FRAME_HALF, FRAME_TOP)]
    for (x0, z0), (x1, z1) in zip(corners, corners[1:] + corners[:1]):
        across = z0 == z1
        middle, long = ((x0 + x1) / 2, (z0 + z1) / 2), abs(x1 - x0) + abs(z1 - z0)
        for thick, deep, off, paint in ((.088, .040, 0, GILT), (.046, .062, 0, GILT_LIGHT), (.018, .050, -.044, GILT_DARK)):
            inward = off * (1 if across and z0 > 1.4 or not across and x0 > 0 else -1)
            at = (middle[0] + (0 if across else inward), BACK, middle[1] + (inward if across else 0))
            m.box(at, (long + thick * .9 if across else thick, deep, thick if across else long + thick * .9), paint, 'frame')
    for x, z in corners:  # carved leaves on the corners, one of them broken off
        if (x, z) == corners[3]:
            continue
        m.box((x, BACK - .012, z), (.135, .066, .135), GILT_LIGHT, 'frame', turn=(0, 45, 0))
        m.box((x, BACK - .040, z), (.066, .030, .066), GILT_DARK, 'frame', turn=(0, 45, 0))
    m.box((0, BACK - .004, FRAME_TOP + .035), (.200, .060, .075), GILT_LIGHT, 'frame', taper=.45)
    # What is left of the canvas along its edge: threads and a torn strip.
    for k in range(9):
        x = -.36 + .09 * k
        m.tube([(x, BACK, FRAME_LOW + .030), (x + .012 * (-1) ** k, BACK - .006, FRAME_LOW + .075 + .040 * ((k * 5) % 4) / 3)], [.022, .004], 4, CANVAS if k % 2 else CANVAS_DARK, 'frame')
    # The straps she carries it by.
    for s in (-1, 1):
        m.tube([(.150 * s, BACK - .02, 1.255), (.150 * s, .080, 1.268), (.150 * s, -.080, 1.225), (.160 * s, -.130, 1.120), (.165 * s, -.060, 1.000), (.160 * s, .120, .960), (.160 * s, BACK - .02, .930)], .016, 5, GILT_DARK, 'chest')
    # The cloth that hung before it, thrown over its corner.
    m.loft([((.300, BACK - .050, 1.60), (.110, 0, 0), (0, .012, 0)), ((.300, BACK - .060, 1.86), (.125, 0, 0), (0, .014, 0)), ((.290, BACK - .040, 2.065), (.150, 0, .010), (0, .020, 0)), ((.290, BACK + .030, 2.090), (.165, 0, .010), (0, .022, 0)), ((.280, BACK + .075, 2.02), (.175, 0, 0), (0, .018, 0))], 8, SIDE, 'frame', caps=(True, True))
    m.loft([((.280, BACK + .075, 2.02), (.175, 0, 0), (0, .018, 0)), ((.255, BACK + .100, 1.70), (.215, 0, 0), (0, .018, 0)), ((.215, BACK + .125, 1.30), (.262, 0, 0), (0, .018, 0)), ((.175, BACK + .150, .90), (.300, 0, 0), (0, .018, 0)), ((.160, BACK + .160, .62), (.312, 0, 0), (0, .016, 0))], 12, SIDE,
           lambda p: {'frame': max(0, (p.z - 1.3) / .75), 'drape': 1 - max(0, (p.z - 1.3) / .75)}, shape=lambda i, a: (1, .035 * math.cos(3 * a) if i == 4 else 0), caps=(True, True))
    for k in range(4):  # its folds
        x = .02 + .125 * k
        m.tube([(.170 + .075 * k, BACK + .100, 1.98), (x + .02, BACK + .150, 1.30), (x - .04, BACK + .182, .66)], [.012, .020, .024], 5, SIDE, lambda p: {'frame': max(0, (p.z - 1.3) / .75), 'drape': 1 - max(0, (p.z - 1.3) / .75)})


def brush(m):
    # For large canvases: as long as she is to the shoulder, and never quite clean.
    m.tube([(X, Y, .30), (X, Y, .34), (X, Y, .80), (X, Y, 1.36), (X, Y, 1.50)], [.010, .017, .021, .019, .024], 7, WOOD, 'tool')
    for z in (.62, 1.02):
        m.tube([(X, Y, z), (X, Y, z + .05)], .026, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.490), (X, Y, 1.510), (X, Y, 1.590), (X, Y, 1.610)], [.030, .038, .044, .042], 9, PEWTER, 'tool')
    m.tube([(X, Y, 1.600), (X, Y, 1.660), (X, Y, 1.740)], [.046, .068, .060], 9, CANVAS_DARK, 'tool')
    m.tube([(X, Y, 1.720), (X, Y, 1.790), (X - .010, Y - .016, 1.870), (X - .022, Y - .040, 1.935)], [.066, .060, .034, .004], 9, WET[0], 'tool')
    m.tube([(X + .040, Y - .030, 1.720), (X + .046, Y - .034, 1.660)], [.016, .004], 5, WET[0], 'tool')


def palette(m):
    # Flat on her left hand, its thumb through it.
    cx, cy, z = .425, -.300, .870
    outline = lambda i, a: (1 - .22 * math.exp(-((a - 2.5) / .45) ** 2), 0)
    m.upright([(z, .165, .205, cx, cy), (z + .020, .170, .210, cx, cy)], 16, WOOD, 'palette', shape=outline, caps=(True, True))
    for k, a in enumerate((.1, .8, 1.5, 4.3, 5.2)):
        m.upright([(z + .018, .036, .034, cx + math.cos(a) * .108, cy + math.sin(a) * .140), (z + .040, .024, .022, cx + math.cos(a) * .108, cy + math.sin(a) * .140), (z + .046, .004, .004, cx + math.cos(a) * .108, cy + math.sin(a) * .140)], 7, WET[k], 'palette')
    m.upright([(z + .018, .030, .030, cx, cy - .02), (z + .060, .034, .034, cx, cy - .02), (z + .056, .026, .026, cx, cy - .02)], 8, PEWTER, 'palette')


r = Reach(EXTRA)
P = lambda body, right, tool=(0, 0, 0), left=None, palette=(0, 0, 0), frame=(0, 0, 0), **more: r(body, right=right, tool=tool, left=left, palette=palette, frame=frame, **more)
REST = {'thigh_L': (-6, -4, 0), 'thigh_R': (4, 2, 0), 'foot_L': (6, 0, 0), 'foot_R': (-4, 0, 0)}
HOLD = P(mix(REST, {'chest': (-2, 0, 4), 'head': (2, -6, -4)}), (-.40, -.30, 1.04), (8, 0, 0), (.34, -.36, 1.04), (0, -6, 0))
CARRY = P({'chest': (4, 0, 0)}, (-.42, -.20, .98), (52, 0, 0), (.36, -.34, 1.02))
BACKSWING = P(mix(moves.BACK, {'spine': (-4, 0, -8), 'chest': (-6, 0, -28), 'head': (6, 0, 26)}), (-.52, .02, 1.34), (-34, 0, -18), (.30, -.44, 1.10), (0, -10, 0))
THROWN = P(mix(moves.STEP, {'spine': (8, 0, 8), 'chest': (8, 0, 28), 'head': (-10, 0, -26)}), (-.02, -.66, 1.22), (84, 0, 22), (.46, -.06, 1.06), (0, 16, 0), (-6, 0, 0))
DAB = lambda x, z, tilt: P(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (4, 0, 10), 'head': (-4, 0, -6)}), (x, -.58, z), (tilt, 0, 0), (.32, -.38, 1.08))

ALL = [
    moves.idle(HOLD, sway=(('drape', 4),), glance=12, seconds=2.8),
    moves.run(CARRY, sway=(('drape', 16), ('frame', 2)), seconds=.5667, lean=.8, reach=.95, free_left=False),
    moves.act('attack', (0, HOLD), (.167, BACKSWING), (.267, THROWN), (.42, mix(THROWN, {'drape': (18, 0, 0)})), (1.0667, HOLD)),
    # Q: a figure drawn in the air in one line, and it steps out.
    moves.act('q', (0, DAB(-.30, 1.46, 38)), (.1333, DAB(.06, 1.52, 44)), (.2667, DAB(.10, 1.06, 60)), (.4, DAB(-.28, .98, 58)), (.8, HOLD)),
    # W: loaded from the palette, and flung.
    moves.act('w', (0, HOLD), (.0667, P(mix(moves.BACK, {'spine': (4, 0, 14), 'chest': (6, 0, 24), 'head': (0, 0, -14)}), (.02, -.44, 1.24), (62, 0, 60), (.34, -.40, 1.02))), (.2, mix(THROWN, {'chest': (4, 0, -44), 'head': (0, 0, 30)})), (.4, mix(THROWN, {'chest': (4, 0, -52), 'head': (0, 0, 34), 'drape': (22, 0, 0)})), (.8, HOLD)),
    # E: for a moment the palette is before her face, and who looks past it again is the other one. Only her own side sees it.
    moves.act('e', (0, HOLD), (.1333, P(mix(REST, {'chest': (2, 0, -6), 'head': (8, 10, 8)}), (-.40, -.28, 1.04), (8, 0, 0), (.05, -.34, 1.42), (-70, 0, 0))), (.4, P(mix(REST, {'chest': (2, 0, -6), 'head': (8, -8, -8)}), (-.40, -.28, 1.04), (8, 0, 0), (.05, -.34, 1.42), (-70, 0, 0))), (.6667, HOLD)),
    # R: round her in one stroke.
    moves.act('r', (0, HOLD), (.1333, P(mix(moves.CROUCH, {'spine': (8, 0, -20), 'chest': (6, 0, -34), 'head': (0, 0, 36)}), (-.56, .04, 1.00), (64, 0, -50), (.36, -.34, 1.04))), (.3, P(mix(moves.STEP, {'spine': (4, 0, 22), 'chest': (0, 0, 44), 'head': (-4, 0, -36)}), (.08, -.60, 1.30), (88, 0, 64), (.52, .10, 1.24), (0, 30, 0))),
              (.6, P({'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-8, 0, 0), 'drape': (26, 0, 0)}, (-.44, -.24, 1.66), (-10, 0, 0), (.44, -.24, 1.46), (0, -20, 0))), (1.3333, HOLD)),
    moves.stunned(P({}, (-.40, -.24, .94), (30, 14, 0), (.36, -.22, .90), (20, 0, 0)), sway=(('drape', 6),)),
    moves.claim((-.46, -.34, .86), r, tool=(20, 0, 0)),
    moves.recall(P({}, (-.38, -.34, 1.52), (-6, 0, 0), (.36, -.38, 1.22), (0, -8, 0)), sway=(('drape', 8),)),
    moves.death(HOLD, P({}, (-.42, -.30, .90), (40, 10, 0), (.34, -.30, .86), (30, 0, 0)), P({}, (-.40, -.44, 1.06), (80, 0, 0), (.34, -.40, 1.0), (60, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Sidony', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1417), ('attack', .167), ('attack', .267), ('q', .1333), ('w', .2), ('e', .1333), ('r', .1333), ('r', .3), ('r', .6), ('recall', 0), ('claim', 0), ('death', 1.3)])
