"""Acabado de revisión sobre el elenco propio de Alarma. Conserva rig y proporciones."""
from pathlib import Path
from collections import defaultdict
import json
import math
import sys

import bpy
import numpy as np

import build_surface_look as surface
from texture_meshy_civil import project_pixels

CAST = surface.ART / 'Characters/Cast'
CORRECTED = {'Player01_Thief', 'NPC08_Sport', 'Security_Male'}
FAMILIES = {
    'Thief': 'lona', 'Hacker': 'nylon', 'Distractor': 'sarga', 'Muscle': 'punto',
    'Denim': 'mezclilla', 'Tourist': 'lona', 'Lavender': 'punto', 'Burgundy': 'sarga',
    'Mechanic': 'lona', 'PaddedVest': 'nylon', 'Sport': 'nylon', 'Flannel': 'franela',
    'Cardigan': 'punto', 'Security': 'lona', 'Police': 'sarga',
}


def color_srgb(color):
    rgb = np.array(color[:3], dtype=np.float32)
    return np.where(rgb < .0031308, rgb * 12.92, 1.055 * rgb ** (1 / 2.4) - .055)


def finish_mesh(path, output):
    name = path.stem
    corrected = surface.ART / 'City/CompactDetails' / f'{name}_Skin.fbx'
    objects = surface.import_model(corrected if name in CORRECTED else path)
    rig = next(obj for obj in objects if obj.type == 'ARMATURE')
    body = next(obj for obj in objects if obj.type == 'MESH' and obj.find_armature() == rig)
    rig.animation_data_clear()
    rig.data.pose_position = 'REST'
    data = body.data
    positions = [body.matrix_world @ vertex.co for vertex in data.vertices]
    bpy.ops.object.select_all(action='DESELECT')
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=.010)
    bpy.ops.object.mode_set(mode='OBJECT')

    materials = list(data.materials)
    labels = np.array([poly.material_index + 1 for poly in data.polygons])
    size = 1024
    points, regions = project_pixels(data, positions, None, size, labels)
    x, y, z = points.transpose(2, 0, 1)
    base, normal, mask = [np.ones((size, size, 4), dtype=np.float32) for _ in range(3)]
    depth = np.zeros((size, size), dtype=np.float32)
    role, garment = name.split('_', 1)
    kind = FAMILIES[role if role in ('Police', 'Security') else garment]
    fine = .5 * np.sin(985 * (y + .31 * z)) * np.sin(1130 * (x - .72 * z))
    twill = np.sin(1030 * (z - .60 * x + .12 * y))
    grain = .5 * np.sin(76 * (x + 2 * y)) * np.cos(102 * z)
    rib = np.cos(1390 * (x + .40 * y))
    fabric = {'lona': fine, 'nylon': .63 * fine, 'sarga': .5 * twill + .5 * fine,
              'punto': .55 * rib + .35 * fine, 'mezclilla': .6 * twill + .6 * fine,
              'franela': .85 * fine + .35 * grain}[kind]
    floor = min(v.z for v in positions)
    crown = max(v.z for v in positions)
    height = crown - floor
    tint = np.ones(regions.shape, dtype=np.float32)
    fabrics = set()
    for i, material in enumerate(materials, 1):
        chosen = regions == i
        name = material.name
        skin = 'Skin' in name
        face = skin or any(term in name for term in ('Eye', 'Brown', 'White', 'Mouth'))
        hair = 'Hair' in name
        hardware = any(term in name for term in ('Lens', 'Antenna', 'Frame', 'Metal', 'Gold'))
        rgb = color_srgb(material.diffuse_color)
        roughness = .56 if skin else .65 if hair else .43 if hardware else .75
        if not face and not hair and not hardware:
            fabrics.add(i - 1)
            # Los relieves finos y las puntadas siguen el paño del original.
            seam = np.exp(-((z - floor - .55 * height) / .0038) ** 2)
            front = np.clip((-y - .005) / .085, 0, 1)
            stitches = seam * front * (.45 + .55 * (np.cos(x * 650) > .15))
            depth[chosen] = (.24 * fabric + .22 * stitches)[chosen]
            tint[chosen] = (1 + .055 * fabric + .023 * grain + .09 * stitches)[chosen]
        elif skin:
            face_height = (z - floor) / height
            warm = np.exp(-((face_height - .91) / .036) ** 2) * np.clip(abs(x) / .060, 0, 1)
            depth[chosen] = (.055 * fine)[chosen]
            tint[chosen] = (1 - .025 * warm + .018 * grain)[chosen]
            base[chosen, 0] = np.minimum(1, rgb[0] * tint[chosen] + .034 * warm[chosen])
        else:
            tint[chosen] = (1 + (.03 if hair else .007) * grain)[chosen]
        if skin:
            base[chosen, 1:3] = np.clip(rgb[1:3] * tint[chosen, None], 0, 1)
        else:
            base[chosen, :3] = np.clip(rgb * tint[chosen, None], 0, 1)
        mask[chosen] = (.20 if hardware else 0, 1, 0, 1 - roughness)
    absent = regions == 0
    base[absent] = (.18, .18, .20, 1)
    mask[absent] = (0, 1, 0, .20)
    dx = .19 * (np.roll(depth, -1, axis=1) - np.roll(depth, 1, axis=1))
    dy = .19 * (np.roll(depth, -1, axis=0) - np.roll(depth, 1, axis=0))
    vectors = np.stack((-dx, -dy, np.ones_like(dx)), axis=2)
    normal[..., :3] = .5 + .5 * vectors / np.linalg.norm(vectors, axis=2, keepdims=True)
    stamp = 'PBR_' + path.stem
    for channel, pixels in (('Base', base), ('Normal', normal), ('Mascara', mask)):
        surface.png(output / f'{stamp}_{channel}.png', pixels)
    for polygon in data.polygons:
        if polygon.material_index in fabrics:
            polygon.use_smooth = True
    # Mantiene nítidos los cambios fuertes de plano y las uniones de la ropa.
    adjacent = defaultdict(list)
    for polygon in data.polygons:
        for key in polygon.edge_keys:
            adjacent[key].append(polygon.normal.copy())
    sharp = data.attributes.get('sharp_edge') or data.attributes.new('sharp_edge', 'BOOLEAN', 'EDGE')
    threshold = math.cos(math.radians(46))
    for edge in data.edges:
        normals = adjacent[tuple(sorted(edge.vertices))]
        sharp.data[edge.index].value = len(normals) != 2 or normals[0].dot(normals[1]) < threshold
    material = bpy.data.materials.new('Alarma_' + stamp)
    data.materials.clear()
    data.materials.append(material)
    for polygon in data.polygons:
        polygon.material_index = 0
    surface.export_meshes([rig, body], output / f'{path.stem}_Skin.fbx', skin=True)
    return objects, rig, body, surface.finish(material.name, stamp, 'FFFFFF', 1, .62)
