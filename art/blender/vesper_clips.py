"""Lady Vesper's clips (docs/THEME.md §5). The sim says when; these only show it.

Her spells go off the moment the key is pressed, so their clips begin at the blow and are mostly follow-through. Her
attack is the one with a wind-up: its blow is a quarter of the way through, and the game stretches the clip to her speed.
"""
from clips import clip, mirrored, mix

# She leans on the pole a little, the free hand by the candles.
STAND = {'upper_arm_R': (-6, 6, 0), 'forearm_R': (-10, 0, 0), 'tool': (16, -6, 0), 'upper_arm_L': (4, -6, 0), 'forearm_L': (-12, 0, 0),
         'chest': (2, 0, -4), 'head': (2, 0, 6)}
LOW = {'chest': (3, 0, 0), 'spine': (1, 0, 0), 'upper_arm_L': (2, -2, 0), 'at': (0, 0, -.012), 'thigh_L': (-6, 0, 0), 'shin_L': (12, 0, 0),
       'foot_L': (-6, 0, 0), 'thigh_R': (-6, 0, 0), 'shin_R': (12, 0, 0), 'foot_R': (-6, 0, 0)}


def idle(rig):
    return clip(rig, 'idle', [(0, mix(STAND, {'lamp': (5, 0, 0)})), (.6, mix(STAND, LOW, {'lamp': (-1, 3, 0), 'cape': (2, 0, 0)})),
                              (1.2, mix(STAND, {'lamp': (-5, 0, 0), 'head': (0, 0, -8)})), (1.8, mix(STAND, LOW, {'lamp': (1, -3, 0), 'cape': (3, 0, 0)})), (2.4, None)], loop=True)


def run(rig):
    """The gown hides her legs, so the run is told by the hem, the hips, the bob and the lamp."""
    carry = {'upper_arm_R': (-34, 10, 0), 'forearm_R': (-42, 0, 0), 'tool': (94, 0, 0), 'cape': (24, 0, 0), 'skirt_B': (24, 0, 0),
             'spine': (9, 0, 0), 'chest': (10, 0, 0), 'head': (-14, 0, 0), 'forearm_L': (-62, 0, 0)}
    reach = {'thigh_L': (-34, 0, 0), 'shin_L': (8, 0, 0), 'thigh_R': (26, 0, 0), 'shin_R': (38, 0, 0), 'foot_R': (18, 0, 0), 'chest': (0, 4, 18), 'hips': (0, -5, -15),
             'skirt_F': (-26, 10, 0), 'skirt_L': (-24, -6, 0), 'skirt_R': (20, 2, 0), 'skirt_B': (4, -8, 0), 'at': (0, 0, -.05)}
    passing = {'thigh_L': (-4, 0, 0), 'shin_L': (12, 0, 0), 'thigh_R': (-14, 0, 0), 'shin_R': (72, 0, 0), 'skirt_F': (-8, 0, 0), 'skirt_B': (-6, 0, 0), 'at': (0, 0, .06)}
    other, crossing = mirrored(reach), mirrored(passing)
    swing_L, back_L = {'upper_arm_L': (38, -10, 0)}, {'upper_arm_L': (-44, -10, 0)}
    return clip(rig, 'run', [(0, mix(carry, reach, swing_L, {'lamp': (18, 14, 0), 'cape': (0, 6, 0)})), (.15, mix(carry, passing, {'lamp': (-6, 0, 0), 'cape': (12, 0, 0)})),
                             (.3, mix(carry, other, back_L, {'lamp': (18, -14, 0), 'cape': (0, -6, 0)})), (.45, mix(carry, crossing, {'lamp': (-6, 0, 0), 'cape': (12, 0, 0)})), (.6, None)], loop=True)


# Both feet apart, weight on the front one: what she throws from.
STEP = {'thigh_L': (-24, -4, 0), 'shin_L': (22, 0, 0), 'thigh_R': (16, 4, 0), 'shin_R': (10, 0, 0), 'skirt_F': (-14, 0, 0), 'skirt_B': (10, 0, 0), 'at': (0, -.04, -.045)}
FLING = mix(STEP, {'spine': (8, 0, 0), 'chest': (14, 0, 26), 'head': (-12, 0, -22), 'upper_arm_R': (-82, 8, 0), 'forearm_R': (-8, 0, 0), 'hand_R': (0, 0, 0),
                   'tool': (142, 0, 0), 'lamp': (-34, 0, 0), 'upper_arm_L': (34, -26, 0), 'forearm_L': (-24, 0, 0), 'cape': (22, 0, 0)})
DRAWN = {'spine': (-5, 0, 0), 'chest': (-9, 0, -26), 'head': (6, 0, 20), 'upper_arm_R': (-46, 34, 0), 'forearm_R': (-62, 0, 0), 'tool': (84, 0, 0), 'lamp': (26, 0, 0),
         'upper_arm_L': (-32, -14, 0), 'forearm_L': (-20, 0, 0), 'thigh_R': (8, 0, 0), 'thigh_L': (-8, 0, 0), 'at': (0, .03, -.02)}


