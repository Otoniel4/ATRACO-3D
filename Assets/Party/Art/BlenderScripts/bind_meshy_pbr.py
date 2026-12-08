"""Vincula el civil PBR al rig de Alarma conservando la malla y las UV aprobadas."""
from pathlib import Path
from collections import defaultdict
import json
import math
import struct
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fit_meshy_civil import (
    MATERIAL, RIG_SOURCE, aim, blend, chain, invert_skin, smooth, surface,
)

DIGITS = ('Index', 'Middle', 'Ring', 'Pinky')
CONTACT_LIMIT = 1.42
WRIST_CUT = .993


def vertices_for_rig(body):
    vertices = [body.matrix_world @ vertex.co for vertex in body.data.vertices]
    low = Vector(tuple(min(vertex[i] for vertex in vertices) for i in range(3)))
    high = Vector(tuple(max(vertex[i] for vertex in vertices) for i in range(3)))
    scale = 1.86 / (high.z - low.z)
    offset = Vector(((low.x + high.x) / 2, .041 / scale, low.z - .003 / scale))
    return [(vertex - offset) * scale for vertex in vertices]


def calibration(rig):
    rig.animation_data_clear()
    bpy.context.view_layer.update()
    # La calibración es una pose de trabajo. El FBX conserva los huesos en reposo.
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    bpy.context.view_layer.update()
    return rig


def bone_weights(point, arm_region):
    side = 'L' if point.x >= 0 else 'R'
    spine = chain(point.z, [(.92, 'Hips'), (1.075, 'Abdomen'), (1.275, 'Torso'),
                            (1.410, 'Chest'), (1.523, 'Neck'), (1.605, 'Head')])
    outer = abs(point.x)
    separation = .196 - .014 * smooth(1.03, 1.21, point.z) - .034 * smooth(1.28, 1.47, point.z)
    separation += .025 * smooth(.017, .10, point.y)
    back = smooth(.025, .07, point.y) * smooth(1.19, 1.31, point.z)
    arm = smooth(separation - .013 - .024 * back, separation + .034 + .075 * back, outer)
    arm *= 1 - smooth(1.427, 1.523, point.z)
    independent = 1 - smooth(1.270, CONTACT_LIMIT, point.z)
    arm = arm * (1 - independent) + independent * arm_region
    if arm > .001:
        limb = chain(point.z, [(1.013, 'Wrist.' + side), (1.11, 'LowerArm.' + side),
                               (1.175, 'LowerArm.' + side), (1.295, 'UpperArm.' + side),
                               (1.426, 'UpperArm.' + side), (1.494, 'Chest')])
        if arm >= .999:
            return limb
    if point.z < 1.04:
        leg = chain(point.z, [(.09, 'Foot'), (.175, 'LowerLeg'), (.440, 'LowerLeg'),
                              (.645, 'UpperLeg'), (.830, 'UpperLeg'), (1.035, 'Hips')])
        right, left = [{name if name == 'Hips' else name + '.' + leg_side: value
                        for name, value in leg.items()} for leg_side in ('R', 'L')]
        hips = (1 - smooth(.019, .103, outer)) * smooth(.70, .847, point.z)
        spine = blend(blend(right, left, smooth(-.046, .046, point.x)), {'Hips': 1}, hips)
    return blend(spine, limb, arm) if arm > .001 else spine


def reference_pose(rig):
    # Alinea brazos con las mangas en la pose de la imagen, sin alterar matrices de reposo.
    for side, sign in (('L', 1), ('R', -1)):
        aim(rig, 'UpperArm.' + side, 'LowerArm.' + side, (sign * .38, .15, -1))
        aim(rig, 'LowerArm.' + side, 'Wrist.' + side, (sign * .30, -.08, -1))
        aim(rig, 'Wrist.' + side, 'Middle2.' + side, (-sign * .18, .085, -1))
        # La mano aprobada ya tiene los dedos curvados. Ajusta la pose de referencia
        # al contorno de la mano que viene de Meshy.
        inward = Vector((-sign, 0, 0))
        for name in DIGITS:
            for joint, degrees in ((2, 18), (3, 31)):
                a = rig.pose.bones[f'{name}{joint}.{side}']
                child = rig.pose.bones[f'{name}{joint + 1}.{side}']
                direction = rig.matrix_world.to_3x3() @ (child.head - a.head)
                flex_joint(rig, a, direction, inward, degrees)


