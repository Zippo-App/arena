"""What every arena is made of: flat colored solids, worn concrete, plants, small cover and collisions.

Used by the scripts that build the arenas, not on its own. Positions are in Unity coordinates (x, y up, z),
angles are around y in degrees.
"""
import json
import math
import os
import random

import bpy
import bmesh  # after bpy, which provides it
from mathutils import Matrix, Vector, noise

CONCRETE, CONCRETE2, CONCRETE3 = (.62, .64, .61), (.51, .53, .52), (.38, .40, .42)
ASPHALT, ASPHALT2 = (.31, .33, .37), (.36, .38, .41)
PANEL, STEEL, DARK = (.73, .75, .72), (.37, .41, .45), (.17, .18, .22)
RUST, PAINT, TEAL = (.52, .35, .27), (.80, .70, .42), (.33, .48, .50)
LEAF = ((.22, .33, .25), (.30, .42, .29), (.40, .51, .33), (.53, .60, .40))
SOIL, BARK, BARK2 = (.30, .27, .23), (.38, .32, .28), (.48, .41, .34)
MINT, SKY = (.62, 1.0, .88), (.74, .79, .76)

solids = []           # collisions, for the scene


def unity(p):
    return (-p[0], -p[2], p[1])


def mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


def shade(q, color, amount=.05):
    k = 1 + q.uniform(-amount, amount)
    return tuple(min(1, x * k) for x in color)


def turn(yaw=0, pitch=0, roll=0):
    """Same order as Unity: roll, then pitch, then yaw."""
    r = math.radians
    return Matrix.Rotation(r(yaw), 3, 'Y') @ Matrix.Rotation(r(pitch), 3, 'X') @ Matrix.Rotation(r(roll), 3, 'Z')


class Place:
    """A position with a direction. Everything inside is written in its own coordinates."""

    def __init__(self, x=0, y=0, z=0, yaw=0, pitch=0, roll=0, parent=None):
        self.rot, self.pos = turn(yaw, pitch, roll), Vector((x, y, z))
        if parent:
            self.pos, self.rot = parent @ self.pos, parent.rot @ self.rot

    def __matmul__(self, p):
        return self.rot @ Vector(p) + self.pos


WORLD = Place()


def polar(r, a, y=0.0):
    return Vector((r * math.sin(a), y, r * math.cos(a)))


