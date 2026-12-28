"""Aldous, the Alchemist (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/aldous.py -- <folder for pictures and the game's file> [--film]

He was to make the king gold, and made everything else. On his back stands his whole workshop, a copper still at the top of
it with its flame lit; in the tongs a pot of fire, in the other hand a flask of what ate the holes in his apron.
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

PLUM, PLUM_LIGHT, PLUM_DARK, APRON, APRON_DARK, ACID, ACID_LIGHT, BEARD, BEARD_DARK, COPPER, COPPER_LIGHT, COPPER_DARK, GLASS, BRASS = \
    '#5C4358', '#7C5E76', '#3B2A38', '#B9A98A', '#8A7A5E', '#A9BC3C', '#CDDC6C', '#D3CCBC', '#ABA392', '#B0683C', '#CC8A5A', '#74422A', '#BFD0C2', '#A08A5C'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('flask', (-X, Y, .80), (-X, Y, 1.10), 'hand_L'), ('rack', (0, .20, 1.30), (0, .20, 1.60), 'chest')]


def model():
    m = hc.Model(seed=71)
    people.legs(m, PLUM_DARK, LEATHER_DARK, thick=1.05)
    people.coat(m, PLUM, PLUM_LIGHT, PLUM_DARK, hem=.17, wide=.36, gap=.42, folds=10, waist=.228)
    people.trunk(m, PLUM, PLUM_LIGHT, wide=1.36, deep=1.66)
    apron(m)
    for side in (1, -1):
        people.arm(m, side, PLUM, PLUM_LIGHT, SKIN, wide=1.14, bell=1.45, fingers=LEATHER)
    people.mantle(m, PLUM_DARK, reach=.385, drop=1.11, segs=22, points=.05)
    people.face(m, skin='#DDB79C', nose=1.5, wide=1.06)
    head(m)
    people.belt(m, LEATHER, None, z=.962)
    rack(m)
    still(m)
    tongs(m)
    flask(m)
    return m


def apron(m):
    cloth = lambda p: {'chest': 1.0} if p.z > 1.15 else {'spine': 1.0} if p.z > .99 else {'hips': max(0, min(1, (p.z - .5) / .4)), 'skirt_F': max(0, min(1, (.95 - p.z) / .4))}
    line = [(1.22, .205, .120), (1.08, .238, .150), (.95, .250, .175), (.72, .300, .195), (.36, .388, .205)]
    m.loft([((0, -d, z), (w, 0, 0), (0, .012, 0)) for z, d, w in line], 4, APRON, cloth, caps=(True, True))
    # Where it has been eaten through, and a pocket that has not.
    for x, z, w in ((-.10, .56, .055), (.09, .82, .040), (.02, .44, .038), (-.07, 1.05, .030), (.12, .48, .026)):
        d = next(d0 + (d1 - d0) * (z0 - z) / (z0 - z1) for (z0, d0, _), (z1, d1, _) in zip(line, line[1:]) if z >= z1)
        m.loft([((x, -d - .013, z), (w, 0, 0), (0, -.25 * w, w)), ((x, -d - .016, z), (w * .55, 0, 0), (0, -.14 * w, w * .55))], 6, lambda band, a: ACID, cloth)
        m.loft([((x, -d - .017, z), (w * .6, 0, 0), (0, -.15 * w, w * .6)), ((x, -d - .018, z), (.002, 0, 0), (0, 0, .002))], 6, PLUM_DARK, cloth)
    m.box((.01, -.283, .88), (.17, .03, .10), APRON_DARK, 'hips', turn=(-10, 0, 0))
    for x, h in ((-.045, .07), (.0, .10), (.05, .06)):
        m.tube([(x, -.286, .90), (x + .006, -.284, .93 + h)], .011, 5, BRASS if h < .1 else WOOD, 'hips')


def head(m):
    # A beard to the belt, singed at one side; spectacles; a cap with the band of his side.
    m.upright([(1.505, .148, .150, 0, -.008), (1.44, .140, .150, 0, -.024), (1.34, .115, .110, 0, -.120), (1.22, .085, .060, 0, -.205), (1.10, .030, .026, 0, -.250), (1.08, .008, .008, 0, -.250), (1.30, .08, .06, 0, -.10), (1.44, .09, .09, 0, -.03)], 10,
              lambda band, a: BEARD_DARK if band in (1, 3) else BEARD, ['head', 'head', 'head', 'chest', 'chest', 'chest', 'chest', 'head'], arc=(FRONT - 1.35, FRONT + 1.35))
    m.box((0, -.172, 1.490), (.13, .034, .028), BEARD, 'head')
    m.upright([(1.68, .158, .160, 0, .002), (1.58, .178, .172, 0, .010), (1.50, .165, .155, 0, .022), (1.47, .12, .12, 0, .03), (1.62, .13, .13)], 14, BEARD, 'head', arc=(FRONT + 1.15, FRONT + 2 * math.pi - 1.15))
    for s in (-1, 1):
        m.ring((.056 * s, -.172, 1.570), .040, .009, BRASS, 'head', axis=(.10 * s, -1, .06), segs=10)
        m.tube([(.095 * s, -.160, 1.575), (.152 * s, -.05, 1.585)], .006, 4, BRASS, 'head')
        m.box((.056 * s, -.158, 1.632), (.070, .030, .020), BEARD, 'head', turn=(0, -10 * s, 0))
    m.tube([(-.018, -.178, 1.578), (.018, -.178, 1.578)], .006, 4, BRASS, 'head')
    m.upright([(1.655, .160, .164), (1.720, .154, .158)], 14, SIDE, 'head')
    m.upright([(1.715, .153, .157), (1.775, .125, .130, 0, .008), (1.815, .06, .07, 0, .014), (1.822, .01, .01, 0, .014)], 12, PLUM_LIGHT, 'head')
    m.upright([(1.812, .012, .012, 0, .014), (1.835, .022, .022, 0, .014), (1.855, .008, .008, 0, .014)], 6, BEARD_DARK, 'head', caps=(True, True))


def bottle(m, x, y, z, r0, h, brew, bone='rack', shape='round'):
    if shape == 'round':
        prof = [(z, r0 * .55), (z + h * .16, r0), (z + h * .42, r0), (z + h * .62, r0 * .36), (z + h * .92, r0 * .32), (z + h, r0 * .42)]
    else:
        prof = [(z, r0), (z + h * .62, r0), (z + h * .74, r0 * .40), (z + h * .94, r0 * .38), (z + h, r0 * .5)]
    m.upright([(a, b, b, x, y) for a, b in prof], 8, lambda band, a: brew if band < (3 if shape == 'round' else 1) else GLASS, bone, caps=(True, True))
    m.upright([(z + h - .004, r0 * .28, r0 * .28, x, y), (z + h + .03, r0 * .34, r0 * .34, x, y)], 6, WOOD, bone, caps=(True, True))


def rack(m):
    y = .34
    for z in (.78, 1.12, 1.42):
        m.box((0, y, z), (.60, .20, .030), WOOD, 'rack')
    for s in (-1, 1):
        for dy in (-.085, .085):
            m.box((.285 * s, y + dy, 1.09), (.036, .036, .70), LEATHER_DARK, 'rack')
        m.tube([(.20 * s, .24, 1.40), (.20 * s, .06, 1.42), (.205 * s, -.10, 1.37), (.21 * s, -.215, 1.25), (.19 * s, -.215, 1.10), (.20 * s, -.10, .98), (.22 * s, .22, .95)], .026, 5, LEATHER, ['chest'] * 5 + ['spine', 'spine'])
    for x, r0, h, brew, shape in ((-.19, .070, .24, ACID, 'round'), (-.02, .058, .25, COPPER_LIGHT, 'tall'), (.165, .074, .23, ACID_LIGHT, 'round')):
        bottle(m, x, y + .01, 1.135, r0, h, brew, shape=shape)
    for x, r0, h, brew, shape in ((-.235, .046, .20, PLUM_LIGHT, 'tall'), (.245, .048, .17, ACID, 'round')):
        bottle(m, x, y + .02, 1.435, r0, h, brew, shape=shape)
    # The cloth of his side over what the light must not reach.
    hang = [(1.135, .455, 0), (1.06, .462, 0), (.80, .480, 0), (.56, .520, .02), (.44, .545, .02)]
    m.loft([((0, d, z), (.31, 0, 0), (0, .010, 0)) for z, d, _ in hang], 4, SIDE, 'rack', caps=(True, True))
    for i in range(4):
        x = -.2325 + .155 * i
        m.loft([((x, .545, .445), (.0775, 0, 0), (0, .010, 0)), ((x, .556, .355), (.010, 0, 0), (0, .006, 0))], 4, SIDE, 'rack', caps=(True, True))
    for s in (-1, 1):  # and round its corners
        m.loft([((.312 * s, .355, 1.12), (0, .105, 0), (.008, 0, 0)), ((.316 * s, .365, .80), (0, .110, 0), (.008, 0, 0)), ((.322 * s, .385, .52), (0, .125, 0), (.008, 0, 0))], 4, SIDE, 'rack', caps=(True, True))


def still(m):
    x, y = -.02, .345
    at = lambda z, r0: (z, r0, r0, x, y)
    m.upright([at(1.44, .030), at(1.455, .055), at(1.47, .035)], 8, IRON, 'rack', caps=(True, True))
    m.upright([at(1.462, .012), at(1.480, .040), at(1.515, .030), at(1.555, .006)], 7, LIGHT, 'rack', caps=(True, True))
    for a in range(3):
        c, s = math.cos(a * 2.094 + .5), math.sin(a * 2.094 + .5)
        m.tube([(x + .10 * c, y + .085 * s, 1.435), (x + .085 * c, y + .080 * s, 1.60)], .009, 4, IRON, 'rack')
    m.upright([at(1.545, .02), at(1.560, .085), at(1.615, .125), at(1.675, .118), at(1.725, .070), at(1.760, .046), at(1.80, .050), at(1.845, .080), at(1.890, .072), at(1.920, .03), at(1.925, .005)], 12,
              lambda band, a: COPPER_DARK if band < 2 else COPPER_LIGHT if band in (3, 7) else COPPER, 'rack')
    for z, r0 in ((1.645, .127), (1.765, .050)):
        m.upright([at(z - .010, r0), at(z, r0 + .010), at(z + .010, r0)], 12, BRASS, 'rack')
    # Its beak, down into the flask at the corner.
    m.tube([(x + .055, y, 1.865), (x + .15, y, 1.875), (x + .225, y + .005, 1.80), (x + .258, y + .015, 1.70), (x + .264, y + .02, 1.62)], [.030, .024, .020, .016, .012], 7, COPPER, 'rack')


def tongs(m):
    # Iron tongs a yard long; the pot sits in them upright when they are held level.
    for s in (-1, 1):
        m.tube([(X + .030 * s, Y, .665), (X + .022 * s, Y, .80), (X + .010 * s, Y, .98), (X + .020 * s, Y, 1.12), (X + .070 * s, Y, 1.20), (X + .078 * s, Y, 1.27), (X + .058 * s, Y, 1.33)], [.014, .013, .012, .011, .011, .011, .009], 5, IRON, 'tool')
        m.tube([(X + .031 * s, Y, .655), (X + .031 * s, Y, .69)], .020, 6, BRASS, 'tool')
    m.tube([(X - .02, Y, .985), (X + .02, Y, .985)], .017, 6, BRASS, 'tool')
    m.tube([(X, Y, .73), (X, Y, .87)], .030, 6, LEATHER_DARK, 'tool')
    ring = lambda up, r0: ((X, Y + up, 1.265), (r0, 0, 0), (0, 0, r0))
    m.loft([ring(-.085, .030), ring(-.075, .058), ring(-.010, .078), ring(.045, .066), ring(.065, .074), ring(.060, .056)], 10, lambda band, a: COPPER_DARK if band != 2 else COPPER, 'tool', caps=(True, False))
    m.loft([ring(.040, .060), ring(.058, .058), ring(.100, .040), ring(.150, .022), ring(.205, .003)], 8, LIGHT, 'tool', caps=(True, True))


def flask(m):
    # Held by the neck.
    x = -X
    at = lambda z, r0: (z, r0, r0, x, Y)
    m.upright([at(.520, .02), at(.530, .070), at(.590, .108), at(.655, .100), at(.700, .055)], 10, lambda band, a: ACID if band < 3 else ACID_LIGHT, 'flask', caps=(True, False))
    m.upright([at(.700, .055), at(.745, .034), at(.86, .030), at(.885, .046), at(.880, .030)], 9, GLASS, 'flask')
    m.upright([at(.655, .102), at(.668, .106), at(.681, .088)], 10, ACID_LIGHT, 'flask')
    for dx, dz in ((-.05, .60), (.03, .63), (.06, .575)):
        m.box((x + dx, Y - .092, dz), (.016, .016, .016), '#EEF3B8', 'flask', turn=(45, 0, 45))


r = Reach(EXTRA)
STOUT = {'thigh_L': (-6, -5, 0), 'shin_L': (8, 0, 0), 'thigh_R': (-2, 5, 0), 'shin_R': (6, 0, 0), 'spine': (-3, 0, 0), 'chest': (6, 0, 0)}
CARED = (.42, -.36, 1.08)  # the flask, well away from him
HOLD = r(mix(STOUT, {'head': (2, 0, 0)}), right=(-.42, -.32, .98), tool=(74, 0, 6), left=CARED, flask=(0, 0, 0))
CARRY = r({'spine': (4, 0, 0), 'chest': (6, 0, 0)}, right=(-.44, -.28, 1.04), tool=(66, 0, 4), left=(.44, -.32, 1.12), flask=(0, 0, 0))
THROW = lambda body, right, tool, left=(.48, -.18, 1.06), flask=(0, 0, 0): r(body, right=right, tool=tool, left=left, flask=flask)
BACKED = THROW(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-6, 0, -26), 'head': (4, 0, 22)}), (-.42, .02, 1.62), (-28, 0, 0), (.30, -.44, 1.18))
FLUNG = THROW(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (10, 0, 22), 'head': (-10, 0, -16)}), (-.18, -.62, 1.24), (98, 0, 0))
POURED = lambda at, tilt, body=None: r(body or mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -26), 'head': (-6, 0, 20)}), right=(-.50, -.10, 1.02), tool=(60, -12, 0), left=at, flask=(tilt, 0, 0))
BOTH = lambda z, tool, flask, body: r(body, right=(-.24, -.20, z), tool=tool, left=(.26, -.20, z), flask=flask)

ALL = [
    moves.idle(HOLD, sway={'flask': 7}, glance=12, seconds=3.0),
    moves.run(CARRY, sway={'flask': 10, 'rack': 2}, seconds=.6, reach=.8, bob=.04, lean=.5, free_left=False),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, FLUNG), (.42, mix(FLUNG, {'chest': (2, 0, 4)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: a long splash from the flask, underhand.
    moves.act('q', (0, POURED((.16, -.64, 1.20), 118)), (.1, POURED((.06, -.62, 1.42), 150)), (.3, POURED((.10, -.58, 1.34), 96)), (.5, POURED((.32, -.44, 1.14), 20)), (.8, HOLD)),
    # W: the pot itself, overarm, straight as he can.
    moves.act('w', (0, HOLD), (.1, mix(BACKED, {'at': (0, .02, 0), 'chest': (-4, 0, -6)})), (.2, THROW(mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (14, 0, 30), 'head': (-16, 0, -24), 'at': (0, -.05, -.03)}), (-.10, -.68, 1.14), (112, 0, 0))),
              (.4, THROW(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (12, 0, 30), 'head': (-14, 0, -24), 'at': (0, -.05, -.03)}), (-.10, -.64, 1.10), (118, 0, 0))), (.8667, HOLD)),
    # E: tipped out at his own feet; he holds his breath and leans away.
    moves.act('e', (0, POURED((.34, -.46, .92), 150, mix(moves.CROUCH, {'spine': (10, 0, 0), 'chest': (10, 0, -10), 'head': (0, 0, 8)}))), (.12, POURED((.10, -.50, .92), 172, mix(moves.CROUCH, {'spine': (8, 0, 0), 'chest': (8, 0, -22), 'head': (-4, 0, 18)}))),
              (.34, r(mix(moves.BACK, {'spine': (-8, 0, 0), 'chest': (-10, 0, 12), 'head': (-6, 0, 16)}), right=(-.56, -.02, 1.10), tool=(60, -20, 0), left=(.54, -.10, 1.24), flask=(30, 20, 0))), (.8667, HOLD)),
    # R: everything into everything, above his head, and away with it.
    moves.act('r', (0, HOLD), (.233, BOTH(1.76, (40, 26, 0), (0, -40, 0), mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .02)}))),
              (.4, BOTH(1.40, (104, 8, 0), (130, 0, 0), mix(moves.STEP, {'spine': (16, 0, 0), 'chest': (16, 0, 0), 'head': (-20, 0, 0), 'at': (0, -.05, -.03)}))),
              (.62, r(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (12, 0, 0), 'head': (-18, 0, 0)}), right=(-.34, -.56, 1.0), tool=(110, 0, 0), left=(.34, -.54, 1.0), flask=(110, 0, 0))),
              (.9, r(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, 0), 'head': (-4, 0, 0)}), right=(-.54, -.18, 1.16), tool=(50, -24, 0), left=(.54, -.18, 1.16), flask=(0, 24, 0))), (1.4, HOLD)),
    moves.stunned(r({}, right=(-.44, -.22, .84), tool=(130, 0, 0), left=(.42, -.22, .90), flask=(0, 0, 0)), sway={'flask': 16, 'rack': 3}),
    moves.claim((-.46, -.30, .66), r, tool=(82, 0, 0)),
    # Home: one drop of the one into the other, very carefully.
    moves.recall(r({'chest': (4, 0, 0), 'head': (14, 0, 0)}, right=(-.24, -.30, .96), tool=(82, 0, 26), left=(.10, -.54, 1.38), flask=(96, -30, 0)), sway={'flask': 5}),
    moves.death(HOLD, r({}, right=(-.44, -.26, .84), tool=(120, 0, 0), left=(.40, -.24, .90), flask=(20, 0, 0)), r({}, right=(-.42, -.42, 1.10), tool=(70, 0, 0), left=(.34, -.40, 1.0), flask=(40, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Aldous', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .1), ('w', .2), ('e', .12), ('r', .233), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
