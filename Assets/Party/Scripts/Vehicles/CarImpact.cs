using System.Collections.Generic;
using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Vehicles
{
    // Atropello: mientras un jugador maneja (o una IA en pánico, IRecklessDriver), las personas que toca la carrocería
    // reciben daño según la velocidad del auto en el pecho (IDamageable). Rápido mata; si sobrevive, el golpe lo derriba
    // igual (IStrikeable con fuerza de nocaut): policías y guardias caen al suelo y el jugador sale despedido.
    // Revisa la caja de la carrocería en vez de esperar choques físicos: no depende de la matriz de capas y el auto no se
    // frena contra una persona como contra un muro.
    [RequireComponent(typeof(DrivableCar), typeof(BoxCollider))]
    public sealed class CarImpact : MonoBehaviour
    {
        public const int PeopleLayer = 29, PlayerLayer = 30;
        [SerializeField, Min(0f), Tooltip("Velocidad mínima (m/s) para que el golpe cuente.")] private float minSpeed = 2.5f;
        [SerializeField, Min(0f), Tooltip("Daño por cada m/s sobre la velocidad mínima: a 15 km/h unos 55 de vida, a 30 km/h unos 165 (mata a un policía).")] private float damagePerSpeed = 26f;
        [SerializeField, Min(0f), Tooltip("Segundos antes de que la misma persona pueda recibir otro golpe.")] private float repeatSeconds = 1.5f;
        private readonly Collider[] touching = new Collider[16];
        private readonly Dictionary<IDamageable, float> lastHit = new();
        private DrivableCar car;
        private IRecklessDriver autopilot;
        private BoxCollider box;

        private void Awake()
        {
            car = GetComponent<DrivableCar>();
            box = GetComponent<BoxCollider>();
            autopilot = GetComponent<IRecklessDriver>();
        }

        private void FixedUpdate()
        {
            bool reckless = !car.Driven && autopilot != null && autopilot.Reckless;
            if (!car.Driven && !reckless) return;
            float signed = car.Driven ? car.Speed : autopilot.Speed;
            float speed = Mathf.Abs(signed);
            if (speed < minSpeed) return;
            // Un poco más larga hacia donde avanza: el golpe llega cuando el paragolpes alcanza a la persona.
            Vector3 size = box.size + new Vector3(.1f, 0f, .5f);
            Vector3 center = transform.TransformPoint(box.center + Vector3.forward * (.25f * Mathf.Sign(signed)));
            int count = Physics.OverlapBoxNonAlloc(center, size * .5f, touching, transform.rotation, (1 << PeopleLayer) | (1 << PlayerLayer),
                QueryTriggerInteraction.Ignore);
            GameObject driver = car.Driven ? (car.Controls as Component)?.gameObject : null;
            for (int i = 0; i < count; i++)
            {
                var victim = touching[i].GetComponentInParent<IDamageable>();
                if (victim == null || victim is Component part && (part.transform.IsChildOf(transform)
                    || driver != null && part.transform.IsChildOf(driver.transform))) continue;
                if (lastHit.TryGetValue(victim, out float at) && Time.time - at < repeatSeconds) continue;
                lastHit[victim] = Time.time;
                float damage = (speed - minSpeed * .8f) * damagePerSpeed; // despacio voltea; rápido mata
                var body = ((Component)victim).transform;
                Vector3 point = body.position + Vector3.up * 1.15f; // el capó pega en el cuerpo, no solo en las piernas
                if (victim is IHitPointDamageable zoned) zoned.TakeDamage(damage, driver, point);
                else victim.TakeDamage(damage, driver);
                // Si sobrevivió, cae igual. Un civil ya cae con el daño (su cuerpo se reemplaza, IReplacedBody): no se repite.
                if (!(victim is IReplacedBody) && body.GetComponentInParent<IStrikeable>() is IStrikeable struck)
                    struck.Strike(Mathf.Clamp(speed / 2.5f, 3f, 6f), driver != null ? driver : gameObject, point);
            }
        }
    }
}
