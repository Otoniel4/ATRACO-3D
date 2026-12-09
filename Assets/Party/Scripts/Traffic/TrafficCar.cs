using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Vehicles;

namespace Alarma.Traffic
{
    // Conductor de un auto: sigue su carril, frena con calma antes de doblar o detenerse, pone el intermitente,
    // gira las ruedas delanteras en la curva y frena fuerte solo si algo se cruza (autos, peatones, jugador).
    [RequireComponent(typeof(Rigidbody))]
    public sealed class TrafficCar : MonoBehaviour, IVehicleState, IVehicleAutopilot, IVehicleStun, IRecklessDriver
    {
        private const float Acceleration = 2.2f, ComfortBrake = 2.8f, BrakeRate = 7f, StopWait = 1.2f, YieldSpeed = 4f;
        private const float TurnSpeed = 4.5f, MaxSteer = 32f, SignalDistance = 35f;
        private const float FollowingClearance = .85f, FollowingReaction = .45f;
        // Con pánico: va más rápido, acelera más fuerte y se pega más al de adelante.
        private const float PanicRush = 1.4f, PanicAcceleration = 1.8f, PanicClearance = .5f;
        private const float MergeLookSeconds = 2.5f, MergeFrontBuffer = 3f, MergeRearBuffer = 1f;
        private static readonly int Obstacles = (1 << 28) | (1 << 29) | (1 << 30); // autos, personajes y jugador
        // Un jugador que se le para delante lo deja frenado mientras siga a HoldRadius m de la carrocería (el conductor se
        // asusta y espera): así puede caminar hasta la puerta y robarlo.
        private const int PlayerLayer = 30, PeopleLayer = 29;
        private const float HoldRadius = 3f;

        [SerializeField] private Transform[] wheels = System.Array.Empty<Transform>();
        [SerializeField] private float wheelRadius = .34f;
        [SerializeField] private Vector3 halfSize = new Vector3(1f, .75f, 2.2f);
        [SerializeField] private VehicleServiceDriver serviceDriver;
        [SerializeField, Range(0f, 1f)] private float fuel, condition;
        private VehicleServiceBay bay;
        private enum Visit { Road, Entering, WaitingForDriver, Parked, Leaving, RetreatingFromExit, Reversing }
        private Visit visit;
        private int roadStart, serviceIndex;
        private bool serviceDone, mergeAuthorized, stoppedInFuelQueue, fuelDelivered, fuelPumpCleared;
        private float blockedSeconds, serviceReservedAt, nextDriverAttempt, pendingFuel;
        private readonly RaycastHit[] serviceHits = new RaycastHit[16];
        private readonly Collider[] serviceOverlap = new Collider[16];
        private readonly Collider[] mergeOverlap = new Collider[32];
        private Collider serviceBlocker;
        private const int ServiceObstacles = ~(1 << 31);

        private readonly List<Vector3> path = new List<Vector3>(32);
        private readonly RaycastHit[] followingHits = new RaycastHit[12];
        private Quaternion[] wheelRest;
        private bool[] frontWheel;
        private RoadNetwork network;
        private ITrafficSignals signals;
        private System.Random random;
        private Collider body;
        private int link, upcoming, index, turnSide;
        private int[] patrolRoute;
        private bool pullingOver; // ya eligió dónde frenar
        private int patrolLinkIndex, patrolStop;
        private int reservedJunction = -1;
        private bool turning, mustStop, crossingGranted, clearingJunction;
        private float speed, waited, nextScan, followingLimit, remaining, spin, steer, tailClearance, panicUntil;
        private Collider holder; // jugador que lo hizo frenar
#if UNITY_EDITOR
        private SignalLight reviewEntryLight;
        private float reviewGreenStop;
#endif

        public bool Braking { get; private set; }
        public bool PatrolArrived { get; private set; }
        // Con sirena (patrulla despachada): no espera luz, «pare» ni turno; entra al cruce si está libre, va 60 % más rápido
        // y dobla más rápido.
        public bool Emergency { get; private set; }
        // Oyó disparos cerca (TrafficPanic): quiere salir de ahí. No espera la luz ni el turno, pero entra al cruce solo si
        // está libre, como la patrulla. Las patrullas no entran en pánico.
        public bool Panicked => panicUntil > Time.time && patrolRoute == null;
        // En pánico no frena por la gente (ScanFollowingSpeed): quien se cruce puede ser atropellado (CarImpact).
        public bool Reckless => enabled && Panicked;

        public void Panic(float seconds)
        {
            if (patrolRoute != null) return;
            panicUntil = Mathf.Max(panicUntil, Time.time + seconds);
            nextScan = 0f;
        }
        public bool CanVisitService => serviceDriver != null && FitsServiceBay();
        internal bool CanVisitFuelStation => CanVisitService && serviceDriver.CanPayForFuel;
        public bool HasServiceDestination => bay != null;
        internal bool ApproachingService => bay != null && visit == Visit.Road;
        // El intermitente se enciende en los últimos metros antes de doblar y durante la curva.
        public int TurnSignal => visit != Visit.Road ? 0 : bay != null && bay.Entry + 1 - roadStart - index <= 2
            ? 1 : turning || remaining < SignalDistance ? turnSide : 0;

