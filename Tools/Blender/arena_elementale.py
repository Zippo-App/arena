"""Art and collisions of the arena: a round square in a ruined sci-fi city, taken back by nature.

The two halves of the arena are equal, turned by 180 degrees, so no side has an advantage. Only the
dressing changes. Positions are in Unity coordinates (x, y up, z), angles are around y in degrees.

  blender -b --factory-startup -P Tools/Blender/arena_elementale.py -- ArtSource/Blender/ENV_Elementale_v002.blend
  blender -b ArtSource/Blender/ENV_Elementale_v002.blend -P Tools/Blender/arena_pipeline.py -- export

Next to the .blend it writes a .json with the collisions, to copy in the scene ARN_Elementale.
"""
import json
import math
import os
import random
import sys

import bpy
import bmesh  # after bpy, which provides it
from mathutils import Matrix, Vector, noise

OUT = os.path.abspath(sys.argv[-1])
RADIUS = 24.0
DECK = 3.4            # height of the raised road
RAMP = (5.0, 12.5)    # where the fallen piece of road starts and ends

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


class Shape:
    """Faces with one flat color each. Glow 1 is light, 0 is lit by the sun."""

    def __init__(self, name):
        self.name, self.points, self.faces, self.colors = name, [], [], []

    def add(self, points, faces, colors, glow=0):
        first = len(self.points)
        self.points += [unity(p) for p in points]
        for i, face in enumerate(faces):
            self.faces.append([first + k for k in face])
            self.colors.append((*(colors[i] if isinstance(colors, list) else colors), glow))

    def hull(self, points, color, glow=0, axes=None, edge=.16, q=None):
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
        # The conversion to Blender turns the space without mirroring it, so the faces keep their side.
        self.add([v.co for v in b.verts], [[v.index for v in f.verts] for f in b.faces], colors, glow)
        b.free()

    def box(self, place, center, size, color, yaw=0, pitch=0, roll=0, bevel=.05, chip=0, glow=0, q=None):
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
        self.hull(points, color, glow, [at.rot.col[i] for i in range(3)], q=q)

    def decal(self, place, points, color, glow=0):
        """A flat drawing on a surface that is already there."""
        self.add([place @ p for p in points], [list(range(len(points)))], color, glow)

    def tube(self, points, radii, color, sides=6, q=None):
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
        self.add(rings, faces, [shade(q, color, .09) if q else color for _ in faces])

    def build(self, fix=True):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.points, [], self.faces)
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(self.name, mesh))
        colors = mesh.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        for polygon, color in zip(mesh.polygons, self.colors):
            for loop in polygon.loop_indices:
                colors.data[loop].color_srgb = color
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


def tree(q, place, height, spread, trunk=.2, crowns=4):
    base = place @ (0, 0, 0)
    top = place @ (q.uniform(-.4, .4), height, q.uniform(-.4, .4))
    middle = base.lerp(top, .5) + Vector((q.uniform(-.3, .3), 0, q.uniform(-.3, .3)))
    green.tube([base, middle, top], [trunk, trunk * .72, trunk * .4], BARK, 6, q)
    crown(q, top + Vector((0, spread * .2, 0)), spread * .72)
    for i in range(crowns):
        a = i * 6.283 / crowns + q.uniform(-.4, .4)
        p = top + Vector((math.cos(a) * spread * .7, q.uniform(-.45, .1) * spread, math.sin(a) * spread * .7))
        green.tube([middle.lerp(top, .4), p], [trunk * .4, trunk * .2], BARK, 5, q)
        crown(q, p, spread * q.uniform(.42, .58))


def rubble(q, place, count, spread, size=(.15, .5), color=CONCRETE2):
    for _ in range(count):
        s = q.uniform(*size)
        x, z = q.uniform(-1, 1) * spread[0], q.uniform(-1, 1) * spread[1]
        built.box(place, (x, s * .28, z), (s * q.uniform(.8, 1.5), s * .75, s), shade(q, color, .12),
                  q.uniform(0, 180), q.uniform(-18, 18), q.uniform(-18, 18), s * .14, .18, q=q)


# ---------------------------------------------------------------- ground

def polar(r, a, y=0.0):
    return Vector((r * math.sin(a), y, r * math.cos(a)))


def wild(x, z):
    """How much nature there is, the same on both halves: from about -1 to 1."""
    if (z, x) < (0, 0):
        x, z = -x, -z
    return noise.noise(Vector((x * .16 + 3.1, z * .16 + 7.7, .5))) * 1.7 + noise.noise(Vector((x * .5, z * .5, 4))) * .4


