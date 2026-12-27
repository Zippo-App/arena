"""Brings the textures exported by Material Maker into the project, with the project names.

In Material Maker: File > Export material > Unity > URP, into any folder outside the project.
Then:
  python Tools/Texture/material_maker.py --source <exported folder> --name TEX_Pietra --target Arenas

--target is a folder of Assets/_Arena/Art. It also runs with the Python inside Blender:
  blender -b --factory-startup -P Tools/Texture/material_maker.py -- --source <folder> ...

Only the pictures are copied. The .meta and .mat files of Material Maker are left out: Unity
applies the import rules of the project, and materials are made by hand.
"""

import argparse
import re
import shutil
import sys
from pathlib import Path

ART_DIR = Path(__file__).resolve().parents[2] / "Assets" / "_Arena" / "Art"
ASSET_NAME = re.compile(r"^[A-Z]{3}_[A-Z][A-Za-z0-9]*(_[A-Z0-9][A-Za-z0-9]*)*$")
# Name given by Material Maker: name in the project.
MAPS = {
    "albedo": "BaseColor",
    "normal": "Normal",
    "metal_smoothness": "Mask",
    "occlusion": "Occlusion",
    "emission": "Emission",
    "height": "Height",
}


class TextureError(Exception):
    pass


def find_maps(source):
    found = {}
    for path in sorted(source.glob("*.png")):
        for suffix, name in MAPS.items():
            if not path.stem.endswith(f"_{suffix}"):
                continue
            if name in found:
                raise TextureError(f"Due materiali nella stessa cartella: {found[name].name} e {path.name}")
            found[name] = path
    if "BaseColor" not in found:
        raise TextureError(f"Nessun file *_albedo.png in {source}. Esporta con Unity > URP")
    return found


def bring(source, name, target):
    if not ASSET_NAME.match(name):
        raise TextureError(f"Nome non valido: '{name}'. Formato: TEX_Pietra")
    folder = (ART_DIR / target).resolve()
    if ART_DIR not in folder.parents:
        raise TextureError("--target deve essere una cartella dentro Assets/_Arena/Art")

    maps = find_maps(source)
    folder.mkdir(parents=True, exist_ok=True)
    for suffix, path in maps.items():
        # An existing .meta is not touched, so materials keep their links.
        shutil.copyfile(path, folder / f"{name}_{suffix}.png")
        print(f"[Arena] {path.name} -> {name}_{suffix}.png")


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    parser = argparse.ArgumentParser(prog="material_maker")
    parser.add_argument("--source", type=Path, required=True, help="cartella esportata da Material Maker")
    parser.add_argument("--name", required=True, help="per esempio TEX_Pietra")
    parser.add_argument("--target", required=True, help="cartella dentro Assets/_Arena/Art")
    options = parser.parse_args(arguments)
    bring(options.source.resolve(), options.name, options.target)


if __name__ == "__main__":
    try:
        main()
    except (TextureError, OSError) as error:
        print(f"[Arena] ERRORE: {error}", file=sys.stderr)
        sys.exit(1)
