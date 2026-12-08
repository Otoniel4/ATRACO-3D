using System.Collections.Generic;
using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Vehicles
{
    // Atropello: mientras un jugador maneja, las personas que toca la carrocería reciben daño según la velocidad del
    // auto (por la misma vía que una bala: IDamageable). Civiles caen; guardias y policías pierden vida y caen si se acaba.
    // Revisa la caja de la carrocería en vez de esperar choques físicos: no depende de la matriz de capas y el auto no se
    // frena contra una persona como contra un muro.
    [RequireComponent(typeof(DrivableCar), typeof(BoxCollider))]
    public sealed class CarImpact : MonoBehaviour
    {
        public const int PeopleLayer = 29;
        [SerializeField, Min(0f), Tooltip("Velocidad mínima (m/s) para que el golpe cuente.")] private float minSpeed = 2.5f;
        [SerializeField, Min(0f), Tooltip("Daño por cada m/s de velocidad.")] private float damagePerSpeed = 18f;
        [SerializeField, Min(0f), Tooltip("Segundos antes de que la misma persona pueda recibir otro golpe.")] private float repeatSeconds = 1.5f;
        private readonly Collider[] touching = new Collider[16];
        private readonly Dictionary<IDamageable, float> lastHit = new();
        private DrivableCar car;
        private BoxCollider box;

        private void Awake()
        {
            car = GetComponent<DrivableCar>();
            box = GetComponent<BoxCollider>();
        }

        private void FixedUpdate()
        {
            if (!car.Driven) return;
            float speed = Mathf.Abs(car.Speed);
            if (speed < minSpeed) return;
            // Un poco más larga hacia donde avanza: el golpe llega cuando el paragolpes alcanza a la persona.
            Vector3 size = box.size + new Vector3(.1f, 0f, .5f);
            Vector3 center = transform.TransformPoint(box.center + Vector3.forward * (.25f * Mathf.Sign(car.Speed)));
            int count = Physics.OverlapBoxNonAlloc(center, size * .5f, touching, transform.rotation, 1 << PeopleLayer,
                QueryTriggerInteraction.Ignore);
            GameObject driver = (car.Controls as Component)?.gameObject;
            for (int i = 0; i < count; i++)
            {
                var victim = touching[i].GetComponentInParent<IDamageable>();
                if (victim == null || victim is Component part && (part.transform.IsChildOf(transform)
                    || driver != null && part.transform.IsChildOf(driver.transform))) continue;
                if (lastHit.TryGetValue(victim, out float at) && Time.time - at < repeatSeconds) continue;
                lastHit[victim] = Time.time;
                float damage = speed * damagePerSpeed;
                Vector3 point = touching[i].ClosestPoint(center);
                if (victim is IHitPointDamageable zoned) zoned.TakeDamage(damage, driver, point);
                else victim.TakeDamage(damage, driver);
            }
        }
    }
}
