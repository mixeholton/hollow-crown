"""Clips: poses at times, in degrees about the model's own axes (hc.turn), made into Blender actions at 30 frames a second.

A pose is {bone: (x, y, z)}. Leaning up a body: x > 0 is forward. A hanging arm or leg: x < 0 swings it forward.
y > 0 tips the top of a thing to the model's left, and swings a hanging one to its right. 'at' moves the whole body in metres.
"""
import bpy

import hc

FPS = 30


def mix(*poses):
    """Poses on top of one another: angles of the same bone add up."""
    out = {}
    for pose in poses:
        for bone, turn in pose.items():
            was = out.get(bone, (0, 0, 0))
            out[bone] = tuple(a + b for a, b in zip(was, turn))
    return out


def mirrored(pose):
    """The same pose with left and right changed over."""
    swap = lambda b: b[:-2] + {'_L': '_R', '_R': '_L'}[b[-2:]] if b[-2:] in ('_L', '_R') else b
    return {swap(b): (-t[0], t[1], t[2]) if b == 'at' else (t[0], -t[1], -t[2]) for b, t in pose.items()}


def still(rig):
    for p in rig.pose.bones:
        p.rotation_quaternion = (1, 0, 0, 0)
        p.location = (0, 0, 0)


def strike(rig, pose):
    """Puts the rig into a pose."""
    still(rig)
    for bone, (x, y, z) in pose.items():
        if bone == 'at':
            root = rig.pose.bones['root']
            root.location = root.bone.matrix_local.to_3x3().inverted() @ hc.Vector((x, y, z))
        else:
            hc.turn(rig, bone, x, y, z)


def clip(rig, name, keys, loop=False):
    """`keys`: [(seconds, pose), …]. A loop ends on its first pose. Every bone is keyed at every pose, so no clip leaks into the next."""
    if loop:
        keys = keys[:-1] + [(keys[-1][0], keys[0][1])]
    old = bpy.data.actions.get(name)
    if old:
        bpy.data.actions.remove(old)
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.action = action
    last = {}
    for seconds, pose in keys:
        strike(rig, pose)
        for p in rig.pose.bones:
            q = p.rotation_quaternion
            if p.name in last and q.dot(last[p.name]) < 0:
                p.rotation_quaternion = q = -q  # the short way round
            last[p.name] = q.copy()
            p.keyframe_insert('rotation_quaternion', frame=round(seconds * FPS))
        rig.pose.bones['root'].keyframe_insert('location', frame=round(seconds * FPS))
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, round(keys[-1][0] * FPS)
    action.use_cyclic = loop
    return action


def film(rig, actions, folder):
    """Every frame of every clip, near and as the game's camera sees it: NAME_n_000.png and NAME_g_000.png. A short loop goes round more than once."""
    scene = bpy.context.scene
    scene.eevee.taa_render_samples = 8
    for a in actions:
        rig.animation_data.action = a
        rig.animation_data.action_slot = a.slots[0]
        length = int(a.frame_end) + (0 if a.use_cyclic else 12)  # a clip that ends holds its last pose a moment
        for f in range(length * (max(1, round(72 / length)) if a.use_cyclic else 1)):
            scene.frame_set(f % length)
            hc.picture(f'{folder}/{a.name}_n_{f:03}.png', (-2.9, -4.7, 2.1), (-.05, -.15, .98), size=(400, 440), lens=60)
            hc.picture(f'{folder}/{a.name}_g_{f:03}.png', (0, -8.5, 12.5), (0, -.15, .8), size=(400, 440), lens=175)
