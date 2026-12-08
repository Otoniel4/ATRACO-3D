"""Prepara avatares de Microsoft Rocketbox (MIT) para Unity: pose T, jerarquía Humanoid y mapas PNG de 1024.

Uso:
  blender -b --factory-startup -P prepare_rocketbox_cast.py -- <origen> <destino> [Avatar ...]

<origen>/<Avatar>/ contiene el FBX de Export/ y los TGA de Textures/ del repositorio oficial
(github.com/microsoft/Microsoft-Rocketbox). <destino>/<Avatar>/ recibe <Avatar>.fbx y <parte>_color.png /
<parte>_normal.png, con parte = body, head, opacity, equipment o pistol.
"""

from pathlib import Path
import re
import sys

import bpy
from mathutils import Vector

TEXTURE_SIZE = 1024
PARTS = ("body", "head", "opacity", "equipment", "pistol")


def load_model(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path), use_image_search=False)
    rig, = (obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    mesh, = (obj for obj in bpy.context.scene.objects if obj.type == "MESH")
    return rig, mesh


def part_of(material_name):
    # El policía 03 trae «equpiment»: se corrige para que Unity reconozca la parte.
    raw = material_name.split("_")[-1].lower().replace("equpiment", "equipment")
    if raw not in PARTS:
        raise ValueError(f"Material desconocido: {material_name}")
    return raw


def normalize(rig, mesh):
    rig.animation_data_clear()
    mesh.animation_data_clear()
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for side in ("L", "R"):
        bones = rig.data.edit_bones
        bones[f"Bip01 {side} Thigh"].parent = bones["Bip01 Pelvis"]
        bones[f"Bip01 {side} Clavicle"].parent = bones["Bip01 Spine2"]
    bpy.ops.object.mode_set(mode="POSE")
    for side, direction in (("L", Vector((1, 0, 0))), ("R", Vector((-1, 0, 0)))):
        along_arm = (rig.matrix_world.inverted().to_3x3() @ direction).normalized()
        for name, end in (("UpperArm", "Forearm"), ("Forearm", "Hand")):
            bone = rig.pose.bones[f"Bip01 {side} {name}"]
            child = rig.pose.bones[f"Bip01 {side} {end}"]
            correction = (child.head - bone.head).rotation_difference(along_arm)
            moved = correction.to_matrix().to_4x4() @ bone.matrix
            moved.translation = bone.head
            bone.matrix = moved
            bpy.context.view_layer.update()

    # Guarda la piel en la nueva pose de enlace conservando UV, materiales y pesos.
    evaluated = mesh.evaluated_get(bpy.context.evaluated_depsgraph_get())
    posed = evaluated.to_mesh()
    points = [vertex.co.copy() for vertex in posed.vertices]
    evaluated.to_mesh_clear()
    for vertex, point in zip(mesh.data.vertices, points, strict=True):
        vertex.co = point
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")


def convert_textures(source, target, prefix, parts):
    target.mkdir(parents=True, exist_ok=True)
    for part in parts:
        for kind in ("color", "normal"):
            names = [f"{prefix}_{part}_{kind}.tga"] + ([f"{prefix}_equpiment_{kind}.tga"] if part == "equipment" else [])
            found = next((source / name for name in names if (source / name).exists()), None)
            if found is None:
                if part == "opacity" and kind == "normal":
                    continue
                raise FileNotFoundError(f"Falta {names[0]} en {source}")
            image = bpy.data.images.load(str(found))
            image.scale(TEXTURE_SIZE, TEXTURE_SIZE)
            image.filepath_raw = str(target / f"{part}_{kind}.png")
            image.file_format = "PNG"
            image.save()
            bpy.data.images.remove(image)


def prepare(source_dir, target_dir, avatar):
    rig, mesh = load_model(source_dir / f"{avatar}.fbx")
    counts = (len(rig.data.bones), len(mesh.data.vertices), len(mesh.data.polygons), len(mesh.material_slots))
    prefix = re.match(r"([mf]\d+)_", mesh.material_slots[0].material.name).group(1)
    parts = []
    for slot in mesh.material_slots:
        part = part_of(slot.material.name)
        parts.append(part)
        slot.material.name = f"{prefix}_{part}"
        nodes = slot.material.node_tree.nodes
        for node in list(nodes):
            if node.type == "TEX_IMAGE":
                nodes.remove(node)
    normalize(rig, mesh)
    target_dir.mkdir(parents=True, exist_ok=True)
    target = target_dir / f"{avatar}.fbx"
    bpy.ops.export_scene.fbx(filepath=str(target), object_types={"ARMATURE", "MESH"},
                             add_leaf_bones=False, bake_anim=False)
    convert_textures(source_dir, target_dir, prefix, parts)

    rig, mesh = load_model(target)
    if counts != (len(rig.data.bones), len(mesh.data.vertices), len(mesh.data.polygons), len(mesh.material_slots)):
        raise ValueError(f"El FBX cambió la topología o los huesos de {avatar}")
    for side, sign in (("L", 1), ("R", -1)):
        bones = rig.data.bones
        if bones[f"Bip01 {side} Thigh"].parent != bones["Bip01 Pelvis"]:
            raise ValueError(f"Falta el enlace de la pierna {side} en {avatar}")
        arm, hand = (rig.matrix_world @ bones[f"Bip01 {side} {bone}"].head_local for bone in ("UpperArm", "Hand"))
        if (hand - arm).normalized().dot(Vector((sign, 0, 0))) < .99:
            raise ValueError(f"El brazo {side} de {avatar} no está en T")
    if len(mesh.vertex_groups) < 50 or any(not vertex.groups for vertex in mesh.data.vertices):
        raise ValueError(f"Hay vértices sin pesos en {avatar}")
    mesh.data.calc_loop_triangles()
    print(f"RB {avatar}: {counts[0]} huesos, {len(mesh.data.loop_triangles)} triángulos, "
          f"altura {mesh.dimensions.z:.2f} m, partes {parts}")


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    source_root, destination = Path(args[0]), Path(args[1])
    avatars = args[2:] or sorted(d.name for d in source_root.iterdir() if d.is_dir())
    for avatar in avatars:
        prepare(source_root / avatar, destination / avatar, avatar)
