"""Hornea reposo y carrera del CC5 para aplicar las poses sin reinterpretar el FBX."""
import json
from math import cos, pi, radians, sin, sqrt
from os import getenv
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector


ROOT = Path(__file__).resolve().parents[2] / "Generated/CC5Review"
CYCLE = .62
SPEED = 4.45
STANCE = .33
IDLE_SECONDS = 7.2
SIDES = {"L": 1, "R": -1}
FRONT = Vector((0, -1, 0))
UP = Vector((0, 0, 1))
LATERAL = Vector((1, 0, 0))
TORSO = ("Waist", "Spine01", "Spine02")
BONE = "CC_Base_"


def interpolate(points, phase):
    if phase <= points[0][0]:
        return points[0][1]
    for (start, first), (end, last) in zip(points, points[1:]):
        if phase <= end:
            blend = (phase - start) / (end - start)
            return first + (last - first) * blend * blend * (3.0 - 2.0 * blend)
    return points[-1][1]


def align_imported_meshes(rig):
    head = rig.matrix_world @ rig.data.bones[BONE + "Head"].head_local
    if abs(head.y) <= abs(head.z):
        return
    turn = Matrix.Rotation(pi / 2, 4, "X")
    for model in bpy.context.scene.objects:
        if model.type == "MESH" and any(mod.type == "ARMATURE" and mod.object == rig for mod in model.modifiers):
            model.matrix_world = turn @ model.matrix_world
    bpy.context.view_layer.update()


