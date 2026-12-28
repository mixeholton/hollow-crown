"""Lambert, the Clockmaker (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/lambert.py -- <folder for pictures and the game's file> [--film]

Every clock in the palace stopped when the king did, but for the one he carries: a little house with a dial for a front and
a light at its window. He took its pendulum out to have something in his hand, and it goes all the same.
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

COAT, COAT_LIGHT, COAT_DARK, BRASS, BRASS_LIGHT, BRASS_DARK, DIAL, INK, WHITE, LINEN, CASE, CASE_LIGHT, CASE_DARK = '#4F5A4C', '#6F7C68', '#333B32', '#A8854A', '#C2A468', '#6E5630', '#E9E0C6', '#2E2A30', '#D6D0C2', '#DCD2BC', '#7A4A30', '#9A6440', '#4C2C1E'
X, Y = people.GRIP
C = (0, .355, 1.19)  # the dial's middle, at its face
FACE = C[1] + .085
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('clock', (0, .22, 1.10), (0, .22, 1.40), 'chest'), ('dial_long', (0, FACE, C[2]), (0, FACE, C[2] + .2), 'clock'), ('dial_short', (0, FACE, C[2]), (0, FACE, C[2] + .12), 'clock'),
         ('weights', (0, .355, .84), (0, .355, .55), 'clock')]


def model():
    m = hc.Model(seed=97)
    people.legs(m, COAT_DARK, LEATHER_DARK, calf=LINEN, thick=.88)
    people.coat(m, COAT, COAT_LIGHT, COAT_DARK, hem=.36, wide=.265, gap=.52, folds=7, waist=.158, torn=lambda a: .16 * max(0, -math.sin(a)) ** 2)
    people.trunk(m, COAT, COAT_LIGHT, front=BRASS_DARK, wide=.96, deep=1.0)
    for i in range(4):
        m.box((0, -.128 - .004 * (i == 1), 1.00 + .062 * i), (.018, .014, .018), BRASS_LIGHT, 'spine' if i < 2 else 'chest')
    for side in (1, -1):
        people.arm(m, side, COAT, LINEN, SKIN, wide=.92, bell=.92)
    people.mantle(m, COAT_DARK, reach=.325, drop=1.135, segs=20, points=.03)
    people.face(m, skin='#E4C4AA', nose=1.35, wide=.98)
    head(m)
    people.belt(m, LEATHER_DARK, BRASS)
    fob(m)
    clock(m)
    pendulum(m)
    key(m)
    return m


def head(m):
    # None on top; what is left stands out over the ears.
    m.upright([(1.690, .118, .124), (1.730, .085, .09, 0, .005), (1.748, .01, .01, 0, .005)], 11, '#E4C4AA', 'head')
    for s in (-1, 1):
        for z, out, up, w in ((1.63, .115, .055, .040), (1.575, .125, .020, .046), (1.52, .095, -.020, .040)):
            m.tube([(.115 * s, .045, z), ((.135 + out * .5) * s, .060, z + up * .6), ((.135 + out) * s, .075, z + up)], [w, w * .95, .006], 6, WHITE, 'head')
        m.box((.054 * s, -.158, 1.632), (.068, .030, .022), WHITE, 'head', turn=(0, -14 * s, 0))
        m.tube([(.105 * s, -.150, 1.578), (.158 * s, -.02, 1.585)], .007, 4, BRASS, 'head')
        m.tube([(.008 * s, -.178, 1.490), (.055 * s, -.168, 1.478), (.085 * s, -.150, 1.498)], [.016, .014, .003], 5, WHITE, 'head')
    m.upright([(1.65, .152, .150, 0, .030), (1.55, .170, .160, 0, .032), (1.46, .13, .12, 0, .04), (1.62, .13, .13, 0, .03)], 10, WHITE, 'head', arc=(.3, math.pi - .3))
    # Spectacles: a plain one, and one of three lenses, one before the other.
    m.ring((.054, -.172, 1.572), .038, .008, BRASS_LIGHT, 'head', axis=(.1, -1, 0), segs=10)
    m.tube([(-.054, -.150, 1.572), (-.056, -.205, 1.572)], [.048, .044], 10, BRASS, 'head', caps=(False, False))
    m.tube([(-.056, -.205, 1.572), (-.058, -.240, 1.572)], [.036, .034], 10, BRASS_DARK, 'head', caps=(False, False))
    m.loft([((-.058, -.232, 1.572), (.031, 0, 0), (0, 0, .031)), ((-.058, -.238, 1.572), (.004, 0, 0), (0, 0, .004))], 8, LIGHT, 'head', caps=(True, True))
    # Collar and neckcloth.
    m.upright([(1.345, .100, .105, 0, -.005), (1.42, .118, .128, 0, -.012), (1.425, .100, .11, 0, -.012)], 11, LINEN, 'chest')
    m.loft([((0, -.140, 1.385), (.034, 0, 0), (0, .014, .010)), ((0, -.190, 1.33), (.060, 0, 0), (0, .014, .006)), ((0, -.215, 1.245), (.050, 0, 0), (0, .010, 0))], 5, LINEN, 'chest', caps=(True, True))


def fob(m):
    people.chain(m, [(-.115 + .038 * i, -.142 - .012 * math.sin(i * .6), .935 - .030 * math.sin(math.pi * i / 5)) for i in range(6)], 'hips', size=.015, colour=BRASS_LIGHT)
    for x, h in ((.135, .10), (.165, .13)):  # files in his pocket
        m.tube([(x, -.120, .90), (x + .008, -.128, .92 + h)], .008, 4, PEWTER, 'hips')
    m.box((.150, -.125, .885), (.085, .03, .08), LEATHER, 'hips', turn=(-8, 0, 18))


def clock(m):
    y, z0, z1, w, d = C[1], .86, 1.46, .255, .085
    m.box((0, y, (z0 + z1) / 2), (2 * w, 2 * d, z1 - z0), CASE, 'clock')
    for z, more in ((z0, .03), (z1, .02)):
        m.box((0, y, z), (2 * w + 2 * more, 2 * d + 2 * more, .035), CASE_DARK, 'clock')
    # A gable, a roof in his side's colour, seen from above and from behind.
    top = z1 + .24
    m.loft([((0, y - d, z1), (w, 0, 0), (0, 0, .001)), ((0, y - d, top), (.006, 0, 0), (0, 0, .001))], 4, CASE, 'clock')
    for off in (-1, 1):
        ids = [m._vert(p, 'clock') for p in ((-w, y + d * off, z1), (w, y + d * off, z1), (0, y + d * off, top))]
        m._face(ids if off > 0 else ids[::-1], CASE_LIGHT)
    for s in (-1, 1):
        a, b = (0, top + .035), (1.32 * w * s, z1 - .055)
        for (x0, zz0), (x1, zz1) in (((a[0], a[1]), (b[0], b[1])),):
            front, back = y - d - .055, y + d + .060
            under = [m._vert(p, 'clock') for p in ((x0, front, zz0 - .036), (x1, front, zz1 - .036), (x1, back, zz1 - .036), (x0, back, zz0 - .036))]
            over = [m._vert(p, 'clock') for p in ((x0, front, zz0), (x1, front, zz1), (x1, back, zz1), (x0, back, zz0))]
            for face in [under[::-1], over] + [[under[k], under[(k + 1) % 4], over[(k + 1) % 4], over[k]] for k in range(4)]:
                m._face(face, SIDE)
    m.tube([(0, y - d - .06, top + .035), (0, y + d + .065, top + .035)], .020, 5, CASE_DARK, 'clock')
    m.upright([(top + .04, .012, .012, 0, y), (top + .065, .026, .026, 0, y), (top + .115, .003, .003, 0, y)], 6, BRASS, 'clock', caps=(True, True))
    # The window of whatever lives in it.
    m.box((0, y + d + .002, z1 + .095), (.095, .012, .105), LIGHT, 'clock')
    m.box((-.072, y + d + .025, z1 + .095), (.055, .012, .115), CASE_DARK, 'clock', turn=(0, 0, 38))
    m.box((.072, y + d + .025, z1 + .095), (.055, .012, .115), CASE_DARK, 'clock', turn=(0, 0, -38))
    # The dial.
    disc = lambda off, r0: ((0, y + d + off, C[2]), (r0, 0, 0), (0, 0, r0))
    m.loft([disc(-.005, .262), disc(.030, .262), disc(.038, .245), disc(.026, .225)], 22, lambda band, a: BRASS if band else SIDE, 'clock')
    m.loft([disc(.022, .230), disc(.024, .010)], 22, DIAL, 'clock')
    m.loft([disc(.027, .172), disc(.027, .150)], 22, SIDE, 'clock')
    for h in range(12):
        a = h * math.pi / 6
        long = .036 if h % 3 == 0 else .020
        m.box((.200 * math.sin(a), y + d + .028, C[2] + .200 * math.cos(a)), (.016 if h % 3 else .024, .008, long), INK, 'clock', turn=(0, math.degrees(a), 0))
    # Its hands, each on its own bone, both at twelve as they are made.
    at = FACE + .036
    m.loft([((0, at, C[2] - .045), (.012, 0, 0), (0, .005, 0)), ((0, at, C[2]), (.020, 0, 0), (0, .005, 0)), ((0, at, C[2] + .125), (.016, 0, 0), (0, .005, 0)), ((0, at, C[2] + .205), (.002, 0, 0), (0, .003, 0))], 4, INK, 'dial_long', caps=(True, True))
    m.loft([((0, at + .010, C[2] - .035), (.016, 0, 0), (0, .005, 0)), ((0, at + .010, C[2]), (.024, 0, 0), (0, .005, 0)), ((0, at + .010, C[2] + .095), (.026, 0, 0), (0, .005, 0)), ((0, at + .010, C[2] + .135), (.002, 0, 0), (0, .003, 0))], 4, INK, 'dial_short', caps=(True, True))
    m.loft([((0, at, C[2]), (.026, 0, 0), (0, 0, .026)), ((0, at + .022, C[2]), (.016, 0, 0), (0, 0, .016))], 7, BRASS_LIGHT, 'clock', caps=(True, True))
    # Weights on their chains, as fir cones.
    for x, long in ((-.11, .22), (.11, .12)):
        m.tube([(x, y, .85), (x, y, .85 - long)], .007, 4, BRASS_DARK, 'weights')
        foot = .85 - long
        m.upright([(foot, .012, .012, x, y), (foot - .03, .036, .036, x, y), (foot - .09, .042, .042, x, y), (foot - .15, .026, .026, x, y), (foot - .175, .004, .004, x, y)], 7, lambda band, a: BRASS_DARK if band % 2 else BRASS, 'weights', caps=(True, True))
    for s in (-1, 1):
        m.tube([(.14 * s, .26, 1.38), (.145 * s, .06, 1.405), (.145 * s, -.09, 1.365), (.135 * s, -.200, 1.24), (.12 * s, -.175, 1.10), (.15 * s, -.05, .98), (.15 * s, .24, .92)], .019, 5, LEATHER, ['chest'] * 4 + ['spine', 'spine', 'spine'])


def pendulum(m):
    # Its bob is up as it is modelled.
    m.box((X, Y, .665), (.080, .022, .030), BRASS_DARK, 'tool')
    m.tube([(X, Y, .66), (X, Y, 1.42)], .012, 5, BRASS, 'tool')
    for dx in (-.026, .026):
        m.tube([(X + dx, Y, .90), (X + dx, Y, 1.30)], .008, 4, PEWTER, 'tool')
    for z in (.90, 1.10, 1.30):
        m.box((X, Y, z), (.082, .022, .024), BRASS_DARK, 'tool')
    disc = lambda dy, r0: ((X, Y + dy, 1.515), (r0, 0, 0), (0, 0, r0))
    m.loft([disc(-.050, .045), disc(-.036, .110), disc(0, .145), disc(.036, .110), disc(.050, .045)], 16, lambda band, a: BRASS_LIGHT if band in (0, 3) else BRASS, 'tool', caps=(True, True))
    for s in (-1, 1):
        m.loft([disc(.049 * s, .050), disc(.058 * s, .040), disc(.060 * s, .006)], 9, SIDE, 'tool')
    m.box((X, Y, 1.680), (.030, .026, .035), BRASS_DARK, 'tool', taper=.5)


def key(m):
    # The key that winds it, in his left hand.
    m.tube([(-X, Y + .02, .80), (-X, Y - .16, .80)], .015, 6, PEWTER, 'hand_L')
    m.box((-X, Y - .175, .80), (.032, .045, .032), IRON, 'hand_L')
    for s in (-1, 1):
        m.ring((-X, Y + .050, .80 + .046 * s), .038, .013, PEWTER, 'hand_L', axis=(1, 0, 0), segs=8)


r = Reach(EXTRA)
BENT = {'spine': (8, 0, 0), 'chest': (12, 0, 0), 'head': (-16, 0, 0), 'thigh_L': (-8, -3, 0), 'shin_L': (12, 0, 0), 'thigh_R': (-4, 3, 0), 'shin_R': (10, 0, 0), 'at': (0, 0, -.018)}


def hands(body, minutes, hours=None):
    """The clock's hands, in minutes past twelve as whoever is behind him reads it."""
    return mix(body, {'dial_long': (0, 6 * minutes, 0), 'dial_short': (0, 30 * (hours if hours is not None else minutes / 60), 0)})


