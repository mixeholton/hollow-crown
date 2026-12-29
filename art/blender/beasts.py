"""Heads, tails and paws for the Beastfolk (docs/THEME.md §4): out of the margins of old books, where hares carry letters and
herons fish. A beast's head, on a body as everybody has; the eyes are lit from within as all eyes are.
"""
import math

from hc import from_front
from people import LIGHT


def _neck(m, fur, front, thick=1.0):
    m.upright([(1.30, .080 * thick, .078 * thick, 0, .004), (1.37, .070 * thick, .072 * thick, 0, -.004), (1.44, .074 * thick, .080 * thick, 0, -.006)], 10,
              lambda band, a: front if from_front(a) < .8 else fur, ['chest', 'neck', 'head'])


def hare(m, fur, pale, dark, inner, ears=('ear_L', 'ear_R')):
    """A long head with a blunt nose, cheeks, whiskers, and ears as long again; each ear on a bone of its own."""
    _neck(m, fur, pale)
    # From the back of the skull forwards and down to the nose.
    m.loft([((0, .125, 1.560), (.030, 0, 0), (0, .010, .034)), ((0, .095, 1.565), (.092, 0, 0), (0, .022, .094)), ((0, .020, 1.565), (.126, 0, 0), (0, .020, .128)), ((0, -.070, 1.548), (.118, 0, 0), (0, .030, .112)),
            ((0, -.150, 1.518), (.090, 0, 0), (0, .034, .084)), ((0, -.215, 1.490), (.064, 0, 0), (0, .030, .062)), ((0, -.245, 1.478), (.036, 0, 0), (0, .018, .038))], 12,
           lambda band, a: pale if math.sin(a) < -.55 or (band > 3 and math.sin(a) < .1) else fur, 'head', caps=(True, True))
    m.box((0, -.250, 1.500), (.036, .022, .024), dark, 'head')
    m.box((0, -.238, 1.446), (.034, .030, .040), pale, 'head')  # two teeth and what is round them
    m.box((0, -.252, 1.440), (.022, .012, .034), '#EFE9DC', 'head')
    for s in (-1, 1):
        m.tube([(.050 * s, -.170, 1.478), (.072 * s, -.150, 1.470), (.078 * s, -.110, 1.480)], [.036, .042, .024], 7, pale, 'head')  # cheeks
        m.loft([((.080 * s, -.092, 1.588), (0, .046, 0), (0, 0, .040)), ((.101 * s, -.100, 1.588), (0, .036, 0), (0, 0, .030))], 8, dark, 'head', caps=(True, True))
        m.box((.098 * s, -.106, 1.589), (.018, .036, .030), LIGHT, 'head', turn=(0, 0, 14 * s))
        for k in range(3):
            m.tube([(.050 * s, -.205, 1.488 - .012 * k), (.165 * s, -.200, 1.505 - .040 * k)], [.0045, .002], 3, pale, 'head')
        ear = ears[0] if s > 0 else ears[1]
        rise = [(1.650, .026, .014, .030), (1.720, .046, .018, .046), (1.830, .056, .018, .072), (1.950, .048, .016, .100), (2.050, .028, .012, .122), (2.100, .006, .006, .132)]
        for paint, k, dy in ((fur, 1.0, 0), (inner, .66, -.011)):
            m.loft([((s * (.046 + (z - 1.65) * .20), y + dy, z), (wide * k, 0, 0), (0, deep, 0)) for z, wide, deep, y in rise], 7, lambda band, a, p=paint: dark if band == 4 and p == fur else p, ear, caps=(True, True))


EARS = [('ear_L', (.046, .030, 1.650), (.120, .110, 2.000), 'head'), ('ear_R', (-.046, .030, 1.650), (-.120, .110, 2.000), 'head')]


