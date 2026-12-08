"""Mide los FBX originales para calibrar las proporciones de Camila en Unity."""
from pathlib import Path

import bpy


ROOT = Path(__file__).resolve().parents[2] / "Generated" / "CC5Review"


def load_character(filename):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(ROOT / filename), use_anim=False, use_image_search=False)
    rig = next(obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE")
    meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    return rig, meshes


def measure(rig, meshes):
    def joint(name):
        return rig.matrix_world @ rig.data.bones["CC_Base_" + name].head_local

    body = next(obj for obj in meshes if obj.name == "CC_Base_Body")
    head_slots = {index for index, slot in enumerate(body.material_slots) if slot.name.startswith("Std_Skin_Head")}
    head_indices = {index for face in body.data.polygons if face.material_index in head_slots for index in face.vertices}
    head = [body.matrix_world @ body.data.vertices[index].co for index in head_indices]
    if not head:
        raise ValueError("Falta la región de cabeza de Character Creator.")
    floor = min((obj.matrix_world @ v.co).z for obj in meshes for v in obj.data.vertices
                if obj.name == body.name or "shoe" in obj.name.lower() or "boot" in obj.name.lower())
    crown = max(v.z for v in head)
    return {
        "floor": floor,
        "crown": crown,
        "head_width": max(v.x for v in head) - min(v.x for v in head),
        "head": joint("Head"),
        "neck": joint("NeckTwist01"),
        "hip": joint("Hip"),
        "knee": joint("R_Calf"),
        "ankle": joint("R_Foot"),
        "shoulder": joint("R_Upperarm"),
        "elbow": joint("R_Forearm"),
        "wrist": joint("R_Hand"),
        "middle": joint("R_Mid3"),
    }


def report(name, metrics):
    arm = (metrics["elbow"] - metrics["shoulder"]).length + (metrics["wrist"] - metrics["elbow"]).length
    height = metrics["crown"] - metrics["floor"]
    print(f"{name} (metros) | estatura {height:.3f} | cabeza {metrics['head_width']:.4f} | "
          f"hombros {2 * abs(metrics['shoulder'].x):.4f} | brazo hasta muñeca {arm:.3f}")


if __name__ == "__main__":
    report("F1", measure(*load_character("Civil_Cazadora.fbx")))
    report("Camila", measure(*load_character("Civil_Camila.fbx")))
