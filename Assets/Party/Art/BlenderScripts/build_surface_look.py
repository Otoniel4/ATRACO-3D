"""Texturas propias y UV de la primera revisión de materiales de Villa Alarma."""
import json
import re
import sys
from pathlib import Path
from uuid import uuid4

import bpy
import numpy as np

ART = Path(__file__).resolve().parent.parent
SURFACES = ART / 'City/SurfaceLook'
UNITY = 'Assets/Party/Art/City/SurfaceLook'
PRESETS = {
    'Asfalto': (1024, .95, 0.0), 'Hormigon': (1024, .84, 0.0), 'Estuco': (1024, .88, 0.0),
    'Baldosa': (512, .63, 0.0), 'Textil': (512, .88, 0.0), 'Madera': (512, .68, 0.0),
    'Acero': (512, .38, .92), 'Polimero': (512, .79, 0.0),
}


def finish(name, texture, tint, tiling, strength):
    red, green, blue = (int(tint[i:i+2], 16) / 255 for i in (0, 2, 4))
    return dict(name=name, r=red, g=green, b=blue, a=1, roughness=0, metallic=0, emission=0,
                baseMap=f'{UNITY}/{texture}_Base.png', normalMap=f'{UNITY}/{texture}_Normal.png',
                maskMap=f'{UNITY}/{texture}_Mascara.png', tiling=tiling, normalStrength=strength)


WORLD = (
    finish('City25_Asfalto', 'Asfalto', '555C61', .55, .42),
    finish('City25_Acera', 'Hormigon', 'C6C1B6', .70, .33),
    finish('City25_Bordillo', 'Hormigon', 'DCD6CB', .70, .25),
    finish('Alarma_ShopWall_minimarket', 'Estuco', 'E8E4D8', .68, .36),
    finish('Alarma_ShopFloor_minimarket', 'Baldosa', 'CFC9BD', 1, .21),
    finish('Alarma_ShopTile_minimarket', 'Baldosa', 'E2DDD2', 1, .21),
    finish('Alarma_Madera_Mini', 'Madera', 'A47755', 1.18, .38),
    finish('Alarma_Laminado_Mini', 'Baldosa', 'EEE8DA', 1, .17),
    finish('Alarma_PBR_Pistola_Acero', 'Acero', '63707D', 23, .27),
    finish('Alarma_PBR_Pistola_Borde', 'Acero', '8C969E', 23, .16),
    finish('Alarma_PBR_Pistola_Polimero', 'Polimero', '33393F', 25, .31),
)
BOMBER = (
    finish('QM_Purple_E07B2E', 'Textil', '354B68', 4.2, .45),
    finish('QM_Purple_F2F2F2', 'Textil', 'DED8CC', 4.2, .29),
    finish('QM_Brown_5E6B3A', 'Textil', '555C63', 4.2, .35),
    finish('QM_Brown2_4C5730', 'Textil', '484E55', 4.2, .35),
    finish('QM_White_D9D9D9', 'Polimero', 'BBC0BF', 9, .24),
)


def metadata(path, directory=False):
    meta = path.with_name(path.name + '.meta')
    if not meta.exists():
        meta.write_text('fileFormatVersion: 2\nguid: ' + uuid4().hex + '\n'
                        + ('folderAsset: yes\n' if directory else ''), encoding='utf8')


def field(size, frequency, rng, vertical=None):
    vertical = vertical or frequency
    x = np.arange(size) * frequency / size
    y = np.arange(size) * vertical / size
    ix, iy = x.astype(int), y.astype(int)
    fx, fy = x - ix, y - iy
    fx = fx * fx * (3 - 2 * fx)
    fy = fy * fy * (3 - 2 * fy)
    table = rng.random((vertical, frequency))
    result = []
    for row in (iy, (iy + 1) % vertical):
        result.append(table[np.ix_(row, ix)] * (1 - fx) + table[np.ix_(row, (ix + 1) % frequency)] * fx)
    return result[0] * (1 - fy[:, None]) + result[1] * fy[:, None]


def material_fields(name, size, seed):
    rng = np.random.default_rng(seed)
    broad, medium, fine = (field(size, f, rng) for f in (5, 31, 164))
    x = np.arange(size)[None, :] / size
    y = x.T
    if name == 'Asfalto':
        stones = np.clip((fine - .66) * 3.0, 0, 1)
        return .76 + .055 * broad + .065 * medium + .19 * stones, .56 * fine + .35 * stones, .19
    if name == 'Hormigon':
        pores = np.clip((.42 - fine) * 2, 0, 1)
        return .84 + .08 * broad + .09 * medium - .10 * pores, .27 * medium - .52 * pores, .16
    if name == 'Estuco':
        return .85 + .08 * broad + .07 * medium + .045 * fine, .18 * medium + .52 * fine, .16
    if name == 'Baldosa':
        flecks = np.clip((fine - .76) * 4.0, 0, 1)
        return .87 + .05 * broad + .05 * medium - .10 * flecks, .24 * fine, .11
    if name == 'Textil':
        warp = np.cos(2 * np.pi * x * 85)
        weft = np.cos(2 * np.pi * y * 85)
        thread = .40 * warp * weft + .10 * np.cos(2 * np.pi * (x + y) * 17)
        return .86 + .08 * broad + .055 * thread + .04 * fine, .39 * thread + .17 * fine, .17
    if name == 'Madera':
        fibres = field(size, 88, rng, vertical=5)
        grain = np.sin(2 * np.pi * (42 * x + .81 * broad))
        return .79 + .20 * fibres + .05 * grain, .30 * fibres + .10 * grain, .18
    if name == 'Acero':
        brushed = field(size, 137, rng, vertical=3)
        return .78 + .15 * broad + .085 * brushed, .18 * brushed + .07 * fine, .08
    return .84 + .07 * medium + .10 * fine, .62 * fine - .28 * fine ** 3, .23


