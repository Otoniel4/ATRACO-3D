"""Exporta el esqueleto de la Universal Animation Library (Quaternius, CC0) con sus clips de pelea, sin mallas.

Unity lo importa como Humanoid (`Art/Characters/Animations/Alarma_Pelea_UAL.fbx`) y el editor muestrea esos clips
sobre el cuerpo de cada civil para sus reacciones al pelear: recibir un golpe, guardia y golpes de puño.
"""
from pathlib import Path

import bpy

HERE = Path(__file__).resolve().parent
ART = HERE.parent
SOURCE = ART / 'ThirdParty~' / 'Quaternius_UAL' / 'Universal Animation Library[Standard]' / 'Unity' / 'UAL1_Standard.fbx'
OUT = ART / 'Characters' / 'Animations' / 'Alarma_Pelea_UAL.fbx'
KEEP = ['Punch_Jab', 'Punch_Cross', 'Hit_Chest', 'Hit_Head']

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(SOURCE), use_image_search=False)
rig = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
for obj in list(bpy.context.scene.objects):
    if obj is not rig:
        bpy.data.objects.remove(obj, do_unlink=True)
for action in list(bpy.data.actions):
    if action.name.split('|')[-1] not in KEEP:
        bpy.data.actions.remove(action)
    else:
        action.name = action.name.split('|')[-1]
rig.animation_data_create()
rig.animation_data.action = None
for action in bpy.data.actions:
    track = rig.animation_data.nla_tracks.new()
    track.name = action.name
    strip = track.strips.new(action.name, int(action.frame_range[0]), action)
    if hasattr(strip, 'action_slot') and action.slots:
        strip.action_slot = action.slots[0]
    # Sin silenciar: el exportador solo hornea las pistas NLA activas (cada una sale como un take).
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=str(OUT), use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
                         bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True,
                         bake_anim_force_startend_keying=True, apply_scale_options='FBX_SCALE_ALL')
print('PELEA', OUT.name, [a.name for a in bpy.data.actions])
