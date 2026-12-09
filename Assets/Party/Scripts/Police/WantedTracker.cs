using UnityEngine;
using Alarma.Core.Events;
using Alarma.Core.Sets;

namespace Alarma.Police
{
    // Sube las estrellas de búsqueda con lo que pasa en la ciudad (como en las persecuciones de mundo abierto):
    // - una denuncia (testigo, cámara, guardia o la alarma de un local): 1 estrella. El golpe en sí suma según el
    //   local (HeistPlace: minimarket 1, supermercado 2, joyería 3, banco 4);
    // - con búsqueda activa, cada ReportsPerStar denuncias nuevas suman una estrella (hasta 2): muchos testigos de un
    //   delito chico no deben traer a media policía;
    // - una pelea a puños (CrimeReportSource.Fight): 1 estrella como mucho;
    // - un sospechoso dispara con búsqueda activa: 2; un estallido: 3.
    // Los agentes caídos los suma la central. Solo escucha canales: no conoce a la policía ni a los jugadores.
    public sealed class WantedTracker : MonoBehaviour
    {
        private const int ReportsPerStar = 6, ReportCap = 2;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private SuspectSet suspects;
        [SerializeField] private WantedLevelChannel wanted;
        private int reportsWhileWanted;

        public void Configure(CrimeReportChannel crimeReports, NoiseChannel noises, SuspectSet suspectSet, WantedLevelChannel wantedLevel)
        {
            reports = crimeReports; noise = noises; suspects = suspectSet; wanted = wantedLevel;
        }

        private void Awake() { if (wanted != null) wanted.Clear(); }

        private void OnEnable()
        {
            if (reports != null) reports.Raised += OnReport;
            if (noise != null) noise.Raised += OnNoise;
            if (wanted != null) wanted.Changed += OnStars;
        }

        private void OnDisable()
        {
            if (reports != null) reports.Raised -= OnReport;
            if (noise != null) noise.Raised -= OnNoise;
            if (wanted != null) wanted.Changed -= OnStars;
        }

        private void OnStars(int stars) { if (stars == 0) reportsWhileWanted = 0; }

        private void OnReport(CrimeReport report)
        {
            // Una llamada que llega con todos presos (el testigo tardó) ya no abre otro caso.
            if (wanted == null || !AnyoneFree()) return;
            // Una pelea a puños da 1 estrella y no suma más por muchos testigos que llamen: viene una sola patrulla.
            if (report.Source == CrimeReportSource.Fight) { wanted.RaiseTo(1); return; }
            if (wanted.Stars > 0 && ++reportsWhileWanted % ReportsPerStar == 0 && wanted.Stars < ReportCap) wanted.Add(1);
            wanted.RaiseTo(1);
        }

        private void OnNoise(NoiseEvent heard)
        {
            if (wanted == null || heard.Source == null || heard.Contained || !IsSuspect(heard.Source)) return;
            if (heard.Kind == NoiseKind.Explosion) wanted.RaiseTo(3);
            else if (heard.Kind == NoiseKind.Gunshot && wanted.Stars > 0) wanted.RaiseTo(2);
        }

        private bool AnyoneFree()
        {
            if (suspects == null) return true;
            foreach (var suspect in suspects.Items)
                if (suspect != null && suspect.TryGetComponent<Alarma.Core.Contracts.IDetectable>(out var detectable) && detectable.IsDetectable) return true;
            return false;
        }

        // El ruido lo hizo un sospechoso (o algo que lleva en la mano).
        private bool IsSuspect(GameObject source)
        {
            if (suspects == null) return false;
            foreach (var suspect in suspects.Items)
                if (suspect != null && (source == suspect || source.transform.IsChildOf(suspect.transform))) return true;
            return false;
        }
    }
}
