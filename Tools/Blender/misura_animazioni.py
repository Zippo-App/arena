"""Measures the clips of the characters, so that they are not judged only by eye. It changes nothing.

    blender -b --factory-startup -P Tools/Blender/misura_animazioni.py -- <.fbx files or folders>
    python Tools/Blender/misura_animazioni.py <.fbx files or folders>      with "pip install bpy"

--json prints every number. Heights are in centimeters and compare the ball of the foot with the one
of the standing model, so 0 is a foot on the ground. The clips stay in place: a foot on the ground goes
back as fast as the body goes forward, and "slip" is how much that speed changes during the contact.
The numbers say where to look: a jump or a fall has its own reasons to go through a limit.
"""
import argparse
import json
import sys
from pathlib import Path

import bpy
import numpy as np

REPO = Path(__file__).resolve().parents[2]
MODEL = REPO / "Assets/_Arena/Art/Characters/Terra/CHR_Terra.fbx"
PREFIX = "mixamorig:"
NAMES = ("Hips", "Spine2", "Head", "LeftUpLeg", "LeftLeg", "LeftFoot", "LeftToeBase",
         "RightUpLeg", "RightLeg", "RightFoot", "RightToeBase")
LIMBS = (("LeftUpLeg", "LeftLeg"), ("LeftLeg", "LeftFoot"), ("LeftFoot", "LeftToeBase"),
         ("RightUpLeg", "RightLeg"), ("RightLeg", "RightFoot"), ("RightFoot", "RightToeBase"))
LOOPS = ("Run", "Walk", "Idle", "Tired")

CONTACT = .02
LIMITS = {"sinks_cm": 2., "slip_percent": 15., "turn_per_frame": 30., "stretch_percent": 5., "loop_gap_cm": 1.}
LABELS = {"sinks_cm": "piede sotto terra (cm)", "slip_percent": "piede che scivola (%)",
          "turn_per_frame": "bacino che scatta (gradi per fotogramma)", "stretch_percent": "osso che si allunga (%)",
          "loop_gap_cm": "ciclo che non si chiude (cm)"}


class MeasureError(Exception):
    pass


def load(path):
    if not path.is_file():
        raise MeasureError(f"File non trovato: {path}")
    if path.read_bytes()[:7] == b"version":
        raise MeasureError(f"{path.name} non è stato scaricato: git lfs pull -I \"{path.as_posix()}\"")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path))
    rig = next((item for item in bpy.data.objects if item.type == "ARMATURE"), None)
    missing = [name for name in NAMES if rig is None or PREFIX + name not in rig.pose.bones]
    if missing:
        raise MeasureError(f"{path.name}: mancano le ossa {', '.join(missing)}")
    return rig


def positions(rig):
    return np.array([rig.matrix_world @ rig.pose.bones[PREFIX + name].head for name in NAMES])


def facing(points):
    """Where the hips look, in degrees. 0 is the front of the model, -Y in Blender."""
    across = (points[:, NAMES.index("LeftUpLeg")] - points[:, NAMES.index("RightUpLeg")])[:, :2]
    return np.degrees(np.unwrap(np.arctan2(across[:, 1], across[:, 0])))


def longest_run(mask):
    """First and last index of the longest group of consecutive true values."""
    best, start = None, None
    for index, value in enumerate([*mask, False]):
        if value and start is None:
            start = index
        elif not value and start is not None:
            if best is None or index - start > best[1] - best[0] + 1:
                best = (start, index - 1)
            start = None
    return best