def heron(m, feather, white, black, bill, bill_dark, tuft='tuft'):
    """A long neck laid back in a bow, a narrow head with a black brow that runs out behind into two plumes, and the bill."""
    path = [(0, .020, 1.300), (0, .070, 1.390), (0, .085, 1.480), (0, .055, 1.570), (0, .010, 1.650), (0, -.020, 1.720)]
    m.tube(path, [.095, .076, .062, .056, .058, .062], 10, lambda band, a: white, ['chest', 'neck', {'neck': .5, 'head': .5}, 'head', 'head', 'head'])
    for s in (-1, 1):  # dark streaks down the front of it
        m.tube([(.022 * s, -.062, 1.660), (.026 * s, -.012, 1.570), (.028 * s, .020, 1.480), (.034 * s, -.004, 1.400)], [.008, .013, .013, .008], 4, black, ['head', 'head', {'neck': .5, 'head': .5}, 'neck'])
    m.loft([((0, .100, 1.752), (.020, 0, 0), (0, 0, .020)), ((0, .068, 1.752), (.060, 0, 0), (0, 0, .058)), ((0, .000, 1.752), (.078, 0, 0), (0, 0, .074)), ((0, -.070, 1.742), (.066, 0, 0), (0, 0, .062)), ((0, -.125, 1.730), (.042, 0, 0), (0, 0, .042))], 12,
           lambda band, a: feather if math.sin(a) > .80 else white, 'head', caps=(True, True))
    for s in (-1, 1):
        m.loft([((.052 * s, -.105, 1.772), (0, .012, 0), (0, 0, .010)), ((.074 * s, -.020, 1.788), (.008, 0, 0), (0, 0, .020)), ((.066 * s, .060, 1.790), (.010, 0, 0), (0, 0, .022)), ((.030 * s, .125, 1.785), (.012, 0, 0), (0, 0, .016))], 6, black, 'head', caps=(True, True))
        m.tube([(.022 * s, .110, 1.786), (.034 * s, .190, 1.772), (.046 * s, .270, 1.716), (.052 * s, .320, 1.640)], [.015, .014, .010, .003], 5, black, tuft)
        m.box((.066 * s, -.062, 1.750), (.018, .030, .028), LIGHT, 'head', turn=(0, 0, 10 * s))
    m.tube([(0, -.105, 1.742), (0, -.200, 1.728), (0, -.310, 1.706), (0, -.420, 1.680)], [.034, .025, .016, .004], 7, bill, 'head')
    m.tube([(0, -.105, 1.716), (0, -.200, 1.706), (0, -.300, 1.690), (0, -.390, 1.676)], [.026, .018, .011, .003], 6, bill_dark, 'head')
    m.box((0, -.140, 1.700), (.022, .060, .012), bill_dark, 'head')


TUFT = [('tuft', (0, .110, 1.786), (0, .300, 1.690), 'head')]


def otter(m, fur, pale, dark):
    """A broad flat head on a neck as thick as itself, small round ears, a wide pale muzzle with a black nose, and whiskers."""
    _neck(m, fur, pale, thick=1.42)
    m.loft([((0, .140, 1.540), (.050, 0, 0), (0, .010, .040)), ((0, .100, 1.545), (.124, 0, 0), (0, .012, .096)), ((0, .010, 1.552), (.156, 0, 0), (0, .010, .116)), ((0, -.080, 1.545), (.144, 0, 0), (0, .016, .100)),
            ((0, -.140, 1.525), (.108, 0, 0), (0, .020, .074)), ((0, -.170, 1.515), (.060, 0, 0), (0, .016, .046))], 14,
           lambda band, a: pale if math.sin(a) < -.25 else fur, 'head', caps=(True, True))
    for s in (-1, 1):
        m.loft([((.050 * s, -.110, 1.500), (.030, 0, 0), (0, 0, .030)), ((.046 * s, -.178, 1.494), (.052, 0, 0), (0, 0, .044)), ((.038 * s, -.208, 1.494), (.034, 0, 0), (0, 0, .030))], 9, pale, 'head', caps=(True, True))
        m.loft([((.070 * s, -.146, 1.584), (.024, 0, 0), (0, 0, .020)), ((.072 * s, -.158, 1.584), (.018, 0, 0), (0, 0, .014))], 7, dark, 'head', caps=(True, True))
        m.box((.071 * s, -.160, 1.585), (.032, .016, .022), LIGHT, 'head', turn=(0, 0, 12 * s))
        m.loft([((.118 * s, .030, 1.636), (.034, 0, 0), (0, 0, .034)), ((.126 * s, .008, 1.640), (.036, 0, 0), (0, 0, .036)), ((.128 * s, -.002, 1.640), (.020, 0, 0), (0, 0, .020))], 8, lambda band, a: dark if band else fur, 'head', caps=(True, True))
        for k in range(4):
            m.tube([(.066 * s, -.190, 1.502 - .012 * k), (.190 * s, -.185, 1.520 - .032 * k)], [.0045, .002], 3, '#EDE6D6', 'head')
    m.loft([((0, -.196, 1.532), (.030, 0, 0), (0, 0, .022)), ((0, -.226, 1.528), (.034, 0, 0), (0, 0, .022)), ((0, -.234, 1.526), (.018, 0, 0), (0, 0, .012))], 8, dark, 'head', caps=(True, True))
    m.box((0, -.196, 1.452), (.066, .020, .012), dark, 'head')


