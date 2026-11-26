"""Puestos y curvas de servicio de Donas El Patrullero. Ejecutar en Blender."""
import json
import math

import bpy


def build(root, output=None):
    art = root / 'Assets/Party/Art'
    out = output or art / 'City/Shops/RestaurantInteriors'
    out.mkdir(parents=True, exist_ok=True)
    helper = art / 'BlenderScripts/build_restaurant_menu.py'
    scope = {'__file__': str(helper), '__name__': 'service_helpers'}
    exec(compile(helper.read_text(encoding='utf-8'), str(helper), 'exec'), scope)
    colors = {'ServicioAcero': 'B4BFC5', 'ServicioGrafito': '30383E', 'ServicioCobre': 'C1783C',
              'ServicioFrambuesa': 'AD4F65', 'ServicioOro': 'D69C46', 'ServicioVerde': '5DADA2'}
    scope['COLORS'].update(colors)
    box, cone = scope['box'], scope['cylinder']
    scene = bpy.data.scenes.new('Cocina | Puestos de servicio')
    bpy.context.window.scene = scene
    scene.unit_settings.system = 'METRIC'

    def export(name, move, make):
        before = set(scene.objects)
        make()
        pieces = sorted(set(scene.objects) - before, key=lambda item: item.name)
        bpy.ops.object.select_all(action='DESELECT')
        for piece in pieces: piece.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(out / (name + '.fbx')), use_selection=True, object_types={'MESH'},
                                 axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                                 apply_scale_options='FBX_SCALE_UNITS', bake_anim=False)
        for piece in pieces: piece.location.x += move

    def fryer():
        box('FrenteFreidora', (0, .088, .052), (.403, .225, .104), 'ServicioGrafito', .010)
        box('Pasamanos', (0, -.026, .042), (.405, .025, .027), 'ServicioAcero', .004)
        box('Aceite', (-.075, -.018, .106), (.183, .166, .010), 'ServicioOro', .008)
        for x in (-.177, .027):
            box('BordeFreidora', (x, -.018, .119), (.022, .20, .026), 'ServicioAcero', .004)
        for y in (-.113, .077):
            box('MarcoFreidora', (-.075, y, .119), (.224, .021, .027), 'ServicioAcero', .006)
        for i in range(6):
            box('ListonEscurridor', (.12, -.096 + i * .026, .112), (.126, .009, .011), 'ServicioAcero', .003)
        for x in (.112, .154):
            cone('ControlFreidora', (x, .132, .111), .010, .016, 'ServicioCobre')

    def glaze():
        box('BaseGlaseado', (0, .005, .029), (.425, .285, .057), 'ServicioGrafito', .018)
        box('InsertoDeAcero', (0, .005, .061), (.405, .265, .016), 'ServicioAcero', .013)
        cone('CuencoGlaseado', (-.081, .007, .080), .065, .045, 'ServicioAcero', .092)
        cone('GlaseadoFresa', (-.081, .007, .103), .073, .005, 'ServicioFrambuesa')
        for i in range(6):
            box('Enfriador', (.113, -.079 + i * .03, .088), (.144, .012, .010), 'ServicioAcero', .003)
        for x, mat in ((.09, 'ServicioCobre'), (.15, 'ServicioFrambuesa')):
            cone('BoteDecoracion', (x, .103, .124), .025, .102, mat)

    def pass_shelf():
        box('PedestalPase', (0, 0, -.550), (.145, .147, 1.100), 'ServicioGrafito', .012)
        box('AnclajeAlPiso', (0, 0, -1.085), (.23, .215, .030), 'ServicioAcero', .007)
        box('BasePase', (0, 0, .026), (.32, .25, .052), 'ServicioGrafito', .010)
        box('CorchoDeApoyo', (0, 0, .058), (.288, .223, .015), 'ServicioCobre', .010)
        for y in (-.112, .112):
            box('CantoPase', (0, y, .065), (.30, .021, .018), 'ServicioAcero', .004)
        box('LectorPase', (0, .079, .080), (.113, .037, .025), 'ServicioVerde', .006)
        placard('CAFÉ', -.126, .030, .228, .047)

    def placard(caption, front, height, width, letter_size):
        box('PlacaAtornillada', (0, front, height), (width + .032, .018, letter_size * 1.5),
            'ServicioGrafito', .005)
        for side in (-1, 1):
            pin = cone('Remache', (side * (width * .5 + .006), front - .011, height),
                       .004, .005, 'ServicioAcero')
            pin.rotation_euler.x = math.pi / 2
        font = bpy.data.curves.new(caption, 'FONT')
        font.body, font.size, font.align_x, font.align_y = caption, letter_size, 'CENTER', 'CENTER'
        font.extrude, font.resolution_u = .0007, 4
        lettering = bpy.data.objects.new('Texto ' + caption, font)
        scene.collection.objects.link(lettering)
        lettering.location = (0, front - .010, height)
        lettering.rotation_euler.x = math.pi / 2
        lettering.data.materials.append(scope['material']('Crema'))
        bpy.ops.object.select_all(action='DESELECT')
        lettering.select_set(True)
        bpy.context.view_layer.objects.active = lettering
        bpy.ops.object.convert(target='MESH')
        lettering = bpy.context.object
        measured = lettering.dimensions.x
        if measured > width:
            lettering.scale *= width / measured

    def pickup_counter():
        box('CuerpoDespacho', (0, 0, .625), (.79, .66, 1.08), 'ServicioGrafito', .025)
        box('CubiertaDespacho', (0, 0, 1.16), (.85, .72, .05), 'ServicioAcero', .012)
        box('Zocalo', (0, .014, .070), (.73, .58, .14), 'ServicioGrafito', .012)
        box('FrenteListonado', (0, -.329, .54), (.72, .026, .61), 'ServicioFrambuesa', .015)
        for x in range(-6, 7):
            box('Ranura', (x * .052, -.346, .55), (.012, .014, .51), 'ServicioGrafito', .003)
        placard('RETIRO DE PEDIDOS', -.335, .975, .66, .069)

    def coffee_counter():
        box('CuerpoCafe', (0, 0, .613), (1.28, .62, 1.17), 'ServicioGrafito', .026)
        box('CubiertaCafe', (0, 0, 1.18), (1.31, .65, .04), 'ServicioAcero', .012)
        box('Zocalo', (0, .015, .065), (1.21, .55, .13), 'ServicioGrafito', .012)
        for x in (-.312, .312):
            box('PuertaCafe', (x, -.311, .55), (.593, .035, .86), 'ServicioFrambuesa', .017)
        for x in (-.083, .083):
            box('AsaCafe', (x, -.338, .80), (.027, .028, .13), 'ServicioAcero', .006)

    def condiment_counter():
        box('CuerpoAderezos', (0, 0, .448), (1.94, .73, .85), 'ServicioGrafito', .030)
        box('ZocaloAderezos', (0, .008, .072), (1.86, .65, .144), 'ServicioGrafito', .014)
        box('CubiertaAderezos', (0, 0, .884), (2.0, .8, .050), 'ServicioAcero', .014)
        box('RespaldoAderezos', (0, .337, 1.01), (1.98, .06, .25), 'ServicioFrambuesa', .012)
        for side in (-1, 1):
            box('PuertaAderezos', (side * .48, -.361, .48), (.90, .024, .60), 'ServicioFrambuesa', .018)
            box('Tirador', (side * .48, -.381, .69), (.20, .026, .029), 'ServicioAcero', .006)
        box('BandejaAderezos', (0, -.006, .921), (1.38, .37, .023), 'ServicioGrafito', .019)
        for i, color in enumerate(('ServicioFrambuesa', 'ServicioOro', 'ServicioVerde')):
            x = (i - 1) * .40
            cone('DispensadorAderezos', (x, 0, 1.066), .088, .268, color)
            cone('TapaAderezos', (x, 0, 1.211), .091, .033, 'ServicioAcero')
            box('BoquillaAderezos', (x, -.051, 1.25), (.041, .161, .027), 'ServicioGrafito', .006)
        placard('ADEREZOS', -.380, .808, .51, .064)

    def high_table():
        box('CubiertaServicio', (0, 0, 1.009), (1.00, 4.40, .062), 'ServicioAcero', .018)
        box('EncimeraServicio', (0, 0, 1.032), (.958, 4.355, .023), 'ServicioGrafito', .010)
        for y in (-1.53, 0, 1.53):
            box('PieServicio', (0, y, .504), (.13, .13, 1.008), 'ServicioGrafito', .011)
            box('BaseServicio', (0, y, .047), (.62, .18, .09), 'ServicioGrafito', .011)
        box('Travesano', (0, 0, .209), (.088, 3.17, .087), 'ServicioAcero', .008)

    def dish_tub():
        box('FondoBatea', (0, 0, .012), (.54, .46, .024), 'ServicioGrafito', .010)
        for x in (-.26, .26):
            box('CostadoBatea', (x, 0, .027), (.020, .46, .030), 'ServicioVerde', .008)
        for y in (-.22, .22):
            box('CantoBatea', (0, y, .027), (.50, .018, .030), 'ServicioVerde', .008)
            box('AsaBatea', (0, y, .033), (.105, .038, .021), 'ServicioAcero', .006)

    def staff_wash():
        box('ZocaloLavado', (0, 0, .085), (.56, 1.55, .17), 'ServicioGrafito', .015)
        box('CuerpoLavado', (0, 0, .51), (.61, 1.60, .85), 'ServicioGrafito', .019)
        for y in (-.55, 0, .55):
            box('PuertaLavado', (-.315, y, .58), (.032, .50, .73), 'ServicioAcero', .018)
            box('TiradorLavado', (-.340, y, .813), (.034, .17, .03), 'ServicioGrafito', .009)
        box('Escurridor', (0, -.430, 1.089), (.68, .80, .062), 'ServicioAcero', .015)
        box('ApoyoTraseroLavado', (0, .735, 1.089), (.68, .19, .062), 'ServicioAcero', .015)
        for x in (-.30, .30):
            box('BordeCubeta', (x, .305, 1.089), (.08, .67, .062), 'ServicioAcero', .010)
        for x in (-.282, .282):
            box('ParedCubeta', (x, .305, 1.021), (.030, .67, .155), 'ServicioAcero', .008)
        for y in (-.022, .632):
            box('ParedCubeta', (0, y, 1.021), (.54, .028, .155), 'ServicioAcero', .008)
        box('BaseCubeta', (0, .305, .955), (.54, .67, .026), 'ServicioAcero', .021)
        cone('Sumidero', (0, .305, .970), .042, .006, 'ServicioGrafito')
        for i in range(5):
            box('RanuraSumidero', ((i - 2) * .013, .305, .974), (.005, .048, .002), 'ServicioAcero', .001)
        box('SalpicaderoLavado', (.33, 0, 1.23), (.042, 1.66, .25), 'ServicioAcero', .009)
        cone('BaseGrifoLavado', (.255, .34, 1.175), .043, .11, 'ServicioAcero')
        cone('ColumnaGrifoLavado', (.255, .34, 1.28), .022, .23, 'ServicioAcero')
        spout = cone('CuelloGrifoLavado', (.154, .34, 1.384), .020, .23, 'ServicioAcero')
        spout.rotation_euler.y = math.pi / 2
        cone('SalidaGrifoLavado', (.041, .34, 1.363), .024, .05, 'ServicioAcero')
        box('TabiqueLavado', (.07, -1.075, 1.10), (1.45, .12, 2.0), 'ServicioGrafito', .026)
        box('AcentoTabiqueLavado', (.07, -1.143, 1.665), (1.39, .025, .085), 'ServicioVerde', .007)
        placard('SOLO PERSONAL', -1.148, 1.878, .69, .073)

    def doughnut():
        bpy.ops.mesh.primitive_torus_add(major_radius=.026, minor_radius=.011, major_segments=20, minor_segments=10,
                                         location=(0, 0, .011))
        ring = bpy.context.object
        ring.name = 'MasaDeDona'
        ring.data.materials.append(scope['material']('Masa'))
        bpy.ops.mesh.primitive_torus_add(major_radius=.025, minor_radius=.010, major_segments=20, minor_segments=8,
                                         location=(0, 0, .017))
        icing = bpy.context.object
        icing.name = 'GlaseadoVisible'
        icing.scale.z = .37
        icing.data.materials.append(scope['material']('ServicioFrambuesa'))
        for i in range(9):
            a = i * 2.4
            box('Gragea', (.025 * math.cos(a), .025 * math.sin(a), .022), (.006, .002, .003),
                ('Papel', 'ServicioOro', 'ServicioVerde')[i % 3], .001, a)

    export('FreidoraDonas', -.63, fryer)
    export('EstacionGlaseado', 0, glaze)
    export('PaseCafe', .59, pass_shelf)
    export('DonaDeTrabajo', .92, doughnut)
    export('PasePedidos', 1.55, pickup_counter)
    export('MuebleCafe', 2.77, coffee_counter)
    export('MuebleAderezos', 4.50, condiment_counter)
    export('MesaAltaServicio', 6.50, high_table)
    export('BateaMenaje', 7.80, dish_tub)
    export('LavadoPersonal', 9.80, staff_wash)

    def curve(name, duration, keys):
        guide = bpy.data.objects.new(name, None)
        scene.collection.objects.link(guide)
        for position, height in keys:
            guide.location.z = height
            guide.keyframe_insert(data_path='location', index=2, frame=1 + position * 48)
        heights = []
        for i in range(25):
            scene.frame_set(1 + i * 2)
            heights.append(round(guide.evaluated_get(bpy.context.evaluated_depsgraph_get()).location.z, 4))
        return dict(role=name, seconds=duration, values=heights)

    tracks = [curve('cocinero', 3.25, [(0, 0), (.18, .035), (.38, .128), (.60, .119), (.83, .072), (1, .024)]),
              curve('cocinera', 2.7, [(0, 0), (.17, .076), (.39, .032), (.53, .036), (.72, .102), (1, 0)]),
              curve('barista', 3.0, [(0, 0), (.12, 0), (.36, .24), (.71, .73), (1, 1)]),
              curve('sentarse', .90, [(0, 0), (.22, .04), (.48, .31), (.76, .76), (1, 1)])]
    (out / 'service_motion.json').write_text(json.dumps(dict(tracks=tracks), indent=2) + '\n', encoding='utf-8')
    materials = [dict(name=scope['material'](key).name, r=int(value[:2], 16) / 255, g=int(value[2:4], 16) / 255,
                      b=int(value[4:], 16) / 255, a=1, metallic=.30 if key == 'ServicioAcero' else 0,
                      roughness=.58, emission=0) for key, value in colors.items()]
    (out / 'service_materials.json').write_text(json.dumps(dict(materials=materials), indent=2) + '\n', encoding='utf-8')
    scene.frame_set(1)
    print('Cocina: diez modelos y cuatro curvas de animación.')
