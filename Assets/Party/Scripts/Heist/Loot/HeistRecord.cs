using System;
using System.Collections.Generic;

namespace Alarma.Heist.Loot
{
    // Historia de golpes de un local: cada reposición abre un golpe nuevo y se recuerda cuáles hicieron sonar la alarma.
    public sealed class HeistRecord
    {
        private readonly HashSet<int> alarmed = new HashSet<int>();
        public int Current { get; private set; }

        public void MarkAlarm() => alarmed.Add(Current);
        public void BeginNextHeist() => Current++;

        // Sondeo atado al golpe actual: el botín robado ahora pregunta siempre por este golpe.
        public Func<bool> Probe()
        {
            int heist = Current;
            return () => alarmed.Contains(heist);
        }
    }
}