def make_floor():
    q = random.Random(7)
    rings = [2.9, 4.4] + [4.4 + 1.9 * i for i in range(1, 5)] + [12.6 + 1.66 * i for i in range(0, 8)]
    for r0, r1 in zip(rings, rings[1:]):
        road = r1 < 12.3
        n = max(12, round(2 * math.pi * r1 / (3.1 if road else 2.1)))
        turned = q.random()
        for i in range(n):
            a0, a1 = (i + turned) * 2 * math.pi / n, (i + 1 + turned) * 2 * math.pi / n
            am, rm = (a0 + a1) / 2, (r0 + r1) / 2
            centre = polar(rm, am)
            w = wild(centre.x, centre.z)
            if w > .62 and not road:
                continue                                    # only earth and grass here
            color = q.choice((ASPHALT, ASPHALT, ASPHALT2)) if road else q.choice((CONCRETE, CONCRETE2, CONCRETE2, mix(CONCRETE, CONCRETE2, .5)))
            color = shade(q, mix(color, LEAF[1], max(0, min(.45, w * .7))), .05)
            gap, edge = .02 if road else .035, .03 if road else .05
            low = 0 if q.random() > .12 or road else -.03
            steps = 3
            inner = [a0 + (a1 - a0) * k / steps for k in range(steps + 1)]
            def ring_points(g, y):
                out = [polar(r1 - g, a + (g / r1 if k == 0 else -g / r1 if k == steps else 0), y) for k, a in enumerate(inner)]
                return out + [polar(r0 + g, a + (g / r0 if k == 0 else -g / r0 if k == steps else 0), y) for k, a in reversed(list(enumerate(inner)))]
            top, bottom = ring_points(gap + edge, low), ring_points(gap, -.05)
            m = len(top)
            floor.add(top + bottom, [list(range(m))] + [[k, m + k, m + (k + 1) % m, (k + 1) % m] for k in range(m)],
                      [color] + [mix(color, (1, 1, 1), .14)] * m)
            if not road and q.random() < .30:              # joints and hatches of the sci-fi paving
                u0, u1 = a0 + (a1 - a0) * .2, a0 + (a1 - a0) * .8
                a, b = r0 + (r1 - r0) * .25, r0 + (r1 - r0) * .32
                floor.add([polar(a, u0, .004), polar(b, u0, .004), polar(b, u1, .004), polar(a, u1, .004)], [[0, 1, 2, 3]], mix(color, DARK, .55))
    # Earth below the plates.
    n = 72
    for r0, r1 in zip([0] + rings, rings + [RADIUS + 1.5]):
        for k in range(n):
            a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
            c = polar((r0 + r1) / 2, (a0 + a1) / 2)
            color = shade(q, LEAF[1] if wild(c.x, c.z) > .55 and r0 > 12 else SOIL, .08)
            floor.add([polar(r0, a0, -.04), polar(r1, a0, -.04), polar(r1, a1, -.04), polar(r0, a1, -.04)], [[0, 1, 2, 3]], color)
    # Road marks: faded, some are missing.
    def mark(r0, r1, a0, a1, color=PANEL, y=.006):
        c = polar((r0 + r1) / 2, (a0 + a1) / 2)
        color = mix(color, ASPHALT, max(.15, min(.6, .3 + wild(c.x, c.z) * .4)))
        floor.add([polar(r0, a0, y), polar(r1, a0, y), polar(r1, a1, y), polar(r0, a1, y)], [[0, 1, 2, 3]], color)
    for i in range(36):
        a = 2 * math.pi * i / 36
        if q.random() < .85:
            mark(8.12, 8.28, a, a + .095)
    for i in range(96):
        a = 2 * math.pi * i / 96
        if q.random() < .9:
            mark(11.55, 11.70, a, a + .06, PAINT)
    for side in (0, math.pi):
        for i in range(9):                                 # crossings
            mark(4.9 + i * .72, 5.28 + i * .72, side + .0 - 1.0 / (5 + i * .72), side + 1.0 / (5 + i * .72))
    # Kerb between road and paving.
    for i in range(64):
        a0, a1 = 2 * math.pi * i / 64 + .004, 2 * math.pi * (i + 1) / 64 - .004
        y = .07
        c = shade(q, CONCRETE if i % 4 else PAINT, .06)
        floor.add([polar(12.02, a0, -.03), polar(12.02, a1, -.03), polar(12.06, a1, y), polar(12.06, a0, y), polar(12.54, a1, y), polar(12.54, a0, y), polar(12.58, a1, -.03), polar(12.58, a0, -.03)],
                  [[0, 3, 2, 1], [3, 5, 4, 2], [5, 7, 6, 4]], [mix(c, (0, 0, 0), .15), c, mix(c, (0, 0, 0), .1)])
    # Cracks and still water.
    for _ in range(26):
        a, r = q.uniform(0, 6.283), q.uniform(5, 22)
        p, d = polar(r, a, .008), q.uniform(0, 6.283)
        for _ in range(q.randint(3, 6)):
            step = Vector((math.cos(d), 0, math.sin(d))) * q.uniform(.4, .9)
            s = Vector((-step.z, 0, step.x)).normalized() * q.uniform(.02, .045)
            floor.add([p - s, p + s, p + step + s * .5, p + step - s * .5], [[0, 1, 2, 3]], DARK)
            p, d = p + step, d + q.uniform(-.8, .8)
    for x, z, s in ((-3.5, 6.9, 1.5), (9.9, 5.4, 1.2), (-17.2, 6.6, 1.5), (4.2, 18.3, 1.3)):
        for m in (1, -1):
            c = Vector((x * m, 0, z * m))
            for k, (scale, y, color) in enumerate(((1.12, .009, mix(ASPHALT, SOIL, .4)), (1, .012, mix(SKY, TEAL, .42)), (.5, .015, mix(SKY, (1, 1, 1), .25)))):
                pts = [c + Vector((math.cos(i * .5236) * s * scale * (1 + .22 * math.sin(i * 2.4 + x)), y, math.sin(i * .5236) * s * .62 * scale * (1 + .2 * math.cos(i * 1.7)))) for i in range(12)]
                if k == 2:
                    pts = [p + Vector((s * .22, 0, s * .1)) for p in pts]
                floor.add(pts[::-1], [list(range(12))], color)


def make_undergrowth():
    q = random.Random(19)
    for _ in range(2600):
        r, a = math.sqrt(q.uniform(12.7 ** 2, 23.6 ** 2)), q.uniform(0, 6.283)
        p = polar(r, a)
        w = wild(p.x, p.z)
        if w > .52 and q.random() < .5:
            grass(q, p, q.uniform(.28, .55), 5, .3)
        elif .15 < w <= .52 and q.random() < .10:
            grass(q, p, q.uniform(.2, .38), 4)
        if w > .7 and q.random() < .07:
            fern(q, p, q.uniform(.5, .8), 7)
    for _ in range(70):                                    # between the plates of the road
        r, a = q.choice((4.4, 6.3, 8.2, 10.1)), q.uniform(0, 6.283)
        grass(q, polar(r, a), q.uniform(.15, .3), 4, .16)
    for _ in range(90):                                    # at the foot of the walls
        p = polar(q.uniform(23.0, 23.8), q.uniform(0, 6.283))
        if q.random() < .5:
            fern(q, p, q.uniform(.7, 1.2))
        else:
            grass(q, p, q.uniform(.5, .9), 7, .35)


# ---------------------------------------------------------------- middle: a tree through a broken beacon

