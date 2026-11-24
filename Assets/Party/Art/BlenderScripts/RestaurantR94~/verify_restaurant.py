"""Reimporta los FBX con Blender y contrasta carta, superficies y puntos de agarre."""
import json
import math
import re
from pathlib import Path

import bpy
from mathutils import Vector


ROOT = Path(__file__).resolve().parents[5]
SHOP = ROOT / "Assets" / "Party" / "Art" / "City" / "Shops"
PRODUCTS = ROOT / "Assets" / "Party" / "Art" / "Props" / "ShopObjects"


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def nodes(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return list(bpy.context.scene.objects)


def extent(meshes):
    verts = [part.matrix_world @ Vector(corner) for part in meshes for corner in part.bound_box]
    return tuple(min(v[i] for v in verts) for i in range(3)), tuple(max(v[i] for v in verts) for i in range(3))


def one(objects, name):
    matches = [node for node in objects if re.fullmatch(re.escape(name) + r"(?:\.\d+)?", node.name)]
    assert len(matches) == 1, (name, [node.name for node in matches])
    return matches[0].matrix_world.translation


food = read(PRODUCTS / "restaurant_menus.json")
layout = next(layout for layout in read(SHOP / "shop_layouts.json")["shops"] if layout["kind"] == "comida")
colors = {data["name"] for data in read(SHOP / "shop_materials.json")["materials"]}
assert [post["role"] for post in layout["staff"]] == ["caja", "cajero", "cocinero", "cocinera", "barista", "despacho", "mesero"]
assert all(post["top"] in colors and post["bottom"] in colors for post in layout["staff"])
old_food = next(item for item in read(PRODUCTS / "catalog.json")["items"] if item["id"] == "Pizza")
for item in food["items"] + [old_food]:
    name = item["id"]
    objects = nodes(PRODUCTS / (name + ".fbx"))
    meshes = [node for node in objects if node.type == "MESH"]
    lo, hi = extent(meshes)
    support = one(objects, "Support")
    right, left = one(objects, "Grip_R"), one(objects, "Grip_L")
    assert abs(support.z - lo[2]) < .007, (name, support, lo)
    assert abs(right.z - left.z) < .006 and abs(right.y - left.y) < .008, (name, right, left)
    if name != "Pizza":
        gap = max(abs(right.x), abs(left.x)) - max(abs(lo[0]), abs(hi[0]))
        assert -.010 < gap < .018, (name, gap)
    size = [b - a for a, b in zip(lo, hi)]
    assert .06 < size[0] < .33 and .02 < size[2] < .19, (name, size)
    # Dos platos enfrentados en un reservado y un pedido en cada uno de los lados de la mesa larga.
    assert size[1] * .5 + .17 < .40 and size[1] * .5 + .30 < .50, (name, size)
    assert size[1] < .34, (name, "pedidos de los reservados se solapan")
    print(name, "dimensiones", tuple(round(n, 3) for n in size), "dos manos" if item["twoHands"] else "una mano")

objects = nodes(SHOP / "Local_Comida.fbx")
for prefix, count in (("MenuBoard", 3), ("BoothTable", 3), ("CommunalTable", 1)):
    meshes = [node for node in objects if node.type == "MESH" and node.name.startswith(prefix)]
    assert len(meshes) == count, (prefix, len(meshes))

plan = ROOT / "Assets" / "Party" / "Art" / "BlenderScripts" / "City25~" / "city_objects.json"
world = read(plan)
branches = [obj["place"]["name"] for obj in world["objects"] if obj.get("place") and obj["place"]["kind"] == "comida"]
assert len(branches) == 6 and set(branches) == {menu["name"] for menu in food["menus"]}, branches
assert all(len(set(menu["products"])) == 3 for menu in food["menus"])
assert {id for menu in food["menus"] for id in menu["products"]} == {item["id"] for item in food["items"]} | {"Pizza"}
print("RESTAURANT_ASSETS_PASSED", len(food["items"]) + 1, "alimentos", len(branches), "sucursales")
