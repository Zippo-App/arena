"""How the hands move in each clip: wrists, fingers and thumbs. Used by animazioni.py, not on its own.

The library has no fingers and sometimes turns a wrist more than an arm can. Here every clip says how closed the hands
are, moment by moment, and the roll of the hand is shared with the forearm. The bones are those of scheletro.py.
"""
import numpy as np

from movimento import axis_angle, ease, qinv, qmul, qnorm

SIDES = (("Left", 1), ("Right", -1))
# Degrees: first joint of the fingers, second joint, thumb across the palm, thumb towards the fingers.
POSES = {
    "open": (-6, 4, -12, -6), "flat": (2, 6, 0, 0), "rest": (24, 34, 6, 4), "half": (48, 66, 12, 8),
    "claw": (-4, 58, -8, 14), "fist": (90, 112, 24, 12),
}
# The part of the roll of the hand that the bone of the forearm takes.
SHARE = .55
# An arm does not go much over these. What is over is reduced, not cut.
ROLL, BEND = 75., 42.

# The skeleton with five fingers: how much each finger bends compared to the numbers above, and its three joints.
FINGERS = {"Index": .82, "Middle": .95, "Ring": 1.08, "Pinky": 1.2}
JOINTS = (1., .62, .38)

# For each clip, moments from 0 to 1 and poses: of both hands, or of the left and then of the right one.
# The hit of an attack is at .40.
CAST = ((0, "half"), (.22, "claw"), (.38, "open"), (.62, "open"), (1, "rest"))
HANDS = {
    "Terra_Light1": "fist", "Terra_Light2": "fist", "Terra_Light3": "fist", "Terra_Heavy": "fist",
    "Terra_Frantuma": "fist", "Terra_Catapulta": "fist", "Terra_Eruzione": "fist", "Terra_Q": "fist",
    "Terra_Lancio": ((0, "claw"), (.33, "claw"), (.42, "open"), (.7, "open"), (1, "half")),
    "Terra_E": ((0, "half"), (.2, "fist"), (.8, "fist"), (1, "half")),
    "Terra_F": ((0, "half"), (.3, "claw"), (.42, "open"), (.75, "open"), (1, "half")),
    "Terra_Victory": "fist", "Terra_Idle": "fist", "Terra_Tired": "half",
    "Fuoco_Light1": CAST, "Fuoco_Light2": CAST, "Fuoco_Light3": CAST, "Fuoco_Heavy": CAST, "Fuoco_E": CAST,
    "Fuoco_Combustione": CAST, "Fuoco_Muro": CAST, "Fuoco_Vampa": CAST, "Fuoco_Q": CAST, "Fuoco_F": CAST,
    "Fuoco_Victory": "fist", "Fuoco_Tired": "half",
    # Slowly, like someone who plays with a flame.
    "Fuoco_Idle": (((0, "rest"), (.3, "claw"), (.55, "half"), (.8, "claw"), (1, "rest")),
                   ((0, "claw"), (.25, "rest"), (.5, "claw"), (.75, "half"), (1, "claw"))),
    "Comune_Dodge": ((0, "half"), (.35, "flat"), (.6, "half"), (1, "half")), "Comune_Land": ((0, "open"), (.4, "half"), (1, "rest")),
    "Comune_AirForward": "half", "Comune_AirBack": "open", "Comune_SitEdge": "rest", "Comune_SitGround": "rest", "Comune_Walk": "rest",
}
for _hit in ("Front", "Heavy", "Left", "Right", "Back"):
    HANDS["Comune_Hit" + _hit] = ((0, "half"), (.25, "open"), (1, "half"))
for _death in ("Back", "Forward", "Down"):
    HANDS["Comune_Death" + _death] = ((0, "open"), (.5, "half"), (1, "rest"))
for _way in ("F", "FL", "FR", "L", "R", "BL", "BR", "B"):
    HANDS["Terra_Run" + _way], HANDS["Fuoco_Run" + _way] = "fist", "half"


def soft_limit(degrees, limit):
    size = np.abs(degrees)
    return np.sign(degrees) * np.where(size > limit, limit + (size - limit) * .35, size)


def roll_and_bend(clip, side):
    """Rotation of the hand over the forearm, in the axes of the T pose, as a roll around the arm and a bend."""
    P, Q = clip.world()
    rest = clip.rest_world()
    fore, hand = clip.bone(side + "ForeArm"), clip.bone(side + "Hand")
    turned = lambda i: qmul(Q[:, i], qinv(rest[i]))
    relative = qmul(qinv(turned(fore)), turned(hand))
    straight = clip.copy()
    straight.R[:] = clip.rest[1]
    P = straight.world()[0][0]
    axis = (P[hand] - P[fore]) / np.linalg.norm(P[hand] - P[fore])
    roll = np.degrees(np.unwrap(2 * np.arctan2((relative[:, :3] * axis).sum(-1), relative[:, 3])))
    roll -= 360 * np.round(np.median(roll) / 360)
    bend = qmul(relative, qinv(axis_angle(np.tile(axis, (len(roll), 1)), roll)))
    bend = np.where(bend[:, 3:] < 0, -bend, bend)
    return axis, roll, bend


