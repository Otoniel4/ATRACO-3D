"""Reproduce en Blender la pose de gorra que usa CommerceFingerPose."""
import json
import math
from pathlib import Path

import bpy
from mathutils import Quaternion, Vector


HERE = Path(__file__).resolve().parent
REVIEW = HERE / "review_clothing_grips.py"
scope = {"__file__": str(REVIEW), "__name__": "ropa"}
exec(compile(REVIEW.read_text(encoding="utf-8"), str(REVIEW), "exec"), scope)
ART, OUT = scope["ART"], HERE / "ModaGorra91~"
joint, rotation, arm_pose, skin, skin_groups = (scope[n] for n in
    ("joint", "rotation", "arm_pose", "skin_penetration", "hand_vertices"))
FORWARD, RIGHT, UP = (scope[n] for n in ("FRONT", "RIGHT", "UP"))
DIGITS = "Thumb", "Index", "Middle", "Ring", "Pinky"
POSE_ID = "Gorra_Visera"


def load_pose():
    data = json.loads((ART / "Characters/Animations/hand_poses.json").read_text(encoding="utf8"))
    return next(row for row in data["poses"] if row["id"] == POSE_ID)


class Fingers:
    def __init__(self, rig):
        wrist = joint(rig, "Wrist.R")
        middle = joint(rig, "Middle2.R")
        forward = (middle - wrist).normalized()
        across = joint(rig, "Index2.R") - joint(rig, "Pinky2.R")
        normal = across.cross(forward).normalized()
        self.joints = []
        for digit in DIGITS:
            first = 1 if digit == "Thumb" else 2
            for index in range(first, first + 3):
                name = f"{digit}{index}.R"
                bone = rig.pose.bones.get(name)
                if bone is None:
                    continue
                point = joint(rig, name)
                child = rig.pose.bones.get(f"{digit}{index + 1}.R")
                direction = joint(rig, child.name) - point if child else point - joint(rig, bone.parent.name)
                inward = middle - point if digit == "Thumb" else normal
                inverse = rotation(rig, name).inverted()
                axis = inverse @ direction.cross(inward).normalized()
                lift = inverse @ forward.cross(normal).normalized() if name == "Thumb1.R" else None
                self.joints.append((bone, bone.matrix_basis.copy(), digit.lower(), index - first, axis, lift))

    def pose(self, profile, amount):
        for bone, rest, digit, index, axis, lift in self.joints:
            curl = Quaternion(axis, math.radians(profile[digit][index] * amount))
            if lift is not None:
                curl = Quaternion(lift, math.radians(profile["thumbLift"] * amount)) @ curl
            bone.matrix_basis = rest @ curl.to_matrix().to_4x4()


def actors(names):
    for name in names:
        rig, body = scope["rig_setup"](ART / "Characters" / "Cast" / (name + ".fbx"))
        for obj in body:
            if obj.name.startswith("ShoppingBag_"):
                obj.hide_viewport = True
        holder = bpy.data.objects.new("Actor_" + name, None)
        bpy.context.scene.collection.objects.link(holder)
        for obj in body:
            if obj.parent not in body:
                world = obj.matrix_world.copy()
                obj.parent = holder
                obj.matrix_world = world
        right = joint(rig, "UpperArm.R") - joint(rig, "UpperArm.L")
        right.z = 0
        base = right.normalized().rotation_difference(RIGHT)
        holder.rotation_mode = "QUATERNION"
        holder.rotation_quaternion = base
        bpy.context.view_layer.update()
        yield rig, body, holder, base


def ease(value):
    x = min(1, max(0, value))
    return x * x * x * (x * (x * 6 - 15) + 10)


def motion(time, forward):
    arrive = ease(time / .68)
    close = ease((time - .68) / .24)
    opening = ease((time - 3.24) / .18)
    retreat = ease((time - 3.42) / .42)
    lift = ease((time - .92) / .50) * (1 - ease((time - 2.48) / .70))
    turn = ease((time - 1.42) / .88)
    yaw = Quaternion(UP, math.radians(turn * 45))
    pitch = Quaternion(RIGHT, math.radians(15 * lift))
    along = Vector((forward.x, forward.y, 0)).normalized()
    facing = along.rotation_difference(FORWARD)
    product = yaw @ Vector((.045, .39 + .07 * lift, .96 + .17 * lift))
    behind = Vector((.12, -.095, .085)) * (1 - arrive + retreat)
    return yaw, yaw @ pitch @ facing, product, yaw @ behind, close * (1 - opening)


