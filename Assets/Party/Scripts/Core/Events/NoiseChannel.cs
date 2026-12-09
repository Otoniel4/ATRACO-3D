using System;
using UnityEngine;
using Alarma.Core.Contracts;

namespace Alarma.Core.Events
{
    // Scream: el grito de alguien a quien le apuntan; asusta menos que un disparo y se oye más cerca.
    // Breakage: vidrio roto, palanca o taladro; se oye como un golpe fuerte.
    public enum NoiseKind { Gunshot, Explosion, Scream, Breakage }

    // Un ruido fuerte en el mundo: dónde, hasta dónde se oye y quién lo hizo.
    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly NoiseKind Kind;
        public readonly GameObject Source;
        // Lugar insonorizado donde se hizo (la guarida); null si fue al aire libre o en un local cualquiera.
        public readonly ISoundproofArea Room;

        public NoiseEvent(Vector3 position, float radius, NoiseKind kind, GameObject source, ISoundproofArea room = null)
        {
            Position = position; Radius = radius; Kind = kind; Source = source; Room = room;
        }

        // Se hizo dentro de un lugar insonorizado: afuera nadie lo oye.
        public bool Contained => Room != null;

        // Le llega a quien está en «listener» (por distancia decide cada uno): no, si el ruido quedó encerrado en otro lugar.
        public bool Reaches(Vector3 listener) => Room == null || Room.Contains(listener);
    }

    // Canal de eventos (patrón Observer con ScriptableObject): las armas avisan los disparos y quien escucha (civiles,
    // y más adelante guardias y alerta) reacciona, sin referencias directas entre sistemas.
    [CreateAssetMenu(menuName = "Alarma/Eventos/Canal de ruido", fileName = "Ruido")]
    public sealed class NoiseChannel : ScriptableObject
    {
        public event Action<NoiseEvent> Raised;
        private static readonly Collider[] Around = new Collider[16];

        public void Raise(Vector3 position, float radius, NoiseKind kind, GameObject source)
        {
            if (radius > 0f) Raised?.Invoke(new NoiseEvent(position, radius, kind, source, RoomAt(position)));
        }

        // El lugar insonorizado que encierra el punto, si hay (su collider disparador lo contiene).
        private static ISoundproofArea RoomAt(Vector3 position)
        {
            int count = Physics.OverlapSphereNonAlloc(position, .05f, Around, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
                if (Around[i].TryGetComponent(out ISoundproofArea room) && room.Contains(position)) return room;
            return null;
        }
    }
}
