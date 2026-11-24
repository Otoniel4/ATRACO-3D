"""Genera el estuche abierto y el lector de joyería a escala real."""
from pathlib import Path
import sys
import bpy
from mathutils import Vector

ASSETS = Path(__file__).resolve().parents[2] / 'Props/ShopObjects'


def material(name, rgba):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = rgba
    return mat


def block(name, center, size, mat, bevel):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    mesh = bpy.context.object
    mesh.name = name
    mesh.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    mesh.data.materials.append(mat)
    edge = mesh.modifiers.new('Borde', 'BEVEL')
    edge.width = bevel
    edge.segments = 2
    return mesh


def export(name):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=str(ASSETS / (name + '.fbx')), use_selection=True,
                             axis_forward='-Z', axis_up='Y', bake_anim=False, add_leaf_bones=False)


def capture(path):
    bpy.ops.object.camera_add(location=(.52, -.65, .54))
    camera = bpy.context.object
    camera.rotation_euler = (Vector((.16, 0, 0)) - camera.location).to_track_quat('-Z', 'Y').to_euler()
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = .68
    scene = bpy.context.scene
    scene.camera = camera
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.color_type = 'MATERIAL'
    scene.display.shading.show_cavity = True
    scene.render.resolution_x = 850
    scene.render.resolution_y = 590
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def main(preview):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    graphite = material('Grafito', (.065, .046, .084, 1))
    velvet = material('Terciopelo', (.26, .084, .34, 1))
    brass = material('Latón', (.72, .48, .14, 1))
    blue = material('Vidrio de lectura', (.055, .37, .45, 1))
    block('Base del estuche', (0, 0, .0085), (.216, .196, .017), graphite, .005)
    block('Almohadilla', (0, 0, .017), (.194, .174, .006), velvet, .002)
    for side in (-1, 1):
        block('Borde lateral', (side * .104, 0, .020), (.008, .194, .017), graphite, .002)
        block('Borde frontal', (0, side * .094, .020), (.202, .008, .017), graphite, .002)
    block('Placa de latón', (0, -.098, .014), (.058, .002, .009), brass, .001)
    export('EstucheVentaJoyeria')
    case = set(bpy.context.scene.objects)

    block('Cuerpo del lector', (0, 0, .012), (.256, .226, .024), graphite, .005)
    block('Vidrio del lector', (0, 0, .025), (.222, .192, .002), blue, .001)
    for side in (-1, 1):
        block('Guía de lectura', (side * .117, 0, .025), (.003, .163, .002), brass, .001)
    reader = set(bpy.context.scene.objects) - case
    for obj in bpy.context.scene.objects:
        obj.select_set(obj in reader)
    bpy.ops.export_scene.fbx(filepath=str(ASSETS / 'LectorJoyeria.fbx'), use_selection=True,
                             axis_forward='-Z', axis_up='Y', bake_anim=False, add_leaf_bones=False)
    for obj in reader:
        obj.location.x += .325
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(ASSETS / 'Anillo.fbx'))
    jewel = set(bpy.context.scene.objects) - before
    for obj in jewel:
        if obj.parent not in jewel:
            obj.location.z += .018
    capture(preview)


if __name__ == '__main__':
    main(Path(sys.argv[sys.argv.index('--') + 1]))
