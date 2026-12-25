"""Mother Wren, the Abbess (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/wren.py -- <folder for pictures and the game's file> [--film]

Her habit is a bell and she is what it holds: arches cut in its rim and light inside. Candles stand on her shoulders, one for
each vow she keeps, and a cracked bell swings from her crook.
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
from people import IRON, LEATHER, LIGHT, PEWTER, SIDE, SKIN, WOOD
from reach import Reach

WAX, WAX_DARK, PLUM, PLUM_LIGHT, PLUM_DARK, BRONZE, BRONZE_DARK, CORD = '#F2EAD6', '#CFC2A4', '#6A4058', '#87566F', '#40263A', '#93764C', '#5E4A2E', '#D8C9A4'
X, Y = people.GRIP
HANG = (X, Y - .30, 2.03)  # what the bell hangs from
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('bell', HANG, (HANG[0], HANG[1], 1.75), 'tool'), ('beads', (.13, -.12, .93), (.14, -.18, .55), 'hips')]


def model():
    m = hc.Model(seed=31)
    people.legs(m, PLUM_DARK, PLUM_DARK, thick=.9, heel=False)
    habit(m)
    people.trunk(m, PLUM, PLUM_LIGHT, front=WAX_DARK, wide=1.12, deep=1.12)
    for side in (1, -1):
        people.arm(m, side, PLUM, WAX, SKIN, wide=1.08, bell=1.6)
    people.mantle(m, PLUM_DARK, reach=.39, drop=1.08, segs=24, points=.02)
    people.face(m, skin=SKIN, nose=1.0)
    veil(m)
    candles(m)
    people.belt(m, CORD, None)
    beads(m)
    crook(m)
    return m


ARCHES = 6


def habit(m):
    # A bell's own curve: waist, shoulder, lip; and its rim is an arcade.
    profile = [(1.0, .125, .105), (.90, .19, .165), (.70, .27, .25), (.45, .335, .32, 0, .01), (.24, .39, .38, 0, .015), (.10, .455, .45, 0, .015), (.045, .475, .47, 0, .015), (.05, .45, .445, 0, .015), (.24, .365, .355, 0, .015), (.60, .26, .24)]
    arch = lambda a: max(0, math.cos(ARCHES * (a - FRONT))) ** .5
    lift = lambda i, a: (1, .20 * arch(a) if i in (6, 7) else .15 * arch(a) if i == 5 else 0)

    def paint(band, a):
        if band >= 7:
            return PLUM_DARK
        if band in (5, 6):
            return BRONZE
        if from_front(a) < .30:
            return SIDE if band < 4 else WAX_DARK
        return PLUM_LIGHT if from_front(a) < .52 or (band == 3 and int((a + 10) * 6) % 2) else PLUM

    m.upright(profile, 48, paint, hc.skirt_weight, shape=lift, caps=(True, False))
    # What the bell holds.
    m.upright([(.12, .05, .05), (.16, .10, .10), (.30, .085, .085), (.52, .02, .02)], 8, LIGHT, 'hips', caps=(True, True))
    for z, r0 in ((.80, .245), (.565, .315)):
        m.upright([(z + .015, r0 - .012, r0 - .032), (z, r0 + .006, r0 - .014), (z - .015, r0 + .006, r0 - .014)], 24, BRONZE, hc.skirt_weight)


def veil(m):
    # A wimple round the face and a veil down the back, white as tallow.
    m.upright([(1.36, .125, .12, 0, -.005), (1.42, .145, .15, 0, -.01), (1.50, .158, .165, 0, -.004), (1.62, .164, .168, 0, .0), (1.70, .15, .155, 0, .004), (1.71, .12, .125, 0, .004)], 14, WAX_DARK, ['chest', 'head', 'head', 'head', 'head', 'head'], arc=(FRONT + .78, FRONT + 2 * math.pi - .78))
    m.upright([(1.645, .160, .172), (1.69, .158, .170), (1.71, .13, .14)], 8, WAX_DARK, 'head', arc=(FRONT - .82, FRONT + .82))
    down = lambda p: {'head': max(0, min(1, (p.z - 1.30) / .2)), 'chest': max(0, min(1, (1.50 - p.z) / .2))}
    m.upright([(1.80, .05, .06, 0, .01), (1.785, .115, .125, 0, .01), (1.72, .178, .185, 0, .008), (1.60, .195, .205, 0, .015), (1.47, .22, .225, 0, .03), (1.25, .33, .29, 0, .045), (.92, .37, .37, 0, .06), (.93, .355, .355, 0, .06), (1.45, .205, .21, 0, .03), (1.70, .165, .17, 0, .008)], 14,
              lambda band, a: WAX_DARK if band > 6 else SIDE if band in (4, 5) else WAX, down, shape=lambda i, a: (1 + (.03 * math.cos(16 * a) if 4 <= i <= 7 else 0), 0), arc=(FRONT + 1.02, FRONT + 2 * math.pi - 1.02))
    m.upright([(1.72, .180, .188, 0, .008), (1.785, .118, .128, 0, .01), (1.80, .05, .06, 0, .01), (1.801, .01, .01, 0, .01)], 6, WAX, 'head', arc=(FRONT - 1.04, FRONT + 1.04))
    m.upright([(1.79, .10, .11, 0, .01), (1.80, .05, .06, 0, .01), (1.803, .01, .01, 0, .01)], 12, WAX, 'head')
    m.box((0, -.176, 1.695), (.035, .02, .05), BRONZE, 'head')


def candles(m):
    # On the mantle, one for every vow; the tallest is the oldest. It has run.
    for i in range(8):
        a = FRONT + .62 + (2 * math.pi - 1.24) * i / 7
        c, s = math.cos(a), math.sin(a)
        at = (.262 * c, .205 * s, 1.275)
        long = (.10, .16, .21, .13, .18, .12, .19, .11)[i]
        hold = people.arms_too(hc.Vector(at))
        m.upright([(at[2] - .01, .05, .05, at[0], at[1]), (at[2] + .022, .046, .046, at[0], at[1]), (at[2] + .024, .026, .026, at[0], at[1])], 8, BRONZE, hold, caps=(True, True))
        people.candle(m, at, hold, long + .02, .026, wax=WAX)
        m.tube([(at[0] + .027 * c, at[1] + .027 * s, at[2] + long * .95), (at[0] + .030 * c, at[1] + .030 * s, at[2] + long * .5)], [.008, .012], 4, WAX_DARK, hold)


def beads(m):
    for i in range(9):
        t = i / 8
        p = (.13 + .02 * math.sin(3 * t), -.155 - .10 * t, .93 - .36 * t)
        m.upright([(p[2] - .015, .004, .004, p[0], p[1]), (p[2], .017, .017, p[0], p[1]), (p[2] + .015, .004, .004, p[0], p[1])], 5, WOOD if i % 3 else BRONZE, 'beads')
    m.ring((.15, -.262, .53), .036, .009, BRONZE, 'beads', axis=(0, 1, 0), segs=8)


def crook(m):
    m.tube([(X, Y, .03), (X, Y, .10)], [.014, .028], 7, BRONZE, 'tool')
    m.tube([(X, Y, .08), (X, Y, 1.0), (X, Y, 1.86)], [.023, .022, .022], 7, WOOD, 'tool')
    for z in (.68, .94, 1.80):
        m.tube([(X, Y, z - .025), (X, Y, z + .025)], .031, 7, BRONZE, 'tool')
    hook = [(X, Y + .155 * math.cos(t) - .155, 1.90 + .19 * math.sin(t)) for t in (0, .5, 1.05, 1.6, 2.1, 2.6)]
    m.tube([(X, Y, 1.84)] + hook + [(X, HANG[1], 2.03)], [.022, .022, .021, .020, .019, .018, .016, .014], 7, WOOD, 'tool')
    x, y, z = HANG
    m.ring((x, y, z - .015), .026, .007, IRON, 'bell', axis=(1, 0, 0), segs=8)
    m.upright([(z - .04, .02, .02, x, y), (z - .055, .06, .06, x, y), (z - .10, .082, .082, x, y), (z - .19, .098, .098, x, y), (z - .25, .135, .135, x, y), (z - .275, .15, .15, x, y), (z - .27, .13, .13, x, y), (z - .12, .07, .07, x, y)], 12,
              lambda band, a: BRONZE_DARK if band in (0, 4, 6) else BRONZE, 'bell', caps=(True, True))
    m.tube([(x, y, z - .12), (x, y, z - .26)], .007, 4, IRON, 'bell')
    m.upright([(z - .235, .012, .012, x, y), (z - .265, .04, .04, x, y), (z - .30, .036, .036, x, y), (z - .325, .008, .008, x, y)], 8, LIGHT, 'bell', caps=(True, True))
    m.tube([(x - .13, y - .045, z - .27), (x - .105, y - .035, z - .22), (x - .09, y - .05, z - .16)], [.010, .008, .003], 4, LIGHT, 'bell')  # the crack


r = Reach(EXTRA)
HOLD = r({'chest': (2, 0, 0), 'head': (6, 0, 0)}, right=(-.40, -.30, 1.08), tool=(0, 3, 0), left=(.10, -.34, 1.08), bell=(0, 0, 0))
CARRY = r({'spine': (4, 0, 0), 'chest': (4, 0, 0)}, right=(-.38, -.36, 1.10), tool=(8, 0, 0), left=(.12, -.32, 1.08))
TOLL = lambda body, right, tool, swing, left: r(body, right=right, tool=tool, left=left, bell=(swing, 0, 0))
BACKED = TOLL(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -14), 'head': (4, 0, 10)}), (-.36, -.16, 1.24), (-26, 0, 0), 24, (.20, -.36, 1.16))
STRUCK = TOLL(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (10, 0, 16), 'head': (-10, 0, -12)}), (-.18, -.52, 1.16), (44, 0, 0), -52, (.24, -.30, 1.06))
RAISE = {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-12, 0, 0), 'at': (0, 0, .02), 'skirt_L': (0, -8, 0), 'skirt_R': (0, 8, 0)}

ALL = [
    moves.idle(HOLD, sway={'bell': 7, 'beads': 4}, glance=4, seconds=3.2),
    moves.run(CARRY, sway={'bell': 13, 'beads': 9}, reach=.62, bob=.018, lean=.35, free_left=False),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, STRUCK), (.42, mix(STRUCK, {'bell': (64, 0, 0)})), (.72, mix(HOLD, {'bell': (-22, 0, 0)})), (1.0667, HOLD)),
    # Q: a finger pointed: be silent.
    moves.act('q', (0, TOLL(mix(moves.STEP, {'chest': (0, 0, 14)}), (-.42, -.26, 1.08), (0, 4, 0), 0, (.26, -.14, 1.36))),
              (.08, TOLL(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, -26), 'head': (-10, 0, 20)}), (-.44, -.10, 1.08), (0, 4, 0), 18, (.0, -.66, 1.36))),
              (.34, TOLL(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, -26), 'head': (-10, 0, 20)}), (-.44, -.10, 1.08), (0, 4, 0), -12, (.0, -.66, 1.36))), (.75, HOLD)),
    # W: the left hand from her heart to theirs.
    moves.act('w', (0, TOLL({'head': (16, 0, 0), 'chest': (4, 0, 0)}, (-.40, -.30, 1.08), (0, 3, 0), 0, (.02, -.24, 1.24))),
              (.12, TOLL({'head': (4, 0, 0), 'chest': (4, 0, -12)}, (-.41, -.26, 1.08), (0, 3, 0), 12, (.16, -.56, 1.26))),
              (.45, TOLL({'head': (12, 0, 0), 'chest': (6, 0, -12)}, (-.41, -.26, 1.08), (0, 3, 0), -10, (.16, -.55, 1.24))), (.95, HOLD)),
    # E: the crook held over somebody.
    moves.act('e', (0, TOLL({'spine': (-2, 0, 0)}, (-.34, -.30, 1.30), (6, 0, 0), 0, (.24, -.34, 1.10))),
              (.12, TOLL(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (2, 0, 10), 'head': (-10, 0, -8)}), (-.20, -.46, 1.50), (24, 0, 0), -26, (.32, -.36, 1.28))),
              (.42, TOLL(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (2, 0, 10), 'head': (-10, 0, -8)}), (-.20, -.46, 1.51), (24, 0, 0), 18, (.32, -.36, 1.30))), (.9, HOLD)),
    # R: everything lifted, and the bell goes round once.
    moves.act('r', (0, TOLL({'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (14, 0, 0)}, (-.34, -.34, 1.06), (0, 0, 0), 0, (.20, -.36, 1.04))),
              (.14, TOLL(RAISE, (-.40, -.20, 1.72), (-4, -8, 0), 50, (.42, -.20, 1.72))), (.4, TOLL(RAISE, (-.41, -.19, 1.74), (-4, -10, 0), -46, (.43, -.19, 1.74))),
              (.66, TOLL(RAISE, (-.41, -.19, 1.74), (-4, -10, 0), 34, (.43, -.19, 1.74))), (.9, TOLL(RAISE, (-.40, -.20, 1.70), (-4, -8, 0), -18, (.42, -.20, 1.68))), (1.35, HOLD)),
    moves.stunned(r({}, right=(-.40, -.28, .96), tool=(4, 8, 0), left=(.34, -.20, .86)), sway={'bell': 18, 'beads': 10}),
    moves.claim((-.42, -.28, .72), r, tool=(2, 6, 0)),
    moves.recall(r({'chest': (4, 0, 0), 'head': (16, 0, 0)}, right=(-.10, -.38, 1.18), tool=(2, 0, 0), left=('tool', (X, Y, .92))), sway={'bell': 10, 'beads': 5}),
    moves.death(HOLD, r({}, right=(-.42, -.30, .90), tool=(8, 8, 0), left=(.34, -.20, .84)), r({}, right=(-.40, -.42, 1.10), tool=(18, 0, 0), left=(.30, -.38, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Wren', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .08), ('w', .12), ('e', .12), ('r', .14), ('recall', 0), ('stunned', 0), ('claim', 0), ('death', 1.3)])