class CharacterMotion:
    def __init__(self, rig, neutral, fingers):
        self.rig = rig
        self.neutral = neutral
        self.fingers = fingers
        self.inverse = rig.matrix_world.inverted()
        boots = bpy.context.scene.objects["Boots"].evaluated_get(bpy.context.evaluated_depsgraph_get())
        points = [boots.matrix_world @ vertex.co for vertex in boots.data.vertices]
        ground = min(point.z for point in points)
        self.soles = {}
        self.leg_lengths = {}
        for side, sign in SIDES.items():
            thigh, knee, ankle = (self.world(side + "_" + name).translation for name in ("Thigh", "Calf", "Foot"))
            self.soles[side] = [point - ankle for point in points if point.x * sign > 0 and point.z < ground + .03]
            self.leg_lengths[side] = (knee - thigh).length + (ankle - knee).length

    def bone(self, name):
        return self.rig.pose.bones[BONE + name]

    def world(self, name):
        return self.rig.matrix_world @ self.bone(name).matrix

    def orient(self, name, rotation):
        world = self.world(name)
        self.bone(name).matrix = self.inverse @ Matrix.LocRotScale(world.translation, rotation, world.to_scale())
        bpy.context.view_layer.update()

    def align(self, parent, child, direction):
        origin = self.world(parent)
        segment = self.world(child).translation - origin.translation
        self.orient(parent, segment.rotation_difference(direction) @ origin.to_quaternion())

    def leg(self, side, ankle, rotation):
        thigh, calf, foot = (side + "_" + name for name in ("Thigh", "Calf", "Foot"))
        hip = self.world(thigh).translation
        knee = self.world(calf).translation
        ahead = self.world(foot).translation
        upper, lower = (knee - hip).length, (ahead - knee).length
        direction = (ankle - hip).normalized()
        distance = max(abs(upper - lower) + .001, min((ankle - hip).length, upper + lower - .001))
        along = (upper ** 2 - lower ** 2 + distance ** 2) / (2 * distance)
        bend = (FRONT - direction * FRONT.dot(direction)).normalized()
        knee_target = hip + direction * along + bend * sqrt(max(0, upper ** 2 - along ** 2))
        self.align(thigh, calf, knee_target - hip)
        self.align(calf, foot, hip + direction * distance - self.world(calf).translation)
        self.orient(foot, rotation)

    def arms(self, running, phase):
        breath = sin(4 * pi * phase - .2)
        shift = sin(2 * pi * phase)
        for side, sign in SIDES.items():
            collar = side + "_Clavicle"
            shoulder, elbow, wrist = (side + "_" + name for name in ("Upperarm", "Forearm", "Hand"))
            cycle = (phase + (0 if side == "L" else .5)) % 1
            # El codo lleva el balanceo; el antebrazo cede al pasar por la cadera.
            pump = cos(2 * pi * (cycle - .07))
            swing = radians(13 + 30 * pump) if running else radians(3 + sign * 2 + .7 * breath + sign * shift)
            flex = radians(55 - 5 * pump + 4 * sin(2 * pi * cycle)) if running else radians(21 + sign * 5 + 1.5 * breath)
            upper = Vector((sign * (.17 if running else .23 + sign * .02), sin(swing), -cos(swing)))
            lower = Vector((-sign * (.09 if running else .07), sin(swing - flex), -cos(swing - flex)))
            depression = 2.5 + (pump * 1.7 if running else sign * (1.2 + shift) - 1.4 * breath)
            self.orient(collar, Quaternion(FRONT, -sign * radians(depression)) @ self.world(collar).to_quaternion())
            guide = Quaternion(FRONT, -sign * radians(78))
            self.orient(shoulder, guide @ self.world(shoulder).to_quaternion())
            self.align(shoulder, elbow, upper)
            self.align(elbow, wrist, lower)
            actual = self.world(wrist)
            finger = self.world(side + "_Mid1").translation - actual.translation
            across = self.world(side + "_Index1").translation - self.world(side + "_Pinky1").translation
            to_forearm = finger.rotation_difference(lower)
            direction = lower.normalized()
            normal = to_forearm @ (finger.cross(across).normalized() * sign)
            desired = Vector((-sign, .18 if running else .34, -.12))
            desired = (desired - direction * desired.dot(direction)).normalized()
            # Corrige el giro sobre el eje de la palma, manteniendo alineada la muñeca.
            angle = normal.angle(desired, 0)
            if normal.cross(desired).dot(direction) < 0:
                angle = -angle
            self.orient(wrist, Quaternion(direction, angle) @ to_forearm @ actual.to_quaternion())

    def curl_fingers(self, running):
        for name, pose in self.fingers.items():
            self.rig.pose.bones[name].matrix_basis = pose
        bpy.context.view_layer.update()
        for side, sign in SIDES.items():
            wrist = self.world(side + "_Hand").translation
            forward = self.world(side + "_Mid1").translation - wrist
            across = self.world(side + "_Index1").translation - self.world(side + "_Pinky1").translation
            palm = forward.cross(across).normalized() * sign
            for finger, extra in (("Index", 0), ("Mid", 2), ("Ring", 4), ("Pinky", 6)):
                chain = [side + "_" + finger + str(i) for i in range(1, 4)]
                angles = (13 + extra, 16, 9) if running else (7 + extra, 10 + extra, 6)
                for i, (joint, angle) in enumerate(zip(chain, angles)):
                    world = self.world(joint)
                    if i < 2:
                        direction = self.world(chain[i + 1]).translation - world.translation
                    else:
                        direction = world.translation - self.world(chain[i - 1]).translation
                    axis = direction.cross(palm)
                    if axis.length_squared > .000001:
                        self.orient(joint, Quaternion(axis.normalized(), radians(angle)) @ world.to_quaternion())

    def pose(self, running, phase):
        for bone in self.rig.pose.bones:
            bone.matrix_basis = self.neutral[bone.name]
        bpy.context.view_layer.update()
        foot_bases = {side: self.world(side + "_Foot") for side in SIDES}
        toe_offset = {side: self.world(side + "_ToeBase").translation - foot_bases[side].translation for side in SIDES}
        hip = self.world("Hip")
        if running:
            hip.translation = Vector((sin(2 * pi * phase) * .015, -.046, .988 - cos(4 * pi * (phase - .13)) * .025))
            hip_rotation = Quaternion(UP, radians(3.5) * cos(2 * pi * phase)) @ hip.to_quaternion()
            hip = Matrix.LocRotScale(hip.translation, hip_rotation, hip.to_scale())
        else:
            shift = sin(2 * pi * phase)
            breath = sin(4 * pi * phase)
            offset = Vector((.034 + .015 * shift, -.019 + .004 * breath, -.024 + .003 * breath))
            tilt = Quaternion(FRONT, radians(2.0 + 1.0 * shift))
            twist = Quaternion(UP, radians(4 + 1.2 * shift))
            hip = Matrix.LocRotScale(hip.translation + offset, twist @ tilt @ hip.to_quaternion(), hip.to_scale())
        self.bone("Hip").matrix = self.inverse @ hip
        bpy.context.view_layer.update()

        targets = {}
        for side, sign in SIDES.items():
            step = (phase + (0 if side == "L" else .5)) % 1
            targets[side] = self.foot_target(sign, step, running, foot_bases[side], toe_offset[side], self.soles[side])
        if running:
            drop = 0
            for side, (ankle, _) in targets.items():
                thigh = self.world(side + "_Thigh").translation
                gap = thigh - ankle
                reach = self.leg_lengths[side] - .005
                height = sqrt(max(0, reach ** 2 - gap.x ** 2 - gap.y ** 2))
                drop = max(drop, gap.z - height)
            # La pierna de apoyo limita la altura de la cadera al impulsar el cuerpo.
            if drop > 0:
                hip.translation.z -= drop
                self.bone("Hip").matrix = self.inverse @ hip
                bpy.context.view_layer.update()

        # El CC5 en reposo lleva los hombros detrás de la pelvis en la pose de enlace.
        # Corrige desde la cintura y deja que la respiración mueva sobre todo las costillas.
        for name, idle_pitch, rib_motion in zip(TORSO, (7.5, 3.0, 1.0), (.08, .26, .42)):
            base = self.world(name).to_quaternion()
            pitch = 4.6 + .55 * sin(4 * pi * phase) if running else idle_pitch - rib_motion * breath
            turn = 3.3 * cos(2 * pi * (phase - .08)) if running else -2.25 - .8 * shift
            roll = Quaternion(FRONT, radians(-.9 - .5 * shift)) if not running else Quaternion()
            self.orient(name, Quaternion(UP, radians(turn)) @ roll @ Quaternion(LATERAL, radians(pitch)) @ base)
        if running:
            self.orient("Head", Quaternion(LATERAL, radians(-7.5)) @ self.world("Head").to_quaternion())
        else:
            gaze = Quaternion(UP, radians(2.3 + 3.6 * sin(2 * pi * phase - .55)))
            neck = Quaternion(LATERAL, radians(-5.5 + .4 * breath))
            self.orient("NeckTwist01", neck @ self.world("NeckTwist01").to_quaternion())
            chin = Quaternion(LATERAL, radians(-4.0 + .25 * breath))
            self.orient("Head", gaze @ chin @ self.world("Head").to_quaternion())

        for side, (ankle, rotation) in targets.items():
            self.leg(side, ankle, rotation)

        self.arms(running, phase)
        self.curl_fingers(running)

    @staticmethod
    def foot_target(sign, phase, running, rest, offset, sole):
        if not running:
            ankle = Vector((sign * .168, .015 - sign * .067, rest.translation.z))
            return ankle, Quaternion(UP, sign * radians(9 if sign > 0 else 13)) @ rest.to_quaternion()

        distance = SPEED * CYCLE
        front = -.354
        back = front + distance * STANCE
        pitch = radians(interpolate(((0, -7), (.12, 0), (.23, 7), (STANCE, 36),
                                      (.48, 55), (.62, 37), (.84, 5), (1, -7)), phase))
        lift = 0.0
        if phase < STANCE:
            travel = front + distance * phase
        else:
            progress = (phase - STANCE) / (1 - STANCE)
            travel = back + (front - back) * progress ** 2 * (3 - 2 * progress)
            travel += distance * (1 - STANCE) * progress * (1 - progress) * (1 - 2 * progress)
            lift = interpolate(((0, 0), (.14, .145), (.34, .239), (.68, .119), (1, 0)), progress)
        width = .010 * sin(pi * (phase - STANCE) / (1 - STANCE)) ** 2 if phase >= STANCE else 0
        turn = Quaternion(UP, sign * radians(4)) @ Quaternion(LATERAL, pitch)
        # Pasa del talón al metatarso usando dos apoyos medidos desde el tobillo.
        heel = Vector((0, .055, -rest.translation.z))
        ball = Vector((offset.x, offset.y, -rest.translation.z))
        pivot = heel.lerp(ball, interpolate(((.08, 0), (.22, 1)), phase))
        rolled = turn @ pivot
        ankle = Vector((sign * (.098 + width) + pivot.x - rolled.x,
                        travel + pivot.y - rolled.y,
                        lift - min((turn @ sample).z for sample in sole)))
        return ankle, turn @ rest.to_quaternion()