def attack(rig):
    """The blow at 0.25 of it."""
    return clip(rig, 'attack', [(0, STAND), (.167, DRAWN), (.267, FLING), (.4, mix(FLING, {'chest': (4, 0, 6), 'lamp': (50, 0, 0)})), (.7, mix(STAND, {'lamp': (-14, 0, 0)})), (1.0667, STAND)])


def wick_bolt(rig):
    """Q: the flame flung off the lamp, straight on."""
    return clip(rig, 'q', [(0, mix(FLING, {'chest': (-10, 0, -20), 'lamp': (40, 0, 0)})), (.067, FLING), (.2, mix(FLING, {'chest': (6, 0, 10), 'lamp': (58, 0, 0)})), (.6, STAND)])


def lantern(rig):
    """W: a light lobbed from the left hand, and she looks after it."""
    thrown = mix(STEP, {'chest': (6, 0, -24), 'head': (-14, 0, 18), 'upper_arm_L': (-126, -10, 0), 'forearm_L': (-6, 0, 0), 'upper_arm_R': (14, 12, 0), 'forearm_R': (-14, 0, 0),
                        'tool': (0, 0, 0), 'cape': (14, 0, 0)})
    return clip(rig, 'w', [(0, mix(STEP, {'chest': (-4, 0, 16), 'upper_arm_L': (-60, -16, 0), 'forearm_L': (-56, 0, 0), 'tool': (12, 0, 0)})), (.1, thrown),
                           (.33, mix(thrown, {'upper_arm_L': (18, 0, 0), 'head': (-6, 0, 0)})), (.7, STAND)])


def snuff(rig):
    """E: the lamp brought down hard, the free hand pressing the light out."""
    down = {'thigh_L': (-46, -8, 0), 'shin_L': (70, 0, 0), 'foot_L': (-24, 0, 0), 'thigh_R': (-30, 8, 0), 'shin_R': (74, 0, 0), 'foot_R': (-44, 0, 0), 'at': (0, .02, -.17),
            'spine': (16, 0, 0), 'chest': (20, 0, 8), 'head': (4, 0, 0), 'upper_arm_L': (-62, -12, 0), 'forearm_L': (-14, 0, 0), 'hand_L': (34, 0, 0),
            'upper_arm_R': (-52, 16, 0), 'forearm_R': (-44, 0, 0), 'tool': (64, 0, 0), 'lamp': (-20, 0, 0), 'skirt_F': (-26, 0, 0), 'cape': (18, 0, 0)}
    return clip(rig, 'e', [(0, mix(STAND, {'chest': (-8, 0, 0), 'upper_arm_L': (-120, -10, 0)})), (.1, down), (.4, mix(down, {'at': (0, 0, .02), 'lamp': (12, 0, 0)})), (.8, STAND)])


def lights_out(rig):
    """R: the lamp held high, and every light around her goes."""
    high = {'spine': (-8, 0, 0), 'chest': (-14, 0, 0), 'head': (-18, 0, 0), 'upper_arm_R': (-148, 12, 0), 'forearm_R': (-10, 0, 0), 'tool': (152, 0, 0), 'lamp': (10, 0, 0),
            'upper_arm_L': (-20, -104, 0), 'forearm_L': (0, -20, 0), 'cape': (16, 0, 0), 'skirt_L': (0, -12, 0), 'skirt_R': (0, 12, 0), 'at': (0, 0, .02)}
    bowed = {'spine': (18, 0, 0), 'chest': (22, 0, 0), 'head': (22, 0, 0), 'upper_arm_R': (-40, 14, 0), 'forearm_R': (-30, 0, 0), 'tool': (52, 0, 0), 'upper_arm_L': (-30, -30, 0),
             'forearm_L': (-30, 0, 0), 'cape': (-4, 0, 0), 'at': (0, .02, -.03), 'thigh_L': (-14, 0, 0), 'shin_L': (22, 0, 0), 'thigh_R': (-10, 0, 0), 'shin_R': (22, 0, 0)}
    return clip(rig, 'r', [(0, mix(STAND, {'upper_arm_R': (-60, 0, 0), 'tool': (50, 0, 0)})), (.133, high), (.55, mix(high, {'lamp': (-14, 0, 0), 'chest': (-3, 0, 0)})), (.75, bowed), (1.2, STAND)])


def stunned(rig):
    slump = {'spine': (10, 0, 0), 'chest': (14, 0, 0), 'head': (20, 0, 0), 'upper_arm_L': (-22, -4, 0), 'forearm_L': (-8, 0, 0), 'upper_arm_R': (-20, 4, 0), 'forearm_R': (-20, 0, 0),
             'tool': (18, -12, 0), 'thigh_L': (-16, -4, 0), 'shin_L': (30, 0, 0), 'foot_L': (-14, 0, 0), 'thigh_R': (-14, 4, 0), 'shin_R': (30, 0, 0), 'foot_R': (-16, 0, 0), 'at': (0, 0, -.045)}
    left, right = {'spine': (0, 7, 0), 'head': (0, 12, 0), 'lamp': (0, -10, 0)}, {'spine': (0, -7, 0), 'head': (0, -12, 0), 'lamp': (0, 10, 0)}
    return clip(rig, 'stunned', [(0, mix(slump, left)), (.3, mix(slump, {'head': (10, 0, 0), 'spine': (4, 0, 0)})), (.6, mix(slump, right)),
                                 (.9, mix(slump, {'head': (-8, 0, 0), 'spine': (-4, 0, 0)})), (1.2, None)], loop=True)


