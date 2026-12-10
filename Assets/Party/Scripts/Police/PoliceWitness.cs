using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Sets;

namespace Alarma.Police
{
    // La policía también es testigo, sin esperar a que llame un civil:
    // - oye un disparo del sospechoso a menos de HearGunshot metros: dos estrellas;
    // - ve un delito a menos de WitnessRange metros con la vista despejada (alguien grita porque le roban el auto o lo
    //   apuntan): una estrella;
    // - una patrulla lo ve con el arma en la mano o con la bolsa de botín: una estrella.
    // En los tres casos denuncia el lugar (la central manda ahí) por el canal de denuncias. Con red vive solo en el host.
    public sealed class PoliceWitness : MonoBehaviour
    {
        private const float LookEvery = .3f;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private WantedLevelChannel wanted;
        [SerializeField] private SuspectSet suspects;
        [SerializeField] private PoliceSettings settings;
        [SerializeField] private PoliceDispatcher dispatcher;
        [SerializeField] private PolicePatrolTransport transport;
        private float nextLook;

        public void Configure(NoiseChannel noises, CrimeReportChannel crimeReports, WantedLevelChannel wantedLevel, SuspectSet suspectSet,
            PoliceSettings policeSettings, PoliceDispatcher central)
        {
            noise = noises; reports = crimeReports; wanted = wantedLevel; suspects = suspectSet; settings = policeSettings; dispatcher = central;
        }

        public void UseTransport(PolicePatrolTransport patrols) => transport = patrols;

        private void OnEnable() { if (noise != null) noise.Raised += OnNoise; }
        private void OnDisable() { if (noise != null) noise.Raised -= OnNoise; }

        private void OnNoise(NoiseEvent heard)
        {
            if (heard.Source == null || wanted == null || heard.Contained) return; // en la guarida no se oye desde afuera
            var suspect = SuspectOf(heard.Source);
            if (suspect == null) return;
            if (heard.Kind == NoiseKind.Gunshot && PoliceNear(heard.Position, settings.HearGunshot, false))
                Witness(suspect.transform.position, 1); // lo que sube después lo decide WantedTracker
            else if (heard.Kind == NoiseKind.Scream && PoliceNear(heard.Position, settings.WitnessRange, true))
                Witness(suspect.transform.position, 1);
        }

        // Una patrulla de ronda ve al sospechoso con algo que lo delata (arma en la mano, bolsa de botín).
        private void Update()
        {
            if (Time.time < nextLook || transport == null || wanted == null || wanted.Stars > 0 || wanted.Pardoned || suspects == null) return;
            nextLook = Time.time + LookEvery;
            foreach (var suspect in suspects.Items)
            {
                if (suspect == null || !Suspicious.Looks(suspect)) continue;
                if (!suspect.TryGetComponent<IDetectable>(out var detectable) || !detectable.IsDetectable) continue;
                if (!transport.AnyPatrolNear(suspect.transform.position, settings.WitnessRange, true)) continue;
                Witness(suspect.transform.position, 1);
                return;
            }
        }

        private bool PoliceNear(Vector3 point, float range, bool needSight)
            => (dispatcher != null && dispatcher.AnyOfficerNear(point, range, needSight))
               || (transport != null && transport.AnyPatrolNear(point, range, needSight));

        private void Witness(Vector3 at, int stars)
        {
            if (reports != null) reports.Raise(at, gameObject, CrimeReportSource.Witness);
            wanted.RaiseTo(stars);
        }

        private GameObject SuspectOf(GameObject source)
        {
            foreach (var suspect in suspects.Items)
                if (suspect != null && (source == suspect || source.transform.IsChildOf(suspect.transform))) return suspect;
            return null;
        }
    }
}