def make_centre():
    q = random.Random(3)
    solid('Rotonda_Base', WORLD, (0, .13, 0), (6, .26, 6), kind='cylinder')
    n = 24
    for i in range(n):
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        c = shade(q, CONCRETE if i % 6 else PAINT, .05)
        built.add([polar(3, a0, -.05), polar(3, a1, -.05), polar(3, a1, .2), polar(3, a0, .2), polar(2.93, a1, .26), polar(2.93, a0, .26), polar(2.45, a1, .26), polar(2.45, a0, .26), polar(2.45, a1, .2), polar(2.45, a0, .2)],
                  [[0, 3, 2, 1], [3, 5, 4, 2], [5, 7, 6, 4], [7, 9, 8, 6]], [c, mix(c, (1, 1, 1), .2), c, mix(c, (0, 0, 0), .3)])
        floor.add([Vector((0, .2, 0)), polar(2.46, a0, .2), polar(2.46, a1, .2)], [[0, 1, 2]], shade(q, LEAF[1] if q.random() < .6 else LEAF[0], .1))
    # Taller than anything around it and without ledges: nobody climbs on it.
    solid('Rotonda_Albero', WORLD, (0, 7, 0), (4.3, 14, 4.3), kind='cylinder')
    beacon = Place(.9, .2, -1.55, 25, 0, -5)
    built.box(beacon, (0, .5, 0), (1.35, 1.0, 1.35), STEEL, bevel=.12, q=q)
    built.box(beacon, (0, 2.3, 0), (.95, 2.6, .95), PANEL, bevel=.10, q=q)
    built.box(beacon, (0, 3.75, 0), (1.1, .3, 1.1), STEEL, bevel=.06, q=q)
    built.box(beacon, (.05, 5.0, 0), (.8, 2.2, .8), PANEL, yaw=8, bevel=.10, q=q)
    built.box(beacon, (.12, 6.2, .05), (.55, .5, .5), DARK, yaw=20, pitch=14, bevel=.05, chip=.3, q=q)
    for y, h in ((2.3, 1.9), (5.0, 1.5)):
        for k in range(4):
            side = Place(0, 0, 0, 90 * k + (8 if y > 4 else 0), parent=beacon)
            w = .476 if y < 4 else .402
            built.decal(side, [(-.05, y - h / 2, -w), (-.05, y + h / 2, -w), (.05, y + h / 2, -w), (.05, y - h / 2, -w)], MINT, 1)
            built.decal(side, [(-.36, y - .55, -w), (-.36, y - .50, -w), (-.14, y - .50, -w), (-.14, y - .55, -w)], DARK)
    # A trunk made of many stems that grew into each other.
    top = 14.5
    green.tube([(0, -.1, 0), (0, 2, 0), (.1, 5, 0), (0, 9, .1), (0, top, 0)], [1.75, 1.45, 1.25, 1.1, .8], mix(BARK, DARK, .35), 10, q)
    n = 9
    for i in range(n):
        a, pts, thick = i * 2 * math.pi / n + q.uniform(-.12, .12), [], []
        for k in range(13):
            t = k / 12
            r = 1.52 - .62 * t + .9 * (1 - t) ** 9 + .10 * math.sin(k * 1.7 + i * 2)
            turn_ = a + t * (1.5 if i % 2 else 1.0)
            pts.append(Vector((math.cos(turn_) * r, -.05 + top * t, math.sin(turn_) * r)))
            thick.append((.62 - .26 * t) * (1 + .12 * math.sin(k * 2.6 + i)))
        green.tube(pts, thick, BARK if i % 2 else BARK2, 7, q)
        # Big branches start above twelve meters and open like an umbrella.
        far_out = q.uniform(4.6, 7.2)
        d = Vector((math.cos(turn_ + .2), 0, math.sin(turn_ + .2)))
        end = pts[-1] + d * far_out + Vector((0, q.uniform(1.8, 3.6), 0))
        elbow = pts[-1] + d * far_out * .45 + Vector((0, 1.1, 0))
        green.tube([pts[-1], elbow, end], [.40, .30, .14], BARK, 6, q)
        crown(q, end + Vector((0, .9, 0)), q.uniform(2.5, 3.3), .62, 34)
        for side_ in (-1, 1):
            tip = elbow + (d + Vector((-d.z, 0, d.x)) * side_ * .9) * q.uniform(1.8, 2.6) + Vector((0, q.uniform(1.2, 2.2), 0))
            green.tube([elbow, tip], [.2, .09], BARK, 5, q)
            crown(q, tip + Vector((0, .6, 0)), q.uniform(1.5, 2.1), .65, 18)
        if i % 2 == 0:
            hanging(q, Place(*(elbow.lerp(end, .6) + Vector((0, -.2, 0)))), q.uniform(1.6, 2.6))
        # Roots break the ring and the road.
        b = a - .15
        root = [Vector((math.cos(b - .07 * k) * r, y, math.sin(b - .07 * k) * r)) for k, (r, y) in enumerate(((1.7, 1.0), (2.3, .52), (2.9, .34), (3.6, .10), (q.uniform(4.2, 5.0), -.08)))]
        green.tube(root, [.42, .32, .24, .16, .05], BARK if i % 3 else BARK2, 6, q)
    for x, z, r in ((0, 0, 3.6), (1.8, 1.4, 2.6), (-1.9, -1.0, 2.7)):
        crown(q, (x, 18.6 - .5 * abs(x), z), r, .6, 40)
    for k in range(8):                                     # ivy on the bark
        b = k * .785 + q.uniform(-.2, .2)
        face = Place(math.cos(b) * 2.0, q.uniform(3.5, 6.5), math.sin(b) * 2.0, 270 - math.degrees(b))
        ivy(q, face, 1.1, 3.2, 24, size=(.2, .38))
    for _ in range(30):
        p = polar(math.sqrt(q.uniform(2.1 ** 2, 2.42 ** 2)), q.uniform(0, 6.283), .2)
        fern(q, p, q.uniform(.35, .6), 6) if q.random() < .4 else grass(q, p, q.uniform(.25, .5))


# ---------------------------------------------------------------- raised road, fallen in the middle

