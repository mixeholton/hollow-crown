"""Puts hands and tools where they are wanted: from a body's pose and points in metres to the angles clips.py takes.

`Reach(extra)` knows the skeleton with a model's own bones. Called with a pose of the body it gives the whole pose:
`right` and `left` are where the palms go (a point, or (bone, point) for a place on a tool as it is modelled), and any
bone of the model's own, given as angles, is held at those angles to the ground whatever the arm does.
"""
import math

from mathutils import Euler, Quaternion, Vector

import hc

PALM = Vector((-.025, -.065, -.05))  # from the right wrist to what the hand closes on


def _quaternion(x, y, z):
    return Euler([math.radians(a) for a in (x, y, z)], 'XYZ').to_quaternion()


def _angles(q):
    return tuple(math.degrees(a) for a in q.to_euler('XYZ'))


class Reach:
    def __init__(self, extra=()):
        self.bones = {b: (Vector(h), p) for b, h, t, p in hc.SPINE + list(extra) + hc.CLOTH}
        limb = [x[0] for x in hc.LEFT]
        for b, h, t, p in hc.LEFT:
            for s, side in (('_L', 1), ('_R', -1)):
                self.bones[b + s] = (Vector((h[0] * side, h[1], h[2])), p + s if p in limb else p)
        self.own = [e[0] for e in extra]

    def turned(self, pose, bone):
        """How a bone stands in the room, and where its head is."""
        head, parent = self.bones[bone]
        mine = _quaternion(*pose.get(bone, (0, 0, 0)))
        if parent is None:
            return mine, head + Vector(pose.get('at', (0, 0, 0)))
        turn, at = self.turned(pose, parent)
        return turn @ mine, at + turn @ (head - self.bones[parent][0])

    def point(self, pose, bone, rest):
        """Where a point of a bone, given as it is modelled, is in this pose."""
        turn, at = self.turned(pose, bone)
        return at + turn @ (Vector(rest) - self.bones[bone][0])

    def _arm(self, pose, s, target, elbow):
        side = 1 if s == '_L' else -1
        up, fore, hand = 'upper_arm' + s, 'forearm' + s, 'hand' + s
        pose[hand] = (0, 0, 0)
        palm = Vector((-PALM.x * side, PALM.y, PALM.z))
        chest, _ = self.turned(pose, 'chest')
        a, b = (self.bones[fore][0] - self.bones[up][0]), (self.bones[hand][0] - self.bones[fore][0])
        turn = Quaternion()
        for _ in range(8):  # the palm turns with the arm that carries it
            _, shoulder = self.turned(pose, up)
            way = target - turn @ palm - shoulder
            far = max(abs(a.length - b.length) + .01, min(a.length + b.length - .004, way.length))
            way.normalize()
            along = (a.length ** 2 - b.length ** 2 + far ** 2) / (2 * far)
            out = Vector((elbow[0] * side, elbow[1], elbow[2]))
            out = (out - way * out.dot(way)).normalized()
            bend = shoulder + way * along + out * math.sqrt(max(0, a.length ** 2 - along ** 2))
            upper = (chest @ a).rotation_difference(bend - shoulder) @ chest
            turn = (upper @ b).rotation_difference(shoulder + way * far - bend) @ upper
        pose[up], pose[fore] = _angles(chest.inverted() @ upper), _angles(upper.inverted() @ turn)

    def __call__(self, body, right=None, left=None, elbow=(.55, .35, -1), elbow_left=None, **own):
        pose = dict(body)
        for s, target in (('_R', right), ('_L', left)):
            self._own(pose, own, s)
            if target is not None:
                if isinstance(target[0], str):
                    target = self.point(pose, *target)
                self._arm(pose, s, Vector(target), elbow_left if s == '_L' and elbow_left else elbow)
            self._own(pose, own, s)
        return pose

    def _own(self, pose, own, s):
        """The model's own bones, held to the ground's angles; parents first, as they are listed."""
        for bone in self.own:
            if bone in own:
                parent, _ = self.turned(pose, self.bones[bone][1])
                pose[bone] = _angles(parent.inverted() @ _quaternion(*own[bone]))
