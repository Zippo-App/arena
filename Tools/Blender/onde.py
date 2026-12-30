"""Shapes of the realistic water: surfaces for Arena/WaterSurface. The splashes around them are particles, see EffectFlames.

z is up and -y is forward. Every shape has the size that the game multiplies by the measures of the ability.
  color      r: foam, g: thickness over 2 metres, b: 0 on an open edge and 1 inside, a: how much it sways
  UVMap      metres as they are seen in the game. The current goes towards smaller V

  blender -b --factory-startup -P Tools/Blender/onde.py -- ArtSource/Blender/VFX_FormeAcqua_v003.blend
  blender -b ArtSource/Blender/VFX_FormeAcqua_v003.blend -P Tools/Blender/arena_pipeline.py -- export
"""
import math
import os
import random
import sys

import bpy
import numpy as np

OUT = os.path.abspath(sys.argv[-1])
TURN = 2 * math.pi
smooth = lambda a, b, x: (lambda k: k * k * (3 - 2 * k))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))


def wobble(x, seed):
    """A smooth noise, more or less between -1 and 1."""
    q = random.Random(seed)
    return sum(a * np.sin(np.asarray(x) * k * q.uniform(.6, 1.1) + q.uniform(0, TURN)) for k, a in ((1, .5), (2, .3), (3.4, .2), (6, .1)))


def surface(name, points, uv, color, close=False, turned=False):
    """points, uv and color: rows by columns. close joins the last row to the first one, with its own UV.
    turned: the outside is on the other side."""
    rows, columns = points.shape[:2]
    faces, corners = [], []
    for r in range(rows - 1):
        for c in range(columns - 1):
            corner = [(r, c), (r, c + 1), (r + 1, c + 1), (r + 1, c)]
            if turned:
                corner.reverse()
            faces.append([((a % (rows - 1)) if close else a) * columns + b for a, b in corner])
            corners += corner
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points[:rows - 1 if close else rows].reshape(-1, 3).tolist(), [], faces)
    mesh.update()
    bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, mesh))
    layer, paint = mesh.uv_layers.new(name='UVMap'), mesh.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
    for i, (r, c) in enumerate(corners):
        layer.data[i].uv = uv[r, c]
        paint.data[i].color_srgb = np.clip(color[r, c], 0, 1)
    mesh.polygons.foreach_set('use_smooth', [True] * len(mesh.polygons))
    print(name, 2 * len(faces), 'triangles')


def spline(points, t):
    """Catmull-Rom through the points, with t from 0 to 1 along the length."""
    p = np.array(points, float)
    d = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    s = np.interp(np.clip(t, 0, 1) * d[-1], d, np.arange(len(d)))
    i = np.minimum(s.astype(int), len(d) - 2)
    f = (s - i)[..., None]
    a, b, c, e = p[i], p[i + 1], p[i + 2], p[i + 3]
    return .5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - e) * f ** 2 + (3 * b - a - 3 * c + e) * f ** 3), d[-1]


# From the back to the foot in front: forward, up. The wave that breaks and the one that has not broken yet.
BREAKS = [[-2.9, -.05], [-2.1, .42], [-1.35, 1.18], [-.72, 2.12], [-.18, 2.80], [.42, 3.02], [.98, 2.72], [1.20, 2.28], [1.02, 2.16], [.70, 2.34], [.34, 2.12], [.16, 1.55], [.26, .92], [.62, .36], [1.25, -.05]]
RISES = [[-2.9, -.05], [-2.1, .36], [-1.35, .98], [-.80, 1.72], [-.42, 2.26], [-.08, 2.52], [.16, 2.42], [.27, 2.26], [.28, 2.12], [.28, 1.95], [.27, 1.68], [.30, 1.25], [.42, .78], [.74, .32], [1.25, -.05]]


