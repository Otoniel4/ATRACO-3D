using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Sets;

namespace Alarma.Police
{
    // Persecución y huida como en los juegos de mundo abierto. Con estrellas:
    // - si un agente o una patrulla ve al sospechoso, la zona de búsqueda se centra en él y la central manda todo ahí;
    // - si nadie lo ve, la zona queda fija donde lo vieron por última vez (al empezar, donde fue la denuncia) y la policía
    //   la revisa. Fuera de la zona y sin que lo vean avanza la huida; escondido dentro avanza más lento (HiddenEvadeRate).
    //   Si lo vuelven a ver, la huida vuelve a cero.
    // - si la última vez que lo vieron llevaba máscara y ahora no, buscan a otra cara: la huida avanza más rápido
    //   (UnmaskedEvadeRate).
    // - al completar los segundos de huida de su nivel, la policía pierde el rastro: cero estrellas y aviso (Evaded).
    // Solo lee a la central y a las patrullas y escribe en los canales; con red vive solo en el host.
    public sealed class WantedSearch : MonoBehaviour
    {
        private const float Tick = .2f;
        [SerializeField] private WantedLevelChannel wanted;
        [SerializeField] private PoliceSearchChannel search;
        [SerializeField] private SuspectSet suspects;
        [SerializeField] private PoliceSettings settings;
        [SerializeField] private PoliceDispatcher dispatcher;
        [SerializeField] private PolicePatrolTransport transport;
        private Vector3 center;
        private float escaped, nextTick;
        private bool searching, fresh, seenMasked;

        public void Configure(WantedLevelChannel wantedLevel, PoliceSearchChannel zone, SuspectSet suspectSet, PoliceSettings policeSettings,
            PoliceDispatcher central)
        {
            wanted = wantedLevel; search = zone; suspects = suspectSet; settings = policeSettings; dispatcher = central;
        }

        public void UseTransport(PolicePatrolTransport patrols) => transport = patrols;

        private void OnEnable() { if (wanted != null) wanted.Changed += OnStars; }
        private void OnDisable() { if (wanted != null) wanted.Changed -= OnStars; }

        private void OnStars(int stars)
        {
            if (stars == 0) { searching = false; if (search != null) search.Clear(); return; }
            if (searching) return;
            // Empieza la búsqueda: la zona va donde llegó la denuncia (se lee en el próximo cuadro, cuando la central
            // ya anotó el lugar).
            searching = fresh = true;
            escaped = 0f;
            seenMasked = Masked(Suspect());
        }

        private void Update()
        {
            if (!searching || wanted == null || search == null || Time.time < nextTick) return;
            nextTick = Time.time + Tick;
            if (fresh)
            {
                fresh = false;
                var first = Suspect();
                center = dispatcher != null ? dispatcher.Scene : first != null ? first.position : transform.position;
            }
            int stars = wanted.Stars;
            float radius = settings.ZoneRadius(stars);
            if (Spot(out Vector3 at))
            {
                center = at;
                escaped = 0f;
                seenMasked = Masked(Suspect());
                dispatcher?.Track(at);
                search.Spotted(at, radius);
                return;
            }
            var suspect = Suspect();
            if (suspect == null) return; // nadie libre (arrestado): el caso lo cierra la central
            Vector3 gap = suspect.position - center;
            gap.y = 0f;
            bool outside = gap.sqrMagnitude > radius * radius;
            float needed = Mathf.Max(1f, settings.EvadeFor(stars));
            float rate = outside ? 1f : settings.HiddenEvadeRate;
            if (seenMasked && !Masked(suspect)) rate *= settings.UnmaskedEvadeRate;
            escaped += Tick * rate;
            search.Searching(center, radius, Mathf.Clamp01(escaped / needed), outside, Mathf.Max(0f, needed - escaped));
            if (escaped < needed) return;
            searching = false;
            wanted.Clear(); // la central retira a los agentes y las patrullas
            search.RaiseEvaded();
        }

        private bool Spot(out Vector3 at)
        {
            if (dispatcher != null && dispatcher.AnyOfficerSees(out at)) return true;
            if (transport != null && transport.AnyPatrolSees(out at) && Suspect() != null) return true;
            at = default;
            return false;
        }

        private static bool Masked(Transform suspect) => suspect != null && suspect.TryGetComponent<IMasked>(out var mask) && mask.Masked;

        // El sospechoso libre (con red, el más cercano a la zona).
        private Transform Suspect()
        {
            if (suspects == null) return null;
            Transform best = null;
            float bestDistance = float.MaxValue;
            foreach (var item in suspects.Items)
            {
                if (item == null || !item.TryGetComponent<IDetectable>(out var detectable) || !detectable.IsDetectable) continue;
                float distance = (item.transform.position - center).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = item.transform; }
            }
            return best;
        }
    }
}
