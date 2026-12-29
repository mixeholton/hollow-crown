"""The Boots of the Duke of Nowhere (docs/THEME.md §4, art/blender/duke.py): the bottom of the coat, and the only one of them who works.

    blender --background --factory-startup --python art/blender/duke_boots.py -- <folder for pictures and the game's file> [--film]

He carries the other two. They came with the boots, and the boots he would not give back.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import goblins
import hc
import people
from clips import mix
from duke import BRASS, RAG, VELVET, VELVET_DARK, VELVET_LIGHT, gang, poser
from hc import FRONT
from people import IRON, LEATHER, PEWTER, SIDE, WOOD

SKIN, SKIN_LIGHT, SKIN_DARK, BOOT, BOOT_LIGHT, BOOT_DARK, HAIR, SHIRT = '#6E8A74', '#94AE96', '#30423A', '#5E3A24', '#8A5C38', '#38241A', '#2C2A26', '#9A8E70'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('tuft', (0, .010, 1.780), (0, .060, 1.960), 'head')] + goblins.EARS


def model():
    m = hc.Model(seed=325)
    boots(m)
    people.trunk(m, SHIRT, RAG, front=SKIN_LIGHT, wide=.94, deep=.94)
    for side in (1, -1):
        people.arm(m, side, SHIRT, SHIRT, SKIN, wide=.96, bare=SKIN, top=.70)
    # The tails of the coat, up to his neck; the braces that hold up the boots; a neckerchief.
    people.cape(m, VELVET_DARK, hem=.250, width=.42, flare=.44, folds=9, around=1.0)
    people.coat(m, VELVET, SIDE, VELVET_DARK, hem=.430, wide=.330, gap=.86, folds=9, waist=.185)
    for s in (-1, 1):
        for y in (-1, 1):
            m.tube([(.115 * s, .098 * y, 1.335), (.128 * s, .134 * y, 1.200), (.134 * s, .124 * y, 1.040), (.130 * s, .100 * y, .900)], .018, 4, LEATHER, ['chest', 'chest', 'spine', 'hips'])
    people.mantle(m, VELVET_DARK, reach=.300, drop=1.190, segs=18, points=.05)
    m.upright([(1.330, .122, .116), (1.352, .146, .140), (1.392, .138, .132), (1.402, .100, .098)], 12, SIDE, 'chest')
    people.belt(m, LEATHER, BRASS)
    goblins.head(m, SKIN, SKIN_LIGHT, SKIN_DARK, wide=.94, nose=1.45, ear=1.25, droop=.10, grin=.8)
    for k in range(5):  # all the hair he has
        a = (k - 2) * .5
        m.tube([(.030 * math.sin(a), .012, 1.775), (.070 * math.sin(a), .030, 1.880), (.140 * math.sin(a), .080 + .020 * abs(k - 2), 1.960 - .012 * k)], [.016, .013, .003], 4, HAIR, 'tuft')
    horn(m)
    return m


def boots(m):
    """A dragoon's, to the hips of somebody this size; he stands in them as in two barrels."""
    people.legs(m, RAG, BOOT_DARK, thick=.80, heel=False)
    for side, s in ((1, '_L'), (-1, '_R')):
        x, thigh, shin, foot = .105 * side, 'thigh' + s, 'shin' + s, 'foot' + s
        m.upright([(.780, .118, .124, x, -.006), (.800, .138, .146, x, -.006), (.700, .142, .150, x, -.008), (.640, .118, .126, x, -.008), (.560, .098, .104, x, -.010), (.440, .096, .104, x, .000), (.260, .090, .100, x, .010), (.110, .080, .096, x, .014), (.040, .084, .104, x, .010)], 11,
                  lambda band, a: SIDE if band == 0 else BOOT_LIGHT if band == 1 else BOOT, [thigh, thigh, thigh, thigh, {thigh: .5, shin: .5}, shin, shin, shin, foot])
        m.loft([((x, .110, .070), (.082, 0, 0), (0, 0, .070)), ((x, .000, .085), (.092, 0, 0), (0, 0, .085)), ((x, -.140, .066), (.096, 0, 0), (0, 0, .066)), ((x, -.250, .058), (.082, 0, 0), (0, 0, .054)), ((x, -.300, .056), (.040, 0, 0), (0, 0, .034))], 9,
               lambda band, a: BOOT_DARK if math.sin(a) < -.6 else BOOT, foot, caps=(True, True))
        m.box((x, .100, .022), (.140, .100, .044), BOOT_DARK, foot)
        m.ring((x, .125, .150), .034, .009, PEWTER, foot, axis=(1, 0, 0), segs=8)  # a spur, for a horse he has not got
        m.tube([(x, .100, .150), (x, .062, .150)], .010, 4, PEWTER, foot)
        m.box((x, -.108, .190), (.050, .022, .044), BRASS, shin)


def horn(m):
    # A shoehorn as long as himself: nobody gets into such boots without one.
    m.tube([(X, Y, .300), (X, Y, .340), (X, Y, .800), (X, Y, 1.200)], [.018, .028, .025, .024], 7, lambda band, a: IRON if band < 1 else WOOD, 'tool', caps=(True, True))
    m.tube([(X, Y, .980), (X, Y, 1.090)], .036, 7, SIDE, 'tool')
    blade = [(1.180, .030, .022, 0), (1.260, .052, .018, -.008), (1.380, .078, .016, -.020), (1.500, .084, .016, -.028), (1.570, .060, .014, -.040), (1.590, .020, .008, -.046)]
    m.loft([((X, Y + dy, z), (wide, 0, 0), (0, thick, 0)) for z, wide, thick, dy in blade], 8, lambda band, a: PEWTER if math.sin(a) < 0 else IRON, 'tool', caps=(True, True))


P = poser(EXTRA, lambda by: {'tuft': (by * 1.5, 0, 0)})
PATIENT = mix(goblins.STOOP, {'thigh_L': (0, -8, 0), 'thigh_R': (0, 8, 0), 'chest': (4, 0, 6), 'head': (4, 0, -6)})
ALL = gang(P, P(PATIENT, (-.52, -.30, .98), (6, -4, 0), (.36, -.20, .94), (10, 0, 0)), idle=2.2, run=12 / 30, glance=24, sway=('tuft',))

if __name__ == '__main__':
    rig, body = people.make('Duke_Boots', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('attack', .167), ('attack', .267), ('q', .1667), ('e', .1333), ('r', .4), ('death', 1.3)], unit='body.duke_boots')
