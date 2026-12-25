"""Makes the model and the textures of Aria on the body shared by every character.

    blender -b ArtSource/Blender/CHR_Fuoco_v001.blend -P Tools/Blender/aria.py -- ArtSource/Blender/CHR_Aria_v001.blend
    blender -b ArtSource/Blender/CHR_Aria_v001.blend -P Tools/Blender/arena_pipeline.py -- export

Only the body, its skeleton and its weights come from that file. The hat, the mask, the scarf, the turbine and the
fins are made here. White, grey and ochre. Reserved for other elements: blue (water), yellow
(lightning), violet (shadow), green (poison).
Needs numpy and Pillow in the Python of Blender.
"""
import io
import json
import math
import random
import struct
import sys
from pathlib import Path

import bpy
import bmesh  # after bpy, which provides it
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFilter

REPO = Path(__file__).resolve().parents[2]
BASE = REPO / "ArtSource/Meshy/CHR_Base_v001.glb"
TEXTURES = REPO / "Assets/_Arena/Art/Characters/Aria"
OUT = Path(sys.argv[-1]).resolve()

# The sun of the arena is warm and strong: the ochre is duller here than it looks in the game.
WHITE, CHARCOAL, SLATE = (.86, .858, .85), (.20, .20, .20), (.36, .355, .345)
OCHRE, OCHRE_DARK, STRAW = (.565, .435, .235), (.38, .295, .17), (.66, .64, .58)
GLOW = (1.0, .97, .88)
SIZE, CELLS = 2048, 4
# Places in the texture of the parts.
VANE, VANE_OCHRE, PLAIN, DARK, CLOTH, LIGHT, UNDER, MASK = range(8)

TURN = 2 * math.pi
q = random.Random(7)


# ---------------------------------------------------------------- shapes

class Parts:
    """Triangles and quads with their place in the texture and the bones they follow."""

    def __init__(self):
        self.points, self.weights, self.faces, self.uvs, self.cells = [], [], [], [], []

    def add(self, points, faces, cell, bones, uvs=None):
        """Bones: a dictionary, or a function of the point. UVs: one for each point, or none to project them."""
        first = len(self.points)
        points = [Vector(p) for p in points]
        self.points += points
        self.weights += [bones(p) if callable(bones) else bones for p in points]
        shift = (q.uniform(.1, .5), q.uniform(.1, .5))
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


def circle(center, radius, n, axis="z", turn=0.0, squash=1.0):
    points = []
    for i in range(n):
        a, b = math.cos(turn + i * TURN / n) * radius, math.sin(turn + i * TURN / n) * radius * squash
        points.append(Vector(center) + Vector({"z": (a, b, 0), "y": (a, 0, b), "x": (0, a, b)}[axis]))
    return points


def bone(name):
    return "mixamorig:" + name


HEAD, BACK = {bone("Head"): 1}, {bone("Spine1"): 1}
parts = Parts()

# ---------------------------------------------------------------- hat: the vanes of a fan, that overlap

VANES, REACH = 9, .415
hat = Matrix.Translation((0, .012, 1.758)) @ Matrix.Rotation(math.radians(-14), 4, "X") @ Matrix.Rotation(math.radians(-4), 4, "Y")


def slope(r):
    return -.155 * r - .19 * r * r


for i in range(VANES):
    a0, span = i * TURN / VANES, TURN / VANES * 1.22
    # One vane is broken and one was replaced: it has been used.
    reach = REACH * (.86 if i == 5 else 1)
    grid = []
    for r in range(6):
        t, row = r / 5, []
        for c in range(6):
            s = c / 5
            # The tip is cut on the side where the vane comes from, so the border is a saw that turns.
            radius = .060 + (reach * (1 - .115 * (1 - s) ** 1.6) - .060) * t
            a = a0 + span * (s - .5) + .16 * t
            lift = .034 * (1 - s) * (.25 + .75 * t)
            row.append(hat @ Vector((math.cos(a) * radius, math.sin(a) * radius, slope(radius) + lift + .012 * t * math.sin(s * math.pi))))
        grid.append(row[::-1])
    parts.sheet(grid, .0075, VANE_OCHRE if i == 2 else VANE, HEAD, UNDER)
    # A dark rib under each one.
    a = a0 + .06
    side = Vector((-math.sin(a), math.cos(a), 0)) * .006
    rib = [Vector((math.cos(a) * r, math.sin(a) * r, slope(r) + z)) for r, z in ((.05, -.030), (.05, -.004), (.33, -.016), (.33, -.006))]
    parts.hull([hat @ (p + side * k) for p in rib for k in (-1, 1)], DARK, HEAD)

