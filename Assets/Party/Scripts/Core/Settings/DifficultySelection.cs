using System;
using UnityEngine;

namespace Alarma.Core.Settings
{
    // Qué dificultad eligió el jugador (se guarda en este equipo). Los sistemas reciben este asset y leen Current;
    // el menú lo cambia con Cycle. Avisa con Changed para que la interfaz se actualice.
    [CreateAssetMenu(menuName = "Alarma/Selección de dificultad", fileName = "Dificultad")]
    public sealed class DifficultySelection : ScriptableObject
    {
        private const string Key = "Alarma.Ajustes.Dificultad";
        [SerializeField] private DifficultyLevel[] levels = Array.Empty<DifficultyLevel>();
        [SerializeField, Min(0)] private int defaultLevel = 1;
        private int index = -1;

        public event Action<DifficultyLevel> Changed;

        // El asset sobrevive entre sesiones de Play en el editor: se vuelve a leer al empezar cada una.
        private void OnEnable() => index = -1;

        public DifficultyLevel Current
        {
            get
            {
                if (levels == null || levels.Length == 0) return null;
                if (index < 0) index = Mathf.Clamp(PlayerPrefs.GetInt(Key, defaultLevel), 0, levels.Length - 1);
                return levels[index];
            }
        }

        // Pasa al nivel siguiente (vuelve al primero después del último).
        public void Cycle()
        {
            if (levels == null || levels.Length == 0) return;
            _ = Current;
            index = (index + 1) % levels.Length;
            PlayerPrefs.SetInt(Key, index);
            PlayerPrefs.Save();
            Changed?.Invoke(levels[index]);
        }

        public void Configure(DifficultyLevel[] all, int normal) { levels = all; defaultLevel = normal; index = -1; }

        // Ayudas para quien no tiene selección configurada: se comporta como Normal.
        public float DamageTaken => Current != null ? Current.DamageTaken : 1f;
        public float PoliceDelaySeconds => Current != null ? Current.PoliceDelaySeconds : 0f;
        public float OfficerScale => Current != null ? Current.OfficerScale : 1f;
        public float WarnScale => Current != null ? Current.WarnScale : 1f;
        public float GuardComplianceSeconds => Current != null ? Current.GuardComplianceSeconds : 6f;
        public float RewardScale => Current != null ? Current.RewardScale : 1f;
    }
}
