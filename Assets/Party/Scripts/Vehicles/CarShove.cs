using UnityEngine;

namespace Alarma.Vehicles
{
    // Empujón de un auto que no maneja la física (tráfico o estacionado, Rigidbody cinemático): al chocarlo, sale
    // deslizando y girando, frena por el roce de las cubiertas y su conductor automático retoma el carril después. Si en
    // el camino toca a otro auto, le pasa parte del golpe (choque en cadena). No se mete en paredes: frena antes.
    // Sin daño: solo el movimiento del choque.
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CarShove : MonoBehaviour
    {
        private const float Friction = 6.5f, SpinFriction = 260f, MaxSpeed = 14f, MaxSpin = 220f, Recover = .9f;
        private const int Ignored = (1 << 29) | (1 << 30) | (1 << 31); // personas, jugador y capa de ayudas
        private Rigidbody body;
        private IVehicleStun driver;
        private Transform source;
        private Vector3 velocity;
        private float spin;

        // Lo mueve otro sistema (una patrulla embistiendo): los choques no lo empujan mientras tanto.
        public bool Frozen { get; set; }
        public bool CanMove => !Frozen && body != null && body.isKinematic;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            driver = GetComponent<IVehicleStun>();
            enabled = false;
        }

        // velocity: m/s que recibe en el plano; spin: grados por segundo; from: quien lo chocó (no lo frena).
        public void Shove(Vector3 kick, float spinKick, Transform from)
        {
            if (!CanMove) return;
            kick.y = 0f;
            velocity = Vector3.ClampMagnitude(velocity + kick, MaxSpeed);
            spin = Mathf.Clamp(spin + spinKick, -MaxSpin, MaxSpin);
            source = from;
            enabled = true;
            Stun();
        }

        // Empuje sostenido (otro auto lo va empujando con el motor): avanza al menos a «push» m/s en esa dirección.
        public void Push(Vector3 push, Transform from)
        {
            if (!CanMove) return;
            push.y = 0f;
            float wanted = push.magnitude;
            if (wanted < .01f) return;
            Vector3 direction = push / wanted;
            float along = Vector3.Dot(velocity, direction);
            if (along < wanted) velocity += direction * (wanted - along);
            source = from;
            enabled = true;
            Stun();
        }

        private void Stun() => driver?.Stun(velocity.magnitude / Friction + Mathf.Abs(spin) / SpinFriction * .5f + Recover,
            Vector3.Dot(velocity, transform.forward));

        private void FixedUpdate()
        {
            if (!CanMove) { Stop(); return; }
            float dt = Time.fixedDeltaTime;
            Vector3 step = velocity * dt;
            if (step.sqrMagnitude > 1e-6f && Blocked(step)) step = Vector3.zero;
            body.MovePosition(body.position + step);
            body.MoveRotation(Quaternion.Euler(0f, spin * dt, 0f) * body.rotation);
            velocity = Vector3.MoveTowards(velocity, Vector3.zero, Friction * dt);
            spin = Mathf.MoveTowards(spin, 0f, SpinFriction * dt);
            if (velocity.sqrMagnitude < .01f && Mathf.Abs(spin) < 1f) Stop();
            else driver?.Stun(Recover, Vector3.Dot(velocity, transform.forward));
        }

        // Pared, poste u otro auto en el camino: contra lo fijo frena en seco; a otro auto le pasa la mitad del golpe.
        private bool Blocked(Vector3 step)
        {
            float distance = step.magnitude;
            foreach (var hit in body.SweepTestAll(step / distance, distance + .05f, QueryTriggerInteraction.Ignore))
            {
                Transform other = hit.collider.transform;
                if ((1 << hit.collider.gameObject.layer & Ignored) != 0 || other.IsChildOf(transform)
                    || source != null && other.IsChildOf(source)) continue;
                var next = hit.collider.GetComponentInParent<CarShove>();
                if (next != null && next != this && next.CanMove) next.Shove(velocity * .55f, 0f, transform);
                velocity *= next != null ? .35f : 0f;
                spin *= .5f;
                return true;
            }
            return false;
        }

        private void Stop()
        {
            velocity = Vector3.zero;
            spin = 0f;
            source = null;
            enabled = false;
        }

        private void OnDisable() { velocity = Vector3.zero; spin = 0f; }
    }
}
