"""Makes the model and the textures of Acqua on the body shared by every character.

    blender -b ArtSource/Blender/CHR_Fuoco_v001.blend -P Tools/Blender/acqua.py -- ArtSource/Blender/CHR_Acqua_v001.blend
    blender -b ArtSource/Blender/CHR_Acqua_v001.blend -P Tools/Blender/arena_pipeline.py -- export

A diver: a round helmet half full of water, with a crest that breaks like a wave, tanks on the back and hoses down to
the hands. Blue and turquoise, with a few pale plates. No hat, no cloth: those are of Aria.
Needs numpy and Pillow in the Python of Blender.
"""
import math
import sys
from pathlib import Path

import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from personaggio import C, CELLS, SIZE, TURN, Parts, attach, base_picture, bone, circle, finish, places, step, worn  # noqa: E402

OUT = Path(sys.argv[-1]).resolve()

# The sun of the arena is warm: blue is stronger here than it looks in the game.
BLUE, NAVY, DEEP = (.09, .37, .72), (.075, .17, .34), (.05, .10, .20)
PALE, AQUA, STEEL = (.70, .84, .92), (.16, .66, .80), (.22, .34, .46)
GLOW = (.36, .93, 1.0)
UNDER_PAINT = (.42, .56, .64)
# Places in the texture of the parts.
SHELL, PLATE, METAL, RUBBER, CREST, LIGHT, VISOR, TANK, TURQUOISE = range(9)

HEAD, CHEST, BACK, HIPS = ({bone(name): 1} for name in ("Head", "Spine2", "Spine1", "Hips"))
UP = Vector((0, 0, 1))
parts = Parts(11)


def along(points, t):
    """A soft curve through some points."""
    t = max(0, min(1, t)) * (len(points) - 1)
    i = min(int(t), len(points) - 2)
    t -= i
    a, b, c, d = (Vector(points[max(0, min(len(points) - 1, k))]) for k in (i - 1, i, i + 1, i + 2))
    return (b * 2 + (c - a) * t + (a * 2 - b * 5 + c * 4 - d) * t * t + (b * 3 - a - c * 3 + d) * t ** 3) * .5


def pipe(points, radius, cell, bones, steps=14, sides=7):
    rings = []
    for k in range(steps + 1):
        t = k / steps
        d = (along(points, t + .02) - along(points, t - .02)).normalized()
        s = d.orthogonal().normalized() if abs(d.x) > .9 else d.cross(Vector((1, 0, 0))).normalized()
        u = d.cross(s)
        # Ridges, like a real hose.
        r = radius * (1.16 if k % 2 else 1)
        rings.append([along(points, t) + (s * math.cos(a) + u * math.sin(a)) * r for a in (i * TURN / sides for i in range(sides))])
    parts.tube(rings, cell, bones)


# ---------------------------------------------------------------- helmet

CENTER, RADII = Vector((0, .012, 1.640)), Vector((.142, .156, .150))


def dome(turn, rise, out=0.0):
    """A point of the helmet: turn from the front to the side, rise from the middle to the top. Radians."""
    d = Vector((math.sin(turn) * math.cos(rise), -math.cos(turn) * math.cos(rise), math.sin(rise)))
    return CENTER + Vector((d.x * (RADII.x + out), d.y * (RADII.y + out), d.z * (RADII.z + out)))


rings = []
for k in range(10):
    rise = math.radians(-58 + 146 * k / 9)
    rings.append([dome(i * TURN / 20, rise) for i in range(20)])
parts.tube(rings, SHELL, HEAD)
# The window: wide, taller in the middle, with a thick frame.
WIDE, HIGH, LOW = math.radians(66), math.radians(27), math.radians(-34)


def window(s, t, grow=1.0, out=0.0):
    """S from side to side, t from the bottom to the top, both -1 to 1."""
    k = math.sqrt(max(0, 1 - abs(s * .93) ** 2.6))
    middle, half = (HIGH + LOW) / 2, (HIGH - LOW) / 2
    return dome(s * WIDE * grow, middle + t * half * (.30 + .70 * k) * grow, out)


grid = [[window(-1 + c / 6, -1 + r / 4, .97, .010 + .020 * (1 - (c / 6 - 1) ** 2) * (1 - (r / 4 - 1) ** 2)) for c in range(13)] for r in range(9)]
parts.sheet(grid, .006, VISOR, HEAD, RUBBER)
border = [(-1 + i / 6, 1) for i in range(12)] + [(1, 1 - i) for i in range(2)] + [(1 - i / 6, -1) for i in range(12)] + [(-1, -1 + i) for i in range(2)]
rings = []
for s, t in border[::-1]:
    rings.append([window(s, t, .95, .000), window(s, t, .95, .024), window(s, t, 1.05, .024), window(s, t, 1.13, .010), window(s, t, 1.13, -.01)])
