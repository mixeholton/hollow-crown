"""Maud, the Ratcatcher (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/maud.py -- <folder for pictures and the game's file> [--film]

There were never fewer rats in the palace than when they were hers. A sack on her back that is not quite still, one that
never went in it on the brim of her hat, a knife she wipes on what she lays out for them, and a cage with a candle for bait.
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

MOSS, MOSS_LIGHT, MOSS_DARK, SACK, SACK_LIGHT, SACK_DARK, FELT, FELT_DARK, FUR, FUR_DARK, PINK, TAINT, HAIR = \
    '#5E6242', '#7E835C', '#3B3E2A', '#9A8672', '#B8A48E', '#6F5F50', '#5A4A3E', '#3C312A', '#7A6B5E', '#54483F', '#C99A8C', '#9BAA4A', '#6E4A34'
X, Y = people.GRIP
EXTRA = [('tool', (X, Y, .80), (X, Y, 1.10), 'hand_R'), ('cage', (-X, Y, .80), (-X, Y, .50), 'hand_L'), ('sack', (0, .19, 1.30), (0, .36, .90), 'chest'), ('catch', (.17, .02, .93), (.19, .02, .55), 'hips')]


def model():
    m = hc.Model(seed=73)
    people.legs(m, MOSS_DARK, LEATHER_DARK, calf=LEATHER, thick=.92)
    torn = lambda a: .07 if int((a + 10) * 5) % 2 else -.02
    people.coat(m, MOSS, MOSS_DARK, MOSS_DARK, hem=.50, wide=.27, gap=.34, folds=7, waist=.160, torn=torn)
    people.trunk(m, MOSS, MOSS_LIGHT, front=SACK_LIGHT, wide=.94, deep=.98)
    for side in (1, -1):
        people.arm(m, side, MOSS, LEATHER, LEATHER, wide=.94, bell=.9, fingers=SKIN)
    people.cape(m, MOSS_DARK, hem=.34, width=.34, flare=.44, folds=6, rise=lambda a: .12 * abs(math.sin(4.5 * a)))
    people.mantle(m, MOSS_DARK, reach=.345, drop=1.10, segs=18, points=.10)
    people.face(m, skin='#D2A98C', nose=1.35, wide=.98)
    scarf(m)
    hat(m)
    rat(m, (.170, -.115, 1.770), 'head', size=1.3)
    people.belt(m, LEATHER_DARK, IRON)
    catch(m)
    sack(m)
    knife(m)
    cage(m)
    return m


def scarf(m):
    m.upright([(1.345, .115, .125, 0, -.005), (1.38, .140, .150, 0, -.010), (1.43, .130, .140, 0, -.010), (1.445, .10, .11, 0, -.01)], 12, lambda band, a: SACK_LIGHT if band % 2 else SACK, 'chest')
    m.loft([((.06, -.150, 1.39), (.036, 0, 0), (0, .014, .010)), ((.085, -.205, 1.30), (.045, 0, 0), (0, .012, .004)), ((.095, -.235, 1.19), (.050, 0, 0), (0, .010, 0))], 4, SACK, 'chest', caps=(True, True))


def hat(m):
    m.upright([(1.67, .152, .156, 0, .004), (1.56, .172, .168, 0, .012), (1.46, .160, .150, 0, .026), (1.37, .125, .115, 0, .050), (1.40, .09, .09, 0, .04), (1.62, .13, .13)], 13, HAIR, 'head', arc=(FRONT + 1.0, FRONT + 2 * math.pi - 1.0),
              shape=lambda i, a: (1 + (.05 if round(a * 13 / 6.28) % 2 else -.02) * (i in (1, 2, 3)), .04 * (round(a * 13 / 6.28) % 2) * (i == 3)))
    # Broad and flat, and it has been sat on: one side is up, the other down.
    lop = lambda i, a: (1 + .03 * math.cos(3 * a), (.040 * math.cos(a) - .022 * abs(math.sin(a))) if i in (1, 2) else 0)
    m.upright([(1.690, .150, .156), (1.700, .325, .315, 0, .005), (1.722, .328, .318, 0, .005), (1.735, .150, .156)], 16, lambda band, a: FELT_DARK if band == 0 else FELT, 'head', shape=lop)
    m.upright([(1.715, .150, .156), (1.772, .142, .148)], 13, SIDE, 'head')
    m.upright([(1.770, .141, .147), (1.835, .128, .132, .006, 0), (1.850, .10, .10, .008, 0), (1.832, .01, .01, .008, 0)], 13, FELT, 'head')


def rat(m, at, bone, size=1.0, turned=-.5):
    """One that sits: haunches, a long nose, ears, a tail down over the edge."""
    c, s = math.cos(turned), math.sin(turned)
    p = lambda along, out, up: (at[0] + size * (c * out + s * along), at[1] + size * (s * out - c * along), at[2] + size * up)
    ring = lambda along, up, w, h: (p(along, 0, up), (c * w * size, s * w * size, 0), (0, 0, h * size))
    m.loft([ring(-.085, .040, .012, .015), ring(-.060, .048, .046, .044), ring(-.010, .052, .048, .048), ring(.050, .058, .034, .034), ring(.085, .064, .032, .030), ring(.125, .054, .018, .017), ring(.150, .048, .005, .005)], 7, lambda band, a: FUR if band < 4 else FUR_DARK, bone, caps=(True, True))
    m.box(p(.152, 0, .048), (.013 * size, .013 * size, .012 * size), PINK, bone)
    for k in (-1, 1):
        m.box(p(.070, .026 * k, .103), (.030 * size, .012 * size, .034 * size), PINK, bone, turn=(0, 0, math.degrees(turned)))
        m.box(p(.103, .019 * k, .072), (.012 * size, .012 * size, .012 * size), LIGHT, bone)
        m.box(p(.060, .024 * k, .012), (.018 * size, .030 * size, .022 * size), PINK, bone)
    m.tube([p(-.080, 0, .030), p(-.125, .03, .012), p(-.160, .07, -.050), p(-.150, .085, -.130)], [.010 * size, .009 * size, .007 * size, .002], 4, PINK, bone)


def catch(m):
    # The day's work, by the tail.
    m.ring((.172, -.02, .93), .030, .007, IRON, 'catch', axis=(1, 0, 0), segs=8)
    for dy, long, lean in ((-.055, .0, -.02), (.0, .05, .01), (.055, .015, .03)):
        x, y = .178, -.02 + dy
        m.tube([(x - .005, -.02, .925), (x + .010, y, .86 - long), (x + .018, y + lean * .3, .80 - long)], [.004, .006, .008], 4, PINK, 'catch')
        m.tube([(x + .018, y + lean * .3, .81 - long), (x + .026, y + lean * .5, .745 - long), (x + .030, y + lean, .665 - long), (x + .028, y + lean, .60 - long)], [.012, .036, .030, .006], 6, FUR if dy else FUR_DARK, 'catch')
        for k in (-1, 1):
            m.box((x + .030, y + lean + .020 * k, .672 - long), (.010, .018, .020), PINK, 'catch')


def sack(m):
    x, y = .01, .375
    at = lambda z, w, d, dy=0.0: (z, w, d, x, y + dy)
    lumpy = lambda i, a: (1 + .055 * math.sin(3 * a + 1.7 * i) * (0 < i < 6), 0)
    patch = lambda band, a: SIDE if band in (2, 3) and .35 < (a % (2 * math.pi)) < 2.8 else SACK_DARK if band == 0 else SACK if band % 2 else SACK_LIGHT
    m.upright([at(.62, .07, .06), at(.64, .165, .135), at(.76, .225, .180), at(.92, .235, .190), at(1.08, .205, .165, -.02), at(1.22, .120, .105, -.05), at(1.29, .055, .055, -.07), at(1.35, .105, .090, -.07), at(1.365, .085, .070, -.07), at(1.29, .035, .035, -.07)], 14, patch, 'sack', shape=lumpy, caps=(True, False))
    m.upright([at(1.27, .066, .062, -.068), at(1.29, .072, .068, -.07), at(1.31, .066, .062, -.07)], 9, LEATHER_DARK, 'sack')
    m.tube([(.03, .27, 1.29), (.10, .10, 1.40), (.13, -.06, 1.385), (.12, -.215, 1.27), (.06, -.185, 1.12), (-.06, -.165, 1.02), (-.155, -.09, .95)], .016, 5, SACK_LIGHT, ['sack', 'chest', 'chest', 'chest', 'spine', 'spine', 'hips'])
    # And one that has found the hole.
    hole = (.185, .475, .985)
    m.loft([(hole, (.040, -.040, 0), (0, 0, .055)), ((hole[0] + .015, hole[1] + .015, hole[2]), (.012, -.012, 0), (0, 0, .018))], 7, FELT_DARK, 'sack')
    out = lambda k, up=0.0, side=0.0: (hole[0] + .7 * k + .7 * side, hole[1] + .7 * k - .7 * side, hole[2] + up)
    m.loft([(out(-.02), (.026, -.026, 0), (0, 0, .036)), (out(.045, .004), (.022, -.022, 0), (0, 0, .030)), (out(.095, -.006), (.011, -.011, 0), (0, 0, .015)), (out(.120, -.012), (.003, -.003, 0), (0, 0, .004))], 6, FUR, 'sack', caps=(True, True))
    for k in (-1, 1):
        m.box(out(.030, .040, .026 * k), (.026, .026, .030), PINK, 'sack')
        m.box(out(.068, .012, .020 * k), (.013, .013, .013), LIGHT, 'sack')


def knife(m):
    m.tube([(X, Y, .690), (X, Y, .78), (X, Y, .885)], [.026, .021, .024], 7, FUR_DARK, 'tool')
    m.box((X, Y, .682), (.055, .060, .022), PEWTER, 'tool')
    m.box((X, Y - .010, .895), (.034, .100, .022), PEWTER, 'tool')
    # Curved like a claw, and green along the edge.
    line = [(.905, 0, .034), (1.02, -.004, .040), (1.14, -.022, .040), (1.25, -.060, .030), (1.335, -.115, .004)]
    m.loft([((X, Y + dy, z), (.009, 0, 0), (0, w, .25 * w)) for z, dy, w in line], 4, '#A9ABA6', 'tool', caps=(True, True))
    m.loft([((X, Y + dy - w * .72, z), (.0055, 0, 0), (0, w * .52, .12 * w)) for z, dy, w in line[:-1]] + [((X, Y - .118, 1.330), (.001, 0, 0), (0, .002, 0))], 4, TAINT, 'tool', caps=(True, True))
    m.box((X, Y - .045, 1.075), (.012, .014, .035), TAINT, 'tool')


def cage(m):
    x = -X
    m.ring((x, Y, .765), .036, .007, IRON, 'cage', axis=(0, 1, 0), segs=8)
    m.tube([(x, Y, .735), (x, Y, .665)], .006, 4, IRON, 'cage')
    low, high, w = .405, .625, .098
    for z in (low, high):
        m.box((x, Y, z), (.225, .225, .020), WOOD, 'cage')
    m.upright([(high, w, w, x, Y), (high + .040, .020, .020, x, Y)], 4, FELT_DARK, 'cage', shape=lambda i, a: (1.2, 0))
    for i in range(4):
        for k in (-1, 0, 1):
            along, out = w * .98 * k, w
            px, py = ((along, out), (along, -out), (out, along), (-out, along))[i]
            if k != -1 or i < 2:
                m.tube([(x + px, Y + py, low), (x + px, Y + py, high)], .0065, 4, IRON, 'cage')
    people.candle(m, (x, Y, low + .010), 'cage', .070, size=.026)
    m.upright([(low + .078, .012, .012, x, Y), (low + .108, .034, .034, x, Y), (low + .170, .004, .004, x, Y)], 6, LIGHT, 'cage', caps=(True, True))


r = Reach(EXTRA)
SLY = {'thigh_L': (-20, -4, 0), 'shin_L': (30, 0, 0), 'foot_L': (-10, 0, 0), 'thigh_R': (2, 4, 0), 'shin_R': (22, 0, 0), 'foot_R': (-10, 0, 0), 'at': (0, 0, -.05), 'skirt_F': (-8, 0, 0)}
DROP = {'sack': (0, 0, 0)}
BODY = lambda body, right, tool, left, cage=(0, 0, 0), **own: r(body, right=right, tool=tool, left=left, cage=cage, **own)
HOLD = BODY(mix(SLY, {'spine': (10, 0, 0), 'chest': (10, 0, 14), 'head': (-14, 0, -12)}), (-.40, -.24, .94), (66, 0, -12), (.42, -.34, 1.06))
CARRY = BODY({'spine': (12, 0, 0), 'chest': (12, 0, 0)}, (-.42, .02, .92), (120, 0, 0), (.42, -.16, 1.02))
BACKED = BODY(mix(SLY, {'spine': (2, 0, 0), 'chest': (2, 0, -36), 'head': (-2, 0, 32)}), (-.48, .10, 1.36), (20, -40, 0), (.30, -.42, 1.10))
SLASHED = BODY(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (12, 0, 36), 'head': (-14, 0, -30), 'at': (0, -.05, -.03)}), (-.02, -.60, 1.08), (88, 0, 40), (.46, .02, 1.04), (0, 20, 0))
AFTER = BODY(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (10, 0, 46), 'head': (-12, 0, -38), 'at': (0, -.05, -.03)}), (.14, -.50, .96), (96, 0, 80), (.46, .08, 1.02), (0, 14, 0))
LOW = mix(moves.CROUCH, {'spine': (30, 0, 0), 'chest': (20, 0, 0), 'head': (-34, 0, 0), 'cape': (12, 0, 0), 'thigh_R': (20, 0, 0)})

ALL = [
    # The sack has its own thoughts.
    moves.idle(HOLD, sway={'cage': 7, 'sack': 4, 'catch': 5}, glance=24, seconds=2.4),
    moves.run(CARRY, sway={'cage': 12, 'sack': 6, 'catch': 14}, seconds=.5667, lean=1.3, reach=1.05, bob=.045, free_left=False),
    moves.act('attack', (0, HOLD), (.167, BACKED), (.267, SLASHED), (.40, AFTER), (.72, HOLD), (1.0667, HOLD)),
    # Q: there: that one. The sack jumps, and is lighter by two.
    moves.act('q', (0, mix(BODY(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (10, 0, 30), 'head': (-14, 0, -24)}), (-.06, -.64, 1.20), (86, 0, 0), (.44, .04, 1.10)), {'sack': (26, 0, 0)})),
              (.12, mix(BODY(mix(moves.STEP, {'spine': (14, 0, 0), 'chest': (10, 0, 32), 'head': (-14, 0, -26)}), (-.06, -.66, 1.18), (92, 0, 0), (.44, .06, 1.08)), {'sack': (-10, 12, 0)})),
              (.26, mix(BODY(mix(moves.STEP, {'spine': (12, 0, 0), 'chest': (10, 0, 30), 'head': (-14, 0, -24)}), (-.08, -.62, 1.18), (88, 0, 0), (.44, .04, 1.08)), {'sack': (12, -10, 0)})), (.7, HOLD)),
    # W: from low, and across, with what is on the blade.
    moves.act('w', (0, HOLD), (.1, BODY(mix(moves.CROUCH, {'spine': (14, 0, 0), 'chest': (8, 0, -40), 'head': (-14, 0, 34)}), (-.50, .06, .84), (110, -30, 0), (.28, -.46, 1.08))),
              (.2, BODY(mix(moves.STEP, {'spine': (4, 0, 0), 'chest': (0, 0, 40), 'head': (-4, 0, -32), 'at': (0, -.07, -.01)}), (-.02, -.62, 1.36), (56, 0, 34), (.48, .06, 1.10), (0, 24, 0))),
              (.36, BODY(mix(moves.STEP, {'spine': (0, 0, 0), 'chest': (-2, 0, 52), 'head': (-2, 0, -42), 'at': (0, -.07, -.01)}), (.20, -.46, 1.52), (20, 30, 60), (.48, .10, 1.10), (0, 12, 0))), (.8, HOLD)),
    # E: on all fours, nearly.
    moves.act('e', (0, BODY(LOW, (-.36, .16, .80), (130, 0, 0), (.36, -.44, .84), (30, 0, 0))), (.12, BODY(mix(LOW, {'thigh_L': (30, 0, 0), 'thigh_R': (-40, 0, 0), 'at': (0, 0, .03)}), (-.36, .10, .80), (130, 0, 0), (.36, -.46, .82), (40, 0, 0))),
              (.25, BODY(LOW, (-.36, .16, .80), (130, 0, 0), (.36, -.44, .84), (10, 0, 0))), (.6333, HOLD)),
    # R: she shakes the light at them till the whole palace hears it, and out they come.
    moves.act('r', (0, HOLD), (.167, mix(BODY(mix(SLY, {'spine': (-4, 0, 0), 'chest': (-8, 0, 0), 'head': (-12, 0, 0), 'at': (0, 0, .06)}), (-.52, -.06, 1.40), (10, -50, 0), (.24, -.24, 1.78), (20, 0, 0)), {'sack': (10, 0, 0)})),
              (.3, mix(BODY(mix(moves.CROUCH, {'spine': (20, 0, 0), 'chest': (16, 0, -10), 'head': (-26, 0, 8)}), (-.56, .02, 1.0), (90, -40, 0), (.16, -.62, .98), (-36, 0, 0)), {'sack': (40, 0, 0)})),
              (.45, mix(BODY(mix(moves.CROUCH, {'spine': (20, 0, 0), 'chest': (16, 0, -10), 'head': (-26, 0, 8)}), (-.56, .02, 1.0), (90, -40, 0), (.16, -.60, .98), (20, 0, 0)), {'sack': (-12, 16, 0)})),
              (.65, mix(BODY(mix(moves.CROUCH, {'spine': (16, 0, 0), 'chest': (14, 0, -8), 'head': (-24, 0, 8)}), (-.54, .0, 1.0), (90, -40, 0), (.18, -.58, 1.02), (-8, 0, 0)), {'sack': (16, -14, 0)})), (1.2, HOLD)),
    moves.stunned(BODY({}, (-.40, -.18, .84), (150, 0, 0), (.42, -.22, .94)), sway={'cage': 18, 'sack': 9, 'catch': 12}),
    moves.claim((-.42, -.26, .62), r, tool=(110, 0, 0)),
    # Home: she holds the light up, and looks what is in it.
    moves.recall(BODY({'chest': (2, 0, -10), 'head': (4, 0, 10)}, (-.38, -.20, .90), (130, 0, 0), (.13, -.44, 1.72)), sway={'cage': 8, 'sack': 6, 'catch': 4}),
    moves.death(HOLD, BODY({}, (-.42, -.24, .84), (130, 0, 0), (.40, -.24, .92)), BODY({}, (-.40, -.42, 1.10), (80, 0, 0), (.34, -.40, 1.0), (40, 0, 0))),
]

if __name__ == '__main__':
    rig, body = people.make('Maud', EXTRA, model)
    people.finish(rig, body, ALL, [('run', 0), ('run', .1333), ('attack', .167), ('attack', .267), ('q', .12), ('w', .1), ('w', .2), ('e', .12), ('r', .3), ('recall', 0), ('claim', 0), ('death', 1.3)])
