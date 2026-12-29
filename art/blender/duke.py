"""The Duke of Nowhere (docs/THEME.md §4): this is the Head, who does the talking; duke_belly.py and duke_boots.py are under it.

    blender --background --factory-startup --python art/blender/duke.py -- <folder for pictures and the game's file> [--film]

Three goblins found a duke's coat in the ruins of the wardrobe. One of them alone it would not keep warm; all three in it
were bowed to by a sentry, and they have not looked back since.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goblins
import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, PEWTER, SIDE
from reach import Reach

SKIN, SKIN_LIGHT, SKIN_DARK, NAIL = '#7F9468', '#A3B287', '#3A4430', '#C9BE98'
VELVET, VELVET_LIGHT, VELVET_DARK, FUR, FUR_SPOT, LINEN, RAG, BRASS, CANE, IVORY = '#5C2F4E', '#7D4669', '#371B30', '#E6DEC8', '#38322E', '#DCD2BA', '#8A7C62', '#A88848', '#3E2C22', '#E9E0C6'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('hat', (0, .010, 1.735), (0, .020, 2.05), 'head')] + goblins.EARS


def coat_top(m, chain=True):
    """The upper third of a very large coat: shoulders that stand out past his own, a collar of ermine, and the rest dragged behind."""
    people.mantle(m, VELVET_DARK, reach=.415, drop=1.085, segs=20, points=.03)
    people.mantle(m, VELVET_DARK, reach=.350, drop=1.185, segs=20, points=.0, colour=VELVET)
    spots = lambda band, a: FUR_SPOT if band == 1 and round(a * 3.2) % 3 == 0 else FUR
    m.upright([(1.305, .235, .180), (1.320, .262, .205), (1.365, .245, .192, 0, .006), (1.400, .180, .150, 0, .010), (1.392, .110, .100, 0, .008)], 20, spots, people.arms_too)
    if chain:
        for k in range(9):
            a = FRONT + (k - 4) * .30
            m.ring((.262 * math.cos(a), .218 * math.sin(a) - .012, 1.262 - .075 * math.cos((k - 4) * .34)), .026, .009, PEWTER, 'chest', axis=(math.cos(a), math.sin(a), .5), segs=6)
        m.box((0, -.256, 1.150), (.074, .022, .088), BRASS, 'chest', turn=(8, 45, 0))


def model():
    m = hc.Model(seed=321)
    people.legs(m, RAG, SKIN, thick=.78, heel=False)
    goblins.feet(m, SKIN, NAIL)
    people.trunk(m, LINEN, VELVET_LIGHT, front=LINEN, wide=.98, deep=1.0)
    people.cape(m, VELVET_LIGHT, hem=.120, width=.30, flare=.54, folds=11, around=1.1)
    for side in (1, -1):  # sleeves a duke's arms would have filled
        people.arm(m, side, VELVET, SIDE, SKIN, wide=1.10, bell=1.55)
    people.belt(m, RAG, None)
    m.upright([(1.000, .150, .128), (.930, .176, .156), (.800, .190, .180, 0, .010), (.700, .205, .200, 0, .014), (.690, .180, .178, 0, .014)], 14, lambda band, a: LINEN if round(a * 2) % 2 else IVORY, hc.skirt_weight, shape=lambda i, a: (1, .045 * math.cos(5 * a) if i > 2 else 0))
    coat_top(m)
    goblins.head(m, SKIN, SKIN_LIGHT, SKIN_DARK, nose=1.15, ear=1.05)
    # His chin up over a ruff, and one round glass in one eye.
    m.ring((.082, -.190, 1.610), .040, .008, BRASS, 'head', axis=(.2, -1, .1), segs=10)
    m.tube([(.118, -.182, 1.600), (.150, -.170, 1.500), (.130, -.200, 1.390), (.080, -.232, 1.320)], .005, 3, PEWTER, 'head')
    hat(m)
    cane(m)
    return m


def hat(m):
    # A duke's bonnet, which has been sat on, with the coronet that belongs round it bent out of pewter spoons.
    m.upright([(1.722, .188, .178, 0, .010), (1.744, .206, .196, 0, .010), (1.772, .202, .192, 0, .010), (1.784, .180, .172, 0, .010)], 16, lambda band, a: FUR_SPOT if band == 1 and round(a * 2.6) % 3 == 0 else FUR, 'hat')
    m.upright([(1.775, .172, .164, 0, .010), (1.850, .228, .214, 0, .026), (1.905, .214, .204, 0, .050), (1.940, .130, .126, 0, .076), (1.946, .010, .010, 0, .080)], 14, lambda band, a: VELVET_LIGHT if round(a * 2.2) % 2 else VELVET, 'hat')
    for k in range(7):
        a = 2 * math.pi * k / 7 + .22
        x, y = .206 * math.cos(a), .010 + .196 * math.sin(a)
        m.tube([(x, y, 1.770), (x * 1.05, y * 1.05, 1.840)], [.012, .009], 5, PEWTER, 'hat')
        m.loft([((x * 1.05, y * 1.05, 1.836), (.010, 0, 0), (0, .010, 0)), ((x * 1.08, y * 1.08, 1.866), (.024, 0, 0), (0, .024, 0)), ((x * 1.09, y * 1.09, 1.900), (.006, 0, 0), (0, .006, 0))], 6, PEWTER, 'hat', caps=(True, True))
    m.tube([(.150, .040, 1.880), (.240, .110, 1.980), (.330, .200, 1.985), (.390, .270, 1.900)], [.012, .034, .040, .008], 6, SIDE, 'hat')


def cane(m):
    # What a duke leans on, as long as this one is.
    m.tube([(X, Y, .215), (X, Y, .260), (X, Y, .800), (X, Y, 1.300)], [.016, .022, .024, .028], 7, lambda band, a: IRON if band < 1 else CANE, 'tool', caps=(True, True))
    m.tube([(X, Y, .980), (X, Y, 1.090)], .036, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.285), (X, Y, 1.330)], [.042, .046], 8, BRASS, 'tool')
    m.upright([(1.325, .040, .040, X, Y), (1.360, .074, .074, X, Y), (1.415, .084, .084, X, Y), (1.465, .058, .058, X, Y), (1.482, .010, .010, X, Y)], 10, IVORY, 'tool', caps=(True, True))


STOOP, SCUTTLE, ears = goblins.STOOP, goblins.SCUTTLE, goblins.ears


def poser(extra, own=lambda more: {}):
    """How one of them is put: the hands and the tool, the ears, and what else swings on it (`own`)."""
    r = Reach(extra)

    def P(body, right, tool, left=None, ear=(0, 0, 0), hat=0, **more):
        return mix(r(body, right=right, tool=tool, left=left, **more), ears(*ear), own(hat))
    P.reach = r
    return P


def gang(P, stand, idle=2.4, run=13 / 30, glance=20, sway=('hat',)):
    """Everything the three do, each with what it holds: they move as one, or try to. `stand` is how it stands."""
    HOLD = stand
    CARRY = P(SCUTTLE, (-.50, -.20, .98), (58, -14, 0), (.36, -.30, 1.02), (30, 0, 0), hat=-6)
    BLOW = lambda chest, right, tool, low=0, ear=(20, 0, 0): P(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (8, 0, chest), 'head': (-16, 0, -chest * .8), 'at': (0, 0, low)}), right, tool, (.46, -.04, 1.06), ear, hat=6)
    PILE = {'spine': (22, 0, 0), 'chest': (18, 0, 0), 'head': (-34, 0, 0), 'thigh_L': (-60, -8, 0), 'shin_L': (70, 0, 0), 'thigh_R': (22, 8, 0), 'shin_R': (58, 0, 0), 'cape': (38, 0, 0), 'at': (0, 0, .06)}
    TALL = {'spine': (-10, 0, 0), 'chest': (-12, 0, 0), 'head': (-2, 0, 0), 'at': (0, 0, .05), 'cape': (24, 0, 0)}

    return [
        moves.idle(HOLD, glance=glance, seconds=idle, veer={'ear_L': 12, 'ear_R': 8}, sway={b: 2 for b in sway}),
        moves.run(CARRY, seconds=run, lean=1.0, reach=1.15, bob=.06, free_left=False, sway={'ear_L': 10, 'ear_R': 10, **{b: 5 for b in sway}}),
        moves.act('attack', (0, HOLD), (.167, BLOW(-34, (-.50, .02, 1.34), (-44, -20, 0), .04)), (.267, BLOW(24, (-.14, -.60, 1.02), (82, 0, 10), 0, (-10, 0, 0))), (.4, BLOW(36, (.04, -.52, .88), (102, 0, 34))), (.72, mix(HOLD, {b: (-5, 0, 0) for b in sway})), (1.0667, HOLD)),
        # Q: round at the height of everybody's ankles.
        moves.act('q', (0, HOLD), (.0833, P(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (10, 0, -50), 'head': (-20, 0, 40)}), (-.52, .06, .62), (74, 0, -80), (.42, -.20, .66), (30, 0, 0))),
                  (.1667, P(mix(moves.CROUCH, {'spine': (28, 0, 0), 'chest': (10, 0, 10), 'head': (-26, 0, -6)}), (-.20, -.56, .42), (88, 0, 4), (.46, .06, .72), (-10, 0, 0))),
                  (.3, P(mix(moves.CROUCH, {'spine': (24, 0, 0), 'chest': (8, 0, 44), 'head': (-22, 0, -30)}), (.08, -.46, .46), (88, 0, 66), (.48, .08, .80), (16, 0, 0))), (.7333, HOLD)),
        # W: under him, and out behind.
        moves.act('w', (0, P(PILE, (-.44, -.34, .92), (88, -10, 0), (.40, -.42, 1.00), (50, 0, 0), hat=-10)), (.1333, P(mix(moves.CROUCH, {'spine': (22, 0, 0), 'head': (-26, 0, 0)}), (-.44, -.30, .74), (92, -10, 0), (.40, -.38, .70), (44, 0, 0))),
                  (.3333, P(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (0, 0, -30), 'head': (-4, 0, 34)}), (-.50, -.10, 1.10), (20, -20, 0), (.44, -.20, 1.0), (-14, 0, 8))), (.6667, HOLD)),
        # E: off with all the buttons.
        moves.act('e', (0, P(mix(STOOP, {'spine': (6, 0, 0)}), (-.18, -.34, 1.10), (30, 0, 40), (.10, -.32, 1.08), (20, 0, 0))), (.1333, P(mix(TALL, moves.BACK), (-.60, -.22, 1.20), (20, -40, 0), (.62, -.18, 1.22), (-20, 0, 16), hat=-8)),
                  (.3, P(mix(STOOP, {'chest': (0, 0, 14)}), (-.56, -.20, 1.02), (20, -20, 0), (.52, -.24, 1.02), (16, 0, 0), hat=6)), (.7333, HOLD)),
        # R: get in.
        moves.act('r', (0, P(mix(STOOP, {'spine': (8, 0, 0)}), (-.46, -.26, 1.30), (0, 0, 0), (.44, -.26, 1.30), (0, 0, 14))), (.2333, P(mix(moves.CROUCH, {'spine': (16, 0, 0), 'head': (-10, 0, 0), 'at': (0, 0, .02)}), (-.44, -.34, .72), (30, 0, 0), (.40, -.38, .74), (40, 0, 0), hat=-10)),
                  (.4, P(TALL, (-.56, -.26, 1.50), (0, -14, 0), (.56, -.22, 1.46), (-20, 0, 18), hat=-12)), (.7667, P(mix(TALL, {'at': (0, 0, -.02)}), (-.54, -.32, 1.20), (2, -8, 0), (.50, -.20, 1.16), (0, 0, 8), hat=4)), (1.2667, HOLD)),
        moves.stunned(P({}, (-.44, -.22, .84), (30, 0, 0), (.38, -.20, .86), (30, 30, 0)), sway={'ear_L': 16, 'ear_R': 12, **{b: 8 for b in sway}}),
        moves.claim((-.46, -.36, .78), P.reach, tool=(24, -8, 0)),
        # Home: he waits to be bowed to.
        moves.recall(P(mix(TALL, {'head': (-8, 0, 12), 'cape': (-20, 0, 0)}), (-.54, -.28, 1.00), (2, -4, 0), (.34, -.40, 1.22), (0, 0, 10)), sway={'ear_L': 6, 'ear_R': 6, **{b: 3 for b in sway}}),
        moves.death(HOLD, P({}, (-.42, -.30, .80), (40, 0, 0), (.36, -.24, .84), (40, 0, 0), hat=-10), P({}, (-.42, -.42, 1.04), (74, 0, 0), (.34, -.40, 1.0), (50, 0, 0), hat=-24)),
    ]


P = poser(EXTRA, lambda by: {'hat': (by, 0, 0)})
PROUD = mix(STOOP, {'spine': (-12, 0, 0), 'chest': (-10, 0, -8), 'head': (8, 0, 8), 'at': (0, 0, .02)})
ALL = gang(P, P(PROUD, (-.52, -.30, .96), (4, -4, 0), (.30, -.24, .98), (0, 6, 0)))

if __name__ == '__main__':
    rig, body = people.make('Duke', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1), ('attack', .167), ('attack', .267), ('q', .1667), ('w', 0), ('e', .1333), ('r', .2333), ('r', .4), ('recall', 0), ('claim', 0), ('death', 1.3)])