class Shape:
    """Faces with one flat color each. Glow 1 is light, 0 is lit by the sun. Move: see dettagli.py."""

    def __init__(self, name):
        self.name, self.points, self.faces, self.colors, self.moves = name, [], [], [], []

    def add(self, points, faces, colors, glow=0, move=0):
        first = len(self.points)
        self.points += [unity(p) for p in points]
        self.moves += move if isinstance(move, list) else [move] * len(points)
        for i, face in enumerate(faces):
            self.faces.append([first + k for k in face])
            self.colors.append((*(colors[i] if isinstance(colors, list) else colors), glow))

    def hull(self, points, color, glow=0, axes=None, edge=.16, q=None, move=0):
        """Convex solid. The faces that are not on the axes are worn edges, a little lighter."""
        b = bmesh.new()
        for p in points:
            b.verts.new(p)
        bmesh.ops.convex_hull(b, input=b.verts[:])
        bmesh.ops.delete(b, geom=[v for v in b.verts if not v.link_faces], context='VERTS')
        bmesh.ops.dissolve_limit(b, angle_limit=.09, verts=b.verts[:], edges=b.edges[:])
        bmesh.ops.recalc_face_normals(b, faces=b.faces[:])
        b.verts.index_update()
        colors = []
        for f in b.faces:
            worn = axes and max(abs(f.normal.dot(a)) for a in axes) < .97
            c = mix(color, (1, 1, 1), edge) if worn else color
            colors.append(shade(q, c) if q else c)
        # The conversion to Blender mirrors the space, so the faces look inside: occlusione.py turns them.
        self.add([v.co for v in b.verts], [[v.index for v in f.verts] for f in b.faces], colors, glow, move)
        b.free()

    def box(self, place, center, size, color, yaw=0, pitch=0, roll=0, bevel=.05, chip=0, glow=0, q=None, move=0):
        at = Place(*center, yaw, pitch, roll, place)
        points = []
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    corner = Vector([s * h / 2 * (1 - (q.uniform(0, chip) if chip else 0)) for s, h in zip((sx, sy, sz), size)])
                    if bevel <= 0:
                        points.append(at @ corner)
                        continue
                    for keep in range(3):
                        p = corner.copy()
                        for axis, s in enumerate((sx, sy, sz)):
                            if axis != keep:
                                p[axis] -= s * min(bevel, size[axis] * .4)
                        points.append(at @ p)
        self.hull(points, color, glow, [at.rot.col[i] for i in range(3)], q=q, move=move)

    def decal(self, place, points, color, glow=0, move=0):
        """A flat drawing on a surface that is already there."""
        self.add([place @ p for p in points], [list(range(len(points)))], color, glow, move)

    def tube(self, points, radii, color, sides=6, q=None, move=0):
        rings, faces = [], []
        for i, p in enumerate(points):
            along = (Vector(points[min(i + 1, len(points) - 1)]) - Vector(points[max(i - 1, 0)])).normalized()
            side = along.cross(Vector((.31, .17, .93))).normalized()
            up = side.cross(along)
            for k in range(sides):
                a = 2 * math.pi * k / sides
                j = q.uniform(.86, 1.12) if q else 1
                rings.append(Vector(p) + (side * math.cos(a) + up * math.sin(a)) * radii[i] * j)
        for i in range(len(points) - 1):
            for k in range(sides):
                faces.append([i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k])
        faces += [list(range(sides))[::-1], [(len(points) - 1) * sides + k for k in range(sides)]]
        if isinstance(move, list):
            move = [m for m in move for _ in range(sides)]
        self.add(rings, faces, [shade(q, color, .09) if q else color for _ in faces], move=move)

    def build(self, fix=True):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.points, [], self.faces)
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(self.name, mesh))
        colors = mesh.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        for polygon, color in zip(mesh.polygons, self.colors):
            for loop in polygon.loop_indices:
                colors.data[loop].color_srgb = color
        mesh.attributes.new('Moto', 'FLOAT', 'POINT').data.foreach_set('value', self.moves)
        print(self.name, sum(len(p.vertices) - 2 for p in mesh.polygons), 'triangles')


floor, built, walls, green, far = [Shape(n) for n in ('Pavimento', 'Strutture', 'Mura', 'Verde', 'Orizzonte')]


# ---------------------------------------------------------------- collisions

def solid(name, place, center, size, yaw=0, pitch=0, roll=0, kind='box'):
    at = Place(*center, yaw, pitch, roll, place)
    solids.append({'name': name, 'kind': kind, 'position': list(at.pos), 'size': list(size),
                   'rotation': [list(row) for row in at.rot]})


# ---------------------------------------------------------------- wear