def png(path, rgb):
    height, width, _ = rgb.shape
    image = bpy.data.images.new(path.stem, width=width, height=height, alpha=True, float_buffer=False)
    try:
        image.colorspace_settings.name = 'Non-Color'
        if rgb.shape[-1] == 3:
            rgb = np.concatenate((rgb, np.ones((height, width, 1))), axis=-1)
        image.pixels.foreach_set(np.ascontiguousarray(np.clip(rgb, 0, 1), dtype=np.float32).ravel())
        image.filepath_raw = str(path)
        image.file_format = 'PNG'
        image.save()
    finally:
        bpy.data.images.remove(image)
    metadata(path)


def build_textures():
    SURFACES.mkdir(parents=True, exist_ok=True)
    metadata(SURFACES, directory=True)
    for seed, (name, (size, roughness, metallic)) in enumerate(PRESETS.items(), start=136):
        tone, height, relief = material_fields(name, size, seed)
        png(SURFACES / f'{name}_Base.png', np.repeat(tone[..., None], 3, axis=-1))
        dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * relief
        dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * relief
        vector = np.stack((-dx, -dy, np.ones_like(dx)), axis=-1)
        vector /= np.linalg.norm(vector, axis=-1, keepdims=True)
        png(SURFACES / f'{name}_Normal.png', .5 * vector + .5)
        smooth = np.clip(1 - roughness + (tone - tone.mean()) * .22, .02, .94)
        occlusion = .93 + .065 * np.clip(tone, 0, 1)
        png(SURFACES / f'{name}_Mascara.png', np.stack((np.full_like(tone, metallic), occlusion, np.zeros_like(tone), smooth), axis=-1))
    for name, finishes in (('mundo', WORLD), ('civil', BOMBER)):
        path = SURFACES / f'{name}.json'
        path.write_text(json.dumps({'materials': finishes}, indent=2) + '\n', encoding='utf8')
        metadata(path)
    print(f'{len(PRESETS) * 3} mapas originales y dos manifiestos de materiales')


def import_model(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return set(bpy.context.scene.objects) - before


def source_name(name):
    return re.sub(r'\.\d{3,}$', '', name)


def project_uv(obj, material_filter=None):
    data = obj.data
    uv = data.uv_layers.active or data.uv_layers.new(name='SuperficieUV')
    for polygon in data.polygons:
        source = obj.data.materials[polygon.material_index]
        if material_filter is not None and (source is None or source_name(source.name) not in material_filter):
            continue
        normal = obj.matrix_world.to_3x3() @ polygon.normal
        axis = max(range(3), key=lambda index: abs(normal[index]))
        u, v = ((1, 2), (0, 2), (0, 1))[axis]
        for loop in polygon.loop_indices:
            point = obj.matrix_world @ data.vertices[data.loops[loop].vertex_index].co
            uv.data[loop].uv = (point[u], point[v])


def export_meshes(objects, path, skin=False):
    bpy.ops.object.select_all(action='DESELECT')
    for item in objects:
        item.select_set(True)
    bpy.context.view_layer.objects.active = next(item for item in objects if item.type == ('ARMATURE' if skin else 'MESH'))
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True,
        object_types={'MESH', 'ARMATURE'} if skin else {'MESH', 'EMPTY'},
        use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False,
        global_scale=1, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL' if skin else 'FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', bake_space_transform=False, mesh_smooth_type='OFF')
    metadata(path)


def make_market():
    path = ART / 'City/Shops/Local_Minimarket.fbx'
    objects = import_model(path)
    materials = {e['name'] for e in WORLD if e['name'].startswith('Alarma_') and not e['name'].startswith('Alarma_PBR')}
    for obj in objects:
        if obj.type == 'MESH' and any(m is not None and source_name(m.name) in materials for m in obj.data.materials):
            project_uv(obj, materials)
    export_meshes(objects, path)


def make_pistol():
    path = ART / 'Weapons/Weapon_Pistol.fbx'
    objects = import_model(path)
    entries = [e for e in WORLD if e['name'].startswith('Alarma_PBR_Pistola_')]
    for entry in entries:
        material = bpy.data.materials.new(entry['name'])
        material.diffuse_color = tuple(entry[channel] for channel in 'rgba')
    metal, edge, polymer = [bpy.data.materials.get(e['name']) for e in entries]
    for obj in objects:
        if obj.type != 'MESH':
            continue
        name = source_name(obj.name)
        if name == 'Slide':
            obj.data.materials.clear()
            obj.data.materials.append(metal)
            obj.data.materials.append(edge)
            for polygon in obj.data.polygons:
                if max(abs(value) for value in polygon.normal) < .9998 and polygon.area < .0006:
                    polygon.material_index = 1
        elif name in {'Frame', 'Grip', 'GripTexture', 'GuardBottom', 'GuardFront', 'Magazine'}:
            obj.data.materials[0] = polymer
        else:
            continue
        project_uv(obj)
    export_meshes(objects, path)


if __name__ == '__main__':
    if '--models' not in sys.argv:
        build_textures()
    if '--textures' not in sys.argv:
        for build in (make_market, make_pistol):
            bpy.ops.wm.read_factory_settings(use_empty=True)
            build()