for low, high, r0, r1, cell in ((-.018, .030, .088, .078, DARK), (.030, .052, .066, .046, PLAIN), (.052, .062, .022, .016, DARK)):
    parts.tube([[hat @ p for p in circle((0, 0, z), r, VANES, turn=.2)] for z, r in ((low, r0), (high, r1))], cell, HEAD)
parts.tube([[hat @ p for p in circle((0, 0, z), .083, VANES * 2)] for z in (.006, .013)], LIGHT, HEAD, caps=False)

# ---------------------------------------------------------------- head: a dark hood and a smooth mask, without a face

rings = []
for k in range(8):
    t = k / 7
    z, r = 1.525 + .215 * t, .072 + .040 * math.sin(math.pi * (.12 + .74 * t))
    rings.append([Vector((math.cos(a) * r * .93, .014 + math.sin(a) * r * 1.06, z)) for a in (i * TURN / 12 for i in range(12))])
parts.tube(rings, DARK, HEAD)


def mask_point(s, t, out=0.0):
    """S from side to side, t from the chin to the forehead. The front is a keel."""
    a = s * math.radians(74)
    width = (.050 + .052 * min(1, t * 1.9) ** .7)
    chin = .020 * (1 - t) ** 2 * (1 - abs(s))
    r = 1 + out
    return Vector((math.sin(a) * width * r, .012 - math.cos(a) * (.112 + .012 * (1 - abs(s)) - chin * .6) * r, 1.508 + .024 * abs(s) * (1 - t) + .205 * t - chin * .6))


parts.sheet([[mask_point(-1 + 2 * c / 8, r / 6) for c in range(9)] for r in range(7)], .012, MASK, HEAD, DARK)
for side in (-1, 1):
    # The eyes: two thin cuts that go down towards the outside.
    eye = [mask_point(side * s, t, out) for s, t in ((.16, .585), (.20, .635), (.82, .475), (.80, .500), (.50, .600), (.48, .535)) for out in (.0, .035)]
    parts.hull(eye, LIGHT, HEAD)
    brow = [mask_point(side * s, t, out) for s, t in ((.0, .67), (.0, .76), (.88, .55), (.88, .66)) for out in (.0, .055)]
    parts.hull(brow, DARK, HEAD)
    for r, x0, x1, cell in ((.036, .088, .112, DARK), (.024, .108, .120, PLAIN)):
        parts.tube([circle((side * x, .022, 1.625), r, 8, "x") for x in (x0, x1)], cell, HEAD)
    parts.hull([(side * x, y, z) for x in (.104, .116) for y, z in ((.040, 1.640), (.128, 1.700), (.120, 1.655), (.040, 1.612))], PLAIN, HEAD)
for k in range(3):                                          # breathing slots on the chin
    slot = [mask_point(s, .10 + k * .085 + d, out) for s in (-.17 + .03 * k, .17 - .03 * k) for d in (0, .028) for out in (0, .03)]
    parts.hull(slot, DARK, HEAD)

# ---------------------------------------------------------------- scarf, with two tails that the wind has already lifted

NECK = {bone("Spine2"): .55, bone("Neck"): .45}
for center, major, minor, lean, turn in (((0, .022, 1.492), .118, .034, .16, 0), ((0, .026, 1.527), .104, .028, -.12, .3)):
    rings = []
    for i in range(14):
        a = turn + i * TURN / 14
        out = Vector((math.cos(a), math.sin(a) * .95, 0))
        thick = minor * (1 + .16 * math.sin(a * 3 + turn * 9))
        middle = Vector(center) + out * major + Vector((0, 0, lean * out.y * major))
        rings.append([middle + (out * math.cos(b) + Vector((0, 0, 1)) * math.sin(b) * .85) * thick for b in (j * TURN / 6 for j in range(6))])
    parts.tube(rings, CLOTH, NECK, closed=True)


def spine(p):
    """From the shoulders to the hips, as high as the point is."""
    steps = ((1.46, "Spine2"), (1.33, "Spine1"), (1.18, "Spine"), (1.02, "Hips"))
    if p.z >= steps[0][0]:
        return {bone("Spine2"): 1}
    for (z0, upper), (z1, lower) in zip(steps, steps[1:]):
        if p.z >= z1:
            k = (z0 - p.z) / (z0 - z1)
            return {bone(upper): 1 - k, bone(lower): k}
    return {bone("Hips"): 1}