def flex_joint(rig, bone, direction, inward, degrees):
    axis = direction.cross(inward)
    if axis.length_squared < 1e-8:
        return
    world = rig.matrix_world @ bone.matrix
    turn = Quaternion(axis.normalized(), np.deg2rad(degrees)).to_matrix().to_4x4()
    bent = turn @ world
    bent.translation = world.translation
    bone.matrix = rig.matrix_world.inverted() @ bent
    bpy.context.view_layer.update()


def lining_rings(seams):
    border = defaultdict(dict)
    for cuts in seams.values():
        if len(cuts) != 2 or cuts[0][0] == cuts[1][0]:
            continue
        for region, start, end, start_index, end_index in cuts:
            border[region][(start, end)] = (start_index, end_index)

    for region, edges in border.items():
        following = defaultdict(list)
        for start, end in edges:
            following[start].append(end)
        while edges:
            start, end = next(iter(edges))
            ring = [edges.pop((start, end))[0]]
            while end != start:
                candidate = next((key for key in following[end] if (end, key) in edges), None)
                if candidate is None:
                    break
                ring.append(edges.pop((end, candidate))[0])
                end = candidate
            if end == start and len(ring) > 2:
                yield region, ring


def sleeve_faces(records, source, location_keys):
    # Mantiene con cada manga solo la superficie continua que llega a su puño.
    owners = defaultdict(list)
    candidates = {i for i, (arm, center, _, _, _) in enumerate(records)
                  if arm and center.z < CONTACT_LIMIT}
    for i in candidates:
        corners = [location_keys[vertex] for vertex in source.polygons[i].vertices]
        for a, b in zip(corners, corners[1:] + corners[:1]):
            owners[tuple(sorted((a, b)))].append(i)
    neighbors = defaultdict(list)
    for adjacent in owners.values():
        if len(adjacent) == 2:
            a, b = adjacent
            neighbors[a].append(b)
            neighbors[b].append(a)
    pending = [i for i in candidates if records[i][2] or (
        .983 < records[i][1].z < 1.06 and abs(records[i][1].x) > .241)]
    sleeves = set(pending)
    for face in pending:
        for neighbor in neighbors[face]:
            if neighbor not in sleeves:
                pending.append(neighbor)
                sleeves.add(neighbor)
    return sleeves


