using Alarma.AI.CityLife;
using UnityEngine;

namespace Alarma.Traffic
{
    [DefaultExecutionOrder(150)]
    public sealed class FuelServiceAttendant : MonoBehaviour
    {
        private enum Stage { Idle, Take, Unhook, ToCar, ApproachPort, Connect, Pump, Disconnect, ToPump, Stow, Dock, AtDesk, Payment, Deposit, ToPost, RecoverViaPump }
        [SerializeField] private PedestrianReach hand;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform cashierStand, customerStand;
        [SerializeField] private FuelPayment payment;
        [SerializeField] private Transform nozzleVisual, coupling, nozzleGrip, hoseAnchor;
        [SerializeField] private VehicleServiceBay stationBay;
        private VehicleServiceDriver owner;
        private TrafficCar depositingCar;
        private ServiceFootMovement motor;
        private Stage stage;
        private Vector3 post, filler, nozzle, socket, guide, corner, fillPort, portClearance, dockClearance;
        private Vector3 stowedTip, gripOffset, gripStand;
        private Quaternion stowedRotation, fillRotation;
        private Transform reach;
        private LineRenderer hose;
        private float elapsed;
        private bool useCorner, cornerReached, triedGripStep, adjustingGripStand;
        private const float FuelSeconds = 8f;
        private const int HoseMountSegments = 4, HoseFreeSegments = 10;
        private readonly Vector3[] hosePositions = new Vector3[HoseMountSegments + HoseFreeSegments + 1];

        public Vector3 CustomerStand => customerStand.position;
        public bool IsConfigured => hand != null && hand.PurchaseGrip != null && animator != null
            && animator.runtimeAnimatorController != null && cashierStand != null && customerStand != null
            && payment != null && payment.IsConfigured;
        internal int PriceCents => payment.PriceCents;
        internal string ServiceIssue { get; private set; }
        internal string PaymentIssue => ServiceIssue ?? payment.BlockedGesture;
        internal bool FuelDelivered { get; private set; }
        public void Configure(PedestrianReach worker, Animator animation, Transform cashier, Transform customer,
            FuelPayment checkout, VehicleServiceBay bay, Transform nozzleModel, Transform hoseCoupling,
            Transform nozzleHandle, Transform supply)
        {
            hand = worker;
            animator = animation;
            cashierStand = cashier;
            customerStand = customer;
            stationBay = bay;
            payment = checkout;
            nozzleVisual = nozzleModel;
            coupling = hoseCoupling;
            nozzleGrip = nozzleHandle;
            hoseAnchor = supply;
        }

        private void Awake()
        {
            motor = new ServiceFootMovement(gameObject, animator);
            post = transform.position;
            socket = nozzleGrip != null ? nozzleGrip.position : stationBay != null ? stationBay.FuelSocket : post;
            if (nozzleVisual != null)
            {
                stowedTip = nozzleVisual.position;
                stowedRotation = nozzleVisual.rotation;
                gripOffset = nozzleVisual.InverseTransformPoint(nozzleGrip.position);
                dockClearance = Vector3.ProjectOnPlane(-(stowedRotation * Vector3.forward), Vector3.up).normalized * .15f
                    + Vector3.up * .04f;
            }
            if (stationBay != null)
            {
                guide = stationBay.FuelHoseGuide;
                PrepareHose(stationBay.HoseMaterial);
            }
        }

        internal bool Begin(VehicleServiceDriver driver, VehicleServiceBay bay, Vector3 fillSocket, Vector3 fillStand)
        {
            if (!isActiveAndEnabled || stage != Stage.Idle || owner != null)
                return Blocked("el encargado todavía no está en su puesto");
            fillPort = fillSocket;
            Vector3 outward = fillStand - fillSocket;
            outward.y = 0f;
            Vector3 fillHeading = -outward.normalized;
            // La punta conserva su anclaje. El mango se eleva para poder agarrarlo sin agacharse.
            fillRotation = Quaternion.LookRotation(fillHeading - Vector3.up * .73f);
            portClearance = -fillHeading * .16f;
            nozzle = nozzleVisual == null ? fillSocket - fillHeading * .12f : fillSocket + fillRotation * gripOffset;
            filler = fillStand;
            guide = bay.FuelHoseGuide;
            useCorner = !motor.CanWalkDirect(post, filler);
            if (useCorner && (!ServiceFootMovement.FindFloor(guide, out corner)
                || !motor.CanWalkDirect(post, corner) || !motor.CanWalkDirect(corner, filler)))
                return Blocked("el encargado no tiene paso libre hasta la boca de carga");
            owner = driver;
            FuelDelivered = false;
            ServiceIssue = null;
            PrepareHose(bay.HoseMaterial);
            Change(Stage.Take);
            return true;
        }

        private bool Blocked(string reason)
        {
            ServiceIssue = reason;
            return false;
        }

        internal bool Owns(VehicleServiceDriver driver) => isActiveAndEnabled && owner == driver;
        internal bool Fueling(VehicleServiceDriver driver) => Owns(driver) && stage == Stage.Pump;
        internal bool Ready(VehicleServiceDriver driver) => Owns(driver) && stage == Stage.Payment;