        public void Configure(Transform[] wheelTransforms, Vector3 bodyHalfSize, float radius)
        {
            wheels = wheelTransforms; halfSize = bodyHalfSize; wheelRadius = radius;
        }

        public void ConfigureServiceDriver(VehicleServiceDriver driver) => serviceDriver = driver;

        // ---- IVehicleAutopilot: un jugador toma el auto (DrivableCar) ----
        public float Speed => enabled ? speed : 0f;
        // Deja de manejar: OnDisable suelta el cruce y la visita al servicio; Begin lo vuelve a poner en un carril.
        public void HandOver() { speed = 0f; Braking = true; enabled = false; }
        public void Resume() => enabled = true;

        // ---- IVehicleStun: un choque o una embestida lo mueve desde afuera (CarShove, PatrolRam) ----
        private float stunUntil;
        public void Stun(float seconds, float rolling)
        {
            stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
            speed = rolling;
            Braking = true;
        }

        private bool FitsServiceBay()
        {
            Vector3 center = GetComponent<BoxCollider>().center;
            return halfSize.x + Mathf.Abs(center.x) <= VehicleServiceBay.MaxHalfWidth
                && halfSize.z + Mathf.Abs(center.z) <= VehicleServiceBay.MaxHalfLength;
        }

        public bool TryAssignService(VehicleServiceBay destination)
        {
            if (!CanVisitService || bay != null || visit != Visit.Road || turning || link != destination.Link
                || roadStart + index >= destination.Entry || destination.Kind == VehicleServiceKind.Fuel && fuel >= .87f
                || !destination.Reserve(this)) return false;
            bay = destination;
            serviceReservedAt = Time.time;
            return true;
        }

        private void Awake()
        {
            // Pose de cada rueda respecto del auto, para girarla (avance) y doblarla (dirección) sin acumular errores.
            wheelRest = new Quaternion[wheels.Length]; frontWheel = new bool[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                wheelRest[i] = Quaternion.Inverse(transform.rotation) * wheels[i].rotation;
                frontWheel[i] = transform.InverseTransformPoint(wheels[i].position).z > 0f;
            }
        }

        public void Begin(RoadNetwork roads, ITrafficSignals lights, int startLink, int startPoint, int seed, VehicleServiceBay destination = null)
        {
            stunUntil = 0f;
            ReleaseJunction();
            EndVisit();
            patrolRoute = null;
            PatrolArrived = false;
            Emergency = false;
            pullingOver = false;
            panicUntil = 0f;
            holder = null;
            if (serviceDriver != null) serviceDriver.ResetWallet();
            network = roads; signals = lights; random = new System.Random(seed);
            body = GetComponent<Collider>();
            speed = 0f; steer = 0f;
            Braking = false;
            Follow(startLink, Mathf.Clamp(startPoint, 0, network.PointCount(startLink) - 2));
            transform.SetPositionAndRotation(path[index - 1], Quaternion.LookRotation(path[index] - path[index - 1]));
            fuel = .24f + (float)random.NextDouble() * .32f;
            condition = .5f + (float)random.NextDouble() * .38f;
            if (destination != null && CanVisitService && destination.Reserve(this))
            {
                bay = destination;
                serviceReservedAt = Time.time;
            }
        }

        public void BeginPatrol(RoadNetwork roads, ITrafficSignals lights, int[] route, int fromPoint, int stopPoint, int seed)
        {
            Begin(roads, lights, route[0], fromPoint, seed);
            patrolRoute = route;
            patrolLinkIndex = 0;
            patrolStop = stopPoint;
            Emergency = true;
            Follow(route[0], fromPoint);
        }

        // Frena lo antes posible sobre su carril (vio al sospechoso en el camino). Falla si está girando o no le alcanza
        // el carril para frenar: se vuelve a pedir en el cuadro siguiente.
        public bool PullOver()
        {
            if (patrolRoute == null || PatrolArrived || pullingOver || turning || visit != Visit.Road) return false;
            float need = speed * speed / (2f * ComfortBrake) + 1f, ahead = Vector3.Distance(transform.position, path[index]);
            for (int i = index; i < path.Count; i++)
            {
                if (i > index) ahead += Vector3.Distance(path[i - 1], path[i]);
                if (ahead < need) continue;
                patrolRoute = new[] { link };
                patrolLinkIndex = 0;
                patrolStop = roadStart + i;
                pullingOver = true;
                return true;
            }
            return false;
        }

        // Una patrulla que circulaba pasa a servicio sin saltar: sigue por su carril y después por «route» (que empieza en
        // el carril actual) hasta el punto «stopPoint» del último tramo, con sirena. Falla si está girando o en una visita.
        public bool Divert(int[] route, int stopPoint)
        {
            if (turning || visit != Visit.Road || route == null || route.Length == 0 || route[0] != link) return false;
            EndVisit();
            patrolRoute = route;
            patrolLinkIndex = 0;
            patrolStop = stopPoint;
            PatrolArrived = false;
            Emergency = true;
            pullingOver = false;
            Follow(link, Mathf.Max(roadStart, roadStart + index - 1));
            return true;
        }

        // Punto del carril al que va ahora (para planear una ruta desde ahí); -1 si está girando.
        public int Lane(out int point)
        {
            point = roadStart + index;
            return turning ? -1 : link;
        }

