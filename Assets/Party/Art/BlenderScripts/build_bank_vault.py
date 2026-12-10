"""Bóveda del Banco Central: sala blindada en la zona del personal (detrás de las ventanillas), con reja de seguridad
que abre la tarjeta del gerente o el dispositivo de hackeo, puerta blindada que solo cede a la termita y, dentro,
estantes con lingotes y fajos (el botín grande del banco). Colores planos, 1 unidad = 1 m.
Se exporta en el marco de Local_Banco.fbx (frente hacia -Y): Unity la cuelga del banco en el origen, como las plantas
altas. Uso: blender -b --factory-startup -P build_bank_vault.py [-- --preview]
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import alarmart as a  # noqa: E402

# Nombres propios de la bóveda: Unity les da acabado en Data/Graphics/acabados.json.
a.PALETTE.update({
    "Boveda_Muro": "8B949B",      # concreto blindado
    "Boveda_Acero": "B7C0C6",     # puerta y marco
    "Boveda_Oscuro": "2B3238",    # interior de la puerta, ruedas, rieles
    "Boveda_Reja": "3A4148",      # barrotes
    "Boveda_Lector": "1E2328",    # lector de tarjetas
    "Boveda_LedRojo": "E8463C",
    "Boveda_Oro": "F2C14E",
    "Boveda_Billete": "4F9467",
    "Boveda_Faja": "F3E7C9",
    "Boveda_Estante": "5E676E",
    "Boveda_Letrero": "F2C14E",
})

X0, X1 = -2.6, 2.6            # ancho exterior de la sala
FRONT, WALL = 8.6, .3         # cara del muro frontal y su espesor
BACK = 10.85                  # muro trasero del banco (ya existe)
HEIGHT = 3.0
OPEN_W, OPEN_H = 1.6, 2.3     # vano de la puerta

a.new_scene("BankVault")
a.begin("Boveda_Banco", "City/CompactDetails")

# Muros: frente con vano, costados y techo. El muro trasero es el del banco.
side = (X1 - X0 - OPEN_W) / 2
for sign in (-1, 1):
    x = sign * (OPEN_W / 2 + side / 2)
    a.box("VaultWallFront", (x, FRONT + WALL / 2, HEIGHT / 2), (side, WALL, HEIGHT), "Boveda_Muro", .01)
a.box("VaultWallFront", (0, FRONT + WALL / 2, (OPEN_H + HEIGHT) / 2), (OPEN_W, WALL, HEIGHT - OPEN_H), "Boveda_Muro", .01)
for x in (X0 + WALL / 2, X1 - WALL / 2):
    a.box("VaultWallSide", (x, (FRONT + BACK) / 2, HEIGHT / 2), (WALL, BACK - FRONT, HEIGHT), "Boveda_Muro", .01)
a.box("VaultCeiling", (0, (FRONT + BACK) / 2, HEIGHT + .1), (X1 - X0, BACK - FRONT, .2), "Boveda_Muro", .01)
# Marco de acero del vano y letrero.
for x in (-OPEN_W / 2 - .06, OPEN_W / 2 + .06):
    a.box("Detail_VaultFrame", (x, FRONT - .03, OPEN_H / 2), (.12, .08, OPEN_H), "Boveda_Acero", .01)
a.box("Detail_VaultFrame", (0, FRONT - .03, OPEN_H + .06), (OPEN_W + .24, .08, .12), "Boveda_Acero", .01)
a.box("Detail_VaultSignPlate", (0, FRONT - .02, 2.7), (1.3, .03, .32), "Boveda_Oscuro", .01)
a.text("Detail_VaultSign", "BÓVEDA", (0, FRONT - .04, 2.62), .2, "Boveda_Letrero")

# Lector de tarjetas a la derecha del vano, con su luz.
a.box("CardReader", (1.15, FRONT - .04, 1.25), (.14, .06, .22), "Boveda_Lector", .01)
a.box("CardReaderSlot", (1.15, FRONT - .075, 1.21), (.09, .01, .02), "Boveda_Acero", 0)
a.box("CardReaderLed", (1.15, FRONT - .075, 1.32), (.05, .01, .025), "Boveda_LedRojo", 0)

# Reja de seguridad: bisagra a la izquierda del vano; abre hacia afuera hasta quedar contra el muro.
gate = a.empty("GatePivot", (-OPEN_W / 2, FRONT - .1, 0))
a.box("GateFrame", (OPEN_W / 2, 0, .08), (OPEN_W, .06, .06), "Boveda_Reja", .005, parent=gate)
a.box("GateFrame", (OPEN_W / 2, 0, OPEN_H - .04), (OPEN_W, .06, .06), "Boveda_Reja", .005, parent=gate)
a.box("GateFrame", (OPEN_W / 2, 0, 1.15), (OPEN_W, .05, .05), "Boveda_Reja", .005, parent=gate)
for i in range(9):
    x = .06 + i * (OPEN_W - .12) / 8
    a.cyl("GateBar", (x, 0, OPEN_H / 2), .018, OPEN_H - .06, "Boveda_Reja", 8, parent=gate)
a.box("GateLock", (OPEN_W - .08, -.05, 1.15), (.1, .06, .16), "Boveda_Oscuro", .005, parent=gate)

# Puerta blindada: por dentro del vano, bisagra a la derecha; la termita la abre hacia el interior.
door = a.empty("VaultDoorPivot", (OPEN_W / 2 + .1, FRONT + WALL + .19, 0))
DW = OPEN_W + .2
a.box("VaultDoor", (-DW / 2, 0, 1.2), (DW, .34, 2.4), "Boveda_Acero", .04, parent=door)
a.box("Detail_VaultDoorPanel", (-DW / 2, -.18, 1.2), (DW - .3, .03, 2.0), "Boveda_Acero", .02, parent=door)
a.torus("Detail_VaultWheel", (-DW / 2, -.26, 1.25), .32, .035, "Boveda_Oscuro", rotation=(math.pi / 2, 0, 0), parent=door)
a.cyl("Detail_VaultHub", (-DW / 2, -.24, 1.25), .08, .08, "Boveda_Oscuro", 16, (math.pi / 2, 0, 0), parent=door)
for k in range(3):
    ang = k * math.pi / 3
    dx, dz = .3 * math.cos(ang), .3 * math.sin(ang)
    a.beam("Detail_VaultSpoke", (-DW / 2 - dx, -.26, 1.25 - dz), (-DW / 2 + dx, -.26, 1.25 + dz), .02, "Boveda_Oscuro", parent=door)
for k in range(10):
    z = .25 + k * .21
    a.cyl("Detail_VaultBolt", (-DW + .1, -.18, z), .03, .05, "Boveda_Oscuro", 8, (math.pi / 2, 0, 0), parent=door)
for z in (.4, 2.0):
    a.cyl("Detail_VaultHinge", (0, 0, z), .07, .35, "Boveda_Oscuro", 12, parent=door)

# Estantes: fondo (fajos) e izquierda (lingotes). La puerta abierta queda a la derecha.
INNER_X0, INNER_BACK = X0 + WALL, BACK - .02
a.box("VaultShelfBack", (-.95, INNER_BACK - .25, .02), (2.6, .5, .04), "Boveda_Estante", .005)
for z in (.55, 1.1, 1.65):
    a.box("VaultShelfBack", (-.95, INNER_BACK - .25, z), (2.6, .5, .04), "Boveda_Estante", .005)
for x in (-2.22, .32):
    a.box("VaultShelfPost", (x, INNER_BACK - .25, .95), (.05, .5, 1.9), "Boveda_Estante", .005)
a.box("VaultShelfLeft", (INNER_X0 + .25, 9.75, .02), (.5, 1.3, .04), "Boveda_Estante", .005)
for z in (.55, 1.1):
    a.box("VaultShelfLeft", (INNER_X0 + .25, 9.75, z), (.5, 1.3, .04), "Boveda_Estante", .005)
for y in (9.12, 10.38):
    a.box("VaultShelfPost", (INNER_X0 + .25, y, .7), (.5, .05, 1.4), "Boveda_Estante", .005)
a.box("VaultPallet", (-.75, 9.75, .07), (.9, .7, .14), "Boveda_Estante", .01)


def brick(name, location, parent):
    """Fajo grande (ladrillo de billetes) con faja: cada uno es una pieza que la mano toma."""
    piece = a.empty(name, location, parent)
    a.box("Brick", (0, 0, .045), (.3, .16, .09), "Boveda_Billete", .004, parent=piece)
    a.box("BrickBand", (0, 0, .045), (.06, .165, .095), "Boveda_Faja", .002, parent=piece)
    return piece


def bar(name, location, parent):
    piece = a.empty(name, location, parent)
    a.box("GoldBar", (0, 0, .03), (.24, .1, .06), "Boveda_Oro", .008, parent=piece)
    return piece


back = a.empty("VaultLoot_Back", (-.95, INNER_BACK - .25, 0))
for z in (.04, .57, 1.12):
    for i in range(5):
        brick("LootPiece", (-1.0 + i * .5, 0, z), back)
left = a.empty("VaultLoot_Left", (INNER_X0 + .25, 9.75, 0))
for z in (.04, .57, 1.12):
    for i in range(4):
        bar("LootPiece", (0, -.45 + i * .3, z), left)
pallet = a.empty("VaultLoot_Pallet", (-.75, 9.75, .14))
for layer in range(3):
    for i in range(2):
        for j in range(3):
            brick("LootPiece", (-.17 + i * .34, -.2 + j * .2, layer * .09), pallet)

# Botón de pánico bajo el mostrador de cada ventanilla, del lado del personal (cajeros en x = ±1.8 y ±5.4).
# Al apuntarle a un cajero lo aprieta: la luz se enciende y suena la alarma.
for i, x in enumerate((-5.4, -1.8, 1.8, 5.4)):
    post = a.empty("PanicPost", (x + .35, 6.84, .86))
    a.box("Detail_PanicPlate", (0, .015, 0), (.13, .03, .13), "Boveda_Lector", .006, parent=post)
    a.cyl("PanicLamp", (0, .045, 0), .035, .035, "Boveda_LedRojo", 12, (math.pi / 2, 0, 0), parent=post)

# Baliza de alarma sobre la bóveda: se enciende con el botón de pánico.
a.cyl("Detail_AlarmBeaconBase", (-1.9, FRONT - .07, 2.72), .08, .06, "Boveda_Oscuro", 12, (math.pi / 2, 0, 0))
a.cyl("AlarmBeaconLamp", (-1.9, FRONT - .14, 2.72), .065, .09, "Boveda_LedRojo", 12, (math.pi / 2, 0, 0))

# Cámaras extra: dos en la zona del personal (miran la reja y las ventanillas) y una dentro de la bóveda.
# Cada soporte trae un hijo «Look» hacia donde apunta (Unity solo usa la dirección horizontal).
for name, where, look in (("CameraMount_StaffWest", (-6.8, 10.6, 2.5), (6.8, -2.2, 0)),
                          ("CameraMount_StaffEast", (6.8, 10.6, 2.5), (-6.8, -2.2, 0)),
                          ("CameraMount_Vault", (2.0, 10.55, 2.7), (-3.0, -1.25, 0))):
    mount = a.empty(name, where)
    a.empty("Look", look, mount)

a.export_asset("Boveda_Banco")

if "--preview" in sys.argv:
    scene = bpy.context.scene
    sun = bpy.data.objects.new("Sol", bpy.data.lights.new("Sol", "SUN"))
    sun.data.energy = 3
    sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
    scene.collection.objects.link(sun)
    world = bpy.data.worlds.new("Fondo")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (.35, .37, .4, 1)
    scene.world = world
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = 1200, 800
    shots = {"boveda_frente": ((2.6, 4.8, 2.6), (0, 9.2, 1.2)),
             "boveda_interior": ((-.2, 7.6, 4.2), (-.9, 10.0, .4))}
    # Para ver el interior se ocultan techo y frente en la segunda toma, y se abren reja y puerta.
    for name, (eye, target) in shots.items():
        if name == "boveda_interior":
            for o in scene.objects:
                if o.name.startswith(("VaultCeiling", "VaultWallFront")):
                    o.hide_render = True
            gate.rotation_euler = (0, 0, math.radians(165))
            door.rotation_euler = (0, 0, math.radians(-100))
        cam.location = eye
        cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = 24
        scene.render.filepath = str(a.ART / "Previews~" / (name + ".png"))
        bpy.ops.render.render(write_still=True)
