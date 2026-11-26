"""Ampliaciones de Villa Alarma. Las coordenadas del plano se guardan en el espacio local de Unity."""
import json
import math
from pathlib import Path
from collections import deque

import bpy
from mathutils import Vector


ART = Path(__file__).resolve().parents[1]
DETAILS = ART / "City" / "CompactDetails"
BASE, STOREY = .10, 4.40
FLIGHT, LANDING, LANE = 3.30, 1.28, 1.36
STEP = .5

PALETTES = {
    "supermercado": ("Mercado Grande", "C95C25", "DBD5C6", "36474A", [(5.75, -7.38, -1, 0)]),
    "joyeria": ("Brilla Joyería", "614481", "BDAF9F", "282738", [(2.25, 5.75, -1, 0)]),
    "banco": ("Banco Central", "296453", "D2C7AF", "273F40", [(6.25, -2.75, 1, 0), (-5.5, 4.5, 0, -1)]),
}


def xyz(point):
    x, y, z = point
    return (-x, -z, y)


def point(x, y, z):
    return dict(x=round(x, 4), y=round(y, 4), z=round(z, 4))


class Plan:
    def __init__(self):
        self.cells = []
        self.ids = {}
        self.floors = {}
        self.entries = []
        self.destinations = set()

    def cell(self, p):
        key = tuple(round(v, 4) for v in p)
        if key not in self.ids:
            self.ids[key] = len(self.cells)
            self.cells.append((key, set()))
        return self.ids[key]

    def link(self, first, second):
        if first != second:
            self.cells[first][1].add(second)
            self.cells[second][1].add(first)

    def floor(self, height, blocked):
        cells = {}
        for ix in range(-18, 19):
            for iz in range(-20, 21):
                x, z = ix * STEP, iz * STEP
                if any(a-.28 < x < c+.28 and b-.28 < z < d+.28 for a,b,c,d in blocked):
                    continue
                cells[ix, iz] = self.cell((x, height, z))
        for ix, iz in cells:
            for dx, dz in ((1, 0), (0, 1), (1, 1), (1, -1)):
                neighbour = (ix + dx, iz + dz)
                if neighbour in cells and (not dx or not dz or (ix+dx, iz) in cells and (ix, iz+dz) in cells):
                    self.link(cells[ix, iz], cells[neighbour])
        self.floors[height] = tuple(cells.values())

    def at_floor(self, index, height):
        x, _, z = self.cells[index][0]
        cx, _, cz = min((self.cells[i][0] for i in self.floors[height]),
                         key=lambda p: (p[0]-x)**2+(p[2]-z)**2)
        distance = math.hypot(cx-x, cz-z)
        if distance > .82:
            raise ValueError(f"Descansillo sin conexión horizontal: {x}, {height}, {z} ({distance:.2f} m)")
        self.link(index, self.cell((cx, height, cz)))

    def flight(self, stair, lower):
        upper = round(lower + STOREY, 2)
        middle = lower + STOREY * .5
        run = stair.run
        for lane, offset in enumerate((-.29, .29)):
            left, right = -stair.center + offset, stair.center + offset
            turn = run + (.90 if lane == 0 else .35)
            path = [stair.at(-.78, left, lower), stair.at(-.31, left, lower)]
            path += [stair.at(run * i / 8, left, lower + (middle-lower) * i / 8) for i in range(9)]
            path += [stair.at(turn, left+(right-left)*i/3, middle) for i in range(4)]
            path += [stair.at(run * (8-i) / 8, right, middle + (upper-middle) * i / 8) for i in range(9)]
            path += [stair.at(-.31, right, upper), stair.at(-.78, right, upper)]
            indices = [self.cell(p) for p in path]
            self.destinations.update(indices)
            for a, b in zip(indices, indices[1:]):
                self.link(a, b)
            if lower == BASE:
                self.entries.append(indices[0])
            else:
                self.at_floor(indices[0], lower)
            self.at_floor(indices[-1], upper)

    def output(self):
        parent = {self.entries[0]: None}
        pending = deque(parent)
        while pending:
            i = pending.popleft()
            for neighbor in sorted(self.cells[i][1]):
                if neighbor not in parent:
                    parent[neighbor] = i
                    pending.append(neighbor)
        seen = set()
        for destination in self.destinations:
            if destination not in parent:
                raise ValueError(f"Destino desconectado: {self.cells[destination][0]}")
            i = destination
            while i is not None and i not in seen:
                seen.add(i)
                i = parent[i]
        # Mantiene dos celdas a los lados de los recorridos para ceder paso y rodear a otros clientes.
        for _ in range(2):
            seen |= {neighbor for i in seen for neighbor in self.cells[i][1]}
        remap = {value: i for i, value in enumerate(sorted(seen))}
        return ([dict(position=point(*self.cells[i][0]), links=sorted(remap[n] for n in self.cells[i][1] if n in remap))
                 for i in remap], [remap[i] for i in self.entries])