def otter_tail(m, fur, dark, bone='tail'):
    m.tube([(0, .110, .860), (0, .200, .700), (0, .300, .520), (0, .420, .340), (0, .560, .215), (0, .690, .180), (0, .760, .185)], [.092, .092, .084, .070, .052, .030, .006], 10,
           lambda band, a: dark if band > 3 else fur, ['hips', {'hips': .5, bone: .5}, bone, bone, bone, bone, bone])


OTTER_TAIL = [('tail', (0, .150, .800), (0, .420, .340), 'hips')]


def scut(m, fur, pale):
    """A hare's, white below."""
    m.loft([((0, .185, .900), (.036, 0, 0), (0, .010, .034)), ((0, .240, .930), (.058, 0, 0), (0, .018, .060)), ((0, .285, .980), (.042, 0, 0), (0, .016, .042)), ((0, .300, 1.025), (.006, 0, 0), (0, .004, .006))], 8,
           lambda band, a: pale if math.sin(a) > -.2 else fur, 'hips', caps=(True, True))


def wading(m, shank, cloth, thick=1.0):
    """A heron's legs: breeches to the knee, and from there bare shanks with a knob for a joint, on long toes."""
    for side, s in ((1, '_L'), (-1, '_R')):
        x = .10 * side
        thigh, shin = 'thigh' + s, 'shin' + s
        m.tube([(.085 * side, 0, .93), (.096 * side, -.008, .74), (x, -.012, .56), (x, -.010, .50)], [.092 * thick, .090 * thick, .074 * thick, .058 * thick], 8, cloth, [{'hips': .5, thigh: .5}, thigh, {thigh: .6, shin: .4}, shin])
        m.tube([(x, -.010, .54), (x, .000, .42), (x, .006, .33), (x, .012, .30), (x, .014, .27), (x, .020, .16), (x, .020, .05)], [.030, .025, .026, .036, .026, .023, .026], 7, shank, [{thigh: .5, shin: .5}] + [shin] * 6)
        foot = 'foot' + s
        for out in (-34, 0, 34):
            a = math.radians(out)
            m.tube([(x, .010, .040), (x + .085 * math.sin(a), .010 - .085 * math.cos(a), .034), (x + .185 * math.sin(a), .010 - .185 * math.cos(a), .014)], [.022, .017, .006], 5, shank, foot)
        m.tube([(x, .015, .035), (x, .100, .014)], [.018, .006], 5, shank, foot)


def paws(m, fur, dark, long=1.0, thick=1.0):
    """Bare legs that end in long feet, without a shoe."""
    for side, s in ((1, '_L'), (-1, '_R')):
        x = .10 * side
        m.tube([(x, -.012, .42), (x, .008, .30), (x, .022, .17), (x, .022, .07)], [.050 * thick, .050 * thick, .042 * thick, .044 * thick], 8, fur, 'shin' + s)
        m.loft([((x, .075, .040), (.030 * thick, 0, 0), (0, 0, .030)), ((x, .020, .055), (.050 * thick, 0, 0), (0, 0, .052)), ((x, -.080 * long, .046), (.056 * thick, 0, 0), (0, 0, .044)), ((x, -.170 * long, .034), (.050 * thick, 0, 0), (0, 0, .032)), ((x, -.215 * long, .024), (.022 * thick, 0, 0), (0, 0, .016))], 8,
               lambda band, a: dark if band == 3 else fur, 'foot' + s, caps=(True, True))


