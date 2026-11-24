"""Reimporta los interiores y comprueba que sus muebles dejan rutas a cajas y mesas."""
import json
import math
import re
from pathlib import Path

import bpy
from mathutils import Vector


ROOT = Path(__file__).resolve().parents[5]
SHOPS = ROOT / "Assets/Party/Art/City/Shops"
INTERIORS = SHOPS / "RestaurantInteriors"


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def visible_bounds(mesh):
    points = [mesh.matrix_world @ Vector(corner) for corner in mesh.bound_box]
    return (-max(p.x for p in points), -max(p.y for p in points),
            -min(p.x for p in points), -min(p.y for p in points))


def contains(outer, inner, gap=.006):
    return outer[0] - gap <= inner[0] and outer[1] - gap <= inner[1] and outer[2] + gap >= inner[2] and outer[3] + gap >= inner[3]


layout = next(s for s in read(SHOPS / "shop_layouts.json")["shops"] if s["kind"] == "comida")
blocks = list(zip(*[iter(layout["obstacles"])] * 4))
config = read(INTERIORS / "interiors.json")
palette = {material["name"] for material in config["materials"]}
assert len(config["interiors"]) == 5
cities = read(ROOT / "Assets/Party/Art/BlenderScripts/City25~/city_objects.json")
branches = [place["name"] for obj in cities["objects"] if (place := obj.get("place")) and place["kind"] == "comida"]
assert len(branches) == 6 and set(branches) == {design["name"] for design in config["interiors"]}

for design in config["interiors"]:
    asset = design["asset"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(INTERIORS / (asset + ".fbx")))
    meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    blockers = [obj for obj in meshes if obj.name.startswith(("R95_Obstacle_", "R97_Obstacle_"))]
    assert len(meshes) == 8 and len(blockers) == 4, (asset, [m.name for m in meshes])
    assert all(finish["material"] in palette for finish in design["finishes"])
    assert all(any(contains(block, visible_bounds(obj)) for block in blocks) for obj in blockers), (
        asset, [(obj.name, visible_bounds(obj)) for obj in blockers])
    used = {mat.name for mesh in meshes for mat in mesh.data.materials}
    unknown = {name for name in used if re.sub(r"\.\d+$", "", name) not in palette}
    assert not unknown, (asset, unknown)
    print(asset, len(meshes) - len(blockers), "mallas visibles", len(blockers), "muebles con volumen de colisión")

x0, z0, x1, z1 = layout["walkable"]
def clear(x, z):
    return not any(a - .30 < x < c + .30 and b - .30 < z < d + .30 for a, b, c, d in blocks)
grid = {(round((x0 + i * .5) * 2) * .5, round((z0 + j * .5) * 2) * .5)
        for i in range(int((x1 - x0) * 2) + 1) for j in range(int((z1 - z0) * 2) + 1)
        if clear(x0 + i * .5, z0 + j * .5)}
def nearest(target):
    cell = min(grid, key=lambda cell: math.dist(target, cell))
    assert math.dist(target, cell) <= .65, (target, cell)
    return cell

entry = nearest((0, 9.7))
seen = {entry}
pending = [entry]
while pending:
    x, z = pending.pop()
    for dx in (-.5, 0, .5):
        for dz in (-.5, 0, .5):
            at = x + dx, z + dz
            if at in grid and at not in seen:
                seen.add(at)
                pending.append(at)
booths = [(7.25, z + offset) for z in (6.6, 3.6, .6) for offset in (-.75, .75)]
communal = [(-3.6 + 1.5 * side, 4.9 - stool * .75) for stool in (0, 2, 3) for side in (-1, 1)]
communal.append((-2.1, 4.9 - 5 * .75))
counter = [(-1.15, -6.12), (1.85, -6.12)]
stops = [nearest(p) for p in booths + communal + counter]
assert len(set(stops[:13])) == 13 and all(stop in seen for stop in stops)
print("INTERIORS_PASSED", len(branches), "sucursales; dos cajas y 13 accesos a las mesas conectados")
