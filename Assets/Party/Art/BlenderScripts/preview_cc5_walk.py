"""Reimport the real CC5 FBX and render a frame of its bundled walk cycle."""

import csv
import math
from pathlib import Path

import bpy
from mathutils import Matrix, Vector


def point_at(obj, point):
    obj.rotation_euler = (point - obj.location).to_track_quat("-Z", "Y").to_euler()


def area(name, position, point, color, energy, size):
    data = bpy.data.lights.new(name, "AREA")
    data.energy, data.color, data.shape, data.size = energy, color, "DISK", size
    light = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(light)
    light.location = position
    point_at(light, point)


def material_for(row, directory):
    material = bpy.data.materials.new(row["material"])
    material.use_nodes = True
    tree = material.node_tree
    bsdf = tree.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = .65

    def texture(channel, linear=False):
        if not row[channel]:
            return None
        node = tree.nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(str(directory / row[channel]), check_existing=True)
        if linear:
            node.image.colorspace_settings.name = "Non-Color"
        return node

    base = texture("base")
    if base:
        tree.links.new(base.outputs["Color"], bsdf.inputs["Base Color"])
        if row["cutout"] == "1":
            tree.links.new(base.outputs["Alpha"], bsdf.inputs["Alpha"])
    normal = texture("normal", True)
    if normal:
        bump = tree.nodes.new("ShaderNodeNormalMap")
        tree.links.new(normal.outputs["Color"], bump.inputs["Color"])
        tree.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    packed = texture("metal_smooth", True)
    if packed:
        split = tree.nodes.new("ShaderNodeSeparateColor")
        invert = tree.nodes.new("ShaderNodeMath")
        invert.operation = "SUBTRACT"
        invert.inputs[0].default_value = 1.0
        tree.links.new(packed.outputs["Color"], split.inputs["Color"])
        tree.links.new(split.outputs["Red"], bsdf.inputs["Metallic"])
        tree.links.new(packed.outputs["Alpha"], invert.inputs[1])
        tree.links.new(invert.outputs[0], bsdf.inputs["Roughness"])
    return material


def preview():
    project = Path(__file__).resolve().parents[4]
    folder = project / "Assets/Party/Generated/CC5Review"
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(folder / "Civil_Cazadora.fbx"), use_anim=True, use_image_search=False)
    rig = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    prefix = rig.animation_data.action.name.split("|", 1)[0] + "|"
    actions = [item for item in bpy.data.actions if item.name.startswith(prefix)]
    print("Tomas FBX:", [(item.name, tuple(item.frame_range)) for item in actions], flush=True)
    action = max(actions, key=lambda item: item.frame_range[1] - item.frame_range[0])
    first, last = action.frame_range
    if last - first < 15:
        raise ValueError("El FBX no contiene la toma animada de marcha.")
    rig.animation_data.action = action
    rig.animation_data.action_slot = action.slots[0]
    # El preset Unity guarda la pose de enlace en ejes distintos de la malla.
    # Blender necesita convertir ese espacio antes de evaluar los modificadores.
    rest = rig.matrix_world @ rig.data.bones["CC_Base_Head"].head_local
    if abs(rest.y) > abs(rest.z):
        correction = Matrix.Rotation(math.pi / 2, 4, "X")
        for model in bpy.context.scene.objects:
            if model.type == "MESH" and any(mod.type == "ARMATURE" and mod.object == rig for mod in model.modifiers):
                model.matrix_world = correction @ model.matrix_world
    print(f"FBX {action.name}, frames {first:g}–{last:g}, {len(rig.data.bones)} bones")
    files = folder / "Pbr.tsv"
    with files.open(encoding="utf-8") as stream:
        rows = {row["material"].lower(): row for row in csv.DictReader(stream, delimiter="\t")}
    materials = {}
    for model in bpy.context.scene.objects:
        if model.name in {"CC_Base_EyeOcclusion", "CC_Base_TearLine"}:
            model.hide_render = True
        if model.type != "MESH":
            continue
        for slot in model.material_slots:
            if slot.material is None:
                continue
            key = slot.material.name.lower().replace("std_cornea", "std_eye")
            if key in rows:
                if key not in materials:
                    materials[key] = material_for(rows[key], folder)
                slot.material = materials[key]

    scene = bpy.context.scene
    scene.frame_set(round(first + min((last - first) * .24, 19)))
    bones = rig.pose.bones
    feet = (bones["CC_Base_R_Foot"].head + bones["CC_Base_L_Foot"].head) * .5
    toe = (bones["CC_Base_R_ToeBase"].head + bones["CC_Base_L_ToeBase"].head) * .5
    foot_world = rig.matrix_world @ feet
    forward = (rig.matrix_world @ toe) - foot_world
    forward.z = 0
    forward.normalize()
    side = forward.cross(Vector((0, 0, 1)))
    head_world = rig.matrix_world @ bones["CC_Base_Head"].head
    height = head_world.z - foot_world.z
    print(f"Altura pie–cabeza {height:.3f} m; mirada {tuple(forward)}")
    focus = Vector((head_world.x, head_world.y, foot_world.z + height * .49))
    ground_position = Vector((foot_world.x, foot_world.y, foot_world.z - .115))
    bpy.ops.mesh.primitive_plane_add(size=200, location=ground_position)
    backdrop = bpy.data.materials.new("Studio graphite")
    backdrop.diffuse_color = (.115, .155, .17, 1)
    bpy.context.object.data.materials.append(backdrop)
    camera_data = bpy.data.cameras.new("Walk")
    camera_data.lens = 62
    camera = bpy.data.objects.new("Walk", camera_data)
    bpy.context.collection.objects.link(camera)
    camera.location = focus + forward * (3.85 * height / 1.5) + side * (.94 * height / 1.5) + Vector((0, 0, .25))
    point_at(camera, focus)
    scene.camera = camera
    area("Key", focus + 2.3 * forward - 1.6 * side + Vector((0, 0, 1.8)), focus, (1, .90, .79), 295, 3)
    area("Fill", focus + 1.6 * forward + 2.2 * side + Vector((0, 0, 1.0)), focus, (.69, .82, 1), 165, 2.4)
    area("Rim", focus - 2 * forward + Vector((0, 0, 1.75)), focus, (.83, .92, 1), 315, 2.1)
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs["Color"].default_value = (.24, .29, .34, 1)
    scene.world.node_tree.nodes["Background"].inputs["Strength"].default_value = .32
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 12
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 840
    scene.render.resolution_y = 1024
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    output = folder / "Capturas~"
    output.mkdir(exist_ok=True)
    scene.render.filepath = str(output / "civil_cc5_marcha_blender.png")
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    preview()
