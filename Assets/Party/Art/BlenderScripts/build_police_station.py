"""Comisaría de Villa Alarma, en metros. Frente -Y."""
import json
import sys
from math import pi
from pathlib import Path

import bpy

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import alarmart as a
from build_upper_shops import Shop, Stair

COLORS = {
    "StationNavy": ("263747", 1, .72, 0), "StationWall": ("D9DED9", 1, .8, 0),
    "StationStone": ("A9B2B9", 1, .58, 0), "StationGray": ("637785", 1, .58, 0),
    "StationSteel": ("424E57", 1, .45, 0), "StationBlue": ("276B83", 1, .63, 0),
    "StationWood": ("AD8561", 1, .74, 0), "StationWhite": ("F4F4DF", 1, .67, 0),
    "StationGlass": ("8CBFC8", .31, .86, 0), "StationLamp": ("E3F2FF", 1, .7, .62),
    "StationScreen": ("75B6BA", 1, .66, .35), "StationGold": ("DEB668", 1, .62, 0),
}


def build():
    for name, (hex_color, alpha, roughness, glow) in COLORS.items():
        a.PALETTE[name] = hex_color
        material = a.mat(name)
        shader = next(node for node in material.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
        r, g, blue = (a.linear(int(hex_color[i:i+2], 16)/255) for i in (0,2,4))
        material.diffuse_color = (r,g,blue,alpha)
        shader.inputs["Roughness"].default_value = roughness
        shader.inputs["Alpha"].default_value = alpha
        shader.inputs["Emission Color"].default_value = (r,g,blue,1)
        shader.inputs["Emission Strength"].default_value = glow
    root = a.begin("Local_Comisaria", "City/Shops")
    b = a.fast_box
    navy, wall, stone, steel, blue = ("StationNavy", "StationWall", "StationStone", "StationSteel", "StationBlue")
    width, depth = 25.0, 27.95
    front, rear = -depth / 2, depth / 2
    plane = front + .15
    b("Floor", (0, 0, .05), (width, depth, .10), stone)
    b("WallBack", (0, rear-.12, 2.35), (width, .24, 4.6), wall)
    for side in (-1, 1):
        b("WallSide", (side*(width/2-.12), 0, 2.35), (.24, depth, 4.6), wall)
        x = side * 7.085
        b("FrontSill", (x, plane, .42), (10.83, .26, .8), navy)
        b("FrontGlass", (x, plane, 1.73), (10.83, .05, 1.84), "StationGlass")
        b("FrontWall", (x, plane, 3.65), (10.83, .25, 2.02), wall)
        for offset in (0, 3.55, 7.10, 10.75):
            b("Detail_FrontMullion", (side*(1.67+offset), plane, 1.72), (.10, .15, 1.85), steel)
        b("Detail_Pier", (side*1.68, plane+.04, 2.35), (.23, .55, 4.6), navy)
        hinge = a.empty("DoorLeaf_" + ("L" if side == 1 else "R"), (side*1.59, plane, .10))
        b("DoorGlass", (-side*.785, 0, 1.27), (1.48, .036, 2.30), "StationGlass", parent=hinge)
        for z in (.07, 2.47):
            b("DoorRail", (-side*.785, 0, z), (1.55, .072, .09), navy, parent=hinge)
        for x in (.03, 1.53):
            b("DoorStile", (-side*x, 0, 1.27), (.068, .075, 2.36), navy, parent=hinge)
        a.empty("DoorBar_" + ("L" if side == 1 else "R"), (-side*1.34, 0, 1.04), parent=hinge)
        b("Detail_DoorPushPlate", (-side*1.34, 0, 1.10), (.19, .125, .27), blue, parent=hinge)

    b("Header", (0, plane, 3.63), (3.34, .25, 2.03), navy)
    b("Detail_Awning", (0, front-.36, 3.20), (7.5, .86, .17), blue)
    b("Detail_FrontBand", (0, front-.03, 4.12), (24.87, .13, .91), navy)
    b("Detail_FrontInlay", (0, front-.11, 3.71), (24.87, .04, .035), "StationGold")
    a.text("Sign_Title", "COMISARÍA CENTRO", (0, front-.108, 4.14), .54, "StationWhite")

    def plaque(title, x, y, z):
        b("Detail_Plaque", (x, y, z), (3.55, .11, .48), navy)
        a.text("Sign_Interior", title, (x, y-.061, z+.02), .28, "StationWhite")

    def desk(x, y, width, title, post):
        b("DeskBase", (x,y,.59), (width,1.0,.97), navy)
        b("DeskTop", (x,y,1.095), (width+.16,1.18,.085), "StationWood")
        b("Detail_DeskStripe", (x,y-.51,.77), (width-.16,.048,.08), blue)
        for u in (-width*.28,width*.28):
            b("Detail_Monitor", (x+u,y+.18,1.42), (.61,.14,.38), steel)
            b("Detail_Display", (x+u,y+.255,1.42), (.52,.02,.29), "StationScreen")
            b("Detail_MonitorFoot", (x+u,y+.18,1.15), (.37,.22,.025), steel)
            b("Detail_MonitorStem", (x+u,y+.18,1.202), (.075,.08,.094), steel)
        a.empty("OfficeDesktop_"+post, (x+.17,y+.405,1.1375))
        plaque(title, x, y-.58, 2.58)
        for hanger in (-1.42,1.42):
            b("Detail_SignRod", (x+hanger,y-.58,3.62), (.035,.035,1.79), steel)

    b("Detail_EntryMat", (0, front+2.28, .1017), (3.0,3.65,.003), navy)
    for y, span in ((-6.3,4.3),(-2.1,3.9),(2.3,4.6),(6.2,3.05)):
        b("Detail_AisleInlay", (0,y,.107), (2.9,span,.005), "StationGray")
        for offset in (-1.31,1.31):
            b("Detail_AisleEdge", (offset,y,.111), (.046,span,.003), "StationBlue")
    for side in (-1,1):
        b("Detail_AccentWall", (side*12.34,-5.7,1.89), (.036,12.3,1.03), "StationBlue")
        b("Detail_WallBase", (side*12.344,0,.23), (.04,27.45,.25), navy)
    desk(-5.6, -5.55, 7.25, "RECEPCIÓN", "Recepcion")
    a.empty("PoliceStaff_Recepcion", (-5.45,-4.52,.105))
    a.empty("PoliceLook_Recepcion", (-5.45,-9.2,.105))
    for x in (5.0, 9.15):
        b("BenchSeat", (x,-9.2,.49), (3.40,.66,.15), blue)
        b("BenchBack", (x,-9.48,.82), (3.40,.12,.68), navy)
        for leg in (-1.48,1.48):
            b("Detail_BenchLeg", (x+leg,-9.2,.30), (.085,.58,.39), steel)
    b("WaitingTable", (5.45,-7.25,.36), (1.43,.69,.51), navy)
    b("WaitingTableTop", (5.45,-7.25,.655), (1.52,.77,.075), "StationWood")
    b("Detail_Notices", (8.4,.25,1.71), (2.7,.09,1.15), steel)
    for i, offset in enumerate((-1.0,-.53,-.06,.41,.88)):
        b("Detail_Notice", (8.4+offset,.19,1.54+(i%2)*.36), (.34,.036,.43),
          "StationGold" if i%2 else "StationWhite")
    for x in (-9.5,-7.5,9.6):
        b("Planter", (x,-12.1,.34), (.79,.74,.47), steel)
        a.sphere("Detail_Plant", (x,-12.1,.78), (.37,.33,.34), "Leaf")

    for x in (-7.45,7.45):
        b("InteriorPartition", (x,.4,1.7), (9.66,.18,3.20), wall)
        b("Detail_HallTrim", (x,.29,.28), (9.65,.04,.24), navy)
    plaque("CONTROL Y ARCHIVO", -7.35, .27, 2.59)
    plaque("PASILLO DE CUSTODIA", 7.45, .27, 2.59)
    desk(-6.4, 6.2, 6.45, "DESPACHO", "Despacho")
    a.empty("PoliceStaff_Despacho", (-6.40,7.19,.105))
    a.empty("PoliceLook_Despacho", (-6.40,6.2,.105))
    a.empty("PoliceStaff_Espera", (-3.65,-8.75,.105))
    a.empty("PoliceLook_Espera", (-1.2,-11.6,.105))
    a.empty("PoliceStaff_Custodia", (2.17,5.15,.105))
    a.empty("PoliceLook_Custodia", (5.2,7.65,.105))
    for x in (-10.1,-8.6,-7.1,-5.6):
        b("Locker", (x, 12.9, 1.26), (1.32,.56,2.32), blue)
        b("Detail_LockerHandle", (x+.42,12.59,1.25), (.06,.044,.21), steel)
        for z in (1.92,2.04):
            b("Detail_Vent", (x,12.61,z), (.72,.025,.025), steel)
    for center, room in ((5.0,"01"),(9.64,"02")):
        for x in (center-2.21,center+2.21):
            b("RoomWall", (x,10.69,1.65), (.16,6.29,3.10), wall)
        for n in range(15):
            x=center-2.10+n*.30
            if abs(x-center) > .64:
                b("CellBar", (x,7.60,1.37), (.067,.085,2.54), steel)
        for sign in (-1,1):
            x=center+sign*.69
            b("CellFrame", (x,7.58,1.38), (.10,.17,2.57), steel)
            b("CellFrame", (center+sign*1.43,7.60,.19), (1.52,.15,.14), steel)
        b("CellFrame", (center,7.62,2.66), (4.42,.18,.15), navy)
        hinge=a.empty("CellDoor_"+room,(center,7.36,.10))
        for off in (-.615,-.365,-.12,.12,.365,.615):
            b("GateBar",(off,0,1.21),(.071,.09,2.36),steel,parent=hinge)
        for z in (.07,2.38):
            b("GateRail",(0,0,z),(1.28,.12,.08),navy,parent=hinge)
        b("GatePlate",(-.46,-.012,1.22),(.25,.142,.31),steel,parent=hinge)
        a.empty("CellThreshold_"+room,(center,7.56,.10))
        a.empty("CellOpen_"+room,(center+1.34,7.36,.10))
        a.empty("Detainee_"+room,(center-.7,9.63,.105))
        b("BedFrame", (center+1.20,11.7,.38), (1.04,2.03,.49), navy)
        b("Detail_Mattress", (center+1.20,11.7,.67), (1.02,1.98,.15), "StationStone")
        b("Detail_Pillow", (center+1.20,12.41,.78), (.88,.34,.13), "StationWhite")
        b("CellBasin", (center-1.39,12.58,.90), (.54,.46,.26), "StationWhite")
        b("Detail_BasinLip", (center-1.39,12.58,1.035), (.58,.49,.044), "StationGray")
        b("Detail_CellPlate",(center,7.52,2.94),(1.45,.12,.39),navy)
        a.text("Sign_Room", "CELDA "+room, (center,7.45,2.94), .215, "StationGold")

    for i, (x,y) in enumerate(((0,-10.1),(-5.6,-5.4),(6.8,-7),(0,1.85),(-6.4,6.3),(7.0,5.20))):
        b("CeilingLight", (x,y,4.47), (2.2,.52,.11), "StationLamp")
        a.empty(f"StationLight_{i}", (x,y,4.20))
    stair=Stair((-9.95,3.8,0,-1))
    upper=Shop("comisaria",root,{"floor":a.mat("StationStone"),"accent":a.mat("StationBlue"),
                               "dark":a.mat("StationNavy"),"glass":a.mat("StationGlass")})
    upper.slab(4.50,stair.bounds,width,depth)
    stair.model(upper,.10,supported=True)
    upper.finish()
    for side in (-1,1):
        b("UpperWall", (side*(width/2-.12),0,6.44), (.24,depth,3.88), wall)
    b("UpperWall", (0,rear-.12,6.44), (width,.24,3.88), wall)
    b("UpperWall", (0,plane,4.94), (width,.25,.88), navy)
    b("UpperWall", (0,plane,8.07), (width,.25,.63), wall)
    b("UpperGlass", (0,plane,6.53), (width-.38,.08,2.30), "StationGlass")
    for x in (-12.38,-8.25,-4.13,0,4.13,8.25,12.38):
        b("Detail_UpperMullion", (x,plane,6.51), (.14,.25,2.34), steel)
    b("Roof", (0,0,8.50), (width+.27,depth+.27,.25), navy)
    b("Detail_UpperFascia", (0,front-.03,8.32), (width+.14,.20,.36), blue)
    a.text("Sign_Operations","SALA DE OPERACIONES",(0,front-.146,8.30),.25,"StationWhite")

    for title,x in (("CENTRAL DE LLAMADAS",-6.55),("VIGILANCIA",2.30)):
        plaque(title,x,.26,7.2)
        a.text("Sign_Interior",title,(x,.326,7.22),.28,"StationWhite",rotation=(pi/2,0,pi))
        for dx in (-1.51,1.51):
            b("Detail_SignRod",(x+dx,.26,7.89),(.041,.041,1.06),steel)
    for label,x,y in (("Operador",-8.4,2.70),("Radio",-4.35,2.70),("Vigilancia",2.4,2.70),("Supervisor",7.5,3.90)):
        b("OpsDesk", (x,y,5.00), (2.78,.94,1.0), navy)
        b("OpsDesktop", (x,y,5.54), (2.91,1.05,.11), "StationWood")
        for d in (-.46,.46):
            b("Detail_OpsPanel", (x+d,y-.025,5.89), (.74,.147,.51), steel)
            b("Detail_OpsDisplay", (x+d,y+.06,5.89), (.65,.029,.41), "StationScreen")
            b("Detail_MonitorFoot", (x+d,y-.025,5.610), (.38,.215,.030), steel)
            b("Detail_MonitorStem", (x+d,y-.025,5.639), (.085,.080,.058), steel)
        a.empty("OfficeDesktop_"+label,(x-.18,y+.34,5.595))
        a.empty("PoliceStaff_"+label,(x,y+.88,4.50))
        a.empty("PoliceLook_"+label,(x,y,4.50))
    for x, span in ((-7.14,7.92),(5.15,6.10)):
        b("WallDisplay", (x,-4.8,6.43), (span,.15,2.10), navy)
        for side in (-1,1):
            b("Detail_DisplayStand",(x+side*(span*.5-.28),-4.85,5.71),(.19,.22,2.42),steel)
        if x < 0:
            continue
        for line in range(10):
            xx=x+(line%5-2)*1.20
            yy=5.75+(line//5)*1.06
            b("Detail_DisplayTile",(xx,-4.703,yy),(.88,.035,.021),"StationBlue")
    a.empty("DispatchBoard",(-7.14,-4.707,6.47))
    a.empty("DispatchBoard_Recepcion",(-9.05,-3.718,2.35))
    b("WallDisplay",(-9.05,-3.63,2.35),(4.12,.14,1.29),navy)
    for i,(x,y) in enumerate(((-7.0,-6.9),(0,-8),(8,-7),(-8.0,3),(0,2),(7.9,6.7),(0,10))):
        b("CeilingLight", (x,y,8.29), (2.2,.52,.10), "StationLamp")
        a.empty("StationLight_Operaciones_"+str(i),(x,y,8.10))
    for label,x,z in (("Espera",0,2.65),("Archivo",-8.65,6.4)):
        plaque(label,x,z,2.53)

    groups={}
    for obj in tuple(root.children):
        if obj.type!="MESH": continue
        label=obj.name.split(".")[0]
        if label.startswith("Detail_") or label in {"CellBar","CeilingLight"}:
            key=("Detail_Station" if label.startswith("Detail_") else label,obj.data.materials[0].name)
            groups.setdefault(key,[]).append(obj)
    for (label,material),items in groups.items():
        if len(items)<2: continue
        with bpy.context.temp_override(active_object=items[0], selected_editable_objects=items, selected_objects=items):
            bpy.ops.object.join()
        items[0].name=label+"_"+material
    a.empty("PatrolOrigin", (0,front-.5,.12))
    bpy.context.view_layer.update()
    return root


def build_console():
    root = a.begin("OfficeConsole", "City/Shops")
    b = a.fast_box
    b("Housing", (0, 0, .019), (.36, .17, .038), "StationNavy", bevel=.007)
    b("KeyBed", (0, 0, .035), (.318, .139, .012), "StationSteel", bevel=.004)
    for row in range(3):
        for col in range(9):
            x, y = (col-4)*.033, (row-1)*.033
            key = f"OfficeKey_{col-3}" if row == 1 and 3 <= col <= 5 else "KeyCap"
            b(key, (x,y,.045), (.027,.025,.011), "StationBlue" if key != "KeyCap" else "StationNavy", bevel=.002)
    b("StatusLight", (.149,.068,.044), (.024,.012,.007), "StationScreen", bevel=.002)
    keys = [part for part in root.children if part.name.startswith("KeyCap")]
    with bpy.context.temp_override(active_object=keys[0], selected_editable_objects=keys, selected_objects=keys):
        bpy.ops.object.join()
    return root


def export():
    path = a.export_asset("Local_Comisaria")
    entries = []
    for key, (hex_color, alpha, roughness, glow) in COLORS.items():
        r, g, b = (int(hex_color[i:i+2], 16)/255 for i in (0,2,4))
        entries.append(dict(name="Alarma_"+key,r=r,g=g,b=b,a=alpha,roughness=roughness,metallic=0,emission=glow))
    (path.parent/"station_materials.json").write_text(json.dumps({"materials":entries}, indent=2)+"\n", encoding="utf8")
    return path


if __name__ == "__main__":
    build()
    export()
    build_console()
    a.export_asset("OfficeConsole")
