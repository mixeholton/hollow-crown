"""Shared parts for Hollow Crown's models (docs/THEME.md): shapes with flat painted colour, the one skeleton, pictures.

A model faces Blender's -Y (Unity's +Z after export), stands on z = 0, and one unit is a metre. Its right is -X.
"""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

BODY, TEAM, GLOW = 0, 1, 2
FRONT = -math.pi / 2


def linear(hexa):
    """'#RRGGBB' as linear light, which is what Blender mixes in."""
    c = [int(hexa[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


def from_front(angle):
    """How far an angle round the body is from straight ahead, 0 to pi."""
    d = (angle - FRONT) % (2 * math.pi)
    return min(d, 2 * math.pi - d)


class Model:
    """Collects vertices, faces, colours and bone weights; build() makes one mesh of them."""

    def __init__(self, seed=1):
        self.verts, self.faces, self.mats, self.cols, self.weights = [], [], [], [], []
        self.rng = random.Random(seed)

    def _vert(self, p, weight):
        self.verts.append(Vector(p))
        self.weights.append({weight: 1.0} if isinstance(weight, str) else weight(self.verts[-1]) if callable(weight) else weight)
        return len(self.verts) - 1

    def _face(self, ids, paint):
        colour, mat = paint if isinstance(paint, tuple) else (paint, BODY)
        tint = 1 + self.rng.uniform(-0.07, 0.07)  # no two facets quite alike: reads as painted
        self.faces.append(ids)
        self.mats.append(mat)
        self.cols.append([min(1, x * tint) for x in linear(colour)])

    def loft(self, rings, segs, paint, weight, shape=None, arc=None, caps=(False, False)):
        """Rings (centre, u, v) joined into a skin. `paint` is a colour, (colour, material) or f(band, angle);
        `weight` a bone, one per ring, or f(point); `shape` f(ring, angle) gives (scale, rise); `arc` leaves it open."""
        a0, a1 = arc or (0, 2 * math.pi)
        count = segs + 1 if arc else segs
        angles = [a0 + (a1 - a0) * s / segs for s in range(count)]
        ids = []
        for i, (c, u, v) in enumerate(rings):
            row = []
            for a in angles:
                scale, rise = shape(i, a) if shape else (1, 0)
                p = Vector(c) + (Vector(u) * math.cos(a) + Vector(v) * math.sin(a)) * scale + Vector((0, 0, rise))
                row.append(self._vert(p, weight(p) if callable(weight) else weight[i] if isinstance(weight, list) else weight))
            ids.append(row)
        pick = paint if callable(paint) else lambda band, angle: paint
        for i in range(len(rings) - 1):
            for s in range(segs):
                t = (s + 1) % count
                self._face([ids[i][s], ids[i][t], ids[i + 1][t], ids[i + 1][s]], pick(i, (angles[s] + (a1 - a0) / segs / 2)))
        if caps[0]:
            self._face(ids[0][::-1], pick(0, 0))
        if caps[1]:
            self._face(ids[-1], pick(len(rings) - 2, 0))

    def upright(self, profile, segs, paint, weight, **more):
        """A loft up the z axis: (z, rx, ry) or (z, rx, ry, x, y) a ring."""
        self.loft([((p[3] if len(p) > 3 else 0, p[4] if len(p) > 4 else 0, p[0]), (p[1], 0, 0), (0, p[2], 0)) for p in profile],
                  segs, paint, weight, **more)

    def tube(self, points, radii, segs, paint, weight, caps=(True, True)):
        points = [Vector(p) for p in points]
        if not isinstance(radii, (list, tuple)):
            radii = [radii] * len(points)
        rings, side = [], None
        for i, p in enumerate(points):
            along = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            if side is None:
                side = along.cross(Vector((0, 1, 0)) if abs(along.y) < 0.9 else Vector((1, 0, 0)))
            side = (side - along * side.dot(along)).normalized()
            rings.append((p, side * radii[i], along.cross(side) * radii[i]))
        self.loft(rings, segs, paint, weight, caps=caps)

    def ring(self, centre, radius, thick, paint, weight, axis=(0, 0, 1), segs=10):
        turn = Vector((0, 0, 1)).rotation_difference(Vector(axis))
        rings = []
        for i in range(segs + 1):
            a = 2 * math.pi * i / segs
            out = turn @ Vector((math.cos(a), math.sin(a), 0))
            rings.append((Vector(centre) + out * radius, out * thick, (turn @ Vector((0, 0, 1))) * thick))
        self.loft(rings, 4, paint, weight)

    def box(self, centre, size, paint, weight, turn=(0, 0, 0), taper=1.0):
        """A box; `taper` scales its top, `turn` is degrees about x, y, z."""
        m = (Matrix.Rotation(math.radians(turn[2]), 3, 'Z') @ Matrix.Rotation(math.radians(turn[1]), 3, 'Y')
             @ Matrix.Rotation(math.radians(turn[0]), 3, 'X'))
        ids = []
        for z in (-0.5, 0.5):
            k = taper if z > 0 else 1
            for x, y in ((-0.5, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5)):
                ids.append(self._vert(Vector(centre) + m @ Vector((x * size[0] * k, y * size[1] * k, z * size[2])), weight))
        for f in ((3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            self._face([ids[k] for k in f], paint)

    def build(self, name, rig, team='#336BD9', glow='#FFA63D'):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], self.faces)
        for m in (material('Body'), material('Team', flat=team), material('Glow', shine=glow)):
            mesh.materials.append(m)
        colours = mesh.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
        for poly, mat, col in zip(mesh.polygons, self.mats, self.cols):
            poly.material_index = mat
            for k in poly.loop_indices:
                # Darker towards the ground: a cheap shadow that costs the game nothing.
                shade = 0.72 + 0.28 * min(1, self.verts[mesh.loops[k].vertex_index].z / 1.1)
                colours.data[k].color = [c * shade for c in col] + [1]
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        for bone in rig.data.bones:
            obj.vertex_groups.new(name=bone.name)
        for i, weights in enumerate(self.weights):
            total = sum(weights.values())
            for bone, w in weights.items():
                if w > 0.001:
                    obj.vertex_groups[bone].add([i], w / total, 'REPLACE')
        obj.parent = rig
        obj.modifiers.new('Rig', 'ARMATURE').object = rig
        return obj


def material(name, flat=None, shine=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    p = m.node_tree.nodes['Principled BSDF']
    p.inputs['Roughness'].default_value = 0.8
    if shine:
        p.inputs['Base Color'].default_value = linear(shine) + [1]
        p.inputs['Emission Color'].default_value = linear(shine) + [1]
        p.inputs['Emission Strength'].default_value = 1.2
    elif flat:
        p.inputs['Base Color'].default_value = linear(flat) + [1]
    else:
        n = m.node_tree.nodes.new('ShaderNodeVertexColor')
        n.layer_name = 'Col'
        m.node_tree.links.new(n.outputs['Color'], p.inputs['Base Color'])
    return m


# The one skeleton: bone, head, tail, parent. L is the model's left (+X); R mirrors it. Tools are added by each model.
SPINE = [('root', (0, 0, 0), (0, 0, 0.2), None), ('hips', (0, 0, 0.90), (0, 0, 1.02), 'root'),
         ('spine', (0, 0, 1.02), (0, 0, 1.16), 'hips'), ('chest', (0, 0, 1.16), (0, 0, 1.34), 'spine'),
         ('neck', (0, 0, 1.34), (0, 0, 1.40), 'chest'), ('head', (0, 0, 1.40), (0, 0, 1.72), 'neck')]
LEFT = [('upper_arm', (0.18, 0, 1.28), (0.31, 0.02, 1.05), 'chest'), ('forearm', (0.31, 0.02, 1.05), (0.38, -0.11, 0.85), 'upper_arm'),
        ('hand', (0.38, -0.11, 0.85), (0.40, -0.16, 0.75), 'forearm'), ('thigh', (0.09, 0, 0.90), (0.10, -0.01, 0.50), 'hips'),
        ('shin', (0.10, -0.01, 0.50), (0.10, 0.02, 0.10), 'thigh'), ('foot', (0.10, 0.02, 0.10), (0.10, -0.14, 0.03), 'shin')]
CLOTH = [('skirt_F', (0, -0.10, 0.88), (0, -0.36, 0.12), 'hips'), ('skirt_B', (0, 0.10, 0.88), (0, 0.42, 0.12), 'hips'),
         ('skirt_L', (0.12, 0, 0.88), (0.40, 0, 0.12), 'hips'), ('skirt_R', (-0.12, 0, 0.88), (-0.40, 0, 0.12), 'hips'),
         ('cape', (0, 0.12, 1.28), (0, 0.45, 0.25), 'chest')]


def skeleton(name, extra=()):
    data = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    flip = lambda p: (-p[0], p[1], p[2])
    pair = lambda b, side: b + side if b in [x[0] for x in LEFT] else b
    bones = SPINE + [(b + '_L', h, t, pair(p, '_L')) for b, h, t, p in LEFT] \
        + [(b + '_R', flip(h), flip(t), pair(p, '_R')) for b, h, t, p in LEFT] + CLOTH + list(extra)
    for bone, head, tail, parent in bones:
        e = data.edit_bones.new(bone)
        e.head, e.tail = head, tail
        if parent:
            e.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    for p in rig.pose.bones:
        p.rotation_mode = 'QUATERNION'
    return rig


def turn(rig, bone, x=0, y=0, z=0):
    """Turns a bone by degrees about the model's own axes (not the bone's), on top of whatever its parents do."""
    p = rig.pose.bones[bone]
    want = Quaternion((0, 0, 1), math.radians(z)) @ Quaternion((0, 1, 0), math.radians(y)) @ Quaternion((1, 0, 0), math.radians(x))
    rest = p.bone.matrix_local.to_quaternion()
    p.rotation_quaternion = rest.inverted() @ want @ rest


def skirt_weight(p, waist=0.90, length=0.55):
    """Cloth below the waist: the hips' at the top, more and more the four skirt bones' further down, by side."""
    down = max(0, min(1, (waist - p.z) / length))
    out = {'hips': 1 - down}
    around = math.atan2(p.y, p.x)
    for bone, a in (('skirt_L', 0), ('skirt_B', math.pi / 2), ('skirt_R', math.pi), ('skirt_F', -math.pi / 2)):
        out[bone] = down * max(0, math.cos(around - a)) ** 2
    return out


def studio():
    """Candlelight against ruin: a warm key, a cold rim, a stone floor."""
    s = bpy.context.scene
    s.view_settings.view_transform = 'Standard'
    s.world = bpy.data.worlds.new('Studio')
    s.world.use_nodes = True
    s.world.node_tree.nodes['Background'].inputs[0].default_value = linear('#5B5968') + [1]
    s.world.node_tree.nodes['Background'].inputs[1].default_value = 0.55
    for name, energy, colour, turned in (('Key', 3.0, '#FFE2BC', (50, 0, -35)), ('Rim', 1.5, '#C9D2F2', (60, 0, 150))):
        light = bpy.data.lights.new(name, 'SUN')
        light.energy, light.color, light.angle = energy, linear(colour), 0.1
        o = bpy.data.objects.new(name, light)
        o.rotation_euler = [math.radians(d) for d in turned]
        s.collection.objects.link(o)
    bpy.ops.mesh.primitive_plane_add(size=60)
    floor = bpy.context.object
    floor.name = 'Floor'
    floor.data.materials.append(material('Floor', flat='#5C6654'))
    return floor


def picture(path, look_from, look_at=(0, 0, 1.05), size=(600, 860), lens=70):
    s = bpy.context.scene
    if s.camera is None:
        s.camera = bpy.data.objects.new('Camera', bpy.data.cameras.new('Camera'))
        s.collection.objects.link(s.camera)
    s.camera.location = look_from
    s.camera.data.lens = lens
    s.camera.rotation_euler = (Vector(look_at) - Vector(look_from)).to_track_quat('-Z', 'Y').to_euler()
    s.render.resolution_x, s.render.resolution_y = size
    s.render.filepath = path
    bpy.ops.render.render(write_still=True)


def export(path, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                             axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', colors_type='SRGB',
                             mesh_smooth_type='FACE', bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.4)
