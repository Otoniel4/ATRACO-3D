using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Vehicles;

namespace Alarma.City.Playtest
{
    // Robar un auto y manejarlo (E sobre el auto). Pasos, como se sube una persona real y como en los juegos de mundo abierto:
    // si no está junto a la puerta del conductor camina hasta ella rodeando el auto (corre si está lejos), se para ahí, toma la manija y abre; si hay conductor lo agarra de la ropa y lo saca (el
    // conductor huye y llama a la policía); entra agachándose bajo el techo y girando hacia el frente, cierra la puerta y
    // maneja (W/S, A/D, Espacio). Con E, casi detenido, abre, sale y cierra. Mientras tanto no usa objetos.
    // Solo ordena los pasos: dice en cuál está (ICarRidePose) para que CarRideAnimator ponga el clip de cuerpo entero,
    // ReviewCarPose ajusta manos, cadera y piernas al auto, el auto lo mueve DrivableCar y la cámara se aleja sola.
    public sealed class ReviewCarjack : MonoBehaviour, ICarUser, ICarRidePose
    {
        // Entrar es rápido (bajo fuego no puede tardar): acomodarse, abrir, subir y cerrar suman ~1,4 s.
        private const float ApproachSeconds = .12f, OpenSeconds = .35f, PullSeconds = .9f, EnterSeconds = .6f, CloseSeconds = .3f;
        private const float ExitOpenSeconds = .5f, ExitSeconds = .9f, ExitCloseSeconds = .6f, ExitSpeed = 2f;
        // Rodear el auto: distancia a la carrocería, a qué distancia corre y cuánto espera como máximo antes de acomodarse.
        private const float WalkMargin = .6f, RunDistance = 3.5f, WalkLimit = 6f, RunningSpeed = 2.4f;
        private enum Step { None, Approach, Open, Pull, Enter, Close, Drive, ExitOpen, Exit, ExitClose }
        [SerializeField] private ReviewInput input;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private ReviewCarPose pose;
        [SerializeField] private ReviewReachLean lean;
        [SerializeField] private ReviewCamera view;
        [SerializeField, Tooltip("Se apagan mientras está con un auto (objetos, inventario, tecla E sobre objetos).")] private Behaviour[] busy;
        private DrivableCar car;
        private Step step;
        private float time;
        private Vector3 from;
        private Quaternion fromRotation;
        private readonly List<Vector3> route = new List<Vector3>();
        private int leg;
        private bool atDoor, running;
        private float closest, stuckFor;
        private const float StuckSeconds = 3f, AlignReach = .6f;

        public CarRidePose RidePose => step switch
        {
            Step.Open or Step.Pull or Step.ExitClose => CarRidePose.Door,
            Step.Enter => CarRidePose.GetIn,
            Step.Close or Step.Drive or Step.ExitOpen => CarRidePose.Drive,
            Step.Exit => CarRidePose.GetOut,
            _ => CarRidePose.None,
        };
        // Por dónde va el clip. El de la puerta (AbrirPuerta) estira la mano hasta ~0,45 y la recoge después: al abrir
        // llega estirada, al tironear la sostiene y al cerrar desde afuera hace el gesto completo.
        public float RideProgress => step switch
        {
            Step.Open => Mathf.Clamp01(time / OpenSeconds) * .45f,
            Step.Pull => .45f + Mathf.Clamp01(time / PullSeconds) * .15f,
            Step.ExitClose => .2f + Mathf.Clamp01(time / ExitCloseSeconds) * .6f,
            Step.Enter => Mathf.Clamp01(time / EnterSeconds),
            Step.Exit => Mathf.Clamp01(time / ExitSeconds),
            _ => 0f,
        };

        public bool CanEnter => step == Step.None && motor != null && !motor.Blocked && !motor.Seated && motor.HasGroundContact;

        public void Configure(ReviewInput controls, ReviewPlayerMotor movement, ReviewCarPose body, ReviewReachLean bend,
            ReviewCamera camera, Behaviour[] whileInCar)
        {
            input = controls; motor = movement; pose = body; lean = bend; view = camera; busy = whileInCar;
        }

