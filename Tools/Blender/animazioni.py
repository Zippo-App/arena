"""Makes the character clips of the game from the motion library.

    blender -b ArtSource/Blender/CHR_Terra_v001.blend -P Tools/Blender/animazioni.py -- [names]
    python Tools/Blender/animazioni.py library <folder with the .glb files of Meshy>

The library holds the animations downloaded from Meshy, bones only. Every clip of the game is defined here:
where it begins, where it hits and where it ends in its source. Every character has the same skeleton.
"""
import os
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
from mani import calm_wrists, extra_bones  # noqa: E402
from movimento import (  # noqa: E402
    FPS, Clip, align_knees, blend, close_loop, ground_feet, lean, mirror, move_ankle, open_arms, plant_feet, qinv, qmul, qrot, sole,
    read_glb, slide, stride, turn_hips, yaw)
from pose import sit_on_edge, sit_on_ground, walk  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
LIBRARY = REPO / "ArtSource/Meshy/ANM_Libreria_v001.npz"
OUT = Path(os.environ.get("ARENA_CLIPS", REPO / "Assets/_Arena/Art/Characters"))

# The same numbers of GestureTiming.cs: the hit is at 40% of the clip, then the clip plays 1.4 times faster.
HIT_POINT, FOLLOW_THROUGH = .4, 1.4
RUN_SPEED, RUN_FRAMES = 6., 32
# Height of the hips in the first skeleton, the one of the library.
HIPS_METERS = 1.03

# Source, first frame, hit, last frame. Then: seconds after the hit, turn of the whole body in degrees, mirror.
GESTURES = {
    "Terra_Light1": ("Right_Jab_from_Guard", 9, 18, 36),
    "Terra_Light2": ("Left_Jab_from_Guard", 6, 13, 36),
    "Terra_Light3": ("Right_Upper_Hook_from_Guard", 9, 18, 39),
    "Terra_Heavy": ("Punch_Forward_with_Both_Fists", 33, 44, 75),
    "Terra_Frantuma": ("Kung_Fu_Punch", 90, 102, 107, dict(after=.5)),
    "Terra_Lancio": ("Crouch_Charge_and_Throw", 144, 160, 190, dict(turn=-60)),
    "Terra_Catapulta": ("Punch_Forward_with_Both_Fists", 17, 28, 60),
    "Terra_E": ("Charged_Ground_Slam", 40, 52, 88),
    "Terra_F": ("Charged_Spell_Cast", 42, 55, 78),
    "Terra_Eruzione": ("Right_Uppercut_from_Guard", 7, 20, 30),
    "Terra_Q": ("Kung_Fu_Punch", 88, 114, 150),
    "Fuoco_Light1": ("mage_soell_cast_7", 16, 27, 52),
    "Fuoco_Light2": ("mage_soell_cast_7", 16, 27, 52, dict(is_mirrored=True)),
    "Fuoco_Light3": ("mage_soell_cast_3", 15, 29, 56),
    "Fuoco_Heavy": ("Charged_Spell_Cast_1", 46, 60, 96),
    "Fuoco_E": ("mage_soell_cast", 9, 21, 48),
    "Fuoco_Combustione": ("mage_soell_cast_1", 33, 44, 74),
    "Fuoco_Muro": ("mage_soell_cast_4", 8, 24, 40),
    "Fuoco_Vampa": ("mage_soell_cast_4", 30, 42, 60),
    "Fuoco_Q": ("mage_soell_cast_2", 12, 39, 70),
    "Fuoco_F": ("Charged_Spell_Cast", 40, 55, 78),
}

