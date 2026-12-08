"""Ajusta las capas traseras del CC5 con perfiles en el espacio de la pose de enlace."""
from math import pi
from pathlib import Path
import json
import sys

import bpy
from mathutils import Matrix, Vector


sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_cc5_player_locomotion import ROOT, BONE, use


REAR = [.05, .105]
LAYERS = (
    {"name": "Punk_Leather_Jacket", "offsetZ": -.017, "height": [1.18, 1.38, 1.52, 1.60], "side": [.26, .39]},
    {"name": "Tank_top", "offsetZ": .031, "height": [1.085, 1.23, 1.53, 1.61], "side": []},
    {"name": "CC_Base_Body", "offsetZ": .053, "height": [1.31, 1.38, 1.53, 1.602], "side": [.106, .166, .42, .58]},
)


def smooth(start, end, value):
    t = min(1.0, max(0.0, (value - start) / (end - start)))
    return t * t * (3.0 - 2.0 * t)


def clearance(layer, p):
    height = layer["height"]
    side = layer["side"]
    weight = smooth(*REAR, p.y) * smooth(*height[:2], p.z) * (1 - smooth(*height[2:], p.z))
    if side:
        weight *= 1 - smooth(*side[-2:], abs(p.x))
    if len(side) == 4:
        weight *= smooth(*side[:2], abs(p.x))
    # La espalda apunta a +Y en Blender y a -Z después de importar en Unity.
    return -layer["offsetZ"] * weight


def evaluated_points(obj):
    evaluated = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    return [evaluated.matrix_world @ vertex.co for vertex in evaluated.data.vertices]


def edit_layer(obj, layer):
    mesh = obj.data
    keys = mesh.shape_keys
    basis = keys.reference_key.data if keys else mesh.vertices
    reference = evaluated_points(obj)
    source = [vertex.co.copy() for vertex in basis]
    indices = [i for i, position in enumerate(reference) if abs(clearance(layer, position)) > .00025]
    # Mide cómo transforma el Armature cada vértice para devolver el ajuste a la malla de enlace.
    columns = []
    for axis in range(3):
        shift = Vector(tuple(float(i == axis) for i in range(3)))
        for i in indices:
            basis[i].co = source[i] + shift
        mesh.update()
        bpy.context.view_layer.update()
        shifted = evaluated_points(obj)
        columns.append([shifted[i] - reference[i] for i in indices])
    for i in indices:
        basis[i].co = source[i]
    for sample, i in enumerate(indices):
        frame = Matrix([column[sample] for column in columns]).transposed()
        outward = Vector((0, clearance(layer, reference[i]), 0))
        delta = frame.inverted_safe() @ outward
        if keys:
            for key in keys.key_blocks:
                key.data[i].co += delta
        else:
            basis[i].co += delta
    mesh.update()
    bpy.context.view_layer.update()
    return reference, indices


def fit_layers(scene, rig):
    rest_head = rig.matrix_world @ rig.data.bones[BONE + "Head"].head_local
    if abs(rest_head.y) > abs(rest_head.z):
        turn = Matrix.Rotation(pi / 2, 4, "X")
        for obj in scene.objects:
            if obj.type == "MESH" and any(mod.type == "ARMATURE" and mod.object == rig for mod in obj.modifiers):
                obj.matrix_world = turn @ obj.matrix_world

    for layer in LAYERS:
        name = layer["name"]
        obj = scene.objects[name]
        reference, indices = edit_layer(obj, layer)
        final = evaluated_points(obj)
        error = max(abs(final[i].y - reference[i].y - clearance(layer, reference[i])) for i in indices)
        if error > .0001:
            raise ValueError(f"El ajuste de {name} difiere en {error * 1000:.2f} mm.")
        print(name, len(indices), "vértices ajustados",
              round(1000 * max((final[i] - reference[i]).length for i in indices), 2), "mm máximo", flush=True)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(ROOT / "Civil_Cazadora.fbx"), use_anim=True, use_image_search=False)
    scene = bpy.context.scene
    rig = next(obj for obj in scene.objects if obj.type == "ARMATURE")
    calibration = next(action for action in bpy.data.actions if action.name == rig.name + "|0_T-Pose")
    use(rig, calibration)
    scene.frame_set(1)
    for obj in scene.objects:
        if obj.type == "MESH" and obj.data.shape_keys:
            obj.data.shape_keys.animation_data_clear()
    fit_layers(scene, rig)
    (ROOT / "Civil_CC5_Prendas.json").write_text(
        json.dumps({"version": 2, "rear": REAR, "layers": LAYERS}, separators=(",", ":")), encoding="utf-8")


if __name__ == "__main__":
    build()
