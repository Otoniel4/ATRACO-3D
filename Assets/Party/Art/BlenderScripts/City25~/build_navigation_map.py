"""Genera el plano sin rótulos y los símbolos de navegación de Villa Alarma."""
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

SOURCE = Path(__file__).resolve().parent / 'Compact10'
OUTPUT = SOURCE.parents[2] / 'UI' / 'Map' / 'Compact10' / 'Navigation'
SIZE = 2048
LOTS = {
    'afueras': '#25333A', 'residencial': '#283640', 'comercial': '#34434C',
    'financiero': '#30404E', 'industrial': '#383D46', 'parque': '#2D493F',
}
ROADS = {
    'street': ('#394954', '#8899A1', .49),
    'avenue': ('#435360', '#BCC8CB', .46),
    'roundabout': ('#435360', '#BCC8CB', .48),
    'boulevard': ('#57574F', '#DBC598', .48),
    'ring': ('#435360', '#A5B5BC', .46),
}
BUILDINGS = {'house': '#3B4A54', 'shop': '#4B5B63', 'apartment': '#435660',
             'tower': '#526671', 'warehouse': '#505761'}


def read(path):
    return json.loads(path.read_text(encoding='utf-8'))


def draw_plan(plan, objects):
    from city_plan import footprint

    side = plan['size_m']
    scale = SIZE / side

    def pixel(point):
        x, y = point
        return (x + side / 2) * scale, (side / 2 - y) * scale

    def line(points, color, width):
        draw.line([pixel(point) for point in points], fill=color,
                  width=max(1, round(width * scale)), joint='curve')

    colors = ['#202C35'] + [LOTS[block['zone']] for block in plan['blocks']]
    palette = np.array([tuple(bytes.fromhex(color[1:])) for color in colors], dtype=np.uint8)
    labels = np.asarray(Image.open(SOURCE / 'cuadras.png'))
    result = Image.fromarray(palette[labels]).resize((SIZE, SIZE), Image.Resampling.BILINEAR)
    draw = ImageDraw.Draw(result)

    river = plan['river']
    line(river['points'], '#33545E', river['width'] + river['bank'] * 2)
    line(river['points'], '#2B5769', river['width'])

    xmin, ymin, xmax, ymax = plan['park']
    park = [(xmin, ymin), (xmax, ymin), (xmax, ymax), (xmin, ymax)]
    draw.polygon([pixel(p) for p in park], fill='#2D493F', outline='#3E5B4C', width=3)
    center = ((xmin + xmax) / 2, (ymin + ymax) / 2)
    for x, y in park:
        line([(x * .76 + center[0] * .24, y * .76 + center[1] * .24), center], '#557062', 2.0)
    cx, cy = pixel(center)
    r = min(xmax - xmin, ymax - ymin) * .12 * scale
    draw.ellipse((cx-r, cy-r, cx+r, cy+r), fill='#2D5363', outline='#57747B', width=2)

    for item in objects:
        color = '#495661' if item['kit'] == 'Lot' else BUILDINGS.get(item.get('kind'))
        if color is not None:
            draw.polygon([pixel(p) for p in footprint(item)], fill=color)

    # El borde y la traza se pintan por separado para que los cruces queden abiertos.
    for rail in (True, False):
        for kind, (edge, paint, ratio) in ROADS.items():
            width = plan['kinds'][kind]['width'] * ratio
            for road in plan['roads']:
                if road['kind'] == kind:
                    line(road['points'], edge if rail else paint, width + (3.5 if rail else 0))
    return result


