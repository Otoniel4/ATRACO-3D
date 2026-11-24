"""Genera la carta de restaurantes y sus FBX originales de escala métrica."""
import json
import math
from pathlib import Path

import bpy


COLORS = {
    "Carton": "D9BA8D", "Papel": "EFE8D6", "Rojo": "BD3D3B", "Rosa": "F785AC",
    "Cafe": "58352E", "Nuez": "A45D36", "Dorado": "E2A148", "Masa": "F0BB68",
    "Papa": "F5CA61", "Tomate": "C73B31", "Verde": "689E46", "Limón": "B9CA57",
    "Queso": "F5D487", "Chocolate": "633C37", "Crema": "F4DBB8", "Azul": "276A77",
    "Violeta": "574968", "Negro": "293038", "Blanco": "FFF7E4",
}
DISHES = (
    ("ComboBandido", "Combo Bandido", "combo"),
    ("PapasCrocantes", "Papas crocantes", "fries"),
    ("TacosSirena", "Trío de tacos", "tacos"),
    ("PorcionFuga", "Porción de pepperoni", "slice"),
    ("DonaFresa", "Donas de fresa", "strawberry"),
    ("CajaDonas", "Caja de donas mixtas", "box"),
    ("CroissantPanic", "Croissant", "croissant"),
    ("CafeTapa", "Café para llevar", "coffee"),
    ("LimonadaSirena", "Limonada", "lemonade"),
)
MENUS = (
    ("Donas El Patrullero", "DULCE Y RECIÉN HECHO", "D85C83", ("DonaFresa", "CajaDonas", "CafeTapa")),
    ("Burger Bandido", "PLANCHA Y COMBOS", "C65A39", ("ComboBandido", "PapasCrocantes", "LimonadaSirena")),
    ("Pizzería Fuga", "HORNO Y PORCIONES", "B84342", ("Pizza", "PorcionFuga", "LimonadaSirena")),
    ("Café Pánico", "CAFÉ Y PANADERÍA", "755140", ("CafeTapa", "CroissantPanic", "DonaFresa")),
    ("Tacos La Sirena", "TAQUERÍA", "267E72", ("TacosSirena", "LimonadaSirena", "PapasCrocantes")),
)