# Source, first frame, last frame, speed.
SECTIONS = {
    "Comune_Land": ("Regular_Jump", 33, 54, 1.6),
    "Comune_HitFront": ("Hit_Reaction_1", 3, 32, 1.35),
    "Comune_HitHeavy": ("Hit_Reaction_to_Waist", 6, 44, 1.45),
    "Comune_HitLeft": ("Face_Punch_Reaction", 15, 66, 1.7),
    "Comune_HitRight": ("Face_Punch_Reaction", 15, 66, 1.7, True),
    "Comune_HitBack": ("Hit_Reaction", 2, 36, 1.35),
    "Comune_DeathBack": ("Shot_and_Blown_Back", 23, 66, 1.),
    "Comune_DeathForward": ("Shot_and_Fall_Forward", 24, 65, 1.1),
    "Comune_DeathDown": ("dying_backwards", 14, 62, 1.15),
    "Terra_Victory": ("Chest_Pound_Taunt", 0, 145, 1.),
    "Fuoco_Victory": ("Victory_Fist_Pump", 0, 45, .9),
}
DEATH_METERS = 1.1

# Part of the cycle that a foot stays down and how much of the original stride is kept in the air.
STRIDES = {
    "F": (0, .24, .92), "FL": (45, .20, .88), "FR": (-45, .18, .88), "L": (90, .20, .85), "R": (-90, .18, .85),
    "BL": (135, .27, 1.10), "BR": (-135, .27, 1.10), "B": (180, .27, 1.05),
}
# How each character carries itself. Seconds are those of a cycle, two steps.
STYLES = {
    "Terra": dict(run=("Run_02", 20.5, 10.7, .24, .92), seconds=.56, width=1.2, lower=.03, lean=4, arms=7,
                  idle=("Block1", 55, 104)),
    "Fuoco": dict(run=("RunFast", 1.5, 8.5, .20, .66), seconds=.48, width=.95, lower=0., lean=4, arms=0,
                  idle=("mage_soell_cast_5", 0, 341)),
}

_library = {}


def source(name):
    if not _library:
        data = np.load(LIBRARY)
        names, parents = [str(n) for n in data["names"]], [int(p) for p in data["parents"]]
        for key in (k[2:] for k in data.files if k.startswith("R_")):
            T = np.repeat(data["bones_" + key][None], len(data["R_" + key]), 0).astype(float)
            T[:, 0] = data["hips_" + key]
            _library[key] = Clip(names, parents, T, data["R_" + key].astype(float), (T[0], data["rest"].astype(float)))
    return _library[name]


def build_library(folder):
    used = {d[0] for d in (*GESTURES.values(), *SECTIONS.values())}
    used |= {s[key][0] for s in STYLES.values() for key in ("run", "idle")}
    used |= {"ForwardLeft_Run_Fight", "ForwardRight_Run_Fight", "BackLeft_run", "BackRight_Run", "Regular_Jump",
             "Back_Jump", "Roll_Dodge"}
    data = {}
    for name in sorted(used):
        clip = read_glb(folder / f"{name}.glb")
        data.update({"names": np.array(clip.names), "parents": np.array(clip.parents), "rest": clip.rest[1].astype("f4"),
                     "R_" + name: clip.R.astype("f4"), "hips_" + name: clip.T[:, 0].astype("f4"),
                     "bones_" + name: clip.T[0].astype("f4")})
    LIBRARY.parent.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(LIBRARY, **data)
    print(f"[Arena] {len(used)} movimenti in {LIBRARY.relative_to(REPO)}")


def flat(clip, meters=None):
    """Keeps the clip in its place: from its first frame it moves on the ground at most by the given meters."""
    offset = clip.T[:, 0] - clip.T[0, 0]
    offset[:, 1] = 0
    far = np.linalg.norm(offset, axis=-1).max()
    keep = 1. if meters is None or far <= meters else meters / far
    clip.T[:, 0, [0, 2]] = (offset * keep)[:, [0, 2]]
    return clip