        public void Enter(DrivableCar vehicle)
        {
            if (!CanEnter || vehicle == null) return;
            car = vehicle;
            car.Claim(); // el auto frena en seco y deja de seguir su carril
            // Pegado a la carrocería, el auto empujaba la cámara dentro de la cabeza (el jugador parecía invisible).
            view.Ignored = car.transform;
            SetBusy(true);
            motor.HoldStill = true;
            PlanRoute();
            Go(Step.Approach);
        }

        private void Update()
        {
            if (step == Step.None) return;
            bool needsSeat = step >= Step.Close && step <= Step.Exit;
            if (car == null || !car.isActiveAndEnabled || motor.Blocked || (needsSeat && !motor.Seated)) { Abort(); return; }
            time += Time.deltaTime;
            switch (step)
            {
                case Step.Approach: Approach(); break;
                case Step.Open: Open(time / OpenSeconds); break;
                case Step.Pull: Pull(time / PullSeconds); break;
                case Step.Enter: GetIn(time / EnterSeconds); break;
                case Step.Close: Close(time / CloseSeconds); break;
                case Step.Drive:
                    SitAt();
                    pose.Seat(car, 1f, 1f);
                    if (input.InteractPressed && Mathf.Abs(car.Speed) < ExitSpeed) { car.Release(); Go(Step.ExitOpen); }
                    break;
                case Step.ExitOpen: ExitOpen(time / ExitOpenSeconds); break;
                case Step.Exit: GetOut(time / ExitSeconds); break;
                case Step.ExitClose: ExitClose(time / ExitCloseSeconds); break;
            }
        }

        // Camino a pie hasta la puerta del conductor sin atravesar el auto: si está del otro lado o delante/detrás, pasa
        // por las esquinas de la carrocería (con WalkMargin de espacio) del extremo más cercano.
        private void PlanRoute()
        {
            route.Clear();
            leg = 0;
            atDoor = false;
            closest = float.PositiveInfinity;
            stuckFor = 0f;
            Bounds body = car.BodyLocal;
            Vector3 local = car.transform.InverseTransformPoint(transform.position);
            float side = car.transform.InverseTransformDirection(car.Outward).x; // -1 o 1: lado de la puerta
            float x = local.x - body.center.x, halfX = body.extents.x, cornerX = halfX + WalkMargin;
            bool doorSide = x * side > halfX;
            if (!doorSide)
            {
                float z = local.z >= body.center.z ? body.center.z + body.extents.z + WalkMargin : body.center.z - body.extents.z - WalkMargin;
                if (-x * side > halfX) route.Add(Corner(body.center.x - side * cornerX, z)); // del otro lado: primero su esquina
                route.Add(Corner(body.center.x + side * cornerX, z));
            }
            route.Add(car.StandPoint);
            float length = 0f;
            Vector3 last = transform.position;
            foreach (var point in route) { length += Vector3.Distance(last, point); last = point; }
            // Corre si la puerta queda lejos o si ya venía corriendo cuando presionó E (roba sin frenar).
            running = length > RunDistance || motor.Speed > RunningSpeed;
        }

        private Vector3 Corner(float x, float z)
        {
            Vector3 point = car.transform.TransformPoint(new Vector3(x, 0f, z));
            point.y = transform.position.y;
            return point;
        }