def use(rig, action):
    rig.animation_data.action = action
    rig.animation_data.action_slot = action.slots[0]


def unity_vector(vector):
    return dict(zip("xyz", (round(-vector.x, 7), round(vector.z, 7), round(-vector.y, 7))))


def unity_delta(rotation):
    # El cambio de mano multiplica por -1 el eje de rotación además de cambiar sus coordenadas.
    return dict(zip("xyzw", (round(rotation.x, 8), round(-rotation.z, 8),
                             round(rotation.y, 8), round(rotation.w, 8))))


def sample_motion(motion, names, reference, running, count, duration):
    rotations, hips = [], []
    hip = BONE + "Hip"
    for frame in range(count + 1):
        motion.pose(running, frame / count)
        for name in names:
            world = motion.rig.matrix_world @ motion.rig.pose.bones[name].matrix
            change = world.to_quaternion() @ reference[name].to_quaternion().inverted()
            rotations.append(unity_delta(change.normalized()))
        hips.append(unity_vector(motion.world("Hip").translation - reference[hip].translation))
    return {"frameCount": count + 1, "duration": duration, "rotations": rotations, "hipOffsets": hips}


def build(capture=False):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(ROOT / "Civil_Cazadora.fbx"), use_anim=True, use_image_search=False)
    scene = bpy.context.scene
    rig = next(obj for obj in scene.objects if obj.type == "ARMATURE")
    actions = [a for a in bpy.data.actions if a.name.startswith(rig.name + "|")]
    walk = next(a for a in actions if "_TempMotion" in a.name)
    calibration = next(a for a in actions if a.name.endswith("|0_T-Pose"))
    use(rig, walk)
    scene.frame_set(13)
    fingers = {bone.name: bone.matrix_basis.copy() for bone in rig.pose.bones
               if any(part in bone.name for part in ("_Thumb", "_Index", "_Mid", "_Ring", "_Pinky"))}
    use(rig, calibration)
    scene.frame_set(1)
    neutral = {bone.name: bone.matrix_basis.copy() for bone in rig.pose.bones}
    reference = {bone.name: rig.matrix_world @ bone.matrix for bone in rig.pose.bones}
    rig.animation_data.action = None
    align_imported_meshes(rig)
    motion = CharacterMotion(rig, neutral, fingers)
    names = list(reference)
    meshes = [o for o in scene.objects if o.type == "MESH" and not o.hide_viewport]
    # El horneado sólo lee huesos. Evita deformar toda la ropa al colocar cada falange.
    for obj in meshes:
        obj.hide_viewport = True
    document = {
        "version": 2,
        "bones": names,
        "bindPositions": [unity_vector(reference[name].translation) for name in names],
        "rest": sample_motion(motion, names, reference, False, 90, IDLE_SECONDS),
        "sprint": sample_motion(motion, names, reference, True, 48, CYCLE),
        "sprintSpeed": SPEED,
    }
    path = ROOT / "Civil_CC5_Poses.json"
    path.write_text(json.dumps(document, separators=(",", ":")), encoding="utf-8")
    print(f"{path.name}: {len(names)} huesos, 91 muestras de reposo y 49 de sprint.")

    if capture:
        for obj in meshes:
            obj.hide_viewport = False
        preview_motion(rig, motion)


