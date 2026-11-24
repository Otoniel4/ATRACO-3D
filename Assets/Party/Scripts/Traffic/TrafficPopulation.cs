using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using Alarma.Core.Contracts;

namespace Alarma.Traffic
{
    // Autos solo alrededor del jugador: aparecen en carriles cercanos sin pisar a otro auto y vuelven al pool al quedar lejos.
    // En red lo decidirá el host para todos los jugadores; por ahora es local.
    public sealed class TrafficPopulation : MonoBehaviour
    {
        private const int Vehicles = 1 << 28, Pedestrians = (1 << 29) | (1 << 30);
        private const int NearbyTarget = 14, NearbyHeadroom = 10;
        private const float NearbyRadius = 150f;

        [SerializeField] private RoadNetwork network;
        [SerializeField] private MonoBehaviour signalSource; // implementa ITrafficSignals
        [SerializeField] private TrafficCar[] variants;
        [SerializeField] private VehicleServiceBay[] serviceBays = Array.Empty<VehicleServiceBay>();
        [SerializeField] private Transform observer;
        [SerializeField, Min(0)] private int budget = 42;
        [SerializeField, Min(0f)] private float spawnNear = 45f, spawnFar = 230f, releaseDistance = 280f;

        private readonly List<TrafficCar> active = new List<TrafficCar>();
        private readonly List<int> candidates = new List<int>();
        private readonly List<int> nearbyCandidates = new List<int>();
        private ObjectPool<TrafficCar> pool;
        private ObjectPool<TrafficCar> servicePool;
        private readonly HashSet<TrafficCar> serviceCars = new HashSet<TrafficCar>();
        private ITrafficSignals signals;
        private System.Random random;
        private float nextCheck, nextService;
        private int serviceCursor;
        private const int ServiceCapacity = 9;
        private bool filled;

        public int ActiveCount => active.Count;
        public bool CanSendCarsTo(VehicleServiceBay bay) => network != null && variants != null
            && bay != null && Array.IndexOf(serviceBays, bay) >= 0
            && Array.Exists(variants, car => car != null && car.CanVisitService)
            && (bay.Kind != VehicleServiceKind.Fuel || Array.TrueForAll(variants,
                car => car == null || !car.CanVisitService || car.CanVisitFuelStation));

        public void Configure(RoadNetwork roads, MonoBehaviour lights, TrafficCar[] cars, Transform focus, VehicleServiceBay[] bays = null)
        {
            network = roads; signalSource = lights; variants = cars; observer = focus;
            serviceBays = bays ?? Array.Empty<VehicleServiceBay>();
        }

        private void Awake()
        {
            signals = signalSource as ITrafficSignals;
#if UNITY_EDITOR
            if (network != null && observer != null) network.Review = new TrafficReview(network, observer);
#endif
            random = new System.Random(52);
            pool = new ObjectPool<TrafficCar>(() => Instantiate(variants[random.Next(variants.Length)], transform),
                c => c.gameObject.SetActive(true), c => c.gameObject.SetActive(false), c => Destroy(c.gameObject), false, budget, budget * 2);
            var serviceVariants = Array.FindAll(variants, car => car.CanVisitService);
            if (serviceVariants.Length != 0)
                servicePool = new ObjectPool<TrafficCar>(() => Instantiate(serviceVariants[random.Next(serviceVariants.Length)], transform),
                    c => c.gameObject.SetActive(true), c => c.gameObject.SetActive(false), c => Destroy(c.gameObject), false, ServiceCapacity, ServiceCapacity * 2);
        }

