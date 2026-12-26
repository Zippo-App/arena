"""What the characters made on the shared body have in common: terra.py, fuoco.py, aria.py and acqua.py.

The body, its skeleton and its weights come from CHR_Fuoco_v001.blend. Each character adds its own parts, that follow the
bones, and paints two textures: one for the body and one, split in cells, for the parts.
Needs numpy and Pillow in the Python of Blender.
"""
import io
import json
import math
import random
import struct
from pathlib import Path

import bpy
import bmesh  # after bpy, which provides it
import numpy as np
from mathutils import Vector
from PIL import Image, ImageDraw

from scheletro import improve

REPO = Path(__file__).resolve().parents[2]
BASE = REPO / "ArtSource/Meshy/CHR_Base_v001.glb"
SIZE, CELLS = 2048, 4
C = SIZE // CELLS                                          # pixels of a cell
TURN = 2 * math.pi


class Parts:
    """Triangles and quads with their place in the texture and the bones they follow."""

    def __init__(self, seed=7):
        self.random = random.Random(seed)
        self.points, self.weights, self.faces, self.uvs, self.cells = [], [], [], [], []

    def add(self, points, faces, cell, bones, uvs=None):
        """Bones: a dictionary, or a function of the point. UVs: one for each point, or none to project them."""
        first = len(self.points)
        points = [Vector(p) for p in points]
        self.points += points
        self.weights += [bones(p) if callable(bones) else bones for p in points]
        shift = (self.random.uniform(.1, .5), self.random.uniform(.1, .5))
        for face in faces:
            self.faces.append([first + i for i in face])
            self.cells.append(cell)
            if uvs:
                self.uvs.append([uvs[i] for i in face])
                continue
            corners = [points[i] for i in face]
            normal = (corners[1] - corners[0]).cross(corners[2] - corners[0])
            axis = max(range(3), key=lambda i: abs(normal[i]))
            a, b = [i for i in range(3) if i != axis]
            low = [min(c[k] for c in corners) for k in (a, b)]
            # Half a metre fills a cell, and a long face stays inside.
            self.uvs.append([tuple(min(.98, max(.02, (c[k] - low[n]) * 2 + (low[n] * 2 + shift[n]) % .5)) for n, k in enumerate((a, b))) for c in corners])

    def hull(self, points, cell, bones):
        b = bmesh.new()
        for p in points:
            b.verts.new(p)
        bmesh.ops.convex_hull(b, input=b.verts[:])
        bmesh.ops.delete(b, geom=[v for v in b.verts if not v.link_faces], context="VERTS")
        bmesh.ops.dissolve_limit(b, angle_limit=.09, verts=b.verts[:], edges=b.edges[:])
        bmesh.ops.recalc_face_normals(b, faces=b.faces[:])
        b.verts.index_update()
        self.add([v.co.copy() for v in b.verts], [[v.index for v in f.verts] for f in b.faces], cell, bones)
        b.free()

    def tube(self, rings, cell, bones, closed=False, caps=True):
        """Rings of the same number of points, one after the other."""
        n, points = len(rings[0]), [p for ring in rings for p in ring]
        count = len(rings) if closed else len(rings) - 1
        faces = [[k * n + i, k * n + (i + 1) % n, (k + 1) % len(rings) * n + (i + 1) % n, (k + 1) % len(rings) * n + i] for k in range(count) for i in range(n)]
        if caps and not closed:
            faces += [list(range(n))[::-1], [(len(rings) - 1) * n + i for i in range(n)]]
        # Whatever the order of the rings, the faces look outside.
        if (caps or closed) and sum(Vector(points[f[0]]).dot(Vector(points[f[i]]).cross(Vector(points[f[i + 1]]))) for f in faces for i in range(1, len(f) - 1)) < 0:
            faces = [f[::-1] for f in faces]
        self.add(points, faces, cell, bones)

    def sheet(self, grid, thickness, cell, bones, under=None, uvs=None):
        """A bent plate: rows of points, thick along the normal."""
        rows, columns = len(grid), len(grid[0])
        grid = [[Vector(p) for p in row] for row in grid]
        back = []
        for r in range(rows):
            for c in range(columns):
                u = grid[r][min(c + 1, columns - 1)] - grid[r][max(c - 1, 0)]
                v = grid[min(r + 1, rows - 1)][c] - grid[max(r - 1, 0)][c]
                back.append(grid[r][c] - u.cross(v).normalized() * thickness)
        front = [p for row in grid for p in row]
        at = lambda r, c: r * columns + c
        quads = [[at(r, c), at(r, c + 1), at(r + 1, c + 1), at(r + 1, c)] for r in range(rows - 1) for c in range(columns - 1)]
        place = uvs or [(.03 + .94 * c / (columns - 1), .03 + .94 * r / (rows - 1)) for r in range(rows) for c in range(columns)]
        self.add(front, quads, cell, bones, place)
        self.add(back, [f[::-1] for f in quads], cell if under is None else under, bones, place)
        border = [at(0, c) for c in range(columns)] + [at(r, columns - 1) for r in range(1, rows)] + [at(rows - 1, c) for c in range(columns - 2, -1, -1)] + [at(r, 0) for r in range(rows - 2, 0, -1)]
        n = len(border)
        self.add([front[i] for i in border] + [back[i] for i in border], [[(i + 1) % n, i, n + i, n + (i + 1) % n] for i in range(n)], cell if under is None else under, bones,
                 [place[i] for i in border] * 2)


    def pipe(self, points, radius, cell, bones, steps=14, sides=7):
        rings = []
        for k in range(steps + 1):
            t = k / steps
            d = (along(points, t + .02) - along(points, t - .02)).normalized()
            s = d.orthogonal().normalized() if abs(d.x) > .9 else d.cross(Vector((1, 0, 0))).normalized()
            u = d.cross(s)
            # Ridges, like a real hose.
            r = radius * (1.16 if k % 2 else 1)
            rings.append([along(points, t) + (s * math.cos(a) + u * math.sin(a)) * r for a in (i * TURN / sides for i in range(sides))])
        self.tube(rings, cell, bones)

    def plate(self, outline, out, depth, cell, bones, inset=.16, sink=.012, ridge=()):
        """A convex plate of armor with cut borders. Out is where it looks, ridge other points on its top."""
        outline, out = [Vector(p) for p in outline], Vector(out).normalized()
        middle = sum(outline, Vector()) / len(outline)
        self.hull([p - out * sink for p in outline] + [p + out * depth * .35 for p in outline]
                  + [p.lerp(middle, inset) + out * depth for p in outline] + [Vector(p) for p in ridge], cell, bones)

    def blade(self, points, wide, thin, cells, bones, across=(1, 0, 0), steps=8, full=.30):
        """A flame, a horn or a fin along a curve: it grows, then it ends in a point. Cells from the root to the tip."""
        rings = []
        for k in range(steps + 1):
            t = k / steps
            p, d = along(points, t), (along(points, t + .03) - along(points, t - .03)).normalized()
            side = (Vector(across) - d * d.dot(Vector(across))).normalized()
            high = d.cross(side)
            size = (.72 + .28 * t / full if t < full else ((1 - t) / (1 - full)) ** .75) + .02
            rings.append([p + high * wide * size, p + side * thin * size, p - high * wide * size, p - side * thin * size])
        cuts = [round(steps * k / len(cells)) for k in range(len(cells) + 1)]
        for a, b, cell in zip(cuts, cuts[1:], cells):
            self.tube(rings[a:b + 1], cell, bones)