def make_road(home, seed):
    q = random.Random(seed)
    run, half = RAMP[1] - RAMP[0], 2.5
    slope, length = math.degrees(math.atan2(DECK, run)), math.hypot(run, DECK)
    ramp = Place(*RAMP[:1], 0, 0, 0, 0, slope, home)       # x goes up along the ramp
    solid('Strada_Rampa', ramp, (length / 2, -.25, 0), (length, .5, 5))
    solid('Strada_Piano', home, ((RAMP[1] + RADIUS + .6) / 2, DECK - .25, 0), (RADIUS + .6 - RAMP[1], .5, 5))

    def slab(place, x0, x1, tilt=0):
        w = x1 - x0 - .05
        x = (x0 + x1) / 2
        built.box(place, (x, -.11, 0), (w, .22, 4.96), shade(q, ASPHALT2, .05), roll=tilt, bevel=.04, q=q)
        built.box(place, (x, -.36, 0), (w, .30, 4.5), CONCRETE2, roll=tilt, bevel=.05, q=q)
        for s in (-1, 1):
            built.box(place, (x, -.18, s * 2.44), (w, .42, .24), CONCRETE, roll=tilt, bevel=.05, chip=.04, q=q)
            built.decal(place, [(x - w * .42, .006, s * 2.1), (x + w * .42, .006, s * 2.1), (x + w * .42, .006, s * 2.0), (x - w * .42, .006, s * 2.0)][::s], mix(PANEL, ASPHALT2, .25))
        built.decal(place, [(x - w * .3, .006, .07), (x + w * .3, .006, .07), (x + w * .3, .006, -.07), (x - w * .3, .006, -.07)], mix(PAINT, ASPHALT2, .2))
    cuts = [0, 1.9, 4.1, 6.2, length]
    for x0, x1 in zip(cuts, cuts[1:]):
        slab(ramp, x0, x1)
    deck = Place(0, DECK, 0, parent=home)
    cuts = [RAMP[1], 15.2, 18.0, 21.0, 24.2, 27.5, 31, 34.5]
    for i, (x0, x1) in enumerate(zip(cuts, cuts[1:])):
        slab(deck, x0, x1, 0 if i < 5 else -2 * (i - 4))
    # Bent bars where the road broke.
    for i in range(9):
        z = -2.1 + i * .52
        p = ramp @ (.02, -.25, z)
        d = home.rot @ Vector((-q.uniform(.25, .7), q.uniform(-.05, .28), q.uniform(-.15, .15)))
        built.tube([p, p + d * .5, p + d + Vector((0, q.uniform(-.1, .15), 0))], [.022] * 3, RUST, 4)
    # Pillars.
    for x in (14.6, 20.2):
        solid('Strada_Pilastro', home, (x, 1.45, 0), (1.1, 2.9, 1.7))
        built.box(home, (x, .2, 0), (1.5, .5, 2.1), CONCRETE3, bevel=.08, q=q)
        built.box(home, (x, 1.45, 0), (1.04, 2.5, 1.64), CONCRETE, bevel=.16, chip=.03, q=q)
        built.box(home, (x, 2.68, 0), (1.3, .5, 4.2), CONCRETE2, bevel=.14, q=q)
        for s in (-1, 1):
            face = Place(x, 0, s * .826, 0 if s < 0 else 180, parent=home)
            built.decal(face, [(-.06, .8, 0), (-.06, 2.1, 0), (.06, 2.1, 0), (.06, .8, 0)], MINT if x < 16 else DARK, 1 if x < 16 else 0)
            for k in range(3):
                built.decal(face, [(-.5, .55 + k * .16, .0), (-.5, .62 + k * .16, 0), (-.18, .62 + k * .16, 0), (-.18, .55 + k * .16, 0)], PAINT)
            stains(q, built, Place(x, 2.6, s * .824, 0 if s < 0 else 180, parent=home), .9, 2.0, 6, CONCRETE)
            ivy(q, Place(x, 2.42, s * .84, 0 if s < 0 else 180, parent=home), 1.0, 2.1, 26)
        fern(q, home @ (x + .95, 0, 1.0), .8)
        grass(q, home @ (x - .9, 0, -.9), .5, 8, .3)
    # Parapets: cover on the high ground, with openings to jump down.
    for x0, x1, s in ((13.4, 16.8, 1), (18.8, 23.4, 1), (15.4, 19.6, -1)):
        x, w = (x0 + x1) / 2, x1 - x0
        solid('Strada_Parapetto', deck, (x, .5, s * 2.38), (w, 1.0, .26))
        n = round(w / 1.15)
        for k in range(n):
            built.box(deck, (x0 + (k + .5) * w / n, .46, s * 2.38), (w / n - .04, .96 - (.1 if q.random() < .3 else 0), .24), q.choice((CONCRETE, CONCRETE, PANEL)), bevel=.05, chip=.05, q=q)
        built.box(deck, (x, 1.0, s * 2.38), (w, .08, .30), STEEL, bevel=.02, q=q)
        for t in (-1, 1):
            stains(q, built, Place(x, .94, s * 2.38 + t * .122, 0 if t < 0 else 180, parent=deck), w, .85, int(w * 3), CONCRETE)
        ivy(q, Place(x, 1.0, s * 2.53, 180 if s > 0 else 0, parent=deck), w, 1.8, int(w * 17))
    for s in (-1, 1):
        for x in (13.2, 15.2, 17.5, 19.3, 21.8):
            hanging(q, Place(x + q.uniform(-.5, .5), -.4, s * 2.56, parent=deck), q.uniform(.7, 1.7))
    # Fallen blocks fill the space under the ramp.
    solid('Strada_Macerie', home, (8.1, .45, 0), (2.6, .9, 4.4))
    for x, z, s, h in ((7.4, -1.3, 1.5, .8), (7.5, .9, 1.7, .75), (8.8, -.5, 1.6, 1.15), (8.9, 1.4, 1.3, 1.1), (8.7, -1.9, .9, 1.2)):
        built.box(home, (x, h * .42, z), (s, h, s * 1.05), q.choice((CONCRETE2, CONCRETE3, CONCRETE)), q.uniform(0, 90), q.uniform(-9, 9), q.uniform(-9, 9), .09, .1, q=q)
    for s in (-1, 1):
        for k in range(5):
            fern(q, home @ (6.6 + k * .8, 0, s * q.uniform(2.35, 2.8)), q.uniform(.45, .8), 7)
        rubble(q, Place(8, 0, s * 2.75, parent=home), 6, (1.8, .3), (.14, .32))
    for _ in range(26):
        x = q.uniform(.4, length)
        grass(q, ramp @ (x, 0, q.choice((-2.25, 2.25, 0)) + q.uniform(-.15, .15)), q.uniform(.15, .32), 4, .14)
    for _ in range(26):
        grass(q, deck @ (q.uniform(13, 24), 0, q.choice((-2.1, 2.1, 1.9)) + q.uniform(-.2, .2)), q.uniform(.18, .4), 5, .2)
    # The road ends against a closed gate.
    gate = Place(23.75, 0, 0, 90, parent=deck)
    for k in range(5):
        built.box(gate, ((k - 2) * .98, 1.9, 0), (.95, 3.8, .3), q.choice((STEEL, STEEL, CONCRETE3)), bevel=.06, q=q)
        built.decal(gate, [((k - 2) * .98 - .3, .5, -.155), ((k - 2) * .98 - .1, .95, -.155), ((k - 2) * .98 + .3, .95, -.155), ((k - 2) * .98 + .1, .5, -.155)], PAINT)
        rust(q, built, gate, (k - 2) * .98 + q.uniform(-.2, .2), q.uniform(1.4, 3.2), q.uniform(.08, .2), -.156)
    built.box(gate, (0, 3.95, 0), (5.3, .4, .5), CONCRETE2, bevel=.08, q=q)
    built.box(gate, (0, 3.6, -.17), (3.6, .07, .06), MINT, bevel=0, glow=1)
    ivy(q, Place(.6, 3.9, -.27, parent=gate), 4.4, 3.2, 70)
    # A street light, bent.
    post = Place(17.8, 0, 2.2, 90, 0, 0, deck)
    built.tube([post @ (0, 0, 0), post @ (0, 2.6, 0), post @ (.15, 3.8, .3), post @ (.2, 4.2, 1.5)], [.09, .07, .06, .05], STEEL, 6)
    built.box(post, (.2, 4.17, 1.8), (.3, .10, .9), PANEL, bevel=.03, q=q)
    built.box(post, (.2, 4.10, 1.8), (.2, .05, .7), MINT, bevel=0, glow=1)


# ---------------------------------------------------------------- ruined house with a raised floor

