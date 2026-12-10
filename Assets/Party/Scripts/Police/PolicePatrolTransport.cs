using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using Alarma.Core.Contracts;
using Alarma.Core.Sets;
using Alarma.Core.Sensing;
using Alarma.Traffic;
using Alarma.Vehicles;

namespace Alarma.Police
{
    // Las patrullas de la ciudad:
    // - De ronda: CityPatrols autos con dos agentes circulan con el tráfico entre 50 y 140 m del jugador (luces apagadas). Con
    //   búsqueda activa se marcan en el radar y, si una ve al sospechoso, prende la sirena, va hacia él y avisa (Spotted).
    // - En servicio: la central pide agentes (TryDispatch) y va primero la patrulla de ronda más cercana, sin saltar de
    //   lugar; si no hay, sale una nueva a PatrolStartDistance. Con sirena cruzan en rojo si el cruce está libre y, si en
    //   el camino ven al sospechoso, frenan ahí. Si se traban (un auto o una persona delante que no se mueve) se
    //   detienen y los agentes siguen a pie. Al detenerse abren las puertas y bajan sus agentes uno por uno (TryUnload);
    //   el auto queda estacionado con las luces hasta que la central termina el servicio (Recall) y se va.
    public sealed class PolicePatrolTransport : MonoBehaviour
    {
        private const int Solid = ~(1 << 31), Ground = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31));
        private const int Sight = ~((1 << 28) | (1 << 29) | (1 << 30) | (1 << 31));
        private const float DoorsSeconds = .5f, NextSeatSeconds = .45f, SpotDistance = 40f, LeaveDelay = 1.5f;
        private const float StuckSeconds = 10f, StuckNearSeconds = 3f, NearMeters = 45f, StuckMeters = 1f, ReportSeconds = 5f;
        private const float RoundNear = 50f, RoundFar = 140f, RoundRelease = 220f, CruiserReach = 180f, ParkNear = 35f;
        // Cono del parabrisas, radio en que una de ronda se marca en el radar y cada cuánto se corrige el destino.
        private const float SpotAngle = 140f, SpotClose = 14f, RadarNear = 110f, RetargetSeconds = 2f, RetargetMeters = 25f, LeadSeconds = 4f;
        private const int MaxTrips = 6, VehicleMask = 1 << 28;
        private readonly Collider[] nearCars = new Collider[8];
        private static readonly float[] DoorOffsets = { 0f, -.42f, .42f };
        [SerializeField] private RoadNetwork roads;
        [SerializeField] private MonoBehaviour signalSource;
        [SerializeField] private TrafficCar prefab;
        [SerializeField] private TrafficCar[] variants;
        [SerializeField] private Transform observer;
        [SerializeField] private RadarContactSet radar;
        [SerializeField, Min(0)] private int cityPatrols = 4;
        [SerializeField, Min(0f)] private float exitSeconds = 2.2f;
        private readonly Dictionary<int, ObjectPool<TrafficCar>> pools = new Dictionary<int, ObjectPool<TrafficCar>>();
        private readonly List<Trip> trips = new List<Trip>();
        private readonly List<(TrafficCar car, int slot)> cruisers = new List<(TrafficCar, int)>();
        private readonly List<int> lanes = new List<int>();
        private readonly System.Random random = new System.Random(117);
        private bool pursuit;
        private int tripLimit = MaxTrips, stars;
        private float nextRound, nextRetarget, nextHunt;
        private const float HuntSeconds = 3f; // cada cuánto una de ronda cercana sale a buscar al último lugar conocido
        private Vector3 lastKnown;
        private bool known;

        private sealed class Trip
        {
            public TrafficCar Car;
            public PolicePatrolCrew Crew;
            public int Slot, Appearance, Seats, Unloaded;
            public bool Dispatched; // la pidió la central (cuenta para los agentes que espera)
            public float EstimateAt, NextAt, LeaveAt, MovedAt, ReportAt;
            public Vector3 LastPlace, Target;
            public bool DoorsOpen, Departed;
            public PatrolRam Ram;
        }

        // Una patrulla de ronda vio al sospechoso: dónde.
        public event Action<Vector3> Spotted;

        // Segundos hasta que llegue la primera patrulla en camino (0 si no hay ninguna).
        public int EstimatedSeconds
        {
            get
            {
                float estimate = float.PositiveInfinity;
                foreach (var trip in trips)
                    if (!trip.Car.PatrolArrived && trip.LeaveAt == 0f) estimate = Mathf.Min(estimate, trip.EstimateAt);
                return float.IsPositiveInfinity(estimate) ? 0 : Mathf.Max(1, Mathf.CeilToInt(estimate - Time.time));
            }
        }

        public void Configure(RoadNetwork network, MonoBehaviour signals, TrafficCar[] patrols, Transform player, int patrolsOnRound, float secondsToExit)
        {
            roads = network; signalSource = signals; variants = patrols; observer = player; cityPatrols = patrolsOnRound; exitSeconds = secondsToExit;
        }

        // Dónde marcar las patrullas en servicio (minimapa y mapa).
        public void UseRadar(RadarContactSet contacts) => radar = contacts;

        // Hay búsqueda activa: las de ronda se marcan en el radar y reaccionan al verlo; las en camino frenan si lo ven.
        // «cars»: cuántas patrullas pueden estar en servicio a la vez según las estrellas (las de ronda que lo ven
        // también cuentan): con 1 o 2 estrellas son pocas y se puede pasar desapercibido.
        // «level»: estrellas. Con 3 o más embisten al auto del sospechoso y le cortan el paso; con 4 o más, más fuerte y
        // desde más lejos. Con 1 o 2 solo lo siguen y bajan a buscarlo.
        public void Pursue(bool active, int cars = MaxTrips, int level = 1, int officersOnMap = int.MaxValue)
        {
            pursuit = active;
            stars = active ? level : 0;
            tripLimit = Mathf.Clamp(cars, 1, MaxTrips);
            onMapLimit = officersOnMap;
            if (!active) { known = false; foreach (var trip in trips) trip.Ram?.End(); }
            MarkCruisers();
        }

        // Lo vieron ahí (la central): las patrullas en camino corrigen su destino hacia ese punto.
        public void Retarget(Vector3 at) { lastKnown = at; known = true; }

        // Tope de patrullas en servicio a la vez, contando las de ronda que salen tras él: con 1 estrella 2, y una más por
        // estrella (hasta MaxTrips). Cuentan solo las que todavía traen agentes: una que ya los bajó queda estacionada
        // (sus agentes se cuentan como agentes) y no impide que venga otra si a esos los mataron.
        // Ya hay tantas patrullas en servicio como permite el nivel: la central espera en vez de mandar agentes a pie.
        public bool Full => InService >= Mathf.Min(tripLimit, PatrolCap);

        private int PatrolCap => Mathf.Clamp(stars <= 2 ? 2 : stars + 1, 1, MaxTrips);

        // Agentes a pie que ya están en servicio (los cuenta la central).
        public void CountOnFoot(Func<int> officersOnFoot) => onFoot = officersOnFoot;
        private Func<int> onFoot;
        private int onMapLimit = int.MaxValue;

        // Cabe una patrulla más (dos agentes) sin pasar el tope de policías del nivel: los de a pie más los que vienen.
        private bool Room
        {
            get
            {
                int present = onFoot != null ? onFoot() : 0;
                foreach (var trip in trips) if (Bringing(trip)) present += trip.Seats - trip.Unloaded;
                return present + PolicePatrolCrew.Seats <= onMapLimit;
            }
        }

        private int InService
        {
            get
            {
                int count = 0;
                foreach (var trip in trips) if (Bringing(trip)) count++;
                return count;
            }
        }

        private static bool Bringing(Trip trip) => !trip.Departed && trip.LeaveAt == 0f && trip.Unloaded < trip.Seats;

        // Con cualquier estrella, si maneja cerca, lo embisten para detenerlo; con más estrellas, desde más lejos.
        private float RamReach => stars >= 4 ? 60f : stars >= 3 ? 40f : 30f;

        // Si el sospechoso maneja, apuntan adonde va a estar en unos segundos: le cortan el paso.
        private Vector3 Intercept(Vector3 at)
        {
            var body = SuspectCar();
            if (body == null) return at;
            Vector3 velocity = body.linearVelocity;
            velocity.y = 0f;
            return velocity.sqrMagnitude > 16f ? body.position + velocity * LeadSeconds : at;
        }

        // En el radar: las que vienen por él (viajes, se marcan al salir) y, de las de ronda, solo las que lo están viendo;
        // con 3 estrellas o más también las cercanas (toda la ciudad lo busca). Con pocas estrellas, pocas marcas.
        private void MarkCruisers()
        {
            if (radar == null) return;
            foreach (var (car, _) in cruisers)
            {
                if (trips.Exists(t => t.Car == car)) continue;
                bool near = observer != null && (car.transform.position - observer.position).sqrMagnitude < RadarNear * RadarNear;
                bool sees = car.TryGetComponent(out PolicePatrolCrew crew) && crew.SeesTarget;
                if (pursuit && (sees || (near && stars >= 3))) radar.Add(car.transform, RadarContactKind.Patrol);
                else radar.Remove(car.transform);
            }
        }

        // Cada RetargetSeconds: las que van en camino y no embisten van al último lugar conocido (o le cortan el paso).
        private void RetargetTrips()
        {
            if (!pursuit || !known || Time.time < nextRetarget) return;
            nextRetarget = Time.time + RetargetSeconds;
            Vector3 goal = Intercept(observer != null && SuspectCar() != null ? observer.position : lastKnown);
            foreach (var trip in trips)
            {
                if (trip.LeaveAt > 0f || trip.Car.PatrolArrived || (trip.Ram != null && trip.Ram.Active)) continue;
                if ((trip.Target - goal).sqrMagnitude < RetargetMeters * RetargetMeters) continue;
                int link = trip.Car.Lane(out int point);
                if (link < 0 || point >= roads.PointCount(link) - 1) continue;
                var route = PoliceRoadRoute.FromLane(roads, link, point, goal);
                if (route == null || !trip.Car.Divert(route.Links, route.Stop)) continue;
                trip.Target = goal;
                trip.EstimateAt = Time.time + route.Seconds / 1.3f;
                Debug.Log("[Patrulla] Lo vieron en otro lugar: cambia de rumbo.", trip.Car);
            }
        }

        // Manda una patrulla hacia el lugar: la de ronda más cercana o, si no hay, una nueva desde «from».
        // «seats»: cuántos agentes lleva de verdad (una de ronda siempre lleva dos).
        public bool TryDispatch(Vector3 target, Vector3 from, int appearance, int crew, out int seats)
        {
            seats = 0;
            if (Full || roads == null) return false;
            target = Intercept(target);
            if (TryDivertCruiser(target, true, out var diverted)) { seats = diverted.Seats; return true; }
            int slot = variants != null && variants.Length > 0 ? appearance % variants.Length : 0;
            if (variants == null || variants.Length == 0 && prefab == null) return false;
            Physics.SyncTransforms();
            var route = PoliceRoadRoute.Find(roads, from, target, CanSpawn);
            if (route == null) return false;
            var car = Pool(slot).Get();
            car.BeginPatrol(roads, signalSource as ITrafficSignals, route.Links, route.Start, route.Stop, 117);
            var trip = StartTrip(car, slot, appearance, Mathf.Clamp(crew, 1, PolicePatrolCrew.Seats), true, target, route.Seconds / 1.3f);
            trip.Crew.SetDispatch(trip.Seats);
            seats = trip.Seats;
            Debug.Log($"[Patrulla] Sale una nueva a {Vector3.Distance(from, target):0} m del lugar con {trip.Seats} agentes. {route.Links.Length} tramos, llega en {route.Seconds / 1.3f:0} s.", car);
            return true;
        }

        // La patrulla de ronda más cercana al lugar que pueda ir sin saltar (no está girando y hay ruta desde su carril).
        private bool TryDivertCruiser(Vector3 target, bool dispatched, out Trip trip)
        {
            trip = null;
            int best = -1;
            PoliceRoadRoute bestRoute = null;
            float bestDistance = CruiserReach * CruiserReach;
            for (int i = 0; i < cruisers.Count; i++)
            {
                var car = cruisers[i].car;
                float distance = (car.transform.position - target).sqrMagnitude;
                if (distance >= bestDistance) continue;
                int link = car.Lane(out int point);
                if (link < 0 || point >= roads.PointCount(link) - 1) continue;
                var route = PoliceRoadRoute.FromLane(roads, link, point, target);
                if (route == null) continue;
                best = i; bestRoute = route; bestDistance = distance;
            }
            if (best < 0) return false;
            var (chosen, slot) = cruisers[best];
            if (!chosen.Divert(bestRoute.Links, bestRoute.Stop)) return false;
            cruisers.RemoveAt(best);
            trip = StartTrip(chosen, slot, slot, PolicePatrolCrew.Seats, dispatched, target, bestRoute.Seconds / 1.3f);
            trip.Crew.Alarm();
            Debug.Log($"[Patrulla] Va la de ronda que estaba a {Mathf.Sqrt(bestDistance):0} m. Llega en {bestRoute.Seconds / 1.3f:0} s.", chosen);
            return true;
        }

        private Trip StartTrip(TrafficCar car, int slot, int appearance, int seats, bool dispatched, Vector3 target, float seconds)
        {
            var trip = new Trip
            {
                Car = car, Crew = car.GetComponent<PolicePatrolCrew>(), Ram = car.GetComponent<PatrolRam>(), Slot = slot, Appearance = appearance, Seats = seats,
                Dispatched = dispatched, EstimateAt = Time.time + seconds, LastPlace = car.transform.position, Target = target,
                MovedAt = Time.time, ReportAt = Time.time,
            };
            trips.Add(trip);
            if (radar != null) radar.Add(car.transform, RadarContactKind.Patrol);
            return trip;
        }

        private ObjectPool<TrafficCar> Pool(int slot)
        {
            if (pools.TryGetValue(slot, out var pool)) return pool;
            var model = variants != null && variants.Length > 0 ? variants[slot] : prefab;
            pool = new ObjectPool<TrafficCar>(() => Instantiate(model, transform),
                member => member.gameObject.SetActive(true), member => member.gameObject.SetActive(false),
                member => Destroy(member.gameObject), defaultCapacity: 2, maxSize: 8);
            pools.Add(slot, pool);
            return pool;
        }

        private static bool CanSpawn(Vector3 point, Quaternion rotation) => !Physics.CheckBox(point + Vector3.up * .82f,
            new Vector3(1.15f, .58f, 3.4f), rotation, Solid, QueryTriggerInteraction.Ignore);

        // Baja un agente de una patrulla detenida: dónde está sentado, dónde queda parado afuera, su uniforme y si lo
        // había pedido la central.
        public bool TryUnload(out Pose seat, out Vector3 exit, out int appearance, out bool dispatched)
        {
            seat = default;
            exit = Vector3.zero;
            appearance = 0;
            dispatched = false;
            foreach (var trip in trips)
            {
                if (trip.LeaveAt > 0f || !trip.Car.PatrolArrived || trip.Unloaded >= trip.Seats || Time.time < trip.NextAt) continue;
                if (!trip.DoorsOpen)
                {
                    trip.Crew.OpenDoors();
                    trip.DoorsOpen = true;
                    trip.NextAt = Time.time + DoorsSeconds;
                    Debug.Log("[Patrulla] Detenida: abre las puertas.", trip.Car);
                    continue;
                }
                int index = trip.Unloaded;
                if (!FindExit(trip, index, out exit))
                {
                    // Sin lugar junto a esa puerta (otro auto, una pared): baja por la otra.
                    if (!(trip.Seats == PolicePatrolCrew.Seats && FindExit(trip, 1 - index, out exit)))
                    {
                        trip.NextAt = Time.time + .5f;
                        Debug.Log("[Patrulla] Sin lugar para bajar junto a las puertas.", trip.Car);
                        continue;
                    }
                }
                Vector3 seated = trip.Crew.SeatPoint(index);
                seated.y = trip.Car.transform.position.y;
                seat = new Pose(seated, trip.Car.transform.rotation);
                trip.Crew.Leave(index, exitSeconds); // la puerta se cierra cuando ya salió
                // El conductor lleva el uniforme siguiente al del acompañante (City25Traffic).
                appearance = index == 0 ? trip.Appearance + 1 : trip.Appearance;
                dispatched = trip.Dispatched;
                trip.Unloaded++;
                trip.NextAt = Time.time + NextSeatSeconds;
                Debug.Log($"[Patrulla] Baja el {(index == 0 ? "conductor" : "acompañante")}.", trip.Car);
                return true;
            }
            return false;
        }

        // Fin del servicio: las patrullas estacionadas se van un momento después (sube el conductor).
        public void Recall()
        {
            foreach (var trip in trips)
            {
                trip.Ram?.End();
                if (trip.Ram != null && trip.Ram.Finished) { trip.Ram.Acknowledge(); trip.Car.Halt(); }
                if (trip.LeaveAt == 0f) trip.LeaveAt = Time.time + LeaveDelay;
            }
        }

        private static bool FindExit(Trip trip, int index, out Vector3 exit)
        {
            exit = Vector3.zero;
            Vector3 marker = trip.Crew.Exit(index).position;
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
            UpdateRound();
            RetargetTrips();
            for (int i = trips.Count - 1; i >= 0; i--)
            {
                var trip = trips[i];
                if (trip.LeaveAt == 0f)
                {
                    if (!trip.Car.PatrolArrived) Travel(trip);
                    continue;
                }
                if (Time.time < trip.LeaveAt) continue;
                if (!trip.Departed)
                {
                    trip.Crew.Board();
                    trip.Crew.EndLights();
                    trip.Car.ResumeAfterPatrol();
                    trip.Departed = true;
                    if (radar != null) radar.Remove(trip.Car.transform); // terminó el servicio
                }
                if (observer != null && (observer.position - trip.Car.transform.position).sqrMagnitude < 160f * 160f) continue;
                pools[trip.Slot].Release(trip.Car);
                trips.RemoveAt(i);
            }
        }

        // Patrullas de ronda: se van las que quedaron lejos, aparecen otras fuera de la vista y, con búsqueda activa, la
        // que ve al sospechoso sale tras él siempre (no cuenta para el cupo de la central: nadie pasa de largo ante un
        // buscado). Además, cada HuntSeconds, las de ronda cercanas salen a buscarlo al último lugar conocido: una por
        // estrella, para que con estrellas haya que escapar.
        private void UpdateRound()
        {
            if (observer == null || roads == null || variants == null || variants.Length == 0) return;
            if (pursuit)
            {
                for (int i = cruisers.Count - 1; i >= 0; i--)
                    if (SeesSuspect(cruisers[i].car.transform)) Respond(i);
                Hunt();
            }
            if (Time.time < nextRound) return;
            nextRound = Time.time + 1f;
            MarkCruisers();
            Vector3 here = observer.position;
            for (int i = cruisers.Count - 1; i >= 0; i--)
            {
                var (car, slot) = cruisers[i];
                if ((car.transform.position - here).sqrMagnitude < RoundRelease * RoundRelease) continue;
                if (radar != null) radar.Remove(car.transform);
                Pool(slot).Release(car);
                cruisers.RemoveAt(i);
            }
            if (cruisers.Count < cityPatrols) SpawnCruiser(here);
        }

        // Con búsqueda activa, las de ronda cercanas que no lo ven salen hacia el último lugar conocido (una por estrella).
        private void Hunt()
        {
            if (!known || Time.time < nextHunt) return;
            nextHunt = Time.time + HuntSeconds;
            int hunting = 0;
            foreach (var trip in trips) if (!trip.Dispatched && Bringing(trip)) hunting++;
            if (hunting >= stars || InService >= PatrolCap || !Room) return;
            int best = -1;
            float bestDistance = RadarNear * RadarNear;
            for (int i = 0; i < cruisers.Count; i++)
            {
                float distance = (cruisers[i].car.transform.position - lastKnown).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            if (best >= 0) Chase(best, lastKnown, false);
        }

        // Una de ronda lo ve: frena y bajan, siempre. Si el cupo está lleno, la patrulla en camino más lejana le cede el
        // lugar (vuelve a su ronda) y esta hereda su encargo: nadie pasa de largo junto a un buscado y el total no crece.
        private void Respond(int index)
        {
            Vector3 here = cruisers[index].car.transform.position;
            Trip yielding = null;
            if (InService >= PatrolCap || !Room)
            {
                float mine = (here - observer.position).sqrMagnitude, farthest = mine + 15f * 15f;
                foreach (var trip in trips)
                {
                    if (!Bringing(trip) || trip.Car.PatrolArrived || (trip.Ram != null && trip.Ram.Active)) continue;
                    float distance = (trip.Car.transform.position - observer.position).sqrMagnitude;
                    if (distance > farthest) { farthest = distance; yielding = trip; }
                }
                if (yielding == null) return;
            }
            var started = Chase(index, observer.position, true);
            if (started == null || yielding == null) return;
            started.Dispatched = yielding.Dispatched; // los agentes que esperaba la central llegan en esta
            started.Seats = yielding.Seats;
            yielding.Dispatched = false;
            yielding.LeaveAt = Time.time; // se apaga la sirena y sigue su ronda
            Debug.Log("[Patrulla] Otra más cerca lo vio: la que venía de lejos vuelve a su ronda.", yielding.Car);
        }

        // Una patrulla de ronda sale tras el sospechoso: sirena y va al punto. Si lo vio, avisa a la central (Spotted).
        // Si desde su carril no hay ruta (por ejemplo, ya lo pasó), frena al final de la cuadra y los agentes siguen a pie.
        private Trip Chase(int index, Vector3 target, bool seen)
        {
            var (car, slot) = cruisers[index];
            int link = car.Lane(out int point);
            if (link < 0 || point >= roads.PointCount(link) - 1) return null;
            var route = PoliceRoadRoute.FromLane(roads, link, point, target);
            float seconds;
            if (route != null && car.Divert(route.Links, route.Stop)) seconds = route.Seconds / 1.3f;
            else if (seen && car.Divert(new[] { link }, Mathf.Min(point + 3, roads.PointCount(link) - 1))) seconds = 3f;
            else return null;
            cruisers.RemoveAt(index);
            var trip = StartTrip(car, slot, slot, PolicePatrolCrew.Seats, false, target, seconds);
            trip.Crew.Alarm();
            Debug.Log(seen ? "[Patrulla] Una de ronda vio al sospechoso: prende la sirena y va." : "[Patrulla] Una de ronda sale a buscarlo.", car);
            if (seen)
            {
                // Lo tiene cerca: frena ya en vez de ir hasta el final de la ruta.
                if ((car.transform.position - target).sqrMagnitude < ParkNear * ParkNear) car.PullOver();
                Spotted?.Invoke(target);
            }
            return trip;
        }

        // Una patrulla de ronda nueva en un carril entre RoundNear y RoundFar del jugador, sin pisar a otro auto.
        private void SpawnCruiser(Vector3 here)
        {
            lanes.Clear();
            for (int link = 0; link < roads.LinkCount; link++)
            {
                if (roads.PointCount(link) < 3) continue;
                float distance = (roads.Point(link, roads.PointCount(link) / 2) - here).sqrMagnitude;
                if (distance > RoundNear * RoundNear && distance < RoundFar * RoundFar) lanes.Add(link);
            }
            for (int attempt = 0; attempt < 6 && lanes.Count > 0; attempt++)
            {
                int pick = random.Next(lanes.Count);
                int link = lanes[pick];
                lanes.RemoveAt(pick);
                int point = roads.PointCount(link) / 2;
                Vector3 at = roads.Point(link, point);
                Physics.SyncTransforms();
                if (!CanSpawn(at, Quaternion.LookRotation(roads.Point(link, point + 1) - at))) continue;
                int slot = random.Next(variants.Length);
                var car = Pool(slot).Get();
                car.Begin(roads, signalSource as ITrafficSignals, link, point, random.Next());
                car.GetComponent<PolicePatrolCrew>().Cruise();
                cruisers.Add((car, slot));
                return;
            }
        }

        // En camino: frena si ve al sospechoso; si quedó trabada (un auto o una persona delante que no se mueve), se
        // detiene ahí y los agentes siguen a pie (a 3 s si ya está cerca del lugar, a 10 s si está lejos). Cada tanto
        // deja en la consola cómo va.
        private void Travel(Trip trip)
        {
            var car = trip.Car;
            if (Ramming(trip)) return;
            if (pursuit && SeesSuspect(car.transform) && car.PullOver())
                Debug.Log("[Patrulla] Vio al sospechoso en el camino: frena ahí.", car);
            // A pocos metros del lugar no da la vuelta a la manzana: estaciona y siguen corriendo.
            else if ((car.transform.position - trip.Target).sqrMagnitude < ParkNear * ParkNear && car.PullOver())
                Debug.Log("[Patrulla] Cerca del lugar: estaciona y siguen a pie.", car);
            if ((car.transform.position - trip.LastPlace).sqrMagnitude > StuckMeters * StuckMeters)
            {
                trip.LastPlace = car.transform.position;
                trip.MovedAt = Time.time;
            }
            else if (Time.time - trip.MovedAt > ((car.transform.position - trip.Target).sqrMagnitude < NearMeters * NearMeters ? StuckNearSeconds : StuckSeconds))
            {
                // Lejos espera más (puede ser un semáforo con fila); cerca del lugar se baja enseguida.
                Debug.Log($"[Patrulla] Trabada {Time.time - trip.MovedAt:0} s ({car.Describe()}): se detiene y los agentes siguen a pie.", car);
                car.Halt();
                return;
            }
            if (Time.time < trip.ReportAt) return;
            trip.ReportAt = Time.time + ReportSeconds;
            float left = observer != null ? Vector3.Distance(car.transform.position, observer.position) : 0f;
            Debug.Log($"[Patrulla] En camino, a {left:0} m del sospechoso: {car.Describe()}.", car);
        }

        // Con el sospechoso manejando cerca y a la vista, la patrulla en camino lo embiste (PatrolRam) en vez de frenar.
        // Al terminar la embestida se detiene ahí y bajan los agentes.
        private bool Ramming(Trip trip)
        {
            var ram = trip.Ram;
            if (ram == null) return false;
            if (ram.Active) return true;
            if (ram.Finished)
            {
                ram.Acknowledge();
                trip.Car.Halt();
                return true;
            }
            if (!pursuit || RamReach <= 0f || !SeesSuspect(trip.Car.transform, RamReach)) return false;
            var suspect = SuspectCar();
            if (suspect == null) return false;
            ram.Begin(suspect, trip.Car.Speed, stars >= 4 ? 1.6f : 1f);
            return ram.Active;
        }

        // El auto que maneja el sospechoso, si va manejando (física de ruedas: Rigidbody no cinemático).
        private Rigidbody SuspectCar()
        {
            if (observer == null) return null;
            int count = Physics.OverlapSphereNonAlloc(observer.position + Vector3.up * .8f, 1.5f, nearCars, VehicleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var car = nearCars[i].GetComponentInParent<DrivableCar>();
                if (car != null && car.Driven && car.TryGetComponent(out Rigidbody body) && !body.isKinematic) return body;
            }
            return null;
        }

        // Alguna patrulla (de ronda o en servicio, sin contar las que ya se van) ve ahora al sospechoso.
        public bool AnyPatrolSees(out Vector3 at)
        {
            at = observer != null ? observer.position : default;
            foreach (var (car, _) in cruisers) if (car.isActiveAndEnabled && SeesSuspect(car.transform)) return true;
            foreach (var trip in trips) if (!trip.Departed && trip.Car.isActiveAndEnabled && SeesSuspect(trip.Car.transform)) return true;
            return false;
        }

        // Alguna patrulla está a «range» metros de un punto (y, si se pide, lo ve desde el parabrisas).
        public bool AnyPatrolNear(Vector3 point, float range, bool needSight)
        {
            foreach (var (car, _) in cruisers) if (Near(car.transform, point, range, needSight)) return true;
            foreach (var trip in trips) if (!trip.Departed && Near(trip.Car.transform, point, range, needSight)) return true;
            return false;
        }

        private static bool Near(Transform car, Vector3 point, float range, bool needSight)
        {
            if (!car.gameObject.activeInHierarchy || (car.position - point).sqrMagnitude > range * range) return false;
            return !needSight || SightLine.Clear(car.position + Vector3.up * 1.3f + car.forward * 1.2f, point + Vector3.up * 1.2f, Sight);
        }

        // El sospechoso está cerca y a la vista del parabrisas.
        private bool SeesSuspect(Transform car) => SeesSuspect(car, SpotDistance);

        // Desde el parabrisas, en un cono hacia adelante (SpotAngle); muy cerca lo nota igual. El resultado queda en la
        // tripulación (IVisionCone) para que el radar dibuje el cono en rojo cuando lo ve.
        private bool SeesSuspect(Transform car, float distance)
        {
            bool sees = Looks(car, distance);
            if (Mathf.Approximately(distance, SpotDistance) && car.TryGetComponent(out PolicePatrolCrew crew)) crew.Watch(SpotDistance, SpotAngle, sees);
            return sees;
        }

        private bool Looks(Transform car, float distance)
        {
            if (observer == null) return false;
            Vector3 eye = car.position + Vector3.up * 1.3f, chest = observer.position + Vector3.up * 1.2f;
            Vector3 gap = chest - eye;
            if (gap.sqrMagnitude > distance * distance) return false;
            Vector3 flat = new Vector3(gap.x, 0f, gap.z);
            if (flat.sqrMagnitude > SpotClose * SpotClose && Vector3.Angle(car.forward, flat) > SpotAngle * .5f) return false;
            return SightLine.Clear(eye + car.forward * 1.2f, chest, Sight);
        }
    }
}