def along(points, t):
    """A soft curve through some points."""
    t = max(0, min(1, t)) * (len(points) - 1)
    i = min(int(t), len(points) - 2)
    t -= i
    a, b, c, d = (Vector(points[max(0, min(len(points) - 1, k))]) for k in (i - 1, i, i + 1, i + 2))
    return (b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * t * t + (b * 3 - a - c * 3 + d) * t ** 3) * .5


def circle(center, radius, n, axis="z", turn=0.0, squash=1.0):
    points = []
    for i in range(n):
        a, b = math.cos(turn + i * TURN / n) * radius, math.sin(turn + i * TURN / n) * radius * squash
        points.append(Vector(center) + Vector({"z": (a, b, 0), "y": (a, 0, b), "x": (0, a, b)}[axis]))
    return points


def bone(name):
    return "mixamorig:" + name


def noise(size, cells, seed):
    """Soft spots, 0 to 1."""
    r = np.random.default_rng(seed)
    small = Image.fromarray((r.random((cells, cells)) * 255).astype(np.uint8))
    return np.asarray(small.resize((size, size), Image.BICUBIC), np.float32) / 255


def worn(color, size, seed, scratches=26, under=(.36, .355, .345)):
    """Flat paint with chips, scratches and dirt, all with hard borders. Under the paint there is another colour."""
    picture = Image.new("RGB", (size, size), tuple(int(c * 255) for c in color))
    draw, r = ImageDraw.Draw(picture), random.Random(seed)
    for _ in range(scratches):
        x, y, a, length = r.uniform(0, size), r.uniform(0, size), r.uniform(-.5, .5), r.uniform(.02, .11) * size
        tone = r.choice((.72, .80, 1.16))
        draw.line([x, y, x + math.cos(a) * length, y + math.sin(a) * length], tuple(min(255, int(c * 255 * tone)) for c in color), r.choice((1, 2, 3)))
    pixels = np.asarray(picture, np.float32) / 255
    grime = noise(size, 5, seed) * .6 + noise(size, 21, seed + 1) * .4
    chips = noise(size, 17, seed + 2) * .72 + noise(size, 60, seed + 3) * .28
    pixels *= np.where(grime > .60, .88, 1)[..., None] * np.where(grime > .70, .88, 1)[..., None]
    pixels = np.where((chips > .86)[..., None], pixels * .52, pixels)
    return np.where((chips > .89)[..., None], np.array(under) * 1.25, pixels)


