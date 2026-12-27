"""Reads and changes an Effekseer effect (.efkefc) without opening its editor.

  python Tools/Effekseer/effetti.py list VFX_Laser.efkefc --filter ColorAll
  python Tools/Effekseer/effetti.py set VFX_Laser.efkefc --output VFX_LaserFuoco.efkefc \\
      --program <folder>/Tool/bin/Effekseer.exe LaserCore/DrawingValues/ColorAll/Fixed/R=255

A path starts with the name of the node, as shown by "list". --program can be left out when the
EFFEKSEER variable holds the same path. Keep the new file next to the original, because textures
are found by relative path.

An .efkefc holds the project of the editor and the compiled effect that the game plays. "set"
changes the first, then Effekseer writes the second again.
"""

import argparse
import os
import struct
import subprocess
import sys
import zlib
from pathlib import Path

MAGIC = b"EFKE"
HEADER = 8


class EffectError(Exception):
    pass


def read_chunks(path):
    data = path.read_bytes()
    if data[:4] != MAGIC:
        raise EffectError(f"Non è un file .efkefc: {path.name}")
    chunks, position = [], HEADER
    while position + 8 <= len(data):
        size = struct.unpack_from("<i", data, position + 4)[0]
        chunks.append((data[position:position + 4], data[position + 8:position + 8 + size]))
        position += 8 + size
    return data[:HEADER], chunks


def write_chunks(path, header, chunks):
    path.write_bytes(header + b"".join(kind + struct.pack("<i", len(body)) + body for kind, body in chunks))


def parse(raw):
    """The project is a tree of [name, value or None, children or None], with names and values in tables."""
    position = 0

    def number(layout):
        nonlocal position
        value = struct.unpack_from(layout, raw, position)[0]
        position += struct.calcsize(layout)
        return value

    def table():
        nonlocal position
        words = {}
        for _ in range(number("<H")):
            size = number("<H")
            word = raw[position:position + size].decode("utf-8")
            position += size
            words[number("<H")] = word
        return words

    names, values = table(), table()

    def branch():
        items = []
        for _ in range(number("<H")):
            name = names[number("<H")]
            value = values[number("<H")] if number("<i") else None
            items.append([name, value, branch() if number("<i") else None])
        return items

    tree = branch()
    if position != len(raw):
        raise EffectError("Formato del progetto non riconosciuto")
    return tree


def build(tree):
    names, values = {}, {}

    def branch(items):
        data = struct.pack("<H", len(items))
        for name, value, children in items:
            data += struct.pack("<Hi", names.setdefault(name, len(names)), value is not None)
            if value is not None:
                data += struct.pack("<H", values.setdefault(value, len(values)))
            data += struct.pack("<i", children is not None)
            if children is not None:
                data += branch(children)
        return data

    def table(words):
        data = struct.pack("<H", len(words))
        for word, index in words.items():
            encoded = word.encode("utf-8")
            data += struct.pack("<H", len(encoded)) + encoded + struct.pack("<H", index)
        return data

    body = branch(tree)
    return table(names) + table(values) + body


def effect_nodes(items):
    for name, _, children in items:
        if name == "Node" and children:
            yield children
        if children:
            yield from effect_nodes(children)


def child(items, name):
    return next((item for item in items if item[0] == name), None)


def node_name(node):
    name = child(node, "Name")
    return name[1] if name else "?"


def values_of(items, path):
    for name, value, children in items:
        # The nodes below have their own name, so they are listed on their own.
        if name == "Children":
            continue
        if value is not None:
            yield f"{path}/{name}", value
        if children:
            yield from values_of(children, f"{path}/{name}")


def change(tree, path, value):
    name, *steps = path.split("/")
    found = [node for node in effect_nodes(tree) if node_name(node) == name]
    if len(found) != 1 or not steps:
        raise EffectError(f"'{path}': serve il nome di un solo nodo, trovati {len(found)}")
    items = found[0]
    for step in steps:
        item = child(items, step)
        if item is None:
            # Effekseer leaves out the values that are still the default.
            item = [step, None, None]
            items.append(item)
        if step is not steps[-1]:
            if item[2] is None:
                item[2] = []
            items = item[2]
    print(f"[Arena] {path}: {item[1] or 'predefinito'} -> {value}")
    item[1] = value


def compile_effect(program, path):
    if not program or not Path(program).is_file():
        raise EffectError("Serve --program con il percorso di Tool/bin/Effekseer.exe, o la variabile EFFEKSEER")
    subprocess.run([str(program), "-cui", "-in", str(path), "-o", str(path)], check=True, timeout=120)


def main():
    parser = argparse.ArgumentParser(prog="effetti")
    commands = parser.add_subparsers(dest="command", required=True)
    lister = commands.add_parser("list", help="mostra i valori")
    lister.add_argument("effect", type=Path)
    lister.add_argument("--filter", default="")
    setter = commands.add_parser("set", help="cambia valori e salva un effetto nuovo")
    setter.add_argument("effect", type=Path)
    setter.add_argument("changes", nargs="+", metavar="percorso=valore")
    setter.add_argument("--output", type=Path, required=True)
    setter.add_argument("--program", default=os.environ.get("EFFEKSEER"))
    options = parser.parse_args()

    header, chunks = read_chunks(options.effect)
    packed = next((body for kind, body in chunks if kind == b"EDIT"), None)
    if packed is None:
        raise EffectError("L'effetto non contiene il progetto dell'editor")
    tree = parse(zlib.decompress(packed))

    if options.command == "list":
        for node in effect_nodes(tree):
            for path, value in values_of(node, node_name(node)):
                if options.filter in path:
                    print(f"{path} = {value}")
        return

    output = options.output.resolve()
    if output == options.effect.resolve():
        raise EffectError("--output deve essere un file nuovo: l'originale resta com'è")
    for item in options.changes:
        path, separator, value = item.partition("=")
        if not separator:
            raise EffectError(f"'{item}': formato percorso=valore")
        change(tree, path, value)
    write_chunks(output, header, [(kind, zlib.compress(build(tree)) if kind == b"EDIT" else body)
                                  for kind, body in chunks])
    compile_effect(options.program, output)
    print(f"[Arena] Creato {output}")


if __name__ == "__main__":
    try:
        main()
    except (EffectError, subprocess.SubprocessError, OSError, zlib.error) as error:
        print(f"[Arena] ERRORE: {error}", file=sys.stderr)
        sys.exit(1)