class Stair:
    def __init__(self, config, compact=False):
        x, z, dx, dz = config
        self.direction = dx, dz
        self.run, landing, self.lane = (3.08, 1.22, 1.22) if compact else (FLIGHT, LANDING, LANE)
        self.length = self.run+landing
        self.half_width = self.lane+.05
        self.center = self.lane*.5+.05
        self.origin = x-dx*self.length*.5, z-dz*self.length*.5
        corners = [self.at(u, v, 0) for u in (0,self.length) for v in (-self.half_width,self.half_width)]
        self.bounds = rect(corners)

    def at(self, run, width, height):
        dx, dz = self.direction
        x, z = self.origin
        return (x+dx*run-dz*width, height, z+dz*run+dx*width)

    def box(self, shop, group, material, u, v, h):
        points = [self.at(a,b,0) for a in u for b in v]
        shop.box(group, material, rect(points), h)

    def model(self, shop, lower, supported=False):
        middle, upper = lower + STOREY*.5, lower+STOREY
        run, end_of_landing, half = self.run, self.length, self.half_width
        for returning, center, start in ((False,-self.center,lower),(True,self.center,middle)):
            edge = [center-self.lane*.5+.006, center+self.lane*.5-.006]
            for i in range(12):
                u, v = run*i/12, run*(i+1)/12
                height = start+(STOREY*.5)*(i+.5)/12
                if returning:
                    u, v = run-v, run-u
                self.box(shop, "Detail_Steps", "floor", (u,v), edge, (height-.15, height))
                rim = v-.025 if returning else u
                self.box(shop, "Detail_Nosings", "accent", (rim, rim+.025), edge, (height+.001, height+.012))
            begin, end = (run, 0.) if returning else (0., run)
            polygon = [self.at(begin, edge[0], start), self.at(begin, edge[1], start),
                       self.at(end, edge[1], start+STOREY*.5), self.at(end, edge[0], start+STOREY*.5)]
            shop.prism("Collision_Slope", "floor", polygon, .12)
            if supported:
                for side in (-1, 1):
                    edge_x = center+side*(self.lane*.5-.067)
                    beam = [self.at(begin, edge_x-.05, start-.105), self.at(begin, edge_x+.05, start-.105),
                            self.at(end, edge_x+.05, start+STOREY*.5-.105), self.at(end, edge_x-.05, start+STOREY*.5-.105)]
                    shop.prism("Structure_Stringer", "dark", beam, .19)
            for side in (-1, 1):
                q = center+side*(self.lane*.5+.02)
                rail = [self.at(begin, q-.035, start+.91), self.at(begin, q+.035, start+.91),
                        self.at(end, q+.035, start+STOREY*.5+.91), self.at(end, q-.035, start+STOREY*.5+.91)]
                shop.prism("Structure_StairRails", "dark", rail, .045)
                for k in range(5):
                    fraction = k/4
                    u = begin+(end-begin)*fraction
                    at = start+STOREY*.5*fraction
                    self.box(shop, "Structure_StairRails", "dark", (u-.023,u+.023), (q-.023,q+.023), (at,at+.91))
                # Vidrio bajo el pasamanos para que no se pueda caer entre postes.
                shop.prism("Structure_StairGlass", "glass", rail, .76)
        self.box(shop, "Structure_Landing", "floor", (run,end_of_landing), (-half,half), (middle-.15,middle))
        if supported:
            self.box(shop, "Structure_LandingBeam", "dark", (end_of_landing-.23,end_of_landing), (-half,half), (middle-.33,middle-.15))
            for edge in (-half+.13, half-.13):
                self.box(shop, "Structure_LandingPost", "dark", (end_of_landing-.23,end_of_landing), (edge-.105,edge+.105), (lower,middle-.32))
            self.box(shop, "Structure_StairGlass", "glass", (end_of_landing-.055,end_of_landing), (-half,half), (middle,middle+1.00))
            self.box(shop, "Structure_StairRails", "dark", (end_of_landing-.072,end_of_landing+.017), (-half,half), (middle+1.00,middle+1.06))
        else:
            self.box(shop, "Structure_StairRails", "dark", (end_of_landing-.055,end_of_landing), (-half,half), (middle,middle+1.04))
        self.box(shop, "Structure_StairGlass", "glass", (run,end_of_landing), (-half,-half+.045), (middle,middle+.98))
        self.box(shop, "Structure_StairGlass", "glass", (run,end_of_landing), (half-.045,half), (middle,middle+.98))
        for q in (-half,half-.055):
            self.box(shop, "Structure_AtriumGlass", "glass", (0,end_of_landing), (q,q+.055), (upper,upper+1.02))
            self.box(shop, "Structure_AtriumRails", "dark", (0,end_of_landing), (q-.01,q+.065), (upper+1.02,upper+1.09))
        self.box(shop, "Structure_AtriumGlass", "glass", (end_of_landing-.055,end_of_landing), (-half,half), (upper,upper+1.05))
        self.box(shop, "Structure_AtriumGlass", "glass", (-.055,0), (-half,0), (upper,upper+1.05))


