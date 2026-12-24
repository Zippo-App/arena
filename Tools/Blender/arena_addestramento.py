"""Art and collisions of the training area: a roofless sci-fi hangar with a shooting range, in the same city.

Positions are in Unity coordinates (x, y up, z), angles are around y in degrees. The player starts at START and
looks towards +z; the painted arcs show the distance from there. The places of the dummies are in the scene.

  blender -b --factory-startup -P Tools/Blender/arena_addestramento.py -- ArtSource/Blender/ENV_Addestramento_v001.blend
  blender -b ArtSource/Blender/ENV_Addestramento_v001.blend -P Tools/Blender/arena_pipeline.py -- export

Next to the .blend it writes a .json with the collisions, to copy in the scene ARN_Addestramento.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from scenografia import *

OUT = os.path.abspath(sys.argv[-1])
WIDTH, LENGTH = 24.0, 42.0
START = Vector((0, 0, -17))
DISTANCES = (12, 16, 20, 24, 28)
PLATFORM = (6.6, 10.4, 6.0, 5.6, 1.1)     # x, z, width, depth, height
WALL = 6.4
# Segments of each digit, like on a display: top, middle, bottom, left up, left down, right up, right down.
DIGITS = {'0': '1011111', '1': '0000011', '2': '1110110', '4': '0101011', '6': '1111101', '8': '1111111'}


# ---------------------------------------------------------------- floor

def make_floor():
    q = random.Random(11)
    nx, nz = 10, 18
    w, d = WIDTH / nx, LENGTH / nz
    for i in range(nx):
        for k in range(nz):
            x, z = -WIDTH / 2 + (i + .5) * w, -LENGTH / 2 + (k + .5) * d
            edge = min(WIDTH / 2 - abs(x), LENGTH / 2 - abs(z))
            wild = edge < 1.6 and q.random() < .35 or edge < 4 and q.random() < .07
            floor.box(WORLD, (x, -.32, z), (w, .5, d), SOIL if not wild else mix(SOIL, LEAF[0], .5), bevel=0)
            if wild:
                for _ in range(7):
                    grass(q, (x + q.uniform(-.9, .9), -.05, z + q.uniform(-.9, .9)), q.uniform(.25, .5), 5, .3)
                continue
            color = q.choice((CONCRETE2, CONCRETE2, CONCRETE, ASPHALT2))
            floor.box(WORLD, (x, -.05, z), (w - .05, .1, d - .05), shade(q, mix(color, DARK, .12), .06), bevel=.03, q=q)
            if q.random() < .22:                           # inspection hatches
                floor.decal(WORLD, [(x - .5, .004, z - .4), (x - .5, .004, z + .4), (x + .5, .004, z + .4), (x + .5, .004, z - .4)], mix(color, DARK, .45))
                floor.decal(WORLD, [(x - .44, .007, z - .34), (x - .44, .007, z + .34), (x + .44, .007, z + .34), (x + .44, .007, z - .34)], mix(color, DARK, .25))


def arc(radius, width, color, y=.010, glow=0, dashes=1.0):
    """Part of a circle around the start, cut at the walls."""
    n = int(radius * 5)
    for k in range(n):
        a0 = -math.pi / 2 + math.pi * k / n
        a1 = a0 + math.pi / n * dashes
        points = [START + polar(r, a, y) for r, a in ((radius - width / 2, a0), (radius + width / 2, a0), (radius + width / 2, a1), (radius - width / 2, a1))]
        if all(abs(p.x) < WIDTH / 2 - .5 and p.z < LENGTH / 2 - .5 for p in points):
            floor.decal(WORLD, points, color, glow)


def number(text, x, z, size, color):
    """Digits on the floor, to read from the start."""
    w, h, t = size * .5, size * 1.5, size * .15       # tall, because they are read at an angle
    x -= (len(text) - 1) * size * .36
    for character in text:
        on = [bit == '1' for bit in DIGITS[character]]
        bars = ((0, h - t / 2, w, t), (0, h / 2, w, t), (0, t / 2, w, t), (-w / 2 + t / 2, h * .75, t, h / 2), (-w / 2 + t / 2, h * .25, t, h / 2),
                (w / 2 - t / 2, h * .75, t, h / 2), (w / 2 - t / 2, h * .25, t, h / 2))
        for lit, (bx, bz, bw, bh) in zip(on, bars):
            if lit:
                floor.decal(WORLD, [(x + bx - bw / 2, .013, z + bz - bh / 2), (x + bx - bw / 2, .013, z + bz + bh / 2), (x + bx + bw / 2, .013, z + bz + bh / 2), (x + bx + bw / 2, .013, z + bz - bh / 2)], color)
        x += size * .72


def make_range():
    for distance in DISTANCES:
        strong = distance in (12, 28)                      # the engagement range of the game
        arc(distance, .14 if strong else .08, PAINT if strong else mix(PANEL, ASPHALT2, .35), dashes=1 if strong else .55)
        for x in (-8.4, 2.6):
            offset = math.sqrt(distance ** 2 - x ** 2)
            if START.z + offset + 2.5 < LENGTH / 2 - 1:
                number(str(distance), x, START.z + offset + .3, 1.35, PAINT if strong else mix(PANEL, ASPHALT2, .2))
    pad = [START + polar(1.7, math.radians(60 * k + 30)) for k in range(6)]
    built.hull([p + Vector((0, y, 0)) for p in pad for y in (-.05, .02)], STEEL)
    arc_points = lambda r, y: [START + polar(r, math.radians(60 * k + 30), y) for k in range(6)]
    for r0, r1, color, glow in ((1.32, 1.42, MINT, 1), (.5, .56, MINT, 1)):
        a, b = arc_points(r0, .025), arc_points(r1, .025)
        for k in range(6):
            built.decal(WORLD, [a[k], b[k], b[(k + 1) % 6], a[(k + 1) % 6]], color, glow)


# ---------------------------------------------------------------- things to move around

def make_platform():
    q = random.Random(23)
    x, z, w, d, h = PLATFORM
    home = Place(x, 0, z)
    solid('Pedana', home, (0, h / 2, 0), (w, h, d))
    built.box(home, (0, h / 2 - .06, 0), (w - .1, h - .12, d - .1), CONCRETE3, bevel=.04)
    for i in range(4):
        for k in range(4):
            built.box(home, (-w / 2 + (i + .5) * w / 4, h - .06, -d / 2 + (k + .5) * d / 4), (w / 4 - .03, .12, d / 4 - .03), q.choice((STEEL, CONCRETE2, PANEL)), bevel=.03, q=q)
    for k in range(4):
        side = Place(0, 0, 0, 90 * k, parent=home)
        m, o = (w, d) if k % 2 == 0 else (d, w)
        built.box(side, (0, h - .26, -o / 2 - .02), (m - .5, .07, .06), MINT, bevel=0, glow=1)
        for j in range(5):
            u = -m / 2 + .5 + j * (m - 1) / 4
            built.box(side, (u, .42, -o / 2), (.22, .84, .12), q.choice((STEEL, CONCRETE2)), bevel=.04, q=q)
        ivy(q, Place(q.uniform(-1, 1), h, -o / 2 - .06, parent=side), 2.2, 1.0, 26, size=(.12, .24))
    run = 3.0
    slope = math.degrees(math.atan2(h, run))
    way = Place(-w / 2 - run, 0, 0, 90, -slope, 0, home)
    length = math.hypot(run, h)
    solid('Pedana_Rampa', way, (0, -.15, length / 2), (2.8, .3, length))
    for k in range(4):
        built.box(way, (0, -.12, (k + .5) * length / 4), (2.76, .24, length / 4 - .03), q.choice((STEEL, PANEL)), bevel=.04, q=q)
        built.decal(way, [(-1.1, .004, (k + .35) * length / 4), (-1.1, .004, (k + .5) * length / 4), (1.1, .004, (k + .5) * length / 4), (1.1, .004, (k + .35) * length / 4)], PAINT)


def make_track(x, z, half):
    """Rail of the dummy that moves."""
    q = random.Random(29)
    for s in (-1, 1):
        floor.decal(WORLD, [(x - half - .4, .012, z + s * .42 - .05), (x - half - .4, .012, z + s * .42 + .05), (x + half + .4, .012, z + s * .42 + .05), (x + half + .4, .012, z + s * .42 - .05)], MINT, 1)
    floor.decal(WORLD, [(x - half - .4, .009, z - .3), (x - half - .4, .009, z + .3), (x + half + .4, .009, z + .3), (x + half + .4, .009, z - .3)], DARK)
    for s in (-1, 1):
        built.box(WORLD, (x + s * (half + .55), .05, z), (.24, .14, 1.1), PAINT, bevel=.03, q=q)


def make_crates():
    q = random.Random(37)
    for x, z, yaw, size in ((-9.6, -11.4, 12, (1.7, 1.2, 1.3)), (-9.2, 13.6, -20, (2.4, 1.5, 1.6)), (9.9, -7.0, 84, (2.2, 1.3, 1.4)), (-10.3, 11.6, 8, (1.2, 1.0, 1.2))):
        home = Place(x, 0, z, yaw)
        w, h, d = size
        solid('Cassa', home, (0, h / 2, 0), size)
        built.box(home, (0, h / 2, 0), (w - .06, h - .06, d - .06), q.choice((STEEL, TEAL)), bevel=.05, q=q)
        for sx in (-1, 1):
            for sz in (-1, 1):
                built.box(home, (sx * (w / 2 - .1), h / 2, sz * (d / 2 - .1)), (.22, h, .22), CONCRETE3, bevel=.04, q=q)
        for y in (.1, h - .1):
            for s in (-1, 1):
                built.box(home, (0, y, s * (d / 2 - .06)), (w - .4, .16, .12), CONCRETE3, bevel=.03, q=q)
        for s in (-1, 1):
            face = Place(0, 0, s * (d / 2 - .025), 0 if s < 0 else 180, parent=home)
            built.decal(face, [(-w * .3, h * .5, 0), (-w * .3, h * .5 + .08, 0), (w * .3, h * .5 + .08, 0), (w * .3, h * .5, 0)], PAINT)
            rust(q, built, face, q.uniform(-.4, .4), h * .7, .13)
        for _ in range(5):
            fern(q, home @ (q.uniform(-w / 2, w / 2), 0, q.choice((-1, 1)) * (d / 2 + .15)), q.uniform(.35, .6), 6)


# ---------------------------------------------------------------- hangar

def make_wall(name, place, length, seed):
    """A straight side: bays with a screen, a closed gate or plain plates. z goes outwards."""
    q = random.Random(seed)
    solid(name, place, (0, 5.5, .5), (length + 1, 13, 1))
    n = round(length / 4.2)
    w = length / n
    for i in range(n):
        s = Place(-length / 2 + (i + .5) * w, 0, 0, parent=place)
        walls.box(s, (0, WALL / 2, .85), (w, WALL, .5), CONCRETE3, bevel=.02)
        walls.box(s, (0, .35, .30), (w - .03, .7, .7), CONCRETE3, bevel=.10, chip=.02, q=q)
        kind = ('plates', 'screen', 'plates', 'gate')[(i + seed) % 4]
        for k in range(3):
            x = (k - 1) * w / 3
            for y0, y1 in ((.72, 2.9), (2.94, 5.0)):
                if kind != 'plates' and k == 1:
                    continue
                walls.box(s, (x, (y0 + y1) / 2, .42), (w / 3 - .05, y1 - y0, .5), q.choice((PANEL, CONCRETE, CONCRETE, CONCRETE2)), bevel=.08, chip=.015, q=q)
            if kind == 'plates' or k != 1:
                stains(q, walls, Place(x, 4.95, .168, parent=s), w / 3 - .2, 3.6, 5, CONCRETE)
        if kind == 'screen':                               # some still show the range
            walls.box(s, (0, 2.86, .50), (w / 3 + .1, 4.2, .4), DARK, bevel=.05)
            face = Place(0, 0, .296, parent=s)
            if q.random() < .7:
                for j in range(6):
                    y, half = 1.5 + j * .5, w / 6 * q.uniform(.35, .85)
                    walls.decal(face, [(-w / 6 + .1, y, 0), (-w / 6 + .1, y + .06, 0), (-w / 6 + .1 + half, y + .06, 0), (-w / 6 + .1 + half, y, 0)], MINT, 1)
        elif kind == 'gate':
            for j in range(5):
                walls.box(s, (0, 1.05 + j * .84, .52), (w / 3 + .1, .8, .3), STEEL, bevel=.05, q=q)
            face = Place(0, 0, .365, parent=s)
            for j in range(3):
                walls.decal(face, [(-.5 + j * .36, 1.1, 0), (-.36 + j * .36, 1.36, 0), (-.2 + j * .36, 1.36, 0), (-.34 + j * .36, 1.1, 0)], PAINT)
        walls.box(s, (0, 5.2, .35), (w - .02, .34, .8), STEEL, bevel=.06, q=q)
        walls.box(s, (0, 5.0, -.02), (w * .6, .07, .06), MINT, bevel=0, glow=1)
        for k in range(3):                                 # the top row is broken here and there
            hh = q.choice((.95, .95, .95, .55, .3))
            walls.box(s, ((k - 1) * w / 3, 5.38 + hh / 2, .45), (w / 3 - .05, hh, .5), q.choice((CONCRETE, CONCRETE2, PANEL)), bevel=.08, chip=.04, q=q)
        ivy(q, Place(q.uniform(-.8, .8), 5.5, .06, parent=s), w * .8, q.uniform(2.6, 4.6), 80, size=(.18, .36))
        if q.random() < .6:
            crown(q, s @ (q.uniform(-1.4, 1.4), 6.0, .5), q.uniform(.6, 1.1), .55, 12)
        for _ in range(5):
            p = s @ (q.uniform(-w / 2, w / 2), 0, q.uniform(-.35, -.1))
            fern(q, p, q.uniform(.5, .9), 7) if q.random() < .5 else grass(q, p, q.uniform(.4, .7), 6, .3)


def make_ribs():
    """What is left of the roof."""
    q = random.Random(43)
    for i, z in enumerate((-15.5, -7.5, .5, 8.5, 16.5)):
        for s in (-1, 1):
            foot = Place(s * (WIDTH / 2 - .35), 0, z)
            solid('Costola', foot, (0, 3.5, 0), (.8, 7, .7))
            built.box(foot, (0, .3, 0), (1.0, .7, .95), CONCRETE3, bevel=.10, q=q)
            built.box(foot, (0, 3.6, 0), (.6, 6.6, .55), STEEL, bevel=.08, q=q)
            built.box(foot, (-s * .32, 3.4, 0), (.05, 3.2, .10), MINT, bevel=0, glow=1)
            stains(q, built, Place(0, 6.6, -.28, parent=foot), .5, 4, 4, STEEL)
            # Segments that bend inwards. On two ribs the middle has fallen.
            reach = (3, 5, 2, 5, 3)[i]
            p, angle = foot @ (0, 6.8, 0), 62.0
            for k in range(reach):
                step = Vector((-s * math.cos(math.radians(angle)), math.sin(math.radians(angle)), 0)) * 2.45
                middle = p + step / 2
                built.box(Place(*middle, 0, 0, -s * angle), (0, 0, 0), (2.5, .55 - k * .03, .5), q.choice((STEEL, STEEL, CONCRETE3)), bevel=.08, chip=.03, q=q)
                if k % 2 == 1:
                    hanging(q, Place(*(middle - Vector((0, .3, 0)))), q.uniform(.9, 2.0))
                if q.random() < .5:
                    crown(q, middle + Vector((0, .35, 0)), q.uniform(.45, .8), .45, 9)
                p, angle = p + step, angle - 15.5
            if reach < 5:
                for _ in range(3):
                    bar = Vector((-s * q.uniform(.3, .8), q.uniform(-.5, .1), q.uniform(-.2, .2)))
                    built.tube([p, p + bar * .6, p + bar], [.03] * 3, RUST, 4)
            ivy(q, Place(0, 6.4, -.30, parent=foot), .6, 4.2, 34, size=(.14, .28))


# ---------------------------------------------------------------- the city around

def make_city():
    q = random.Random(47)
    for i in range(34):
        a = i * 2 * math.pi / 34 + q.uniform(-.06, .06)
        ring = i % 3
        p = polar((36, 50, 68)[ring] + q.uniform(-2, 5), a)
        w, h = q.uniform(6.5, 10) * (1 + .25 * ring), (q.uniform(13, 20), q.uniform(22, 32), q.uniform(32, 52))[ring]
        haze = (.14, .32, .50)[ring]
        color = mix(q.choice((CONCRETE, CONCRETE2, CONCRETE3, STEEL, PANEL)), SKY, haze)
        dark = mix(mix(color, DARK, .5), SKY, haze * .4)
        at = Place(p.x, -4, p.z, math.degrees(a) + q.uniform(-14, 14), 0, q.uniform(-6, 6) if i % 7 == 0 else 0)
        for k in range(4):
            x, z = (k % 2 - .5) * w / 2, (k // 2 - .5) * w / 2
            top = h * q.uniform(.8, 1)
            far.box(at, (x, top / 2, z), (w / 2, top, w / 2), shade(q, color, .04), bevel=0)
            if q.random() < .5:
                crown(q, at @ (x, top, z), w * q.uniform(.18, .3), .55, 0, far, haze)
        for f in range(2, int(h * .76 / 2.8)):
            for k in range(4):
                if q.random() < .85:
                    face, y, m = Place(0, 0, 0, 90 * k, parent=at), f * 2.8, w * q.uniform(.3, .44)
                    far.decal(face, [(-m, y, -w / 2 - .04), (-m, y + 1.3, -w / 2 - .04), (m, y + 1.3, -w / 2 - .04), (m, y, -w / 2 - .04)], dark)
    for _ in range(46):
        p = polar(q.uniform(29, 58), q.uniform(0, 6.283))
        crown(q, (p.x, q.uniform(-1, 3), p.z), q.uniform(2.4, 4.6), .7, 0, far, min(.5, (p.length - 24) / 90))
    far.add([(-110, -1, -110), (-110, -1, 110), (110, -1, 110), (110, -1, -110)], [[0, 1, 2, 3]], mix(LEAF[0], SKY, .35))


bpy.ops.wm.read_factory_settings(use_empty=True)
solid('Pavimento', WORLD, (0, -.5, 0), (WIDTH + 2, 1, LENGTH + 2))
make_floor()
make_range()
make_platform()
make_track(5.5, -2.0, 3.0)
make_crates()
make_barrier(Place(-4.4, 0, -12.6, -14), 51)
make_barrier(Place(4.6, 0, -11.2, 18), 52)
make_barrier(Place(-1.6, 0, 9.6, 6), 53)
make_planter(Place(-8.6, 0, -17.6, 9), 54)
make_planter(Place(8.8, 0, -17.4, -12), 55)
make_planter(Place(-8.7, 0, 17.3, 20), 56)
make_wall('Parete_Fondo', Place(0, 0, LENGTH / 2, 0), WIDTH, 1)
make_wall('Parete_Inizio', Place(0, 0, -LENGTH / 2, 180), WIDTH, 2)
make_wall('Parete_Destra', Place(WIDTH / 2, 0, 0, 90), LENGTH, 3)
make_wall('Parete_Sinistra', Place(-WIDTH / 2, 0, 0, 270), LENGTH, 4)
make_ribs()
make_city()
save(OUT)