for side, length, phase in ((-1, .70, 0), (1, .52, 1.4)):
    grid, uvs = [], []
    for r in range(13):
        t = r / 12
        x = side * (.060 + .175 * t ** .8 + .012 * math.sin(t * 6 + phase))
        y = .135 + .155 * math.sin(min(1, t * 1.25) * math.pi / 2) + .026 * math.sin(t * 7 + phase)
        z, width = 1.505 - length * t ** 1.08, .036 + .026 * t
        notch = [0, .4, 1, .4, 0] if t == 1 else [0] * 5
        grid.append([Vector((x + (c - 2) / 2 * width, y + .010 * math.cos((c - 2) * 1.6) - .012 * abs(c - 2) * side * (c - 2) / 2, z + .050 * notch[c])) for c in range(5)])
        uvs += [(.03 + .94 * c / 4, .03 + .94 * t) for c in range(5)]
    parts.sheet(grid, .006, CLOTH, spine, CLOTH, uvs)

# ---------------------------------------------------------------- turbine on the back

center = Vector((0, .185, 1.325))
rings = []
for i in range(18):
    a = i * TURN / 18
    out = Vector((math.cos(a), 0, math.sin(a)))
    rings.append([center + out * r + Vector((0, y, 0)) for r, y in ((.128, -.030), (.140, -.012), (.138, .026), (.124, .036), (.110, .028), (.108, -.026))])
parts.tube(rings, PLAIN, BACK, closed=True)
parts.tube([[center + p for p in circle((0, y, 0), .1085, 18, "y")] for y in (.030, .038)], LIGHT, BACK, caps=False)
parts.tube([[center + p for p in circle((0, y, 0), r, 9, "y")] for y, r in ((-.05, .034), (.018, .034), (.036, .020))], DARK, BACK)
parts.tube([[center + p for p in circle((0, y, 0), r, 9, "y")] for y, r in ((.036, .013), (.044, .010))], LIGHT, BACK)
for i in range(7):
    grid = []
    for r in range(4):
        radius, row = .028 + .080 * r / 3, []
        for c in range(3):
            a = i * TURN / 7 + (c - 1) * .27 + .22 * r / 3
            row.append(center + Vector((math.cos(a) * radius, .012 - (c - 1) * .016, math.sin(a) * radius)))
        grid.append(row)
    parts.sheet(grid, .003, UNDER, BACK, UNDER)
parts.hull([(x, y, z) for x in (-.055, .055) for y in (.085, .160) for z in (1.265, 1.385)] + [(0, .10, 1.45), (0, .10, 1.21)], DARK, BACK)

# ---------------------------------------------------------------- arms, shoulder and legs

for side, name in ((1, "Left"), (-1, "Right")):
    fore, leg = {bone(name + "ForeArm"): 1}, {bone(name + "Leg"): 1}
    axis = lambda x: Vector((side * x, .05 - (x - .41) * .125, 1.425))
    parts.tube([[axis(x) + Vector((0, math.cos(b) * r, math.sin(b) * r * .92)) for b in (j * TURN / 8 + .39 for j in range(8))]
                for x, r in ((.462, .056), (.480, .066), (.585, .058), (.630, .047), (.640, .041))], PLAIN, fore)
    for x, r in ((.505, .069), (.600, .0595)):
        parts.tube([[axis(k) + Vector((0, math.cos(b) * r, math.sin(b) * r * .92)) for b in (j * TURN / 8 + .39 for j in range(8))] for k in (x, x + .012)], DARK, fore)
    for k in range(3):                                      # fins, longer towards the elbow
        x, high = .590 - k * .040, .060 + k * .022
        thin = Vector((0, .004, 0))
        blade = [axis(x) + Vector((side * d, .022, z)) for d, z in ((0, .045), (-.050, .045), (-.105 - k * .012, .045 + high), (-.082 - k * .012, .045 + high))]
        parts.hull([p + thin * s for p in blade for s in (-1, 1)], PLAIN if k != 1 else CLOTH, fore)
    for k in range(2):                                      # and two behind the calf
        z = .46 - k * .085
        blade = [Vector((side * (.200 + d * .25), .030 + d, z + h)) for d, h in ((0, 0), (0, -.060), (.082 - k * .018, .070), (.075 - k * .018, .040))]
        thin = Vector((.004, 0, 0))
        parts.hull([p + thin * s for p in blade for s in (-1, 1)], PLAIN if k else CLOTH, leg)

