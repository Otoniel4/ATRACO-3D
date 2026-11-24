"""Prueba de postura con los FBX activos. Ejecutar en Blender en segundo plano."""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1]
UP = Vector((0, 0, 1))


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return set(bpy.data.objects) - before


def frame(fingers, palm):
    fingers = fingers.normalized()
    side = fingers.cross(palm).normalized()
    normal = side.cross(fingers)
    return Matrix((side, fingers, normal)).transposed().to_quaternion()


def review(product, output):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    actor = import_fbx(ART / 'Characters/Cast/NPC01_Bomber.fbx')
    for obj in actor:
        if obj.name.startswith('ShoppingBag_'):
            obj.hide_render = True
    rig = next(obj for obj in actor if obj.type == 'ARMATURE')
    if rig.animation_data:
        idle = next(action for action in bpy.data.actions if '|Idle' in action.name)
        for track in rig.animation_data.nla_tracks:
            track.mute = True
        rig.animation_data.action = idle
    scene = bpy.context.scene
    scene.frame_set(1)
    bpy.context.view_layer.update()
    rig.animation_data_clear()
    bones = rig.pose.bones

    def position(name):
        return rig.matrix_world @ bones[name].head

    def rotation(name):
        return (rig.matrix_world @ bones[name].matrix).to_quaternion()

    def turn(name, value):
        bone = bones[name]
        matrix = (rig.matrix_world @ bone.matrix).decompose()
        bone.matrix = rig.matrix_world.inverted() @ Matrix.LocRotScale(matrix[0], value, matrix[2])
        bpy.context.view_layer.update()

    right = position('UpperArm.R') - position('UpperArm.L')
    right.z = 0
    right.normalize()
    forward = UP.cross(right)
    wrist = position('Wrist.R')
    fingers = position('Middle2.R') - wrist
    normal = (position('Index2.R') - position('Pinky2.R')).cross(fingers).normalized()
    palm = position('Middle2.R') - fingers.normalized() * .025 + normal * .015
    local_offset = rotation('Wrist.R').inverted() @ (palm - wrist)
    local_frame = rotation('Wrist.R').inverted() @ frame(fingers, normal)
    desired = frame(forward, -right) @ local_frame.inverted()
    shoulder = position('UpperArm.R')
    target = shoulder + forward * .42 - UP * .20
    goal = target - desired @ local_offset
    elbow = position('LowerArm.R')
    a, b = (elbow - shoulder).length, (wrist - elbow).length
    direction = (goal - shoulder).normalized()
    distance = min(a + b - .001, (goal - shoulder).length)
    along = (a * a - b * b + distance * distance) / (2 * distance)
    bend = -UP + right * .45 - forward * .25
    bend = (bend - direction * bend.dot(direction)).normalized()
    new_elbow = shoulder + direction * along + bend * math.sqrt(max(0, a * a - along * along))
    turn('UpperArm.R', (elbow - shoulder).rotation_difference(new_elbow - shoulder) @ rotation('UpperArm.R'))
    turn('LowerArm.R', (position('Wrist.R') - position('LowerArm.R')).rotation_difference(goal - position('LowerArm.R')) @ rotation('LowerArm.R'))
    turn('Wrist.R', desired)
    actual = position('Wrist.R') + desired @ local_offset
    assert (target - actual).length < .005
    angle = math.degrees((position('Wrist.R') - position('LowerArm.R')).angle(forward))
    assert angle < 45, angle

    objects = import_fbx(ART / f'Props/ShopObjects/{product}.fbx')
    grip = next(obj for obj in objects if 'Grip_R' in obj.name)
    support = next(obj for obj in objects if 'Support' in obj.name)
    roots = [obj for obj in objects if obj.parent not in objects]
    inward = support.matrix_world.translation - grip.matrix_world.translation
    inward.z = 0
    yaw = inward.normalized().rotation_difference(-right).to_matrix().to_4x4()
    for obj in roots:
        obj.matrix_world = yaw @ obj.matrix_world
    bpy.context.view_layer.update()
    shift = actual - right * .008 - grip.matrix_world.translation
    for obj in roots:
        obj.location += shift
    bpy.context.view_layer.update()
    support_position = support.matrix_world.translation.copy()
    catalog = json.loads((ART / 'Characters/Animations/hand_poses.json').read_text(encoding='utf-8'))
    pose_id = next(entry['pose'] for entry in catalog['objects'] if entry['id'] == product)
    angles = next(entry for entry in catalog['poses'] if entry['id'] == pose_id)
    inward = -right
    radius, height = (.032, .125) if product == 'LataCola' else (.035, .287)

    def inside(point):
        delta = point - support_position
        if product == 'Cereal':
            return abs(delta.dot(right)) < .0585 and abs(delta.dot(forward)) < .0335 and -.006 < delta.z < .236
        max_radius = radius
        if product == 'Aceite' and delta.z > .19:
            max_radius = .035 - .019 * (delta.z - .19) / .035 if delta.z < .225 else .019
        return delta.xy.length < max_radius + .006 and -.006 < delta.z < height + .006

    for finger in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky'):
        first = 1 if finger == 'Thumb' else 2
        for joint, maximum in enumerate(angles[finger.lower()], first):
            name = f'{finger}{joint}.R'
            next_name = f'{finger}{joint + 1}.R'
            if name not in bones or not maximum:
                continue
            base = rotation(name)
            vector = position(next_name) - position(name) if next_name in bones else position(name) - position(bones[name].parent.name)
            direction = position('Middle2.R') - position(name) if finger == 'Thumb' else inward
            axis = vector.cross(direction)
            if axis.length < 1e-6:
                continue
            local_vector = base.inverted() @ vector
            safe = base
            for step in range(1, math.ceil(maximum / 2) + 1):
                candidate = Quaternion(axis, math.radians(min(maximum, step * 2))) @ base
                if any(inside(position(name) + (candidate @ local_vector) * (sample / 8)) for sample in range(9)):
                    break
                safe = candidate
            turn(name, safe)
    print(f'{product}: error de palma {(actual - target).length * 1000:.1f} mm, ángulo antebrazo-dedos {angle:.1f}°')

    bpy.ops.object.camera_add(location=target + right * .79 + forward * .62 + UP * .31)
    camera = bpy.context.object
    camera.rotation_euler = (target - camera.location).to_track_quat('-Z', 'Y').to_euler()
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = .72
    scene.camera = camera
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'MATERIAL'
    scene.render.resolution_x = 900
    scene.render.resolution_y = 700
    scene.render.filepath = str(output / f'{product}.png')
    bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    destination = Path(sys.argv[sys.argv.index('--') + 1])
    for name in ('LataCola', 'Aceite', 'Cereal'):
        review(name, destination)
