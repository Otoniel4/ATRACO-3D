using Alarma.Core.Contracts;
using Alarma.Core.Sets;
using UnityEngine;

namespace Alarma.AI.Security
{
    // Vida de un guardia o policía con zonas: la cabeza recibe más daño y las piernas menos. Solo cuenta; quien la usa
    // decide qué pasa al llegar a cero. Se anota en el conjunto de barras para que la interfaz muestre la vida al herirlo.
    public sealed class NpcVitality : MonoBehaviour, IHealthReadout
    {
        public enum Zone { Torso, Head, Leg }
        private const float HeadRadius = .17f, ShowSeconds = 6f;
        [SerializeField] private Animator body;
        [SerializeField] private HealthBarSet bars;
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(1f), Tooltip("Multiplicador de un disparo en la cabeza.")] private float headMultiplier = 2.5f;
        [SerializeField, Range(.1f, 1f), Tooltip("Multiplicador de un disparo en las piernas.")] private float legMultiplier = .6f;
        private float health, shownUntil;
        private Transform head, hips;

        public void Configure(Animator avatar, HealthBarSet set, float max) { body = avatar; bars = set; maxHealth = max; }

        public float Normalized => health / maxHealth;
        public bool ShowBar => health > 0f && Time.time < shownUntil;
        public Vector3 BarPoint => (head != null ? head.position : transform.position + Vector3.up * 1.65f) + Vector3.up * .32f;
        public bool Alive => health > 0f;

        private void Awake()
        {
            health = maxHealth;
            if (body == null || !body.isHuman) return;
            head = body.GetBoneTransform(HumanBodyBones.Head);
            hips = body.GetBoneTransform(HumanBodyBones.Hips);
        }

        private void OnEnable() { if (bars != null) bars.Add(this); }
        private void OnDisable() { if (bars != null) bars.Remove(this); }

        // Resta la herida según dónde pegó. Devuelve true si este golpe lo dejó sin vida, o si ya no tenía (un disparo a
        // alguien sin vida nunca cuenta como herida leve: si quedó así por error, cae igual).
        public bool Hit(float amount, Vector3 point, out Zone zone)
        {
            zone = ZoneAt(point);
            if (health <= 0f) return true;
            float multiplier = zone == Zone.Head ? headMultiplier : zone == Zone.Leg ? legMultiplier : 1f;
            health = Mathf.Max(0f, health - amount * multiplier);
            shownUntil = Time.time + ShowSeconds;
            return health <= 0f;
        }

        // Vuelve con la vida completa (otro turno, reserva de policías).
        public void Restore() { health = maxHealth; shownUntil = 0f; }

        private Zone ZoneAt(Vector3 point)
        {
            if (head != null && (point - head.position).sqrMagnitude < HeadRadius * HeadRadius) return Zone.Head;
            if (hips != null && point.y < hips.position.y - .08f) return Zone.Leg;
            return Zone.Torso;
        }
    }
}
