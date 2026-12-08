"""Bolsa de botín (Prop_LootBag): bolso deportivo cilíndrico, con dos correas que lo rodean y se juntan en las asas.

Reemplaza a la versión de build_props.py (una esfera). Colores planos, 1 unidad = 1 m, frente -Y, base en el origen.
Lleva el marcador Grip_R en el centro de las asas: ahí la toma la mano derecha del jugador.
Uso: blender -b --factory-startup -P build_loot_bag.py
Salida: Art/Props/Prop_LootBag.fbx y Previews~/Prop_LootBag.png.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import alarmart as a

LENGTH, RADIUS = .56, .15          # largo (eje X) y radio del cuerpo
BAND_X = (-.13, .13)               # dónde rodean las correas
HANDLE_TOP = RADIUS * 2 + .12      # altura del centro de las asas

a.new_scene("LootBag")
root = a.begin("Prop_LootBag", "Props")

# Cuerpo: cilindro acostado, apenas aplastado abajo para que apoye.
body = a.cyl("Body", (0, 0, RADIUS), RADIUS, LENGTH, "Asphalt", vertices=14, rotation=(0, math.pi / 2, 0))
body.scale = (.94, 1, 1)
for side in (-1, 1):
    a.cyl("EndCap", (side * (LENGTH / 2 + .006), 0, RADIUS), RADIUS * .97, .014, "Rubber", vertices=14, rotation=(0, math.pi / 2, 0))
    a.cyl("EndPocket", (side * (LENGTH / 2 + .016), 0, RADIUS * .92), RADIUS * .55, .012, "Asphalt", vertices=10, rotation=(0, math.pi / 2, 0))

# Cierre a lo largo de la parte de arriba, con su tirador.
a.box("Zip", (0, 0, RADIUS * 2 + .002), (LENGTH * .86, .022, .01), "Rubber", .003)
a.box("ZipPull", (LENGTH * .3, -.016, RADIUS * 2 + .004), (.03, .012, .008), "Metal", .002)

# Correas: aros finos que abrazan el cuerpo y suben a formar las asas, unidas por una empuñadura.
for x in BAND_X:
    a.torus("Band", (x, 0, RADIUS), RADIUS + .006, .009, "Rubber", rotation=(0, math.pi / 2, 0)).scale = (1, 1, .97)
    for y in (-.055, .055):
        a.beam("Strap", (x, y, RADIUS * 2 - .01), (x * .45, y * .4, HANDLE_TOP), .011, "Rubber")
for y in (-.022, .022):
    a.beam("Handle", (BAND_X[0] * .45, y, HANDLE_TOP), (BAND_X[1] * .45, y, HANDLE_TOP), .013, "Rubber")
a.cyl("Grip", (0, 0, HANDLE_TOP), .022, .12, "Navy", vertices=8, rotation=(0, math.pi / 2, 0))

# Bolsillo del frente con etiqueta clara: se reconoce de lejos.
a.box("FrontPocket", (0, -RADIUS * .93, RADIUS * .95), (.26, .03, .12), "Asphalt", .012)
a.box("Tag", (.09, -RADIUS * .93 - .017, RADIUS * 1.05), (.05, .004, .03), "Cream", .002)

a.empty("Grip_R", (0, 0, HANDLE_TOP))

path = a.export_asset("Prop_LootBag")
print("BOLSA", path, a.CATALOG["Prop_LootBag"]["triangles"], "triángulos")

# Captura de revisión con colores planos (Workbench), tres cuartos desde el frente.
scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
scene.display.shading.light, scene.display.shading.color_type = "STUDIO", "MATERIAL"
scene.display.shading.show_object_outline = True
scene.display.shading.show_cavity = True
scene.render.film_transparent = False
scene.render.resolution_x, scene.render.resolution_y = 900, 700
camera = bpy.data.objects.new("Camara", bpy.data.cameras.new("Camara"))
scene.collection.objects.link(camera)
camera.data.type = "ORTHO"
camera.data.ortho_scale = .95
direction = Vector((.8, -1.0, .6)).normalized()
center = Vector((0, 0, .2))
camera.location = center + direction * 3
camera.rotation_euler = (-direction).to_track_quat("-Z", "Y").to_euler()
scene.camera = camera
scene.render.filepath = str(a.ART / "Previews~" / "Prop_LootBag.png")
bpy.ops.render.render(write_still=True)