        // Se detiene donde está (atascado en el camino): sus agentes bajan ahí y siguen a pie.
        public void Halt()
        {
            if (patrolRoute == null || PatrolArrived) return;
            if (!turning) patrolStop = Mathf.Max(roadStart, roadStart + index - 1);
            speed = 0f;
            Braking = PatrolArrived = true;
            ReleaseJunction();
        }

        // Estado de la marcha para el registro de la consola.
        public string Describe() => $"vel {speed:0.0} m/s, carril {link}, {(turning ? "girando" : $"punto {roadStart + index}")}"
            + $", {(mustStop ? "espera el cruce" : "cruce libre")}, auto o persona delante: {(followingLimit < 50f ? $"sí (límite {followingLimit:0.0} m/s)" : "no")}";

        public void ResumeAfterPatrol()
        {
            if (!PatrolArrived || patrolRoute == null) return;
            patrolRoute = null;
            PatrolArrived = false;
            Emergency = false;
            pullingOver = false;
            if (turning) { turning = false; Follow(upcoming, 0); return; } // se detuvo dentro de un cruce
            Follow(link, patrolStop);
        }

        private void Follow(int newLink, int fromPoint)
        {
            link = newLink; roadStart = fromPoint; turning = false; mustStop = crossingGranted = false; waited = 0f;
            nextScan = 0f;
            followingLimit = float.MaxValue;
#if UNITY_EDITOR
            reviewGreenStop = 0f;
#endif
            path.Clear();
            for (int i = fromPoint; i < network.PointCount(link); i++) path.Add(network.Point(link, i));
            // Desviado al último punto del carril (una patrulla que sale tras el jugador): solo le queda llegar a él.
            index = Mathf.Min(1, path.Count - 1);
            upcoming = patrolRoute != null && patrolLinkIndex + 1 < patrolRoute.Length
                ? patrolRoute[patrolLinkIndex + 1] : network.Next(link, random.Next(network.NextCount(link)));
            int last = network.PointCount(link) - 1;
            Vector3 dirIn = network.Point(link, last) - network.Point(link, last - 1), dirOut = network.Point(upcoming, 1) - network.Point(upcoming, 0);
            float side = (dirIn.z * dirOut.x - dirIn.x * dirOut.z) / Mathf.Max(.001f, dirIn.magnitude * dirOut.magnitude);
            turnSide = side > .35f ? 1 : side < -.35f ? -1 : 0;
        }

        // Curva dentro del cruce desde la línea de parada hasta el inicio del enlace siguiente.
        private void Turn()
        {
            Vector3 a = path[path.Count - 1], dirIn = (a - path[path.Count - 2]).normalized;
            Vector3 b = network.Point(upcoming, 0), dirOut = (network.Point(upcoming, 1) - b).normalized;
            Vector3 control = Vector3.Dot(dirIn, dirOut) > .95f ? (a + b) * .5f : Crossing(a, dirIn, b, dirOut);
            path.Clear();
            for (int i = 0; i <= 16; i++) { float t = i / 16f; path.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * control + t * t * b); }
            index = 1; turning = true;
            nextScan = 0f;
#if UNITY_EDITOR
            if (network.Control(link) == LinkControl.Signal && signals != null)
                reviewEntryLight = signals.Light(network.Signal(link), network.Axis(link));
#endif
        }

        private static Vector3 Crossing(Vector3 a, Vector3 da, Vector3 b, Vector3 db)
        {
            float denominator = da.x * db.z - da.z * db.x;
            if (Mathf.Abs(denominator) < 1e-4f) return (a + b) * .5f;
            float t = ((b.x - a.x) * db.z - (b.z - a.z) * db.x) / denominator;
            Vector3 point = a + da * Mathf.Clamp(t, 0f, Vector3.Distance(a, b));
            point.y = a.y;
            return point;
        }

        private void Update()
        {
            if (network == null || PatrolArrived) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Time.time < stunUntil)
            {
                AnimateWheels(dt);
                return;
            }
            if (speed < 0f) speed = 0f;
            if (visit != Visit.Road)
            {
                TickService(dt);
                return;
            }
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + .1f;
                followingLimit = turning && turnSide != 0 ? float.MaxValue : ScanFollowingSpeed();
                if (HeldByPlayer()) followingLimit = 0f;
            }
            remaining = turning ? 0f : Remaining();
            bool panicked = Panicked;
            float rush = Emergency ? 1.6f : panicked ? PanicRush : 1f;
            float cruise = network.Speed(link) * rush;
            float turnSpeed = TurnSpeed * rush; // con sirena o con pánico dobla más rápido
            float target = turning ? (turnSide != 0 ? turnSpeed : cruise * .8f) : cruise;
            bool stoppingForPatrol = patrolRoute != null && !turning && patrolLinkIndex == patrolRoute.Length - 1;
            float patrolDistance = stoppingForPatrol ? DistanceToPatrolStop() : float.PositiveInfinity;
            // Reduce de a poco para llegar a la curva a velocidad de giro, como un conductor real.
            if (!turning && turnSide != 0) target = Mathf.Min(target, Mathf.Sqrt(turnSpeed * turnSpeed + 2f * ComfortBrake * remaining));
            if (!turning) target = Mathf.Min(target, LineSpeed(dt));
            if (bay != null)
            {
                if (!bay.OccupiedBy(this) || turning || roadStart + index > bay.Entry || Time.time - serviceReservedAt > 36f) EndVisit();
                else
                {
                    float toEntrance = Vector3.Distance(transform.position, path[index]);
                    for (int i = index; roadStart + i < bay.Entry; i++)
                        toEntrance += Vector3.Distance(path[i], path[i + 1]);
                    target = Mathf.Min(target, Mathf.Sqrt(9f + 2f * ComfortBrake * toEntrance));
                }
            }
            if (stoppingForPatrol) target = Mathf.Min(target, Mathf.Sqrt(2f * ComfortBrake * patrolDistance));
            target = Mathf.Min(target, followingLimit);
            float rate = target > speed ? Acceleration * (panicked ? PanicAcceleration : 1f) : (followingLimit <= .1f || speed - target > 2.5f ? BrakeRate : ComfortBrake);
            speed = Mathf.MoveTowards(speed, target, rate * dt);
            Braking = target < speed - .05f || (speed < .3f && target < .1f);
            float travel = speed * Mathf.Min(dt, .1f);
            if (!turning && mustStop)
            {
                float safeDistance = Mathf.Max(0f, remaining - StopBuffer);
                if (travel > safeDistance)
                {
                    travel = safeDistance;
                    speed = 0f;
                    Braking = true;
                }
            }
