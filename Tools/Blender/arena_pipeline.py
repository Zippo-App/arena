"""Meshy -> Blender -> Unity pipeline for Arena 2.0.

Import a Meshy model into a clean, versioned .blend:
  blender -b --factory-startup -P Tools/Blender/arena_pipeline.py -- import \
      --source ArtSource/Meshy/CHR_Terra_v001.glb

Export the saved .blend to Unity, always under the same unversioned name:
  blender -b ArtSource/Blender/CHR_Terra_v001.blend -P Tools/Blender/arena_pipeline.py -- export

Conventions are described in Docs/PIPELINE_ASSET.md; limits are in pipeline_config.json.
"""

import argparse
import json
import re
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

sys.path.append(str(Path(__file__).parent))
import blocchi  # after the path, because Blender does not look next to the script

REPO = Path(__file__).resolve().parents[2]
BLEND_DIR = REPO / "ArtSource" / "Blender"
ART_DIR = REPO / "Assets" / "_Arena" / "Art"
CONFIG = json.loads((Path(__file__).parent / "pipeline_config.json").read_text(encoding="utf-8"))
SOURCE_NAME = re.compile(
    r"^(?P<asset>(?P<category>[A-Z]{3})_(?P<subject>[A-Z][A-Za-z0-9]*)(_[A-Z][A-Za-z0-9]*)*)_v(?P<version>\d{3})$"
)


class PipelineError(Exception):
    pass


def parse_name(path):
    match = SOURCE_NAME.match(path.stem)
    if not match:
        raise PipelineError(f"Nome non valido: '{path.name}'. Formato: CHR_Terra_v001")
    if match["category"] not in CONFIG["categories"]:
        raise PipelineError(f"Categoria sconosciuta: {match['category']}")
    return match


def next_blend_path(asset):
    versions = [int(p.stem[-3:]) for p in BLEND_DIR.glob(f"{asset}_v[0-9][0-9][0-9].blend")]
    return BLEND_DIR / f"{asset}_v{max(versions, default=0) + 1:03d}.blend"


def meshes():
    return [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]


def armatures():
    return [obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE"]


def bounds(objects):
    points = [obj.matrix_world @ Vector(corner) for obj in objects for corner in obj.bound_box]
    low = Vector([min(point[axis] for point in points) for axis in range(3)])
    high = Vector([max(point[axis] for point in points) for axis in range(3)])
    return low, high


def triangle_count(objects):
    total = 0
    for obj in objects:
        obj.data.calc_loop_triangles()
        total += len(obj.data.loop_triangles)
    return total


def import_source(source):
    name = parse_name(source)
    if not source.is_file():
        raise PipelineError(f"File non trovato: {source}")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    if source.suffix.lower() in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=str(source))
        remove_bone_shapes()
    elif source.suffix.lower() == ".fbx":
        bpy.ops.import_scene.fbx(filepath=str(source))
    else:
        raise PipelineError("Formati accettati: .glb, .gltf, .fbx")
    if not meshes():
        raise PipelineError("Il file non contiene mesh")

    normalize(CONFIG["categories"][name["category"]]["height_m"])
    rename(name["asset"])

    BLEND_DIR.mkdir(parents=True, exist_ok=True)
    target = next_blend_path(name["asset"])
    bpy.ops.wm.save_as_mainfile(filepath=str(target))
    print(f"[Arena] Creato {target.relative_to(REPO)}")


def remove_bone_shapes():
    """The glTF importer adds a helper mesh to draw bones: it must not reach Unity."""
    for armature in armatures():
        for bone in armature.pose.bones:
            shape = bone.custom_shape  # None once a shared shape has been removed
            bone.custom_shape = None
            if shape:
                bpy.data.objects.remove(shape)


def normalize(height):
    """Scales to the target height and puts the origin between the feet, at ground level."""
    bpy.context.view_layer.update()
    low, high = bounds(meshes())
    size = high.z - low.z
    if size <= 0:
        raise PipelineError("Modello con altezza nulla")

    scale = height / size if height else 1.0
    ground = Vector(((low.x + high.x) / 2, (low.y + high.y) / 2, low.z))
    transform = Matrix.Scale(scale, 4) @ Matrix.Translation(-ground)
    for obj in [obj for obj in bpy.context.scene.objects if obj.parent is None]:
        obj.matrix_world = transform @ obj.matrix_world
    bpy.context.view_layer.update()

    # Rigged files keep their transforms: applying them would break existing animation curves.
    if not armatures():
        flatten_static_meshes()


