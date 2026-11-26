using System;
using System.Collections.Generic;
using System.Linq;
using Alarma.AI.CityLife.Editor;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal sealed class City25RestaurantMenu
    {
        private const string Folder = City25Paths.Shops + "/RestaurantInteriors";
        private const string Manifest = Folder + "/interiors.json";
        private static readonly string[] FurnitureVolumes =
        {
            "R95_Obstacle_Bienvenida", "R95_Obstacle_Expositor", "R95_Obstacle_Vitrina"
        };
        private static readonly HashSet<string> Replaced = new(StringComparer.Ordinal)
        {
            "MenuBoard", "MenuTitle", "MenuLine", "MenuPrice", "MenuWire", "WallGraphic", "WallGraphicText",
            "CondimentStand", "Dispenser", "Prop_ProductBox", "PickupShelf", "Cubby", "CubbyNumber",
            "PickupSign", "PickupText", "FloorTiles", "Griddle", "FryerBasket",
            "DrinkCabinet", "SodaFountain", "Nozzle", "Sauce", "CommunalTable", "CommunalLeg"
        };

        [Serializable] private sealed class ManifestData { public Interior[] interiors; }
        [Serializable] private sealed class Interior { public string name, asset; public Finish[] finishes; }
        [Serializable] private sealed class Finish { public string part, material; }

        private readonly Dictionary<string, Interior> interiors;
        private readonly Dictionary<string, Material> materials;

        private City25RestaurantMenu(Dictionary<string, Interior> interiors, Dictionary<string, Material> materials)
        {
            this.interiors = interiors;
            this.materials = materials;
        }

        internal static City25RestaurantMenu Prepare()
        {
            var designs = City25Paths.Read<ManifestData>(Manifest).interiors;
            var paths = Array.ConvertAll(designs, design => PathFor(design.asset))
                .Concat(City25RestaurantWork.Tools.Select(City25RestaurantWork.PathFor)).ToArray();
            foreach (string path in paths) City25Kit.Configure(path, false);
            var declared = FlatMaterialLibrary.UsedNames(paths);
            declared.UnionWith(designs.SelectMany(design => design.finishes.Select(finish => finish.material)));
            var palette = FlatMaterialLibrary.Create(City25Paths.Kit,
                City25Paths.ColorManifests.Append(Manifest).Append(Folder + "/kitchen_materials.json")
                    .Append(Folder + "/service_materials.json"), declared);
            FlatMaterialLibrary.Remap(paths, palette, "Interiores de comida");
            return new City25RestaurantMenu(designs.ToDictionary(design => design.name), palette);
        }

        internal void Install(Transform shop, string place)
        {
            if (!interiors.TryGetValue(place, out var design))
                throw new InvalidOperationException($"Falta el interior diseñado de {place}.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PathFor(design.asset))
                ?? throw new InvalidOperationException($"Falta el FBX del interior de {place}.");
            var finishes = design.finishes.ToDictionary(item => item.part, item => materials[item.material], StringComparer.Ordinal);
            var furnishings = (GameObject)PrefabUtility.InstantiatePrefab(prefab, shop);
            furnishings.name = "Interior de " + place;
            var meshes = furnishings.GetComponentsInChildren<MeshFilter>();
            RequirePart(meshes, "PavimentoR97", place);
            var volumes = Array.ConvertAll(FurnitureVolumes, part => RequirePart(meshes, part, place));

            foreach (var renderer in shop.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.transform.IsChildOf(furnishings.transform)) continue;
                string part = PartName(renderer.name);
                Vector3 position = shop.InverseTransformPoint(renderer.bounds.center);
                if (Replaced.Contains(part) || part is "BoothArt" or "BoothArtDot"
                    || part == "BoothFrame" && position.y > 1.1f
                    || part == "KitchenLine" && position.x < -3.6f)
                    renderer.gameObject.SetActive(false);
                else if (part == "Floor")
                    renderer.enabled = false;
                else if (finishes.TryGetValue(part, out var material))
                    renderer.sharedMaterial = material;
            }

            foreach (var mesh in volumes)
            {
                var bounds = mesh.sharedMesh.bounds;
                var box = mesh.gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
                mesh.GetComponent<MeshRenderer>().enabled = false;
            }
            City25RestaurantWork.PlaceCondiments(shop);
            City25RestaurantWork.PlaceServiceTable(shop);
        }

        private static MeshFilter RequirePart(MeshFilter[] meshes, string part, string place)
        {
            var matches = meshes.Where(mesh => PartName(mesh.name) == part).ToArray();
            if (matches.Length != 1 || matches[0].sharedMesh == null || matches[0].GetComponent<MeshRenderer>() == null)
                throw new InvalidOperationException($"{place}: se esperaba una malla válida para «{part}». Coincidencias: {matches.Length}.");
            return matches[0];
        }

        // Blender distingue objetos con el mismo nombre añadiendo un sufijo como .001.
        private static string PartName(string name) => name.Split('.')[0];

        private static string PathFor(string asset) => Folder + "/" + asset + ".fbx";
    }
}
