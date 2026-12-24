"""The target of the training area: an armored bust on a hinge, 1.8 m tall like the characters.

Two objects: Base stays on the ground, Corpo folds around the hinge at HINGE meters. It faces +z in Unity.

  blender -b --factory-startup -P Tools/Blender/manichino.py -- ArtSource/Blender/PRP_Manichino_v001.blend
  blender -b ArtSource/Blender/PRP_Manichino_v001.blend -P Tools/Blender/arena_pipeline.py -- export
"""
import math
import os
import random
import sys

import bpy

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from scenografia import *

OUT = os.path.abspath(sys.argv[-1])
HINGE = .26
GRAPHITE, AMBER = (.27, .28, .32), (1.0, .66, .26)
q = random.Random(5)
base, body = Shape('Base'), Shape('Corpo')


def prism(shape, place, sides, rings, color, glow=0, turned=0):
    """Convex solid of round sections: height, radius along x, radius along z, shift along z."""
    points = []
    for y, rx, rz, dz in rings:
        for k in range(sides):
            a = 2 * math.pi * (k + turned) / sides
            points.append(place @ (math.sin(a) * rx, y, dz + math.cos(a) * rz))
    shape.hull(points, color, glow, [place.rot.col[1]], edge=.07, q=q)


def make_base():
    prism(base, WORLD, 8, ((0, .46, .46, 0), (.07, .46, .46, 0), (.13, .38, .38, 0)), CONCRETE3, turned=.5)
    prism(base, WORLD, 8, ((.12, .30, .30, 0), (.19, .26, .26, 0)), GRAPHITE, turned=.5)
    for k in range(8):                                     # light around the plate
        side = Place(0, 0, 0, 45 * k)
        base.box(side, (0, .045, .432), (.24, .035, .02), MINT, bevel=0, glow=1)
    for s in (-1, 1):
        base.box(WORLD, (s * .15, .23, 0), (.07, .18, .20), STEEL, bevel=.03, q=q)
        base.box(WORLD, (s * .15, HINGE, 0), (.10, .07, .07), DARK, bevel=.02)


def make_body():
    # Post and pelvis.
    body.tube([(-.14, HINGE, 0), (.14, HINGE, 0)], [.05, .05], DARK, 8)
    body.tube([(0, HINGE - .02, 0), (0, .62, 0)], [.075, .055], STEEL, 8)
    for s in (-1, 1):
        body.tube([(s * .10, HINGE + .02, -.02), (s * .13, .66, -.03)], [.022, .022], DARK, 6)
    prism(body, WORLD, 8, ((.60, .13, .11, 0), (.70, .20, .15, 0), (.80, .19, .14, 0)), GRAPHITE, turned=.5)
    body.box(WORLD, (0, .74, .15), (.13, .12, .05), PANEL, bevel=.03, q=q)
    # Waist and chest.
    prism(body, WORLD, 8, ((.79, .145, .115, 0), (.98, .155, .12, 0)), DARK, turned=.5)
    for y in (.84, .90, .96):
        prism(body, WORLD, 8, ((y - .018, .165, .132, 0), (y + .018, .165, .132, 0)), STEEL, turned=.5)
    prism(body, WORLD, 8, ((.98, .19, .15, 0), (1.16, .27, .20, .01), (1.38, .25, .17, -.01), (1.44, .16, .12, -.02)), GRAPHITE, turned=.5)
    for s in (-1, 1):                                      # chest plates with a gap in the middle
        points = [(s * x, y, z) for x, y, z in ((.022, 1.06, .205), (.022, 1.36, .180), (.16, 1.06, .185), (.235, 1.17, .150), (.225, 1.33, .130), (.12, 1.40, .150),
                                                 (.022, 1.06, .245), (.022, 1.34, .222), (.15, 1.07, .225), (.215, 1.18, .190), (.205, 1.31, .172), (.11, 1.375, .190))]
        body.hull(points, PANEL, edge=0, q=q)
        body.box(WORLD, (s * .335, 1.33, -.01), (.17, .20, .24), PANEL, roll=s * -14, bevel=.06, q=q)
        body.box(WORLD, (s * .355, 1.20, -.01), (.10, .16, .14), DARK, bevel=.03, q=q)
        body.box(WORLD, (s * .36, 1.105, -.01), (.13, .06, .17), AMBER, bevel=.02)
        body.box(WORLD, (s * .43, 1.33, -.01), (.012, .11, .05), MINT, roll=s * -14, bevel=0, glow=1)
    # Target on the chest.
    face = Place(0, 1.215, .252, 180, 4)
    for r, z, color, glow in ((.098, 0, DARK, 0), (.080, .004, AMBER, 1), (.058, .008, DARK, 0), (.026, .012, AMBER, 1)):
        body.decal(face, [(math.sin(-k * math.pi / 6) * r, math.cos(k * math.pi / 6) * r, -z) for k in range(12)][::-1], color, glow)
    # Back pack.
    body.box(WORLD, (0, 1.24, -.20), (.26, .30, .12), STEEL, bevel=.04, q=q)
    body.box(WORLD, (0, 1.24, -.265), (.05, .20, .02), MINT, bevel=0, glow=1)
    # Head: a closed helmet with one line of light.
    prism(body, WORLD, 8, ((1.42, .065, .065, -.01), (1.52, .06, .06, 0)), DARK, turned=.5)
    prism(body, WORLD, 8, ((1.49, .085, .10, .01), (1.58, .115, .135, .01), (1.71, .115, .14, 0), (1.80, .06, .08, -.01)), PANEL, turned=.5)
    body.box(WORLD, (0, 1.635, .115), (.20, .085, .06), DARK, bevel=.02)
    body.box(WORLD, (0, 1.64, .148), (.16, .024, .008), AMBER, bevel=0, glow=1)
    for s in (-1, 1):
        body.box(WORLD, (s * .115, 1.62, -.01), (.04, .12, .10), STEEL, bevel=.02, q=q)
    # Wear.
    for x, y, r in ((.13, 1.30, .02), (-.17, 1.16, .025), (-.08, 1.33, .014)):
        body.box(WORLD, (x, y, .205 - abs(x) * .15), (r * 1.6, r, .02), mix(PANEL, DARK, .55), roll=q.uniform(-40, 40), bevel=0)


bpy.ops.wm.read_factory_settings(use_empty=True)
make_base()
make_body()
base.build()
body.build()
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
