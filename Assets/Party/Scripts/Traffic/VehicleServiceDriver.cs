using System.Collections.Generic;
using Alarma.AI.CityLife;
using UnityEngine;

namespace Alarma.Traffic
{
    // El mismo civil alterna entre la pose sentada y su cuerpo peatonal durante la parada.
    [DefaultExecutionOrder(150)]
    public sealed class VehicleServiceDriver : MonoBehaviour
    {
        [SerializeField] private GameObject seated, walking;
        [SerializeField] private Animator animator;
        [SerializeField] private PedestrianReach hand;
        [SerializeField] private Transform door, fuelInlet, doorAccess;
        [SerializeField, Min(1)] private int initialWalletCents = 8000;
        private int walletCents;
        private Quaternion closedDoor;
        private Vector3 doorAxis;
        private float doorAngle, openAngle;
        private static readonly int Browse = Animator.StringToHash("Browse");
        private Vector3 doorSide, work;
        private FuelServiceAttendant attendant;
        private ServiceFootMovement motor;
        private readonly List<Vector3> walkingTrail = new List<Vector3>(24);
        private readonly List<Vector3> servicePath = new List<Vector3>(4);
        private readonly List<Vector3> routeDraft = new List<Vector3>(4);
        private readonly List<Vector3> alternateRoute = new List<Vector3>(4);
        private float waited, returnStall, remainingOnFoot;
        private float nextExitAttempt, exitDeadline;
        private float serviceStall, bestServiceDistance, serviceDeadline;
        private int returnPoint, servicePoint;
        private enum Phase { Seated, WaitingForFuel, ExitDoor, RetryExitDoor, CloseAfterExit, ToService, Working, Paying, Returning, EnterDoor, CloseAfterEntry }
        private Phase phase;

        public bool Working => phase == Phase.Working || attendant != null && attendant.Fueling(this);
        internal bool FuelDelivered => attendant != null && attendant.FuelDelivered;
        internal bool FuelPaid { get; private set; }
        public bool Walking => phase != Phase.Seated;
        // Cuerpos y animador del conductor, para sacarlo del auto cuando lo roban (CarjackedDriver).
        internal GameObject SeatedBody => seated;
        internal GameObject WalkingBody => walking;
        internal Animator WalkingAnimator => animator;
        public bool Completed { get; private set; }
        public bool Aborted { get; private set; }
        internal string ServiceIssue { get; private set; }
        internal bool CanPayForFuel => hand != null && hand.PurchaseGrip != null;
        private bool CanAnimate => motor != null && motor.CanAnimate;

        internal void ResetWallet() => walletCents = initialWalletCents;

        public void Configure(GameObject seatedBody, GameObject walkingBody, Animator walkingAnimator, PedestrianReach reach,
            Transform driverDoor, Transform inlet = null, Transform access = null)
        {
            seated = seatedBody;
            walking = walkingBody;
            animator = walkingAnimator;
            hand = reach;
            door = driverDoor;
            fuelInlet = inlet;
            doorAccess = access;
            walking.SetActive(false);
        }

        internal bool StartVisit(VehicleServiceBay bay)
        {
            if (walking == null || door == null) return Blocked("falta el conductor a pie o su puerta");
            motor ??= new ServiceFootMovement(walking, animator);
            bool fuel = bay.Kind == VehicleServiceKind.Fuel;
            if (fuel ? !StartFuel(bay) : !PlanExit(bay.ServicePoint)) return false;
            closedDoor = door.localRotation;
            doorAxis = door.InverseTransformDirection(transform.up);
            exitDeadline = nextExitAttempt = 0f;
            Completed = Aborted = FuelPaid = false;
            ServiceIssue = null;
            Change(fuel ? Phase.WaitingForFuel : Phase.ExitDoor);
            return true;
        }

        private bool StartFuel(VehicleServiceBay bay)
        {
            var worker = bay.Attendant;
            if (worker == null || !CanPayForFuel || walletCents < worker.PriceCents)
                return Blocked("faltan el encargado, el agarre del conductor o el importe del pago");
            var body = GetComponent<BoxCollider>();
            Vector3 extents = body.size * .5f, center = body.center;
            Vector3 local = transform.InverseTransformPoint(bay.ServicePoint);
            float pumpSide = Mathf.Sign(local.x - center.x);
            Vector3 inlet = fuelInlet == null ? new Vector3(center.x + pumpSide * (extents.x + .035f), .91f,
                center.z - extents.z * .68f) : transform.InverseTransformPoint(fuelInlet.position);
            if (Mathf.Sign(inlet.x - center.x) != pumpSide)
                return Blocked("la boca de carga queda del lado opuesto al surtidor");
            Vector3 dock = transform.TransformPoint(inlet);
            float standX = center.x + pumpSide * (extents.x + .42f);
            foreach (float offset in FillerStandOffsets)
            {
                if (!FindFloor(transform.TransformPoint(new Vector3(standX, 0f, inlet.z + offset)), out var fillerStand)
                    || !worker.Begin(this, bay, dock, fillerStand)) continue;
                attendant = worker;
                return true;
            }
            return Blocked(worker.ServiceIssue ?? "no hay suelo firme junto a la boca de carga");
        }

