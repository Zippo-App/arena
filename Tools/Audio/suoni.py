"""Crea tutti i suoni e la musica di Arena 2.0, senza registrazioni di altri.

    pip install numpy scipy
    python Tools/Audio/suoni.py            # tutto
    python Tools/Audio/suoni.py Fuoco_     # solo i file il cui nome contiene "Fuoco_"

Gli effetti sono WAV mono, perché Unity li posiziona nell'arena. Musica e ambiente sono OGG stereo e
servono ffmpeg con libvorbis. Ogni suono ha il suo seme: rifarlo dà lo stesso file.
"""
import subprocess
import sys
import wave
import zlib
from pathlib import Path

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt, sosfiltfilt

RATE = 44100
ROOT = Path(__file__).resolve().parents[2] / 'Assets/_Arena/Audio'
rng = np.random.default_rng(0)
MADE = {}


# ---------------------------------------------------------------- mattoni

def t(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def noise(seconds):
    return rng.standard_normal(int(seconds * RATE))


def low(x, hz, order=2):
    return sosfilt(butter(order, min(hz, RATE * .45), 'low', fs=RATE, output='sos'), x)


def high(x, hz, order=2):
    return sosfilt(butter(order, hz, 'high', fs=RATE, output='sos'), x)


def band(x, lo, hi, order=2):
    return high(low(x, hi, order), lo, order)


def sweep(x, start, end, q=1.2, shape=1.0):
    """Filtro passa banda che si sposta: il soffio di ciò che passa veloce."""
    n, block = len(x), 512
    out, window = np.zeros(n + block * 2), np.hanning(block * 2)
    padded = np.concatenate([x, np.zeros(block * 2)])
    freqs = np.fft.rfftfreq(block * 2, 1 / RATE)
    for i in range(0, n, block):
        at = (i / max(1, n)) ** shape
        centre = start * (end / start) ** at
        gain = np.exp(-(np.log(np.maximum(freqs, 1) / centre) ** 2) * q * 2)
        out[i:i + block * 2] += np.fft.irfft(np.fft.rfft(padded[i:i + block * 2] * window) * gain)
    return out[:n]


def fall(n, seconds, attack=.002):
    """Attacco e poi discesa: a `seconds` è rimasto un millesimo."""
    x = np.arange(n) / RATE
    return np.minimum(1, x / attack) * np.exp(-6.9 * x / seconds)


def swell(n, peak):
    """Sale fino a `peak` (0..1) e scende."""
    x = np.linspace(0, 1, n)
    return np.where(x < peak, (x / peak) ** 1.6, ((1 - x) / (1 - peak)) ** 1.8)


def tone(seconds, start, end=None, kind='sin', curve=.12, phase=0.0):
    """Nota che scivola da una frequenza all'altra."""
    x = t(seconds)
    end = start if end is None else end
    hz = end + (start - end) * np.exp(-x / curve)
    p = 2 * np.pi * np.cumsum(hz) / RATE + phase
    if kind == 'sin':
        return np.sin(p)
    saw = np.zeros_like(x)
    top = int(min(40, RATE * .42 / max(start, end)))
    for k in range(1, top + 1, 2 if kind == 'square' else 1):
        saw += np.sin(p * k) / k
    return saw * .6


def drive(x, amount):
    return np.tanh(x * amount) / np.tanh(amount)


def mix(*parts):
    """Ogni parte è (ritardo in secondi, volume, segnale)."""
    n = max(int(at * RATE) + len(x) for at, _, x in parts)
    out = np.zeros(n)
    for at, gain, x in parts:
        i = int(at * RATE)
        out[i:i + len(x)] += x * gain
    return out


def room(x, seconds=.9, amount=.18, dark=3200):
    """Riverbero corto di una piazza chiusa tra i palazzi."""
    n = int(seconds * RATE)
    tail = low(rng.standard_normal(n), dark) * np.exp(-6.9 * np.arange(n) / n)
    tail[:int(.012 * RATE)] = 0
    tail /= np.sqrt(np.sum(tail ** 2))
    return np.concatenate([x, np.zeros(n - 1)]) + fftconvolve(x, tail) * amount


def grains(seconds, count, lo, hi, decay, spread=1.0):
    """Tanti piccoli pezzi che cadono o scoppiettano."""
    out = np.zeros(int(seconds * RATE) + RATE // 2)
    for _ in range(count):
        at = int(rng.random() ** spread * seconds * RATE)
        d = decay * rng.uniform(.4, 1.4)
        n = int(d * RATE) + 32
        hz = lo * (hi / lo) ** rng.random()
        piece = band(rng.standard_normal(n), hz * .7, hz * 1.4) * fall(n, d, .0006)
        out[at:at + n] += (piece * rng.uniform(.3, 1) * 3)[:len(out) - at]
    return out


def thump(start, end, seconds, curve=.045, click=.25):
    n = int(seconds * RATE)
    return tone(seconds, start, end, curve=curve) * fall(n, seconds) + band(noise(seconds), 900, 5000) * fall(n, .03, .0005) * click


# ---------------------------------------------------------------- pietra e fuoco

def stone_hit(size, seconds):
    """Pietra contro pietra: colpo basso, spacco secco, frammenti."""
    n = int(seconds * RATE)
    crack = band(noise(seconds), 500 / size, 3800 / size ** .4) * fall(n, .10 * size, .0005)
    rings = sum(tone(seconds, hz * rng.uniform(.94, 1.06) / size) * fall(n, .07 * size) * .5 for hz in (640, 1010, 1530))
    return drive(mix((0, 1.1, thump(190 / size, 48, .26 * size, .03)), (0, 1.0, crack), (0, .35, rings),
                     (.02, .30, grains(.22 * size, int(16 * size), 900, 4200, .035, 1.7))), 1.6)


def rock_blast(size, seconds):
    n = int(seconds * RATE)
    body = low(noise(seconds), 420) * fall(n, seconds * .7, .003)
    return drive(mix((0, 1.5, thump(120, 32, .7 * size, .07, .5)), (0, 2.2, body), (0, .9, stone_hit(1.5, seconds * .6)),
                     (.06, .5, grains(seconds * .75, int(60 * size), 500, 3200, .06, 1.6))), 1.9)


def rumble(seconds, peak=.6):
    n = int(seconds * RATE)
    shaking = 1 + .5 * np.sin(2 * np.pi * 11 * t(seconds)[:n])
    return drive(low(noise(seconds), 130, 3) * swell(n, peak) * shaking * 5 + grains(seconds, 24, 700, 2600, .04)[:n] * .35 * swell(n, peak), 1.4)


def fire_burst(size, seconds):
    """Fiammata: soffio che si apre, pancia bassa, scoppiettio."""
    n = int(seconds * RATE)
    roar = sweep(noise(seconds), 1500 / size, 220 / size, .7) * fall(n, seconds * .8, .006)
    flutter = 1 + .5 * np.clip(low(noise(seconds), 26) * 16, -1, 1)
    return drive(mix((0, 1.0, thump(150 / size, 42, .32 * size, .05, .35)), (0, 3.2, roar * flutter),
                     (.015, .28, grains(seconds * .7, int(30 * size), 1800, 7000, .014, 1.4))), 1.6)


def flame(seconds, peak=.25):
    n = int(seconds * RATE)
    wobble = 1 + .6 * np.clip(low(noise(seconds), 14) * 22, -1, 1)
    return (band(noise(seconds), 180, 1500) * wobble * 1.4 + grains(seconds, int(38 * seconds), 1800, 6500, .012)[:n] * .45) * swell(n, peak)


def whoosh(seconds, start, end, peak=.35):
    return sweep(noise(seconds), start, end, 1.0) * swell(int(seconds * RATE), peak) * 3


def bell(hz, seconds, bright=1.0):
    n = int(seconds * RATE)
    return sum(tone(seconds, hz * m) * fall(n, seconds * d) * g
               for m, d, g in ((1, 1, 1), (2.01, .6, .45 * bright), (2.98, .42, .28 * bright), (5.1, .2, .12 * bright)))


def pad(hz, seconds, attack=.05):
    n = int(seconds * RATE)
    voices = sum(tone(seconds, hz * d, kind='saw', phase=rng.uniform(0, 6)) for d in (.995, 1.0, 1.006))
    return low(voices, hz * 5) * fall(n, seconds, attack) * .4


# ---------------------------------------------------------------- aria

def gust(size, seconds, peak=.12):
    """Colpo d'aria: schiocco leggero, soffio largo, niente scoppiettio."""
    n = int(seconds * RATE)
    return drive(mix((0, .8, thump(210 / size, 70 / size, .16 * size, .03, .15)), (0, 1.0, whoosh(seconds, 2600 / size, 420 / size, peak)),
                     (0, .5, band(noise(seconds), 2500, 9000) * fall(n, seconds * .35, .002))), 1.3)


def spinning(seconds, turns, start, end, peak=.3):
    """Vento che gira: il soffio passa e ripassa."""
    x = t(seconds)
    return whoosh(seconds, start, end, peak) * (1 + .6 * np.sin(2 * np.pi * turns * x)) + .5 * sweep(noise(seconds), start * 2, end * 2, 3) * swell(len(x), peak) * (1 + .8 * np.sin(2 * np.pi * turns * x + 1.5))


# ---------------------------------------------------------------- acqua

def bubbles(seconds, count, lo=420, hi=1500, decay=.05):
    """Bolle e gocce: note brevissime che salgono, ognuna da una bolla d'aria che si chiude."""
    out = np.zeros(int((seconds + .3) * RATE))
    for _ in range(count):
        hz, long, at = np.exp(rng.uniform(np.log(lo), np.log(hi))), decay * rng.uniform(.6, 1.8), int(rng.uniform(0, seconds) * RATE)
        x = t(long * 4)
        drop = np.sin(2 * np.pi * hz * (x + .4 * x * x / long)) * np.exp(-x / long) * rng.uniform(.3, 1)
        end = min(len(out), at + len(x))
        out[at:end] += drop[:end - at]
    return out * .45


def splash(size, seconds, peak=.02):
    """Massa d'acqua che colpisce: tonfo pieno, scroscio chiuso in alto, bolle dopo."""
    n = int(seconds * RATE)
    wash = band(noise(seconds), 240 / size, 3800 / size ** .5) * fall(n, seconds * .7, peak)
    return drive(mix((0, 1.0, thump(150 / size, 52 / size, .18 * size, .03, .3)), (0, .55, wash), (seconds * .08, .8, bubbles(seconds * .55, int(16 * size), 380 / size, 1500 / size))), 1.2)


def pour(seconds, start, end, peak=.3):
    """Acqua che scorre: soffio basso e gorgoglio continuo, senza il fischio del vento."""
    x = t(seconds)
    flow = sweep(noise(seconds), start, end, .9) * swell(len(x), peak) * (1 + .25 * np.sin(2 * np.pi * 5.3 * x + 2 * np.sin(2 * np.pi * 1.7 * x)))
    return mix((0, 1, flow), (0, .7, bubbles(seconds * .9, int(26 * seconds), 300, 1100)))


# ---------------------------------------------------------------- uscita

def save(name, x, peak=.8, tail=.02):
    MADE[name] = True
    x = high(x, 28)
    # Toglie il silenzio finale e chiude senza scatti.
    loud = np.nonzero(np.abs(x) > np.max(np.abs(x)) * .0015)[0]
    x = x[:min(len(x), loud[-1] + int(tail * RATE))]
    fade = min(len(x) // 2, int(.02 * RATE))
    x[-fade:] *= np.linspace(1, 0, fade)
    x = x / np.max(np.abs(x)) * peak
    path = ROOT / 'SFX' / f'SFX_{name}.wav'
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), 'wb') as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(RATE)
        out.writeframes((x * 32767).astype('<i2').tobytes())


def save_loop(name, x, peak=.8):
    """`x` ha due colonne e finisce dove ricomincia."""
    path = ROOT / 'Music' / f'MUS_{name}.ogg'
    path.parent.mkdir(parents=True, exist_ok=True)
    data = (np.clip(x * peak, -1, 1) * 32767).astype('<i2').tobytes()
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 's16le', '-ar', str(RATE), '-ac', '2', '-i', '-',
                    '-c:a', 'libvorbis', '-q:a', '5', '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact', str(path)],
                   input=data, check=True)