def stains(q, shape, place, width, height, count, color=CONCRETE2):
    """Water marks that run down from the top edge, and a few cracks. The place is the middle of the top edge."""
    for _ in range(count):
        x, w, h = q.uniform(-.46, .42) * width, q.uniform(.03, .10), q.uniform(.2, .8) * height
        shape.decal(place, [(x, -.02, -.005), (x + w, -.02, -.005), (x + w * .7, -h * .7, -.005), (x + w * .45, -h, -.005), (x + w * .1, -h * .6, -.005)], mix(color, DARK, q.uniform(.12, .30)))
    for _ in range(max(1, count // 3)):
        p, d = Vector((q.uniform(-.42, .42) * width, -q.uniform(.1, .7) * height, -.007)), q.uniform(-2.4, -.7)
        for _ in range(4):
            n = p + Vector((math.cos(d), math.sin(d), 0)) * q.uniform(.08, .22)
            if abs(n.x) > width * .48 or not -height * .96 < n.y < -.04:
                break
            w = Vector((-math.sin(d), math.cos(d), 0)) * .011
            shape.decal(place, [p - w, p + w, n + w * .6, n - w * .6], DARK)
            p, d = n, d + q.uniform(-.9, .9)


def rust(q, shape, place, x, y, size, out=-.004):
    """A patch with a run under it."""
    points = [(x + math.cos(-k * .698) * size * q.uniform(.55, 1.2), y + math.sin(-k * .698) * size * q.uniform(.3, .65), out) for k in range(9)]
    shape.decal(place, points, RUST)
    shape.decal(place, [(x - size * .3, y, out - .001), (x - size * .05, y, out - .001), (x - size * .15, y - size * q.uniform(1, 1.8), out - .001)], mix(RUST, DARK, .3))


# ---------------------------------------------------------------- plants

def leaf(q, base, out, size, down=0.0, tone=None):
    """A folded leaf that lies on a surface: `out` is the direction of the surface."""
    out = Vector(out).normalized()
    side = out.cross(Vector((0, 1, 0)))
    side = side.normalized() if side.length > .05 else Vector((1, 0, 0))
    along = side.cross(out).normalized() * -1
    a = q.uniform(-.9, .9)
    d = along * math.cos(a) + side * math.sin(a)
    s = d.cross(out)
    base = Vector(base) + out * .015
    tip = base + d * size + out * size * (.15 + down)
    mid = base + d * size * .45 + out * size * .30
    color = tone or q.choice(LEAF[:3])
    green.add([base, mid + s * size * .36 - out * size * .16, tip, mid - s * size * .36 - out * size * .16, mid],
              [[0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4]], [color, mix(color, (1, 1, .8), .10), mix(color, (0, 0, 0), .10), mix(color, (0, 0, 0), .16)])


def ivy(q, place, width, height, count, out=(0, 0, -1), size=(.16, .34)):
    """Climbs down from the top edge of a vertical surface. The place is the middle of the top edge."""
    curtains = [(q.uniform(-.5, .5) * width, q.uniform(.12, .32) * width, q.uniform(.45, 1) * height) for _ in range(max(2, int(width / 1.1)))]
    normal = place.rot @ Vector(out)
    for _ in range(count):
        x0, w, h = q.choice(curtains)
        t = q.random() ** 1.4
        x = max(-width / 2, min(width / 2, x0 + q.uniform(-1, 1) * w * (1 - .75 * t)))
        leaf(q, place @ (x, .06 - t * h, 0), normal, q.uniform(*size) * (1.1 - .4 * t), tone=LEAF[0] if t > .7 else None)


def hanging(q, place, length):
    """A vine in the air."""
    p, points = Vector((0, 0, 0)), []
    for i in range(6):
        points.append(place @ p)
        p = p + Vector((q.uniform(-.07, .07), -length / 5, q.uniform(-.07, .07)))
    green.tube(points, [.022] * 6, LEAF[0], 3)
    for _ in range(int(length * 7)):
        i = q.randrange(5)
        a = q.uniform(0, 6.28)
        leaf(q, points[i].lerp(points[i + 1], q.random()), (math.cos(a), .1, math.sin(a)), q.uniform(.14, .26))


def grass(q, p, height=.45, blades=6, spread=.22):
    for _ in range(blades):
        a, r = q.uniform(0, 6.28), spread * math.sqrt(q.random())
        base = Vector(p) + Vector((math.cos(a) * r, -.02, math.sin(a) * r))
        h, w = height * q.uniform(.55, 1), .035 + height * .04
        lean = Vector((math.cos(a), 0, math.sin(a))) * h * q.uniform(.15, .5)
        b = q.uniform(0, 6.28)
        ring = [base + Vector((math.cos(b + k * 2.094) * w, 0, math.sin(b + k * 2.094) * w)) for k in range(3)]
        c = q.choice(LEAF[1:])
        green.add(ring + [base + lean + Vector((0, h, 0))], [[0, 3, 1], [1, 3, 2], [2, 3, 0]], [c, mix(c, (0, 0, 0), .12), c])


def fern(q, p, size=.9, leaves=8):
    for i in range(leaves):
        a = i * 2 * math.pi / leaves + q.uniform(-.25, .25)
        d, s = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        L, h = size * q.uniform(.75, 1.1), size * q.uniform(.45, .7)
        c = q.choice(LEAF[:3])
        spine = [Vector(p), Vector(p) + d * L * .45 + Vector((0, h, 0)), Vector(p) + d * L + Vector((0, h * .55, 0))]
        w = size * .15
        green.add([spine[0], spine[1] + s * w - Vector((0, w * .5, 0)), spine[2], spine[1] - s * w - Vector((0, w * .5, 0)), spine[1]],
                  [[0, 1, 4], [1, 2, 4], [2, 3, 4], [3, 0, 4]], [mix(c, (0, 0, 0), .1), c, mix(c, (1, 1, .8), .12), mix(c, (0, 0, 0), .15)])


def crown(q, center, radius, flat=.8, leaves=16, shape=None, haze=0.0):
    """One mass of leaves, with some leaves that break the outline."""
    shape = shape or green
    points = []
    for _ in range(20):
        v = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, 1))).normalized()
        v.y = max(v.y, -.55) * flat
        points.append(Vector(center) + v * radius * q.uniform(.86, 1.08))
    b = bmesh.new()
    for p in points:
        b.verts.new(p)
    bmesh.ops.convex_hull(b, input=b.verts[:])
    bmesh.ops.delete(b, geom=[v for v in b.verts if not v.link_faces], context='VERTS')
    bmesh.ops.recalc_face_normals(b, faces=b.faces[:])
    b.verts.index_update()
    colors = [mix(shade(q, LEAF[2] if f.normal.y > .55 else LEAF[1] if f.normal.y > -.05 else LEAF[0], .07), SKY, haze) for f in b.faces]
    shape.add([v.co for v in b.verts], [[v.index for v in f.verts] for f in b.faces], colors)
    b.free()
    for _ in range(leaves):
        v = Vector((q.gauss(0, 1), q.gauss(0, 1) * .8 + .1, q.gauss(0, 1))).normalized()
        surface = Vector(center) + Vector((v.x, v.y * flat, v.z)) * radius * .93
        leaf(q, surface, v, radius * q.uniform(.24, .4), .5, q.choice(LEAF[1:]))


