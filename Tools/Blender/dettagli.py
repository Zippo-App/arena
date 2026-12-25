"""Dressing that makes an arena look lived in: water, cloth, cables, pipes, litter and birds.

Used by the scripts that build the arenas, not on its own. Nothing here has collisions, so it stays flat on the ground,
against a wall or above the heads.

Some of it moves. The movement is in the shader Arena/Flat, which reads the kind from a number in every point:
  0 still   0-1 cloth and cables, more is freer   2 still water   3 falling water   4 broken light   10+ birds
"""
import math

from mathutils import Vector

from scenografia import *

WATER, FALL, FLICKER, BIRD = 2, 3, 4, 10
AMBER = (1.0, .72, .38)
CLOTHS = ((.62, .27, .20), (.24, .42, .45), (.74, .56, .25), (.66, .64, .57))


# ---------------------------------------------------------------- water

def puddle(q, x, z, size, y=.012):
    """Wet ground, then water with a broken outline."""
    turned = q.uniform(0, 6.283)
    waves = [(k, q.uniform(.05, .16), q.uniform(0, 6.283)) for k in (2, 3, 5)]
    def outline(scale, height):
        points = []
        for i in range(22):
            a = i * 2 * math.pi / 22
            r = size * scale * (1 + sum(w * math.sin(a * k + p) for k, w, p in waves))
            u, v = math.cos(a) * r, math.sin(a) * r * .62
            points.append(Vector((x + u * math.cos(turned) - v * math.sin(turned), height, z + u * math.sin(turned) + v * math.cos(turned))))
        return points[::-1]
    floor.add(outline(1.16, y - .004), [list(range(22))], mix(ASPHALT, SOIL, .45))
    floor.add(outline(1, y), [list(range(22))], mix(SKY, TEAL, .55), move=WATER)


def waterfall(q, place, height, width):
    """Falls from the origin of the place along the wall, into a pool at its foot."""
    columns, rows = 6, 9
    points = []
    for r in range(rows + 1):
        t = r / rows
        for c in range(columns + 1):
            x = (c / columns - .5) * width * (.8 + .5 * t)
            out = -.42 * math.sqrt(t) - .10 * math.sin(c * 2.1 + r * .4)
            points.append(place @ (x, -height * t, out))
    faces = [[r * (columns + 1) + c, r * (columns + 1) + c + 1, (r + 1) * (columns + 1) + c + 1, (r + 1) * (columns + 1) + c] for r in range(rows) for c in range(columns)]
    built.add(points, faces, mix(SKY, TEAL, .3), move=FALL)
    for _ in range(12):                                   # foam where it lands
        p = place @ (q.uniform(-.6, .6) * width, -height + .02, -.5 + q.uniform(-.25, .2))
        s = q.uniform(.08, .2)
        floor.add([p + Vector((math.cos(k * 1.047) * s, .012, math.sin(k * 1.047) * s)) for k in range(6)][::-1], [list(range(6))], (.92, .97, .95))


# ---------------------------------------------------------------- cloth and cables

def cable(a, b, sag, radius=.022, color=DARK, shape=None, parts=14):
    """Hangs between two points. Returns the points and how freely they move."""
    a, b = Vector(a), Vector(b)
    points = [a.lerp(b, i / parts) - Vector((0, sag * 4 * (i / parts) * (1 - i / parts), 0)) for i in range(parts + 1)]
    free = [.55 * 4 * (i / parts) * (1 - i / parts) for i in range(parts + 1)]
    (shape or built).tube(points, [radius] * len(points), color, 4, move=free)
    return points, free


def cloth(q, place, width, height, color, mark=None, torn=.25, shape=None, held=0.0):
    """Hangs down from its top edge, freer towards the bottom. Two layers, so that both sides have a border of ink."""
    columns, rows = 5, 8
    points, free = [], []
    ends = [1 - q.uniform(0, torn) for _ in range(columns + 1)]
    for r in range(rows + 1):
        t = r / rows
        for c in range(columns + 1):
            x = (c / columns - .5) * width
            points.append(place @ (x, -height * t * ends[c], .07 * math.sin(c * 1.9 + r * .7) * t))
            free.append(held + (1 - held) * .9 * t)
    faces, colors = [], []
    for r in range(rows):
        for c in range(columns):
            faces.append([r * (columns + 1) + c, r * (columns + 1) + c + 1, (r + 1) * (columns + 1) + c + 1, (r + 1) * (columns + 1) + c])
            tone = mix(color, DARK, .10 * (c % 2) + .10 * r / rows)
            if mark and (r in (1, rows - 2) or (r in (3, 4) and c in (1, 2, 3)) or (r == 5 and c == 2)):
                tone = mark
            colors.append(tone)
    (shape or walls).add(points, faces, colors, move=free)


