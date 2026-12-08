using System.Collections.Generic;
using UnityEngine;
using Alarma.Heist.Loot;

namespace Alarma.Economy
{
    // Lo que paga el reducidor: el valor del botín más el bono de los lotes de golpes sin alarma.
    public static class HeistPayout
    {
        public static int Bonus(IEnumerable<LootLot> lots, EconomySettings settings)
        {
            int bonus = 0;
            foreach (var lot in lots)
                if (lot.Clean) bonus += Mathf.FloorToInt(lot.Amount * settings.BonusFor(lot.PlaceKind));
            return bonus;
        }

        public static int Total(IEnumerable<LootLot> lots, EconomySettings settings)
        {
            int value = 0;
            foreach (var lot in lots) value += lot.Amount;
            return value + Bonus(lots, settings);
        }
    }
}
