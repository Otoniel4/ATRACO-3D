using UnityEngine;

namespace Alarma.Core.Settings
{
    // Un nivel de dificultad (Fácil, Normal, Difícil): solo datos. Cada sistema lee el factor que le toca.
    // Agregar un nivel nuevo es crear otro asset; no se toca código (principio abierto/cerrado).
    [CreateAssetMenu(menuName = "Alarma/Nivel de dificultad", fileName = "Dificultad")]
    public sealed class DifficultyLevel : ScriptableObject
    {
        [SerializeField] private string displayName = "Normal";
        [SerializeField, TextArea] private string description = "";
        [SerializeField, Min(.1f), Tooltip("Daño que recibe el jugador (×). Afecta porras, disparos y golpes.")]
        private float damageTaken = 1f;
        [SerializeField, Min(0f), Tooltip("Segundos que tarda la central en despachar patrullas tras el aviso.")]
        private float policeDelaySeconds = 3f;
        [SerializeField, Min(.25f), Tooltip("Agentes que envía la policía por estrella (×).")]
        private float officerScale = 1f;
        [SerializeField, Min(.25f), Tooltip("Tiempo que da la voz de «¡Alto!» antes de actuar (×).")]
        private float warnScale = 1f;
        [SerializeField, Min(0f), Tooltip("Segundos que un guardia sigue con las manos arriba después de que le dejan de apuntar.")]
        private float guardComplianceSeconds = 6f;
        [SerializeField, Min(.1f), Tooltip("Dinero que paga el reducidor (×).")]
        private float rewardScale = 1f;

        public string DisplayName => displayName;
        public string Description => description;
        public float DamageTaken => damageTaken;
        public float PoliceDelaySeconds => policeDelaySeconds;
        public float OfficerScale => officerScale;
        public float WarnScale => warnScale;
        public float GuardComplianceSeconds => guardComplianceSeconds;
        public float RewardScale => rewardScale;

        // Lo usa el editor al crear los tres niveles de fábrica.
        public void Configure(string title, string text, float damage, float delay, float officers, float warn, float compliance, float reward)
        {
            displayName = title; description = text; damageTaken = damage; policeDelaySeconds = delay;
            officerScale = officers; warnScale = warn; guardComplianceSeconds = compliance; rewardScale = reward;
        }
    }
}
