"""Sir Grael, the Oathbound (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/grael.py -- <folder for pictures and the game's file> [--film]

A door off its hinges for a shield, bent to a half moon, every vow he swore nailed to it and light behind its keyhole; and
the hammer the nails went in with.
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
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, WOOD
from reach import Reach

STEEL, STEEL_LIGHT, STEEL_DARK, PARCHMENT, WAX, OAK, OAK_DARK = '#9AA0A0', '#B9BFBE', '#5F6568', '#E6DAB8', '#A8642C', '#76583C', '#5A4433'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('shield', (.40, -.17, .80), (.40, -.17, 1.10), 'hand_L')]


def model():
    m = hc.Model(seed=7)
    people.legs(m, STEEL_DARK, STEEL, calf=STEEL, thick=1.2, heel=False)
    for side, s in ((1, '_L'), (-1, '_R')):
        m.upright([(.55, .05, .05, .10 * side, -.03), (.52, .082, .085, .10 * side, -.03), (.46, .082, .085, .10 * side, -.03), (.43, .05, .05, .10 * side, -.03)], 7, STEEL_LIGHT, 'shin' + s, caps=(True, True))
    # Mail to the knee and his side's tabard over it, front and back.
    people.coat(m, STEEL_DARK, STEEL_DARK, IRON, hem=.50, wide=.27, gap=0, folds=14, waist=.185)
    tabard(m)
    people.trunk(m, STEEL, STEEL_LIGHT, front=STEEL_LIGHT, wide=1.22, deep=1.3)
    m.upright([(1.04, .175, .145), (1.10, .20, .175), (1.22, .215, .19), (1.30, .17, .15), (1.35, .10, .10)], 10, lambda band, a: STEEL_LIGHT if from_front(a) < .4 else STEEL, 'chest')
    for side in (1, -1):
        people.arm(m, side, STEEL_DARK, STEEL_LIGHT, STEEL, wide=1.15, bell=1.05, fingers=STEEL_DARK)
        pauldron(m, side)
    people.mantle(m, STEEL_DARK, reach=.31, drop=1.17, segs=16, points=0)
    people.cape(m, STEEL_DARK, hem=.20, width=.42, flare=.44, folds=10)
    helm(m)
    people.belt(m, LEATHER, PEWTER, z=.985)
    pouch(m)
    hammer(m)
    door(m)
    return m


def tabard(m):
    for y, skirt in ((-1, 'skirt_F'), (1, 'skirt_B')):
        cloth = lambda p: {'hips': max(0, min(1, (p.z - .5) / .4)), skirt: max(0, min(1, (.95 - p.z) / .4))}
        m.loft([((0, .175 * y, .98), (.11, 0, 0), (0, .01, 0)), ((0, .235 * y, .72), (.135, 0, 0), (0, .01, 0)), ((0, .265 * y, .56), (.14, 0, 0), (0, .01, 0)), ((0, .27 * y, .50), (.02, 0, 0), (0, .01, 0))], 4, SIDE, cloth, caps=(True, True))


def pauldron(m, side):
    hold = {'chest': .6, 'upper_arm' + ('_L' if side > 0 else '_R'): .4}
    for i, (x, z, size) in enumerate(((.225, 1.335, .125), (.265, 1.275, .118), (.295, 1.215, .10))):
        m.loft([((x * side, 0, z + .065 - .01 * i), (size * .45, 0, 0), (0, size * .7, 0)), (((x + .02) * side, 0, z + .03), (size * .95, 0, 0), (0, size * 1.2, 0)), (((x + .035) * side, 0, z - .035), (size, 0, 0), (0, size * 1.3, 0)),
                (((x + .03) * side, 0, z - .035), (size * .8, 0, 0), (0, size * 1.1, 0))], 9, STEEL_LIGHT if i % 2 == 0 else STEEL, hold, caps=(True, False))


def helm(m):
    m.upright([(1.33, .06, .06), (1.42, .06, .06, 0, -.01)], 8, STEEL_DARK, ['chest', 'head'])
    m.upright([(1.375, .165, .17, 0, -.005), (1.40, .15, .155, 0, -.005), (1.45, .158, .175, 0, -.012), (1.545, .165, .185, 0, -.014), (1.60, .165, .185, 0, -.012), (1.70, .155, .165), (1.80, .11, .115, 0, .01), (1.845, .03, .03, 0, .015)], 12,
              lambda band, a: STEEL_DARK if band == 3 and from_front(a) < 1.2 else STEEL_LIGHT if from_front(a) < .3 or band == 0 else STEEL, 'head', caps=(True, True))
    # Nothing to be seen behind the slit but a light; a door's grille below it.
    m.box((-.056, -.186, 1.573), (.078, .03, .022), LIGHT, 'head', turn=(0, 0, 14))
    m.box((.056, -.186, 1.573), (.078, .03, .022), LIGHT, 'head', turn=(0, 0, -14))
    for x in (-.06, -.03, .03, .06):
        m.box((x, -.178 + abs(x) * .25, 1.475), (.011, .02, .075), STEEL_DARK, 'head')
    m.box((0, -.198, 1.575), (.022, .03, .25), STEEL_LIGHT, 'head')
    # The crest, seen from above: his side's, as a door hinge runs, front to back.
    m.loft([((0, -.16, 1.70), (.014, 0, 0), (0, 0, .03)), ((0, -.12, 1.83), (.022, 0, 0), (0, .02, .06)), ((0, .0, 1.905), (.026, 0, 0), (0, 0, .075)), ((0, .13, 1.85), (.026, 0, 0), (0, .04, .075)), ((0, .22, 1.70), (.024, 0, 0), (0, .06, .05)),
            ((0, .27, 1.55), (.014, 0, 0), (0, .05, .02))], 6, SIDE, 'head', caps=(True, True))


def pouch(m):
    m.box((-.215, -.03, .885), (.085, .14, .13), LEATHER, 'hips', taper=.9)
    m.box((-.215, -.03, .955), (.10, .155, .03), LEATHER_DARK, 'hips')
    for i, y in enumerate((-.075, -.045, -.01, .02)):
        m.tube([(-.215, y, .95), (-.225 + .012 * (i % 2), y - .01, 1.015)], .007, 4, STEEL_LIGHT, 'hips')


def hammer(m):
    m.tube([(X, Y, .60), (X, Y, .64)], .03, 7, IRON, 'tool')
    m.tube([(X, Y, .62), (X, Y, 1.30)], [.022, .02], 7, WOOD, 'tool')
    m.tube([(X, Y, .70), (X, Y, .90)], .027, 7, LEATHER_DARK, 'tool')
    m.box((X, Y, 1.27), (.075, .12, .085), STEEL_DARK, 'tool')
    m.tube([(X, Y - .05, 1.27), (X, Y - .10, 1.27), (X, Y - .11, 1.27), (X, Y - .16, 1.27)], [.035, .035, .056, .056], 8, STEEL_LIGHT, 'tool')
    for x in (-.02, .02):  # the claw a nail is drawn with
        m.tube([(X + x * .6, Y + .05, 1.275), (X + x, Y + .13, 1.255), (X + x * 1.5, Y + .19, 1.20)], [.02, .017, .006], 5, STEEL_DARK, 'tool')


CX, CY, BEND = .36, .11, .52  # the middle of the circle the door is bent to


def on_door(a, z, out=0.0):
    return CX + (BEND + out) * math.sin(a), CY - (BEND + out) * math.cos(a), z


def door(m):
    planks, half = 7, .82
    step = 2 * half / planks
    top = lambda a: 1.48 - .42 * (abs(a) / half) ** 2.2
    for p in range(planks):
        a = -half + (p + .5) * step
        x, y, _ = on_door(a, 0)
        low, high = .17 + .02 * (p % 2), top(a)
        m.box((x, y, (low + high) / 2), (BEND * step * .97, .038, high - low), SIDE if p in (2, 4) else OAK if p % 2 else OAK_DARK, 'shield', turn=(0, 0, math.degrees(a)))
    band = lambda z, wide, tall, out, colour: m.loft([(on_door(-half * wide + 2 * half * wide * i / 10, z, out), (.012 * math.sin(-half * wide + 2 * half * wide * i / 10), -.012 * math.cos(half * wide - 2 * half * wide * i / 10), 0), (0, 0, tall)) for i in range(11)],
                                                     4, colour, 'shield', caps=(True, True))
    for z in (.36, 1.08):
        band(z, 1.02, .042, .028, STEEL)
        for i in range(-3, 4):
            x, y, _ = on_door(i * half / 3.3, z, .045)
            m.box((x, y, z), (.034, .034, .034), STEEL_LIGHT, 'shield', turn=(45, 0, math.degrees(i * half / 3.3)))
    # Its rim: from above it is the half moon he is known by.
    ends = [-half * 1.02 + 2 * half * 1.02 * i / 12 for i in range(13)]
    m.tube([on_door(-half * 1.02, .17)] + [on_door(a, top(max(-half, min(half, a))) + .012) for a in ends] + [on_door(half * 1.02, .17)], .03, 5, STEEL_LIGHT, 'shield')
    # The lock, and what burns behind it.
    x, y, _ = on_door(0, 0, .035)
    m.box((x, y, .74), (.15, .03, .23), IRON, 'shield')
    m.tube([(x, y - .012, .785), (x, y - .022, .785)], .034, 9, LIGHT, 'shield')
    m.box((x, y - .017, .725), (.028, .012, .09), LIGHT, 'shield', taper=.55)
    m.ring((x, y - .045, 1.27), .062, .013, IRON, 'shield', axis=(0, 1, 0))
    m.box((x, y - .015, 1.335), (.05, .05, .04), IRON, 'shield')
    # The vows. One hangs by its last nail.
    for a, z, tall, lean in ((-.56, .72, .26, 5), (-.30, .90, .22, -6), (.32, .60, .28, 4), (.36, .93, .19, -7), (.60, .74, .22, 11), (-.42, .50, .15, -16)):
        x, y, _ = on_door(a, 0, .03)
        turned = (0, lean, math.degrees(a))
        m.box((x, y, z), (.135, .010, tall), PARCHMENT, 'shield', turn=turned)
        for i in range(3):
            m.box((x + .006 * math.sin(a), y - .008 * math.cos(a), z + tall * (.22 - .19 * i)), (.09 - .02 * (i == 2), .006, .010), LEATHER_DARK, 'shield', turn=turned)
        x, y, _ = on_door(a, 0, .045)
        m.box((x, y, z + tall * .42), (.022, .03, .022), STEEL_LIGHT, 'shield')
        m.tube([on_door(a, z - tall * .40, .030), on_door(a, z - tall * .40, .046)], .022, 7, WAX, 'shield')
    m.tube([on_door(-.12, .98, -.03), on_door(0, .88, -.075), on_door(.12, .78, -.03)], .02, 6, LEATHER, 'shield')


r = Reach(EXTRA)
GUARD = (.27, -.24, .84)  # his left palm: the door stands before his left side
HOLD = r({'chest': (1, 0, 0), 'head': (0, 0, -3)}, right=(-.41, -.20, .82), tool=(62, 0, 8), left=GUARD, shield=(0, 0, -6))
CARRY = r({'spine': (9, 0, 0), 'chest': (10, 0, 0)}, right=(-.40, -.20, .90), tool=(40, 0, 0), left=(.28, -.44, .94), shield=(4, 0, -4))
UP = r(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-8, 0, -22), 'head': (4, 0, 16)}), right=(-.36, .02, 1.56), tool=(-34, 0, 0), left=(.34, -.26, .86), shield=(4, 0, 18))
DOWN = r(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (14, 0, 24), 'head': (-12, 0, -18), 'cape': (18, 0, 0)}), right=(-.16, -.56, 1.02), tool=(88, 0, 10), left=(.42, -.08, .86), shield=(0, 0, 40))
SWORN = lambda out: r(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (6, 0, 8), 'head': (0, 0, 14)}), right=(-.02, -.62 - out, 1.02), tool=(80 + 14 * bool(out < .02), 0, 52), left=(.27, -.16, .88), shield=(0, 0, 0))

ALL = [
    moves.idle(HOLD, glance=5),
    moves.run(CARRY, reach=.85, bob=.035, lean=.7, free_left=False),
    moves.act('attack', (0, HOLD), (.167, UP), (.267, DOWN), (.42, mix(DOWN, {'chest': (3, 0, 5)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: the door, put through somebody.
    moves.act('q', (0, r(mix(moves.BACK, {'spine': (4, 0, 0), 'chest': (6, 0, 10)}), right=(-.42, -.10, .90), tool=(40, 0, 0), left=(.22, -.22, .92), shield=(-8, 0, -8))),
              (.1, r(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (16, 0, -26), 'head': (-14, 0, 20), 'cape': (24, 0, 0), 'at': (0, -.10, -.03)}), right=(-.44, .02, .94), tool=(20, 0, 0), left=(.20, -.62, .98), shield=(12, 0, -10))),
              (.3, r(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (16, 0, -24), 'head': (-14, 0, 18), 'cape': (16, 0, 0), 'at': (0, -.08, -.03)}), right=(-.44, .0, .92), tool=(24, 0, 0), left=(.20, -.58, .96), shield=(8, 0, -10))), (.75, HOLD)),
    # W and E: a vow is sworn with a nail; onwards it is two blows, to stand guard he sets the door down before him.
    moves.act('w', (0, SWORN(-.16)), (.08, SWORN(.02)), (.2, SWORN(-.14)), (.29, SWORN(.02)), (.5, SWORN(-.04)), (.85, HOLD)),
    moves.act('e', (0, r(mix(moves.BACK, {'spine': (-4, 0, 0)}), right=(-.42, -.12, .92), tool=(30, 0, 0), left=(.14, -.34, 1.14), shield=(0, 0, -18))),
              (.1, r(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (8, 0, 0), 'head': (-10, 0, 0), 'cape': (16, 0, 0)}), right=(-.44, -.10, .78), tool=(30, 0, 0), left=(.02, -.40, .80), shield=(4, 0, -24))),
              (.42, r(mix(moves.CROUCH, {'spine': (12, 0, 0), 'chest': (8, 0, 0), 'head': (-10, 0, 0), 'cape': (8, 0, 0)}), right=(-.44, -.10, .78), tool=(30, 0, 0), left=(.02, -.40, .80), shield=(4, 0, -24))), (.9, HOLD)),
    # R: three beats of the hammer on his own door.
    moves.act('r', (0, SWORN(-.18)), (.1, r(mix(moves.BACK, {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-8, 0, 0), 'cape': (12, 0, 0), 'at': (0, 0, .02)}), right=(-.34, -.18, 1.80), tool=(-6, 0, 0), left=(.34, -.32, 1.12), shield=(-10, 0, 0))),
              (.4, r(mix(moves.BACK, {'spine': (-7, 0, 0), 'chest': (-12, 0, 0), 'head': (-10, 0, 0), 'cape': (14, 0, 0), 'at': (0, 0, .03)}), right=(-.34, -.18, 1.84), tool=(-10, 0, 0), left=(.36, -.32, 1.16), shield=(-12, 0, 4))),
              (.55, SWORN(.02)), (.68, SWORN(-.14)), (.78, SWORN(.02)), (1.2, HOLD)),
    moves.stunned(r({}, right=(-.40, -.22, .82), tool=(120, 0, 0), left=(.30, -.22, .82), shield=(-14, 0, 0))),
    moves.claim((-.42, -.24, .60), r, tool=(100, 0, 0), left=(.30, -.30, .52), shield=(-14, 0, 6)),
    moves.recall(r({'chest': (6, 0, 0), 'head': (16, 0, 0), 'cape': (4, 0, 0)}, right=(-.06, -.36, 1.12), tool=(4, 0, 0), left=(.30, -.20, .84), shield=(0, 0, 14))),
    moves.death(HOLD, r({}, right=(-.42, -.24, .86), tool=(80, 0, 0), left=(.34, -.24, .84), shield=(-16, 0, 0)), r({}, right=(-.38, -.40, 1.12), tool=(70, 0, 0), left=(.26, -.40, .98), shield=(0, 0, 24))),
]

if __name__ == '__main__':
    rig, body = people.make('Grael', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .1), ('w', .08), ('e', .1), ('r', .4), ('recall', 0), ('stunned', 0), ('claim', 0), ('death', 1.3)])
