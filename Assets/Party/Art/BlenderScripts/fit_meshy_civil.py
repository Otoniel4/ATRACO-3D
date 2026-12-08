"""Adapta el FBX generado en Meshy al rig existente de Alarma.

Uso: blender -b --factory-startup -P fit_meshy_civil.py -- <FBX de Meshy> <carpeta de salida>
"""
from pathlib import Path
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_surface_look as surface
import texture_meshy_civil as textures
import sculpt_meshy_face as face

RIG_SOURCE = surface.ART / 'Characters/Cast/NPC01_Bomber.fbx'
MATERIAL = 'Alarma_Civil_Meshy'


def smooth(lo, hi, x):
    t = max(0, min(1, (x - lo) / (hi - lo)))
    return t * t * (3 - 2 * t)


def blend(a, b, t):
    result = {name: value * (1 - t) for name, value in a.items()}
    for name, value in b.items():
        result[name] = result.get(name, 0) + value * t
    return result


def chain(z, stops):
    for (a, start), (b, end) in zip(stops, stops[1:]):
        if z <= b:
            return blend({start: 1}, {end: 1}, smooth(a, b, z))
    return {stops[-1][1]: 1}


def get_source(path):
    objects = surface.import_model(path)
    body, = [obj for obj in objects if obj.type == 'MESH']
    points = [body.matrix_world @ vert.co for vert in body.data.vertices]
    low = Vector([min(p[i] for p in points) for i in range(3)])
    high = Vector([max(p[i] for p in points) for i in range(3)])
    center_x = (low.x + high.x) / 2
    scale = 1.86 / (high.z - low.z)
    inverse = body.matrix_world.inverted()
    for vert, p in zip(body.data.vertices, points):
        vert.co = inverse @ Vector(((p.x - center_x) * scale, p.y * scale - .041, (p.z - low.z) * scale + .003))

    modifier = body.modifiers.new('Simplificación de la malla para NPC', 'DECIMATE')
    modifier.ratio = min(1, 14600 / len(body.data.polygons))
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    remove_merged_hands(body)
    return body, objects


def remove_merged_hands(body):
    bm = bmesh.new()
    bm.from_mesh(body.data)
    world = body.matrix_world
    coordinates = {vert: world @ vert.co for vert in bm.verts}
    for side in (-1, 1):
        low = {v for v, p in coordinates.items() if v.is_valid and p.z < 1.008}
        start = min((v for v in low if side * coordinates[v].x > .21 and coordinates[v].z > .785),
                    key=lambda v: abs(coordinates[v].z - .887))
        hand, todo = set(), [start]
        while todo:
            current = todo.pop()
            if current not in low or current in hand:
                continue
            hand.add(current)
            todo.extend(edge.other_vert(current) for edge in current.link_edges)
        if not 15 < len(hand) < 800 or min(coordinates[v].z for v in hand) < .77:
            raise ValueError('La muñeca requiere un recorte manual en esta malla.')
        bmesh.ops.delete(bm, geom=list(hand), context='VERTS')
    open_cuffs = [e for e in bm.edges if e.is_boundary and all(
        abs(coordinates[v].x) > .185 and 1.000 < coordinates[v].z < 1.08 for v in e.verts)]
    if open_cuffs:
        bmesh.ops.holes_fill(bm, edges=open_cuffs, sides=36)
    bm.to_mesh(body.data)
    bm.free()


def point_between(a, b, t):
    return a.lerp(b, t)


def aim(rig, start, end, direction):
    a, b = (rig.pose.bones[key] for key in (start, end))
    frame = rig.matrix_world
    rotation = (frame.to_3x3() @ (b.head - a.head)).rotation_difference(Vector(direction))
    origin = frame @ a.head
    m = rotation.to_matrix().to_4x4() @ frame @ a.matrix
    m.translation = origin
    a.matrix = frame.inverted() @ m
    bpy.context.view_layer.update()


def repose(rig):
    rig.data.pose_position = 'POSE'
    for side, sign in (('L', 1), ('R', -1)):
        aim(rig, 'UpperArm.' + side, 'LowerArm.' + side, (sign * .24, .11, -1))
        aim(rig, 'LowerArm.' + side, 'Wrist.' + side, (sign * .16, -.11, -1))
    frame = rig.matrix_world
    return {pose.name: frame @ pose.matrix @ pose.bone.matrix_local.inverted() @ frame.inverted()
            for pose in rig.pose.bones}


def arm_amount(p):
    low = .178 - .043 * smooth(1.20, 1.46, p.z)
    return smooth(low - .012, low + .026, abs(p.x)) * smooth(1.51, 1.43, p.z)


