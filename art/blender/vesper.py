"""Lady Vesper, the Lamplighter (docs/THEME.md §4).

    blender --background --factory-startup --python art/blender/vesper.py -- <folder for pictures and the game's file> [--film]

She wears a candle snuffer for a hat and carries her lamp on a pole: the only light in the picture is hers.
"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import clips
import hc
import vesper_clips
from hc import FRONT, GLOW, TEAM, from_front

SOOT, SOOT_LIGHT, SOOT_DARK = '#3D3947', '#575064', '#26232C'
AMBER, WAX, SKIN, ASH = '#C27A2C', '#E4DAC2', '#E2C3AC', '#CFC6BC'
IRON, PEWTER, WOOD, LEATHER = '#5A5C64', '#8C8C90', '#6B4E35', '#7A5638'
SIDE = ('#FFFFFF', TEAM)
POLE = (-0.405, -0.175)


def model():
    m = hc.Model(seed=5)
    gown(m)
    torso(m)
    head(m)
    for side in (1, -1):
        arm(m, side)
        leg(m, side)
    belt(m)
    lamp(m)
    return m


def gown(m):
    pleat = [0, 0.01, 0.03, 0.05, 0.065, 0.075, 0.075, 0.04, 0]
    profile = [(0.96, .13, .105), (0.88, .175, .145), (0.70, .25, .225, 0, .01), (0.45, .335, .315, 0, .03), (0.15, .435, .43, 0, .057),
               (0.09, .455, .455, 0, .06), (0.10, .435, .435, 0, .06), (0.45, .30, .28, 0, .03), (0.80, .16, .14)]

    def paint(band, a):
        if band >= 5:
            return SOOT_DARK
        if band == 4:
            return AMBER
        if from_front(a) < 0.45:
            return '#B9AD98' if band > 0 else SOOT_DARK
        return SOOT_LIGHT if from_front(a) < 0.72 else SOOT

    m.upright(profile, 28, paint, hc.skirt_weight, shape=lambda i, a: (1 + pleat[i] * math.cos(14 * a), 0), caps=(True, True))


def torso(m):
    m.upright([(0.93, .135, .11), (1.02, .118, .098), (1.14, .15, .118), (1.25, .17, .12), (1.33, .11, .095), (1.42, .058, .06, 0, -.005)], 12,
              lambda band, a: SKIN if band == 4 else SOOT_LIGHT if from_front(a) < 0.5 else SOOT,
              ['hips', 'spine', 'spine', 'chest', 'chest', 'neck'])
    for z in (1.06, 1.13, 1.20):
        m.box((0, -.122 - (z - 1.06) * .05, z), (.026, .016, .026), AMBER, 'chest' if z > 1.15 else 'spine')

    # The mantle: her side's colour, seen from above, cut in points.
    def mantle_weight(p):
        out = max(0, min(1, (abs(p.x) - .14) / .2)) * 0.6
        return {'chest': 1 - out, 'upper_arm_L' if p.x > 0 else 'upper_arm_R': out}

    points = lambda i, a: (1, (-.035 if round(a / (math.pi / 12)) % 2 else .02) if i in (4, 5) else 0)
    m.upright([(1.39, .075, .075), (1.35, .16, .135), (1.27, .262, .195), (1.15, .325, .245), (1.075, .345, .265), (1.08, .325, .245), (1.27, .235, .17)],
              24, lambda band, a: SOOT if band == 3 else SOOT_DARK if band > 3 else SIDE, mantle_weight, shape=points)

    gap = 0.75
    m.upright([(1.35, .09, .09), (1.40, .15, .14, 0, .01), (1.475, .235, .225, 0, .02), (1.475, .22, .21, 0, .02), (1.405, .135, .125, 0, .01), (1.36, .08, .08)],
              14, lambda band, a: SIDE if band > 2 else SOOT, 'chest', arc=(FRONT + gap, FRONT + 2 * math.pi - gap))

    fall = [.0, .02, .05, .07, .07, .05, .02, .0]
    m.upright([(1.29, .20, .15), (0.95, .25, .235, 0, .02), (0.50, .40, .40, 0, .05), (0.17, .51, .53, 0, .07), (0.17, .49, .51, 0, .07), (0.50, .38, .38, 0, .05), (0.95, .23, .215, 0, .02), (1.27, .18, .13)],
              14, lambda band, a: SIDE if band > 3 else (SOOT_LIGHT if band == 2 else SOOT),
              lambda p: {'chest': max(0, (p.z - .95) / .35), 'cape': min(1, (1.30 - p.z) / .35)},
              shape=lambda i, a: (1 + fall[i] * math.cos(16 * a), 0), arc=(.42, math.pi - .42))


def head(m):
    m.upright([(1.40, .055, .06, 0, -.02), (1.43, .095, .10, 0, -.025), (1.50, .135, .14, 0, -.01), (1.545, .148, .152), (1.60, .15, .155), (1.70, .12, .125)], 12,
              lambda band, a: SOOT_DARK if band == 3 and from_front(a) < 1.1 else SKIN, 'head', caps=(True, True))
    for x in (-.052, .052):
        m.box((x, -.151, 1.572), (.046, .02, .02), ('#FFFFFF', GLOW), 'head', turn=(0, 8 if x > 0 else -8, 0))
    m.box((0, -.163, 1.525), (.03, .04, .055), SKIN, 'head', taper=.5)
    m.box((0, -.139, 1.468), (.05, .012, .011), '#8E4B43', 'head')
    # Ash-white hair, cut straight.
    m.upright([(1.69, .15, .15), (1.60, .178, .175, 0, .01), (1.52, .185, .18, 0, .012), (1.465, .19, .183, 0, .016), (1.475, .16, .155, 0, .016), (1.66, .145, .145)],
              16, ASH, 'head', shape=lambda i, a: (1 + (.05 * math.cos(16 * a) if i in (2, 3) else 0), 0), arc=(FRONT + .85, FRONT + 2 * math.pi - .85))
    # The snuffer.
    m.upright([(1.64, .15, .15), (1.585, .262, .262, 0, .005), (1.605, .27, .27, 0, .005), (1.66, .213, .213, 0, .008), (1.78, .183, .183, 0, .014), (1.90, .152, .152, 0, .022),
               (2.00, .105, .105, 0, .03), (2.045, .04, .04, 0, .035)], 14,
              lambda band, a: SOOT_DARK if band < 2 else SOOT if band == 2 else PEWTER, 'head', caps=(False, True))
    m.tube([(0, .034, 2.03), (0, .042, 2.12), (0, .09, 2.20), (0, .19, 2.23), (0, .30, 2.18)], [.03, .02, .018, .016, .015], 6, PEWTER, 'head')
    m.ring((0, .352, 2.15), .058, .014, PEWTER, 'head', axis=(1, 0, 0))


def arm(m, side):
    s = '_L' if side > 0 else '_R'
    up, fore, hand = 'upper_arm' + s, 'forearm' + s, 'hand' + s
    at = lambda x, y, z: (x * side, y, z)
    m.tube([at(.14, 0, 1.29), at(.20, .0, 1.25), at(.27, .015, 1.12), at(.31, .02, 1.05), at(.335, -.03, .985), at(.365, -.085, .89), at(.368, -.09, .882)],
           [.055, .07, .062, .062, .07, .105, .06], 9, lambda band, a: SOOT_LIGHT if band == 4 else SOOT_DARK if band == 5 else SOOT,
           [{'chest': 1}, {'chest': .3, up: .7}, up, {up: .5, fore: .5}, fore, fore, fore])
    m.tube([at(.36, -.075, .91), at(.385, -.12, .84)], [.036, .034], 7, SKIN, fore)
    m.box(at(.40, -.155, .785), (.078, .10, .13), LEATHER, hand, turn=(-22, -8 * side, 0), taper=.85)
    m.box(at(.365, -.175, .80), (.036, .085, .042), LEATHER, hand, turn=(0, 0, 20 * side))


def leg(m, side):
    s = '_L' if side > 0 else '_R'
    x = .10 * side
    m.tube([(.09 * side, 0, .88), (x, -.01, .50), (x, .02, .10)], [.075, .06, .05], 7, SOOT_DARK, ['thigh' + s, {'thigh' + s: .5, 'shin' + s: .5}, 'shin' + s])
    m.box((x, -.05, .045), (.095, .235, .09), LEATHER, 'foot' + s, taper=.75)


def belt(m):
    m.upright([(.925, .15, .122), (.93, .165, .135), (.975, .155, .128), (.98, .135, .11)], 12, LEATHER, 'hips')
    m.box((0, -.14, .952), (.06, .025, .055), IRON, 'hips')
    # Spare candles on her left, the keys of every gate on her right.
    for i, (a, long) in enumerate(((-.62, .15), (-.38, .19), (-.12, .13))):
        x, y = .185 * math.cos(a), .16 * math.sin(a)
        m.tube([(x, y, .93), (x * 1.13, y * 1.13, .93 - long)], .024, 6, WAX, 'hips')
        m.tube([(x * 1.13, y * 1.13, .93 - long), (x * 1.15, y * 1.15, .905 - long)], .006, 3, SOOT_DARK, 'hips')
    m.ring((-.175, -.10, .885), .042, .008, IRON, 'hips', axis=(.6, .8, 0))
    for d, long in ((-.02, .09), (.0, .11), (.022, .08)):
        m.box((-.178 + d * .8, -.112 - d * .5, .845 - long / 2), (.012, .012, long), IRON, 'hips')
        m.box((-.168 + d * .8, -.112 - d * .5, .85 - long), (.032, .010, .018), IRON, 'hips')


def lamp(m):
    x, y = POLE
    m.tube([(x, y, .02), (x, y, .10)], [.012, .03], 7, IRON, 'tool')
    m.tube([(x, y, .10), (x, y, 1.90)], [.021, .021], 7, WOOD, 'tool')
    for z in (.62, .98, 1.88):
        m.tube([(x, y, z - .03), (x, y, z + .03)], .03, 7, IRON, 'tool')
    m.tube([(x, y, 1.88), (x, y, 2.16), (x, y - .05, 2.27), (x, y - .15, 2.32), (x, y - .25, 2.28), (x, y - .28, 2.20)], [.022, .02, .019, .018, .016, .012], 6, IRON, 'tool')
    y -= .28
    m.ring((x, y, 2.18), .026, .007, IRON, 'lamp', axis=(1, 0, 0), segs=8)
    m.upright([(2.155, .02, .02, x, y), (2.12, .05, .05, x, y), (2.05, .165, .165, x, y), (2.03, .165, .165, x, y), (2.025, .05, .05, x, y)], 6, IRON, 'lamp', caps=(True, True))
    m.upright([(1.745, .08, .08, x, y), (1.75, .135, .135, x, y), (1.715, .135, .135, x, y), (1.67, .06, .06, x, y), (1.63, .012, .012, x, y)], 6, IRON, 'lamp', caps=(True, True))
    for i in range(6):
        a = math.pi / 3 * i
        c, s = math.cos(a), math.sin(a)
        m.tube([(x + .12 * c, y + .12 * s, 1.745), (x + .148 * c, y + .148 * s, 1.89), (x + .14 * c, y + .14 * s, 2.035)], .0095, 4, IRON, 'lamp')
    m.tube([(x, y, 1.74), (x, y, 1.79)], .045, 7, WAX, 'lamp')
    m.upright([(1.785, .02, .02, x, y), (1.83, .062, .062, x, y), (1.88, .058, .058, x, y), (1.94, .028, .028, x + .008, y), (1.995, .004, .004, x - .004, y)], 7, ('#FFFFFF', GLOW), 'lamp', caps=(True, True))


def make():
    bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
    x, y = POLE
    rig = hc.skeleton('Vesper', [('tool', (x, y, .80), (x, y, 1.10), 'hand_R'), ('lamp', (x, y - .28, 2.18), (x, y - .28, 1.88), 'tool')])
    return rig, model().build('VesperBody', rig)


def main(folder):
    rig, body = make()
    assert len(body.data.polygons) <= 8000 and len(rig.data.bones) <= 30, 'over the budget of docs/THEME.md'
    print('MODEL', len(body.data.polygons), 'triangles,', len(body.data.vertices), 'vertices,', len(rig.data.bones), 'bones,', tuple(round(d, 2) for d in body.dimensions))
    hc.studio()
    flame = bpy.data.objects.new('Flame', bpy.data.lights.new('Flame', 'POINT'))
    flame.data.energy, flame.data.color, flame.data.shadow_soft_size = 14, hc.linear('#FFB454'), .06
    flame.location = (POLE[0], POLE[1] - .28, 1.88)
    bpy.context.scene.collection.objects.link(flame)
    hc.picture(folder + '/a.png', (-2.6, -5.4, 1.9), (-.08, -.05, 1.12))
    hc.picture(folder + '/b.png', (0, -6, 1.3), (-.08, -.05, 1.12))
    hc.picture(folder + '/c.png', (3.4, 4.9, 2.0), (-.08, -.05, 1.12))
    hc.picture(folder + '/d.png', (0, -3.9, 6.4), (-.08, -.05, .9))
    hc.picture(folder + '/e.png', (-.8, -3.2, 1.95), (-.1, 0, 1.62), lens=85)
    # Bent, to see that the cloth and the lamp follow the bones.
    hc.turn(rig, 'chest', x=12, z=-22)
    hc.turn(rig, 'head', z=18)
    hc.turn(rig, 'upper_arm_R', x=-62, y=18)
    hc.turn(rig, 'forearm_R', x=-28)
    hc.turn(rig, 'tool', x=58)
    hc.turn(rig, 'lamp', x=18)
    hc.turn(rig, 'upper_arm_L', y=-38, x=24)
    hc.turn(rig, 'skirt_B', x=14)
    hc.turn(rig, 'cape', x=18)
    hc.turn(rig, 'thigh_L', x=-20)
    hc.picture(folder + '/f.png', (-2.9, -5.0, 1.9), (-.08, -.25, 1.12))
    made = vesper_clips.make(rig)
    print('CLIPS', ', '.join(f'{a.name} {a.frame_end / clips.FPS:.2f} s' for a in made))
    bpy.context.scene.render.fps = clips.FPS
    if '--film' in sys.argv:
        clips.film(rig, made, folder + '/film')
    clips.still(rig)
    hc.export(folder + '/vesper.fbx', [rig, body])


if __name__ == '__main__':
    main(sys.argv[sys.argv.index('--') + 1])
