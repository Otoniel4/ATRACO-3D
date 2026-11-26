"""Malla y clip de vigilancia del guardia activo de Villa Alarma."""
from math import radians
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

ART = Path(__file__).resolve().parent.parent


def smoothstep(edge, end, value):
    t = max(0, min(1, (value - edge) / (end - edge)))
    return t * t * (3 - 2 * t)


def shape_upper_body(rig, mesh):
    # Ensancha el pecho y el cinturón escapular con una transición suave a cintura y cuello.
    transforms = mesh.matrix_world.inverted() @ rig.matrix_world
    to_rig = transforms.inverted()
    trunk = {mesh.vertex_groups[name].index
             for name in ("Body", "Abdomen", "Torso", "Chest", "Shoulder.L", "Shoulder.R")}
    influences = {}
    for tag in (".L", ".R"):
        for name, base, added in (("Shoulder", .21, .20), ("UpperArm", .36, .24), ("LowerArm", .29, .18)):
            group = mesh.vertex_groups.get(name + tag)
            bone = rig.data.bones[name + tag]
            segment = bone.tail_local - bone.head_local
            influences[group.index] = (bone.head_local, segment, base, added, name)
    for vertex in mesh.data.vertices:
        point = to_rig @ vertex.co
        offset = Vector((0, 0, 0))
        trunk_weight = 0
        for group in vertex.groups:
            if group.group in trunk:
                trunk_weight += group.weight
            if group.group not in influences:
                continue
            origin, axis, base, added, name = influences[group.group]
            fraction = (point - origin).dot(axis) / axis.length_squared
            if name == "LowerArm":
                base *= max(0, min(1, (1 - fraction) / .42))
                added *= smoothstep(-.15, .21, fraction) * (1 - smoothstep(.51, .88, fraction))
            if name == "UpperArm":
                added *= 1 - .74 * smoothstep(.37, .82, fraction)
                trunk_weight += .62 * (1 - smoothstep(.06, .56, fraction)) * group.weight
            radial = point - origin - axis * fraction
            offset += radial * ((base + added) * group.weight)
        chest = trunk_weight * smoothstep(.96, 1.28, point.z) * (1 - smoothstep(1.43, 1.54, point.z))
        offset.x += point.x * .30 * chest
        offset.y += (point.y + .038) * .18 * chest * smoothstep(1.22, 1.36, point.z)
        vertex.co = transforms @ (point + offset)
    mesh.data.update()


def along(bone, child, wanted):
    orient = (child.head - bone.head).rotation_difference(wanted - bone.head)
    bone.matrix = Matrix.LocRotScale(bone.head, orient @ bone.matrix.to_quaternion(), bone.matrix.to_scale())
    bpy.context.view_layer.update()


def hand_frame(fingers, normal):
    fingers = fingers.normalized()
    width = normal.cross(fingers).normalized()
    return Matrix((width, fingers.cross(width), fingers)).transposed()


def fold(rig, side, upper_direction, forearm_direction, direction, normal, curl, thumb_close,
         shoulder_forward=0, forearm_twist=0):
    tag = ".L" if side > 0 else ".R"
    bones = rig.pose.bones
    shoulder = bones["Shoulder" + tag]
    if shoulder_forward:
        # Adelanta la clavícula y con ella todo el brazo.
        reach = Quaternion((0, 0, 1), -side * shoulder_forward)
        shoulder.matrix = Matrix.LocRotScale(shoulder.head, reach @ shoulder.matrix.to_quaternion(), shoulder.matrix.to_scale())
        bpy.context.view_layer.update()
    upper, lower, wrist = (bones[name + tag] for name in ("UpperArm", "LowerArm", "Wrist"))
    along(upper, lower, upper.head + Vector(upper_direction))
    along(lower, wrist, lower.head + Vector(forearm_direction))
    if forearm_twist:
        axis = (wrist.head - lower.head).normalized()
        spin = Quaternion(axis, forearm_twist)
        lower.matrix = Matrix.LocRotScale(lower.head, spin @ lower.matrix.to_quaternion(), lower.matrix.to_scale())
        bpy.context.view_layer.update()
    fingers = bones["Middle2"+tag].head-wrist.head
    across = bones["Index2"+tag].head-bones["Pinky2"+tag].head
    palm = fingers.cross(across) * side
    wanted = hand_frame(Vector(direction), Vector(normal))
    change = wanted @ hand_frame(fingers, palm).transposed()
    wrist.matrix = Matrix.LocRotScale(wrist.head, change.to_quaternion() @ wrist.matrix.to_quaternion(), wrist.matrix.to_scale())
    bpy.context.view_layer.update()
    # Dedos relajados sobre la manga, sin la extensión del reposo original.
    for name in ("Index", "Middle", "Ring", "Pinky"):
        for joint, radians in enumerate(curl, 1):
            finger = bones.get(f"{name}{joint}{tag}")
            tip = bones.get(f"{name}{joint+1}{tag}")
            if finger is None or tip is None:
                continue
            bend = (tip.head-finger.head).cross(Vector(normal))
            if bend.length < .0001:
                continue
            rotation = Quaternion(bend.normalized(),radians) @ finger.matrix.to_quaternion()
            finger.matrix = Matrix.LocRotScale(finger.head, rotation, finger.matrix.to_scale())
            bpy.context.view_layer.update()
    thumb = bones["Thumb1"+tag]
    joint = bones["Thumb2"+tag]
    index = bones["Index2"+tag]
    aim = (index.head - thumb.head).normalized()
    current = joint.head - thumb.head
    along(thumb, joint, thumb.head + current.lerp(aim * current.length, thumb_close))