def review():
    OUT.mkdir(exist_ok=True)
    scene = bpy.data.scenes.new("Gorra_R91_Recoger_girar_dejar")
    bpy.context.window.scene = scene
    scene.render.fps = 24
    scene.frame_end = 93
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x, scene.render.resolution_y = 1120, 820
    scene.render.resolution_percentage = 100
    scene.display.shading.color_type = "MATERIAL"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.show_cavity = True
    scene.display.shading.show_shadows = False
    camera = bpy.data.objects.new("Camara_contacto", bpy.data.cameras.new("Camara_contacto"))
    scene.collection.objects.link(camera)
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = .76
    scene.camera = camera
    scope["OUT"] = OUT
    item, parts, marks = scope["load_item"]("Gorra")
    item.rotation_mode = "QUATERNION"
    grip = marks["Grip_R"]
    forward = (marks["GripForward_R"] - grip).normalized()
    normal = (marks["GripNormal_R"] - grip).normalized()
    for name, position in (("Expositor", motion(0, forward)[2]), ("Mostrador", motion(3.3, forward)[2])):
        bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=.13, depth=.055,
            location=position + UP * (marks["Support"].z - .0275))
        platform = bpy.context.object
        platform.name = name
        material = bpy.data.materials.get("Plataforma_revisión_gorra")
        if material is None:
            material = bpy.data.materials.new("Plataforma_revisión_gorra")
            material.diffuse_color = (.22, .24, .26, 1)
        platform.data.materials.append(material)
        foot_height = position.z + marks["Support"].z - .055
        bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=.062, depth=foot_height,
            location=(position.x, position.y, foot_height * .5))
        footing = bpy.context.object
        footing.name = name + "_pie"
        footing.data.materials.append(material)
    visor = [obj for obj in parts if obj.type == "MESH" and obj.name.split(".")[0] == "Visera_curva"]
    assert len(visor) == 1
    profile = load_pose()
    report = []
    names = ("NPC07_PaddedVest", "NPC04_Lavender", "NPC02_Denim")
    for name, (rig, body, holder, base) in zip(names, actors(names)):
        demo = name == names[0]
        for bone in rig.pose.bones:
            bone.rotation_mode = "QUATERNION"
        fingers = Fingers(rig)
        rest = {bone.name: bone.matrix_basis.copy() for bone in rig.pose.bones}
        whole = list(skin_groups(body, ("R",)))
        thumb = list(skin_groups(body, ("R",), ("Thumb",), False))
        index = list(skin_groups(body, ("R",), ("Index",), False))
        for frame in range(1, scene.frame_end + 1):
            time = (frame - 1) / scene.render.fps
            scene.frame_set(frame)
            yaw, orientation, location, retreat, closure = motion(time, forward)
            holder.rotation_quaternion = yaw @ base
            item.location = location
            item.rotation_quaternion = orientation
            for bone in rig.pose.bones:
                bone.matrix_basis = rest[bone.name]
            bpy.context.view_layer.update()
            palm = location + orientation @ grip + retreat
            error, wrist, _ = arm_pose(rig, ".R", palm, orientation @ forward, orientation @ normal,
                yaw, None, False, pose_digits=False)
            fingers.pose(profile, closure)
            bpy.context.view_layer.update()
            penetration = skin(whole, parts)[0]
            row = dict(npc=name, frame=frame, seconds=time, closure=closure, lift_m=location.z - .96, palm_error_m=error,
                wrist_deg=wrist, mesh_penetration_m=penetration)
            if closure >= .999 and .92 <= time < 3.18:
                up = orientation @ UP
                row["thumb_gap_m"] = skin(thumb, visor, up)[2]
                row["index_gap_m"] = skin(index, visor, -up)[2]
            report.append(row)
            if demo:
                for obj in (item, holder):
                    obj.keyframe_insert("location", frame=frame)
                    obj.keyframe_insert("rotation_quaternion", frame=frame)
                for bone in rig.pose.bones:
                    bone.keyframe_insert("rotation_quaternion", frame=frame)
                focus = location + Vector((.03, -.025, .035))
                camera.location = focus + yaw @ Vector((-.28, .94, .33))
                camera.rotation_euler = (focus - camera.location).to_track_quat("-Z", "Y").to_euler()
                camera.keyframe_insert("location", frame=frame)
                camera.keyframe_insert("rotation_euler", frame=frame)
        if demo:
            scene.frame_set(43)
            bpy.data.libraries.write(str(OUT / "Gorra_R91.blend"), {scene}, fake_user=True, compress=True)
            for image_frame, title in ((15, "01_Aproximacion"), (24, "02_Cierre"), (43, "03_Inspeccion"), (85, "04_Suelta")):
                scene.frame_set(image_frame)
                scene.render.filepath = str(OUT / (title + ".png"))
                bpy.ops.render.render(write_still=True)
        for obj in body | {holder}:
            bpy.data.objects.remove(obj, do_unlink=True)
    (OUT / "contactos.json").write_text(json.dumps(report, indent=2, allow_nan=False), encoding="utf8")
    return report


if __name__ == "__main__":
    review()
