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
        // Tras un arresto, durante estos segundos no se abre otro caso por lo de antes (un testigo que termina de llamar,
        // el arma que todavía tiene en la mano): el arresto cerró esa cuenta.
        public const float PardonSeconds = 25f;

        public int Stars { get; private set; }
        // Estrellas del atraco a un local (0 si no hubo): solo un atraco grande pasa del tope de los delitos de la calle.
        public int HeistStars { get; private set; }
        public bool Pardoned => Time.time - closedAt < PardonSeconds;
        public event Action<int> Changed;
        private float closedAt = float.NegativeInfinity;

        // Sube hasta «stars» si estaba por debajo (nunca baja).
        public void RaiseTo(int stars) => Set(Mathf.Max(Stars, stars));
        // Un atraco: sube a sus estrellas y abre el techo para seguir subiendo.
        public void RaiseHeist(int stars) { HeistStars = Mathf.Max(HeistStars, stars); RaiseTo(stars); }
        public void Clear() { HeistStars = 0; Set(0); }
        // Arresto: caso cerrado. Las estrellas vuelven a cero y empieza el perdón.
        public void CloseCase() { closedAt = Time.time; Clear(); }

        private void Set(int stars)
        {
            stars = Mathf.Clamp(stars, 0, MaxStars);
            if (stars == Stars) return;
            Stars = stars;
            Changed?.Invoke(Stars);
        }

        // Un asset conserva su estado entre partidas en el editor: cada partida empieza sin búsqueda.
        private void OnEnable() { Stars = 0; HeistStars = 0; closedAt = float.NegativeInfinity; }
    }
}