def canopy(q, center, radius, flat=.7, leaves=70, detail=3):
    """A mass of leaves to be seen from below and from near: broken in many facets, light above and dark inside."""
    b = bmesh.new()
    bmesh.ops.create_icosphere(b, subdivisions=detail, radius=1)
    seed = Vector((q.uniform(0, 99), q.uniform(0, 99), 0))
    for v in b.verts:
        n = v.co.normalized()
        lumps = noise.noise(n * 1.7 + seed) * .30 + noise.noise(n * 4.3 + seed) * .22 + q.uniform(-.05, .05)
        v.co = Vector((n.x, max(n.y, -.6) * flat, n.z)) * radius * (.90 + lumps)
    b.normal_update()
    b.verts.index_update()
    colors = []
    for f in b.faces:
        t = f.normal.y * .5 + .5 + noise.noise(f.calc_center_median() * .9 + seed) * .35 + q.uniform(-.1, .1)
        colors.append(shade(q, LEAF[0] if t < .34 else LEAF[1] if t < .66 else LEAF[2] if t < .98 else LEAF[3], .06))
    green.add([v.co + Vector(center) for v in b.verts], [[v.index for v in f.verts] for f in b.faces], colors)
    b.free()
    for _ in range(leaves):
        v = Vector((q.gauss(0, 1), q.gauss(0, 1) * .9 - .1, q.gauss(0, 1))).normalized()
        surface = Vector(center) + Vector((v.x, max(v.y, -.6) * flat, v.z)) * radius * .95
        leaf(q, surface, v, radius * q.uniform(.13, .24), .6, q.choice(LEAF[:2] if v.y < -.2 else LEAF[1:]))