parts.tube(rings, METAL, HEAD, closed=True)
for side in (-1, 1):                                        # valves on the ears, with the light of the water that turns
    for r, x0, x1, cell in ((.058, .128, .152, METAL), (.045, .150, .164, PLATE), (.030, .160, .1665, LIGHT), (.017, .160, .172, RUBBER)):
        parts.tube([circle((side * x, .030, 1.625), r, 12, "x") for x in (x0, x1)], cell, HEAD)
    fin = [(side * .150, y, z) for y, z in ((.050, 1.665), (.060, 1.60), (.175, 1.700), (.205, 1.755), (.150, 1.715))]
    parts.hull([Vector(p) + Vector((side * d, 0, 0)) for p in fin for d in (0, .010)], TURQUOISE, HEAD)

# The crest: from the nape over the top, and it breaks forward.
path = [(0, .150, 1.560), (0, .205, 1.680), (0, .175, 1.800), (0, .075, 1.880), (0, -.040, 1.895), (0, -.115, 1.850), (0, -.105, 1.805), (0, -.070, 1.812)]
rings, steps = [], 20
for k in range(steps + 1):
    t = k / steps
    p, d = along(path, t), (along(path, t + .02) - along(path, t - .02)).normalized()
    out = Vector((1, 0, 0)).cross(d).normalized()
    wide, deep = .036 * (1 - t) ** .7 + .005, (.040 + .050 * math.sin(math.pi * min(1, t * 1.25))) * (1 - t ** 3) + .006
    rings.append([p + out * deep * .55, p + Vector((wide * .6, 0, 0)) + out * deep * .2, p + Vector((wide, 0, 0)) - out * deep * .45, p - out * deep * .6, p + Vector((-wide, 0, 0)) - out * deep * .45, p + Vector((-wide * .6, 0, 0)) + out * deep * .2])
# Turquoise and then white towards the tip, like foam.
for first, last, cell in ((0, 9, SHELL), (9, 13, TURQUOISE), (13, steps, PLATE)):
    parts.tube(rings[first:last + 1], cell, HEAD)
for side in (-1, 1):                                        # and two lower ones at its sides
    small = [(side * (abs(x) + .062), y, z) for x, y, z in ((0, .135, 1.660), (.010, .160, 1.745), (.006, .100, 1.812), (0, .010, 1.822), (.006, -.045, 1.792))]
    rings = []
    for k in range(11):
        t = k / 10
        p, d = along(small, t), (along(small, t + .03) - along(small, t - .03)).normalized()
        out = (p - CENTER).normalized()
        wide, deep = d.cross(out).normalized() * (.015 * (1 - t) + .003), .034 * math.sin(math.pi * (.15 + .80 * t))
        rings.append([p + out * deep, p + wide, p - out * .02, p - wide])
    parts.tube(rings, TURQUOISE, HEAD)

# ---------------------------------------------------------------- collar of a diving suit, with its bolts

NECK = Vector((0, .024, 1.478))
rings = []
for i in range(22):
    a = i * TURN / 22
    out = Vector((math.cos(a), math.sin(a) * .92, 0))
    drop = Vector((0, 0, -.030 * max(0, -out.y) ** 2))
    rings.append([NECK + out * r + UP * z + drop for r, z in ((.158, -.020), (.176, .002), (.164, .030), (.132, .044), (.112, .020), (.120, -.016))])
parts.tube(rings, PLATE, CHEST, closed=True)
for i in range(10):
    a = i * TURN / 10 + .16
    out = Vector((math.cos(a), math.sin(a) * .92, 0))
    p = NECK + out * .152 + UP * (.036 - .030 * max(0, -out.y) ** 2)
    parts.hull([p + Vector((math.cos(b) * .011, math.sin(b) * .011, z)) for b in (k * TURN / 6 for k in range(6)) for z in (-.006, .012)], METAL, CHEST)
parts.tube([[NECK + Vector((math.cos(a) * r, math.sin(a) * r * .95, z)) for a in (i * TURN / 16 for i in range(16))] for r, z in ((.104, .010), (.098, .045), (.108, .075))], RUBBER, {bone("Spine2"): .5, bone("Neck"): .5})
# A round gauge on the chest.
gauge = Vector((-.062, -.128, 1.352))
for r, y0, y1, cell in ((.038, .030, -.010, METAL), (.028, -.006, -.014, LIGHT), (.010, -.010, -.019, RUBBER)):
    parts.tube([[gauge + p for p in circle((0, y, 0), r, 12, "y")] for y in (y0, y1)], cell, CHEST)