#if UNITY_EDITOR
            ReviewGreenStop(dt);
#endif
            Advance(Mathf.Min(travel, patrolDistance), dt);
            if (stoppingForPatrol && (Vector3.Distance(transform.position, network.Point(link, patrolStop)) < .065f))
            {
                speed = 0f;
                Braking = PatrolArrived = true;
                ReleaseJunction();
            }
            AnimateWheels(dt);
        }

        private float StopBuffer => halfSize.z + ((BoxCollider)body).center.z + .35f;

        // Velocidad para detenerse con suavidad en la línea de parada cuando hace falta.
        private float LineSpeed(float dt)
        {
            LinkControl control = network.Control(link);
            float toStop = Mathf.Max(0f, remaining - StopBuffer);
            if (crossingGranted && remaining >= StopBuffer - .08f && !CanRequestCrossing(control, toStop))
            {
                crossingGranted = false;
                if (!clearingJunction) ReleaseJunction();
            }
            if (crossingGranted) return control == LinkControl.Yield ? YieldSpeed : float.MaxValue;

            if (control == LinkControl.Stop && toStop <= .12f && speed < .15f) waited += dt;
            float requestDistance = Mathf.Clamp(speed * .65f + .7f, .7f, 3.2f);
            if (toStop <= requestDistance && CanRequestCrossing(control, toStop) && followingLimit > .15f)
                crossingGranted = TryReserveJunction(control);

            mustStop = !crossingGranted;
            if (mustStop) return Mathf.Sqrt(2f * ComfortBrake * toStop);
            return control == LinkControl.Yield ? YieldSpeed : float.MaxValue;
        }

        private bool CanRequestCrossing(LinkControl control, float toStop)
        {
            if (Emergency || Panicked) return true; // con sirena o pánico no espera la luz: igual reserva el cruce solo si está libre
            if (control == LinkControl.Stop) return waited >= StopWait;
            if (control != LinkControl.Signal || signals == null) return true;
            SignalLight light = signals.Light(network.Signal(link), network.Axis(link));
            return light == SignalLight.Green || light == SignalLight.Yellow
                && speed > 1f && toStop < speed * speed / (2f * ComfortBrake);
        }

        private bool TryReserveJunction(LinkControl control)
        {
            int junction = network.Priority.Junction(link);
            if (reservedJunction >= 0 && reservedJunction != junction) return false;

            Vector3 start = network.Point(upcoming, 0);
            Vector3 heading = network.Point(upcoming, 1) - start;
            Vector3 forward = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
            float ahead = halfSize.z * 2f + 1.15f;
            float behind = control == LinkControl.Yield ? 5f : .25f;
            Vector3 center = start + forward * ((ahead - behind) * .5f) + Vector3.up * .85f;
            Physics.SyncTransforms();
            if (OverlapMotion(center, new Vector3(halfSize.x + .08f, .75f, (ahead + behind) * .5f),
                Quaternion.LookRotation(forward), Obstacles)
                || !Emergency && !Panicked && !network.Priority.TryCross(junction, link, control, this)) return false; // con sirena o pánico no hace fila: entra si está libre
            reservedJunction = junction;
            return true;
        }

        private float Remaining()
        {
            float total = Vector3.Distance(transform.position, path[index]);
            for (int i = index; i < path.Count - 1; i++) total += Vector3.Distance(path[i], path[i + 1]);
            return total;
        }

        private float DistanceToPatrolStop()
        {
            int end = patrolStop - roadStart;
            if (index > end) return 0f;
            float distance = Vector3.Distance(transform.position, path[index]);
            for (int i = index; i < end; i++) distance += Vector3.Distance(path[i], path[i + 1]);
            return distance;
        }

        private void Advance(float distance, float dt)
        {
            while (distance > 0f)
            {
                Vector3 position = transform.position;
                Vector3 toNext = path[index] - position;
                float length = toNext.magnitude;
                Vector3 step = length > distance ? toNext / length * distance : toNext;
                if (step.sqrMagnitude > .00000001f && !AdvanceOnRoad(step, dt))
                {
                    speed = 0f;
                    Braking = true;
                    return;
                }
                if (length > distance) return;
                distance -= length;
                index++;
                if (bay != null && !turning && roadStart + index - 1 == bay.Entry)
                {
                    // Mantiene libre la entrada pública si otra maniobra ocupa el patio.
                    if (network.Priority.TryDriveThrough(bay.transform.parent, this))
                    {
                        if (crossingGranted) ReleaseJunction();
                        serviceIndex = 1;
                        visit = Visit.Entering;
                        blockedSeconds = 0f;
                        mergeAuthorized = false;
                        return;
                    }
                    EndVisit();
                }
                if (index < path.Count) continue;
                if (turning)
                {
#if UNITY_EDITOR
                    if (network.Control(link) == LinkControl.Signal && signals != null)
                        network.Review?.Cleared(this, link, reviewEntryLight);
#endif
                    if (patrolRoute != null && patrolLinkIndex + 1 < patrolRoute.Length) patrolLinkIndex++;
                    Follow(upcoming, 0);
                    clearingJunction = true;
                    tailClearance = halfSize.z - ((BoxCollider)body).center.z + .8f;
                }
                else if (!crossingGranted) { index = path.Count - 1; return; }
                else Turn();
            }
        }

        private bool AdvanceOnRoad(Vector3 step, float dt)
        {
            Vector3 position = transform.position + step;
            Vector3 ahead = AheadPoint(position, 2.2f + speed * .35f) - position;
            ahead.y = 0f;
            Quaternion rotation = transform.rotation;
            if (ahead.sqrMagnitude > .01f)
            {
                rotation = Quaternion.Slerp(rotation, Quaternion.LookRotation(ahead), 5f * dt);
                steer = Mathf.Lerp(steer, Mathf.Clamp(Vector3.SignedAngle(transform.forward, ahead, Vector3.up) * 2.5f,
                    -MaxSteer, MaxSteer), 6f * dt);
            }
            Physics.SyncTransforms();
            if (!MotionClear(step, rotation, 1, Obstacles, .12f)
                && (Quaternion.Angle(transform.rotation, rotation) < .5f || !MotionClear(step, rotation, 4, Obstacles, .12f)))
                return false;
            transform.SetPositionAndRotation(position, rotation);
            AdvanceTailClearance(step.magnitude);
            return true;
        }

        private void AdvanceTailClearance(float distance)
        {
            if (!clearingJunction) return;
            tailClearance -= distance;
            if (tailClearance > 0f) return;
            clearingJunction = false;
            if (!crossingGranted) ReleaseJunction();
        }

