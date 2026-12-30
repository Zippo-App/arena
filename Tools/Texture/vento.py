"""Realistic wind for the abilities: the tile of the current, the puffs of dust and the leaves.

Needs numpy, scipy and opencv-python-headless. The puffs take about a minute.

  python Tools/Texture/vento.py corrente Assets/_Arena/Art/VFX
  python Tools/Texture/vento.py polvere Assets/_Arena/Art/VFX
  python Tools/Texture/vento.py foglie Assets/_Arena/Art/VFX

The wind is seen through what it carries. The tile holds streaks along U in R and wide clouds in G: Arena/WindSurface reads it.
In the sheets R, G and B are what the light shows when it comes from the right, from the left and from above, all three
multiplied by the cover, which is A: Arena/WindParticles mixes them, so the same puff is right under every sun.
"""
import math
import os
import sys

import cv2
import numpy as np
from scipy.fft import dctn, idctn
from scipy.ndimage import gaussian_filter, map_coordinates

COLUMNS, ROWS = 8, 5


def corrente(n=512):
    fy, fx = np.fft.fftfreq(n)[:, None] * n, np.fft.fftfreq(n)[None] * n

    def noise(along, power, lowest, seed):
        k = np.hypot(fx * along, fy)
        a = np.where(k > lowest, 1 / np.maximum(k, 1) ** power, 0)
        q = np.fft.ifft2(np.fft.fft2(np.random.default_rng(seed).normal(size=(n, n))) * a).real
        return np.clip((q - q.mean()) / q.std() * .2 + .5, 0, 1)

    streaks, clouds = noise(5, 1.75, 2.5, 1), noise(1.6, 1.9, 1.5, 2)
    return np.stack([streaks, clouds, clouds * 0], -1)


def atlas(frames):
    h, w = frames[0].shape[:2]
    y, x = np.mgrid[0:h, 0:w]
    edge = np.clip(np.minimum.reduce([x, w - 1 - x, y, h - 1 - y]) / (w * .08), 0, 1)[..., None]
    rows = [np.hstack([f * edge for f in frames[r * COLUMNS:(r + 1) * COLUMNS]]) for r in range(ROWS)]
    return np.vstack(rows)


def polvere(n=72, size=192):
    """A gas pushed out once, that then slows down and thins out. x to the right, z up, seen along y."""
    rng = np.random.default_rng(3)
    grid = np.stack(np.meshgrid(*[np.arange(n) - n / 2 + .5] * 3, indexing='ij'), -1)
    far, first = np.linalg.norm(grid, axis=-1), n * .085

    def noise(s):
        q = gaussian_filter(rng.normal(size=(n, n, n)).astype('f4'), s)
        return q / q.std()

    rough = .55 * noise(n * .045) + .35 * noise(n * .02)
    waves = [np.cos(np.pi * np.arange(n) / n) for _ in range(3)]
    laplace = 2 * (waves[0][:, None, None] + waves[1][None, :, None] + waves[2][None, None, :] - 3)
    laplace[0, 0, 0] = 1
    index = np.stack(np.meshgrid(*[np.arange(n, dtype='f4')] * 3, indexing='ij'))
    speed, dust, frames = np.zeros((3, n, n, n), 'f4'), np.zeros((n, n, n), 'f4'), []

    def light(q, axis, toward):
        q = q if toward > 0 else np.flip(q, axis)
        above = np.flip(np.cumsum(np.flip(q, axis), axis), axis) - q * .5
        return np.exp(-.10 * (above if toward > 0 else np.flip(above, axis)))

    for f in range(COLUMNS * ROWS):
        for step in range(2):
            t = f + step / 2
            push = 0
            if t < 2.4:
                born = np.clip(1.4 - far / first / (1 + .3 * t) + .9 * rough, 0, 1).astype('f4')
                dust = np.maximum(dust, born * .9)
                push = born * .34
            curl = [np.gradient(speed[2], axis=1) - np.gradient(speed[1], axis=2), np.gradient(speed[0], axis=2) - np.gradient(speed[2], axis=0),
                    np.gradient(speed[1], axis=0) - np.gradient(speed[0], axis=1)]
            much = np.sqrt(sum(c * c for c in curl))
            g = np.array(np.gradient(much))
            g /= np.sqrt((g * g).sum(0)) + 1e-4
            speed += .25 * np.stack([g[1] * curl[2] - g[2] * curl[1], g[2] * curl[0] - g[0] * curl[2], g[0] * curl[1] - g[1] * curl[0]])
            wrong = sum(np.diff(speed[a], axis=a, prepend=0) for a in range(3)) - push
            p = idctn(dctn(wrong, type=2, workers=-1) / laplace, type=2, workers=-1).astype('f4')
            for a in range(3):
                speed[a] -= np.diff(p, axis=a, append=np.take(p, [-1], a))
            back = index - .9 * speed
            dust = map_coordinates(dust, back, order=1, mode='nearest')
            speed = np.stack([map_coordinates(s, back, order=1, mode='nearest') for s in speed]) * .975
            dust = np.maximum(0, dust * (1 - .010 - .025 * f / 40) - .0022)
        shades = [light(dust, 0, 1), light(dust, 0, -1), light(dust, 2, 1)]
        seen, out = np.ones((n, n)), np.zeros((n, n, 4))
        for j in range(n):
            a = 1 - np.exp(-.13 * dust[:, j])
            for k in range(3):
                out[..., k] += seen * a * shades[k][:, j]
            seen = seen * (1 - a)
        out[..., 3] = 1 - seen
        out = gaussian_filter(out.transpose(1, 0, 2)[::-1], (.5, .5, 0))[8:-8, 8:-8]
        frames.append(np.clip(cv2.resize(out, (size, size), interpolation=cv2.INTER_CUBIC), 0, 1))
    return atlas(frames)


