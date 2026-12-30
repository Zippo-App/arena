"""The calm clips of the characters behind the menus, made by hand: sitting on the ground, sitting on an edge, walking.

Used by animazioni.py. Positions are in meters with y up and z where the character looks, the left side is +x.
The ground, or the edge where the character sits, is at height 0 under the hips.
"""
import numpy as np

from movimento import FPS, SPINE, Clip, axis_angle, ease, from_to, qinv, qmul, qnorm, qrot, yaw

RIGHT_AXIS, FORWARD_AXIS = (1, 0, 0), (0, 0, 1)
SIDES = (("Left", 1), ("Right", -1))
# Height of the ankle and of the hips over the sole and over the seat: the boots and the armor are thick.
ANKLE, SEAT = .10, .17
# Length of the legs compared to the first skeleton, set by animazioni.py.
LEGS = 1.


def standing(source, seconds):
    """The T pose for the whole length of a clip."""
    frames = int(round(seconds * FPS)) + 1
    T = np.repeat(source.T[:1], frames, 0)
    R = np.repeat(source.rest[1][None], frames, 0)
    T[:, 0] = 0
    return Clip(source.names, source.parents, T, R, source.rest), np.arange(frames) / (frames - 1)


def wave(phase, cycles=1, delay=0.):
    return np.sin(2 * np.pi * (phase * cycles - delay))


def keys(phase, *pairs):
    """Moves softly from a value to the next one. Every pair is a moment of the clip, from 0 to 1, and its value."""
    times, values = np.array(pairs, float).T
    after = np.searchsorted(times, phase, "right").clip(1, len(times) - 1)
    weight = ease((phase - times[after - 1]) / (times[after] - times[after - 1]))
    return values[after - 1] * (1 - weight) + values[after] * weight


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
    """The back on something behind, one leg along the ground, an arm resting on the other knee. Looks right, then left."""
    clip, t = standing(source, 9.)
    turned(clip, "Hips", RIGHT_AXIS, -24)
    hips_at(clip, SEAT)
    side = keys(t, (0, -4), (.12, -4), (.22, -58), (.42, -52), (.56, 56), (.78, 50), (.90, -4), (1, -4))
    down = keys(t, (0, 24), (.10, 24), (.20, 8), (.42, 6), (.50, 14), (.58, 6), (.78, 8), (.90, 24), (1, 24))
    bend_back(clip, 6 + 1.6 * wave(t, 3))
    for name in SPINE:
        turned(clip, name, (0, 1, 0), side * .14 / len(SPINE))
    look(clip, down, side)

    leg(clip, "Left", track(.24, ANKLE + .01, .80 * LEGS), (.25, 1, 0), -16, 16)
    leg(clip, "Right", track(-.20, ANKLE - .02, .47 * LEGS), (-.16, 1, .2), 0, -8)

    P, _ = clip.world()
    knee = P[:, clip.bone("RightLeg")]
    arm(clip, "Right", knee + track(.05, .11 + .006 * wave(t, 3), .13), (-1, -.3, 0))
    point(clip, "RightHand", "RightHandMiddle4", track(.25, -.8, .55))
    arm(clip, "Left", track(.36, .13, .16), (.8, .2, -1))
    point(clip, "LeftHand", "LeftHandMiddle4", (.35, -.25, .9))
    return clip


def sit_on_edge(source):
    """
    At ease: the weight on the left hand, the other arm on the knee, the legs hanging. Then stretches the back,
    with the arms up. The edge is 10 cm in front of the hips.
    """
    clip, t = standing(source, 9.)
    stretch = keys(t, (0, 0), (.36, 0), (.52, 1), (.70, 1), (.86, 0), (1, 0))
    # The back starts before the arms and comes back after them.
    arch = keys(t, (0, 0), (.33, 0), (.52, 1), (.72, 1), (.90, 0), (1, 0))
    ease_off = 1 - arch
    turned(clip, "Hips", (0, 1, 0), 9)
    turned(clip, "Hips", RIGHT_AXIS, -8 + 6 * arch)
    turned(clip, "Hips", FORWARD_AXIS, -5 * ease_off)
    hips_at(clip, SEAT)
    bend_back(clip, (21 + 2 * wave(t, 3)) * ease_off - 27 * arch)
    for name in SPINE:
        turned(clip, name, FORWARD_AXIS, ((-5 + 1.5 * wave(t, 1)) * ease_off + 5 * arch * wave(t, 3)) / len(SPINE))
        turned(clip, name, (0, 1, 0), (-13 + 3 * wave(t, 1, .2)) * ease_off / len(SPINE))
    look(clip, -4 + 4 * wave(t, 1, .1) - 12 * arch, (-16 + 12 * wave(t, 1, .05)) * ease_off)
    turned(clip, "Head", FORWARD_AXIS, (7 + 2 * wave(t, 1, .3)) * ease_off)

    # The left leg swings, the right one, wider and pulled back, only follows a little.
    for side, sign, out, thigh, angle in (
            ("Left", 1, .16, 3, 16 + 13 * wave(t, 4) * ease_off + 22 * arch),
            ("Right", -1, .42, -4, -9 + 4 * wave(t, 4, .35) * ease_off + 34 * arch)):
        P, _ = clip.world()
        hip = P[:, clip.bone(side + "UpLeg")]
        length = np.linalg.norm(clip.T[0, clip.bone(side + "Leg")])
        shin = np.linalg.norm(clip.T[0, clip.bone(side + "Foot")])
        down = np.radians(thigh)
        knee = hip + length * np.array([sign * out, -np.sin(down), np.sqrt(1 - out ** 2) * np.cos(down)])
        angle = np.radians(angle)
        ankle = knee + shin * track(-sign * out * .3, -np.cos(angle), np.sin(angle))
        leg(clip, side, ankle, (sign * out * .5, .6, 1), 20 - np.degrees(angle) * .7, sign * (6 + out * 40))

    P, _ = clip.world()
    knee = P[:, clip.bone("RightLeg")]
    rests = {"Left": (track(.40 + 0 * t, .115, -.12), (.6, .1, -1), (.75, -.35, .3)),
             "Right": (knee + track(.03, .13, -.03), (-1, -.1, -.3), (.35, -.75, .55))}
    w = stretch[:, None]
    for side, sign in SIDES:
        wrist, elbow, hand = rests[side]
        up = P[:, clip.bone(side + "Arm")] + track(sign * (.31 + .02 * wave(t, 6)), .40, -.10)
        # Around the body, not through it.
        around = np.sin(np.pi * w) * np.array([sign * .24, 0, .10])
        arm(clip, side, wrist * (1 - w) + up * w + around, np.array(elbow) * (1 - w) + np.array([sign * 1., -.5, -.1]) * w)
        point(clip, side + "Hand", side + "HandMiddle4", np.array(hand) * (1 - w) + np.array([sign * .25, .9, -.3]) * w)
    return clip


WALK_SECONDS, WALK_CONTACT, WALK_STEP = 1.1, .6, .62


def walk(source):
    """A calm walk on the spot: a foot on the ground goes back while the other one comes forward."""
    clip, t = standing(source, WALK_SECONDS)
    step = 2 * np.pi
    turned(clip, "Hips", (0, 1, 0), -6 * np.cos(step * t))
    turned(clip, "Hips", FORWARD_AXIS, 2.5 * np.sin(step * t))
    hips_at(clip, ANKLE + .765 * LEGS + .018 * -np.cos(2 * step * (t - .02)), .022 * np.sin(step * t))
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
