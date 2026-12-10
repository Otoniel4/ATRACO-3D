"""Autos de Alarma, versión 3: ocho modelos con silueta propia, conductor visible, luces que brillan y más detalle.

Convenciones para Unity (el juego cambia colores y luces en tiempo de ejecución por nombre de material):
- Alarma_Paint_*: pintura de carrocería; cada auto de la calle recibe un color distinto.
- Alarma_Headlight, Alarma_TailLight, Alarma_Indicator: faros, luces traseras (más fuertes al frenar) e intermitentes.
- Alarma_CarGlass: vidrio semitransparente para ver a quien conduce.
- Seat_Driver, Seat_Passenger y SteeringGrip: donde Unity sienta a un civil del elenco al volante y, a veces, a un acompañante.
Se mantienen: frente hacia -Y, metros, puertas separadas (Door_* con DoorPanel_*), ruedas separadas (Wheel_* con Tire_*),
asientos y punto de carga como vacíos.
Uso: blender -b --factory-startup -P build_vehicles.py [-- --export | --fuel-only | --nozzle-only]
--traffic-doors permite preparar los siete autos de tráfico sin sustituir la boquilla.
--output-art <carpeta> permite verificar una exportación fuera de Assets.
Sin --export solo renderiza la revisión: los FBX del juego se reemplazan cuando Alain aprueba el diseño.
Salida: Art/Vehicles/<auto>.fbx, BlenderSources~/Alarma_Vehicles.blend y Previews~/autos_v3_*.png.
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import alarmart as a  # noqa: E402

# Colores propios de los autos (sRGB) e intensidad de brillo. La pintura de cada modelo es la de la revisión: en la calle varía.
OWN = {"Headlight": ("FFF6D8", 4.0), "TailLight": ("E8322B", 2.5), "Indicator": ("FFA21F", 2.5), "Chrome": ("C9D2D6", 0), "Trim": ("1E252C", 0), "FuelHandle": ("A63A37", 0)}
# nombre, tipo, pintura, largo, ancho, cintura, techo, radio de rueda, techo solar
CARS = [
    ("Car_Sedan", "sedan", "D9534A", 4.5, 1.80, .97, 1.44, .33, False),
    ("Car_Hatchback", "hatch", "2F9C8F", 3.9, 1.74, 1.0, 1.50, .32, True),
    ("Car_SUV", "suv", "4F5D6B", 4.75, 1.94, 1.12, 1.80, .38, True),
    ("Car_Pickup", "pickup", "A33B32", 5.25, 1.96, 1.10, 1.82, .38, False),
    ("Car_Van", "van", "ECECE6", 4.9, 1.92, 1.05, 2.05, .34, False),
    ("Car_Coupe", "coupe", "2D5FD0", 4.45, 1.86, .90, 1.28, .34, False),
    ("Car_Taxi", "taxi", "F2C230", 4.5, 1.80, .97, 1.44, .33, False),
    ("Car_Police", "police", "1F3352", 4.6, 1.82, .97, 1.46, .33, True),
]


REGISTRY = {}


def material(name, hex_color, emission=0.0, alpha=1.0):
    REGISTRY["Alarma_" + name] = (hex_color, emission, alpha)
    m = bpy.data.materials.get("Alarma_" + name)
    if m:
        return m
    m = bpy.data.materials.new("Alarma_" + name)
    color = tuple(a.linear(int(hex_color[i:i + 2], 16) / 255) for i in (0, 2, 4))
    m.diffuse_color = (*color, alpha)
    m.use_nodes = True
    bsdf = next(node for node in m.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = .35 if name.startswith("Paint") else .7
    if emission:
        bsdf.inputs["Emission Color"].default_value = (*color, 1)
        bsdf.inputs["Emission Strength"].default_value = emission
    if alpha < 1:
        bsdf.inputs["Alpha"].default_value = alpha
        m.surface_render_method = "BLENDED"
    return m


def use(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    return obj


def solid(name, profile, x0, x1, mat):
    # Extruye el perfil lateral de la carrocería como un volumen cerrado.
    bm = bmesh.new()
    left = [bm.verts.new((x0, y, z)) for y, z in profile]
    right = [bm.verts.new((x1, y, z)) for y, z in profile]
    bm.faces.new(left)
    bm.faces.new(list(reversed(right)))
    for i in range(len(profile)):
        j = (i + 1) % len(profile)
        bm.faces.new((left[i], left[j], right[j], right[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    data = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name, data)
    a.COLLECTION.objects.link(obj)
    obj.parent = a.ROOT
    data.materials.append(mat)
    return obj


def soften(obj, width=.05, segments=3, angle=30):
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    m = obj.modifiers.new("Suavizado", "BEVEL")
    m.width, m.segments, m.limit_method, m.angle_limit = width, segments, "ANGLE", math.radians(angle)
    bpy.ops.object.modifier_apply(modifier=m.name)


def cut(body, location, size=None, radius=None, depth=None, rotation=None):
    cutter = a.cyl("Corte", location, radius, depth, vertices=20, rotation=rotation) if radius else a.box("Corte", location, size, bevel=0)
    bpy.context.view_layer.objects.active = body
    m = body.modifiers.new("Corte", "BOOLEAN")
    m.operation, m.solver, m.object = "DIFFERENCE", "EXACT", cutter
    bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.data.objects.remove(cutter, do_unlink=True)


def arch_trim(name, x, y, radius, mat):
    # Moldura oscura en media luna sobre el arco de la rueda.
    bm = bmesh.new()
    inner, outer, ring = radius + .06, radius + .13, []
    for k in range(13):
        t = math.pi * k / 12
        ring.append(((y + math.cos(t) * inner, radius + math.sin(t) * inner), (y + math.cos(t) * outer, radius + math.sin(t) * outer)))
    sx = 1 if x > 0 else -1
    for (i0, o0), (i1, o1) in zip(ring, ring[1:]):
        quad = [bm.verts.new((x, *p)) for p in (i0, o0, o1, i1)]
        back = [bm.verts.new((x - sx * .05, *p)) for p in (i0, o0, o1, i1)]
        bm.faces.new(quad if sx > 0 else list(reversed(quad)))
        bm.faces.new((quad[1], back[1], back[2], quad[2]) if sx > 0 else (quad[2], back[2], back[1], quad[1]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.001)
    data = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name, data)
    a.COLLECTION.objects.link(obj)
    obj.parent = a.ROOT
    data.materials.append(mat)
    return obj


def shape(kind, L, belt, roof):
    # Perfiles laterales con curvas suaves: carrocería baja hasta la cintura y cabina de vidrio encima.
    f, r = -L / 2, L / 2
    nose = [(f + .14, .30), (f + .02, .40), (f, .52), (f + .02, .64), (f + .1, .74), (f + .26, .81)]
    tail = [(r - .04, .84), (r, .66), (r - .02, .48), (r - .06, .38), (r - .16, .30)]
    if kind == "suv":
        lower = [(f + .16, .34), (f + .02, .46), (f, .66), (f + .04, .86), (f + .18, belt - .07), (f + 1.1, belt), (r - .12, belt), (r - .02, belt - .1), (r, .62), (r - .04, .44), (r - .16, .34)]
        glass = [(f + 1.1, belt), (f + 1.78, roof), (r - .28, roof), (r - .12, belt)]
    elif kind == "van":
        lower = [(f + .16, .32), (f + .02, .44), (f, .66), (f + .06, .86), (f + .3, belt - .02), (f + .86, belt), (r - .06, belt), (r, belt - .1), (r, .5), (r - .1, .32)]
        glass = [(f + .86, belt), (f + 1.42, roof), (r - .1, roof), (r - .06, belt)]
    elif kind == "pickup":
        lower = [(f + .16, .36), (f + .02, .48), (f, .70), (f + .06, .92), (f + .3, belt), (r - .02, belt), (r, belt - .08), (r, .52), (r - .12, .36)]
        glass = [(f + 1.12, belt), (f + 1.7, roof), (f + 2.62, roof), (f + 2.75, belt)]
    elif kind == "hatch":
        lower = nose + [(f + .46, .87), (f + 1.08, belt), (r - .24, belt), (r - .04, belt - .08)] + tail[1:]
        glass = [(f + 1.08, belt), (f + 1.8, roof), (r - .5, roof), (r - .24, belt)]
    elif kind == "coupe":
        lower = nose + [(f + .5, .82), (f + 1.4, belt), (r - .95, belt), (r - .25, belt - .02)] + tail
        glass = [(f + 1.4, belt), (f + 2.25, roof), (r - 1.55, roof), (r - .95, belt)]
    else:
        lower = nose + [(f + .5, .86), (f + 1.25, belt), (r - 1.05, belt), (r - .3, belt - .03)] + tail
        glass = [(f + 1.25, belt), (f + 2.05, roof), (r - 1.65, roof), (r - 1.05, belt)]
    return lower, glass


def fuel_inlet(body, width, rear_axle, belt, trim):
    # Lado derecho, por encima del arco y detrás de la puerta. La boca entra en la chapa.
    x, y, z = -width / 2, rear_axle + .27, belt - .115
    rotation = (0, math.pi / 2, 0)
    cut(body, (x, y, z), radius=.064, depth=.25, rotation=rotation)
    rim = a.torus("FuelInletTrim", (x - .008, y, z), .063, .013, "Navy", rotation=rotation)
    use(rim, trim)
    liner = []
    for depth, radius in ((.007, .057), (.084, .046)):
        liner.extend((x + depth, y + radius * math.cos(i * math.tau / 16), z + radius * math.sin(i * math.tau / 16)) for i in range(16))
    faces = [(i, (i + 1) % 16, 16 + (i + 1) % 16, 16 + i) for i in range(16)]
    faces.append(tuple(range(31, 15, -1)))
    use(a.mesh("FuelInletRecess", liner, faces), trim)
    a.empty("FuelInlet", (x + .028, y, z))

def glass_surface(name, points, material, parent=None):
    data = bpy.data.meshes.new(name + "_Mesh")
    data.from_pydata(points, [], [tuple(range(len(points)))])
    data.update()
    obj = bpy.data.objects.new(name, data)
    a.COLLECTION.objects.link(obj)
    obj.parent = parent or a.ROOT
    data.materials.append(material)
    bpy.context.view_layer.objects.active = obj
    skin = obj.modifiers.new("Espesor del vidrio", "SOLIDIFY")
    skin.thickness = .009
    bpy.ops.object.modifier_apply(modifier=skin.name)
    return obj


def clip_side_glass(points, edge, after):
    result = []
    for prev, current in zip(points[-1:] + points[:-1], points):
        prev_inside = prev.y >= edge if after else prev.y <= edge
        inside = current.y >= edge if after else current.y <= edge
        if prev_inside != inside:
            result.append(prev.lerp(current, (edge - prev.y) / (current.y - prev.y)))
        if inside:
            result.append(current)
    return result


def windshields(glass, width, glass_mat, rear_mat=None):
    # Cada parabrisas cierra el extremo de la cabina. El vidrio lateral se monta aparte. Alrededor lleva la banda negra
    # serigrafiada (frit) y el burlete de goma, como un vidrio pegado de verdad.
    frit, seal = material("GlassFrit", "101418"), material("GlassSeal", "1A1F24")
    for name, lower, upper, mat in (("Windshield", glass[0], glass[1], glass_mat), ("RearGlass", glass[3], glass[2], rear_mat or glass_mat)):
        corners = [(-width * .48, *lower), (width * .48, *lower), (width * .40, *upper), (-width * .40, *upper)]
        glass_surface(name, corners, mat)
        for i, (p, q) in enumerate(zip(corners, corners[1:] + corners[:1])):
            use(a.beam(f"{name}Frit_{i}", p, q, .03, "Navy"), frit)
            use(a.beam(f"{name}Seal_{i}", p, q, .014, "Navy"), seal)


def side_window(name, glass, width, sign, start, end, glass_mat, trim, hinge=None):
    if end - start < .02:
        return
    profile = [Vector((sign * width * (.48 if i in (0, 3) else .40), y, z))
               for i, (y, z) in enumerate(glass)]
    points = clip_side_glass(clip_side_glass(profile, start, True), end, False)
    if len(points) < 3:
        return
    if hinge is not None:
        points = [point - hinge.location for point in points]
    if True:  # burlete alrededor de todos los vidrios laterales (también los fijos)
        for i, (p, q) in enumerate(zip(points, points[1:] + points[:1])):
            if (q - p).length > .02:
                use(a.beam(f"WindowSeal_{name}_{i}", p, q, .012, "Navy", parent=hinge), trim)
    glass_surface(name, points, glass_mat, hinge)


def export_fuel_nozzle():
    name = "Prop_FuelNozzle"
    a.begin(name, "Vehicles/Fuel")
    trim = material("Trim", *OWN["Trim"])
    metal = material("Chrome", *OWN["Chrome"])
    red = material("FuelHandle", *OWN["FuelHandle"])
    use(a.beam("Spout", (0, .135, 0), (0, 0, 0), .017, vertices=10, material="Metal"), metal)
    use(a.box("HandleBody", (0, .186, -.012), (.086, .131, .083), "Navy", .016), red)
    use(a.beam("HandGrip", (0, .201, -.018), (0, .266, -.103), .032, vertices=8), trim)
    use(a.beam("TriggerGuard", (0, .133, -.051), (0, .248, -.116), .012, vertices=8), trim)
    use(a.beam("HoseCoupler", (0, .257, -.086), (0, .295, -.120), .021, vertices=10), metal)
    a.empty("NozzleGrip", (0, .211, -.043))
    a.empty("HoseCoupling", (0, .295, -.120))
    a.export_asset(name)


def build(name, kind, paint_hex, L, W, belt, roof, radius, passenger, with_fuel_inlet=False):
    root = a.begin(name, "Vehicles")
    root["RigStatus"] = "Modelo estático; puertas, ruedas, conductor y luces listos para dinámica"
    root["Design"] = "v3"
    tag = name.replace("Car_", "")
    paint = material("Paint_" + tag, paint_hex)
    head, tail, amber = (material(k, *OWN[k]) for k in ("Headlight", "TailLight", "Indicator"))
    glass_mat = material("CarGlass", "6A97A3", 0, .32)
    # Atrás polarizado en SUV, furgoneta y patrulla (el nombre contiene «CarGlass»: también se rompe en el juego).
    tint_mat = material("CarGlassTint", "2C3A40", 0, .6) if kind in ("suv", "van", "police") else glass_mat
    seat_mat, cabin_mat = material("Seat", "3A4250"), material("Cabin", "2E3238")
    chrome, trim = material("Chrome", *OWN["Chrome"]), material("Trim", *OWN["Trim"])
    plate = material("Plate", "F2F2EC")
    f, r = -L / 2, L / 2
    front_axle = f + {"hatch": .82, "van": .78, "coupe": 1.02}.get(kind, .95)
    rear_axle = r - {"hatch": .74, "pickup": 1.1, "van": .85}.get(kind, 1.0)
    lower, glass = shape(kind, L, belt, roof)
    front_end = (glass[0][0] + glass[-1][0]) / 2 + (.25 if kind == "coupe" else -.05)
    doors = [("F", glass[0][0] - .02, front_end)]
    if kind != "coupe":
        doors.append(("R", front_end, glass[-1][0] if kind == "pickup" else rear_axle - radius - .12))
    body = solid("Body", lower, -W / 2, W / 2, paint)
    soften(body)
    for y in (front_axle, rear_axle):
        cut(body, (0, y, radius), radius=radius + .07, depth=W + .4, rotation=(0, math.pi / 2, 0))
    if with_fuel_inlet:
        fuel_inlet(body, W, rear_axle, belt, trim)
    if kind == "pickup":
        # Caja de carga abierta detrás de la cabina.
        bed_front = f + 2.95
        cut(body, (0, (bed_front + r - .08) / 2, belt + .18), size=(W - .16, r - .08 - bed_front, .5))
        a.box("BedFloor", (0, (bed_front + r - .08) / 2, belt - .25), (W - .16, r - .1 - bed_front, .04), "Asphalt", 0)
        use(a.box("TailgateHandle", (0, r + .005, belt - .12), (.3, .02, .05), "Navy", .005), chrome)
        a.box("CargoBox", (0, bed_front + .4, belt - .02), (W - .3, .5, .42), "Wood", .02)
    # Cabina abierta por dentro: se ven asientos, tablero y quien conduce.
    cabin_end = glass[-1][0] - .05 if kind != "pickup" else f + 2.78
    cut(body, (0, (glass[0][0] + .12 + cabin_end) / 2, belt - .18), size=(W - .14, cabin_end - glass[0][0] - .12, .9))
    floor_z = belt - .62
    use(a.box("CabinFloor", (0, (glass[0][0] + cabin_end) / 2 + .06, floor_z), (W - .14, cabin_end - glass[0][0] - .12, .04), "Navy", 0), cabin_mat)
    windshields(glass, W, glass_mat, tint_mat)
    roof_front, roof_back = glass[1][0], glass[2][0]
    use(a.box("Roof", (0, (roof_front + roof_back) / 2, roof + .025), (W * .82, roof_back - roof_front + .12, .06), "Navy", .025), paint)
    if kind in ("sedan", "hatch") and passenger:
        use(a.box("Sunroof", (0, (roof_front + roof_back) / 2 - .1, roof + .058), (W * .4, .55, .01), "Navy", 0), trim)
    for side, sx in (("L", 1), ("R", -1)):  # frente -Y: la izquierda del auto es +X
        use(a.beam("PillarA_" + side, (sx * W * .47, glass[0][0] + .06, belt), (sx * W * .39, roof_front + .04, roof), .045, "Navy"), paint)
        use(a.beam("PillarC_" + side, (sx * W * .39, roof_back - .04, roof), (sx * W * .47, glass[-1][0] - .05, belt), .06, "Navy"), paint)
        use(a.beam("PillarB_" + side, (sx * W * .47, front_end, belt + .02), (sx * W * .40, front_end, roof - .02), .035, "Navy"), trim)
        for label, y0, y1 in doors:
            leaf = label + side
            length = y1 - y0
            # Quita la pared de la cabina dentro del vano. El umbral y los pilares siguen en el chasis.
            cut(body, (sx * (W * .5 + .025), (y0 + y1) * .5, (.4 + belt + .08) * .5),
                size=(.30, length - .034, belt + .08 - .40))
            hinge = a.empty("Door_" + leaf, (sx * (W / 2 + .012), y0, belt))
            panel = a.box("DoorPanel_" + leaf, (0, length / 2, -(belt - .40) / 2), (.03, length - .03, belt - .40), "Navy", .012, parent=hinge)
            use(panel, material("Paint_PoliceDoor", "F7F7F2") if kind == "police" else paint)
            use(a.box("DoorTrim_" + leaf, (-sx * .044, length / 2, -.18), (.035, length - .10, .27), "Navy", .012, parent=hinge), cabin_mat)
            use(a.box("Armrest_" + leaf, (-sx * .070, length / 2, -.14), (.06, min(.45, length - .12), .05), "Navy", .01, parent=hinge), seat_mat)
            use(a.box("BeltTrim_" + leaf, (-sx * .035, length / 2, .012), (.075, length - .035, .026), "Navy", .005, parent=hinge), chrome)
            side_window("DoorGlass_" + leaf, glass, W, sx, y0 + .018, y1 - .018, glass_mat if label == "F" else tint_mat, trim, hinge)
            # Panel interior: parlante, manija para cerrar, botonera de ventanas y bolsillo.
            use(a.cyl("DoorSpeaker_" + leaf, (-sx * .066, length * .3, -.32), .065, .012, "Metal", 14, (0, math.pi / 2, 0), parent=hinge), material("Speaker", "2A2F35"))
            use(a.box("DoorPull_" + leaf, (-sx * .09, length * .62, -.08), (.03, .14, .03), "Navy", .008, parent=hinge), chrome)
            use(a.box("WindowSwitch_" + leaf, (-sx * .1, length * .55, -.115), (.04, .1, .012), "Navy", .003, parent=hinge), trim)
            use(a.box("DoorPocket_" + leaf, (-sx * .07, length * .55, -.36), (.03, length * .5, .08), "Navy", .006, parent=hinge), trim)
            if label == "F":
                a.empty("DoorAccess_" + leaf, (sx * (W / 2 + .45), y0 + length * .70, .02))
                use(a.box("Mirror_" + side, (sx * .09, .20, .08), (.1, .17, .11), "Navy", .025, parent=hinge), paint)
                use(a.box("MirrorGlass_" + side, (sx * .09, .286, .08), (.085, .006, .085), "Navy", 0, parent=hinge), material("MirrorGlass", "9FC3D1"))
                use(a.beam("MirrorArm_" + side, (0, .22, .04), (sx * .08, .20, .07), .018, "Navy", parent=hinge), trim)
            for edge in (.01, y1 - y0 - .01):
                use(a.box("DoorSeam_" + label + side, (sx * .017, edge, -(belt - .40) / 2), (.006, .012, belt - .42), "Navy", 0, parent=hinge), trim)
            use(a.box("DoorLine_" + label + side, (sx * .02, length / 2, -.06), (.008, length - .04, .014), "Navy", 0, parent=hinge), trim)
            use(a.box("DoorHandle_" + label + side, (sx * .022, y1 - y0 - .22, -.12), (.03, .16, .035), "Navy", .006, parent=hinge), chrome)
            if kind == "taxi":
                for k in range(int((y1 - y0) / .16)):
                    use(a.box("Checker_" + label + side + str(k), (sx * .02, .1 + k * .16, -.2 - (k % 2) * .06), (.01, .08, .06), "Navy", 0, parent=hinge), trim)
            if kind == "police" and label == "F":
                a.text("PoliceDoor_" + side, "POLICÍA", (sx * .025, (y1 - y0) / 2 + .05, -.2), .16, "Navy", rotation=(math.pi / 2, 0, sx * math.pi / 2), parent=hinge)
        side_window("QuarterGlass_" + side, glass, W, sx, doors[-1][2] + .018, glass[-1][0], tint_mat, trim)
        if kind == "van":
            use(a.box("SlidingRail_" + side, (sx * (W / 2 + .006), front_end + .6, belt + .03), (.02, 1.3, .03), "Navy", 0), trim)
        use(a.box("SideSkirt_" + side, (sx * (W / 2 - .01), (front_axle + rear_axle) / 2, .33), (.05, rear_axle - front_axle - 2 * radius - .22, .09), "Navy", .01), trim)
        for y, label in ((front_axle, "F"), (rear_axle, "R")):
            arch_trim("ArchTrim_" + side + label, sx * (W / 2 + .01), y, radius, trim)
        # Luces: faro con luz de día, intermitentes delantero y lateral, piloto trasero envolvente.
        use(a.box("Headlight_" + side, (sx * W * .32, f + .02, .7), (.38, .06, .11), "Navy", .025), head)
        use(a.box("DayLight_" + side, (sx * W * .32, f + .015, .63), (.3, .05, .025), "Navy", 0), head)
        use(a.box("Indicator_" + side, (sx * W * .45, f + .04, .7), (.09, .05, .09), "Navy", .01), amber)
        use(a.box("SideIndicator_" + side, (sx * (W / 2 + .005), front_axle + radius + .2, .66), (.01, .08, .04), "Navy", 0), amber)
        rear_z = {"suv": .92, "van": .95, "pickup": .9}.get(kind, .76)
        use(a.box("TailLight_" + side, (sx * W * .36, r - .01, rear_z), (.38, .06, .13), "Navy", .025), tail)
        use(a.box("TailWrap_" + side, (sx * (W / 2 - .02), r - .12, rear_z), (.05, .22, .11), "Navy", .01), tail)
        use(a.box("RearIndicator_" + side, (sx * W * .2, r - .005, rear_z), (.1, .04, .08), "Navy", .01), amber)
    tall = kind in ("van", "suv")
    brake_y = r - .08 if tall else glass[3][0] * .77 + glass[2][0] * .23 - .017
    brake_z = roof - .1 if tall else glass[3][1] * .77 + glass[2][1] * .23
    use(a.box("ThirdBrakeLight", (0, brake_y, brake_z), (.4, .03, .04), "Navy", 0), tail)
    # Parachoques, parrilla, patentes y escape.
    use(a.box("FrontBumper", (0, f - .015, .41), (W + .05, .17, .21), "Navy", .05), trim)
    use(a.box("RearBumper", (0, r + .015, .41), (W + .05, .17, .21), "Navy", .05), trim)
    use(a.box("FrontGrille", (0, f - .004, .58), (W * .46, .05, .15), "Navy", .02), trim)
    for z in (.55, .61):
        use(a.box("GrilleBar", (0, f - .03, z), (W * .44, .02, .018), "Navy", 0), chrome)
    use(a.box("PlateFront", (0, f - .105, .41), (.5, .02, .12), "Navy", .005), plate)
    use(a.box("PlateRear", (0, r + .105, .44), (.5, .02, .12), "Navy", .005), plate)
    use(a.cyl("Exhaust", (W * .3, r + .06, .3), .04, .2, "Metal", 8, (math.pi / 2, 0, 0)), chrome)
    # Ruedas separadas: neumático redondeado, llanta de rayos y tapacubos.
    spokes = 6 if kind == "coupe" else 5
    for side, sx in (("L", 1), ("R", -1)):  # frente -Y: la izquierda del auto es +X
        for label, y in (("F", front_axle), ("R", rear_axle)):
            wheel = a.empty("Wheel_" + label + side, (sx * W * .46, y, radius))
            tire = a.cyl("Tire_" + label + side, (0, 0, 0), radius, .25 if kind in ("pickup", "suv", "coupe") else .23, "Rubber", 18, (0, math.pi / 2, 0), parent=wheel)
            soften(tire, .035, 2)
            use(a.cyl("Rim_" + label + side, (sx * .1, 0, 0), radius * .64, .04, "Metal", 16, (0, math.pi / 2, 0), parent=wheel), chrome)
            for k in range(spokes):
                angle = k * math.tau / spokes
                a.box("Spoke_" + label + side + str(k), (sx * .125, math.cos(angle) * radius * .3, math.sin(angle) * radius * .3),
                      (.02, .05, radius * .55), "Asphalt", 0, parent=wheel, rotation=(angle - math.pi / 2, 0, 0))
            a.cyl("Hub_" + label + side, (sx * .13, 0, 0), .06, .03, "Ivory", 8, (0, math.pi / 2, 0), parent=wheel)
    # Interior, conductor y acompañante (el juego decide si va acompañado).
    seat_z = belt - .52  # cojín a la altura real de un asiento: la persona sentada cabe bajo el techo
    seat_y = front_end - (.45 if kind == "coupe" else .2)
    for x in (.42, -.42):
        use(a.box("FrontSeat", (x, seat_y, seat_z - .06), (.5, .52, .14), "Navy", .04), seat_mat)
        use(a.box("SeatBack", (x, seat_y + .3, seat_z + .27), (.48, .12, .58), "Navy", .04), seat_mat)
        use(a.box("Headrest", (x, seat_y + .32, seat_z + .66), (.26, .1, .16), "Navy", .03), seat_mat)
    if kind not in ("coupe", "pickup"):
        use(a.box("RearSeat", (0, seat_y + .95, seat_z - .06), (W * .78, .5, .14), "Navy", .04), seat_mat)
        use(a.box("RearSeatBack", (0, seat_y + 1.22, seat_z + .25), (W * .78, .12, .52), "Navy", .04), seat_mat)
    use(a.box("CenterConsole", (0, seat_y - .1, seat_z), (.2, .7, .22), "Navy", .02), trim)
    use(a.cyl("GearLever", (0, seat_y - .3, seat_z + .2), .012, .16, "Metal", 6), chrome)
    use(a.sphere("GearKnob", (0, seat_y - .3, seat_z + .28), (.03, .03, .03), "Navy", 1), trim)
    use(a.box("Dashboard", (0, glass[0][0] + .28, belt + .02), (W * .84, .32, .16), "Navy", .03), trim)
    use(a.box("InstrumentHood", (.42, glass[0][0] + .38, belt + .1), (.42, .14, .06), "Navy", .02), trim)
    for dx in (-.08, .08):
        use(a.cyl("Dial", (.42 + dx, glass[0][0] + .45, belt + .07), .05, .01, "Metal", 12, (math.radians(80), 0, 0)), material("DialFace", "DDEBF0", 1.0))
    use(a.box("CenterScreen", (0, glass[0][0] + .43, belt + .05), (.24, .02, .12), "Navy", .005), material("Screen", "4FB3FF", 1.5))
    use(a.box("RearViewMirror", (0, glass[0][0] + .62, roof - .1), (.22, .03, .07), "Navy", .01), trim)
    for x in (.42, -.42):
        use(a.box("SunVisor", (x, roof_front + .12, roof - .04), (.38, .16, .02), "Navy", .005), cabin_mat)
    wheel_y = seat_y - .42
    use(a.cyl("SteeringColumn", (.42, wheel_y - .12, seat_z + .36), .03, .3, "Metal", 8, (math.radians(-60), 0, 0)), trim)
    steer = a.torus("SteeringWheel", (.42, wheel_y, seat_z + .46), .17, .025, "Rubber", rotation=(math.radians(65), 0, 0))
    a.empty("Seat_Driver", (.42, seat_y, seat_z))  # a la izquierda: se circula por la derecha
    a.empty("Seat_Passenger", (-.42, seat_y, seat_z))
    a.empty("SteeringGrip", (.42, wheel_y, seat_z + .46))
    a.empty("Trunk_LoadPoint", (0, r - .5, belt - .1))
    if tall:
        for x in (-W * .34, W * .34):
            use(a.box("RoofRail", (x, (roof_front + roof_back) / 2, roof + .09), (.05, roof_back - roof_front, .05), "Navy", .01), chrome)
    if kind == "coupe":
        use(a.box("Spoiler", (0, r - .2, belt + .16), (W * .8, .22, .04), "Navy", .01), paint)
        for x in (-W * .3, W * .3):
            use(a.box("SpoilerLeg", (x, r - .2, belt + .07), (.05, .1, .14), "Navy", .005), trim)
        use(a.box("HoodScoop", (0, f + .95, .9), (.5, .4, .05), "Navy", .02), trim)
    if kind == "pickup":
        use(a.box("BullBar", (0, f - .18, .6), (W * .7, .08, .45), "Navy", .02), trim)
    if kind == "taxi":
        use(a.box("TaxiRoofSign", (0, (roof_front + roof_back) / 2, roof + .16), (.7, .3, .22), "Navy", .04), material("TaxiSign", "FFF7DF", 1.2))
        for y, rot in ((-.152, 0), (.152, math.pi)):
            a.text("TaxiLabel" + ("F" if y < 0 else "B"), "TAXI", (0, (roof_front + roof_back) / 2 + y, roof + .16), .15, "Navy", rotation=(math.pi / 2, 0, rot))
    if kind == "police":
        y = (roof_front + roof_back) / 2
        use(a.box("LightBarBase", (0, y, roof + .08), (1.15, .3, .07), "Navy", .02), trim)
        use(a.box("LightBarRed", (-.31, y, roof + .16), (.5, .3, .12), "Navy", .03), material("SirenRed", "FF3B30", 3))
        use(a.box("LightBarBlue", (.31, y, roof + .16), (.5, .3, .12), "Navy", .03), material("SirenBlue", "2F7BFF", 3))
        use(a.box("PushBar", (0, f - .14, .5), (W * .62, .06, .32), "Navy", .02), trim)
        a.cyl("Antenna", (W * .25, roof_back - .1, roof + .3), .01, .5, "Rubber", 6)
    interior(kind, W, belt, roof, glass, seat_y, seat_z, wheel_y, floor_z, steer, seat_mat, cabin_mat, trim, chrome)
    details(kind, L, W, belt, roof, lower, glass, doors, front_axle, rear_axle, radius, paint, trim, chrome, head, tail)
    return root


def interior(kind, W, belt, roof, glass, seat_y, seat_z, wheel_y, floor_z, steer, seat_mat, cabin_mat, trim, chrome):
    # Interior visible por los vidrios: asientos tapizados en dos tonos, cinturones, pedales, tablero con salidas de aire,
    # guantera y radio, consola con portavasos y freno de mano, techo tapizado y volante con radios. Colores planos.
    insert, bolster = material("SeatInsert", "5A6372"), material("SeatBolster", "2B313B")
    dash_top, belt_mat = material("DashTop", "171B20"), material("SeatBelt", "22262B")
    liner, needle = material("Headliner", "B9B6AE"), material("Needle", "FF5A3C", 1.0)
    g0 = glass[0][0]
    roof_front, roof_back = glass[1][0], glass[2][0]
    for side, x in (("L", .42), ("R", -.42)):
        out = 1 if x > 0 else -1
        # Asiento: laterales más oscuros y centro claro, en el cojín y en el respaldo; varillas del apoyacabezas.
        for k in (-1, 1):
            use(a.box(f"SeatBolster_{side}{k}", (x + k * .21, seat_y, seat_z + .04), (.08, .5, .07), "Navy", .02), bolster)
            use(a.box(f"BackBolster_{side}{k}", (x + k * .2, seat_y + .23, seat_z + .27), (.08, .07, .52), "Navy", .02), bolster)
            use(a.cyl(f"HeadrestPost_{side}{k}", (x + k * .07, seat_y + .31, seat_z + .58), .008, .07, "Metal", 6), chrome)
        use(a.box("SeatInsert_" + side, (x, seat_y - .01, seat_z + .016), (.28, .44, .012), "Navy", .004), insert)
        use(a.box("BackInsert_" + side, (x, seat_y + .236, seat_z + .3), (.28, .012, .44), "Navy", .004), insert)
        # Cinturón guardado contra el pilar y su hebilla junto a la consola.
        bx = out * (W / 2 - .11)
        use(a.beam("SeatBeltStrap_" + side, (bx, seat_y + .34, belt + .32), (bx, seat_y + .3, seat_z + .02), .012, "Navy"), belt_mat)
        use(a.box("BeltBuckle_" + side, (x - out * .27, seat_y + .02, seat_z + .1), (.03, .05, .08), "Navy", .006), chrome)
        # Alfombra.
        use(a.box("FloorMat_" + side, (x, seat_y - .5, floor_z + .025), (.42, .5, .012), "Navy", .003), dark_mat())
    # Pedales del conductor (embrague, freno y acelerador).
    for k, dx in enumerate((-.13, -.02, .1)):
        use(a.box(f"Pedal_{k}", (.42 + dx, wheel_y - .3, floor_z + .14), (.06 if k < 2 else .045, .015, .08 if k < 2 else .12), "Navy", .004,
                  rotation=(math.radians(-25), 0, 0)), chrome)
    # Mampara y paneles laterales bajo el tablero: por dentro no se ve la chapa pintada.
    use(a.box("Firewall", (0, g0 + .15, (floor_z + belt - .06) / 2), (W * .86, .04, belt - .06 - floor_z), "Navy", .01), cabin_mat)
    for x in (W * .45, -W * .45):
        use(a.box("KickPanel", (x, (g0 + seat_y) / 2 - .1, (floor_z + belt - .1) / 2), (.03, seat_y - g0 - .2, belt - .1 - floor_z), "Navy", .01), cabin_mat)
    # Tablero: tapa acolchada, salidas de aire con aletas, guantera, botonera de radio y agujas.
    dash_back = g0 + .44
    use(a.box("DashTop", (0, g0 + .3, belt + .115), (W * .86, .3, .03), "Navy", .01), dash_top)
    for k, x in enumerate((-W * .36, -.13, .13, W * .36)):
        use(a.box(f"Vent_{k}", (x, dash_back + .004, belt + .04), (.14, .012, .065), "Navy", .006), dash_top)
        for z in (-.016, .016):
            use(a.box(f"VentSlat_{k}", (x, dash_back + .012, belt + .04 + z), (.12, .006, .006), "Navy", 0), chrome)
    use(a.box("GloveBox", (-.42, dash_back + .004, belt - .03), (.36, .01, .11), "Navy", .006), cabin_mat)
    use(a.box("GloveHandle", (-.42, dash_back + .012, belt + .0), (.08, .008, .015), "Navy", 0), chrome)
    for k in range(5):
        use(a.box(f"RadioButton_{k}", (-.1 + k * .05, dash_back + .005, belt - .05), (.03, .01, .018), "Navy", .003), trim)
    use(a.box("HazardButton", (0, dash_back + .006, belt + .0), (.035, .01, .02), "Navy", .003), material("Hazard", "E53B2F", .6))
    for dx in (-.08, .08):
        use(a.box("Needle", (.42 + dx, g0 + .456, belt + .075), (.004, .004, .04), "Navy", 0, rotation=(math.radians(-10), math.radians(35 * (1 if dx > 0 else -1)), 0)), needle)
    # Consola: portavasos, freno de mano y apoyabrazos.
    for k, dy in enumerate((-.08, .02)):
        use(a.cyl(f"CupHolder_{k}", (0, seat_y + dy, seat_z + .1), .035, .02, "Metal", 12), dark_mat())
    use(a.beam("Handbrake", (.05, seat_y + .02, seat_z + .11), (.05, seat_y + .24, seat_z + .2), .014, "Navy"), trim)
    use(a.box("ConsoleArmrest", (0, seat_y + .3, seat_z + .16), (.2, .26, .06), "Navy", .02), seat_mat)
    # Techo tapizado, luz de cortesía y manijas.
    use(a.box("Headliner", (0, (roof_front + roof_back) / 2, roof - .012), (W * .8, roof_back - roof_front + .1, .014), "Navy", .005), liner)
    use(a.box("DomeLight", (0, (roof_front + roof_back) / 2 - .2, roof - .022), (.14, .08, .012), "Navy", .003), material("DomeLight", "FFF3D6", .8))
    for x in (W * .38, -W * .38):
        use(a.box("GrabHandle", (x, seat_y + .1, roof - .07), (.025, .16, .03), "Navy", .006), trim)
    # Volante: tres radios y centro con bocina (hijos del volante: giran con él).
    for name, loc, size in (("SpokeL", (.085, 0, 0), (.13, .028, .014)), ("SpokeR", (-.085, 0, 0), (.13, .028, .014)), ("SpokeD", (0, -.085, 0), (.028, .13, .014))):
        use(a.box("Wheel" + name, loc, size, "Navy", .004, parent=steer), trim)
    use(a.cyl("HornPad", (0, 0, .01), .048, .03, "Metal", 14, parent=steer), dash_top)
    # Asientos traseros: costuras y apoyacabezas.
    if kind not in ("coupe", "pickup"):
        for x in (-W * .26, 0, W * .26):
            use(a.box("RearHeadrest", (x, seat_y + 1.25, seat_z + .58), (.24, .09, .14), "Navy", .03), seat_mat)
        for x in (-W * .13, W * .13):
            use(a.box("RearSeam", (x, seat_y + .95, seat_z + .015), (.012, .46, .01), "Navy", 0), bolster)
    # Bandeja trasera en los de baúl.
    if kind in ("sedan", "taxi", "police"):
        use(a.box("RearDeck", (0, glass[3][0] - .15, belt - .01), (W * .8, .3, .02), "Navy", .005), cabin_mat)
    if kind == "police":
        # Reja entre adelante y atrás, radio y computadora sobre la consola.
        cage_y = seat_y + .5
        for k in range(7):
            x = (k - 3) * W * .12
            use(a.beam(f"CageBar_{k}", (x, cage_y, seat_z + .05), (x, cage_y, roof - .03), .008, "Navy"), trim)
        use(a.beam("CageTop", (-W * .38, cage_y, roof - .05), (W * .38, cage_y, roof - .05), .012, "Navy"), trim)
        use(a.box("PoliceLaptop", (0, seat_y - .45, seat_z + .32), (.26, .02, .18), "Navy", .006, rotation=(math.radians(-20), 0, 0)), dash_top)
        use(a.box("PoliceRadio", (0, dash_back - .02, belt - .1), (.18, .06, .05), "Navy", .006), dash_top)
    if kind == "taxi":
        use(a.box("TaxiMeter", (-.15, g0 + .42, belt + .16), (.16, .06, .06), "Navy", .01), material("TaxiMeter", "35D07A", .8))


def dark_mat():
    return material("Intake", "15191D")


def top_z(profile, y):
    # Altura del techo del perfil lateral en «y» (la carrocería, para apoyar piezas encima del capó o el baúl).
    best = 0.0
    for (y0, z0), (y1, z1) in zip(profile, profile[1:] + profile[:1]):
        if min(y0, y1) <= y <= max(y0, y1) and abs(y1 - y0) > 1e-4:
            best = max(best, z0 + (z1 - z0) * (y - y0) / (y1 - y0))
    return best


def details(kind, L, W, belt, roof, lower, glass, doors, front_axle, rear_axle, radius, paint, trim, chrome, head, tail):
    # Detalle extra en colores planos: biseles de faros, parrilla, faros antiniebla, limpiaparabrisas, juntas del capó y
    # del baúl, luces de reversa, difusor, frenos, antena, líneas de carrocería y patentes. Nada de esto se mueve.
    f, r = -L / 2, L / 2
    dark = material("Intake", "15191D")
    caliper = material("Caliper", "B3332E")
    fog = material("FogLight", "FFF2C2", 1.5)
    reverse = material("ReverseLight", "F4F4F0", .6)
    hood_end = glass[0][0] - .06
    hood_start = f + (.32 if kind not in ("suv", "van", "pickup") else .2)
    for side, sx in (("L", 1), ("R", -1)):
        # Juntas del capó a lo largo de sus bordes.
        x = sx * W * .41
        use(a.beam("HoodSeam_" + side, (x, hood_start, top_z(lower, hood_start) + .006), (x, hood_end, top_z(lower, hood_end) + .006), .006, "Navy"), trim)
        # Bisel cromado detrás del faro y dos proyectores.
        use(a.box("HeadlightBezel_" + side, (sx * W * .32, f + .045, .7), (.43, .04, .15), "Navy", .02), trim)
        for k, dx in enumerate((-.09, .09)):
            use(a.cyl(f"ProjectorRing_{side}{k}", (sx * W * .32 + dx, f - .014, .705), .045, .01, "Metal", 14, (math.pi / 2, 0, 0)), dark)
            use(a.cyl(f"Projector_{side}{k}", (sx * W * .32 + dx, f - .02, .705), .03, .01, "Metal", 14, (math.pi / 2, 0, 0)), head)
        # Antiniebla y toma de aire en el parachoques.
        use(a.cyl("FogLight_" + side, (sx * W * .37, f - .105, .38), .04, .02, "Metal", 12, (math.pi / 2, 0, 0)), fog)
        use(a.box("FogBezel_" + side, (sx * W * .37, f - .096, .38), (.13, .01, .09), "Navy", .01), dark)
        # Luz de reversa junto al piloto trasero.
        rear_z = {"suv": .92, "van": .95, "pickup": .9}.get(kind, .76)
        use(a.box("ReverseLight_" + side, (sx * W * .14, r - .002, rear_z - .03), (.12, .03, .05), "Navy", .005), reverse)
        # Línea de carrocería en los guardabarros (en las puertas va con cada puerta).
        line_z = belt - .26
        use(a.box("FenderLine_" + side, (sx * (W / 2 + .004), (f + .35 + doors[0][1]) / 2, line_z), (.008, doors[0][1] - f - .4, .014), "Navy", 0), trim)
        rear_from = doors[-1][2] + .03
        if r - .3 > rear_from:
            use(a.box("QuarterLine_" + side, (sx * (W / 2 + .004), (rear_from + r - .3) / 2, line_z), (.008, r - .3 - rear_from, .014), "Navy", 0), trim)
        # Frenos: disco (gira con la rueda) y mordaza roja fija detrás de los rayos.
        for label, y in (("F", front_axle), ("R", rear_axle)):
            wheel = next((o for o in a.descendants(a.ROOT) if o.name.startswith("Wheel_" + label + side)), None)
            use(a.cyl(f"BrakeDisc_{label}{side}", (sx * .06, 0, 0), radius * .5, .02, "Metal", 14, (0, math.pi / 2, 0), parent=wheel), material("Disc", "8A9196"))
            use(a.box(f"Caliper_{label}{side}", (sx * (W * .46 + .05), y + radius * .22, radius + radius * .22), (.05, .09, .12), "Navy", .01), caliper)
    # Limpiaparabrisas apoyados en la base del parabrisas.
    base_y, base_z = glass[0][0] + .07, belt + .03
    for k, x in enumerate((.42, -.1)):
        use(a.beam(f"Wiper_{k}", (x, base_y, base_z), (x - .5, base_y + .1, base_z + .08), .008, "Navy"), trim)
    # Parrilla con barras verticales, emblema y labio inferior.
    for k in range(7):
        x = (k - 3) * W * .065
        use(a.box(f"GrilleSlat_{k}", (x, f - .028, .58), (.014, .02, .13), "Navy", 0), dark)
    use(a.cyl("Badge", (0, f - .045, .58), .028, .01, "Metal", 16, (math.pi / 2, 0, 0)), chrome)
    use(a.box("LowerIntake", (0, f - .1, .34), (W * .42, .02, .08), "Navy", .01), dark)
    use(a.box("FrontLip", (0, f - .07, .31), (W * .92, .2, .025), "Navy", .005), dark)
    # Atrás: emblema, difusor y, en los de baúl, la junta de la tapa.
    use(a.cyl("RearBadge", (0, r + .004, .86 if kind not in ("suv", "van", "pickup") else 1.0), .028, .01, "Metal", 16, (math.pi / 2, 0, 0)), chrome)
    use(a.box("Diffuser", (0, r + .07, .31), (W * .7, .14, .03), "Navy", .005), dark)
    if kind in ("sedan", "coupe", "taxi", "police"):
        trunk_y = glass[3][0] + .1
        use(a.beam("TrunkSeam", (-W * .4, trunk_y, top_z(lower, trunk_y) + .006), (W * .4, trunk_y, top_z(lower, trunk_y) + .006), .006, "Navy"), trim)
    if kind == "coupe":
        use(a.cyl("Exhaust2", (-W * .3, r + .06, .3), .04, .2, "Metal", 8, (math.pi / 2, 0, 0)), chrome)
    # Antena de aleta en el techo.
    if kind in ("sedan", "hatch", "coupe", "taxi", "suv"):
        use(a.box("SharkFin", (0, glass[2][0] - .12, roof + .09), (.06, .16, .07), "Navy", .02), paint)
    # Patentes con letras (se leen de frente y desde atrás).
    number = f"ALR-{sum(map(ord, kind)) % 900 + 100}"
    a.text("PlateTextFront", number, (0, f - .117, .385), .075, "Navy", rotation=(math.pi / 2, 0, 0))
    a.text("PlateTextRear", number, (0, r + .117, .415), .075, "Navy", rotation=(math.pi / 2, 0, math.pi))


# Pose sentada por direcciones de hueso (espacio del personaje: frente -Y, arriba +Z, izquierda +X). Unity usa la misma regla.
POSE_DRIVE = {"Abdomen": (0, .3, 1), "UpperLeg": (.06, -1, .15), "LowerLeg": (0, -.25, -1), "UpperArm": (-.15, -.8, -.45), "LowerArm": (-.35, -.9, .2)}
POSE_RIDE = dict(POSE_DRIVE, UpperArm=(-.1, -.35, -1), LowerArm=(-.1, -1, -.15))


def seat_character(path, seat, driving):
    from mathutils import Matrix
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    new = set(bpy.data.objects) - before
    arm = next(o for o in new if o.type == "ARMATURE")
    for o in new:
        if o.animation_data:
            o.animation_data_clear()
        if o.name.startswith(("ShoppingBag_", "Grip_")):
            o.hide_render = True
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="POSE")
    pb = arm.pose.bones
    rule = POSE_DRIVE if driving else POSE_RIDE

    def aim(bone, point, desired):
        rot = (point() - pb[bone].head).rotation_difference(Vector(desired))
        h = pb[bone].head.copy()
        pb[bone].matrix = Matrix.Translation(h) @ rot.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb[bone].matrix
        bpy.context.view_layer.update()

    aim("Abdomen", lambda: pb["Torso"].head, rule["Abdomen"])
    for side, sx in (("L", 1), ("R", -1)):
        ankle = pb["LowerLeg." + side].matrix.inverted() @ pb["Foot." + side].head
        mirror = lambda v: (v[0] * sx, v[1], v[2])
        aim("UpperLeg." + side, lambda: pb["LowerLeg." + side].head, mirror(rule["UpperLeg"]))
        aim("LowerLeg." + side, lambda: pb["LowerLeg." + side].matrix @ ankle, rule["LowerLeg"])
        foot = pb["Foot." + side]
        foot.matrix = Matrix.Translation(pb["LowerLeg." + side].matrix @ ankle - foot.head) @ foot.matrix
        bpy.context.view_layer.update()
        aim("UpperArm." + side, lambda: pb["LowerArm." + side].head, mirror(rule["UpperArm"]))
        aim("LowerArm." + side, lambda: pb["Wrist." + side].head, mirror(rule["LowerArm"]))
    bpy.ops.object.mode_set(mode="OBJECT")
    hips = arm.matrix_world @ pb["Hips"].head
    target = seat.matrix_world.translation + Vector((0, .08, .04))  # cadera sobre el cojín: la cabeza queda bajo el techo
    arm.location += target - hips


def review(names):
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = 1800, 900
    if hasattr(scene, "eevee"):
        scene.eevee.taa_render_samples = 32
    world = bpy.data.worlds.new("Estudio")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (.55, .64, .74, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = .7
    scene.world = world
    sun = bpy.data.objects.new("Sol", bpy.data.lights.new("Sol", "SUN"))
    sun.data.energy = 3.2
    sun.rotation_euler = (math.radians(55), 0, math.radians(35))
    scene.collection.objects.link(sun)
    floor = bpy.data.meshes.new("Suelo")
    floor.from_pydata([(-20, -25, 0), (60, -25, 0), (60, 25, 0), (-20, 25, 0)], [], [(0, 1, 2, 3)])
    ground = bpy.data.objects.new("Suelo", floor)
    scene.collection.objects.link(ground)
    ground.data.materials.append(material("Asfalto", "3B434A"))
    # Un civil del elenco al volante de cada auto y acompañante en algunos, como los sentará Unity.
    bpy.context.view_layer.update()
    cast = [p for p in sorted((a.ART / "Characters" / "Cast").glob("NPC0*.fbx")) + [a.ART / "Characters" / "Cast" / "NPC10_Cardigan.fbx"] if p.exists()]
    for i, name in enumerate(names if cast else []):
        parts = a.descendants(a.CATALOG[name]["root"])
        seat_character(cast[i % len(cast)], next(o for o in parts if o.name.startswith("Seat_Driver")), True)
        if i % 2:
            seat_character(cast[(i + 5) % len(cast)], next(o for o in parts if o.name.startswith("Seat_Passenger")), False)
    cam = bpy.data.objects.new("Camara", bpy.data.cameras.new("Camara"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    out = a.ART / "Previews~"
    out.mkdir(exist_ok=True)
    mid = (len(names) - 1) * 2.4
    shots = (("frente", (-6, -24, 9), (mid, 0, .7), 50), ("atras", (mid * 2 + 6, 22, 9), (mid, 0, .7), 50),
             ("conductor", (2.4, -4.4, 1.6), (.3, -.3, .9), 40), ("detalle", (5.9, -6.2, 1.6), (4.8, 0, .8), 45),
             ("arriba", (28.8 + 1.5, -4.5, 5.2), (28.8, 0, .6), 40),
             # Interior: desde el asiento trasero del sedán hacia el tablero, desde la ventana y la reja de la patrulla.
             ("interior", (0, .62, 1.18), (.15, -1.2, .85), 24), ("interior_lado", (2.1, -.2, 1.35), (0, -.35, .75), 30),
             ("interior_policia", (33.6 + .2, .8, 1.2), (33.6, -1.2, .85), 24))
    for label, eye, target, lens in shots:
        cam.location = eye
        cam.data.lens = lens
        cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = str(out / f"autos_v4_{label}.png")
        bpy.ops.render.render(write_still=True)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    a.new_scene("Vehicles")
    if "--output-art" in sys.argv:
        a.ART = Path(sys.argv[sys.argv.index("--output-art") + 1]).resolve()
        (a.ART / "Vehicles" / "Fuel").mkdir(parents=True, exist_ok=True)
    if "--nozzle-only" in sys.argv:
        export_fuel_nozzle()
        return
    names = []
    traffic_doors = "--traffic-doors" in sys.argv
    fuel_only = "--fuel-only" in sys.argv or traffic_doors
    for car in CARS:
        if fuel_only and car[1] == "police":
            continue
        build(*car, with_fuel_inlet=fuel_only)
        names.append(car[0])
        meshes = [o for o in a.descendants(a.CATALOG[car[0]]["root"]) if o.type == "MESH"]
        triangles = sum(len(p.vertices) - 2 for o in meshes for p in o.data.polygons)
        if fuel_only:
            a.CATALOG[car[0]]["category"] = "Vehicles/Fuel"
        path = a.export_asset(car[0]) if "--export" in sys.argv or fuel_only else "sin exportar"
        print("AUTO", car[0], len(meshes), "piezas", triangles, "triángulos", path)
    if fuel_only:
        if not traffic_doors:
            export_fuel_nozzle()
        print("BOCAS_DE_CARGA", names)
        return
    if "--export" in sys.argv:
        material("FuelHandle", *OWN["FuelHandle"])
        # Colores propios para Unity (sRGB); el brillo se reduce porque Unity no usa el mismo motor de luz.
        entries = [dict(name=n, r=int(h[0:2], 16) / 255, g=int(h[2:4], 16) / 255, b=int(h[4:6], 16) / 255, a=al, metallic=0,
                        roughness=.4 if "Paint" in n else .75, emission=round(e * .5, 2)) for n, (h, e, al) in sorted(REGISTRY.items()) if n != "Alarma_Asfalto"]
        (a.ART / "Vehicles" / "vehicle_materials.json").write_text(__import__("json").dumps(dict(materials=entries), indent=1), encoding="utf-8")
        print("COLORES", len(entries))
    a.arrange(names, len(names), (2.4 * 2, 0))
    bpy.ops.wm.save_as_mainfile(filepath=str(a.ART / "BlenderSources~" / "Alarma_Vehicles.blend"))
    review(names)
    print("AUTOS_V3", names)


if __name__ == "__main__":
    main()
