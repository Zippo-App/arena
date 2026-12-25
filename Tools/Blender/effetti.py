"""Shapes of the ability effects, in the style of the characters: dark, worn, with thin lines of light.

Meshes are 1 m wide and stand on the ground (z up, -y forward). The shader Arena/Effect reads:
  color      flat color; alpha 1 is light, 0 is lit by the sun
  uv.y       what it is made of: 0 solid, 0.5 smoke, 1 fire
  uv.x       solid: how much light comes out of the cracks; smoke and fire: 0 at the root, 1 at the tip
For fire, alpha says where it burns to: 0 upwards, 1 backwards (projectiles).

  blender -b --factory-startup -P Tools/Blender/effetti.py -- ArtSource/Blender/VFX_Forme_v002.blend
  blender -b ArtSource/Blender/VFX_Forme_v002.blend -P Tools/Blender/arena_pipeline.py -- export
"""
import math
import os
import random
import sys

import bpy
import bmesh  # after bpy, which provides it
from mathutils import Matrix, Vector

OUT = os.path.abspath(sys.argv[-1])
STONE, STONE2, STONE3 = (.40, .41, .42), (.30, .31, .34), (.20, .21, .24)
ARMOR = (.62, .34, .17)                                    # the orange plates of Terra
AMBER, INK = (1.0, .60, .16), (.07, .05, .08)
FIRE, HOT, EMBER = (1.0, .36, .08), (1.0, .74, .36), (.80, .16, .06)
DUST, SOOT = (.52, .50, .46), (.31, .28, .30)
SOLID, SMOKE, BURN = 0.0, .5, 1.0


class Shape:
    def __init__(self):
        self.points, self.faces, self.colors, self.heights, self.kinds = [], [], [], [], []

    def add(self, points, faces, color, glow=0, kind=SOLID, height=0.0):
        """Height is one number, or one for each point."""
        first = len(self.points)
        self.points += [tuple(p) for p in points]
        self.heights += list(height) if isinstance(height, (list, tuple)) else [height] * len(points)
        for i, face in enumerate(faces):
            self.faces.append([first + k for k in face])
            self.colors.append((*(color[i] if isinstance(color, list) else color), glow))
            self.kinds.append(kind)

    def build(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.points, [], self.faces)
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, mesh))
        colors = mesh.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        uv = mesh.uv_layers.new(name='UVMap')
        for polygon, color, kind in zip(mesh.polygons, self.colors, self.kinds):
            for loop in polygon.loop_indices:
                colors.data[loop].color_srgb = color
                uv.data[loop].uv = (self.heights[mesh.loops[loop].vertex_index], kind)
            polygon.use_smooth = kind != SOLID             # smoke and fire have no edges
        print(name, sum(len(p.vertices) - 2 for p in mesh.polygons), 'triangles')


def hull(shape, points, color, glow=0, height=0.0, edge=.16):
    """Convex stone. Small faces are chipped edges, lighter."""
    b = bmesh.new()
    for p in points:
        b.verts.new(p)
    bmesh.ops.convex_hull(b, input=b.verts[:])
    bmesh.ops.delete(b, geom=[v for v in b.verts if not v.link_faces], context='VERTS')
    bmesh.ops.dissolve_limit(b, angle_limit=.12, verts=b.verts[:], edges=b.edges[:])
    bmesh.ops.recalc_face_normals(b, faces=b.faces[:])
    b.verts.index_update()
    largest = max(f.calc_area() for f in b.faces)
    colors = [tuple(min(1, c + (edge * (.93 if i == 0 else 1) if f.calc_area() < largest * .3 and not glow else 0)) for i, c in enumerate(color)) for f in b.faces]
    shape.add([v.co for v in b.verts], [[v.index for v in f.verts] for f in b.faces], colors, glow, SOLID, height)
    b.free()