def make_ruin(home, seed):
    q = random.Random(seed)
    w, d, h = 7.0, 5.6, 1.1
    solid('Rovina_Piano', home, (0, h / 2, 0), (w, h, d))
    for i in range(7):
        for z in (-1, 1):
            built.box(home, (-w / 2 + (i + .5) * w / 7, h / 2, z * (d / 2 - .25)), (w / 7 - .03, h, .5), q.choice((CONCRETE2, CONCRETE3, CONCRETE2)), bevel=.05, chip=.03, q=q)
    for i in range(4):
        for x in (-1, 1):
            built.box(home, (x * (w / 2 - .25), h / 2, -d / 2 + 1.0 + i * 1.2), (.5, h, 1.17), q.choice((CONCRETE2, CONCRETE3)), bevel=.05, chip=.03, q=q)
    for i in range(5):
        for k in range(4):
            built.box(home, (-w / 2 + (i + .5) * w / 5, h - .06, -d / 2 + (k + .5) * d / 4), (w / 5 - .03, .16, d / 4 - .03), q.choice((CONCRETE, PANEL, CONCRETE2)), bevel=.03, q=q)
    # Way up: a fallen wall.
    run = 2.7
    slope = math.degrees(math.atan2(h, run))
    way = Place(-1.7, 0, -d / 2 - run, 0, -slope, 0, home)
    L = math.hypot(run, h)
    solid('Rovina_Rampa', way, (0, -.15, L / 2), (2.4, .3, L))
    for k in range(3):
        built.box(way, (0, -.14, (k + .5) * L / 3), (2.36, .28, L / 3 - .03), q.choice((CONCRETE, PANEL)), bevel=.05, chip=.04, q=q)
        built.decal(way, [(-1.0, .004, (k + .2) * L / 3), (-1.0, .004, (k + .3) * L / 3), (1.0, .004, (k + .3) * L / 3), (1.0, .004, (k + .2) * L / 3)], CONCRETE3)
    rubble(q, Place(-1.7, 0, -d / 2 - 1.4, parent=home), 8, (1.6, .8), (.2, .45))

    up = Place(0, h, 0, parent=home)

    def wall(place, length, pieces):
        """Pieces: from, to, bottom, top."""
        for x0, x1, y0, y1 in pieces:
            solid('Rovina_Muro', place, ((x0 + x1) / 2, (y0 + y1) / 2, 0), (x1 - x0, y1 - y0, .4))
            n = max(1, round((y1 - y0) / 1.1))
            for k in range(n):
                hh = (y1 - y0) / n
                built.box(place, ((x0 + x1) / 2, y0 + (k + .5) * hh, 0), (x1 - x0 - .02, hh - .02, .38), q.choice((PANEL, CONCRETE, CONCRETE, CONCRETE2)), bevel=.05, chip=.02, q=q)
            for t in (-1, 1):
                stains(q, built, Place((x0 + x1) / 2, y1, t * .192, 0 if t < 0 else 180, parent=place), (x1 - x0) * .85, y1 - y0, 4, CONCRETE)
    for z in (-1, 1):
        stains(q, built, Place(0, h - .1, z * (d / 2 + .002), 0 if z < 0 else 180, parent=home), w, 1.0, 14, CONCRETE2)
    # Long wall with two windows, broken on top.
    back = Place(0, 0, d / 2 - .22, parent=up)
    wall(back, w, [(-3.5, -2.6, 0, 3.9), (-2.6, -1.0, 0, 1.0), (-2.6, -1.0, 2.5, 3.6), (-1.0, -.2, 0, 3.4), (-.2, 1.4, 0, 1.0), (1.4, 2.3, 0, 2.7), (2.3, 3.5, 0, 1.7)])
    side = Place(-w / 2 + .22, 0, 0, 90, parent=up)
    wall(side, d, [(-2.36, -1.4, 0, 3.9), (-1.4, -.2, 0, 1.0), (-.2, .8, 0, 2.6)])
    low = Place(w / 2 - .22, 0, 0, 90, parent=up)
    wall(low, d, [(-2.36, -.6, 0, 1.0)])
    for x0, x1 in ((-2.6, -1.0), (-.2, 1.4)):              # window frames
        built.box(back, ((x0 + x1) / 2, 1.03, 0), (x1 - x0 + .1, .08, .5), STEEL, bevel=.02, q=q)
        built.box(back, (x0 + .05, 1.75, 0), (.08, 1.4, .12), STEEL, bevel=.02, q=q)
    built.box(back, (-1.8, 2.47, 0), (1.7, .08, .5), STEEL, bevel=.02, q=q)
    for s in (-1, 1):                                      # light strips and signs, still working here and there
        face = Place(0, 0, s * .20, 0 if s < 0 else 180, parent=back)
        built.decal(face, [(-s * -.72 - .04, 1.3, 0), (-s * -.72 - .04, 2.9, 0), (-s * -.72 + .04, 2.9, 0), (-s * -.72 + .04, 1.3, 0)], MINT, 1)
    for i in range(6):
        p = back @ (q.uniform(-.9, 2.2), q.choice((2.7, 3.3)), q.uniform(-.1, .1))
        built.tube([p, p + Vector((q.uniform(-.1, .1), q.uniform(.3, .6), q.uniform(-.2, .2)))], [.022, .02], RUST, 4)
    # Nature.
    ivy(q, Place(-1.6, 3.8, .22, 180, parent=back), 3.6, 3.6, 120)
    ivy(q, Place(-1.8, 3.6, -.22, 0, parent=back), 3.2, 2.4, 60)
    ivy(q, Place(-1.2, 3.2, -.22, 0, parent=side), 2.2, 3.6, 70)
    for z in (-1, 1):
        ivy(q, Place(z * 1.2, h, z * (d / 2 + .02), 0 if z < 0 else 180, parent=home), 4.2, 1.0, 50)
    ivy(q, Place(w / 2 + .02, h, 0, 270, parent=home), 4.6, 1.0, 45)
    tree(q, Place(2.55, h - .1, 1.55, parent=home), 2.9, 1.5, .16)
    solid('Rovina_Albero', home, (2.55, h + 1.4, 1.55), (.4, 2.8, .4), kind='cylinder')
    for _ in range(16):
        grass(q, up @ (q.uniform(.9, 3.0), .02, q.uniform(-.4, 2.2)), q.uniform(.2, .45), 5, .2)
    for _ in range(12):
        fern(q, home @ (q.uniform(-3.4, 3.4), 0, d / 2 + q.uniform(.2, .6)), q.uniform(.5, .95))
    rubble(q, Place(1.8, 0, -d / 2 - .5, parent=home), 7, (1.7, .35), (.14, .4))


# ---------------------------------------------------------------- vehicles and small cover

