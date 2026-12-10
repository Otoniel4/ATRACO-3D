using System;
using UnityEngine;

namespace Alarma.Core.Events
{
    public enum CasualtyKind { Civilian, Guard, Officer }

    // Aviso de una muerte en la ciudad (patrón Observer, como GameSounds): quien muere avisa quién lo mató y quien
    // escucha (la búsqueda policial) decide qué hacer. Con red, solo el host lo usa.
    public static class Casualties
    {
        public static event Action<CasualtyKind, GameObject> Killed;

        public static void Report(CasualtyKind kind, GameObject killer) => Killed?.Invoke(kind, killer);

        // Sin recarga de dominio en el editor, los oyentes de la partida anterior no deben quedar colgados.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Killed = null;
    }
}