def separate_contacts(body, approved, prototype, transforms):
    # Separa los contactos de las mangas y manos con el cuerpo, manteniendo los triángulos,
    # las UV y la posición de cada esquina en la pose aprobada.
    source = body.data
    uv = source.uv_layers.active.data
    material = source.materials[0]
    shader = next(node for node in material.node_tree.nodes if node.type == 'BSDF_PRINCIPLED')
    color = image_pixels(shader.inputs['Base Color'].links[0].from_node.image)
    height, width, _ = color.shape
    point_ids, positions, source_vertices, faces, uvs, smooth_faces, regions = {}, [], [], [], [], [], []
    saved_weights, hand_surfaces = {}, []
    seams = defaultdict(list)
    location_keys = [tuple(round(component, 5) for component in point) for point in approved]
    swatches = {}
    records = []
    for polygon in source.polygons:
        points = [approved[i] for i in polygon.vertices]
        center = sum(points, Vector()) / len(points)
        coords = [uv[index].uv.copy() for index in polygon.loop_indices]
        texel = sum(coords, Vector((0, 0))) / len(coords)
        red, _, blue, _ = color[min(height - 1, int(texel.y % 1 * height)),
                                min(width - 1, int(texel.x % 1 * width))]
        bare_hand = .72 < center.z < 1.018 and abs(center.x) > .163 and red - blue > .13 and red > .42
        edge = .190 + .008 * (1 - smooth(.865, .961, center.z)) - .019 * smooth(1.12, 1.30, center.z)
        edge += .027 * smooth(.017, .10, center.y) * smooth(1.0, 1.07, center.z)
        arm = bare_hand or center.z > .73 and abs(center.x) > edge
        if bare_hand and 'skin' not in swatches:
            swatches['skin'] = texel.copy()
        if .76 < center.z < .90 and .078 < abs(center.x) < .122 and center.y > -.033 and blue > red:
            swatches.setdefault('pants', texel.copy())
        if 1.15 < center.z < 1.37 and abs(center.x) < .08 and center.y > .036 and blue > red:
            swatches.setdefault('jacket', texel.copy())
        if 1.004 < center.z < 1.04 and abs(center.x) > .23 and max(red, blue) < .35:
            swatches.setdefault('cuff', texel.copy())
        records.append((arm, center, bare_hand, coords, polygon.use_smooth))
    sleeves = sleeve_faces(records, source, location_keys)
    for polygon, (_, center, bare_hand, coords, shaded) in zip(source.polygons, records):
        arm = polygon.index in sleeves
        if arm and center.z < WRIST_CUT:
            if bare_hand:
                hand_surfaces.append(([approved[i] for i in polygon.vertices], coords))
            continue
        part = []
        for index in polygon.vertices:
            region = int(arm) if .715 < approved[index].z < CONTACT_LIMIT else 0
            key = index, region
            if key not in point_ids:
                point_ids[key] = len(positions)
                positions.append(approved[index])
                source_vertices.append(source.vertices[index].co.copy())
                regions.append(region)
            part.append(point_ids[key])
        faces.append(part)
        uvs.extend(coords)
        smooth_faces.append(shaded)
        for i, original in enumerate(polygon.vertices):
            following = (i + 1) % len(part)
            neighbor = polygon.vertices[following]
            if not any(.715 < approved[index].z < CONTACT_LIMIT for index in (original, neighbor)):
                continue
            start, end = location_keys[original], location_keys[neighbor]
            if start != end:
                seams[tuple(sorted((start, end)))].append((arm, start, end, part[i], part[following]))
    for arm, ring in lining_rings(seams):
        center = sum((positions[i] for i in ring), Vector()) / len(ring)
        local_center = sum((source_vertices[i] for i in ring), Vector()) / len(ring)
        material_key = ('skin' if arm else 'pants') if center.z < 1.0 else 'jacket'
        swatch = swatches[material_key]
        if material_key == 'jacket':
            # El centro del forro queda detrás del paño visible al levantar el brazo.
            sign = 1 if center.x > 0 else -1
            center.x += sign * (.028 if arm else -.062)
            center.y -= .014
        anchor = len(positions)
        positions.append(center)
        source_vertices.append(local_center)
        regions.append(int(arm))
        for start, end in zip(ring, ring[1:] + ring[:1]):
            faces.append((end, start, anchor))
            uvs.extend((swatch, swatch + Vector((.0001, 0)), swatch + Vector((0, .0001))))
            smooth_faces.append(False)
    append_hands(prototype, transforms, hand_surfaces, color, positions, source_vertices, faces, uvs,
                 smooth_faces, regions, saved_weights)
    for side, sign in (('L', 1), ('R', -1)):
        append_cuff(sign, swatches.get('cuff', swatches['jacket']), positions, source_vertices,
                    faces, uvs, smooth_faces, regions, saved_weights, 'Wrist.' + side)
    mesh = bpy.data.meshes.new('NPC01_Bomber_PBR')
    mesh.from_pydata(source_vertices, [], faces)
    mesh.materials.append(material)
    mesh.update()
    destination_uv = mesh.uv_layers.new(name=source.uv_layers.active.name)
    for item, coord in zip(destination_uv.data, uvs):
        item.uv = coord
    for polygon, smooth_face in zip(mesh.polygons, smooth_faces):
        polygon.use_smooth = smooth_face
    print('Cambio de caras al separar manos y mangas:', len(mesh.polygons) - len(source.polygons))
    body.data = mesh
    print('Cambio de vértices:', len(mesh.vertices) - len(source.vertices))
    return positions, regions, saved_weights


def skin_patch(skin, pixels):
    height, width, _ = pixels.shape
    radius = 18
    sample = []
    for positions, coords in skin[::3]:
        uv = sum(coords, Vector((0, 0))) / 3
        x, y = int(uv.x * width), int(uv.y * height)
        if not (radius <= x < width - radius and radius <= y < height - radius):
            continue
        window = pixels[y - radius:y + radius + 1, x - radius:x + radius + 1, :3]
        center = pixels[y, x, :3]
        if center[0] - center[2] > .13 and center[0] > .48:
            contrast = abs(window - center).max()
            sample.append((contrast, uv))
    assert sample
    return min(sample, key=lambda entry: entry[0])[1]