def banner(q, place, width, height, color, mark=PANEL):
    """A long flag held by a bar that comes out of a wall."""
    walls.box(place, (0, .05, 0), (width + .3, .08, .08), STEEL, bevel=.02)
    for s in (-1, 1):
        walls.box(place, (s * (width / 2 + .05), .05, .25), (.06, .06, .5), STEEL, bevel=.01)
    cloth(q, place, width, height, color, mark)


def pennants(q, points, free, every=1):
    """Small flags on a cable."""
    for i in range(1, len(points) - 1, every):
        p, along = points[i], (points[i + 1] - points[i - 1]).normalized()
        w, h = q.uniform(.16, .22), q.uniform(.32, .50)
        built.add([p - along * w, p + along * w, p + Vector((0, -h, 0))], [[0, 1, 2]], q.choice(CLOTHS), move=[free[i], free[i], min(1, free[i] + .35)])


def lantern(q, p, free, drop=.5, color=AMBER):
    """A lamp on a wire. Moves as much as the cable that holds it."""
    p = Vector(p)
    built.tube([p, p - Vector((0, drop, 0))], [.012, .012], DARK, 3, move=free)
    at = Place(*(p - Vector((0, drop + .13, 0))), q.uniform(0, 90))
    built.box(at, (0, .14, 0), (.26, .05, .26), STEEL, bevel=.02, move=free)
    built.box(at, (0, 0, 0), (.17, .24, .17), color, bevel=.03, glow=1, move=free)
    built.box(at, (0, -.14, 0), (.22, .04, .22), STEEL, bevel=.01, move=free)


# ---------------------------------------------------------------- facades

def awning(q, place, width, color):
    """Striped cloth on a frame, above a door. The place is on the wall."""
    n = max(4, round(width / .38))
    for i in range(n):
        x0, x1 = (i / n - .5) * width, ((i + 1) / n - .5) * width
        c = shade(q, color if i % 2 else mix(PANEL, color, .15), .05)
        walls.add([place @ p for p in ((x0, 0, 0), (x1, 0, 0), (x1, -.42, -.95), (x0, -.42, -.95), (x1, -.66, -.97), (x0, -.66, -.97))],
                  [[0, 1, 2, 3], [3, 2, 4, 5]], [c, mix(c, DARK, .15)], move=[0, 0, .04, .04, .28, .28])
    for s in (-1, 1):
        walls.tube([place @ (s * width * .48, -.55, 0), place @ (s * width * .48, -.42, -.93)], [.02, .02], STEEL, 4)


def cooler(q, place):
    """Air conditioner with a grille, a run of rust and a pipe."""
    walls.box(place, (0, 0, -.2), (.85, .58, .4), mix(PANEL, CONCRETE, .4), bevel=.05, q=q)
    face = Place(0, 0, -.404, parent=place)
    walls.decal(face, [(math.cos(-k * .5236) * .21 - .12, math.sin(-k * .5236) * .21, 0) for k in range(12)], DARK)
    for k in range(3):
        walls.decal(face, [(.16, .12 - k * .1, 0), (.16, .16 - k * .1, 0), (.34, .16 - k * .1, 0), (.34, .12 - k * .1, 0)], DARK)
    rust(q, walls, Place(0, 0, -.41, parent=place), q.uniform(-.2, .2), -.2, .12)
    walls.tube([place @ (.36, -.25, -.12), place @ (.42, -.7, -.05), place @ (.42, -1.5, -.05)], [.03] * 3, DARK, 4)


def pipes(q, place, height, count=2):
    """Pipes along a wall, with rings."""
    for i in range(count):
        x, r = i * .24, q.uniform(.05, .085)
        color = q.choice((STEEL, RUST, mix(TEAL, STEEL, .5)))
        bend = q.uniform(.4, .8) * height
        d = q.choice((-1, 1)) * .22
        walls.tube([place @ (x, 0, -r), place @ (x, -bend, -r), place @ (x + d, -bend - .25, -r), place @ (x + d, -height, -r)], [r] * 4, color, 6, q)
        for k in range(int(height / 1.4)):
            y = -.6 - k * 1.4
            walls.box(place, (x + (d if -y > bend else 0), y, -r), (r * 3, .09, r * 2.6), mix(color, DARK, .3), bevel=.015)


def balcony(q, place, width):
    """Floor, railing and something that somebody left there."""
    walls.box(place, (0, 0, -.45), (width, .14, .95), CONCRETE2, bevel=.03, q=q)
    for i in range(int(width / .32) + 1):
        x = -width / 2 + .05 + i * (width - .1) / int(width / .32)
        walls.box(place, (x, .5, -.88), (.035, .9, .035), DARK, bevel=0)
    walls.box(place, (0, .97, -.88), (width, .06, .07), STEEL, bevel=.015, roll=q.uniform(-1, 1))
    ivy(q, Place(0, .1, -.95, parent=place), width * .8, 1.3, 26, size=(.16, .30))
    if q.random() < .6:                                   # clothes that nobody took back
        for k in range(3):
            cloth(q, Place((k - 1) * width * .28, .93, -.93, parent=place), .42, q.uniform(.6, .9), q.choice(CLOTHS), held=.1)