#if UNITY_EDITOR
        private void ReviewGreenStop(float dt)
        {
            const float reportAfter = 4f;
            if (network.Review == null || turning || speed >= .25f || remaining > StopBuffer + 1f
                || network.Control(link) != LinkControl.Signal || signals == null
                || signals.Light(network.Signal(link), network.Axis(link)) != SignalLight.Green)
            {
                reviewGreenStop = 0f;
                return;
            }
            if (reviewGreenStop >= reportAfter) return;
            reviewGreenStop += dt;
            if (reviewGreenStop >= reportAfter) network.Review.Delayed(this, link, reviewGreenStop);
        }
#endif

        private void ReleaseJunction()
        {
            if (reservedJunction >= 0 && network != null) network.Priority.LeaveCrossing(reservedJunction, this);
            reservedJunction = -1;
            crossingGranted = clearingJunction = false;
        }

        private void TickService(float dt)
        {
            if (bay == null) { EndVisit(); return; }
            if (visit == Visit.WaitingForDriver)
            {
                speed = 0f;
                Braking = true;
                blockedSeconds += dt;
                if (Time.time < nextDriverAttempt) return;
                nextDriverAttempt = Time.time + .45f;
                Physics.SyncTransforms();
                if (serviceDriver.StartVisit(bay))
                {
                    pendingFuel = fuel;
                    visit = Visit.Parked;
                }
                else if (blockedSeconds >= (bay.Kind == VehicleServiceKind.Fuel ? 12f : 5f)) BeginDeparture();
                return;
            }
            if (visit == Visit.Parked)
            {
                speed = 0f;
                Braking = true;
                float seconds = bay.Kind == VehicleServiceKind.Workshop ? 22f : 15f;
                serviceDriver.Tick(dt, bay, seconds);
                if (bay.Kind == VehicleServiceKind.Workshop) bay.AttendWorkshop(serviceDriver.Working);
                if (serviceDriver.Working)
                {
                    if (bay.Kind == VehicleServiceKind.Fuel) pendingFuel = Mathf.MoveTowards(pendingFuel, 1f, dt / 6f);
                    if (bay.Kind == VehicleServiceKind.Workshop) condition = Mathf.MoveTowards(condition, 1f, dt / 15f);
                }
                if (bay.Kind == VehicleServiceKind.Fuel && serviceDriver.FuelDelivered && !fuelDelivered)
                {
                    fuelDelivered = true;
                    fuel = Mathf.Max(fuel, pendingFuel);
                    bay.LogFuelVisit(this, "completó ocho segundos de carga");
                }
                if (serviceDriver.Walking) return;
                serviceDone = serviceDriver.Completed && (bay.Kind != VehicleServiceKind.Fuel || fuelDelivered && serviceDriver.FuelPaid);
                BeginDeparture();
                return;
            }

            bool reverse = visit == Visit.Reversing || visit == Visit.RetreatingFromExit;
            Vector3[] route = visit == Visit.Leaving || visit == Visit.RetreatingFromExit ? bay.Departure : bay.Arrival;
            int queueStop = visit == Visit.Entering ? bay.StopFor(this) : route.Length - 1;
            if (visit == Visit.Entering && serviceIndex > queueStop)
            {
                network.Priority.LeaveLotPath(bay.transform.parent, this);
                if (bay.Kind == VehicleServiceKind.Fuel && !stoppedInFuelQueue)
                {
                    stoppedInFuelQueue = true;
                    bay.LogFuelVisit(this, "espera en la fila");
                }
                speed = 0f;
                Braking = true;
                return;
            }
            if (!network.Priority.TryDriveThrough(bay.transform.parent, this))
            {
                speed = 0f;
                Braking = true;
                return;
            }
            Vector3 delta = route[serviceIndex] - transform.position;
            float length = delta.magnitude;
            bool last = reverse ? serviceIndex == 0 : serviceIndex == route.Length - 1;
            float targetSpeed = visit == Visit.Entering && (last || serviceIndex >= route.Length - 5) ? 1.1f : 3.1f;
            if (visit == Visit.Entering && serviceIndex >= queueStop - 3) targetSpeed = 1.1f;
            if (reverse) targetSpeed = 1.4f;
            speed = Mathf.MoveTowards(speed, targetSpeed, Acceleration * dt);
            Vector3 step = Vector3.ClampMagnitude(delta, speed * Mathf.Min(dt, .1f));
            bool moving = step.sqrMagnitude > .00000001f;
            // Otro auto o peatón pudo avanzar desde el último paso de física.
            if (moving) Physics.SyncTransforms();
            bool joining = !mergeAuthorized && (visit == Visit.Leaving || visit == Visit.Reversing) && NearMerge(route, reverse);
            if (joining && !MergeClear(reverse ? bay.Entry : bay.Exit))
            {
                WaitForServicePath(dt, beforeMerge: true, waitingForLane: true);
                return;
            }
            if (moving && ServiceBlocked(step, reverse))
            {
                if (visit == Visit.Entering && bay.HasFollower(this)) { speed = 0f; Braking = true; }
                else WaitForServicePath(dt, beforeMerge: !mergeAuthorized);
                return;
            }
            if (joining && moving) mergeAuthorized = true;
            blockedSeconds = 0f;
            Braking = targetSpeed < 2f;
            transform.position += step;
            AdvanceTailClearance(step.magnitude);
            if (visit == Visit.Leaving && serviceDone && bay.Kind == VehicleServiceKind.Fuel && !fuelPumpCleared)
                FreeFuelPumpIfClear(route[0]);
            AnimateWheels(reverse ? -dt : dt);
            if (length > step.magnitude + .002f) return;
            transform.position = route[serviceIndex];
            if (!last) { serviceIndex += reverse ? -1 : 1; return; }
            if (visit == Visit.Entering)
            {
                network.Priority.LeaveLotPath(bay.transform.parent, this);
                if (bay.Kind == VehicleServiceKind.Fuel) bay.LogFuelVisit(this, "llegó al surtidor");
                speed = 0f;
                visit = Visit.WaitingForDriver;
                nextDriverAttempt = Time.time;
                return;
            }
            if (visit == Visit.RetreatingFromExit)
            {
                visit = Visit.Reversing;
                serviceIndex = bay.Arrival.Length - 2;
                return;
            }
            int rejoin = reverse ? bay.Entry : bay.Exit;
            Follow(link, rejoin);
            nextScan = 0f;
            EndVisit(rejoined: true);
        }

        private void FreeFuelPumpIfClear(Vector3 pump)
        {
            Vector3 clearance = Vector3.ProjectOnPlane(transform.position - pump, Vector3.up);
            const float carRadius = 2.67f; // Diagonal de la envolvente máxima de la plaza.
            const float spacing = carRadius * 2f + .45f;
            if (clearance.sqrMagnitude < spacing * spacing) return;
            fuelPumpCleared = true;
            bay.Release(this, completed: true);
            bay.LogFuelVisit(this, "dejó libre el surtidor para el siguiente auto");
        }

        private void BeginDeparture()
        {
            if (!serviceDone && bay.Kind == VehicleServiceKind.Fuel && serviceDriver.ServiceIssue is string reason)
                bay.LogFuelVisit(this, $"servicio interrumpido porque {reason}");
            visit = Visit.Leaving;
            serviceIndex = 1;
            blockedSeconds = 0f;
            network.Priority.RequestDeparture(bay.transform.parent, this);
        }

        private void WaitForServicePath(float dt, bool beforeMerge, bool waitingForLane = false)
        {
            Braking = true;
            speed = 0f;
            float previousWait = blockedSeconds;
            blockedSeconds += dt;
            if (visit == Visit.Leaving && bay.Kind == VehicleServiceKind.Fuel && previousWait < 4f && blockedSeconds >= 4f)
            {
                string reason = waitingForLane ? "la salida espera un hueco en el carril"
                    : serviceBlocker != null ? $"la salida está bloqueada por {serviceBlocker.name}" : "la salida está bloqueada en el patio";
                bay.LogFuelVisit(this, reason);
            }
            if (visit == Visit.Entering && blockedSeconds >= 8f) visit = Visit.Reversing;
            else if (visit == Visit.Leaving && beforeMerge && blockedSeconds >= 12f
                && !fuelPumpCleared && !bay.HasFollower(this)) visit = Visit.RetreatingFromExit;
            else return;
            serviceIndex--;
            blockedSeconds = 0f;
            mergeAuthorized = false;
        }

        private bool ServiceBlocked(Vector3 step, bool reverse)
        {
            serviceBlocker = null;
            Vector3 heading = reverse ? -step : step;
            heading.y = 0f;
            if (heading.sqrMagnitude < .00000001f) return false;
            Quaternion facing = Quaternion.LookRotation(heading);
            Quaternion rotation = Quaternion.RotateTowards(transform.rotation, facing, 18f);
            if (!MotionClear(step, rotation, 1, ServiceObstacles)
                && (Quaternion.Angle(transform.rotation, rotation) < .5f || !MotionClear(step, rotation, 4, ServiceObstacles))) return true;
            steer = Mathf.Lerp(steer, Mathf.Clamp(Vector3.SignedAngle(transform.forward, heading, Vector3.up) * 2f, -MaxSteer, MaxSteer), .38f);
            transform.rotation = rotation;
            return false;
        }

        private bool MotionClear(Vector3 step, Quaternion destination, int sections, int obstacles, float margin = 0f)
        {
            Quaternion start = transform.rotation;
            Vector3 extents = new Vector3(halfSize.x + margin, Mathf.Max(.29f, halfSize.y - .10f), halfSize.z + margin);
            Vector3 chassis = ((BoxCollider)body).center;
            chassis.y = 0f;
            Vector3 part = step / sections;
            Vector3 origin = transform.position + Vector3.up * (extents.y + .17f);
            Quaternion from = start;
            for (int section = 0; section < sections; section++)
            {
                Quaternion to = Quaternion.Slerp(start, destination, (section + 1f) / sections);
                Quaternion middle = Quaternion.Slerp(from, to, .5f);
                Vector3 center = origin + part * section + middle * chassis;
                Vector3 swept = VehicleServiceSweep.HalfExtents(extents, chassis, from, to);
                if (OverlapMotion(center, swept, middle, obstacles) || OverlapMotion(center + part, swept, middle, obstacles)) return false;
                int count = Physics.BoxCastNonAlloc(center, swept, part.normalized, serviceHits, middle, part.magnitude,
                    obstacles, QueryTriggerInteraction.Ignore);
                if (count == serviceHits.Length) return false;
                for (int i = 0; i < count; i++)
                {
                    Collider hit = serviceHits[i].collider;
                    if (hit.transform.IsChildOf(transform)) continue;
                    serviceBlocker = hit;
                    return false;
                }
                from = to;
            }
            return true;
        }

        private bool OverlapMotion(Vector3 center, Vector3 extents, Quaternion rotation, int obstacles)
        {
            int overlaps = Physics.OverlapBoxNonAlloc(center, extents, serviceOverlap, rotation, obstacles, QueryTriggerInteraction.Ignore);
            if (overlaps == serviceOverlap.Length) return true;
            for (int i = 0; i < overlaps; i++)
            {
                Collider hit = serviceOverlap[i];
                if (hit.transform.IsChildOf(transform)) continue;
                serviceBlocker = hit;
                return true;
            }
            return false;
        }

        private bool MergeClear(int roadPoint)
        {
            Vector3 merge = network.Point(link, roadPoint);
            Vector3 forward = (network.Point(link, roadPoint + 1) - merge).normalized;
            var chassis = (BoxCollider)body;
            float front = halfSize.z + chassis.center.z;
            float rear = halfSize.z - chassis.center.z;
            float ahead = front + MergeFrontBuffer;
            float behind = rear + MergeRearBuffer + network.Speed(link) * MergeLookSeconds;
            Vector3 center = merge + forward * ((ahead - behind) * .5f) + Vector3.up;
            int count = Physics.OverlapBoxNonAlloc(center, new Vector3(halfSize.x, .72f, (ahead + behind) * .5f), mergeOverlap,
                Quaternion.LookRotation(forward), Obstacles, QueryTriggerInteraction.Ignore);
            if (count == mergeOverlap.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Collider other = mergeOverlap[i];
                if (other.transform.IsChildOf(transform)) continue;
                Bounds bounds = other.bounds;
                float position = Vector3.Dot(bounds.center - merge, forward);
                Vector3 extents = bounds.extents;
                float length = Mathf.Abs(forward.x) * extents.x + Mathf.Abs(forward.z) * extents.z;
                Rigidbody rigidbody = other.attachedRigidbody;
                float closing = rigidbody == null ? 0f : Vector3.Dot(rigidbody.linearVelocity, forward);
                if (rigidbody != null && rigidbody.TryGetComponent(out TrafficCar traffic))
                    closing = Vector3.Dot(traffic.transform.forward, forward) * traffic.speed;
                if (!MergeGapFits(position, length, front, rear, closing)) return false;
            }
            return true;
        }

        internal static bool MergeGapFits(float position, float length, float front, float rear, float speed)
        {
            if (position >= 0f) return position - length >= front + MergeFrontBuffer;
            return -position - length >= rear + MergeRearBuffer + Mathf.Max(0f, speed) * MergeLookSeconds;
        }

        private bool NearMerge(Vector3[] route, bool reverse)
        {
            int end = reverse ? 0 : route.Length - 1;
            Vector3 direction = route[end] - route[reverse ? 1 : end - 1];
            direction.y = 0f;
            Vector3 fromLane = transform.position - route[end];
            fromLane.y = 0f;
            return Vector3.Cross(direction.normalized, fromLane).sqrMagnitude <= 3.4f * 3.4f;
        }

        private void EndVisit(bool rejoined = false)
        {
            if (bay != null)
            {
                network?.Priority.LeaveLotPath(bay.transform.parent, this);
                if (rejoined && bay.Kind == VehicleServiceKind.Fuel)
                {
                    string queue = stoppedInFuelQueue ? "con espera en fila" : "sin espera en fila";
                    string outcome = serviceDone ? "cargó, pagó y volvió al carril" : "volvió al carril sin completar el servicio";
                    bay.LogFuelVisit(this, $"{outcome} ({queue})");
                }
                bay.Release(this, rejoined && serviceDone);
            }
            if (serviceDriver != null) serviceDriver.Board();
            bay = null;
            serviceBlocker = null;
            visit = Visit.Road;
            serviceDone = stoppedInFuelQueue = fuelDelivered = fuelPumpCleared = false;
        }

        private void OnDisable()
        {
            EndVisit();
            ReleaseJunction();
            network = null;
        }

        private Vector3 AheadPoint(Vector3 from, float distance)
        {
            Vector3 previous = from;
            for (int i = Mathf.Min(index, path.Count - 1); i < path.Count; i++)
            {
                float step = Vector3.Distance(previous, path[i]);
                if (step >= distance) return previous + (path[i] - previous) * (distance / step);
                distance -= step; previous = path[i];
            }
            // Al final de la curva se mira hacia el enlace siguiente; al final del carril, de frente.
            return turning ? network.Point(upcoming, Mathf.Min(1, network.PointCount(upcoming) - 1)) : previous + transform.forward * distance;
        }

        private void AnimateWheels(float dt)
        {
            spin = Mathf.Repeat(spin + speed * dt / wheelRadius * Mathf.Rad2Deg, 360f);
            for (int i = 0; i < wheels.Length; i++)
                wheels[i].rotation = transform.rotation * Quaternion.Euler(0f, frontWheel[i] ? steer : 0f, 0f) * Quaternion.Euler(spin, 0f, 0f) * wheelRest[i];
        }

        private float ScanFollowingSpeed()
        {
            float look = Mathf.Max(4f, FollowingClearance + speed * FollowingReaction + speed * speed / (2f * ComfortBrake));
            Vector3 forward = transform.forward;
            Vector3 chassis = ((BoxCollider)body).center;
            Vector3 center = transform.position + forward * (chassis.z + halfSize.z - .05f)
                + transform.right * chassis.x + Vector3.up * .9f;
            Physics.SyncTransforms();
            int count = Physics.BoxCastNonAlloc(center, new Vector3(halfSize.x, .7f, .05f), forward,
                followingHits, transform.rotation, look, Obstacles, QueryTriggerInteraction.Ignore);
            if (count == followingHits.Length) return 0f;

            float limit = float.MaxValue, clearance = Panicked ? PanicClearance : FollowingClearance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = followingHits[i];
                if (hit.transform.IsChildOf(transform)) continue;
                int layer = hit.collider.gameObject.layer;
                // Con pánico solo esquiva autos: a una persona o al jugador en el camino los atropella.
                if (Panicked && (layer == PlayerLayer || layer == PeopleLayer)) continue;
                if (layer == PlayerLayer && patrolRoute == null && !Emergency) holder = hit.collider;
                float leadSpeed = 0f;
                Rigidbody other = hit.rigidbody;
                if (other != null && other.TryGetComponent(out TrafficCar lead))
                {
                    float alignment = Vector3.Dot(lead.transform.forward, forward);
                    if (alignment > .9f) leadSpeed = lead.speed * alignment;
                }
                limit = Mathf.Min(limit, SafeFollowingSpeed(hit.distance, speed, leadSpeed, clearance));
            }
            return limit;
        }

        // Sigue frenado por el jugador mientras este esté cerca de la carrocería; si se aleja, vuelve a andar.
        private bool HeldByPlayer()
        {
            if (holder == null) return false;
            // Si sube a un auto o desaparece, su colisionador se apaga y ya no lo espera.
            Vector3 local = transform.InverseTransformPoint(holder.transform.position);
            if (holder.enabled && holder.gameObject.activeInHierarchy && Mathf.Abs(local.x) < halfSize.x + HoldRadius && Mathf.Abs(local.z) < halfSize.z + HoldRadius) return true;
            holder = null;
            return false;
        }

        private static float SafeFollowingSpeed(float gap, float ownSpeed, float leadSpeed, float clearance)
        {
            if (gap <= clearance) return 0f;
            float brakingRoom = gap - clearance - ownSpeed * FollowingReaction;
            return Mathf.Sqrt(Mathf.Max(0f, leadSpeed * leadSpeed + 2f * ComfortBrake * brakingRoom));
        }
    }
}
