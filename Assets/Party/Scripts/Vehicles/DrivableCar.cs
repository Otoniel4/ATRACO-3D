using System;
using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Vehicles
{
    // Auto que un jugador puede tomar. Mientras nadie lo maneja lo lleva su piloto automático (tráfico, cuerpo cinemático).
    // Al tomarlo pasa a física real: cuatro WheelCollider con tracción y dirección delanteras y freno de mano atrás, y las
    // ruedas visibles siguen a las físicas. También mueve la puerta del conductor y el volante. Es IInteractable: con E
    // ofrece «Robar auto» (o «Subir al auto» si está vacío) y se lo pasa a quien interactúa si es un ICarUser.
    // Al volver a la reserva del tráfico (OnDisable) deja todo como estaba.
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class DrivableCar : MonoBehaviour, IInteractable
    {
        private const float StealSpeed = 1.5f, DoorOpenAngle = 62f, WheelTurnPerDegree = 3f;
        // Solo junto a la puerta del conductor aparece «E»: de atrás o del otro lado no hay que rodear el auto.
        private const float DoorReach = 1.7f;
        [SerializeField] private CarDrivingSettings settings;
        [SerializeField] private Transform[] wheels = Array.Empty<Transform>();
        [SerializeField] private float wheelRadius = .34f;
        [SerializeField] private Transform seat, steeringGrip, steeringWheel, door, doorAccess;
        [SerializeField] private Renderer cabinFloor;
        [SerializeField, Tooltip("Acompañante: se baja de la vista mientras un jugador maneja.")] private GameObject passenger;
        private Rigidbody body;
        private BoxCollider box;
        private IVehicleAutopilot autopilot;
        private ICarOccupant occupant;
        private ICarControls controls;
        private WheelCollider[] colliders;
        private Quaternion[] wheelRest;
        private Vector3[] wheelHome;
        private bool[] front;
        private Vector3 boxCenter, boxSize, handleLocal, steeringAxisLocal;
        private Quaternion doorClosed, steeringRest;
        private Vector3 doorAxis;
        private Bounds floorLocal;
        private float doorSide, steer, doorOpen;
        private bool physical, passengerShown;

        public Transform Seat => seat;
        public Transform SteeringGrip => steeringGrip;
        // Lo maneja un jugador ahora.
        public bool Driven => controls != null;
        // Lo tomó alguien (física real); sigue así aunque se baje, hasta volver a la reserva.
        public bool Taken => physical;
        public bool HasDriver => occupant != null && occupant.Present;
        public ICarOccupant Occupant => occupant;
        // Quien maneja ahora (null si nadie).
        public ICarControls Controls => controls;
        // Velocidad hacia adelante en m/s (negativa en reversa).
        public float Speed => physical ? Vector3.Dot(body.linearVelocity, transform.forward) : autopilot?.Speed ?? 0f;
        // Ángulo actual de las ruedas delanteras (grados, positivo a la derecha).
        public float SteerAngle => steer;
        // Giro del volante en grados alrededor de SteeringAxis (las manos lo siguen).
        public float WheelTurn => -steer * WheelTurnPerDegree;
        // Hacia afuera por la puerta del conductor.
        public Vector3 Outward => transform.right * doorSide;
        // Dónde se para quien abre la puerta (en el piso, junto al acceso).
        public Vector3 StandPoint
        {
            get
            {
                Vector3 point = doorAccess.position + Outward * .12f;
                point.y = transform.position.y;
                return point;
            }
        }
        // El piso de la cabina bajo el asiento: ahí va el jugador sentado (la cadera la acomoda la postura).
        public Vector3 SeatFloor
        {
            get
            {
                Vector3 local = transform.InverseTransformPoint(seat.position);
                local.y = floorLocal.max.y;
                return transform.TransformPoint(local);
            }
        }
        public Bounds FloorLocal => floorLocal;
        // Caja de la carrocería en el espacio del auto (para rodearlo a pie hasta la puerta).
        public Bounds BodyLocal => new Bounds(box.center, box.size);
        public Vector3 DoorHandle => door.TransformPoint(handleLocal);
        // Eje del volante (de la columna hacia el conductor).
        public Vector3 SteeringAxis => transform.TransformDirection(steeringAxisLocal);
        public float DoorOpen => doorOpen;

        public void Configure(CarDrivingSettings driving, Transform[] wheelTransforms, float radius, Transform driverSeat, Transform grip,
            Transform wheel, Transform driverDoor, Transform access, Renderer floor, GameObject rider)
        {
            settings = driving; wheels = wheelTransforms; wheelRadius = radius; seat = driverSeat; steeringGrip = grip;
            steeringWheel = wheel; door = driverDoor; doorAccess = access; cabinFloor = floor; passenger = rider;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            box = GetComponent<BoxCollider>();
            autopilot = GetComponent<IVehicleAutopilot>();
            occupant = GetComponent<ICarOccupant>();
            wheelRest = new Quaternion[wheels.Length];
            wheelHome = new Vector3[wheels.Length];
            front = new bool[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                wheelRest[i] = Quaternion.Inverse(transform.rotation) * wheels[i].rotation;
                wheelHome[i] = wheels[i].localPosition;
                front[i] = transform.InverseTransformPoint(wheels[i].position).z > 0f;
            }
            doorClosed = door.localRotation;
            doorAxis = door.InverseTransformDirection(transform.up);
            doorSide = Mathf.Sign(transform.InverseTransformPoint(doorAccess.position).x - box.center.x);
            floorLocal = LocalBounds(cabinFloor);
            // Manija: borde trasero de la puerta, del lado de afuera y un poco arriba de la mitad.
            Bounds panel = LocalBounds(door.GetComponentsInChildren<Renderer>(true));
            Vector3 handle = new Vector3(doorSide > 0f ? panel.max.x : panel.min.x, panel.center.y + .08f, panel.min.z + .1f);
            handleLocal = door.InverseTransformPoint(transform.TransformPoint(handle));
            Vector3 chest = transform.InverseTransformPoint(seat.position) + Vector3.up * .55f;
            steeringAxisLocal = (chest - transform.InverseTransformPoint(steeringGrip.position)).normalized;
            if (steeringWheel != null) steeringRest = steeringWheel.localRotation;
        }

        // ---- IInteractable ----

        public string PromptFor(GameObject interactor)
        {
            if (Driven || interactor.GetComponent<ICarUser>() == null) return "";
            // En marcha no se lo puede abrir: el mensaje dice cómo hacerlo frenar.
            if (HasDriver && Mathf.Abs(Speed) >= StealSpeed) return "Párate delante para que frene";
            if (!AtDoor(interactor)) return "";
            if (HasDriver) return "Robar auto";
            // Estacionado y libre (sin piloto automático) o ya tomado: se entra con E.
            return physical || autopilot == null ? "Entrar al auto" : "";
        }

        public float InteractionDuration => 0f;

        public bool CanInteract(GameObject interactor)
            => Mathf.Abs(Speed) < StealSpeed && AtDoor(interactor) && interactor.TryGetComponent(out ICarUser user) && user.CanEnter;

        // Está parado junto a la puerta del conductor (por fuera, a menos de DoorReach del lugar donde se abre).
        private bool AtDoor(GameObject interactor)
        {
            Vector3 gap = interactor.transform.position - StandPoint;
            gap.y = 0f;
            return gap.sqrMagnitude < DoorReach * DoorReach;
        }

        public string Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return "";
            interactor.GetComponent<ICarUser>().Enter(this);
            return "";
        }

        public Vector3 PromptPoint => doorAccess.position + Vector3.up * 1.3f;

        // ---- Tomar y soltar ----

        // Lo frena en seco el piloto automático y pasa a física real, sin nadie al volante todavía (freno de mano).
        public void Claim()
        {
            if (physical) return;
            autopilot?.HandOver();
            // Un auto estacionado cuelga de su sector de ciudad, que se apaga lejos: al tomarlo pasa a la raíz de la escena.
            if (autopilot == null) transform.SetParent(null, true);
            physical = true;
            boxCenter = box.center;
            boxSize = box.size;
            // La caja deja de tocar el piso: el auto se apoya en las ruedas.
            float axle = transform.InverseTransformPoint(wheels[0].position).y;
            float top = boxCenter.y + boxSize.y * .5f, bottom = Mathf.Max(boxCenter.y - boxSize.y * .5f, axle);
            box.center = new Vector3(boxCenter.x, (top + bottom) * .5f, boxCenter.z);
            box.size = new Vector3(boxSize.x, top - bottom, boxSize.z);
            if (colliders == null) CreateWheels();
            foreach (var wheel in colliders) wheel.enabled = true;
            body.isKinematic = false;
            body.mass = settings.Mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            body.centerOfMass = new Vector3(boxCenter.x, axle * .6f, boxCenter.z); // bajo: no vuelca en las curvas
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            if (passenger != null)
            {
                passengerShown = passenger.activeSelf;
                passenger.SetActive(false);
            }
        }

        public void TakeControl(ICarControls driver)
        {
            Claim();
            controls = driver;
            Alarma.Core.Events.GameSounds.Loop(Alarma.Core.Events.SoundCue.Engine, transform, true);
        }

        // Se bajó el que manejaba: queda frenado con el freno de mano y se apaga el motor.
        public void Release()
        {
            controls = null;
            Alarma.Core.Events.GameSounds.Loop(Alarma.Core.Events.SoundCue.Engine, transform, false);
        }

        // 0 cerrada, 1 abierta del todo.
        public void SetDoor(float open)
        {
            doorOpen = Mathf.Clamp01(open);
            door.localRotation = doorClosed * Quaternion.AngleAxis(-doorSide * DoorOpenAngle * doorOpen, doorAxis);
        }

        private void CreateWheels()
        {
            colliders = new WheelCollider[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                var holder = new GameObject("Rueda física " + (i + 1));
                holder.layer = gameObject.layer;
                holder.transform.SetParent(transform, false);
                // En reposo la suspensión queda a la mitad: la rueda física coincide con la visible.
                holder.transform.localPosition = transform.InverseTransformPoint(wheels[i].position) + Vector3.up * settings.Suspension * .5f;
                var wheel = holder.AddComponent<WheelCollider>();
                wheel.radius = wheelRadius;
                wheel.mass = 20f;
                wheel.suspensionDistance = settings.Suspension;
                wheel.forceAppPointDistance = wheelRadius * .4f;
                wheel.suspensionSpring = new JointSpring { spring = settings.Spring, damper = settings.Damper, targetPosition = .5f };
                var sideways = wheel.sidewaysFriction;
                sideways.stiffness = settings.Grip;
                wheel.sidewaysFriction = sideways;
                var forward = wheel.forwardFriction;
                forward.stiffness = 1.3f;
                wheel.forwardFriction = forward;
                colliders[i] = wheel;
            }
        }

        // Sin vida (CarDamage): el motor se apaga y no acelera más hasta repararlo (al volver de la reserva).
        public bool Wrecked { get; private set; }
        public void Wreck() => Wrecked = true;
        public void Repair() => Wrecked = false;

        private void FixedUpdate()
        {
            if (!physical) return;
            float forward = Vector3.Dot(body.linearVelocity, transform.forward);
            float throttle = controls?.Throttle ?? 0f, steerInput = controls?.Steer ?? 0f;
            if (Wrecked) throttle = 0f; // motor muerto: rueda suelto (el freno de mano sigue)
            // El motor sube de tono con la velocidad y un poco al acelerar.
            if (controls != null) Alarma.Core.Events.GameSounds.Pitch(Alarma.Core.Events.SoundCue.Engine, transform,
                .7f + Mathf.Abs(forward) / Mathf.Max(1f, settings.MaxSpeed) * 1.3f + Mathf.Abs(throttle) * .15f);
            bool handbrake = controls == null || controls.Handbrake;
            float motor = 0f, brake = 0f;
            // W acelera; S frena y, casi detenido, retrocede (y al revés en reversa).
            if (controls == null) brake = settings.BrakeTorque;
            else if (throttle > .05f)
            {
                if (forward < -.6f) brake = settings.BrakeTorque * throttle;
                else if (forward < settings.MaxSpeed) motor = settings.MotorTorque * throttle;
            }
            else if (throttle < -.05f)
            {
                if (forward > .6f) brake = settings.BrakeTorque * -throttle;
                else if (forward > -settings.ReverseSpeed) motor = settings.MotorTorque * .6f * throttle;
            }
            else brake = settings.RollingBrake;
            // A más velocidad, menos ángulo: el auto no se cruza de golpe.
            float limit = Mathf.Lerp(settings.MaxSteer, settings.HighSpeedSteer, Mathf.InverseLerp(0f, settings.MaxSpeed, Mathf.Abs(forward)));
            steer = Mathf.MoveTowards(steer, steerInput * limit, settings.SteerRate * Time.fixedDeltaTime);
            for (int i = 0; i < colliders.Length; i++)
            {
                var wheel = colliders[i];
                if (front[i])
                {
                    wheel.steerAngle = steer;
                    wheel.motorTorque = motor;
                    wheel.brakeTorque = brake;
                }
                else
                {
                    wheel.motorTorque = 0f;
                    wheel.brakeTorque = handbrake ? settings.HandbrakeTorque : brake * .6f;
                }
            }
            body.AddForce(-transform.up * (settings.Downforce * forward * forward));
        }

        private void LateUpdate()
        {
            if (!physical) return;
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].GetWorldPose(out Vector3 position, out Quaternion rotation);
                wheels[i].SetPositionAndRotation(position, rotation * wheelRest[i]);
            }
            if (steeringWheel != null)
                steeringWheel.localRotation = Quaternion.AngleAxis(WheelTurn,
                    steeringWheel.parent.InverseTransformDirection(SteeringAxis)) * steeringRest;
        }

        // De vuelta a la reserva: cuerpo cinemático, caja y ruedas como antes y el piloto automático listo.
        private void OnDisable()
        {
            controls = null;
            Alarma.Core.Events.GameSounds.Loop(Alarma.Core.Events.SoundCue.Engine, transform, false);
            if (door != null) SetDoor(0f);
            if (!physical) return;
            physical = false;
            foreach (var wheel in colliders) wheel.enabled = false;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            box.center = boxCenter;
            box.size = boxSize;
            steer = 0f;
            for (int i = 0; i < wheels.Length; i++) wheels[i].localPosition = wheelHome[i];
            if (steeringWheel != null) steeringWheel.localRotation = steeringRest;
            if (passenger != null) passenger.SetActive(passengerShown);
            autopilot?.Resume();
        }

        // Límites de los renderers en el espacio del auto.
        private Bounds LocalBounds(params Renderer[] renderers)
        {
            var result = new Bounds(transform.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            foreach (var renderer in renderers)
            {
                Bounds world = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = world.center + Vector3.Scale(world.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    result.Encapsulate(transform.InverseTransformPoint(point));
                }
            }
            return result;
        }
    }
}