def lit_window(q, place, width, height):
    """Somebody still lives here: a warm light behind a frame."""
    broken = q.random() < .3
    walls.decal(place, [(-width / 2, 0, 0), (-width / 2, height, 0), (width / 2, height, 0), (width / 2, 0, 0)], mix(AMBER, RUST, .25), .55, move=FLICKER if broken else 0)
    for x in (-width / 2, 0, width / 2):
        walls.box(place, (x, height / 2, -.03), (.06, height, .06), DARK, bevel=0)
    for y in (0, height * .55, height):
        walls.box(place, (0, y, -.03), (width + .06, .06, .06), DARK, bevel=0)
    x = q.uniform(-.2, .2) * width                        # a curtain
    walls.decal(place, [(x, 0, -.012), (x - .05, height, -.012), (width / 2, height, -.012), (width / 2, 0, -.012)], mix(RUST, DARK, .3))


# ---------------------------------------------------------------- ground

def litter(q, p, size, tone):
    """A dead leaf on the ground."""
    a = q.uniform(0, 6.283)
    d, s = Vector((math.cos(a), 0, math.sin(a))) * size, Vector((-math.sin(a), 0, math.cos(a))) * size * .34
    p = Vector(p)
    lift = Vector((0, size * q.uniform(.08, .3), 0))
    green.add([p, p + d * .5 + s + lift, p + d, p + d * .5 - s + lift * .4], [[0, 1, 2], [0, 2, 3]], [tone, mix(tone, DARK, .2)])


def moss(q, p, size, tone):
    points = [Vector(p) + Vector((math.cos(-k * .698), 0, math.sin(-k * .698))) * size * q.uniform(.55, 1.1) for k in range(9)]
    floor.add(points, [list(range(9))], tone)


def manhole(q, p, radius=.42):
    p = Vector(p)
    for r, y, c in ((radius * 1.18, .003, mix(ASPHALT, DARK, .35)), (radius, .006, shade(q, STEEL, .1)), (radius * .82, .009, mix(STEEL, DARK, .35))):
        floor.add([p + Vector((math.cos(-k * .3927) * r, y, math.sin(-k * .3927) * r)) for k in range(16)], [list(range(16))], c)
    for k in range(-2, 3):
        w = math.sqrt(1 - (k / 3.2) ** 2) * radius * .7
        x = k * radius * .28
        floor.add([p + Vector(v) for v in ((x - .025, .012, -w), (x - .025, .012, w), (x + .025, .012, w), (x + .025, .012, -w))], [[0, 1, 2, 3]], mix(STEEL, PANEL, .3))


def grate(q, place, length=1.5, width=.42):
    floor.add([place @ v for v in ((-length / 2, .004, -width / 2), (-length / 2, .004, width / 2), (length / 2, .004, width / 2), (length / 2, .004, -width / 2))], [[0, 1, 2, 3]], DARK)
    n = int(length / .1)
    for k in range(n):
        x = -length / 2 + (k + .5) * length / n
        floor.add([place @ v for v in ((x - .022, .010, -width * .44), (x - .022, .010, width * .44), (x + .022, .010, width * .44), (x + .022, .010, -width * .44))], [[0, 1, 2, 3]], STEEL)


# ---------------------------------------------------------------- sky

def bird(q, index, radius, angle, height, size=.5):
    """Flies around the middle of the arena. The whole number tells its rhythm, the rest how far a point is on the wing."""
    at = Place(*polar(radius, angle, height), math.degrees(angle) + 90)
    kind = BIRD + index
    c = q.choice((DARK, mix(DARK, STEEL, .4), PANEL))
    s = size
    far.add([at @ v for v in ((0, 0, .55 * s), (.07 * s, .03 * s, 0), (0, .08 * s, 0), (-.07 * s, .03 * s, 0), (0, -.06 * s, 0), (.12 * s, 0, -.5 * s), (-.12 * s, 0, -.5 * s))],
            [[0, 1, 2], [0, 2, 3], [0, 4, 1], [0, 3, 4], [2, 1, 5], [2, 6, 3], [2, 5, 6], [4, 6, 5], [4, 5, 1], [4, 3, 6]], c, move=kind)
    for side in (-1, 1):
        far.add([at @ v for v in ((side * .05 * s, .03 * s, .22 * s), (side * .05 * s, .03 * s, -.16 * s), (side * .62 * s, .06 * s, -.10 * s), (side * .60 * s, .06 * s, .20 * s), (side * 1.25 * s, .02 * s, -.22 * s))],
                [[0, 1, 2, 3], [3, 2, 4]], [mix(c, PANEL, .1), c], move=[kind, kind, kind + .22, kind + .22, kind + .45])
