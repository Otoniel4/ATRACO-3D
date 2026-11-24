"""Calibra y anima los dedos de los rigs del elenco con las medidas de los utensilios."""
import ast
import json
from pathlib import Path

import bpy
from mathutils import Vector


# Planta del contacto en el marco anatómico (dirección de los dedos, ancho, normal de la palma).
GRIPS = {
    "EspatulaCocina": (.043, .014, .012),
    "PinzasServicio": (.045, .015, .016),
    "PanoMesa": (.050, .052, .010),
    "BandejaDespacho": (.020, .092, .007),
    "VasoPreparacion": .043,
}


def build(root):
    art = root / "Assets/Party/Art"
    source = art / "BlenderScripts/build_hand_poses.py"
    tree = ast.parse(source.read_text(encoding="utf-8"))
    # Usa la calibración compartida sin ejecutar sus exportaciones ni reiniciar Blender.
    tree.body = [node for node in tree.body if isinstance(node, (ast.FunctionDef, ast.ClassDef))]
    scope = dict(bpy=bpy, Vector=Vector)
    from mathutils import Matrix
    import math
    scope.update(Matrix=Matrix, math=math, FINGERS=("Thumb", "Index", "Middle", "Ring", "Pinky"),
                 THICK=.009, STEP=1., LIMIT={"thumb": (50, 45, 60), "finger": (85, 95, 60)})
    exec(compile(tree, str(source), "exec"), scope)
    scene = bpy.data.scenes.new("R97 - contacto de dedos de cocina")
    bpy.context.window.scene = scene
    scene.frame_start, scene.frame_end = 1, 36
    material = scope["material"]("Utensilio de calibración", (.73, .46, .25))
    # Las dos mallas base delimitan el cierre; Unity vuelve a verificar las falanges sobre el prop real.
    grips = []
    for i, (name, dimensions) in enumerate(GRIPS.items()):
        poses = []
        for n, model in enumerate(("NPC01_Bomber", "NPC02_Denim")):
            hand = scope["Hand"](art / "Characters/Cast" / (model + ".fbx"), Vector((i * 2.3, n * 2.5, 0)))
            f, a, normal, palm = hand.fingers, hand.across, hand.normal, hand.palm
            if isinstance(dimensions, tuple):
                center = palm + normal * dimensions[2]
                pose = {finger.lower(): hand.fit_box(finger, center, dimensions) for finger in scope["FINGERS"]}
                target = scope["slab"](center, normal, f, tuple(2 * e for e in dimensions), material)
            else:
                center = palm + normal * dimensions
                pose = {finger.lower(): hand.wrap(finger, center, a, dimensions) for finger in scope["FINGERS"]}
                target = scope["cylinder"](center, a, dimensions, .105, material)
            target.name = name + " - " + model
            angles = [angle for finger in scope["FINGERS"] for angle in pose[finger.lower()]]
            poses.append(angles)
            assert len(angles) == 15 and max(angles) > 8, (name, model, angles)
            for finger in scope["FINGERS"]:
                for bone_name in scope["chain"](finger):
                    bone = hand.b[bone_name]
                    bone.rotation_mode = "QUATERNION"
                    closed = bone.rotation_quaternion.copy()
                    for frame, closed_grip in ((1, False), (12, True), (25, True), (36, False)):
                        bone.rotation_quaternion = closed if closed_grip else (1, 0, 0, 0)
                        bone.keyframe_insert(data_path="rotation_quaternion", frame=frame, group=finger)

        angles = [min(a, b) for a, b in zip(*poses)]
        grips.append(dict(tool=name, angles=angles))
    result = art / "City/Shops/RestaurantInteriors/kitchen_grips.json"
    result.write_text(json.dumps(dict(grips=grips), indent=2) + "\n", encoding="utf-8")
    scene.frame_set(16)
    print(f"{len(grips)} agarres calibrados en dos rigs, cada uno con 15 articulaciones animadas")