# ---------------------------------------------------------------- effetti

def effects():
    def several(name, count, make, **options):
        for i in range(1, count + 1):
            yield f'{name}_{i}', make, options

    yield from several('Passo', 4, lambda: mix((0, 1, thump(130, 60, .07, .02, .5)), (.0, .8, band(noise(.09), 700, 3200) * fall(int(.09 * RATE), .06)),
                                               (.03, .25, grains(.05, 5, 1500, 5000, .012))), peak=.5)
    yield from several('Salto', 2, lambda: mix((0, .7, thump(150, 70, .1, .03, .3)), (0, .9, whoosh(.22, 500, 1500, .4))), peak=.5)
    yield from several('Atterraggio', 2, lambda: mix((0, 1, thump(120, 42, .2, .03, .5)), (0, .9, band(noise(.2), 300, 2400) * fall(int(.2 * RATE), .13)),
                                                     (.03, .3, grains(.12, 10, 1200, 4500, .015))), peak=.65)
    yield from several('Fuoco_Schivata', 2, lambda: mix((0, 1, whoosh(.34, 2400, 500, .18)), (0, 1.0, flame(.5, .15)), (.02, .5, fire_burst(.6, .3))), peak=.6)
    # Si tuffa, scava e riemerge.
    yield from several('Terra_Schivata', 2, lambda: mix((0, .9, stone_hit(.9, .2)), (.05, .9, rumble(.42, .5)), (.08, .5, grains(.32, 26, 500, 2600, .03)), (.38, .8, stone_hit(1.1, .3))), peak=.65)

    yield from several('Terra_Lancio', 3, lambda: mix((0, .8, whoosh(.2, 420, 1300, .25)), (0, .8, stone_hit(.7, .12))), peak=.55)
    yield from several('Terra_LancioPesante', 2, lambda: mix((0, 1, whoosh(.36, 260, 900, .3)), (0, 1, stone_hit(1.3, .3))), peak=.7)
    yield from several('Terra_Impatto', 3, lambda: room(stone_hit(.95, .32), .5, .12), peak=.7)
    yield from several('Terra_ImpattoPesante', 2, lambda: room(stone_hit(1.6, .55), .7, .16), peak=.82)
    yield from several('Terra_Esplosione', 2, lambda: room(rock_blast(1.1, 1.1), 1.2, .2, 2200), peak=.95)
    yield from several('Terra_Spuntoni', 2, lambda: room(mix((0, 1, rock_blast(.9, .9)), (0, .8, whoosh(.3, 200, 1400, .6)),
                                                             (.05, .7, stone_hit(1.1, .4)), (.11, .5, stone_hit(.8, .3))), 1, .18), peak=.92)
    yield 'Terra_Segnale', lambda: rumble(.55, .85), dict(peak=.6)
    yield 'Terra_Pareti', lambda: room(mix((0, 1, rock_blast(1.3, 1.0)), (.05, .9, rumble(1.45, .92)), (.3, .5, tone(1.2, 36, 88, curve=.6) * swell(int(1.2 * RATE), .95))), 1, .16), dict(peak=.85)
    yield 'Terra_Schianto', lambda: room(mix((0, 1.4, thump(95, 24, 1.5, .16, .8)), (0, 1.2, rock_blast(1.8, 1.6)), (.015, 1, stone_hit(2.2, .8)), (.09, .6, stone_hit(1.4, .6)),
                                             (.25, .5, grains(1.2, 70, 400, 2600, .07, 1.5))), 1.8, .24, 1800), dict(peak=1)
    yield from several('Terra_Roccia', 3, lambda: mix((0, .9, whoosh(.24, 380, 1700, .2)), (0, 1, stone_hit(1.0, .2)), (0, .6, thump(150, 60, .12, .02))), peak=.65)
    yield from several('Terra_ImpattoRoccia', 3, lambda: room(mix((0, 1, stone_hit(1.25, .42)), (.03, .5, grains(.3, 22, 800, 3800, .03, 1.5))), .6, .14), peak=.78)
    yield 'Terra_Bastione', lambda: room(mix((0, .8, rumble(.25, .7)), (.1, 1, stone_hit(1.8, .6)), (.12, .30, bell(164, 1.3, 1.6)), (.12, .22, bell(247, 1.0, 1.6)),
                                             (.17, .6, stone_hit(1.2, .4))), .9, .18), dict(peak=.85)

    yield from several('Fuoco_Lancio', 3, lambda: mix((0, 1, whoosh(.24, 2400, 600, .15)), (0, .8, fire_burst(.6, .2))), peak=.55)
    yield from several('Fuoco_LancioPesante', 2, lambda: mix((0, .8, whoosh(.4, 1500, 320, .2)), (0, 1, fire_burst(1.1, .45))), peak=.7)
    yield from several('Fuoco_Impatto', 3, lambda: room(fire_burst(.8, .34), .4, .1), peak=.68)
    yield from several('Fuoco_ImpattoPesante', 2, lambda: room(fire_burst(1.3, .6), .6, .14), peak=.8)
    yield from several('Fuoco_Esplosione', 2, lambda: room(mix((0, 1.2, thump(105, 30, .8, .08, .6)), (0, 1, fire_burst(1.7, 1.1)), (.05, .5, flame(1.1, .1))), 1.2, .2, 2600), peak=.95)
    yield 'Fuoco_Segnale', lambda: mix((0, 1, whoosh(.5, 300, 2600, .9)), (0, .6, flame(.5, .85))), dict(peak=.55)
    yield 'Fuoco_Muro', lambda: room(mix((0, .5, whoosh(.42, 300, 2200, .9)), (.4, 1.1, fire_burst(1.4, .9)), (.42, .9, flame(2.6, .08))), .7, .12), dict(peak=.85)
    yield from several('Fuoco_Vampa', 2, lambda: mix((0, 1, whoosh(.6, 900, 2600, .4) * (1 + .5 * np.sin(2 * np.pi * 13 * t(.6)))), (0, .8, fire_burst(.9, .4))), peak=.7)
    yield from several('Fuoco_Fiamma', 3, lambda: mix((0, 1, whoosh(.5, 700, 2300, .25) * (1 + .4 * np.sin(2 * np.pi * 9 * t(.5)))), (0, .7, fire_burst(.75, .3)), (.05, .5, flame(.6, .2))), peak=.6)
    yield from several('Fuoco_ImpattoFiamma', 3, lambda: room(mix((0, 1, fire_burst(1.0, .45)), (0, .4, thump(130, 50, .2, .03))), .5, .12), peak=.74)
    yield 'Fuoco_Carica', lambda: mix((0, .9, fire_burst(1.2, .5)), (.1, 1.1, whoosh(1.25, 180, 3400, .94)), (.1, .9, flame(1.25, .95)), (.1, .45, pad(98, 1.2, .8)), (.1, .3, pad(147, 1.2, 1.0))), dict(peak=.85)
    yield 'Fuoco_Picchiata', lambda: mix((0, 1.1, whoosh(.75, 3400, 380, .3)), (0, 1, fire_burst(1.5, .75)), (0, .6, flame(.8, .2))), dict(peak=.85)
    yield 'Fuoco_Meteora', lambda: room(mix((0, 1.5, thump(88, 24, 1.5, .15, .8)), (0, 1.2, fire_burst(2.1, 1.5)), (.02, .8, rock_blast(1.3, 1.2)), (.1, .9, flame(2.9, .06))), 1.6, .24, 2200), dict(peak=1)
    yield from several('Fuoco_OndaSolare', 2, lambda: room(mix((0, 1.2, thump(100, 30, .8, .09, .5)), (0, 1.1, whoosh(.75, 3200, 240, .12)), (0, 1, fire_burst(1.6, .9)), (.04, .35, pad(110, .8, .01))), 1, .18, 3000), peak=.92)
    yield 'Fuoco_Propulsione', lambda: mix((0, 1.1, fire_burst(1.5, .7)), (0, .8, whoosh(.55, 2600, 260, .1))), dict(peak=.85)

    yield from several('Aria_Schivata', 2, lambda: mix((0, 1, whoosh(.36, 900, 3600, .3)), (.05, .5, gust(.6, .3))), peak=.55)
    yield from several('Aria_Lancio', 3, lambda: mix((0, 1, gust(.8, .24)), (0, .4, thump(260, 90, .07, .02, .4))), peak=.55)
    yield from several('Aria_LancioPesante', 2, lambda: room(mix((0, 1, gust(1.5, .55, .1)), (.03, .7, whoosh(.5, 1800, 260, .2))), .5, .1), peak=.75)
    yield from several('Aria_Taglio', 3, lambda: mix((0, 1, whoosh(.3, 1400, 5200, .3)), (.02, .25, bell(1760 * rng.uniform(.98, 1.02), .18, .6)), (0, .4, gust(.6, .2))), peak=.55)
    yield from several('Aria_Impatto', 3, lambda: room(mix((0, 1, gust(.9, .3, .05)), (0, .6, thump(170, 60, .12, .02, .5))), .4, .1), peak=.65)
    yield from several('Aria_ImpattoPesante', 2, lambda: room(mix((0, 1, gust(1.6, .6, .05)), (0, .9, thump(130, 45, .3, .04, .6))), .7, .15), peak=.82)
    yield 'Aria_Segnale', lambda: spinning(.5, 7, 260, 1500, .9), dict(peak=.45)
    yield from several('Aria_Corrente', 2, lambda: room(mix((0, 1, gust(1.7, .5, .08)), (0, 1.1, whoosh(.9, 260, 2800, .45)), (.05, .5, spinning(.8, 6, 500, 2400, .4))), .8, .16), peak=.85)
    yield 'Aria_Bolla', lambda: room(mix((0, 1, whoosh(.4, 500, 2600, .5)), (.05, .35, bell(880, .9, .5)), (.05, .25, bell(1319, .8, .5)), (.1, .4, spinning(1.4, 4, 700, 900, .3))), .7, .18), dict(peak=.6)
    yield 'Aria_Tornado', lambda: room(mix((0, 1.1, spinning(2.3, 5, 320, 620, .4)), (0, .8, low(noise(2.3), 160, 3) * swell(int(2.3 * RATE), .35) * 5), (0, .7, gust(1.8, .6))), 1, .16), dict(peak=.9)
    yield 'Aria_Vortice', lambda: mix((0, 1, spinning(2.05, 4, 1500, 300, .75)), (.3, .5, pad(98, 1.7, 1.2)), (0, .5, gust(1.2, .4))), dict(peak=.7)

    yield from several('Acqua_Schivata', 2, lambda: mix((0, 1, pour(.45, 500, 1500, .3)), (.06, .7, splash(.7, .5))), peak=.55)
    yield from several('Acqua_Lancio', 3, lambda: mix((0, 1, pour(.26, 900, 1900, .15)), (0, .6, thump(230, 90, .08, .02, .4)), (.02, .6, bubbles(.16, 7, 700, 1900))), peak=.55)
    yield from several('Acqua_LancioPesante', 2, lambda: room(mix((0, 1, splash(1.2, .7, .08)), (0, .8, pour(.55, 380, 1500, .3))), .5, .1), peak=.75)
    yield from several('Acqua_Impatto', 3, lambda: room(splash(.85, .42), .4, .1), peak=.65)
    yield from several('Acqua_ImpattoPesante', 2, lambda: room(mix((0, 1, splash(1.6, .95)), (.05, .5, pour(.8, 900, 300, .1))), .8, .16), peak=.85)
    yield from several('Acqua_Frusta', 2, lambda: room(mix((0, .7, pour(.4, 420, 2400, .8)), (.10, 1, splash(1.0, .6)), (.10, .5, band(noise(.05), 900, 5200) * fall(int(.05 * RATE), .03))), .5, .1), peak=.75)
    yield 'Acqua_Segnale', lambda: mix((0, 1, pour(.5, 320, 1300, .9)), (0, .6, bubbles(.45, 14, 500, 1500))), dict(peak=.5)
    yield from several('Acqua_Cascata', 2, lambda: room(mix((0, 1.2, splash(1.9, 1.2)), (0, 1, pour(1.1, 1400, 340, .12)), (.08, .7, thump(74, 34, .5, .05, .3))), 1, .18), peak=.92)
    yield 'Acqua_Mulinello', lambda: room(mix((0, 1, pour(1.6, 420, 700, .3)), (.05, .3, bell(587, 1.0, .5)), (.15, .3, bell(880, .9, .5))), .7, .18), dict(peak=.6)
    yield 'Acqua_Tsunami', lambda: room(mix((0, 1.3, low(noise(2.4), 150, 3) * swell(int(2.4 * RATE), .3) * 5), (0, 1.1, pour(2.4, 260, 900, .35)), (.25, .9, splash(2.2, 1.7, .12)), (0, .8, thump(64, 28, 1.1, .12, .4))), 1.4, .2, 2600), dict(peak=1)
    yield from several('Acqua_Risacca', 2, lambda: room(mix((0, 1, pour(1.5, 340, 1100, .25)), (.05, .8, splash(1.3, .8, .08)), (.75, .6, pour(.8, 1100, 300, .4))), .8, .15), peak=.8)
    yield 'Acqua_Legame', lambda: mix((0, 1, pour(1.6, 700, 1000, .1)), (0, .4, pad(147, 1.5, .1)), (0, .5, bubbles(1.4, 46, 600, 1700))), dict(peak=.62)
    yield from several('Acqua_Bolla', 2, lambda: mix((0, .9, pour(.35, 1500, 380, .6)), (0, .7, thump(260, 480, .22, .04, .1)), (.05, .6, bubbles(.35, 16, 380, 1000, .08))), peak=.62)
    yield from several('Acqua_Implosione', 2, lambda: room(mix((0, .8, whoosh(.16, 500, 2200, .95)), (.12, 1.3, splash(1.7, 1.0)), (.12, .7, thump(120, 32, .5, .03, .6))), .9, .18), peak=.92)

    # Conferme: note della stessa scala della musica, in re minore.
    yield from several('Colpo', 3, lambda: mix((0, 1, thump(420, 180, .05, .01, 1.2)), (0, .35, bell(1175 * rng.uniform(.99, 1.01), .09))), peak=.5)
    yield from several('ColpoPesante', 2, lambda: mix((0, 1.2, thump(240, 70, .16, .02, 1.4)), (0, .4, bell(880, .22)), (0, .3, bell(1319, .2))), peak=.7)
    yield from several('Subito', 3, lambda: drive(mix((0, 1.3, thump(170, 55, .16, .025, .8)), (0, .5, band(noise(.14), 250, 1300) * fall(int(.14 * RATE), .1))), 2), peak=.7)
    yield 'Eliminazione', lambda: room(mix((0, 1.2, thump(110, 30, 1, .12, .8)), (0, .5, pad(73.4, 1.6, .01)), (0, .4, pad(110, 1.4, .01)), (.02, .4, whoosh(.9, 2400, 120, .05))), 1.6, .3), dict(peak=.9)
    yield 'ComboValida', lambda: room(mix((0, .6, bell(587, .5)), (.07, .6, bell(880, .5)), (.14, .8, bell(1175, .8))), .6, .15), dict(peak=.55)
    yield 'ComboInterrotta', lambda: mix((0, .8, tone(.2, 233, 196, 'square') * fall(int(.2 * RATE), .2)), (.09, .8, tone(.25, 175, 147, 'square') * fall(int(.25 * RATE), .24))), dict(peak=.3)
    yield 'Annullamento', lambda: room(mix((0, .8, whoosh(.3, 500, 4200, .7)), (.12, .8, bell(1175, .6, 1.5)), (.12, .5, bell(1760, .5, 1.5)), (.12, .8, thump(200, 60, .2))), .7, .2), dict(peak=.7)
    yield 'BurnoutInizio', lambda: room(mix((0, .8, tone(.9, 440, 55, 'saw', .3) * fall(int(.9 * RATE), 1)), (0, .8, flame(.9, .1)), (0, .9, thump(100, 36, .5))), .8, .2), dict(peak=.75)
    yield 'BurnoutFine', lambda: room(mix((0, .8, whoosh(.5, 300, 2000, .7)), (.2, .6, bell(587, .6)), (.28, .6, bell(880, .7))), .7, .2), dict(peak=.5)
    yield 'UltimatePronta', lambda: room(mix((0, .7, whoosh(.5, 200, 3000, .85)), (.3, .5, pad(147, 1.4, .02)), (.3, .5, pad(220, 1.4, .02)), (.3, .6, bell(587, 1.2)),
                                             (.38, .6, bell(880, 1.2)), (.46, .7, bell(1175, 1.4))), 1.1, .25), dict(peak=.75)
    yield 'Battito', lambda: mix((0, 1, thump(70, 40, .16, .03, 0)), (.2, .7, thump(62, 38, .16, .03, 0))), dict(peak=.75)
    yield 'Conto', lambda: room(mix((0, 1, thump(150, 73, .3, .03, .5)), (0, .6, bell(294, .45, .6))), .7, .18), dict(peak=.7)
    yield 'Combatti', lambda: room(mix((0, 1.3, thump(130, 36, .8, .06, .9)), (0, .6, pad(147, 1.3, .005)), (0, .6, pad(220, 1.3, .005)), (0, .6, pad(294, 1.2, .005)), (0, .5, bell(587, 1))), 1.4, .28), dict(peak=.95)
    chords = lambda notes, step, long: room(mix(*[(i * step, .5, pad(hz, long, .01)) for i, hz in enumerate(notes)], *[(i * step, .3, bell(hz * 2, long * .7)) for i, hz in enumerate(notes)],
                                                (0, .9, thump(110, 40, .6, .06))), 1.8, .3)
    yield 'Vittoria', lambda: chords((146.8, 220, 293.7, 370, 440, 587.3), .13, 2.4), dict(peak=.85)
    yield 'Sconfitta', lambda: chords((220, 174.6, 146.8, 116.5), .28, 2.2), dict(peak=.75)
    yield 'Passaggio', lambda: mix((0, 1, bell(1480, .05, .4)), (0, .3, band(noise(.02), 2000, 7000) * fall(int(.02 * RATE), .015))), dict(peak=.22)
    yield 'Pressione', lambda: mix((0, 1, thump(300, 120, .07, .012, .9)), (.012, .5, bell(740, .12, .7))), dict(peak=.42)