# ---------------------------------------------------------------- tanks, where the water is seen, and hoses to the hands

for side in (-1, 1):
    lean = Matrix.Rotation(side * .20, 3, "Y")
    base = Vector((side * .074, .182, 1.300))
    at = lambda p: base + lean @ Vector(p)
    for r0, r1, z0, z1, cell in ((.056, .056, -.150, .150, TANK), (.066, .066, -.165, -.115, METAL), (.066, .066, .115, .150, METAL), (.066, .034, .150, .192, PLATE), (.022, .022, .190, .222, RUBBER), (.040, .066, -.195, -.165, PLATE)):
        parts.tube([[at(p) for p in circle((0, 0, z), r, 12)] for z, r in ((z0, r0), (z1, r1))], cell, BACK)
    parts.hull([at((x, y, z)) for x in (-.012, .012) for y in (.050, .066) for z in (-.12, .12)], METAL, BACK)
    parts.tube([[at(p) for p in circle((0, 0, .222), .030, 8)], [at(p) for p in circle((0, 0, .236), .030, 8)]], METAL, BACK)
parts.hull([(x, y, z) for x in (-.060, .060) for y in (.090, .165) for z in (1.235, 1.385)], RUBBER, BACK)
parts.tube([circle((0, y, 1.312), r, 12, "y") for y, r in ((.200, .046), (.238, .046), (.250, .034))], PLATE, BACK)
parts.tube([circle((0, y, 1.312), .026, 10, "y") for y in (.246, .2545)], LIGHT, BACK)

for side, name in ((1, "Left"), (-1, "Right")):
    chain = ((.13, "Spine2"), (.19, name + "Shoulder"), (.27, name + "Arm"), (.385, name + "Arm"), (.455, name + "ForeArm"))

    def hose(p, chain=chain):
        x = abs(p.x)
        if x <= chain[0][0]:
            return {bone("Spine2"): 1}
        for (x0, a), (x1, b) in zip(chain, chain[1:]):
            if x <= x1:
                k = (x - x0) / (x1 - x0)
                return {bone(a): 1} if a == b else {bone(a): 1 - k, bone(b): k}
        return {bone(chain[-1][1]): 1}

    pipe([(side * x, y, z) for x, y, z in ((.112, .180, 1.500), (.150, .165, 1.560), (.215, .125, 1.545), (.290, .112, 1.492), (.380, .104, 1.478), (.470, .086, 1.474), (.520, .062, 1.470))], .0155, RUBBER, hose, 22)

# ---------------------------------------------------------------- arms: gauntlets that end in a nozzle

for side, name in ((1, "Left"), (-1, "Right")):
    fore, leg = {bone(name + "ForeArm"): 1}, {bone(name + "Leg"): 1}
    axis = lambda x: Vector((side * x, .05 - (x - .41) * .125, 1.425))
    ring = lambda x, r, n=10: [axis(x) + Vector((0, math.cos(b) * r, math.sin(b) * r * .94)) for b in (j * TURN / n + .31 for j in range(n))]
    parts.tube([ring(x, r) for x, r in ((.452, .050), (.468, .066), (.500, .070), (.585, .062), (.622, .056), (.634, .046))], SHELL, fore)
    for x, r, wide, cell in ((.478, .0745, .016, METAL), (.560, .0690, .010, LIGHT), (.604, .0665, .022, METAL)):
        parts.tube([ring(x, r), ring(x + wide, r)], cell, fore)
    for a in (.9, 2.24):                                    # two nozzles over the hand
        p = lambda x: axis(x) + Vector((0, math.cos(a) * .052, math.sin(a) * .056))
        parts.tube([[p(x) + Vector((0, math.cos(b) * r, math.sin(b) * r)) for b in (j * TURN / 7 for j in range(7))] for x, r in ((.590, .017), (.650, .017), (.668, .012))], PLATE, fore)
    # A fin like the crest behind the elbow, bigger on the right arm: it is the one of the lash.
    big = 1.0 if side < 0 else .75
    fin = [Vector((side * (x), .088 + y * big, 1.430 + z * big)) for x, y, z in ((.610, -.020, 0), (.540, .020, .012), (.455, .075, .030), (.385, .125, .060), (.350, .130, .095))]
    rings = []
    for k in range(10):
        t = k / 9
        p, d = along(fin, t), (along(fin, t + .03) - along(fin, t - .03)).normalized()
        thin, tall = d.cross(UP).normalized() * .008 * (1.1 - t), .052 * big * math.sin(math.pi * (.10 + .84 * t))
        rings.append([p + UP * tall * .55, p + thin, p - UP * tall * .45, p - thin])
    parts.tube(rings, TURQUOISE, fore)
    # Round guards on the knees and rings on the ankles, heavy like the boots of a diver.
    knee = Vector((side * .118, -.052, .530))
    for r, y0, y1, cell in ((.060, .030, -.012, PLATE), (.046, -.010, -.026, SHELL), (.020, -.024, -.031, LIGHT)):
        parts.tube([[knee + p for p in circle((0, y, 0), k * r, 10, "y")] for y, k in ((y0, 1), (y1, .82))], cell, leg)
    for k in range(2):
        z = .430 - k * .100
        blade = [Vector((side * (.150 + d * .25), .050 + d, z + h)) for d, h in ((0, .020), (0, -.055), (.100 - k * .025, .055), (.120 - k * .025, .100))]
        parts.hull([p + Vector((s * .006, 0, 0)) for p in blade for s in (-1, 1)], (TURQUOISE, SHELL)[k], leg)

