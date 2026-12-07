using System;
using System.Collections.Generic;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.AI.Street;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Alarma.City.Editor
{
    internal static class City25ServiceSites
    {
        private const float Step = .6f, Radius = .25f;
        private const int Visitors = 8, Employees = 2, ObstacleMask = ~(1 << 31);
        private static readonly Vector2Int[] Neighbours =
            { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        private sealed class Profile
        {
            public string Annex, Label;
            public bool Barter;
            public Vector3 Offset;
            public float Front, HalfWidth;
            public Vector2 Seconds;
        }

        private static readonly Dictionary<string, Profile> Profiles = new Dictionary<string, Profile>
        {
            ["estacionamiento"] = new Profile { Annex = "Atencion_Estacionamiento", Offset = new Vector3(0f, 0f, 1.2f),
                Front = 14f, HalfWidth = 13.8f, Label = "Validación de ticket", Seconds = new Vector2(34f, 58f) },
            ["taller"] = new Profile { Front = 25f, HalfWidth = 12f, Label = "Recepción de vehículo", Seconds = new Vector2(43f, 71f) },
            ["reducidor"] = new Profile { Front = 25f, HalfWidth = 12f, Label = "Tasación y canje", Seconds = new Vector2(41f, 68f), Barter = true },
        };

        public static ShopActivity[] Build(string folder, City25World.Result world, IReadOnlyDictionary<string, GameObject> prefabs,
            PedestrianActor[] civilians, CityBusinessUniforms wardrobe)
        {
            var result = new List<ShopActivity>();
            foreach (var (data, instance) in world.Places)
            {
                if (!Profiles.TryGetValue(data.place.kind, out Profile profile)) continue;
                Transform site = instance.transform;
                Transform hall = site;
                if (profile.Annex != null)
                {
                    hall = ((GameObject)PrefabUtility.InstantiatePrefab(prefabs[profile.Annex], site)).transform;
                    hall.localPosition = profile.Offset;
                }
                var door = hall.GetComponent<ShopDoor>() ?? throw new InvalidOperationException(site.name + ": falta la puerta de atención.");
                var activity = BuildActivity(folder, data.place.name, site, hall, door, profile, civilians, result.Count, data.place.kind, wardrobe);
                result.Add(activity);
            }
            Debug.Log($"Servicios de ciudad: {result.Count} locales con {Employees} empleados y {Visitors} puestos de cliente por local.");
            return result.ToArray();
        }

        private static ShopActivity BuildActivity(string folder, string id, Transform site, Transform hall, ShopDoor door,
            Profile profile, PedestrianActor[] civilians, int index, string business, CityBusinessUniforms wardrobe)
        {
            var root = new GameObject("Rutina de servicio").transform;
            root.SetParent(site, false);
            var graph = ScriptableObject.CreateInstance<TrafficGraph>();
            graph.Cells = BuildCells(site, door, profile);
            AssetDatabase.CreateAsset(graph, folder + "/Data/Traffic_Service_" + index + ".asset");
            var traffic = root.gameObject.AddComponent<CityTrafficController>();
            traffic.Configure(graph, .49f);

            var stands = new Transform[Visitors];
            var contacts = new Transform[Visitors];
            var displays = new Renderer[Visitors];
            for (int i = 0; i < Visitors; i++)
            {
                stands[i] = Snap(root, graph, $"Puesto_{i}", Part(hall, $"ServiceStand_{i:00}").position);
                contacts[i] = Part(hall, $"ServiceContact_{i:00}");
                displays[i] = Part(hall, $"ServiceDisplay_{i:00}").GetComponent<Renderer>();
                Vector3 outside = stands[i].position - contacts[i].position;
                outside.y = 0f;
                if (outside.sqrMagnitude > .001f) contacts[i].rotation = Quaternion.LookRotation(outside);
            }
            if (stands.Select(stand => stand.position).Distinct().Count() != Visitors)
                throw new InvalidOperationException(site.name + ": dos puestos de atención comparten casilla.");

            Vector3 threshold = door.Gateway.position;
            var inside = Snap(root, graph, "Paso interior", threshold - site.forward * 2f);
            var outsideDoor = Snap(root, graph, "Paso exterior", threshold + site.forward * 1.8f);
            var walk = Frontage(root, site, graph, profile.Front);
            var settings = ScriptableObject.CreateInstance<ShopTaskSettings>();
            settings.ShopId = id;
            settings.ProductName = profile.Label;
            settings.ServiceSeconds = profile.Seconds;
            settings.InitialStock = 0;
            if (profile.Barter) settings.PriceCents = 3200;
            AssetDatabase.CreateAsset(settings, folder + "/Data/Service_" + index + ".asset");

            var activity = root.gameObject.AddComponent<ShopActivity>();
            activity.ConfigureTraffic(traffic);
            var employees = new StaffWork[Employees];
            for (int i = 0; i < Employees; i++)
                employees[i] = PlaceEmployee(root, hall, civilians[City25Staff.CastIndex(civilians.Length, index, i)], i, business, wardrobe);
            activity.ConfigureService(walk, new[] { outsideDoor, inside }, new[] { outsideDoor }, stands, contacts, displays, employees, door, settings);
            if (profile.Barter) activity.ConfigureBarter(BuildBarter(root, graph, employees));
            LightHall(root, hall);
            return activity;
        }

        private static BarterExchange[] BuildBarter(Transform root, TrafficGraph graph, StaffWork[] employees)
        {
            var item = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Party/Art/Props/ShopObjects/Reloj.fbx");
            var cash = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Party/Art/Props/ShopObjects/Billete_Alarma.fbx");
            var pinch = AssetDatabase.LoadAssetAtPath<HandPose>("Assets/Party/Art/Props/ShopObjects/HandPoses/Mercado_Billetes.asset");
            if (item == null || cash == null || pinch == null) throw new InvalidOperationException("Don Trueque requiere el reloj, el billete y su pose de pinza.");
            return employees.Select((employee, i) =>
            {
                Transform clerk = employee.transform;
                Vector3 forward = clerk.forward;
                Vector3 counter = clerk.position + forward * .63f;
                var stand = Snap(root, graph, $"Cliente de canje {i + 1}", clerk.position + forward * 1.27f);
                var table = Marker(root, $"Bandeja de canje {i + 1}", counter + Vector3.up * .953f);
                table.rotation = clerk.rotation;
                Transform nearClient = Marker(table, "Contacto del cliente", table.position + forward * .125f);
                Transform nearClerk = Marker(table, "Contacto del cajero", table.position - forward * .125f);
                Transform tray = Marker(table, "Reloj en revisión", nearClerk.position + clerk.right * .27f);
                nearClient.rotation = nearClerk.rotation = tray.rotation = table.rotation;
                var pocket = Marker(clerk, "Bolsillo del cajero", clerk.position);
                var exchange = table.gameObject.AddComponent<BarterExchange>();
                exchange.Configure(stand, table, pocket, clerk.GetComponent<PedestrianReach>(), employee, item, cash,
                    nearClient, nearClerk, tray, pinch);
                return exchange;
            }).ToArray();
        }

        private static void LightHall(Transform root, Transform hall)
        {
            var fixtures = hall.GetComponentsInChildren<Transform>(true)
                .Where(part => part.name.StartsWith("CeilingLight", StringComparison.Ordinal))
                .OrderBy(part => hall.InverseTransformPoint(part.position).x).ToArray();
            foreach (var fixture in fixtures.Where((_, index) => index != fixtures.Length / 2))
            {
                var light = new GameObject("Luz de atención").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.position = fixture.position - Vector3.up * .12f;
                light.type = LightType.Point;
                light.range = 8.5f;
                light.intensity = 2.4f;
                light.color = new Color(1f, .965f, .91f);
                light.shadows = LightShadows.None;
            }
        }

        private static TrafficCell[] BuildCells(Transform site, ShopDoor door, Profile profile)
        {
            var points = new Dictionary<Vector2Int, Vector3>();
            Vector3 entry = site.InverseTransformPoint(door.Gateway.position);
            door.PreviewOpen(true);
            Physics.SyncTransforms();
            try
            {
                int width = Mathf.FloorToInt(profile.HalfWidth / Step);
                int start = Mathf.CeilToInt((entry.z - 7.3f) / Step);
                int end = Mathf.FloorToInt((profile.Front + 2f) / Step);
                for (int x = -width; x <= width; x++)
                    for (int z = start; z <= end; z++)
                    {
                        Vector3 origin = site.TransformPoint(new Vector3(x * Step, .12f, z * Step));
                        if (SidewalkClearance.TryGround(origin, out Vector3 feet) && !Physics.CheckCapsule(
                            feet + Vector3.up * Radius, feet + Vector3.up * 1.45f, Radius, ObstacleMask, QueryTriggerInteraction.Ignore))
                            points.Add(new Vector2Int(x, z), feet);
                    }
                var seed = points.Where(pair => site.InverseTransformPoint(pair.Value).z < entry.z - 1f)
                    .OrderBy(pair => (pair.Value - (door.Gateway.position - site.forward * 2f)).sqrMagnitude)
                    .Select(pair => (Vector2Int?)pair.Key).FirstOrDefault();
                if (!seed.HasValue) throw new InvalidOperationException(site.name + ": la sala no tiene suelo caminable.");
                return Connected(points, seed.Value);
            }
            finally
            {
                door.PreviewOpen(false);
                Physics.SyncTransforms();
            }
        }

        private static TrafficCell[] Connected(Dictionary<Vector2Int, Vector3> points, Vector2Int seed)
        {
            var indices = new Dictionary<Vector2Int, int> { [seed] = 0 };
            var order = new List<Vector2Int> { seed };
            var cells = new List<TrafficCell>();
            for (int i = 0; i < order.Count; i++)
            {
                Vector2Int from = order[i];
                Vector3 a = points[from];
                var links = new List<int>(4);
                foreach (Vector2Int direction in Neighbours)
                {
                    Vector2Int to = from + direction;
                    if (!points.TryGetValue(to, out Vector3 b) || Mathf.Abs(a.y - b.y) > .16f) continue;
                    Vector3 delta = b - a;
                    float height = Mathf.Max(a.y, b.y);
                    Vector3 level = new Vector3(a.x, height, a.z);
                    delta.y = 0f;
                    if (Physics.CapsuleCast(level + Vector3.up * Radius, level + Vector3.up * 1.45f, Radius,
                        delta.normalized, delta.magnitude, ObstacleMask, QueryTriggerInteraction.Ignore)) continue;
                    if (!indices.TryGetValue(to, out int next))
                    {
                        next = order.Count;
                        indices.Add(to, next);
                        order.Add(to);
                    }
                    links.Add(next);
                }
                cells.Add(new TrafficCell { Position = a, Links = links.ToArray() });
            }
            return cells.ToArray();
        }

        private static Transform[] Frontage(Transform root, Transform site, TrafficGraph graph, float depth)
        {
            var walkability = new City25Walkability();
            var candidates = graph.Cells.Select(cell => site.InverseTransformPoint(cell.Position))
                .Where(p => Mathf.Abs(p.z - depth) <= 2.6f && Mathf.Abs(p.x) < 9f)
                .Where(p => walkability.ClearApproach(site.TransformPoint(p), site.TransformPoint(p), out _))
                .GroupBy(p => Mathf.RoundToInt(p.x / 1.8f))
                .SelectMany(column => column.OrderBy(p => Mathf.Abs(p.z - depth)).Take(2));
            var walk = candidates.Select((p, i) => Marker(root, $"Acera_{i}", site.TransformPoint(p))).ToArray();
            if (walk.Length == 0) throw new InvalidOperationException(site.name + ": la puerta no conecta con el acceso al lote.");
            return walk;
        }

        private static StaffWork PlaceEmployee(Transform root, Transform hall, PedestrianActor prefab, int index,
            string business, CityBusinessUniforms wardrobe)
        {
            Transform stand = Part(hall, $"ServiceStaff_{index:00}");
            Transform look = Part(hall, $"StaffLook_{index:00}");
            var person = UnityEngine.Object.Instantiate(prefab, root);
            person.name = "Atención " + (index + 1);
            person.enabled = false;
            person.GetComponent<NavMeshAgent>().enabled = false;
            var facing = Quaternion.LookRotation(look.position - stand.position);
            person.transform.SetPositionAndRotation(stand.position, facing);
            person.GetComponent<PedestrianPresentation>().WalkOnly(0f);
            wardrobe.Dress(person.gameObject, business, "atención");
            person.ConfigureReach();
            return City25Staff.AddWork(person, root.GetComponent<ShopActivity>(), look);
        }

        private static Transform Part(Transform root, string name)
            => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == name
                || part.name.StartsWith(name + ".", StringComparison.Ordinal))
                ?? throw new InvalidOperationException($"{root.name}: falta el marcador {name}.");

        private static Transform Snap(Transform root, TrafficGraph graph, string name, Vector3 point)
        {
            int index = graph.Nearest(point, .72f);
            if (index < 0) throw new InvalidOperationException($"{root.parent.name}: {name} no conecta con la zona de paso.");
            return Marker(root, name, graph.Cells[index].Position);
        }

        private static Transform Marker(Transform root, string name, Vector3 point)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(root, false);
            marker.position = point;
            return marker;
        }
    }
}
