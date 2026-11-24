"""Utensilios del personal del restaurante, en metros y con apoyo al nivel de la mesa."""
import json
import math

import bpy


def build(root):
    recipe = root / "Assets/Party/Art/BlenderScripts/build_restaurant_menu.py"
    helpers = {}
    exec(compile(recipe.read_text(encoding="utf8"), str(recipe), "exec"), helpers)
    colors = {"AceroCocina": "BAC6C4", "MangoCocina": "38332F", "PañoCocina": "619A87",
              "CarcasaCafe": "4B8179", "Termometro": "BD7148", "TelaTripe": "4D2847",
              "BordeUniforme": "F0DCD2", "MaderaTrabajo": "A16B4A", "GlaseadoCocina": "E09096"}
    helpers["COLORS"].update(colors)
    box, cyl = helpers["box"], helpers["cylinder"]
    window = bpy.context.window
    previous = window.scene
    scene = bpy.data.scenes.new("Herramientas de restaurante R97")
    window.scene = scene
    scene.unit_settings.system = "METRIC"
    folder = root / "Assets/Party/Art/City/Shops/RestaurantInteriors"
    try:
        def tool(name, make, x):
            before = set(scene.objects)
            make()
            parts = sorted(set(scene.objects) - before, key=lambda obj: obj.name)
            bpy.ops.object.select_all(action="DESELECT")
            for part in parts:
                part.select_set(True)
            bpy.ops.export_scene.fbx(filepath=str(folder / (name + ".fbx")), use_selection=True,
                                     object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
                                     apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_anim=False)
            for part in parts:
                part.location.x += x

        def spatula():
            box("Mango", (0, -.050, .012), (.028, .107, .023), "MangoCocina", .005)
            box("Vastago", (0, .031, .010), (.013, .073, .012), "AceroCocina", .003)
            for x in (-.018, 0, .018):
                box("PaletaRanurada", (x, .092, .006), (.014, .062, .010), "AceroCocina", .003)
            box("BordePaleta", (0, .118, .006), (.052, .011, .010), "AceroCocina", .003)
            for y in (-.071, -.041):
                cyl("Remache", (0, y, .025), .004, .003, "AceroCocina")

        def tongs():
            box("MangoDePinzas", (0, -.047, .017), (.030, .100, .032), "MangoCocina", .008)
            for side in (-1, 1):
                parts = [box("BrazoDePinzas", (side * .024, .054, .017), (.012, .157, .014), "AceroCocina", .004, -side * .17)]
                for tooth in range(4):
                    parts.append(box("BocaDePinzas", (side * (.029 + tooth * .003), .104 + tooth * .009, .014),
                                     (.021, .007, .014), "AceroCocina", .003))
                bpy.ops.object.select_all(action="DESELECT")
                for part in parts:
                    part.select_set(True)
                bpy.context.view_layer.objects.active = parts[0]
                bpy.ops.object.join()
                jaw = parts[0]
                jaw.name = "MordazaDerecha" if side == 1 else "MordazaIzquierda"
                pivot = (side * .011, -.022, .017)
                coordinates = [jaw.matrix_world @ vertex.co for vertex in jaw.data.vertices]
                jaw.location = pivot
                jaw.rotation_euler = (0, 0, 0)
                for vertex, coordinate in zip(jaw.data.vertices, coordinates):
                    vertex.co = coordinate - jaw.location

        def worktop():
            box("ZocaloTrabajo", (0, 0, .081), (.84, .51, .162), "MangoCocina", .016)
            box("CubiertaDeAcero", (0, 0, .249), (.88, .56, .062), "AceroCocina", .013)
            box("CajonTrabajo", (0, 0, .195), (.85, .51, .065), "MangoCocina", .010)
            box("BarraDeManijas", (0, -.254, .212), (.47, .021, .023), "AceroCocina", .006)
            for x in (-.32, .32):
                box("Reborde", (x, .217, .292), (.22, .065, .033), "AceroCocina", .007)
            for x in (-.17, .17):
                box("TablaDeTrabajo", (x, -.023, .292), (.30, .29, .023), "MaderaTrabajo", .014)

        def dispatch_counter():
            box("CuerpoDespacho", (0, 0, .62), (.79, .66, 1.04), "TelaTripe", .024)
            box("CubiertaDespacho", (0, 0, 1.16), (.85, .72, .05), "AceroCocina", .012)
            box("AgarreDespacho", (0, -.335, 1.04), (.55, .025, .025), "AceroCocina", .005)
            for x in (-.32, .32):
                box("ZocaloDespacho", (x, 0, .11), (.08, .60, .08), "MangoCocina", .008)

        def uniform():
            rows = ((-.24, .138), (-.21, .157), (-.065, .155), (.035, .138), (.107, .098), (.225, .089))
            vertices = [(side * width, -.038 + abs(side) * .021, z) for z, width in rows for side in (-1, 0, 1)]
            faces = [(i, i + 1, i + 4, i + 3) for i in range(3 * (len(rows) - 1)) if i % 3 != 2]
            mesh = bpy.data.meshes.new("Corte curvo de delantal")
            mesh.from_pydata(vertices, [], faces)
            mesh.materials.append(helpers["material"]("TelaTripe"))
            front = bpy.data.objects.new("FrenteDelantal", mesh)
            scene.collection.objects.link(front)
            thickness = front.modifiers.new("Grosor de tela", "SOLIDIFY")
            thickness.thickness = .004
            box("CosturaDelantal", (0, -.041, -.217), (.252, .005, .009), "BordeUniforme", .002)
            box("Bolsillo", (.037, -.053, -.041), (.120, .012, .086), "BordeUniforme", .010)
            box("BolsilloTela", (.037, -.062, -.044), (.101, .011, .068), "TelaTripe", .007)
            for side in (-1, 1):
                box("Tirante", (side * .069, -.015, .232), (.021, .021, .083), "BordeUniforme", .005)

        def cap():
            cyl("BandaDeCofia", (0, 0, .014), .134, .028, "TelaTripe").scale.y = 1.30
            cyl("CuerpoDeCofia", (0, 0, .104), .135, .154, "BordeUniforme", .143).scale.y = 1.30
            cyl("TapaDeCofia", (0, 0, .193), .143, .024, "BordeUniforme", .118).scale.y = 1.30

        def sample():
            cyl("PorcionDePreparacion", (0, 0, .014), .031, .028, "Masa", .028)
            cyl("CubiertaDePreparacion", (0, 0, .028), .026, .006, "GlaseadoCocina", .023)

        def cloth():
            box("PanoDoblado", (0, 0, .009), (.105, .113, .017), "PañoCocina", .011)
            box("Doblez", (0, .043, .017), (.087, .020, .010), "PañoCocina", .004)
            box("BordeDelPano", (0, -.036, .018), (.090, .010, .004), "Papel", .002)

        def tray():
            helpers["tray"]("Carton")
            box("CajaDeDespacho", (0, .006, .048), (.171, .105, .065), "Papel", .008)
            box("EtiquetaDePedido", (0, -.019, .082), (.070, .027, .002), "Crema", .002)
            box("SelloDePapel", (0, -.045, .065), (.038, .030, .029), "Azul", .002)

        def brewer():
            box("PlanchaDeGoteo", (0, 0, .021), (.55, .34, .041), "AceroCocina", .017)
            box("EspaldaCafe", (0, .104, .233), (.50, .101, .43), "CarcasaCafe", .028)
            for side in (-1, 1):
                box("LateralCafe", (side * .225, .030, .236), (.092, .224, .412), "CarcasaCafe", .023)
            box("CabezalCafe", (0, -.017, .417), (.51, .28, .096), "CarcasaCafe", .025)
            box("BotoneraCafe", (0, -.161, .420), (.323, .018, .069), "MangoCocina", .010)
            for x in (-.085, 0, .085):
                cyl("BotonDeCafe", (x, -.174, .421), .014, .010, "Termometro").rotation_euler.x = 1.5708
            cyl("SalidaDeCafe", (0, -.075, .315), .018, .047, "AceroCocina")
            cyl("ChorroDeCafe", (0, -.075, .219), .0032, .149, "Cafe")
            for x in (-.105, -.070, -.035, 0, .035, .070, .105):
                box("CanalDeGoteo", (x, -.042, .044), (.014, .139, .005), "MangoCocina", .001)

        def coffee_base():
            box("BaseDeBarista", (0, 0, .146), (1.31, .64, .292), "TelaTripe", .021)
            box("CubiertaDeBarista", (0, 0, .286), (1.34, .65, .028), "AceroCocina", .009)
            box("CajonDeBarista", (0, -.326, .164), (.79, .025, .098), "CarcasaCafe", .009)

        def cup():
            rims = ((.034, 0), (.048, .105), (.044, .105), (.030, .012))
            n = 18
            vertices = [(r * math.cos(i * math.tau / n), r * math.sin(i * math.tau / n), z)
                        for r, z in rims for i in range(n)]
            faces = [tuple(reversed(range(n))), tuple(range(n * 3, n * 4))]
            for band in range(3):
                faces.extend((band*n+i, band*n+(i+1)%n, (band+1)*n+(i+1)%n, (band+1)*n+i) for i in range(n))
            mesh = bpy.data.meshes.new("VasoHueco")
            mesh.from_pydata(vertices, [], faces)
            mesh.update()
            obj = bpy.data.objects.new("VasoHueco", mesh)
            scene.collection.objects.link(obj)
            mesh.materials.append(helpers["material"]("Papel"))
            cyl("CafeServido", (0, 0, .062), .039, .004, "Cafe")

        tool("EspatulaCocina", spatula, -.53)
        tool("PanoMesa", cloth, -.25)
        tool("BandejaDespacho", tray, .05)
        tool("MaquinaCafeServicio", brewer, .59)
        tool("VasoPreparacion", cup, .96)
        tool("PinzasServicio", tongs, -.85)
        tool("MesaPreparacion", worktop, -1.55)
        tool("DelantalComida", uniform, 1.23)
        tool("CofiaCocina", cap, 1.52)
        tool("PorcionesPreparacion", sample, 1.83)
        tool("MesaDespacho", dispatch_counter, -2.4)
        tool("BaseBarista", coffee_base, 2.2)
        palette = []
        for key, color in colors.items():
            r, g, b = (int(color[i:i + 2], 16) / 255 for i in (0, 2, 4))
            palette.append(dict(name=helpers["material"](key).name, r=r, g=g, b=b, a=1,
                                metallic=.22 if key == "AceroCocina" else 0, roughness=.7, emission=0))
        (folder / "kitchen_materials.json").write_text(json.dumps(dict(materials=palette), ensure_ascii=False,
                                                                  indent=2) + "\n", encoding="utf8")
        bpy.ops.object.select_all(action="DESELECT")
    except Exception:
        window.scene = previous
        raise
