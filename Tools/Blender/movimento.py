"""Motion math for the character clips: reads Meshy animations, retimes them, plants the feet on the ground.

Used by animazioni.py, not on its own. Only numpy. Axes are those of glTF: Y up, the character faces +Z and
its left side is on +X. Quaternions are x, y, z, w.
"""
import json
import struct

import numpy as np

FPS = 30
# Height of the skeleton in the game over the one of the library.
SCALE = 1.03 / 1.088
# The boot of the characters when the foot is flat: heights of ankle and toe joint, heel and tip from their joints.
ANKLE_METERS, TOE_METERS, HEEL_METERS, TIP_METERS = .156, .06, .075, .085


def qmul(a, b):
    ax, ay, az, aw = np.moveaxis(a, -1, 0)
    bx, by, bz, bw = np.moveaxis(b, -1, 0)
    return np.stack([aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz], -1)


def qrot(q, v):
    q = np.broadcast_to(q, v.shape[:-1] + (4,))
    axis, w = q[..., :3], q[..., 3:]
    t = 2 * np.cross(axis, v)
    return v + w * t + np.cross(axis, t)


def qinv(q):
    return q * np.array([-1, -1, -1, 1.])


def qnorm(q):
    return q / np.linalg.norm(q, axis=-1, keepdims=True)


def slerp(a, b, t):
    t = np.asarray(t)[..., None]
    dot = (a * b).sum(-1, keepdims=True)
    b = np.where(dot < 0, -b, b)
    angle = np.arccos(np.abs(dot).clip(0, 1))
    sine = np.sin(angle)
    small = sine < 1e-5
    mixed = (np.sin((1 - t) * angle) * a + np.sin(t * angle) * b) / np.where(small, 1, sine)
    return qnorm(np.where(small, a * (1 - t) + b * t, mixed))


def axis_angle(axis, degrees):
    half = np.radians(np.asarray(degrees, float)) / 2
    return np.concatenate([np.asarray(axis, float) * np.sin(half)[..., None], np.cos(half)[..., None]], -1)


def yaw(degrees):
    return axis_angle((0, 1, 0), degrees)


def from_to(a, b):
    a = a / np.linalg.norm(a, axis=-1, keepdims=True)
    b = b / np.linalg.norm(b, axis=-1, keepdims=True)
    return qnorm(np.concatenate([np.cross(a, b), 1 + (a * b).sum(-1, keepdims=True)], -1))


