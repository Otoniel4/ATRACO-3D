using System;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.CityLife.Editor;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class City25RetailStock
    {
        internal const string PlanPath = City25Paths.Details + "/retail_stock.json";
        internal const string PalettePath = City25Paths.Details + "/retail_stock_materials.json";

        [Serializable] private sealed class Manifest { public Plan[] shops; }
        [Serializable] internal sealed class Plan { public string kind, model; public Slot[] stations; }
        [Serializable] internal sealed class Slot { public int index; public Vector3 position; public string options; public bool protectedPickup; }

        internal static Plan[] Load() => City25Paths.Read<Manifest>(PlanPath).shops;
        internal static string ModelPath(Plan plan) => City25Paths.Details + "/" + plan.model + ".fbx";

        internal static void Install(Transform shop, Plan plan)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(plan))
                ?? throw new InvalidOperationException("Falta el surtido de " + plan.kind);
            bool freshDepartments = plan.stations.Any(slot => slot.protectedPickup);
            foreach (var renderer in shop.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool replaced = plan.kind != "joyeria" && renderer.name.StartsWith("Prop_RetailShelf", StringComparison.Ordinal)
                    || freshDepartments && (plan.kind is "minimarket" or "supermercado")
                        && BlenderAssetNames.Matches(renderer.name, "Prop_Refrigerator")
                    || plan.kind == "supermercado" && (renderer.name.StartsWith("Detail_Stock", StringComparison.Ordinal)
                        || freshDepartments && OldFreshFixture(renderer.name))
                    || plan.kind == "joyeria" && renderer.name.StartsWith("Detail_Jewelry", StringComparison.Ordinal);
                if (replaced) renderer.gameObject.SetActive(false);
            }
            var stock = (GameObject)PrefabUtility.InstantiatePrefab(model, shop);
            foreach (var mesh in stock.GetComponentsInChildren<MeshFilter>())
            {
                bool proxy = mesh.name.StartsWith("Collision_Stock", StringComparison.Ordinal);
                if (proxy || mesh.name.StartsWith("Structure_Stock", StringComparison.Ordinal))
                    mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
                if (mesh.TryGetComponent<MeshRenderer>(out var display))
                {
                    if (proxy) display.enabled = false;
                    else if (mesh.name.StartsWith("Detail_", StringComparison.Ordinal))
                        display.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            Physics.SyncTransforms();
        }

        private static bool OldFreshFixture(string name) => BlenderAssetNames.Matches(name, "BreadShelf") || BlenderAssetNames.Matches(name, "Bread")
            || BlenderAssetNames.Matches(name, "DeliItem");

        internal static void PositionGroundSlots(Plan plan, Vector3[] positions)
        {
            foreach (var slot in plan.stations)
            {
                if (slot.index < 0 || slot.index >= positions.Length)
                    throw new InvalidOperationException($"{plan.kind}: la recogida {slot.index} no coincide con el plano del local.");
                positions[slot.index] = slot.position;
            }
        }

        internal static void ConfigureSlots(Plan plan, ShopActivity shop, int upperCount)
        {
            var options = new string[shop.StationCount];
            var protectedPickups = new bool[shop.StationCount];
            foreach (var slot in plan.stations)
            {
                options[slot.index] = slot.options;
                protectedPickups[slot.index] = slot.protectedPickup;
                if (!slot.protectedPickup) continue;
                var anchor = shop.ProductPoint(slot.index);
                Vector3 outward = Vector3.ProjectOnPlane(shop.BrowsePoint(slot.index).position - anchor.position, Vector3.up);
                Transform storefront = shop.transform.parent;
                Vector3 local = storefront.InverseTransformDirection(outward);
                // La rejilla puede desplazar al cliente a un lado, pero el producto queda alineado con la repisa.
                local = Mathf.Abs(local.x) > Mathf.Abs(local.z) ? Vector3.right * Mathf.Sign(local.x) : Vector3.forward * Mathf.Sign(local.z);
                anchor.rotation = Quaternion.LookRotation(storefront.TransformDirection(local), Vector3.up);
            }
            var catalog = shop.Tasks.Products;
            var freshIds = plan.stations.Where(slot => slot.protectedPickup).SelectMany(slot => slot.options.Split('|')).ToHashSet();
            var upstairs = catalog.Where(p => plan.kind == "joyeria" ? p.Business == "joyeria" : p.Business == "mercaderia" && !freshIds.Contains(p.Id))
                .OrderBy(p => p.Id, StringComparer.Ordinal).ToArray();
            for (int i = 0; i < upperCount; i++)
                options[options.Length - upperCount + i] = upstairs[i % upstairs.Length].Id + "|" + upstairs[(i + 3) % upstairs.Length].Id;
            foreach (string id in options.Where(s => !string.IsNullOrEmpty(s)).SelectMany(s => s.Split('|')))
                if (!catalog.Any(p => p.Id == id && p.Model != null))
                    throw new InvalidOperationException($"{shop.Tasks.ShopId}: el surtido requiere el producto {id}.");
            shop.ConfigureStationProducts(options);
            shop.ConfigureProtectedPickups(protectedPickups);
        }
    }
}
