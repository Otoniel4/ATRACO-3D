"""Muestrea la marcha de Quaternius y la carrera de Mixamo sin reexportar las mallas.

La marcha es `Caminata_Mixamo.fbx` si Alain la descargó (Generated/CC5Review, fuera de Git); si no, `Walk_Formal_Loop` de UAL.
"""

import json
import sys
from math import floor
from pathlib import Path

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_cc5_player_locomotion import ROOT, unity_delta, unity_vector, use

OUTPUT = ROOT.parents[1] / "Art" / "Characters" / "Locomotion"
UAL_SOURCE = (ROOT.parents[1] / "Art" / "ThirdParty~" / "Quaternius_UAL"
              / "Universal Animation Library[Standard]" / "Unity" / "UAL1_Standard.fbx")
FORWARD = Vector((0, -1, 0))


def humanoid_map(mixamo):
    pairs = {
        "Hips": ("pelvis", "Hips"), "Spine": ("spine_01", "Spine"),
        "Chest": ("spine_02", "Spine1"), "UpperChest": ("spine_03", "Spine2"),
        "Neck": ("neck_01", "Neck"), "Head": ("Head", "Head")
    }
    children = {"Hips": "Spine", "Spine": "Chest", "Chest": "UpperChest", "UpperChest": "Neck", "Neck": "Head"}
    limbs = {
        "Shoulder": ("clavicle", "Shoulder"), "UpperArm": ("upperarm", "Arm"),
        "LowerArm": ("lowerarm", "ForeArm"), "Hand": ("hand", "Hand"),
        "UpperLeg": ("thigh", "UpLeg"), "LowerLeg": ("calf", "Leg"),
        "Foot": ("foot", "Foot"), "Toes": ("ball", "ToeBase")
    }
    for side in ("Left", "Right"):
        suffix = "_" + side[0].lower()
        for name, (ual, mix) in limbs.items():
            pairs[side + name] = (ual + suffix, side + mix)
        for name, child in (("Shoulder", "UpperArm"), ("UpperArm", "LowerArm"), ("LowerArm", "Hand"),
                            ("Hand", "MiddleProximal"), ("UpperLeg", "LowerLeg"), ("LowerLeg", "Foot"), ("Foot", "Toes")):
            children[side + name] = side + child
        for finger in ("Thumb", "Index", "Middle", "Ring", "Little"):
            ual = "pinky" if finger == "Little" else finger.lower()
            mix = "Pinky" if finger == "Little" else finger
            for i, joint in enumerate(("Proximal", "Intermediate", "Distal"), 1):
                pairs[side + finger + joint] = (f"{ual}_{i:02}{suffix}", f"{side}Hand{mix}{i}")
            children[side + finger + "Proximal"] = side + finger + "Intermediate"
            children[side + finger + "Intermediate"] = side + finger + "Distal"
    return {key: ("mixamorig:" + pair[1] if mixamo else pair[0]) for key, pair in pairs.items()}, children