def places(body, size):
    """For each pixel of the texture of the body, where it is on the body in the T pose."""
    result = np.full((size, size, 3), np.nan, np.float32)
    data, uv = body.data, body.data.uv_layers[0].data
    data.calc_loop_triangles()
    for triangle in data.loop_triangles:
        if triangle.material_index:
            continue
        t = np.array([uv[i].uv for i in triangle.loops]) * size
        p = np.array([data.vertices[i].co for i in triangle.vertices])
        t[:, 1] = size - t[:, 1]
        low, high = np.floor(t.min(0) - 2).astype(int).clip(0), np.ceil(t.max(0) + 2).astype(int).clip(0, size)
        ys, xs = np.mgrid[low[1]:high[1], low[0]:high[0]] + .5
        e, f = t[1] - t[0], t[2] - t[0]
        area = e[0] * f[1] - e[1] * f[0]
        if abs(area) < 1e-9 or not xs.size:
            continue
        a = ((xs - t[0, 0]) * f[1] - (ys - t[0, 1]) * f[0]) / area
        c = (e[0] * (ys - t[0, 1]) - e[1] * (xs - t[0, 0])) / area
        inside = np.minimum(np.minimum(a, c), 1 - a - c)
        view = result[low[1]:high[1], low[0]:high[0]]
        # A little outside too, against seams, without covering what belongs to another triangle.
        near = (inside > -1e-4) | ((inside > -.35) & np.isnan(view[..., 0]))
        view[near] = (p[0] + a[..., None] * (p[1] - p[0]) + c[..., None] * (p[2] - p[0]))[near]
    return result


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def base_picture():
    """The texture of the shared body: its light and dark parts say what is armor and what is cloth."""
    raw = BASE.read_bytes()
    length = struct.unpack("<I", raw[12:16])[0]
    info = json.loads(raw[20:20 + length])
    view = info["bufferViews"][info["images"][0]["bufferView"]]
    start = 28 + length + view.get("byteOffset", 0)
    return np.asarray(Image.open(io.BytesIO(raw[start:start + view["byteLength"]])).convert("RGB").resize((SIZE, SIZE)), np.float32) / 255