def rect(points):
    return (min(p[0] for p in points), min(p[2] for p in points), max(p[0] for p in points), max(p[2] for p in points))


def linear(hex_color):
    values = srgb(hex_color)
    return [v/12.92 if v<.04045 else ((v+.055)/1.055)**2.4 for v in values]


def srgb(hex_color):
    return [int(hex_color[i:i+2],16)/255 for i in (0,2,4)]


def palette(kind):
    _, accent, floor, dark, _ = PALETTES[kind]
    return {"accent": accent, "floor": floor, "dark": dark, "glass": "729295",
            "stone": "E2DFD5", "metal": "9AA8AA", "light": "F7EFDB", "wood": "88694B",
            "leaf": "56804E", "fabric": "B39977", "blue": "547B91", "red": "B95A47"}


class Shop:
    def __init__(self, kind, root=None, materials=None):
        self.kind = kind
        self.root = root
        if root is None:
            self.root = bpy.data.objects.new("Ampliacion_" + kind, None)
            bpy.context.scene.collection.objects.link(self.root)
        self.geometry = {}
        self.materials = materials if materials is not None else {}
        for key, color in (palette(kind).items() if materials is None else ()):
            name = f"Upper_{kind}_{key}"
            mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
            alpha = .42 if key == "glass" else 1
            mat.diffuse_color = (*linear(color), alpha)
            mat.use_nodes = True
            node = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
            node.inputs["Base Color"].default_value = mat.diffuse_color
            node.inputs["Roughness"].default_value = .55
            node.inputs["Alpha"].default_value = alpha
            self.materials[key] = mat
        self.stations, self.cameras, self.lamps, self.guards = [], [], [], []
        self.checkouts = []
        self.work = []
        self.blocked = []

    def prism(self, group, material, top, thickness):
        # Ordena la cara superior para que la colisión funcione también en el FBX.
        p = list(map(xyz, top))
        if (Vector(p[1])-Vector(p[0])).cross(Vector(p[2])-Vector(p[0])).z < 0:
            p.reverse()
        vertices, faces = self.geometry.setdefault((group, material), ([], []))
        n = len(vertices)
        vertices.extend(p + [(x,y,z-thickness) for x,y,z in p])
        faces.extend(tuple(n+i for i in face) for face in
                     ((0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)))

    def box(self, group, material, bounds, height):
        x0,z0,x1,z1 = bounds
        bottom, top = height
        if min(x1-x0, z1-z0, top-bottom) < .001:
            return
        self.prism(group, material, [(x0,top,z0),(x1,top,z0),(x1,top,z1),(x0,top,z1)], top-bottom)

    def block(self, group, material, bounds, height):
        self.box(group, material, bounds, height)
        self.blocked.append(bounds)

    def text(self, label, location, size=.27, material="light"):
        font = bpy.data.curves.new(label, "FONT")
        font.body = label
        font.align_x = "CENTER"
        font.align_y = "CENTER"
        font.size = size
        font.extrude = .002
        obj = bpy.data.objects.new("Detail_Lettering", font)
        bpy.context.scene.collection.objects.link(obj)
        obj.parent = self.root
        obj.location = xyz(location)
        obj.rotation_euler.x = math.pi/2
        font.materials.append(self.materials[material])
        bpy.context.view_layer.update()
        mesh = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        world = obj.matrix_world.copy()
        bpy.data.objects.remove(obj, do_unlink=True)
        lettering = bpy.data.objects.new("Detail_Lettering", mesh)
        bpy.context.scene.collection.objects.link(lettering)
        lettering.parent = self.root
        lettering.matrix_world = world

    def slab(self, height, hole, width=19.8, depth=22.2):
        a,b,c,d = hole
        x,z = width*.5,depth*.5
        for bounds in ((-x,-z,a,z),(c,-z,x,z),(a,-z,c,b),(a,d,c,z)):
            self.box("Structure_Slab", "floor", bounds, (height-.24,height))

    def shell(self, low, high, sign, roof):
        for bounds in ((-9.9,-11.1,-9.65,11.1),(9.65,-11.1,9.9,11.1),(-9.65,-11.1,9.65,-10.85)):
            self.box("Structure_Walls", "stone", bounds, (low,high))
        for bottom, top in ((low,low+.90),(low+3.11,high)):
            self.box("Structure_Facade", "stone", (-9.9,10.85,9.9,11.1), (bottom,top))
        self.box("Structure_WindowWall", "glass", (-9.9,11.01,9.9,11.08), (low+.90,low+3.11))
        for x in (-9.62,-6.6,-3.35,0,3.35,6.6,9.62):
            self.box("Structure_Mullions", "dark", (x-.073,10.86,x+.073,11.18), (low+.89,low+3.16))
        self.box("Structure_Band", "accent", (-9.92,10.92,9.92,11.23), (high-.51,high-.04))
        self.text(sign, (0, high-.28, 11.25), .27)
        if self.kind == "banco":
            for x in (-9.55, -3.35, 3.35, 9.55):
                self.box("Detail_Pilasters", "stone", (x-.18,11.08,x+.18,11.24), (low+.02,high-.52))
                self.box("Detail_Pilasters", "metal", (x-.24,11.09,x+.24,11.26), (low+.02,low+.21))
            for z in (-10.6,-3.5,3.5,10.6):
                for side in (-1,1):
                    x = side*9.94
                    self.box("Detail_Pilasters", "stone", (x-.09,z-.19,x+.09,z+.19), (low,high-.15))
        elif self.kind == "joyeria":
            for x in (-8.30,-5.02,-1.67,1.67,5.02,8.30):
                self.box("Detail_MetalFins", "fabric", (x-.022,11.09,x+.022,11.17), (low+1.0,low+3.04))
            self.box("Detail_WindowTrim", "fabric", (-9.9,11.09,9.9,11.2), (low+.88,low+.94))
        else:
            self.box("Detail_WindowTrim", "accent", (-9.9,11.08,9.9,11.19), (low+.45,low+.61))
            for side in (-1,1):
                x = 9.93*side
                self.box("Detail_WindowTrim", "accent", (x-.061,-10.9,x+.061,10.9), (low+.45,low+.61))
        if roof:
            self.box("Structure_Roof", "stone", (-10.04,-11.24,10.04,11.24), (high-.19,high+.07))
            for bounds in ((-10,-11.2,-9.78,11.2),(9.78,-11.2,10,11.2),
                           (-9.78,-11.2,9.78,-10.98),(-9.78,10.98,9.78,11.2)):
                self.box("Structure_Parapet", "dark", bounds, (high+.07,high+.34))
        for x,z in ((-5,-6),(0,-5),(5,-5),(-6,3),(0,3),(6,3),(0,8)):
            self.box("Detail_Lamps", "light", (x-.63,z-.19,x+.63,z+.19), (high-.28,high-.21))
            self.lamps.append(point(x,high-.38,z))

    def panel(self, label, x, z, floor, width):
        self.box("Detail_Panels", "accent", (x-width/2,z-.05,x+width/2,z+.03), (floor+2.29,floor+2.92))
        self.text(label, (x,floor+2.59,z+.045), .30)

    def display(self, x, z, height, collectible=True, style="metal"):
        self.box("Furniture_Display", "dark", (x-.87,z-.35,x+.87,z+.35), (height+.03,height+.92))
        self.block("Furniture_Display", style, (x-.93,z-.38,x+.93,z+.38), (height+.92,height+1.035))
        for dx in (-.63,.63):
            self.box("Detail_Trays", "fabric", (x+dx-.13,z-.17,x+dx+.13,z+.17), (height+1.036,height+1.08))
            if self.kind == "joyeria":
                cx = x + dx
                self.box("Detail_Jewelry", "dark", (cx-.10,z-.114,cx+.10,z+.10), (height+1.08,height+1.143))
                for ox, oz, sx, sz in ((-.054,0,.023,.09),(.054,0,.023,.09),(0,-.055,.088,.022),(0,.055,.088,.022)):
                    self.box("Detail_Jewelry", "metal", (cx+ox-sx*.5,z+oz-sz*.5,cx+ox+sx*.5,z+oz+sz*.5),
                             (height+1.144,height+1.168))
            elif self.kind == "banco":
                self.box("Detail_Documents", "light", (x+dx-.103,z-.108,x+dx+.11,z+.078), (height+1.08,height+1.093))
        if collectible:
            self.stations.append(dict(stand=point(x,height,z+.74), item=point(x,height+1.036,z+.29)))

    def shelf(self, x, z, h, color):
        self.blocked.append((x-1.34,z-.34,x+1.34,z+.34))
        self.box("Furniture_Shelving", "dark", (x-1.33,z-.34,x+1.33,z+.34), (h+.01,h+.22))
        self.box("Furniture_Shelving", "dark", (x-1.31,z-.036,x+1.31,z+.036), (h+.22,h+1.76))
        for end in (-1.28,1.28):
            self.box("Furniture_Shelving", "dark", (x+end-.047,z-.335,x+end+.047,z+.335), (h+.22,h+1.76))
        for level in (.28,.68,1.06,1.46):
            self.box("Furniture_Shelving", "metal", (x-1.32,z-.34,x+1.32,z+.34), (h+level,h+level+.043))
            for side in (-1,1):
                shelf_z = z + side*.185
                for i in range(7):
                    item = x-1.11+i*.36
                    self.box("Detail_Stock", color if (i+side)%3 else "stone",
                             (item-.131,shelf_z-.119,item+.131,shelf_z+.119),
                             (h+level+.045,h+level+.27+(i%2)*.06))

    def seat(self, x, z, h, textile):
        self.block("Furniture_Seating", "dark", (x-1.15,z-.36,x+1.15,z+.36), (h+.01,h+.44))
        self.box("Furniture_Seating", textile, (x-1.19,z-.37,x+1.19,z+.37), (h+.44,h+.56))
        self.box("Furniture_Seating", textile, (x-1.19,z-.39,x+1.19,z-.24), (h+.53,h+1.03))

    def plant(self, x, z, h):
        self.block("Furniture_Planters", "stone", (x-.3,z-.32,x+.3,z+.32), (h+.01,h+.46))
        for i in range(5):
            u, v = x+math.sin(i*2.4)*.15, z+math.cos(i*2.4)*.15
            self.box("Detail_PlantLeaves", "leaf", (u-.075,v-.075,u+.075,v+.075), (h+.44,h+.76+(i%3)*.13))

    def divider(self, z, h, opening=(-1.25,1.25)):
        for a,b in ((-9.65,opening[0]),(opening[1],9.65)):
            self.block("Structure_Divider", "glass", (a,z-.045,b,z+.045), (h,h+2.65))
            for x in (a+.04,b-.04):
                self.box("Structure_Divider", "dark", (x-.035,z-.065,x+.035,z+.065), (h,h+2.73))
        self.box("Detail_DividerFrame", "dark", (-9.65,z-.05,9.65,z+.05), (h+2.65,h+2.74))

    def watch(self, x, z, h, toward_x, toward_z):
        self.cameras.append(dict(position=point(x,h+3.70,z), look=point(toward_x,0,toward_z)))

    def furnish(self, index, h):
        if self.kind == "supermercado":
            self.divider(-6.02,h,(-3.45,-.75))
            self.panel("RECAUDACIÓN",-2.10,-5.99,h,2.58)
            self.panel("HOGAR Y TEMPORADA",-2,8.45,h,4.70)
            for x,z,color in ((-6.2,5.15,"red"),(5.75,4.05,"blue"),(-6.2,-.35,"blue"),
                              (5.75,-1.45,"red"),(-6.2,-4.8,"accent"),(1.5,-3.3,"blue")):
                self.shelf(x,z,h,color)
            for x,z in ((-4.9,2.95),(3.95,2.55),(-4.85,-2.55),(6.4,-4.9),(1.55,-.65),(-2.65,5.15)):
                self.display(x,z,h)
            self.cash_office(-2.9,-9.38,h)
            self.watch(-8.35,7.45,h,1,-1)
            self.watch(7.65,-5.55,h,-1,1)
            self.watch(.1,7.8,h,0,-1)
            self.watch(7.9,5.9,h,-1,-.45)
            self.watch(2.4,-5.65,h,-.3,1)
            self.guards.append(dict(position=point(8.75,h,-8.85),look=point(-1,0,.15)))
        elif self.kind == "joyeria":
            self.divider(-5.55,h,(-7.5,-5.15))
            self.panel("COLECCIÓN PRIVADA",-6.30,-5.52,h,3.35)
            self.panel("GALERÍA DE RELOJES",1.5,8.52,h,3.8)
            for x,z in ((-5.9,5.95),(6.75,3.05),(-5.6,.5),(1.5,1.75),(-1.4,-2.45),(3.7,-3.90)):
                self.display(x,z,h,style="wood")
            for x,z in ((-7.65,8.25),(7.35,-1.8),(-7.75,-3.45)):
                self.seat(x,z,h,"fabric")
            for z in (7.85,8.02):
                self.box("Detail_FloorInlay", "fabric", (-7.5,z,7.5,z+.04), (h+.002,h+.009))
            for x in (-3.95,-.2,3.55):
                self.display(x,-7.85,h,collectible=False,style="wood")
            self.safe(6.95,-9.25,h)
            self.watch(8.4,7.55,h,-1,-1)
            self.watch(-8.35,-4.65,h,1,1)
            self.watch(7.9,-8.9,h,-1,.30)
            self.guards.append(dict(position=point(-8.65,h,-8.3),look=point(1,0,.5)))
        elif index == 1:
            self.panel("ATENCIÓN BANCARIA",-2.75,-4.63,h,4.8)
            for x in (-5.75,.0):
                self.bank_checkout(x,-4.95,h)
            for x,z in ((-.4,5.90),(5.1,5.95),(-3.25,1.3),(5.8,1.8)):
                self.display(x,z,h,style="wood")
            for x,z in ((-7.1,8.35),(-7.7,-7.25),(3.9,-7.35)):
                self.seat(x,z,h,"dark")
            self.divider(-8.53,h,(3.6,6.1))
            self.panel("ARCHIVO",4.85,-8.5,h,2.0)
            for x in (-5,-1.5,2):
                self.shelf(x,-9.74,h,"fabric")
            self.watch(-8.35,8.2,h,1,-1)
            self.watch(8.45,-6.3,h,-1,1)
        else:
            self.divider(-3.35,h,(5.3,7.7))
            self.panel("CONTROL INTERNO",6.5,-3.32,h,3.4)
            self.panel("VESTÍBULO DE SEGURIDAD",3,9,h,5.2)
            for x,z in ((-1.90,7.05),(4.55,7.65),(-.9,2.5),(4.25,.80)):
                self.display(x,z,h,collectible=False,style="wood")
            self.divider(-7.2,h,(-6.7,-4.3))
            self.panel("BÓVEDA",-5.5,-7.17,h,2.61)
            self.vault(-1.25,-10.3,h)
            self.panel("BÓVEDA PRINCIPAL",-1.25,-9.83,h+.93,3.47)
            for x in (-4.0, 2.8, 6.1):
                self.box("Detail_Lamps", "light", (x-.45,-9.37,x+.45,-9.05), (h+4.11,h+4.17))
                self.lamps.append(point(x,h+4.00,-9.20))
            for x in (3.9,7.35):
                self.safe(x,-9.72,h)
            self.display(1.7,-8.6,h,collectible=False,style="wood")
            self.box("Detail_Documents","light",(1.80,-8.94,2.0,-8.73),(h+1.036,h+1.050))
            self.work.append(point(1.7,h+1.035,-8.6))
            self.watch(-7.8,9.2,h,1,-1)
            self.watch(8.5,-2.55,h,-.25,-1)
            self.watch(-7.8,-8.4,h,1,-.31)
            self.guards.append(dict(position=point(8.8,h,-6.35),look=point(-1,0,.3)))
        corners = ((-8.83,9.35),(8.83,9.35))
        if self.kind != "supermercado":
            corners += ((8.83,-9.5),)
        for x,z in corners:
            if not any(a-.35 < x < c+.35 and b-.35 < z < d+.35 for a,b,c,d in self.blocked):
                self.plant(x,z,h)

    def cash_office(self, x, z, h):
        self.block("Furniture_Office", "wood", (x-2.05,z-.42,x+2.05,z+.42), (h+.01,h+.99))
        self.box("Detail_Office", "dark", (x-.47,z-.13,x+.38,z+.14), (h+.99,h+1.57))
        self.safe(x-3.6,z,h)

    def bank_checkout(self, x, z, h):
        self.block("Furniture_BankCounter", "dark", (x-1.42,z-.475,x+1.42,z+.475), (h,h+.94))
        self.box("Furniture_BankCounter", "wood", (x-1.43,z-.475,x+1.43,z+.475), (h+.94,h+1.039))
        for side in (-1,1):
            cx=x+side*1.02
            self.box("Detail_TellerTrim", "accent", (cx-.35,z+.477,cx+.35,z+.499), (h+.56,h+.67))
        self.box("Detail_Monitor", "dark", (x+.34,z-.20,x+.88,z-.10), (h+1.04,h+1.45))
        self.box("Detail_Monitor", "blue", (x+.39,z-.215,x+.83,z-.196), (h+1.13,h+1.40))
        self.box("Detail_Documents", "light", (x-.43,z-.34,x-.24,z-.10), (h+1.04,h+1.052))
        stand=point(x+.15,h,z+.73)
        queue=[stand,point(x+.15,h,z+1.63),point(x+.15,h,z+2.53)]
        self.checkouts.append(dict(surface=point(x,h+1.039,z), queue=queue))
        for p in queue[1:]:
            xx,zz=p["x"],p["z"]
            self.box("Detail_Queue", "accent",(xx-.27,zz-.18,xx+.27,zz+.18),(h+.001,h+.008))

    def safe(self, x, z, h):
        self.block("Furniture_Safe", "dark", (x-.61,z-.43,x+.61,z+.43), (h+.01,h+1.30))
        self.box("Detail_SafeDoor", "metal", (x-.49,z+.433,x+.49,z+.491), (h+.14,h+1.18))
        self.box("Detail_SafeDoor", "dark", (x-.09,z+.493,x+.09,z+.56), (h+.61,h+.95))

    def vault(self, x, z, h):
        self.block("Structure_Vault", "dark", (x-1.7,z-.45,x+1.7,z+.42), (h+.01,h+3.36))
        for material, radius, depth, front in (("metal",1.43,.17,z+.43),("dark",1.24,.13,z+.58),("metal",.19,.13,z+.76)):
            top = [(x+radius*math.cos(k*math.tau/24), h+1.61+radius*math.sin(k*math.tau/24)) for k in range(24)]
            vertices = [(a,b,c) for c in (front,front+depth) for a,b in top]
            faces = [tuple(range(23,-1,-1)),tuple(range(24,48))]
            faces += [(i,(i+1)%24,(i+1)%24+24,i+24) for i in range(24)]
            self.mesh("Detail_Vault", material, list(map(xyz,vertices)), faces)
        for dx,dy in ((.72,0),(-.72,0),(0,.72),(0,-.72)):
            self.box("Detail_Vault", "metal", (x+min(0,dx)-.026,z+.73,x+max(0,dx)+.026,z+.82),
                     (h+1.61+min(0,dy)-.026,h+1.61+max(0,dy)+.026))

    def mesh(self, name, material, vertices, faces):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(vertices, [], faces)
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        obj.parent = self.root
        mesh.materials.append(self.materials[material])
        return obj

    def finish(self):
        for (name, material), (vertices, faces) in self.geometry.items():
            self.mesh(name, material, vertices, faces)