def sample_source(path, takes, mixamo):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path), use_image_search=False)
    rig, = [obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE"]
    scene = bpy.context.scene
    names, children = humanoid_map(mixamo)
    origin = {key: rig.matrix_world @ rig.data.bones[name].matrix_local for key, name in names.items()}
    axes = [unity_vector((origin[children[bone]].translation - origin[bone].translation).normalized()
                         if bone in children else Vector()) for bone in names]

    clips = {}
    for kind, take in takes.items():
        action = rig.animation_data.action if take is None else next(a for a in bpy.data.actions if a.name.endswith("|" + take))
        use(rig, action)
        start, end = action.frame_range
        duration = (end - start) * scene.render.fps_base / scene.render.fps
        steps = max(12, round(duration * 60))
        poses = []
        for index in range(steps + 1):
            time = start + (end - start) * index / steps
            scene.frame_set(floor(time), subframe=time - floor(time))
            poses.append({key: rig.matrix_world @ rig.pose.bones[name].matrix for key, name in names.items()})

        hips = [pose["Hips"].translation for pose in poses]
        travel = hips[-1] - hips[0]
        travel.z = 0
        advance = travel.dot(FORWARD)
        steps_forward = [(pose["LeftFoot"].translation - pose["Hips"].translation).dot(FORWARD) for pose in poses]
        stride_span = max(steps_forward) - min(steps_forward)
        if kind != "idle" and stride_span < .24:
            raise ValueError(f"{kind}: paso demasiado corto ({stride_span:.3f} m)")
        stride = advance if kind == "sprint" and advance > .6 else 2 * stride_span
        if kind == "sprint" and stride <= .6:
            raise ValueError("La carrera original de Mixamo no contiene una zancada completa")
        leg_lengths = [(origin[side + "UpperLeg"].translation - origin[side + "LowerLeg"].translation).length
                       + (origin[side + "LowerLeg"].translation - origin[side + "Foot"].translation).length
                       for side in ("Left", "Right")]
        hip_reference = origin["Hips"].translation.copy()
        hip_reference.x, hip_reference.y = hips[0].xy
        hips_local = [unity_vector(pos - hip_reference - travel * (index / steps)) for index, pos in enumerate(hips)]
        rotations = []
        for pose in poses:
            rotations.extend(unity_delta((pose[bone].to_quaternion() @ origin[bone].to_quaternion().inverted()).normalized())
                             for bone in names)
        # Cierra el ciclo en el mismo fotograma para eliminar el salto numérico.
        hips_local[-1] = hips_local[0]
        rotations[-len(names):] = rotations[:len(names)]
        clips[kind] = dict(frameCount=steps + 1, duration=duration, stride=stride, legLength=sum(leg_lengths) / 2,
                           axes=axes, hipOffsets=hips_local, rotations=rotations)
        print(f"{kind}: {steps + 1} muestras, {stride_span:.3f} m de recorrido de pie, {stride:.3f} m por ciclo")
    return list(names), children, clips


if __name__ == "__main__":
    bones, children, motions = sample_source(UAL_SOURCE, {"idle": "Idle_Loop", "walk": "Walk_Formal_Loop"}, False)
    # Caminata realista de Mixamo (la descarga Alain; fuera de Git): si está, reemplaza la marcha de la biblioteca UAL.
    mixamo_walk = ROOT / "Caminata_Mixamo.fbx"
    if mixamo_walk.exists():
        walking_bones, _, walking = sample_source(mixamo_walk, {"walk": None}, True)
        if walking_bones != bones:
            raise ValueError("La caminata y el reposo deben compartir el orden de huesos Humanoid")
        motions["walk"] = walking["walk"]
        # Captura completa: Unity la usa tal cual (sin enderezar torso ni rehacer el balanceo de brazos).
        motions["walk"]["capture"] = True
        print("walk: Mixamo (" + mixamo_walk.name + ")")
    mixamo_run = ROOT / "Carrera_Mixamo.fbx"
    if mixamo_run.exists():
        running_bones, _, running = sample_source(mixamo_run, {"sprint": None}, True)
    else:
        # El FBX de Mixamo no está en Git: se conserva la carrera ya muestreada en el JSON.
        previous = json.loads((OUTPUT / "LocomocionHumanoid.json").read_text(encoding="utf-8"))
        running_bones, running = previous["bones"], {"sprint": previous["sprint"]}
        print("sprint: se conserva la del JSON (falta " + mixamo_run.name + ")")
    if running_bones != bones:
        raise ValueError("La marcha y la carrera deben compartir el orden de huesos Humanoid")
    document = dict(version=1, bones=bones, children=[children.get(bone, "") for bone in bones], **motions, **running)
    (OUTPUT / "LocomocionHumanoid.json").write_text(json.dumps(document, separators=(",", ":")), encoding="utf-8")