# Pictogramas originales. Cada trazo se describe en un lienzo de 64 unidades.
GLYPHS = {
    'banco': [[(20, 29), (32, 22), (44, 29), (20, 29)], [(21, 43), (43, 43)],
              [(25, 32), (25, 40)], [(32, 32), (32, 40)], [(39, 32), (39, 40)]],
    'joyeria': [[(19, 29), (25, 23), (39, 23), (45, 29), (32, 44), (19, 29), (45, 29)],
                [(27, 29), (32, 44), (37, 29)]],
    'supermercado': [[(19, 23), (24, 23), (28, 37), (41, 37), (45, 27), (25, 27)],
                      [(29, 43), (30, 43)], [(39, 43), (40, 43)]],
    'minimarket': [[(22, 29), (20, 26), (23, 22), (41, 22), (44, 26), (42, 29), (22, 29)],
                   [(22, 30), (22, 43), (42, 43), (42, 30)], [(31, 42), (31, 34), (37, 34), (37, 42)]],
    'comida': [[(22, 21), (22, 30), (26, 33), (30, 30), (30, 21)], [(26, 22), (26, 43)],
               [(41, 43), (41, 21), (36, 25), (36, 33), (41, 33)]],
    'ropa': [[(26, 23), (22, 24), (18, 28), (21, 34), (25, 32), (25, 42), (39, 42), (39, 32),
              (43, 34), (46, 28), (42, 24), (38, 23), (35, 27), (29, 27), (26, 23)]],
    'taller': [[(24, 22), (27, 26), (33, 25), (34, 20), (39, 24), (38, 30), (34, 34),
                (25, 43), (21, 39), (30, 30), (26, 29), (24, 22)]],
    'estacionamiento': [[(27, 43), (27, 22), (36, 22), (40, 25), (40, 31), (36, 34), (27, 34)]],
    'gasolinera': [[(21, 43), (21, 22), (35, 22), (35, 43), (19, 43), (37, 43)],
                    [(25, 26), (31, 26), (31, 31), (25, 31), (25, 26)],
                    [(35, 32), (38, 32), (40, 38), (44, 38), (44, 28), (40, 23)]],
    'reducidor': [[(21, 31), (31, 21), (42, 21), (42, 32), (33, 42), (21, 31)],
                  [(36, 26), (37, 26)]],
    'escondite': [[(20, 31), (32, 21), (44, 31)], [(24, 29), (24, 43), (40, 43), (40, 29)],
                  [(30, 43), (30, 35), (35, 35), (35, 43)]],
    'alcantarilla': [[(20, 28), (24, 24), (40, 24), (44, 28), (44, 37), (40, 41),
                      (24, 41), (20, 37), (20, 28)], [(24, 30), (40, 30)], [(24, 35), (40, 35)]],
    'comisaria': [[(32, 21), (43, 26), (41, 36), (32, 44), (23, 36), (21, 26), (32, 21)],
                  [(27, 32), (37, 32)], [(32, 27), (32, 37)]],
}


def icon(paths, color):
    scale = 4
    image = Image.new('RGBA', (64 * scale, 64 * scale))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((28, 38, 228, 238), radius=50, fill=(5, 11, 15, 120))
    draw.rounded_rectangle((28, 28, 228, 228), radius=48, fill='#14212A', outline=color, width=11)
    for vertices in paths:
        coords = [(x * scale, y * scale) for x, y in vertices]
        draw.line(coords, fill='#F2F4EF', width=11, joint='curve')
        for x, y in (coords[0], coords[-1]):
            draw.ellipse((x-5, y-5, x+5, y+5), fill='#F2F4EF')
    return image.resize((96, 96), Image.Resampling.LANCZOS)


def player_icon():
    image = Image.new('RGBA', (256, 256))
    draw = ImageDraw.Draw(image)
    shape = [(128, 28), (206, 208), (128, 174), (50, 208)]
    draw.polygon(shape, fill='#FFE1A4', outline='#141C23', width=19)
    return image.resize((96, 96), Image.Resampling.LANCZOS)


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    catalog = read(OUTPUT.parent / 'map_places.json')
    plan = read(SOURCE / 'city_plan.json')
    objects = read(SOURCE / 'city_objects.json')['objects']
    draw_plan(plan, objects).save(OUTPUT / 'plano.png', optimize=True)
    for category in catalog['categories']:
        key = category['id']
        icon(GLYPHS[key], category['color']).save(OUTPUT / (key + '.png'), optimize=True)
    player_icon().save(OUTPUT / 'jugador.png', optimize=True)


if __name__ == '__main__':
    main()
