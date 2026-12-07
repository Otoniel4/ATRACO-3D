using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using Alarma.Core.Contracts;
using Alarma.Traffic;

namespace Alarma.Police
{
    public sealed class PolicePatrolTransport : MonoBehaviour
    {
        private const int Solid = ~(1 << 31), Ground = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31));
        private static readonly float[] DoorOffsets = { 0f, -.42f, .42f };
        [SerializeField] private RoadNetwork roads;
        [SerializeField] private MonoBehaviour signalSource;
        [SerializeField] private TrafficCar prefab;
        [SerializeField] private TrafficCar[] variants;
        [SerializeField] private Transform observer;
        [SerializeField] private Vector3 station;
        private readonly Dictionary<int, ObjectPool<TrafficCar>> pools = new Dictionary<int, ObjectPool<TrafficCar>>();
        private readonly List<Trip> trips = new List<Trip>();

        private sealed class Trip
        {
            public TrafficCar Car;
            public PolicePatrolCrew Crew;
            public int Appearance;
            public float EstimateAt, RetryAt, DoorsAt, LeaveAt;
            public bool Departed;
        }

        public int EstimatedSeconds
        {
            get
            {
                float estimate = float.PositiveInfinity;
                foreach (var trip in trips)
                    if (trip.LeaveAt == 0f) estimate = Mathf.Min(estimate, trip.EstimateAt);
                return float.IsPositiveInfinity(estimate) ? 0 : Mathf.Max(0, Mathf.CeilToInt(estimate - Time.time));
            }
        }

        public void Configure(RoadNetwork network, MonoBehaviour signals, TrafficCar[] patrols, Transform player, Vector3 origin)
        {
            roads = network; signalSource = signals; variants = patrols; observer = player; station = origin;
        }

        public bool TryDispatch(Vector3 target, int appearance)
        {
            int slot = variants != null && variants.Length > 0 ? appearance % variants.Length : 0;
            var patrol = variants != null && variants.Length > 0 ? variants[slot] : prefab;
            if (trips.Count >= 6 || roads == null || patrol == null) return false;
            Physics.SyncTransforms();
            var route = PoliceRoadRoute.Find(roads, station, target, CanSpawn);
            if (route == null) return false;
            if (!pools.TryGetValue(slot, out var pool))
            {
                pool = new ObjectPool<TrafficCar>(() => Instantiate(patrol, transform),
                    member => member.gameObject.SetActive(true), member => member.gameObject.SetActive(false),
                    member => Destroy(member.gameObject), defaultCapacity: 1, maxSize: 4);
                pools.Add(slot, pool);
            }
            var car = pool.Get();
            var crew = car.GetComponent<PolicePatrolCrew>();
            car.BeginPatrol(roads, signalSource as ITrafficSignals, route.Links, route.Start, route.Stop, 117);
            crew.SetDispatch();
            trips.Add(new Trip { Car = car, Crew = crew, Appearance = slot, EstimateAt = Time.time + route.Seconds });
            Debug.Log($"[Patrulla] Sale de Comisaría Centro. {route.Links.Length} tramos, destino cerca de {target}.", car);
            return true;
        }

        private static bool CanSpawn(Vector3 point, Quaternion rotation) => !Physics.CheckBox(point + Vector3.up * .82f,
            new Vector3(1.15f, .58f, 3.4f), rotation, Solid, QueryTriggerInteraction.Ignore);

        public bool TryUnload(out Vector3 exit, out int appearance)
        {
            exit = Vector3.zero;
            appearance = 0;
            foreach (var trip in trips)
            {
                if (trip.LeaveAt > 0f || !trip.Car.PatrolArrived || Time.time < trip.RetryAt) continue;
                trip.RetryAt = Time.time + .20f;
                if (!FindExit(trip, out exit)) continue;
                if (trip.DoorsAt == 0f)
                {
                    trip.Crew.OpenDoors();
                    trip.DoorsAt = Time.time + .4f;
                    Debug.Log("[Patrulla] Vehículo detenido. Abriendo puerta del acompañante.", trip.Car);
                    continue;
                }
                if (Time.time < trip.DoorsAt) continue;
                trip.Crew.CrewOutside();
                appearance = trip.Appearance;
                trip.LeaveAt = Time.time + 2.4f;
                Debug.Log("[Patrulla] Bajó un agente. El conductor queda al volante.", trip.Car);
                return true;
            }
            return false;
        }

        private static bool FindExit(Trip trip, out Vector3 exit)
        {
            exit = Vector3.zero;
            Vector3 marker = trip.Crew.Exit.position;
            Vector3 side = trip.Car.transform.right * Mathf.Sign(Vector3.Dot(marker - trip.Car.transform.position, trip.Car.transform.right));
            foreach (float offset in DoorOffsets)
            {
                for (int attempt = 0; attempt < 7; attempt++)
                {
                    Vector3 sample = marker + trip.Car.transform.forward * offset + side * (.20f + attempt * .22f);
                    if (!Physics.Raycast(sample + Vector3.up * 1.1f, Vector3.down, out var ground, 2.1f, Ground, QueryTriggerInteraction.Ignore)
                        || ground.normal.y < .75f || Mathf.Abs(ground.point.y - trip.Car.transform.position.y) > .34f) continue;
                    Vector3 point = ground.point + Vector3.up * .02f;
                    if (Physics.CheckCapsule(point + Vector3.up * .29f, point + Vector3.up * 1.53f, .245f,
                        Solid, QueryTriggerInteraction.Ignore)) continue;
                    exit = point;
                    return true;
                }
            }
            return false;
        }

        private void Update()
        {
            for (int i = trips.Count - 1; i >= 0; i--)
            {
                var trip = trips[i];
                if (trip.LeaveAt == 0f || Time.time < trip.LeaveAt) continue;
                if (!trip.Departed)
                {
                    trip.Car.ResumeAfterPatrol();
                    trip.Crew.EndLights();
                    trip.Departed = true;
                }
                if (observer != null && (observer.position - trip.Car.transform.position).sqrMagnitude < 160f * 160f) continue;
                pools[trip.Appearance].Release(trip.Car);
                trips.RemoveAt(i);
            }
        }
    }
}
