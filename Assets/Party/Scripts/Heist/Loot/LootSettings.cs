using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Valores y tiempos del robo (Task 17 y robo en locales). El botín no es dinero: se cobra al venderlo al reducidor.
    [CreateAssetMenu(menuName = "Alarma/Atraco/Ajustes de botín", fileName = "Botin")]
    public sealed class LootSettings : ScriptableObject
    {
        [Header("Bolsa")]
        [SerializeField, Range(.3f, 1f), Tooltip("Velocidad con la bolsa (GDD: cada bolsa quita un 30 %).")] private float bagSpeed = .7f;
        [SerializeField, Min(1f), Tooltip("Velocidad del lanzamiento con G, en m/s.")] private float throwSpeed = 6.5f;

        [Header("Arresto")]
        [SerializeField, Min(0), Tooltip("Fianza que se descuenta del botín de la bolsa al caer preso.")] private int bail = 500;

        [Header("Caja registradora")]
        [SerializeField, Min(0)] private int registerMin = 180;
        [SerializeField, Min(0)] private int registerMax = 420;
        [SerializeField, Min(0f), Tooltip("Segundos manteniendo E para vaciarla.")] private float registerSeconds = 4.5f;
        [SerializeField, Min(.5f), Tooltip("Hasta dónde mira el personal de la caja, en metros.")] private float staffSight = 3.5f;

        [Header("Vitrinas")]
        [SerializeField, Min(0), Tooltip("Valor de cada juego de joyas.")] private int jewelValue = 650;
        [SerializeField, Min(0f)] private float jewelSeconds = 3f;

        [Header("Caja fuerte")]
        [SerializeField, Min(0)] private int safeMin = 2500;
        [SerializeField, Min(0)] private int safeMax = 4500;
        [SerializeField, Min(0f), Tooltip("Segundos para marcar el código.")] private float codeSeconds = 2.5f;
        [SerializeField, Min(0f)] private float emptySafeSeconds = 5f;
        [SerializeField, Min(1), Tooltip("Pasadas del taladro (cada una dura lo que su animación, ~0,5 s).")] private int drillPasses = 24;

        [Header("Bóveda del banco")]
        [SerializeField, Min(0), Tooltip("Valor de cada estante de la bóveda (hay tres).")] private int vaultMin = 18000;
        [SerializeField, Min(0)] private int vaultMax = 26000;
        [SerializeField, Min(0f), Tooltip("Segundos manteniendo E para vaciar un estante.")] private float vaultSeconds = 10f;

        [Header("Reposición del local")]
        [SerializeField, Min(10f), Tooltip("Distancia a la que deben estar todos los jugadores, en metros.")] private float restockDistance = 60f;
        [SerializeField, Min(5f), Tooltip("Segundos seguidos sin nadie cerca para reponer botín y personal.")] private float restockSeconds = 90f;

        [Header("Ruido")]
        [SerializeField, Min(0f), Tooltip("Romper una vitrina o forzar con la palanca, en metros.")] private float breakNoise = 22f;
        [SerializeField, Min(0f), Tooltip("Cada pasada del taladro, en metros.")] private float drillNoise = 16f;

        public float BagSpeed => bagSpeed;
        public float ThrowSpeed => throwSpeed;
        public int Bail => bail;
        public int RegisterCash() => Random.Range(registerMin, registerMax + 1);
        public Vector2Int RegisterRange => new Vector2Int(registerMin, registerMax);
        public Vector2Int SafeRange => new Vector2Int(safeMin, safeMax);
        public float RegisterSeconds => registerSeconds;
        public float StaffSight => staffSight;
        public int JewelValue => jewelValue;
        public float JewelSeconds => jewelSeconds;
        public int SafeCash() => Random.Range(safeMin, safeMax + 1);
        public float CodeSeconds => codeSeconds;
        public float EmptySafeSeconds => emptySafeSeconds;
        public int DrillPasses => drillPasses;
        public int VaultCash() => Random.Range(vaultMin, vaultMax + 1);
        public float VaultSeconds => vaultSeconds;
        public float RestockDistance => restockDistance;
        public float RestockSeconds => restockSeconds;
        public float BreakNoise => breakNoise;
        public float DrillNoise => drillNoise;
    }
}