def append_hands(prototype, transforms, skin, color, positions, base, faces, uvs, shades, regions, weights):
    # Las manos de Alarma ya tienen dedos separados y el mismo esqueleto. Reutiliza su
    # topología y toma las UV de la superficie PBR que se conserva en la pose aprobada.
    skin_uv = {side: skin_patch([face for face in skin if side * face[0][0].x > 0], color)
               for side in (-1, 1)}
    names = {group.index: group.name for group in prototype.vertex_groups}
    prefixes = ('Wrist', 'Thumb', *DIGITS)
    vertices = {}
    for polygon in prototype.data.polygons:
        if 'Skin' not in prototype.data.materials[polygon.material_index].name:
            continue
        part = []
        for i in polygon.vertices:
            vertex = prototype.data.vertices[i]
            original = prototype.matrix_world @ vertex.co
            if abs(original.x) < .573:
                break
            influences = {names[g.group]: g.weight for g in vertex.groups if g.weight > .0001}
            if not influences or not any(name.startswith(prefixes) for name in influences):
                break
            part.append((i, original, influences))
        if len(part) != len(polygon.vertices):
            continue
        face = []
        for key, original, influences in part:
            if key not in vertices:
                total = sum(influences.values())
                fitted = sum((weight / total * (transforms[name] @ original)
                              for name, weight in influences.items()), Vector())
                sign = 1 if original.x > 0 else -1
                wrist = Vector((sign * .284, -.053, 1.039))
                # Ajuste progresivo al ancho de la palma y al largo del modelo de Meshy.
                progress = smooth(.590, .755, abs(original.x))
                fitted.x += (wrist.x - fitted.x) * .14 * progress
                fitted.y += (wrist.y - fitted.y) * .14 * progress
                fitted.z += (wrist.z - fitted.z) * .16 * progress
                uv = skin_uv[sign] + Vector(((abs(original.x) - .70) * .042, (original.y + .10) * .058))
                index = len(positions)
                vertices[key] = index, uv
                positions.append(fitted)
                base.append(Vector())
                regions.append(1)
                weights[index] = influences
            index, mapped = vertices[key]
            face.append(index)
            uvs.append(mapped)
        faces.append(face)
        shades.append(polygon.use_smooth)
    assert len(vertices) >= 300, len(vertices)


def append_cuff(sign, swatch, positions, base, faces, uvs, shades, regions, weights, wrist):
    # Banda interior que acompaña a la muñeca y queda bajo el puño original.
    sides = 12
    first = len(positions)
    for z, rx, ry in ((.985, .030, .033), (1.024, .037, .038)):
        for i in range(sides):
            angle = i * math.tau / sides
            weights[len(positions)] = {wrist: 1}
            positions.append(Vector((sign * .262 + rx * math.cos(angle), -.039 + ry * math.sin(angle), z)))
            base.append(Vector())
            regions.append(1)
    for row, reverse in ((list(range(sides)), True), (list(range(sides, 2 * sides)), False)):
        face = tuple(first + i for i in (row[::-1] if reverse else row))
        faces.append(face)
        uvs.extend(swatch + .001 * Vector((math.cos(i * math.tau / sides), math.sin(i * math.tau / sides))) for i in row)
        shades.append(False)
    for i in range(sides):
        j = (i + 1) % sides
        faces.extend(((first + i, first + j, first + sides + j),
                      (first + i, first + sides + j, first + sides + i)))
        uvs.extend(swatch + .002 * Vector(uv) for uv in ((0, 0), (1, 0), (1, 1), (0, 0), (1, 1), (0, 1)))
        shades.extend((True, True))


def bind(body, rig, prototype):
    reference_pose(rig)
    frame = rig.matrix_world
    in_frame = frame.inverted()
    transforms = {bone.name: frame @ bone.matrix @ bone.bone.matrix_local.inverted() @ in_frame
                  for bone in rig.pose.bones}
    approved, regions, saved_weights = separate_contacts(body, vertices_for_rig(body), prototype, transforms)
    bind_world = prototype.matrix_world.copy()
    bind_inverse = bind_world.inverted()
    body.name = 'NPC01_Bomber'
    body.data.name = 'NPC01_Bomber_PBR'
    body.parent = rig
    body.matrix_parent_inverse = prototype.matrix_parent_inverse.copy()
    body.matrix_world = bind_world
    groups = {bone.name: body.vertex_groups.new(name=bone.name) for bone in rig.data.bones}
    for vertex, position, arm_region in zip(body.data.vertices, approved, regions):
        weights = saved_weights.get(vertex.index) or bone_weights(position, arm_region)
        fitted, weights = invert_skin(position, weights, transforms)
        vertex.co = bind_inverse @ fitted
        for name, weight in weights.items():
            groups[name].add([vertex.index], weight, 'REPLACE')
    skin = body.modifiers.new('Esqueleto de Alarma', 'ARMATURE')
    skin.object = rig
    bpy.context.view_layer.update()
    evaluated = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
    deviation = max((evaluated.matrix_world @ vertex.co - approved[vertex.index]).length
                    for vertex in evaluated.data.vertices)
    assert deviation < .00008, deviation
    print('Malla aprobada en la pose de referencia: error máximo', deviation)
    for bone in rig.pose.bones:
        bone.matrix_basis = Matrix.Identity(4)
    rig.data.pose_position = 'REST'