        private void Update()
        {
            if (observer == null || Time.time < nextCheck) return;
            nextCheck = Time.time + .5f;
            Vector3 p = observer.position;
            for (int i = active.Count - 1; i >= 0; i--)
                if ((active[i].transform.position - p).sqrMagnitude > releaseDistance * releaseDistance)
                {
                    var car = active[i];
                    (serviceCars.Remove(car) ? servicePool : pool).Release(car);
                    active.RemoveAt(i);
                }
#if UNITY_EDITOR
            network.Review?.CheckContacts(active);
#endif
            if (budget == 0) return;
            SendToService(p);
            int nearby = 0;
            foreach (var car in active)
                if ((car.transform.position - p).sqrMagnitude < NearbyRadius * NearbyRadius) nearby++;
            if (active.Count >= Capacity(nearby)) return;
            float near = filled ? spawnNear : 30f;
            candidates.Clear();
            nearbyCandidates.Clear();
            for (int l = 0; l < network.LinkCount; l++)
            {
                if (network.PointCount(l) < 3) continue;
                float d = (network.Point(l, network.PointCount(l) / 2) - p).sqrMagnitude;
                if (d <= near * near || d >= spawnFar * spawnFar) continue;
                if (d < NearbyRadius * NearbyRadius) nearbyCandidates.Add(l);
                else candidates.Add(l);
            }
            int attempts = filled ? 8 : budget * 3;
            for (int i = 0; i < attempts && active.Count < Capacity(nearby); i++)
            {
                bool local = nearbyCandidates.Count > 0 && (nearby < NearbyTarget || candidates.Count == 0);
                var choices = local ? nearbyCandidates : candidates;
                if (choices.Count == 0) break;
                int pick = random.Next(choices.Count);
                int link = choices[pick];
                choices[pick] = choices[choices.Count - 1];
                choices.RemoveAt(choices.Count - 1);
                int point = network.PointCount(link) / 2;
                if (!SpawnClear(link, point, 9f)) continue;
                var car = pool.Get();
                car.Begin(network, signals, link, point, random.Next());
                active.Add(car);
                if (local) nearby++;
                Physics.SyncTransforms(); // el siguiente intento ya ve este auto
            }
            filled = true;
        }

        private int Capacity(int nearby) => budget + (nearby < NearbyTarget ? NearbyHeadroom : 0);

        private void SendToService(Vector3 observerPoint)
        {
            if (servicePool == null || Time.time < nextService) return;
            int assigned = 0;
            foreach (var activeCar in active)
                if (activeCar.HasServiceDestination && ++assigned >= ServiceCapacity) return;
            for (int offset = 0; offset < serviceBays.Length; offset++)
            {
                int index = (serviceCursor + offset) % serviceBays.Length;
                var bay = serviceBays[index];
                if (bay == null || !bay.Available || (bay.transform.position - observerPoint).sqrMagnitude > 165f * 165f) continue;
                foreach (var existing in active)
                    if (existing.TryAssignService(bay))
                    {
                        NextService(index);
                        return;
                    }
                if (active.Count >= budget + NearbyHeadroom + ServiceCapacity) continue;
                for (int start = Mathf.Max(0, bay.Entry - 8); start < bay.Entry; start++)
                {
                    Vector3 spawn = network.Point(bay.Link, start);
                    if ((spawn - observerPoint).sqrMagnitude < 17f * 17f || !SpawnClear(bay.Link, start, 7f)) continue;
                    var car = servicePool.Get();
                    car.Begin(network, signals, bay.Link, start, random.Next(), bay);
                    serviceCars.Add(car);
                    active.Add(car);
                    NextService(index);
                    Physics.SyncTransforms();
                    return;
                }
            }
        }

        private void NextService(int index)
        {
            serviceCursor = (index + 1) % serviceBays.Length;
            nextService = Time.time + 1f;
        }

        private bool SpawnClear(int link, int point, float spacing)
        {
            Vector3 center = network.Point(link, point);
            Vector3 forward = network.Point(link, point + 1) - center;
            Quaternion facing = Quaternion.LookRotation(forward);
            if (Physics.CheckBox(center + Vector3.up * .85f, new Vector3(1.18f, .8f, spacing * .65f),
                facing, Vehicles, QueryTriggerInteraction.Ignore)) return false;
            return !Physics.CheckBox(center + Vector3.up * .85f,
                new Vector3(1.2f, .8f, 2.6f), facing, Pedestrians, QueryTriggerInteraction.Ignore);
        }

        private void OnDisable()
        {
            if (pool == null) return;
            foreach (var car in active) (serviceCars.Contains(car) ? servicePool : pool).Release(car);
            active.Clear();
            serviceCars.Clear();
            filled = false;
        }
    }
}