def fit_body(p, rig):
    side, sign = ('L', 1) if p.x >= 0 else ('R', -1)
    if p.z < .964:
        w = chain(p.z, [(.102, 'Foot.' + side), (.182, 'LowerLeg.' + side), (.46, 'LowerLeg.' + side),
                        (.63, 'UpperLeg.' + side), (.82, 'UpperLeg.' + side), (.97, 'Hips')])
        s = (1 - smooth(.005, .115, abs(p.x))) * smooth(.73, .86, p.z)
        w = blend(w, {'Hips': .47, 'UpperLeg.L': .265, 'UpperLeg.R': .265}, s)
        fitted = p.copy()
        leg = (1 - smooth(.25, .91, p.z)) * smooth(.045, .155, abs(p.x))
        fitted.x -= sign * .055 * leg
        fitted.y *= 1 - .23 * (1 - smooth(.08, .195, p.z))
        return fitted, w
    trunk = chain(p.z, [(1.00, 'Hips'), (1.12, 'Abdomen'), (1.30, 'Torso'), (1.42, 'Chest'),
                         (1.515, 'Neck'), (1.61, 'Head')])
    if p.z > 1.53:
        fitted = p.copy()
        fitted.z -= .018 * smooth(1.532, 1.625, p.z)
        fitted.z -= .028 * smooth(1.778, 1.863, p.z)
        if fitted.y > .070:
            fitted.y -= .035 * smooth(1.57, 1.66, p.z) * (1 - smooth(1.72, 1.79, p.z))
        hair = smooth(-.048, .017, p.y) * smooth(1.628, 1.664, p.z) * (1 - smooth(1.726, 1.766, p.z))
        fitted.x *= 1 - .10 * hair
        return fitted, trunk
    arm = arm_amount(p)
    if arm < .001:
        return p, trunk
    w = chain(p.z, [(1.005, 'Wrist.' + side), (1.087, 'LowerArm.' + side),
                     (1.184, 'LowerArm.' + side), (1.255, 'UpperArm.' + side),
                     (1.403, 'UpperArm.' + side), (1.49, 'Chest')])
    old = [Vector((sign * .242, -.032, 1.006)), Vector((sign * .221, -.012, 1.197)),
           Vector((sign * .177, -.003, 1.425)), Vector((sign * .144, -.010, 1.505))]
    new = [rig.matrix_world @ rig.pose.bones[name + '.' + side].head for name in ('Wrist', 'LowerArm', 'UpperArm')]
    new.append(Vector((sign * .144, -.010, 1.505)))
    segment = 0 if p.z <= old[1].z else 1 if p.z <= old[2].z else 2
    t = min(1, max(0, (p.z - old[segment].z) / (old[segment + 1].z - old[segment].z)))
    fitted = p + (point_between(new[segment], new[segment + 1], t) -
                  point_between(old[segment], old[segment + 1], t)) * arm
    return fitted, blend(trunk, w, arm)


def invert_skin(p, weights, matrices):
    entries = sorted(((key, value) for key, value in weights.items() if value > .00002),
                     key=lambda item: -item[1])[:4]
    total = sum(value for _, value in entries)
    weights = {key: value / total for key, value in entries}
    matrix = Matrix([[sum(matrices[name][i][j] * value for name, value in weights.items())
                      for j in range(4)] for i in range(4)])
    return matrix.inverted() @ p, weights


class Visual:
    def __init__(self):
        self.posed, self.points, self.faces, self.weights = [], [], [], []
        self.regions = []
        self.front = set()

    def add(self, posed, points, faces, weights, region=None, front=False):
        offset = len(self.points)
        self.posed.extend(posed)
        self.points.extend(points)
        self.weights.extend(weights)
        self.faces.extend(tuple(i + offset for i in face) for face in faces)
        self.regions.extend([textures.REGIONS.get(region, 1)] * len(points))
        if front:
            self.front.update(range(offset, offset + len(points)))

    def tube(self, centers, scales, bones, sides=8, plane=(0, 1, 0)):
        points, weights, faces = [], [], []
        for i, (p, (r, s)) in enumerate(zip(centers, scales)):
            axis = (centers[min(i + 1, len(centers) - 1)] - centers[max(0, i - 1)]).normalized()
            u = Vector(plane).cross(axis).normalized()
            v = axis.cross(u).normalized()
            for j in range(sides):
                a = math.tau * j / sides
                points.append(p + math.cos(a) * r * u + math.sin(a) * s * v)
                weights.append(bones[i])
        for i in range(len(centers) - 1):
            faces.extend((i * sides + j, i * sides + (j + 1) % sides,
                          (i + 1) * sides + (j + 1) % sides, (i + 1) * sides + j) for j in range(sides))
        faces += [tuple(reversed(range(sides))), tuple(range((len(centers) - 1) * sides, len(centers) * sides))]
        self.add(points, points, faces, weights, region='piel')

    def mesh(self, transform):
        data = bpy.data.meshes.new('Alarma Civil Meshy')
        inv = transform.inverted()
        data.from_pydata([inv @ point for point in self.points], [], self.faces)
        data.update()
        for polygon in data.polygons:
            polygon.use_smooth = True
        bm = bmesh.new()
        bm.from_mesh(data)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        normal_frame = inv.to_3x3().transposed()
        for polygon in bm.faces:
            if all(vertex.index in self.front for vertex in polygon.verts) and (normal_frame @ polygon.normal).y > 0:
                polygon.normal_flip()
        bm.to_mesh(data)
        bm.free()
        material = bpy.data.materials.new(MATERIAL)
        material.diffuse_color = (.30, .33, .38, 1)
        data.materials.append(material)
        return data