# ---------------------------------------------------------------- musica

BPM, BARS = 104, 16
BEAT = 60 / BPM
LOOP = int(round(BARS * 4 * BEAT * RATE))
D2 = 73.42
# Re minore: i, VI, III, VII, due volte; nella seconda metà iv e V.
ROOTS = [0, 0, -4, -4, 3, 3, -2, -2, 0, 0, -4, -4, 5, 5, -5, -5]
MINOR = {0: (0, 3, 7), -4: (0, 4, 7), 3: (0, 4, 7), -2: (0, 4, 7), 5: (0, 3, 7), -5: (0, 4, 7)}


def hz(semitones, base=D2):
    return base * 2 ** (semitones / 12)


class Track:
    """Due canali che si richiudono su se stessi: quello che esce dalla fine rientra all'inizio."""

    def __init__(self, length=LOOP):
        self.x = np.zeros((length, 2))

    def add(self, beat, gain, sound, pan=0.0):
        start = int(round(beat * BEAT * RATE))
        index = (start + np.arange(len(sound))) % len(self.x)
        for channel, side in enumerate((np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4))):
            np.add.at(self.x[:, channel], index, sound * gain * side * 1.414)

    def echo(self, beats, amount):
        shift = int(beats * BEAT * RATE)
        wet = np.roll(self.x, shift, 0)[:, ::-1] * amount
        self.x += wet + np.roll(wet, shift, 0)[:, ::-1] * amount

    def space(self, seconds, amount, dark=3000):
        n = int(seconds * RATE)
        for channel in (0, 1):
            tail = low(rng.standard_normal(n), dark) * np.exp(-6.9 * np.arange(n) / n)
            tail /= np.sqrt(np.sum(tail ** 2))
            wide = np.zeros(len(self.x))
            wide[:n] = tail
            self.x[:, channel] += np.fft.irfft(np.fft.rfft(self.x[:, channel]) * np.fft.rfft(wide), len(self.x)) * amount


