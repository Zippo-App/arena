"""Shapes of the realistic earth: broken rock for Arena/Rock. Chips in flight are particles, see EffectParticles.

z is up and -y is forward. Everything is drawn in metres, then divided by the measures that the game multiplies by.
  color      r: where the amber cracks can open, g: soil on it, b: light that reaches it, 0 in the hollows
  UVMap      metres on the face, along the axis that sees it best, for the rock texture of the arena

  blender -b --factory-startup -P Tools/Blender/rocce.py -- ArtSource/Blender/VFX_FormeTerra_v007.blend
  blender -b ArtSource/Blender/VFX_FormeTerra_v007.blend -P Tools/Blender/arena_pipeline.py -- export
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Euler, Vector
from mathutils.bvhtree import BVHTree

OUT = os.path.abspath(sys.argv[-1])
TURN = 2 * math.pi
PATTERNS_PER_METRE = 0.55
rnd = random.Random(11)


def stone(seed, half, triangles, cuts=26, rough=.05, straight=False, point=0.0):
    """A ball cut by random planes, then chipped. half: half of its measures. straight: a slab. point: how thin it gets above."""
    r = np.random.default_rng(seed)
    b = bmesh.new()
    bmesh.ops.create_icosphere(b, subdivisions=4 if triangles > 100 else 2, radius=1)
    d = np.array([v.co for v in b.verts])
    d /= np.linalg.norm(d, axis=1)[:, None]
    planes = r.normal(0, 1, (cuts, 3))
    planes /= np.linalg.norm(planes, axis=1)[:, None]
    far = r.uniform(.62, .98, cuts) if triangles > 100 else r.uniform(.42, .85, cuts)
    if straight:
        box = np.array([[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, -1, 0], [0, 0, 1], [0, 0, -1]], float) + r.normal(0, .10, (6, 3))
        planes, far = np.r_[box / np.linalg.norm(box, axis=1)[:, None], planes], np.r_[np.full(6, .72), far + .26]
    facing = d @ planes.T
    # The corners of a slab stay sharp, those of a ball are worn.
    reach = np.minimum(np.where(facing > .05, far / np.maximum(facing, .05), 9.).min(1), 1.6 if straight else 1.25)
    p = d * reach[:, None]
    chips = np.zeros(len(p))
    for octave in range(1, 5):
        w = r.normal(0, 1, (9, 3))
        w *= 1.7 ** octave * 1.3 / np.linalg.norm(w, axis=1)[:, None]
        chips += np.sin(p @ w.T + r.uniform(0, TURN, 9)).mean(1) / 1.5 ** octave * 1.8
    p = p * (1 + rough * chips)[:, None] * np.asarray(half, float)
    if point:
        p[:, :2] *= (1 - point * np.clip((p[:, 2] / half[2] + 1) / 2, 0, 1))[:, None]
    for v, q in zip(b.verts, p):
        v.co = q
    m = bpy.data.meshes.new('stone')
    b.to_mesh(m)
    b.free()
    o = bpy.data.objects.new('stone', m)
    bpy.context.scene.collection.objects.link(o)
    if len(m.polygons) > triangles:
        k = o.modifiers.new('fewer', 'DECIMATE')
        k.ratio = triangles / len(m.polygons)
        m = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(o)
    return np.array([v.co for v in m.vertices]), [list(f.vertices) for f in m.polygons]


class Shape:
    def __init__(self, name, divide=(1, 1, 1)):
        self.name, self.divide = name, np.array(divide, float)
        self.points, self.faces, self.marks = [], [], []

    def add(self, piece, at=(0, 0, 0), turn=(0, 0, 0), amber=0.0, soil=0.3, light=None):
        points, faces = piece
        base = len(self.points)
        self.points += (points @ np.array(Euler(turn).to_matrix()).T + np.array(at)).tolist()
        self.faces += [[base + i for i in f] for f in faces]
        self.marks += [(amber, soil, 1 if light is None else light[i]) for i in range(len(points))]

    def make(self, open_to_sky=True):
        p = np.array(self.points, float)
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(p.tolist(), [], self.faces)
        mesh.update()
        mesh.polygons.foreach_set('use_smooth', [True] * len(mesh.polygons))
        mesh.set_sharp_from_angle(angle=math.radians(32))
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(self.name, mesh))
        # Light that reaches every point: rays that leave the shape. The ground stops the ones that go down.
        tree, light = BVHTree.FromPolygons(p.tolist(), self.faces), np.ones(len(p))
        rays = np.random.default_rng(3).normal(0, 1, (28, 3))
        rays /= np.linalg.norm(rays, axis=1)[:, None]
        for i, v in enumerate(mesh.vertices):
            seen = total = 0
            for r in rays:
                r = Vector(r) if v.normal.dot(Vector(r)) > 0 else -Vector(r)
                total += 1
                blocked = open_to_sky and r.z < 0 and v.co.z < -r.z * .5
                seen += not blocked and tree.ray_cast(v.co + v.normal * .01, r, 1.2)[0] is None
            # Never black on the face of a stone. The dark of the cracks in the ground comes from add.
            light[i] = max(.35, seen / total)
        layer, paint = mesh.uv_layers.new(name='UVMap'), mesh.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        for f in mesh.polygons:
            n = f.normal
            axis = max(range(3), key=lambda k: abs(n[k]))
            for i in f.loop_indices:
                j = mesh.loops[i].vertex_index
                q = p[j]
                layer.data[i].uv = ((q[1], q[2]) if axis == 0 else (q[0], q[2]) if axis == 1 else (q[0], q[1]))
                layer.data[i].uv *= PATTERNS_PER_METRE
                amber, soil, shade = self.marks[j]
                paint.data[i].color_srgb = (amber, min(1, soil + .5 * max(0, n[2])), light[j] * shade, 1)
        mesh.vertices.foreach_set('co', (p / self.divide).ravel())
        mesh.update()
        print(self.name, sum(len(f) - 2 for f in self.faces), 'triangles', np.round((p / self.divide).min(0), 2), np.round((p / self.divide).max(0), 2))


bpy.ops.wm.read_factory_settings(use_empty=True)
u = rnd.uniform

# What flies: one unit is as wide as the blow. The small ones have no amber.
s = Shape('EarthStone')
s.add(stone(5, (.52, .56, .47), 420), soil=.2)
s.make(False)
s = Shape('EarthBoulder')
s.add(stone(23, (.53, .55, .50), 620, cuts=20, rough=.07), amber=.9, soil=.15)
s.make(False)
for n, seed, half in (('EarthChipA', 41, (.5, .34, .27)), ('EarthChipB', 57, (.42, .5, .2))):
    s = Shape(n)
    s.add(stone(seed, half, 72, cuts=18, rough=.0), soil=.35)
    s.make(False)

def broken_wall(s, seed, long_, high, thick, courses, wide, light, under=0):
    """Courses of split blocks, each one over the joints of the one below. The crown is uneven and nothing is straight.
    under: courses below the ground, seen where the wall goes over the edge of a terrace."""
    for c in range(-under, courses):
        tall = high / courses
        x, k = -long_ / 2 - (.5 * wide if c % 2 else 0), 0
        while x < long_ / 2 - .1:
            w = wide * u(.75, 1.35)
            left, right = max(x, -long_ / 2), min(x + w, long_ / 2)
            grow = u(.72, 1.12) if c == courses - 1 else 1.12
            if right - left > .25 * wide:
                n = seed + (c + under) * 20 + k
                h = tall * grow + (.35 if c == 0 else .18)
                s.add(stone(n, (thick * .66, (right - left) * .74, h * .74), light, cuts=18, rough=.06, straight=True),
                      (u(-.07, .07) * thick, (left + right) / 2, c * tall + tall * grow / 2 - (.12 if c == 0 else 0)),
                      (u(-.07, .07), u(-.05, .05), u(-.10, .10)), .9 if (k + c) % 3 == 1 else 0, .2)
            x, k = x + w, k + 1


def core(s, half, low, high):
    """A plain block inside a wall, so that nobody sees through the joints."""
    x, y = half
    p = np.array([(a * x, b * y, z) for z in (low, high) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], float)
    s.add((p, [[3, 2, 1, 0], [4, 5, 6, 7]] + [[k, (k + 1) % 4, (k + 1) % 4 + 4, k + 4] for k in range(4)]), soil=.6, light=[1.3] * 8)


def rubble(s, seed, count, long_, away, sizes):
    for k in range(count):
        r = u(*sizes)
        s.add(stone(seed + k, (r, r * u(.8, 1.4), r * .7), 60, cuts=16, rough=.0), (away * (-1) ** k * u(.8, 1.1), u(-long_, long_) / 2, .03), (u(0, 6), u(0, 6), u(0, 6)), soil=.6)


# The wall that closes: 10 m long, 4 m high, 1 m thick.
s = Shape('EarthWall', (1, 10, 4))
broken_wall(s, 100, 10, 3.8, 1.0, 3, 1.75, 200, 1)
core(s, (.36, 4.88), -1.5, 3.1)
rubble(s, 185, 14, 9.6, .5, (.14, .32))
s.make()

# The bastion: 5 m wide, 2.6 m high, 0.6 m thick. The same work turned by a quarter.
s = Shape('EarthBastion', (.6, 5, 2.6))
broken_wall(s, 200, 5, 2.5, .6, 2, 1.25, 210)
core(s, (.20, 2.4), -.4, 2.0)
rubble(s, 270, 10, 4.7, .33, (.12, .25))
s.points = [[q[1], -q[0], q[2]] for q in s.points]
s.divide = np.array((5, .6, 2.6))
s.make()

# The pillar: 1.6 m wide, 3 m high. Blocks still one over the other, as they were in the ground.
s = Shape('EarthPillar', (1.6, 1.6, 3))
for k, (z, tall, wide) in enumerate(((.35, 1.5, .80), (1.25, 1.15, .74), (2.0, 1.0, .68), (2.62, .75, .56))):
    s.add(stone(300 + k, (wide, wide * u(.88, 1.0), tall * .72), 320, cuts=18, rough=.06, straight=True), (u(-.07, .07), u(-.07, .07), z), (u(-.08, .08), u(-.08, .08), u(0, 1.5)), .9 if k in (0, 2) else 0, .2)
for k in range(6):
    a, top = k / 6 * TURN + u(-.3, .3), u(.5, 1.3)
    s.add(stone(310 + k, (.28, .34, top / 1.4), 110, cuts=14, straight=True, point=.4), (math.cos(a) * .58, math.sin(a) * .58, top / 2 - .3), (math.sin(a) * -.16, math.cos(a) * .16, a))
for k in range(10):
    a, r = u(0, TURN), u(.10, .22)
    s.add(stone(320 + k, (r, r * 1.3, r * .7), 60, cuts=16, rough=.0), (math.cos(a) * .85, math.sin(a) * .85, .03), (u(0, 6), u(0, 6), u(0, 6)), soil=.6)
s.make()

# The eruption: rock pushed up from a point, 6 m wide. The tallest blades are in the middle, broken pieces lean out around them.
s = Shape('EarthSpikes', (6, 6, 1))
for k in range(24):
    a, far = k * 2.39996 + u(-.3, .3), 2.35 * (k / 23) ** .62
    tall = max(.5, (3.5 - 1.1 * far) * u(.65, 1.1))
    lean, w = .08 + .26 * far, u(.30, .62)
    s.add(stone(400 + k, (w, w * u(.5, .8), tall / 1.45 + .2), 150, cuts=16, rough=.06, straight=True, point=u(.45, .85)), (math.cos(a) * far, math.sin(a) * far, tall / 2 - .3), (-math.sin(a) * lean, math.cos(a) * lean, u(0, 6)), .9 if k in (0, 3, 7) else 0)
for k in range(22):
    a, r = k / 22 * TURN + u(-.12, .12), u(.14, .36)
    s.add(stone(430 + k, (r * 1.5, r, r * .5), 60, cuts=16, rough=.0), (math.cos(a) * 2.72, math.sin(a) * 2.72, .02), (u(-.6, -.2), u(-.2, .2), a + 1.57 + u(-.3, .3)), soil=.7)
s.make()

# What is left where the walls have met: blocks crushed one against the other, 10 m long and 2 m wide.
s = Shape('EarthRidge', (2, 10, 1))
for k in range(20):
    tall = u(.5, 1.25) * (1 - .3 * abs(k - 9.5) / 9.5)
    s.add(stone(500 + k, (u(.35, .6), u(.45, .75), tall / 1.45 + .15), 140, cuts=16, rough=.06, straight=True, point=u(.1, .5)), (u(-.3, .3), -4.55 + .48 * k, tall / 2 - .3), (u(-.4, .4), u(-.55, .55), u(0, 6)), .9 if k in (5, 9, 14) else 0)
rubble(s, 530, 18, 9.6, .75, (.14, .36))
s.make()


def split(s, points, width, soil=1.0):
    """An open crack in the ground: dark in the middle, with its borders pushed up a little."""
    points = np.array(points, float)
    along = np.gradient(points, axis=0)
    side = np.stack([-along[:, 1], along[:, 0]], -1) / (np.linalg.norm(along, axis=1)[:, None] + 1e-9)
    t = np.linspace(0, 1, len(points))
    w = width * (1 - t) ** .6 + .004
    rows = [np.c_[points + side * (w * k)[:, None], np.full(len(t), h)] for k, h in ((-1, .012), (0, .010), (1, .012))]
    p, n = np.concatenate(rows), len(t)
    s.add((p, [[r * n + i, r * n + i + 1, (r + 1) * n + i + 1, (r + 1) * n + i] for r in range(2) for i in range(n - 1)]), soil=soil, light=[.22] * n + [0] * n + [.22] * n)


# The ground that breaks: cracks from the middle and slabs lifted on the honest border. One unit, drawn as 5 m.
s = Shape('EarthCrack', (5, 5, 1))
for k in range(9):
    a = k / 9 * TURN + u(-.2, .2)
    r = np.linspace(0, u(1.9, 2.4), 8)
    b = a + np.cumsum(np.r_[0, [u(-.16, .16) for _ in range(7)]])
    split(s, np.stack([np.cos(b) * r, np.sin(b) * r], -1), u(.09, .17))
for k in range(28):
    a, r = k / 28 * TURN + u(-.08, .08), u(.14, .36)
    s.add(stone(600 + k, (r * 1.9, r * u(.9, 1.4), .17), 56, cuts=8, rough=.0, straight=True), (math.cos(a) * 2.33, math.sin(a) * 2.33, .02), (u(-.42, -.18), 0, a + 1.57), soil=.2)
s.make()

# The earth that swells where the mage passes underneath: clods, 1 m wide.
s = Shape('EarthMound')
for k in range(15):
    a, far = k * 2.39996, .40 * math.sqrt(k / 14)
    r = .23 - .22 * far
    s.add(stone(700 + k, (r, r * 1.15, r * .8), 80, cuts=18, rough=.0), (math.cos(a) * far, math.sin(a) * far, .20 - .42 * far), (u(0, 6), u(0, 6), u(0, 6)), soil=.8)
s.make()

bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
