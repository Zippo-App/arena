"""Makes the model and the textures of Fuoco on the body shared by every character.

    blender -b ArtSource/Blender/CHR_Fuoco_v001.blend -P Tools/Blender/fuoco.py -- ArtSource/Blender/CHR_Fuoco_v002.blend
    blender -b ArtSource/Blender/CHR_Fuoco_v002.blend -P Tools/Blender/arena_pipeline.py -- export

A furnace that walks: a dark helmet with burning eyes, horns and a crest of flames, red plates that end in points, closed
bracers with slots of embers and a boiler with two exhausts on the back. The body of every character comes from the
first version of this one, so that file stays.
Needs numpy and Pillow in the Python of Blender.
"""
import math
import sys
from pathlib import Path

import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from personaggio import C, CELLS, SIZE, TURN, Parts, attach, base_picture, bone, circle, finish, noise, places, step, worn  # noqa: E402

OUT = Path(sys.argv[-1]).resolve()

RED, WINE, COAL = (.68, .095, .055), (.40, .065, .060), (.185, .155, .165)
IRON, ORANGE = (.36, .315, .310), (.90, .34, .06)
GLOW = (1.0, .50, .10)
UNDER_PAINT = (.42, .36, .33)
# Places in the texture of the parts.
SHELL, PLATE, METAL, RUBBER, FLAME, LIGHT, DARK_RED, EMBERS, TIP = range(9)

HEAD, CHEST, BACK, HIPS = ({bone(name): 1} for name in ("Head", "Spine2", "Spine1", "Hips"))
UP, FRONT = Vector((0, 0, 1)), Vector((0, -1, 0))
SIDES = ((1, "Left"), (-1, "Right"))
parts = Parts(5)

# ---------------------------------------------------------------- helmet

CENTER = Vector((0, .014, 1.640))


def dome(turn, rise, out=0.0):
    """A point of the helmet: turn from the front to the side, rise from the middle to the top. Degrees."""
    turn, rise = math.radians(turn), math.radians(rise)
    # Narrow at the jaw and longer behind.
    slim = 1 - .24 * max(0, -math.sin(rise)) ** 1.2
    x, y = math.sin(turn) * math.cos(rise), -math.cos(turn) * math.cos(rise)
    return CENTER + Vector((x * (.118 * slim + out), y * ((.138 if y < 0 else .150) * slim + out), math.sin(rise) * (.142 + out)))


parts.tube([[dome(i * 22.5, -62 + 150 * k / 8) for i in range(16)] for k in range(9)], SHELL, HEAD)
for side, _ in SIDES:
    s = lambda points, out: [dome(side * a, r, out) for a, r in points]
    look = lambda a, r: dome(side * a, r, .1) - dome(side * a, r)
    # The brow comes down to the nose and goes up to the horn, so the eyes look angry.
    parts.hull(s(((1, 12), (4, -2), (30, 13), (58, 24), (62, 40), (34, 40), (1, 36)), .004) + s(((3, 14), (6, 4), (30, 18), (54, 29), (34, 34), (3, 30)), .021), PLATE, HEAD)
    parts.hull(s(((8, -7), (13, -12), (34, -6), (43, 7), (28, 4)), .000) + s(((10, -7.5), (14, -11), (33, -5), (39, 5), (28, 2)), .010), LIGHT, HEAD)
    # Cheeks: two plates, one over the other.
    parts.hull(s(((16, -20), (44, -11), (72, 6), (84, -8), (72, -38), (30, -50), (18, -40)), .002) + s(((22, -24), (44, -17), (68, -4), (74, -12), (64, -34), (32, -43), (24, -37)), .019), METAL, HEAD)
    parts.hull(s(((60, 12), (100, 22), (128, 4), (118, -26), (86, -34), (74, -10)), .001) + s(((68, 9), (98, 17), (120, 2), (112, -20), (88, -26), (80, -8)), .015), DARK_RED, HEAD)
    for x0, x1, r, cell in ((.112, .140, .031, METAL), (.136, .1445, .020, LIGHT)):
        parts.tube([circle((side * x, .032, 1.628), r, 8, "x") for x in (x0, x1)], cell, HEAD)
    horn = [(side * x, y, z) for x, y, z in ((.088, -.022, 1.722), (.128, .018, 1.768), (.150, .085, 1.815), (.142, .165, 1.880))]
    parts.blade(horn, .029, .017, (METAL, METAL, TIP), HEAD, (0, 0, 1), 9, .2)
    # Low flames behind the ears.
    for (y, z), reach in (((.095, 1.700), .125), ((.110, 1.640), .100)):
        parts.blade([(side * .086, y, z), (side * .108, y + reach * .5, z + .016), (side * .098, y + reach, z + .055)], .026, .010, (PLATE, FLAME), HEAD, (1, 0, 0), 6)

