"""What every Claimant's body has, for the scripts that make one each (docs/THEME.md §4 and §5): legs, arms, a face, the cloth
in their side's colour, and at the end the pictures and the game's file. Lady Vesper was made before it and has her own.

A sleeve, a brim or a beard is given by its measures; what makes somebody themself (tool, hat, coat) is in their own script.
"""
import math
import sys

import bpy

import clips
import hc
from hc import FRONT, GLOW, TEAM, from_front

SIDE = ('#FFFFFF', TEAM)
LIGHT = ('#FFFFFF', GLOW)
SKIN, SKIN_DARK = '#E2C3AC', '#8F6A50'
IRON, PEWTER, WOOD, LEATHER, LEATHER_DARK = '#5A5C64', '#8C8C90', '#6B4E35', '#7A5638', '#4A3526'
GRIP = (-0.405, -0.175)  # where a long tool stands upright in the right hand


def legs(m, cloth, shoe, calf=None, thick=1.0, heel=True):
    """Two legs in `cloth`, from the knee down in `calf` if there is one (stockings, boots)."""
    for side, s in ((1, '_L'), (-1, '_R')):
        x = .10 * side
        thigh, shin = 'thigh' + s, 'shin' + s
        m.tube([(.085 * side, 0, .93), (.095 * side, -.005, .74), (x, -.012, .52), (x, -.005, .47)], [.088 * thick, .084 * thick, .062 * thick, .058 * thick], 8, cloth,
               [{'hips': .5, thigh: .5}, thigh, {thigh: .6, shin: .4}, shin])
        m.tube([(x, -.012, .50), (x, .006, .36), (x, .018, .20), (x, .02, .08)], [.056 * thick, .062 * thick, .047 * thick, .044 * thick], 8, calf or cloth, [{thigh: .5, shin: .5}, shin, shin, shin])
        m.box((x, -.035, .052), (.10 * thick, .235, .085), shoe, 'foot' + s, taper=.72)
        if heel:
            m.box((x, .055, .02), (.088 * thick, .075, .04), LEATHER_DARK, 'foot' + s)


def arm(m, side, sleeve, cuff, hand, wide=1.0, bell=1.0, fingers=None, bare=None, top=None):
    """`wide` is the sleeve's thickness (`top` that at the shoulder, to stay under a collar), `bell` how much wider it is at the wrist; `bare` what shows from the elbow down, where it is turned back."""
    s = '_L' if side > 0 else '_R'
    up, fore, palm = 'upper_arm' + s, 'forearm' + s, 'hand' + s
    at = lambda x, y, z: (x * side, y, z)
    w = wide
    m.tube([at(.13, 0, 1.29), at(.20, 0, 1.25), at(.27, .015, 1.12), at(.31, .02, 1.05), at(.332, -.025, .99), at(.355, -.07, .91), at(.362, -.082, .895), at(.358, -.075, .908)],
           [.055, .073 * (top or w), .064 * w, .061 * w, .062 * w, .066 * w * bell, .066 * w * bell, .035], 9,
           lambda band, a: cuff if band >= 5 else bare if bare and band > 2 else sleeve,
           [{'chest': 1}, {'chest': .3, up: .7}, up, {up: .5, fore: .5}, fore, fore, fore, fore])
    m.tube([at(.355, -.07, .92), at(.385, -.12, .84)], [.036, .034], 7, hand, fore)
    m.box(at(.40, -.15, .80), (.076, .094, .095), hand, palm, turn=(-22, -8 * side, 0), taper=.9)
    m.box(at(.402, -.172, .742), (.068, .072, .06), fingers or hand, palm, turn=(-22, -8 * side, 0))
    m.box(at(.362, -.178, .80), (.034, .078, .04), fingers or hand, palm, turn=(0, 0, 20 * side))