def gesture(name, first, hit, last, options=None):
    options = options or {}
    seconds = options.get("after", (last - hit) / FPS) * FOLLOW_THROUGH / (1 - HIT_POINT)
    count = int(round(seconds * FPS))
    before = np.arange(int(round(count * HIT_POINT)) + 1)
    after = np.arange(1, count - before[-1] + 1)
    # Slow at first, so the hit arrives with a snap.
    frames = np.concatenate([first + (hit - first) * (before / before[-1]) ** 1.5, hit + (last - hit) * after / after[-1]])
    clip = flat(source(name).sample(frames))
    if "turn" in options:
        turn = np.broadcast_to(yaw(options["turn"]), clip.R[:, 0].shape)
        clip.R[:, 0], clip.T[:, 0] = qmul(turn, clip.R[:, 0]), qrot(turn, clip.T[:, 0])
    return mirror(clip) if options.get("is_mirrored") else clip


def section(name, first, last, speed, is_mirrored=False):
    count = int(round((last - first) / speed))
    clip = flat(source(name).sample(np.linspace(first, last, count + 1)), DEATH_METERS)
    return mirror(clip) if is_mirrored else clip


def runs(style):
    run, left, right, contact, reach = style["run"]
    cycle = lambda name, a, b: stride(close_loop(source(name)), a, b, RUN_FRAMES)
    clips = {
        "F": cycle(run, left, right),
        "FL": cycle("ForwardLeft_Run_Fight", 8.7, .3), "FR": cycle("ForwardRight_Run_Fight", 8.7, -.3),
        "BL": cycle("BackLeft_run", 20, 8), "BR": cycle("BackRight_Run", 14.5, 6.5),
    }
    clips["L"], clips["R"] = turn_hips(clips["FL"], 25), turn_hips(clips["FR"], -32)
    clips["B"] = blend(clips["BL"], clips["BR"], .5)
    for direction, clip in clips.items():
        degrees, down, kept = STRIDES[direction]
        if direction == "F":
            down, kept = contact, reach
        # The sideways runs of the library already lean.
        clip = open_arms(lean(clip, style["lean"] if degrees in (0, 180) else 0), style["arms"])
        planted = plant_feet(clip, degrees, RUN_SPEED, style["seconds"], down, kept, style["width"], style["lower"])
        slip = slide(planted, degrees, RUN_SPEED, style["seconds"], down)
        yield "Run" + direction, planted, slip


def in_air(name, first, last):
    """Only the pose: the height comes from the game. The runtime picks the frame from the vertical speed."""
    clip = flat(source(name).sample(np.linspace(first, last, 17)), 0)
    clip.T[:, 0, 1] = .97
    return clip


def roll():
    clip = flat(source("Roll_Dodge").sample(np.linspace(14, 50, 22)), 0)
    return clip


def all_clips():
    for name, definition in GESTURES.items():
        yield name, gesture(*definition)
    for name, definition in SECTIONS.items():
        yield name, section(*definition)
    yield "Comune_Dodge", roll()
    yield "Comune_AirForward", in_air("Regular_Jump", 17, 33)
    yield "Comune_AirBack", in_air("Back_Jump", 6, 17)
    for name, make in (("SitGround", sit_on_ground), ("SitEdge", sit_on_edge), ("Walk", walk)):
        yield "Comune_" + name, make(source("Block1"))
    for character, style in STYLES.items():
        name, first, last = style["idle"]
        idle = flat(close_loop(source(name).sample(np.arange(first, last + 1))))
        yield character + "_Idle", idle
        yield character + "_Tired", lean(idle, 26)
        for direction, clip, slip in runs(style):
            print(f"{character} {direction}: scivolata {slip:.2f} m/s")
            yield f"{character}_{direction}", clip


# Thickness of the body around its joints, in meters, clothes included.
BODY = {"Hips": .15, "Spine1": .15, "Spine2": .15, "Head": .13, "LeftArm": .09, "RightArm": .09, "LeftForeArm": .06,
        "RightForeArm": .06, "LeftHand": .085, "RightHand": .085, "LeftLeg": .11, "RightLeg": .11}


