"""Shapes of the realistic wind: surfaces for Arena/WindSurface. Dust and leaves around them are particles, see EffectFlames.

z is up and -y is forward. Everything is drawn in metres, then divided by the measures that the game multiplies by.
  color      r: how much it covers, g: 1 dust and 0 mist, b: moves the pattern, a: 1 for a thread without holes
  UVMap      U goes with the current. V closes on whole numbers around a shape, so that no seam is seen

  blender -b --factory-startup -P Tools/Blender/correnti.py -- ArtSource/Blender/VFX_FormeAria_v006.blend
  blender -b ArtSource/Blender/VFX_FormeAria_v006.blend -P Tools/Blender/arena_pipeline.py -- export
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
stack = lambda *q: np.stack(np.broadcast_arrays(*q), -1).astype(float)


class Shape:
    """Grids of points gathered in one mesh. They are drawn in the order in which they are added: far ones first."""

    def __init__(self, name, divide=(1, 1, 1)):
        self.name, self.divide = name, np.array(divide, float)
        self.points, self.faces, self.uv, self.color = [], [], [], []

    def add(self, points, uv, color, outside=None, close=False):
        """outside: a direction for every point. The faces are turned to look there. close: the last column is the first one."""
        rows, columns = points.shape[:2]
        uv, color = np.broadcast_to(uv, (rows, columns, 2)), np.broadcast_to(color, (rows, columns, 4))
        base = len(self.points)
        kept = columns - 1 if close else columns
        self.points += points[:, :kept].reshape(-1, 3).tolist()
        flip = False
        if outside is not None:
            normal = np.cross(np.gradient(points, axis=1), np.gradient(points, axis=0))
            flip = (normal * outside).sum() < 0
        for r in range(rows - 1):
            for c in range(columns - 1):
                corner = [(r, c), (r, c + 1), (r + 1, c + 1), (r + 1, c)]
                if flip:
                    corner.reverse()
                self.faces.append([base + a * kept + b % kept for a, b in corner])
                self.uv += [uv[q] for q in corner]
                self.color += [np.clip(color[q], 0, 1) for q in corner]

    def around(self, height, radius, color, turns=1.0, lean=0.0, along=0.16, sides=30, wobble=0.0, seed=0, flow='around', centre=(0, 0)):
        """A wall around the vertical axis. height and radius: one for ring. flow: around, up or out.
        lean: how much the streaks climb. along: patterns for metre across the streaks."""
        q = random.Random(seed)
        p1, p2 = q.uniform(0, TURN), q.uniform(0, TURN)
        a = np.linspace(0, TURN, sides + 1)
        H, A = np.meshgrid(height, a, indexing='ij')
        R = np.repeat(np.asarray(radius, float)[:, None], sides + 1, 1) * (1 + wobble * (np.sin(A * 3 + H * 1.3 + p1) * .6 + np.sin(A * 5 - H * 2.1 + p2) * .4))
        run = np.r_[0, np.cumsum(np.hypot(np.diff(height), np.diff(radius)))]
        run = np.repeat(run[:, None], sides + 1, 1)
        points = stack(np.cos(A) * R + centre[0], np.sin(A) * R + centre[1], H)
        uv = stack(A / TURN * turns + run * lean, run * along + seed * .37) if flow == 'around' else stack(run * along, A / TURN * turns + run * lean)
        self.add(points, uv, color(run / run.max(), A), stack(np.cos(A), np.sin(A), 0 * A + .01), True)

    def sleeve(self, back, radius, color, along=0.3, turns=1.0, lean=0.1, sides=16, wobble=0.0, seed=0):
        """A wall around the flight, that goes forward. back: metres behind the start of the shape, one for ring."""
        q = random.Random(seed)
        p1 = q.uniform(0, TURN)
        a = np.linspace(0, TURN, sides + 1)
        B, A = np.meshgrid(back, a, indexing='ij')
        R = np.repeat(np.asarray(radius, float)[:, None], sides + 1, 1) * (1 + wobble * np.sin(A * 3 + B * 4 + p1))
        self.add(stack(np.cos(A) * R, B, np.sin(A) * R), stack(-B * along, A / TURN * turns + B * lean + seed * .37), color(np.linspace(0, 1, len(back))[:, None] + 0 * A, A), stack(np.cos(A), 0 * A, np.sin(A)), True)

    def thread(self, path, radius, cover, dust=0.0, seed=0.0, along=0.25, fine=False, whole=1.0):
        """A thread of air that fades at both ends: a tube of three sides, soft because its edges are seen from the side."""
        path = np.array(path, float)[::2] if len(path) > 12 and not fine else np.array(path, float)
        t = np.linspace(0, 1, len(path))
        d = np.gradient(path, axis=0)
        d /= np.linalg.norm(d, axis=1)[:, None] + 1e-9
        one = np.cross(d, [.31, .17, .94])
        one /= np.linalg.norm(one, axis=1)[:, None] + 1e-9
        two = np.cross(d, one)
        a = np.linspace(0, TURN, 4)
        ring = np.cos(a)[None, :, None] * one[:, None] + np.sin(a)[None, :, None] * two[:, None]
        thin = radius * np.sin(np.clip(t, .02, .98) * math.pi) ** .5
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
        fade = smooth(0, .35, t) * smooth(1, .65, t) * cover
        self.add(path[:, None] + ring * thin[:, None, None], stack(run[:, None] * along, a[None] / TURN * .06 + seed), stack(fade[:, None], dust, seed % 1, whole + 0 * a[None]), ring, True)

    def make(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata((np.array(self.points) / self.divide).tolist(), [], self.faces)
        mesh.update()
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(self.name, mesh))
        layer, paint = mesh.uv_layers.new(name='UVMap'), mesh.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
        layer.data.foreach_set('uv', np.array(self.uv).ravel())
        paint.data.foreach_set('color_srgb', np.array(self.color).ravel())
        mesh.polygons.foreach_set('use_smooth', [True] * len(mesh.polygons))
        print(self.name, 2 * len(self.faces), 'triangles')


bpy.ops.wm.read_factory_settings(use_empty=True)
rnd = random.Random(7)


def helix(radius, start, angle, height, n=18, drift=0.0, centre=(0, 0)):
    """radius: a function of the height. The thread goes where the wind goes."""
    t = np.linspace(0, 1, n)
    h = start + height * t
    r = np.array([radius(k) for k in h]) * (1 + drift * t)
    a = rnd.uniform(0, TURN) + angle * t
    return np.stack([np.cos(a) * r + centre[0], np.sin(a) * r + centre[1], h], -1)


# Tornado: 8 m high, 8 m wide at the most. Thin at the foot, so who is inside is seen.
s = Shape('WindTornado', (8, 8, 1))
funnel = lambda h: 1.05 + 2.25 * np.clip(np.asarray(h) / 8, 0, 1) ** 1.25
h = np.linspace(0, 8, 13)
for k, (scale, cover) in enumerate(((.55, .55), (.8, .65), (1.03, .8), (1.2, .5))):
    s.around(h, funnel(h) * scale, lambda t, a, c=cover, k=k: stack(c * smooth(0, .10, t) * smooth(1, .66, t) * (1.1 - .4 * t), smooth(.6, 0, t) * .75 + .15, k * .23, 0), lean=.075, along=.19, wobble=.09, seed=k, sides=26)
for k in range(13):
    q = rnd.uniform(.4, 6.6)
    s.thread(helix(lambda h: funnel(h) * rnd.uniform(1.06, 1.12), q, rnd.uniform(1.8, 3.4), rnd.uniform(.3, 1.0), 16), rnd.uniform(.05, .11), .55, .1, k * .17)
s.make()

# The low whirl that pulls towards its eye: 6 m wide, 1 m high.
s = Shape('WindWhirl', (6, 6, 1))
for k, (r0, r1, top, cover) in enumerate(((.5, .22, 1.0, .9), (1.5, 1.0, .85, .75), (2.75, 2.2, .55, .7))):
    h = np.linspace(0, top, 6)
    s.around(h, np.linspace(r0, r1, 6), lambda t, a, c=cover, k=k: stack(c * smooth(1, .35, t) * smooth(-.1, .12, t), .85 - .5 * t, k * .31, 0), lean=.25, along=.5, wobble=.07, seed=k + 5)
a, k = np.meshgrid(np.linspace(0, TURN, 49), np.linspace(0, 1, 8), indexing='ij')
r = 2.95 - 2.75 * k
s.add(stack(np.cos(a) * r, np.sin(a) * r, .04 + .10 * k), stack(a / TURN * 2 + k * 1.1, k * .8), stack(.75 * smooth(0, .12, k) * smooth(1, .8, k), .95, .4, 0), stack(0 * a, 0 * a, 1))
for j in range(12):
    t = np.linspace(0, 1, 18)
    r, b = 2.8 - rnd.uniform(1.6, 2.3) * t, rnd.uniform(0, TURN) + t * rnd.uniform(2.2, 3.4)
    s.thread(np.stack([np.cos(b) * r, np.sin(b) * r, .12 + rnd.uniform(.2, .75) * t], -1), rnd.uniform(.03, .06), .6, .2, j * .17)
s.make()

# A current that goes up, 5 m wide and 6 m high. The other one goes down: same shape, material with the opposite speed.
s = Shape('WindDraft', (5, 5, 1))
h = np.linspace(0, 6, 9)
for k, (r0, r1, cover) in enumerate(((1.55, 1.2, .7), (2.25, 1.7, .6))):
    s.around(h, r0 + (r1 - r0) * (h / 6) ** .6, lambda t, a, c=cover, k=k: stack(c * smooth(0, .10, t) * smooth(1, .45, t), smooth(.5, 0, t) * .8 + .1, k * .27, 0), along=.16, lean=.07, wobble=.08, seed=k + 9, flow='up', sides=24)
for j in range(12):
    q = rnd.uniform(1.0, 2.2)
    s.thread(helix(lambda h, q=q: q * (1 - .05 * h), rnd.uniform(.1, 2.5), rnd.uniform(1.2, 2.4), rnd.uniform(1.8, 3.2)), rnd.uniform(.03, .06), .6, .1, j * .17)
s.make()

# The blow of the fist: a round and dense head that opens and thins out behind. One unit is as wide as the blow.
s = Shape('WindBolt')
for k, (r, long_, cover) in enumerate(((.45, 3.4, 1.0), (.85, 4.6, .9), (1.35, 6.0, .5))):
    t = np.linspace(0, 1, 15) ** 1.7
    back = -.55 - .12 * k + long_ * t
    radius = r * (.52 * np.sqrt(np.clip(1 - (1 - np.clip(t * long_ / (.62 * r + .2), 0, 1)) ** 2, .0005, 1)) + .42 * t)
    s.sleeve(back, radius, lambda q, a, c=cover, k=k, t=t: stack(c * (1 - t[:, None]) ** 1.1, .18, k * .29, 0), along=.24, lean=.10 * (-1) ** k, wobble=.09, seed=k)
for j in range(8):
    t = np.linspace(0, 1, 16)
    b, r = rnd.uniform(0, TURN) + t * rnd.uniform(1.2, 2.6), rnd.uniform(.22, .5) * (.7 + .7 * t)
    s.thread(np.stack([np.cos(b) * r, -.3 + rnd.uniform(2.8, 5.5) * t, np.sin(b) * r], -1), rnd.uniform(.035, .06), .7, 0, j * .17)
s.make()

# What opens on the target: air that folds back, as wide as 1.
s = Shape('WindBurst')
a = np.linspace(0, TURN, 41)
for k, (wide, back) in enumerate(((.30, .16), (.5, .26))):
    T, A = np.meshgrid(np.linspace(0, 1, 9), a, indexing='ij')
    r = wide * (.06 + .94 * T) * (1 + .10 * np.sin(A * 3 + k) + .07 * np.sin(A * 7 + 2 * k))
    s.add(stack(np.cos(A) * r, back * T ** 1.8, np.sin(A) * r), stack(-T * wide * .9, A / TURN * 2 + T * .12), stack(np.sin(np.clip(T, 0, 1) ** 1.6 * math.pi) ** .8, .25, k * .4, 0), stack(0 * A, 0 * A - 1, 0 * A), True)
for j in range(14):
    t, b = np.linspace(0, 1, 10), j / 14 * TURN + rnd.uniform(-.15, .15)
    r, w = (.06 + rnd.uniform(.32, .52) * t), b + .5 * t ** 2
    s.thread(np.stack([np.cos(w) * r, .02 + .22 * t ** 2, np.sin(w) * r], -1), .007, .7, .1, j * .17, along=-.6)
s.make()

# On the ground: the honest border of an area. Dust that runs along the last centimetres, 1 m wide.
s = Shape('WindRing')
a, k = np.meshgrid(np.linspace(0, TURN, 57), np.linspace(0, 1, 6), indexing='ij')
r = .40 + .10 * k
s.add(stack(np.cos(a) * r, np.sin(a) * r, .02 + .02 * k), stack(a / TURN * 4, k * .35), stack(smooth(0, .75, k) * smooth(1.02, .93, k), .9, 0, .55), stack(0 * a, 0 * a, 1))
s.around(np.linspace(.02, .34, 5), .49 - .035 * np.linspace(0, 1, 5), lambda t, a: stack(.75 * smooth(1, .1, t), .9, .5, 0), turns=3, lean=.6, along=.9, sides=56, wobble=.02, seed=3)
s.make()

# The cut of the open hand: a crescent sharp in front, that leaves its air behind. As wide as 1.
s = Shape('WindBlade')
for k, tilt in enumerate((-.16, .0, .16)):
    A, T = np.meshgrid(np.linspace(-1.25, 1.25, 25), np.linspace(0, 1, 9), indexing='ij')
    side = 1 - (A / 1.25) ** 2
    r = .56 - (.10 + .34 * side) * T
    s.add(stack(np.sin(A) * r, -np.cos(A) * r + .22 + .55 * T * side, tilt * (T - .12) * side), stack(-T * .30, A * .75 + T * .1), stack(smooth(0, .10, T) * smooth(1, .22, T) ** 1.3 * smooth(0, .25, side), .15, k * .31, .35 * (1 - smooth(0, .3, T))), stack(0 * A, 0 * A, 1))
for j in range(9):
    b, t = rnd.uniform(-1, 1), np.linspace(0, 1, 10)
    s.thread(np.stack([np.sin(b) * (.52 - .12 * t), -np.cos(b) * .5 + .22 + rnd.uniform(.5, 1.0) * t, rnd.uniform(-.04, .04) + rnd.uniform(-.06, .06) * t], -1), .012, .7, 0, j * .17)
s.make()

# The heavy cut: it leaves the hand and opens in front, 12 m long and as wide as the game says at the end. 1 x 1.
s = Shape('WindFan', (8.7, 12, 1))
for k, (low, high) in enumerate(((-.55, -.35), (0, .10), (.12, .95))):
    X, T = np.meshgrid(np.linspace(-1, 1, 15), np.linspace(0, 1, 11), indexing='ij')
    wide = .15 + 4.2 * T
    up = low * smooth(0, .3, T) + (high - low) * T * (1 - X * X) + .10 * np.sin(X * 5 + k) * T
    s.add(stack(X * wide, -12 * T * (1 - .04 * X * X), up), stack(T * 1.9, X * .55 * (.35 + .65 * T) + .5 * k), stack(smooth(0, .06, T) * smooth(1, .90, T) * smooth(1, .82, np.abs(X)) * (.95 - .25 * T) * (.55 + .45 * smooth(.3, 1, np.abs(X))), .25 + .4 * (k == 0), k * .31, 0), stack(0 * X, 0 * X, 1))
for j in range(20):
    x, t = rnd.uniform(-.95, .95) if j > 5 else (-1) ** j * .97, np.linspace(0, 1, 16)
    a0 = rnd.uniform(0, .45)
    d = a0 + rnd.uniform(.35, .55) * t
    s.thread(np.stack([x * (.15 + 4.2 * d), -12 * d, rnd.uniform(-.4, .8) * d + .12 * np.sin(t * 5 + j)], -1), rnd.uniform(.03, .055), .75, .1, j * .17)
s.make()

# The bubble that sends things back: 3 m wide around the mage, seen from the side.
s = Shape('WindBubble', (3, 3, 1))
t = np.linspace(.03, .97, 13) * math.pi
s.around(1.0 - 1.4 * np.cos(t), 1.46 * np.sin(t), lambda q, a: stack(smooth(0, .12, q) * smooth(1, .88, q), .12, 0, .25), turns=1, lean=.12, along=.25, sides=30, seed=1)
s.make()
s = Shape('WindBubbleThreads', (3, 3, 1))
for j in range(14):
    q = rnd.uniform(-.1, 1.7)
    s.thread(helix(lambda h: 1.5 * math.sqrt(max(.05, 1 - ((h - 1.0) / 1.42) ** 2)), q, rnd.uniform(1.6, 3.2), rnd.uniform(.2, .55)), rnd.uniform(.014, .028), .8, 0, j * .17)
s.make()

# The currents that answer the mage: from around towards the chest, in metres.
s = Shape('WindGather')
for j in range(22):
    t, b, up = np.linspace(0, 1, 20), rnd.uniform(0, TURN), rnd.uniform(-1.0, .8)
    a0, r = b + t * rnd.uniform(2.0, 3.0), rnd.uniform(1.1, 1.7) * (1 - t) ** .8 + .26
    s.thread(np.stack([np.cos(a0) * r, np.sin(a0) * r, up * (1 - t) ** .7 + .12 * t], -1), rnd.uniform(.022, .045), .6, .35, j * .17, fine=True, whole=.25)
s.make()

# The dash: threads that stay where the mage has been. 2 m long.
s = Shape('WindDash')
s.sleeve(np.linspace(-1, 1, 9), .34 + 0 * np.linspace(0, 1, 9), lambda t, a: stack(.25 * np.sin(np.clip(t, 0, 1) * math.pi), .2, 0, 0), along=.35, wobble=.05, sides=16)
for j in range(18):
    t, b, r = np.linspace(0, 1, 12), rnd.uniform(0, TURN), rnd.uniform(.15, .5)
    y0 = rnd.uniform(-.2, 1.0)
    s.thread(np.stack([np.cos(b + t) * r, y0 - rnd.uniform(.8, 1.2) * t, np.sin(b + t) * r * 1.5], -1), rnd.uniform(.012, .022), .75, 0, j * .17)
s.points = [[x, y, z + 1.0] for x, y, z in s.points]
s.make()

# Around the ankles of who is lifted: 1 m wide.
s = Shape('WindAnklet')
for k, r in enumerate((.27, .42)):
    h = np.linspace(-.12, .42, 6)
    s.around(h, r * (1 + .12 * np.linspace(0, 1, 6)), lambda t, a, k=k: stack(.8 * np.sin(np.clip(t, 0, 1) * math.pi), .3, k * .4, 0), lean=.35, along=.6, sides=24, wobble=.06, seed=k + 20)
for j in range(6):
    s.thread(helix(lambda h: rnd.uniform(.36, .46), rnd.uniform(-.1, .2), rnd.uniform(2.4, 3.6), .25), .011, .8, 0, j * .17)
s.make()

# The eye that explodes: a wall that opens to 6 m, and the column that throws up.
s = Shape('WindBlast', (6, 6, 1))
h = np.linspace(0, 1, 8)
for k, (r0, r1, top, cover) in enumerate(((.4, .9, 3.4, .95), (1.0, 2.0, 2.6, .8), (1.9, 2.95, 1.5, .8))):
    s.around(h * top, r0 + (r1 - r0) * h ** .7, lambda t, a, c=cover, k=k: stack(c * smooth(0, .08, t) * smooth(1, .35, t), .7 - .4 * t, k * .29, 0), along=.22, lean=.12, wobble=.09, seed=k + 30, flow='up', sides=26)
for j in range(12):
    q = rnd.uniform(.8, 2.4)
    s.thread(helix(lambda h, q=q: q * (.7 + .25 * h), .1, rnd.uniform(1.2, 2.2), rnd.uniform(1.4, 3.0)), rnd.uniform(.03, .05), .7, .1, j * .17)
s.make()

bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