# The mask on the mouth, with embers behind a grille.
parts.hull([dome(a, r, .004) for a in (-26, 26) for r in (-22, -56)] + [dome(a, -20, .020) for a in (-9, 9)] + [dome(a, -40, .040) for a in (-13, 13)] + [dome(a, -58, .026) for a in (-10, 10)], METAL, HEAD)
for x in (-.0195, -.0065, .0065, .0195):
    parts.hull([p + Vector((x + d, y, 0)) for p in (dome(0, -45, .036), dome(0, -29, .032)) for d in (-.0032, .0032) for y in (-.007, .012)], LIGHT, HEAD)

# The crest: five tongues of fire from the forehead to the nape.
for turn, rise, length, sweep in ((0, 46, .062, .070), (0, 70, .092, .110), (180, 80, .108, .135), (180, 56, .096, .130), (180, 32, .072, .100)):
    root = dome(turn, rise, -.012)
    up = (root - CENTER).normalized()
    parts.blade([root, root + up * length * .5 + Vector((0, sweep * .30, 0)), root + up * length * .62 + Vector((0, sweep, length * .42))], .034, .015, (DARK_RED, PLATE, TIP), HEAD, (1, 0, 0), 9, .28)

# ---------------------------------------------------------------- neck and chest

NECK = Vector((0, .026, 1.478))
rings = []
for i in range(18):
    a = i * TURN / 18
    out = Vector((math.cos(a), math.sin(a) * .92, 0))
    # High behind and on the sides, open in front.
    high = .034 + .040 * max(0, out.y + .35)
    drop = UP * (-.034 * max(0, -out.y) ** 2)
    rings.append([NECK + out * r + UP * z + drop for r, z in ((.150, -.020), (.158, .006), (.140, high), (.124, high - .004), (.112, .010), (.118, -.016))])
parts.tube(rings, METAL, CHEST, closed=True)
parts.tube([[NECK + Vector((math.cos(a) * r, math.sin(a) * r * .95, z)) for a in (i * TURN / 14 for i in range(14))] for r, z in ((.100, .000), (.094, .040), (.100, .070))], RUBBER, {bone("Spine2"): .5, bone("Neck"): .5})

for side, _ in SIDES:
    p = lambda x, y, z: Vector((side * x, y, z))
    parts.plate([p(.014, -.132, 1.432), p(.105, -.118, 1.462), p(.158, -.078, 1.420), p(.150, -.092, 1.335), p(.086, -.128, 1.296), p(.030, -.136, 1.330)], p(.22, -1, .10), .026, PLATE, CHEST, .14)
    parts.plate([p(.050, -.122, 1.288), p(.130, -.100, 1.318), p(.128, -.088, 1.268), p(.066, -.112, 1.236)], p(.2, -1, -.1), .016, DARK_RED, CHEST)
# The heart of the furnace.
heart = Vector((0, -.128, 1.352))
for r, y0, y1, cell in ((.045, .030, -.026, METAL), (.033, -.020, -.032, EMBERS)):
    parts.tube([[heart + q for q in circle((0, y, 0), r * k, 6, "y", TURN / 12)] for y, k in ((y0, 1.1), (y1, 1))], cell, CHEST)
for a in (30, 90, 150):
    d = Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a))))
    n = Vector((-d.z, 0, d.x)) * .0036
    parts.hull([heart + d * r + n * k + Vector((0, y, 0)) for r in (-.036, .036) for k in (-1, 1) for y in (-.024, -.038)], METAL, CHEST)

# ---------------------------------------------------------------- boiler on the back

