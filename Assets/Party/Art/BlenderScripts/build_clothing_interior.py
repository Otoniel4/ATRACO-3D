"""Mobiliario y probadores transitables de la tienda de ropa."""
import math


def furnish(lay, a, material, use, cash_counter, plant, cameras, prop, unity, width, front, back, height):
    oak = material("Moda_Roble", "B5855A")
    ink = material("Moda_Grafito", "2B3037")
    linen = material("Moda_Lino", "EDE6DA")
    copper = material("Moda_Cobre", "9B4E3E")
    mirror = material("Moda_Espejo", "AFC6D1", .16)
    light = material("Moda_Luz_Caliente", "FFF0D1", 1.8)
    uniform = material("Uniforme_Ropa_Polera", "29282C").name
    jeans = material("Uniforme_Ropa_Jean", "394B61").name
    fabrics = [material("Moda_Tela_" + name, color) for name, color in (
        ("Arcilla", "B65F56"), ("Crema", "F0DFC6"), ("Oliva", "6C7854"), ("Ciruela", "643E54"),
        ("Denim", "435E77"), ("Arena", "B49D7D"), ("Bosque", "355B53"), ("Pizarra", "41434B"))]

    def box(name, center, size, mat, edge=.012, parent=None):
        return use(a.box(name, center, size, "Navy", edge, parent=parent), mat)

    def shirt(x, y, z, fabric, shape, scale=1):
        hem, shoulder = ((.30, .18), (.17, .17), (.20, .21))[shape]
        outline = [(-.07, .03), (-shoulder, 0), (-.29, -.15), (-.20, -.20), (-shoulder + .025, -.15),
                   (-hem, -.58), (hem, -.58), (shoulder - .025, -.15), (.20, -.20), (.29, -.15),
                   (shoulder, 0), (.07, .03), (.034, -.025), (-.034, -.025)]
        count = len(outline)
        vertices = [(x + u * scale, y + side * .017, z + v * scale) for side in (-1, 1) for u, v in outline]
        faces = [tuple(reversed(range(count))), tuple(range(count, count * 2))]
        faces += [(i, (i + 1) % count, (i + 1) % count + count, i + count) for i in range(count)]
        use(a.mesh("Detail_ModaPrenda", vertices, faces, "Navy"), fabric)
        a.beam("Detail_ModaPercha", (x - .15, y, z + .015), (x + .15, y, z + .015), .012, "Wood")
        a.beam("Detail_ModaGancho", (x, y, z + .03), (x, y, z + .13), .006, "Metal")
        box("Detail_ModaEtiqueta", (x + .085, y - .023, z - .12), (.034, .014, .06), linen, .003)

    def folded(x, y, surface, fabric, pieces=3):
        for i in range(pieces):
            box("Detail_ModaDoblez", (x + (i % 2) * .018, y, surface + .021 + .038 * i), (.31, .34, .042), fabric)
        box("Detail_ModaEtiqueta", (x + .08, y - .12, surface + .038 * pieces + .007), (.06, .058, .013), linen, .002)

    def rack(x, y, offset, wall=False):
        depth, length = (.58, 3.3) if wall else (.82, 2.65)
        box("ModaExpositor", (x, y, .19), (length, depth, .17), oak)
        for side in (-1, 1):
            box("ModaSoporte", (x + side * (length / 2 - .07), y, .96), (.065, depth, 1.63), ink, .007)
        beam = a.beam("ModaRiel", (x - length / 2, y, 1.71), (x + length / 2, y, 1.71), .026, "Metal")
        use(beam, ink)
        for i in range(5 if wall else 4):
            u = (i - (2 if wall else 1.5)) * .59
            shirt(x + u, y - .035 * (i % 2), 1.57, fabrics[offset + i % 4], i % 3 if offset == 0 else 1 + i % 2, .9)
        if wall:
            box("ModaRepisa", (x, y, 1.94), (length, depth, .065), oak)
            for i in range(5):
                folded(x + (i - 2) * .60, y, 1.974, fabrics[offset + i % 4])
        lay.block(x - length / 2, y - depth / 2, x + length / 2, y + depth / 2)

    def table(x, y, offset, size=2.12):
        box("ModaMesa", (x, y, .92), (size, 1.03, .103), oak, .021)
        for sign in (-1, 1):
            box("ModaPataMesa", (x + sign * (size / 2 - .16), y, .49), (.075, .82, .76), ink)
        for i in range(3):
            folded(x + (i - 1) * .54, y + .19, .972, fabrics[offset + i])
        lay.block(x - size / 2, y - .515, x + size / 2, y + .515)
        lay.station(x, y - 1.03, x, y - .32, .972)

    def art(x, y, label, index, side=False):
        mount = a.empty("PanelModa", (x, y, 0))
        if side: mount.rotation_euler.z = math.pi / 2
        box("Detail_MarcoModa", (0, 0, 2.25), (1.21, .065, 1.43), ink, .018, parent=mount)
        box("Detail_LaminaModa", (0, -.042, 2.25), (1.10, .026, 1.31), linen, parent=mount)
        use(a.cyl("Detail_GraficaModa", (-.13, -.058, 2.39), .31, .009, "Navy", 24,
                  rotation=(math.pi / 2, 0, 0), parent=mount), fabrics[index])
        block = box("Detail_GraficaModa", (.13, -.06, 2.28), (.37, .012, .55), fabrics[(index + 3) % 8], parent=mount)
        block.rotation_euler.y = -.31
        a.text("Detail_LeyendaModa", label, (0, -.065, 1.79), .115, "Navy", parent=mount)

    primary = cash_counter(lay, -5.4, front + 3.4, 2.8, ink, linen, copper)
    cash_counter(lay, -8.0, front + 3.4, 2.8, ink, linen, copper)
    lay.post("caja", "stand", -6.3, front + 3.4, 90, uniform, jeans)
    lay.post("cajero", "stand", -8.9, front + 3.4, 90, uniform, jeans)
    for index, x in enumerate((-5.4, -8.0), 1):
        box("Detail_NumeroCaja", (x, front + 3.36, 2.55), (.67, .045, .29), ink)
        a.text("Detail_TextoCaja", f"CAJA {index}", (x, front + 3.33, 2.55), .121, "Ivory")
        use(a.beam("Detail_AnclajeCaja", (x, front + 3.36, 2.69), (x, front + 3.36, height - .05), .009, "Metal"), ink)

    for sign in (-1, 1):
        x, y = sign * 6.4, front + .82
        box("ModaTarimaVidriera", (x, y, .19), (4.20, 1.05, .17), oak)
        for i in (-1, 0, 1):
            prop("Mannequin", x + i * 1.28, y, i * 14, .28)
            shirt(x + i * 1.28, y - .17, 1.75, fabrics[(0 if sign == -1 else 4) + i + 1], 1 if sign == 1 else i + 1)
            use(a.cyl("Detail_FocoVidriera", (x + i * 1.28, y, height - .14), .095, .16, "Navy", 12), light)
        lay.block(x - 2.1, y - .525, x + 2.1, y + .525)

    for x, y, palette in ((0, -5.7, 0), (-3.0, -.8, 0), (2.85, -1.0, 4), (6.3, -4.6, 4),
                          (6.1, 2.7, 4), (-6.0, 2.6, 0), (-1.9, 5.0, 0), (2.4, 5.0, 4)):
        table(x, y, palette)
    for x, y, colors in ((-3.5, 1.65, 0), (2.6, 1.6, 4), (6.0, -1.9, 4), (-6.75, 5.0, 0), (6.4, 6.15, 4)):
        rack(x, y, colors)
    for label, x, palette in (("LINO", 2.3, 0), ("DENIM", 4.2, 4), ("ESENCIALES", 6.1, 6), ("TEMPORADA", 8.0, 2)):
        art(x, back - .33, label, palette)
    for y, label, palette in ((-2.5, "COLECCIÓN", 3), (-.9, "CAPAS", 1), (.7, "BÁSICOS", 6), (4.7, "TEXTILES", 2)):
        art(-width / 2 + .36, y, label, palette, side=True)
    for y, product in ((-.1, "Bolso"), (1.48, "Zapatilla")):
        box("ModaVitrinaAccesorios", (-9.12, y, .52), (.73, 1.21, .84), oak)
        box("ModaBandejaAccesorios", (-9.12, y, .965), (.80, 1.28, .06), linen)
        lay.block(-9.52, y - .64, -8.72, y + .64)
        lay.station(-8.04, y, -8.94, y, .995)
    lay.station_products.extend(("Camiseta|Sudadera", "Sudadera|Camiseta", "ConjuntoModa|Sudadera", "Camiseta|ConjuntoModa",
        "Sudadera|Camiseta", "ConjuntoModa|Camiseta", "Chalina", "Gorra|Cinturon", "Bolso|Cinturon", "Zapatilla|Gorra"))
    for x in (-4.0, 4.0):
        for y in (-4.0, 2.35, 7.0):
            box("Detail_RielLuzModa", (x, y, height - .19), (3.2, .061, .07), ink, .009)
            for offset in (-1.18, 0, 1.18):
                box("Detail_DifusorModa", (x + offset, y, height - .246), (.62, .24, .052), light, .016)
    for x, palette in ((3.0, 0), (7.15, 4)):
        rack(x, back - .87, palette, wall=True)

    front_bay, rear_bay = back - 3.0, back - .30
    for i in range(4):
        x = -7.65 + i * 2.20
        for wall in (x - 1.10, x + 1.10):
            if i and wall < x: continue
            box("ModaTabique", (wall, (front_bay + rear_bay) / 2, 1.40), (.115, rear_bay - front_bay, 2.6), linen)
            lay.block(wall - .0575, front_bay, wall + .0575, rear_bay)
        box("ModaPanelProbador", (x, rear_bay, 1.40), (2.20, .098, 2.60), linen)
        lay.block(x - 1.10, rear_bay - .049, x + 1.10, rear_bay + .049)
        box("Detail_MarcoEspejo", (x, rear_bay - .073, 1.41), (1.12, .034, 1.98), oak)
        box("Detail_EspejoProbador", (x, rear_bay - .098, 1.41), (1.04, .021, 1.89), mirror, .002)
        box("RugModa", (x, front_bay + 1.23, .123), (1.68, 1.72, .009), fabrics[i])
        box("Detail_RielCortina", (x, front_bay, 2.47), (2.17, .09, .08), ink)
        leaf = a.empty(f"FittingCurtain_{i + 1}", (x - .98, front_bay, .1))
        for pleat in range(12):
            box("Detail_PliseProbador", (.083 + pleat * .165, .033 * (pleat % 2), 1.17),
                (.171, .062, 2.23), fabrics[3 if i < 2 else 6], .014, parent=leaf)
        a.text("Detail_NumeroProbador", str(i + 1), (x, front_bay - .065, 2.50), .18, "Ivory")
        box("Detail_FocoProbador", (x, front_bay + 1.35, 2.66), (.62, .20, .07), light)
        lay.fitting_rooms.append(dict(curtain=leaf.name, stand=unity(x, front_bay + 1.48),
                                      entrance=unity(x, front_bay - .64), barrier=unity(x, front_bay)))
    box("Detail_LetreroProbadores", (-4.34, front_bay - .08, 2.95), (3.12, .09, .34), ink)
    a.text("Detail_Probadores", "PROBADORES", (-4.34, front_bay - .137, 2.95), .19, "Ivory")
    box("ModaBanca", (8.12, 5.7, .315), (1.42, .65, .43), oak, .035)
    lay.block(7.41, 5.38, 8.83, 6.03)
    lay.post("probadores", "stand", .63, 7.55, 0, uniform, jeans)
    lay.block(.37, 7.29, .89, 7.81)
    lay.post("vendedora", "stand", 4.23, -5.53, 25, uniform, jeans)
    lay.block(3.97, -5.79, 4.49, -5.27)
    for x, y in ((8.73, -8.32), (8.85, 8.28), (-8.85, 2.78)):
        plant(x, y, .78)
        lay.block(x - .34, y - .34, x + .34, y + .34)
    cameras()
    return primary, dict(MUJER=(-3.8, -.95), HOMBRE=(4.1, -.95))
