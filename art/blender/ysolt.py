"""Ysolt, the Stargazer (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/ysolt.py -- <folder for pictures and the game's file> [--film]

She read the king's stars and told him the day. A brass ring goes round her with five stars set in it, higher behind than
before; it never stands still. She looks at the future through a glass.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Quaternion, Vector

import clips
import hc
import moves
import people
from clips import mix
from hc import FRONT, from_front
from people import IRON, LEATHER, LEATHER_DARK, LIGHT, PEWTER, SIDE, SKIN
from reach import Reach

NIGHT, NIGHT_LIGHT, NIGHT_DARK, BRASS, BRASS_LIGHT, BRASS_DARK, STAR, HAIR, HAIR_DARK = '#4A3F66', '#66588A', '#2A243C', '#A08A5C', '#C3AC78', '#6C5B3A', '#F1E9C6', '#DAD3E4', '#ADA4BF'
X, Y = people.GRIP
MIDDLE, WIDE, STARS = (0, .03, 1.17), .56, 5
AXIS = Vector((0, .42, 1)).normalized()  # leaning back, so it is high behind her and low before
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('ring', MIDDLE, (0, .03, 1.40), 'spine')]


def spin(by):
    """The ring gone round by so many degrees in its own plane; a fifth of a round looks like none."""
    return tuple(math.degrees(a) for a in Quaternion(AXIS, math.radians(by)).to_euler('XYZ'))


def model():
    m = hc.Model(seed=47)
    people.legs(m, NIGHT_DARK, NIGHT_DARK, thick=.86, heel=False)
    robe(m)
    people.trunk(m, NIGHT, NIGHT_LIGHT, front=STAR, wide=.94, deep=.96)
    for side in (1, -1):
        people.arm(m, side, NIGHT, STAR, '#D8B9A6', wide=.92, bell=1.7)
    people.mantle(m, NIGHT_DARK, reach=.325, drop=1.13, segs=20, points=.07)
    people.cape(m, NIGHT_DARK, hem=.30, width=.44, flare=.38, folds=8, rise=lambda a: .06 * abs(math.sin(5 * a)))
    collar(m)
    people.face(m, skin='#D8B9A6', nose=1.05, wide=.95)
    head(m)
    people.belt(m, BRASS_DARK, None)
    astrolabe(m)
    ring(m)
    glass(m)
    return m


def robe(m):
    profile = [(1.0, .118, .10), (.88, .165, .145), (.66, .215, .20), (.40, .28, .27, 0, .01), (.16, .345, .335, 0, .02), (.105, .355, .345, 0, .02), (.11, .33, .32, 0, .02), (.60, .20, .185)]
    m.upright(profile, 20, lambda band, a: BRASS if band == 4 else NIGHT_DARK if band > 4 else (NIGHT_LIGHT if from_front(a) < .35 else NIGHT), hc.skirt_weight,
              shape=lambda i, a: (1 + (.05 * math.cos(10 * a) if 2 <= i <= 6 else 0), 0))
    # Her stars, sewn where the night is darkest.
    for a, z in ((-1.1, .34), (-2.05, .50), (-1.95, .24), (-.75, .56), (-.35, .28), (.5, .42), (2.6, .36), (-2.75, .30), (1.2, .30), (2.0, .52)):
        d = .345 - (z - .16) * .285
        x, y = (d + .012) * math.cos(a), (d + .008) * math.sin(a) + .012
        for turned in (0, 45):
            m.box((x, y, z), (.034, .008, .034) if turned else (.040, .010, .040), STAR, hc.skirt_weight, turn=(8, turned, math.degrees(a) + 90))


def collar(m):
    # It stands up behind her head and is cut like rays.
    m.upright([(1.36, .11, .11, 0, .01), (1.44, .17, .16, 0, .03), (1.56, .225, .20, 0, .05), (1.55, .21, .185, 0, .05), (1.43, .155, .145, 0, .03), (1.37, .10, .10, 0, .01)], 14, lambda band, a: SIDE if band < 2 else BRASS if band == 2 else STAR, 'chest',
              shape=lambda i, a: (1, .07 * (round(a / (math.pi / 14)) % 2) if i in (2, 3) else 0), arc=(.30, math.pi - .30))


def head(m):
    m.upright([(1.70, .125, .13, 0, .0), (1.60, .158, .16, 0, .006), (1.52, .155, .155, 0, .014), (1.47, .125, .125, 0, .02), (1.62, .13, .13)], 14, lambda band, a: HAIR if band != 2 else HAIR_DARK, 'head', arc=(FRONT + .92, FRONT + 2 * math.pi - .92))
    m.upright([(1.655, .152, .156), (1.72, .118, .125, 0, .004), (1.765, .07, .08, 0, .01), (1.775, .01, .01, 0, .01)], 14, HAIR, 'head')
    m.upright([(1.75, .045, .045, 0, .045), (1.785, .082, .082, 0, .055), (1.84, .080, .080, 0, .062), (1.88, .04, .04, 0, .066), (1.885, .01, .01, 0, .066)], 9, lambda band, a: HAIR if band % 2 else HAIR_DARK, 'head')
    for s in (-1, 1):  # two pins through the knot, a star on each
        m.tube([(-.10 * s, .06, 1.79), (.15 * s, .055, 1.885)], .006, 4, BRASS, 'head')
        star(m, (.165 * s, .055, 1.893), .030, 'head', STAR)
    m.upright([(1.652, .156, .160), (1.672, .152, .156)], 14, BRASS, 'head')
    star(m, (0, -.166, 1.665), .030, 'head', LIGHT)


def star(m, at, size, bone, paint):
    """Eight points: two boxes through each other."""
    m.box(at, (size * 1.35, size * .8, size * 1.35), paint, bone)
    m.box(at, (size * 1.35, size * .8, size * 1.35), paint, bone, turn=(0, 45, 0))


def astrolabe(m):
    m.ring((.155, -.115, .86), .055, .010, BRASS_LIGHT, 'hips', axis=(.75, -.66, 0), segs=12)
    m.box((.155, -.115, .86), (.010, .010, .10), BRASS, 'hips', turn=(0, 0, 49))
    m.box((.155, -.115, .86), (.085, .010, .010), BRASS, 'hips', turn=(0, 30, 49))
    m.tube([(.130, -.10, .945), (.150, -.112, .915)], .006, 4, BRASS, 'hips')


def ring(m):
    turned = Vector((0, 0, 1)).rotation_difference(AXIS)
    at = lambda a, out=0.0, up=0.0: Vector(MIDDLE) + turned @ Vector(((WIDE + out) * math.cos(a), (WIDE + out) * math.sin(a), up))
    m.ring(MIDDLE, WIDE, .021, BRASS_LIGHT, 'ring', axis=AXIS, segs=40)
    for i in range(STARS):
        a = 2 * math.pi * i / STARS + .3
        for k in range(3):  # a caged star: three hoops, a light between them
            n = turned @ Vector((math.cos(a + k * 2.094), math.sin(a + k * 2.094), .35))
            m.ring(at(a), .066, .007, BRASS, 'ring', axis=n, segs=8)
        c = at(a)
        m.upright([(c.z - .048, .004, .004, c.x, c.y), (c.z, .040, .040, c.x, c.y), (c.z + .048, .004, .004, c.x, c.y)], 6, LIGHT, 'ring', caps=(True, True))
        for k in range(1, 4):  # and the marks between two of them
            b = a + 2 * math.pi / STARS * k / 4
            m.tube([at(b, 0, -.030), at(b, 0, .030)], .008, 4, BRASS_DARK, 'ring')


def glass(m):
    m.tube([(X, Y, .69), (X, Y, .71)], .034, 8, BRASS_DARK, 'tool')
    m.tube([(X, Y, .71), (X, Y, .87)], .026, 8, LEATHER_DARK, 'tool')
    m.tube([(X, Y, .87), (X, Y, .885)], .038, 8, BRASS_LIGHT, 'tool')
    m.tube([(X, Y, .885), (X, Y, 1.02)], .033, 8, BRASS, 'tool')
    m.tube([(X, Y, 1.02), (X, Y, 1.035)], .046, 8, BRASS_LIGHT, 'tool')
    m.tube([(X, Y, 1.035), (X, Y, 1.17), (X, Y, 1.18)], [.040, .042, .054], 8, BRASS, 'tool')
    m.tube([(X, Y, 1.18), (X, Y, 1.188)], .040, 8, LIGHT, 'tool')


r = Reach(EXTRA)
HOLD = r({'chest': (-1, 0, 0), 'head': (-8, 0, 0)}, right=(-.30, -.32, 1.08), tool=(40, 20, 0), left=(.30, -.30, 1.06))
CARRY = r({'spine': (6, 0, 0), 'chest': (6, 0, 0)}, right=(-.36, -.24, 1.04), tool=(50, 0, 0), left=(.36, -.16, .98))
TOLD = lambda body, right, tool, left, by: mix(r(body, right=right, tool=tool, left=left), {'ring': spin(by)})
BACKED = TOLD(mix(moves.BACK, {'spine': (-4, 0, 0), 'chest': (-6, 0, -20), 'head': (-4, 0, 16)}), (-.38, -.10, 1.46), (-20, 0, 0), (.28, -.40, 1.20), -20)
THROWN = TOLD(mix(moves.STEP, {'spine': (6, 0, 0), 'chest': (6, 0, 18), 'head': (-8, 0, -14)}), (-.14, -.62, 1.34), (92, 0, 0), (.42, -.10, 1.06), 36)
UP = {'spine': (-6, 0, 0), 'chest': (-10, 0, 0), 'head': (-20, 0, 0), 'cape': (8, 0, 0), 'at': (0, 0, .02)}
OPEN = lambda by, far=0.0: TOLD(mix(UP, {'spine': (3, 0, 0), 'chest': (6, 0, 0), 'head': (10, 0, 0)}), (-.62 - far, -.18, 1.30), (30, -70, 0), (.62 + far, -.18, 1.30), by)


def going(made, rounds):
    """A loop in which the ring goes on instead of coming back: by whole fifths of a round, and so it ends as it began."""
    def one(rig):
        action = made(rig)
        bone, last, steps = rig.pose.bones['ring'], None, 8
        for i in range(steps + 1):
            hc.turn(rig, 'ring', *spin(360 / STARS * rounds * i / steps))
            q = bone.rotation_quaternion
            if last is not None and q.dot(last) < 0:
                bone.rotation_quaternion = q = -q
            last = q.copy()
            bone.keyframe_insert('rotation_quaternion', frame=round(action.frame_end * i / steps))
        return action
    return one


ALL = [
    going(moves.idle(HOLD, glance=14, seconds=3.2), 1),
    going(moves.run(CARRY, seconds=.6, reach=.8, bob=.025, lean=.55), 1),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, THROWN), (.42, mix(THROWN, {'chest': (0, 0, 2)})), (.75, HOLD), (1.0667, HOLD)),
    # Q: a star taken down from where it hung.
    moves.act('q', (0, TOLD(UP, (-.34, -.22, 1.02), (40, 0, 0), (.20, -.26, 1.82), 0)), (.12, TOLD(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -12), 'head': (-4, 0, 8)}), (-.40, -.14, 1.04), (40, 0, 0), (.14, -.62, 1.04), 50)),
              (.36, TOLD(mix(moves.STEP, {'spine': (10, 0, 0), 'chest': (8, 0, -12), 'head': (-4, 0, 8)}), (-.40, -.14, 1.04), (40, 0, 0), (.14, -.60, 1.02), 62)), (.75, mix(HOLD, {'ring': spin(72)}))),
    # W: the glass to her eye, the other hand on who it is about.
    moves.act('w', (0, TOLD({'chest': (0, 0, 8), 'head': (4, 0, -4)}, (-.07, -.34, 1.52), (88, 0, 0), (.32, -.34, 1.12), 0)), (.12, TOLD({'chest': (2, 0, -8), 'head': (4, 0, 6)}, (-.07, -.36, 1.53), (90, 0, 0), (.18, -.62, 1.34), 18)),
              (.5, TOLD({'chest': (2, 0, -8), 'head': (4, 0, 6)}, (-.07, -.36, 1.53), (90, 0, 0), (.18, -.61, 1.36), 44)), (.95, mix(HOLD, {'ring': spin(72)}))),
    # E: the ring thrown round, and the wind goes with it.
    moves.act('e', (0, OPEN(0, -.10)), (.08, OPEN(60)), (.2, OPEN(150, .02)), (.36, OPEN(250, .02)), (.55, OPEN(320)), (.95, mix(HOLD, {'ring': spin(360)}))),
    # R: everything overhead brought into one line, and three times it answers.
    moves.act('r', (0, HOLD), (.3, TOLD(UP, (-.48, -.14, 1.72), (-10, -30, 0), (.48, -.14, 1.72), 50)), (.5, TOLD(mix(UP, {'at': (0, 0, .02)}), (-.05, -.26, 1.84), (0, 0, 0), (.07, -.26, 1.78), 130)),
              (.9, TOLD(UP, (-.05, -.28, 1.88), (0, 0, 0), (.07, -.28, 1.82), 230)), (1.3, TOLD(UP, (-.05, -.27, 1.85), (0, 0, 0), (.07, -.27, 1.79), 310)), (1.8, mix(HOLD, {'ring': spin(360)}))),
    moves.stunned(r({}, right=(-.40, -.20, .82), tool=(140, 0, 0), left=(.36, -.18, .84)), sway={'ring': 12}),
    going(moves.claim((-.36, -.28, .66), r, tool=(70, 0, 0)), 1),
    going(moves.recall(TOLD({'chest': (-6, 0, 0), 'head': (-14, 0, 0)}, (-.05, -.36, 1.62), (52, 0, 0), (.09, -.44, 1.70), 0)), 2),
    moves.death(HOLD, r({}, right=(-.40, -.24, .84), tool=(120, 0, 0), left=(.34, -.20, .84)), mix(r({}, right=(-.40, -.40, 1.10), tool=(60, 0, 0), left=(.30, -.38, 1.0)), {'ring': (0, 18, 0)})),
]

if __name__ == '__main__':
    rig, body = people.make('Ysolt', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .15), ('attack', .167), ('attack', .267), ('q', .12), ('w', .12), ('e', .08), ('r', .3), ('r', .5), ('recall', 0), ('claim', 0), ('death', 1.3)])
