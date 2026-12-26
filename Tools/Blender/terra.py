"""Makes the model and the textures of Terra on the body shared by every character.

    blender -b ArtSource/Blender/CHR_Fuoco_v001.blend -P Tools/Blender/terra.py -- ArtSource/Blender/CHR_Terra_v002.blend
    blender -b ArtSource/Blender/CHR_Terra_v002.blend -P Tools/Blender/arena_pipeline.py -- export

A soldier of the quarry: a wide helmet with a yellow visor over a gas mask, shoulders like slabs of rock, gauntlets as big
as hammers and a hexagonal shell on the back with a yellow heart. Orange, brown and stone, with a green scarf.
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

ORANGE, BROWN, STONE = (.80, .47, .115), (.34, .215, .135), (.50, .455, .40)
DARK, GREEN, SAND = (.175, .150, .135), (.33, .44, .13), (.72, .60, .42)
GLOW = (1.0, .76, .16)
UNDER_PAINT = (.52, .47, .40)
# Places in the texture of the parts.
ROCK, PLATE, METAL, RUBBER, CLOTH, LIGHT, EARTH, HEART, GRASS = range(9)

HEAD, CHEST, BACK, HIPS = ({bone(name): 1} for name in ("Head", "Spine2", "Spine1", "Hips"))
UP, FRONT = Vector((0, 0, 1)), Vector((0, -1, 0))
SIDES = ((1, "Left"), (-1, "Right"))
parts = Parts(3)


def hexagon(center, radius, look="y", turn=0.0, tall=1.0):
    return circle(center, radius, 6, look, turn, tall)


def bolt(center, out, radius, cell, bones, high=.008):
    out = Vector(out).normalized()
    u = out.orthogonal().normalized()
    v = out.cross(u)
    parts.hull([Vector(center) + (u * math.cos(a) + v * math.sin(a)) * radius + out * h for a in (i * TURN / 6 for i in range(6)) for h in (-.006, high)], cell, bones)


# ---------------------------------------------------------------- helmet

CENTER = Vector((0, .012, 1.640))


def around(turn, radius, z, long=1.12):
    """A point on a ring of the helmet. Turn goes from the front to the side, in degrees."""
    a = math.radians(turn)
    return Vector((math.sin(a) * radius, CENTER.y - math.cos(a) * radius * long, z))


# Eight sides, like something cut from a block.
eight = [22.5 + i * 45 for i in range(8)]
twelve = [15 + i * 30 for i in range(12)]
parts.tube([[around(a, r, z) for a in twelve] for r, z in ((.098, 1.525), (.116, 1.560), (.122, 1.640), (.124, 1.690))], METAL, HEAD)
# The cap: low and wide, with a border that comes out and a slab on the top.
parts.tube([[around(a, r, z + .008 * math.cos(math.radians(a))) for a in twelve] for r, z in ((.128, 1.668), (.150, 1.676), (.154, 1.706), (.142, 1.722))], PLATE, HEAD)
parts.tube([[around(a, r, z) for a in twelve] for r, z in ((.140, 1.715), (.143, 1.745), (.118, 1.786), (.070, 1.802))], ROCK, HEAD)
parts.tube([[around(a, r, z, 1.25) for a in eight] for r, z in ((.078, 1.785), (.078, 1.806), (.062, 1.818))], PLATE, HEAD)
# The bill over the eyes.
parts.hull([around(a, r, z) for a, r, z in ((-52, .140, 1.712), (52, .140, 1.712), (-52, .140, 1.684), (52, .140, 1.684), (-34, .186, 1.690), (34, .186, 1.690), (-34, .184, 1.676), (34, .184, 1.676), (0, .196, 1.690), (0, .194, 1.676), (0, .146, 1.728))], ROCK, HEAD)
for a in (-150, -90, 90, 150, 180):
    bolt(around(a, .152, 1.692), around(a, 1, 0) - around(a, 0, 0), .0095, METAL, HEAD)
# The visor: a frame and one band of light that goes round the eyes.
turns = [-66 + 132 * i / 8 for i in range(9)]
parts.sheet([[around(a, .1285, z) for a in turns] for z in (1.662, 1.612)][::-1], .010, RUBBER, HEAD)
parts.sheet([[around(a * .93, .1335 + .004 * (r == 1), z + .006 * abs(a) / 66) for a in turns] for r, z in enumerate((1.622, 1.638, 1.654))], .006, LIGHT, HEAD)
parts.hull([around(a, r, z) for a, r, z in ((-5, .130, 1.606), (5, .130, 1.606), (-2.5, .144, 1.664), (2.5, .144, 1.664), (-5, .130, 1.664), (5, .130, 1.664), (-3.5, .146, 1.612), (3.5, .146, 1.612))], METAL, HEAD)
# The gas mask: a snout and two filters.
parts.hull([around(a, r, z) for a, r, z in ((-46, .120, 1.614), (46, .120, 1.614), (-20, .152, 1.610), (20, .152, 1.610), (-17, .168, 1.572), (17, .168, 1.572), (-22, .140, 1.518), (22, .140, 1.518), (-52, .112, 1.545), (52, .112, 1.545))], EARTH, HEAD)
snout = lambda r, y: circle((0, CENTER.y - y, 1.560), r, 8, "y", TURN / 16)
parts.tube([snout(r, y) for r, y in ((.034, .165), (.036, .198), (.030, .206))], METAL, HEAD)
for z in (1.547, 1.560, 1.573):
    parts.hull([(x, CENTER.y - y, z + d) for x in (-.020, .020) for y in (.200, .2095) for d in (-.003, .003)], RUBBER, HEAD)
for side, _ in SIDES:
    out = Vector((side * .78, -.52, -.34)).normalized()
    u = out.cross(UP).normalized()
    v = u.cross(out)
    root = Vector((side * .070, -.098, 1.560))
    can = lambda r, d: [root + out * d + (u * math.cos(i * TURN / 10) + v * math.sin(i * TURN / 10)) * r for i in range(10)]
    for ring, cell in ((((.028, .0), (.028, .030)), RUBBER), (((.037, .026), (.039, .060), (.034, .066)), GRASS), (((.024, .062), (.024, .071)), RUBBER)):
        parts.tube([can(r, d) for r, d in ring], cell, HEAD)
    for x0, x1, r, cell in ((.112, .146, .046, METAL), (.140, .152, .031, PLATE)):
        parts.tube([hexagon((side * x, .022, 1.630), r, "x") for x in (x0, x1)], cell, HEAD)

# ---------------------------------------------------------------- scarf

NECK = Vector((0, .024, 1.478))
for lift, size, lean, seed in ((.000, 1.0, .030, 0), (.030, .88, .014, 2)):
    rings = []
    for i in range(18):
        a = i * TURN / 18
        out = Vector((math.cos(a), math.sin(a) * .94, 0))
        fold = .007 * math.sin(a * 5 + seed)
        base = NECK + UP * (lift + fold - lean * max(0, -out.y))
        rings.append([base + out * (r * size + fold * .6) + UP * z for r, z in ((.128, -.024), (.154, -.012), (.158, .012), (.136, .032), (.112, .026), (.108, -.010))])
    parts.tube(rings, CLOTH, CHEST, closed=True)
parts.hull([(-.050 + x, -.150 + y, z) for x, y, z in ((-.024, 0, 1.462), (.026, -.004, 1.466), (.030, -.004, 1.430), (-.020, 0, 1.426), (0, -.026, 1.446), (0, .02, 1.446))], CLOTH, CHEST)
for x, tip, turn in ((-.066, 1.312, -.10), (-.034, 1.342, .10)):
    parts.sheet([[Vector((x + turn * t * .4 + s * (.022 + .008 * t), -.150 - .012 * math.sin(t * 3), 1.440 + (tip - 1.440) * t + (.018 * abs(s) if t == 1 else 0))) for s in (-1, 0, 1)] for t in (0, .5, 1)][::-1], .006, CLOTH, CHEST)

# ---------------------------------------------------------------- chest

for side, _ in SIDES:
    p = lambda x, y, z: Vector((side * x, y, z))
    parts.plate([p(.010, -.128, 1.420), p(.098, -.116, 1.446), p(.160, -.076, 1.420), p(.158, -.086, 1.322), p(.104, -.118, 1.288), p(.010, -.132, 1.300)], p(.16, -1, .06), .032, ROCK, CHEST, .13)
    parts.plate([p(.110, -.128, 1.404), p(.150, -.108, 1.396), p(.148, -.112, 1.330), p(.108, -.132, 1.316)], p(.30, -1, .06), .024, PLATE, CHEST, .16)
    parts.plate([p(.010, -.122, 1.276), p(.112, -.106, 1.264), p(.100, -.100, 1.214), p(.010, -.112, 1.204)], p(.10, -1, -.06), .020, EARTH, CHEST, .14)
    bolt(p(.040, -.160, 1.405), FRONT, .009, METAL, CHEST)

# ---------------------------------------------------------------- shell on the back: six slabs around a yellow heart

MIDDLE = Vector((0, .150, 1.315))
parts.tube([hexagon(MIDDLE + Vector((0, y, 0)), r, "y", TURN / 12, 1.06) for r, y in ((.150, -.040), (.165, -.005), (.160, .012))], METAL, BACK)
for k in range(6):
    a, w = k * TURN / 6 + TURN / 12, TURN / 12
    d = lambda angle, r: MIDDLE + Vector((math.cos(angle) * r, 0, math.sin(angle) * r * 1.06))
    far = .206 if k in (1, 4) else .192
    slab = [d(a - w * .80, .070), d(a + w * .80, .070), d(a + w * .88, far * .92), d(a + w * .30, far), d(a - w * .30, far), d(a - w * .88, far * .92)]
    parts.plate(slab, Vector((math.cos(a) * .32, 1, math.sin(a) * .32)), .044 if k % 2 else .034, PLATE if k % 2 else ROCK, BACK, .15, .030)
parts.tube([hexagon(MIDDLE + Vector((0, y, 0)), r, "y", TURN / 12, 1.06) for r, y in ((.074, .000), (.070, .050), (.056, .066))], METAL, BACK)
parts.tube([hexagon(MIDDLE + Vector((0, y, 0)), r, "y", TURN / 12, 1.06) for r, y in ((.048, .050), (.048, .068), (.030, .080))], HEART, BACK)

# ---------------------------------------------------------------- arms

for side, name in SIDES:
    arm, fore, hand = {bone(name + "Arm"): .62, bone(name + "Shoulder"): .38}, {bone(name + "ForeArm"): 1}, {bone(name + "Hand"): 1}
    q = lambda x, y, z: Vector((side * x, y, z))
    # A shoulder is a slab of rock with a thick orange one over it.
    low = [(-.092, 1.452), (-.086, 1.520), (-.040, 1.558), (.110, 1.558), (.160, 1.520), (.166, 1.452)]
    parts.hull([q(x + (.012 if z < 1.5 else 0), .040 + (y - .038) * k, z) for x, k in ((.176, 1.0), (.298, .90)) for y, z in low] + [q(.322, .040 + y, z) for y, z in ((-.070, 1.455), (.070, 1.455), (.052, 1.512), (-.052, 1.512))], ROCK, arm)
    parts.hull([q(x, .040 + y * k, z + lift) for x, k, lift in ((.150, 1.0, .004), (.262, .90, -.010)) for y, z in ((-.104, 1.516), (-.066, 1.574), (.066, 1.574), (.104, 1.516))] + [q(.170, .040 + y, 1.592) for y in (-.044, .044)] + [q(.238, .040 + y, 1.580) for y in (-.040, .040)], PLATE, arm)
    parts.hull([q(x, .040 + y, z) for x, z in ((.312, 1.494), (.330, 1.462)) for y in (-.040, .040)] + [q(.300, .040 + y, 1.470) for y in (-.040, .040)], LIGHT if side < 0 else METAL, arm)
    for y in (-.066, .066):
        bolt(q(.206, .040 + y * 1.02, 1.574), (0, y * 6, .8), .011, METAL, arm)

    # Gauntlets: eight sides, wider towards the hand, with a block that covers the knuckles.
    axis = lambda x: Vector((side * x, .05 - (x - .41) * .125, 1.425))
    ring = lambda x, r, n=8, turn=TURN / 16: [axis(x) + Vector((0, math.cos(b) * r, math.sin(b) * r * .96)) for b in (j * TURN / n + turn for j in range(n))]
    parts.tube([ring(x, r) for x, r in ((.438, .054), (.452, .070), (.480, .072), (.492, .062))], METAL, fore)
    parts.tube([ring(x, r) for x, r in ((.484, .070), (.500, .080), (.628, .092), (.656, .088), (.662, .070), (.645, .060))], ROCK, fore)
    for j in range(8):
        a = j * TURN / 8 + TURN / 8
        if j % 2:
            continue
        out = Vector((0, math.cos(a), math.sin(a) * .96))
        along = Vector((side * 1, -.125, 0)).normalized()
        wide = out.cross(along).normalized()
        flat = lambda x, r, w: axis(x) + out * r * .924 + wide * w
        parts.plate([flat(.512, .080, -.024), flat(.512, .080, .024), flat(.580, .088, .031), flat(.640, .091, .024), flat(.640, .091, -.024), flat(.580, .088, -.031)], out, .017, PLATE if j in (0, 4) else EARTH, fore, .18)
    parts.tube([ring(x, r) for x, r in ((.598, .0925), (.612, .0945))], LIGHT, fore)
    parts.hull([q(x, y, z) for x, y, z in ((.672, -.050, 1.448), (.672, .046, 1.448), (.750, -.052, 1.446), (.750, .030, 1.446), (.678, -.040, 1.486), (.678, .036, 1.486), (.744, -.044, 1.478), (.744, .022, 1.478))], PLATE, hand)
    parts.hull([q(x, y, z) for x, y, z in ((.738, -.050, 1.440), (.738, .032, 1.440), (.776, -.050, 1.444), (.776, .026, 1.444), (.746, -.048, 1.474), (.746, .028, 1.474), (.770, -.046, 1.470), (.770, .022, 1.470))], METAL, hand)

    # ------------------------------------------------------------ legs
    shin, thigh = {bone(name + "Leg"): 1}, {bone(name + "UpLeg"): 1}
    parts.plate([q(.070, -.066, .580), q(.094, -.070, .612), q(.146, -.070, .612), q(.170, -.062, .580), q(.164, -.070, .486), q(.120, -.076, .462), q(.076, -.070, .486)], FRONT, .044, GRASS, shin, .22)
    parts.plate([q(.096, -.112, .570), q(.144, -.112, .570), q(.136, -.116, .510), q(.104, -.116, .510)], FRONT, .012, METAL, shin, .2, .006)
    parts.plate([q(.104, -.040, .420), q(.196, -.030, .420), q(.204, -.004, .330), q(.186, .002, .235), q(.130, -.004, .235), q(.110, -.018, .330)], q(.10, -1, 0), .052, PLATE, shin, .18)
    parts.plate([q(.200, -.050, .940), q(.214, .056, .940), q(.228, .052, .800), q(.212, .010, .752), q(.206, -.050, .790)], q(1, -.15, .10), .022, PLATE, thigh, .16)
    bolt(q(.234, .006, .895), (side, -.15, .1), .010, METAL, thigh)

# ---------------------------------------------------------------- belt with pouches

rings = []
for i in range(20):
    a = i * TURN / 20
    out, n = Vector((math.cos(a) * .158, .012 + math.sin(a) * .118, 1.030)), Vector((math.cos(a), math.sin(a), 0))
    rings.append([out + n * d + UP * z for d, z in ((0, -.022), (.014, -.018), (.014, .018), (0, .022), (-.02, 0))])
parts.tube(rings, RUBBER, HIPS, closed=True)
for a, wide, cell in ((-140, .034, EARTH), (-48, .030, EARTH), (-132 + 180, .034, EARTH), (90, .046, EARTH), (132, .034, EARTH), (0, .028, METAL), (180, .028, METAL)):
    a = math.radians(a)
    n, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
    m = Vector((math.cos(a) * .170, .012 + math.sin(a) * .130, 1.022))
    parts.plate([m + s * x + UP * z for x, z in ((-wide, .030), (wide, .030), (wide, -.036), (wide * .7, -.046), (-wide * .7, -.046), (-wide, -.036))], n, .036, cell, HIPS, .12, .006)
    parts.hull([m + s * x + UP * z + n * d for x in (-wide * 1.05, wide * 1.05) for z, d in ((.034, .0), (.034, .038), (.010, .042), (.010, 0))], RUBBER if cell == EARTH else PLATE, HIPS)
buckle = Vector((0, -.124, 1.030))
parts.tube([hexagon(buckle + Vector((0, y, 0)), r, "y") for y, r in ((.01, .046), (-.018, .046), (-.026, .036))], PLATE, HIPS)
parts.tube([hexagon(buckle + Vector((0, y, 0)), r, "y") for y, r in ((-.02, .022), (-.031, .020))], LIGHT, HIPS)
parts.plate([(-.050, -.112, .985), (.050, -.112, .985), (.042, -.104, .900), (0, -.098, .868), (-.042, -.104, .900)], FRONT, .024, GRASS, HIPS, .18)

# ---------------------------------------------------------------- textures

body, kit = attach(parts)
atlas, light = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
down, across = np.mgrid[0:C, 0:C] / (C - 1.)
paint = lambda color, seed, scratches=22: worn(color, C, seed, scratches, UNDER_PAINT)


def rock():
    """Layers of stone, with a few cracks."""
    p = paint(STONE, 13, 16)
    layers = down * 6 + (noise(C, 5, 2) - .5) * 1.6
    p[np.mod(layers, 2) > 1.55] *= .84
    p[np.mod(layers + .6, 3) > 2.86] = np.array(BROWN)
    crack = np.abs(noise(C, 8, 6) * .7 + noise(C, 19, 7) * .3 - .5)
    p[crack < .0035] = np.array(BROWN)
    return p


def cloth():
    p = paint(GREEN, 71, 8)
    fold = np.sin(down * 17 + 1.6 * np.sin(across * 6))
    p[fold > .55] *= .78
    p[fold < -.90] *= 1.14
    return p


def heart():
    """Amber with darker faces."""
    p, tone = np.empty((C, C, 3), np.float32), noise(C, 6, 9)
    p[:] = np.array(GLOW)
    p[tone > .58] = np.array(GLOW) * (.95, .74, .55)
    return p


amber = heart()
cells = {ROCK: rock(), PLATE: paint(ORANGE, 29), METAL: paint((.30, .265, .24), 37), RUBBER: paint(DARK, 41), CLOTH: cloth(), LIGHT: np.full((C, C, 3), GLOW, np.float32),
         EARTH: paint(BROWN, 53), HEART: amber, GRASS: paint(GREEN, 61, 14)}
lights = {LIGHT: np.array(GLOW) * .80, HEART: amber * .80}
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

    # The borders between the colours go up and down like steps cut in a quarry.
    around = np.arctan2(y - .02, x)
    steps = .016 * np.round(np.mod(around * 1.6, 1) * 2)
    color = np.empty_like(base)
    color[:] = BROWN
    for where, tint in (
            ((side < .26) & (z > 1.20), STONE),                                    # chest and belly
            ((side < .26) & (z > 1.02) & (z <= 1.20), BROWN),
            ((side >= .05) & (z <= 1.00) & (z > .80 + steps), STONE),              # thighs
            ((z <= .80 + steps) & (z > .68 + steps), ORANGE),
            ((z <= .68 + steps) & (z > .655 + steps), SAND),
            ((z <= .655 + steps) & (z > .42), BROWN),
            ((z <= .42) & (z > .20 + steps), STONE),
            ((z <= .20 + steps) & (z > .185 + steps), SAND),
            ((z <= .185 + steps), ORANGE),
            (z <= .115, BROWN),
            ((side > .15) & (side < .43) & (z > 1.36), ORANGE),                    # arms
            ((side >= .43) & (z > 1.30), BROWN)):
        color[where] = tint
    cloth = tone[..., None] * np.array((.66, .55, .44), np.float32)
    result = cloth * (1 - plate) + color * shade * plate

    # Few thin lines of light, with square corners.
    line = np.zeros_like(x)

    def draw(distance, where, width=.0040):
        np.maximum(line, np.clip(1.6 - np.abs(distance) / width, 0, 1) * where, out=line)

    front = y < .02
    square = lambda v, size, cut: size * (v > cut)
    draw(side - .100 - square(z, .028, .86), front & (z < .97) & (z > .72))
    draw(z - .86, front & (side > .100) & (side < .128))
    draw(z - 1.140 - square(side, .024, .05), front & (side < .10))
    core = np.clip(line, 0, 1)[..., None]
    mix = step(0, .35, core)
    result = result * (1 - mix) + np.array(GLOW) * mix
    result[~covered] = base[~covered]
    return result, np.array(GLOW) * mix * .7


painted, shining = paint_body()
finish("Terra", body, kit, {"Body": painted, "Parts": atlas}, {"Body": shining, "Parts": light}, OUT)