        internal FuelPayment.Result Pay(VehicleServiceDriver driver, VehicleServiceBay bay, PedestrianReach payer, float dt, ref int wallet)
        {
            if (!Owns(driver)) return FuelPayment.Result.Cancelled;
            if (stage != Stage.Payment) return FuelPayment.Result.Cancelled;
            motor.Face(payer.transform.position, dt);
            var result = payment.Collect(payer, dt, ref wallet);
            if (result != FuelPayment.Result.Collected) return result;
            depositingCar = driver.GetComponent<TrafficCar>();
            bay.LogFuelVisit(depositingCar, "el encargado recibió el billete en la mano");
            owner = null;
            Change(Stage.Deposit);
            return FuelPayment.Result.Collected;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            switch (stage)
            {
                case Stage.Idle:
                    motor.Face(CustomerStand, dt);
                    return;
                case Stage.Take:
                    if (Reach(socket, dt)) Change(Stage.Unhook);
                    break;
                case Stage.Unhook:
                    if (Reach(socket + dockClearance, dt))
                    {
                        LogFuelStep("el encargado retiró la boquilla del soporte");
                        StartHoseWalk(Stage.ToCar);
                    }
                    break;
                case Stage.ToCar:
                    if (WalkWithHose(filler, dt)) Change(Stage.ApproachPort);
                    break;
                case Stage.ApproachPort:
                    if (Reach(nozzle + portClearance, dt)) Change(Stage.Connect);
                    break;
                case Stage.Connect:
                    if (Reach(nozzle, dt))
                    {
                        LogFuelStep("el encargado conectó la boquilla a la boca de carga");
                        Change(Stage.Pump);
                    }
                    break;
                case Stage.Pump:
                    Reach(nozzle, dt);
                    if (elapsed >= FuelSeconds)
                    {
                        FuelDelivered = true;
                        Change(Stage.Disconnect);
                    }
                    break;
                case Stage.Disconnect:
                    if (Reach(nozzle + portClearance, dt)) StartHoseWalk(Stage.ToPump);
                    break;
                case Stage.ToPump:
                    if (WalkWithHose(post, dt)) Change(Stage.Stow);
                    break;
                case Stage.Stow:
                    if (Reach(socket + dockClearance, dt)) Change(Stage.Dock);
                    break;
                case Stage.Dock:
                    if (Reach(socket, dt))
                    {
                        hand.Release(reach);
                        LogFuelStep("el encargado devolvió la boquilla al soporte");
                        Change(Stage.AtDesk);
                    }
                    break;
                case Stage.AtDesk:
                    if (motor.Walk(post, dt)) Change(Stage.Payment);
                    break;
                case Stage.Payment:
                    motor.Face(CustomerStand, dt);
                    return;
                case Stage.Deposit:
                    motor.Face(cashierStand.position + cashierStand.forward, dt);
                    if (elapsed >= .20f) StorePayment(dt);
                    return;
                case Stage.ToPost:
                    if (motor.Walk(post, dt)) Change(Stage.Idle);
                    return;
                case Stage.RecoverViaPump:
                    if (motor.Walk(corner, dt) || motor.CanWalkDirect(transform.position, post)) Change(Stage.ToPost);
                    return;
            }
            if (elapsed > 14f)
            {
                Blocked(stage switch
                {
                    Stage.Take or Stage.Unhook => "la mano no pudo retirar la boquilla del soporte",
                    Stage.Stow or Stage.Dock => "la mano no pudo devolver la boquilla al soporte",
                    Stage.ApproachPort or Stage.Connect or Stage.Disconnect => "la mano no alcanzó la boca de carga",
                    _ => "el encargado no pudo recorrer el paso junto al auto"
                });
                Release(owner);
            }
        }

        private void StorePayment(float dt)
        {
            var result = payment.Store(dt);
            if (result == FuelPayment.Result.InProgress) return;
            if (depositingCar != null)
                stationBay.LogFuelVisit(depositingCar, result == FuelPayment.Result.Stored ? "el encargado guardó el pago en la caja"
                    : $"el encargado recibió el efectivo, pero {payment.BlockedGesture}");
            depositingCar = null;
            if (result == FuelPayment.Result.Cancelled) payment.ResetExchange();
            Change(Stage.ToPost);
        }

        private void LogFuelStep(string action)
        {
            if (owner != null && stationBay != null) stationBay.LogFuelVisit(owner.GetComponent<TrafficCar>(), action);
        }

        private bool Reach(Vector3 point, float dt)
        {
            if (adjustingGripStand && motor.Walk(gripStand, dt)) adjustingGripStand = false;
            motor.Face(point, dt, -22f);
            reach.position = point;
            hand.ReachHose(reach);
            if (!adjustingGripStand && elapsed >= .32f && hand.TryGetSolvedHand(reach, out var palm, out _)
                && (palm - point).sqrMagnitude <= .035f * .035f) return true;
            if (!triedGripStep && stage != Stage.Pump && elapsed >= .95f && hand.Shortfall > .02f)
            {
                triedGripStep = true;
                Vector3 towardGrip = Vector3.ProjectOnPlane(point - transform.position, Vector3.up);
                gripStand = transform.position + Vector3.ClampMagnitude(towardGrip, .14f);
                adjustingGripStand = motor.CanWalkDirect(transform.position, gripStand);
            }
            return false;
        }

