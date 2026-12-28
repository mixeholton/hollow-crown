"""Clips that everybody has, made from how they hold their tool (docs/THEME.md §5). What is theirs alone is in their own script.

Each is given the poses of the arms and the tool: `hold` standing, `carry` running, `slump` stunned, `lift` going home.
"""
from clips import clip, mirrored, mix

BREATH = {'chest': (3, 0, 0), 'spine': (1, 0, 0), 'upper_arm_L': (2, -2, 0), 'at': (0, 0, -.012), 'thigh_L': (-6, 0, 0), 'shin_L': (12, 0, 0),
          'foot_L': (-6, 0, 0), 'thigh_R': (-6, 0, 0), 'shin_R': (12, 0, 0), 'foot_R': (-6, 0, 0)}
# Both feet apart, weight on the front one: what a blow comes from.
STEP = {'thigh_L': (-24, -4, 0), 'shin_L': (22, 0, 0), 'thigh_R': (16, 4, 0), 'shin_R': (10, 0, 0), 'foot_R': (14, 0, 0), 'skirt_F': (-14, 0, 0), 'skirt_B': (10, 0, 0), 'at': (0, -.04, -.045)}
BACK = {'thigh_R': (8, 0, 0), 'thigh_L': (-8, 0, 0), 'at': (0, .03, -.02)}
CROUCH = {'thigh_L': (-46, -8, 0), 'shin_L': (70, 0, 0), 'foot_L': (-24, 0, 0), 'thigh_R': (-30, 8, 0), 'shin_R': (74, 0, 0), 'foot_R': (-44, 0, 0), 'at': (0, .02, -.17), 'skirt_F': (-26, 0, 0)}
KNEES = {'thigh_L': (-6, -4, 0), 'shin_L': (88, 0, 0), 'thigh_R': (-6, 4, 0), 'shin_R': (88, 0, 0), 'at': (0, .05, -.41),
         'skirt_F': (-30, 0, 0), 'skirt_B': (34, 0, 0), 'skirt_L': (0, -20, 0), 'skirt_R': (0, 20, 0), 'cape': (16, 0, 0)}


def _round(turns, quarters):
    return {bone: tuple(90 * quarters * a for a in axis) for bone, axis in dict(turns).items()}


def idle(hold, sway=(), glance=8, seconds=2.4, turns=(), veer=()):
    """`sway`: a bone that hangs, and how far it swings. `turns`: a bone that goes round once, and about which axis. `veer`: one
    that looks about to either side, and how far."""
    round_ = lambda k: _round(turns, k)
    look = lambda k: {bone: (0, 0, k * by) for bone, by in dict(veer).items()}
    hang = lambda x, y: {bone: (x * by, y * by, 0) for bone, by in dict(sway).items()}
    q = seconds / 4
    return lambda rig: clip(rig, 'idle', [(0, mix(hold, hang(1, 0), look(1))), (q, mix(hold, BREATH, hang(-.2, .6), {'cape': (2, 0, 0)}, round_(1), look(-.4))), (2 * q, mix(hold, hang(-1, 0), {'head': (0, 0, -glance)}, round_(2), look(-1))),
                                          (3 * q, mix(hold, BREATH, hang(.2, -.6), {'cape': (3, 0, 0)}, round_(3), look(.3))), (seconds, None)], loop=True)


def run(carry, sway=(), seconds=.6, lean=1.0, reach=1.0, free_left=True, bob=.05, turns=()):
    """`reach` is how long the stride is, `lean` how far the body goes ahead of the feet; a left arm that carries does not swing."""
    r = reach
    ahead = mix(carry, {'spine': (9 * lean, 0, 0), 'chest': (10 * lean, 0, 0), 'head': (-14 * lean, 0, 0), 'cape': (24, 0, 0), 'skirt_B': (24, 0, 0)})
    apart = {'thigh_L': (-38 * r, 0, 0), 'shin_L': (14, 0, 0), 'foot_L': (6, 0, 0), 'thigh_R': (28 * r, 0, 0), 'shin_R': (36, 0, 0), 'foot_R': (22, 0, 0), 'chest': (0, 4, 18), 'hips': (0, -5, -15),
             'skirt_F': (-26, 10, 0), 'skirt_L': (-24, -6, 0), 'skirt_R': (20, 2, 0), 'skirt_B': (4, -8, 0), 'at': (0, 0, -bob)}
    passing = {'thigh_L': (-4, 0, 0), 'shin_L': (14, 0, 0), 'thigh_R': (-16, 0, 0), 'shin_R': (78, 0, 0), 'foot_R': (10, 0, 0), 'skirt_F': (-10, 0, 0), 'skirt_B': (-6, 0, 0), 'at': (0, 0, bob)}
    forth, back = ({'upper_arm_L': (38, -10, 0)}, {'upper_arm_L': (-44, -10, 0)}) if free_left else ({}, {})
    hang = lambda x, y: {bone: (x * by, y * by, 0) for bone, by in dict(sway).items()}
    q = seconds / 4
    return lambda rig: clip(rig, 'run', [(0, mix(ahead, apart, forth, hang(1.6, 1.2), {'cape': (0, 6, 0)})), (q, mix(ahead, passing, hang(-.6, 0), {'cape': (12, 0, 0)}, _round(turns, 1))),
                                         (2 * q, mix(ahead, mirrored(apart), back, hang(1.6, -1.2), {'cape': (0, -6, 0)}, _round(turns, 2))), (3 * q, mix(ahead, mirrored(passing), hang(-.6, 0), {'cape': (12, 0, 0)}, _round(turns, 3))), (seconds, None)], loop=True)


