"""Brings Material Maker textures into the project, with the project names.

From a .ptex material, without opening Material Maker. It needs the Python inside Blender:
  blender -b --factory-startup -P Tools/Texture/material_maker.py -- \\
      --source ArtSource/Textures/TEX_Pietra_v001.ptex --name TEX_Pietra --target Arenas \\
      --program <folder>/material_maker.exe

--program can be left out when the MATERIAL_MAKER variable holds the same path.

From pictures exported by hand with File > Export material > Unity > URP, any Python is enough:
  python Tools/Texture/material_maker.py --source <exported folder> --name TEX_Pietra --target Arenas

--target is a folder of Assets/_Arena/Art. A .ptex is a JSON file: nodes, parameters and links can
be changed in the text.

Only the pictures are copied. The .meta and .mat files of Material Maker are left out: Unity
applies the import rules of the project, and materials are made by hand.
"""

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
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
# Material Maker 1.8 often crashes when it exports without its window, with every profile. The Unity
# one has never worked. The Blender one has the same maps, one for each file.
EXPORT_PROFILE = "Blender"
EXPORT_SECONDS = 180
# The program can stay open after the last picture: no new data for this long means finished.
SETTLED_SECONDS = 6
ATTEMPTS = 3


class TextureError(Exception):
    pass


def export_material(program, material, folder, size):
    """Runs Material Maker without its window. It can crash at the start, so it tries again."""
    command = [str(program), "--export-material", "--target", EXPORT_PROFILE,
               "-o", folder.as_posix(), "--size", str(size), material.as_posix()]
    for _ in range(ATTEMPTS):
        process = subprocess.Popen(command, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        start = changed = time.monotonic()
        last = None
        while process.poll() is None and time.monotonic() - start < EXPORT_SECONDS:
            time.sleep(0.5)
            state = {path.name: path.stat().st_size for path in folder.iterdir()}
            if state != last:
                last, changed = state, time.monotonic()
            elif state and time.monotonic() - changed > SETTLED_SECONDS:
                break
        if process.poll() is None:
            process.kill()
            process.wait()
        if any(folder.glob("*_albedo.png")):
            return
    raise TextureError(f"Material Maker non ha esportato {material.name}. "
                       "Riprova, oppure aprilo nel programma: File > Export material > Unity > URP, "
                       "poi passa la cartella esportata a --source")


def pack_for_unity(material, folder):
    """Turns the maps for Blender into the ones of the Unity profile."""
    try:
        import numpy as np
        import OpenImageIO as oiio
    except ImportError as error:
        raise TextureError(f"Per un .ptex serve il Python di Blender ({error})") from error

    def load(path):
        picture = oiio.ImageBuf(str(path))
        if picture.has_error:
            raise TextureError(picture.geterror())
        return picture.get_pixels(oiio.FLOAT)

    def save(path, pixels):
        height, width, channels = pixels.shape
        picture = oiio.ImageBuf(oiio.ImageSpec(width, height, channels, oiio.UINT8))
        picture.set_pixels(oiio.ROI(0, width, 0, height, 0, 1, 0, channels),
                           np.ascontiguousarray(np.clip(pixels, 0, 1).astype(np.float32)))
        if not picture.write(str(path)):
            raise TextureError(picture.geterror())

    nodes = json.loads(material.read_text(encoding="utf-8"))["nodes"]
    values = next((node["parameters"] for node in nodes if "roughness" in node.get("parameters", {})), {})
    base = folder / material.stem
    shape = load(f"{base}_albedo.png").shape[:2]

    def channel(suffix, value):
        """A map that is not linked in the material is not exported: its value is the same everywhere."""
        path = Path(f"{base}_{suffix}.exr")
        return load(path)[..., :1] if path.is_file() else np.full((*shape, 1), float(value), np.float32)

    metal = channel("metal", values.get("metallic", 0))
    smooth = 1 - channel("rough", values.get("roughness", 1))
    save(f"{base}_metal_smoothness.png", np.concatenate([metal, metal, metal, smooth], 2))
    for suffix, name in (("occlusion", "occlusion"), ("displace", "height")):
        path = Path(f"{base}_{suffix}.exr")
        if path.is_file():
            save(f"{base}_{name}.png", load(path)[..., :1])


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


def bring_material(material, name, target, program, size):
    if not material.is_file():
        raise TextureError(f"File non trovato: {material}")
    if not program or not Path(program).is_file():
        raise TextureError("Serve --program con il percorso di Material Maker, o la variabile MATERIAL_MAKER")
    with tempfile.TemporaryDirectory() as folder:
        folder = Path(folder)
        export_material(Path(program), material, folder, size)
        pack_for_unity(material, folder)
        bring(folder, name, target)


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    parser = argparse.ArgumentParser(prog="material_maker")
    parser.add_argument("--source", type=Path, required=True, help="file .ptex, o cartella esportata")
    parser.add_argument("--name", required=True, help="per esempio TEX_Pietra")
    parser.add_argument("--target", required=True, help="cartella dentro Assets/_Arena/Art")
    parser.add_argument("--program", default=os.environ.get("MATERIAL_MAKER"), help="solo per i .ptex")
    parser.add_argument("--size", type=int, default=2048, help="lato in pixel, solo per i .ptex")
    options = parser.parse_args(arguments)
    source = options.source.resolve()
    if source.suffix == ".ptex":
        bring_material(source, options.name, options.target, options.program, options.size)
    else:
        bring(source, options.name, options.target)


if __name__ == "__main__":
    try:
        main()
    except (TextureError, OSError) as error:
        print(f"[Arena] ERRORE: {error}", file=sys.stderr)
        sys.exit(1)