        private void StartHoseWalk(Stage next)
        {
            cornerReached = !useCorner;
            Change(next);
        }

        private bool WalkWithHose(Vector3 goal, float dt)
        {
            bool arrived = WalkThroughGuide(goal, dt);
            reach.position = transform.TransformPoint(new Vector3(.24f, 1.08f, .25f));
            hand.ReachHose(reach);
            return arrived;
        }

        private bool WalkThroughGuide(Vector3 goal, float dt)
        {
            bool arrived = motor.Walk(cornerReached ? goal : corner, dt, stopAtTarget: cornerReached);
            if (!arrived) return false;
            if (cornerReached) return true;
            cornerReached = true;
            elapsed = 0f;
            return false;
        }

        private void Change(Stage next)
        {
            stage = next;
            elapsed = 0f;
            triedGripStep = adjustingGripStand = false;
        }

        private void PrepareHose(Material material)
        {
            if (reach == null)
            {
                reach = new GameObject("Agarre de la manguera").transform;
                reach.SetParent(transform, false);
            }
            if (material == null) return;
            if (hose == null)
            {
                hose = gameObject.AddComponent<LineRenderer>();
                hose.positionCount = hosePositions.Length;
                hose.startWidth = hose.endWidth = .024f;
                hose.numCornerVertices = 3;
                hose.numCapVertices = 3;
                hose.useWorldSpace = true;
            }
            hose.sharedMaterial = material;
            hose.enabled = false;
        }

        private void LateUpdate()
        {
            bool inUse = stage >= Stage.Unhook && stage <= Stage.Dock;
            bool inserted = stage == Stage.Pump;
            if (nozzleVisual != null)
            {
                if (!inUse) nozzleVisual.SetPositionAndRotation(stowedTip, stowedRotation);
                else
                {
                    Quaternion targetRotation = stage switch
                    {
                        Stage.Unhook or Stage.Stow or Stage.Dock => stowedRotation,
                        Stage.ApproachPort or Stage.Connect or Stage.Pump or Stage.Disconnect => fillRotation,
                        _ => Quaternion.LookRotation(transform.forward - Vector3.up * .30f)
                    };
                    Quaternion direction = inserted ? fillRotation
                        : Quaternion.RotateTowards(nozzleVisual.rotation, targetRotation, 480f * Time.deltaTime);
                    Vector3 tip = inserted ? fillPort : hand.PurchaseGrip.position - direction * gripOffset;
                    nozzleVisual.SetPositionAndRotation(tip, direction);
                }
            }
            if (hose == null) return;
            hose.enabled = inUse || coupling != null;
            if (!hose.enabled) return;
            Vector3 endpoint = coupling != null ? coupling.position : inserted ? fillPort : hand.PurchaseGrip.position;
            Vector3 origin = hoseAnchor == null ? socket : hoseAnchor.position;
            Vector3 hoseGuide = hoseAnchor == null ? guide
                : origin - hoseAnchor.right * .18f - Vector3.up * .24f + hoseAnchor.forward * .10f;
            ShapeHose(origin, hoseGuide, endpoint, hosePositions);
            hose.SetPositions(hosePositions);
        }

        private static void ShapeHose(Vector3 origin, Vector3 guide, Vector3 endpoint, Vector3[] points)
        {
            Vector3 bend = guide + Vector3.up * .18f;
            Vector3 ahead = Vector3.ProjectOnPlane(endpoint - origin, Vector3.up).normalized * .24f;
            float drop = Mathf.Min(.20f, Vector3.Distance(bend, endpoint) * .08f);
            Vector3 upperEnd = Vector3.Lerp(bend, endpoint, .72f) - Vector3.up * drop;
            for (int i = 0; i <= HoseMountSegments; i++)
                points[i] = CurvePoint(origin, Vector3.Lerp(origin, bend, .40f), bend - ahead, bend, i / (float)HoseMountSegments);
            for (int i = 1; i <= HoseFreeSegments; i++)
                points[HoseMountSegments + i] = CurvePoint(bend, bend + ahead, upperEnd, endpoint, i / (float)HoseFreeSegments);
        }

        private static Vector3 CurvePoint(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t);
        }

        internal void Release(VehicleServiceDriver driver)
        {
            if (owner == null || owner != driver) return;
            owner = null;
            hand.Release(reach);
            payment.ResetExchange();
            if (hose != null) hose.enabled = false;
            Change(useCorner && !motor.CanWalkDirect(transform.position, post) && motor.CanWalkDirect(transform.position, corner)
                ? Stage.RecoverViaPump : Stage.ToPost);
        }

        private void OnDisable()
        {
            Release(owner);
            if (stage != Stage.Deposit) return;
            depositingCar = null;
            payment.ResetExchange();
            Change(Stage.Idle);
        }
    }
}