def wave(name, width, depth, height, n, m, seed, edge):
    """width and depth: what the game multiplies by. height: in metres, the game leaves it as it is."""
    s, v = np.linspace(-1, 1, n), np.linspace(0, 1, m)
    inside = smooth(0, edge, 1 - np.abs(s))
    breaking = np.clip(.68 + .5 * wobble(s * width * .42, seed), 0, 1.1) * inside
    tall = (.90 + .11 * wobble(s * width * .34, seed + 1)) * (.22 + .78 * inside)
    (a, length), (b, _) = spline(BREAKS, v), spline(RISES, v)
    q = b[None] * (1 - breaking[:, None, None]) + a[None] * breaking[:, None, None]
    k = height / 3
    ahead = (q[..., 0] * (.55 + .45 * tall[:, None]) - (1 - inside[:, None])) * k
    up = q[..., 1] * tall[:, None] * k
    x = np.repeat(s[:, None] * .5, m, 1)
    lip = np.exp(-((v - .56) / .085) ** 2)
    fingers = np.exp(-((v - .54) / .08) ** 2)[None] * (wobble(s * width * 2.6, seed + 2) * .10 * k * inside)[:, None]
    foot = np.exp(-((v - 1) / .075) ** 2) + np.exp(-(v / .10) ** 2) * .8
    foam = lip[None] * (.35 + .65 * np.minimum(1, breaking * 1.2))[:, None] + foot[None] + (1 - inside[:, None]) * .7 + smooth(0, .3, v)[None] * smooth(.52, .40, v)[None] * .3
    thick = np.clip(1.7 * (1 - np.clip(up / height / 1.05, 0, 1)) + .16, 0, 2) * (1 - .75 * np.exp(-((v - .55) / .10) ** 2)[None] * np.minimum(1, breaking[:, None] * 1.3)) * k
    open_ = smooth(0, .10, v)[None] * smooth(1, .95, v)[None] * smooth(0, .5, inside + .12)[:, None] * (np.abs(s) < 1)[:, None]
    points = np.stack([x, -(ahead + fingers) / depth, up], -1)
    # x is mirrored by the axes of Unity: U grows with it, so that the normals of the tile stay right.
    surface(name, points, np.stack([x * width, np.repeat(v[None] * length * k, n, 0)], -1), np.stack([foam, thick / 2, open_, np.clip(up / 1.2, 0, 1)], -1))


def tube(name, along, radius, uv_scale, color, sides=20, turn=0.0):
    """along: points of the middle, one for ring. radius(t, angle) in metres of the shape. color(t, angle)."""
    p = np.array(along, float)
    n = len(p)
    t = np.linspace(0, 1, n)
    d = np.gradient(p, axis=0)
    d /= np.linalg.norm(d, axis=1)[:, None]
    ref = np.array([1.0, 0, 0])
    right = np.cross(d, ref)
    right /= np.linalg.norm(right, axis=1)[:, None]
    other = np.cross(right, d)
    a = np.linspace(0, TURN, sides + 1)
    A, T = np.meshgrid(a, t, indexing='ij')
    r = radius(T, A)
    points = p[None] + (np.cos(A + turn * T)[..., None] * right[None] + np.sin(A + turn * T)[..., None] * other[None]) * r[..., None]
    surface(name, points, np.stack([A / TURN * uv_scale[0], T * uv_scale[1]], -1), color(T, A), close=True)


bpy.ops.wm.read_factory_settings(use_empty=True)

wave('WaterWave', 10, 3, 3.0, 72, 44, 3, .22)               # 10 m wide
wave('WaterSurge', 3, 2, 1.45, 34, 32, 8, .34)              # 3 m wide

around = lambda A, k, s: wobble(np.cos(A) * k + 3 * np.sin(A) * k, s)
flat = lambda foam, thick, edge, sway: np.stack(np.broadcast_arrays(foam, thick, edge, sway), -1)

# A fall 5 m wide and 7 m high that hangs from its top.
tube('WaterColumn', [(0, 0, -7 * i / 18) for i in range(19)],
     lambda T, A: .5 * (.62 + .26 * smooth(0, .22, T) + .10 * T + (.05 + .10 * T) * around(A, 1.9, 21) + .07 * wobble(T * 8 + A, 22)),
     (15.7, -7), lambda T, A: flat(.30 + .25 * np.clip(around(A, 2.6, 23), -1, 1) + .6 * smooth(.72, 1, T), .35, smooth(0, .30, T), .5), 36)

# The projectile: a head of water with its tail behind, in a cube of 1 m.
tube('WaterBolt', [(0, -.62 + 3.0 * i / 20, 0) for i in range(21)],
     lambda T, A: .34 * np.sqrt(np.clip(T / .10, 0.0004, 1)) * (1 - .72 * T) * (1 + .16 * around(A, 1.3, 31 ) + .12 * wobble(T * 13 + A * 1.0, 32)),
     (.8, 1.3), lambda T, A: flat(.25 + .75 * T, .14, smooth(1, .72, T), .25), 16)

