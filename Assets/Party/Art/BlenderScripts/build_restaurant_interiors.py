"""Interiores de comida R95. Ejecutar build(project_root) en Blender."""
import json
import math
from pathlib import Path

import bpy
from mathutils import Matrix, Vector


# Colores de carpintería, tapicería, acento, piso y losa.
THEMES = {
    "Donas El Patrullero": ("DonasPatrullero", "CA626C", "884868", "4E313C", "D9B6BD", "EBD0D3", "HORNO DE DONAS"),
    "Burger Bandido": ("BurgerBandido", "CB7643", "264957", "392A22", "A99F91", "C8BBA6", "COCINA A LA PLANCHA"),
    "Pizzería Fuga": ("PizzeriaFuga", "B74E40", "617448", "553329", "C29A80", "D5B69D", "PIZZA AL HORNO"),
    "Café Pánico": ("CafePanico", "389080", "A86440", "594132", "B8A58D", "D9C8AD", "CAFÉ Y PAN DE HORNO"),
    "Tacos La Sirena": ("TacosSirena", "CEA051", "1E7773", "41352A", "AEBA9E", "D2D4B5", "TAQUERÍA DE BARRIO"),
}

GENERAL = {
    "Marfil": "FFF3D7", "Tinta": "24292C", "Cobre": "B97F55", "Lamina": "B9B8AB",
    "Tierra": "8D6150", "Hoja": "4B7750", "HojaClara": "86A45D", "Vidrio": "91C7BD",
    "Luz": "FFE1AA", "Yema": "DCA950", "Azulejo": "DBCCB1",
}


def vertices(objects):
    bpy.context.view_layer.update()
    return [obj.matrix_world @ Vector(corner) for obj in objects for corner in obj.bound_box]


def bounds(objects):
    points = vertices(objects)
    return tuple(min(v[i] for v in points) for i in range(3)), tuple(max(v[i] for v in points) for i in range(3))


