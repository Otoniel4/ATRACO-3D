using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Sensing;
using Alarma.Player.Items;

namespace Alarma.Police
{
    // Pistola del agente: aparece en la mano al apuntar, mira siempre al punto apuntado y dispara un rayo con
    // dispersión que daña a lo que implemente IDamageable. Usa los mismos efectos y el mismo canal de ruido que las
    // armas del jugador. No decide cuándo disparar: eso es del estado del agente.
    [DefaultExecutionOrder(210)]
    public sealed class PoliceSidearm : MonoBehaviour
    {
        private static readonly Color Flash = new Color(1f, .82f, .4f), Trail = new Color(1f, .9f, .6f);
        private const float ThroughCar = .6f; // parte del daño que llega a quien va dentro de un auto
        [SerializeField, Tooltip("Pistola en la mano (hija del agarre de la mano derecha).")] private Transform holder;
        [SerializeField] private Transform muzzle;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private PoliceSettings settings;
        [SerializeField, Tooltip("Lo que reciben las balas: todo menos otros NPC (29) y la interfaz (31).")]
        private LayerMask hitMask = ~((1 << 29) | (1 << 31));
        private const float FastTarget = 3f, CloseDistance = 5f;
        private Vector3 aimPoint, lastTargetPosition;
        private float lastTargetTime = -1f;
        private GameObject lastTarget;
        private bool drawn;

        public void Configure(Transform pistol, Transform muzzlePoint, NoiseChannel channel, PoliceSettings policeSettings)
        {
            holder = pistol; muzzle = muzzlePoint; noise = channel; settings = policeSettings;
        }

        public void Draw() { drawn = true; if (holder != null) holder.gameObject.SetActive(true); }
        public void Holster() { drawn = false; if (holder != null) holder.gameObject.SetActive(false); }
        public void AimAt(Vector3 point) => aimPoint = point;

        // Después del Animator: el cañón queda hacia el punto apuntado aunque la mano no esté perfecta.
        private void LateUpdate()
        {
            if (!drawn || holder == null) return;
            Vector3 direction = aimPoint - holder.position;
            if (direction.sqrMagnitude > .01f) holder.rotation = Quaternion.LookRotation(direction);
        }

        // «target» es a quien apunta: si va dentro de un auto, la bala que pega en la carrocería que lo envuelve entra por
        // el vidrio y lo hiere (la chapa frena parte del golpe).
        // No es puntería perfecta: cada disparo acierta con una probabilidad (HitChance); si falla, apunta a un punto que
        // pasa cerca del blanco (se ve el trazo y el impacto al lado) y a veces le da a lo que haya detrás.
        public void Fire(GameObject shooter, GameObject target = null)
        {
            if (muzzle == null) return;
            Vector3 from = muzzle.position;
            Vector3 goal = aimPoint;
            bool hits = Random.value < HitChance(target, Vector3.Distance(from, aimPoint));
            if (!hits) goal += MissOffset(aimPoint - from);
            Vector3 straight = (goal - from).normalized;
            float spread = hits ? settings.Spread * .15f : settings.Spread * .5f;
            Vector3 direction = Quaternion.AngleAxis(Random.Range(0f, 360f), straight)
                                * Quaternion.AngleAxis(Random.Range(0f, spread), Vector3.Cross(straight, Vector3.up).normalized) * straight;
            float range = settings.ShootRange * 2f;
            bool hit = Physics.Raycast(from, direction, out var impact, range, hitMask, QueryTriggerInteraction.Ignore);
            ItemEffects.MuzzleFlash(from, direction, Flash);
            ItemEffects.Tracer(from, hit ? impact.point : from + direction * range, Trail);
            if (hit)
            {
                var struck = impact.collider.GetComponentInParent<IDamageable>();
                float damage = settings.Damage;
                // Contra un auto: raja o rompe el vidrio y daña la carrocería; a quien va dentro le llega según por dónde
                // entró (por el vidrio casi todo, por la chapa poco).
                var surface = struck == null ? impact.collider.GetComponentInParent<IShotSurface>() : null;
                float through = surface != null ? surface.Shot(impact.point, direction, damage) : ThroughCar;
                if (struck == null && target != null && SightLine.Encloses(impact.collider, aimPoint))
                {
                    struck = target.GetComponent<IDamageable>();
                    damage *= through;
                }
                struck?.TakeDamage(damage, shooter);
                // En un auto la marca la pone CarDamage sobre la chapa (la caja de física queda por fuera de la forma).
                ItemEffects.Impact(impact.point, impact.normal, impact.collider.transform, struck == null && surface == null);
            }
            if (noise != null) noise.Raise(from, settings.GunshotRadius, NoiseKind.Gunshot, shooter);
        }

        // Baja con la distancia (de HitChanceClose a HitChanceFar) y si el blanco se mueve rápido (corre o maneja): la
        // velocidad sale de cuánto se movió desde el disparo anterior.
        private float HitChance(GameObject target, float distance)
        {
            float chance = Mathf.Lerp(settings.HitChanceClose, settings.HitChanceFar,
                Mathf.InverseLerp(CloseDistance, Mathf.Max(CloseDistance + 1f, settings.ShootRange), distance));
            if (target == null) return chance;
            Vector3 position = target.transform.position;
            if (target == lastTarget && lastTargetTime >= 0f && Time.time - lastTargetTime < 3f)
            {
                float speed = Vector3.Distance(position, lastTargetPosition) / Mathf.Max(.05f, Time.time - lastTargetTime);
                if (speed > FastTarget) chance *= settings.MovingTargetFactor;
            }
            lastTarget = target; lastTargetPosition = position; lastTargetTime = Time.time;
            return chance;
        }

        // Un punto al costado o por encima del blanco, entre 0,5 y 1,4 m: la bala le pasa cerca.
        private static Vector3 MissOffset(Vector3 line)
        {
            Vector3 side = Vector3.Cross(line, Vector3.up).normalized;
            float sideways = Random.Range(.5f, 1.4f) * (Random.value < .5f ? -1f : 1f);
            return side * sideways + Vector3.up * Random.Range(-.4f, .7f);
        }
    }
}
