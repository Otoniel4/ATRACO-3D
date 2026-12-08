"""Pinta la malla del civil en UV propias y empaqueta los mapas de URP."""
import json
import math

import bpy
import numpy as np

import build_surface_look as surface

ATLAS = 'CivilMeshy'
PALETTE = {
    'piel': ('C88C64', .77), 'pelo': ('2B211F', .74), 'gorra': ('19273E', .82),
    'nylon': ('1B2941', .76), 'ribete': ('131E31', .86), 'camiseta': ('D8CCB5', .87),
    'pantalon': ('3A414A', .82), 'suela': ('96938A', .87), 'zapatilla': ('282D33', .78),
    'metal': ('777369', .49), 'iris': ('54392B', .49), 'esclera': ('DCD3C1', .50),
    'pupila': ('201714', .47), 'parpado': ('68412D', .76), 'labio': ('955D47', .76),
}
REGIONS = {name: index for index, name in enumerate(
    ('piel', 'esclera', 'iris', 'pupila', 'pelo', 'parpado', 'labio'), start=2)}
FACE_SWATCHES = tuple(REGIONS.values())[1:]


def unwrap(obj, posed, regions):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(58), island_margin=.0045)
    bpy.ops.object.mode_set(mode='OBJECT')
    mesh = obj.data
    uv = mesh.uv_layers.active.data
    for polygon in mesh.polygons:
        region = regions[polygon.vertices[0]]
        a, b, c = (posed[i] for i in polygon.vertices[:3])
        front_normal = (b - a).cross(c - a).normalized().y
        face_front = region == 1 and front_normal < -.44 and all(
            1.55 <= posed[i].z <= 1.739 and posed[i].y <= -.051 and abs(posed[i].x) < .155
            for i in polygon.vertices)
        for loop in polygon.loop_indices:
            u, v = uv[loop].uv
            if region in FACE_SWATCHES:
                band = FACE_SWATCHES.index(region)
                uv[loop].uv = (.953 + .032 * u, (band + .12 + .76 * v) / len(FACE_SWATCHES))
            elif face_front:
                x, _, z = posed[mesh.loops[loop].vertex_index]
                uv[loop].uv = (.805 + .119 * x / .16, .045 + .905 * (z - 1.55) / .32)
            else:
                uv[loop].uv = (.012 + .641 * u, v)


def project_pixels(data, posed, regions, size, polygon_regions=None):
    data.calc_loop_triangles()
    uv = data.uv_layers.active.data
    pose = np.array(posed, dtype=np.float32)
    points = np.zeros((size, size, 3), dtype=np.float32)
    parts = np.zeros((size, size), dtype=np.uint8)
    for tri in data.loop_triangles:
        pixels = np.array([uv[i].uv for i in tri.loops], dtype=np.float32) * size - .5
        lo = np.maximum(0, np.floor(pixels.min(axis=0)).astype(int))
        hi = np.minimum(size - 1, np.ceil(pixels.max(axis=0)).astype(int))
        a, b, c = pixels
        ab, ac = b - a, c - a
        det = ab[0] * ac[1] - ab[1] * ac[0]
        if abs(det) < 1e-6:
            continue
        x, y = np.meshgrid(np.arange(lo[0], hi[0] + 1), np.arange(lo[1], hi[1] + 1))
        u = ((x - a[0]) * ac[1] - (y - a[1]) * ac[0]) / det
        v = (ab[0] * (y - a[1]) - ab[1] * (x - a[0])) / det
        inside = (u >= -.001) & (v >= -.001) & (u + v <= 1.001)
        ix, iy = x[inside], y[inside]
        pa, pb, pc = pose[list(tri.vertices)]
        kind = (regions[tri.vertices[0]] if polygon_regions is None else polygon_regions[tri.polygon_index])
        if not len(ix):
            cx, cy = np.clip(np.rint(pixels.mean(axis=0)).astype(int), 0, size - 1)
            if parts[cy, cx] == 0:
                points[cy, cx] = (pa + pb + pc) / 3
                parts[cy, cx] = kind
            continue
        points[iy, ix] = pa + u[inside][:, None] * (pb - pa) + v[inside][:, None] * (pc - pa)
        parts[iy, ix] = kind
    # Rellena el margen con el color de la isla vecina para conservar los bordes en mipmaps.
    for _ in range(8):
        for axis, direction in ((0, 1), (0, -1), (1, 1), (1, -1)):
            neighbors = np.roll(parts, direction, axis=axis)
            missing = (parts == 0) & (neighbors > 0)
            points[missing] = np.roll(points, direction, axis=axis)[missing]
            parts[missing] = neighbors[missing]
    return points, parts


