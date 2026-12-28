"""Gets the graphics tools ready on this computer and prints where they are.

  python Tools/strumenti.py
  python Tools/strumenti.py --ascolto     also what Earshot needs to listen to sounds (about 7 GB)

It downloads the official releases once, checks their fingerprint and keeps them outside the
repository. On Windows and Linux it gets gltfpack, Material Maker, Effekseer, Earshot and the marketing
guides. On Linux it adds a Python with Blender inside, for the scripts of Tools/Texture and
Tools/Blender; the Effekseer editor exists only for Windows, so there the files are only unpacked, for
the samples.
"""

import argparse
import hashlib
import json
import os
import platform
import shutil
import subprocess
import sys
import tarfile
import tempfile
import urllib.request
import venv
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent / "Meshy"))
from alleggerisci import LightenError, find_gltfpack  # noqa: E402

MATERIAL_MAKER = "https://github.com/RodZill4/material-maker/releases/download/1.8/"
EFFEKSEER = "https://github.com/effekseer/Effekseer/releases/download/1808/Effekseer1.80.8Win.zip"
EFFEKSEER_SHA = "99a61cd6dae02a63a2025e615e73f0c8f63683e9c141539bc0ab25b6f0b64c45"
BPY = "5.3.1"
# Repositories without releases to download: address and full commit. Git checks the content by itself.
EARSHOT = ("https://github.com/Leonxlnx/earshot", "613c86743cc912c1dbbbf7a8c54ac472184b5b05")
MARKETING = ("https://github.com/coreyhaines31/marketingskills", "52e78c716af775e50b80f72025413872aa0b09b5")
# System: archive, SHA-256 of the archive, program inside it.
MATERIAL_MAKER_BUILDS = {
    "Windows": ("material_maker_1_8_windows.zip",
                "4dc604a09b8f2143f429aaba42e0829a83137c4e8b0d91b79d610c542c5ee9ff",
                "material_maker_1_8_windows/material_maker.exe"),
    "Linux": ("material_maker_1_8_linux.tar.gz",
              "8e8eb7050e75086cfafeb4ddc0b09c4fe117f529693e611d6fccca1651e913b3",
              "material_maker_1_8_linux/material_maker.x86_64"),
}


class ToolError(Exception):
    pass


def install(base, name, url, expected, program):
    """Unpacks an archive in base/name. The folder appears only when it is complete."""
    folder = base / name
    if (folder / program).is_file():
        return folder / program
    print(f"[Arena] Scarico {url}")
    with tempfile.TemporaryDirectory(dir=base) as temporary:
        archive = Path(temporary) / url.rsplit("/", 1)[1]
        with urllib.request.urlopen(url, timeout=60) as response, archive.open("wb") as output:
            shutil.copyfileobj(response, output)
        with archive.open("rb") as data:
            if hashlib.file_digest(data, "sha256").hexdigest() != expected:
                raise ToolError(f"{archive.name} non è il file atteso: non lo uso")
        unpacked = Path(temporary) / "contenuto"
        if archive.suffix == ".zip":
            with zipfile.ZipFile(archive) as content:
                content.extractall(unpacked)
        else:
            with tarfile.open(archive) as content:
                content.extractall(unpacked, filter="data")
        if not (unpacked / program).is_file():
            raise ToolError(f"{archive.name} non contiene {program}")
        if folder.exists():
            shutil.rmtree(folder)
        unpacked.rename(folder)
    return folder / program


def checkout(base, name, repository, commit):
    """Copies one commit of a repository in base/name-commit. The folder appears only when it is complete."""
    folder = base / f"{name}-{commit[:7]}"
    if folder.is_dir():
        return folder
    print(f"[Arena] Scarico {repository}")
    with tempfile.TemporaryDirectory(dir=base) as temporary:
        copy = Path(temporary) / name
        for command in (["init", "-q", str(copy)],
                        ["-C", str(copy), "fetch", "-q", "--depth", "1", repository, commit],
                        ["-C", str(copy), "-c", "advice.detachedHead=false", "checkout", "-q", commit]):
            subprocess.run(["git", *command], check=True)
        copy.rename(folder)
    return folder


