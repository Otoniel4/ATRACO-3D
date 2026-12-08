"""Transfiere la carrera de Mixamo al CC5 y calibra el apoyo con sus botas."""
from hashlib import sha256
from math import degrees, floor
from os import getenv
from pathlib import Path
import json
import sys

import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_cc5_player_locomotion import ROOT, BONE, align_imported_meshes, unity_delta, unity_vector, use

SOURCE = "mixamorig:"
SIDES = {"L": "Left", "R": "Right"}
FORWARD = Vector((0, -1, 0))
LEG_SEGMENTS = ("Thigh", "Calf", "Foot")
SAMPLES = 42


def load_rig(path):
    previous = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path), use_anim=True, use_image_search=False)
    added = set(bpy.data.objects) - previous
    return next(obj for obj in added if obj.type == "ARMATURE"), added


def world(rig, name):
    return rig.matrix_world @ rig.pose.bones[name].matrix


def map_rigs():
    names = [(bone, source) for bone, source in (
        ("Hip", "Hips"), ("Waist", "Spine"), ("Spine01", "Spine1"),
        ("Spine02", "Spine2"), ("NeckTwist01", "Neck"), ("Head", "Head")
    )]
    segments = {}
    for side, full in SIDES.items():
        for target, source in (
            ("Clavicle", "Shoulder"), ("Upperarm", "Arm"), ("Forearm", "ForeArm"),
            ("Hand", "Hand"), ("Thigh", "UpLeg"), ("Calf", "Leg"), ("Foot", "Foot"), ("ToeBase", "ToeBase")
        ):
            names.append((f"{side}_{target}", full + source))
        for target, source in (("Upperarm", "Forearm"), ("Forearm", "Hand"), ("Thigh", "Calf"), ("Calf", "Foot")):
            segments[f"{side}_{target}"] = f"{side}_{source}"
        for target, source in (("Thumb", "Thumb"), ("Index", "Index"), ("Mid", "Middle"),
                               ("Ring", "Ring"), ("Pinky", "Pinky")):
            for joint in range(1, 4):
                names.append((f"{side}_{target}{joint}", f"{full}Hand{source}{joint}"))
    source_names = {BONE + target: SOURCE + source for target, source in names}
    return source_names, {BONE + key: BONE + child for key, child in segments.items()}


def contact_window(points, advance, duration):
    ground = min(point.z for point in points)
    for tolerance in (.04, .07, .10):
        supported = [
            max(points[i].z, points[i + 1].z) < ground + tolerance
            and (points[i + 1] - points[i] - Vector((0, 0, points[i + 1].z - points[i].z))).length
            < .95 * duration / SAMPLES
            for i in range(SAMPLES)
        ]
        windows = []
        for i in range(SAMPLES):
            if not supported[i] or supported[(i - 1) % SAMPLES]:
                continue
            count = 1
            while count < SAMPLES and supported[(i + count) % SAMPLES]:
                count += 1
            windows.append((i, count))
        if windows:
            start, count = max(windows, key=lambda window: window[1])
            if count >= 7:
                return start, count
    raise RuntimeError(f"No se encontró el apoyo de Mixamo (avance {advance.length:.2f} m).")


def fit_supports(shots, contacts, travel):
    corrections = {}
    for side, (begin, length) in contacts.items():
        indices = range(begin + 1, begin + length)
        # Conserva el punto de apoyo en el mundo durante el turno de esa bota.
        planted = [shots[i % SAMPLES]["toes"][side] + travel * (i / SAMPLES) for i in indices]
        anchor = sum(planted, Vector()) / len(planted)
        for i, point in zip(indices, planted):
            pos = i % SAMPLES
            delta = anchor - point
            delta.z = -shots[pos]["soles"][side]
            if pos in corrections:
                raise RuntimeError("Se solapan los apoyos del ciclo de carrera.")
            corrections[pos] = delta

    ordered = sorted(corrections)
    for i, start in enumerate(ordered):
        finish = ordered[(i + 1) % len(ordered)]
        length = (finish - start) % SAMPLES
        for step in range(1, length):
            weight = step / length
            weight = weight * weight * (3 - 2 * weight)
            corrections[(start + step) % SAMPLES] = corrections[start].lerp(corrections[finish], weight)
    for i in range(SAMPLES):
        corrections[i].z = max(corrections[i].z, -min(shots[i]["soles"].values()))
    corrections[SAMPLES] = corrections[0].copy()
    return corrections


def knee_flex(points, names):
    thigh, knee, foot = (points[name].translation for name in names)
    return 180 - degrees((thigh - knee).angle(foot - knee))