def foglie(size=96, big=384):
    """A leaf that tumbles, seen from forty moments of its fall."""
    rng, frames = np.random.default_rng(11), []
    s, t = np.meshgrid(np.linspace(-1, 1, 90), np.linspace(-1, 1, 36), indexing='ij')
    wide = .26 * np.clip((1 - s * s) * (1 - .3 * s), 0, 1) ** .8
    leaf = np.stack([s * .8, t * wide, .22 * s * s + .5 * np.abs(t) * wide], -1)
    for f in range(COLUMNS * ROWS):
        a, b, c = f / 40 * 2 * math.tau, f / 40 * math.tau + .6, f / 40 * math.tau
        turn = np.array(cv2.Rodrigues(np.array([a, 0, 0]))[0]) @ cv2.Rodrigues(np.array([0, 0, b]))[0]
        turn = cv2.Rodrigues(np.array([0, c, 0]))[0] @ turn
        p = leaf @ turn.T
        normal = np.cross(np.gradient(p, axis=0), np.gradient(p, axis=1))
        normal /= np.linalg.norm(normal, axis=-1, keepdims=True) + 1e-9
        image = np.zeros((big, big, 4), 'f4')
        quads = [(p[i:i + 2, j:j + 2, 1].mean(), i, j) for i in range(89) for j in range(35)]
        for _, i, j in sorted(quads, reverse=True):
            q = np.array([p[i, j], p[i + 1, j], p[i + 1, j + 1], p[i, j + 1]])
            xy = np.stack([(q[:, 0] * .55 + .5) * big, (.5 - q[:, 2] * .55) * big], -1)
            vein = 1 - .35 * math.exp(-(t[i, j] / .12) ** 2)
            n = normal[i, j]
            shade = [vein * (.25 + .75 * max(0, k)) for k in (abs(n[0]), abs(n[0]), abs(n[2]))]
            cv2.fillConvexPoly(image, np.round(xy * 16).astype('i4'), (*shade, 1.0), cv2.LINE_AA, 4)
        frames.append(np.clip(cv2.resize(image, (size, size), interpolation=cv2.INTER_AREA), 0, 1))
    return atlas(frames)


if __name__ == '__main__':
    what, folder = sys.argv[1], sys.argv[2]
    image, name = {'corrente': (corrente, 'Corrente'), 'polvere': (polvere, 'Polvere'), 'foglie': (foglie, 'Foglie')}[what]
    image = image()
    order = [2, 1, 0, 3][:image.shape[2]]
    cv2.imwrite(os.path.join(folder, f'VFX_Aria_{name}_Mask.png'), (image[..., order] * 255 + .5).astype('u1'))
    print(name, image.shape, image.max((0, 1)))
