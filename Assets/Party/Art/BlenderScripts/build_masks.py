"""Máscaras para atracos: bandana, hockey, calavera y payaso. Colores planos, sin texturas.
Cada máscara es una cáscara curva con su grosor. El origen es el punto medio entre los ojos; el frente mira a -Y
(convención de alarmart) y Z es arriba. En Unity, MaskWearer la coloca en ese punto de la cabeza de cada personaje.
Exporta Art/Masks/Mask_*.fbx. Uso: blender -b --factory-startup -P build_masks.py [-- --preview]
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import alarmart as a  # noqa: E402

a.PALETTE.update({
    "MaskWhite": "EDEBE4",     # hockey y payaso
    "MaskRed": "C7372F",       # marcas del hockey, nariz y boca del payaso
    "MaskBone": "E3D7BC",      # calavera
    "MaskVoid": "1E1C1F",      # cuencas, agujeros y cejas
    "MaskBlue": "3E6FC2",      # rombos del payaso
    "MaskOrange": "E8822F",    # pelo del payaso
    "Bandana": "A8302B",       # tela de la bandana
    "BandanaDot": "F1E6D2",    # lunares de la bandana
})

EYE_X, EYE_RX, EYE_RZ = .032, .017, .011
THICK = .005


WRAP = 4.2  # curvatura hacia los costados; la bandana usa más para envolver las mejillas


def surface(x, z, nose=True):
    """Altura del frente de la cara (y negativo = hacia adelante) en el punto (x, z)."""
    y = -.036 + WRAP * x * x + 1.1 * (z + .02) ** 2
    if nose:
        y -= .016 * math.exp(-((x / .017) ** 2 + ((z + .032) / .028) ** 2))
    return y


def shell(name, material, half_w, z_top, z_bottom, holes=(), nu=34, nv=38, nose=True):
    """Cáscara de la cara: para cada fila v, el ancho half_w(v) y la altura entre z_top(u) y z_bottom(u).
    holes: elipses (x, z, rx, rz) que quedan abiertas (ojos)."""
    verts, index = [], {}
    for j in range(nv + 1):
        v = j / nv
        for i in range(nu + 1):
            u = -1 + 2 * i / nu
            zt, zb = z_top(u), z_bottom(u)
            z = zt + (zb - zt) * v
            x = u * half_w(z)
            index[i, j] = len(verts)
            verts.append((x, surface(x, z, nose), z))
    faces = []
    for j in range(nv):
        for i in range(nu):
            quad = [index[i, j], index[i + 1, j], index[i + 1, j + 1], index[i, j + 1]]
            cx = sum(verts[k][0] for k in quad) / 4
            cz = sum(verts[k][2] for k in quad) / 4
            if any(((cx - hx) / rx) ** 2 + ((cz - hz) / rz) ** 2 < 1 for hx, hz, rx, rz in holes):
                continue
            faces.append(quad)
    obj = a.mesh(name, verts, faces, material)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    solid = obj.modifiers.new("Grosor", "SOLIDIFY")
    solid.thickness = THICK
    solid.offset = 1
    solid.use_even_offset = True
    return obj


def on_face(x, z, lift=.0008, nose=True):
    return Vector((x, surface(x, z, nose) - THICK - lift, z))


def disc(name, x, z, radius, material, depth=.0025, vertices=14, nose=True):
    return a.cyl(name, on_face(x, z, nose=nose), radius, depth, material, vertices, rotation=(math.pi / 2, 0, 0))


def patch(name, x, z, sx, sz, material, turn=0.0, nose=True, lift=.0008):
    return a.box(name, on_face(x, z, lift, nose), (sx, .0025, sz), material, 0, rotation=(0, turn, 0))


def eye_rims(material, rx=EYE_RX, rz=EYE_RZ):
    """Borde alrededor de los ojos: tapa el corte escalonado de la cáscara."""
    for side in (-1, 1):
        a.torus("BordeOjo", on_face(side * EYE_X, 0, lift=-.001), rx, .0035, material,
                rotation=(math.pi / 2, 0, 0), scale=(1, rz / rx, 1))


def full_face(z):
    """Ancho de una máscara completa: más ancha en los pómulos, angosta en la barbilla."""
    t = (z + .03) / .105  # -1 en la barbilla, +1 en la frente
    return .074 * (1 - .42 * max(0.0, -t) ** 1.6 - .12 * max(0.0, t) ** 2)


EYES = ((-EYE_X, 0, EYE_RX, EYE_RZ), (EYE_X, 0, EYE_RX, EYE_RZ))
TOP, CHIN = (lambda u: .078 - .012 * u * u), (lambda u: -.13 + .03 * u * u)

a.new_scene("Masks")
spacing = .3
built = []


def start(name, slot):
    root = a.begin(name, "Masks")
    built.append((name, root, slot))
    return root


# 1. Bandana: tela sobre nariz y boca, con la punta bajo la barbilla y lunares.
start("Mask_Bandana", 0)
WRAP = 9.0
shell("Tela", "Bandana", lambda z: .088 - .014 * max(0.0, -(z + .07)) / .06,
      lambda u: -.014, lambda u: -.122 - .05 * (1 - abs(u)), nose=True, nu=40, nv=34)
for x, z in ((-.045, -.04), (0, -.06), (.045, -.04), (-.03, -.09), (.03, -.09), (0, -.12), (-.06, -.075), (.06, -.075)):
    disc("Lunar", x, z, .0055, "BandanaDot", vertices=10)
a.export_asset("Mask_Bandana")
WRAP = 4.2

# 2. Hockey: blanca, ojos abiertos, marcas rojas y agujeros de respiración.
start("Mask_Hockey", 1)
shell("Cascara", "MaskWhite", full_face, TOP, CHIN, EYES)
eye_rims("MaskWhite")
for side in (-1, 1):
    patch("Marca", side * .034, .03, .034, .007, "MaskRed", turn=side * .35)
    patch("MarcaMejilla", side * .045, -.045, .026, .006, "MaskRed", turn=-side * .5)
patch("Raya", 0, .05, .008, .05, "MaskRed")
for x, z in ((-.012, -.085), (0, -.09), (.012, -.085), (-.006, -.105), (.006, -.105), (-.02, .06), (.02, .06)):
    disc("Respiro", x, z, .0035, "MaskVoid", vertices=8)
a.export_asset("Mask_Hockey")

# 3. Calavera: hueso, cuencas negras, nariz triangular y dientes.
start("Mask_Calavera", 2)
shell("Craneo", "MaskBone", full_face, TOP, CHIN, ((-EYE_X, 0, .02, .015), (EYE_X, 0, .02, .015)), nose=False)
for side in (-1, 1):
    disc("Cuenca", side * EYE_X, 0, .026, "MaskVoid", depth=.0018, vertices=18, nose=False)
nose_tip = on_face(0, -.045, nose=False)
a.mesh("Nariz", [nose_tip + Vector((-.011, 0, .0)), nose_tip + Vector((.011, 0, .0)), nose_tip + Vector((0, 0, .022))],
       [(0, 1, 2)], "MaskVoid")
patch("Boca", 0, -.085, .056, .022, "MaskVoid", nose=False)
for k in range(6):
    x = -.022 + k * .0088
    patch("Diente", x, -.0815, .0068, .0095, "MaskBone", nose=False, lift=.0022)
    patch("DienteBajo", x, -.0905, .0068, .0085, "MaskBone", nose=False, lift=.0022)
a.export_asset("Mask_Calavera")

# 4. Payaso: cara blanca, nariz roja, sonrisa, rombos azules y mechones naranjas.
start("Mask_Payaso", 3)
shell("Cara", "MaskWhite", full_face, TOP, CHIN, EYES)
eye_rims("MaskVoid")
a.sphere("Nariz", on_face(0, -.034, lift=.004), (.02, .02, .02), "MaskRed", 2)
for k in range(9):
    t = -1 + 2 * k / 8
    disc("Sonrisa", t * .036, -.078 + .014 * t * t, .0065, "MaskRed", vertices=10)
for side in (-1, 1):
    patch("Rombo", side * EYE_X, .025, .012, .012, "MaskBlue", turn=math.pi / 4)
    patch("RomboBajo", side * EYE_X, -.026, .012, .012, "MaskBlue", turn=math.pi / 4)
    patch("Ceja", side * EYE_X, .045, .03, .005, "MaskVoid", turn=side * .2)
    for k, (dx, dz) in enumerate(((.0, .0), (.018, -.012), (-.012, -.018))):
        a.sphere("Mechon", on_face(side * (.066 + dx * .5), .055 + dz) + Vector((0, .012, 0)),
                 (.02, .02, .02), "MaskOrange", 1)
a.export_asset("Mask_Payaso")

for name, root, slot in built:
    root.location = (slot * spacing - 1.5 * spacing, 0, 0)

if "--preview" in sys.argv:
    scene = bpy.context.scene
    # Cabeza de referencia solo para la captura (no se exporta).
    for name, root, slot in built:
        head = bpy.data.objects.new("CabezaRef", bpy.data.meshes.new("CabezaRef"))
        scene.collection.objects.link(head)
        import bmesh
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=16, radius=1)
        bm.to_mesh(head.data)
        bm.free()
        head.scale = (.072, .095, .118)
        head.location = root.location + Vector((0, .062, -.025))
        head.data.materials.append(a.mat("SkinMedium"))
        for poly in head.data.polygons:
            poly.use_smooth = True
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.location = (.25, -1.75, .16)
    cam.rotation_euler = (Vector((0, 0, -.02)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.data.lens = 50
    sun = bpy.data.objects.new("Sol", bpy.data.lights.new("Sol", "SUN"))
    sun.data.energy = 3.2
    sun.rotation_euler = (math.radians(55), 0, math.radians(-25))
    scene.collection.objects.link(sun)
    scene.render.resolution_x, scene.render.resolution_y = 1600, 560
    scene.render.filepath = str(a.ART / "Previews~" / "mascaras.png")
    bpy.ops.render.render(write_still=True)
    print("MASCARAS_PREVIEW", scene.render.filepath)

for name, *_ in built:
    entry = a.CATALOG[name]
    print("MASCARA", name, entry.get("triangles"), "tri")

if "--icons" in sys.argv:
    # Íconos 256 × 256 con fondo transparente para el inventario (Art/UI/Items/Icon_Mask_*.png).
    scene = bpy.context.scene
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = 256
    cam = bpy.data.objects.new("CamIcono", bpy.data.cameras.new("CamIcono"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = .25
    sun = bpy.data.objects.new("SolIcono", bpy.data.lights.new("SolIcono", "SUN"))
    sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(60), 0, math.radians(-30))
    scene.collection.objects.link(sun)
    for name, root, slot in built:
        for other_name, other, _ in built:
            for obj in [other] + list(a.descendants(other)):
                obj.hide_render = other is not root
        target = root.location + Vector((0, 0, -.075 if name == "Mask_Bandana" else -.025))
        cam.location = target + Vector((.12, -.6, .06))
        cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = str(a.ART / "UI" / "Items" / f"Icon_{name}.png")
        bpy.ops.render.render(write_still=True)
        print("ICONO", scene.render.filepath)
