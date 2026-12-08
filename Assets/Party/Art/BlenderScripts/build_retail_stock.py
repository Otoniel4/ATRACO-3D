"""Mercadería original en metros. Exporta productos y existencias agrupadas por pasillo."""
import json
from math import cos, pi, sin
from pathlib import Path
from uuid import uuid4

import bpy

import alarmart as art

DETAILS = art.ART / "City/CompactDetails"
GOODS = art.ART / "Props/ShopObjects"
SHOPS = art.ART / "City/Shops"
COLORS = {
    "Ivory": "F3E8CE", "Ink": "293644", "Red": "C84535", "Plum": "7B3E73", "Blue": "3D7199",
    "Green": "467A60", "Gold": "DBAA56", "Orange": "DF7D37", "Silver": "AEB8BD", "Pearl": "F2EBDF",
    "Teal": "5FB3AC", "Timber": "8D6451", "Shelf": "CFD8D2", "Frame": "4C5B5B", "Heat": "D7A962",
    "Frost": "E3EBED", "ColdBlue": "397287", "Mint": "87A65A", "Berry": "BD5371",
    "Crust": "B77D3B", "Rose": "D6917E", "Beef": "933D40",
}
PACKAGES = (
    ("ArrozAlba", "ARROZ", "Blue", "box", .104, .056, .200),
    ("PastaLoma", "PASTA", "Orange", "box", .100, .056, .215),
    ("TeRibera", "TÉ", "Green", "box", .104, .056, .158),
    ("CafeMirador", "CAFÉ", "Plum", "box", .104, .059, .193),
    ("AvenaTostada", "AVENA", "Gold", "box", .105, .057, .222),
    ("MermeladaMora", "MORA", "Plum", "jar", .064, .064, .112),
    ("TomateConserva", "TOMATE", "Red", "can", .064, .064, .123),
    ("JugoNaranja", "NARANJA", "Orange", "bottle", .064, .064, .223),
)
FRESH = (
    ("LecheValle", "LECHE", "ColdBlue", "box", .078, .066, .156),
    ("YogurFresa", "YOGUR", "Berry", "jar", .060, .060, .105),
    ("AguaSierra", "AGUA", "ColdBlue", "bottle", .057, .057, .207),
    ("SodaLimon", "LIMÓN", "Mint", "bottle", .062, .062, .199),
    ("RefrescoUva", "UVA", "Berry", "can", .060, .060, .123),
    ("PanCampo", "PAN", "Crust", "loaf", .097, .064, .155),
    ("PanSemillas", "SEMILLAS", "Heat", "loaf", .095, .065, .146),
    ("CorteRes", "RES", "Beef", "tray", .098, .057, .153),
    ("PolloFresco", "POLLO", "Rose", "tray", .099, .055, .149),
)
JEWELS = (("PendientesLuna", "Pendientes Luna"), ("BrocheAurora", "Broche Aurora"), ("GemelosOnix", "Gemelos Ónix"))
UPPER_RACKS = ((-6.2, 5.15), (5.75, 4.05), (-6.2, -.35), (5.75, -1.45), (-6.2, -4.8), (1.5, -3.3))
JEWEL_TABLES = ((-5.9,5.95),(6.75,3.05),(-5.6,.5),(1.5,1.75),(-1.4,-2.45),(3.7,-3.90),(-3.95,-7.85),(-.2,-7.85),(3.55,-7.85))


def material(color):
    name = "Retail_" + color
    art.PALETTE[name] = COLORS[color]
    return art.mat(name)


