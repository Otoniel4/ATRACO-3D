using UnityEngine;
using UnityEngine.Serialization;

namespace Alarma.AI.Security
{
    // Cómo defienden su local los guardias (GDD 8 y Task 14): qué ven y oyen, hasta dónde persiguen, cómo golpean con
    // la porra y cuánto quedan en el suelo. Un asset (Data/NPC/Guardias.asset) para ajustar en el Inspector.
    [CreateAssetMenu(menuName = "Alarma/NPC/Ajustes de guardias", fileName = "Guardias")]
    public sealed class GuardSettings : ScriptableObject
    {
        [field: Header("Percepción")]
        [field: SerializeField, Tooltip("Hasta dónde ve a alguien con un arma en la mano (también por las vidrieras).")]
        public float SightRange { get; private set; } = 18f;
        [field: SerializeField, Tooltip("Disparos y gritos a menos de esta distancia de su puesto lo ponen en marcha.")]
        public float HearRange { get; private set; } = 30f;
        [field: SerializeField, Tooltip("No persigue más lejos que esto de su puesto: vuelve a cuidar el local.")]
        public float LeashDistance { get; private set; } = 45f;

        [field: Header("Movimiento")]
        [field: SerializeField] public float WalkSpeed { get; private set; } = 1.35f;
        [field: SerializeField] public float RunSpeed { get; private set; } = 4.4f;

        [field: Header("Porra")]
        [field: SerializeField, Tooltip("Distancia a la que se detiene a golpear.")]
        public float StrikeDistance { get; private set; } = .9f;
        [field: SerializeField, Tooltip("Alcance del golpe: si el blanco se alejó más, falla.")]
        public float StrikeReach { get; private set; } = 1.3f;
        [field: SerializeField, Tooltip("Mientras levanta la porra da un paso hasta quedar a esta distancia del blanco.")]
        public float StrikeContact { get; private set; } = .75f;
        [field: SerializeField, Tooltip("Duración de un golpe completo.")]
        public float StrikeSeconds { get; private set; } = .9f;
        [field: SerializeField, Range(0f, 1f), Tooltip("Momento del golpe en que la porra pega (parte de su duración).")]
        public float HitAt { get; private set; } = .45f;
        [field: SerializeField, Min(.2f), Tooltip("Sacar la porra del cinturón antes de correr.")]
        public float DrawSeconds { get; private set; } = .7f;
        [field: SerializeField, Min(.2f), Tooltip("Guardar la porra en el cinturón antes de volver al puesto.")]
        public float HolsterSeconds { get; private set; } = .8f;
        [field: SerializeField] public float Damage { get; private set; } = 12f;
        [field: SerializeField, Min(0f), Tooltip("Retroceso que deja el porrazo (m/s): un paso atrás, se frena solo. El golpe se ve en la reacción del jugador.")]
        public float PushSpeed { get; private set; } = 1.2f;

        [field: Header("Vida")]
        [field: SerializeField, Min(1f), Tooltip("El guardia aguanta varios disparos: en la cabeza ×2,5, en las piernas ×0,6.")]
        public float MaxHealth { get; private set; } = 100f;

        [field: Header("Caída")]
        [field: SerializeField, FormerlySerializedAs("<StunSeconds>k__BackingField"),
                Tooltip("Segundos que el cuerpo queda en el suelo tras morir de un disparo, antes de desaparecer.")]
        public Vector2 CorpseSeconds { get; private set; } = new Vector2(10f, 10f);
        [field: SerializeField, Min(0f), Tooltip("Segundos sin guardia hasta que llega uno nuevo a su puesto.")]
        public float RespawnSeconds { get; private set; } = 45f;
        [field: SerializeField, Tooltip("Empujón del disparo (impulso, kg·m/s).")]
        public float HitImpulse { get; private set; } = 70f;
        [field: SerializeField, Tooltip("Duración del clip de levantarse.")]
        public float GetUpSeconds { get; private set; } = 2.2f;
        [field: SerializeField, Min(1f), Tooltip("Puñetazos seguidos que aguanta antes de caer noqueado.")]
        public float PunchToughness { get; private set; } = 3f;
        [field: SerializeField, Min(1f), Tooltip("Golpes acumulados (fuerza) que lo matan; tirado cada golpe vale el doble.")]
        public float PunchLethal { get; private set; } = 8f;
        [field: SerializeField, Min(0f), Tooltip("Segundos en el suelo tras un nocaut a puñetazos.")]
        public float KnockoutSeconds { get; private set; } = 7f;
    }
}