def earshot(base, listen):
    """Earshot in its own Python: it makes sound effects from a request in words, and judges them."""
    source = checkout(base, "earshot", *EARSHOT)
    folder = base / f"python-{source.name}"
    programs = folder / ("Scripts" if platform.system() == "Windows" else "bin")
    suffix = ".exe" if platform.system() == "Windows" else ""
    program = programs / f"earshot{suffix}"
    ready = program.is_file() and subprocess.run(
        [str(program), "--version"], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode == 0
    if not ready:
        print("[Arena] Installo Earshot")
        venv.create(folder, with_pip=True, clear=True)
        subprocess.run([str(programs / f"python{suffix}"), "-m", "pip", "install", "-qq",
                        "--disable-pip-version-check", str(source)], check=True)
    if listen:
        print("[Arena] Preparo l'ascolto di Earshot")
        subprocess.run([str(programs / f"python{suffix}"), "-m", "pip", "install", "-qq",
                        "--disable-pip-version-check", f"{source}[listen]"], check=True)
        # The default download goes through other hosts, which the cloud sessions do not reach.
        report = subprocess.run([str(program), "doctor", "--fetch", "--json"], check=True,
                                stdout=subprocess.PIPE, encoding="utf-8",
                                env={**os.environ, "HF_HUB_DISABLE_XET": "1", "PYTHONIOENCODING": "utf-8"})
        # It ends without an error even when a download fails.
        missing = [name for name, cached in json.loads(report.stdout)["models_cached"].items() if not cached]
        if missing:
            raise ToolError(f"modelli di Earshot non scaricati: {', '.join(missing)}")
    return program


def blender_python(base):
    """Blender as a Python library. On Windows the installed Blender does the same."""
    folder = base / f"python-blender-{BPY}"
    python = folder / "bin" / "python"
    ready = python.is_file() and subprocess.run(
        [str(python), "-c", "import bpy, numpy, OpenImageIO"],
        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode == 0
    if not ready:
        print(f"[Arena] Installo Blender {BPY} per Python")
        venv.create(folder, with_pip=True, clear=True)
        subprocess.run([str(python), "-m", "pip", "install", "-q", "--disable-pip-version-check",
                        f"bpy=={BPY}", "numpy", "openimageio==3.2.3.0"], check=True)
    return python


def main():
    parser = argparse.ArgumentParser(description="Prepara gli strumenti di Arena")
    parser.add_argument("--ascolto", action="store_true", help="anche i modelli con cui Earshot ascolta")
    options = parser.parse_args()
    system = platform.system()
    if system not in MATERIAL_MAKER_BUILDS:
        raise ToolError(f"Sistema non previsto: {system}")
    gltfpack = find_gltfpack()
    base = gltfpack.parents[1]
    archive, expected, program = MATERIAL_MAKER_BUILDS[system]
    found = {
        "gltfpack": gltfpack,
        "MATERIAL_MAKER": install(base, "material-maker-1.8", MATERIAL_MAKER + archive, expected, program),
        "EFFEKSEER": install(base, "effekseer-1.80.8", EFFEKSEER, EFFEKSEER_SHA,
                             "Effekseer1.80.8Win/Tool/bin/Effekseer.exe"),
        "EARSHOT": earshot(base, options.ascolto),
        "MARKETING": checkout(base, "marketing", *MARKETING) / "skills",
    }
    if system == "Linux":
        found["Python con Blender"] = blender_python(base)
    print("[Arena] Strumenti pronti:")
    for name, path in found.items():
        print(f"  {name} = {path}")


if __name__ == "__main__":
    try:
        main()
    except (ToolError, LightenError, OSError, subprocess.CalledProcessError) as error:
        print(f"[Arena] ERRORE: {error}", file=sys.stderr)
        sys.exit(1)