def tree(q, place, height, spread, trunk=.2, crowns=4):
    base = place @ (0, 0, 0)
    top = place @ (q.uniform(-.4, .4), height, q.uniform(-.4, .4))
    middle = base.lerp(top, .5) + Vector((q.uniform(-.3, .3), 0, q.uniform(-.3, .3)))
    green.tube([base, middle, top], [trunk, trunk * .72, trunk * .4], BARK, 6, q)
    canopy(q, top + Vector((0, spread * .2, 0)), spread * .72, .8, 34, 2)
    for i in range(crowns):
        a = i * 6.283 / crowns + q.uniform(-.4, .4)
        p = top + Vector((math.cos(a) * spread * .7, q.uniform(-.45, .1) * spread, math.sin(a) * spread * .7))
        green.tube([middle.lerp(top, .4), p], [trunk * .4, trunk * .2], BARK, 5, q)
        canopy(q, p, spread * q.uniform(.42, .58), .8, 22, 2)


def rubble(q, place, count, spread, size=(.15, .5), color=CONCRETE2):
    for _ in range(count):
        s = q.uniform(*size)
        x, z = q.uniform(-1, 1) * spread[0], q.uniform(-1, 1) * spread[1]
        built.box(place, (x, s * .28, z), (s * q.uniform(.8, 1.5), s * .75, s), shade(q, color, .12),
                  q.uniform(0, 180), q.uniform(-18, 18), q.uniform(-18, 18), s * .14, .18, q=q)


# ---------------------------------------------------------------- small cover

def make_barrier(home, seed):
    q = random.Random(seed)
    solid('Barriera', home, (0, .5, 0), (2.6, 1.0, .6))
    for profile in (((0, .34), (.20, .34), (.46, .17)), ((.44, .172), (1.0, .13))):
        built.hull([home @ (x, y, z * side) for x in (-1.3, 1.3) for y, z in profile for side in (-1, 1)], CONCRETE, q=q)
    for s in (-1, 1):
        face = Place(0, .72, s * .165, 0 if s < 0 else 180, parent=home)
        for k in range(5):
            x = -1.0 + k * .45
            built.decal(face, [(x, -.17, -.012), (x + .14, .17, .008), (x + .32, .17, .008), (x + .18, -.17, -.012)], mix(PAINT, CONCRETE, .15))
    ivy(q, Place(.6, 1.0, -.2, 0, parent=home), 1.2, .8, 14, size=(.12, .22))
    for _ in range(5):
        grass(q, home @ (q.uniform(-1.3, 1.3), 0, q.choice((-.42, .42))), q.uniform(.25, .5), 6, .16)


def make_planter(home, seed):
    q = random.Random(seed)
    solid('Vaso', home, (0, .45, 0), (2.5, .9, 2.5))
    solid('Vaso_Albero', home, (0, 2.4, 0), (.6, 3.2, .6), kind='cylinder')
    for k in range(4):
        side = Place(0, 0, 0, 90 * k, parent=home)
        built.box(side, (0, .45, -1.13), (2.5, .9, .26), q.choice((CONCRETE, PANEL)), bevel=.08, chip=.03, q=q)
        built.decal(side, [(-.9, .28, -1.266), (-.9, .34, -1.266), (.9, .34, -1.266), (.9, .28, -1.266)], MINT if k % 2 else DARK, k % 2)
        ivy(q, Place(q.uniform(-.4, .4), .9, -1.27, 0, parent=side), 1.6, .8, 16)
    built.box(home, (0, .4, 0), (2.1, .7, 2.1), SOIL, bevel=.02)
    tree(q, Place(0, .7, 0, parent=home), 3.6, 1.9, .26, 5)
    for _ in range(9):
        fern(q, home @ (q.uniform(-.85, .85), .75, q.uniform(-.85, .85)), q.uniform(.4, .7), 6)


# ---------------------------------------------------------------- output

def save(path):
    """Writes the .blend with one object for each shape, and next to it the collisions."""
    for shape in (floor, built, walls, green, far):
        shape.build()
    bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
    with open(os.path.splitext(path)[0] + '.json', 'w', newline='\n') as file:
        json.dump(solids, file, indent=1)