def face(m, skin=SKIN, mask=None, eyes=LIGHT, wide=1.0, nose=1.0, mouth='#7C4A40'):
    """Neck and head; the eyes are lit from within, a mask lies over them."""
    m.upright([(1.33, .058, .06, 0, -.005), (1.40, .056, .06, 0, -.018), (1.43, .095 * wide, .10, 0, -.025), (1.49, .13 * wide, .138, 0, -.012), (1.545, .145 * wide, .15), (1.60, .148 * wide, .153), (1.70, .12 * wide, .125)], 12,
              lambda band, a: mask if mask and band == 4 and from_front(a) < 1.1 else skin, ['chest', 'head', 'head', 'head', 'head', 'head', 'head'], caps=(True, True))
    if eyes:
        for x in (-.052, .052):
            m.box((x * wide, -.149, 1.572), (.044, .02, .02), eyes, 'head', turn=(0, 8 if x > 0 else -8, 0))
    m.box((0, -.163, 1.522), (.03 * nose, .045 * nose, .055 * nose), skin, 'head', taper=.5)
    if mouth:
        m.box((0, -.139, 1.462), (.05, .012, .011), mouth, 'head')


def arms_too(p, start=.12, over=.16, most=.82):
    """Cloth over the shoulders: the chest's, and further out more and more the upper arm's."""
    out = max(0, min(1, (abs(p.x) - start) / over)) * most
    return {'chest': 1 - out, 'upper_arm_L' if p.x > 0 else 'upper_arm_R': out}


def mantle(m, lining, reach=.345, drop=1.075, segs=24, points=.055, colour=SIDE):
    """The cloth in their side's colour round the shoulders, seen from above; `points` is how deep its edge is cut."""
    cut = lambda i, a: (1, (-points * .64 if round(a / (2 * math.pi / segs)) % 2 else points * .36) if i in (4, 5) else 0)
    k = reach / .345
    m.upright([(1.39, .075, .075), (1.355, .165, .14), (1.285, .268 * k, .20 * k), (drop + .075, .325 * k, .245 * k), (drop, reach, .265 * k), (drop + .005, .325 * k, .245 * k), (1.27, .235 * k, .17 * k)],
              segs, lambda band, a: lining if band >= 4 else colour, arms_too, shape=cut)


def cape(m, edge, hem=.17, width=.42, flare=.50, folds=16, rise=None, around=1.0):
    """Down the back, on the cape's own bone, in their side's colour with an `edge` of their own: a cape flies out behind
    who runs, and is what shows best from above. `rise` f(angle) lifts the hem there: points, tails, an arch.
    `around` widens it at the shoulders, for a broad back."""
    fall = [.0, .02, .05, .07, .07, .05, .02, .0]
    top, mid = 1.29, (1.29 + hem) / 2
    f, half, w = flare, (.25 * around + flare) / 2, around
    m.upright([(top, .20 * w, .15 * w), (mid + (top - mid) * .4, .25 * w, .235 * w, 0, .02), ((mid + hem) / 2, half + .03, half + .03, 0, .05), (hem, f, f + .02, 0, .07),
               (hem, f - .02, f, 0, .07), ((mid + hem) / 2, half + .01, half + .01, 0, .05), (mid + (top - mid) * .4, .25 * w - .02, .235 * w - .02, 0, .02), (top - .02, .20 * w - .02, .15 * w - .02)],
              14, lambda band, a: edge if band == 3 or not width + .15 < a < math.pi - width - .15 else SIDE,
              lambda p: {'chest': max(0, (p.z - .95) / .35), 'cape': min(1, (1.30 - p.z) / .35)},
              shape=lambda i, a: (1 + fall[i] * math.cos(folds * a), rise(a) if rise and i in (3, 4) else 0), arc=(width, math.pi - width))


def trunk(m, cloth, light, front=None, wide=1.0, deep=1.0):
    """From the hips to the neck; `front` is what shows between the lapels."""
    m.upright([(.93, .135 * wide, .11 * deep), (1.02, .122 * wide, .102 * deep), (1.14, .15 * wide, .12 * deep), (1.25, .165 * wide, .12 * deep), (1.33, .11, .095)], 12,
              lambda band, a: (front or light) if from_front(a) < .5 else light if from_front(a) < .95 else cloth, ['hips', 'spine', 'spine', 'chest', 'chest'], caps=(True, False))


