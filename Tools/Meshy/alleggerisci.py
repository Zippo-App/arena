"""Makes a lighter version of a .glb model with gltfpack, from meshoptimizer.

Run it before the Blender import, on a versioned file of ArtSource. The result is saved as the
next version, so the original stays:
  python Tools/Meshy/alleggerisci.py --source ArtSource/Meshy/CHR_Terra_v001.glb --ratio 0.5

It also runs with the Python inside Blender:
  blender -b --factory-startup -P Tools/Meshy/alleggerisci.py -- --source <file> --ratio 0.5

The first time it downloads gltfpack from the official release and checks its fingerprint.
"""

import argparse
import hashlib
import io
import json
import os
import platform
import re
import struct
import subprocess
import sys
import tempfile
import urllib.request
import zipfile
from pathlib import Path

VERSION = "1.3"
RELEASE = f"https://github.com/zeux/meshoptimizer/releases/download/v{VERSION}/"
# System: archive, SHA-256 of the archive, program inside it.
BUILDS = {
    "Windows": ("gltfpack-windows.zip",
                "f6e9c09d66af23da3da71b86f0652d2413e81c734e0aecd1cd3d0e6e6e8645c0", "gltfpack.exe"),
    "Linux": ("gltfpack-ubuntu.zip",
              "0666d9dc40d60fe5b9a45f3fc24f8e6ca87112974bd5de9ca57152aa13d06017", "gltfpack"),
}
SOURCE_NAME = re.compile(r"^(?P<asset>[A-Z]{3}_[A-Z][A-Za-z0-9]*(_[A-Z][A-Za-z0-9]*)*)_v(?P<version>\d{3})$")
TRIANGLES, TRIANGLE_STRIP, TRIANGLE_FAN = 4, 5, 6


class LightenError(Exception):
    pass


def find_gltfpack():
    """The program is kept outside the repository, one copy for each computer."""
    if platform.system() not in BUILDS:
        raise LightenError(f"Sistema non previsto: {platform.system()}")
    archive, expected, program = BUILDS[platform.system()]
    base = Path(os.environ.get("LOCALAPPDATA") or Path.home() / ".cache")
    target = base / "ArenaTools" / f"gltfpack-{VERSION}" / program
    if target.is_file():
        return target

    print(f"[Arena] Scarico gltfpack {VERSION} da {RELEASE}{archive}")
    with urllib.request.urlopen(RELEASE + archive, timeout=60) as response:
        data = response.read()
    if hashlib.sha256(data).hexdigest() != expected:
        raise LightenError("Il file scaricato non è quello atteso: non lo uso")
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(zipfile.ZipFile(io.BytesIO(data)).read(program))
    target.chmod(0o755)
    return target


def describe(path):
    """Triangles, bones and animations of a .glb, without opening Blender."""
    data = path.read_bytes()
    if data[:4] != b"glTF":
        raise LightenError(f"Non è un file .glb: {path.name}")
    length = struct.unpack_from("<I", data, 12)[0]
    gltf = json.loads(data[20:20 + length])
    triangles = 0
    for mesh in gltf.get("meshes", []):
        for part in mesh["primitives"]:
            corners = gltf["accessors"][part.get("indices", part["attributes"]["POSITION"])]["count"]
            mode = part.get("mode", TRIANGLES)
            if mode == TRIANGLES:
                triangles += corners // 3
            elif mode in (TRIANGLE_STRIP, TRIANGLE_FAN):
                triangles += corners - 2
    joints = {joint for skin in gltf.get("skins", []) for joint in skin["joints"]}
    bones = {gltf["nodes"][joint].get("name") for joint in joints}
    return {"triangles": triangles, "bones": bones, "animations": len(gltf.get("animations", []))}


def next_version(source):
    match = SOURCE_NAME.match(source.stem)
    if not match:
        raise LightenError(f"Nome non valido: '{source.name}'. Formato: CHR_Terra_v001.glb")
    pattern = f"{match['asset']}_v[0-9][0-9][0-9].glb"
    latest = max(int(path.stem[-3:]) for path in source.parent.glob(pattern))
    return source.with_name(f"{match['asset']}_v{latest + 1:03d}.glb")


def lighten(source, ratio, error):
    if not source.is_file():
        raise LightenError(f"File non trovato: {source}")
    if not 0 < ratio < 1:
        raise LightenError("--ratio va tra 0 e 1: 0.5 dimezza i triangoli")
    target = next_version(source)
    before = describe(source)

    with tempfile.TemporaryDirectory() as folder:
        output = Path(folder) / target.name
        # Blender must read the result, so no compression and no quantized numbers. Names are kept
        # because bones and parts are found by name.
        subprocess.run([str(find_gltfpack()), "-i", str(source), "-o", str(output), "-si", str(ratio),
                        "-se", str(error), "-noq", "-kn", "-km"], check=True)
        after = describe(output)
        lost = before["bones"] - after["bones"]
        if lost:
            raise LightenError(f"Ossa perse: {', '.join(sorted(map(str, lost)))}. Non salvo nulla")
        if after["animations"] < before["animations"]:
            raise LightenError("Animazioni perse. Non salvo nulla")
        if after["triangles"] >= before["triangles"]:
            raise LightenError("Nessun triangolo tolto: alza --error, per esempio 0.03")
        target.write_bytes(output.read_bytes())

    share = after["triangles"] / before["triangles"]
    print(f"[Arena] Creato {target}: {before['triangles']} -> {after['triangles']} triangoli ({share:.0%})")
    if share > ratio * 1.1:
        print(f"[Arena] Più di così la forma cambierebbe oltre il limite di {error:.0%}. "
              "Per scendere ancora alza --error e controlla il modello.")


def main():
    arguments = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    parser = argparse.ArgumentParser(prog="alleggerisci")
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--ratio", type=float, default=0.5, help="quota di triangoli da tenere")
    parser.add_argument("--error", type=float, default=0.01, help="quanto può cambiare la forma, 0.01 = 1%%")
    options = parser.parse_args(arguments)
    lighten(options.source.resolve(), options.ratio, options.error)


if __name__ == "__main__":
    try:
        main()
    except (LightenError, subprocess.CalledProcessError, OSError) as error:
        print(f"[Arena] ERRORE: {error}", file=sys.stderr)
        sys.exit(1)