L = lambda body, right, tool, left, minutes=0, hours=-2.0: hands(r(body, right=right, tool=tool, left=left), minutes, hours)
HOLD = L(BENT, (-.42, -.30, 1.04), (172, 10, 0), (.30, -.36, 1.04))
CARRY = L({'spine': (12, 0, 0), 'chest': (12, 0, 0)}, (-.42, -.22, 1.0), (128, 0, 0), (.36, -.16, .96))
BACKED = L(mix(moves.BACK, {'spine': (2, 0, 0), 'chest': (0, 0, -26), 'head': (0, 0, 22)}), (-.46, .04, 1.24), (-60, 0, 0), (.28, -.42, 1.20), 8)
SWUNG = L(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (12, 0, 20), 'head': (-14, 0, -16)}), (-.18, -.58, 1.18), (78, 0, 0), (.42, -.04, 1.02), 15)
SWEEP = lambda yaw, right, minutes: L(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (12, 0, yaw * .4), 'head': (-16, 0, -yaw * .3)}), right, (104, 0, yaw), (.44, -.10, 1.10), minutes)
WIND = lambda minutes, left, turned=0: L(mix(BENT, {'chest': (-4, 0, turned), 'head': (4, 0, -14 - turned)}), (-.44, -.26, 1.0), (172, 10, 0), left, minutes)
STOPPED = L(mix(moves.BACK, {'spine': (2, 0, 0), 'chest': (0, 0, 0), 'head': (-8, 0, 0)}), (-.18, -.50, 1.52), (180, 0, 0), ('tool', (X + .02, Y, 1.36)), 60, 1)