parts.plate([(-.085, .128, 1.440), (.085, .128, 1.440), (.108, .128, 1.330), (.060, .122, 1.190), (-.060, .122, 1.190), (-.108, .128, 1.330)], (0, 1, 0), .040, METAL, BACK, .12)
parts.tube([circle((0, y, 1.322), r, 12, "y") for y, r in ((.150, .076), (.205, .080), (.232, .066), (.238, .050))], PLATE, BACK)
parts.tube([circle((0, y, 1.322), r, 12, "y") for y, r in ((.230, .047), (.2415, .045))], EMBERS, BACK)
for k in range(3):
    d = Vector((math.cos(k * TURN / 6 + .52), 0, math.sin(k * TURN / 6 + .52)))
    n = Vector((-d.z, 0, d.x)) * .0045
    parts.hull([Vector((0, y, 1.322)) + d * r + n * j for r in (-.052, .052) for j in (-1, 1) for y in (.234, .250)], METAL, BACK)
for side, _ in SIDES:
    lean = Matrix.Rotation(side * .34, 3, "Y") @ Matrix.Rotation(-.20, 3, "X")
    base = Vector((side * .098, .172, 1.330))
    at = lambda q: base + lean @ Vector(q)
    for r0, r1, z0, z1, cell in ((.036, .036, -.120, .120, METAL), (.045, .045, -.085, -.045, PLATE), (.045, .045, .055, .095, PLATE), (.030, .030, .115, .185, RUBBER), (.034, .044, .180, .226, METAL), (.036, .036, .220, .2275, EMBERS), (.024, .036, -.150, -.120, DARK_RED)):
        parts.tube([[at(q) for q in circle((0, 0, z), r, 9)] for z, r in ((z0, r0), (z1, r1))], cell, BACK)
    parts.pipe([(side * x, y, z) for x, y, z in ((.066, .190, 1.196), (.130, .165, 1.170), (.165, .080, 1.180), (.150, -.030, 1.210))], .012, RUBBER, BACK, 12, 6)

# ---------------------------------------------------------------- arms