        private static readonly float[] FillerStandOffsets = { 0f, .24f, -.24f };

        private bool PlanExit(Vector3 destination)
        {
            var body = GetComponent<BoxCollider>();
            Vector3 extents = body.size * .5f, center = body.center;
            Vector3 hinge = transform.InverseTransformPoint(door.position);
            float side = Mathf.Sign(hinge.x - center.x);
            float accessZ = doorAccess != null ? transform.InverseTransformPoint(doorAccess.position).z : hinge.z - .90f;
            if (!FindFloor(destination, out work) || !Free(work))
                return Blocked("el conductor no tiene paso libre hasta el puesto de atención");
            bool clearAccess = false;
            foreach (float offset in BoardingOffsets)
            {
                var approach = new Vector3(center.x + side * (extents.x + .45f), 0f, accessZ + offset);
                if (!FindFloor(transform.TransformPoint(approach), out doorSide) || !Free(doorSide)) continue;
                clearAccess = true;
                if (!PlanServicePath(doorSide, center, extents)) continue;
                openAngle = -side * 58f;
                walkingTrail.Clear();
                walkingTrail.Add(doorSide);
                servicePoint = 0;
                ResetServiceProgress();
                ServiceIssue = null;
                return true;
            }
            return Blocked(clearAccess ? "el conductor no tiene paso libre hasta el puesto de atención" : "la salida del conductor está obstruida");
        }

        private bool Blocked(string reason)
        {
            ServiceIssue = reason;
            return false;
        }

        private bool PlanServicePath(Vector3 origin, Vector3 center, Vector3 extents)
        {
            List<Vector3> shortest = routeDraft;
            shortest.Clear();
            if (!CanWalkDirect(origin, work))
            {
                alternateRoute.Clear();
                float side = Mathf.Sign(transform.InverseTransformPoint(origin).x - center.x);
                bool rearClear = PathAroundCabin(origin, center, extents, side, -1f, routeDraft);
                bool frontClear = PathAroundCabin(origin, center, extents, side, 1f, alternateRoute);
                if (!rearClear && !frontClear) return false;
                if (frontClear && (!rearClear || RouteLength(origin, alternateRoute) < RouteLength(origin, routeDraft)))
                    shortest = alternateRoute;
            }
            servicePath.Clear();
            servicePath.AddRange(shortest);
            servicePath.Add(work);
            return true;
        }

        private float RouteLength(Vector3 origin, List<Vector3> route)
        {
            float length = 0f;
            foreach (Vector3 point in route)
            {
                length += Vector3.Distance(origin, point);
                origin = point;
            }
            return length + Vector3.Distance(origin, work);
        }

        private bool PathAroundCabin(Vector3 origin, Vector3 center, Vector3 extents, float side, float end, List<Vector3> route)
        {
            float x = side * (extents.x + .48f), z = center.z + end * (extents.z + .48f);
            if (!FindFloor(transform.TransformPoint(new Vector3(center.x + x, 0f, z)), out var corner)
                || !CanWalkDirect(origin, corner)) return false;
            if (CanWalkDirect(corner, work))
            {
                route.Add(corner);
                return true;
            }
            if (!FindFloor(transform.TransformPoint(new Vector3(center.x - x, 0f, z)), out var opposite)
                || !CanWalkDirect(corner, opposite) || !CanWalkDirect(opposite, work)) return false;
            route.Add(corner);
            route.Add(opposite);
            return true;
        }

