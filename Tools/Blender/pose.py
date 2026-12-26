"""The calm clips of the characters behind the menus, made by hand: sitting on the ground, sitting on an edge, walking.

Used by animazioni.py. Positions are in meters with y up and z where the character looks, the left side is +x.
The ground, or the edge where the character sits, is at height 0 under the hips.
"""
import numpy as np

from movimento import FPS, SPINE, Clip, axis_angle, from_to, qinv, qmul, qnorm, qrot, yaw

RIGHT_AXIS, FORWARD_AXIS = (1, 0, 0), (0, 0, 1)
SIDES = (("Left", 1), ("Right", -1))
# Height of the ankle and of the hips over the sole and over the seat: the boots and the armor are thick.
ANKLE, SEAT = .10, .17


def standing(source, seconds):
    """The T pose for the whole length of a clip."""
    frames = int(round(seconds * FPS)) + 1
    T = np.repeat(source.T[:1], frames, 0)
    R = np.repeat(source.rest[1][None], frames, 0)
    T[:, 0] = 0
    return Clip(source.names, source.parents, T, R, source.rest), np.arange(frames) / (frames - 1)


def wave(phase, cycles=1, delay=0.):
    return np.sin(2 * np.pi * (phase * cycles - delay))


def track(*columns):
    """A position for each frame, from numbers and curves."""
    return np.stack(np.broadcast_arrays(*(np.asarray(c, float) for c in columns)), -1)


def turned(clip, name, axis, degrees):
    """The rotation is given for each frame or once."""
    degrees = np.atleast_1d(np.asarray(degrees, float))
    clip.rotate_world(name, np.stack([axis_angle(axis, d) for d in degrees]))


def bend_back(clip, degrees):
    for name in SPINE:
        turned(clip, name, RIGHT_AXIS, np.asarray(degrees) / len(SPINE))


def limb(clip, names, target, pole):
    """Brings the end of an arm or of a leg on the target. The elbow, or the knee, goes towards the pole."""
    upper, lower, end = names
    P, _ = clip.world()
    root = P[:, clip.bone(upper)]
    a = np.linalg.norm(clip.T[:, clip.bone(lower)], axis=-1)
    b = np.linalg.norm(clip.T[:, clip.bone(end)], axis=-1)
    reach = target - root
    distance = np.linalg.norm(reach, axis=-1)
    direction = reach / distance[:, None]
    distance = distance.clip(np.abs(a - b) * 1.02, (a + b) * .997)
    pole = np.broadcast_to(np.asarray(pole, float), direction.shape)
    pole = pole - direction * (pole * direction).sum(-1, keepdims=True)
    pole = pole / np.linalg.norm(pole, axis=-1, keepdims=True)
    cosine = ((a ** 2 + distance ** 2 - b ** 2) / (2 * a * distance)).clip(-1, 1)
    middle = (direction * cosine[:, None] + pole * np.sqrt(1 - cosine ** 2)[:, None]) * a[:, None]
    point(clip, upper, lower, middle)
    point(clip, lower, end, direction * distance[:, None] - middle)


def point(clip, name, child, direction):
    """Turns a bone until its child is in the given direction."""
    P, _ = clip.world()
    now = P[:, clip.bone(child)] - P[:, clip.bone(name)]
    clip.rotate_world(name, from_to(now, np.broadcast_to(np.asarray(direction, float), now.shape)))


def face(clip, name, rotation):
    """Turns a bone like in the T pose, then by the given world rotation."""
    bone = clip.bone(name)
    _, Q = clip.world()
    goal = qmul(np.broadcast_to(rotation, Q[:, bone].shape), np.broadcast_to(clip.rest_world()[bone], Q[:, bone].shape))
    clip.R[:, bone] = qnorm(qmul(qinv(Q[:, clip.parents[bone]]), goal))


def leg(clip, side, ankle, knee, foot_pitch, foot_yaw=0.):
    limb(clip, (side + "UpLeg", side + "Leg", side + "Foot"), ankle, knee)
    pitch = np.atleast_1d(np.asarray(foot_pitch, float))
    face(clip, side + "Foot", np.stack([qmul(yaw(foot_yaw), axis_angle(RIGHT_AXIS, p)) for p in pitch]))


def arm(clip, side, wrist, elbow):
    limb(clip, (side + "Arm", side + "ForeArm", side + "Hand"), wrist, elbow)


def hips_at(clip, height, x=0., z=0.):
    """The height is that of the joints of the legs."""
    P, _ = clip.world()
    legs = (P[:, clip.bone("LeftUpLeg")] + P[:, clip.bone("RightUpLeg")]) / 2 - P[:, 0]
    clip.T[:, 0] = track(x, height, z) - legs


def look(clip, down, side):
    """Turns the head, half with the neck. The angles are in degrees from the horizon."""
    for name in ("Neck", "Head"):
        turned(clip, name, (0, 1, 0), np.asarray(side) / 2)
    turned(clip, "Head", RIGHT_AXIS, down)


