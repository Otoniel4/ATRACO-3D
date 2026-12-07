using System.Collections.Generic;
using System.Linq;
using Alarma.AI.CityLife;
using Alarma.Traffic;
using UnityEditor;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal static class City25VehicleBays
    {
        private const int Obstacles = ~(1 << 31);
        private static readonly Vector3 CarSpace = new Vector3(VehicleServiceBay.MaxHalfWidth, .63f, VehicleServiceBay.MaxHalfLength);

        public static VehicleServiceBay[] Build(City25World.Result world, RoadNetwork network,
            PedestrianActor[] civilians, CityBusinessUniforms wardrobe)
        {
            var bays = new List<VehicleServiceBay>();
            var hose = AssetDatabase.LoadAssetAtPath<Material>(City25Paths.Kit + "/Materials/Alarma_District_Black.mat");
            var fuelStations = new City25FuelStation(wardrobe);
            Physics.SyncTransforms();
            foreach (var (data, place) in world.Places)
            {
                if (!Kind(data.place.kind, out VehicleServiceKind service)) continue;
                if (service == VehicleServiceKind.Fuel)
                {
                    BuildFuelBays(place.transform, network, hose, fuelStations, civilians, bays);
                    continue;
                }
                var bay = Find(place.transform, network, service, hose, out _);
                if (bay != null)
                {
                    if (service == VehicleServiceKind.Workshop)
                        PlaceMechanic(bay, place.transform, civilians[bays.Count % civilians.Length], wardrobe);
                    bays.Add(bay);
                    Physics.SyncTransforms();
                }
                else Debug.LogWarning($"Sin entrada vehicular libre en {place.name}. Continúa su atención peatonal.", place);
            }
            Debug.Log($"Servicios vehiculares preparados: {bays.Count}.");
            return bays.ToArray();
        }

        private static void BuildFuelBays(Transform site, RoadNetwork network, Material hose, City25FuelStation station,
            PedestrianActor[] civilians, List<VehicleServiceBay> bays)
        {
            var first = Find(site, network, VehicleServiceKind.Fuel, hose, out int[] firstQueue);
            if (first == null) throw new System.InvalidOperationException($"{site.name}: no hay un acceso vehicular libre al surtidor.");
            var second = Find(site, network, VehicleServiceKind.Fuel, hose, out int[] secondQueue, first, firstQueue);
            if (second != null)
            {
                firstQueue = StopsClearOf(firstQueue, first.Arrival, second.Arrival, second.Departure);
                Vector3 firstPost = FindClearFuelPost(site, first, second);
                Vector3 secondPost = FindClearFuelPost(site, second, first);
                first.SetFuelWorkerPoint(firstPost);
                second.SetFuelWorkerPoint(secondPost);
            }
            Configure(first, firstQueue, 1);
            if (second != null) Configure(second, secondQueue, 2);
            else Debug.LogWarning($"{site.name}: el segundo surtidor necesita una ruta que deje libre la fila y la salida del primero.", site);

            void Configure(VehicleServiceBay bay, int[] queue, int number)
            {
                bay.name = $"Surtidor {number}";
                bay.ConfigureFuel(station.Build(site, bay, civilians[bays.Count % civilians.Length]), queue);
                bays.Add(bay);
                Debug.Log($"{site.name} | {bay.name}: encargado y {queue.Length} plazas de espera.");
            }
            Physics.SyncTransforms();
        }

        private static bool Kind(string kind, out VehicleServiceKind service)
        {
            service = kind == "gasolinera" ? VehicleServiceKind.Fuel
                : kind == "estacionamiento" ? VehicleServiceKind.Parking : VehicleServiceKind.Workshop;
            return kind == "gasolinera" || kind == "estacionamiento" || kind == "taller";
        }

        private static VehicleServiceBay Find(Transform site, RoadNetwork network, VehicleServiceKind kind, Material hose,
            out int[] waiting, VehicleServiceBay other = null, int[] otherQueue = null)
        {
            waiting = System.Array.Empty<int>();
            bool fuel = kind == VehicleServiceKind.Fuel;
            float roadDepth = kind == VehicleServiceKind.Workshop ? 32f : 21f;
            float firstDepth = kind == VehicleServiceKind.Workshop ? 22.2f
                : kind == VehicleServiceKind.Parking ? 11.7f : 6.65f;
            Vector3 center = site.TransformPoint(new Vector3(0f, 0f, roadDepth));
            var roads = new List<(float Distance, int Id)>();
            for (int id = 0; id < network.LinkCount; id++)
            {
                int end = network.PointCount(id) - 1;
                if (end < 4) continue;
                Vector3 road = network.Point(id, end) - network.Point(id, 0);
                if (Vector3.Dot(road.normalized, site.right) < .86f) continue;
                float min = float.PositiveInfinity;
                for (int p = 1; p < end; p++)
                    min = Mathf.Min(min, (network.Point(id, p) - center).sqrMagnitude);
                if (min < (fuel ? 196f : 81f)) roads.Add((min, id));
            }

            float[] offsets = fuel ? new[] { -2.6f, 5.4f, -5.4f, 2.6f, -3.2f, 3.2f, -6.0f, 6.0f }
                : new[] { 0f, -2f, 2f, -4f, 4f };
            foreach (int minimumQueue in !fuel ? new[] { 0 } : other == null ? new[] { 2, 1, 0 } : new[] { 2, 1 })
            foreach (var road in roads.OrderBy(x => x.Distance).Take(4))
                foreach (float x in offsets)
                    for (int depth = 0; depth < (fuel ? 6 : 4); depth++)
                    {
                        float z = firstDepth + depth * .55f;
                        Vector3 parking = site.TransformPoint(new Vector3(x, .02f, z));
                        if (other != null && Mathf.Sign(x) == Mathf.Sign(site.InverseTransformPoint(other.FuelSocket).x)) continue;
                        if (!BodyClear(parking, site.right)) continue;
                        float pump = x >= 0f ? 4f : -4f;
                        float pumpSide = x >= pump ? 1f : -1f;
                        Vector3 work = site.TransformPoint(fuel
                            ? new Vector3(pump + pumpSide * .89f, .04f, 5.44f)
                            : new Vector3(x, .04f, z - 3.35f));
                        Vector3 onFoot = parking - site.forward * 1.55f - site.right * .4f;
                        if (!fuel && !FootClear(onFoot, work)) continue;
                        Vector3 socket = site.TransformPoint(new Vector3(pump + pumpSide * .53f, 1.18f, 5.11f));
                        Vector3 guide = site.TransformPoint(new Vector3(pump + pumpSide * .90f, .35f, 5.44f));
                        if (fuel && !FuelFootClear(site, parking, work, guide)) continue;
                        if (!Routes(site, network, road.Id, parking, fuel, minimumQueue,
                            out int entry, out int exit, out Vector3[] arrive, out Vector3[] leave, out waiting, other, otherQueue)) continue;
                        var root = new GameObject("Plaza de servicio");
                        root.transform.SetParent(site, false);
                        root.transform.position = parking;
                        var bay = root.AddComponent<VehicleServiceBay>();
                        bay.Configure(kind, road.Id, entry, exit, arrive, leave, work, socket, guide, hose);
                        return bay;
                    }
            return null;
        }

        private static int[] QueueStops(Transform site, Vector3[] arrival, Vector3[] departure)
        {
            const float spacing = VehicleServiceBay.MaxHalfLength * 2f + .65f;
            float roadEdge = site.InverseTransformPoint(arrival[0]).z - 6.7f;
            var stops = new List<int>(3);
            Vector3 previous = arrival[arrival.Length - 1];
            for (int i = arrival.Length - 2; i > 0 && stops.Count < 3; i--)
            {
                Vector3 stop = arrival[i];
                Vector3 local = site.InverseTransformPoint(stop);
                Vector3 heading = site.InverseTransformDirection((arrival[i + 1] - arrival[i - 1]).normalized);
                float width = Mathf.Abs(heading.x) * CarSpace.z + Mathf.Abs(heading.z) * CarSpace.x;
                if (local.z > roadEdge || Mathf.Abs(local.x) + width > 17f || Vector3.Distance(previous, stop) < spacing
                    || departure.Any(point => Vector3.Distance(point, stop) < 4.9f)) continue;
                stops.Add(i);
                previous = stop;
            }
            return stops.ToArray();
        }

        private static bool FuelFootClear(Transform site, Vector3 parking, Vector3 work, Vector3 guide)
        {
            guide.y = work.y;
            Vector3 stand = parking - site.right * (CarSpace.z * .68f) - site.forward * (CarSpace.x + .48f);
            return FootClear(work, stand) || FootClear(work, guide) && FootClear(guide, stand);
        }

        private static Vector3 FindClearFuelPost(Transform site, VehicleServiceBay bay, VehicleServiceBay other)
        {
            Vector3 post = bay.ServicePoint;
            Vector3 outward = site.right * Mathf.Sign(Vector3.Dot(post - bay.FuelSocket, site.right));
            const float radius = .23f;
            for (int offset = 0; offset <= 6; offset++)
            {
                Vector3 shift = offset == 0 ? Vector3.zero : outward * .10f - site.forward * (offset * .18f);
                Vector3 candidate = post + shift;
                if (!ClearsFuelPost(bay.Arrival, candidate) || !ClearsFuelPost(bay.Departure, candidate)
                    || !ClearsFuelPost(other.Arrival, candidate) || !ClearsFuelPost(other.Departure, candidate)) continue;
                if (Physics.CheckCapsule(candidate + Vector3.up * radius, candidate + Vector3.up * (1.7f - radius), radius,
                    Obstacles, QueryTriggerInteraction.Ignore)) continue;
                if (FuelFootClear(site, bay.transform.position, candidate, bay.FuelHoseGuide)) return candidate;
            }
            throw new System.InvalidOperationException($"{site.name}: no hay un puesto para el encargado fuera del giro de los autos.");
        }

        private static bool ClearsFuelPost(Vector3[] route, Vector3 post)
        {
            // Cápsula de 23 cm, tolerancia al llegar a pie de 8 cm y 5 cm de separación.
            const float clearance = .36f;
            Quaternion from = Facing(route[1] - route[0]);
            for (int i = 0; i < route.Length - 1; i++)
            {
                Vector3 step = route[i + 1] - route[i];
                Quaternion to = Facing(route[Mathf.Min(i + 2, route.Length - 1)] - route[i]);
                Quaternion inverse = Quaternion.Inverse(Quaternion.Slerp(from, to, .5f));
                Vector3 swept = VehicleServiceSweep.HalfExtents(CarSpace, Vector3.zero, from, to);
                Vector3 localStep = inverse * step * .5f;
                Vector3 delta = inverse * (post - route[i] - step * .5f);
                float dx = Mathf.Max(0f, Mathf.Abs(delta.x) - swept.x - Mathf.Abs(localStep.x));
                float dz = Mathf.Max(0f, Mathf.Abs(delta.z) - swept.z - Mathf.Abs(localStep.z));
                if (dx * dx + dz * dz < clearance * clearance) return false;
                from = to;
            }
            return true;
        }

        private static void PlaceMechanic(VehicleServiceBay bay, Transform site, PedestrianActor civilian, CityBusinessUniforms wardrobe)
        {
            Vector3 feet = bay.transform.position + site.right * 1.6f - site.forward * 1.9f;
            if (!Physics.Raycast(feet + Vector3.up, Vector3.down, out var ground, 1.5f, ~(1 << 28),
                QueryTriggerInteraction.Ignore)) return;
            feet.y = ground.point.y + .035f;
            if (Physics.CheckCapsule(feet + Vector3.up * .26f, feet + Vector3.up * 1.46f, .24f,
                Obstacles, QueryTriggerInteraction.Ignore)) return;
            var mechanic = UnityEngine.Object.Instantiate(civilian, bay.transform);
            mechanic.name = "Mecánico de recepción";
            mechanic.enabled = false;
            mechanic.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            mechanic.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(site.forward));
            mechanic.GetComponent<PedestrianPresentation>().WalkOnly(0f);
            wardrobe.Dress(mechanic.gameObject, "taller", "mecánico");
            bay.ConfigureTechnician(mechanic.GetComponentInChildren<Animator>());
        }

        private static bool Routes(Transform site, RoadNetwork roads, int link, Vector3 bay, bool fuel, int minimumQueue,
            out int entry, out int exit, out Vector3[] arrive, out Vector3[] leave, out int[] waiting,
            VehicleServiceBay other = null, int[] otherQueue = null)
        {
            entry = exit = -1;
            arrive = leave = null;
            waiting = System.Array.Empty<int>();
            int last = roads.PointCount(link) - 1;
            float center = site.InverseTransformPoint(bay).x;
            float outer = fuel ? 32f : 26f, inner = fuel ? 10f : 13f;
            int[] entrances = Enumerable.Range(1, last - 1).Where(i => InRange(site, roads.Point(link, i), center - outer, center - inner))
                .OrderBy(i => Mathf.Abs(site.InverseTransformPoint(roads.Point(link, i)).x - center + 19f)).ToArray();
            int[] exits = Enumerable.Range(1, last - 1).Where(i => InRange(site, roads.Point(link, i), center + inner, center + outer))
                .OrderBy(i => Mathf.Abs(site.InverseTransformPoint(roads.Point(link, i)).x - center - 19f)).ToArray();
            foreach (bool tight in fuel ? new[] { true, false } : new[] { false })
            foreach (int start in entrances)
            {
                Vector3 a = roads.Point(link, start);
                Vector3 tangent = (roads.Point(link, start + 1) - a).normalized;
                var arrival = Curve(a, tangent, bay, site.right, tight);
                if (!Clear(arrival) || other != null && !ClearsStop(arrival, other.Arrival, other.Arrival.Length - 1)) continue;
                foreach (int end in exits)
                {
                    Vector3 b = roads.Point(link, end);
                    Vector3 ahead = (roads.Point(link, end + 1) - b).normalized;
                    var departure = Curve(bay, site.right, b, ahead, tight);
                    if (!Clear(departure) || other != null && !ClearsStop(departure, other.Arrival, other.Arrival.Length - 1)) continue;
                    var queue = fuel ? QueueStops(site, arrival, departure) : System.Array.Empty<int>();
                    int pairedSpaces = 0;
                    if (other != null)
                    {
                        if (!ClearsStop(other.Arrival, arrival, arrival.Length - 1)
                            || !ClearsStop(other.Departure, arrival, arrival.Length - 1)) continue;
                        queue = StopsClearOf(queue, arrival, other.Arrival, other.Departure);
                        pairedSpaces = StopsClearOf(otherQueue, other.Arrival, arrival, departure).Length;
                    }
                    if (queue.Length + pairedSpaces < minimumQueue) continue;
                    entry = start;
                    exit = end;
                    arrive = arrival;
                    leave = departure;
                    waiting = queue;
                    return true;
                }
            }
            return false;
        }

        private static int[] StopsClearOf(int[] queue, Vector3[] stoppedRoute, Vector3[] arrival, Vector3[] departure)
            => queue.Where(stop => ClearsStop(arrival, stoppedRoute, stop) && ClearsStop(departure, stoppedRoute, stop)).ToArray();

        private static bool ClearsStop(Vector3[] route, Vector3[] stoppedRoute, int stop)
        {
            Vector3 center = stoppedRoute[stop];
            Vector3 stoppedForward = Facing(stoppedRoute[stop] - stoppedRoute[stop - 1]) * Vector3.forward;
            for (int i = 0; i < route.Length; i++)
            {
                Vector3 delta = route[i] - center;
                delta.y = 0f;
                if (delta.sqrMagnitude > 32f) continue;
                Vector3 movingForward = Facing(route[Mathf.Min(i + 1, route.Length - 1)] - route[Mathf.Max(i - 1, 0)]) * Vector3.forward;
                if (Overlaps(delta, stoppedForward, movingForward)) return false;
            }
            return true;
        }

        private static bool Overlaps(Vector3 delta, Vector3 first, Vector3 second)
        {
            Vector3 firstRight = Vector3.Cross(Vector3.up, first), secondRight = Vector3.Cross(Vector3.up, second);
            bool Separated(Vector3 axis) => Mathf.Abs(Vector3.Dot(delta, axis)) > .18f
                + CarSpace.z * (Mathf.Abs(Vector3.Dot(first, axis)) + Mathf.Abs(Vector3.Dot(second, axis)))
                + CarSpace.x * (Mathf.Abs(Vector3.Dot(firstRight, axis)) + Mathf.Abs(Vector3.Dot(secondRight, axis)));
            return !Separated(first) && !Separated(firstRight) && !Separated(second) && !Separated(secondRight);
        }

        private static bool InRange(Transform site, Vector3 point, float min, float max)
        {
            float x = site.InverseTransformPoint(point).x;
            return x >= min && x <= max;
        }

        private static Vector3[] Curve(Vector3 start, Vector3 from, Vector3 end, Vector3 to, bool fuel)
        {
            float reach = Vector3.Distance(start, end);
            Vector3 a = start + from * (reach * (fuel ? .20f : .39f));
            Vector3 b = end - to * (reach * (fuel ? .30f : .39f));
            var points = new Vector3[49];
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (float)(points.Length - 1), u = 1f - t;
                points[i] = u * u * u * start + 3f * u * u * t * a + 3f * u * t * t * b + t * t * t * end;
            }
            return points;
        }

        private static bool Clear(Vector3[] points)
        {
            Quaternion facing = Facing(points[1] - points[0]);
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector3 step = points[i + 1] - points[i];
                Quaternion next = Facing(points[Mathf.Min(i + 2, points.Length - 1)] - points[i]);
                Quaternion middle = Quaternion.Slerp(facing, next, .5f);
                Vector3 swept = VehicleServiceSweep.HalfExtents(CarSpace, Vector3.zero, facing, next);
                Vector3 from = points[i] + Vector3.up * .88f;
                if (Physics.CheckBox(from, swept, middle, Obstacles, QueryTriggerInteraction.Ignore)
                    || Physics.CheckBox(from + step, swept, middle, Obstacles, QueryTriggerInteraction.Ignore)
                    || Physics.BoxCast(from, swept, step.normalized, middle, step.magnitude, Obstacles, QueryTriggerInteraction.Ignore)) return false;
                facing = next;
            }
            return true;
        }

        private static bool BodyClear(Vector3 position, Vector3 direction)
            => !Physics.CheckBox(position + Vector3.up * .88f, CarSpace, Facing(direction),
                Obstacles, QueryTriggerInteraction.Ignore);

        private static Quaternion Facing(Vector3 direction)
            => Quaternion.LookRotation(new Vector3(direction.x, 0f, direction.z));

        private static bool FootClear(Vector3 from, Vector3 to)
        {
            Vector3 step = to - from;
            return !Physics.CapsuleCast(from + Vector3.up * .27f, from + Vector3.up * 1.47f, .21f, step.normalized,
                step.magnitude, Obstacles, QueryTriggerInteraction.Ignore);
        }
    }
}
