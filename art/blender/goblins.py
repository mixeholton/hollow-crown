"""What every goblin has (docs/THEME.md §4): they live in what the big folk threw away or forgot, and wear it. A head too large for
the neck under it, ears that say what the mouth does not, a nose to find things with, and flat bare feet. The eyes are lit from within.
"""
import math

from hc import from_front
from people import LIGHT

TEETH = '#E8DFC2'


def head(m, skin, light, dark, wide=1.0, nose=1.0, ear=1.0, droop=0.0, grin=1.0):
    """`ear` is how long the ears are and `droop` how far they hang; each is on a bone of its own (`EARS`)."""
    m.upright([(1.30, .064, .064, 0, .010), (1.38, .056, .058, 0, -.004), (1.44, .062, .066, 0, -.012)], 9, skin, ['chest', 'neck', 'head'])
    w = wide
    m.upright([(1.405, .040 * w, .046, 0, -.076), (1.425, .098 * w, .108, 0, -.046), (1.475, .150 * w, .150, 0, -.026), (1.545, .186 * w, .172, 0, -.006), (1.625, .200 * w, .182, 0, .004), (1.700, .182 * w, .174, 0, .012), (1.770, .120 * w, .124, 0, .016), (1.796, .020, .020, 0, .018)], 14,
              lambda band, a: light if band < 3 and from_front(a) < .9 else skin, 'head', caps=(True, True))
    n = nose
    m.tube([(0, -.150, 1.592), (0, -.205, 1.580), (0, -.205 - .080 * n, 1.545), (0, -.205 - .118 * n, 1.505), (0, -.205 - .112 * n, 1.488)], [.022, .034, .038, .030, .010], 8, lambda band, a: light if band > 1 else skin, 'head')
    for s in (-1, 1):
        m.tube([(.022 * s, -.182, 1.562), (.040 * s, -.196, 1.556)], [.016, .018], 5, skin, 'head')
        m.box((.082 * w * s, -.158, 1.612), (.066, .022, .046), dark, 'head', turn=(0, 8 * s, 18 * s))
        m.box((.080 * w * s, -.168, 1.611), (.050, .016, .032), LIGHT, 'head', turn=(0, 8 * s, 18 * s))
        m.box((.084 * w * s, -.168, 1.648), (.092, .040, .020), skin, 'head', turn=(12, -16 * s, 18 * s))
        m.box((.050 * w * s, -.172, 1.484), (.096 * grin, .030, .014), dark, 'head', turn=(0, -14 * s, 26 * s))
        m.box((.050 * w * s, -.186, 1.493), (.016, .014, .026), TEETH, 'head', taper=.5)
        root, bone = (.176 * w * s, .010, 1.612), 'ear_L' if s > 0 else 'ear_R'
        out = [(0, .0, .046, .030), (.075, .010, .078, .026), (.170, .036, .070, .020), (.280, .072, .040, .014), (.370, .104, .008, .005)]
        for paint, k, dy in ((skin, 1.0, 0), (light, .62, -.014)):
            m.loft([((root[0] + s * x * ear, root[1] + y + dy, root[2] + x * ear * (.34 - droop) - droop * 1.3 * (x * ear) ** 2), (0, thick, 0), (0, thick * .4, high * k)) for x, y, high, thick in out], 7, paint, bone, caps=(True, True))


EARS = [('ear_L', (.176, .010, 1.612), (.400, .060, 1.690), 'head'), ('ear_R', (-.176, .010, 1.612), (-.400, .060, 1.690), 'head')]


def feet(m, skin, nail, long=1.0, thick=.86):
    """Thin shanks from the knee down, and on the end of them feet for somebody else."""
    for side, s in ((1, '_L'), (-1, '_R')):
        x = .10 * side
        m.tube([(x, -.012, .46), (x, .004, .34), (x, .018, .20), (x, .020, .07)], [.048 * thick, .056 * thick, .040 * thick, .044 * thick], 7, skin, 'shin' + s)
        m.loft([((x, .085, .034), (.034, 0, 0), (0, 0, .030)), ((x, .030, .058), (.050, 0, 0), (0, 0, .056)), ((x, -.080 * long, .044), (.066, 0, 0), (0, 0, .042)), ((x + .006 * side, -.165 * long, .030), (.078, 0, 0), (0, 0, .028))], 8, skin, 'foot' + s, caps=(True, True))
        for k in (-1, 0, 1):
            m.box((x + .006 * side + .046 * k, -.200 * long + .012 * abs(k), .026), (.038, .070, .042), skin, 'foot' + s, turn=(0, 0, -10 * k))
            m.box((x + .006 * side + .046 * k, -.238 * long + .012 * abs(k), .024), (.024, .018, .020), nail, 'foot' + s)


# How they all stand: knees never quite straight, the head pushed out ahead of the feet.
STOOP = {'thigh_L': (-26, -8, 0), 'shin_L': (42, 0, 0), 'foot_L': (-16, 0, 0), 'thigh_R': (-16, 8, 0), 'shin_R': (42, 0, 0), 'foot_R': (-26, 0, 0), 'at': (0, .02, -.075), 'spine': (12, 0, 0), 'chest': (10, 0, 0), 'head': (-22, 0, 0)}
SCUTTLE = {'spine': (8, 0, 0), 'chest': (6, 0, 0), 'head': (-12, 0, 0), 'at': (0, 0, -.03)}


def ears(back=0, off=0, up=0):
    """`back`: laid back, `off`: the left one does something else, `up`: pricked."""
    return {'ear_L': (0, -up, back + off), 'ear_R': (0, up, -back)}