def make(kind):
    title, _, _, _, settings = PALETTES[kind]
    shop, graph = Shop(kind), Plan()
    if kind == "banco":
        shop.box("Detail_BankBadge","accent",(-4.40,11.24,4.40,11.43),(3.16,4.0))
        shop.text("BANCO CENTRAL",(0,3.56,11.445),.49)
        for x in (-8.8,8.8):
            shop.box("Detail_Pilasters","metal",(x-.16,11.08,x+.16,11.26),(.12,4.27))
    stairs = [Stair(config, compact=kind=="supermercado") for config in settings]
    for index, stair in enumerate(stairs, 1):
        bottom = round(BASE+(index-1)*STOREY, 2)
        floor = round(BASE+index*STOREY, 2)
        shop.slab(floor, stair.bounds)
        stair.model(shop,bottom)
        sign = {("supermercado",1):"MERCADO GRANDE  /  HOGAR", ("joyeria",1):"BRILLA  /  GALERÍA",
                ("banco",1):"BANCO CENTRAL  /  ATENCIÓN",("banco",2):"BANCO CENTRAL  /  SEGURIDAD"}[kind,index]
        shop.shell(floor,floor+STOREY,sign,index==len(stairs))
        shop.blocked = [stair.bounds]
        if index < len(stairs):
            second = stairs[index]
            shop.blocked.append(second.bounds)
        shop.furnish(index,floor)
        graph.floor(floor,shop.blocked)
    for i, stair in enumerate(stairs):
        graph.flight(stair,round(BASE+i*STOREY,2))
    for station in shop.stations:
        stand = station["stand"]
        index = graph.cell(tuple(stand.values()))
        graph.at_floor(index, stand["y"])
        graph.destinations.add(index)
    for checkout in shop.checkouts:
        for stand in checkout["queue"]:
            index=graph.cell(tuple(stand.values()))
            graph.at_floor(index,stand["y"])
            graph.destinations.add(index)
    nodes, entries = graph.output()
    for station in shop.stations:
        stand = station["stand"]
        if not any(n["position"] == stand for n in nodes):
            raise ValueError(f"{title}: expositor sin acceso en {stand}")
    shop.finish()
    first = stairs[0].bounds
    return shop, dict(kind=kind, floors=1+len(stairs), footprint=dict(x0=first[0],z0=first[1],x1=first[2],z1=first[3]),
                      cells=nodes, entrances=entries, stations=shop.stations, cameras=shop.cameras,
                      lamps=shop.lamps, guards=shop.guards, checkouts=shop.checkouts, work=shop.work)