def flatten_static_meshes():
    objects = meshes()
    for obj in objects:
        world = obj.matrix_world.copy()
        if obj.data.users > 1:
            obj.data = obj.data.copy()
        obj.parent = None
        obj.data.transform(world)
        if world.determinant() < 0:
            obj.data.flip_normals()
        obj.matrix_world = Matrix.Identity(4)
    for obj in list(bpy.context.scene.objects):
        if obj.type == "EMPTY":
            bpy.data.objects.remove(obj)


def rename(asset):
    for index, obj in enumerate(meshes()):
        obj.name = asset if index == 0 else f"{asset}_{index:02d}"
        obj.data.name = obj.name
    for armature in armatures():
        armature.name = f"{asset}_Rig"


def check_scene(category):
    rules = CONFIG["categories"][category]
    problems = []
    objects = meshes()

    if rules["armature"] and len(armatures()) != 1:
        problems.append(f"serve esattamente un'armatura, trovate {len(armatures())}")
    if not objects and category != "ANM":
        problems.append("nessuna mesh nella scena")
    if objects and rules["max_triangles"]:
        # Of the levels of detail only one is drawn at a time: the first is the heaviest.
        triangles = triangle_count([obj for obj in objects if not re.search(r"_LOD[1-9]$", obj.name)])
        if triangles > rules["max_triangles"]:
            problems.append(f"{triangles} triangoli, massimo {rules['max_triangles']}")
    if objects and rules["height_m"]:
        low, high = bounds(objects)
        height = high.z - low.z
        if abs(height - rules["height_m"]) > rules["height_m"] * 0.15:
            problems.append(f"altezza {height:.2f} m, attesa circa {rules['height_m']} m")
    if category == "ANM" and not bpy.data.actions:
        problems.append("nessuna animazione")
    return problems


def export_fbx(target, category):
    """With the settings that ArtImportRules.cs expects."""
    bpy.ops.export_scene.fbx(
        filepath=str(target),
        object_types={"ARMATURE", "MESH"} if category != "ANM" else {"ARMATURE"},
        axis_forward="-Z",
        axis_up="Y",
        apply_scale_options="FBX_SCALE_ALL",
        # Blender documents this option as unsafe for armatures and animation.
        bake_space_transform=not CONFIG["categories"][category]["armature"],
        use_mesh_modifiers=True,
        # The hard edges of the style are part of the model.
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=category == "ANM",
        bake_anim_use_nla_strips=False,
        # One take for each file, named after the scene.
        bake_anim_use_all_actions=False,
        path_mode="STRIP",
    )


def export_unity():
    if not bpy.data.filepath:
        raise PipelineError("Apri prima un file .blend salvato")
    name = parse_name(Path(bpy.data.filepath))
    category = name["category"]
    rules = CONFIG["categories"][category]

    problems = check_scene(category)
    if problems:
        raise PipelineError("Export annullato: " + "; ".join(problems))

    folder = ART_DIR / rules["folder"]
    if rules["folder"] == "Characters":
        folder = folder / name["subject"]
    folder.mkdir(parents=True, exist_ok=True)
    target = folder / f"{name['asset']}.fbx"

    # An arena is cut only in the exported file.
    blocks = blocchi.cut() if category == "ENV" else None
    export_fbx(target, category)
    if blocks:
        scene = REPO / "Assets" / "_Arena" / "Scenes" / f"ARN_{name['subject']}.unity"
        if scene.is_file():
            blocchi.update_scene(scene, target.with_name(target.name + ".meta"), blocks)
            print(f"[Arena] Aggiornata {scene.relative_to(REPO)}: {sum(map(len, blocks.values()))} blocchi")
    print(f"[Arena] Esportato {target.relative_to(REPO)}")


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser(prog="arena_pipeline")
    commands = parser.add_subparsers(dest="command", required=True)
    importer = commands.add_parser("import", help="Meshy -> .blend versionato")
    importer.add_argument("--source", type=Path, required=True)
    commands.add_parser("export", help=".blend -> FBX per Unity")
    options = parser.parse_args(arguments)

    minimum = tuple(CONFIG["blender_minimum"])
    if bpy.app.version[:2] < minimum:
        raise PipelineError(f"Serve Blender {minimum[0]}.{minimum[1]} o successivo")

    if options.command == "import":
        import_source(options.source.resolve())
    else:
        export_unity()


if __name__ == "__main__":
    try:
        main()
    except PipelineError as error:
        print(f"[Arena] ERRORE: {error}", file=sys.stderr)
        sys.exit(1)
