"""Draws the plates of the interface into Assets/_Arena/UI/Textures. Needs Pillow.

  python Tools/UI/piastre.py
"""
import math
import os
import random

from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', '_Arena', 'UI', 'Textures')
SIZE = 128    # pixels of a plate: Arena.uss slices it 28 pixels from each side
SCALE = 4     # drawn larger, then reduced for smooth edges
INK, LINE = (11, 9, 13), (92, 99, 104)
MINT, GREEN, SAND = (150, 236, 206), (132, 196, 120), (204, 178, 107)
GRAPHITE = (46, 48, 55)


def tone(color, factor, add=0):
    return tuple(min(255, int(c * factor + add)) for c in color)


def outline(inset, cut):
    """A square with the top left and bottom right corners cut."""
    a, b = inset, SIZE - 1 - inset
    corners = (a + cut, a), (b, a), (b, b - cut), (b - cut, b), (a, b), (a, a + cut)
    return [(x * SCALE, y * SCALE) for x, y in corners]


def blot(q, x, y, sides, step, width, height):
    return [(x + math.cos(i * step) * width * q.uniform(.5, 1.3), y + math.sin(i * step) * height * q.uniform(.4, 1))
            for i in range(sides)]


def plate(name, fill, edge, opacity=255, border=2, bar=None, worn=True, seed=1):
    q = random.Random(seed)
    full = SIZE * SCALE
    image = Image.new('RGB', (full, full), INK)
    draw = ImageDraw.Draw(image)
    inner = outline(3 + border, 17 - border * .4)
    draw.polygon(outline(3, 17), fill=edge)
    draw.polygon(inner, fill=fill)

    light, dark = tone(fill, 1.16, 7), tone(fill, .8)
    top = (4 + border) * SCALE
    draw.line([((20 + border) * SCALE, top), ((SIZE - 6 - border) * SCALE, top)], fill=light, width=2 * SCALE)
    if worn:
        # Only near the corners, the part that is never stretched
        for cx, cy, sx, sy in (SIZE - 6, 6, -1, 1), (6, SIZE - 6, 1, -1), (24, 8, 1, 1):
            for _ in range(5):
                x, y, r = cx + sx * q.uniform(0, 20), cy + sy * q.uniform(0, 20), q.uniform(1, 3.4)
                draw.polygon(blot(q, x * SCALE, y * SCALE, 6, 1.05, r * SCALE, r * SCALE), fill=q.choice((light, dark, dark)))
        draw.line([((SIZE - 24) * SCALE, (SIZE - 8) * SCALE), ((SIZE - 9) * SCALE, (SIZE - 22) * SCALE)], fill=dark, width=SCALE)
    if bar:
        end = SIZE - 4
        draw.polygon([(x * SCALE, y * SCALE) for x, y in ((3, 20), (9, 14), (9, end), (3, end))], fill=bar)

    # The ink border stays opaque on a translucent plate
    alpha = Image.new('L', (full, full), 0)
    mask = ImageDraw.Draw(alpha)
    mask.polygon(outline(0, 18), fill=255)
    mask.polygon(inner, fill=opacity)
    image = image.resize((SIZE, SIZE), Image.LANCZOS).convert('RGBA')
    image.putalpha(alpha.resize((SIZE, SIZE), Image.LANCZOS))
    image.save(os.path.join(OUT, f'UI_{name}.png'))


def stripes():
    image = Image.new('RGBA', (1024, 64), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    for x in range(-64, 1088, 64):
        draw.polygon([(x, 64), (x + 32, 0), (x + 64, 0), (x + 32, 64)], fill=SAND + (255,))
    image.resize((256, 16), Image.LANCZOS).save(os.path.join(OUT, 'UI_Strisce.png'))


def background():
    """Worn plates behind the full-screen pages. Repeats on both axes."""
    q = random.Random(9)
    image = Image.new('RGB', (1024, 1024))
    draw = ImageDraw.Draw(image)
    panels = ((0, 0, 640, 384, (29, 30, 36)), (640, 0, 1024, 384, (26, 27, 33)),
              (0, 384, 384, 1024, (26, 27, 32)), (384, 384, 1024, 1024, (30, 31, 37)))
    for x0, y0, x1, y1, color in panels:
        draw.rectangle([x0, y0, x1, y1], fill=color)
        draw.line([(x0, y1), (x0, y0), (x1, y0)], fill=(16, 15, 20), width=5)
        draw.line([(x0 + 6, y1 - 6), (x0 + 6, y0 + 6), (x1 - 6, y0 + 6)], fill=(38, 40, 47), width=2)
        for x in x0 + 24, x1 - 24:
            for y in y0 + 24, y1 - 24:
                draw.ellipse([x - 5, y - 5, x + 5, y + 5], fill=(18, 17, 22))
        for _ in range(9):
            x, y, r = q.uniform(x0 + 40, x1 - 60), q.uniform(y0 + 40, y1 - 40), q.uniform(4, 13)
            draw.polygon(blot(q, x, y, 7, .9, r, r * .8), fill=q.choice(((23, 23, 28), (35, 36, 43))))
    image.resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, 'UI_Fondo.png'))


def danger():
    """Red borders of the screen when the player is hit or about to fall."""
    width, height = 480, 270
    image = Image.new('RGBA', (width, height))
    pixels = image.load()
    for y in range(height):
        for x in range(width):
            across, down = abs(x / (width - 1) * 2 - 1), abs(y / (height - 1) * 2 - 1)
            edge = (across ** 4 + down ** 4) ** .25
            strength = max(0, min(1, (edge - .72) / .4))
            pixels[x, y] = (176, 34, 26, int(215 * strength ** 1.5))
    image.save(os.path.join(OUT, 'UI_Pericolo.png'))


def direction():
    """An arc towards the top: who has hit is there."""
    size = 512
    full = size * 2
    image = Image.new('RGBA', (full, full), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)

    def arc(half, inner, outer, color):
        turns = [math.radians(-90 - half + half * 2 * i / 40) for i in range(41)]
        point = lambda angle, radius: (full / 2 + math.cos(angle) * radius, full / 2 + math.sin(angle) * radius)
        draw.polygon([point(a, outer) for a in turns] + [point(a, inner) for a in reversed(turns)], fill=color)

    arc(25, 410, 470, INK + (255,))
    arc(23.6, 420, 460, (222, 70, 50, 255))
    draw.polygon([(full / 2 - 46, 60), (full / 2 + 46, 60), (full / 2, 4)], fill=INK + (255,))
    draw.polygon([(full / 2 - 28, 58), (full / 2 + 28, 58), (full / 2, 22)], fill=(222, 70, 50, 255))
    image.resize((size, size), Image.LANCZOS).save(os.path.join(OUT, 'UI_Direzione.png'))


plate('Pannello', (24, 24, 30), LINE, opacity=232, border=1, seed=2)
plate('Fessura', (17, 16, 21), (58, 62, 68), opacity=240, border=1, worn=False)
plate('Piastra', GRAPHITE, (74, 79, 86), seed=3)
plate('Piastra_Sopra', (62, 66, 74), MINT, seed=3)
plate('Piastra_Scelta', (58, 63, 70), MINT, border=3, bar=MINT, seed=3)
plate('Piastra_Pronta', (44, 78, 50), GREEN, border=3, bar=GREEN, seed=3)
plate('Principale', (138, 222, 192), (196, 255, 232), seed=4)
plate('Principale_Sopra', (176, 245, 220), (230, 255, 246), seed=4)
stripes()
background()
danger()
direction()