def goat(m, fur, pale, dark, horn, horn_dark, ears=('ear_L', 'ear_R')):
    """A long face with a straight nose, ears that hang out sideways, a beard, and horns that go up, back and round."""
    _neck(m, fur, pale, thick=1.18)
    m.loft([((0, .130, 1.590), (.036, 0, 0), (0, .010, .036)), ((0, .095, 1.600), (.100, 0, 0), (0, .020, .092)), ((0, .010, 1.605), (.124, 0, 0), (0, .020, .112)), ((0, -.080, 1.570), (.104, 0, 0), (0, .040, .094)),
            ((0, -.165, 1.510), (.078, 0, 0), (0, .044, .070)), ((0, -.232, 1.462), (.068, 0, 0), (0, .036, .056)), ((0, -.262, 1.440), (.040, 0, 0), (0, .022, .034))], 12,
           lambda band, a: pale if band > 3 or math.sin(a) < -.5 else fur, 'head', caps=(True, True))
    m.loft([((0, -.040, 1.722), (.030, 0, 0), (0, .006, .010)), ((0, -.120, 1.660), (.034, 0, 0), (0, .008, .012)), ((0, -.215, 1.556), (.022, 0, 0), (0, .008, .010))], 6, pale, 'head', caps=(True, True))  # a blaze
    for s in (-1, 1):
        m.box((.030 * s, -.270, 1.462), (.018, .012, .012), dark, 'head', turn=(30, 0, 20 * s))
        m.box((.092 * s, -.098, 1.616), (.030, .062, .046), dark, 'head', turn=(-22, 0, 22 * s))
        m.box((.095 * s, -.103, 1.616), (.030, .060, .030), LIGHT, 'head', turn=(-22, 0, 22 * s))
        m.box((.088 * s, -.088, 1.650), (.044, .076, .018), fur, 'head', turn=(-22, 14 * s, 8 * s))
        out = [(0, 0, .034, .016), (.070, -.012, .048, .016), (.160, -.040, .044, .013), (.240, -.080, .010, .005)]
        ear = ears[0] if s > 0 else ears[1]
        for paint, k, dy in ((fur, 1.0, 0), (pale, .62, -.010)):
            m.loft([((s * (.104 + x), .040 + dy, 1.640 + z), (0, thick, 0), (0, thick * .4, high * k)) for x, z, high, thick in out], 7, paint, ear, caps=(True, True))
        curl = [(.056, .010, 1.690), (.078, .060, 1.790), (.108, .150, 1.850), (.146, .245, 1.830), (.184, .300, 1.740), (.216, .290, 1.640), (.242, .230, 1.580), (.262, .165, 1.580)]
        m.tube([(x * s, y, z) for x, y, z in curl], [.044, .042, .040, .037, .032, .025, .016, .004], 8, lambda band, a: horn_dark if band % 2 else horn, 'head', caps=(True, True))
    m.loft([((0, -.190, 1.430), (.036, 0, 0), (0, .030, 0)), ((0, -.200, 1.370), (.040, 0, 0), (0, .034, 0)), ((0, -.215, 1.290), (.026, 0, 0), (0, .022, 0)), ((0, -.232, 1.220), (.004, 0, 0), (0, .004, 0))], 7, pale, 'head', caps=(True, True))


def hooves(m, fur, dark, thick=1.0):
    """Shaggy below the knee, and cloven at the bottom."""
    for side, s in ((1, '_L'), (-1, '_R')):
        x = .10 * side
        m.tube([(x, -.012, .46), (x, .010, .36), (x, .026, .26), (x, .020, .16), (x, .008, .10)], [.064 * thick, .068 * thick, .062 * thick, .070 * thick, .040 * thick], 9, fur, 'shin' + s)
        for t in (-1, 1):
            m.loft([((x + .026 * t, .000, .125), (.026, 0, 0), (0, .034, 0)), ((x + .030 * t, -.018, .060), (.031, 0, 0), (0, .048, 0)), ((x + .033 * t, -.036, .004), (.034, 0, 0), (0, .064, 0))], 7, dark, 'foot' + s, caps=(True, True))