# On one shoulder only: three plates like the vanes of the hat.
arm = {bone("LeftArm"): .64, bone("LeftShoulder"): .36}
for k in range(3):
    grid = []
    for r in range(4):
        t, row = r / 3, []
        for c in range(5):
            a = math.radians(-62 + 31 * c)
            radius = .096 + .020 * t + .010 * (2 - k)
            row.append(Vector((.165 + .055 * k + .088 * t + .012 * abs(c - 2) * -t, .040 + math.sin(a) * radius * 1.05, 1.468 + math.cos(a) * radius + .018 * (1 - t) - .012 * k)))
        grid.append(row)
    parts.sheet([row[::-1] for row in grid], .007, (VANE, VANE_OCHRE, VANE)[k], arm, UNDER)

# A strip of cloth on the side of the other leg.
grid = []
for r in range(8):
    t = r / 7
    width = .075 - .012 * t
    grid.append([Vector((-.178 - .030 * t - .008 * math.sin(t * 5) - .014 * (1 - (c - 1.5) ** 2 / 2.25), -.010 + (c - 1.5) / 1.5 * width, 1.035 - .40 * t + (.05 * (c / 3) if r == 7 else 0))) for c in range(4)])
parts.sheet(grid, .006, CLOTH, lambda p: {bone("Hips"): 1 - min(1, (1.035 - p.z) / .22) * .85, bone("RightUpLeg"): min(1, (1.035 - p.z) / .22) * .85}, CLOTH)

# ---------------------------------------------------------------- on the shared body

body = next(o for o in bpy.data.objects if o.type == "MESH")
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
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


# ---------------------------------------------------------------- textures

def noise(size, cells, seed):
    """Soft spots, 0 to 1."""
    r = np.random.default_rng(seed)
    small = Image.fromarray((r.random((cells, cells)) * 255).astype(np.uint8))
    return np.asarray(small.resize((size, size), Image.BICUBIC), np.float32) / 255


def worn(color, size, seed, scratches=26):
    """Flat paint with chips, scratches and dirt, all with hard borders."""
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
    return np.where((chips > .89)[..., None], np.array(SLATE) * 1.25, pixels)


C = SIZE // CELLS
atlas, light = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
down, across = np.mgrid[0:C, 0:C] / (C - 1.)


def vane(color, band, seed):
    """Down is from the middle of the hat to the border."""
    p = worn(color, C, seed)
    stripe = (down > .80) & (down < .885)
    p[stripe] = np.array(band) * np.where(p[stripe].mean(-1, keepdims=True) < np.mean(color) * .8, .75, 1)
    p[(np.abs(down - .80) < .007) | (np.abs(down - .885) < .007)] *= .4
    p[(np.abs(across - .16) < .008) & (down < .80)] *= .55                    # folded border
    p[(np.abs(down - .34) < .007) & (across > .16)] *= .6                     # joint, with two rivets
    for x in (.3, .82):
        p[np.hypot(across - x, down - .28) < .024] = np.array(CHARCOAL)
    mark = (across > .60) & (across < .86) & (np.mod(down * 34, 1) < .55) & (down > .66) & (down < .745)
    p[mark] *= .42
    p[(across > .965) | (down > .975) | (across < .02)] *= .62                # used edge
    return p


def mask():
    p = worn(tuple(min(1, c * 1.05) for c in WHITE), C, 40, 12)
    p[(np.abs(across - .5) < .006) & (down > .62)] *= .5
    for s in (-1, 1):
        p[(np.abs((across - .5) * s - .24 + (down - .3) * .22) < .006) & (down < .5)] *= .5
    # One stroke of paint over an eye, down to the chin.
    p[(np.abs(across - .69 + (down - .5) * .07) < .030) & (down < .97)] = np.array(OCHRE)
    return p


def cloth():
    p = np.empty((C, C, 3), np.float32)
    p[:] = OCHRE
    folds = noise(C, 7, 60)[:, :1] * 0 + np.sin(across * 15 + np.sin(down * 5) * 1.3)
    p[folds > .62] = np.array(OCHRE_DARK)
    p[(down > .84) & (down < .875)] = np.array(WHITE)
    p[(down > .895) & (down < .908)] = np.array(WHITE)
    p[(across < .03) | (across > .97) | (down > .985)] *= .6
    return p


cells = {VANE: vane(WHITE, OCHRE, 11), VANE_OCHRE: vane(OCHRE, WHITE, 23), PLAIN: worn(WHITE, C, 31), DARK: worn(CHARCOAL, C, 37), CLOTH: cloth(),
         LIGHT: np.full((C, C, 3), GLOW, np.float32), UNDER: worn(SLATE, C, 53), MASK: mask()}