# On one shoulder: a shell that opens like a fan.
arm = {bone("RightArm"): .62, bone("RightShoulder"): .38}
grid, uvs = [], []
for r in range(7):
    t, row = r / 6, []
    for c in range(15):
        s = c / 14
        a = math.radians(-78 + 156 * s)
        ridge = .010 * math.cos(s * 7 * TURN) * t
        radius = .070 + .062 * math.sin(t * math.pi * .62) + ridge
        x = .150 + .165 * t - .020 * abs(s - .5) * t + .006 * math.cos(s * 7 * TURN) * t * t
        row.append(Vector((-x, .040 + math.sin(a) * radius * 1.10, 1.458 + math.cos(a) * radius * (1 - .22 * t) - .020 * t)))
        uvs.append((.03 + .94 * s, .03 + .94 * t))
    grid.append(row)
parts.sheet(grid, .010, CREST, arm, METAL, uvs)
parts.tube([[Vector((-x, .040, 1.548)) + p for p in circle((0, 0, 0), r, 9, "x")] for x, r in ((.135, .024), (.178, .024))], METAL, arm)
# On the other a plain round plate.
arm = {bone("LeftArm"): .62, bone("LeftShoulder"): .38}
for x0, x1, r0, r1, cell in ((.172, .205, .092, .100, METAL), (.196, .262, .098, .078, SHELL)):
    parts.sheet([[Vector((x0 + (x1 - x0) * r / 2, .040 + math.sin(a) * (r0 + (r1 - r0) * r / 2) * 1.06, 1.440 + math.cos(a) * (r0 + (r1 - r0) * r / 2))) for a in (math.radians(-80 + 160 * c / 8) for c in range(9))][::-1] for r in range(3)], .012, cell, arm, RUBBER)

# ---------------------------------------------------------------- belt with weights

rings = []
for i in range(20):
    a = i * TURN / 20
    out = Vector((math.cos(a) * .158, .012 + math.sin(a) * .118, 1.030))
    n = Vector((math.cos(a), math.sin(a), 0))
    rings.append([out + n * d + UP * z for d, z in ((0, -.022), (.014, -.018), (.014, .018), (0, .022), (-.02, 0))])
parts.tube(rings, RUBBER, HIPS, closed=True)
for a in (-150, -120, -60, -30, 30, 60, 120, 150):
    a = math.radians(a)
    n, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
    p = Vector((math.cos(a) * .172, .012 + math.sin(a) * .132, 1.030))
    parts.hull([p + s * x + n * y + UP * z for x, z in ((-.026, -.022), (.026, -.022), (.026, .022), (-.026, .022)) for y in (-.006, .016)] + [p + n * .022 + s * x for x in (-.014, .014)], PLATE if abs(a) > 1.2 else SHELL, HIPS)
for r, y0, y1, cell in ((.040, .02, -.018, METAL), (.029, -.016, -.024, LIGHT)):
    parts.tube([[Vector((0, -.120, 1.030)) + p for p in circle((0, y, 0), r, 12, "y")] for y in (y0, y1)], cell, HIPS)

# ---------------------------------------------------------------- textures

body, kit = attach(parts)
atlas, light = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
down, across = np.mgrid[0:C, 0:C] / (C - 1.)
paint = lambda color, seed, scratches=22: worn(color, C, seed, scratches, UNDER_PAINT)