def build():
    scene = bpy.data.scenes.new("Villa Alarma | Guardia con brazos cruzados")
    bpy.context.window.scene = scene
    old_actions = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=str(ART/"Characters/Cast/Security_Male.fbx"))
    rig = next(o for o in scene.objects if o.type == "ARMATURE")
    mesh = next(o for o in rig.children if o.type == "MESH")
    shape_upper_body(rig, mesh)
    idle = next(a for a in bpy.data.actions if a not in old_actions and "|Idle" in a.name and a.name.startswith("Security_Male_Rig"))
    rig.animation_data_create().action = idle
    rig.animation_data.action_slot = idle.slots[0]
    scene.frame_set(int(idle.frame_range[0]))
    bpy.context.view_layer.update()
    base = {bone.name: bone.matrix_basis.copy() for bone in rig.pose.bones}
    rig.animation_data_clear()
    for bone in rig.pose.bones:
        bone.rotation_mode = "QUATERNION"
        bone.matrix_basis = base[bone.name]
    bpy.context.view_layer.update()
    # Escalona los antebrazos por delante del chaleco y apoya la palma visible en el brazo opuesto.
    fold(rig, 1, (1.001358, -1.159876, -1), (-1, -.563121, -.279503), (-1, -.510000, -.177665),
         (.034403, .514406, .856915), (.028800, .489600, .369600), .443601, .206781, -.372389)
    fold(rig, -1, (-.075000, -1.570511, -1), (1, -.404983, .046059), (1, -.458563, .103308),
         (-.045313, .914905, -.386000), (.470527, .338191, .205856), .697909, .269340, .341068)
    pose = {bone.name: bone.matrix_basis.copy() for bone in rig.pose.bones}
    head = rig.pose.bones["Head"]
    head_rotation = head.rotation_quaternion.copy()
    yaw_axis = (rig.matrix_world @ head.matrix).to_quaternion().inverted() @ Vector((0, 0, 1))
    action = bpy.data.actions.new("GuardiaBrazosCruzados")
    rig.animation_data_create().action = action
    slot = action.slots.new(id_type="OBJECT", name=rig.name)
    rig.animation_data.action_slot = slot
    scene.render.fps = 24
    scene.frame_start, scene.frame_end = 1, 217
    for bone in rig.pose.bones:
        bone.matrix_basis = pose[bone.name]
        for frame in (scene.frame_start, scene.frame_end):
            bone.keyframe_insert("location", frame=frame, group=bone.name)
            bone.keyframe_insert("rotation_quaternion", frame=frame, group=bone.name)
            bone.keyframe_insert("scale", frame=frame, group=bone.name)
    # La cabeza se detiene brevemente al mirar cada lado. El resto del esqueleto conserva la pose.
    for frame, yaw in ((16, 0), (44, -26), (67, -26), (99, 0), (112, 0), (147, 26), (170, 26), (204, 0)):
        head.rotation_quaternion = head_rotation @ Quaternion(yaw_axis, radians(yaw))
        head.keyframe_insert("rotation_quaternion", frame=frame, group=head.name)
    curves = action.layers[0].strips[0].channelbag(slot).fcurves
    for curve in curves:
        if curve.data_path == head.path_from_id("rotation_quaternion"):
            for key in curve.keyframe_points:
                key.handle_left_type = key.handle_right_type = "AUTO_CLAMPED"
    scene.frame_set(scene.frame_start)
    for obj in scene.objects:
        if obj.name.startswith(("ShoppingBag_", "Grip_")):
            obj.hide_set(True)
    return rig


def torso_bands(mesh, rig):
    to_rig = rig.matrix_world.inverted() @ mesh.matrix_world
    core = {group.index for group in mesh.vertex_groups
            if group.name in {"Body", "Hips", "Abdomen", "Torso", "Chest"}}
    vertices = [(v.index, to_rig @ v.co) for v in mesh.data.vertices
                if sum(w.weight for w in v.groups if w.group in core) >= .32]
    return [[i for i, point in vertices if low <= point.z <= high and abs(point.x) < .211]
            for low, high in ((.94, 1.19), (1.11, 1.36), (1.26, 1.48))]