def out_of_the_ground(clip):
    """A body that rolls or falls touches the ground, it does not sink in it."""
    P, Q = clip.world()
    depth = np.max([radius - P[:, clip.bone(bone), 1] for bone, radius in BODY.items()], 0)
    # The top of the head is a hand higher than its joint.
    top = P[:, clip.bone("Head")] + (P[:, clip.bone("HeadTop_End")] - P[:, clip.bone("Head")]) * .6
    depth = np.maximum(depth, BODY["Head"] - top[:, 1])
    for side in ("Left", "Right"):
        depth = np.maximum(depth, -P[:, clip.bone(side + "Foot"), 1] - sole(clip, side))
    depth = depth.clip(0)
    # Softly, but never less than needed.
    wide = np.array([depth[max(0, i - 2):i + 3].max() for i in range(len(depth))])
    clip.T[:, 0, 1] += np.convolve(np.pad(wide, 2, "edge"), np.ones(5) / 5, "valid")
    return clip


def hands_on_the_ground(clip):
    """A fist that strikes the ground stops on it: the hips rise and the legs open, the feet stay where they are."""
    P, Q = clip.world()
    depth = np.max([BODY[side + "Hand"] - P[:, clip.bone(side + "Hand"), 1] for side in ("Left", "Right")], 0).clip(0)
    wide = np.array([depth[max(0, i - 4):i + 5].max() for i in range(len(depth))])
    clip.T[:, 0, 1] += np.convolve(np.pad(wide, 4, "edge"), np.hanning(11)[1:-1] / np.hanning(11).sum(), "valid")
    for side in ("Left", "Right"):
        foot = clip.bone(side + "Foot")
        move_ankle(clip, side, P[:, foot], Q[:, foot])
    return clip


def on_the_ground(name, clip):
    """Soles on the ground and straight knees. Runs already have their feet planted, sitting and flying have none."""
    if "_Run" not in name and "_Sit" not in name and "_Air" not in name:
        clip = ground_feet(clip, not any(key in name for key in ("_Death", "_Dodge")))
    if name in ("Terra_Q", "Terra_E"):
        clip = hands_on_the_ground(clip)
    clip = align_knees(clip)
    return out_of_the_ground(clip) if any(key in name for key in ("_Dodge", "_Death")) else clip


def use_skeleton(rig):
    """
    Gives the library the proportions of the new skeleton, the one with five fingers. The turns stay the same:
    the joints move, and the feet are planted again on the longer legs.
    """
    import movimento
    import pose

    bones = rig.data.bones
    if "mixamorig:LeftHandIndex1" not in bones:
        return
    # From Z up to Y up.
    at = lambda name: np.array(bones[name].head_local)[[0, 2, 1]] * (1, 1, -1)
    source("Block1")
    clip = _library["Block1"]
    rest, tall = clip.rest_world(), at("mixamorig:Hips")[1] / HIPS_METERS
    offsets = np.array([qrot(qinv(rest[parent]), at(name) - at(clip.names[parent])) if parent >= 0 else np.zeros(3)
                        for name, parent in zip(clip.names, clip.parents)])
    length = lambda T: sum(np.linalg.norm(T[clip.bone("Left" + bone)]) for bone in ("Leg", "Foot"))
    pose.LEGS = length(offsets) / length(clip.T[0])
    for item in _library.values():
        item.T[:, 1:] = offsets[1:]
        item.T[:, 0] *= tall
        item.rest = (item.T[0], item.rest[1])
    Clip.fingers = {name.split(":")[1]: at(name) for name in bones.keys() if "Hand" in name and name[-1].isdigit()}
    ankle, toe = at("mixamorig:LeftFoot"), at("mixamorig:LeftToeBase")
    movimento.ANKLE_METERS, movimento.TOE_METERS = ankle[1], toe[1]
    # The most detailed one, if there are lighter versions for the distance.
    mesh = max((item for item in rig.children if item.type == "MESH"), key=lambda item: len(item.data.vertices))
    points = np.array([v.co[:] for v in mesh.data.vertices])[:, [0, 2, 1]] * (1, 1, -1)
    forward = (toe - ankle) * (1, 0, 1)
    forward /= np.linalg.norm(forward)
    sole = points[(points[:, 1] < .03) & (points[:, 0] > .02)]
    movimento.HEEL_METERS = -((sole - ankle) @ forward).min() * .92
    movimento.TIP_METERS = ((sole - toe) @ forward).max() * .85


