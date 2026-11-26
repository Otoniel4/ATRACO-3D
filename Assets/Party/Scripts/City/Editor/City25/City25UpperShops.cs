using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Alarma.AI.CityLife;

namespace Alarma.City.Editor
{
    // Instala las plantas de Blender y enlaza sus recorridos con el grafo de compra existente.
    internal static class City25UpperShops
    {
        internal const string PlanPath = City25Paths.Details + "/upper_shops.json";
        internal const string PalettePath = City25Paths.Details + "/upper_shop_materials.json";
        private const int World = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31));

        [Serializable] internal sealed class Catalog { public LevelPlan[] shops; }
        [Serializable] internal sealed class LevelPlan
        {
            public string kind;
            public int floors;
            public Footprint footprint;
            public Cell[] cells;
            public int[] entrances;
            public Display[] stations;
            public View[] cameras;
            public Vector3[] lamps;
            public View[] guards;
            public Checkout[] checkouts = Array.Empty<Checkout>();
            public Vector3[] work = Array.Empty<Vector3>();
        }

        [Serializable] internal sealed class Footprint
        {
            public float x0, z0, x1, z1;
            public float[] Bounds => new[] { x0, z0, x1, z1 };
            public bool Contains(Vector3 point)
                => point.x >= x0 && point.x <= x1 && point.z >= z0 && point.z <= z1;
        }

        [Serializable] internal sealed class Display { public Vector3 stand, item; }
        [Serializable] internal sealed class View { public Vector3 position, look; }
        [Serializable] internal sealed class Checkout { public Vector3 surface; public Vector3[] queue; }
        // JsonUtility distingue mayúsculas. Estos campos coinciden con las claves que exporta Blender.
        [Serializable] internal sealed class Cell { public Vector3 position; public int[] links; }

        internal static string ModelPath(string kind) => City25Paths.Details + "/Ampliacion_" + kind + ".fbx";
        internal static LevelPlan[] Load()
        {
            var plans = City25Paths.Read<Catalog>(PlanPath).shops;
            foreach (var plan in plans) ValidateNavigation(plan);
            return plans;
        }

        private static void ValidateNavigation(LevelPlan plan)
        {
            if (plan.cells == null || plan.cells.Length == 0 ||
                plan.cells.Any(cell => cell?.links == null || cell.links.Length == 0 ||
                    cell.links.Any(index => index < 0 || index >= plan.cells.Length)))
                throw new InvalidOperationException($"{plan.kind}: el plano de plantas altas contiene celdas o enlaces inválidos.");

            if (plan.entrances == null || plan.entrances.Length == 0 ||
                plan.entrances.Any(index => index < 0 || index >= plan.cells.Length))
                throw new InvalidOperationException($"{plan.kind}: el plano de plantas altas no enlaza con planta baja.");

            var positions = new HashSet<Vector3>(plan.cells.Select(cell => cell.position));
            if (plan.stations == null || plan.stations.Length == 0 ||
                plan.stations.Any(station => station == null || station.stand.y <= .1f || !positions.Contains(station.stand)))
                throw new InvalidOperationException($"{plan.kind}: hay un destino de galería sin celda en su planta.");
            if (plan.checkouts.Any(lane => lane?.queue is not { Length: > 0 } || lane.queue.Any(p => !positions.Contains(p))))
                throw new InvalidOperationException($"{plan.kind}: una ventanilla de planta alta quedó fuera de su recorrido.");
        }

        internal static void Install(Transform shop, LevelPlan plan)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(plan.kind))
                ?? throw new InvalidOperationException($"Falta la ampliación de {plan.kind}.");
            foreach (var part in shop.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = part.name.Split('.')[0];
                Vector3 position = shop.InverseTransformPoint(part.bounds.center);
                bool overStair = plan.footprint.Contains(position) &&
                    (name.StartsWith("CeilingLight", StringComparison.Ordinal) || name.StartsWith("Aisle", StringComparison.Ordinal));
                bool oldRoof = name == "Roof" || name == "Ceiling" || name == "Parapet";
                bool oldVault = (plan.kind == "banco" && (name == "Prop_VaultDoor" || name == "VaultText"))
                    || ((plan.kind == "banco" || plan.kind == "joyeria") && name == "Prop_Safe");
                bool oldBankSign = plan.kind == "banco" && position.z > 10.7f && (name == "SignBoard" || name == "SignText");
                if (oldRoof || overStair || oldVault || oldBankSign) part.gameObject.SetActive(false);
            }

            var addition = (GameObject)PrefabUtility.InstantiatePrefab(model);
            addition.transform.SetParent(shop, false);
            foreach (var mesh in addition.GetComponentsInChildren<MeshFilter>())
            {
                if (mesh.name.StartsWith("Detail_", StringComparison.Ordinal)) continue;
                mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
                if (mesh.name.StartsWith("Collision_", StringComparison.Ordinal))
                    mesh.GetComponent<Renderer>().enabled = false;
            }
            foreach (Vector3 point in plan.lamps)
            {
                var light = new GameObject("Luz de planta alta").AddComponent<Light>();
                light.transform.SetParent(addition.transform, false);
                light.transform.position = shop.TransformPoint(point);
                light.type = LightType.Point;
                light.color = new Color(1f, .94f, .83f);
                light.shadows = LightShadows.None;
                light.range = 6f;
                light.intensity = 1.2f;
            }
            Physics.SyncTransforms();
        }

        internal static void Connect(Transform shop, TrafficGraph graph, LevelPlan plan)
        {
            int offset = graph.Count;
            var upper = plan.cells.Select(cell => new TrafficCell
            {
                Position = shop.TransformPoint(cell.position),
                Links = cell.links.Select(link => link + offset).ToArray()
            }).ToArray();
            graph.Cells = graph.Cells.Concat(upper).ToArray();
            foreach (int entrance in plan.entrances)
            {
                var cell = upper[entrance];
                int[] neighbours = Enumerable.Range(0, offset)
                    .Where(i => Mathf.Abs(graph.Cells[i].Position.y - cell.Position.y) < .15f)
                    .Where(i => (graph.Cells[i].Position - cell.Position).sqrMagnitude <= .90f * .90f)
                    .Where(i => Clear(cell.Position, graph.Cells[i].Position))
                    .OrderBy(i => (graph.Cells[i].Position - cell.Position).sqrMagnitude)
                    .Take(3).ToArray();
                if (neighbours.Length == 0)
                    throw new InvalidOperationException($"{shop.name}: la entrada de la escalera no tiene paso desde planta baja.");
                cell.Links = cell.Links.Concat(neighbours).ToArray();
                foreach (int i in neighbours)
                    graph.Cells[i].Links = graph.Cells[i].Links.Append(offset + entrance).ToArray();
            }
            CheckStairs(upper, offset, shop);
        }

        private static void CheckStairs(TrafficCell[] cells, int offset, Transform shop)
        {
            for (int a = 0; a < cells.Length; a++)
                foreach (int id in cells[a].Links)
                {
                    int b = id - offset;
                    if (b <= a || Mathf.Abs(cells[a].Position.y - cells[b].Position.y) < .06f) continue;
                    if (!Clear(cells[a].Position, cells[b].Position) || !Clear(cells[b].Position, cells[a].Position))
                        throw new InvalidOperationException($"{shop.name}: hay un obstáculo en la escalera entre {cells[a].Position} y {cells[b].Position}.");
                }
        }

        private static bool Clear(Vector3 from, Vector3 to)
        {
            const float radius = .23f;
            Vector3 delta = to - from;
            Vector3 lower = Vector3.up * .50f, upper = Vector3.up * 1.45f;
            return !Physics.CheckCapsule(to + lower, to + upper, radius, World, QueryTriggerInteraction.Ignore)
                && !Physics.CapsuleCast(from + lower, from + upper, radius, delta.normalized, delta.magnitude, World, QueryTriggerInteraction.Ignore);
        }
    }
}