        internal void Tick(float dt, VehicleServiceBay bay, float serviceDuration)
        {
            if (phase == Phase.Seated || dt <= 0f) return;
            waited += dt;
            switch (phase)
            {
                case Phase.WaitingForFuel:
                    WaitForFuelAndExit();
                    break;
                case Phase.ExitDoor:
                    if (MoveDoor(openAngle, dt))
                    {
                        if (!Free(doorSide))
                        {
                            ServiceIssue = "se obstruyó la salida del conductor";
                            bool retry = bay.Kind == VehicleServiceKind.Fuel && Time.time < exitDeadline;
                            Aborted = !retry;
                            Change(retry ? Phase.RetryExitDoor : Phase.CloseAfterEntry);
                            break;
                        }
                        Vector3 heading = Vector3.ProjectOnPlane(servicePath[0] - doorSide, Vector3.up);
                        Quaternion facing = heading.sqrMagnitude > .001f ? Quaternion.LookRotation(heading) : transform.rotation;
                        walking.transform.SetPositionAndRotation(doorSide, facing);
                        seated.SetActive(false);
                        walking.SetActive(true);
                        motor.ResetWalking();
                        LogFuelStep(bay, "el conductor salió del auto");
                        Change(Phase.CloseAfterExit);
                    }
                    break;
                case Phase.RetryExitDoor:
                    if (MoveDoor(0f, dt)) Change(Phase.WaitingForFuel);
                    break;
                case Phase.CloseAfterExit:
                    if (MoveDoor(0f, dt))
                    {
                        serviceDeadline = Time.time + 30f;
                        Change(Phase.ToService);
                    }
                    break;
                case Phase.ToService:
                    if (motor.Walk(servicePath[servicePoint], dt, stopAtTarget: servicePoint == servicePath.Count - 1,
                        walkSpeed: bay.Kind == VehicleServiceKind.Fuel ? 1.6f : 1.4f))
                    {
                        if (++servicePoint < servicePath.Count) { waited = 0f; ResetServiceProgress(); break; }
                        if (bay.Kind == VehicleServiceKind.Fuel)
                        {
                            LogFuelStep(bay, "el conductor llegó al puesto de pago");
                            Change(Phase.Paying);
                        }
                        else
                        {
                            Face(bay.transform.position, dt);
                            if (CanAnimate) animator.SetBool(Browse, true);
                            Change(Phase.Working);
                        }
                    }
                    else if (waited > 16f || Time.time >= serviceDeadline)
                    {
                        float remaining = Vector3.Distance(walking.transform.position, work);
                        ServiceIssue = $"el conductor se quedó a {remaining:F2} m del puesto de atención, a pie";
                        AbortService();
                    }
                    else TrackServiceWalk(dt);
                    break;
                case Phase.Working:
                    Face(bay.transform.position, dt);
                    if (waited >= serviceDuration) BeginReturn();
                    break;
                case Phase.Paying:
                    Face(attendant == null ? bay.transform.position : attendant.transform.position, dt);
                    var result = attendant == null ? FuelPayment.Result.Cancelled : attendant.Pay(this, bay, hand, dt, ref walletCents);
                    if (result != FuelPayment.Result.InProgress)
                    {
                        if (result == FuelPayment.Result.Cancelled)
                        {
                            ServiceIssue = attendant?.PaymentIssue ?? "el intercambio del billete quedó incompleto";
                            Aborted = true;
                        }
                        else if (result == FuelPayment.Result.Collected) FuelPaid = true;
                        BeginReturn();
                    }
                    break;
                case Phase.Returning:
                    ReturnToCar(dt);
                    break;
                case Phase.EnterDoor:
                    Face(door.position, dt);
                    if (MoveDoor(openAngle, dt))
                    {
                        if (CanAnimate) animator.SetBool(Browse, false);
                        walking.SetActive(false);
                        seated.SetActive(true);
                        LogFuelStep(bay, "el conductor volvió al asiento");
                        Change(Phase.CloseAfterEntry);
                    }
                    break;
                case Phase.CloseAfterEntry:
                    if (MoveDoor(0f, dt)) Board();
                    break;
            }
        }

        private void TrackServiceWalk(float dt)
        {
            Vector3 position = walking.transform.position;
            if ((position - walkingTrail[walkingTrail.Count - 1]).sqrMagnitude > .36f * .36f) walkingTrail.Add(position);
            float remaining = Vector3.ProjectOnPlane(servicePath[servicePoint] - position, Vector3.up).magnitude;
            if (remaining < bestServiceDistance - .08f)
            {
                bestServiceDistance = remaining;
                serviceStall = 0f;
                return;
            }
            serviceStall += dt;
            if (serviceStall < 2.25f) return;
            serviceStall = 0f;
            var body = GetComponent<BoxCollider>();
            Physics.SyncTransforms();
            if (!PlanServicePath(position, body.center, body.size * .5f)) return;
            servicePoint = 0;
            ResetServiceProgress();
        }