class Batch:
    def __init__(self):
        self.vertices, self.faces, self.colors = [], [], []

    def append(self, vertices, faces, color):
        offset = len(self.vertices)
        self.vertices.extend(vertices)
        self.faces.extend(tuple(offset + index for index in face) for face in faces)
        self.colors.extend([color] * len(faces))

    def box(self, xyz, dims, color):
        x,y,z = xyz
        a,b,c = (size * .5 for size in dims)
        self.append([(x+i*a,y+j*b,z+k*c) for k in (-1,1) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))],
                    [(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],color)

    def lathe(self, xyz, rings, color, sides=12):
        x,y,z = xyz
        vertices = [(x+r*cos(i*2*pi/sides), y+r*sin(i*2*pi/sides), z+h) for h,r in rings for i in range(sides)]
        faces = [tuple(range(sides-1,-1,-1)), tuple(range(len(vertices)-sides,len(vertices)))]
        faces.extend((j*sides+i, j*sides+(i+1)%sides, (j+1)*sides+(i+1)%sides, (j+1)*sides+i)
                     for j in range(len(rings)-1) for i in range(sides))
        self.append(vertices, faces, color)

    def place(self, source, position, angle):
        offset = len(self.vertices)
        x,y,z = position
        c,s = cos(angle),sin(angle)
        self.vertices.extend((x+a*c-b*s,y+a*s+b*c,z+d) for a,b,d in source.vertices)
        self.faces.extend(tuple(offset+i for i in face) for face in source.faces)
        self.colors.extend(source.colors)

    def mesh(self, name):
        data = bpy.data.meshes.new(name)
        data.from_pydata(self.vertices, [], self.faces)
        data.update()
        colors = tuple(dict.fromkeys(self.colors))
        indices = {color:i for i,color in enumerate(colors)}
        for color in colors:
            data.materials.append(material(color))
        for polygon,color in zip(data.polygons,self.colors):
            polygon.material_index = indices[color]
        obj = bpy.data.objects.new(name,data)
        art.COLLECTION.objects.link(obj)
        obj.parent = art.ROOT
        return obj


def package(spec, detailed=True):
    _,_,color,shape,w,d,h = spec
    body = Batch()
    if shape in ("loaf", "tray"):
        if shape == "loaf":
            # Pan con hombros redondeados, faja y cortes en la corteza visible.
            outline = ((-.50,0),(.50,0),(.50,.79),(.39,.94),(.20,1),(-.20,1),(-.39,.94),(-.50,.79))
            body.append([(x*w,y*d,z*h) for y in (-.5,.5) for x,z in outline],
                        [tuple(range(8)),tuple(range(15,7,-1))] +
                        [(i,i+8,(i+1)%8+8,(i+1)%8) for i in range(8)],color)
            for i in range(3):
                body.box(((i-1)*.022,-d*.501,h*.81),(.009,.001,.022),"Gold")
            body.box((0,0,h*.45),(w+.001,d+.001,.028),"Ivory")
        else:
            body.box((0,.006,h*.5),(w,d-.012,h),"Ink")
            body.box((0,-d*.27,h*.5),(w*.89,d*.46,h*.87),"Frost")
            for i in range(2):
                body.box((0,-d*.46,h*(.32+i*.33)),(w*.72,d*.08,h*.27),color)
            body.box((0,-d*.501,h*.53),(w*.88,.001,.029),"Ivory")
        return body
    if not detailed:
        if shape == "box":
            body.box((0,0,h/2),(w,d,h),color)
        else:
            r = w*.5
            profile = [(0,r),(.78*h,r),(.91*h,r*.50),(h,r*.50)] if shape=="bottle" else [(0,r),(h-.013,r),(h,r*.94)]
            body.lathe((0,0,0),profile,color,8)
        edge = -d*.5-.0007
        for height,band,tint in ((h*.57,h*.15,"Ivory"),(h*.38,h*.036,"Ink")):
            x = w*.38 if shape=="box" else w*.29
            body.append([(-x,edge,height-band),(x,edge,height-band),(x,edge,height+band),(-x,edge,height+band)],
                        [(0,1,2,3)],tint)
        return body
    if shape == "box":
        body.box((0,0,h/2),(w,d,h),color)
        body.box((0,-d/2-.0008,h*.53),(w*.89,.0016,h*.66),"Ivory")
        body.box((0,-d/2-.0017,h*.33),(w*.77,.0012,h*.105),color)
        body.box((0,0,h-.008),(w,.055,.007),"Ivory")
        for i in range(4):
            body.box((-.022+i*.009,d/2+.0005,h*.21),(.003,.001,h*.09),"Ink")
    else:
        r = w/2
        top = h*.79 if shape == "bottle" else h-.011
        rings = [(0,r*.84),(.008,r),(top-.008,r),(top,r*.94)]
        if shape == "bottle":
            rings += [(h-.041,r*.58),(h-.018,r*.48)]
        body.lathe((0,0,0),rings,color)
        body.lathe((0,0,0),[(h-.020,r*.52 if shape=="bottle" else r*.97),(h,r*.52 if shape=="bottle" else r*.97)],
                   "Silver" if shape=="can" else "Gold")
        for factor in (.36,.72):
            body.lathe((0,0,0),[(h*factor,r+.0005),(h*factor+.003,r+.0005)],"Ivory")
        body.box((0,-r-.0005,h*.52),(w*.60,.002,h*.21),"Ivory")
    return body