def sit_on_ground(source):
    """The back on something behind, one leg along the ground, an arm resting on the other knee."""
    clip, t = standing(source, 6.)
    turned(clip, "Hips", RIGHT_AXIS, -24)
    hips_at(clip, SEAT)
    bend_back(clip, 6 + 1.6 * wave(t, 2))
    look(clip, 24 + 3 * wave(t, 1, .1), 10 * wave(t, 1, .3) - 6)

    leg(clip, "Left", track(.24, ANKLE + .01, .80), (.25, 1, 0), -16, 16)
    leg(clip, "Right", track(-.20, ANKLE - .02, .47), (-.16, 1, .2), 0, -8)

    P, _ = clip.world()
    knee = P[:, clip.bone("RightLeg")]
    arm(clip, "Right", knee + track(.05, .11 + .006 * wave(t, 2), .13), (-1, -.3, 0))
    point(clip, "RightHand", "RightHandMiddle4", track(.25, -.8, .55))
    arm(clip, "Left", track(.36, .13, .16), (.8, .2, -1))
    point(clip, "LeftHand", "LeftHandMiddle4", (.35, -.25, .9))
    return clip


def sit_on_edge(source):
    """The hands on the edge, the legs hanging and swinging in turn. The edge is 10 cm in front of the hips."""
    clip, t = standing(source, 4.8)
    hips_at(clip, SEAT)
    bend_back(clip, 15 + 1.5 * wave(t, 2))
    look(clip, 4 + 2 * wave(t, 1, .1), 13 * wave(t, 1))
    for (side, sign), delay in zip(SIDES, (0., .5)):
        swing = 11 * wave(t, 2, delay)
        thigh = np.radians(6)
        P, _ = clip.world()
        hip = P[:, clip.bone(side + "UpLeg")]
        length = np.linalg.norm(clip.T[0, clip.bone(side + "Leg")])
        shin = np.linalg.norm(clip.T[0, clip.bone(side + "Foot")])
        knee = hip + length * np.array([sign * .22, -np.sin(thigh), np.sqrt(1 - .22 ** 2) * np.cos(thigh)])
        angle = np.radians(swing + 4)
        ankle = knee + shin * track(0, -np.cos(angle), np.sin(angle))
        leg(clip, side, ankle, (sign * .1, .6, 1), 14 - swing * .8, sign * 8)
        arm(clip, side, track(sign * .36, .115, .04), (sign * .5, .2, -1))
        point(clip, side + "Hand", side + "HandMiddle4", (sign * .15, -.45, .9))
    return clip


WALK_SECONDS, WALK_CONTACT, WALK_STEP = 1.1, .6, .62


def walk(source):
    """A calm walk on the spot: a foot on the ground goes back while the other one comes forward."""
    clip, t = standing(source, WALK_SECONDS)
    step = 2 * np.pi
    turned(clip, "Hips", (0, 1, 0), -6 * np.cos(step * t))
    turned(clip, "Hips", FORWARD_AXIS, 2.5 * np.sin(step * t))
    hips_at(clip, .865 + .018 * -np.cos(2 * step * (t - .02)), .022 * np.sin(step * t))
    bend_back(clip, 4)
    for name in SPINE:
        turned(clip, name, (0, 1, 0), 13 * np.cos(step * t) / len(SPINE))
        turned(clip, name, FORWARD_AXIS, -2.5 * np.sin(step * t) / len(SPINE))
    look(clip, 2, -7 * np.cos(step * t))

    for (side, sign), start in zip(SIDES, (0., .5)):
        phase = (t - start) % 1.
        swing = ((phase - WALK_CONTACT) / (1 - WALK_CONTACT)).clip(0, 1)
        down = phase <= WALK_CONTACT
        # Leaves the ground at the speed of the ground and lands at the same speed.
        half, slope = WALK_STEP / 2, -WALK_STEP / WALK_CONTACT * (1 - WALK_CONTACT)
        s = swing
        air = (2 * s ** 3 - 3 * s ** 2 + 1) * -half + (s ** 3 - 2 * s ** 2 + s) * slope + (3 * s ** 2 - 2 * s ** 3) * half + (s ** 3 - s ** 2) * slope
        along = np.where(down, half - WALK_STEP * phase / WALK_CONTACT, air)
        # Heel first, then the whole foot, then the toes push.
        pitch = np.interp(phase, (0, .10, .38, WALK_CONTACT, .74, .92, 1), (-20, 0, 0, 38, 44, -16, -20))
        heel = np.interp(phase, (0, .10, .38, WALK_CONTACT, 1), (.02, 0, 0, .085, .02))
        height = ANKLE + heel + .06 * np.sin(np.pi * swing) ** 2
        leg(clip, side, track(sign * .10, height, along), (sign * .12, 0, 1), pitch, sign * 7)

        # The arm goes with the other leg.
        forward = -np.cos(step * (phase - .04))
        upper = np.radians(4 + 24 * forward)
        point(clip, side + "Arm", side + "ForeArm", track(sign * .28, -np.cos(upper), np.sin(upper)))
        lower = np.radians(26 + 34 * forward)
        point(clip, side + "ForeArm", side + "Hand", track(sign * .06, -np.cos(lower), np.sin(lower)))
        point(clip, side + "Hand", side + "HandMiddle4", track(-sign * .05, -np.cos(lower), np.sin(lower)))
    return clip