        private void ResetServiceProgress()
        {
            serviceStall = 0f;
            bestServiceDistance = float.PositiveInfinity;
        }

        private void LogFuelStep(VehicleServiceBay bay, string action)
        {
            if (bay.Kind == VehicleServiceKind.Fuel) bay.LogFuelVisit(GetComponent<TrafficCar>(), action);
        }

        private void WaitForFuelAndExit()
        {
            if (attendant == null || !attendant.Owns(this) || waited > 90f)
            {
                ServiceIssue = attendant?.ServiceIssue ?? "el encargado no terminó de cargar";
                Aborted = true;
                Board();
                return;
            }
            if (!attendant.Ready(this) || Time.time < nextExitAttempt) return;
            if (exitDeadline == 0f) exitDeadline = Time.time + 16f;
            nextExitAttempt = Time.time + .45f;
            if (PlanExit(attendant.CustomerStand)) Change(Phase.ExitDoor);
            else if (Time.time >= exitDeadline)
            {
                Aborted = true;
                Board();
            }
        }

        private void Change(Phase next) { phase = next; waited = 0f; }

        private void Face(Vector3 target, float dt) => motor.Face(target, dt);

        private void AbortService()
        {
            Aborted = true;
            BeginReturn();
        }

        private bool MoveDoor(float angle, float dt)
        {
            doorAngle = Mathf.MoveTowards(doorAngle, angle, dt * 125f);
            door.localRotation = closedDoor * Quaternion.AngleAxis(doorAngle, doorAxis);
            return doorAngle == angle;
        }

        private void BeginReturn()
        {
            ReleaseAttendant();
            if (CanAnimate) animator.SetBool(Browse, false);
            Change(Phase.Returning);
            returnPoint = walkingTrail.Count - 1;
            ResetReturnProgress();
        }

        private void ReturnToCar(float dt)
        {
            Vector3 target = walkingTrail[returnPoint];
            if (Walk(target, dt, stopAtTarget: returnPoint == 0))
            {
                if (--returnPoint < 0) Change(Phase.EnterDoor);
                else ResetReturnProgress();
                return;
            }

            Vector3 position = walking.transform.position;
            float remaining = Vector3.Distance(position, target);
            if (remaining < remainingOnFoot - .08f)
            {
                returnStall = 0f;
                remainingOnFoot = remaining;
                return;
            }
            returnStall += dt;
            if (returnStall < 3f) return;
            ResetReturnProgress();
            for (int i = 0; i < returnPoint; i++)
            {
                if (!CanWalkDirect(position, walkingTrail[i])) continue;
                returnPoint = i;
                return;
            }
            if ((position - doorSide).sqrMagnitude > 6.25f) return;
            Vector3 boarding = transform.InverseTransformPoint(doorSide);
            foreach (float offset in BoardingOffsets)
            {
                var alternate = new Vector3(boarding.x, boarding.y, boarding.z + offset);
                if (!FindFloor(transform.TransformPoint(alternate), out var alternative)
                    || !CanWalkDirect(position, alternative)) continue;
                walkingTrail[0] = alternative;
                returnPoint = 0;
                return;
            }
        }

        private static readonly float[] BoardingOffsets = { 0f, -.18f, .18f };

        private void ResetReturnProgress()
        {
            returnStall = 0f;
            remainingOnFoot = float.PositiveInfinity;
        }

        private bool CanWalkDirect(Vector3 from, Vector3 to) => motor.CanWalkDirect(from, to);
        private bool Walk(Vector3 target, float dt, bool stopAtTarget) => motor.Walk(target, dt, stopAtTarget);
        private bool Free(Vector3 feet) => motor.Free(feet);
        private static bool FindFloor(Vector3 point, out Vector3 feet) => ServiceFootMovement.FindFloor(point, out feet);

        private void ReleaseAttendant()
        {
            if (attendant != null) attendant.Release(this);
            attendant = null;
        }

        internal void Board()
        {
            phase = Phase.Seated;
            Completed = !Aborted;
            ReleaseAttendant();
            if (door != null && doorAngle != 0f)
            {
                door.localRotation = closedDoor;
                doorAngle = 0f;
            }
            // Al salir de Play o al reciclar el auto, Unity puede haber detenido ya el controlador.
            if (CanAnimate) animator.SetBool(Browse, false);
            if (walking != null) walking.SetActive(false);
            if (seated != null) seated.SetActive(true);
        }
    }
}