for side, name in SIDES:
    arm, fore = {bone(name + "Arm"): .62, bone(name + "Shoulder"): .38}, {bone(name + "ForeArm"): 1}
    # Shoulders: three plates like tiles, each one ends in points, with embers in between.
    for k, (x0, x1, r0, r1, lift, cell) in enumerate(((.196, .306, .088, .078, .000, DARK_RED), (.160, .262, .100, .096, .012, PLATE), (.128, .214, .106, .118, .028, PLATE))):
        grid = []
        for r in range(4):
            t, row = r / 3, []
            for c in range(11):
                s = c / 10
                a = math.radians(-84 + 168 * s)
                # The outer border goes in and out like a flame.
                point = .024 * abs(((s * 3) % 1) - .5) * 2 * t ** 2
                radius = r0 + (r1 - r0) * t + .010 * math.sin(t * math.pi)
                row.append(Vector((side * (x0 + (x1 - x0) * t + .014 - point), .040 + math.sin(a) * radius * 1.04, 1.438 + lift + math.cos(a) * radius * .96)))
            grid.append(row if side < 0 else row[::-1])
        parts.sheet(grid, .010, cell, arm, METAL)
    parts.sheet([[Vector((side * x, .040 + math.sin(a) * r * 1.04, 1.440 + math.cos(a) * r)) for a in (math.radians(-70 + 140 * c / 8) * (1 if side < 0 else -1) for c in range(9))] for x, r in ((.205, .100), (.236, .1035))], .006, LIGHT, arm)
    parts.blade([(side * .165, .040, 1.545), (side * .215, .052, 1.592), (side * .268, .085, 1.660)], .036, .012, (PLATE, FLAME, TIP), arm, (0, 1, 0), 8)

    # Closed bracers: a ring on the elbow, a barrel with slots of embers and a cuff that opens over the hand.
    axis = lambda x: Vector((side * x, .05 - (x - .41) * .125, 1.425))
    ring = lambda x, r, n=10: [axis(x) + Vector((0, math.cos(b) * r, math.sin(b) * r * .94)) for b in (j * TURN / n + .31 for j in range(n))]
    parts.tube([ring(x, r) for x, r in ((.440, .052), (.456, .068), (.486, .070), (.500, .060))], METAL, fore)
    parts.tube([ring(x, r) for x, r in ((.488, .060), (.500, .0655), (.590, .0610), (.606, .054))], EMBERS, fore)
    for j in range(5):                                      # plates around it, the embers are seen between them
        b0, b1 = (j + .10) * TURN / 5 + .2, (j + .90) * TURN / 5 + .2
        rows = []
        for x, r in ((.480, .0755), (.540, .0765), (.612, .0700)):
            row = [axis(x) + Vector((0, math.cos(b) * r, math.sin(b) * r * .94)) for b in (b0 + (b1 - b0) * i / 3 for i in range(4))]
            rows.append(row if side > 0 else row[::-1])
        parts.sheet(rows, .009, PLATE if j % 2 == 0 else DARK_RED, fore, METAL)
    parts.tube([ring(x, r) for x, r in ((.600, .058), (.608, .073), (.650, .078), (.655, .070), (.640, .056))], METAL, fore)
    parts.tube([ring(x, r) for x, r in ((.622, .0772), (.632, .0785))], LIGHT, fore)
    parts.blade([(side * .575, .088, 1.470), (side * .490, .118, 1.492), (side * .390, .165, 1.540)], .036, .010, (PLATE, FLAME, TIP), fore, (0, .4, -1), 9)

    # ------------------------------------------------------------ legs
    shin, thigh = {bone(name + "Leg"): 1}, {bone(name + "UpLeg"): 1}
    p = lambda x, y, z: Vector((side * x, y, z))
    parts.plate([p(.072, -.070, .560), p(.118, -.076, .612), p(.166, -.066, .560), p(.156, -.074, .490), p(.120, -.080, .440), p(.082, -.074, .490)], FRONT, .034, PLATE, shin, .22, ridge=[p(.120, -.126, .535)])
    parts.hull([p(.120 + x, -.112 + y, z) for x, z in ((0, .578), (.016, .545), (0, .500), (-.016, .545)) for y in (-.004, .012)], LIGHT, shin)
    parts.blade([p(.196, .010, .420), p(.216, .046, .470), p(.214, .088, .560)], .030, .010, (PLATE, FLAME, TIP), shin, (1, 0, 0), 7)
    parts.plate([p(.200, -.040, .930), p(.214, .050, .930), p(.226, .046, .800), p(.214, -.010, .745), p(.206, -.050, .810)], p(1, -.15, .10), .016, PLATE, thigh, .16)

# ---------------------------------------------------------------- belt

rings = []
for i in range(20):
    a = i * TURN / 20
    out, n = Vector((math.cos(a) * .158, .012 + math.sin(a) * .118, 1.030)), Vector((math.cos(a), math.sin(a), 0))
    rings.append([out + n * d + UP * z for d, z in ((0, -.022), (.014, -.018), (.014, .018), (0, .022), (-.02, 0))])
parts.tube(rings, RUBBER, HIPS, closed=True)
for a in (-148, -118, -62, -32, 32, 90, 148):
    a = math.radians(a)
    n, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
    q = Vector((math.cos(a) * .172, .012 + math.sin(a) * .132, 1.030))
    parts.plate([q + s * x + UP * z for x, z in ((-.030, .024), (.030, .024), (.030, -.020), (0, -.042), (-.030, -.020))], n, .018, METAL, HIPS, .2, .006)
buckle = Vector((0, -.128, 1.030))
parts.plate([buckle + Vector((x, 0, z)) for x, z in ((-.044, .026), (.044, .026), (.036, -.026), (0, -.058), (-.036, -.026))], FRONT, .022, PLATE, HIPS, .2)
parts.hull([buckle + Vector((x, y, z)) for x, z in ((0, .014), (.012, -.006), (0, -.034), (-.012, -.006)) for y in (-.020, -.028)], LIGHT, HIPS)

# ---------------------------------------------------------------- textures

body, kit = attach(parts)
atlas, light = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
down, across = np.mgrid[0:C, 0:C] / (C - 1.)
paint = lambda color, seed, scratches=22: worn(color, C, seed, scratches, UNDER_PAINT)


