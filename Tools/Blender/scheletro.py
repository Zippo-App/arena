"""The bones that make wrists and hands work, added to the skeleton shared by every character.

Used by personaggio.py when a character is made, not on its own. Three bones for each side:
  ForeArmTwist   takes a part of the roll of the hand, so the wrist does not close like a wrapped candy
  Fingers        the last two joints of the four fingers together; the first is HandMiddle4, that did not move anything
  Thumb          the whole thumb
The clips move them with the numbers of mani.py. No vertex follows more than four bones.
"""
import bpy
import numpy as np
from mathutils import Vector

SIDES = (("Left", 1), ("Right", -1))
# In the T pose, for the left side. Meters, z up, the character looks towards -y.
KNUCKLES, MIDDLE, TIPS = (.764, -.004, 1.431), (.811, -.014, 1.431), (.930, -.034, 1.420)
THUMB, THUMB_TIP = (.692, -.040, 1.402), (.778, -.056, 1.380)


def bone(name):
    return "mixamorig:" + name


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def add_bones(rig):
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    bones = rig.data.edit_bones
    for side, sign in SIDES:
        at = lambda p: Vector((p[0] * sign, p[1], p[2]))
        fore, hand, knuckles = (bones[bone(side + name)] for name in ("ForeArm", "Hand", "HandMiddle4"))
        knuckles.head, knuckles.tail = at(KNUCKLES), at(MIDDLE)
        middle = fore.head.lerp(hand.head, .5)
        for name, parent, head, tail in (("ForeArmTwist", fore, middle, hand.head.copy()), ("Fingers", knuckles, at(MIDDLE), at(TIPS)), ("Thumb", hand, at(THUMB), at(THUMB_TIP))):
            new = bones.new(bone(side + name))
            new.parent, new.head, new.tail = parent, head, tail
    bpy.ops.object.mode_set(mode="OBJECT")


def read(mesh, side):
    """Points of the mesh, seen as if they were on the left, and their weight on the forearm and on the hand."""
    points = np.array([v.co[:] for v in mesh.data.vertices]) * (1 if side == "Left" else -1, 1, 1)
    weights = {}
    for name in ("ForeArm", "Hand"):
        group = mesh.vertex_groups.get(bone(side + name))
        weights[name] = np.array([next((g.weight for g in v.groups if group and g.group == group.index), 0.) for v in mesh.data.vertices])
    return points, weights


def write(mesh, side, weights, where):
    for name, values in weights.items():
        group = mesh.vertex_groups.get(bone(side + name)) or mesh.vertex_groups.new(name=bone(side + name))
        for index in np.flatnonzero(where):
            if values[index] > .002:
                group.add([int(index)], float(values[index]), "REPLACE")
            else:
                group.remove([int(index)])


def share_body(body, rig):
    for side, _ in SIDES:
        points, old = read(body, side)
        total = old["ForeArm"] + old["Hand"]
        start, end = (np.array(rig.data.bones[bone("Left" + name)].head_local) for name in ("ForeArm", "Hand"))
        t = ((points - start) @ (end - start)) / ((end - start) @ (end - start))
        # The cuff is one solid piece and stays with the forearm. The hand turns inside it.
        hand = step(1.02, 1.13, t)
        fore = 1 - step(.25, .72, t)

        along = np.array(THUMB_TIP) - THUMB
        length = np.linalg.norm(along)
        reach = (points - THUMB) @ (along / length)
        far = np.linalg.norm(points - THUMB - np.outer(reach.clip(0, length), along / length), axis=1)
        thumb = step(-.004, .026, reach) * (1 - step(.026, .036, far))
        # Fingers bend over a short space, or they would look like rubber.
        first, last = step(KNUCKLES[0] - .012, KNUCKLES[0] + .012, points[:, 0]), step(MIDDLE[0] - .010, MIDDLE[0] + .010, points[:, 0])
        write(body, side, {
            "ForeArm": total * fore, "ForeArmTwist": total * (1 - fore) * (1 - hand), "Thumb": total * hand * thumb,
            "Hand": total * hand * (1 - thumb) * (1 - first), "HandMiddle4": total * hand * (1 - thumb) * first * (1 - last),
            "Fingers": total * hand * (1 - thumb) * first * last}, total > .002)


def share_parts(kit):
    """A guard on the forearm is solid: it rolls all together, half way between the elbow and the wrist."""
    for side, _ in SIDES:
        _, old = read(kit, side)
        write(kit, side, {"ForeArm": old["ForeArm"] * .4, "ForeArmTwist": old["ForeArm"] * .6}, old["ForeArm"] > .002)


def improve(body, kit):
    rig = body.find_armature()
    if bone("LeftThumb") not in rig.data.bones:
        add_bones(rig)
        share_body(body, rig)
        share_parts(kit)
