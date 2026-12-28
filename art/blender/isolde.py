"""Isolde, the Weaver (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/isolde.py -- <folder for pictures and the game's file> [--film]

She wove the king's shroud while he was still well, and has not been able to stop. The roll she works on lies across her
shoulders and turns, and the cloth comes down her back out of it; the shuttle in her hand carries a thread that shines.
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
from people import IRON, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

GOWN, GOWN_LIGHT, GOWN_DARK, LINEN, LINEN_DARK, BONE, BONE_DARK, HAIR, PALE, MADDER, WOOD_LIGHT, WOOD_DARK = '#7E6480', '#A088A0', '#4C3C52', '#E0D2B0', '#B8A680', '#E6DDC6', '#B8AC90', '#3A2E38', '#E6CFC0', '#A85048', '#A67C52', '#4C3624'
X, Y = people.GRIP
ROLL = (0, .245, 1.315)
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('roll', ROLL, (.20, ROLL[1], ROLL[2]), 'chest')]


def model():
    m = hc.Model(seed=149)
    people.legs(m, GOWN_DARK, GOWN_DARK, thick=.9)
    gown(m)
    people.trunk(m, GOWN, GOWN_LIGHT, front=LINEN, wide=.86, deep=.90)
    for side in (1, -1):
        people.arm(m, side, GOWN, LINEN, PALE, wide=.86, bell=.95, top=.62)
        s = '_L' if side > 0 else '_R'
        m.tube([(.268 * side, .015, 1.125), (.292 * side, .018, 1.082)], [.062, .062], 9, SIDE, 'upper_arm' + s)
    people.mantle(m, GOWN_DARK, reach=.300, drop=1.150, segs=20, points=.045)
    head(m)
    roll(m)
    cloth(m)
    shuttle(m)
    return m


def gown(m):
    # Narrow to the knee, then wide; each hand of its height another cloth.
    line = [(1.03, .125, .110), (.93, .150, .130), (.84, .172, .155), (.70, .192, .180), (.56, .214, .208), (.43, .245, .245), (.31, .285, .290), (.20, .325, .335), (.11, .355, .365), (.05, .372, .382)]
    colours = [GOWN, GOWN, GOWN_LIGHT, GOWN, LINEN, GOWN_DARK, SIDE, LINEN, GOWN_DARK]
    m.upright([(z, a, b, 0, .012 * i / 4) for i, (z, a, b) in enumerate(line)], 18, lambda band, a: colours[band], hc.skirt_weight, shape=lambda i, a: (1 + .010 * i * math.cos(9 * a) * (i > 3), 0))
    m.upright([(.06, .368, .378, 0, .027), (.10, .20, .20, 0, .02)], 18, GOWN_DARK, hc.skirt_weight)
    m.upright([(.930, .150, .130), (.938, .166, .146), (.985, .150, .132), (.992, .13, .115)], 14, MADDER, 'hips')
    # A pair of shears and a hank of thread from the girdle.
    m.tube([(.115, -.135, .95), (.135, -.175, .80)], .008, 4, IRON, 'hips')
    for s in (-1, 1):
        m.ring((.135 + .022 * s, -.178, .785), .020, .006, IRON, 'hips', axis=(0, 1, 0), segs=7)
        m.box((.135 + .009 * s, -.186, .705), (.014, .010, .135), PEWTER, 'hips', turn=(0, -4 * s, 0), taper=.6)
    m.tube([(-.120, -.135, .96), (-.145, -.170, .86), (-.150, -.185, .72), (-.146, -.186, .64)], [.012, .030, .034, .010], 6, LINEN, 'hips')
    m.tube([(-.147, -.174, .835), (-.149, -.177, .805)], .036, 6, MADDER, 'hips')


def head(m):
    people.face(m, skin=PALE, wide=.92, nose=.85)
    # Hair wound up tight; the reed of her loom holds it.
    m.upright([(1.43, .128, .132, 0, .035), (1.52, .152, .160, 0, .022), (1.62, .160, .168, 0, .012), (1.71, .140, .150, 0, .015), (1.755, .080, .09, 0, .025), (1.765, .01, .01, 0, .03)], 12, HAIR, 'head', arc=(FRONT + .95, FRONT + 2 * math.pi - .95))
    m.upright([(1.655, .150, .162, 0, .008), (1.715, .137, .150, 0, .014), (1.758, .078, .090, 0, .025), (1.768, .01, .01, 0, .03)], 12, HAIR, 'head')
    m.upright([(1.585, .070, .060, 0, .175), (1.655, .098, .085, 0, .185), (1.735, .070, .062, 0, .172), (1.755, .02, .02, 0, .165)], 9, HAIR, 'head', caps=(True, True))
    m.tube([(-.150, .185, 1.690), (.150, .185, 1.640)], [.007, .011], 5, BONE, 'head')
    m.loft([((0, .010, 1.722), (.170, 0, 0), (0, .026, 0)), ((0, .010, 1.775), (.182, 0, 0), (0, .026, 0))], 6, BONE_DARK, 'head', caps=(True, True))
    for k in range(-4, 5):
        x = .040 * k
        m.tube([(x, .010, 1.775), (x * 1.12, .012, 1.935 - .0055 * k * k)], [.013, .008], 4, BONE, 'head')
    m.loft([((0, .012, 1.862 - .0), (.166, 0, 0), (0, .013, 0)), ((0, .012, 1.884), (.168, 0, 0), (0, .013, 0))], 6, SIDE, 'head', caps=(True, True))  # the last weft beaten up in it
    for s in (-1, 1):
        m.tube([(.140 * s, -.020, 1.50), (.145 * s, -.022, 1.455)], [.012, .016], 5, LIGHT, 'head')


def roll(m):
    x, y, z = ROLL
    disc = lambda dx, r0: ((x + dx, y, z), (0, r0, 0), (0, 0, r0))
    m.tube([(-.440, y, z), (.440, y, z)], .024, 6, WOOD, 'roll')
    m.loft([disc(-.305, .02), disc(-.300, .082), disc(-.225, .092), disc(-.215, .092), disc(.215, .092), disc(.225, .092), disc(.300, .082), disc(.305, .02)], 10,
           lambda band, a: LINEN if band in (0, 1, 5, 6) else LINEN_DARK if round(a * 10 / 6.2832) % 5 == 0 else SIDE, 'roll')
    for s in (-1, 1):  # a ratchet at either end, by which it is seen to turn
        m.loft([disc(.345 * s, .098), disc(.372 * s, .098)], 8, WOOD_LIGHT, 'roll', caps=(True, True))
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            m.box((.400 * s, y + .072 * math.cos(a), z + .072 * math.sin(a)), (.036, .034, .034), WOOD_DARK, 'roll')
    # What bears it: two arms of the loom, from a yoke.
    for s in (-1, 1):
        m.tube([(.150 * s, .115, 1.18), (.205 * s, .150, 1.27), (.325 * s, .195, 1.315), (.325 * s, y, z)], [.018, .019, .020, .022], 5, WOOD_DARK, 'chest')


def cloth(m):
    fall = [(1.300, .335, .222), (1.20, .352, .232), (1.05, .362, .245), (.90, .378, .262), (.75, .400, .280), (.62, .425, .298), (.50, .450, .315), (.38, .475, .332), (.28, .498, .346), (.18, .520, .360), (.10, .535, .372)]
    stripe = {2: LINEN, 5: LINEN, 7: MADDER, 8: LINEN}
    m.loft([((0, y, z), (w, 0, 0), (0, .011, 0)) for z, y, w in fall], 8, lambda band, a: stripe.get(band, SIDE), lambda p: {'chest': max(0, min(1, (p.z - .95) / .35)), 'cape': max(0, min(1, (1.30 - p.z) / .35))},
           shape=lambda i, a: (1, 0), caps=(True, True))
    for k in range(-6, 7):  # it is not finished: the warp hangs out below
        x = .056 * k
        m.tube([(x, .535, .11), (x * 1.04, .548, .035 + .018 * (k % 2))], [.009, .006], 4, LINEN, 'cape')


def shuttle(m):
    # A boat of boxwood shod with iron, longer than her arm; the bobbin lies in the middle of it.
    p = lambda z, a, b: ((X, Y, z), (a, 0, 0), (0, b, 0))
    m.loft([p(.33, .004, .004), p(.42, .022, .020), p(.56, .044, .036), p(.76, .058, .044)], 8, lambda band, a: IRON if band == 0 else WOOD_LIGHT, 'tool')
    m.loft([p(1.12, .058, .044), p(1.32, .044, .036), p(1.46, .022, .020), p(1.60, .003, .003)], 8, lambda band, a: PEWTER if band == 2 else WOOD_LIGHT, 'tool')
    for s in (-1, 1):
        m.loft([((X + .050 * s, Y, .74), (.013, 0, 0), (0, .036, 0)), ((X + .068 * s, Y, .94), (.013, 0, 0), (0, .036, 0)), ((X + .050 * s, Y, 1.14), (.013, 0, 0), (0, .036, 0))], 5, WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, .73), (X, Y, .845)], .024, 6, WOOD_DARK, 'tool')
    m.upright([(.845, .016, .016, X, Y), (.880, .040, .040, X, Y), (1.03, .040, .040, X, Y), (1.10, .014, .014, X, Y)], 8, LIGHT, 'tool', caps=(True, True))
    for z in (.60, 1.27):
        m.loft([p(z - .022, .050, .041), p(z + .022, .050, .041)], 8, SIDE, 'tool')
    m.tube([(X + .066, Y, .96), (X + .125, Y - .01, .90), (X + .105, Y - .01, .70), (X + .140, Y - .012, .52)], [.007, .006, .006, .003], 4, LIGHT, 'tool')


r = Reach(EXTRA)
P = lambda body, right, tool, left=None, roll=0, **more: mix(r(body, right=right, tool=tool, left=left, **more), {'roll': (roll, 0, 0)})
STAND = {'thigh_L': (-4, -3, 0), 'shin_L': (6, 0, 0), 'thigh_R': (0, 3, 0), 'shin_R': (4, 0, 0)}
HOLD = P(mix(STAND, {'chest': (-2, 0, 6), 'head': (2, 0, -6)}), (-.36, -.40, 1.08), (30, -34, 20), (.34, -.36, 1.14))
CARRY = P({'spine': (4, 0, 0)}, (-.42, -.18, .98), (72, -8, 0))
UP = P(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -34), 'head': (2, 0, 28)}), (-.46, .06, 1.48), (48, 0, -10), (.18, -.52, 1.26))
CAST = P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (10, 0, 30), 'head': (-12, 0, -24)}), (-.10, -.66, 1.28), (86, 0, 0), (.44, .02, 1.06), 50)
WIDE = lambda out, up, tilt, roll=0: P(mix(STAND, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-4, 0, 0), 'cape': (12, 0, 0)}), (-out, -.26, up), (0, tilt, 0), (out, -.26, up), roll)

ALL = [
    moves.idle(HOLD, glance=8, seconds=3.0, turns={'roll': (1, 0, 0)}),
    moves.run(CARRY, seconds=.6, lean=.6, reach=.9, bob=.03, turns={'roll': (1, 0, 0)}),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, CAST), (.42, mix(CAST, {'chest': (2, 0, 4), 'roll': (30, 0, 0)})), (.75, mix(HOLD, {'roll': (210, 0, 0)})), (1.0667, mix(HOLD, {'roll': (360, 0, 0)}))),
    # Q: through the warp from one side to the other.
    moves.act('q', (0, HOLD), (.1, P(mix(moves.BACK, {'spine': (2, 0, 0), 'chest': (0, 0, -54), 'head': (0, 0, 44)}), (-.54, .12, 1.18), (88, 0, -40), (.10, -.56, 1.20))),
              (.2, P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (8, 0, 38), 'head': (-12, 0, -32)}), (-.06, -.68, 1.16), (90, 0, 0), (.48, .10, 1.04), 60)), (.36, P(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (8, 0, 46), 'head': (-12, 0, -40)}), (.06, -.62, 1.16), (90, 0, 26), (.48, .10, 1.04), 200)), (.8, mix(HOLD, {'roll': (360, 0, 0)}))),
    # W: a noose of thread off the left hand.
    moves.act('w', (0, HOLD), (.0667, P(mix(moves.BACK, {'chest': (-4, 0, 26), 'head': (0, 0, -20)}), (-.42, -.26, 1.04), (40, -30, 0), (.42, .04, 1.52))),
              (.1667, P(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (6, 0, -26), 'head': (-10, 0, 20)}), (-.46, -.06, 1.00), (40, -40, 0), (.08, -.66, 1.28), 60)), (.3, P(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (4, 0, -30), 'head': (-8, 0, 24)}), (-.46, -.06, 1.00), (40, -40, 0), (.02, -.62, 1.18), 200)), (.75, mix(HOLD, {'roll': (360, 0, 0)}))),
    # E: both hands apart, and pulled in to her.
    moves.act('e', (0, WIDE(.50, 1.20, -20)), (.1, WIDE(.62, 1.30, -40)), (.2333, P(mix(STAND, {'spine': (10, 0, 0), 'chest': (10, 0, 0), 'head': (-6, 0, 0), 'cape': (-6, 0, 0)}), (-.12, -.44, 1.10), (0, -80, 0), (.12, -.46, 1.10), 140)), (.4, P(mix(STAND, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (-6, 0, 0)}), (-.12, -.42, 1.08), (0, -80, 0), (.12, -.44, 1.08), 200)), (.75, mix(HOLD, {'roll': (360, 0, 0)}))),
    # R: the batten comes down, all of it.
    moves.act('r', (0, HOLD), (.1667, P(mix(STAND, {'spine': (-6, 0, 0), 'chest': (-12, 0, 0), 'head': (-10, 0, 0), 'cape': (16, 0, 0), 'at': (0, 0, .05)}), (-.42, -.16, 1.80), (0, -84, 0), (.42, -.16, 1.80), -60)),
              (.3, P(mix(moves.STEP, {'spine': (18, 0, 0), 'chest': (14, 0, 0), 'head': (-20, 0, 0)}), (-.26, -.60, 1.00), (0, -86, 0), (.26, -.60, 1.00), 90)), (.6, P(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (12, 0, 0), 'head': (-20, 0, 0)}), (-.26, -.58, 1.02), (0, -86, 0), (.26, -.58, 1.02), 220)), (1.2667, mix(HOLD, {'roll': (360, 0, 0)}))),
    moves.stunned(P({}, (-.40, -.18, .84), (120, 0, 0), (.36, -.14, .84))),
    moves.claim((-.46, -.34, .74), r, tool=(20, -10, 0)),
    # Home: she winds the thread in, and does not look up.
    moves.recall(P({'spine': (4, 0, 0), 'chest': (4, 0, 0), 'head': (16, 0, 0)}, (-.16, -.44, 1.18), (0, -78, 0), (.18, -.42, 1.16))),
    moves.death(HOLD, P({}, (-.42, -.26, .84), (110, 0, 0), (.36, -.20, .84)), P({}, (-.42, -.42, 1.10), (74, 0, 0), (.34, -.40, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Isolde', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .1), ('q', .2), ('w', .1667), ('e', .1), ('e', .2333), ('r', .1667), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