def file_of(name):
    return OUT / name.split("_")[0] / f"ANM_{name}.fbx"


def show_hips(clip):
    """
    Writes how the hips are turned in a bone that moves nothing. The game uses it to keep the chest on the aim
    when a gesture of the upper body plays over legs that go somewhere else.
    """
    clip.R[:, clip.bone("HeadTop_End")] = clip.R[:, 0]


def export(names):
    import bpy
    from mathutils import Matrix, Quaternion

    from arena_pipeline import export_fbx

    scene = bpy.context.scene
    scene.render.fps = FPS
    rig = bpy.data.objects["Rig"]
    use_skeleton(rig)
    # The cloth is moved by the game: its bones do not go in the clips.
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for bone in [b for b in rig.data.edit_bones if b.name.startswith("Cloth_")]:
        rig.data.edit_bones.remove(bone)
    bpy.ops.object.mode_set(mode="OBJECT")
    bones = rig.data.bones
    # From Y up to Z up.
    to_blender = np.array([np.sqrt(.5), 0, 0, np.sqrt(.5)])
    order = lambda q: np.array([q.x, q.y, q.z, q.w])
    for pose in rig.pose.bones:
        pose.rotation_mode = "QUATERNION"

    for name, clip in all_clips():
        if names and name not in names:
            continue
        clip = calm_wrists(on_the_ground(name, clip))
        _, world = clip.world()
        change = qmul(world, qinv(clip.rest_world()))
        turn_axes = lambda q: qmul(qmul(np.broadcast_to(to_blender, q.shape), q), qinv(to_blender))
        change = turn_axes(change)
        added = {bone: turn_axes(q) for bone, q in extra_bones(name, clip).items()}
        hips = qrot(to_blender, clip.T[:, 0])

        rig.animation_data_clear()
        for action in list(bpy.data.actions):
            bpy.data.actions.remove(action)
        scene.frame_start, scene.frame_end = 0, clip.count - 1
        pose_of = {}
        for bone in bones:
            moved = added[bone.name] if bone.name in added else change[:, clip.names.index(bone.name)]
            rest = order(bone.matrix_local.to_quaternion())
            pose = qmul(moved, np.broadcast_to(rest, moved.shape))
            if bone.name == "mixamorig:HeadTop_End":
                parent = pose_of[bone.parent.name]
                pose = qmul(parent, pose_of["mixamorig:Hips"])
            pose_of[bone.name] = pose
            carried = np.broadcast_to(rest, pose.shape)
            if bone.parent:
                parent_rest = order(bone.parent.matrix_local.to_quaternion())
                carried = qmul(pose_of[bone.parent.name], np.broadcast_to(qmul(qinv(parent_rest), rest), pose.shape))
            basis = qmul(qinv(carried), pose)
            target = rig.pose.bones[bone.name]
            previous = None
            for frame, (x, y, z, w) in enumerate(basis):
                rotation = Quaternion((w, x, y, z))
                if previous and rotation.dot(previous) < 0:
                    rotation.negate()
                target.rotation_quaternion = previous = rotation
                target.keyframe_insert("rotation_quaternion", frame=frame)
            if not bone.parent:
                offsets = qrot(qinv(rest), hips - np.array(bone.head_local))
                for frame, offset in enumerate(offsets):
                    target.location = offset
                    target.keyframe_insert("location", frame=frame)
        target_file = file_of(name)
        target_file.parent.mkdir(parents=True, exist_ok=True)
        export_fbx(target_file, "ANM")
        print(f"[Arena] {target_file.name}: {(clip.count - 1) / FPS:.2f} s")


if __name__ == "__main__":
    if "--" in sys.argv:
        export(sys.argv[sys.argv.index("--") + 1:])
    elif sys.argv[1:2] == ["library"]:
        build_library(Path(sys.argv[2]))
    else:
        print(__doc__)
