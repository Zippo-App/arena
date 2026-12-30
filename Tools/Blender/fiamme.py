"""Shapes of the realistic fire: cards for Arena/FireCards and burnt ground for Arena/Scorch.

Cards are 1 m wide in all and stand on the ground (z up, -y forward), with their height in metres.
  color      r: moment of the loop where it starts, g: heat, b: 1 when it runs a little faster
  UVMap      corner of the card, from 0 to 1. For burnt ground, the place from -1 to 1
  Piede      how far the corner is from the foot of its card, in the axes of Unity. For burnt ground, x is 1 on a strip

  blender -b --factory-startup -P Tools/Blender/fiamme.py -- ArtSource/Blender/VFX_FormeFuoco_v001.blend
  blender -b ArtSource/Blender/VFX_FormeFuoco_v001.blend -P Tools/Blender/arena_pipeline.py -- export
"""
import math
import os
import random
import sys

import bpy

OUT = os.path.abspath(sys.argv[-1])
TURN = 2 * math.pi


class Cards:
    def __init__(self, seed):
        self.q, self.points, self.corners, self.feet, self.colors = random.Random(seed), [], [], [], []

    def card(self, at, width, length, foot, flies=False, heat=1.0):
        """foot: part of the card that stays behind its foot. A card that flies has its head in front and its tail behind."""
        mirror, quick, seed = self.q.choice((1, -1)), self.q.choice((0, 1)), self.q.random()
        for x, y in ((0, 0), (1, 0), (1, 1), (0, 1)):
            across, along = (x - .5) * width * mirror, (y - foot) * length
            if flies:                                       # the tail goes back, towards +y
                self.points.append((at[0] + across, at[1] + along, at[2]))
                self.feet.append((-across, -along))
            else:
                self.points.append((at[0] + across, at[1], at[2] + along))
                self.feet.append((-across, along))
            self.corners.append((x, y))
            self.colors.append((seed, heat, quick, 1))

    def build(self, name):
        make(name, self.points, [[i, i + 1, i + 2, i + 3] for i in range(0, len(self.points), 4)], self.corners, self.feet, self.colors)


def make(name, points, faces, corners, feet, colors):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, mesh))
    uv, foot = mesh.uv_layers.new(name='UVMap'), mesh.uv_layers.new(name='Piede')
    color = mesh.color_attributes.new('Col', 'BYTE_COLOR', 'CORNER')
    for loop in mesh.loops:
        uv.data[loop.index].uv, foot.data[loop.index].uv = corners[loop.vertex_index], feet[loop.vertex_index]
        color.data[loop.index].color_srgb = colors[loop.vertex_index]
    print(name, sum(len(f) - 2 for f in faces), 'triangles')


bpy.ops.wm.read_factory_settings(use_empty=True)

c = Cards(6)                                                # wall 1 m long: high flames, and low wide ones that close the holes
for i in range(24):
    high = i % 2
    c.card((-.47 + i * .94 / 23, c.q.uniform(-.035, .035), -.05), c.q.uniform(.22, .29) if high else c.q.uniform(.28, .36), c.q.uniform(3.0, 4.4) if high else c.q.uniform(1.7, 2.4), .035)
c.build('FireWall')

c = Cards(7)                                                # round area
for r, n, h in ((.42, 14, 1.5), (.27, 9, 2.1), (.10, 4, 2.7)):
    for i in range(n):
        a = (i + c.q.uniform(-.3, .3)) * TURN / n
        c.card((math.cos(a) * r, math.sin(a) * r, -.05), c.q.uniform(.15, .22), h * c.q.uniform(.75, 1.2), .035)
c.build('FireArea')

c = Cards(8)                                                # what a dash leaves
for i in range(6):
    a = i * TURN / 6 + c.q.uniform(-.3, .3)
    c.card((math.cos(a) * .27, math.sin(a) * .27, -.04), c.q.uniform(.40, .55), c.q.uniform(.8, 1.3), .035)
c.card((0, 0, -.04), .6, 1.6, .035)
c.build('FireTrail')

c = Cards(9)                                                # one flame, for who burns
c.card((0, 0, 0), .30, .60, .05)
c.card((.03, .02, .02), .22, .42, .05)
c.build('FireTongue')

c = Cards(10)                                               # crest of a wave that runs outwards
for i in range(34):
    a = (i + c.q.uniform(-.25, .25)) * TURN / 34
    r = .44 if i % 2 else .40
    c.card((math.cos(a) * r, math.sin(a) * r, -.05), c.q.uniform(.13, .18), c.q.uniform(1.0, 1.7), .035)
c.build('FireCrest')

c = Cards(11)                                               # column that turns around who charges, 1 m high
for i in range(14):
    a, h = i * TURN * .382, i / 14
    r = .46 - .16 * h
    c.card((math.cos(a) * r, math.sin(a) * r, h * .55), c.q.uniform(.34, .46), c.q.uniform(.55, .85), .05)
c.build('FireSwirl')

c = Cards(12)                                               # head and tail of a projectile 1 m wide
c.card((0, 0, 0), 1.9, 7.4, .20, True, 1.2)
c.card((0, 0, 0), 1.4, 4.4, .20, True, 1.1)
c.build('FireComet')

c = Cards(13)                                               # blade that comes back: an arc of short comets
for i in range(11):
    a = math.radians(-66 + 132 * i / 10)
    t = 1 - abs(i - 5) / 5
    c.card((math.sin(a) * .60, -math.cos(a) * .60 + .35, 0), .55 + .25 * t, 1.2 + 1.0 * t, .20, True, 1.1)
c.build('FireBlade')

ring = [(math.cos(i * TURN / 40), math.sin(i * TURN / 40)) for i in range(40)]
make('BurntRound', [(0, 0, .02)] + [(x * .5, y * .5, .02) for x, y in ring], [[0, 1 + i, 1 + (i + 1) % 40] for i in range(40)], [(0, 0)] + ring, [(0, 0)] * 41, [(1, 1, 1, 1)] * 41)
make('BurntStrip', [(-.5, -.5, .02), (.5, -.5, .02), (.5, .5, .02), (-.5, .5, .02)], [[0, 1, 2, 3]], [(-1, -1), (1, -1), (1, 1), (-1, 1)], [(1, 0)] * 4, [(1, 1, 1, 1)] * 4)

bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
