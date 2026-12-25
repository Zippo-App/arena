"""Disegna le icone delle abilità: sagome piatte con contorno a inchiostro, come il resto di Arena 2.0.

    pip install cairosvg
    python Tools/UI/icone.py

Ogni icona è un elenco di forme su un foglio di 128 punti, dal fondo al primo piano:
(forma, colore) con la sintassi dei tracciati SVG.
"""
from pathlib import Path

import cairosvg

OUT = Path(__file__).resolve().parents[2] / 'Assets/_Arena/Art/Icons'
INK = '#120f16'

STONE, SHADE, AMBER = '#c9c3b8', '#8d8a8c', '#f2a93b'
FIRE, DEEP, HOT = '#f4552a', '#b52a1c', '#ffd35a'


def flame(x, y, w, h, color, lean=0.0):
    """Lingua di fuoco con la base centrata in x, y."""
    p = lambda a, b: f'{x + (a + lean * b) * w:.1f} {y - b * h:.1f}'
    return (f'M{p(0, 0)} C{p(-.55, 0)} {p(-.62, .32)} {p(-.38, .52)} C{p(-.34, .40)} {p(-.24, .36)} {p(-.18, .38)} '
            f'C{p(-.26, .66)} {p(-.04, .80)} {p(.06, 1)} C{p(.10, .78)} {p(.34, .70)} {p(.30, .42)} C{p(.38, .46)} {p(.40, .54)} {p(.40, .58)} '
            f'C{p(.62, .34)} {p(.50, 0)} {p(0, 0)} Z', color)


def line(points, color, width=7):
    return ('M' + ' L'.join(f'{x} {y}' for x, y in points), color, width)


def poly(points, color):
    return ('M' + ' L'.join(f'{x} {y}' for x, y in points) + ' Z', color)


def ring(x, y, r, color, width=6):
    return (f'M{x - r} {y} a{r} {r} 0 1 0 {2 * r} 0 a{r} {r} 0 1 0 {-2 * r} 0', color, width)