def crest():
    """Blue at the root and pale at the border, like the foam of a wave."""
    p = paint(BLUE, 71, 14)
    edge = .66 + .055 * np.sin(across * 41) + .03 * np.sin(across * 87 + 1)
    p[down > edge - .16] = np.array(AQUA)
    p[down > edge] = np.array(PALE)
    p[np.abs(down - edge) < .010] = np.array(NAVY)
    p[np.abs(np.mod(across * 7 + .5, 1) - .5) < .035] *= .62
    return p


def water(level, wave, seed):
    """A glass with water inside: dark above, bright below, with a line of light on the surface. Returns its light too."""
    p, glow = np.empty((C, C, 3), np.float32), np.zeros((C, C, 3), np.float32)
    # The texture is drawn from the bottom of the shape.
    surface = level + wave * np.sin(across * 9 + seed) + wave * .4 * np.sin(across * 21)
    p[:] = np.array(DEEP) * .8
    p[(np.abs(down + across * .5 - 1.13) < .035) | (np.abs(down + across * .5 - 1.21) < .012)] = np.array(STEEL)     # reflection on the glass
    wet = down < surface
    p[wet] = np.array(BLUE) * .85
    deep = down < surface - .20 - wave * np.sin(across * 13 + 2)
    p[deep] = np.array(NAVY) * 1.1
    caustic = np.abs(np.sin(across * 17 + 3 * np.sin(down * 9)) + np.sin(down * 23 + 2 * np.sin(across * 11))) < .16
    p[wet & caustic] = np.array(AQUA)
    glow[wet] = np.array(GLOW) * .10
    glow[wet & caustic] = np.array(GLOW) * .30
    line = np.abs(down - surface) < .028
    p[line] = np.array(GLOW)
    glow[line] = np.array(GLOW) * .85
    return p, glow


visor, visor_light = water(.56, .035, 0)
tank, tank_light = water(.70, .02, 2)
cells = {SHELL: paint(BLUE, 13), PLATE: paint(PALE, 29), METAL: paint(NAVY, 37), RUBBER: paint(DEEP, 41), CREST: crest(), LIGHT: np.full((C, C, 3), GLOW, np.float32),
         VISOR: visor, TANK: tank, TURQUOISE: paint(AQUA, 53, 14)}
lights = {LIGHT: np.array(GLOW) * .62, VISOR: visor_light, TANK: tank_light}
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

    # The borders between the colours are waves.
    around = np.arctan2(y - .02, x)
    ripple = .014 * np.sin(around * 5) + .006 * np.sin(around * 11 + 1)
    color = np.empty_like(base)
    color[:] = NAVY
    for where, paint in (
            ((side < .26) & (z > 1.30 + ripple) & (z < 1.56), BLUE),               # chest
            ((side < .26) & (z > 1.10) & (z <= 1.30 + ripple), AQUA),
            ((side < .26) & (z > 1.10) & (z <= 1.265 + ripple), NAVY),             # belly
            ((side < .09) & (z <= 1.10) & (z > .90), PALE),
            ((side >= .09) & (z <= 1.08) & (z > .70 + ripple), BLUE),              # thighs
            ((z <= .70 + ripple) & (z > .665 + ripple), AQUA),
            ((z <= .665 + ripple) & (z > .40), NAVY),
            ((z <= .40) & (z > .20 + ripple), BLUE),
            ((z <= .20 + ripple) & (z > .165 + ripple), AQUA),
            (z <= .165 + ripple, STEEL),
            ((side > .15) & (side < .43) & (z > 1.40), BLUE),                      # shoulders
            ((side >= .43), PALE)):
        color[where] = paint
    cloth = tone[..., None] * np.array((.44, .62, .92), np.float32)
    result = cloth * (1 - plate) + color * shade * plate

    # Few thin lines of light: waves on the chest and down the legs.
    line = np.zeros_like(x)

    def draw(distance, where, width=.0042):
        np.maximum(line, np.clip(1.6 - np.abs(distance) / width, 0, 1) * where, out=line)

    front = y < .02
    draw(z - 1.405 - .020 * np.sin(x * 46), front & (side < .15))
    draw(z - 1.235 - .012 * np.sin(x * 60 + 1), front & (side < .10))
    draw(side - .135 - .016 * np.sin(z * 42), front & (z < .97) & (z > .70))
    draw(side - .120 - .012 * np.sin(z * 52), front & (z < .43) & (z > .22))
    core = np.clip(line, 0, 1)[..., None]
    mix = step(0, .35, core)
    result = result * (1 - mix) + np.array(GLOW) * mix
    result[~covered] = base[~covered]
    return result, np.array(GLOW) * mix * .5


painted, shining = paint_body()
finish("Acqua", body, kit, {"Body": painted, "Parts": atlas}, {"Body": shining, "Parts": light}, OUT)