def paint(out, data, posed, regions, material):
    size = 2048
    points, parts = project_pixels(data, posed, regions, size)
    for band, region in enumerate(FACE_SWATCHES):
        first = round(size * band / len(FACE_SWATCHES))
        last = round(size * (band + 1) / len(FACE_SWATCHES))
        parts[first:last, round(.946 * size):] = region
    x, y, z = points.transpose((2, 0, 1))
    ax = abs(x)
    label = np.full(parts.shape, 'nylon', dtype='<U10')
    label[z < 1.014] = 'pantalon'
    label[z < .138] = 'zapatilla'
    label[z < .044] = 'suela'
    label[(z >= 1.014) & (z < 1.061)] = 'ribete'
    collar = 1.542 + .047 * np.clip((ax - .041) / .063, 0, 1)
    collar_radius = (x / .091) ** 2 + ((y + .032) / .094) ** 2
    label[(z >= 1.513 + .013 * np.clip(collar_radius, 0, 2)) & (z < collar) &
          (collar_radius < 1.09)] = 'ribete'
    label[(z >= collar) & (z < 1.75)] = 'piel'
    opening = .044 - .008 * np.clip((z - 1.46) / .07, 0, 1)
    neckline = 1.539 + .009 * np.minimum(1, (ax / .045) ** 2)
    shirt_depth = -.083 + .026 * np.clip((z - 1.46) / .066, 0, 1)
    shirt_edge = np.minimum.reduce((z - 1.061, neckline - z, shirt_depth - y, opening - ax))
    t_shirt = shirt_edge > 0
    label[t_shirt] = 'camiseta'
    label[(z >= 1.064) & (z < 1.507) & (y < -.099) & (ax >= opening) & (ax < opening + .0022)] = 'metal'
    hairline = -.047 - .021 * np.clip((z - 1.652) / .093, 0, 1)
    label[(z > 1.625) & ((y > .019) | ((ax > .060) & (y > hairline)) |
                         ((z > 1.753) & (y < -.063)))] = 'pelo'
    cap_line = 1.760 - .040 * np.clip((y + .108) / .147, 0, 1)
    label[(z >= cap_line) | ((y < -.141) & (z > 1.741))] = 'gorra'
    for name, index in REGIONS.items():
        label[parts == index] = name

    useful = parts != 0
    base, normal, mask = [np.ones((size, size, 4), dtype=np.float32) for _ in range(3)]
    rng = np.random.default_rng(8271)
    tiny = rng.random(parts.shape, dtype=np.float32)
    broad = .5 + .5 * np.sin(62 * (x + .37 * y - .33 * z)) * np.cos(36 * (z + y))
    woven = np.sin(1690 * (z + .61 * x)) * np.sin(1605 * (y - .82 * x))
    height = .55 * tiny
    for swatch, (hex_color, roughness) in PALETTE.items():
        chosen = useful & (label == swatch)
        shade = .93 + .045 * broad[chosen] + .032 * tiny[chosen]
        if swatch in {'nylon', 'camiseta', 'pantalon', 'gorra'}:
            shade += .021 * woven[chosen]
            height[chosen] += .20 * woven[chosen]
        rgb = np.array([int(hex_color[i:i + 2], 16) / 255 for i in (0, 2, 4)])
        base[chosen, :3] = np.clip(shade[:, None] * rgb, 0, 1)
        if swatch == 'piel':
            # Rubor y sombras suaves en mejillas, orejas y línea mandibular.
            cheeks = np.exp(-((ax[chosen] - .053) / .024) ** 2 - ((z[chosen] - 1.679) / .036) ** 2)
            jaw = np.exp(-((z[chosen] - 1.624) / .011) ** 2) * (parts[chosen] == 1)
            base[chosen, 0] += .020 * cheeks
            base[chosen, 1] -= .017 * cheeks + .018 * jaw
            base[chosen, 2] -= .013 * cheeks + .014 * jaw
        mask[chosen] = np.stack((np.full_like(shade, .65 if swatch == 'metal' else 0),
                                 .95 + .04 * broad[chosen], np.zeros_like(shade),
                                 np.full_like(shade, 1 - roughness)), axis=-1)
    # Suaviza la transición de color del borde de la camiseta.
    border = (parts == 1) & (abs(shirt_edge) < .0018) & (label != 'piel') & (label != 'metal')
    boundary = np.clip(.5 + shirt_edge[border] / .0036, 0, 1)[:, None]
    ink = np.array([27, 41, 65], dtype=np.float32) / 255
    fabric = np.array([216, 204, 181], dtype=np.float32) / 255
    base[border, :3] = (.95 + .045 * broad[border, None]) * (ink + (fabric - ink) * boundary)
    normal[..., :3] = (.5, .5, 1)
    base[~useful, :3] = (.105, .135, .192)
    mask[~useful] = (0, 1, 0, .12)
    dx = .16 * (np.roll(height, -1, 1) - np.roll(height, 1, 1))
    dy = .16 * (np.roll(height, -1, 0) - np.roll(height, 1, 0))
    rays = np.stack((-dx, -dy, np.ones_like(height)), axis=-1)
    normal[useful, :3] = .5 + .5 * rays[useful] / np.linalg.norm(rays[useful], axis=1, keepdims=True)
    for suffix, pixels in (('Base', base), ('Normal', normal), ('Mascara', mask)):
        surface.png(out / f'{ATLAS}_{suffix}.png', pixels)
    entry = surface.finish(material, ATLAS, 'FFFFFF', 1, .65)
    (out / 'civil.json').write_text(json.dumps({'materials': [entry]}, indent=2) + '\n', encoding='utf8')