def make_tram(home, seed):
    q = random.Random(seed)
    solid('Tram', home, (0, 1.42, 0), (8.2, 2.84, 2.5))
    body = Place(0, .12, 0, 0, 1.5, 0, home)
    built.box(body, (0, .30, 0), (7.6, .5, 2.1), DARK, bevel=.08, q=q)
    built.box(body, (0, .95, 0), (8.2, 1.0, 2.5), PANEL, bevel=.22, q=q)
    built.box(body, (0, 1.82, 0), (7.9, .85, 2.30), DARK, bevel=.10, q=q)
    built.box(body, (0, 2.45, 0), (8.0, .5, 2.44), PANEL, bevel=.20, q=q)
    built.box(body, (-1.2, 2.74, 0), (2.6, .16, 1.4), STEEL, bevel=.05, q=q)
    for x in (-3.86, -2.3, -.75, .8, 2.35, 3.86):
        for s in (-1, 1):
            built.box(body, (x, 1.82, s * 1.17), (.16, .9, .10), PANEL, bevel=.03, q=q)
    for s in (-1, 1):
        face = Place(0, 0, s * 1.256, 0 if s < 0 else 180, parent=body)
        built.decal(face, [(-3.85, .78, 0), (-3.85, .98, 0), (3.85, .98, 0), (3.85, .78, 0)], TEAL)
        built.decal(face, [(-3.85, 1.03, 0), (-3.85, 1.07, 0), (3.85, 1.07, 0), (3.85, 1.03, 0)], MINT if s < 0 else DARK, 1 if s < 0 else 0)
        for x in (-2.0, 1.4):                              # doors
            for dx in (-.55, 0, .55):
                built.decal(face, [(x + dx - .012, .52, -.002), (x + dx - .012, 1.36, -.002), (x + dx + .012, 1.36, -.002), (x + dx + .012, .52, -.002)], DARK)
        for _ in range(7):                                 # rust and broken glass
            x, y, r = q.uniform(-3.6, 3.6), q.uniform(.55, 1.2), q.uniform(.08, .28)
            rust(q, built, face, x, y, r)
        for x in (-3.1, -1.5, .0, 1.6, 3.1):
            if q.random() < .75:
                pane = Place(0, 0, s * 1.152, 0 if s < 0 else 180, parent=body)
                built.decal(pane, [(x - .5, 1.5, 0), (x - .5, 2.05, 0), (x - .1, 2.12, 0), (x + .15, 1.5, 0)], mix(TEAL, DARK, .4))
    for x in (-1, 1):                                      # hover pads
        for s in (-1, 1):
            built.box(body, (x * 2.8, .12, s * .8), (1.3, .34, .6), STEEL, bevel=.08, q=q)
    ivy(q, Place(1.6, 2.7, -1.24, 0, parent=body), 4.4, 2.5, 120)
    ivy(q, Place(-1.4, 2.7, 1.24, 180, parent=body), 4.6, 2.5, 110)
    for x in (1.4, 2.6, 3.4):
        crown(q, body @ (x, 2.75, q.uniform(-.4, .4)), q.uniform(.5, .75), .5, 12)
    for _ in range(12):
        grass(q, body @ (q.uniform(-3.6, 3.6), 2.7, q.uniform(-1, 1)), q.uniform(.2, .4))
    for _ in range(14):
        x, s = q.uniform(-4, 4), q.choice((-1, 1))
        fern(q, home @ (x, 0, s * q.uniform(1.3, 1.6)), q.uniform(.45, .85), 7)


def make_car(home, seed, color):
    q = random.Random(seed)
    solid('Auto_Scocca', home, (0, .5, 0), (4.3, 1.0, 1.9))
    solid('Auto_Tetto', home, (-.15, 1.15, 0), (2.0, .5, 1.6))
    car = Place(0, .02, 0, 0, 2.5, 0, home)
    built.box(car, (0, .48, 0), (4.3, .5, 1.86), color, bevel=.16, q=q)
    built.box(car, (0, .22, 0), (3.9, .3, 1.7), DARK, bevel=.06, q=q)
    points = [car @ (x, y, z) for x, y, z in ((-1.25, .7, .82), (1.05, .7, .82), (-.95, 1.32, .66), (.35, 1.32, .66), (-1.25, .7, -.82), (1.05, .7, -.82), (-.95, 1.32, -.66), (.35, 1.32, -.66))]
    built.hull(points, DARK, q=q)
    built.box(car, (-.3, 1.34, 0), (1.35, .09, 1.36), color, bevel=.04, q=q)
    for s in (-1, 1):
        built.box(car, (-.32, 1.02, s * .76), (.10, .66, .06), color, pitch=s * -14, bevel=.02, q=q)
        for x in (-1.35, 1.35):
            built.box(car, (x, .22, s * .84), (.95, .42, .28), STEEL, bevel=.10, q=q)
        face = Place(0, 0, s * .935, 0 if s < 0 else 180, parent=car)
        built.decal(face, [(-1.9, .46, 0), (-1.9, .50, 0), (1.9, .50, 0), (1.9, .46, 0)], DARK)
        for _ in range(3):
            x, r = q.uniform(-1.6, 1.6), q.uniform(.08, .2)
            rust(q, built, face, x, .54, r * .8)
    for s in (-1, 1):
        built.box(car, (2.12, .55, s * .6), (.08, .08, .42), MINT if q.random() < .4 else PANEL, bevel=0, glow=0)
    ivy(q, Place(-.4, .74, -.95, 0, parent=car), 2.6, .7, 26)
    crown(q, car @ (1.45, .74, .1), .5, .42, 10)
    for _ in range(9):
        a = q.uniform(0, 6.283)
        fern(q, home @ (math.cos(a) * 2.3, 0, math.sin(a) * 1.15), q.uniform(.35, .65), 6)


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


# ---------------------------------------------------------------- the ring of buildings

