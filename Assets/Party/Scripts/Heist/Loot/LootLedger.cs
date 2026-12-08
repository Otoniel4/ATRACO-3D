using System;
using System.Collections.Generic;

namespace Alarma.Heist.Loot
{
    // Registro de lo que lleva la bolsa, por local. «Limpio» se decide al vender: una alarma posterior al robo lo ensucia.
    public sealed class LootLedger
    {
        // Entrada con su sondeo de alarma; pasa intacta a la bolsa lanzada y de vuelta.
        public sealed class Entry
        {
            public readonly string PlaceKind;
            public readonly int Amount;
            private readonly Func<bool> alarmed;

            public Entry(string placeKind, int amount, Func<bool> wasAlarmed) { PlaceKind = placeKind; Amount = amount; alarmed = wasAlarmed; }
            public LootLot Resolve() => new LootLot(PlaceKind, Amount, alarmed == null || !alarmed());
        }

        private readonly List<Entry> entries = new List<Entry>();
        public int Value { get; private set; }

        public void Add(string placeKind, int amount, Func<bool> wasAlarmed)
        {
            if (amount <= 0) return;
            entries.Add(new Entry(placeKind, amount, wasAlarmed));
            Value += amount;
        }

        public void AddEntries(IEnumerable<Entry> moved)
        {
            foreach (var entry in moved)
            {
                entries.Add(entry);
                Value += entry.Amount;
            }
        }

        public IReadOnlyList<LootLot> Snapshot() => entries.ConvertAll(e => e.Resolve());

        public IReadOnlyList<LootLot> TakeAll()
        {
            var lots = Snapshot();
            Clear();
            return lots;
        }

        public IReadOnlyList<Entry> TakeEntries()
        {
            var moved = entries.ToArray();
            Clear();
            return moved;
        }

        public void Clear() { entries.Clear(); Value = 0; }
    }
}
