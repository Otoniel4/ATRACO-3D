"""Previsualiza la pinza y la mano receptora con el rig real y las poses de Unity."""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from review import ART, UP, frame, import_fbx


def pose_hand(angles, turn_around, palm_target):
    objects = import_fbx(ART / 'Characters/Cast/NPC01_Bomber.fbx')
    rig = next(obj for obj in objects if obj.type == 'ARMATURE')
    rig.animation_data_clear()
    for obj in objects:
        if obj.name.startswith('ShoppingBag_'):
            obj.hide_render = True
    bones = rig.pose.bones

    def point(name):
        return rig.matrix_world @ bones[name].head

    def rotate(name, correction):
        bone = bones[name]
        position, rotation, scale = (rig.matrix_world @ bone.matrix).decompose()
        bone.matrix = rig.matrix_world.inverted() @ Matrix.LocRotScale(position, correction @ rotation, scale)
        bpy.context.view_layer.update()

    right = point('UpperArm.R') - point('UpperArm.L')
    right.z = 0
    forward = UP.cross(right.normalized())
    elbow_goal = (forward * .4 - UP).normalized()
    rotate('UpperArm.R', (point('LowerArm.R') - point('UpperArm.R')).rotation_difference(elbow_goal))
    rotate('LowerArm.R', (point('Wrist.R') - point('LowerArm.R')).rotation_difference(forward))
    fingers = point('Middle2.R') - point('Wrist.R')
    natural = (point('Index2.R') - point('Pinky2.R')).cross(fingers).normalized()
    normal = -UP if not turn_around else UP
    rotate('Wrist.R', frame(forward, normal) @ frame(fingers, natural).inverted())

    for finger in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky'):
        first = 1 if finger == 'Thumb' else 2
        for joint, degrees in enumerate(angles[finger.lower()], first):
            name = f'{finger}{joint}.R'
            next_name = f'{finger}{joint + 1}.R'
            tip = point(next_name) if next_name in bones else 2 * point(name) - point(bones[name].parent.name)
            inward = point('Middle2.R') - point(name) if finger == 'Thumb' else normal
            axis = (tip - point(name)).cross(inward)
            if axis.length > 1e-6:
                rotate(name, Quaternion(axis, math.radians(degrees)))

    palm = point('Middle2.R') - forward * .025 + normal * .015
    yaw = Quaternion(UP, (math.pi if turn_around else 0) - math.atan2(forward.y, forward.x))
    roots = [obj for obj in objects if obj.parent not in objects]
    for obj in roots:
        obj.matrix_world = Matrix.Translation(palm_target - yaw @ palm) @ yaw.to_matrix().to_4x4() @ obj.matrix_world
    bpy.context.view_layer.update()
    return roots, objects


def surface(objects):
    vertices, triangles = [], []
    depsgraph = bpy.context.evaluated_depsgraph_get()
    for obj in objects:
        if obj.type != 'MESH' or obj.hide_render:
            continue
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        mesh.calc_loop_triangles()
        start = len(vertices)
        vertices.extend(evaluated.matrix_world @ vertex.co for vertex in mesh.vertices)
        triangles.extend(tuple(start + index for index in tri.vertices) for tri in mesh.loop_triangles)
        evaluated.to_mesh_clear()
    return BVHTree.FromPolygons(vertices, triangles, all_triangles=True)


def create_note():
    before = set(bpy.data.objects)
    colors = {
        'Papel': (.34, .63, .36, 1),
        'Tinta': (.09, .27, .14, 1),
        'Sello': (.65, .78, .48, 1),
    }
    materials = {}
    for name, color in colors.items():
        material = bpy.data.materials.new(name)
        material.diffuse_color = color
        materials[name] = material

    def detail(name, x, y, width, depth, z, ink):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, z))
        obj = bpy.context.object
        obj.name = name
        obj.scale = (width, depth, .001 if ink == 'Papel' else .00008)
        obj.data.materials.append(materials[ink])

    detail('Billete', 0, 0, .16, .075, .0005, 'Papel')
    for side in (-1, 1):
        z = .00104 if side == 1 else -.00004
        for edge in (-1, 1):
            detail('Marco', 0, edge * .029, .136, .0014, z, 'Tinta')
            detail('Marco', edge * .068, 0, .0014, .059, z, 'Tinta')
        detail('Sello central', 0, 0, .038, .032, z, 'Sello')
        for line in range(3):
            detail('Líneas de impresión', -.043, .008 * (line - 1), .024, .002, z, 'Tinta')
            detail('Líneas de impresión', .043, .008 * (line - 1), .024, .002, z, 'Tinta')
    objects = set(bpy.data.objects) - before
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.ops.object.join()
    note = bpy.context.object
    note.name = 'Billete_Alarma'
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    return note


def fit_contact(roots, objects, paper, direction):
    for millimeters in range(81):
        if not surface(objects).overlap(paper):
            return millimeters
        for obj in roots:
            obj.location.z += direction * .001
        bpy.context.view_layer.update()
    raise RuntimeError('No se encontró un contacto libre de intersecciones')


def main(output):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    catalog = json.loads((ART / 'Characters/Animations/hand_poses.json').read_text(encoding='utf-8'))
    poses = {pose['id']: pose for pose in catalog['poses']}
    donor, donor_objects = pose_hand(poses['Mercado_Billetes'], False, Vector((-.119, -.018, .022)))
    receiver, receiver_objects = pose_hand(poses['Recibir_Billetes'], True, Vector((.119, .018, -.022)))
    notes = [create_note()]
    if '--export-note' in sys.argv:
        bpy.ops.export_scene.fbx(filepath=str(ART / 'Props/ShopObjects/Billete_Alarma.fbx'),
                                 use_selection=True, bake_anim=False)
    bpy.context.view_layer.update()
    paper = surface(notes)
    print('Desplazamiento en mm:', fit_contact(donor, donor_objects, paper, 1),
          fit_contact(receiver, receiver_objects, paper, -1))
    bpy.ops.object.camera_add(location=(.04, -.53, .37))
    camera = bpy.context.object
    camera.rotation_euler = (-camera.location).to_track_quat('-Z', 'Y').to_euler()
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = .37
    scene = bpy.context.scene
    scene.camera = camera
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'MATERIAL'
    scene.render.resolution_x = 1000
    scene.render.resolution_y = 700
    scene.frame_end = 27
    for group, direction in ((donor, -1), (receiver, 1), (notes, 0)):
        for obj in group:
            meeting = obj.location.copy()
            for number, offset in ((1, (-1 if direction == 0 else direction) * .08),
                                   (13, 0), (16, 0), (27, (direction or 1) * .08)):
                obj.location = meeting + Vector((offset, 0, 0))
                obj.keyframe_insert(data_path='location', frame=number)
    for number in range(1, scene.frame_end + 1):
        scene.frame_set(number)
        giver_surface, receiver_surface, cash_surface = map(surface, (donor_objects, receiver_objects, notes))
        assert not (giver_surface.overlap(receiver_surface) or giver_surface.overlap(cash_surface)
                    or receiver_surface.overlap(cash_surface)), f'Intersección en el fotograma {number}'
    print(f'{scene.frame_end} fotogramas sin intersecciones entre las manos y el billete')
    scene.frame_set(15)
    scene.render.filepath = str(output)
    bpy.ops.wm.save_as_mainfile(filepath=str(output.with_suffix('.blend')))
    bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    main(Path(sys.argv[sys.argv.index('--') + 1]))