def make_walls():
    n, r = 32, RADIUS + .5
    width = 2 * r * math.tan(math.pi / n)
    for i in range(n):
        q = random.Random(100 + i)
        a = 360 / n * (i + .5)
        s = Place(*polar(r, math.radians(a)), a)           # z goes outwards
        solid('Confine', s, (0, 5.5, 0), (width + .1, 13, 1.0))
        # The buildings behind close the view: no gaps between one segment and the next.
        block = q.uniform(8.5, 14)
        c = shade(q, q.choice((CONCRETE, CONCRETE2, CONCRETE3, CONCRETE2)), .06)
        c = mix(c, SKY, .08)
        walls.box(s, (0, block / 2 - 1, 4.2), (width * 1.36, block + 2, 7), c, bevel=.12)
        if q.random() < .6:
            walls.box(s, (q.uniform(-1, 1), block + 1, 4.6), (width * .6, 2.4, 3.6), mix(c, DARK, .12), bevel=.1)
        for f in range(int(block / 2.7)):
            if f * 2.7 + 2.1 > block - .4:
                continue
            for k in range(3):
                if q.random() < .82:
                    x, y = (k - 1) * width * .34, f * 2.7 + .8
                    walls.decal(Place(0, 0, .69, parent=s), [(x - .6, y, 0), (x - .6, y + 1.3, 0), (x + .6, y + 1.3, 0), (x + .6, y, 0)], mix(c, DARK, .72))
            if q.random() < .75:                           # floors that stick out, with a light or a pipe
                walls.box(s, (0, f * 2.7 + 2.45, .62), (width * .98, .20, .34), mix(STEEL, c, .35), bevel=.04)
        if i % 4 == 1:
            walls.box(s, (width * .32, block * .55, .60), (.10, block * .5, .08), MINT, bevel=0, glow=1)
        if i % 3 == 0:                                     # antennas and tanks on the roof
            walls.box(s, (width * .2, block + 2.4, 2.0), (.14, 3.4, .14), STEEL, bevel=.02)
            for y, w in ((2.7, 1.3), (3.1, .9), (3.5, .6), (3.9, .4)):
                walls.box(s, (width * .2 + w * .3, block + y, 2.0), (w, .07, .07), STEEL, bevel=.02)
        else:
            walls.box(s, (-width * .22, block + .6, 2.4), (1.3, 1.1, 1.3), mix(c, PANEL, .4), bevel=.2)
        ivy(q, Place(q.uniform(-.8, .8), block + .02, .68, parent=s), width * .9, block * .5, 26, size=(.4, .7))
        crown(q, s @ (q.uniform(-1.6, 1.6), block + .3, 2.2), q.uniform(1.1, 2.0), .8, 8)
        near_road = min(abs(a - 90), abs(a - 270)) < 12
        kind = 'gate' if near_road else ('house', 'house', 'panels', 'house', 'barrier')[i % 5]
        if kind in ('house', 'gate'):
            top = 3 if kind == 'gate' else q.choice((2, 3, 3))
            for f in range(top):
                y, hh = f * 3.1, 3.1
                broken = f == top - 1 and kind == 'house'
                walls.box(s, (0, y + .35, 0), (width - .03, .7, 1.0), CONCRETE2 if f else CONCRETE3, bevel=.08, chip=.02, q=q)
                for k, x in enumerate((-width / 2 + .35, 0, width / 2 - .35)):
                    h2 = hh - .7 if not broken else (hh - .7) * q.uniform(.35, 1)
                    walls.box(s, (x, y + .7 + h2 / 2, 0), (.68 if k != 1 else .5, h2 - .02, .92), q.choice((CONCRETE, CONCRETE, PANEL)), bevel=.07, chip=.03, q=q)
                    stains(q, walls, Place(x, y + .7 + h2, -.462, parent=s), .45, h2, 3, CONCRETE)
                if not broken:
                    walls.box(s, (0, y + 1.9, .28), (width - .5, 2.4, .3), DARK, bevel=.02)
                    if q.random() < .8:                    # shutters and dead screens
                        x = q.choice((-1, 1)) * width * .23
                        walls.box(s, (x, y + 1.9 + q.uniform(-.2, .3), .05), (width * .34, q.uniform(1.2, 2.2), .12), q.choice((TEAL, STEEL, RUST, STEEL)), roll=q.uniform(-4, 4), bevel=.03, q=q)
                stains(q, walls, Place(0, y + .68, -.502, parent=s), width * .9, .6, 7, CONCRETE2)
                if f == 1 and i % 3 == 0:                  # signs, some still on
                    sign = Place(q.choice((-1, 1)) * (width / 2 - .35), y + 1.6, -.95, 90, parent=s)
                    walls.box(sign, (0, 0, 0), (.9, 2.3, .16), DARK, roll=q.uniform(-5, 5), bevel=.04, q=q)
                    lit = q.random() < .6
                    for t in (-1, 1):
                        glyphs = Place(0, 0, t * .088, 0 if t < 0 else 180, parent=sign)
                        for g in range(4):
                            gy = .75 - g * .48
                            for x0, x1, y0, y1 in ((-.25, .25, .12, .18), (-.25, -.18, -.14, .12), (.02 * g, .02 * g + .07, -.14, .06), (.10, .25, -.14, -.07)):
                                walls.decal(glyphs, [(x0, gy + y0, 0), (x0, gy + y1, 0), (x1, gy + y1, 0), (x1, gy + y0, 0)], MINT if lit else STEEL, 1 if lit else 0)
                if f == 1 and q.random() < .6:
                    walls.box(s, (0, y + .10, -.62), (width * .7, .16, .55), STEEL, bevel=.04, q=q)
                    ivy(q, Place(0, y + .15, -.9, parent=s), width * .7, 1.6, 30)
            ivy(q, Place(q.uniform(-.6, .6), 3.6, -.50, parent=s), width * .85, 3.3, 85, size=(.2, .42))
            if top == 3:
                ivy(q, Place(q.uniform(-.6, .6), 6.8, -.50, parent=s), width * .8, 2.8, 45, size=(.24, .46))
            crown(q, s @ (q.uniform(-1.2, 1.2), top * 3.1 - .9, .2), q.uniform(.9, 1.5), .8, 14)
        else:
            top = 5.4 if kind == 'panels' else 4.8
            walls.box(s, (0, .3, 0), (width - .03, .7, 1.05), CONCRETE3, bevel=.10, chip=.02, q=q)
            for k in range(3):
                x = (k - 1) * width / 3
                walls.box(s, (x, .65 + (top - .65) / 2, 0), (width / 3 - .04, top - .65, .8), q.choice((PANEL, CONCRETE, CONCRETE)), bevel=.09, chip=.02, q=q)
                stains(q, walls, Place(x, top - .1, -.402, parent=s), width / 3 - .2, top * .8, 7, CONCRETE)
                face = Place(x, 0, -.406, parent=s)
                m = width / 6 - .2
                walls.decal(face, [(-m, 1.0, 0), (-m, 1.05, 0), (m, 1.05, 0), (m, 1.0, 0)], CONCRETE3)
                walls.decal(face, [(-m, top - .5, 0), (-m, top - .45, 0), (m, top - .45, 0), (m, top - .5, 0)], CONCRETE3)
                if kind == 'barrier' and k == 1:
                    for j in range(6):
                        walls.decal(face, [(-m + j * m / 3, 1.2, -.002), (-m + j * m / 3 + .16, 1.55, -.002), (-m + j * m / 3 + .30, 1.55, -.002), (-m + j * m / 3 + .14, 1.2, -.002)], PAINT)
            walls.box(s, (0, top + .08, 0), (width - .02, .24, 1.0), STEEL, bevel=.06, q=q)
            walls.box(s, (0, top - .22, -.42), (width * .5, .06, .05), MINT, bevel=0, glow=1)
            for x in (-1, 1):
                walls.box(s, (x * (width / 2 - .2), top / 2 + .3, -.05), (.42, top + .9, 1.05), CONCRETE2, bevel=.08, q=q)
            ivy(q, Place(q.uniform(-.9, .9), top, -.44, parent=s), width * .9, top - .4, 95, size=(.2, .4))
            for _ in range(3):
                crown(q, s @ (q.uniform(-2, 2), top + .2, q.uniform(0, .5)), q.uniform(.6, 1.1), .5, 9)


# ---------------------------------------------------------------- the city around

