"""Genera cuatro salas de atención, con sus puestos y dos hojas de puerta.

Ejecutar en Blender desde una escena de trabajo aparte. Frente = -Y.
"""
import json
import math
import sys
from pathlib import Path

import bpy

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import alarmart as a


HALLS = (
    ("Atencion_Gasolinera", "PETRO VILLA", "AUTORIZACION DE CARGA", "C8322B", 11.6, 7.4, 3.55),
    ("Atencion_Estacionamiento", "ESTACIONAMIENTO", "TICKETS Y PAGO", "2861AB", 11.6, 7.6, 3.55),
    ("Local_Taller", "TALLER", "RECEPCION DE VEHICULOS", "B65D32", 32.2, 36.6, 7.35),
    ("Local_Reducidor", "DON TRUEQUE", "TASACION Y CANJE", "248176", 32.2, 36.6, 7.35),
)
COLORS = dict(ServiceWall="DED9D0", ServiceTile="8F9B9D", ServiceFrame="273642",
              ServiceSignal="C3DBC2", ServiceWood="A77045", ServiceKeyboard="4F5D65")
COLORS.update({name + "_Accent": color for name, _, _, color, *_ in HALLS})
a.PALETTE.update(COLORS, District_Glass="A9D3DB")


def build(name, title, subtitle, width, depth, height):
    accent = name + "_Accent"
    root = a.begin(name, "City/Shops")
    b = a.fast_box
    front = -depth / 2
    opening = 3.4
    door_y = front + .14
    glass = "District_Glass"
    wall = "ServiceWall"
    trim = "ServiceFrame"
    b("Floor", (0, 0, .04), (width, depth, .08), "ServiceTile")
    b("Roof", (0, 0, height + .12), (width + .24, depth + .24, .24), trim)
    b("Detail_Ceiling", (0, 0, height - .02), (width - .28, depth - .28, .035), wall)
    b("WallBack", (0, depth / 2 - .12, height / 2), (width, .24, height), wall)
    for side in (-1, 1):
        b("WallSide", (side * (width / 2 - .12), 0, height / 2), (.24, depth, height), wall)
        span = (width - opening) / 2
        x = side * (opening / 2 + span / 2)
        b("FrontBase", (x, door_y, .47), (span, .26, .94), trim)
        b("FrontGlass", (x, door_y, 1.7), (span, .055, 1.54), glass)
        b("FrontUpper", (x, door_y, (2.47 + height) / 2), (span, .24, height - 2.47), wall)
        for n in range(1, math.ceil(span / 2.2)):
            b("FrontPost", (side * (opening / 2 + span * n / math.ceil(span / 2.2)), door_y, 1.7),
              (.09, .16, 1.55), trim)
        b("FrontJamb", (side * (opening / 2 + .04), door_y, 1.3), (.13, .27, 2.6), trim)
        hinge = a.empty("DoorLeaf_" + ("L" if side == 1 else "R"), (side * (opening / 2 - .05), door_y, .09))
        x_leaf = -side * .81
        b("DoorGlass", (x_leaf, 0, 1.24), (1.59, .04, 2.35), glass, parent=hinge)
        for z in (.09, 2.43):
            b("DoorRail", (x_leaf, 0, z), (1.64, .07, .09), trim, parent=hinge)
        for x_edge in (.04, 1.60):
            b("DoorStile", (-side * x_edge, 0, 1.25), (.06, .07, 2.39), trim, parent=hinge)
        a.empty("DoorBar_" + ("L" if side == 1 else "R"), (-side * 1.43, 0, 1.05), parent=hinge)
        b("Detail_DoorBar", (-side * 1.43, 0, 1.05), (.23, .11, .17), accent, parent=hinge)
    b("DoorHeader", (0, door_y, (2.6 + height) / 2), (opening, .26, height - 2.6), wall)
    b("SignBand", (0, front - .045, height - .37), (min(10.75, width), .14, .68), accent)
    a.text("SignTitle", title, (0, front - .13, height - .32), .39, "ServiceWall")
    a.text("SignSubtitle", subtitle, (0, front - .13, height - .58), .16, "ServiceWall")

    xs = (-3.86, -2.04, 2.04, 3.86)
    for row, (stand_y, direction) in enumerate(((front + 3.38, -1), (front + 5.55, 1))):
        for column, x in enumerate(xs):
            idx = row * 4 + column
            table_y = stand_y + direction * .79
            b("TerminalBase", (x, table_y, .53), (.79, .41, .91), "ServiceWood" if "Reducidor" in name else trim)
            b("Detail_TerminalFoot", (x, table_y, .105), (.86, .47, .05), "ServiceKeyboard")
            b("TerminalTop", (x, table_y, 1.02), (.89, .51, .075), accent)
            b("TerminalHousing", (x, table_y + direction * .084, 1.18), (.43, .15, .24), trim)
            b(f"ServiceDisplay_{idx:02}", (x, table_y + direction * .001, 1.2), (.35, .014, .16), "ServiceSignal")
            contact_y = table_y - direction * .25
            b("TerminalPad", (x - .12, contact_y + direction * .06, 1.067), (.18, .13, .025), "ServiceKeyboard")
            for key_x in (-.168, -.12, -.072):
                for key_y in (.035, .077):
                    b("Detail_Key", (x + key_x, contact_y + direction * key_y, 1.083),
                      (.029, .024, .007), wall)
            a.empty(f"ServiceStand_{idx:02}", (x, stand_y, .12))
            a.empty(f"ServiceContact_{idx:02}", (x - .12, contact_y, 1.08))
            b("Detail_FloorGuide", (x, stand_y, .084), (.68, .53, .005), accent)
    for i, side in enumerate((-1, 1)):
        x, y = side * 4.95, front + 4.5
        a.empty(f"ServiceStaff_{i:02}", (x, y, .12))
        a.empty(f"StaffLook_{i:02}", (x, y + .65, .12))
        tray = b("StaffDesk", (side * 5.07, y + .65, .57), (1.0, .5, .99), trim)
        b("StaffMonitor", (tray.location.x, tray.location.y, 1.25), (.54, .12, .36), "ServiceSignal")
    for x in (-3.8, 0, 3.8):
        ceiling = min(3.36, height - .24)
        b("CeilingLight", (x, front + 4.7, ceiling), (1.1, .42, .08), "ServiceSignal")
        if height > 4:
            b("LightSuspension", (x, front + 4.7, (ceiling + height) / 2), (.045, .045, height - ceiling), trim)
    back = min(depth / 2 - .31, front + 7.86)
    b("Detail_BackRibbon", (0, back - .02, 2.51), (min(width - .55, 12.6), .08, .68), accent)
    a.text("Detail_Instruction", subtitle, (0, back - .08, 2.52), .32, wall)
    for i, x in enumerate((-3.55, 3.55)):
        label = {
            "Atencion_Gasolinera": ("REGULAR / SUPER", "DIESEL"),
            "Atencion_Estacionamiento": ("TICKET", "VALIDACION"),
            "Local_Taller": ("RECEPCION", "ENTREGA"),
            "Local_Reducidor": ("TASACION", "CANJE"),
        }[name][i]
        b("Detail_StationLabel", (x, back - .02, 1.8), (2.15, .07, .37), trim)
        a.text("Detail_StationName", label, (x, back - .071, 1.8), .19, wall)
    if depth > 10:
        b("BackOfficePartition", (0, front + 8, 1.6), (width - .5, .2, 3.2), trim)
        for side in (-1, 1):
            for level in (1.15, 2.2):
                b("WorkshopRack", (side * 11.2, front + 6.7, level), (8.2, .85, .16), accent)
            for x in (9.1, 11.0, 12.9):
                b("WorkshopCrate", (side * x, front + 6.76, 1.53), (.65, .56, .59), "ServiceWood")
    a.export_asset(name)
    return root


def generate():
    for i, (name, title, subtitle, _, width, depth, height) in enumerate(HALLS):
        model = build(name, title, subtitle, width, depth, height)
        model.location.x = -54 + i * 36
    materials = []
    for name, value in COLORS.items():
        r, g, blue = (int(value[i:i+2], 16) / 255 for i in (0, 2, 4))
        materials.append(dict(name="Alarma_" + name, r=r, g=g, b=blue, a=1,
                              metallic=0, roughness=.7, emission=.22 if name == "ServiceSignal" else 0))
    (a.ART / "City/Shops/service_materials.json").write_text(json.dumps(dict(materials=materials), indent=2) + "\n", encoding="utf-8")
    bpy.context.view_layer.update()
    blend = HERE.parent / "BlenderSources~" / "Alarma_ServiceHalls.blend"
    blend.parent.mkdir(exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(blend), copy=True)


if __name__ == "__main__":
    generate()
