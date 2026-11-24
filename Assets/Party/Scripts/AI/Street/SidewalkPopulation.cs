using System;
using System.Collections.Generic;
using Alarma.AI.CityLife;
using UnityEngine;
using UnityEngine.Pool;
using Alarma.Core.Contracts;
using Alarma.Core.Events;

namespace Alarma.AI.Street
{
    // Mantiene peatones solo alrededor del jugador: aparecen en aceras cercanas y vuelven al pool al quedar lejos.
    // Los locales cercanos reciben clientes: unos caminan hacia la puerta y, al llegar el jugador, uno ya está entrando.
    // En red lo decidirá el host para todos los jugadores; por ahora es local.
    public sealed class SidewalkPopulation : MonoBehaviour
    {
        private const float ArrivalWindow = 3f, CheckSeconds = .5f;

        [SerializeField] private SidewalkGraph graph;
        [SerializeField] private MonoBehaviour signalSource; // implementa ITrafficSignals
        [SerializeField] private SidewalkWalker[] variants;
        [SerializeField] private Transform observer;
        [SerializeField, Min(0)] private int budget = 55;
        [SerializeField, Min(0)] private int shopVisitorBudget = 44;
        [SerializeField, Min(0f)] private float spawnNear = 30f, spawnFar = 120f, releaseDistance = 150f;
        [SerializeField] private SidewalkVisit[] visits = Array.Empty<SidewalkVisit>();
        [SerializeField] private PedestrianSettings shopSettings;
        [SerializeField] private AlertChannel shopAlerts;
        [Header("Clientes de los locales")]
        [SerializeField, Min(1), Tooltip("Tope de clientes por local; cada local lo baja según sus cajas (SidewalkVisit.HasRoom).")] private int customersPerShop = 11;
        [SerializeField, Min(0f)] private float shopFocusRadius = 130f;
        [SerializeField, Min(10f)] private float customerSpawnRadius = 50f;
        [Tooltip("Un salto mayor entre dos cuadros se trata como viaje con el mapa.")]
        [SerializeField, Min(10f)] private float travelJump = 40f;

        private readonly List<SidewalkWalker> active = new List<SidewalkWalker>();
        private readonly List<int> candidates = new List<int>();
        private readonly List<(SidewalkWalker Walker, float Distance)> visitCandidates = new List<(SidewalkWalker, float)>();
        private readonly List<(SidewalkVisit Visit, float Distance)> nearbyShops = new List<(SidewalkVisit, float)>();
        private readonly HashSet<SidewalkVisit> populatedShops = new HashSet<SidewalkVisit>();
        private ObjectPool<SidewalkWalker> pool;
        private ITrafficSignals signals;
        private System.Random random;
        private SidewalkVisitPlanner planner;
        private float nextCheck, arrivalUntil;
        private bool filled, tracking;
        private Vector3 lastObserver;
        private int serial;

        public int ActiveCount => active.Count;
        private int TotalBudget => budget + shopVisitorBudget;

        public void Configure(SidewalkGraph network, MonoBehaviour lights, SidewalkWalker[] people, Transform focus)
        {
            graph = network; signalSource = lights; variants = people; observer = focus;
        }

        public void ConfigureVisits(SidewalkVisit[] destinations, PedestrianSettings settings, AlertChannel alerts = null)
        {
            visits = destinations;
            shopSettings = settings;
            shopAlerts = alerts;
        }

        private void Awake()
        {
            signals = signalSource as ITrafficSignals;
            random = new System.Random(25);
            planner = new SidewalkVisitPlanner(customersPerShop);
            pool = new ObjectPool<SidewalkWalker>(Create, w => w.gameObject.SetActive(true), Release, w => Destroy(w.gameObject),
                false, TotalBudget, Mathf.Max(1, TotalBudget * 2));
        }

        private void OnEnable()
        {
            if (shopAlerts != null) shopAlerts.Raised += OnShopAlert;
        }

        private void OnShopAlert(AlertStatus alert)
        {
            foreach (var visit in visits)
            {
                if (visit?.Shop == null || visit.Shop.transform.parent?.gameObject != alert.Place) continue;
                visit.SetAlarm(alert.Level >= AlertLevel.Alarm);
                break;
            }
        }

        private SidewalkWalker Create() => Instantiate(variants[random.Next(variants.Length)], transform);
        private static void Release(SidewalkWalker walker) { walker.End(); walker.gameObject.SetActive(false); }

