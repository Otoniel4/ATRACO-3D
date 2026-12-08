"""Remodela el contorno de los ojos sobre el cráneo generado por Meshy."""
import math

from mathutils import Vector
from mathutils.bvhtree import BVHTree


LEVEL = 1.710
SIDE = .0405
WIDTH = .0168
CURVE = .0028
HEAD = {'Head': 1}


def center_z(x):
    return LEVEL + .035 * (abs(x) - SIDE)


def height_for(v):
    return .0061 if v >= 0 else .0048


def radius(x, z):
    u = (abs(x) - SIDE) / WIDTH
    v = z - center_z(x)
    return math.hypot(u, v / height_for(v))


def sclera_y(x, z):
    bulge = math.sqrt(max(0, 1 - radius(x, z) ** 2))
    return -.1068 + .61 * (abs(x) - SIDE) - CURVE * bulge


def recess(source, fitted):
    if source.y < -.085 and 1.695 < source.z < 1.726 and .017 < abs(source.x) < .065:
        t = min(1, max(0, (1.24 - radius(source.x, source.z)) / .30))
        required = sclera_y(source.x, source.z) + .006
        fitted.y += max(0, required - fitted.y) * t * t * (3 - 2 * t)
    return fitted


def append(visual, fitted_point, points, polygons, swatch):
    visual.add(points, [fitted_point(p) for p in points], polygons,
               [HEAD] * len(points), region=swatch, front=True)


def build(visual, surface, faces, fitted_point):
    skin = BVHTree.FromPolygons(surface, faces)

    def depth(x, z):
        hit, _, _, _ = skin.ray_cast(Vector((x, -.24, z)), Vector((0, 1, 0)), .18)
        return hit.y if hit is not None else sclera_y(x, z)

    channels = 20
    steps = [i * math.tau / channels for i in range(channels)]

    def outline(side, factor, depth_fn):
        row = []
        for angle in steps:
            u, v = math.cos(angle), math.sin(angle)
            x = side * (SIDE + WIDTH * u * factor)
            z = center_z(x) + height_for(v) * v * factor * (.65 + .35 * (1 - abs(u)))
            row.append(Vector((x, depth_fn(x, z), z)))
        return row

    def bands(rows):
        return [(i * channels + j, i * channels + (j + 1) % channels,
                 (i + 1) * channels + (j + 1) % channels, (i + 1) * channels + j)
                for i in range(len(rows) - 1) for j in range(channels)]

    def disk(cx, cz, size, offset, swatch):
        rim = []
        for angle in steps:
            x, z = cx + size * math.cos(angle), cz + size * math.sin(angle)
            rim.append(Vector((x, sclera_y(x, z) - offset, z)))
        center = Vector((cx, sclera_y(cx, cz) - offset, cz))
        faces = [(channels, i, (i + 1) % channels) for i in range(channels)]
        append(visual, fitted_point, rim + [center], faces, swatch)

    def ribbon(values, swatch, offset):
        points = []
        samples = [tuple(a + (b - a) * step / 5 for a, b in zip(start, end))
                   for start, end in zip(values, values[1:]) for step in range(5)]
        for x, z, width in [*samples, values[-1]]:
            for height in (z - width, z, z + width):
                points.append(Vector((x, depth(x, height) - offset, height)))
        faces = [(i + j, i + j + 3, i + j + 4, i + j + 1)
                 for i in range(0, len(points) - 3, 3) for j in (0, 1)]
        append(visual, fitted_point, points, faces, swatch)

    for side in (-1, 1):
        rows = [outline(side, r, sclera_y) for r in (.30, .66, .99)]
        globe = [p for row in rows for p in row] + [Vector((side * SIDE, sclera_y(side * SIDE, LEVEL), LEVEL))]
        faces = bands(rows) + [(len(globe) - 1, i, (i + 1) % channels) for i in range(channels)]
        append(visual, fitted_point, globe, faces, 'esclera')

        lids = [
            outline(side, .984, lambda x, z: sclera_y(x, z) - .00065),
            outline(side, 1.090, lambda x, z: .47 * depth(x, z) + .53 * sclera_y(x, z) - .0011),
            outline(side, 1.255, lambda x, z: depth(x, z) - .00065),
        ]
        append(visual, fitted_point, [p for row in lids for p in row], bands(lids), 'piel')
        line = outline(side, 1.014, lambda x, z: sclera_y(x, z) - .00155)
        edge = [p for p in line[:channels // 2 + 1]]
        strip = [p + Vector((0, 0, h)) for i, p in enumerate(edge)
                 for h in (0, .0016 * math.sin(math.pi * i / (len(edge) - 1)) + .00022)]
        append(visual, fitted_point, strip,
               [(i, i + 2, i + 3, i + 1) for i in range(0, len(strip) - 2, 2)], 'parpado')

        iris_x = side * SIDE - .001
        disk(iris_x, LEVEL + .00035, .00475, .00074, 'iris')
        disk(iris_x, LEVEL + .00055, .00240, .00116, 'pupila')
        # Cejas independientes con extremos más finos y silueta estable al girar la cabeza.
        brow = [(.0192, 1.7285, .0008), (.027, 1.7338, .0026), (.041, 1.7342, .0027),
                (.052, 1.7319, .0018), (.060, 1.7270, .00065)]
        ribbon([(side * x, z, w) for x, z, w in brow], 'pelo', .002)
    mouth = [(-.015, 1.6472, .00045), (-.008, 1.6480, .00069), (0, 1.6475, .00077),
             (.008, 1.6478, .00069), (.015, 1.6465, .00043)]
    ribbon(mouth, 'labio', .00082)
