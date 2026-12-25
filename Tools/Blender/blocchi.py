"""Cuts an arena into blocks when it is exported, so that the game draws only the blocks in front of the camera.

A model as large as the arena is always drawn whole, also behind the player, and every flame lights all of it.
The .blend keeps the whole objects, which are easier to edit. arena_pipeline.py calls this module at each export:
  cut()           Mura becomes Mura_1, Mura_2... one for each square of the ground
  update_scene()  writes the same blocks in the Unity scene, with the material and the shadows of the object they come from
"""
import re

import bmesh
import bpy

BLOCK_METERS = 12.0
# Light, and with birds that turn around the whole arena: they would disappear together with their block.
WHOLE = {"Orizzonte"}
FIRST_ID = 210000
MASK = 0xFFFFFFFFFFFFFFFF


def cut():
    """Replaces the objects of the open file, which must not be saved. Returns the names by original object."""
    blocks = {}
    for source in sorted((obj for obj in bpy.context.scene.objects if obj.type == "MESH"), key=lambda obj: obj.name):
        if source.name in WHOLE:
            blocks[source.name] = [source.name]
            continue
        squares = {}
        for face in source.data.polygons:
            center = source.matrix_world @ face.center
            square = (int(center.x // BLOCK_METERS), int(center.y // BLOCK_METERS))
            squares.setdefault(square, set()).add(face.index)
        blocks[source.name] = []
        for number, square in enumerate(sorted(squares), 1):
            block = source.copy()
            block.data = source.data.copy()
            block.name = block.data.name = f"{source.name}_{number}"
            mesh = bmesh.new()
            mesh.from_mesh(block.data)
            mesh.faces.ensure_lookup_table()
            others = [face for face in mesh.faces if face.index not in squares[square]]
            bmesh.ops.delete(mesh, geom=others, context="FACES")
            mesh.to_mesh(block.data)
            mesh.free()
            bpy.context.scene.collection.objects.link(block)
            blocks[source.name].append(block.name)
        bpy.data.objects.remove(source)
    return blocks


def update_scene(scene, model_meta, blocks):
    """Replaces the renderers of the scene. Everything else, such as the collisions, stays as it is."""
    model = re.search(r"^guid: (\w+)", model_meta.read_text(encoding="utf-8"), re.M)[1]
    header, *documents = re.split(r"(?=^--- !u!)", scene.read_text(encoding="utf-8"), flags=re.M)
    by_id = {re.match(r"--- !u!\d+ &(\d+)", document)[1]: document for document in documents}
    shown = [text for text in by_id.values() if text.split("\n")[1] == "MeshFilter:" and model in text]

    templates, old, parent = {}, set(), None
    for mesh_filter in shown:
        owner = re.search(r"m_GameObject: \{fileID: (\d+)\}", mesh_filter)[1]
        parts = [owner, *re.findall(r"- component: \{fileID: (\d+)\}", by_id[owner])]
        name = re.sub(r"_\d+$", "", re.search(r"m_Name: (.+)", by_id[owner])[1])
        templates.setdefault(name, [by_id[part] for part in parts])
        old.update(parts)
        parent = re.search(r"m_Father: \{fileID: (\d+)\}", by_id[parts[1]])[1]
    if set(templates) != set(blocks):
        raise ValueError(f"{scene.name}: oggetti della scena {sorted(templates)}, del modello {sorted(blocks)}")

    created, transforms, next_id = [], [], FIRST_ID
    for source, names in blocks.items():
        for name in names:
            ids = {re.match(r"--- !u!\d+ &(\d+)", part)[1]: str(next_id + index) for index, part in enumerate(templates[source])}
            next_id += len(ids)
            for part in templates[source]:
                part = re.sub(r"(&|fileID: )(\d+)\b", lambda found: found[1] + ids.get(found[2], found[2]), part)
                part = re.sub(r"m_Name: .+", f"m_Name: {name}", part)
                part = re.sub(r"m_Mesh: \{fileID: -?\d+", f"m_Mesh: {{fileID: {mesh_id(name)}", part)
                created.append(part)
                if part.split("\n")[1] == "Transform:":
                    transforms.append(re.match(r"--- !u!4 &(\d+)", part)[1])

    kept, written = [], False
    for key, document in by_id.items():
        if key in old:
            continue
        if key == parent:
            others = [child for child in re.findall(r"^  - \{fileID: (\d+)\}\n", document, re.M) if child not in old]
            lines = "".join(f"  - {{fileID: {child}}}\n" for child in others + transforms)
            document = re.sub(r"  m_Children:\n(  - \{fileID: \d+\}\n)+", "  m_Children:\n" + lines, document)
        if document.startswith("--- !u!1660057539") and not written:
            kept.extend(created)
            written = True
        kept.append(document)
    if not written:
        kept.extend(created)
    clash = {match for match in re.findall(r"^--- !u!\d+ &(\d+)", "".join(kept), re.M)}
    if len(clash) != len(kept):
        raise ValueError(f"{scene.name}: identificatori ripetuti")
    scene.write_text(header + "".join(kept), encoding="utf-8", newline="\n")


def mesh_id(name):
    """The number that Unity gives to a mesh of a model, from its name."""
    value = xxh64(f"Type:Mesh->{name}0".encode())
    return value - (1 << 64) if value >> 63 else value


def xxh64(data):
    """The hash of Unity for the parts of a model. Blender has no module for it."""
    p1, p2, p3, p4, p5 = (
        0x9E3779B185EBCA87, 0xC2B2AE3D27D4EB4F, 0x165667B19E3779F9, 0x85EBCA77C2B2AE63, 0x27D4EB2F165667C5)

    def turn(value, bits):
        return ((value << bits) | (value >> (64 - bits))) & MASK

    def mix(total, lane):
        return turn((total + lane * p2) & MASK, 31) * p1 & MASK

    position = 0
    if len(data) >= 32:
        lanes = [(p1 + p2) & MASK, p2, 0, -p1 & MASK]
        while position + 32 <= len(data):
            for index in range(4):
                lanes[index] = mix(lanes[index], int.from_bytes(data[position:position + 8], "little"))
                position += 8
        total = sum(turn(lane, bits) for lane, bits in zip(lanes, (1, 7, 12, 18))) & MASK
        for lane in lanes:
            total = ((total ^ mix(0, lane)) * p1 + p4) & MASK
    else:
        total = p5
    total = (total + len(data)) & MASK
    while position + 8 <= len(data):
        total = (turn(total ^ mix(0, int.from_bytes(data[position:position + 8], "little")), 27) * p1 + p4) & MASK
        position += 8
    if position + 4 <= len(data):
        total = (turn(total ^ (int.from_bytes(data[position:position + 4], "little") * p1 & MASK), 23) * p2 + p3) & MASK
        position += 4
    for byte in data[position:]:
        total = turn(total ^ (byte * p5 & MASK), 11) * p1 & MASK
    total = (total ^ (total >> 33)) * p2 & MASK
    total = (total ^ (total >> 29)) * p3 & MASK
    return total ^ (total >> 32)