ICONS = {
    'Terra_AttaccoBase': [line([(18, 82), (42, 70)], AMBER), line([(24, 102), (52, 87)], AMBER), line([(20, 60), (36, 52)], AMBER),
                          poly([(58, 44), (80, 28), (104, 38), (108, 62), (88, 80), (62, 72)], STONE),
                          poly([(62, 72), (74, 54), (108, 62), (88, 80)], SHADE)],
    'Terra_AttaccoPesante': [line([(10, 92), (30, 82)], AMBER, 8), line([(20, 112), (44, 100)], AMBER, 8),
                             poly([(32, 46), (58, 16), (98, 18), (116, 50), (106, 88), (68, 102), (36, 82)], STONE),
                             poly([(36, 82), (56, 62), (112, 64), (106, 88), (68, 102)], SHADE),
                             line([(66, 18), (76, 40), (62, 54), (78, 74), (72, 98)], AMBER, 6)],
    'Terra_Schivata': [poly([(14, 34), (36, 34), (64, 64), (36, 94), (14, 94), (42, 64)], SHADE), poly([(52, 24), (78, 24), (114, 64), (78, 104), (52, 104), (86, 64)], STONE),
                       line([(16, 112), (44, 112)], AMBER, 6)],
    'Terra_PilastroTettonico': [line([(14, 110), (114, 110)], AMBER, 7), poly([(22, 106), (22, 66), (34, 56), (46, 64), (46, 106)], SHADE),
                                poly([(82, 106), (82, 52), (94, 42), (106, 50), (106, 106)], SHADE), poly([(46, 106), (46, 26), (64, 12), (82, 24), (82, 106)], STONE),
                                line([(64, 34), (64, 92)], AMBER, 6)],
    'Terra_FrantumaRotta': [line([(12, 104), (36, 84)], AMBER), line([(34, 116), (52, 98)], AMBER), poly([(112, 14), (104, 58), (64, 96), (34, 94), (32, 64), (70, 24)], AMBER),
                            poly([(112, 14), (66, 62), (34, 94), (64, 96), (104, 58)], STONE), poly([(20, 40), (38, 34), (34, 52)], STONE), poly([(86, 100), (100, 88), (104, 106)], STONE)],
    'Terra_Catapulta': [('M14 104 C22 50 58 28 84 36', AMBER, 7), poly([(70, 34), (88, 14), (112, 26), (112, 52), (92, 64), (74, 54)], STONE),
                        poly([(74, 54), (88, 40), (112, 52), (92, 64)], SHADE), poly([(62, 110), (72, 92), (84, 102), (94, 82), (104, 100), (116, 94), (114, 112)], SHADE)],
    'Terra_Eruzione': [poly([(12, 108), (22, 52), (42, 92)], SHADE), poly([(116, 108), (106, 52), (86, 92)], SHADE), poly([(32, 108), (40, 28), (60, 88)], STONE),
                       poly([(96, 108), (90, 30), (68, 88)], STONE), poly([(46, 108), (64, 10), (82, 108)], STONE), line([(64, 40), (64, 96)], AMBER, 6), line([(14, 112), (114, 112)], AMBER, 7)],
    'Terra_BastioneMagnetico': [poly([(12, 30), (42, 22), (42, 106), (12, 98)], SHADE), poly([(86, 22), (116, 30), (116, 98), (86, 106)], SHADE), poly([(42, 18), (86, 18), (86, 110), (42, 110)], STONE),
                                line([(12, 64), (116, 64)], AMBER, 8), line([(64, 28), (64, 52)], INK, 4), line([(64, 76), (64, 100)], INK, 4)],
    'Terra_FagliaTettonica': [poly([(8, 100), (18, 46), (36, 88)], SHADE), poly([(30, 94), (44, 16), (62, 84)], STONE), poly([(92, 90), (104, 30), (120, 96)], SHADE), poly([(62, 86), (78, 8), (96, 90)], STONE),
                              line([(8, 106), (30, 96), (46, 112), (66, 94), (84, 112), (102, 96), (120, 108)], AMBER, 9)],
    'Terra_LancioStruttura': [line([(8, 44), (32, 44)], AMBER), line([(4, 64), (28, 64)], AMBER), line([(8, 84), (32, 84)], AMBER),
                              poly([(42, 24), (56, 12), (72, 22), (72, 108), (42, 108)], STONE), poly([(72, 22), (86, 34), (86, 98), (72, 108)], SHADE),
                              line([(57, 34), (57, 90)], AMBER, 6), poly([(94, 42), (120, 64), (94, 86)], AMBER)],
    'Fuoco_AttaccoBase': [('M12 98 C34 92 44 74 62 70 C50 84 60 96 74 92 C98 86 114 60 116 14 C82 18 46 36 40 62 C38 76 26 86 12 98 Z', FIRE), ('M58 76 C66 58 86 38 106 26 C100 56 84 78 66 82 Z', HOT)],
    'Fuoco_AttaccoPesante': [('M8 112 C30 100 26 84 36 68 C18 74 14 60 16 48 C28 56 38 54 44 42 C54 20 82 12 102 28 C122 46 118 78 98 90 C82 100 70 94 60 102 C46 112 26 106 8 112 Z', FIRE),
                             ('M56 72 C50 50 74 34 92 46 C106 58 96 82 78 82 C68 82 60 80 56 72 Z', HOT)],
    'Fuoco_Schivata': [poly([(52, 24), (78, 24), (114, 64), (78, 104), (52, 104), (86, 64)], FIRE), ('M8 40 C24 40 34 36 44 24 C44 44 56 52 66 64 C56 76 44 84 44 104 C34 92 24 88 8 88 C22 80 30 72 30 64 C30 56 22 48 8 40 Z', HOT)],
    'Fuoco_BraciereInstabile': [flame(64, 78, 62, 68, FIRE), flame(65, 78, 32, 40, HOT), poly([(16, 72), (112, 72), (96, 100), (32, 100)], DEEP), poly([(44, 100), (84, 100), (94, 116), (34, 116)], DEEP),
                                line([(28, 84), (100, 84)], HOT, 5)],
    'Fuoco_VampaDiRitorno': [('M30 12 C92 6 124 52 100 114 C96 84 74 54 30 12 Z', FIRE), ('M52 22 C86 26 106 56 100 92 C92 66 78 44 52 22 Z', HOT), ('M88 108 C54 112 26 92 20 62', FIRE, 7), poly([(8, 70), (18, 42), (38, 62)], FIRE)],
    'Fuoco_MuroDiFuoco': [flame(28, 104, 44, 66, DEEP), flame(100, 104, 44, 66, DEEP), flame(64, 104, 58, 92, FIRE), flame(65, 104, 30, 50, HOT), line([(10, 110), (118, 110)], HOT, 8)],
    'Fuoco_Combustione': [poly([(64, 6), (76, 38), (106, 18), (94, 50), (124, 60), (94, 76), (110, 108), (78, 94), (64, 124), (52, 94), (20, 110), (34, 76), (4, 62), (36, 50), (22, 18), (54, 38)], FIRE),
                          poly([(64, 36), (71, 55), (90, 62), (72, 72), (65, 92), (57, 72), (38, 63), (57, 55)], HOT)],
    'Fuoco_Detonazione': [ring(64, 64, 52, FIRE, 9), poly([(64, 24), (73, 48), (96, 34), (83, 58), (108, 66), (82, 74), (92, 98), (69, 84), (58, 106), (52, 81), (26, 90), (43, 68), (20, 54), (46, 52), (40, 28), (58, 45)], FIRE),
                          poly([(64, 44), (69, 58), (84, 65), (69, 71), (63, 86), (57, 71), (43, 64), (58, 58)], HOT)],
    'Fuoco_PioggiaSolare': [ring(64, 40, 25, FIRE, 9), ('M42 40 a22 22 0 1 0 44 0 a22 22 0 1 0 -44 0 Z', HOT), line([(64, 4), (64, 10)], FIRE, 6), line([(28, 14), (33, 19)], FIRE, 6), line([(100, 14), (95, 19)], FIRE, 6),
                            poly([(20, 68), (36, 66), (26, 100)], FIRE), poly([(46, 78), (60, 76), (50, 118)], FIRE), poly([(76, 76), (90, 78), (80, 112)], FIRE), poly([(98, 66), (112, 68), (102, 102)], FIRE)],
}


def svg(shapes):
    parts = []
    for path, color, *width in shapes:
        if width:
            join = 'fill="none" stroke-linecap="round" stroke-linejoin="round"'
            if color != INK:
                parts.append(f'<path d="{path}" {join} stroke="{INK}" stroke-width="{width[0] + 7}"/>')
            parts.append(f'<path d="{path}" {join} stroke="{color}" stroke-width="{width[0]}"/>')
        else:
            parts.append(f'<path d="{path}" fill="{color}" stroke="{INK}" stroke-width="5" stroke-linejoin="round"/>')
    return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="-2 -2 132 132">{"".join(parts)}</svg>'


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    for name, shapes in ICONS.items():
        cairosvg.svg2png(svg(shapes).encode(), write_to=str(OUT / f'ICN_{name}.png'), output_width=256, output_height=256)
