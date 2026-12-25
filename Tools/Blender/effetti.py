"""Shapes of the ability effects, in the style of the characters: dark, worn, with thin lines of light.

Meshes are 1 m wide and stand on the ground (z up, -y forward). The shader Arena/Effect reads:
  color      flat color; alpha 1 is light, 0 is lit by the sun
  uv.y       what it is made of: 0 solid, 0.5 smoke, 1 fire, 1.7 water, 1.9 skin of a bubble, from 2 wind
  uv.x       solid: how much light comes out of the cracks; smoke and fire: 0 at the root, 1 at the tip
For fire, alpha says where it burns to: 0 upwards, 1 backwards (projectiles).
Wind is a band of threads that run along it. uv.x goes from its tail to its head, alpha from one border to the other,
and uv.y - 2 is how many metres of threads there are. The part after the comma, in 64ths, makes each band different.
Water is a closed shape. uv.x is where there is foam, alpha where it flows to: 0 downwards, 1 backwards.

  blender -b --factory-startup -P Tools/Blender/effetti.py -- ArtSource/Blender/VFX_Forme_v004.blend
  blender -b ArtSource/Blender/VFX_Forme_v004.blend -P Tools/Blender/arena_pipeline.py -- export

The shapes of Aria and Acqua have their own files: same commands with VFX_FormeAria_v002.blend and VFX_FormeAcqua_v001.blend.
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
# Air has no colour of its own: white threads, and the dust and the dry leaves that it carries. Blue, yellow, violet and green belong to other elements.
WIND, GUST, SAND = (.97, .96, .92), (.80, .78, .72), (.72, .67, .57)
LEAVES = ((.70, .46, .18), (.50, .35, .17), (.52, .49, .44))
# Water is blue and turquoise, never grey, so it cannot be taken for air.
WATER, AQUA, DEEP = (.10, .52, .92), (.14, .74, .94), (.05, .30, .74)
SOLID, SMOKE, BURN, LIQUID, SKIN, AIR = 0.0, .5, 1.0, 1.7, 1.9, 2.0
OWN_FILES = {'FormeAria': {'AirBolt', 'AirBlade', 'AirCone', 'AirRing', 'Updraft', 'Tornado', 'AirBubble', 'Whirl', 'AirBlast', 'BurstAir', 'AirAnklet', 'AirGather', 'AirDash', 'Wisp', 'Leaf', 'Puff'},
             'FormeAcqua': {'WaterBolt', 'WaterBurst', 'WaterCrown', 'WaterWhip', 'WaterRing', 'WaterColumn', 'WaterWhirl', 'WaterWave', 'WaterSurge', 'WaterRope', 'WaterBubble', 'WaterGather', 'WaterTrail', 'WaterDrips', 'Drop', 'Foam'}}


class Shape:
    def __init__(self):
        self.points, self.faces, self.colors, self.heights, self.kinds, self.across = [], [], [], [], [], {}

    def add(self, points, faces, color, glow=0, kind=SOLID, height=0.0):
        """Height is one number, or one for each point."""
        first = len(self.points)
        if kind == LIQUID:                                 # closed: the faces must look outwards, for the ink around it
            corners = [Vector(p) for p in points]
            if sum(corners[f[0]].dot(corners[f[i]].cross(corners[f[i + 1]])) for f in faces for i in range(1, len(f) - 1)) < 0:
                faces = [f[::-1] for f in faces]
        self.points += [tuple(p) for p in points]
        self.heights += list(height) if isinstance(height, (list, tuple)) else [height] * len(points)
        for i, face in enumerate(faces):
            self.faces.append([first + k for k in face])
            self.colors.append((*(color[i] if isinstance(color, list) else color), glow))
            self.kinds.append(kind)

    def build(self, name):
        file = next((f for f, names in OWN_FILES.items() if name in names), 'Forme')
        if not os.path.basename(OUT).startswith(f'VFX_{file}_'):
            return
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.points, [], self.faces)
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, mesh))
        colors = mesh.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        uv = mesh.uv_layers.new(name='UVMap')
        for polygon, color, kind in zip(mesh.polygons, self.colors, self.kinds):
            for loop in polygon.loop_indices:
                point = mesh.loops[loop].vertex_index
                colors.data[loop].color_srgb = (*color[:3], self.across.get(point, color[3]))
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

m, q = Shape(), random.Random(31)                           # a wall of rock 1 m long, wide and high: +x is the face with the teeth
y = -.5
while y < .47:                                              # slabs of different width, each one cut at an angle
    w, h, d = q.uniform(.10, .19), q.uniform(.72, .98), q.uniform(.12, .30)
    a, b, tilt = y, min(.5, y + w), q.uniform(-.10, .10)
    hull(m, [(x + push, v, z) for z, push, k in ((-.04, .06, 0), (h * .55, 0, .006), (h + tilt, -.10, .022)) for x, v in ((-.42, a + k), (-.42, b - k), (d, a + k + .012), (d * .8, b - k))], q.choice((STONE2, STONE, STONE3)), 0, .9)
    y = b - .004
for i in range(15):                                         # long broken teeth, that point at the other wall
    y, z, r = -.45 + i * .9 / 14 + q.uniform(-.02, .02), q.uniform(.10, .80), q.uniform(.7, 1.3)
    tip = (q.uniform(.38, .5), y + q.uniform(-.02, .02), z + q.uniform(.02, .12))
    hull(m, [(.08, y + math.cos(k) * .034 * r, z + math.sin(k) * .085 * r) for k in (.3, 1.5, 2.6, 3.9, 5.2)] + [tip, (tip[0] - .08, tip[1] + .012, tip[2] - .03)], q.choice((STONE, STONE2, STONE3)), 0, .7)
for i in range(11):                                         # broken ground at its foot
    y = -.48 + i * .096
    for s in (-1, 1):
        stone(m, q, (s * q.uniform(.30, .44), y, .02), (.12, .035, q.uniform(.04, .10)), STONE3, 0, 9)
m.build('RockWall')

m, q = Shape(), random.Random(33)                           # ground lifted from below, metres in height
for i in range(7):
    a = i * TURN / 7 + q.uniform(-.25, .25)
    slab(m, q, (math.cos(a) * .24, math.sin(a) * .24, -.06), .30, .07, q.uniform(.26, .40), (math.cos(a) * -.05, math.sin(a) * -.05, 0), a + math.pi / 2, (STONE2, STONE3, STONE)[i % 3], .9)
for i in range(9):
    a = q.uniform(0, TURN)
    stone(m, q, (math.cos(a) * q.uniform(.34, .48), math.sin(a) * q.uniform(.34, .48), .02), (.05, .05, .06), STONE3, 0, 8)
stone(m, q, (0, 0, .02), (.24, .24, .20), STONE3, 1, 12)
m.build('Mound')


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

m, q = Shape(), random.Random(41)                           # what a dash leaves: low flames on burnt ground
for r, color, z in ((.46, SOOT, .006), (.30, INK, .010)):
    flat(m, [(math.cos(i * TURN / 14) * r * q.uniform(.82, 1.05), math.sin(i * TURN / 14) * r * q.uniform(.82, 1.05)) for i in range(14)], color, z, 0)
for i in range(6):
    a = i * TURN / 6 + q.uniform(-.3, .3)
    tongue(m, (math.cos(a) * .27, math.sin(a) * .27, -.04), q.uniform(.11, .15), q.uniform(.45, .75), (0, 0), FIRE, q, 8, 5)
tongue(m, (0, 0, -.04), .17, .95, (0, 0), HOT, q, 8, 5)
m.build('TrailFlames')

m, q = Shape(), random.Random(43)                           # solar wave: a crest of fire that bends outwards
sides, rings = 32, 6
for turn, height, color in ((0, 1, FIRE), (.08, .62, HOT)):
    points, heights = [], []
    for k in range(rings + 1):
        t = k / rings
        for i in range(sides):
            a = i * TURN / sides + turn
            r = .32 + .19 * t ** 1.8 - .05 * math.sin(t * math.pi)
            z = height * (.88 + .12 * math.sin(i * TURN / 8 + 1) + .08 * math.sin(i * TURN / 5)) * math.sin(t * math.pi * .56) - .04
            points.append((math.cos(a) * r, math.sin(a) * r, z))
            heights.append(t * .9)
    m.add(points, [[k * sides + i, k * sides + (i + 1) % sides, (k + 1) * sides + (i + 1) % sides, (k + 1) * sides + i] for k in range(rings) for i in range(sides)], color, 0, BURN, heights)
arc(m, .30, .335, 0, TURN, HOT)
m.build('SolarWave')

m, q = Shape(), random.Random(47)                           # loops of plasma that rise from the ring and fall back on it
sides, steps = 5, 10
for i in range(7):
    a0 = i * TURN / 7 + q.uniform(-.12, .12)
    a1, high = a0 + q.uniform(.55, .85), q.uniform(1.1, 2.1)
    for width, color in ((.040, FIRE), (.016, HOT)):
        points, heights = [], []
        for k in range(steps + 1):
            t = k / steps
            def place(t):
                a, r = a0 + (a1 - a0) * t, .40 + .10 * math.sin(t * math.pi)
                return Vector((math.cos(a) * r, math.sin(a) * r, high * math.sin(t * math.pi) ** .8 - .05 if 0 < t < 1 else -.05))
            p, d = place(t), (place(min(1, t + .03)) - place(max(0, t - .03))).normalized()
            s = d.cross(Vector((math.cos((a0 + a1) / 2), math.sin((a0 + a1) / 2), 0))).normalized()
            u = d.cross(s)
            for j in range(sides):
                b = j * TURN / sides
                # The game stretches the width and not the height, so along z it is thicker.
                v = (s * math.cos(b) + u * math.sin(b)) * width * (1.3 - .5 * math.sin(t * math.pi))
                points.append(p + Vector((v.x, v.y, v.z * 3)))
                heights.append(.12 + .28 * math.sin(t * math.pi))
        m.add(points, [[k * sides + j, k * sides + (j + 1) % sides, (k + 1) * sides + (j + 1) % sides, (k + 1) * sides + j] for k in range(steps) for j in range(sides)], color, 0, BURN, heights)
m.build('Prominences')

m, q = Shape(), random.Random(53)                           # comet: a shell of fire around who dives, open behind
sides, rings = 16, 14
for scale, color, back in ((1, FIRE, 0), (.72, HOT, .05)):
    points, heights = [], []
    for k in range(rings + 1):
        t = k / rings
        r = .46 * scale * min(1, math.sin(min(1, t * 2.6 + .10) * math.pi / 2)) * (1 - t * .92) ** .55
        for i in range(sides):
            a = i * TURN / sides
            wave = 1 + .10 * math.sin(3 * a + t * 9)
            points.append((math.cos(a + t * .9) * r * wave, -.52 + back + t * 2.5 * scale ** .5, math.sin(a + t * .9) * r * wave))
            heights.append(t * .95)
    m.add(points, [[k * sides + i, (k + 1) * sides + i, (k + 1) * sides + (i + 1) % sides, k * sides + (i + 1) % sides] for k in range(rings) for i in range(sides)], color, 1, BURN, heights)
for i in range(9):
    a, y = i * TURN / 9, q.uniform(-.1, .5)
    sliver(m, (math.cos(a) * .5, y, math.sin(a) * .5), (math.cos(a) * .42, y + q.uniform(.6, 1.1), math.sin(a) * .42), .016, (HOT, FIRE, EMBER)[i % 3])
m.build('Comet')

m, q = Shape(), random.Random(59)                           # flames that turn around who gathers them, on the plane of the ground
sides, steps = 6, 11
for i in range(3):
    a0 = i * TURN / 3
    points, heights = [], []
    for k in range(steps + 1):
        t = k / steps
        a, r, w = a0 - t * 2.0, .46 - .10 * t, .105 * math.sin(min(1, t * 4 + .1) * math.pi / 2) * (1 - t) ** .6 + .004
        p = Vector((math.cos(a) * r, math.sin(a) * r, .10 * math.sin(a0 * 2 + t * 3)))
        out = Vector((math.cos(a), math.sin(a), 0))
        for j in range(sides):
            b = j * TURN / sides
            points.append(p + out * math.cos(b) * w + Vector((0, 0, math.sin(b) * w)))
            heights.append(t * .8)
    m.add(points, [[k * sides + j, k * sides + (j + 1) % sides, (k + 1) * sides + (j + 1) % sides, (k + 1) * sides + j] for k in range(steps) for j in range(sides)], FIRE if i else HOT, 0, BURN, heights)
m.build('Swirl')

# ---------------------------------------------------------------- Aria

def band(shape, q, place, width, color, metres, facing, steps=14, cup=.12, ends=.45):
    """Wind along a curve: place(t), from the tail at 0 to the head at 1. Facing(t) is what the band shows its side to."""
    kind = AIR + max(1, round(metres)) + q.randrange(1, 63) / 64
    first, points, heights = len(shape.points), [], []
    for k in range(steps + 1):
        t = k / steps
        d = (Vector(place(min(1, t + .02))) - Vector(place(max(0, t - .02)))).normalized()
        n = Vector(facing(t)).normalized()
        s = d.cross(n).normalized()
        w = width * max(.05, math.sin(math.pi * (.08 + .88 * t)) ** ends) / 2
        for side in (-1, 0, 1):
            points.append(Vector(place(t)) + s * side * w + n * (cup * w if side == 0 else 0))
            heights.append(t)
            shape.across[first + len(points) - 1] = (side + 1) / 2
    shape.add(points, [[k * 3 + j, k * 3 + j + 1, (k + 1) * 3 + j + 1, (k + 1) * 3 + j] for k in range(steps) for j in range(2)], color, 0, kind, heights)


def turning(a0, turns, radius, height):
    """A curve that turns around the vertical, and what it faces. Radius and height are functions of t."""
    place = lambda t: Vector((math.cos(a0 + turns * TURN * t) * radius(t), math.sin(a0 + turns * TURN * t) * radius(t), height(t)))
    return place, lambda t: Vector((math.cos(a0 + turns * TURN * t), math.sin(a0 + turns * TURN * t), .15))


def screw(a0, turns, radius, y):
    """The same around the direction of a projectile, that flies towards -y."""
    place = lambda t: Vector((math.cos(a0 + turns * TURN * t) * radius(t), y(t), math.sin(a0 + turns * TURN * t) * radius(t)))
    return place, lambda t: Vector((math.cos(a0 + turns * TURN * t), 0, math.sin(a0 + turns * TURN * t)))


def leaf(shape, q, at, size):
    """Bent along the middle, so it takes light on one half."""
    turn = Matrix.Rotation(q.uniform(0, TURN), 3, 'X') @ Matrix.Rotation(q.uniform(0, TURN), 3, 'Z')
    points = [(0, -.5, .06), (.20, -.10, .10), (.14, .22, .05), (0, .5, 0), (-.14, .22, .05), (-.20, -.10, .10), (0, 0, -.03)]
    shape.add([Vector(at) + turn @ Vector(p) * size for p in points], [[i, (i + 1) % 6, 6] for i in range(6)], q.choice(LEAVES))


def dust(shape, q, count, radius, size, height, lift=.10):
    """Dust that the wind takes from the ground."""
    for i in range(count):
        a, r = (i + q.uniform(-.3, .3)) * TURN / count, radius * q.uniform(.85, 1.1)
        ball(shape, (math.cos(a) * r, math.sin(a) * r, lift), (size, size, height * q.uniform(.7, 1.3)), SAND, SMOKE, 2, .5)


m, q = Shape(), random.Random(81)                           # punch of air: pressed in front, open and torn behind
for i in range(6):                                          # the cap, that closes in a point
    a = i * TURN / 6
    out = Vector((math.cos(a), 0, math.sin(a)))
    band(m, q, lambda t: out * .44 * math.cos(t * math.pi / 2) ** .8 + Vector((0, .55 - 1.15 * math.sin(t * math.pi / 2), 0)), .42, WIND if i % 2 else GUST, 1, lambda t: out + Vector((0, -t, 0)), 9)
for i in range(4):                                          # threads that turn around it and stay behind
    place, facing = screw(i * TURN / 4 + .4, -.85, lambda t: .20 + .36 * math.sin(t * math.pi), lambda t: 2.1 - 2.4 * t)
    band(m, q, place, .20, (WIND, GUST)[i % 2], 3, facing, 14)
ball(m, (0, -.25, 0), (.20, .26, .20), WIND, SMOKE, 2, None, 1)
m.build('AirBolt')

m, q = Shape(), random.Random(82)                           # sharp crescent, that flies forward and tears behind
def crescent(wide, deep, at, width, color, z=0.0, lean=0.0):
    a = math.radians(78)
    band(m, q, lambda t: (math.sin(-a + 2 * a * t) * wide, at - math.cos(-a + 2 * a * t) * deep, z), width, color, 2, lambda t: (0, lean, 1), 18, .2, .8)
for k, (wide, deep, at, width) in enumerate(((.54, .48, .18, .22), (.50, .36, .28, .20), (.43, .26, .40, .16), (.33, .17, .52, .12))):
    crescent(wide, deep, at, width, (WIND, GUST)[k % 2], .02 * k, .5 * (-1) ** k)
crescent(.55, .47, .15, .26, WIND, 0, 3.0)
for i in range(20):                                         # the edge that cuts: a thin solid line
    a0, a1 = (math.radians(-74 + 148 * (i + k) / 20) for k in (0, 1))
    w0, w1 = (.020 * math.cos(a) + .001 for a in (a0, a1))
    p = [(math.sin(a) * r, .18 - math.cos(a) * (r - .06), z) for a, w in ((a0, w0), (a1, w1)) for r, z in ((.56, 0), (.56 - w * 2, w * .6), (.56 - w * 2, -w * .6))]
    m.add(p, [[0, 3, 4, 1], [0, 2, 5, 3], [1, 4, 5, 2]], WIND, 1)
for i in range(6):
    x = -.40 + i * .16
    band(m, q, lambda t: (x * (1 - .25 * t), .95 - .75 * t - .25 * math.cos(x * 3), .05 * (-1) ** i), .07, GUST, 1, lambda t: (0, 0, 1), 6)
m.build('AirBlade')

m, q = Shape(), random.Random(83)                           # slash in a cone: from the origin, 1 m long and 1 m wide at the end
for k, (r, w, z, tilt) in enumerate(((.30, .55, .95, .10), (.48, .75, 1.25, -.22), (.66, .85, .85, .30), (.84, 1.05, 1.20, -.12), (.98, 1.15, .90, .20))):
    # The width grows with the distance, like the ground it hits. Each front passes the other way.
    s = (-1) ** k
    band(m, q, lambda t: (s * (2 * t - 1) * .52 * r, -r * (1 - .20 * (2 * t - 1) ** 2), z + tilt * (2 * t - 1)), w, (WIND, GUST)[k % 2], 3 + k, lambda t: (0, -1, 0), 16, .0, .7)
for i in range(14):                                         # the push, that runs from the hand to the end
    x, z0 = -.47 + .94 * (i + q.uniform(0, .9)) / 14, q.uniform(.25, 1.7)
    y0, y1 = q.uniform(.05, .35), q.uniform(.75, 1.05)
    band(m, q, lambda t: (x * (y0 + (y1 - y0) * t), -(y0 + (y1 - y0) * t), 1.1 + (z0 - 1.1) * (y0 + (y1 - y0) * t)), .11, (WIND, GUST, SAND)[i % 3], 5, lambda t: (0, 0, 1) if i % 2 else (1, 0, 0), 8)
for i in range(7):                                          # dust on the ground, along the cone
    y, x = q.uniform(.35, .95), q.uniform(-.4, .4)
    ball(m, (x * y, -y, .10), (.032, .026, .20), SAND, SMOKE, 2, .5)
for i in range(8):
    y = q.uniform(.35, .95)
    first = len(m.points)
    leaf(m, q, (0, 0, 0), .16)
    # The game makes the cone long and wide: here the leaves are pressed, so there they are right.
    for n in range(first, len(m.points)):
        v = m.points[n]
        m.points[n] = (v[0] * .12 + q.uniform(-.0001, .0001) + (i / 7 - .5) * .9 * y, v[1] * .09 - y, v[2] + .4 + (i * .37) % 1.3)
m.build('AirCone')

m, q = Shape(), random.Random(84)                           # signal on the ground: a border and arms that turn, with ink below to read on pale stone
for i in range(3):
    a = i * TURN / 3
    arc(m, .468, .5, a - .03, a + 1.63, INK, .010, None, 0)
    arc(m, .476, .493, a, a + 1.6, WIND, .020)
    for width, color, z, glow in ((.024, INK, .012, 0), (.012, WIND, .022, 1)):
        for k in range(10):                                 # an arm, in short pieces
            t0, t1 = k / 10, (k + 1) / 10
            p = [(math.cos(a + t * 2.4) * (.44 - .32 * t + d), math.sin(a + t * 2.4) * (.44 - .32 * t + d)) for t, d in ((t0, -width * (1 - t0)), (t0, width * (1 - t0) + .001), (t1, width * (1 - t1) + .001), (t1, -width * (1 - t1)))]
            flat(m, p, color, z, glow)
for i in range(6):                                          # and a breath of air that already turns over it
    place, facing = turning(i * TURN / 6, .30, lambda t: .47 - .12 * t, lambda t: .05 + .22 * t)
    band(m, q, place, .16, (WIND, GUST)[i % 2], 2, facing, 8)
m.build('AirRing')

m, q = Shape(), random.Random(85)                           # current that rises, metres in height
for i in range(7):                                          # the wall
    h = q.uniform(2.7, 3.9)
    place, facing = turning(i * TURN / 7, q.uniform(.45, .7), lambda t: .46 - .16 * t + .10 * t * t, lambda t: h * t ** .9)
    band(m, q, place, .42, (WIND, GUST)[i % 2], 5, facing, 16)
for i in range(5):                                          # the jet in the middle
    h = q.uniform(3.2, 4.3)
    place, facing = turning(i * TURN / 5 + .3, .55, lambda t: .17 - .08 * t, lambda t: h * t)
    band(m, q, place, .26, WIND, 6, facing, 12)
dust(m, q, 11, .43, .075, .30)
for i in range(11):
    a, r = q.uniform(0, TURN), q.uniform(.15, .45)
    leaf(m, q, (math.cos(a) * r, math.sin(a) * r, q.uniform(.4, 3.2)), .13)
m.build('Updraft')

m, q = Shape(), random.Random(86)                           # tornado: a funnel 7 m high, open enough to see who is inside
def funnel(t):
    return .085 + .10 * t + .32 * t ** 1.9
for i in range(16):
    z0 = (i // 2) / 8 * .86
    span, sway = q.uniform(.12, .20), q.uniform(0, TURN)
    place, facing = turning(i * 2.4, q.uniform(.55, .85), lambda t: funnel(z0 + span * t) * (1 + .05 * math.sin(sway + 5 * t)), lambda t: 7 * (z0 + span * t) + .10)
    band(m, q, place, .42 + .55 * z0, (WIND, GUST, WIND, SAND)[i % 4], 5 + 8 * z0, facing, 18, .06)
for i in range(6):                                          # its heart, darker and faster
    z0 = i / 6 * .8
    place, facing = turning(i * 1.9, 1.1, lambda t: funnel(z0 + .24 * t) * .52, lambda t: 7 * (z0 + .24 * t) + .1)
    band(m, q, place, .34, SAND, 6, facing, 16)
for i in range(5):                                          # the wind that it calls, low on the ground
    place, facing = turning(i * TURN / 5, .42, lambda t: .50 - .30 * t, lambda t: .12 + .30 * t * t)
    band(m, q, place, .30, (GUST, WIND)[i % 2], 5, facing, 12)
dust(m, q, 9, .17, .052, .42, .22)
dust(m, q, 11, .36, .036, .20, .10)
for i in range(22):
    t = q.uniform(.03, .95)
    a, r = q.uniform(0, TURN), funnel(t) * q.uniform(.9, 1.15)
    first = len(m.points)
    leaf(m, q, (0, 0, 0), q.uniform(.28, .46))
    for n in range(first, len(m.points)):                   # the game makes it 8 m wide
        v = m.points[n]
        m.points[n] = (v[0] / 8 + math.cos(a) * r, v[1] / 8 + math.sin(a) * r, v[2] + 7 * t)
m.build('Tornado')

m, q = Shape(), random.Random(87)                           # bubble 1 m wide and 2.6 m high: currents that turn around, with holes to see through
for i in range(9):
    turn = Matrix.Rotation(i * TURN / 9 * 2, 3, 'Z') @ Matrix.Rotation(.35 + 1.05 * (i % 3) / 2, 3, 'X')
    def around(t, turn=turn, i=i, k=1.0):
        v = turn @ Vector((math.cos(TURN * .55 * t + i), math.sin(TURN * .55 * t + i), 0)) * k
        return Vector((v.x * .5, v.y * .5, 1 + v.z * 1.4))
    band(m, q, around, .20 if i % 3 else .30, (WIND, GUST)[i % 2], 4, lambda t: around(t) - Vector((0, 0, 1)), 18)
for i in range(4):
    place, facing = turning(i * TURN / 4, .30, lambda t: .50 - .03 * t, lambda t: .04 + .20 * t)
    band(m, q, place, .22, GUST, 2, facing, 10)
for i in range(6):
    v = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, .7))).normalized()
    leaf(m, q, (v.x * .5, v.y * .5, 1 + v.z * 1.4), .06)
m.build('AirBubble')

m, q = Shape(), random.Random(88)                           # low whirlpool, 1 m high, that draws to an empty middle: the eye
for i in range(9):
    high = q.uniform(.45, .95)
    place, facing = turning(i * TURN / 9, q.uniform(.5, .7), lambda t: .50 - .36 * t, lambda t: .06 + high * t ** 1.6)
    band(m, q, place, .24, (WIND, GUST, WIND, SAND)[i % 4], 5, facing, 16)
for i in range(6):                                          # flat on the ground
    place = turning(i * TURN / 6 + .3, .55, lambda t: .49 - .33 * t, lambda t: .05)[0]
    band(m, q, place, .10, (GUST, WIND)[i % 2], 4, lambda t: (0, 0, 1), 14)
arc(m, .122, .150, 0, TURN, INK, .012, None, 0)
arc(m, .130, .142, 0, TURN, WIND, .030)
dust(m, q, 11, .44, .036, .16, .08)
for i in range(8):
    a, r = q.uniform(0, TURN), q.uniform(.2, .48)
    leaf(m, q, (math.cos(a) * r, math.sin(a) * r, q.uniform(.15, .8)), .045)
m.build('Whirl')

m, q = Shape(), random.Random(89)                           # blast: the whirlpool opens at once, metres in height
for i in range(12):
    a, h, far = i * TURN / 12, q.uniform(1.4, 2.5), q.uniform(.40, .52)
    place, facing = turning(a, .12, lambda t: .10 + (far - .10) * t, lambda t: .1 + h * math.sin(t * 1.9))
    band(m, q, place, .34, (WIND, GUST)[i % 2], 4, facing, 10)
for i in range(4):                                          # column in the middle
    place, facing = turning(i * TURN / 4, .4, lambda t: .10 + .05 * t, lambda t: 3.4 * t)
    band(m, q, place, .40, WIND, 5, facing, 12)
for i in range(6):                                          # wave on the ground
    place, facing = turning(i * TURN / 6, .22, lambda t: .50, lambda t: .16)
    band(m, q, place, .34, GUST, 3, facing, 10)
dust(m, q, 11, .40, .065, .34, .2)
for i in range(9):
    a, r = q.uniform(0, TURN), q.uniform(.25, .5)
    leaf(m, q, (math.cos(a) * r, math.sin(a) * r, q.uniform(.6, 2.4)), .08)
m.build('AirBlast')

m, q = Shape(), random.Random(90)                           # where a hit lands: threads that open in every direction, no splinters
for i in range(13):
    d = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, 1))).normalized()
    side, far = d.orthogonal().normalized(), q.uniform(.45, .68)
    band(m, q, lambda t: d * (.08 + (far - .08) * t) + side * .16 * math.sin(t * 2.2), .13, (WIND, GUST)[i % 2], 1, lambda t: side, 7)
for i in range(3):                                          # and a ring that opens
    a = i * TURN / 3
    band(m, q, lambda t: (math.cos(a + t * 2.3) * .44, 0, math.sin(a + t * 2.3) * .44), .16, WIND, 2, lambda t: (math.cos(a + t * 2.3), .8, math.sin(a + t * 2.3)), 10)
ball(m, (0, 0, 0), (.26, .26, .26), SAND, SMOKE)
m.build('BurstAir')

m, q = Shape(), random.Random(91)                           # around who is in the air
for i in range(4):
    place, facing = turning(i * TURN / 4, .55, lambda t: .28 + .18 * t, lambda t: -.10 + .55 * t)
    band(m, q, place, .15, (WIND, GUST)[i % 2], 2, facing, 12)
for i in range(3):
    leaf(m, q, (math.cos(i * 2.1) * .42, math.sin(i * 2.1) * .42, .1 + .15 * i), .07)
m.build('AirAnklet')

m, q = Shape(), random.Random(92)                           # air drawn to who prepares a move, 1 m around the chest
for i in range(8):
    turn = Matrix.Rotation(i * TURN / 8, 3, 'Z') @ Matrix.Rotation(q.uniform(-.7, .7), 3, 'X')
    def drawn(t, turn=turn):
        r = .62 - .40 * t
        return turn @ Vector((math.cos(2.4 * t) * r, math.sin(2.4 * t) * r, 0))
    band(m, q, drawn, .13, (WIND, GUST)[i % 2], 2, lambda t: turn @ Vector((0, 0, 1)) + drawn(t), 10)
m.build('AirGather')

m, q = Shape(), random.Random(93)                           # what a dash leaves: air that still runs that way, metres in height
for i in range(7):
    x, z = -.42 + .84 * ((i * .382) % 1), .25 + i * .24
    bend = q.uniform(-.10, .10)
    band(m, q, lambda t: (x + bend * math.sin(t * 3), 1.05 - 2.1 * t, z + .08 * math.sin(t * 4 + i)), .20, (WIND, GUST)[i % 2], 2, lambda t: (x, 0, .25), 8)
m.build('AirDash')

# ---------------------------------------------------------------- Acqua

def smooth(knots, t):
    """A soft curve through some points."""
    t = max(0, min(1, t)) * (len(knots) - 1)
    i = min(int(t), len(knots) - 2)
    t -= i
    a, b, c, d = (Vector(knots[max(0, min(len(knots) - 1, k))]) for k in (i - 1, i, i + 1, i + 2))
    return (b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * t * t + (b * 3 - a - c * 3 + d) * t ** 3) * .5


def stream(shape, place, radius, color, foam=lambda t: 0, backwards=1.0, steps=16, sides=8, metres=(1, 1, 1), thin=1.0, closed=False, up=(0, 0, 1), kind=LIQUID):
    """A closed jet along place(t). Radius is in metres, and metres says how much the game stretches the shape on each axis.
    Thin is the thickness along up, with 1 for a round jet."""
    place3 = lambda t: Vector(p * m for p, m in zip(place(t % 1 if closed else max(0, min(1, t))), metres))
    points, heights = [], []
    count = steps if closed else steps + 1
    for k in range(count):
        t = k / steps
        a, b = (t - .01, t + .01) if closed else (max(0, t - .01), min(1, t + .01))
        d = (place3(b) - place3(a)).normalized()
        s = d.cross(Vector(up)).normalized()
        n = s.cross(d)
        for i in range(sides):
            c = i * TURN / sides
            p = place3(t) + (s * math.cos(c) + n * math.sin(c) * thin) * max(.004, radius(t))
            points.append([v / m for v, m in zip(p, metres)])
            heights.append(foam(t))
    faces = [[k * sides + i, (k + 1) % count * sides + i, (k + 1) % count * sides + (i + 1) % sides, k * sides + (i + 1) % sides] for k in range(steps) for i in range(sides)]
    if not closed:
        faces += [list(range(sides)), [steps * sides + i for i in range(sides)][::-1]]
    shape.add(points, faces, color, backwards, kind, heights)


def turned(shape, profile, color, foam, backwards=0.0, sides=24, wobble=lambda a, t: 1, axis='z', loop=False):
    """A shape turned around z, or around the direction of a projectile. Profile is a list of (radius, height)."""
    points, heights = [], []
    for k, (r, h) in enumerate(profile):
        t = k / (len(profile) - 1)
        for i in range(sides):
            a = i * TURN / sides
            w = r * wobble(a, t)
            x, y = math.cos(a) * w, math.sin(a) * w
            points.append((x, y, h) if axis == 'z' else (x, h, y))
            heights.append(foam(a, t))
    n = len(profile)
    faces = [[k * sides + i, k * sides + (i + 1) % sides, (k + 1) % n * sides + (i + 1) % sides, (k + 1) % n * sides + i] for k in range(n if loop else n - 1) for i in range(sides)]
    if not loop:
        faces += [list(range(sides))[::-1], [(n - 1) * sides + i for i in range(sides)]]
    shape.add(points, faces if axis == 'z' else [f[::-1] for f in faces], color, backwards, LIQUID, heights)


def drop(shape, at, size, color, foam=0.0, direction=(0, 0, 1), backwards=0.0, long=1.0, sides=6):
    """Round in front and pointed behind: direction is where the point is."""
    d = Vector(direction).normalized()
    s = d.orthogonal().normalized()
    u = d.cross(s)
    points, heights = [Vector(at) - d * size], [foam]
    for t in (.12, .32, .55, .78):
        r = size * math.sin(math.pi * t ** .72) * .92
        for i in range(sides):
            a = i * TURN / sides
            points.append(Vector(at) + d * size * (-1 + t * (2.1 + long)) + (s * math.cos(a) + u * math.sin(a)) * r)
            heights.append(foam)
    points.append(Vector(at) + d * size * (1.1 + long))
    heights.append(foam)
    faces = [[0, 1 + (i + 1) % sides, 1 + i] for i in range(sides)]
    faces += [[1 + k * sides + i, 1 + k * sides + (i + 1) % sides, 1 + (k + 1) * sides + (i + 1) % sides, 1 + (k + 1) * sides + i] for k in range(3) for i in range(sides)]
    faces += [[1 + 3 * sides + i, 1 + 3 * sides + (i + 1) % sides, len(points) - 1] for i in range(sides)]
    shape.add(points, faces, color, backwards, LIQUID, heights)


m, q = Shape(), random.Random(101)                          # jet under pressure: a full head, a twisted tail that breaks into drops
turned(m, [(.40 * math.sin(min(1, t * 2.9 + .09) * math.pi / 2) * (1 - t) ** .62 + .012, -.55 + 2.35 * t) for t in (i / 16 for i in range(17))], WATER,
       lambda a, t: .75 * t ** 1.4 + (.16 if t < .1 else 0), 1, 18, lambda a, t: 1 + .15 * math.sin(3 * a + t * 9) * min(1, t * 3), 'y')
for i in range(2):
    place, _ = screw(i * math.pi, -1.1, lambda t: .10 + .36 * math.sin(math.pi * (.12 + .70 * t)), lambda t: 1.9 - 2.0 * t)
    stream(m, place, lambda t: .085 * math.sin(math.pi * (.04 + .92 * t)) ** .7, AQUA, lambda t: .62 * (1 - t), 1, 16, 7, up=(.3, .1, 1))
for i in range(7):
    a = q.uniform(0, TURN)
    drop(m, (math.cos(a) * q.uniform(.10, .34), 1.3 + i * .16, math.sin(a) * q.uniform(.10, .34)), q.uniform(.05, .10), (AQUA, WATER)[i % 2], .1, (0, 1, 0), 1)
m.build('WaterBolt')

m, q = Shape(), random.Random(102)                          # splash: tongues of water that open from the point of the hit
for i in range(12):
    d = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(.25, 1))).normalized()
    side, far, wide = d.orthogonal().normalized() * q.uniform(-.14, .14), q.uniform(.34, .54), q.uniform(.075, .12)
    stream(m, lambda t: d * far * (.05 + .95 * t) + side * math.sin(t * math.pi) - Vector((0, 0, .10 * t * t)), lambda t: wide * (.85 - .62 * t + .55 * math.exp(-((t - .92) / .10) ** 2)), (WATER, AQUA, DEEP)[i % 3],
           lambda t: .15 + .75 * t ** 2, 0, 6, 5, up=(.31, .47, .83))
for i in range(9):
    d = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, 1))).normalized()
    drop(m, d * q.uniform(.50, .66), q.uniform(.025, .05), AQUA, .3, -d, 0)
m.build('WaterBurst')


def crown(shape, r0, r1, height, lobes, thick, color, phase=0.0):
    """The wall of a splash, thick at the foot and with fingers at the top. Height is in metres."""
    outside = [(t, r0 + (r1 - r0) * t ** 1.7) for t in (i / 5 for i in range(6))]
    profile = [(r + thick * (1 - t * .75), t * height) for t, r in outside] + [(r - thick * (1 - t * .75) * .5, t * height) for t, r in outside[::-1]]
    ts = [t for t, _ in outside] + [t for t, _ in outside[::-1]]
    points, heights, sides = [], [], lobes * 4
    for (r, h), t in zip(profile, ts):
        for i in range(sides):
            a = i * TURN / sides
            finger = (.5 + .5 * math.cos(a * lobes + phase)) ** 1.6 * (.8 + .2 * math.sin(a * 3 + phase))
            w = r * (1 + .05 * finger * t)
            points.append((math.cos(a) * w, math.sin(a) * w, h * (.50 + .62 * finger * t + .10 * (1 - t))))
            heights.append(.12 + .72 * t ** 2 * (.55 + .45 * finger) + (.45 if t == 0 else 0))
    n = len(profile)
    shape.add(points, [[k * sides + i, k * sides + (i + 1) % sides, (k + 1) % n * sides + (i + 1) % sides, (k + 1) % n * sides + i] for k in range(n) for i in range(sides)], color, 0, LIQUID, heights)


m, q = Shape(), random.Random(103)                          # crown of a column that hits the ground, metres in height
crown(m, .30, .47, 1.35, 9, .045, WATER)
crown(m, .17, .27, 2.1, 5, .045, AQUA, 1.0)
for i in range(12):
    a, r = i * TURN / 12 + q.uniform(-.2, .2), q.uniform(.42, .54)
    first = len(m.points)
    drop(m, (0, 0, 0), q.uniform(.09, .16), AQUA, .3, (0, 0, -1))
    for k in range(first, len(m.points)):                   # the game stretches it on the ground, about five times
        x, y, z = m.points[k]
        m.points[k] = (math.cos(a) * r + x / 5, math.sin(a) * r + y / 5, 1.0 + .75 * ((i * .618) % 1) + z)
m.build('WaterCrown')

m, q = Shape(), random.Random(104)                          # lash: from the hand, wide around the front, with a curled tip
METRES = (7.4, 9.0, 1.0)
lash = [(.02, -.04, 1.25), (.17, -.22, 1.10), (.38, -.52, .85), (.44, -.80, 1.15), (.22, -.96, 1.60), (-.10, -1.0, 1.35), (-.38, -.90, 1.20), (-.49, -.74, 1.40), (-.47, -.60, 1.75)]
stream(m, lambda t: smooth(lash, t), lambda t: .12 + .36 * math.sin(math.pi * min(1, t * 1.05)) ** 1.2 * (1 - .35 * t), WATER, lambda t: .10 + .70 * max(0, t - .45) / .55, 1, 36, 8, METRES)
stream(m, lambda t: smooth(lash, .04 + .90 * t) + Vector((.035 * math.cos(t * 26), .028 * math.cos(t * 26), .30 * math.sin(t * 26))), lambda t: .085 * math.sin(math.pi * (.05 + .9 * t)) ** .5, AQUA, lambda t: .5, 1, 44, 5, METRES)
for k, (r, wide, color, z) in enumerate(((.89, 1.25, AQUA, .62), (.72, 1.25, DEEP, .34))):       # the water it throws from the ground
    at = lambda t: (math.sin(math.radians(27 - 54 * t)) * r * 1.03, -math.cos(math.radians(27 - 54 * t)) * r, z + .10 * math.sin(t * 9 + k))
    stream(m, at, lambda t: wide * math.sin(math.pi * (.03 + .94 * t)) ** .8 * (.55 + .45 * t), color, lambda t: .18 + .42 * t, 1, 22, 10, METRES, .30)
for i in range(16):
    t = (i + .5) / 16
    p = smooth(lash, .35 + .65 * t)
    d = Vector((p.x * METRES[0], p.y * METRES[1], 0)).normalized()
    first = len(m.points)
    drop(m, (0, 0, 0), q.uniform(.05, .13), (AQUA, WATER)[i % 2], .15, -d)
    for k in range(first, len(m.points)):
        v = Vector(m.points[k]) + d * q.uniform(.3, .32) * (1 + i % 3)
        m.points[k] = (p.x + v.x / METRES[0], p.y + v.y / METRES[1], p.z + v.z + .25 * math.sin(i * 2.4))
m.build('WaterWhip')

m, q = Shape(), random.Random(105)                          # signal on the ground: ripples that close, one inside the other
METRES = (5, 5, 1)
for r, w, color in ((.485, .085, AQUA), (.34, .06, WATER), (.17, .05, AQUA)):
    stream(m, lambda t: (math.cos(t * TURN) * r, math.sin(t * TURN) * r, .05), lambda t: w * (1 + .35 * math.sin(t * TURN * 5 + r * 9)), color, lambda t: .34 + .22 * math.sin(t * TURN * 4 + r * 20), 0, 30, 5, METRES, .7, True)
for i in range(6):
    a = i * TURN / 6 + .3
    out = Vector((math.cos(a), math.sin(a), 0))
    stream(m, lambda t: out * (.45 - .09 * t) + Vector((0, 0, .05)), lambda t: .12 * (1 - t) + .01, WATER, lambda t: .2, 0, 4, 6, METRES, .5)
m.build('WaterRing')

m, q = Shape(), random.Random(106)                          # column that hangs from its top, so it grows downwards. Metres in height
HIGH = 7.0
turned(m, [((.40 - .10 * math.sin(math.pi * min(1, t * 1.15)) + .16 * max(0, t - .86) / .14) * (.25 if t == 0 else 1), -HIGH * t) for t in (i / 22 for i in range(23))][::-1], WATER,
       lambda a, t: .62 * max(0, 1 - t * 7) + .75 * max(0, t - .72) / .28 + .06, 0, 24, lambda a, t: 1 + .10 * math.sin(5 * a + t * 5) + .05 * math.sin(9 * a - t * 8))
for i in range(4):                                          # jets that turn around it
    place, _ = turning(i * TURN / 4, .55, lambda t: .40 - .06 * math.sin(math.pi * t), lambda t: -HIGH * (.02 + .97 * t))
    stream(m, place, lambda t: .30 * math.sin(math.pi * (.04 + .90 * t)) ** .6, AQUA if i % 2 else DEEP, lambda t: .15 + .35 * t ** 3, 0, 14, 6, (4.4, 4.4, 1), up=(.2, .1, 0))
m.build('WaterColumn')

m, q = Shape(), random.Random(107)                          # whirl around who heals: three arms that rise, open so the body is seen
METRES = (2.8, 2.8, 1)
for i in range(3):
    place, _ = turning(i * TURN / 3, .62, lambda t: .47 - .10 * t, lambda t: .12 + 1.15 * t ** 1.3)
    stream(m, place, lambda t: .17 * math.sin(math.pi * (.06 + .90 * t)) ** .7 * (1.1 - .5 * t), (WATER, AQUA, WATER)[i], lambda t: .12 + .62 * t ** 3, 1, 18, 7, METRES)
    place, _ = turning(i * TURN / 3 + .9, .45, lambda t: .50, lambda t: .45 + .30 * t)
    stream(m, place, lambda t: .055 * math.sin(math.pi * (.05 + .9 * t)), AQUA, lambda t: .55, 1, 12, 5, METRES)
stream(m, lambda t: (math.cos(t * TURN) * .47, math.sin(t * TURN) * .47, .04), lambda t: .13 * (1 + .3 * math.sin(t * TURN * 6)), DEEP, lambda t: .40 + .25 * math.sin(t * TURN * 6), 1, 36, 6, METRES, .5, True)
m.build('WaterWhirl')


def wave(name, seed, wide, high, deep, slices):
    """A wave that breaks towards -y: 1 m wide and deep for the game, that stretches it, and metres in height."""
    shape, q = Shape(), random.Random(seed)
    outline = [(.50, -.05, .1), (.34, .20, 0), (.17, .58, 0), (.02, .87, .15), (-.13, 1.0, .55), (-.30, .985, .80), (-.42, .86, .95), (-.45, .74, 1.0), (-.36, .79, .70), (-.24, .80, .25), (-.13, .62, 0), (-.10, .38, 0), (-.18, .17, .15), (-.34, .07, .60), (-.50, -.05, .95)]
    rows, points, heights = 28, [], []
    for i in range(slices + 1):
        s = i / slices
        x, edge = s - .5, math.sin(math.pi * min(1, min(s, 1 - s) * 5) / 2)
        k = (.22 + .78 * edge) * (1 + .055 * math.sin(s * wide * 1.9 + 1) + .035 * math.sin(s * wide * 4.7))
        curl = .72 + .28 * edge + .10 * math.sin(s * wide * 2.6 + 2)
        for j in range(rows + 1):
            y, z, foam = smooth(outline, j / rows)
            top = max(0, min(1, (z - .55) / .3))
            y = y * (1 + (curl - 1) * top) - (1 - edge) * -.10 * top
            finger = math.exp(-((j / rows - .50) / .05) ** 2) * (.5 + .5 * math.sin(s * wide * 7.3 + 2 * math.sin(s * wide * 1.7)))
            points.append((x * (.965 + .035 * (1 - max(0, z))), y - .05 * finger, high * (z * k - .13 * finger)))
            heights.append(max(0, min(1, foam + .25 * (1 - edge))))
    n = rows + 1
    faces = [[i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j] for i in range(slices) for j in range(rows)]
    faces += [[i * n + rows, i * n, (i + 1) * n, (i + 1) * n + rows] for i in range(slices)]
    faces += [list(range(n))[::-1], [slices * n + j for j in range(n)]]
    shape.add(points, faces, WATER, .8, LIQUID, heights)
    for i in range(int(wide * 3.2)):                        # drops thrown from the crest
        s = (i + q.uniform(.2, .8)) / (wide * 3.2)
        first = len(shape.points)
        drop(shape, (0, 0, 0), q.uniform(.05, .13) * high ** .5 * .7, AQUA, .45, (0, .8, -.5), .8)
        y, z = q.uniform(-.52, -.30), high * (.92 + q.uniform(-.06, .26)) * (.75 + .25 * math.sin(math.pi * s))
        for k in range(first, len(shape.points)):
            v = shape.points[k]
            shape.points[k] = (s - .5 + v[0] / wide, y + v[1] / deep, z + v[2])
    shape.build(name)


wave('WaterWave', 108, 10, 3.1, 3.2, 44)
wave('WaterSurge', 109, 3, 1.25, 2.0, 20)

m = Shape()                                                 # rope between two fighters: 1 m long, that the game stretches forward
METRES = (1, 9, 1)
stream(m, lambda t: (.03 * math.sin(t * 22), -t, .03 * math.cos(t * 17)), lambda t: .085 + .02 * math.sin(t * 40), WATER, lambda t: .12, 1, 30, 7, METRES)
for i in range(2):
    stream(m, lambda t: (math.cos(t * TURN * 3.5 + i * math.pi) * .15 * math.sin(math.pi * (.03 + .94 * t)) ** .4, -t, math.sin(t * TURN * 3.5 + i * math.pi) * .15 * math.sin(math.pi * (.03 + .94 * t)) ** .4),
           lambda t: .045, AQUA, lambda t: .30 + .25 * i, 1, 44, 5, METRES)
m.build('WaterRope')

m, q = Shape(), random.Random(110)                          # bubble that closes around the enemy: a skin, and two streams that turn on it
ball(m, (0, 0, 0), (.5, .5, .5), AQUA, SKIN, 3, 0)
m.heights = [0.0 for _ in m.heights]
for i, (tilt, w) in enumerate(((.35, .030), (-.75, .022))):
    turn = Matrix.Rotation(tilt, 3, 'X') @ Matrix.Rotation(i * .8, 3, 'Y')
    stream(m, lambda t: turn @ Vector((math.cos(t * TURN * .8) * .492, math.sin(t * TURN * .8) * .492, .05 * math.sin(t * TURN * 2))), lambda t: w * math.sin(math.pi * (.04 + .92 * t)) ** .6, (WATER, AQUA)[i], lambda t: .15 + .5 * t ** 2, 1, 34, 6, up=turn @ Vector((0, 0, 1)))
for i in range(7):
    d = Vector((q.gauss(0, 1), q.gauss(0, 1), q.gauss(0, 1))).normalized() * q.uniform(.28, .42)
    ball(m, d, (.035 + .012 * (i % 3),) * 3, AQUA, SKIN, 1, 0)
m.build('WaterBubble')

m, q = Shape(), random.Random(111)                          # water that gathers in the hands before a strong move
for i in range(4):
    turn = Matrix.Rotation(i * TURN / 4, 3, 'Z') @ Matrix.Rotation(.5 * (-1) ** i, 3, 'X')
    stream(m, lambda t: turn @ Vector((math.cos(t * 3.4) * (.55 - .46 * t), math.sin(t * 3.4) * (.55 - .46 * t), .10 * math.sin(t * 5))), lambda t: .012 + .075 * t ** 1.2, (WATER, AQUA)[i % 2], lambda t: .45 * (1 - t), 1, 16, 7)
drop(m, (0, 0, 0), .13, WATER, .1, (0, 0, 1), 0, .2, 12)
m.build('WaterGather')

m = Shape()                                                 # what a dash leaves: a puddle that is still moving, metres in height
METRES = (1.8, 1.8, 1)
rim = [.40 + .07 * math.sin(i * TURN / 26 * 3 + 1) + .035 * math.sin(i * TURN / 26 * 7) for i in range(26)]
points, heights = [(0, 0, .055)], [0]
for k, (f, z, foam) in enumerate(((.55, .055, .05), (.86, .075, .35), (1.0, .055, .80), (1.06, -.03, .85))):
    points += [(math.cos(i * TURN / 26) * rim[i] * f, math.sin(i * TURN / 26) * rim[i] * f, z) for i in range(26)]
    heights += [foam] * 26
m.add(points, [[0, 1 + i, 1 + (i + 1) % 26] for i in range(26)] + [[1 + k * 26 + i, 1 + (k + 1) * 26 + i, 1 + (k + 1) * 26 + (i + 1) % 26, 1 + k * 26 + (i + 1) % 26] for k in range(3) for i in range(26)], WATER, 1, LIQUID, heights)
for i in range(3):
    a = i * TURN / 3 + .5
    c = Vector((math.cos(a) * .17, math.sin(a) * .17, .08))
    stream(m, lambda t: c + Vector((math.cos(t * TURN) * (.07 + .02 * i), math.sin(t * TURN) * (.07 + .02 * i), 0)), lambda t: .022, AQUA, lambda t: .45, 1, 18, 5, METRES, .8, True)
m.build('WaterTrail')

m, q = Shape(), random.Random(113)                          # on a wet enemy: drops that hang around the body and run down. Metres
for i in range(9):
    a = i * TURN * .382
    drop(m, (math.cos(a) * .42, math.sin(a) * .42, .35 + i * .16), .045 + .018 * (i % 3), (AQUA, WATER)[i % 2], .05, (0, 0, 1), 0, 1.4)
stream(m, lambda t: (math.cos(t * TURN) * .46, math.sin(t * TURN) * .46, .03), lambda t: .05 * (1 + .4 * math.sin(t * TURN * 5)), WATER, lambda t: .40, 0, 30, 6, thin=.6, closed=True)
m.build('WaterDrips')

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
m = Shape()
q = random.Random(5)                                        # a thread that flies forward: two bands, to be seen from every side
for facing in ((0, 0, 1), (1, 0, 0)):
    band(m, q, lambda t: (.07 * math.sin(t * 4), .5 - t, .05 * math.sin(t * 5)), .16, WIND, 1, lambda t: facing, 6)
m.build('Wisp')
m = Shape()
leaf(m, random.Random(8), (0, 0, 0), 1)
m.build('Leaf')
m = Shape()
drop(m, (0, -.22, 0), .28, AQUA, 0, (0, 1, 0), 1, .5)
m.build('Drop')
m = Shape()
ball(m, (0, 0, 0), (.5, .5, .5), AQUA, LIQUID, 1)
m.heights = [.9 for _ in m.heights]
m.build('Foam')
for name, color in (('Smoke', SOOT), ('Dust', DUST), ('Puff', SAND)):
    m = Shape()
    ball(m, (0, 0, 0), (.5, .5, .5), color, SMOKE, 2)
    m.build(name)

bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