def calm_wrists(clip):
    """Brings the wrists back to what an arm can do."""
    result = clip.copy()
    for side, _ in SIDES:
        axis, roll, bend = roll_and_bend(clip, side)
        angle = np.degrees(2 * np.arccos(bend[:, 3].clip(-1, 1)))
        turn = bend[:, :3] / np.maximum(np.linalg.norm(bend[:, :3], axis=-1, keepdims=True), 1e-6)
        relative = qmul(axis_angle(turn, soft_limit(angle, BEND)), axis_angle(np.tile(axis, (len(roll), 1)), soft_limit(roll, ROLL)))
        _, Q = clip.world()
        rest = clip.rest_world()
        fore, hand = clip.bone(side + "ForeArm"), clip.bone(side + "Hand")
        change = qmul(qmul(Q[:, fore], qinv(rest[fore])), relative)
        parent = clip.parents[hand]
        result.R[:, hand] = qnorm(qmul(qinv(Q[:, parent]), qmul(change, np.broadcast_to(rest[hand], change.shape))))
    return result


def curl(track, count):
    """The four numbers of a hand for each frame."""
    if isinstance(track, str):
        track = ((0, track),)
    times, poses = np.array([t for t, _ in track], float), np.array([POSES[p] for _, p in track], float)
    if len(times) == 1:
        return np.repeat(poses, count, 0)
    phase = np.linspace(0, 1, count)
    after = np.searchsorted(times, phase, "right").clip(1, len(times) - 1)
    weight = ease((phase - times[after - 1]) / (times[after] - times[after - 1]))[:, None]
    return poses[after - 1] * (1 - weight) + poses[after] * weight


def without_roll(clip, bone, child):
    """World change of a bone without the turn around its own length: what follows it does not wring near the joint."""
    P, Q = clip.world()
    rest = clip.rest_world()
    turned = lambda i: qmul(Q[:, i], qinv(rest[i]))
    here, parent = clip.bone(bone), clip.parents[clip.bone(bone)]
    along = clip.rest_position(child) - clip.rest_position(bone)
    along = along / np.linalg.norm(along)
    relative = qmul(qinv(turned(parent)), turned(here))
    roll = qnorm(np.concatenate([along * (relative[:, :3] * along).sum(-1, keepdims=True), relative[:, 3:] + 1e-9], -1))
    return qmul(turned(parent), qmul(relative, qinv(roll)))


def five_fingers(clip, side, sign, hand, bends):
    """The same numbers of the hand, shared among five fingers with three joints each."""
    first, second, across, near = bends
    up = np.array([0, 1., 0])
    result = {}
    # A fist closes all together, an open hand has every finger on its own.
    alone = np.clip(1 - first / 90, 0, 1)
    for finger, more in FINGERS.items():
        along = clip.fingers[side + "Hand" + finger + "2"] - clip.fingers[side + "Hand" + finger + "1"]
        axis = np.cross(up, along)
        axis /= np.linalg.norm(axis)
        share = 1 + (more - 1) * alone
        degrees = first * share
        for joint in (1, 2, 3):
            if joint > 1:
                degrees = degrees + second * JOINTS[joint - 1] * share * 1.15
            result[f"{side}Hand{finger}{joint}"] = qmul(hand, axis_angle(np.tile(axis, (clip.count, 1)), degrees))
    around = lambda axis, degrees: axis_angle(np.tile(np.asarray(axis, float), (clip.count, 1)), degrees)
    for joint, more in ((1, 0.), (2, .22), (3, .5)):
        closed = np.clip(first, 0, 90) * more
        result[f"{side}HandThumb{joint}"] = qmul(hand, qmul(around((0, 1, 0), (across + closed) * sign),
                                                            around((0, 0, 1), -near * sign)))
    return result


def extra_bones(name, clip):
    """World change from the T pose of the bones that the library does not have. Axes of glTF."""
    _, Q = clip.world()
    rest = clip.rest_world()
    tracks = HANDS.get(name, "rest")
    if isinstance(tracks, str) or isinstance(tracks[0][0], (int, float)):
        tracks = (tracks, tracks)
    result = {}
    for (side, sign), track in zip(SIDES, tracks):
        turned = lambda bone: qmul(Q[:, clip.bone(bone)], qinv(rest[clip.bone(bone)]))
        axis, roll, _ = roll_and_bend(clip, side)
        first, second, across, near = curl(track, clip.count).T
        around = lambda a, degrees: axis_angle(np.tile(np.asarray(a, float) / np.linalg.norm(a), (clip.count, 1)), degrees)
        hand = turned(side + "Hand")
        result[side + "ForeArmTwist"] = qmul(turned(side + "ForeArm"), around(axis, roll * SHARE))
        # Fingers close towards the palm, that looks down in the T pose.
        fold = (.18 * sign, 0, 1)
        result[side + "HandMiddle4"] = qmul(hand, around(fold, -first * sign))
        result[side + "Fingers"] = qmul(hand, around(fold, -(first + second) * sign))
        result[side + "Thumb"] = qmul(hand, qmul(around((0, 1, 0), across * sign), around((0, 0, 1), -near * sign)))
        if clip.fingers:
            result.update(five_fingers(clip, side, sign, hand, (first, second, across, near)))
            result[side + "ArmTwist"] = without_roll(clip, side + "Arm", side + "ForeArm")
            result[side + "UpLegTwist"] = without_roll(clip, side + "UpLeg", side + "Leg")
    return {"mixamorig:" + bone: qnorm(change) for bone, change in result.items()}