def drum(start, end, seconds, curve, click):
    return drive(thump(start, end, seconds, curve, click), 1.8)


def match_music():
    base, drums, lead = Track(), Track(), Track()
    # Strato 1: basso che pulsa, tappeto scuro, piccoli colpi lontani.
    for bar, root in enumerate(ROOTS):
        for step in range(8):
            accent = 1 if step in (0, 3, 6) else .55
            note = hz(root) if step != 7 else hz(root + 7 if root <= 0 else root)
            seconds = BEAT * .48
            pluck = low(tone(seconds, note, kind='saw') + .7 * tone(seconds, note / 2), 520) * fall(int(seconds * RATE), seconds * 1.3, .004)
            base.add(bar * 4 + step * .5, .42 * accent, pluck)
        for i, interval in enumerate(MINOR[root]):
            seconds = BEAT * 4.6
            n = int(seconds * RATE)
            voice = sum(tone(seconds, hz(root + 12 + interval) * d, kind='saw', phase=rng.uniform(0, 6)) for d in (.994, 1.005))
            base.add(bar * 4, .075, low(voice, 750) * np.minimum(1, np.minimum(np.arange(n) / (.5 * RATE), (n - np.arange(n)) / (.6 * RATE))), (-.6, .6, 0)[i])
        base.add(bar * 4, .5, drum(95, 38, .5, .05, .15))
        base.add(bar * 4 + 2.5, .28, drum(95, 40, .4, .05, .1))
    base.space(1.6, .16)

    # Strato 2: tamburi e piatti, entrano con i colpi.
    for bar in range(BARS):
        for beat in (0, 1.5, 2.5) if bar % 2 == 0 else (0, .75, 2.5, 3.25):
            drums.add(bar * 4 + beat, .85, drum(135, 42, .32, .035, .6))
        for beat in (1, 3):
            n = int(.24 * RATE)
            snare = drive(band(noise(.24), 700, 7000) * fall(n, .19, .001) * 1.2 + tone(.24, 210, 165) * fall(n, .12), 1.6)
            drums.add(bar * 4 + beat, .5, snare)
        for step in range(16):
            n = int(.06 * RATE)
            drums.add(bar * 4 + step * .25, (.17, .06, .11, .07)[step % 4], high(noise(.06), 6500) * fall(n, .045 if step % 4 != 2 else .06, .0008), .35 if step % 2 else -.3)
        for step in (range(8) if bar % 4 == 3 else ()):
            drums.add(bar * 4 + 2 + step * .25, .32 + step * .05, drum(210 - step * 12, 70, .22, .04, .3), (step - 3.5) / 5)
    drums.space(.9, .14)

    # Strato 3: ostinato e melodia eroica, quando si rischia.
    for bar, root in enumerate(ROOTS):
        chord = MINOR[root]
        for step in range(16):
            degree = chord[(step * 2 + step // 3) % 3] + (12 if step % 4 == 3 else 0)
            note = hz(root + 24 + degree)
            seconds = BEAT * .3
            lead.add(bar * 4 + step * .25, .13 * (1.25 if step % 4 == 0 else .8), low(tone(seconds, note, kind='saw'), 2600) * fall(int(seconds * RATE), seconds, .003), -.45 if step % 2 else .45)
    melody = [(0, 0, 3), (3, 2, 1), (4, 3, 3.5), (8, 7, 3), (11, 5, 1), (12, 3, 2), (14, 2, 2), (16, 10, 3), (19, 7, 1), (20, 7, 3.5), (24, 5, 2), (26, 2, 2), (28, 5, 3.5),
              (32, 12, 3), (35, 10, 1), (36, 7, 3.5), (40, 8, 3), (43, 7, 1), (44, 3, 3.5), (48, 5, 2), (50, 8, 2), (52, 12, 3.5), (56, 11, 2), (58, 7, 2), (60, 14, 3.5)]
    for beat, step, length in melody:
        seconds = length * BEAT
        n = int(seconds * RATE)
        x = np.arange(n) / RATE
        vibrato = 1 + .004 * np.sin(2 * np.pi * 5.2 * x) * np.minimum(1, x / .5)
        voice = np.zeros(n)
        for d in (.996, 1.0, 1.005):
            p = 2 * np.pi * np.cumsum(hz(step + 24) * d * vibrato) / RATE
            voice += sum(np.sin(p * k) / k for k in range(1, 9))
        lead.add(beat, .15, low(voice, 2100) * np.minimum(1, np.minimum(x / .05, (seconds - x) / .12)))
    lead.echo(.75, .28)
    lead.space(1.8, .2)
    return base.x, drums.x, lead.x


def menu_music():
    """Lenta e aperta: accordi larghi, un'arpa e un tamburo lontano."""
    track = Track()
    for bar, root in enumerate(ROOTS):
        for i, interval in enumerate((*MINOR[root], 12)):
            seconds = BEAT * 5
            n = int(seconds * RATE)
            voice = sum(tone(seconds, hz(root + 12 + interval) * d, kind='saw', phase=rng.uniform(0, 6)) for d in (.995, 1.0, 1.006))
            track.add(bar * 4, .085, low(voice, 900) * np.minimum(1, np.minimum(np.arange(n) / (.9 * RATE), (n - np.arange(n)) / RATE)), (-.7, .5, -.2, .7)[i])
        track.add(bar * 4, .28, tone(BEAT * 4, hz(root) / 1) * fall(int(BEAT * 4 * RATE), BEAT * 6, .03))
        for i, step in enumerate((0, 1.5, 2, 3, 3.5)):
            interval = (*MINOR[root], 12)[(i * 3 + bar) % 4]
            track.add(bar * 4 + step, .16, bell(hz(root + 24 + interval), 1.7, .5), (-.5, .4, 0, .6, -.3)[i])
        if bar % 2 == 0:
            track.add(bar * 4, .4, drum(80, 36, .9, .08, .08))
            track.add(bar * 4 + 3.5, .22, drum(80, 38, .7, .08, .05))
    track.echo(1.5, .3)
    track.space(2.6, .3, 2400)
    return track.x


def ambience():
    """Vento tra i palazzi, foglie, uccelli lontani. 30 secondi che si richiudono."""
    n = 30 * RATE
    track = Track(n)
    spectrum = np.fft.rfftfreq(n, 1 / RATE)
    x = np.arange(n) / n
    for channel in (0, 1):
        def loop_noise(centre, width):
            shape = np.exp(-(np.log(np.maximum(spectrum, 1) / centre) ** 2) / width)
            y = np.fft.irfft(shape * np.exp(2j * np.pi * rng.random(len(spectrum))), n)
            return y / np.sqrt(np.mean(y ** 2))
        gust = .55 + .3 * np.sin(2 * np.pi * (2 * x + rng.random())) + .15 * np.sin(2 * np.pi * (5 * x + rng.random()))
        rustle = np.clip(np.sin(2 * np.pi * (3 * x + rng.random())) + .3 * np.sin(2 * np.pi * (11 * x + rng.random())), 0, None)
        track.x[:, channel] = loop_noise(240, .7) * gust * .055 + loop_noise(4200, .35) * rustle * .008
    for _ in range(9):
        at, pan, start = rng.uniform(0, 29) / BEAT, rng.uniform(-.9, .9), rng.uniform(2200, 3600)
        for i in range(rng.integers(2, 5)):
            chirp = tone(.09, start * rng.uniform(.95, 1.3), start * .9, curve=.03) * swell(int(.09 * RATE), .3)
            track.add(at + i * rng.uniform(.2, .3), .012, chirp, pan)
    track.space(2, .5)
    return track.x


def main():
    global rng
    wanted = sys.argv[1] if len(sys.argv) > 1 else ''

    for name, make, options in effects():
        if wanted not in name:
            continue
        rng = np.random.default_rng(zlib.crc32(name.encode()))
        save(name, make(), **options)

    if wanted in 'Match':
        rng = np.random.default_rng(7)
        layers = match_music()
        # Lo stesso fattore per tutti, così insieme non superano il massimo.
        top = np.max(np.abs(sum(layers)))
        for name, layer in zip(('Match_Base', 'Match_Tamburi', 'Match_Tema'), layers):
            save_loop(name, layer / top, .9)
    if wanted in 'Menu':
        rng = np.random.default_rng(11)
        music = menu_music()
        save_loop('Menu', music / np.max(np.abs(music)), .8)
    if wanted in 'Ambiente':
        rng = np.random.default_rng(13)
        air = ambience()
        save_loop('Ambiente', air / np.max(np.abs(air)), .5)


if __name__ == '__main__':
    main()