        // Camina tramo por tramo; en la puerta se acomoda de frente a ella y, un momento después, la abre.
        private void Approach()
        {
            if (!atDoor)
            {
                Vector3 gap = route[leg] - transform.position;
                gap.y = 0f;
                bool last = leg == route.Count - 1;
                // Algo tapa el camino (una pared, la persiana cerrada del garaje): no avanza y desiste, sin aparecer
                // del otro lado. Solo se acomoda solo si ya está a un paso de la puerta.
                float left = gap.magnitude;
                if (left < closest - .05f) { closest = left; stuckFor = 0f; }
                else stuckFor += Time.deltaTime;
                if ((stuckFor > StuckSeconds || time >= WalkLimit) && left > AlignReach) { Abort(); return; }
                if (left < (last ? .2f : .35f) && !last) { leg++; closest = float.PositiveInfinity; stuckFor = 0f; }
                // Corriendo sigue corriendo hasta un paso antes de la puerta; ahí frena caminando.
                else if (gap.magnitude >= .2f && time < WalkLimit) motor.Guide(route[leg], running && (!last || gap.magnitude > 1.2f));
                else
                {
                    // Llegó (o algo lo trabó): se acomoda en el lugar exacto mirando la puerta.
                    atDoor = true;
                    time = 0f;
                    motor.AlignTo(new Pose(car.StandPoint, Facing(-car.Outward)));
                }
                return;
            }
            if (time >= ApproachSeconds) Go(Step.Open);
        }

        // Toma la manija y tira: la puerta empieza a moverse cuando la mano ya llegó.
        private void Open(float k)
        {
            car.SetDoor(Ease(.25f, 1f, k));
            Vector3 handle = car.DoorHandle;
            pose.Reach(HandToward(handle), handle, Bell(k, .05f, .95f));
            lean.Request(.25f);
            if (k >= 1f) Go(car.HasDriver ? Step.Pull : Step.Enter);
        }

        // Se mete a buscar al conductor, lo agarra con las dos manos del pecho y tira hacia atrás dando un paso.
        private void Pull(float k)
        {
            Vector3 grab = car.Occupant.GrabPoint, across = transform.right * .11f;
            float hold = Bell(k, .05f, .85f);
            pose.Reach(true, grab + across, hold);
            pose.Reach(false, grab - across, hold);
            lean.Request(Mathf.Lerp(.75f, .1f, Ease(.2f, .75f, k)));
            if (k >= 1f) Go(Step.Enter);
        }

        // Del piso al asiento: primero el umbral (agachado bajo el techo) y después se deja caer en el asiento girando al frente.
        private void GetIn(float k)
        {
            Vector3 seat = car.SeatFloor, sill = seat + car.Outward * .5f;
            sill.y = Mathf.Lerp(from.y, seat.y, .6f);
            Vector3 position = k < .45f ? Vector3.Lerp(from, sill, Ease(0f, .45f, k)) : Vector3.Lerp(sill, seat, Ease(.45f, 1f, k));
            transform.SetPositionAndRotation(position, Quaternion.Slerp(fromRotation, car.transform.rotation, Ease(.15f, .7f, k)));
            pose.Seat(car, Ease(.25f, 1f, k), Ease(.75f, 1f, k));
            lean.Request(Mathf.Sin(Ease(0f, .85f, k) * Mathf.PI) * .55f);
            if (k >= 1f) Go(Step.Close);
        }

        // Ya sentado, estira la mano de la puerta, la toma y la cierra; después toma el volante.
        private void Close(float k)
        {
            SitAt();
            pose.Seat(car, 1f, 1f);
            Vector3 handle = car.DoorHandle - car.Outward * .08f; // la manija de adentro
            pose.Reach(HandToward(handle), handle, Bell(k, .05f, .9f));
            lean.Request(.2f * Bell(k, .05f, .9f));
            car.SetDoor(1f - Ease(.3f, 1f, k));
            if (k < 1f) return;
            car.TakeControl(input);
            view.Vehicle = car.transform;
            FeelCrashes(car.GetComponent<CarCrash>());
            Go(Step.Drive);
        }

        // Al manejar, cada choque sacude la cámara según la fuerza y el lado del golpe.
        private CarCrash felt;
        private void FeelCrashes(CarCrash crashes)
        {
            if (felt != null) felt.Crashed -= OnCrash;
            felt = crashes;
            if (felt != null) felt.Crashed += OnCrash;
        }

        private void OnCrash(Vector3 point, float impact)
        {
            if (view == null || felt == null) return;
            float side = Vector3.Dot(point - felt.transform.position, felt.transform.right);
            view.Jolt(impact / 12f, side > 0f ? 1f : -1f);
        }

