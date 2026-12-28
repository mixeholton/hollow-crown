"""Blaise, the Herald (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/blaise.py -- <folder for pictures and the game's file> [--film]

He cried what the king had decided, and goes on although nobody decides. A trumpet as long as an arm with a light down its
throat, a standard in the left hand, a tabard in quarters, and round his neck the chain of an office that is no more.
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

CREAM, CREAM_DARK, RUST, RUST_LIGHT, RUST_DARK, BRASS, BRASS_LIGHT, BRASS_DARK, HAIR = '#E7D9B0', '#C2B283', '#A85F38', '#C98056', '#6E3C24', '#B59A5E', '#D1BA82', '#7A6438', '#6B3F28'
X, Y = people.GRIP
TOP = 2.06
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('pennon', (X, Y - .02, 1.30), (X, Y - .20, 1.30), 'tool'),
         ('pole', (-X, Y, .80), (-X, Y, 1.10), 'hand_L'), ('flag', (-X, Y + .02, TOP), (-X, Y + .02, TOP - .5), 'pole')]


def model():
    m = hc.Model(seed=59)
    people.legs(m, RUST_DARK, LEATHER_DARK, calf=CREAM, thick=.98)
    people.coat(m, RUST, CREAM, RUST_DARK, hem=.60, wide=.25, gap=0, folds=12, waist=.175)
    people.trunk(m, RUST, RUST_LIGHT, wide=1.04, deep=1.08)
    for side in (1, -1):
        people.arm(m, side, CREAM if side > 0 else RUST_LIGHT, CREAM_DARK, SKIN, wide=1.0, bell=1.05, fingers=CREAM)
        puff(m, side)
    tabard(m)
    people.mantle(m, RUST_DARK, reach=.315, drop=1.17, segs=24, points=.035)
    office(m)
    people.face(m, skin='#E0BA9C', nose=1.1)
    head(m)
    people.belt(m, LEATHER_DARK, BRASS)
    scroll(m)
    trumpet(m)
    standard(m)
    return m


def puff(m, side):
    s = '_L' if side > 0 else '_R'
    hold = {'chest': .45, 'upper_arm' + s: .55}
    m.upright([(1.325, .06, .06, .20 * side, 0), (1.30, .105, .11, .215 * side, 0), (1.235, .125, .125, .24 * side, .005), (1.17, .105, .11, .262 * side, .01), (1.145, .07, .07, .27 * side, .012)], 10,
              lambda band, a: CREAM if int(a / (2 * math.pi) * 10) % 2 else RUST, hold, caps=(True, True))


def tabard(m):
    # Quarters: his side's and the old king's cream, changed over behind.
    for y, skirt in ((-1, 'skirt_F'), (1, 'skirt_B')):
        cloth = lambda p: {'chest': 1.0} if p.z > 1.16 else {'spine': 1.0} if p.z > 1.0 else {'hips': max(0, min(1, (p.z - .46) / .4)), skirt: max(0, min(1, (.95 - p.z) / .4))}
        for half in (-1, 1):
            own = SIDE if half * y > 0 else CREAM
            rows = [(1.27, .165, .045), (1.12, .172, .050), (.97, .180, .052), (.72, .262, .064), (.44, .335, .078)]
            for i, ((z0, d0, w0), (z1, d1, w1)) in enumerate(zip(rows, rows[1:])):
                paint = own if i < 2 else (CREAM if own is SIDE else SIDE)
                m.loft([((w0 * 1.6 * half, d0 * y, z0), (w0 * 1.6, 0, 0), (0, .010, 0)), ((w1 * 1.6 * half, d1 * y, z1), (w1 * 1.6, 0, 0), (0, .010, 0))], 4, paint, cloth, caps=(True, True))
        m.tube([(0, .182 * y, 1.27), (0, .196 * y, .97), (0, .278 * y, .72), (0, .350 * y, .44)], .010, 4, BRASS, cloth)
        m.tube([(-.245, .338 * y, .44), (.245, .338 * y, .44)], .014, 4, BRASS, cloth)
        # An empty crown: a ring with three points and nothing in it.
        m.ring((0, .208 * y, 1.08), .036, .009, BRASS_LIGHT, 'spine', axis=(0, 1, 0), segs=9)
        for x in (-.035, 0, .035):
            m.box((x, .208 * y, 1.137 - abs(x) * .35), (.016, .012, .038), BRASS_LIGHT, 'spine', taper=.2)


def office(m):
    # Laid on the cloth of the shoulders, from the nape down to the breastbone.
    links = []
    for i in range(17):
        t = -2.2 + 4.4 * i / 16
        z = 1.352 - .115 * max(0, math.cos(t)) ** 1.5
        out = 1 if z > 1.352 else (1.355 - z) / .125  # as people.mantle widens
        links.append(((.180 + .070 * out) * math.sin(t), -(.170 + .058 * out) * math.cos(t), z + .010))
    m.tube(links, .012, 4, BRASS_DARK, 'chest')
    for i, (x, y, z) in enumerate(links):
        m.box((x, y - .004 if y < 0 else y + .004, z + .004), (.036, .036, .040) if i % 2 else (.022, .030, .024), BRASS_LIGHT if i % 2 else BRASS, 'chest', turn=(0, 0, math.degrees(math.atan2(y, x)) + 90))
    m.ring((0, -.258, 1.190), .038, .011, BRASS_LIGHT, 'chest', axis=(0, 1, 0), segs=9)


def head(m):
    m.upright([(1.68, .148, .152, 0, .0), (1.58, .172, .168, 0, .010), (1.49, .176, .160, 0, .020), (1.455, .150, .130, 0, .026), (1.47, .12, .12, 0, .02), (1.66, .13, .13)], 14, HAIR, 'head', arc=(FRONT + .98, FRONT + 2 * math.pi - .98))
    m.box((0, -.166, 1.488), (.075, .022, .016), HAIR, 'head')  # a moustache one can wax
    for s in (-1, 1):
        m.box((.052 * s, -.160, 1.497), (.045, .016, .012), HAIR, 'head', turn=(0, -24 * s, 0))
    # A rolled hat: a ring round nothing, and its cloth down over one shoulder.
    m.ring((0, .008, 1.725), .165, .058, RUST, 'head', segs=14)
    for i in range(7):
        a = 2 * math.pi * i / 7
        c, s = math.cos(a), math.sin(a)
        m.ring((.165 * c, .008 + .165 * s, 1.725), .057, .011, CREAM, 'head', axis=(-s, c, 0), segs=8)
    m.upright([(1.70, .13, .13, 0, .008), (1.755, .115, .115, 0, .008), (1.775, .06, .06, 0, .008), (1.778, .01, .01, 0, .008)], 12, RUST_DARK, 'head')
    fall = [((.13, .10, 1.77), .075), ((.20, .16, 1.70), .080), ((.225, .19, 1.55), .075), ((.225, .20, 1.38), .070), ((.23, .215, 1.22), .080)]
    m.loft([(p, (.6 * w, -.6 * w, 0), (.008, .008, 0)) for p, w in fall], 4, SIDE, ['head', 'head', 'head', 'chest', 'chest'], caps=(True, True))
    for k, (dx, long, colour) in enumerate(((-.02, 1.0, CREAM), (-.06, .80, CREAM_DARK))):
        m.loft([((-.13 + dx, -.03, 1.77), (0, .012, 0), (.005, 0, 0)), ((-.17 + dx, .06, 1.88), (-.028, .032, -.015), (.003, .003, 0)), ((-.18 + dx, .20 * long, 1.99), (-.032, .034, -.030), (.003, .003, 0)), ((-.18 + dx, .36 * long, 1.97), (-.024, .026, -.036), (.003, .003, 0)), ((-.18 + dx, .44 * long, 1.88), (0, .008, -.02), (.004, 0, 0))],
               4, colour, 'head', caps=(True, True))


def scroll(m):
    m.tube([(.135, -.165, .845), (.235, -.055, .845)], .034, 8, CREAM, 'hips')
    for t in (-.06, 1.06):
        m.tube([(.135 + .10 * t - .006, -.165 + .11 * t - .006, .845), (.135 + .10 * t + .006, -.165 + .11 * t + .006, .845)], .042, 8, BRASS, 'hips')
    m.box((.205, -.135, .805), (.035, .035, .045), RUST, 'hips', turn=(0, 0, 45))


def trumpet(m):
    # Its mouthpiece is a hand's breadth under the fist, its bell a yard above it.
    m.tube([(X, Y, .595), (X, Y, .610), (X, Y, .650)], [.026, .024, .011], 8, BRASS_LIGHT, 'tool')
    m.tube([(X, Y, .64), (X, Y, 1.30), (X, Y, 1.44), (X, Y, 1.54), (X, Y, 1.60), (X, Y, 1.625)], [.016, .019, .028, .052, .094, .118], 10, lambda band, a: BRASS_LIGHT if band == 4 else BRASS, 'tool', caps=(True, False))
    m.tube([(X, Y, 1.625), (X, Y, 1.59), (X, Y, 1.50)], [.118, .080, .034], 10, BRASS_DARK, 'tool', caps=(False, False))
    m.tube([(X, Y, 1.535), (X, Y, 1.575)], [.036, .058], 9, LIGHT, 'tool')
    for z in (.74, .90, 1.10, 1.30):
        m.tube([(X, Y, z - .016), (X, Y, z + .016)], .030, 8, BRASS_LIGHT if z > .8 else BRASS_DARK, 'tool')
    # A pennon hangs from it when it is held level: down is ahead of it here.
    y = Y - .02
    hang = ['tool', 'pennon', 'pennon', 'pennon']
    for low, high, colour in ((.93, 1.10, SIDE), (1.10, 1.27, CREAM)):
        mid = (low + high) / 2
        m.loft([((X, y, mid), (0, 0, (high - low) / 2), (.007, 0, 0)), ((X, y - .13, mid), (0, 0, (high - low) / 2), (.007, 0, 0)), ((X, y - .24, mid), (0, 0, (high - low) / 2), (.007, 0, 0)), ((X, y - .31, mid + (.05 if low < 1 else -.05)), (0, 0, .006), (.004, 0, 0))], 4, colour, hang, caps=(True, True))


def standard(m):
    x = -X
    m.tube([(x, Y, .02), (x, Y, .09)], [.008, .026], 6, IRON, 'pole')
    m.tube([(x, Y, .08), (x, Y, 1.10), (x, Y, 2.14)], [.022, .023, .020], 7, WOOD, 'pole')
    for z in (.70, .90):
        m.tube([(x, Y, z - .02), (x, Y, z + .02)], .029, 7, BRASS_DARK, 'pole')
    m.tube([(x - .30, Y + .012, TOP), (x + .30, Y + .012, TOP)], .016, 6, WOOD, 'pole')
    for s in (-1, 1):
        m.tube([(x + .30 * s, Y + .012, TOP), (x + .335 * s, Y + .012, TOP)], .027, 7, BRASS, 'pole')
    # On its top the ring of a crown, open.
    m.ring((x, Y, 2.215), .068, .014, BRASS_LIGHT, 'pole', segs=10)
    for i in range(5):
        a = 2 * math.pi * i / 5 + .3
        m.box((x + .068 * math.cos(a), Y + .068 * math.sin(a), 2.255), (.026, .016, .062), BRASS_LIGHT, 'pole', turn=(0, 0, math.degrees(a) + 90), taper=.15)
    m.upright([(2.13, .02, .02, x, Y), (2.17, .05, .05, x, Y), (2.215, .010, .010, x, Y)], 7, BRASS, 'pole', caps=(True, True))
    m.upright([(2.19, .008, .008, x, Y), (2.225, .026, .026, x, Y), (2.29, .003, .003, x, Y)], 6, LIGHT, 'pole', caps=(True, True))
    # The cloth, from the bar down and away behind; so it is seen from above as from ahead.
    fall = [(TOP - .005, .020, 0), (TOP - .20, .075, .5), (TOP - .42, .165, 1), (TOP - .62, .280, 1), (TOP - .78, .400, 1)]
    for i, (a, b, colour) in enumerate(((-.27, -.09, SIDE), (-.09, .09, CREAM), (.09, .27, SIDE))):
        mid, half = (a + b) / 2, (b - a) / 2
        rings = [((x + mid, Y + d + .018 * math.sin(3 * k + i), z), (half, 0, 0), (0, .007, .003)) for k, (z, d, _) in enumerate(fall)]
        if i != 1:
            z, d, _ = fall[-1]
            rings.append(((x + mid * 1.35, Y + d + .08, z - .13), (.012, 0, 0), (0, .004, .002)))
        m.loft(rings, 4, colour, lambda p: {'pole': max(0, 1 - (TOP - p.z) / .25), 'flag': min(1, (TOP - p.z) / .25 + .02)}, caps=(True, True))
    ring_y = Y + .11
    m.ring((x, ring_y - .045, TOP - .28), .055, .012, RUST, 'flag', axis=(0, 1, -.35), segs=10)


r = Reach(EXTRA)
STAND = (.42, -.26, 1.02)
UPRIGHT = {'chest': (-3, 0, 0), 'head': (-4, 0, 0)}
HOLD = r(UPRIGHT, right=(-.40, -.14, .88), tool=(150, -8, 0), pennon=(70, 0, 0), left=STAND, pole=(2, 4, 0), flag=(0, 0, 0))
CARRY = r({'spine': (7, 0, 0), 'chest': (8, 0, 0)}, right=(-.40, -.20, .96), tool=(118, 0, 6), pennon=(44, 0, 0), left=(.40, -.26, 1.10), pole=(10, 3, 0), flag=(34, 0, 0))
MOUTH = (-.035, -.405, 1.468)


def blown(body, up=0.0, pole=(2, 6, 0), left=STAND, flag=6, sway=0, side=0):
    """The trumpet at his mouth, `up` degrees above level."""
    reach = .205  # from the fist back to the lips
    lips = r.point(dict(body), 'head', (0, -.178, 1.470))
    a = math.radians(up)
    grip = (lips.x - .01, lips.y - reach * math.cos(a), lips.z + reach * math.sin(a))
    return r(body, right=grip, tool=(90 - up, 0, side), pennon=(sway, 0, 0), left=left, pole=pole, flag=(flag, 0, 0), elbow=(1, .1, -.5))


FILL = {'spine': (-5, 0, 0), 'chest': (-9, 0, -8), 'head': (-2, 0, 6), 'at': (0, .02, .01)}
CRY = mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (4, 0, 8), 'head': (-4, 0, -8)})
BLAST = {'spine': (-8, 0, 0), 'chest': (-10, 0, 0), 'head': (-10, 0, 0), 'thigh_L': (-12, -8, 0), 'shin_L': (10, 0, 0), 'thigh_R': (2, 8, 0), 'shin_R': (6, 0, 0), 'at': (0, .02, -.01)}

ALL = [
    moves.idle(HOLD, sway={'flag': 5, 'pennon': 5}, glance=10, seconds=2.8),
    moves.run(CARRY, sway={'flag': 8, 'pennon': 12}, reach=.95, bob=.045, lean=.7, free_left=False),
    moves.act('attack', (0, HOLD), (.167, blown(FILL, 22, flag=-4)), (.267, blown(CRY, -2, flag=22, sway=-26)), (.42, blown(CRY, 0, flag=10, sway=14)), (.78, HOLD), (1.0667, HOLD)),
    # Q: something is proclaimed, and one had better stand aside.
    moves.act('q', (0, blown(FILL, 14, flag=-4)), (.08, blown(mix(CRY, {'spine': (8, 0, 0), 'at': (0, -.05, -.02)}), -4, flag=34, sway=-44)), (.34, blown(mix(CRY, {'spine': (7, 0, 0), 'at': (0, -.05, -.02)}), -3, flag=20, sway=-16)), (.75, HOLD)),
    # W: the standard goes into the ground.
    moves.act('w', (0, r(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -12), 'head': (0, 0, 10)}), right=(-.44, -.08, .96), tool=(130, -10, 0), pennon=(50, 0, 0), left=(.34, -.40, 1.42), pole=(8, 0, 0), flag=(-10, 0, 0))),
              (.09, r(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (10, 0, -14), 'head': (-12, 0, 10)}), right=(-.48, .04, .96), tool=(120, -20, 0), pennon=(40, 0, 0), left=(.26, -.52, .92), pole=(2, 0, 0), flag=(26, 0, 0))),
              (.36, r(mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (10, 0, -14), 'head': (-12, 0, 10)}), right=(-.48, .02, .96), tool=(126, -20, 0), pennon=(56, 0, 0), left=(.26, -.52, .92), pole=(2, 0, 0), flag=(4, 0, 0))), (.85, HOLD)),
    # E: to me! The standard high, and round.
    moves.act('e', (0, r(mix(UPRIGHT, {'chest': (0, 0, 10)}), right=(-.42, -.12, .92), tool=(140, -8, 0), pennon=(60, 0, 0), left=(.36, -.30, 1.30), pole=(20, 10, 0), flag=(10, 0, 0))),
              (.12, r(mix(UPRIGHT, {'spine': (-4, 0, 0), 'chest': (-6, 0, -10), 'head': (-6, 0, 6), 'at': (0, 0, .03)}), right=(-.52, -.10, 1.16), tool=(60, -60, 0), pennon=(20, 0, 0), left=(.30, -.16, 1.74), pole=(-12, 20, 0), flag=(30, -26, 0))),
              (.32, r(mix(UPRIGHT, {'spine': (-4, 0, 0), 'chest': (-6, 0, 8), 'head': (-6, 0, -6), 'at': (0, 0, .03)}), right=(-.52, -.10, 1.18), tool=(60, -60, 0), pennon=(30, 0, 0), left=(.26, -.18, 1.76), pole=(-6, -22, 0), flag=(24, 26, 0))),
              (.52, r(mix(UPRIGHT, {'spine': (-3, 0, 0), 'chest': (-5, 0, -4), 'at': (0, 0, .02)}), right=(-.50, -.12, 1.10), tool=(80, -40, 0), pennon=(40, 0, 0), left=(.30, -.18, 1.68), pole=(0, 12, 0), flag=(16, -14, 0))), (.95, HOLD)),
    # R: one note, and after it nobody says anything.
    moves.act('r', (0, HOLD), (.2, blown(mix(FILL, {'chest': (-4, 0, 0)}), 34, flag=-6)), (.3, blown(BLAST, 26, flag=40, sway=-40, pole=(-4, 10, 0), left=(.48, -.18, 1.08))), (.75, blown(mix(BLAST, {'chest': (0, 0, 14), 'at': (0, 0, .01)}), 28, flag=26, sway=-14, pole=(-4, 10, 0), left=(.48, -.18, 1.08))),
              (1.0, r(mix(UPRIGHT, {'head': (10, 0, 0)}), right=(-.46, -.30, 1.10), tool=(84, -50, 0), pennon=(20, 0, 0), left=STAND, pole=(2, 4, 0), flag=(4, 0, 0))), (1.4, HOLD)),
    moves.stunned(r({}, right=(-.40, -.16, .84), tool=(165, 0, 0), pennon=(80, 0, 0), left=(.40, -.30, 1.0), pole=(8, 8, 0), flag=(0, 0, 0)), sway={'flag': 10, 'pennon': 10}),
    moves.claim((-.42, -.20, .66), r, tool=(110, 0, 0), left=(.34, -.44, .96), pole=(6, 0, 0)),
    moves.recall(r({'chest': (2, 0, 0), 'head': (12, 0, 0)}, right=(-.10, -.36, 1.12), tool=(20, 30, 0), pennon=(0, 0, 0), left=(.34, -.34, 1.08), pole=(0, 0, 0), flag=(0, 0, 0)), sway={'flag': 7, 'pennon': 5}),
    moves.death(HOLD, r({}, right=(-.42, -.24, .86), tool=(130, 0, 0), left=(.36, -.26, 1.0), pole=(30, 20, 0)), r({}, right=(-.40, -.40, 1.10), tool=(70, 0, 0), left=(.30, -.40, 1.0), pole=(12, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Blaise', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .08), ('w', .09), ('e', .12), ('r', .2), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
