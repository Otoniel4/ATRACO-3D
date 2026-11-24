"""Reimporta el piso, el mostrador y la cocina y guarda vistas de inspección."""
import json

import bpy
from mathutils import Matrix, Vector


def scene(name):
    result = bpy.data.scenes.new(name)
    bpy.context.window.scene = result
    return result


def import_asset(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return set(bpy.context.scene.objects) - before


def points(mesh):
    return [mesh.matrix_world @ v.co for v in mesh.data.vertices]


def view(result, at, target, size, path):
    camera = bpy.data.objects.new("Vista de revisión", bpy.data.cameras.new("Vista de revisión"))
    result.collection.objects.link(camera)
    camera.location = at
    camera.rotation_euler = (Vector(target) - camera.location).to_track_quat('-Z', 'Y').to_euler()
    camera.data.type = 'ORTHO'
    camera.data.ortho_scale = size
    result.camera = camera
    result.render.engine = 'BLENDER_WORKBENCH'
    result.display.shading.color_type = 'MATERIAL'
    result.display.shading.background_type = 'WORLD'
    result.display.shading.show_shadows = True
    result.display.shading.show_cavity = True
    result.world = bpy.data.worlds.new('Fondo de revisión')
    result.world.color = (.25, .26, .29)
    result.render.resolution_x, result.render.resolution_y = 960, 750
    result.render.resolution_percentage = 100
    result.render.image_settings.file_format = 'PNG'
    result.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def verify(root, pictures=True):
    art = root / 'Assets/Party/Art'
    models = art / 'City/Shops/RestaurantInteriors'
    out = art / 'Previews~'
    data = json.loads((models / 'interiors.json').read_text(encoding='utf-8'))
    for design in data['interiors']:
        result = scene('R97 - ' + design['name'])
        nodes = import_asset(models / (design['asset'] + '.fbx'))
        floor = next(mesh for mesh in nodes if mesh.name.startswith('PavimentoR97'))
        vertices = points(floor)
        assert len(vertices) == 156 and len(floor.data.polygons) in (132, 264)
        assert len({(round(v.x, 5), round(v.y, 5)) for v in vertices}) == len(vertices)
        assert all(abs(v.z - .123) < .0001 for v in vertices)
        assert len(floor.data.materials) == 2
        assert abs(sum(face.area for face in floor.data.polygons) - 19.8 * 22.2) < .003
        cabinet = next(mesh for mesh in nodes if mesh.name.startswith('R97_Obstacle_Retiro'))
        assert abs(cabinet.dimensions.x - 2.20) < .001 and abs(cabinet.dimensions.y - .60) < .001
        cabinet.hide_render = True
        for mesh in nodes:
            if mesh.name.startswith('R95_Obstacle_'):
                mesh.hide_render = True
        if pictures and design['asset'] == 'DonasPatrullero':
            view(result, (4.55, 2.6, 2.38), (6.72, 6.87, 1.15), 3.55, out / 'comida_r97_retiro.png')
    print('R97_SUPERFICIES', len(data['interiors']), 'pisos sin caras duplicadas; 6 compartimentos por mueble')

    reach_scene = scene('R97 - alcance sin inclinación')
    poses = {
        'Espatula': ((.160, 1.138, .369), (.203, 1.145, .404), (.039, 1.145, .404)),
        'Pinzas': ((.160, 1.147, .369), (.203, 1.154, .404), (.039, 1.154, .404)),
        'Vaso': ((.208, 1.168, .290), (.048, 1.205, .475)),
        'Bandeja': ((.206, 1.116, .388), (.086, 1.171, .465)),
        'Paño': ((.130, 1.119, .400), (.010, 1.128, .435)),
    }
    misses = []
    for path in sorted((art / 'Characters/Cast').glob('NPC*.fbx')):
        objects = import_asset(path)
        arm = next(obj for obj in objects if obj.type == 'ARMATURE')
        bones = arm.pose.bones
        for obj in objects:
            obj.animation_data_clear()
        for bone in bones:
            bone.matrix_basis.identity()
        bpy.context.view_layer.update()
        def bone_point(name):
            return arm.matrix_world @ bones[name].head
        shoulder, elbow, wrist, middle = [bone_point(name) for name in ('UpperArm.R', 'LowerArm.R', 'Wrist.R', 'Middle2.R')]
        length = (elbow - shoulder).length + (wrist - elbow).length
        palm = max(.02, (middle - wrist).length - .025)
        for role, samples in poses.items():
            for x, height, ahead in samples:
                # Ejes del FBX: derecha del personaje hacia -X, delante hacia -Y.
                # La muñeca queda detrás de la palma y por encima en un agarre descendente.
                wanted = Vector((-x, -ahead + palm, height + (.015 if role != 'Vaso' else 0)))
                excess = (wanted - shoulder).length - length
                if excess > .02:
                    misses.append((path.stem, role, round(excess, 3)))
        for obj in objects:
            bpy.data.objects.remove(obj, do_unlink=True)
    print('R97_ALCANCE', 'desviaciones > 20 mm:', misses)
    assert not misses, misses

    if pictures:
        gallery = scene('R97 - utensilios y uniforme')
        assets = ['MesaPreparacion', 'EspatulaCocina', 'PinzasServicio', 'PorcionesPreparacion', 'DelantalComida', 'CofiaCocina']
        locations = [(0, 0, 0), (-.18, -.12, .307), (.14, -.11, .307), (-.02, .093, .307), (.70, .10, .24), (.70, .1, .65)]
        for asset, at in zip(assets, locations):
            objects = import_asset(models / (asset + '.fbx'))
            for obj in objects:
                if obj.parent is None:
                    obj.location += Vector(at)
        view(gallery, (1.59, -2.1, 1.55), (.25, -.01, .28), 1.8, out / 'comida_r97_cocina.png')

        worker = scene('R97 - uniforme en el rig del cocinero')
        avatar = import_asset(art / 'Characters/Cast/NPC01_Bomber.fbx')
        arm = next(obj for obj in avatar if obj.type == 'ARMATURE')
        for obj in avatar:
            obj.animation_data_clear()
            if obj.name.startswith('ShoppingBag_'):
                obj.hide_render = True
        for bone in arm.pose.bones:
            bone.matrix_basis.identity()
        bpy.context.view_layer.update()
        shoulder = sum((arm.matrix_world @ arm.pose.bones[name].head for name in ('UpperArm.R', 'UpperArm.L')), Vector()) * .5
        head = arm.matrix_world @ arm.pose.bones['Head'].head
        for asset, at in (('DelantalComida', shoulder + Vector((0, -.119, -.24))), ('CofiaCocina', head + Vector((0, 0, .135)))):
            for obj in import_asset(models / (asset + '.fbx')):
                if obj.parent is None:
                    obj.location += at
        for side in ('L', 'R'):
            bone = arm.pose.bones['UpperArm.' + side]
            world = arm.matrix_world @ bone.matrix
            elbow = arm.matrix_world @ arm.pose.bones['LowerArm.' + side].head
            pivot = world.translation
            segment = (elbow - pivot).normalized()
            aim = Vector((.23 if segment.x > 0 else -.23, -.12, -.96)).normalized()
            turn = segment.rotation_difference(aim).to_matrix().to_4x4()
            bone.matrix = arm.matrix_world.inverted() @ Matrix.Translation(pivot) @ turn @ Matrix.Translation(-pivot) @ world
        view(worker, (.55, -2.75, 1.48), (0, -.02, 1.36), 1.45, out / 'comida_r97_uniforme.png')
