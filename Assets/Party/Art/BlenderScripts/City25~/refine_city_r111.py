"""Auditable meshes for the compact city. The source rigs and clips stay in Cast."""
from pathlib import Path
import json
import math
import random

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ART = Path(__file__).resolve().parents[2]


def import_fbx(path):
    previous = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return [obj for obj in bpy.context.scene.objects if obj not in previous]


def export(objects, path):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH', 'ARMATURE'},
                             use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False,
                             global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=False, mesh_smooth_type='OFF')


def repair_character(name, output):
    objects = import_fbx(ART / 'Characters/Cast' / (name + '.fbx'))
    rig = next(o for o in objects if o.type == 'ARMATURE')
    body = next(o for o in objects if o.type == 'MESH' and not o.name.startswith('ShoppingBag_'))
    rig.animation_data_clear()
    rig.data.pose_position = 'REST'
    for other in objects:
        if other.type == 'MESH' and other != body:
            other.hide_set(True)
    mesh = bmesh.new()
    mesh.from_mesh(body.data)
    if name == 'NPC08_Sport':
        skin = next(i for i, m in enumerate(body.data.materials) if m.name.startswith('QM_Skin_'))
        weights = mesh.verts.layers.deform.verify()
        for sign, side in ((1, 'L'), (-1, 'R')):
            calf = body.vertex_groups['LowerLeg.' + side].index
            # Los extremos entran en la piel del tobillo y en el puño del pantalón.
            rings = []
            for x, y, z, rx, ry in ((.084, -.057, .166, .029, .035), (.089, -.055, .241, .032, .037),
                                    (.094, -.055, .310, .036, .037), (.094, -.055, .361, .033, .033)):
                ring = []
                for i in range(10):
                    angle = 2 * math.pi * i / 10
                    vert = mesh.verts.new((x * sign + math.cos(angle) * rx, y + math.sin(angle) * ry, z))
                    vert[weights][calf] = 1
                    ring.append(vert)
                rings.append(ring)
            for a, b in zip(rings, rings[1:]):
                for i in range(10):
                    face = mesh.faces.new((a[i], a[(i + 1) % 10], b[(i + 1) % 10], b[i]))
                    face.material_index = skin
            mesh.faces.new(tuple(reversed(rings[0]))).material_index = skin
            mesh.faces.new(rings[-1]).material_index = skin
    else:
        sack = next(i for i, m in enumerate(body.data.materials) if m.name.startswith('QM_Sack_'))
        sack_faces = [face for face in mesh.faces if face.material_index == sack]
        # Quita la bolsa de la variante visible. El FBX original conserva esa malla.
        bmesh.ops.delete(mesh, geom=sack_faces, context='FACES')
    mesh.normal_update()
    mesh.to_mesh(body.data)
    mesh.free()
    body.data.update()
    export([body, rig], output / (name + '_Skin.fbx'))
    print(name, len(body.data.vertices), 'vértices', len(rig.data.bones), 'huesos')
    return body, rig


def grass_model(output):
    rng = random.Random(111)
    verts, faces, masks = [], [], []
    for i in range(10):
        angle = rng.random() * math.tau
        width = rng.uniform(.018, .035)
        h = rng.uniform(.12, .26)
        x, y = rng.uniform(-.23, .23), rng.uniform(-.23, .23)
        dx, dy = math.cos(angle) * width, math.sin(angle) * width
        a = len(verts)
        verts += [(x-dx, y-dy, 0), (x+dx, y+dy, 0), (x+dx*.6-dy, y+dy*.6+dx, h*.55),
                  (x-dx*.6-dy, y-dy*.6+dx, h*.55), (x-2.7*dy, y+2.7*dx, h)]
        faces += [(a, a+1, a+2), (a, a+2, a+3), (a+3, a+2, a+4)]
        masks += [(0, 0, 0, i/10)] * 2 + [(.28, .18, .14, i/10)] * 2 + [(.71, .45, .33, i/10)]
    mesh = bpy.data.meshes.new('Pasto')
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    color = mesh.color_attributes.new('WindMask', 'FLOAT_COLOR', 'POINT')
    for i, mask in enumerate(masks):
        color.data[i].color = mask
    tuft = bpy.data.objects.new('CityGrass', mesh)
    bpy.context.scene.collection.objects.link(tuft)
    export([tuft], output / 'CityGrass.fbx')
    return tuft