def image_pixels(image):
    image.colorspace_settings.name = 'Non-Color'
    width, height = image.size
    pixels = np.empty(width * height * 4, np.float32)
    image.pixels.foreach_get(pixels)
    return pixels.reshape(height, width, 4)


def approved_color(retouches):
    if retouches.suffix.casefold() == '.png':
        base = bpy.data.images.load(str(retouches), check_existing=True)
        return image_pixels(base)[..., :3]
    psd = retouches.read_bytes()
    assert psd[:6] == b'8BPS\x00\x01'
    channels, height, width, depth, mode = struct.unpack_from('>HIIHH', psd, 12)
    assert (channels, height, width, depth, mode) == (3, 2048, 2048, 8, 3)
    count = width * height * channels
    assert psd[-count - 2:-count] == b'\x00\x00'
    color = np.frombuffer(psd, dtype=np.uint8, offset=len(psd) - count, count=count)
    return color.reshape(3, height, width).transpose(1, 2, 0)[::-1] / np.float32(255)


def approved_material(body, retouches, out):
    # El color viene de las capas UV de Alarma. Los mapas PBR restantes vienen del GLB de Meshy.
    color = approved_color(retouches)
    height, width, _ = color.shape
    material, = body.data.materials
    material.name = MATERIAL
    shader = next(node for node in material.node_tree.nodes if node.type == 'BSDF_PRINCIPLED')
    color_node = shader.inputs['Base Color'].links[0].from_node
    normal_node = shader.inputs['Normal'].links[0].from_node
    normal = image_pixels(normal_node.inputs['Color'].links[0].from_node.image)
    channels_node = shader.inputs['Roughness'].links[0].from_node
    pbr = image_pixels(channels_node.inputs[0].links[0].from_node.image)
    one = np.ones((height, width), dtype=np.float32)
    occlusion = next((node for node in material.node_tree.nodes
                      if node.type == 'GROUP' and node.inputs.get('Occlusion')), None)
    common_occlusion = occlusion and occlusion.inputs['Occlusion'].is_linked
    ambient = pbr[..., 0] if common_occlusion else one
    mask = np.stack((pbr[..., 2], ambient, np.zeros_like(one), 1 - pbr[..., 1]), axis=-1)
    out.mkdir(parents=True, exist_ok=True)
    for channel, pixels in (('Base', color), ('Normal', normal), ('Mascara', mask)):
        surface.png(out / f'CivilMeshy_{channel}.png', pixels)
    color_node.image = bpy.data.images.load(str(out / 'CivilMeshy_Base.png'), check_existing=True)
    color_node.image.colorspace_settings.name = 'sRGB'
    (out / 'civil.json').write_text(json.dumps({'materials': [
        surface.finish(MATERIAL, 'CivilMeshy', 'FFFFFF', 1, normal_node.inputs['Strength'].default_value)
    ]}, indent=2) + '\n', encoding='utf8')


def build(source, retouches, out):
    bpy.ops.import_scene.gltf(filepath=str(source))
    body, = [obj for obj in bpy.context.selected_objects if obj.type == 'MESH']
    assert body.data.uv_layers.active and len(body.data.polygons) == 72184
    imported = surface.import_model(RIG_SOURCE)
    rig, = [obj for obj in imported if obj.type == 'ARMATURE']
    prototype = next(obj for obj in imported if obj.type == 'MESH' and
                     surface.source_name(obj.name) == 'NPC01_Bomber')
    calibration(rig)
    bind(body, rig, prototype)
    for obj in imported:
        if obj != rig:
            bpy.data.objects.remove(obj, do_unlink=True)
    approved_material(body, retouches, out)
    bpy.context.view_layer.update()
    surface.export_meshes([rig, body], out / 'NPC01_Bomber_Skin.fbx', skin=True)
    return rig, body


if __name__ == '__main__':
    source, layers, output = [Path(arg).resolve() for arg in sys.argv[sys.argv.index('--') + 1:]]
    build(source, layers, output)