def measure(path, standing):
    rig = load(path)
    action = rig.animation_data and rig.animation_data.action
    if not action:
        raise MeasureError(f"{path.name}: nessuna animazione")
    scene = bpy.context.scene
    first, last = (int(round(value)) for value in action.frame_range)
    points = []
    for frame in range(first, last + 1):
        scene.frame_set(frame)
        points.append(positions(rig))
    points = np.array(points)
    at = lambda name: points[:, NAMES.index(name)]
    result = {"clip": path.stem, "frames": last - first + 1, "fps": scene.render.fps}

    lowest, slips = {}, {}
    for side in ("Left", "Right"):
        toe = at(side + "ToeBase")
        height = toe[:, 2] - standing[NAMES.index(side + "ToeBase"), 2]
        lowest[side] = (float(height.min() * 100), first + int(height.argmin()))
        # A cycle that moves: the contact is where the foot stays low, without its first and last frame.
        contact = longest_run(height < height.min() + CONTACT)
        if "Run" in path.stem or "Walk" in path.stem:
            speed = np.diff(toe[contact[0] + 1:contact[1]], axis=0)[:, :2]
            if len(speed) >= 3:
                mean = speed.mean(0)
                slips[side] = float(np.linalg.norm(speed - mean, axis=1).mean() / np.linalg.norm(mean) * 100)
    side = min(lowest, key=lambda name: lowest[name][0])
    result["sinks_cm"], result["lowest_frame"] = max(0., -lowest[side][0]), lowest[side][1]
    result["lowest_foot_cm"] = lowest[side][0]
    if slips:
        result["slip_percent"] = max(slips.values())

    look = facing(points)
    turns = np.abs(np.diff(look))
    result["facing_first"], result["facing_last"] = float(look[0]), float(look[-1])
    result["turn_per_frame"] = float(turns.max()) if len(turns) else 0.
    result["turn_frame"] = first + int(turns.argmax()) + 1 if len(turns) else first
    result["hips_travel_cm"] = float(np.linalg.norm((at("Hips")[-1] - at("Hips")[0])[:2]) * 100)

    lengths = np.array([np.linalg.norm(at(b) - at(a), axis=1) for a, b in LIMBS])
    result["stretch_percent"] = float((np.abs(lengths / lengths[:, :1] - 1)).max() * 100)

    radians = np.radians(look)
    across = np.stack([np.cos(radians), np.sin(radians)], 1)
    order = ((at("LeftFoot") - at("RightFoot"))[:, :2] * across).sum(1)
    result["crossed_frames"] = [first + int(index) for index in np.flatnonzero(order < -.02)]

    if any(name in path.stem for name in LOOPS):
        result["loop_gap_cm"] = float(np.linalg.norm(points[-1] - points[0], axis=1).max() * 100)
    result["over_limit"] = [name for name, limit in LIMITS.items() if result.get(name, 0) > limit]
    return result


def show(result):
    print(f"{result['clip']}: {result['frames']} fotogrammi, piede più basso {result['lowest_foot_cm']:+.1f} cm "
          f"(fotogramma {result['lowest_frame']}), bacino da {result['facing_first']:.0f}° a {result['facing_last']:.0f}°")
    for name in result["over_limit"]:
        print(f"  DA GUARDARE {LABELS[name]}: {result[name]:.1f}, limite {LIMITS[name]:g}")
    if result["crossed_frames"]:
        frames = result["crossed_frames"]
        print(f"  Piedi incrociati in {len(frames)} fotogrammi, dal {frames[0]} al {frames[-1]}")


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    parser = argparse.ArgumentParser(prog="misura_animazioni")
    parser.add_argument("paths", type=Path, nargs="+", help="file ANM_*.fbx o cartelle")
    parser.add_argument("--model", type=Path, default=MODEL, help="modello in piedi, per l'altezza del suolo")
    parser.add_argument("--json", action="store_true")
    options = parser.parse_args(arguments)
    clips = [clip for path in options.paths
             for clip in (sorted(path.rglob("ANM_*.fbx")) if path.is_dir() else [path])]
    if not clips:
        raise MeasureError("Nessun file ANM_*.fbx")
    standing = positions(load(options.model.resolve()))
    results = [measure(clip.resolve(), standing) for clip in clips]
    if options.json:
        print(json.dumps(results, indent=1))
        return
    for result in results:
        show(result)
    print(f"[Arena] {len(results)} clip misurate, {sum(bool(r['over_limit']) for r in results)} da guardare")


if __name__ == "__main__":
    try:
        main()
    except (MeasureError, RuntimeError) as error:
        print(f"[Arena] ERRORE: {error}", file=sys.stderr)
        sys.exit(1)