def jewel(index):
    body = Batch()
    if index == 0:
        for x in (-.024,.024):
            for i in range(8):
                angle = i*pi/7
                body.lathe((x+cos(angle)*.012,sin(angle)*.015,0),[(0,.003),(.006,.003)],"Gold",6)
            body.lathe((x,.014,.004),[(0,.004),(.005,.006),(.010,.004)],"Pearl",8)
    elif index == 1:
        body.lathe((0,0,0),[(0,.022),(.005,.027),(.009,.024)],"Gold",10)
        for i in range(6):
            angle = i*pi/3
            body.lathe((cos(angle)*.014,sin(angle)*.014,.008),[(0,.006),(.004,.006),(.009,.003)],"Teal",6)
        body.lathe((0,0,.008),[(0,.008),(.009,.012),(.016,.007)],"Pearl",8)
    else:
        for x in (-.022,.022):
            body.lathe((x,0,0),[(0,.013),(.004,.016),(.008,.016)],"Silver",8)
            body.lathe((x,0,.008),[(0,.012),(.006,.013),(.011,.010)],"Ink",8)
            body.box((x,-.019,.004),(.006,.017,.008),"Silver")
    return body


def export(name):
    entry = art.CATALOG[name]
    root = entry["root"]
    path = art.ART / entry["category"] / (name+".fbx")
    bpy.ops.object.select_all(action="DESELECT")
    for item in (root,*root.children_recursive):
        item.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"MESH","EMPTY"},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False)
    meta = path.with_suffix(path.suffix+".meta")
    if not meta.exists():
        meta.write_text("fileFormatVersion: 2\nguid: " + uuid4().hex + "\n", encoding="utf8")
    return path


def vector(x=0,y=0,z=0):
    return dict(x=x,y=y,z=z)


def export_anchors(item):
    # El catálogo usa ejes de Unity. Los Empty en el FBX dejan que el importador mida el modelo real.
    def marker(name, position):
        art.empty(name,(-position["x"],-position["z"],position["y"]))

    marker("Support",item["support"])
    for side,grip,forward,normal in (("R","right","fingers","normal"),("L","left","leftFingers","leftNormal")):
        contact = item[grip]
        marker("Grip_"+side,contact)
        for name,direction in (("GripForward_",item[forward]),("GripNormal_",item[normal])):
            marker(name+side,{axis:contact[axis]+.10*direction[axis] for axis in ("x","y","z")})


def catalog(only=None):
    items = []
    for spec in PACKAGES + FRESH:
        name,label,color,shape,w,d,h = spec
        item = dict(id=name,shop="mercaderia",label=label.capitalize(),support=vector(),
                    right=vector(-w*.5,h*.53),left=vector(w*.5,h*.53),fingers=vector(z=1),normal=vector(x=1),
                    leftFingers=vector(z=1),leftNormal=vector(x=-1),curl=1)
        if spec in PACKAGES:
            item["gripFrom"] = "Cereal" if shape=="box" else "LataCola"
        if only is None or name in only:
            art.begin(name, "Props/ShopObjects")
            package(spec).mesh("Envase")
            label_height = h*.59 if shape=="box" else h*.46 if shape=="loaf" else h*.53
            art.text("Marca",label,(0,-d*.5-.003,label_height),w*.19,"Retail_Ink")
            export_anchors(item)
            export(name)
        items.append(item)
    for index,(name,label) in enumerate(JEWELS):
        item = dict(id=name,shop="joyeria",label=label,support=vector(),right=vector(-.018,.01),left=vector(.018,.01),
                    fingers=vector(z=1),normal=vector(x=1),leftFingers=vector(z=1),leftNormal=vector(x=-1),curl=1)
        if only is None or name in only:
            art.begin(name, "Props/ShopObjects")
            jewel(index).mesh("Pieza")
            export_anchors(item)
            export(name)
        items.append(item)
    finishes = [dict(name="Alarma_Retail_"+color,color=dict(r=rgb[0],g=rgb[1],b=rgb[2],a=1),
                     metallic=.52 if color in ("Silver","Pearl") else .03,roughness=.56)
                for color,rgb in rgb_palette()]
    write(GOODS/"retail_catalog.json",dict(items=items,materials=finishes))
    write(DETAILS/"retail_stock_materials.json",dict(materials=[dict(name=f["name"],**f["color"],
          metallic=f["metallic"],roughness=f["roughness"],emission=0) for f in finishes]))


