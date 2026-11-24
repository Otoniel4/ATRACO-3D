"""Comprueba los rigs del elenco y los utensilios reimportados. Ejecutar en Blender en segundo plano."""
import json
import math
import re
from pathlib import Path

import bpy
from mathutils import Vector


ROOT = Path(__file__).resolve().parents[5]
ASSETS = ROOT / "Assets/Party/Art"
KITCHEN = ASSETS / "City/Shops/RestaurantInteriors"
FORWARD = Vector((0, -1, 0))
UP = Vector((0, 0, 1))


def read_models(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return bpy.context.scene.objects


def world_point(rig, bone):
    return rig.matrix_world @ bone.head


def bone_matrix(rig, bone):
    return rig.matrix_world @ bone.matrix


def aim(rig, bone, direction, toward):
    matrix = bone_matrix(rig, bone)
    start = world_point(rig, bone)
    rotation = direction.normalized().rotation_difference(toward.normalized()).to_matrix().to_4x4()
    after = rotation @ matrix
    after.translation = start
    bone.matrix = rig.matrix_world.inverted() @ after
    bpy.context.view_layer.update()


def place_bone(rig, bone, point):
    matrix = bone_matrix(rig, bone)
    matrix.translation = point
    bone.matrix = rig.matrix_world.inverted() @ matrix
    bpy.context.view_layer.update()


def seat_variant(rig, height):
    bones = rig.pose.bones
    hip = bones["Hips"]
    # Se desplazan juntas las ramas de torso y muslos, como en la raíz visual de Unity.
    values = [(hip, bones["UpperLeg." + side], bones["LowerLeg." + side], bones["Foot." + side])
              for side in ("L", "R")]
    before = [(world_point(rig, thigh) - world_point(rig, hip),
               (world_point(rig, knee) - world_point(rig, thigh)).length,
               (world_point(rig, foot) - world_point(rig, knee)).length, world_point(rig, foot).z)
              for hip, thigh, knee, foot in values]
    rig.matrix_world.translation += Vector((0, 0, height + .10)) - world_point(rig, hip)
    bpy.context.view_layer.update()
    for (hip, thigh, knee, foot), (seam, a, b, ankle) in zip(values, before):
        assert ((world_point(rig, thigh) - world_point(rig, hip)) - seam).length < .0001
        offset = max(-.16, min(.16, seam.x))
        target = Vector((offset, -.34, .1 + min(.15, max(.035, ankle))))
        start = world_point(rig, thigh)
        delta = target - start
        axis = delta.normalized()
        length = max(abs(a-b) + .001, min(delta.length, a+b-.001))
        along = (a*a - b*b + length*length) / (2*length)
        bend = math.sqrt(max(0, a*a - along*along))
        inside = FORWARD - axis * FORWARD.dot(axis)
        desired = start + axis * along + inside.normalized() * bend
        local_shin = bone_matrix(rig, knee).to_3x3().inverted() @ (world_point(rig, foot) - world_point(rig, knee))
        aim(rig, thigh, world_point(rig, knee) - start, desired - start)
        place_bone(rig, knee, desired)
        shin_direction = bone_matrix(rig, knee).to_3x3() @ local_shin
        aim(rig, knee, shin_direction, start + axis * length - world_point(rig, knee))
        place_bone(rig, foot, start + axis * length)
        assert abs((world_point(rig, knee) - world_point(rig, thigh)).length - a) < .0003
        measured = (world_point(rig, foot) - world_point(rig, knee)).length
        assert abs(measured - b) < .0003, (rig.name, height, foot.name, foot.parent.name, b, measured)
        assert (world_point(rig, foot) - target).length < .07, (rig.name, height, target, world_point(rig, foot))
        assert world_point(rig, foot).x * seam.x > 0, (rig.name, foot.name, "los pies se cruzan")
        assert -world_point(rig, knee).y < .59, (rig.name, height, "la rodilla invade el lado opuesto de la mesa")
    evaluated = bpy.context.evaluated_depsgraph_get()
    for mesh in (obj for obj in bpy.context.scene.objects if any(mod.type == "ARMATURE" and mod.object == rig for mod in obj.modifiers)):
        skin = mesh.evaluated_get(evaluated)
        skin_points = [skin.matrix_world @ vertex.co for vertex in skin.data.vertices]
        maximum = max(-point.y for point in skin_points if .08 < point.z < height + .17)
        assert maximum < .74, (rig.name, height, maximum, "la malla de las piernas invade la plaza enfrentada")


count = 0
for path in sorted((ASSETS / "Characters/Cast").glob("NPC*.fbx")):
    if int(path.name[3:5]) > 10:
        continue
    for height in (.46, .65):
        rig = next(obj for obj in read_models(path) if obj.type == "ARMATURE")
        seat_variant(rig, height)
        count += 1
assert count == 20
print("SEATS_PASSED", count, "poses sobre FBX del elenco")

def bound(nodes):
    vertices = [obj.matrix_world @ Vector(corner) for obj in nodes if obj.type == "MESH" for corner in obj.bound_box]
    return [min(v[i] for v in vertices) for i in range(3)], [max(v[i] for v in vertices) for i in range(3)]


palette = set()
for manifest in ("interiors.json", "kitchen_materials.json"):
    palette.update(entry["name"] for entry in json.loads((KITCHEN / manifest).read_text(encoding="utf8"))["materials"])
for name in ("EspatulaCocina", "PanoMesa", "BandejaDespacho", "MaquinaCafeServicio", "VasoPreparacion"):
    nodes = read_models(KITCHEN / (name + ".fbx"))
    lo, hi = bound(nodes)
    assert -0.001 <= lo[2] < .002 and .01 < hi[2] < .6
    assert all(re.sub(r"\.\d+$", "", mat.name) in palette
               for obj in nodes if obj.type == "MESH" for mat in obj.data.materials)
    if name == "MaquinaCafeServicio":
        nozzle = next(obj for obj in nodes if obj.name.startswith("SalidaDeCafe"))
        stream = next(obj for obj in nodes if obj.name.startswith("ChorroDeCafe"))
        assert abs(nozzle.location.y - stream.location.y) < .001
        assert abs(bound([nozzle])[0][2] - bound([stream])[1][2]) < .005
    print(name, [round(b-a, 3) for a,b in zip(lo, hi)])
print("KITCHEN_TOOLS_PASSED", 5)