def build(capture):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    source_path = ROOT / "Carrera_Mixamo.fbx"
    source, source_objects = load_rig(source_path)
    action = source.animation_data.action
    start, end = action.frame_range
    duration = (end - start) * scene.render.fps_base / scene.render.fps
    if not (.35 <= duration <= 1.5):
        raise RuntimeError("El FBX no contiene un único ciclo corto de carrera.")
    target, _ = load_rig(ROOT / "Civil_Cazadora.fbx")
    neutral = next(a for a in bpy.data.actions if a.name == target.name + "|0_T-Pose")
    use(target, neutral)
    scene.frame_set(1)
    reference = {bone.name: world(target, bone.name) for bone in target.pose.bones}
    target.animation_data.action = None
    for obj in scene.objects:
        if obj.type == "MESH" and obj.data.shape_keys:
            obj.data.shape_keys.animation_data_clear()
    if capture:
        from fit_cc5_clothes import fit_layers
        fit_layers(scene, target)
    else:
        align_imported_meshes(target)

    named, segments = map_rigs()
    origin = {bone.name: source.matrix_world @ bone.bone.matrix_local for bone in source.pose.bones}
    targets = sorted(named, key=lambda name: len(target.pose.bones[name].parent_recursive))
    offsets = {}
    for name in targets:
        base = reference[name].to_quaternion()
        mapped = named[name]
        if name in segments:
            child = segments[name]
            # Copia la dirección anatómica incluso cuando ambos FBX usan ejes de hueso distintos.
            source_axis = origin[named[child]].translation - origin[mapped].translation
            target_axis = reference[child].translation - reference[name].translation
            base = target_axis.rotation_difference(source_axis) @ base
        offsets[name] = origin[mapped].to_quaternion().inverted() @ base

    hip = BONE + "Hip"
    source_hip = named[hip]
    leg_names = {side: tuple(BONE + side + "_" + bone for bone in LEG_SEGMENTS) for side in SIDES}
    source_legs = {side: tuple(named[name] for name in bones) for side, bones in leg_names.items()}

    def leg_length(points, names):
        thigh, knee, foot = (points[name].translation for name in names)
        return (thigh - knee).length + (knee - foot).length

    scale = sum(leg_length(reference, leg_names[side]) / leg_length(origin, source_legs[side])
                for side in SIDES) / len(SIDES)
    poses = []
    for i in range(SAMPLES + 1):
        frame = start + (end - start) * i / SAMPLES
        scene.frame_set(floor(frame), subframe=frame - floor(frame))
        poses.append({name: world(source, name) for name in named.values()})
    advance = poses[-1][source_hip].translation - poses[0][source_hip].translation
    advance.z = 0
    travel = FORWARD * advance.dot(FORWARD) * scale
    if travel.dot(FORWARD) < .8:
        raise RuntimeError("Esta calibración requiere la toma Running con su avance original.")
    contacts = {side: contact_window([points[named[BONE + side + "_ToeBase"]].translation for points in poses],
                                     advance, duration) for side in SIDES}

    boot = scene.objects["Boots"]
    depsgraph = bpy.context.evaluated_depsgraph_get()
    evaluated = boot.evaluated_get(depsgraph)
    vertices = [evaluated.matrix_world @ vertex.co for vertex in evaluated.data.vertices]
    boot_indices = {
        side: [i for i, vertex in enumerate(vertices) if vertex.x * sign > 0 and vertex.z < .05]
        for side, sign in (("L", 1), ("R", -1))
    }
    for obj in source_objects:
        obj.hide_render = True
    inverse = target.matrix_world.inverted()
    shots = []
    max_knee_error = 0.0
    max_segment_error = 0.0
    min_source_flex = min_target_flex = 180.0
    for i, source_pose in enumerate(poses):
        for name in targets:
            matrix = world(target, name)
            position = matrix.translation
            if name == hip:
                delta = source_pose[source_hip].translation - origin[source_hip].translation
                position = reference[hip].translation + delta * scale - travel * (i / SAMPLES)
            rotation = source_pose[named[name]].to_quaternion() @ offsets[name]
            target.pose.bones[name].matrix = inverse @ Matrix.LocRotScale(position, rotation, matrix.to_scale())
            bpy.context.view_layer.update()
        result = {bone.name: world(target, bone.name) for bone in target.pose.bones}
        toes = {side: result[BONE + side + "_ToeBase"].translation for side in SIDES}
        evaluated = boot.evaluated_get(depsgraph)
        soles = {side: min((evaluated.matrix_world @ evaluated.data.vertices[index].co).z for index in indices)
                 for side, indices in boot_indices.items()}
        shots.append({"bones": result, "toes": toes, "soles": soles})
        source_knees = [knee_flex(source_pose, source_legs[side]) for side in SIDES]
        target_knees = [knee_flex(result, leg_names[side]) for side in SIDES]
        min_source_flex = min(min_source_flex, max(source_knees))
        min_target_flex = min(min_target_flex, max(target_knees))
        max_knee_error = max(max_knee_error, *(abs(a - b) for a, b in zip(source_knees, target_knees)))
        for name, child in segments.items():
            source_direction = source_pose[named[child]].translation - source_pose[named[name]].translation
            target_direction = result[child].translation - result[name].translation
            max_segment_error = max(max_segment_error, degrees(source_direction.angle(target_direction, 0)))

    corrections = fit_supports(shots, contacts, travel)
    candidates = []
    for side, (begin, count) in contacts.items():
        displaced = [shots[i % SAMPLES]["toes"][side] + corrections[i % SAMPLES] + travel * (i / SAMPLES)
                     for i in range(begin + 1, begin + count)]
        candidates.append(max((point - displaced[0]).xy.length for point in displaced))
    max_slide = max(candidates)
    max_hip_correction = max(correction.length for correction in corrections.values())
    if max_knee_error > .5 or max_segment_error > .5 or max_slide > .003 or max_hip_correction > .18:
        raise RuntimeError(f"Retarget fuera de tolerancia: rodilla {max_knee_error:.2f}°, dirección {max_segment_error:.2f}°, "
                           f"apoyo {max_slide * 100:.2f} cm, ajuste de cadera {max_hip_correction * 100:.1f} cm.")

    names = list(reference)
    raw = {
        "version": 1,
        "sourceSha256": sha256(source_path.read_bytes()).hexdigest(),
        "bones": names,
        "bindPositions": [unity_vector(reference[name].translation) for name in names],
        "strideDistance": travel.length,
        "sprintPhase": contacts["L"][0] / SAMPLES,
        "sprint": {"frameCount": SAMPLES + 1, "duration": duration, "rotations": [], "hipOffsets": []},
    }
    for side, label in (("L", "leftContact"), ("R", "rightContact")):
        begin, count = contacts[side]
        raw[label] = {"x": ((begin + 1) % SAMPLES) / SAMPLES, "y": (count - 2) / SAMPLES}
    for i, shot in enumerate(shots):
        result = shot["bones"]
        raw["sprint"]["rotations"].extend(
            unity_delta((result[name].to_quaternion() @ reference[name].to_quaternion().inverted()).normalized())
            for name in names)
        raw["sprint"]["hipOffsets"].append(unity_vector(result[hip].translation - reference[hip].translation + corrections[i]))
    path = ROOT / "Civil_CC5_Mixamo_Poses.json"
    path.write_text(json.dumps(raw, separators=(",", ":")), encoding="utf-8")
    print(f"{path.name}: {SAMPLES + 1} muestras, {duration:.3f} s, {travel.length:.3f} m por ciclo.")
    print(f"Rodilla flexionada mín. {min_source_flex:.2f}° fuente / {min_target_flex:.2f}° CC5. "
          f"Error articular máximo {max_knee_error:.3f}°. Dirección máxima {max_segment_error:.3f}°.")
    print(f"Apoyos {contacts}, arrastre horizontal horneado {max_slide * 100:.3f} cm. "
          f"Corrección de cadera máxima {max_hip_correction * 100:.2f} cm.")
    if capture:
        preview(scene, target, shots, corrections, targets)


