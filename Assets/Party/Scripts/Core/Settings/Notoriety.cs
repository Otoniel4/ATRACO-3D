using System;
using UnityEngine;

namespace Alarma.Core.Settings
{
    // Notoriedad de la banda: cada atraco exitoso la sube y el siguiente es un reto mayor. La policía manda más agentes y
    // despacha antes, los golpes dan más estrellas y el reducidor paga más (más riesgo, más premio). Los valores por nivel
    // se ajustan en el asset; la cantidad de atracos la guarda la banda (BandEconomy) y se fija con Restore.
    [CreateAssetMenu(menuName = "Alarma/Notoriedad", fileName = "Notoriedad")]
    public sealed class Notoriety : ScriptableObject
    {
        public const int MaxLevel = 5;
        [SerializeField, Tooltip("Atracos exitosos para llegar a cada nivel (1 a 5).")]
        private int[] heistsForLevel = { 1, 2, 4, 6, 9 };
        [SerializeField, Min(0f), Tooltip("Agentes extra por nivel (× 1 + nivel · este valor).")]
        private float officersPerLevel = .15f;
        [SerializeField, Min(0f), Tooltip("Segundos que la central despacha antes por nivel.")]
        private float fasterDispatchPerLevel = .6f;
        [SerializeField, Tooltip("Estrellas extra que suma cada golpe, por nivel (0 a 5).")]
        private int[] extraStars = { 0, 0, 1, 1, 1, 2 };
        [SerializeField, Min(0f), Tooltip("Paga extra del reducidor por nivel (× 1 + nivel · este valor).")]
        private float rewardPerLevel = .12f;

        // Solo en memoria: al empezar la sesión lo carga el guardado de la banda.
        [NonSerialized] private int heists;

        public event Action<int> LevelChanged;

        private void OnEnable() => heists = 0;

        public int Heists => heists;

        public int Level
        {
            get
            {
                int level = 0;
                while (level < MaxLevel && level < heistsForLevel.Length && heists >= heistsForLevel[level]) level++;
                return level;
            }
        }

        // Atracos que faltan para el próximo nivel (0 en el máximo).
        public int HeistsToNext => Level >= MaxLevel || Level >= heistsForLevel.Length ? 0 : heistsForLevel[Level] - heists;

        public float OfficerScale => 1f + Level * officersPerLevel;
        public float FasterDispatchSeconds => Level * fasterDispatchPerLevel;
        public int ExtraStars => extraStars.Length == 0 ? 0 : extraStars[Mathf.Min(Level, extraStars.Length - 1)];
        public float RewardScale => 1f + Level * rewardPerLevel;

        public void Restore(int savedHeists)
        {
            int before = Level;
            heists = Mathf.Max(0, savedHeists);
            if (Level != before) LevelChanged?.Invoke(Level);
        }

        // Un atraco exitoso más; devuelve true si con él subió de nivel.
        public bool RecordHeist()
        {
            int before = Level;
            heists++;
            if (Level == before) return false;
            LevelChanged?.Invoke(Level);
            return true;
        }
    }
}