def embers():
    """Coal with bright cracks. Returns its light too."""
    field = noise(C, 7, 3) * .6 + noise(C, 15, 4) * .4
    crack = np.abs(np.mod(field * 5, 1) - .5)
    p = np.empty((C, C, 3), np.float32)
    p[:] = np.array(GLOW) * (.86, .62, .5)
    p[crack < .20] = np.array(GLOW)
    p[crack > .36] = np.array(WINE) * 1.2
    glow = np.zeros_like(p)
    glow[crack <= .36] = np.array(GLOW) * .40
    glow[crack < .20] = np.array(GLOW) * .80
    return p, glow


def flame():
    p = paint(RED, 71, 10)
    p[noise(C, 9, 8) > .50] = np.array(ORANGE)
    return p


coal, coal_light = embers()
cells = {SHELL: paint(COAL, 13), PLATE: paint(RED, 29), METAL: paint(IRON, 37), RUBBER: paint((.125, .112, .120), 41), FLAME: flame(), LIGHT: np.full((C, C, 3), GLOW, np.float32),
         DARK_RED: paint(WINE, 53), EMBERS: coal, TIP: paint(ORANGE, 61, 8)}
lights = {LIGHT: np.array(GLOW) * .85, EMBERS: coal_light, TIP: np.array(ORANGE) * .22}
for target, pictures in ((atlas, cells), (light, lights)):
    for cell, picture in pictures.items():
        y, x = cell // CELLS * C, cell % CELLS * C
        target[y:y + C, x:x + C] = picture


def paint_body():
    base = base_picture()
    place = places(body, SIZE)
    covered = np.isfinite(place[..., 0])
    x, y, z = np.nan_to_num(place, nan=9.).transpose(2, 0, 1)
    side = np.abs(x)
    tone = base @ np.array([.3, .59, .11], np.float32)
    plate = step(.36, .47, tone)[..., None]
    shade = np.clip(tone / .63, 0, 1.25)[..., None]

    # The borders between the colours are teeth of flame.
    around = np.arctan2(y - .02, x)
    teeth = .030 * np.abs(np.mod(around * 2.2, 1) - .5) * 2
    color = np.empty_like(base)
    color[:] = COAL
    for where, tint in (
            ((side < .26) & (z > 1.20), IRON),                                     # chest and belly
            ((side < .26) & (z > 1.36), WINE),
            ((side < .26) & (z > 1.02) & (z <= 1.20), COAL),
            ((side >= .05) & (z <= 1.00) & (z > .78 + teeth), IRON),               # thighs
            ((z <= .78 + teeth) & (z > .66 + teeth), RED),
            ((z <= .66 + teeth) & (z > .40), COAL),
            ((z <= .40) & (z > .20 + teeth), RED),
            ((z <= .20 + teeth) & (z > .17 + teeth), ORANGE),
            ((z <= .17 + teeth), IRON),
            ((side > .15) & (side < .43) & (z > 1.40), WINE),                      # arms
            ((side >= .43) & (z > 1.30), COAL),
            ((side >= .672) & (z > 1.440), RED)):                                  # the back of the hand
        color[where] = tint
    cloth = tone[..., None] * np.array((.62, .54, .56), np.float32)
    result = cloth * (1 - plate) + color * shade * plate

    # Few thin lines of light, broken like cracks.
    line = np.zeros_like(x)

    def draw(distance, where, width=.0045):
        np.maximum(line, np.clip(1.6 - np.abs(distance) / width, 0, 1) * where, out=line)

    zig = lambda v, size, many: size * (np.abs(np.mod(v * many, 1) - .5) * 4 - 1)
    front = y < .02
    draw(side - .052 - zig(z, .012, 9), front & (z < 1.27) & (z > 1.07))
    draw(side - .138 - zig(z, .014, 7), front & (z < .96) & (z > .69))
    draw(side - .128 - zig(z, .010, 10), front & (z < .42) & (z > .21))
    draw(z - 1.300 - zig(side, .010, 12), ~front & (side < .16))
    core = np.clip(line, 0, 1)[..., None]
    mix = step(0, .35, core)
    result = result * (1 - mix) + np.array(GLOW) * mix
    result[~covered] = base[~covered]
    return result, np.array(GLOW) * mix * .8


painted, shining = paint_body()
finish("Fuoco", body, kit, {"Body": painted, "Parts": atlas}, {"Body": shining, "Parts": light}, OUT)