# What ties a mage to another: 1 m long, the game stretches it.
tube('WaterRope', [(0, -i / 30, 0) for i in range(31)],
     lambda T, A: .085 * (1 + .25 * around(A, 1, 41) + .22 * np.sin(T * TURN * 4 + A)),
     (.55, -9), lambda T, A: flat(.42 + 0 * T, .07, 1.0, .6), 12, 5.0)

# A ball with the poles above and below.
i, j = np.meshgrid(np.linspace(0, TURN, 33), np.linspace(0, math.pi, 19), indexing='ij')
r = .485 + .012 * wobble(np.cos(i) * 2 + j * 3, 51)
surface('WaterBubble', np.stack([np.cos(i) * np.sin(j) * r, np.sin(i) * np.sin(j) * r, np.cos(j) * r], -1),
        np.stack([i / TURN * 4, j / math.pi * 2.2], -1), flat(.16 + 0 * i, .22, 1.0, .35), close=True)

# Two ribbons that climb around the mage: 1 m wide, the game makes it 2.8.
points, uvs, colors = [], [], []
t, w = np.meshgrid(np.linspace(0, 1, 56), np.linspace(0, 1, 7), indexing='ij')
for k in range(3):
    a = t * TURN * .82 + k * TURN / 3
    h = .10 + 1.05 * t + (w - .5) * .34 * np.sin(t * math.pi) ** .6 * (1 + .45 * wobble(t * 9, 70 + k)) + .05 * wobble(t * 7, 80 + k)
    r = .47 - .05 * t + .035 * np.sin(w * math.pi) + .03 * wobble(t * 8 + w * 2, 90 + k)
    surface(f'WaterWhirl{k}', np.stack([np.cos(a) * r, np.sin(a) * r, h], -1), np.stack([w * .34, -t * 6.5], -1),
            flat(.42 + .5 * np.abs(w * 2 - 1) ** 2 + .25 * wobble(t * 14 + w * 5, 95 + k), .10, smooth(0, .22, w) * smooth(1, .78, w) * smooth(0, .15, t) * smooth(1, .85, t), .4), turned=True)
bpy.ops.object.select_all(action='DESELECT')
parts = [bpy.data.objects[f'WaterWhirl{k}'] for k in range(3)]
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
parts[0].name = parts[0].data.name = 'WaterWhirl'

# The lash: a cone 1 m long, as wide at the end as the game says. It leaves the hand, swells and falls on its edge.
s, v = np.meshgrid(np.linspace(-1, 1, 33), np.linspace(0, 1, 30), indexing='ij')
wide = .02 + .48 * v
h = .06 + .62 * np.sin(np.clip(v * 1.06, 0, 1) * math.pi) ** .8 * (1 - .35 * s * s) - .95 * v ** 3 + .06 * wobble(s * 5 + v * 4, 61)
surface('WaterWhip', np.stack([s * wide, -v * (1 - .05 * s * s) + 0 * s, h], -1), np.stack([s * wide * 7.8, -v * 9.5], -1),
        flat(.12 + .12 * wobble(s * 6 + v * 5, 62) + .75 * smooth(.76, 1, v) + .25 * np.abs(s) ** 4, .10 + .12 * (1 - v), smooth(1, .80, np.abs(s)) * smooth(0, .06, v) * smooth(1, .93, v), v * .8))

# On the ground: the honest border of an area, and the water left behind by a dash.
a, k = np.meshgrid(np.linspace(0, TURN, 49), np.linspace(0, 1, 6), indexing='ij')
r = .385 + .115 * k
surface('WaterRing', np.stack([np.cos(a) * r, np.sin(a) * r, .015 + .075 * np.sin(k * math.pi)], -1), np.stack([r * 5 - 2, a / TURN * 14], -1),
        flat(.55 + .4 * k, .05, smooth(0, .45, k) * smooth(1.02, .92, k), .15), close=True)
r = .5 * k
surface('WaterTrail', np.stack([np.cos(a) * r, np.sin(a) * r, .012 + .02 * (1 - k)], -1), np.stack([np.cos(a) * r * 1.8, np.sin(a) * r * 1.8], -1),
        flat(.16 + .16 * k ** 3, .04, smooth(1.0, .45, k), 0), close=True)

# A drop around who is wet, with the point above.
tube('Drop', [(0, 0, .20 - .40 * i / 8) for i in range(9)],
     lambda T, A: .13 * np.sin(np.clip(T, .002, .998) * math.pi) ** .8 * (.35 + .75 * T), (.4, .4), lambda T, A: flat(.05 + 0 * T, .10, 1.0, .1), 12)

bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