def coat(m, cloth, trim, lining, hem=.29, wide=.29, gap=.40, folds=11, waist=.17, torn=None):
    """Skirts from the waist, open in front by `gap` (0: closed all round). `torn` f(angle) lifts the hem."""
    pleat = [0, .01, .04, .06, .06, .05, .03, 0]
    mid, half = (.88 + hem) / 2 + .03, waist + (wide - waist) * .48
    m.upright([(1.03, waist - .04, waist - .06), (.88, waist, waist - .026), (mid, half, half - .01, 0, .015), (hem + .04, wide - .003, wide, 0, .035), (hem, wide, wide + .004, 0, .035),
               (hem + .005, wide - .02, wide - .016, 0, .035), (mid, half - .02, half - .03, 0, .015), (1.0, waist - .053, waist - .073)],
              22, lambda band, a: trim if band == 3 or band > 3 else lining if from_front(a) < gap + .16 and gap else cloth, hc.skirt_weight,
              shape=lambda i, a: (1 + pleat[i] * math.cos(folds * a), torn(a) if torn and 2 < i < 6 else 0), arc=(FRONT + gap, FRONT + 2 * math.pi - gap) if gap else None)


def hood(m, cloth, inside, peak=(.10, 1.90), deep=1.0, gap=.62):
    """Up over the head, open at the face; `peak` is how far back and how high its tip goes."""
    back, top = peak
    m.upright([(1.36, .13, .12, 0, .0), (1.44, .172, .165 * deep, 0, .012), (1.56, .19, .195 * deep, 0, .012), (1.69, .172, .182 * deep, 0, .02), (1.79, .115, .125, 0, .05), (1.83, .062, .085, 0, .085), (top, .012, .012, 0, back),
               (1.77, .10, .11, 0, .045), (1.68, .155, .165 * deep, 0, .02), (1.56, .172, .178 * deep, 0, .012), (1.42, .15, .145, 0, .012)],
              14, lambda band, a: inside if band >= 6 else cloth, 'head', arc=(FRONT + gap, FRONT + 2 * math.pi - gap))
    m.upright([(1.69, .174, .192 * deep, 0, .012), (1.79, .116, .127, 0, .05), (1.83, .062, .086, 0, .085), (1.832, .01, .01, 0, .085)], 5, cloth, 'head', arc=(FRONT - gap, FRONT + gap))
    m.upright([(1.80, .10, .118, 0, .055), (1.832, .062, .086, 0, .085), (1.842, .01, .01, 0, .10)], 12, cloth, 'head')  # closed on top, wherever the tip hangs


def strap(m, colour, side=1, wide=.028):
    """A strap from one shoulder to the other hip, front and back."""
    for y in (-1, 1):
        m.tube([(.115 * side, .10 * y, 1.335), (.04 * side, .142 * y, 1.18), (-.06 * side, .135 * y, 1.05), (-.15 * side, .10 * y, .955)], wide * .62, 4, colour, ['chest', 'chest', 'spine', 'hips'])


def slab(m, outline, x, thick, paint, bone):
    """A plate standing in the y-z plane at `x`, cut to `outline` [(y, z), …]: a blade, a weathercock."""
    near, far = ([m._vert((x + s * thick / 2, y, z), bone) for y, z in outline] for s in (-1, 1))
    m._face(near[::-1], paint)
    m._face(far, paint)
    for k in range(len(outline)):
        n = (k + 1) % len(outline)
        m._face([near[k], near[n], far[n], far[k]], paint)


