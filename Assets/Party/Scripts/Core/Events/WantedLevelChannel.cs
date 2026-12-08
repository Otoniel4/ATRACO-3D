using System;
using UnityEngine;

namespace Alarma.Core.Events
{
    // Nivel de búsqueda de la policía, de 0 a 5 estrellas (estado compartido con ScriptableObject + Observer): lo sube
    // WantedTracker con los delitos y la central al perder agentes, y lo baja a cero la central cuando termina la búsqueda.
    // Escuchan la central (cuántos agentes manda) y la interfaz (las estrellas). Con red, solo el host lo cambia.
    [CreateAssetMenu(menuName = "Alarma/Eventos/Nivel de búsqueda", fileName = "NivelDeBusqueda")]
    public sealed class WantedLevelChannel : ScriptableObject
    {
        public const int MaxStars = 5;

        public int Stars { get; private set; }
        public event Action<int> Changed;

        // Sube hasta «stars» si estaba por debajo (nunca baja).
        public void RaiseTo(int stars) => Set(Mathf.Max(Stars, stars));
        public void Add(int stars) => Set(Stars + stars);
        public void Clear() => Set(0);

        private void Set(int stars)
        {
            stars = Mathf.Clamp(stars, 0, MaxStars);
            if (stars == Stars) return;
            Stars = stars;
            Changed?.Invoke(Stars);
        }

        // Un asset conserva su estado entre partidas en el editor: cada partida empieza sin búsqueda.
        private void OnEnable() => Stars = 0;
    }
}