def preview(scene, target, shots, corrections, targets):
    data = bpy.data.cameras.new("Transferencia Running")
    data.type = "ORTHO"
    data.ortho_scale = 2.13
    camera = bpy.data.objects.new("Transferencia Running", data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x, scene.render.resolution_y = 320, 360
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "SINGLE"
    scene.display.shading.single_color = (.47, .53, .63)
    scene.display.shading.show_shadows = True
    out = ROOT / "Capturas~"
    out.mkdir(exist_ok=True)
    inverse = target.matrix_world.inverted()
    for obj in scene.objects:
        if obj.name in {"CC_Base_EyeOcclusion", "CC_Base_TearLine"}:
            obj.hide_render = True
    for i in (1, 8, 15, 21, 29, 36):
        for name in targets:
            matrix = shots[i]["bones"][name].copy()
            matrix.translation += corrections[i]
            target.pose.bones[name].matrix = inverse @ matrix
            bpy.context.view_layer.update()
        for angle, position in enumerate(((4.1, -.35, 1.1), (2.8, -3.8, 1.25))):
            camera.location = position
            camera.rotation_euler = (Vector((0, 0, .9)) - camera.location).to_track_quat("-Z", "Y").to_euler()
            scene.render.filepath = str(out / f"cc5_running_fbx_{angle}_{i:02d}.png")
            bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    build(getenv("ALARMA_CC5_CAPTURAS") == "1")
