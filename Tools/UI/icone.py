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
    'Terra_Schivata': [line([(8, 92), (120, 92)], AMBER, 6), poly([(12, 92), (24, 74), (40, 82), (50, 92)], SHADE), poly([(78, 92), (90, 80), (106, 72), (118, 92)], SHADE),
                       ('M34 88 C30 34 78 16 96 60', STONE, 13), poly([(78, 56), (114, 54), (98, 88)], STONE), line([(40, 112), (56, 112)], AMBER, 6), line([(74, 112), (90, 112)], AMBER, 6)],
    'Terra_PilastroTettonico': [line([(14, 110), (114, 110)], AMBER, 7), poly([(22, 106), (22, 66), (34, 56), (46, 64), (46, 106)], SHADE),
                                poly([(82, 106), (82, 52), (94, 42), (106, 50), (106, 106)], SHADE), poly([(46, 106), (46, 26), (64, 12), (82, 24), (82, 106)], STONE),
                                line([(64, 34), (64, 92)], AMBER, 6)],
    'Terra_FrantumaRotta': [line([(6, 108), (22, 98)], AMBER), line([(6, 76), (22, 68)], AMBER), line([(44, 118), (58, 108)], AMBER),
                            poly([(28, 74), (42, 62), (58, 70), (58, 90), (42, 98), (28, 90)], SHADE), poly([(52, 48), (70, 34), (88, 42), (90, 64), (74, 76), (54, 68)], STONE),
                            poly([(82, 20), (100, 6), (120, 14), (122, 36), (106, 50), (86, 42)], STONE), poly([(86, 42), (98, 26), (122, 36), (106, 50)], SHADE)],
    'Terra_Catapulta': [('M14 104 C22 50 58 28 84 36', AMBER, 7), poly([(70, 34), (88, 14), (112, 26), (112, 52), (92, 64), (74, 54)], STONE),
                        poly([(74, 54), (88, 40), (112, 52), (92, 64)], SHADE), poly([(62, 110), (72, 92), (84, 102), (94, 82), (104, 100), (116, 94), (114, 112)], SHADE)],
    'Terra_Eruzione': [poly([(12, 108), (22, 52), (42, 92)], SHADE), poly([(116, 108), (106, 52), (86, 92)], SHADE), poly([(32, 108), (40, 28), (60, 88)], STONE),
                       poly([(96, 108), (90, 30), (68, 88)], STONE), poly([(46, 108), (64, 10), (82, 108)], STONE), line([(64, 40), (64, 96)], AMBER, 6), line([(14, 112), (114, 112)], AMBER, 7)],
    'Terra_BastioneMagnetico': [poly([(12, 30), (42, 22), (42, 106), (12, 98)], SHADE), poly([(86, 22), (116, 30), (116, 98), (86, 106)], SHADE), poly([(42, 18), (86, 18), (86, 110), (42, 110)], STONE),
                                line([(12, 64), (116, 64)], AMBER, 8), line([(64, 28), (64, 52)], INK, 4), line([(64, 76), (64, 100)], INK, 4)],
    'Terra_FagliaTettonica': [poly([(6, 112), (6, 18), (30, 10), (34, 34), (50, 44), (36, 60), (50, 76), (36, 92), (38, 112)], STONE), poly([(122, 112), (122, 18), (98, 10), (94, 34), (78, 44), (92, 60), (78, 76), (92, 92), (90, 112)], STONE),
                              poly([(6, 112), (6, 64), (36, 60), (50, 76), (36, 92), (38, 112)], SHADE), poly([(122, 112), (122, 64), (92, 60), (78, 76), (92, 92), (90, 112)], SHADE),
                              line([(64, 20), (64, 34)], AMBER), line([(64, 53), (64, 67)], AMBER), line([(64, 86), (64, 100)], AMBER)],
    'Terra_LancioStruttura': [line([(8, 44), (32, 44)], AMBER), line([(4, 64), (28, 64)], AMBER), line([(8, 84), (32, 84)], AMBER),
                              poly([(42, 24), (56, 12), (72, 22), (72, 108), (42, 108)], STONE), poly([(72, 22), (86, 34), (86, 98), (72, 108)], SHADE),
                              line([(57, 34), (57, 90)], AMBER, 6), poly([(94, 42), (120, 64), (94, 86)], AMBER)],
    'Fuoco_AttaccoBase': [('M12 98 C34 92 44 74 62 70 C50 84 60 96 74 92 C98 86 114 60 116 14 C82 18 46 36 40 62 C38 76 26 86 12 98 Z', FIRE), ('M58 76 C66 58 86 38 106 26 C100 56 84 78 66 82 Z', HOT)],
    'Fuoco_AttaccoPesante': [('M8 112 C30 100 26 84 36 68 C18 74 14 60 16 48 C28 56 38 54 44 42 C54 20 82 12 102 28 C122 46 118 78 98 90 C82 100 70 94 60 102 C46 112 26 106 8 112 Z', FIRE),
                             ('M56 72 C50 50 74 34 92 46 C106 58 96 82 78 82 C68 82 60 80 56 72 Z', HOT)],
    'Fuoco_Schivata': [flame(20, 112, 30, 40, DEEP), flame(46, 112, 34, 52, FIRE), flame(47, 112, 16, 26, HOT), poly([(48, 14), (74, 14), (112, 52), (74, 90), (48, 90), (84, 52)], FIRE), line([(10, 40), (40, 40)], HOT), line([(20, 60), (54, 60)], HOT)],
    'Fuoco_BraciereInstabile': [flame(64, 78, 62, 68, FIRE), flame(65, 78, 32, 40, HOT), poly([(16, 72), (112, 72), (96, 100), (32, 100)], DEEP), poly([(44, 100), (84, 100), (94, 116), (34, 116)], DEEP),
                                line([(28, 84), (100, 84)], HOT, 5)],
    'Fuoco_VampaDiRitorno': [('M30 12 C92 6 124 52 100 114 C96 84 74 54 30 12 Z', FIRE), ('M52 22 C86 26 106 56 100 92 C92 66 78 44 52 22 Z', HOT), ('M88 108 C54 112 26 92 20 62', FIRE, 7), poly([(8, 70), (18, 42), (38, 62)], FIRE)],
    'Fuoco_MuroDiFuoco': [line([(14, 114), (114, 50)], DEEP, 12), line([(14, 50), (114, 114)], DEEP, 12), flame(20, 56, 32, 48, DEEP), flame(108, 56, 32, 48, DEEP),
                          flame(64, 88, 50, 80, FIRE), flame(65, 88, 26, 44, HOT), flame(22, 116, 36, 52, FIRE), flame(106, 116, 36, 52, FIRE)],
    'Fuoco_Combustione': [('M10 116 C10 76 30 52 66 42', DEEP, 9), ('M22 120 C36 96 58 84 88 84', DEEP, 9), ('M8 92 C6 50 28 20 62 12', DEEP, 9),
                          poly([(56, 0), (92, 12), (62, 28)], FIRE), poly([(66, 28), (106, 42), (70, 58)], FIRE), poly([(84, 68), (122, 82), (88, 100)], FIRE),
                          poly([(62, 8), (78, 13), (65, 20)], HOT), poly([(73, 36), (90, 42), (75, 50)], HOT), poly([(91, 76), (108, 82), (93, 91)], HOT)],
    'Fuoco_Detonazione': [('M22 50 C-4 22 28 -4 48 26', FIRE, 8), ('M82 24 C104 -6 134 26 106 50', FIRE, 8), ('M106 80 C134 104 102 134 80 104', FIRE, 8), ('M46 104 C24 134 -6 104 22 78', FIRE, 8),
                          ring(64, 64, 42, FIRE, 9), ('M36 64 a28 28 0 1 0 56 0 a28 28 0 1 0 -56 0 Z', HOT), ('M50 70 C56 58 70 80 78 60', FIRE, 6)],
    'Fuoco_Meteora': [('M4 4 C44 10 72 26 92 62 L58 92 C34 66 14 42 4 4 Z', DEEP), ('M26 20 C58 26 78 44 92 66 L62 90 C44 70 32 50 26 20 Z', FIRE), ('M54 78 a24 24 0 1 0 48 0 a24 24 0 1 0 -48 0 Z', HOT),
                      line([(16, 116), (46, 116)], FIRE), line([(108, 116), (122, 116)], FIRE), line([(110, 84), (120, 72)], FIRE), line([(60, 118), (98, 118)], HOT, 8)],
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