def closed_torso(points, bands):
    for band in bands:
        hull = bmesh.new()
        try:
            for i in band:
                hull.verts.new(points[i])
            bmesh.ops.remove_doubles(hull, verts=list(hull.verts), dist=.00025)
            bmesh.ops.convex_hull(hull, input=list(hull.verts), use_existing_faces=False)
            hull.normal_update()
            center = sum((points[i] for i in band), Vector()) / len(band)
            planes = []
            for face in hull.faces:
                anchor = face.verts[0].co.copy()
                normal = face.normal.copy()
                if (center - anchor).dot(normal) > 0:
                    normal.negate()
                planes.append((normal, anchor.dot(normal)))
            yield BVHTree.FromBMesh(hull), planes
        finally:
            hull.free()


def validate_guard_pose(mesh):
    scene = bpy.context.scene
    frame_before = scene.frame_current
    names = [group.name for group in mesh.vertex_groups]
    primary = [names[max(vertex.groups, key=lambda group: group.weight).group] if vertex.groups else ""
               for vertex in mesh.data.vertices]
    mesh.data.calc_loop_triangles()
    triangles = [tuple(triangle.vertices) for triangle in mesh.data.loop_triangles]
    regions = {"Torso": [face for face in triangles
                         if all(primary[i] in {"Body", "Abdomen", "Torso", "Chest"} for i in face)]}
    limb_vertices = set()
    finger_prefixes = ("Wrist", "Thumb", "Index", "Middle", "Ring", "Pinky")
    for side in (".L", ".R"):
        lower = {i for i, name in enumerate(primary) if name == "LowerArm" + side}
        hand = {i for i, name in enumerate(primary) if name.endswith(side) and name.startswith(finger_prefixes)}
        arm = {i for i, name in enumerate(primary) if name in ("Shoulder" + side, "UpperArm" + side)} | lower
        limb_vertices.update(lower | hand)
        regions["Antebrazo" + side] = [face for face in triangles if all(i in lower for i in face)]
        regions["Brazo" + side] = [face for face in triangles if sum(i in arm for i in face) >= 2]
        regions["Mano" + side] = [face for face in triangles if sum(i in hand for i in face) >= 2]
    if any(not faces for faces in regions.values()):
        raise ValueError("No se pudieron identificar las superficies del guardia.")
    pairs = (("Antebrazo.L", "Torso"), ("Antebrazo.R", "Torso"), ("Antebrazo.L", "Antebrazo.R"),
             ("Mano.L", "Torso"), ("Mano.R", "Torso"), ("Mano.L", "Brazo.R"),
             ("Mano.R", "Brazo.L"), ("Mano.L", "Mano.R"))
    depsgraph = bpy.context.evaluated_depsgraph_get()
    bands = torso_bands(mesh, mesh.parent)
    if any(len(band) < 16 for band in bands):
        raise ValueError("Faltan vértices para construir el volumen del torso del guardia.")
    checked_limbs = ("Antebrazo.L", "Antebrazo.R", "Mano.L", "Mano.R")
    try:
        for frame in range(scene.frame_start, scene.frame_end + 1):
            scene.frame_set(frame)
            skin = mesh.evaluated_get(depsgraph)
            points = [skin.matrix_world @ vertex.co for vertex in skin.data.vertices]
            surfaces = {name: BVHTree.FromPolygons(points, faces, all_triangles=True)
                        for name, faces in regions.items()}
            for first, second in pairs:
                if surfaces[first].overlap(surfaces[second]):
                    raise ValueError(f"Guardia, fotograma {frame}: {first} atraviesa {second}.")
            # Un miembro puede quedar completamente dentro sin cortar las caras visibles.
            for torso, planes in closed_torso(points, bands):
                for name in checked_limbs:
                    if torso.overlap(surfaces[name]):
                        raise ValueError(f"Guardia, fotograma {frame}: {name} cruza el volumen cerrado del torso.")
                for index in limb_vertices:
                    point = points[index]
                    if all(point.dot(normal) < extent for normal, extent in planes):
                        raise ValueError(f"Guardia, fotograma {frame}: un brazo o una mano quedó dentro del torso.")
    finally:
        scene.frame_set(frame_before)


def export(rig):
    mesh = next(o for o in rig.children if o.type == "MESH")
    validate_guard_pose(mesh)
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    path = ART / "Characters/Animations/Security_ArmsFolded.fbx"
    # La malla conserva la pose de enlace del esqueleto en el FBX de animación.
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"ARMATURE", "MESH"},
        axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0)
    return path


def export_skin(rig):
    mesh = next(o for o in rig.children if o.type == "MESH")
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = rig
    mesh.select_set(True)
    rig.select_set(True)
    path = ART / "City/CompactDetails/Security_Male_Skin.fbx"
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"ARMATURE", "MESH"},
        axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        add_leaf_bones=False, bake_anim=False)
    return path
