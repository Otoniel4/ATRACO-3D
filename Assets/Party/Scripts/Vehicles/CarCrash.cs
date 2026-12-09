using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Vehicles
{
    // Choque del auto que maneja un jugador. La física sola trata al auto del tráfico (cinemático) como un muro de masa
    // infinita: el jugador se clavaría en seco. Aquí se reparte el golpe como entre dos autos de peso parecido: el otro
    // sale empujado y girando según dónde recibió el golpe (CarShove) y el del jugador conserva parte de su velocidad.
    // Contra paredes y postes no se toca nada. Siempre suena el choque, más fuerte cuanto más rápido. Sin daño.
    [RequireComponent(typeof(DrivableCar), typeof(Rigidbody))]
    public sealed class CarCrash : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("m/s de acercamiento para que cuente como choque.")] private float minImpact = 2f;
        [SerializeField, Range(0f, 1f), Tooltip("Parte de la velocidad de choque que se lleva el otro auto.")] private float transfer = .55f;
        [SerializeField, Min(0f), Tooltip("Grados por segundo de giro por cada m/s y metro de distancia al centro.")] private float spinPerMeter = 9f;
        [SerializeField, Min(0f)] private float repeatSeconds = .3f;
        [SerializeField, Min(0f), Tooltip("m/s a los que empuja con el motor a un auto detenido que tiene pegado.")] private float pushSpeed = 3.5f;
        private Rigidbody body;
        private DrivableCar car;
        private Vector3 lastVelocity;
        private float lastCrash = -10f;

        // Lo avisa cada choque fuerte (punto, m/s de impacto): la cámara puede sacudirse.
        public event System.Action<Vector3, float> Crashed;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            car = GetComponent<DrivableCar>();
        }

        // Pegado a otro auto y acelerando hacia él: lo va empujando despacio en vez de quedar trabado como contra un muro.
        private void OnCollisionStay(Collision collision)
        {
            if (body.isKinematic || car.Controls == null || Mathf.Abs(car.Controls.Throttle) < .2f) return;
            var other = collision.collider.GetComponentInParent<CarShove>();
            if (other == null || !other.CanMove) return;
            Vector3 heading = transform.forward * Mathf.Sign(car.Controls.Throttle);
            Vector3 toward = Vector3.ProjectOnPlane(other.transform.position - transform.position, Vector3.up).normalized;
            if (Vector3.Dot(heading, toward) < .3f) return;
            other.Push(toward * (pushSpeed * Mathf.Abs(car.Controls.Throttle)), transform);
        }

        // Antes del paso de física: la velocidad que traía al chocar.
        private void FixedUpdate() { if (!body.isKinematic) lastVelocity = body.linearVelocity; }

        // Un golpe que no sale del propio choque (una patrulla que embiste de costado): suena y sacude igual.
        public void Struck(Vector3 point, float impact)
        {
            lastCrash = Time.time;
            GameSounds.Play(SoundCue.Crash, point, Mathf.Clamp(.25f + impact / 14f, .25f, 1f));
            Crashed?.Invoke(point, impact);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (body.isKinematic || Time.time - lastCrash < repeatSeconds || collision.contactCount == 0) return;
            var contact = collision.GetContact(0);
            Vector3 normal = Vector3.ProjectOnPlane(contact.normal, Vector3.up);
            if (normal.sqrMagnitude < .01f) return; // piso o techo
            normal.Normalize();
            if (Vector3.Dot(normal, collision.collider.bounds.center - body.worldCenterOfMass) < 0f) normal = -normal;
            float impact = Vector3.Dot(lastVelocity, normal);
            if (impact < minImpact) return;
            lastCrash = Time.time;
            GameSounds.Play(SoundCue.Crash, contact.point, Mathf.Clamp(.25f + impact / 14f, .25f, 1f));
            Crashed?.Invoke(contact.point, impact);

            var other = collision.collider.GetComponentInParent<CarShove>();
            if (other == null || !other.CanMove) return;
            // El otro recibe el empuje en la dirección del golpe y algo del roce lateral; gira si no le dieron al centro.
            Vector3 slide = lastVelocity - normal * impact;
            Vector3 kick = normal * (impact * transfer) + slide * .15f;
            Vector3 lever = contact.point - other.transform.position;
            float spin = Vector3.Cross(lever, kick).y * spinPerMeter;
            other.Shove(kick, spin, transform);
            // El del jugador sigue con lo que no entregó (sin perder la altura que tenga).
            Vector3 kept = lastVelocity - normal * (impact * transfer);
            body.linearVelocity = new Vector3(kept.x, body.linearVelocity.y, kept.z);
        }
    }
}