def grass_positions(output):
    directory = ART / 'City/Ground10'
    manifest = json.loads((directory / 'ground.json').read_text())
    objects = json.loads((ART / 'BlenderScripts/City25~/Compact10/city_objects.json').read_text(encoding='utf8'))['objects']
    blocked = [o for o in objects if o.get('kind') or o['kit'] == 'Lot']
    buckets = {}
    for item in blocked:
        x, y = item['x'], item['y']
        reach = math.hypot(*item['size'][:2]) * .5 + 2
        for i in range(math.floor((x-reach)/24), math.floor((x+reach)/24)+1):
            for j in range(math.floor((y-reach)/24), math.floor((y+reach)/24)+1):
                buckets.setdefault((i, j), []).append(item)

    def clear(x, y):
        for item in buckets.get((math.floor(x/24), math.floor(y/24)), ()):
            px, py = x-item['x'], y-item['y']
            angle = math.radians(item['yaw'])
            nx, ny = px * math.cos(angle) - py * math.sin(angle), px * math.sin(angle) + py * math.cos(angle)
            if abs(nx) <= item['size'][0]/2+1.2 and abs(ny) <= item['size'][1]/2+1.2:
                return False
        return True

    rng = random.Random(118)
    samples = []
    for sector in manifest['sectors']:
        cx, cy = sector['center']
        ground = next(o for o in import_fbx(directory / (sector['id'] + '.fbx')) if o.type == 'MESH')
        verts = [ground.matrix_world @ v.co for v in ground.data.vertices]
        polygons = list(ground.data.polygons)
        surface = BVHTree.FromPolygons(verts, [tuple(p.vertices) for p in polygons])
        for i in range(32):
            for j in range(32):
                x = -124 + (i + rng.random()) * 7.7
                y = -124 + (j + rng.random()) * 7.7
                if not clear(cx+x, cy+y):
                    continue
                hit, normal, index, _ = surface.ray_cast((x, y, .8), (0, 0, -1), 1)
                if hit is None or normal.z < .9:
                    continue
                material = ground.data.materials[polygons[index].material_index].name.partition('.')[0]
                if material not in ('City25_Cesped', 'City25_Parque'):
                    continue
                samples.append({'x':round(cx+x,2), 'z':round(cy+y,2), 'y':round(hit.z,3),
                                'angle':round(rng.uniform(0,360),1), 'scale':round(rng.uniform(.68,1.24),2)})
        bpy.data.objects.remove(ground, do_unlink=True)
    (output / 'grass.json').write_text(json.dumps({'patches':samples}, separators=(',', ':')))
    print(len(samples), 'matas en superficies de césped')


def signal_faces(output):
    parts = []
    hood_points, hood_faces = [], []
    dark = bpy.data.materials.new('Visera_Antracita')
    dark.diffuse_color = (.022, .028, .032, 1)
    for label, height, color in (('Red', 5.02, (.92, .045, .025)), ('Yellow', 4.72, (1, .58, .03)),
                                 ('Green', 4.42, (.045, .79, .26))):
        steps = 16
        verts = [(math.cos(i*math.tau/steps)*.119, -1.164, height+math.sin(i*math.tau/steps)*.119)
                 for i in range(steps)]
        lens = bpy.data.meshes.new('Lens_' + label)
        lens.from_pydata(verts, [], [tuple(range(steps))])
        tint = bpy.data.materials.new('Display_' + label)
        tint.diffuse_color = (*color, 1)
        lens.materials.append(tint)
        part = bpy.data.objects.new(lens.name, lens)
        bpy.context.scene.collection.objects.link(part)
        parts.append(part)

        points, faces = [], []
        for rx, rz in ((.136, .132), (.124, .120)):
            for i in range(11):
                angle = i * math.pi / 10
                for depth in (-1.126, -1.25 - .044 * math.sin(angle)):
                    points.append((math.cos(angle) * rx, depth, height + math.sin(angle) * rz))
        inner = 22
        for i in range(10):
            a = 2 * i
            b = a + 2
            faces.extend(((a, b, b+1, a+1),
                          (inner+a, inner+a+1, inner+b+1, inner+b),
                          (a, inner+a, inner+b, b),
                          (a+1, b+1, inner+b+1, inner+a+1)))
        faces.extend(((0, 1, inner+1, inner), (20, inner+20, inner+21, 21)))
        offset = len(hood_points)
        hood_points.extend(points)
        hood_faces.extend(tuple(offset+vertex for vertex in face) for face in faces)

        # Aro opaco alrededor de la óptica para cubrir el borde de color del modelo anterior.
        offset = len(hood_points)
        for depth in (-1.104, -1.157):
            for i in range(steps):
                angle = i*math.tau/steps
                hood_points.append((math.cos(angle)*.123, depth, height+math.sin(angle)*.123))
        for i in range(steps):
            j = (i+1) % steps
            hood_faces.append((offset+i, offset+j, offset+steps+j, offset+steps+i))
        hood_faces.extend(tuple(range(offset+i*steps, offset+(i+1)*steps)) for i in range(2))
    hood = bpy.data.meshes.new('Viseras')
    hood.from_pydata(hood_points, [], hood_faces)
    solid = bmesh.new()
    solid.from_mesh(hood)
    bmesh.ops.recalc_face_normals(solid, faces=list(solid.faces))
    solid.to_mesh(hood)
    solid.free()
    hood.materials.append(dark)
    visor = bpy.data.objects.new(hood.name, hood)
    bpy.context.scene.collection.objects.link(visor)
    parts.append(visor)
    export(parts, output / 'SignalFaces.fbx')
    return parts