def make_city():
    q = random.Random(21)
    def tower(x, z, w, d, h, color, haze, yaw, lean=0):
        at = Place(x, -4, z, yaw, 0, lean)
        c = mix(color, SKY, haze)
        dark = mix(mix(color, DARK, .55), SKY, haze)
        n = 3
        heights = [[h * q.uniform(.80, 1.0) for _ in range(n)] for _ in range(n)]
        for i in range(n):
            for k in range(n):
                hh = heights[i][k]
                far.box(at, ((i - 1) * w / n, hh / 2, (k - 1) * d / n), (w / n, hh, d / n), shade(q, c, .04), bevel=0)
        floors = int(h * .74 / 2.6)
        for f in range(1, floors):                         # bands of windows
            y = f * 2.6 + 4
            for k in range(4):
                face = Place(0, 0, 0, 90 * k, parent=at)
                m, o = (w, d) if k % 2 == 0 else (d, w)
                parts = 2 if q.random() < .5 else 1
                for p in range(parts):
                    x0 = -m * .42 + p * m * .44
                    x1 = x0 + m * (.84 if parts == 1 else .36)
                    if y < h * .78 and q.random() < .88:
                        far.decal(face, [(x0, y, -o / 2 - .03), (x0, y + 1.25, -o / 2 - .03), (x1, y + 1.25, -o / 2 - .03), (x1, y, -o / 2 - .03)], dark)
        for _ in range(3):                                 # plants on the broken floors
            i, k = q.randrange(3), q.randrange(3)
            crown(q, at @ ((i - 1) * w / 3, heights[i][k], (k - 1) * d / 3), w * q.uniform(.18, .32), .55, 0, far, haze)
        for k in range(4):                                 # and down the sides
            if q.random() < .7:
                face = Place(0, 0, 0, 90 * k, parent=at)
                m, o = (w, d) if k % 2 == 0 else (d, w)
                x0, y1 = q.uniform(-.4, .1) * m, h * q.uniform(.7, .8)
                pts = [(x0, y1)]
                steps = 4
                y0 = y1 * q.uniform(.35, .7)
                for j in range(steps + 1):
                    pts.append((x0 + m * .34 * j / steps, y1 - (y1 - y0) * (.45 if j % 2 else 1) * q.uniform(.6, 1)))
                pts.append((x0 + m * .34, y1))
                far.add([face @ (px, py, -o / 2 - .06) for px, py in pts], [list(range(len(pts)))[::-1]], mix(LEAF[1], SKY, haze))
    for i in range(44):
        a = i * 2 * math.pi / 44 + q.uniform(-.05, .05)
        ring = i % 3
        r = (34, 48, 66)[ring] + q.uniform(-2.5, 5)
        if ring == 0 and min(abs(math.degrees(a) - 90), abs(math.degrees(a) - 270)) < 11:
            continue                                       # the raised road goes on here
        p = polar(r, a)
        w = q.uniform(6, 9.5) * (1 + .25 * ring)
        tower(p.x, p.z, w, w * q.uniform(.7, 1.1), (q.uniform(9, 17), q.uniform(17, 29), q.uniform(28, 48))[ring],
              q.choice((CONCRETE, CONCRETE2, CONCRETE3, STEEL, PANEL)), (.12, .30, .48)[ring], math.degrees(a) + q.uniform(-14, 14), q.uniform(-7, 7) if i % 7 == 0 else 0)
    # What is left of a huge ring that stood over the city.
    ring = Place(18, 8, 70, 14)
    R, n = 30, 40
    for k in range(n):
        if 24 < k < 30 or k in (6, 7):
            continue
        a = 2 * math.pi * k / n
        tilt = 5 * math.sin(k * 2.3) if k in (23, 24, 30, 31, 5, 8) else 0
        far.box(ring, (math.cos(a) * R, math.sin(a) * R, 0), (4.0, 2 * R * math.tan(math.pi / n) * .97, 5), mix(PANEL if k % 3 else STEEL, SKY, .42), roll=math.degrees(a) + tilt, bevel=.4, q=q)
        if k % 2 == 0:
            far.box(ring, (math.cos(a) * (R - 2.1), math.sin(a) * (R - 2.1), 0), (.3, 3.4, 1.4), MINT, roll=math.degrees(a), bevel=0, glow=1)
        if k % 5 == 1 and math.sin(a) > .1:
            crown(q, ring @ (math.cos(a) * (R + 2), math.sin(a) * (R + 2), 0), 2.6, .5, 0, far, .40)
    # Raised road outside the walls.
    for s in (0, 180):
        out = Place(0, DECK, 0, s)
        for x in range(36, 78, 7):
            far.box(out, (x + 3.5, -.3, 0), (6.8, .8, 5), mix(CONCRETE2, SKY, .2 + x / 200), roll=q.uniform(-2, 1), bevel=0)
            far.box(out, (x + 3.5, -4, 0), (1.2, 7, 2), mix(CONCRETE3, SKY, .2 + x / 200), bevel=0)
    # Trees and ground.
    for i in range(70):
        p = polar(q.uniform(28, 60), q.uniform(0, 6.283))
        if abs(p.z) < 4:
            continue
        crown(q, (p.x, q.uniform(-1.5, 2.5), p.z), q.uniform(2.2, 4.5), .7, 0, far, min(.5, (p.length - 24) / 90))
    for k in range(32):
        a0, a1 = 2 * math.pi * k / 32, 2 * math.pi * (k + 1) / 32
        far.add([polar(RADIUS + 1, a0, -1.2), polar(110, a0, -4), polar(110, a1, -4), polar(RADIUS + 1, a1, -1.2)], [[0, 1, 2, 3]], mix(LEAF[0], SKY, .35))


# ---------------------------------------------------------------- the whole arena

bpy.ops.wm.read_factory_settings(use_empty=True)
solid('Pavimento', WORLD, (0, -.5, 0), (2 * RADIUS + 2, 1, 2 * RADIUS + 2), kind='cylinder')
make_floor()
make_centre()
for turned in (0, 180):
    half = Place(yaw=turned)
    make_road(half, 31 + turned)
    make_ruin(Place(7.4, 0, 14.0, 28, parent=half), 41 + turned)
    make_tram(Place(-8.6, 0, 13.4, 28, parent=half), 51 + turned)
    make_car(Place(6.9, 0, 6.6, -28, parent=half), 61 + turned, TEAL if turned else PANEL)
    make_car(Place(-7.2, 0, 6.2, 68, parent=half), 71 + turned, PANEL if turned else RUST)
    make_barrier(Place(-.4, 0, 10.2, 8, parent=half), 81 + turned)
    make_barrier(Place(13.2, 0, 5.6, 62, parent=half), 82 + turned)
    make_barrier(Place(-12.6, 0, 4.4, -35, parent=half), 83 + turned)
    make_planter(Place(19.2, 0, 7.4, 21, parent=half), 91 + turned)
    make_planter(Place(-1.8, 0, 21.0, -5, parent=half), 92 + turned)
make_undergrowth()
make_walls()
make_city()
for shape in (floor, built, walls, green, far):
    shape.build()
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
with open(os.path.splitext(OUT)[0] + '.json', 'w', newline='\n') as file:
    json.dump(solids, file, indent=1)