for cell, picture in cells.items():
    y, x = cell // CELLS * C, cell % CELLS * C
    atlas[y:y + C, x:x + C] = picture
light[LIGHT // CELLS * C:(LIGHT // CELLS + 1) * C, LIGHT % CELLS * C:(LIGHT % CELLS + 1) * C] = np.array(GLOW) * .62


def places(size):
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


def paint_body():
    raw = BASE.read_bytes()
    length = struct.unpack("<I", raw[12:16])[0]
    info = json.loads(raw[20:20 + length])
    view = info["bufferViews"][info["images"][0]["bufferView"]]
    start = 28 + length + view.get("byteOffset", 0)
    base = np.asarray(Image.open(io.BytesIO(raw[start:start + view["byteLength"]])).convert("RGB").resize((SIZE, SIZE)), np.float32) / 255
    place = places(SIZE)
    covered = np.isfinite(place[..., 0])
    x, y, z = np.nan_to_num(place, nan=9.).transpose(2, 0, 1)
    side = np.abs(x)
    tone = base @ np.array([.3, .59, .11], np.float32)
    plate = step(.36, .47, tone)[..., None]
    shade = np.clip(tone / .63, 0, 1.25)[..., None]

    color = np.empty_like(base)
    color[:] = CHARCOAL
    grey = (.445, .45, .455)
    for where, paint in (
            ((side < .26) & (z > 1.40) & (z < 1.56), WHITE),                       # chest
            ((side < .26) & (z > 1.10) & (z <= 1.40), grey),                       # belly
            ((side < .09) & (z <= 1.10) & (z > .90), OCHRE),
            ((side >= .09) & (z <= 1.08) & (z > .70), grey),                       # thighs
            ((z <= .70) & (z > .50), WHITE),                                        # knees
            ((z <= .50) & (z > .40), WHITE),
            ((z <= .40) & (z > .19), grey),
            (z <= .19, OCHRE_DARK),
            ((side > .15) & (side < .43) & (z > 1.40), WHITE),                     # shoulders
            ((side >= .43), grey)):
        color[where] = paint
    cloth_tone = tone[..., None] * np.array((.90, .90, .92), np.float32)
    result = cloth_tone * (1 - plate) + color * shade * plate

    # Few thin lines of light, curved like the current: around the chest and along the legs.
    line = np.zeros_like(x)
    def draw(distance, where, width=.0042):
        np.maximum(line, np.clip(1.6 - np.abs(distance) / width, 0, 1) * where, out=line)
    front = y < .02
    draw(np.hypot(side - .015, z - 1.475) - .128, front & (side < .15) & (z < 1.44))
    draw(np.hypot(side - .300, z - .860) - .145, front & (z < .96) & (z > .76) & (side < .25))
    draw(np.hypot(side - .060, z - .330) - .150, front & (z < .42) & (z > .24))
    core = np.clip(line, 0, 1)[..., None]
    mix = step(0, .35, core)
    result = result * (1 - mix) + np.array(GLOW) * mix
    result[~covered] = base[~covered]
    return result, np.array(GLOW) * mix * .5


def save(pixels, name):
    TEXTURES.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(pixels, 0, 1) * 255 + .5).astype(np.uint8)).save(TEXTURES / name)
    return str(TEXTURES / name)


painted, shining = paint_body()
save(light, "CHR_Aria_Parts_Emission.png")
save(shining, "CHR_Aria_Body_Emission.png")
materials = []
for name, pixels in (("Body", painted), ("Parts", atlas)):
    material = bpy.data.materials.new(f"MAT_Aria_{name}")
    material.use_nodes = True
    texture = material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = bpy.data.images.load(save(pixels, f"CHR_Aria_{name}_BaseColor.png"))
    material.node_tree.links.new(texture.outputs[0], material.node_tree.nodes["Principled BSDF"].inputs[0])
    materials.append(material)

# One mesh with two materials, like the others.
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
body.name = body.data.name = "CHR_Aria"
for old in [m for m in bpy.data.materials if m.users == 0]:
    bpy.data.materials.remove(old)
for image in [i for i in bpy.data.images if i.users == 0]:
    bpy.data.images.remove(image)
body.data.calc_loop_triangles()
print("CHR_Aria", len(body.data.loop_triangles), "triangles,", len(parts.faces), "faces in the parts")
bpy.ops.wm.save_as_mainfile(filepath=str(OUT), compress=True)