def stunned(slump, sway=()):
    bent = mix(slump, {'spine': (10, 0, 0), 'chest': (14, 0, 0), 'head': (20, 0, 0), 'thigh_L': (-16, -4, 0), 'shin_L': (30, 0, 0), 'foot_L': (-14, 0, 0),
                       'thigh_R': (-14, 4, 0), 'shin_R': (30, 0, 0), 'foot_R': (-16, 0, 0), 'at': (0, 0, -.045)})
    hang = lambda y: {bone: (0, y * by, 0) for bone, by in dict(sway).items()}
    left, right = mix(hang(-1), {'spine': (0, 7, 0), 'head': (0, 12, 0)}), mix(hang(1), {'spine': (0, -7, 0), 'head': (0, -12, 0)})
    return lambda rig: clip(rig, 'stunned', [(0, mix(bent, left)), (.3, mix(bent, {'head': (10, 0, 0), 'spine': (4, 0, 0)})), (.6, mix(bent, right)),
                                             (.9, mix(bent, {'head': (-8, 0, 0), 'spine': (-4, 0, 0)})), (1.2, None)], loop=True)


def claim(arm, reach=None, left=(.10, -.42, .42), **own):
    """On their knees, the left hand over the crown on the ground; `arm` is what the right one does meanwhile: a pose, or with
    `reach` where the right palm goes, and the angles of the model's own bones."""
    bow = {'spine': (14, 0, 0), 'chest': (14, 0, 0), 'head': (10, 0, 0)}
    knee = reach(mix(KNEES, bow), right=arm, left=left, **own) if reach else mix(KNEES, arm, bow, {'upper_arm_L': (-62, 10, 0), 'forearm_L': (-8, 0, 0)})
    return lambda rig: clip(rig, 'claim', [(0, knee), (.5, mix(knee, {'upper_arm_L': (-8, 0, 0), 'chest': (4, 0, 0)})), (1.0, mix(knee, {'upper_arm_L': (0, 8, 0), 'head': (4, 0, 6)})),
                                           (1.5, mix(knee, {'upper_arm_L': (6, 0, 0)})), (2.0, None)], loop=True)


def recall(lift, sway=()):
    hang = lambda x, y: {bone: (x * by, y * by, 0) for bone, by in dict(sway).items()}
    up = {'at': (0, 0, .015), 'chest': (-2, 0, 0)}
    return lambda rig: clip(rig, 'recall', [(0, mix(lift, hang(0, 1))), (.5, mix(lift, up, hang(1, 0))), (1.0, mix(lift, hang(0, -1))), (1.5, mix(lift, up, hang(-1, 0))), (2.0, None)], loop=True)


def death(hold, knees, down, seconds=1.3):
    """Struck, to the knees, then on the left side. `knees` and `down`: arms and tool in either."""
    hit = mix(hold, {'spine': (-10, 0, 0), 'chest': (-16, 0, 10), 'head': (-16, 0, 0), 'upper_arm_L': (-30, -40, 0), 'upper_arm_R': (-14, 18, 0), 'at': (0, .05, -.02)})
    low = mix(KNEES, knees, {'spine': (12, 0, 0), 'chest': (16, 0, 0), 'head': (26, 0, 0), 'cape': (-16, 0, 0)})
    lie = mix(down, {'root': (0, 82, 0), 'at': (-.35, .05, .16), 'thigh_L': (-34, 0, 0), 'shin_L': (60, 0, 0), 'thigh_R': (-14, 0, 0), 'shin_R': (44, 0, 0), 'spine': (12, 0, 0), 'chest': (12, 0, 0),
                     'head': (18, 10, 0), 'skirt_F': (-20, 0, 0), 'cape': (10, 0, 0)})
    return lambda rig: clip(rig, 'death', [(0, hold), (.133, hit), (.5, low), (.7, mix(low, {'spine': (4, 8, 0)})), (1.0, lie), (1.1, mix(lie, {'head': (0, 4, 0)})), (seconds, lie)])


def act(name, *keys):
    """One's own: (seconds, pose), …"""
    return lambda rig: clip(rig, name, list(keys))