def export(shop):
    bpy.ops.object.select_all(action="DESELECT")
    for item in (shop.root,*shop.root.children_recursive):
        item.select_set(True)
    bpy.context.view_layer.objects.active = shop.root
    path = DETAILS / (shop.root.name.split(".")[0] + ".fbx")
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward="-Z", axis_up="Y",
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", object_types={"EMPTY","MESH"},
        use_mesh_modifiers=True, bake_anim=False)
    return path


def build_all(write=False):
    records = []
    for kind in PALETTES:
        scene = bpy.data.scenes.new("Villa Alarma | " + PALETTES[kind][0])
        bpy.context.window.scene = scene
        shop, data = make(kind)
        if write:
            export(shop)
        records.append(data)
        print(kind, "pisos", data["floors"], "celdas", len(data["cells"]), "destinos", len(data["stations"]))
    if write:
        (DETAILS/"upper_shops.json").write_text(json.dumps({"shops":records},separators=(",",":")), encoding="utf8")
        colors = []
        for kind in PALETTES:
            for name,color in palette(kind).items():
                r,g,b = srgb(color)
                colors.append(dict(name=f"Upper_{kind}_{name}",r=r,g=g,b=b,a=.42 if name == "glass" else 1,
                                   roughness=.55,metallic=0,emission=0))
        (DETAILS/"upper_shop_materials.json").write_text(json.dumps({"materials":colors},indent=2), encoding="utf8")
    return records