def claim(rig):
    """On her knees, the free hand over the crown on the ground."""
    knee = {'thigh_L': (-6, -4, 0), 'shin_L': (88, 0, 0), 'thigh_R': (-6, 4, 0), 'shin_R': (88, 0, 0), 'at': (0, .05, -.41),
            'spine': (14, 0, 0), 'chest': (14, 0, 0), 'head': (10, 0, 0), 'upper_arm_L': (-62, 10, 0), 'forearm_L': (-8, 0, 0), 'upper_arm_R': (-34, 18, 0), 'forearm_R': (-30, 0, 0),
            'tool': (36, -8, 0), 'skirt_F': (-30, 0, 0), 'skirt_B': (34, 0, 0), 'skirt_L': (0, -20, 0), 'skirt_R': (0, 20, 0), 'cape': (16, 0, 0)}
    return clip(rig, 'claim', [(0, knee), (.5, mix(knee, {'upper_arm_L': (-8, 0, 0), 'chest': (4, 0, 0), 'lamp': (6, 0, 0)})), (1.0, mix(knee, {'upper_arm_L': (0, 8, 0), 'head': (4, 0, 6)})),
                               (1.5, mix(knee, {'upper_arm_L': (6, 0, 0), 'lamp': (-6, 0, 0)})), (2.0, None)], loop=True)


def recall(rig):
    """She lifts the lamp and lets it call her home."""
    lift = {'upper_arm_R': (-96, 6, 0), 'forearm_R': (-26, 0, 0), 'tool': (118, 0, 0), 'chest': (-5, 0, 8), 'head': (-16, 0, -10), 'upper_arm_L': (-34, 10, 0), 'forearm_L': (-58, 0, 30), 'cape': (5, 0, 0)}
    return clip(rig, 'recall', [(0, mix(lift, {'lamp': (0, 9, 0)})), (.5, mix(lift, {'lamp': (9, 0, 0), 'at': (0, 0, .015), 'chest': (-2, 0, 0)})), (1.0, mix(lift, {'lamp': (0, -9, 0)})),
                                (1.5, mix(lift, {'lamp': (-9, 0, 0), 'at': (0, 0, .015), 'chest': (-2, 0, 0)})), (2.0, None)], loop=True)


def death(rig):
    """Her light goes, then she does: to her knees, then down on her side."""
    hit = {'spine': (-10, 0, 0), 'chest': (-16, 0, 10), 'head': (-16, 0, 0), 'upper_arm_L': (-30, -40, 0), 'upper_arm_R': (-20, 24, 0), 'tool': (24, 0, 0), 'lamp': (30, 0, 0), 'at': (0, .05, -.02)}
    knees = {'thigh_L': (-6, -4, 0), 'shin_L': (88, 0, 0), 'thigh_R': (-6, 4, 0), 'shin_R': (88, 0, 0), 'at': (0, .05, -.41), 'spine': (12, 0, 0), 'chest': (16, 0, 0), 'head': (26, 0, 0),
             'upper_arm_L': (-10, -8, 0), 'upper_arm_R': (-24, 14, 0), 'forearm_R': (-26, 0, 0), 'tool': (40, -20, 0), 'skirt_F': (-30, 0, 0), 'skirt_B': (34, 0, 0), 'skirt_L': (0, -20, 0), 'skirt_R': (0, 20, 0)}
    down = {'root': (0, 82, 0), 'at': (-.35, .05, .16), 'thigh_L': (-34, 0, 0), 'shin_L': (60, 0, 0), 'thigh_R': (-14, 0, 0), 'shin_R': (44, 0, 0), 'spine': (12, 0, 0), 'chest': (12, 0, 0), 'head': (18, 10, 0),
            'upper_arm_L': (-46, 8, 0), 'forearm_L': (-20, 0, 0), 'upper_arm_R': (-70, 0, 0), 'forearm_R': (-20, 0, 0), 'tool': (90, 0, 0), 'lamp': (0, 0, 0), 'skirt_F': (-20, 0, 0), 'cape': (10, 0, 0)}
    return clip(rig, 'death', [(0, STAND), (.133, hit), (.5, knees), (.7, mix(knees, {'spine': (4, 8, 0)})), (1.0, down), (1.1, mix(down, {'head': (0, 4, 0)})), (1.3, down)])


ALL = (idle, run, attack, wick_bolt, lantern, snuff, lights_out, stunned, claim, recall, death)


def make(rig):
    return [one(rig) for one in ALL]