def rgb_palette():
    return [(c,tuple(int(v[i:i+2],16)/255 for i in (0,2,4))) for c,v in COLORS.items()]


def write(path, data):
    path.write_text(json.dumps(data,ensure_ascii=False,separators=(",",":"))+"\n",encoding="utf8")
    meta = path.with_suffix(path.suffix+".meta")
    if not meta.exists():
        meta.write_text("fileFormatVersion: 2\nguid: "+uuid4().hex+"\n",encoding="utf8")


def stocks(kind, layout):
    products = [package(spec,detailed=False) for spec in PACKAGES]
    allowed = ["ArrozAlba|PastaLoma|AvenaTostada", "TeRibera|CafeMirador|MermeladaMora", "TomateConserva|JugoNaranja"]
    aisle = (-6.4,-3,.4,3.8) if kind == "supermercado" else (-2.2,1.2,4.6)
    rows = 5 if kind=="supermercado" else 4
    columns = [(x, tuple(-3.6+row*1.82 for row in range(rows)), (-1,1), .59) for x in aisle]
    if kind == "supermercado":
        columns.append((-9.3,tuple(-3.6+row*1.82 for row in range(5)),(1,),.29))
    anchors = list(zip(*[iter(layout["products"])]*3))
    slots = {}
    filled = 0
    for column,(x,racks,sides,depth) in enumerate(columns):
        frame, details = Batch(), Batch()
        for row,y in enumerate(racks):
            frame.box((x,y,1),(.045,1.74,1.95),"Frame")
            for end in (-.865,.865):
                frame.box((x,y+end,1),(.12,.045,1.97),"Frame")
            for layer,z in enumerate((.15,.65,1.15,1.65)):
                frame.box((x,y,z),(2*depth,1.80,.055),"Shelf")
                for side in sides:
                    marker_y = None
                    if layer == 2:
                        for i,(px,pz,_) in enumerate(anchors):
                            if abs(-px-(x+side*(depth-.12)))>.21 or abs(-pz-y)>.22 or i in slots:
                                continue
                            marker_y = -pz
                            slots[i] = dict(index=i, position=vector(-(x+side*(depth-.083)),z+.0275,pz),
                                            options=allowed[(column+row)%len(allowed)])
                            break
                    details.box((x+side*(depth-.006),y,z-.014),(.012,1.76,.033),"Teal" if column%2 else "Heat")
                    for i in range(8):
                        along = y-.743+i*.211
                        if marker_y is not None and abs(along-marker_y)<.23:
                            continue
                        selection=(column*3+row+layer*2+(i//3))%len(products)
                        details.place(products[selection],(x+side*(depth-.11),along,z+.028),side*pi/2)
                        filled += 1
            details.box((x,y,1.973),(2*depth,1.72,.075),"Frame")
        frame.mesh(f"Structure_Stock_{column}")
        details.mesh(f"Detail_Stock_{column}")
    if kind == "supermercado":
        upper = Batch()
        h = 4.50
        for aisle_index,(x,z) in enumerate(UPPER_RACKS):
            for layer,y in enumerate((.28,.68,1.06,1.46)):
                for side in (-1,1):
                    for i in range(9):
                        selection=(aisle_index+layer*2+i//3)%len(products)
                        upper.place(products[selection],(-x-1.08+i*.27,-z+side*.186,h+y+.044),0 if side<0 else pi)
                        filled += 1
        upper.mesh("Detail_Stock_PlantaAlta")
    if len(slots) < (24 if kind=="supermercado" else 12):
        raise ValueError(f"{kind}: faltan apoyos para recogida en las góndolas ({len(slots)}).")
    return list(slots.values()),filled


def stocked_cooler(name, centers, facing, assortment, pickups, slots, accent="ColdBlue", rear_columns=None):
    specs = {spec[0]: spec for spec in PACKAGES + FRESH}
    stock = {key: package(specs[key], detailed=False) for key in assortment}
    frame, goods, solids = Batch(), Batch(), Batch()
    front_columns = (-.35,-.23,-.114,0,.114,.23,.35)
    rows = ((-.345,front_columns),(.16,rear_columns if rear_columns is not None else front_columns))
    count = 0
    for index, (x,y) in enumerate(centers):
        cabinet, inventory = Batch(), Batch()
        cabinet.box((0,.435,1.07),(.95,.09,1.94),"ColdBlue")
        cabinet.box((0,0,.20),(.95,.96,.24),"Frame")
        for side in (-1,1):
            cabinet.box((side*.452,0,1.16),(.046,.96,1.72),"Frost")
        cabinet.box((0,0,2.05),(.95,.96,.15),"Frost")
        cabinet.box((0,-.486,2.049),(.79,.012,.059),accent)
        for row, height in enumerate((.49,.85,1.185,1.60)):
            cabinet.box((0,0,height-.024),(.87,.96,.048),"Shelf")
            # La etiqueta queda debajo de la superficie para retirar el envase hacia el pasillo.
            cabinet.box((0,-.488,height-.023),(.85,.014,.029),accent)
            load = Batch()
            is_pickup_row = row == 2 and index in pickups
            if is_pickup_row:
                offset = -.358
                px, py = x - offset*sin(facing), y + offset*cos(facing)
                slots.append(dict(index=pickups[index], position=vector(-px,height+.004,-py),
                    options="|".join(assortment), protectedPickup=True))
            for depth,columns in rows:
                groups = {}
                for item, lateral in enumerate(columns):
                    if is_pickup_row and depth < 0 and abs(lateral) < .22:
                        continue
                    key = assortment[(index+row+item//3)%len(assortment)]
                    load.place(stock[key],(lateral,depth,height+.001),0)
                    group = (lateral > 0) if is_pickup_row and depth < 0 else False
                    groups.setdefault(group, []).append((lateral, specs[key][4:]))
                    count += 1
                for products in groups.values():
                    left = min(lateral-w*.5 for lateral,(w,_,_) in products)
                    right = max(lateral+w*.5 for lateral,(w,_,_) in products)
                    depth_size = max(d for _,(_,d,_) in products)+.003
                    top = max(h for _,(_,_,h) in products)+.001
                    inventory.box(((left+right)*.5,depth,height+top*.5),(right-left,depth_size,top),"Frame")
            goods.place(load,(x,y,0),facing)
        frame.place(cabinet,(x,y,0),facing)
        solids.place(inventory,(x,y,0),facing)
    frame.mesh("Structure_Stock_" + name)
    goods.mesh("Detail_Stock_Productos_" + name)
    solids.mesh("Collision_Stock_Productos_" + name)
    return count


def fresh_departments(slots):
    fresh = {spec[0]: package(spec, detailed=False) for spec in FRESH}
    dairy = ("LecheValle", "YogurFresa")
    drinks = ("AguaSierra", "SodaLimon", "RefrescoUva")
    count = stocked_cooler("Lacteos", [(-8.88+i*.98,10.34) for i in range(9)],0,dairy,{2:29,5:30,8:31},slots)
    count += stocked_cooler("Bebidas", [(9.22,-2.67+i*.99) for i in range(7)],-pi/2,drinks,{1:34,3:35,5:36},slots)

    bread, cuts = Batch(), Batch()
    for unit in range(4):
        x = 3.0 + unit*1.6
        bread.box((x,10.66,1.25),(1.40,.16,2.24),"Timber")
        for edge in (-.68,.68):
            bread.box((x+edge,10.42,1.25),(.045,.48,2.24),"Timber")
        for row, height in enumerate((.48,.94,1.39,1.84)):
            bread.box((x,10.42,height-.025),(1.36,.48,.05),"Timber")
            bread.box((x,10.172,height-.015),(1.34,.022,.046),"Crust")
            for item in range(6):
                key = "PanCampo" if (unit+row+item//2)%2 else "PanSemillas"
                bread.place(fresh[key],(x-.54+item*.215,10.30,height+.002),0)
                count += 1
    bread.mesh("Structure_Stock_Panaderia")
    for col in range(12):
        for row in range(2):
            x,y = 1.99+col*.55,8.51+row*.36
            cuts.box((x,y,1.044),(.47,.281,.036),"Ink" if col < 7 else "Timber")
            if col < 7:
                color = "Beef" if col < 4 else "Rose"
                for n in range(2):
                    cx = x + (-.11 if n == 0 else .11)
                    cuts.lathe((cx,y,1.062),[(0,.075),(.022,.092),(.049,.076)],color,7)
                    cuts.box((cx,y,1.109),(.022,.101,.006),"Ivory")
            else:
                for n in range(3):
                    cx = x+(n-1)*.132
                    cuts.lathe((cx,y,1.062),[(0,.058),(.026,.062),(.060,.048),(.069,.038)],"Crust" if row else "Heat",8)
                    cuts.box((cx,y,1.13),(.044,.010,.004),"Gold")
            count += 1
    # Existencias dentro de la vitrina y dos apoyos de recogida por fuera de su vidrio.
    cuts.mesh("Detail_Stock_Vitrina")
    pickups = Batch()
    for station, x, options in ((32,3.4,"CorteRes|PolloFresco"),(33,7.0,"PanCampo|PanSemillas")):
        pickups.box((x,8.14,1.00),(.78,.37,.05),"Frost")
        pickups.box((x,8.18,.82),(.075,.24,.32),"ColdBlue")
        slots.append(dict(index=station, position=vector(-x,1.029,-8.14), options=options, protectedPickup=True))
    pickups.mesh("Structure_Stock_RetiroFrescos")
    return count


def minimarket_drinks(slots):
    drinks = ("AguaSierra", "SodaLimon", "RefrescoUva", "JugoNaranja")
    count = stocked_cooler("BebidasMini", [(x,10.34) for x in range(-9,5)],
                           0,drinks,{3:12,7:13,11:14},slots,accent="Green",rear_columns=(-.24,0,.24))
    pickups = Batch()
    # Apoyos desde el pasillo, antes del vidrio y de las máquinas de café.
    pickups.box((7.6,9.52,1.060),(.68,.37,.05),"Frost")
    pickups.box((7.6,9.61,.93),(.088,.22,.22),"Green")
    slots.append(dict(index=15,position=vector(-7.6,1.089,-9.52),options="PanCampo|PanSemillas",protectedPickup=True))
    for station,y in ((16,-2.0),(17,-.8)):
        pickups.box((8.65,y,1.055),(.42,.47,.045),"Frost")
        pickups.box((8.86,y,.968),(.17,.13,.13),"Green")
        slots.append(dict(index=station,position=vector(-8.65,1.0815,-y),options="CafeTapa",protectedPickup=True))
    pickups.mesh("Structure_Stock_RetiroMinimarket")
    return count


def shop_stock(only=None):
    layouts = json.loads((SHOPS/"shop_layouts.json").read_text("utf8"))["shops"]
    previous = {plan["kind"]: plan for plan in json.loads((DETAILS/"retail_stock.json").read_text("utf8"))["shops"]} if only else {}
    plans = []
    for kind in ("supermercado","minimarket","joyeria"):
        if only is not None and kind not in only:
            plans.append(previous[kind])
            continue
        scene = bpy.data.scenes.new("Surtido · " + kind)
        bpy.context.window.scene = scene
        name = "Surtido_" + kind
        art.begin(name,"City/CompactDetails")
        if kind == "joyeria":
            display = Batch()
            for i,(x,z) in enumerate(JEWEL_TABLES):
                for side in (-1,1):
                    display.place(jewel((i + (side+1)//2)%len(JEWELS)),(-x-side*.63,-z,5.582),pi/9*side)
            display.mesh("Detail_ExhibicionJoyas")
            slots, count = [], len(JEWEL_TABLES)*2
        else:
            slots,count = stocks(kind,next(l for l in layouts if l["kind"]==kind))
            if kind == "supermercado":
                count += fresh_departments(slots)
            else:
                count += minimarket_drinks(slots)
        export(name)
        plans.append(dict(kind=kind, model=name, stations=slots, decorations=count))
    write(DETAILS/"retail_stock.json",dict(shops=plans))
    return plans


if __name__ == "__main__":
    catalog()
    print(shop_stock())