def preview_motion(rig, motion):
    scene = bpy.context.scene
    for model in scene.objects:
        if model.name in {"CC_Base_EyeOcclusion", "CC_Base_TearLine"}:
            model.hide_render = True
    data = bpy.data.cameras.new("Revision CC5")
    data.type = "ORTHO"
    data.ortho_scale = 2.10
    camera = bpy.data.objects.new("Revision CC5", data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x = 320
    scene.render.resolution_y = 355
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "SINGLE"
    scene.display.shading.single_color = (.44, .51, .63)
    scene.display.shading.show_shadows = True
    out = ROOT / "Capturas~"
    out.mkdir(exist_ok=True)
    center = Vector((0, -.055, .89))
    for i, (running, phase) in enumerate([(False, 0), (True, .0), (True, .14), (True, .29), (True, .43), (True, .64)]):
        motion.pose(running, phase)
        for angle, origin in enumerate([(2.8, -3.8, 1.13), (4.1, -.23, 1.10)]):
            camera.location = Vector(origin)
            camera.rotation_euler = (center - camera.location).to_track_quat("-Z", "Y").to_euler()
            scene.render.filepath = str(out / f"cc5_ciclo_{angle}_{i}.png")
            bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    build(getenv("ALARMA_CC5_CAPTURAS") == "1")
