using System.Collections.Generic;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Códigos de caja fuerte que el jugador ya leyó en una nota.
    public sealed class SafeCodeBook : MonoBehaviour
    {
        private readonly HashSet<Safe> known = new HashSet<Safe>();

        public void Learn(Safe safe) { if (safe != null) known.Add(safe); }
        public bool Knows(Safe safe) => known.Contains(safe);
    }
}