def add_hands(visual, rig):
    heads = {bone.name: rig.matrix_world @ bone.head_local for bone in rig.data.bones}
    for sign, side in ((1, 'L'), (-1, 'R')):
        wrist_name = 'Wrist.' + side
        wrist = heads[wrist_name]
        digits = ('Index', 'Middle', 'Ring', 'Pinky')
        knuckle = sum((heads[name + '2.' + side] for name in digits), Vector()) / 4
        palm = [wrist + Vector((-sign * .022, 0, 0)), wrist.lerp(knuckle, .40),
                wrist.lerp(knuckle, .74), wrist.lerp(knuckle, .97)]
        visual.tube(palm, [(.020, .023), (.023, .039), (.021, .044), (.016, .040)],
                    [{wrist_name: 1}] * 4, sides=12)
        for digit, radius in zip((*digits, 'Thumb'), (.0104, .011, .0097, .0086, .0125)):
            count = 3 if digit == 'Thumb' else 4
            names = [f'{digit}{i}.{side}' for i in range(2, count + 1)]
            centers = [wrist.lerp(heads[names[0]], .72), *(heads[name] for name in names)]
            centers.append(centers[-1] + .12 * (centers[-1] - centers[-2]))
            scales = [(radius * (1 - .11 * i), radius * (1 - .12 * i)) for i in range(len(centers))]
            weights = [{wrist_name: .84, names[0]: .16}] + [
                {name: .72, (wrist_name if i == 0 else names[i - 1]): .28} for i, name in enumerate(names)]
            weights.append({names[-1]: 1})
            visual.tube(centers, scales, weights, plane=(0, 0, 1))


def build(src, out):
    src, out = src.resolve(), out.resolve()
    body, source_objects = get_source(src)
    source_rig = surface.import_model(RIG_SOURCE)
    rig, = [obj for obj in source_rig if obj.type == 'ARMATURE']
    original, = [obj for obj in source_rig if obj.type == 'MESH' and surface.source_name(obj.name) == 'NPC01_Bomber']
    rig.animation_data_clear()
    bpy.context.view_layer.update()
    scale_reference = original.matrix_world.copy()
    parent_inverse = original.matrix_parent_inverse.copy()
    matrices = repose(rig)

    visual = Visual()
    posed = [body.matrix_world @ vert.co for vert in body.data.vertices]
    fitted = [fit_body(point, rig) for point in posed]
    rest = [invert_skin(face.recess(source, point), weights, matrices)
            for source, (point, weights) in zip(posed, fitted)]
    faces = [tuple(poly.vertices) for poly in body.data.polygons]
    visual.add(posed, [item[0] for item in rest], faces, [item[1] for item in rest])
    face.build(visual, posed, faces, lambda p: fit_body(p, rig)[0])
    add_hands(visual, rig)
    rig.data.pose_position = 'REST'
    for obj in source_objects | source_rig:
        if obj != rig:
            bpy.data.objects.remove(obj, do_unlink=True)
    data = visual.mesh(scale_reference)
    character = bpy.data.objects.new('NPC01_Bomber', data)
    bpy.context.scene.collection.objects.link(character)
    character.parent, character.matrix_parent_inverse = rig, parent_inverse
    character.matrix_world = scale_reference
    groups = {}
    for index, weights in enumerate(visual.weights):
        for name, value in weights.items():
            if name not in groups:
                groups[name] = character.vertex_groups.new(name=name)
            groups[name].add([index], value, 'REPLACE')
    armature = character.modifiers.new('Esqueleto de Alarma', 'ARMATURE')
    armature.object = rig
    out.mkdir(parents=True, exist_ok=True)
    bpy.context.view_layer.update()
    textures.unwrap(character, visual.posed, visual.regions)
    surface.export_meshes([rig, character], out / 'NPC01_Bomber_Skin.fbx', skin=True)
    textures.paint(out, data, visual.posed, visual.regions, MATERIAL)
    print('MESHY', len(data.polygons), 'caras;', len(data.vertices), 'vértices;', len(rig.data.bones), 'huesos')


if __name__ == '__main__':
    source, destination = [Path(item).resolve() for item in sys.argv[sys.argv.index('--') + 1:]]
    build(source, destination)
