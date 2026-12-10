"""Fajo de billetes con aspecto de dinero: billetes verdes con cantos de papel, marco y panel claro con retrato
en el billete de arriba, cifras en las esquinas y faja de papel con franja roja. Colores planos, sin texturas.
Reemplaza Art/Props/Prop_CashStack.fbx con el mismo tamaño (0,16 × 0,075 × 0,068 m), así encaja igual en cajones,
cajas fuertes y la guarida. Uso: blender -b --factory-startup -P build_cash_stack.py [-- --preview]
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import alarmart as a  # noqa: E402

# Colores propios del dinero (nombres que no usan otros props: Unity respeta el color del FBX).
a.PALETTE.update({
    "Billete": "4F9467",       # cara del billete
    "BilleteClaro": "CFE5C6",  # panel central y marca de agua
    "BilleteTinta": "1F5A3A",  # marco, retrato y cifras
    "BilletePapel": "EEF1DF",  # cantos del papel en el costado del fajo
    "Faja": "F3E7C9",          # faja de papel
    "FajaRoja": "C8463C",      # franja de la faja
})

L, W = .16, .075          # largo y ancho de un billete
NOTES, NOTE_H = 8, .0072  # capas visibles del fajo
TOP = NOTES * NOTE_H

a.new_scene("CashStack")
a.begin("Prop_CashStack", "Props")
for i in range(NOTES):
    z = (i + .5) * NOTE_H
    # Cada capa algo corrida y girada: el fajo no parece un ladrillo.
    shift = ((i * 37) % 7 - 3) * .0009
    turn = ((i * 53) % 5 - 2) * .006
    a.box("Note", (shift, -shift * .5, z), (L, W, NOTE_H * .8), "Billete", .0004, rotation=(0, 0, turn))
    if i < NOTES - 1:  # el de arriba muestra su cara verde
        a.box("PaperEdge", (shift, -shift * .5, z + NOTE_H * .45), (L - .002, W - .002, NOTE_H * .18), "BilletePapel", 0, rotation=(0, 0, turn))
# Billete de arriba: marco, panel claro, retrato y cifras.
z = TOP + .0006
for x, y, sx, sy in ((0, W / 2 - .005, L - .006, .003), (0, -W / 2 + .005, L - .006, .003),
                     (L / 2 - .005, 0, .003, W - .006), (-L / 2 + .005, 0, .003, W - .006)):
    a.box("Frame", (x, y, z), (sx, sy, .0006), "BilleteTinta", 0)
a.cyl("Watermark", (.035, 0, z), .022, .0006, "BilleteClaro", 20)
a.cyl("Portrait", (-.035, 0, z), .017, .0007, "BilleteTinta", 20)
a.cyl("PortraitFace", (-.035, .002, z + .0003), .011, .0007, "BilleteClaro", 16)
for x in (-.064, .064):
    for y in (-.024, .024):
        a.box("Numeral", (x, y, z), (.014, .009, .0006), "BilleteTinta", 0)
# Faja de papel alrededor del fajo, con franja roja.
a.box("Band", (0, 0, TOP / 2), (.036, W + .003, TOP + .003), "Faja", .0006)
a.box("BandStripe", (0, 0, TOP / 2), (.008, W + .0036, TOP + .0036), "FajaRoja", 0)
a.export_asset("Prop_CashStack")

if "--preview" in sys.argv:
    scene = bpy.context.scene
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = (.16, -.2, .17)
    cam.rotation_euler = (Vector((0, 0, .03)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 50
    sun = bpy.data.objects.new("Sol", bpy.data.lights.new("Sol", "SUN"))
    sun.data.energy = 3
    sun.rotation_euler = (math.radians(40), 0, math.radians(30))
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("Fondo")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (.35, .37, .4, 1)
    scene.world = world
    scene.render.resolution_x, scene.render.resolution_y = 900, 600
    scene.render.filepath = str(a.ART / "Previews~" / "dinero_fajo.png")
    bpy.ops.render.render(write_still=True)