        private void Update()
        {
            if (observer == null) return;
            Vector3 p = observer.position;
            // Al empezar o tras un viaje con el mapa, la zona de llegada se puebla en el acto.
            if (!tracking || (p - lastObserver).sqrMagnitude > travelJump * travelJump) Arrive();
            lastObserver = p;
            tracking = true;
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckSeconds;
            ReleaseDistant(p);
            SendCustomers(p, Time.time < arrivalUntil);
            SpawnWalkers(p);
            filled = true;
        }

        private void Arrive()
        {
            filled = false;
            arrivalUntil = Time.time + ArrivalWindow;
            nextCheck = 0f;
        }

        private void ReleaseDistant(Vector3 p)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var walker = active[i];
                float distance = (walker.transform.position - p).sqrMagnitude;
                if (!walker.gameObject.activeSelf || distance > releaseDistance * releaseDistance
                    || walker.NeedsReplacement && distance > 38f * 38f && OutsideView(walker.transform.position))
                {
                    pool.Release(walker);
                    active.RemoveAt(i);
                }
            }
        }

        private void SpawnWalkers(Vector3 p)
        {
            int onStreet = 0;
            foreach (var walker in active)
                if (!walker.IsInsideVisit) onStreet++;
            int slots = Mathf.Min(budget - onStreet, TotalBudget - active.Count);
            if (slots <= 0) return;
            // Al llegar la zona ya está poblada; después aparecen pocos por vez y fuera de la vista inmediata.
            float near = filled ? spawnNear : 6f;
            graph.NodesNear(p, spawnFar, candidates);
            int attempts = filled ? 4 : budget * 3;
            for (int i = 0; i < attempts && slots > 0 && candidates.Count > 0; i++)
            {
                int node = candidates[random.Next(candidates.Count)];
                if (!graph.CanSpawn(node)) continue;
                Vector3 spawn = graph.Position(node);
                if ((spawn - p).sqrMagnitude < near * near || !CanPlace(spawn, 2.8f)) continue;
                if (Launch(node, null, VisitStart.Sidewalk)) slots--;
            }
        }

        private void SendCustomers(Vector3 p, bool arriving)
        {
            if (shopSettings == null) return;
            float limit = shopFocusRadius * shopFocusRadius;
            nearbyShops.Clear();
            foreach (var visit in visits)
            {
                if (visit == null) continue;
                float distance = (visit.Approach - p).sqrMagnitude;
                if (distance > releaseDistance * releaseDistance) populatedShops.Remove(visit);
                if (distance <= limit && visit.Open) nearbyShops.Add((visit, distance));
            }
            nearbyShops.Sort((a, b) =>
            {
                int demand = a.Visit.CompareDemand(b.Visit);
                return demand != 0 ? demand : a.Distance.CompareTo(b.Distance);
            });
            foreach (var (visit, _) in nearbyShops)
            {
                WarmShop(visit, arriving);
                if (!visit.CanDispatch(planner.Capacity)) continue;
                if (arriving && visit.HasRoom(planner.Capacity) && visit.Customers == visit.InsideCount && SpawnAtDoor(visit, p)) continue;
                if (!RecruitWalker(visit)) SpawnTowards(visit, p, arriving);
            }
        }

        private void WarmShop(SidewalkVisit visit, bool arriving)
        {
            if (populatedShops.Contains(visit)) return;
            int capacity = planner.Capacity;
            int target = visit.Shop.IsService ? visit.DesiredInside(capacity) : Mathf.Min(visit.Shop.StationCount,
                Mathf.Min(visit.DesiredInside(capacity), visit.Limit(capacity) - (arriving ? 2 : 1)));
            if (target <= 0) return;

            // Solo al poblar una zona. Después entran por su puerta y reponen las visitas que salen.
            // Rellena de a uno para que los locales grandes no consuman todos los huecos al llegar a un barrio.
            if (visit.InsideCount < target && visit.HasRoom(capacity) && active.Count < TotalBudget)
                Launch(visit.Node, visit, VisitStart.Inside, arriving ? null : CanSeedUnseen);
            if (visit.InsideCount >= target) populatedShops.Add(visit);
        }

        private bool CanSeedUnseen(Vector3 position)
            => (position - lastObserver).sqrMagnitude >= 16f * 16f && OutsideView(position);

        private bool VisitorSlot(Vector3 observerPosition)
            => active.Count < TotalBudget || MakeRoom(observerPosition);

        private bool RecruitWalker(SidewalkVisit visit)
        {
            float radius = customerSpawnRadius * customerSpawnRadius;
            Vector3 entranceNode = graph.Position(visit.Node);
            visitCandidates.Clear();
            foreach (var walker in active)
            {
                if (!walker.TryGetVisitOrigin(out int node) || (walker.transform.position - entranceNode).sqrMagnitude > radius) continue;
                Vector3 origin = graph.Position(node);
                float distance = (origin - entranceNode).magnitude + (walker.transform.position - origin).magnitude;
                visitCandidates.Add((walker, distance));
            }
            visitCandidates.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            foreach (var candidate in visitCandidates)
                if (candidate.Walker.TryScheduleVisit(visit)) return true;
            return false;
        }

        // Cliente que empieza frente a la entrada y ya entra: solo al llegar, cuando la cámara acaba de cambiar.
        private bool SpawnAtDoor(SidewalkVisit visit, Vector3 observerPosition)
        {
            Vector3 spawn = visit.Approach;
            return CanPlace(spawn, 1.2f) && VisitorSlot(observerPosition)
                && Launch(visit.Node, visit, VisitStart.Door);
        }

        // Cliente que aparece en la misma acera, a unos metros, y camina hasta el local.
        private void SpawnTowards(SidewalkVisit visit, Vector3 p, bool arriving)
        {
            Vector3 door = graph.Position(visit.Node);
            planner.IncomingNodes(graph, visit, candidates);
            if (visit.QueuesAtEntrance)
                candidates.Sort((a, b) => (graph.Position(a) - door).sqrMagnitude.CompareTo((graph.Position(b) - door).sqrMagnitude));
            foreach (int node in candidates)
            {
                Vector3 spawn = graph.Position(node);
                float fromDoor = (spawn - door).sqrMagnitude;
                if (fromDoor < 6f * 6f || fromDoor > customerSpawnRadius * customerSpawnRadius) continue;
                // En plena partida aparece fuera de cámara; al llegar basta con no aparecer encima del jugador.
                float distance = (spawn - p).sqrMagnitude;
                if (distance > releaseDistance * releaseDistance) continue;
                if (arriving ? distance < 6f * 6f : distance < 8f * 8f || !OutsideView(spawn)) continue;
                if (CanPlace(spawn, 2f) && VisitorSlot(p) && Launch(node, visit, VisitStart.Sidewalk)) return;
            }
        }

        // Libera un paseante sin visita, fuera de cámara y lejos, para dar su lugar a un cliente.
        private bool MakeRoom(Vector3 p)
        {
            int chosen = -1;
            float farthest = spawnNear * spawnNear;
            for (int i = 0; i < active.Count; i++)
            {
                var walker = active[i];
                float distance = (walker.transform.position - p).sqrMagnitude;
                if (walker.Visiting || distance <= farthest || !OutsideView(walker.transform.position)) continue;
                chosen = i;
                farthest = distance;
            }
            if (chosen < 0) return false;
            pool.Release(active[chosen]);
            active.RemoveAt(chosen);
            return true;
        }

        private bool Launch(int node, SidewalkVisit visit, VisitStart start, Func<Vector3, bool> canSeedInside = null)
        {
            var walker = pool.Get();
            if (!walker.Begin(graph, signals, node, random.Next(), planner, visits, shopSettings, ++serial, visit, start, canSeedInside))
            {
                pool.Release(walker);
                return false;
            }
            active.Add(walker);
            return true;
        }

        private bool CanPlace(Vector3 spawn, float spacing)
            => !Crowded(spawn, spacing) && SidewalkClearance.TryGround(spawn, out _) && SidewalkClearance.IsFree(spawn, null, .04f);

        private bool Crowded(Vector3 spawn, float spacing)
        {
            foreach (var walker in active)
                if ((walker.transform.position - spawn).sqrMagnitude < spacing * spacing) return true;
            return false;
        }

        private static bool OutsideView(Vector3 position)
        {
            var camera = Camera.main;
            if (camera == null) return false;
            Vector3 viewport = camera.WorldToViewportPoint(position + Vector3.up * .85f);
            return viewport.z < 0f || viewport.x < -.12f || viewport.x > 1.12f || viewport.y < -.12f || viewport.y > 1.12f;
        }

        private void OnDisable()
        {
            if (shopAlerts != null) shopAlerts.Raised -= OnShopAlert;
            if (pool == null) return;
            foreach (var walker in active)
                if (walker != null) pool.Release(walker);
            active.Clear();
            populatedShops.Clear();
            foreach (var visit in visits) visit?.SetAlarm(false);
            filled = tracking = false;
        }
    }
}