def ease(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


class Clip:
    """Local positions T [frame, bone, 3] and rotations R [frame, bone, 4]. Parents come before children."""

    # Where the joints of the fingers are in the T pose, for the skeleton that has them. The same for every clip.
    fingers = {}

    def __init__(self, names, parents, T, R, rest):
        self.names, self.parents, self.T, self.R, self.rest = names, parents, T, R, rest

    @property
    def count(self):
        return len(self.T)

    def copy(self):
        return Clip(self.names, self.parents, self.T.copy(), self.R.copy(), self.rest)

    def bone(self, name):
        return self.names.index("mixamorig:" + name)

    def world(self):
        P, Q = np.zeros_like(self.T), np.zeros_like(self.R)
        for bone, parent in enumerate(self.parents):
            if parent < 0:
                P[:, bone], Q[:, bone] = self.T[:, bone], self.R[:, bone]
            else:
                P[:, bone] = P[:, parent] + qrot(Q[:, parent], self.T[:, bone])
                Q[:, bone] = qmul(Q[:, parent], self.R[:, bone])
        return P, Q

    def rest_position(self, name):
        """Where a joint is in the T pose."""
        point, bone = np.zeros(3), self.bone(name)
        Q = self.rest_world()
        while self.parents[bone] >= 0:
            point = point + qrot(Q[self.parents[bone]], self.T[0, bone])
            bone = self.parents[bone]
        return point

    def rest_world(self):
        """World rotations of the T pose."""
        rest = self.rest[1]
        Q = np.zeros_like(rest)
        for bone, parent in enumerate(self.parents):
            Q[bone] = rest[bone] if parent < 0 else qmul(Q[parent], rest[bone])
        return Q

    def sample(self, frames, loop=False):
        frames = np.asarray(frames, float)
        if loop:
            frames = frames % (self.count - 1)
        frames = frames.clip(0, self.count - 1)
        low = np.floor(frames).astype(int)
        high = np.minimum(low + 1, self.count - 1)
        t = frames - low
        T = self.T[low] * (1 - t)[:, None, None] + self.T[high] * t[:, None, None]
        R = slerp(self.R[low], self.R[high], np.repeat(t[:, None], self.R.shape[1], 1))
        return Clip(self.names, self.parents, T, R, self.rest)

    def rotate_world(self, name, rotation):
        """Turns a bone, and what hangs from it, by a world rotation: one for the clip or one for each frame."""
        _, Q = self.world()
        bone = self.bone(name)
        turned = qmul(np.broadcast_to(rotation, Q[:, bone].shape), Q[:, bone])
        parent = self.parents[bone]
        self.R[:, bone] = qnorm(turned if parent < 0 else qmul(qinv(Q[:, parent]), turned))


def read_glb(path):
    """The only animation of a file downloaded from the Meshy library, at 30 frames per second."""
    data = open(path, "rb").read()
    length = struct.unpack("<I", data[12:16])[0]
    gltf = json.loads(data[20:20 + length])
    binary = data[28 + length:]

    def accessor(index):
        a = gltf["accessors"][index]
        view = gltf["bufferViews"][a["bufferView"]]
        width = {"SCALAR": 1, "VEC3": 3, "VEC4": 4}[a["type"]]
        offset = view.get("byteOffset", 0) + a.get("byteOffset", 0)
        return np.frombuffer(binary, np.float32, a["count"] * width, offset).reshape(-1, width).astype(float)

    nodes = gltf["nodes"]
    parent_of = {child: i for i, node in enumerate(nodes) for child in node.get("children", [])}
    is_bone = [n.get("name", "").startswith("mixamorig") or n.get("name") == "headfront" for n in nodes]
    root = next(i for i, n in enumerate(nodes) if n.get("name", "").endswith("Hips"))
    order = []

    def visit(index):
        order.append(index)
        for child in nodes[index].get("children", []):
            if is_bone[child]:
                visit(child)

    visit(root)
    parents = [-1 if i == root else order.index(parent_of[i]) for i in order]
    animation = gltf["animations"][0]
    seconds = max(accessor(s["input"])[-1, 0] for s in animation["samplers"])
    times = np.arange(int(round(seconds * FPS)) + 1) / FPS
    T = np.zeros((len(times), len(order), 3))
    R = np.zeros((len(times), len(order), 4))
    for bone, index in enumerate(order):
        T[:, bone] = nodes[index].get("translation", [0, 0, 0])
        R[:, bone] = nodes[index].get("rotation", [0, 0, 0, 1])
    rest = (T[0] * SCALE, R[0].copy())
    for channel in animation["channels"]:
        node, path_ = channel["target"]["node"], channel["target"]["path"]
        if node not in order or path_ == "scale":
            continue
        sampler = animation["samplers"][channel["sampler"]]
        keys, values = accessor(sampler["input"])[:, 0], accessor(sampler["output"])
        track = (T if path_ == "translation" else R)
        bone = order.index(node)
        if len(keys) == 1:
            track[:, bone] = values[0]
            continue
        high = np.searchsorted(keys, times, "right").clip(1, len(keys) - 1)
        t = ((times - keys[high - 1]) / (keys[high] - keys[high - 1])).clip(0, 1)
        if path_ == "translation":
            track[:, bone] = values[high - 1] * (1 - t)[:, None] + values[high] * t[:, None]
        else:
            track[:, bone] = slerp(values[high - 1], values[high], t)
    return Clip([nodes[i]["name"] for i in order], parents, T * SCALE, qnorm(R), rest)


def close_loop(clip):
    """Spreads the difference between the last and the first frame over the whole clip."""
    result = clip.copy()
    weight = ease(np.linspace(0, 1, clip.count))
    error = qmul(qinv(clip.R[-1]), clip.R[0])
    error = np.where(error[..., 3:] < 0, -error, error)
    identity = np.zeros_like(error)
    identity[..., 3] = 1
    for frame, w in enumerate(weight):
        result.R[frame] = qnorm(qmul(clip.R[frame], slerp(identity, error, np.full(len(error), w))))
        result.T[frame, 0] = clip.T[frame, 0] + (clip.T[0, 0] - clip.T[-1, 0]) * w
    return result


def mirror(clip):
    """Swaps left and right."""
    result = clip.copy()
    _, Q = clip.world()
    other = [clip.names.index(n.replace("Left", "#").replace("Right", "Left").replace("#", "Right")) for n in clip.names]
    rest = np.broadcast_to(clip.rest_world(), Q.shape)
    world = qmul(qmul(Q, qinv(rest))[:, other] * np.array([1, -1, -1, 1.]), rest)
    for bone, parent in enumerate(clip.parents):
        result.R[:, bone] = world[:, bone] if parent < 0 else qnorm(qmul(qinv(world[:, parent]), world[:, bone]))
    result.T[:, 0] = clip.T[:, 0] * np.array([-1, 1, 1])
    return result


def blend(a, b, weight):
    result = a.copy()
    result.T = a.T * (1 - weight) + b.T * weight
    result.R = slerp(a.R, b.R, np.full(a.R.shape[:2], weight))
    return result


SPINE = ("Spine", "Spine1", "Spine2")


def turn_hips(clip, degrees):
    """Turns the hips and gives the turn back along the spine, so the chest keeps facing the same way."""
    result = clip.copy()
    result.R[:, 0] = qmul(np.broadcast_to(yaw(degrees), result.R[:, 0].shape), result.R[:, 0])
    for name in SPINE:
        result.rotate_world(name, yaw(-degrees / len(SPINE)))
    return result


def lean(clip, degrees):
    """Bends the chest forward, or back when negative, keeping the head on the horizon."""
    result = clip.copy()
    for name in SPINE:
        result.rotate_world(name, axis_angle((1, 0, 0), degrees / len(SPINE)))
    result.rotate_world("Neck", axis_angle((1, 0, 0), -degrees * .8))
    return result


def open_arms(clip, degrees):
    """Moves the elbows away from the body."""
    result = clip.copy()
    result.rotate_world("LeftArm", axis_angle((0, 0, 1), degrees))
    result.rotate_world("RightArm", axis_angle((0, 0, 1), -degrees))
    return result


def stride(clip, left_contact, right_contact, frames):
    """One cycle that begins when the left foot lands, with the right foot landing exactly half way."""
    length = clip.count - 1
    half = (right_contact - left_contact) % length
    phase = np.arange(frames + 1) / frames
    source = np.where(phase < .5, phase * 2 * half, half + (phase - .5) * 2 * (length - half))
    return clip.sample(left_contact + source, loop=True)


def move_ankle(clip, side, target, foot_rotation):
    """Bends hip and knee to bring the ankle on the target."""
    P, Q = clip.world()
    thigh, shin, foot = (clip.bone(side + name) for name in ("UpLeg", "Leg", "Foot"))
    upper = np.linalg.norm(clip.T[:, shin], axis=-1)
    lower = np.linalg.norm(clip.T[:, foot], axis=-1)
    reach = target - P[:, thigh]
    distance = np.linalg.norm(reach, axis=-1)
    direction = reach / distance[:, None]
    distance = distance.clip(np.abs(upper - lower) * 1.02, (upper + lower) * .996)

    def across(v):
        return v - direction * (v * direction).sum(-1, keepdims=True)

    # A straight leg does not say where its knee is: the hips do.
    knee = P[:, shin] - P[:, thigh]
    facing = qrot(Q[:, 0], np.tile((0, 0, 1.), (clip.count, 1)))
    pole = across(knee) + across(facing) * .15
    pole /= np.linalg.norm(pole, axis=-1, keepdims=True)
    cosine = ((upper ** 2 + distance ** 2 - lower ** 2) / (2 * upper * distance)).clip(-1, 1)
    new_knee = (direction * cosine[:, None] + pole * np.sqrt(1 - cosine ** 2)[:, None]) * upper[:, None]
    new_thigh = qmul(from_to(knee, new_knee), Q[:, thigh])
    carried = qmul(new_thigh, clip.R[:, shin])
    new_shin = qmul(from_to(qrot(carried, clip.T[:, foot]), direction * distance[:, None] - new_knee), carried)
    clip.R[:, thigh] = qnorm(qmul(qinv(Q[:, clip.parents[thigh]]), new_thigh))
    clip.R[:, shin] = qnorm(qmul(qinv(new_thigh), new_shin))
    clip.R[:, foot] = qnorm(qmul(qinv(new_shin), foot_rotation))


def sole(clip, side):
    """How far the lowest point of the sole is under the ankle, in every frame."""
    _, Q = clip.world()
    rest = clip.rest_world()
    foot, toe = clip.bone(side + "Foot"), clip.bone(side + "ToeBase")
    to_ball = qrot(rest[foot], clip.T[0, toe])
    forward = to_ball * np.array([1, 0, 1])
    forward /= np.linalg.norm(forward)
    turned = lambda bone, v: qrot(qmul(Q[:, bone], qinv(np.broadcast_to(rest[bone], Q[:, bone].shape))),
                                  np.tile(v, (clip.count, 1)))
    down = np.array([0, 1., 0])
    heel = turned(foot, forward * -HEEL_METERS - down * ANKLE_METERS)
    ball = turned(foot, to_ball * np.array([1, 0, 1]) - down * ANKLE_METERS)
    tip = turned(foot, to_ball) + turned(toe, forward * TIP_METERS - down * TOE_METERS)
    return np.min([heel[:, 1], ball[:, 1], tip[:, 1]], 0)


def ground_feet(clip, moves_hips=True):
    """
    Brings the soles on the ground. The hips move by the same amount in the whole clip, then each foot that
    is nearly down is put down, and no foot stays under the ground.
    """
    clip = clip.copy()
    heights = lambda: [clip.world()[0][:, clip.bone(side + "Foot"), 1] + sole(clip, side) for side in ("Left", "Right")]
    if moves_hips:
        clip.T[:, 0, 1] -= np.clip(np.median(np.min(heights(), 0)), -.08, .08)
    for side, height in zip(("Left", "Right"), heights()):
        change = -height * np.where(height > 0, 1 - ease((height - .015) / .03), 1.)
        P, Q = clip.world()
        foot = clip.bone(side + "Foot")
        move_ankle(clip, side, P[:, foot] + change[:, None] * np.array([0, 1., 0]), Q[:, foot])
    return clip


def align_knees(clip):
    """Rolls thigh and shin around themselves, so that the knee only bends like a hinge. No joint moves."""
    clip = clip.copy()
    rest = clip.rest_world()
    for side in ("Left", "Right"):
        P, Q = clip.world()
        thigh, shin, foot = (clip.bone(side + name) for name in ("UpLeg", "Leg", "Foot"))
        unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
        upper, lower = unit(P[:, shin] - P[:, thigh]), unit(P[:, foot] - P[:, shin])
        hinge = unit(np.cross(upper, lower))
        bend = np.degrees(np.arccos((upper * lower).sum(-1).clip(-1, 1)))
        # A straight leg has no plane to follow.
        weight = ease((bend - 12) / 28)
        world = {}
        for bone, along in ((thigh, upper), (shin, lower)):
            across = qrot(qmul(Q[:, bone], qinv(np.broadcast_to(rest[bone], Q[:, bone].shape))),
                          np.tile((1., 0, 0), (clip.count, 1)))
            across = unit(across - along * (across * along).sum(-1, keepdims=True))
            angle = np.arctan2((np.cross(across, hinge) * along).sum(-1), (across * hinge).sum(-1))
            half = angle * weight / 2
            world[bone] = qmul(np.concatenate([along * np.sin(half)[:, None], np.cos(half)[:, None]], -1), Q[:, bone])
        clip.R[:, thigh] = qnorm(qmul(qinv(Q[:, clip.parents[thigh]]), world[thigh]))
        clip.R[:, shin] = qnorm(qmul(qinv(world[thigh]), world[shin]))
        clip.R[:, foot] = qnorm(qmul(qinv(world[shin]), Q[:, foot]))
    return clip


def limit_ankle(clip, side, weight, comfortable=28., most=48.):
    """Keeps a foot in line with its shin: past the comfortable angle it gives way, and never reaches the most."""
    _, Q = clip.world()
    rest = clip.rest_world()
    shin, foot = clip.bone(side + "Leg"), clip.bone(side + "Foot")
    at_rest = qmul(Q[:, shin], np.broadcast_to(qmul(qinv(rest[shin]), rest[foot]), Q[:, foot].shape))
    dot = np.abs((at_rest * Q[:, foot]).sum(-1)).clip(0, 1)
    angle = np.degrees(2 * np.arccos(dot))
    room = most - comfortable
    allowed = np.where(angle > comfortable, comfortable + room * np.tanh((angle - comfortable) / room), angle)
    kept = np.where(angle > 1e-3, allowed / np.maximum(angle, 1e-3), 1.)
    return slerp(at_rest, Q[:, foot], 1 - (1 - kept) * weight)


def smooth_loop(values, frames):
    """For values where the last frame repeats the first."""
    body = values[:-1]
    offsets = np.arange(-3 * int(np.ceil(frames)), 3 * int(np.ceil(frames)) + 1)
    weights = np.exp(-offsets ** 2 / (2 * frames ** 2))
    result = sum(np.roll(body, k) * w for k, w in zip(offsets, weights / weights.sum()))
    return np.append(result, result[0])


def plant_feet(clip, direction_degrees, speed, seconds, contact, reach, width=1., lower_hips=0.):
    """
    Remakes the steps of a cycle for a body that moves at the given speed: while a foot is on the ground it goes
    back exactly as fast as the body goes forward. Contact is the part of the cycle a foot stays down, reach
    how much of the original stride is kept while the foot is in the air.
    """
    clip = clip.copy()
    clip.T[:, 0, 1] -= lower_hips
    frames = clip.count - 1
    P, Q = clip.world()
    angle = np.radians(direction_degrees)
    forward = np.array([np.sin(angle), 0, np.cos(angle)])
    # The hips sway while they run, the ground does not.
    center = P[:-1, 0].mean(0) * np.array([1, 0, 1])
    goals = []
    for side, start in (("Left", 0.), ("Right", .5)):
        ankle, toe, foot = P[:, clip.bone(side + "Foot")], P[:, clip.bone(side + "ToeBase")], Q[:, clip.bone(side + "Foot")]
        offset = toe - center
        along = (offset * forward).sum(-1)
        across = (offset - along[:, None] * forward) * np.array([width, 0, width])
        middle = (along.max() + along.min()) / 2
        air = middle * .35 + (along - middle) * reach

        phase = (np.arange(frames + 1) / frames - start) % 1.
        is_down = phase <= contact
        swing = ((phase - contact) / (1 - contact)).clip(0, 1)
        length = speed * contact * seconds
        ground = length * (.5 - phase / contact) + .02
        at = lambda p: int(round((p + start) % 1 * frames))
        landing_error = ground[at(0)] - air[at(0)]
        leaving_error = length * -.5 + .02 - air[at(contact)]
        along = np.where(is_down, ground, air + leaving_error * (1 - ease(swing)) + landing_error * ease(swing))

        clearance = np.where(is_down, 0, np.maximum(toe[:, 1] - toe[:, 1].min(), .10 * np.sin(np.pi * swing)))
        hold = np.where(is_down, 1., np.maximum(1 - swing / .25, (swing - .75) / .25).clip(0, 1))[:, None]
        across = across * (1 - hold) + across[is_down].mean(0) * hold
        goal = center + across + along[:, None] * forward
        free = np.where(is_down, 0., ease(np.minimum(swing, 1 - swing) / .2))
        goals.append((side, goal, smooth_loop(clearance, .8), foot, free))

    def ankle_goal(side, goal, clearance):
        P, _ = clip.world()
        goal = goal + P[:, clip.bone(side + "Foot")] - P[:, clip.bone(side + "ToeBase")]
        # The sole, not the joint of the toes, is what stays on the ground.
        goal[:, 1] = clearance - sole(clip, side)
        return goal

    # The hips go down when a leg would not get there.
    drop = np.zeros(frames + 1)
    for side, goal, clearance, *_ in goals:
        goal = ankle_goal(side, goal, clearance)
        hip = P[:, clip.bone(side + "UpLeg")]
        leg = sum(np.linalg.norm(clip.T[:, clip.bone(side + name)], axis=-1) for name in ("Leg", "Foot")) * .985
        flat = np.linalg.norm((goal - hip)[:, [0, 2]], axis=-1)
        drop = np.maximum(drop, hip[:, 1] - goal[:, 1] - np.sqrt(np.maximum(leg ** 2 - flat ** 2, .05)))
    near = np.max([np.roll(drop[:-1], k) for k in range(-3, 4)], 0)
    clip.T[:, 0, 1] -= np.maximum(smooth_loop(np.append(near, near[0]), 1.6), 0)
    for side, goal, clearance, foot, free in goals:
        move_ankle(clip, side, ankle_goal(side, goal, clearance), foot)
        # Turning the foot moves the ankle, and the shin with it: a few rounds settle.
        for _ in range(4):
            bone = clip.bone(side + "Foot")
            turned = limit_ankle(clip, side, free)
            shin = clip.world()[1][:, clip.parents[bone]]
            clip.R[:, bone] = qnorm(qmul(qinv(shin), turned))
            move_ankle(clip, side, ankle_goal(side, goal, clearance), turned)
    return clip


def slide(clip, direction_degrees, speed, seconds, contact):
    """How much a foot on the ground slips, in meters per second. For the checks."""
    P, _ = clip.world()
    frames = clip.count - 1
    angle = np.radians(direction_degrees)
    forward = np.array([np.sin(angle), 0, np.cos(angle)])
    worst = 0.
    for side, start in (("Left", 0.), ("Right", .5)):
        phase = (np.arange(frames + 1) / frames - start) % 1.
        toe = P[:, clip.bone(side + "ToeBase")]
        velocity = np.diff(toe, axis=0) * frames / seconds + forward * speed
        down = (phase[:-1] < contact - 1.5 / frames) & (phase[:-1] > .5 / frames)
        worst = max(worst, np.linalg.norm(velocity[down][:, [0, 2]], axis=-1).mean())
    return worst
