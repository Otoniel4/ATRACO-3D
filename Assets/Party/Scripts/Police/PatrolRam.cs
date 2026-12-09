using Alarma.Vehicles;
using UnityEngine;

namespace Alarma.Police
{
    // Embestida de una patrulla (maniobra PIT) mientras el sospechoso maneja: deja su carril, se pone a la par por un
    // costado, cierra contra la parte trasera del auto para hacerlo girar, se aparta y vuelve a intentarlo. La mueve
    // este componente (Rigidbody cinemático: empuja al auto del jugador como un auto de verdad) y su conductor automático
    // queda en pausa (IVehicleStun). Termina si lo pierde (lejos, se trabó o pasó mucho rato) o si el sospechoso se
    // detiene: ahí la patrulla frena y los agentes bajan (PolicePatrolTransport).
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class PatrolRam : MonoBehaviour
    {
        private const float GiveUpMeters = 60f, MaxSeconds = 40f, StoppedSeconds = 2.5f, BlockedSeconds = 1.5f;
        private const float TopSpeed = 36f, Acceleration = 11f, Braking = 15f, TurnRate = 100f;
        private const float StrikeSeconds = 1.5f, Cooldown = 2.4f, Beside = 2.7f, Rear = 1.9f;
        private const float HitSpeed = 4.5f; // m/s de costado que recibe la cola del auto embestido
        private const int Ignored = (1 << 29) | (1 << 30) | (1 << 31); // personas, jugador y capa de ayudas
        private enum Phase { Idle, Close, Strike, Back }
        private readonly Collider[] touching = new Collider[8];
        private Rigidbody body;
        private BoxCollider box;
        private IVehicleStun driver;
        private CarShove shove;
        private Rigidbody target;
        private Phase phase;
        private float side, speed, until, startedAt, stoppedFor, blockedFor, height, force = 1f;

        public bool Active => phase != Phase.Idle;
        // Terminó la embestida: la patrulla debe detenerse donde está (lo lee el transporte una vez).
        public bool Finished { get; private set; }
        public int Hits { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            box = GetComponent<BoxCollider>();
            driver = GetComponent<IVehicleStun>();
            shove = GetComponent<CarShove>();
        }

        // «intensity»: con más estrellas el golpe es más fuerte y vuelve a intentarlo antes.
        public void Begin(Rigidbody suspectCar, float currentSpeed, float intensity = 1f)
        {
            if (Active || suspectCar == null || suspectCar.isKinematic) return;
            force = Mathf.Max(.5f, intensity);
            target = suspectCar;
            Finished = false;
            Hits = 0;
            speed = Mathf.Max(0f, currentSpeed);
            startedAt = Time.time;
            stoppedFor = blockedFor = 0f;
            height = body.position.y;
            // Ataca por el lado donde ya está.
            side = Vector3.Dot(body.position - target.position, target.transform.right) >= 0f ? 1f : -1f;
            Go(Phase.Close, 0f);
            if (shove != null) shove.Frozen = true;
            Debug.Log("[Patrulla] El sospechoso va manejando: sale del carril a embestirlo.", this);
        }

        public void End()
        {
            if (!Active) return;
            phase = Phase.Idle;
            target = null;
            Finished = true;
            if (shove != null) shove.Frozen = false;
        }

        // El transporte ya detuvo la patrulla.
        public void Acknowledge() => Finished = false;

        private void Go(Phase next, float seconds) { phase = next; until = Time.time + seconds; }

        // Vuelve a la reserva (se desactiva el auto): sin embestida ni aviso pendiente para el próximo viaje.
        private void OnDisable()
        {
            End();
            Finished = false;
        }

        private void FixedUpdate()
        {
            if (!Active) return;
            if (target == null || target.isKinematic || !target.gameObject.activeInHierarchy) { End(); return; }
            float dt = Time.fixedDeltaTime;
            Vector3 forward = Flat(target.transform.forward), right = new Vector3(forward.z, 0f, -forward.x);
            float suspectSpeed = Vector3.Dot(target.linearVelocity, forward);
            Vector3 gap = Flat(target.position - body.position, false);
            stoppedFor = Mathf.Abs(suspectSpeed) < 2f ? stoppedFor + dt : 0f;
            if (gap.magnitude > GiveUpMeters || Time.time - startedAt > MaxSeconds || stoppedFor > StoppedSeconds)
            {
                Debug.Log($"[Patrulla] Termina la embestida ({Hits} golpes): {(stoppedFor > StoppedSeconds ? "el sospechoso se detuvo" : "lo perdió")}.", this);
                End();
                return;
            }

            Vector3 aim;
            float want;
            switch (phase)
            {
                case Phase.Close:
                    // A la par, un poco atrás, por su costado.
                    aim = target.position - forward * 1.2f + right * (side * Beside);
                    want = Mathf.Clamp(suspectSpeed + Vector3.Dot(aim - body.position, forward) * 1.2f, 3f, TopSpeed);
                    if (Flat(aim - body.position, false).magnitude < 1.8f && suspectSpeed > 5f) Go(Phase.Strike, StrikeSeconds);
                    break;
                case Phase.Strike:
                    // Cierra contra la cola: el golpe de costado detrás del eje trasero lo hace girar.
                    aim = target.position - forward * Rear;
                    want = suspectSpeed + 2.5f;
                    if (Touching()) Hit(forward, right);
                    else if (Time.time > until) Go(Phase.Back, Cooldown * .6f);
                    break;
                default:
                    // Se aparta atrás y al costado antes de intentarlo otra vez.
                    aim = target.position - forward * 6f + right * (side * 3.2f);
                    want = Mathf.Clamp(suspectSpeed - 1.5f, 2f, TopSpeed);
                    if (Time.time > until) Go(Phase.Close, 0f);
                    break;
            }
            Drive(aim, want, dt);
        }

        private void Hit(Vector3 forward, Vector3 right)
        {
            Vector3 tail = target.worldCenterOfMass - forward * Rear;
            target.AddForceAtPosition(-right * (side * HitSpeed * force * target.mass), tail, ForceMode.Impulse);
            target.GetComponent<CarCrash>()?.Struck(tail, HitSpeed * force * 2.5f);
            Hits++;
            Go(Phase.Back, Cooldown / force);
        }

        private bool Touching()
        {
            Vector3 center = transform.TransformPoint(box.center);
            int count = Physics.OverlapBoxNonAlloc(center, box.size * .5f + new Vector3(.3f, 0f, .2f), touching, transform.rotation,
                1 << target.gameObject.layer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (touching[i].transform.IsChildOf(target.transform)) return true;
            return false;
        }

        // Maneja como un auto: no gira en el lugar (el giro crece con la velocidad) y frena contra lo fijo.
        private void Drive(Vector3 aim, float want, float dt)
        {
            Vector3 toward = Flat(aim - body.position, false);
            float angle = Vector3.SignedAngle(Flat(transform.forward), toward, Vector3.up);
            if (Mathf.Abs(angle) > 100f) want = Mathf.Min(want, 6f); // quedó atrás: baja la velocidad para dar la vuelta
            speed = Mathf.MoveTowards(speed, want, (want > speed ? Acceleration : Braking) * dt);
            float turnLimit = TurnRate * Mathf.Clamp01(speed / 5f) * dt;
            Quaternion rotation = Quaternion.Euler(0f, Mathf.Clamp(angle, -turnLimit, turnLimit), 0f) * body.rotation;
            Vector3 step = rotation * Vector3.forward * (speed * dt);
            if (step.sqrMagnitude > 1e-6f && Blocked(step))
            {
                step = Vector3.zero;
                speed = Mathf.Min(speed, 2f);
                blockedFor += dt;
                if (blockedFor > BlockedSeconds) { Debug.Log("[Patrulla] Se trabó embistiendo.", this); End(); return; }
            }
            else blockedFor = 0f;
            Vector3 next = body.position + step;
            next.y = height;
            body.MovePosition(next);
            body.MoveRotation(rotation);
            driver?.Stun(.3f, speed);
        }

        // Paredes y postes la frenan; otro auto del tráfico sale empujado y ella pierde algo de velocidad.
        private bool Blocked(Vector3 step)
        {
            float distance = step.magnitude;
            foreach (var hit in body.SweepTestAll(step / distance, distance + .1f, QueryTriggerInteraction.Ignore))
            {
                Transform other = hit.collider.transform;
                if ((1 << hit.collider.gameObject.layer & Ignored) != 0 || other.IsChildOf(transform) || other.IsChildOf(target.transform)) continue;
                var car = hit.collider.GetComponentInParent<CarShove>();
                if (car != null && car.CanMove)
                {
                    car.Shove(step / Time.fixedDeltaTime * .6f, 0f, transform);
                    speed *= .6f;
                    continue;
                }
                return true;
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v, bool normalize = true)
        {
            v.y = 0f;
            return normalize ? v.normalized : v;
        }
    }
}