def add_meshes(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return list(set(bpy.context.scene.objects) - before)


def group(parts, name):
    if not parts:
        return
    bpy.ops.object.select_all(action="DESELECT")
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    target = bpy.context.object
    target.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return target


class Interior:
    def __init__(self, root, menu, builder):
        self.menu, self.tools = menu, builder
        self.products = root / "Assets/Party/Art/Props/ShopObjects"
        self.asset, *colors, self.slogan = THEMES[menu["name"]]
        self.palette = {role: self.asset + role for role in ("Accent", "Seat", "Wood", "Floor", "Tile")}
        builder["COLORS"].update({name: code for name, code in zip(self.palette.values(), colors)})
        builder["COLORS"].update(GENERAL)
        self.box = builder["box"]
        self.cyl = builder["cylinder"]
        self.mat = builder["material"]
        self.accent, self.wood = self.palette["Accent"], self.palette["Wood"]
        self.drawings = {}

    def text(self, words, at, height, width, face=0, label="Letra"):
        font = bpy.data.curves.new(label + " tipografía", "FONT")
        font.body, font.size, font.align_x, font.align_y = words, height, "CENTER", "CENTER"
        font.resolution_u = 4
        font.extrude = .001
        obj = bpy.data.objects.new(label, font)
        bpy.context.collection.objects.link(obj)
        obj.location = at
        obj.rotation_euler = (math.pi / 2, 0, face)
        obj.data.materials.append(self.mat("Marfil"))
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.convert(target="MESH")
        obj = bpy.context.object
        width_axis = 0 if face == 0 else 1
        measured = obj.dimensions[width_axis]
        if measured > width:
            obj.scale *= width / measured
        return obj

    def model(self, id_, at, size, tilt=0):
        if id_ not in self.drawings:
            original = add_meshes(self.products / (id_ + ".fbx"))
            for obj in original:
                if obj.type != "MESH":
                    continue
                for index, material in enumerate(obj.data.materials):
                    stem = material.name.split(".")[0]
                    if stem.startswith("R94_") and stem[4:] in self.tools["COLORS"]:
                        obj.data.materials[index] = self.mat(stem[4:])
            self.drawings[id_] = [(obj.data, obj.matrix_world.copy()) for obj in original if obj.type == "MESH"]
            for obj in original:
                bpy.data.objects.remove(obj, do_unlink=True)
        result = []
        placement = (Matrix.Translation(at) @ Matrix.Rotation(tilt, 4, "X")
                     @ Matrix.Diagonal((size, size, size, 1)))
        for mesh, matrix in self.drawings[id_]:
            part = bpy.data.objects.new("Muestra_" + id_, mesh)
            bpy.context.collection.objects.link(part)
            part.matrix_world = placement @ matrix
            result.append(part)
        return result

    def boards(self, labels):
        for x, item in zip((-3.0, 0, 3.0), self.menu["products"]):
            y = 6.46
            self.box("MarcoCarta", (x, y, 3.09), (2.76, .13, 1.01), self.wood, .04)
            self.box("FrenteCarta", (x, y - .073, 3.09), (2.62, .020, .88), "Tinta", .018)
            self.box("AcentoCarta", (x, y - .087, 3.50), (2.54, .011, .045), self.accent, .005)
            self.box("LineaCarta", (x + .34, y - .09, 2.92), (1.37, .01, .010), "Luz", .002)
            self.text(self.menu["subtitle"] if x == 0 else "DE LA CASA", (x + .36, y - .09, 3.33), .124, 1.52)
            label = self.text(labels[item], (x + .35, y - .09, 3.09), .212, 1.60, label="NombrePlato")
            bpy.context.view_layer.update()
            assert label.dimensions.x <= 1.61
            samples = self.model(item, (x - .91, y - .30, 3.00), 2.0, .82)
            lo, hi = bounds(samples)
            assert x - 1.36 < lo[0] <= hi[0] < x - .57 and hi[2] < 3.54, (item, lo, hi)
            for dx in (-1.12, 1.12):
                self.box("SuspensionCarta", (x + dx, y, 3.80), (.018, .018, .45), "Tinta", 0)
        self.box("CabeceraCarta", (0, 6.53, 3.83), (8.72, .12, .35), self.accent, .028)
        self.text(self.menu["name"].upper(), (0, 6.457, 3.83), .235, 7.5, label="MarcaCarta")

    def case(self):
        # La vitrina ocupa la huella del mueble que estaba en este punto.
        x, y = -4.0, 3.20
        self.box("PieVitrina", (x, y, .22), (1.20, .64, .24), self.wood, .025)
        self.box("ZocaloVitrina", (x, y, .46), (1.19, .61, .38), self.accent, .030)
        self.box("BaseVitrina", (x, y, .665), (1.22, .64, .05), self.wood, .012)
        for side in (-1, 1):
            for offset in (-.289, .289):
                self.box("EsquinaVitrina", (x + side * .583, y + offset, 1.02), (.045, .037, .71), "Cobre", .005)
        for h in (.70, 1.01, 1.39):
            self.box("RepisaVitrina", (x, y, h), (1.16, .56, .034), "Azulejo", .006)
        self.box("CubiertaVitrina", (x, y, 1.435), (1.25, .66, .066), self.accent, .022)
        self.box("LuzVitrinaR95", (x, y - .254, 1.39), (1.13, .038, .017), "Luz", .004)
        self.box("VidrioFrontalR95", (x, y - .300, 1.047), (1.126, .014, .68), "Vidrio", 0)
        self.box("LetreroVitrina", (x, y - .324, .51), (1.08, .024, .194), self.wood, .012)
        self.text("RECIÉN HECHO", (x, y - .34, .51), .136, .90)
        products = self.menu["products"]
        for shelf, h in enumerate((.718, 1.028)):
            for index, dx in enumerate((-.34, 0, .34)):
                id_ = products[(index + shelf) % 3]
                self.model(id_, (x + dx, y - .016, h), .88)
        return self.box("R95_Obstacle_Vitrina", (x, y, .785), (1.25, .66, 1.39), "Tinta", 0)

    def welcome_display(self):
        x, y = -4.10, -3.92
        self.box("EnchapeBajo", (x, y, .315), (1.70, 1.13, .43), self.wood, .055)
        self.box("ZocaloExpositor", (x, y, .155), (1.60, 1.025, .10), "Tinta", .016)
        for side in (-1, 1):
            self.box("MontanteExpositor", (x + side * .78, y + .27, .97), (.12, .23, 1.17), self.accent, .028)
        self.box("CubiertaExpositor", (x, y, .561), (1.68, 1.12, .067), "Marfil", .021)
        self.box("EstanteSuperior", (x, y + .20, 1.145), (1.57, .48, .045), self.wood, .016)
        self.box("LamparaEstante", (x, y + .01, 1.115), (1.52, .029, .019), "Luz", .005)
        self.box("MarcaExpositor", (x, y + .259, 1.46), (1.63, .18, .29), self.accent, .045)
        self.text("DE LA CASA", (x, y + .155, 1.46), .158, 1.40)
        for row, z in ((0, .596), (1, 1.169)):
            for i in range(3):
                product = self.menu["products"][(i + row) % 3]
                self.model(product, (x + (i - 1) * .52, y + (.23 if row else -.27), z), 1.17)

        body = self.asset
        if body == "CafePanico":
            self.box("MaquinaDeCafe", (x, y + .10, .84), (.56, .35, .46), self.accent, .034)
            self.box("FrenteMaquina", (x, y - .088, .947), (.52, .043, .20), "Cobre", .021)
            for side in (-1, 1):
                self.cyl("Dosificador", (x + side * .12, y - .122, .80), .035, .042, "Lamina")
                self.cyl("TazaCata", (x + side * .12, y - .12, .653), .040, .086, "Marfil")
        elif body == "DonasPatrullero":
            bpy.ops.mesh.primitive_torus_add(major_segments=20, minor_segments=9, location=(x, y + .19, .873),
                                            major_radius=.171, minor_radius=.064, rotation=(math.pi / 2, 0, 0))
            self.tools["surface"]("InsigniaDona", "Rosa")
            for i in range(11):
                angle = i * math.tau / 11
                self.box("ChispaInsignia", (x + .171 * math.cos(angle), y + .119, .873 + .171 * math.sin(angle)),
                         (.040, .014, .014), "Marfil", .006).rotation_euler.y = -angle
        elif body == "BurgerBandido":
            self.box("VitrinaCaliente", (x, y + .08, .913), (1.34, .47, .38), self.wood, .022)
            self.box("BarraDeCalor", (x, y - .18, 1.02), (1.23, .06, .044), "Luz", .008)
            for k in range(10):
                self.box("VentilaCromada", (x + (k - 4.5) * .112, y - .166, .944), (.066, .016, .027), "Lamina", .004)
        elif body == "PizzeriaFuga":
            for row in range(3):
                for i in range(5):
                    self.box("FachadaLadrillo", (x + (i - 2) * .23, y + .215, .689 + row * .111),
                             (.222, .135, .098), "Tierra" if (i + row) % 2 else self.accent, .007)
            self.model("Pizza", (x, y + .09, .953), 1.55, .60)
        else:
            self.box("FrenteAzulejo", (x, y + .149, .745), (1.25, .38, .28), self.accent, .022)
            for i in range(4):
                rad = (i - 1.5) * .31
                self.cyl("PocilloDeSalsa", (x + rad, y + .13, .933), .105, .115, "Marfil", .11)
                self.cyl("Salsa", (x + rad, y + .13, .993), .09, .008, ("Verde", "Tomate", "Yema", "Limón")[i])
        for side in (-1, 1):
            self.box("FiletePavimento", (x + side * 1.13, -5.23, .125), (.065, 4.8, .005), self.accent, 0)
        self.box("VidrioFrontalR95", (x, y - .548, .840), (1.43, .012, .472), "Vidrio", 0)
        return self.box("R95_Obstacle_Expositor", (x, y, .846), (1.73, 1.16, 1.47), "Tinta", 0)

    def sign(self):
        x, y = 2.6, -10.2
        self.box("PieBienvenida", (x, y, .164), (.54, .54, .13), self.wood, .045)
        self.box("SoporteBienvenida", (x, y, .743), (.10, .105, 1.09), self.wood, .018)
        self.box("CartelBienvenida", (x, y, 1.40), (.59, .070, .49), self.accent, .033)
        self.text("PEDIDOS", (x, y - .042, 1.46), .126, .49)
        self.box("IndicadorDeCaja", (x, y - .047, 1.325), (.20, .016, .030), "Marfil", .004)
        for side in (-1, 1):
            tip = self.box("PuntaIndicador", (x + side * .069, y - .047, 1.36), (.030, .016, .11), "Marfil", .004)
            tip.rotation_euler.y = side * .55
        return self.box("R95_Obstacle_Bienvenida", (x, y, .882), (.59, .54, 1.56), "Tinta", 0)

    def mural(self):
        # Revestimiento detrás de los reservados, cocina vista y mural del salón.
        self.box("PanelDeReservados", (-9.59, -4.2, 2.06), (.09, 10.55, 3.05), self.wood, .01)
        for i in range(31):
            y = -9.24 + i * .335
            self.box("ListonDePared", (-9.525, y, 2.06), (.060, .075, 2.98), self.accent, .007)
        for y, key in ((-7.65, self.menu["products"][0]), (-4.15, self.menu["products"][1]), (-.65, self.menu["products"][2])):
            self.box("MarcoRelieve", (-9.42, y, 2.30), (.105, 1.62, 1.12), "Cobre", .035)
            self.box("LienzoRelieve", (-9.356, y, 2.30), (.037, 1.48, .98), "Tinta", .018)
            # Producto en relieve con repisa, montado por encima del respaldo.
            meshes = self.model(key, (-9.23, y, 2.28), 2.15)
            pivot = Matrix.Translation((-9.23, y, 2.28))
            extra = pivot @ Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Rotation(.70, 4, "X") @ pivot.inverted()
            for part in meshes:
                part.matrix_world = extra @ part.matrix_world
            self.box("LuzMarco", (-9.323, y, 2.80), (.11, 1.45, .038), "Luz", .006)
        self.box("MarcoDelSalon", (9.56, -3.18, 2.73), (.115, 5.70, 1.22), self.wood, .033)
        self.box("PanelDelSalon", (9.485, -3.18, 2.73), (.056, 5.53, 1.12), self.accent, .023)
        self.text(self.menu["name"].upper(), (9.447, -3.18, 2.81), .38, 4.85, -math.pi / 2, "MarcaSalon")
        self.text(self.slogan, (9.447, -3.18, 2.46), .203, 4.5, -math.pi / 2, "SubtituloSalon")

    def front_counter(self):
        self.box("RevestimientoMostrador", (0, 6.456, .57), (8.96, .056, .84), self.wood, .018)
        self.box("TiraMostrador", (0, 6.416, 1.008), (8.98, .036, .031), "Luz", .006)
        for i in range(31):
            self.box("FrenteListonado", (-4.33 + i * .288, 6.419, .59), (.082, .037, .77), self.accent, .006)
        for x in (2.0, -1.0):
            self.box("PlacaPuestoCaja", (x, 6.378, .79), (1.11, .023, .25), "Tinta", .020)
            self.text("PIDE AQUÍ", (x, 6.361, .79), .159, .96)

    def pickup(self):
        # Seis huecos de verdad. La cara oscura es el fondo del hueco, a 43 cm del borde.
        x, y = 6.8, 6.9
        for side in (-1, 1):
            self.box("CostadoRetiro", (x + side * 1.05, y, 1.015), (.10, .60, 1.83), self.wood, .015)
        for level in range(3):
            self.box("EstanteRetiro", (x, y, .27 + level * .795), (1.99, .60, .075), self.wood, .011)
        self.box("FondoRetiro", (x, y + .249, 1.067), (1.992, .076, 1.66), "Tinta", .006)
        for split in (-.345, .345):
            self.box("SeparadorRetiro", (x + split, y - .016, 1.066), (.057, .50, 1.51), self.wood, .006)
        for row in range(2):
            for col, dx in enumerate((-.69, 0, .69)):
                z = .337 + row * .795
                self.box("PlacaCasillero", (x + dx, y - .303, z - .067), (.21, .018, .053), self.accent, .004)
                self.text(str(row * 3 + col + 1), (x + dx, y - .318, z - .067), .047, .12)
                if row:
                    self.model(self.menu["products"][col], (x + dx, y - .06, z), .85)
        self.box("MarcoRetiro", (x, y, 2.075), (2.20, .205, .245), self.accent, .020)
        self.text("RETIRO", (x, y - .111, 2.078), .157, 1.6)
        return self.box("R97_Obstacle_Retiro", (x, y, 1.159), (2.20, .60, 2.116), "Tinta", 0)

    def floor(self):
        # Una malla compartida: una cara por celda y bordes con los mismos vértices.
        nx, ny = 11, 12
        pitch_x, pitch_y = 19.8 / nx, 22.2 / ny
        vertices = [(-9.9 + i * pitch_x, -11.1 + j * pitch_y, .123)
                    for j in range(ny + 1) for i in range(nx + 1)]
        stride = nx + 1
        faces = [(a, a + 1, a + stride + 1, a + stride)
                 for j in range(ny) for a in range(j * stride, j * stride + nx)]
        mesh = bpy.data.meshes.new("Pavimento de una sola superficie")
        mesh.from_pydata(vertices, [], faces)
        mesh.materials.append(self.mat(self.palette["Floor"]))
        mesh.materials.append(self.mat(self.palette["Tile"]))
        for i, face in enumerate(mesh.polygons):
            face.material_index = (i % nx + i // nx) % 2
        result = bpy.data.objects.new("PavimentoR97", mesh)
        bpy.context.collection.objects.link(result)
        return result

    def greenery(self):
        for x, y in ((-8.75, -8.35), (-8.75, -1.47), (8.55, -5.50), (8.55, 1.15)):
            self.cyl("MacetaSuspendida", (x, y, 3.19), .14, .20, "Tierra", .17)
            self.cyl("TensorMaceta", (x, y, 3.61), .012, .72, "Cobre")
            for i in range(7):
                angle = i * math.tau / 7
                length = .15 + (i % 3) * .047
                part = self.tools["round_food"]("Hojas", (x + math.cos(angle) * .10, y + math.sin(angle) * .10, 3.27),
                       (.050, length, .054), "Hoja" if i % 2 else "HojaClara")
                part.rotation_euler = ((i % 3 - 1) * .44, .22, angle)
        for x in (-2.8, 2.1):
            for y in (-3.58, .46):
                self.cyl("TensorLampara", (x, y, 3.78), .014, .43, "Cobre")
                self.cyl("PantallaSuspendida", (x, y, 3.44), .29, .22, self.accent, .11)
                self.cyl("DifusorLampara", (x, y, 3.326), .252, .020, "Luz")


def demo(scene, kit, material_keys, base, interior):
    window = bpy.context.window
    window.scene = scene
    original = add_meshes(base)
    for obj in original:
        if obj.type != "MESH":
            continue
        name = obj.name.split(".")[0]
        if name in {"MenuBoard", "MenuLine", "MenuPrice", "MenuTitle", "MenuWire", "WallGraphic", "WallGraphicText",
                    "CondimentStand", "Dispenser", "Prop_ProductBox"} or name == "BoothFrame" and obj.location.z > 1.1:
            obj.hide_set(True)
            obj.hide_render = True
        key = material_keys.get(name)
        if key:
            obj.data.materials.clear()
            obj.data.materials.append(interior.mat(key))
    for obj in kit:
        if obj.name.startswith("R95_Obstacle") or obj.name.startswith("R95_Vidrio"):
            obj.hide_set(True)
            obj.hide_render = True
    camera_data = bpy.data.cameras.new("Vista desde entrada")
    camera = bpy.data.objects.new("Vista desde entrada", camera_data)
    scene.collection.objects.link(camera)
    camera.location = (1.1, -9.05, 1.8)
    camera.rotation_euler = (Vector((-.8, 3.5, 1.91)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera_data.lens = 22
    scene.camera = camera
    for area in bpy.context.screen.areas:
        if area.type == "VIEW_3D":
            space = area.spaces.active
            space.shading.color_type = "MATERIAL"
            space.region_3d.view_perspective = "CAMERA"
            space.region_3d.view_camera_zoom = 4
            space.overlay.show_overlays = False


def build(root, preview=True):
    scripts = root / "Assets/Party/Art/BlenderScripts"
    recipe = scripts / "build_restaurant_menu.py"
    helpers = {}
    exec(compile(recipe.read_text(encoding="utf8"), str(recipe), "exec"), helpers)
    src = root / "Assets/Party/Art/Props/ShopObjects/restaurant_menus.json"
    food = json.loads(src.read_text(encoding="utf-8-sig"))
    labels = {item["id"]: item["label"] for item in food["items"]}
    labels["Pizza"] = "Pizza familiar"
    out = root / "Assets/Party/Art/City/Shops/RestaurantInteriors"
    out.mkdir(exist_ok=True)
    previous = bpy.context.window.scene
    manifests, example = [], None
    for menu in food["menus"]:
        variant = Interior(root, menu, helpers)
        scene = bpy.data.scenes.new("Interior R95 - " + menu["name"])
        bpy.context.window.scene = scene
        scene.unit_settings.system = "METRIC"
        variant.boards(labels)
        variant.front_counter()
        blockers = [variant.case(), variant.sign(), variant.welcome_display(), variant.pickup()]
        floor = variant.floor()
        variant.mural()
        variant.greenery()
        glass = [obj for obj in scene.objects if obj.type == "MESH" and obj.name.startswith("VidrioFrontalR95")]
        light = [obj for obj in scene.objects if obj.type == "MESH" and obj.data.materials[0] == variant.mat("Luz")]
        visible = [obj for obj in scene.objects if obj.type == "MESH" and obj not in glass + blockers + light + [floor]]
        meshes = [group(visible, "R95_Interior"), group(light, "R95_Difusores"), group(glass, "R95_Vidrio"), floor, *blockers]
        asset = variant.asset
        bpy.ops.object.select_all(action="DESELECT")
        for obj in meshes:
            obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(out / (asset + ".fbx")), use_selection=True,
                                 object_types={"MESH"}, global_scale=1, apply_unit_scale=True,
                                 apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_anim=False)
        p = variant.palette
        keys = {"BoothSeat": p["Seat"], "BoothBack": p["Seat"], "Stool": p["Seat"], "WallBand": p["Accent"],
                "BoothLamp": p["Accent"], "Pendant": p["Accent"], "Awning": p["Accent"], "OrderStripe": p["Accent"],
                "Floor": p["Floor"], "FloorTiles": p["Tile"], "OrderTop": p["Wood"], "CommunalTable": p["Wood"],
                "BoothTable": "Marfil", "OrderCounter": p["Wood"], "PickupSign": p["Accent"]}
        manifests.append(dict(name=menu["name"], asset=asset, finishes=[dict(part=part, material=variant.mat(key).name)
                                                                        for part, key in keys.items()]))
        if asset == "CafePanico":
            example = scene, meshes, keys, variant
        else:
            for obj in meshes:
                if obj.name.startswith("R95_Obstacle"):
                    obj.hide_set(True)
        print(asset, "triángulos", sum(sum(len(p.vertices) - 2 for p in mesh.data.polygons) for mesh in meshes))
    colors = []
    for key, code in helpers["COLORS"].items():
        r, g, b = (int(code[i:i + 2], 16) / 255 for i in (0, 2, 4))
        colors.append(dict(name=helpers["material"](key).name, r=r, g=g, b=b, a=.17 if key == "Vidrio" else 1,
                           metallic=.18 if key == "Cobre" else 0, roughness=.65, emission=.75 if key == "Luz" else 0))
    original_catalog = json.loads((src.parent / "catalog.json").read_text(encoding="utf-8-sig"))
    for item in original_catalog["materials"]:
        colors.append(dict(name=item["name"], **item["color"], metallic=item["metallic"],
                           roughness=item["roughness"], emission=0))
    (out / "interiors.json").write_text(json.dumps(dict(interiors=manifests, materials=colors), ensure_ascii=False, indent=2) + "\n", encoding="utf8")
    if preview and example:
        scene, meshes, keys, variant = example
        demo(scene, meshes, keys, out.parent / "Local_Comida.fbx", variant)
    else:
        bpy.context.window.scene = previous
