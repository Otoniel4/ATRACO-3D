using System;
using UnityEngine;

namespace Alarma.Core.Events
{
    // Zona de búsqueda de la policía, como en los juegos de mundo abierto (estado compartido con ScriptableObject + Observer):
    // mientras un agente o una patrulla ve al sospechoso, la zona lo sigue; cuando lo pierden, queda fija donde lo vieron por
    // última vez y la policía busca ahí. Fuera de la zona y sin que lo vean, avanza la huida (Progress); al llenarse, la
    // policía pierde el rastro (Evaded). Lo escribe WantedSearch (solo el host con red); lo leen el minimapa y el HUD.
    [CreateAssetMenu(menuName = "Alarma/Eventos/Zona de búsqueda", fileName = "ZonaDeBusqueda")]
    public sealed class PoliceSearchChannel : ScriptableObject
    {
        public bool Active { get; private set; }
        // true: lo ven ahora (estrellas fijas); false: lo están buscando (estrellas parpadean).
        public bool Seen { get; private set; }
        public Vector3 Center { get; private set; }
        public float Radius { get; private set; }
        // Avance de la huida, de 0 a 1, y si el sospechoso está fuera de la zona.
        public float Progress { get; private set; }
        public bool Outside { get; private set; }
        public float SecondsLeft { get; private set; }

        public event Action Evaded;

        public void Spotted(Vector3 at, float radius)
        {
            Active = true; Seen = true; Center = at; Radius = radius; Progress = 0f; Outside = false; SecondsLeft = 0f;
        }

        public void Searching(Vector3 center, float radius, float progress, bool outside, float secondsLeft)
        {
            Active = true; Seen = false; Center = center; Radius = radius; Progress = progress; Outside = outside; SecondsLeft = secondsLeft;
        }

        public void Clear() { Active = false; Seen = false; Progress = 0f; }

        public void RaiseEvaded()
        {
            Clear();
            Evaded?.Invoke();
        }

        private void OnEnable() => Clear();
    }
}