        private void ExitOpen(float k)
        {
            SitAt();
            pose.Seat(car, 1f, 1f);
            Vector3 handle = car.DoorHandle - car.Outward * .08f;
            pose.Reach(HandToward(handle), handle, Bell(k, .05f, .95f));
            car.SetDoor(Ease(.3f, 1f, k));
            if (k >= 1f) Go(Step.Exit);
        }

        // Del asiento al piso: gira hacia la puerta, saca el cuerpo agachado y se para afuera.
        private void GetOut(float k)
        {
            Vector3 seat = car.SeatFloor, stand = car.StandPoint, sill = seat + car.Outward * .5f;
            sill.y = Mathf.Lerp(seat.y, stand.y, .4f);
            Vector3 position = k < .55f ? Vector3.Lerp(seat, sill, Ease(0f, .55f, k)) : Vector3.Lerp(sill, stand, Ease(.55f, 1f, k));
            Quaternion outward = Facing(car.Outward);
            transform.SetPositionAndRotation(position, Quaternion.Slerp(car.transform.rotation, outward, Ease(0f, .6f, k)));
            pose.Seat(car, 1f - Ease(.1f, .9f, k), 1f - Ease(0f, .25f, k));
            lean.Request(Mathf.Sin(Ease(.1f, 1f, k) * Mathf.PI) * .5f);
            if (k < 1f) return;
            motor.Stand(stand, outward);
            view.Vehicle = null;
            FeelCrashes(null);
            motor.AlignTo(new Pose(stand, Facing(-car.Outward)));
            Go(Step.ExitClose);
        }

        // Se da vuelta y empuja la puerta hasta cerrarla.
        private void ExitClose(float k)
        {
            Vector3 handle = car.DoorHandle;
            pose.Reach(HandToward(handle), handle, Bell(k, .2f, .95f));
            car.SetDoor(1f - Ease(.4f, 1f, k));
            if (k >= 1f) Finish();
        }

        private void Go(Step next)
        {
            step = next;
            time = 0f;
            if (next == Step.Pull)
            {
                // Cae a un costado del ladrón, un poco hacia atrás del auto.
                Vector3 landing = car.StandPoint + car.Outward * .55f - car.transform.forward * .9f;
                car.Occupant.PullOut(landing, gameObject, PullSeconds * .8f);
                // Da un paso atrás mientras lo saca.
                motor.AlignTo(new Pose(car.StandPoint + car.Outward * .4f, transform.rotation));
            }
            else if (next == Step.Enter)
            {
                motor.Sit();
                from = transform.position;
                fromRotation = transform.rotation;
            }
        }

        private void SitAt() => transform.SetPositionAndRotation(car.SeatFloor, car.transform.rotation);

        private void Finish()
        {
            if (view != null) view.Ignored = null;
            motor.HoldStill = false;
            SetBusy(false);
            step = Step.None;
            car = null;
        }

        // Algo lo cortó (derribado, el auto volvió a la reserva, un viaje por el mapa): queda de pie junto al auto.
        private void Abort()
        {
            if (view != null) view.Vehicle = null;
            FeelCrashes(null);
            if (car != null)
            {
                car.Release();
                car.SetDoor(0f);
            }
            if (motor.Seated)
            {
                Vector3 spot = car != null && car.isActiveAndEnabled ? car.StandPoint : transform.position;
                motor.Stand(spot, Facing(transform.forward));
            }
            Finish();
        }

        private void SetBusy(bool inCar)
        {
            if (busy == null) return;
            foreach (var behaviour in busy) if (behaviour != null) behaviour.enabled = !inCar;
        }

        private void OnDisable() { if (step != Step.None) Abort(); }

        private bool HandToward(Vector3 point) => Vector3.Dot(point - transform.position, transform.right) > 0f;

        private static Quaternion Facing(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > .0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
        }

        private static float Ease(float a, float b, float k) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, k));

        // Sube al empezar el tramo y baja al terminarlo (peso de una mano que va y vuelve).
        private static float Bell(float k, float start, float end) => Ease(start, start + .15f, k) * (1f - Ease(end - .15f, end, k));
    }
}