def attach(parts):
    """Takes the old parts away from the body and makes the mesh of the new ones. Returns both."""
    body = next(o for o in bpy.data.objects if o.type == "MESH")
    b = bmesh.new()
    b.from_mesh(body.data)
    bmesh.ops.delete(b, geom=[v for v in b.verts if all(f.material_index == 1 for f in v.link_faces)], context="VERTS")
    b.to_mesh(body.data)
    b.free()

    mesh = bpy.data.meshes.new("Parts")
    mesh.from_pydata(parts.points, [], parts.faces)
    layer = mesh.uv_layers.new(name="UVMap")
    for polygon, corners, cell in zip(mesh.polygons, parts.uvs, parts.cells):
        polygon.use_smooth = False
        for loop, (u, v) in zip(polygon.loop_indices, corners):
            layer.data[loop].uv = ((cell % CELLS + .02 + .96 * u) / CELLS, 1 - (cell // CELLS + .02 + .96 * v) / CELLS)
    kit = bpy.data.objects.new("Parts", mesh)
    bpy.context.scene.collection.objects.link(kit)
    for index, weights in enumerate(parts.weights):
        for name, weight in weights.items():
            (kit.vertex_groups.get(name) or kit.vertex_groups.new(name=name)).add([index], weight, "REPLACE")
    return body, kit


def wear_helmet(name, kit, atlas, light):
    """Adds the sculpted helmet of the first version of a character. Its texture takes the four free cells at the lower right."""
    with bpy.data.libraries.load(str(REPO / f"ArtSource/Blender/PRP_Elmo{name}_v001.blend")) as (_, wanted):
        wanted.objects, wanted.images = ["Helmet"], ["Helmet_BaseColor", "Helmet_Emission"]
    helmet, half = wanted.objects[0], SIZE // 2
    bpy.context.scene.collection.objects.link(helmet)
    for target, image in zip((atlas, light), wanted.images):
        pixels = np.empty(half * half * 4, np.float32)
        image.pixels.foreach_get(pixels)
        target[half:, half:] = pixels.reshape(half, half, 4)[::-1, :, :3]
    for corner in helmet.data.uv_layers[0].data:
        corner.uv = (.5 + corner.uv.x / 2, corner.uv.y / 2)
    bpy.ops.object.select_all(action="DESELECT")
    helmet.select_set(True)
    kit.select_set(True)
    bpy.context.view_layer.objects.active = kit
    bpy.ops.object.join()


def save(pixels, folder, name):
    folder.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(pixels, 0, 1) * 255 + .5).astype(np.uint8)).save(folder / name)
    return str(folder / name)


def finish(character, body, kit, pictures, lights, out):
    """One mesh with two materials, like the others. Pictures and lights are for "Body" and "Parts"."""
    folder = REPO / f"Assets/_Arena/Art/Characters/{character}"
    for name, pixels in lights.items():
        save(pixels, folder, f"CHR_{character}_{name}_Emission.png")
    improve(body, kit)
    faces, materials = len(kit.data.polygons), []
    for name, pixels in pictures.items():
        material = bpy.data.materials.new(f"MAT_{character}_{name}")
        material.use_nodes = True
        texture = material.node_tree.nodes.new("ShaderNodeTexImage")
        texture.image = bpy.data.images.load(save(pixels, folder, f"CHR_{character}_{name}_BaseColor.png"))
        material.node_tree.links.new(texture.outputs[0], material.node_tree.nodes["Principled BSDF"].inputs[0])
        materials.append(material)

    kit.data.materials.append(materials[1])
    body.data.materials.clear()
    body.data.materials.append(materials[0])
    for polygon in body.data.polygons:
        polygon.material_index = 0
    bpy.ops.object.select_all(action="DESELECT")
    kit.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    body.name = body.data.name = f"CHR_{character}"
    for old in [m for m in bpy.data.materials if m.users == 0]:
        bpy.data.materials.remove(old)
    for image in [i for i in bpy.data.images if i.users == 0]:
        bpy.data.images.remove(image)
    body.data.calc_loop_triangles()
    print(f"CHR_{character}", len(body.data.loop_triangles), "triangles,", faces, "faces in the parts")
    bpy.ops.wm.save_as_mainfile(filepath=str(out), compress=True)