def stone(shape, q, at, size, color, cracks=0.0, points=16):
    ps = []
    for _ in range(points):
        d = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, 1))).normalized()
        m = max(abs(x) for x in d)
        d = d.lerp(d / m, .55) * q.uniform(.82, 1)           # between a ball and a block
        ps.append(Vector(at) + Vector((d.x * size[0], d.y * size[1], d.z * size[2])))
    hull(shape, ps, color, 0, cracks)


def sliver(shape, a, b, width, color, glow=1):
    """A thin splinter from a to b."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s = d.orthogonal().normalized()
    t = d.cross(s)
    m = a.lerp(b, .3)
    ring = [m + s * width, m + (t * .87 - s * .5) * width, m - (t * .87 + s * .5) * width]
    shape.add([a, b] + ring, [[0, 3, 2], [0, 4, 3], [0, 2, 4], [1, 2, 3], [1, 3, 4], [1, 4, 2]], color, glow)


def slab(shape, q, base, width, depth, height, lean, turn, color, cracks=.8):
    """A broken plate of rock that comes out of the ground."""
    r = Matrix.Rotation(turn, 3, 'Z')
    cut = q.uniform(.55, .85)
    ps = []
    for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        for z, k in ((0, 1), (height * .55, .92), (height * (cut if x < 0 else 1) * q.uniform(.92, 1.04), q.uniform(.35, .7))):
            for c in (.72, 1):
                ps.append(Vector(base) + r @ Vector((x * width * .5 * k * c, y * depth * .5 * k * (1.72 - c), 0)) + Vector(lean) * (z / height) + Vector((0, 0, z)))
    hull(shape, ps, color, 0, cracks)


def ball(shape, at, size, color, kind, detail=3, rise=None, alpha=0):
    """Smoke or fire. Without rise the outside is the tip; with rise it goes from bottom to top."""
    b = bmesh.new()
    bmesh.ops.create_icosphere(b, subdivisions=detail, radius=1)
    b.verts.index_update()
    points = [Vector(at) + Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) for v in b.verts]
    heights = [(v.co.z + 1) / 2 * rise if rise else .30 for v in b.verts]
    shape.add(points, [[v.index for v in f.verts] for f in b.faces], color, alpha, kind, heights)
    b.free()


def tongue(shape, at, radius, height, lean, color, q, sides=12, rings=8, kind=BURN):
    """One flame: a soft cone, that the shader tears."""
    points, heights = [], []
    turn = q.uniform(0, 6)
    for k in range(rings + 1):
        t = k / rings
        w = radius * (.72 + 1.1 * t - 1.75 * t * t) if t < 1 else .01
        bend = math.sin(t * 4 + turn) * radius * .35 * t
        for i in range(sides):
            a = i * 2 * math.pi / sides
            points.append(Vector(at) + Vector((math.cos(a) * w + lean[0] * t + bend, math.sin(a) * w + lean[1] * t + bend * .5, height * t)))
            heights.append(t)
    shape.add(points, [[k * sides + i, k * sides + (i + 1) % sides, (k + 1) * sides + (i + 1) % sides, (k + 1) * sides + i] for k in range(rings) for i in range(sides)], color, 0, kind, heights)


def squash(shape, first, y, factor):
    """Thinner along y, for shapes that the game stretches in that direction."""
    for i in range(first, len(shape.points)):
        x, b, z = shape.points[i]
        shape.points[i] = (x, y + (b - y) * factor, z)


def flat(shape, points, color, z=.01, glow=1):
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(points, points[1:] + points[:1]))
    points = points if area > 0 else points[::-1]
    shape.add([(x, y, z) for x, y in points], [list(range(len(points)))], color, glow)


def arc(shape, r0, r1, a0, a1, color, z=.02, steps=None, glow=1):
    steps = steps or max(1, int(abs(a1 - a0) / .13))
    for i in range(steps):
        b0, b1 = a0 + (a1 - a0) * i / steps, a0 + (a1 - a0) * (i + 1) / steps
        flat(shape, [(math.cos(b0) * r0, math.sin(b0) * r0), (math.cos(b0) * r1, math.sin(b0) * r1), (math.cos(b1) * r1, math.sin(b1) * r1), (math.cos(b1) * r0, math.sin(b1) * r0)], color, z, glow)


def crack(shape, a, b, width, color, q, z, glow=1, steps=5):
    a, b = Vector(a), Vector(b)
    d = b - a
    s = Vector((-d.y, d.x)).normalized()
    path = [a + d * (i / steps) + s * (q.uniform(-.11, .11) * d.length if 0 < i < steps else 0) for i in range(steps + 1)]
    for i, (p, n) in enumerate(zip(path, path[1:])):
        w0, w1 = width * (1 - i / steps) ** .7, width * (1 - (i + 1) / steps) ** .7 + .0008
        flat(shape, [tuple(p + s * w0), tuple(p - s * w0), tuple(n - s * w1), tuple(n + s * w1)], color, z, glow)
    return path


bpy.ops.wm.read_factory_settings(use_empty=True)
TURN = 2 * math.pi

# ---------------------------------------------------------------- Terra

m, q = Shape(), random.Random(3)
stone(m, q, (0, 0, 0), (.40, .44, .36), STONE2, 1, 20)
for at, size, c in (((.26, .10, .14), .19, STONE), ((-.24, -.14, .10), .2, STONE3), ((.04, .28, -.2), .19, STONE), ((-.1, -.3, -.12), .17, ARMOR)):
    stone(m, q, at, (size, size * .8, size * .9), c, .5, 11)
m.build('Rock')

m, q = Shape(), random.Random(4)
sliver(m, (0, .42, 0), (0, -.78, 0), .15, AMBER)
for i in range(6):
    a = i * TURN / 6
    slab_at = Vector((math.cos(a) * .17, .20 - .12 * (i % 3), math.sin(a) * .17))
    stone(m, q, slab_at, (.13, .30, .13), (STONE2, STONE3, STONE)[i % 3], .6, 10)
m.build('Shard')

m, q = Shape(), random.Random(5)                            # signal on the ground
for i in range(4):
    a = i * TURN / 4 + .2
    arc(m, .478, .492, a, a + 1.15, AMBER)
    arc(m, .44, .492, a + .55, a + .59, AMBER, steps=1)
for i in range(8):
    a = i * TURN / 8 + q.uniform(-.2, .2)
    end = (math.cos(a) * .43, math.sin(a) * .43)
    path = crack(m, (0, 0), end, .034, INK, random.Random(i), .004, 0)
    crack(m, (0, 0), (end[0] * .92, end[1] * .92), .010, AMBER, random.Random(i), .012)
    for k in (2, 3):
        t = a + q.choice((-1, 1)) * q.uniform(.5, .9)
        crack(m, path[k], path[k] + Vector((math.cos(t), math.sin(t))) * q.uniform(.08, .17), .013, INK, q, .006, 0, 3)
m.build('Crack')

m, q = Shape(), random.Random(2)                            # the same, along the way forward
path = [(q.uniform(-.07, .07), .5 - i / 40, q.uniform(.03, .10), q.uniform(.03, .10), q.uniform(.004, .017)) for i in range(41)]
for i, ((a, b, left, right, heat), (c, d, left2, right2, heat2)) in enumerate(zip(path, path[1:])):
    flat(m, [(a - left, b), (a + right, b), (c + right2, d), (c - left2, d)], INK, .004, 0)
    if i % 7 != 5:                                           # the glow is seen only in places
        flat(m, [(a - heat, b), (a + heat, b), (c + heat2, d), (c - heat2, d)], AMBER, .012)
    if i % 2:
        side = (-1) ** (i // 2)
        end = (a + side * q.uniform(.18, .36), b - q.uniform(.01, .05))
        crack(m, (a, b), end, .010, INK, q, .006, 0, 4)
for s in (-1, 1):
    for i in range(10):
        y = .5 - i / 10
        flat(m, [(s * .478, y), (s * .5, y), (s * .5, y - .062), (s * .478, y - .062)], AMBER, .02)
m.build('CrackLine')

m, q = Shape(), random.Random(7)                            # plates of rock pushed up
for r, n, h, lean in ((.40, 9, 1.05, .16), (.24, 6, 1.75, .10), (.05, 2, 2.5, .03)):
    for i in range(n):
        a = (i + q.uniform(-.25, .25)) * TURN / n
        slab(m, q, (math.cos(a) * r, math.sin(a) * r, -.08), q.uniform(.16, .25), q.uniform(.08, .13), h * q.uniform(.75, 1.15),
             (math.cos(a) * lean, math.sin(a) * lean, 0), a + math.pi / 2 + q.uniform(-.4, .4), q.choice((STONE, STONE2, STONE2, STONE3)))
for i in range(12):
    a = q.uniform(0, TURN)
    stone(m, q, (math.cos(a) * q.uniform(.3, .5), math.sin(a) * q.uniform(.3, .5), .02), (.05, .05, .09), STONE3, 0, 9)
m.build('Spikes')

m, q = Shape(), random.Random(8)                            # a fault: plates along the line
for i in range(30):
    y, s = .5 - (i + .5) / 30, (-1) ** i
    x, first = s * q.uniform(.05, .27), len(m.points)
    slab(m, q, (x, y, -.08), q.uniform(.20, .34), q.uniform(.10, .16), q.uniform(1.0, 2.3), (s * q.uniform(.08, .28), 0, 0), q.uniform(-.5, .5), q.choice((STONE, STONE2, STONE2, STONE3)), 1)
    squash(m, first, y, .2)
m.build('SpikesLine')

m, q = Shape(), random.Random(4)                            # basalt columns, fill a cube of 1 m
R = .112
for i in range(-3, 4):
    for j in range(-3, 4):
        x, y = (i + j * .5) * R * 1.80, j * R * 1.56
        d = math.hypot(x, y)
        if d > .40:
            continue
        h = 1 - .55 * (d / .40) ** 1.5 + q.uniform(-.09, .05) if d > .05 else 1
        hull(m, [(x + math.cos(t * math.pi / 3 + .52) * R * f, y + math.sin(t * math.pi / 3 + .52) * R * f, z - (.05 * math.cos(t + i) if z > .1 else 0))
                 for z, f in ((-.02, 1), (h - .035, 1), (h, .8)) for t in range(6)], q.choice((STONE, STONE2, STONE2, STONE3)), 0, .9 if d < .3 else .4)
m.build('Pillar')

m, q = Shape(), random.Random(6)                            # magnetic wall: armor plates held by light
def plate(lo, hi, color, cracks=.35):
    c, h = [(a + b) / 2 for a, b in zip(lo, hi)], [(b - a) / 2 for a, b in zip(lo, hi)]
    cut = .03
    hull(m, [(c[0] + sx * (h[0] - (cut if k == 0 else 0)), c[1] + sy * h[1] * (1 if k < 2 else .8), c[2] + sz * (h[2] - (cut if k == 1 else 0))) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1) for k in range(3)], color, 0, cracks)
for i in range(5):
    x, z = -.4 + i * .2, .035 * ((-1) ** i)
    plate((x - .094, -.34, .06 + z), (x + .094, .34, .50 + z), (STONE2, STONE, ARMOR, STONE, STONE2)[i])
    plate((x - .094, -.28, .545 - z * .4), (x + .094, .28, .98 - abs(z)), (STONE, STONE3, STONE2, STONE3, STONE)[i])
    for s in (-1, 1):                                      # bolts and a line of light on each plate
        f = s * .345
        for dx in (-.065, .065):
            plate((x + dx - .008, f - .02, .12 + z), (x + dx + .008, f + .02, .14 + z), STONE3, 0)
hull(m, [(x, y, z) for x in (-.49, .49) for y in (-.12, .12) for z in (.512, .530)], AMBER, 1)
for i in range(4):
    hull(m, [(-.3 + i * .2 + dx, y, z) for dx in (-.003, .003) for y in (-.10, .10) for z in (.10, .94)], AMBER, 1)
m.build('Wall')


def burst(name, colors, count, light, seed, cloud, kind):
    """Splinters of different length around a cloud that tears apart."""
    shape, q = Shape(), random.Random(seed)
    ball(shape, (0, 0, 0), (.36, .36, .36), cloud, kind)
    for i in range(count):
        d = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, 1))).normalized()
        length = q.uniform(.22, .5) if i % 3 else q.uniform(.45, .62)
        sliver(shape, d * length * .45, d * length, q.uniform(.012, .03) if i % 3 else .012, colors[i % len(colors)], 0 if i % light else 1)
    shape.build(name)


burst('BurstRock', (AMBER, STONE2, STONE3), 21, 3, 2, DUST, SMOKE)

# ---------------------------------------------------------------- Fuoco

burst('BurstFire', (HOT, EMBER, FIRE), 21, 1, 3, FIRE, BURN)

m = Shape()                                                # head forward, the tail burns away behind
sides, rings = 14, 12
for scale, color, start in ((1, FIRE, 0), (.55, HOT, -.06)):
    points, heights = [], []
    for k in range(rings + 1):
        t = k / rings
        y = -.42 + start * -1 + t * 1.55 * (scale ** .5)
        r = .40 * scale * math.sin(min(1, t * 3.2 + .12) * math.pi / 2) * (1 - t) ** .7 + .002
        for i in range(sides):
            a = i * TURN / sides
            points.append((math.cos(a) * r, y, math.sin(a) * r))
            heights.append(t * .95)
    m.add(points, [[k * sides + i, (k + 1) * sides + i, (k + 1) * sides + (i + 1) % sides, k * sides + (i + 1) % sides] for k in range(rings) for i in range(sides)], color, 1, BURN, heights)
q = random.Random(12)
stone(m, q, (0, -.20, 0), (.17, .20, .17), SOOT, 1, 14)
m.build('Bolt')

m = Shape()                                                # signal on the ground
for i in range(3):
    a = i * TURN / 3
    arc(m, .480, .496, a, a + 1.7, FIRE)
    arc(m, .455, .461, a + .5, a + 1.25, EMBER)
for i in range(24):
    a = i * TURN / 24
    arc(m, .425 if i % 4 else .39, .445, a, a + .018, FIRE, steps=1)
arc(m, .06, .068, 0, TURN, FIRE)
for i in range(4):
    a = i * TURN / 4
    arc(m, .09, .15, a, a + .06, FIRE, steps=1)
m.build('FireRing')

m = Shape()
for s in (-1, 1):
    for i in range(12):
        x = -.5 + i / 12
        flat(m, [(x, s * .5), (x + .062, s * .5), (x + .062, s * .43), (x, s * .43)], FIRE, .02)
for i in range(16):
    x = -.49 + i / 16
    flat(m, [(x, -.18), (x + .010, -.18), (x + .034, .18), (x + .024, .18)], EMBER, .02)
m.build('FireStrip')

m, q = Shape(), random.Random(6)                            # fire on a round area, metres in height
for r, n, h in ((.40, 9, .85), (.23, 6, 1.35), (0, 1, 1.7)):
    for i in range(n):
        a = (i + q.uniform(-.25, .25)) * TURN / n
        tongue(m, (math.cos(a) * r, math.sin(a) * r, -.05), q.uniform(.10, .15), h * q.uniform(.75, 1.2), (math.cos(a) * -.03, math.sin(a) * -.03), FIRE, q)
m.build('Flames')

m, q = Shape(), random.Random(9)                            # wall of fire, 1 m long and 1 m thick
for i in range(13):
    x, y, first = -.46 + i * .92 / 12, q.uniform(-.15, .15), len(m.points)
    tongue(m, (x, y, -.05), q.uniform(.055, .085), q.uniform(1.5, 2.7), (q.uniform(-.03, .03), 0), FIRE, q)
    squash(m, first, y, 3.4)
m.build('FlameWall')

m, q = Shape(), random.Random(21)                           # crown of fire around who detonates: gaps to see through
for r, n, h, lean, w in ((.47, 17, 1.5, -.05, .034), (.40, 11, 2.5, -.12, .026)):
    for i in range(n):
        a = (i + q.uniform(-.2, .2)) * TURN / n
        tongue(m, (math.cos(a) * r, math.sin(a) * r, -.05), w * q.uniform(.8, 1.2), h * q.uniform(.7, 1.15),
               (math.cos(a + .5) * lean, math.sin(a + .5) * lean), FIRE if i % 3 else HOT, q, 8, 5)
arc(m, .485, .5, 0, TURN, HOT)
m.build('FireDome')

m, q = Shape(), random.Random(12)                           # explosion: fire that goes up into smoke
for i in range(6):
    a = i * TURN / 6 + q.uniform(-.3, .3)
    ball(m, (math.cos(a) * .20, math.sin(a) * .20, q.uniform(1.25, 1.9)), (.24, .24, .55), SOOT, SMOKE, 3)
ball(m, (0, 0, 2.1), (.26, .26, .55), SOOT, SMOKE, 3)
for i in range(7):
    a = i * TURN / 7 + q.uniform(-.3, .3)
    tongue(m, (math.cos(a) * .26, math.sin(a) * .26, -.05), .19, q.uniform(1.1, 1.8), (math.cos(a) * .12, math.sin(a) * .12), FIRE, q)
tongue(m, (0, 0, -.05), .26, 2.2, (0, 0), HOT, q)
for i in range(16):
    a, h = q.uniform(0, TURN), q.uniform(.5, 1.9)
    d = Vector((math.cos(a) * q.uniform(.4, .62), math.sin(a) * q.uniform(.4, .62), h))
    sliver(m, d * .72, d, .012, (HOT, FIRE, EMBER)[i % 3])
m.build('Explosion')

m = Shape()                                                # blade that comes back
steps, bands = 24, 5
for sign in (1, -1):
    points, heights = [], []
    for i in range(steps + 1):
        a = math.radians(-70 + 140 * i / steps)
        t = 1 - (abs(i - steps / 2) / (steps / 2)) ** 2
        for k in range(bands + 1):
            r = .62 - (.02 + .27 * t) * k / bands
            points.append((math.sin(a) * r, -math.cos(a) * r + .35, sign * .035 * t * math.sin(math.pi * min(1, k / bands + .15))))
            heights.append(k / bands * .95)
    w = bands + 1
    m.add(points, [[i * w + k, i * w + k + 1, (i + 1) * w + k + 1, (i + 1) * w + k][::sign] for i in range(steps) for k in range(bands)], FIRE, 1, BURN, heights)
for i in range(steps):                                     # a sharp edge in front
    a0, a1 = (math.radians(-70 + 140 * k / steps) for k in (i, i + 1))
    p = [(math.sin(a) * r, -math.cos(a) * r + .35, z) for a in (a0, a1) for r, z in ((.63, 0), (.605, .018), (.605, -.018))]
    m.add(p, [[0, 3, 4, 1], [0, 2, 5, 3], [1, 4, 5, 2]], HOT, 1)
m.build('Blade')

m = Shape()
tongue(m, (0, 0, 0), .11, .46, (0, 0), FIRE, random.Random(3))
m.build('Flame')

# ---------------------------------------------------------------- small pieces, thrown in many

m = Shape()
stone(m, random.Random(6), (0, 0, 0), (.5, .36, .30), STONE2, 0, 11)
m.build('Debris')
m = Shape()
sliver(m, (0, 0, -.5), (0, 0, .5), .10, FIRE)
m.build('Ember')
m = Shape()
sliver(m, (0, 0, -.5), (0, 0, .5), .10, AMBER)
m.build('Spark')
for name, color in (('Smoke', SOOT), ('Dust', DUST)):
    m = Shape()
    ball(m, (0, 0, 0), (.5, .5, .5), color, SMOKE, 2)
    m.build(name)

bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
