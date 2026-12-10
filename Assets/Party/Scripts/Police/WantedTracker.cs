using UnityEngine;
using Alarma.Core.Events;
using Alarma.Core.Sets;

namespace Alarma.Police
{
    // Sube las estrellas de búsqueda con lo que pasa en la ciudad:
    // - una denuncia (testigo, pelea, alarma de un local): 1 estrella. Por muchos testigos que llamen, no sube más;
    // - el atraco a un local sube a sus estrellas (HeistPlace: minimarket 1, supermercado 2, joyería 3, banco 4);
    // - lo que sube después es la «violencia» reciente del sospechoso: cada muerte suma (un policía, más) y cada
    //   disparo con la policía encima suma un poco; se olvida de a poco. Con StepHeat corresponde una estrella más y
    //   con dos veces StepHeat, otra. Sube de a una y con al menos RaiseEvery segundos entre una y otra: de a poco.
    // - Delitos de la calle (sin atraco): hasta 2 por violencia; la 3.ª solo si mató policías. Tope StreetCap (3).
    //   Con un atraco, una estrella más que la del local como mucho: pasar de 3 queda para los atracos grandes.
    // - Tras un arresto, durante el perdón (WantedLevelChannel.PardonSeconds) no cuenta lo de antes.
    // Solo escucha canales: no conoce a la policía ni a los jugadores.
    public sealed class WantedTracker : MonoBehaviour
    {
        private const int StreetCap = 3;
        private const float StepHeat = 5f, ForgetPerSecond = 1f / 30f, RaiseEvery = 30f;
        private const float KillHeat = 1f, OfficerKillHeat = 2.5f, GunshotHeat = .25f, ExplosionHeat = 3f, ShotEvery = 1f;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private SuspectSet suspects;
        [SerializeField] private WantedLevelChannel wanted;
        private float heat, nextShot, nextRaise;
        private int officersKilled;

        public void Configure(CrimeReportChannel crimeReports, NoiseChannel noises, SuspectSet suspectSet, WantedLevelChannel wantedLevel)
        {
            reports = crimeReports; noise = noises; suspects = suspectSet; wanted = wantedLevel;
        }

        // Violencia reciente (para la consola de pruebas y la interfaz si hace falta).
        public float Heat => heat;

        private void Awake() { if (wanted != null) wanted.Clear(); }

        private void OnEnable()
        {
            if (reports != null) reports.Raised += OnReport;
            if (noise != null) noise.Raised += OnNoise;
            if (wanted != null) wanted.Changed += OnStars;
            Casualties.Killed += OnKilled;
        }

        private void OnDisable()
        {
            if (reports != null) reports.Raised -= OnReport;
            if (noise != null) noise.Raised -= OnNoise;
            if (wanted != null) wanted.Changed -= OnStars;
            Casualties.Killed -= OnKilled;
        }

        private void Update() { if (heat > 0f) heat = Mathf.Max(0f, heat - ForgetPerSecond * Time.deltaTime); }

        // Sin búsqueda (escapó o lo arrestaron), la cuenta empieza de cero.
        private void OnStars(int stars)
        {
            if (stars == 0) { heat = 0f; officersKilled = 0; }
            nextRaise = Time.time + RaiseEvery; // cada estrella nueva espera su tiempo antes de la siguiente
        }

        private void OnReport(CrimeReport report)
        {
            // Una llamada que llega con todos presos o recién arrestados (el testigo tardó) ya no abre otro caso.
            if (wanted == null || wanted.Pardoned || !AnyoneFree()) return;
            wanted.RaiseTo(1);
            Escalate();
        }

        private void OnNoise(NoiseEvent heard)
        {
            if (wanted == null || heard.Source == null || heard.Contained || !IsSuspect(heard.Source)) return;
            if (heard.Kind == NoiseKind.Explosion) { heat += ExplosionHeat; wanted.RaiseTo(1); }
            else if (heard.Kind == NoiseKind.Gunshot && wanted.Stars > 0 && Time.time >= nextShot)
            {
                nextShot = Time.time + ShotEvery; // una ráfaga no cuenta como muchos disparos
                heat += GunshotHeat;
            }
            else return;
            Escalate();
        }

        private void OnKilled(CasualtyKind kind, GameObject killer)
        {
            if (wanted == null || killer == null || !IsSuspect(killer)) return;
            heat += kind == CasualtyKind.Officer ? OfficerKillHeat : KillHeat;
            if (kind == CasualtyKind.Officer) officersKilled++;
            // Matar a un policía siempre se sabe; una muerte que nadie denunció todavía solo suma a la cuenta.
            if (kind == CasualtyKind.Officer) wanted.RaiseTo(1);
            Escalate();
        }

        // Las estrellas que corresponden a la violencia reciente, sin pasar del techo (calle o atraco).
        private void Escalate()
        {
            if (wanted.Stars == 0 || Time.time < nextRaise) return;
            int steps = heat >= StepHeat * 2f ? 2 : heat >= StepHeat ? 1 : 0;
            int start = Mathf.Max(1, wanted.HeistStars);
            int ceiling = wanted.HeistStars > 0 ? Mathf.Max(StreetCap, wanted.HeistStars + 1)
                : officersKilled > 0 ? StreetCap : StreetCap - 1;
            int target = Mathf.Min(ceiling, start + steps);
            if (target > wanted.Stars) wanted.RaiseTo(wanted.Stars + 1);
        }

        // La violencia se sigue revisando aunque no pase nada nuevo: la estrella que esperaba su turno llega sola.
        private void LateUpdate() { if (wanted != null && wanted.Stars > 0 && Time.time >= nextRaise) Escalate(); }

        private bool AnyoneFree()
        {
            if (suspects == null) return true;
            foreach (var suspect in suspects.Items)
                if (suspect != null && suspect.TryGetComponent<Alarma.Core.Contracts.IDetectable>(out var detectable) && detectable.IsDetectable) return true;
            return false;
        }

        // Lo hizo un sospechoso (o algo que lleva en la mano).
        private bool IsSuspect(GameObject source)
        {
            if (suspects == null || source == null) return false;
            foreach (var suspect in suspects.Items)
                if (suspect != null && (source == suspect || source.transform.IsChildOf(suspect.transform))) return true;
            return false;
        }
    }
}