def flame(m, at, bone, size=1.0):
    x, y, z = at
    s = size
    m.upright([(z, .006 * s, .006 * s, x, y), (z + .018 * s, .017 * s, .017 * s, x, y), (z + .045 * s, .013 * s, .013 * s, x, y), (z + .08 * s, .002 * s, .002 * s, x, y)], 5, LIGHT, bone, caps=(True, True))


def candle(m, at, bone, long, size=.022, wax='#F2EAD6'):
    x, y, z = at
    m.upright([(z, size * 1.25, size * 1.25, x, y), (z + .015, size, size, x, y), (z + long, size * .92, size * .92, x, y), (z + long - .006, size * .4, size * .4, x, y)], 7, wax, bone, caps=(False, True))
    flame(m, (x, y, z + long), bone, size / .022)


def belt(m, colour=LEATHER, buckle=IRON, z=.952):
    m.upright([(z - .027, .15, .122), (z - .022, .165, .135), (z + .023, .155, .128), (z + .028, .135, .11)], 12, colour, 'hips')
    if buckle:
        m.box((0, -.14, z), (.06, .025, .055), buckle, 'hips')


def chain(m, points, bone, size=.018, colour=IRON):
    """Links along a line, each turned across the last."""
    for i, p in enumerate(points):
        m.ring(p, size, size * .3, colour, bone, axis=(1, 0, 0) if i % 2 else (0, 1, 0), segs=6)


def make(name, extra, model, **colours):
    bpy.ops.wm.read_homefile(use_empty=True, use_factory_startup=True)
    rig = hc.skeleton(name, extra)
    return rig, model().build(name + 'Body', rig, **colours)


def finish(rig, body, all_clips, poses, look=(-.08, -.05, 1.05), lamp=None, unit=None):
    """The pictures, the clips and the game's file, into the folder after `--`. `poses` are clips' names and seconds to be seen close by;
    `unit` is the content's id where it is no Claimant's first body."""
    folder = sys.argv[sys.argv.index('--') + 1]
    name = rig.name.lower()
    assert len(body.data.polygons) <= 8000 and len(rig.data.bones) <= 30, 'over the budget of docs/THEME.md'
    print('MODEL', name, len(body.data.polygons), 'triangles,', len(rig.data.bones), 'bones,', tuple(round(d, 2) for d in body.dimensions))
    hc.studio()
    if lamp:
        flame = bpy.data.objects.new('Flame', bpy.data.lights.new('Flame', 'POINT'))
        flame.data.energy, flame.data.color, flame.data.shadow_soft_size = 14, hc.linear('#FFB454'), .06
        flame.location = lamp
        bpy.context.scene.collection.objects.link(flame)
    made = [one(rig) for one in all_clips]
    print('CLIPS', name, ', '.join(f'{a.name} {a.frame_end / clips.FPS:.4f} s' for a in made))
    scene = bpy.context.scene
    scene.render.fps = clips.FPS
    by_name = {a.name: a for a in made}
    views = [('a', (-2.6, -5.4, 1.9), look, 62, 'idle', 0), ('b', (3.4, 4.9, 2.0), look, 62, 'idle', 0), ('c', (0, -3.9, 6.4), (look[0], look[1], .9), 62, 'idle', 0),
             ('d', (-.8, -3.2, 1.95), (-.1, 0, 1.55), 75, 'idle', 0)]
    views += [(f'p{i}', (-2.9, -5.0, 2.0), (-.05, -.25, .95), 52, clip, at) for i, (clip, at) in enumerate(poses)]
    for tag, eye, to, lens, clip, at in views:
        rig.animation_data.action = by_name[clip]
        rig.animation_data.action_slot = by_name[clip].slots[0]
        scene.frame_set(round(at * clips.FPS))
        hc.picture(f'{folder}/{name}-{tag}.png', eye, to, size=(480, 640), lens=lens)
    if '--film' in sys.argv:
        clips.film(rig, made, folder + '/film-' + name)
    scene.frame_set(0)
    clips.still(rig)
    hc.export(f'{folder}/{unit or "claimant." + name}.fbx', [rig, body])