ALL = [
    # The long hand goes round once with every breath.
    moves.idle(HOLD, sway={'tool': 9, 'weights': 4}, glance=14, seconds=2.8, turns={'dial_long': (0, 1, 0)}),
    moves.run(CARRY, sway={'weights': 12, 'tool': 8}, seconds=.5667, reach=.95, bob=.05, lean=.8),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, SWUNG), (.42, mix(SWUNG, {'tool': (16, 0, 0)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: one swing of it, from the one side to the other and back.
    moves.act('q', (0, HOLD), (.067, SWEEP(-70, (-.56, -.26, 1.10), 4)), (.167, SWEEP(10, (-.20, -.64, 1.08), 15)), (.267, SWEEP(64, (.08, -.58, 1.12), 26)), (.45, SWEEP(-20, (-.26, -.60, 1.08), 15)), (.8667, HOLD)),
    # W: that one, there; a turn of the key in the air.
    moves.act('w', (0, HOLD), (.1, L(mix(moves.BACK, {'spine': (4, 0, 0), 'chest': (2, 0, 20), 'head': (-4, 0, -14)}), (-.46, -.22, 1.02), (172, 10, 0), (.40, -.18, 1.40), 0)),
              (.2, L(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -26), 'head': (-12, 0, 22)}), (-.48, -.10, 1.04), (172, 10, 0), (.08, -.66, 1.42), 10)),
              (.42, L(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -24), 'head': (-12, 0, 20)}), (-.48, -.10, 1.04), (172, 10, 0), (.10, -.64, 1.36), 25)), (.8667, HOLD)),
    # E: over the shoulder with the key, and the hands fly.
    moves.act('e', (0, WIND(0, (.24, -.04, 1.56), -14)), (.1, WIND(25, (.26, .02, 1.50), -18)), (.2, WIND(50, (.24, -.04, 1.56), -14)), (.3, WIND(75, (.26, .02, 1.50), -18)), (.4, WIND(100, (.26, -.10, 1.50), -8)), (.7333, WIND(120, (.30, -.36, 1.04)))),
    # R: he lets it swing high, and catches it. Nothing moves.
    moves.act('r', (0, HOLD), (.167, L(mix(moves.BACK, {'spine': (0, 0, 0), 'chest': (-4, 0, -10), 'head': (-10, 0, 8)}), (-.34, -.34, 1.60), (130, 0, 0), (.30, -.36, 1.40), 40, 0)), (.3, STOPPED), (.85, mix(STOPPED, {'chest': (1, 0, 0)})), (1.0, L(mix(moves.STEP, {'spine': (8, 0, 0), 'chest': (8, 0, 0), 'head': (-10, 0, 0)}), (-.32, -.52, 1.24), (150, 0, 0), (.32, -.50, 1.20), 60, 1)), (1.4, hands(HOLD, 60, 3))),
    moves.stunned(L({}, (-.40, -.20, .86), (176, 0, 0), (.36, -.16, .86)), sway={'tool': 16, 'weights': 12}),
    moves.claim((-.40, -.30, .92), r, tool=(178, 0, 0)),
    # Home: he holds his breath and counts it.
    moves.recall(L({'chest': (6, 0, 0), 'head': (12, 0, 0)}, (-.12, -.44, 1.44), (180, 0, 0), (.20, -.36, 1.10)), sway={'tool': 14, 'weights': 4}),
    moves.death(HOLD, L({}, (-.40, -.26, .84), (130, 0, 0), (.34, -.22, .84)), L({}, (-.38, -.42, 1.10), (74, 0, 0), (.30, -.38, 1.0))),
]

if __name__ == '__main__':
    rig, body = people.make('Lambert', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .167), ('w', .2), ('e', .1), ('r', .167), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