def material(key):
    name = "R94_" + key.replace("ó", "o")
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    code = COLORS[key]
    rgb = [int(code[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    m.diffuse_color = (*rgb, 1)
    m.use_nodes = True
    shader = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    linear = [v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in rgb]
    shader.inputs["Base Color"].default_value = (*linear, 1)
    shader.inputs["Roughness"].default_value = .72
    return m


def surface(name, color):
    obj = bpy.context.object
    obj.name = name
    obj.data.materials.append(material(color))
    return obj


def box(name, at, size, color, bevel=.003, angle=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=at)
    obj = surface(name, color)
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler.z = angle
    if bevel:
        mod = obj.modifiers.new("Canto redondeado", "BEVEL")
        mod.width, mod.segments = bevel, 1
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return obj


def round_food(name, at, size, color):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=1, location=at)
    obj = surface(name, color)
    obj.scale = size
    return obj


def cylinder(name, at, radius, height, color, second=None):
    bpy.ops.mesh.primitive_cone_add(vertices=16, radius1=radius, radius2=radius if second is None else second,
                                    depth=height, location=at)
    return surface(name, color)


def tray(color="Carton"):
    box("BaseBandeja", (0, 0, .006), (.282, .180, .012), color, .003)
    box("PapelAlimentario", (0, 0, .013), (.240, .155, .002), "Papel", .001)
    for side in (-1, 1):
        box("BordeAgarre", (side * .144, 0, .010), (.024, .111, .014), color, .003)
        box("BordeBandeja", (0, side * .086, .014), (.263, .010, .018), color, .002)
        box("MarcaDelBorde", (side * .144, -.032, .018), (.015, .027, .002), "Crema", .001)


def fries(x, y):
    box("CartonPapas", (x, y, .041), (.061, .058, .052), "Rojo", .004)
    box("EtiquetaPapas", (x, y - .030, .044), (.038, .003, .023), "Crema", .002)
    for i in range(9):
        pos = (x + (i % 3 - 1) * .017, y + (i // 3 - 1) * .015, .069 + (i % 4) * .003)
        f = box("PapaDorada", pos, (.009, .008, .036 + (i % 3) * .008), "Papa", .001)
        f.rotation_euler.y = (i % 4 - 1.5) * .15


def donut(x, y, icing, z=.030):
    for dz, color, minor in ((0, "Masa", .014), (.008, icing, .011)):
        bpy.ops.mesh.primitive_torus_add(major_segments=16, minor_segments=8, location=(x, y, z + dz),
                                         major_radius=.028, minor_radius=minor)
        surface("Masa de dona" if dz == 0 else "Glaseado", color)
    for i in range(9):
        a = i * math.tau / 9
        box("Chispa", (x + .028 * math.cos(a), y + .028 * math.sin(a), z + .019),
            (.008, .0028, .0026), ("Crema", "Rosa", "Azul")[i % 3], .0006, a + .3)


def taco(x, y, angle):
    obj = round_food("TortillaDoblada", (x, y, .043), (.044, .019, .028), "Masa")
    obj.rotation_euler.z = angle
    def rotate(u, v):
        return x + u * math.cos(angle) - v * math.sin(angle), y + u * math.sin(angle) + v * math.cos(angle)
    for i in range(5):
        px, py = rotate((i - 2) * .014, (.004 if i % 2 else -.004))
        round_food("RellenoCarne", (px, py, .063), (.011, .012, .008), "Nuez")
        round_food("LechugaYPico", (px + .003, py - .002, .069 + (i % 2) * .003),
                   (.009, .007, .004), "Verde" if i % 2 else "Tomate")


def pizza_slice():
    outline = [(-.090, -.045), (.074, -.047), (.071, .050), (.040, .065), (-.006, .045)]
    for label, z, thick, color in (("MasaPorción", .015, .013, "Masa"), ("QuesoFundido", .029, .005, "Queso")):
        n = len(outline)
        vertices = [(x, y, height) for height in (z, z + thick) for x, y in outline]
        faces = [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
        faces += [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
        mesh = bpy.data.meshes.new(label)
        mesh.from_pydata(vertices, [], faces)
        mesh.update()
        obj = bpy.data.objects.new(label, mesh)
        bpy.context.collection.objects.link(obj)
        mesh.materials.append(material(color))
    for x, y in ((.021, -.017), (.040, .023), (-.023, -.023), (.051, -.026)):
        cylinder("Pepperoni", (x, y, .036), .011, .004, "Tomate")
    for y in (-.026, .001, .029, .052):
        round_food("BordeHorneado", (.069, y, .029), (.013, .020, .013), "Dorado")


def pastry(kind):
    if kind == "combo":
        x = -.050
        round_food("PanInferior", (x, 0, .025), (.051, .046, .014), "Dorado")
        cylinder("CarnePlancha", (x, 0, .039), .047, .014, "Chocolate")
        for i in range(7):
            a = i * math.tau / 7
            round_food("Lechuga", (x + .037 * math.cos(a), .035 * math.sin(a), .049),
                       (.016, .015, .005), "Verde")
        box("Queso", (x, 0, .055), (.066, .064, .005), "Queso", .001, .5)
        round_food("PanSésamo", (x, 0, .065), (.051, .048, .025), "Dorado")
        for i, (dx, y, z) in enumerate(((-.023, -.010, .087), (.006, -.020, .088), (.018, .011, .087), (-.009, .020, .088))):
            box("Sésamo", (x + dx, y, z), (.008, .0028, .003), "Crema", .001, i)
        fries(.067, -.009)
    elif kind == "fries":
        fries(-.033, 0)
        cylinder("PoteSalsa", (.054, .005, .026), .024, .024, "Papel", .031)
        cylinder("SalsaTomate", (.054, .005, .039), .025, .004, "Tomate")
    elif kind == "tacos":
        taco(-.046, -.038, .14)
        taco(.048, -.027, -.20)
        taco(-.006, .038, -.16)
        round_food("GajoLimón", (.089, .045, .022), (.019, .012, .010), "Limón")
    elif kind == "slice":
        pizza_slice()
    elif kind == "croissant":
        for i in range(9):
            a = -1.2 + i * .30
            falloff = 1 - abs(i - 4) / 5.5
            r = round_food("CapaHojaldre", (.070 * math.sin(a), .048 * math.cos(a) - .015, .026 + falloff * .013),
                           (.022 * falloff + .010, .023 * falloff + .006, .015 + falloff * .013),
                           "Dorado" if i % 2 else "Masa")
            r.rotation_euler.z = -a
        cylinder("Ramequín", (.091, -.034, .025), .020, .023, "Papel", .025)
        cylinder("Mermelada", (.091, -.034, .038), .021, .003, "Rosa")
    else:
        if kind == "box":
            box("CartónCajita", (0, .019, .027), (.223, .122, .025), "Rosa", .003)
            flap = box("TapaCajaAbierta", (0, .071, .064), (.224, .005, .079), "Rosa", .002)
            flap.rotation_euler.x = -.25
            box("SelloDeLaCaja", (0, .068, .079), (.047, .003, .021), "Crema", .002)
        for i in range(2):
            donut((i - .5) * .104, -.007, "Chocolate" if kind == "box" and i else "Rosa",
                  .053 if kind == "box" else .030)


def cup(kind):
    coffee = kind == "coffee"
    color = "Cafe" if coffee else "Azul"
    cylinder("VasoCónico", (0, 0, .063), .034, .126, "Papel", .045)
    cylinder("FajaAislante", (0, 0, .060), .040, .043, color, .044)
    box("MarcaDelVaso", (0, -.043, .060), (.023, .004, .024), "Crema" if coffee else "Limón", .001)
    cylinder("AroTapa", (0, 0, .125), .046, .010, "Negro" if coffee else "Blanco")
    cylinder("SobreTapa", (0, 0, .133), .041, .010, "Negro" if coffee else "Blanco", .036)
    if coffee:
        box("PicoDeLaTapa", (0, -.029, .138), (.021, .011, .006), "Negro", .002)
    else:
        straw = cylinder("Pajilla", (.012, .009, .153), .004, .045, "Limón")
        straw.rotation_euler.x = .09


def anchor(name, point):
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_type, obj.empty_display_size = "SPHERE", .010
    obj.location = point
    bpy.context.collection.objects.link(obj)
    return obj


def vector(x=0, y=0, z=0):
    return dict(x=x, y=y, z=z)


def build(root):
    out = root / "Assets/Party/Art/Props/ShopObjects"
    scene = bpy.data.scenes.new("Carta de restaurantes R94")
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1
    window = bpy.context.window
    previous = window.scene
    window.scene = scene
    cards = []
    items = []
    try:
        for index, (name, label, kind) in enumerate(DISHES):
            before = set(scene.objects)
            drink = kind in ("coffee", "lemonade")
            if drink:
                cup(kind)
            else:
                tray("Rosa" if kind in ("box", "strawberry") else "Azul" if kind == "tacos" else "Carton")
                pastry(kind)

            anchor("Support", (0, 0, 0))
            width, height = (.046, .060) if drink else (.166, .012)
            anchor("Grip_R", (width, 0, height))
            anchor("Grip_L", (-width, 0, height))
            objects = list(set(scene.objects) - before)
            bpy.ops.object.select_all(action="DESELECT")
            for obj in objects:
                obj.select_set(True)
            bpy.ops.export_scene.fbx(filepath=str(out / (name + ".fbx")), use_selection=True,
                                     object_types={"MESH", "EMPTY"}, axis_forward="-Z", axis_up="Y",
                                     apply_unit_scale=True, use_space_transform=True, bake_anim=False)
            for obj in objects:
                obj.location.x += (index % 3 - 1) * .39
                obj.location.y += (index // 3 - 1) * .30
                obj.hide_set(obj.type == "EMPTY")
            cards.extend(obj.name for obj in objects if obj.type == "MESH")
            items.append(dict(id=name, shop="comida", label=label, twoHands=not drink, curl=.86 if drink else .72,
                              support=vector(), right=vector(width, height), left=vector(-width, height),
                              fingers=vector(z=1), normal=vector(-1),
                              leftFingers=vector(z=1), leftNormal=vector(1)))
        materials = []
        for key, code in COLORS.items():
            r, g, b = (int(code[i:i + 2], 16) / 255 for i in (0, 2, 4))
            materials.append(dict(name=material(key).name, color=dict(r=r, g=g, b=b, a=1), metallic=0, roughness=.72))
        menus = [dict(name=name, subtitle=subtitle, accent=accent, products=products) for name, subtitle, accent, products in MENUS]
        (out / "restaurant_menus.json").write_text(json.dumps(dict(items=items, materials=materials, menus=menus),
                                                           ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        bpy.ops.object.select_all(action="DESELECT")
        for area in bpy.context.screen.areas:
            if area.type == "VIEW_3D":
                area.spaces.active.region_3d.view_location = (0, 0, .03)
                area.spaces.active.region_3d.view_distance = 1.82
                area.spaces.active.shading.color_type = "MATERIAL"
        return len(cards)
    except Exception:
        window.scene = previous
        raise
