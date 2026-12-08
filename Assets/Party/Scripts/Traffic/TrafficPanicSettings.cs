using UnityEngine;

namespace Alarma.Traffic
{
    // Cómo reaccionan los autos de tráfico a los disparos cercanos (TrafficPanic).
    [CreateAssetMenu(menuName = "Alarma/Tráfico/Pánico", fileName = "PanicoTrafico")]
    public sealed class TrafficPanicSettings : ScriptableObject
    {
        [SerializeField, Tooltip("Hasta dónde un disparo asusta a los conductores (m); nunca más lejos de lo que se oye.")]
        private float radius = 45f;
        [SerializeField, Tooltip("Cuánto dura el apuro después del último disparo (s).")]
        private float seconds = 14f;
        [SerializeField, Tooltip("Cerca de los disparos (m), el conductor atascado puede bajar y huir a pie.")]
        private float abandonRadius = 16f;
        [SerializeField, Tooltip("Segundos detenido antes de bajar del auto.")]
        private float stuckBeforeAbandon = 2.5f;
        [SerializeField, Range(0f, 1f), Tooltip("Probabilidad de que un conductor asustado baje si queda atascado cerca.")]
        private float abandonChance = .6f;
        [SerializeField, Tooltip("Segundos que tarda en bajar del auto.")]
        private float exitSeconds = .9f;
        [SerializeField, Tooltip("Pausa entre bocinazos (s): mínimo y máximo.")]
        private Vector2 hornPause = new Vector2(.5f, 1.8f);

        public float Radius => radius;
        public float Seconds => seconds;
        public float AbandonRadius => abandonRadius;
        public float StuckBeforeAbandon => stuckBeforeAbandon;
        public float AbandonChance => abandonChance;
        public float ExitSeconds => exitSeconds;
        public Vector2 HornPause => hornPause;
    }
}
