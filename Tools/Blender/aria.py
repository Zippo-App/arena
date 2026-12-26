"""Makes the model and the textures of Aria on the body shared by every character.

    blender -b ArtSource/Blender/CHR_Fuoco_v001.blend -P Tools/Blender/aria.py -- ArtSource/Blender/CHR_Aria_v002.blend
    blender -b ArtSource/Blender/CHR_Aria_v002.blend -P Tools/Blender/arena_pipeline.py -- export

Only the body, its skeleton and its weights come from that file. The hat, the mask, the scarf, the turbine and the
fins are made here. White, grey and ochre. Reserved for other elements: blue (water), yellow
(lightning), violet (shadow), green (poison).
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

# The sun of the arena is warm and strong: the ochre is duller here than it looks in the game.
WHITE, CHARCOAL, SLATE = (.86, .858, .85), (.20, .20, .20), (.36, .355, .345)
OCHRE, OCHRE_DARK, STRAW = (.565, .435, .235), (.38, .295, .17), (.66, .64, .58)
GLOW = (1.0, .97, .88)
# Places in the texture of the parts.
VANE, VANE_OCHRE, PLAIN, DARK, CLOTH, LIGHT, UNDER, MASK = range(8)


HEAD, BACK = {bone("Head"): 1}, {bone("Spine1"): 1}
parts = Parts()

# ---------------------------------------------------------------- hat: the vanes of a fan, that overlap

VANES, REACH = 9, .415
hat = Matrix.Translation((0, .012, 1.758)) @ Matrix.Rotation(math.radians(-14), 4, "X") @ Matrix.Rotation(math.radians(-4), 4, "Y")


def slope(r):
    return -.155 * r - .19 * r * r


for i in range(VANES):
    a0, span = i * TURN / VANES, TURN / VANES * 1.22
    # One vane is broken and one was replaced: it has been used.
    reach = REACH * (.86 if i == 5 else 1)
    grid = []
    for r in range(6):
        t, row = r / 5, []
        for c in range(6):
            s = c / 5
            # The tip is cut on the side where the vane comes from, so the border is a saw that turns.
            radius = .060 + (reach * (1 - .115 * (1 - s) ** 1.6) - .060) * t
            a = a0 + span * (s - .5) + .16 * t
            lift = .034 * (1 - s) * (.25 + .75 * t)
            row.append(hat @ Vector((math.cos(a) * radius, math.sin(a) * radius, slope(radius) + lift + .012 * t * math.sin(s * math.pi))))
        grid.append(row[::-1])
    parts.sheet(grid, .0075, VANE_OCHRE if i == 2 else VANE, HEAD, UNDER)
    # A dark rib under each one.
    a = a0 + .06
    side = Vector((-math.sin(a), math.cos(a), 0)) * .006
    rib = [Vector((math.cos(a) * r, math.sin(a) * r, slope(r) + z)) for r, z in ((.05, -.030), (.05, -.004), (.33, -.016), (.33, -.006))]
    parts.hull([hat @ (p + side * k) for p in rib for k in (-1, 1)], DARK, HEAD)

for low, high, r0, r1, cell in ((-.018, .030, .088, .078, DARK), (.030, .052, .066, .046, PLAIN), (.052, .062, .022, .016, DARK)):
    parts.tube([[hat @ p for p in circle((0, 0, z), r, VANES, turn=.2)] for z, r in ((low, r0), (high, r1))], cell, HEAD)
parts.tube([[hat @ p for p in circle((0, 0, z), .083, VANES * 2)] for z in (.006, .013)], LIGHT, HEAD, caps=False)

# ---------------------------------------------------------------- head: a dark hood and a smooth mask, without a face

rings = []
for k in range(8):
    t = k / 7
    z, r = 1.525 + .215 * t, .072 + .040 * math.sin(math.pi * (.12 + .74 * t))
    rings.append([Vector((math.cos(a) * r * .93, .014 + math.sin(a) * r * 1.06, z)) for a in (i * TURN / 12 for i in range(12))])
parts.tube(rings, DARK, HEAD)


def mask_point(s, t, out=0.0):
    """S from side to side, t from the chin to the forehead. The front is a keel."""
    a = s * math.radians(74)
    width = (.050 + .052 * min(1, t * 1.9) ** .7)
    chin = .020 * (1 - t) ** 2 * (1 - abs(s))
    r = 1 + out
    return Vector((math.sin(a) * width * r, .012 - math.cos(a) * (.112 + .012 * (1 - abs(s)) - chin * .6) * r, 1.508 + .024 * abs(s) * (1 - t) + .205 * t - chin * .6))


parts.sheet([[mask_point(-1 + 2 * c / 8, r / 6) for c in range(9)] for r in range(7)], .012, MASK, HEAD, DARK)
for side in (-1, 1):
    # The eyes: two thin cuts that go down towards the outside.
    eye = [mask_point(side * s, t, out) for s, t in ((.16, .585), (.20, .635), (.82, .475), (.80, .500), (.50, .600), (.48, .535)) for out in (.0, .035)]
    parts.hull(eye, LIGHT, HEAD)
    brow = [mask_point(side * s, t, out) for s, t in ((.0, .67), (.0, .76), (.88, .55), (.88, .66)) for out in (.0, .055)]
    parts.hull(brow, DARK, HEAD)
    for r, x0, x1, cell in ((.036, .088, .112, DARK), (.024, .108, .120, PLAIN)):
        parts.tube([circle((side * x, .022, 1.625), r, 8, "x") for x in (x0, x1)], cell, HEAD)
    parts.hull([(side * x, y, z) for x in (.104, .116) for y, z in ((.040, 1.640), (.128, 1.700), (.120, 1.655), (.040, 1.612))], PLAIN, HEAD)
for k in range(3):                                          # breathing slots on the chin
    slot = [mask_point(s, .10 + k * .085 + d, out) for s in (-.17 + .03 * k, .17 - .03 * k) for d in (0, .028) for out in (0, .03)]
    parts.hull(slot, DARK, HEAD)

# ---------------------------------------------------------------- scarf, with two tails that the wind has already lifted

NECK = {bone("Spine2"): .55, bone("Neck"): .45}
for center, major, minor, lean, turn in (((0, .022, 1.492), .118, .034, .16, 0), ((0, .026, 1.527), .104, .028, -.12, .3)):
    rings = []
    for i in range(14):
        a = turn + i * TURN / 14
        out = Vector((math.cos(a), math.sin(a) * .95, 0))
        thick = minor * (1 + .16 * math.sin(a * 3 + turn * 9))
        middle = Vector(center) + out * major + Vector((0, 0, lean * out.y * major))
        rings.append([middle + (out * math.cos(b) + Vector((0, 0, 1)) * math.sin(b) * .85) * thick for b in (j * TURN / 6 for j in range(6))])
    parts.tube(rings, CLOTH, NECK, closed=True)


def spine(p):
    """From the shoulders to the hips, as high as the point is."""
    steps = ((1.46, "Spine2"), (1.33, "Spine1"), (1.18, "Spine"), (1.02, "Hips"))
    if p.z >= steps[0][0]:
        return {bone("Spine2"): 1}
    for (z0, upper), (z1, lower) in zip(steps, steps[1:]):
        if p.z >= z1:
            k = (z0 - p.z) / (z0 - z1)
            return {bone(upper): 1 - k, bone(lower): k}
    return {bone("Hips"): 1}


for side, length, phase in ((-1, .70, 0), (1, .52, 1.4)):
    grid, uvs = [], []
    for r in range(13):
        t = r / 12
        x = side * (.060 + .175 * t ** .8 + .012 * math.sin(t * 6 + phase))
        y = .135 + .155 * math.sin(min(1, t * 1.25) * math.pi / 2) + .026 * math.sin(t * 7 + phase)
        z, width = 1.505 - length * t ** 1.08, .036 + .026 * t
        notch = [0, .4, 1, .4, 0] if t == 1 else [0] * 5
        grid.append([Vector((x + (c - 2) / 2 * width, y + .010 * math.cos((c - 2) * 1.6) - .012 * abs(c - 2) * side * (c - 2) / 2, z + .050 * notch[c])) for c in range(5)])
        uvs += [(.03 + .94 * c / 4, .03 + .94 * t) for c in range(5)]
    parts.sheet(grid, .006, CLOTH, spine, CLOTH, uvs)

# ---------------------------------------------------------------- turbine on the back

center = Vector((0, .185, 1.325))
rings = []
for i in range(18):
    a = i * TURN / 18
    out = Vector((math.cos(a), 0, math.sin(a)))
    rings.append([center + out * r + Vector((0, y, 0)) for r, y in ((.128, -.030), (.140, -.012), (.138, .026), (.124, .036), (.110, .028), (.108, -.026))])
parts.tube(rings, PLAIN, BACK, closed=True)
parts.tube([[center + p for p in circle((0, y, 0), .1085, 18, "y")] for y in (.030, .038)], LIGHT, BACK, caps=False)
parts.tube([[center + p for p in circle((0, y, 0), r, 9, "y")] for y, r in ((-.05, .034), (.018, .034), (.036, .020))], DARK, BACK)
parts.tube([[center + p for p in circle((0, y, 0), r, 9, "y")] for y, r in ((.036, .013), (.044, .010))], LIGHT, BACK)
for i in range(7):
    grid = []
    for r in range(4):
        radius, row = .028 + .080 * r / 3, []
        for c in range(3):
            a = i * TURN / 7 + (c - 1) * .27 + .22 * r / 3
            row.append(center + Vector((math.cos(a) * radius, .012 - (c - 1) * .016, math.sin(a) * radius)))
        grid.append(row)
    parts.sheet(grid, .003, UNDER, BACK, UNDER)
parts.hull([(x, y, z) for x in (-.055, .055) for y in (.085, .160) for z in (1.265, 1.385)] + [(0, .10, 1.45), (0, .10, 1.21)], DARK, BACK)

# ---------------------------------------------------------------- arms, shoulder and legs

for side, name in ((1, "Left"), (-1, "Right")):
    fore, leg = {bone(name + "ForeArm"): 1}, {bone(name + "Leg"): 1}
    axis = lambda x: Vector((side * x, .05 - (x - .41) * .125, 1.425))
    parts.tube([[axis(x) + Vector((0, math.cos(b) * r, math.sin(b) * r * .92)) for b in (j * TURN / 8 + .39 for j in range(8))]
                for x, r in ((.462, .056), (.480, .066), (.585, .058), (.630, .047), (.640, .041))], PLAIN, fore)
    for x, r in ((.505, .069), (.600, .0595)):
        parts.tube([[axis(k) + Vector((0, math.cos(b) * r, math.sin(b) * r * .92)) for b in (j * TURN / 8 + .39 for j in range(8))] for k in (x, x + .012)], DARK, fore)
    for k in range(3):                                      # fins, longer towards the elbow
        x, high = .590 - k * .040, .060 + k * .022
        thin = Vector((0, .004, 0))
        blade = [axis(x) + Vector((side * d, .022, z)) for d, z in ((0, .045), (-.050, .045), (-.105 - k * .012, .045 + high), (-.082 - k * .012, .045 + high))]
        parts.hull([p + thin * s for p in blade for s in (-1, 1)], PLAIN if k != 1 else CLOTH, fore)
    for k in range(2):                                      # and two behind the calf
        z = .46 - k * .085
        blade = [Vector((side * (.200 + d * .25), .030 + d, z + h)) for d, h in ((0, 0), (0, -.060), (.082 - k * .018, .070), (.075 - k * .018, .040))]
        thin = Vector((.004, 0, 0))
        parts.hull([p + thin * s for p in blade for s in (-1, 1)], PLAIN if k else CLOTH, leg)

# On one shoulder only: three plates like the vanes of the hat.
arm = {bone("LeftArm"): .64, bone("LeftShoulder"): .36}
for k in range(3):
    grid = []
    for r in range(4):
        t, row = r / 3, []
        for c in range(5):
            a = math.radians(-62 + 31 * c)
            radius = .096 + .020 * t + .010 * (2 - k)
            row.append(Vector((.165 + .055 * k + .088 * t + .012 * abs(c - 2) * -t, .040 + math.sin(a) * radius * 1.05, 1.468 + math.cos(a) * radius + .018 * (1 - t) - .012 * k)))
        grid.append(row)
    parts.sheet([row[::-1] for row in grid], .007, (VANE, VANE_OCHRE, VANE)[k], arm, UNDER)

# A strip of cloth on the side of the other leg.
grid = []
for r in range(8):
    t = r / 7
    width = .075 - .012 * t
    grid.append([Vector((-.178 - .030 * t - .008 * math.sin(t * 5) - .014 * (1 - (c - 1.5) ** 2 / 2.25), -.010 + (c - 1.5) / 1.5 * width, 1.035 - .40 * t + (.05 * (c / 3) if r == 7 else 0))) for c in range(4)])
parts.sheet(grid, .006, CLOTH, lambda p: {bone("Hips"): 1 - min(1, (1.035 - p.z) / .22) * .85, bone("RightUpLeg"): min(1, (1.035 - p.z) / .22) * .85}, CLOTH)

# ---------------------------------------------------------------- on the shared body

body, kit = attach(parts)

# ---------------------------------------------------------------- textures

atlas, light = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE, 3), np.float32)
down, across = np.mgrid[0:C, 0:C] / (C - 1.)


def vane(color, band, seed):
    """Down is from the middle of the hat to the border."""
    p = worn(color, C, seed)
    stripe = (down > .80) & (down < .885)
    p[stripe] = np.array(band) * np.where(p[stripe].mean(-1, keepdims=True) < np.mean(color) * .8, .75, 1)
    p[(np.abs(down - .80) < .007) | (np.abs(down - .885) < .007)] *= .4
    p[(np.abs(across - .16) < .008) & (down < .80)] *= .55                    # folded border
    p[(np.abs(down - .34) < .007) & (across > .16)] *= .6                     # joint, with two rivets
    for x in (.3, .82):
        p[np.hypot(across - x, down - .28) < .024] = np.array(CHARCOAL)
    mark = (across > .60) & (across < .86) & (np.mod(down * 34, 1) < .55) & (down > .66) & (down < .745)
    p[mark] *= .42
    p[(across > .965) | (down > .975) | (across < .02)] *= .62                # used edge
    return p


def mask():
    p = worn(tuple(min(1, c * 1.05) for c in WHITE), C, 40, 12)
    p[(np.abs(across - .5) < .006) & (down > .62)] *= .5
    for s in (-1, 1):
        p[(np.abs((across - .5) * s - .24 + (down - .3) * .22) < .006) & (down < .5)] *= .5
    # One stroke of paint over an eye, down to the chin.
    p[(np.abs(across - .69 + (down - .5) * .07) < .030) & (down < .97)] = np.array(OCHRE)
    return p


def cloth():
    p = np.empty((C, C, 3), np.float32)
    p[:] = OCHRE
    folds = noise(C, 7, 60)[:, :1] * 0 + np.sin(across * 15 + np.sin(down * 5) * 1.3)
    p[folds > .62] = np.array(OCHRE_DARK)
    p[(down > .84) & (down < .875)] = np.array(WHITE)
    p[(down > .895) & (down < .908)] = np.array(WHITE)
    p[(across < .03) | (across > .97) | (down > .985)] *= .6
    return p


cells = {VANE: vane(WHITE, OCHRE, 11), VANE_OCHRE: vane(OCHRE, WHITE, 23), PLAIN: worn(WHITE, C, 31), DARK: worn(CHARCOAL, C, 37), CLOTH: cloth(),
         LIGHT: np.full((C, C, 3), GLOW, np.float32), UNDER: worn(SLATE, C, 53), MASK: mask()}
for cell, picture in cells.items():
    y, x = cell // CELLS * C, cell % CELLS * C
    atlas[y:y + C, x:x + C] = picture
light[LIGHT // CELLS * C:(LIGHT // CELLS + 1) * C, LIGHT % CELLS * C:(LIGHT % CELLS + 1) * C] = np.array(GLOW) * .62


def paint_body():
    base = base_picture()
    place = places(body, SIZE)
    covered = np.isfinite(place[..., 0])
    x, y, z = np.nan_to_num(place, nan=9.).transpose(2, 0, 1)
    side = np.abs(x)
    tone = base @ np.array([.3, .59, .11], np.float32)
    plate = step(.36, .47, tone)[..., None]
    shade = np.clip(tone / .63, 0, 1.25)[..., None]

    color = np.empty_like(base)
    color[:] = CHARCOAL
    grey = (.445, .45, .455)
    for where, paint in (
            ((side < .26) & (z > 1.40) & (z < 1.56), WHITE),                       # chest
            ((side < .26) & (z > 1.10) & (z <= 1.40), grey),                       # belly
            ((side < .09) & (z <= 1.10) & (z > .90), OCHRE),
            ((side >= .09) & (z <= 1.08) & (z > .70), grey),                       # thighs
            ((z <= .70) & (z > .50), WHITE),                                        # knees
            ((z <= .50) & (z > .40), WHITE),
            ((z <= .40) & (z > .19), grey),
            (z <= .19, OCHRE_DARK),
            ((side > .15) & (side < .43) & (z > 1.40), WHITE),                     # shoulders
            ((side >= .43), grey)):
        color[where] = paint
    cloth_tone = tone[..., None] * np.array((.90, .90, .92), np.float32)
    result = cloth_tone * (1 - plate) + color * shade * plate

    # Few thin lines of light, curved like the current: around the chest and along the legs.
    line = np.zeros_like(x)
    def draw(distance, where, width=.0042):
        np.maximum(line, np.clip(1.6 - np.abs(distance) / width, 0, 1) * where, out=line)
    front = y < .02
    draw(np.hypot(side - .015, z - 1.475) - .128, front & (side < .15) & (z < 1.44))
    draw(np.hypot(side - .300, z - .860) - .145, front & (z < .96) & (z > .76) & (side < .25))
    draw(np.hypot(side - .060, z - .330) - .150, front & (z < .42) & (z > .24))
    core = np.clip(line, 0, 1)[..., None]
    mix = step(0, .35, core)
    result = result * (1 - mix) + np.array(GLOW) * mix
    result[~covered] = base[~covered]
    return result, np.array(GLOW) * mix * .5


painted, shining = paint_body()
finish("Aria", body, kit, {"Body": painted, "Parts": atlas}, {"Body": shining, "Parts": light}, OUT)
