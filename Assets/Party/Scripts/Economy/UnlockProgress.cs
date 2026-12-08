using System;
using Alarma.Player.Items;

namespace Alarma.Economy
{
    // Nivel de la tienda alcanzado por la banda (GDD 7.1). Solo sube.
    public sealed class UnlockProgress
    {
        public ItemTier Highest { get; private set; } = ItemTier.Starter;
        public event Action Changed;

        public bool Allows(ItemTier tier) => tier <= Highest;

        public void Unlock(ItemTier tier)
        {
            if (tier <= Highest) return;
            Highest = tier;
            Changed?.Invoke();
        }
    }
}
