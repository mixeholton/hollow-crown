"""The Belly of the Duke of Nowhere (docs/THEME.md §4, art/blender/duke.py): the middle of the coat, and what it is filled with.

    blender --background --factory-startup --python art/blender/duke_belly.py -- <folder for pictures and the game's file> [--film]

It buttons round somebody much larger. So it eats for that, and until then there is a cushion in it.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goblins
import hc
import people
from clips import mix
from duke import BRASS, LINEN, RAG, VELVET, VELVET_DARK, VELVET_LIGHT, gang, poser
from hc import FRONT, from_front
from people import IRON, PEWTER, SIDE, WOOD

SKIN, SKIN_LIGHT, SKIN_DARK, NAIL, BROTH, CUSHION = '#8C9A5E', '#B0B984', '#444A2C', '#C9BE98', '#A8683A', '#B89A66'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('paunch', (0, -.040, 1.080), (0, -.260, .980), 'spine')] + goblins.EARS


def model():
    m = hc.Model(seed=323)
    people.legs(m, RAG, SKIN, thick=.92, heel=False)
    goblins.feet(m, SKIN, NAIL, long=.92, thick=1.0)
    people.trunk(m, VELVET, VELVET_LIGHT, front=LINEN, wide=1.30, deep=1.25)
    middle(m)
    for side in (1, -1):  # no sleeves left for it: its shirt's
        people.arm(m, side, LINEN, SIDE, SKIN, wide=1.10, bell=1.0, bare=SKIN, top=.72)
    # A napkin as large as a tablecloth, tied behind: their side's colour.
    people.mantle(m, VELVET_DARK, reach=.345, drop=1.165, segs=20, points=.03)
    m.loft([((0, -.215, 1.250), (.150, 0, 0), (0, .016, 0)), ((0, -.312, 1.150), (.170, 0, 0), (0, .016, 0)), ((0, -.376, 1.060), (.120, 0, 0), (0, .014, 0)), ((0, -.378, 1.010), (.030, 0, 0), (0, .010, 0))], 8, SIDE, ['chest', 'paunch', 'paunch', 'paunch'], caps=(True, True))
    for s in (-1, 1):
        m.loft([((0, .150, 1.330), (.020, 0, 0), (0, .020, 0)), ((.070 * s, .190, 1.360), (.050, 0, .010), (0, .020, 0)), ((.150 * s, .215, 1.400 - .02 * s), (.030, 0, .040), (0, .012, 0))], 6, SIDE, 'chest', caps=(True, True))
    goblins.head(m, SKIN, SKIN_LIGHT, SKIN_DARK, wide=1.16, nose=.85, ear=.86, droop=.42, grin=1.3)
    pot(m)
    ladle(m)
    return m


def middle(m):
    """The coat from the armpits to the hips, and it all but meets in front."""
    cloth = lambda band, a: VELVET_LIGHT if from_front(a) < .34 else VELVET
    m.upright([(1.250, .185, .150, 0, -.010), (1.180, .250, .240, 0, -.040), (1.060, .292, .300, 0, -.060), (.940, .286, .290, 0, -.050), (.840, .250, .230, 0, -.020), (.830, .200, .180, 0, -.010)], 16, cloth,
              lambda p: {'paunch': max(0, min(1, (-p.y + .02) / .16)), 'spine' if p.z > 1.0 else 'hips': 1 - max(0, min(1, (-p.y + .02) / .16))})
    for k, z in enumerate((.990, .900, .840)):  # one button gave up already
        y = -(.352, .322, .252)[k]
        if k != 1:
            m.loft([((.052, y - .006, z), (.034, 0, 0), (0, 0, .034)), ((.052, y - .026, z), (.030, 0, 0), (0, 0, .030))], 9, BRASS, 'paunch', caps=(True, True))
        else:
            m.loft([((0, y + .010, z), (.040, 0, 0), (0, 0, .034)), ((0, y - .022, z), (.022, 0, 0), (0, 0, .022))], 7, CUSHION, 'paunch', caps=(True, True))  # what looks out there is the cushion
    # Cut off below with a kitchen knife.
    people.coat(m, VELVET, SIDE, VELVET_DARK, hem=.600, wide=.335, gap=.34, folds=9, waist=.262, torn=lambda a: .035 * math.sin(a * 7))
    m.upright([(.905, .272, .262, 0, -.020), (.912, .290, .286, 0, -.024), (.962, .294, .292, 0, -.030), (.968, .270, .268, 0, -.030)], 16, SIDE, 'hips')


def pot(m):
    # The kettle it brings along, on its head, where the hands stay free.
    m.upright([(1.690, .212, .200, 0, .016), (1.704, .232, .220, 0, .016), (1.722, .226, .214, 0, .016), (1.790, .222, .210, 0, .020), (1.880, .186, .178, 0, .028), (1.925, .110, .106, 0, .034), (1.935, .010, .010, 0, .036)], 14,
              lambda band, a: PEWTER if band < 2 else IRON if round(a * 1.9) % 5 else PEWTER, 'head')
    for s in (-1, 1):
        m.ring((.236 * s, .016, 1.755), .036, .010, IRON, 'head', axis=(0, 1, 0), segs=8)
    m.tube([(-.140, -.160, 1.790), (-.130, -.176, 1.740), (-.128, -.184, 1.700)], [.012, .016, .006], 5, BROTH, 'head')


def ladle(m):
    m.tube([(X, Y, .560), (X, Y, .600), (X, Y, .800), (X, Y, 1.360)], [.018, .026, .024, .020], 7, WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, .985), (X, Y, 1.085)], .034, 7, SIDE, 'tool')
    m.tube([(X, Y, 1.340), (X, Y - .010, 1.400), (X, Y - .040, 1.440)], [.022, .024, .026], 6, IRON, 'tool')
    m.loft([((X, Y - .030, 1.500), (.092, 0, 0), (0, 0, .092)), ((X, Y - .070, 1.500), (.098, 0, 0), (0, 0, .098)), ((X, Y - .066, 1.500), (.078, 0, 0), (0, 0, .078)), ((X, Y - .020, 1.500), (.060, 0, 0), (0, 0, .060))], 10, lambda band, a: IRON if band != 2 else PEWTER, 'tool', caps=(False, True))
    m.loft([((X, Y - .030, 1.500), (.092, 0, 0), (0, 0, .092)), ((X, Y + .020, 1.500), (.070, 0, 0), (0, 0, .070)), ((X, Y + .044, 1.500), (.020, 0, 0), (0, 0, .020))], 10, IRON, 'tool', caps=(False, True))


P = poser(EXTRA, lambda by: {'paunch': (by * .8, 0, 0)})
FULL = mix(goblins.STOOP, {'spine': (-20, 0, 0), 'chest': (-8, 0, 0), 'head': (8, 0, 0), 'thigh_L': (0, -6, 0), 'thigh_R': (0, 6, 0)})
ALL = gang(P, P(FULL, (-.54, -.20, .98), (12, -6, 0), (.42, -.24, 1.00), (0, 0, 0)), idle=2.8, run=14 / 30, glance=10, sway=('paunch',))

if __name__ == '__main__':
    rig, body = people.make('Duke_Belly', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('attack', .167), ('attack', .267), ('q', .1667), ('e', .1333), ('r', .4), ('death', 1.3)], unit='body.duke_belly')