def bag_icon(output):
    scene = bpy.data.scenes.new('Icono de mochila')
    window = bpy.context.window
    previous = window.scene
    window.scene = scene
    try:
        items = import_fbx(ART / 'Characters/Cast/Player01_Thief.fbx')
        body = next(o for o in items if o.type == 'MESH' and not o.name.startswith('ShoppingBag_'))
        mesh = bmesh.new()
        mesh.from_mesh(body.data)
        sack = next(i for i, m in enumerate(body.data.materials) if m.name.startswith('QM_Sack_'))
        bmesh.ops.delete(mesh, geom=[f for f in mesh.faces if f.material_index != sack], context='FACES')
        for obj in items:
            if obj.type == 'MESH':
                obj.hide_render = True
        sack_mesh = bpy.data.meshes.new('Mochila original')
        sack_mesh.materials.append(body.data.materials[sack])
        for face in mesh.faces:
            face.material_index = 0
        mesh.to_mesh(sack_mesh)
        mesh.free()
        model = bpy.data.objects.new('Mochila', sack_mesh)
        scene.collection.objects.link(model)
        points = [v.co for v in sack_mesh.vertices]
        center = sum(points, Vector()) / len(points)
        extent = (Vector(tuple(max(v[d] for v in points) for d in range(3)))
                  - Vector(tuple(min(v[d] for v in points) for d in range(3)))).length
        cam = bpy.data.objects.new('Camara', bpy.data.cameras.new('Camara'))
        scene.collection.objects.link(cam)
        scene.camera = cam
        direction = Vector((.9, 1.6, .35)).normalized()
        cam.location = center + direction * extent * 2
        cam.rotation_euler = (-direction).to_track_quat('-Z', 'Y').to_euler()
        cam.data.type = 'ORTHO'
        cam.data.ortho_scale = extent * 1.04
        scene.render.engine = 'BLENDER_WORKBENCH'
        scene.display.shading.color_type = 'MATERIAL'
        scene.display.shading.show_shadows = True
        scene.display.shading.show_cavity = True
        scene.render.film_transparent = True
        scene.render.resolution_x = scene.render.resolution_y = 256
        scene.render.image_settings.color_mode = 'RGBA'
        scene.render.filepath = str(output / 'Icon_Mochila.png')
        bpy.ops.render.render(write_still=True)
    finally:
        window.scene = previous


def main(output):
    output.mkdir(parents=True, exist_ok=True)
    window = bpy.context.window
    previous = window.scene
    scene = bpy.data.scenes.new('Villa Alarma | NPC y vegetación')
    window.scene = scene
    try:
        sport, sport_rig = repair_character('NPC08_Sport', output)
        thief, thief_rig = repair_character('Player01_Thief', output)
        tuft = grass_model(output)
        grass_positions(output)
        lights = signal_faces(output)
        bag_icon(output)
        thief_rig.location.x = 2.1
        tuft.location = (2.65, -.4, 0)
        for item in lights:
            item.location = (4.1, 1.2, -3.8)
        bpy.ops.object.select_all(action='DESELECT')
        sport.select_set(True)
        bpy.context.view_layer.objects.active = sport
    finally:
        window.scene = previous
    return scene
