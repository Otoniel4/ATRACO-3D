using System;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Economy
{
    public enum PurchaseResult { Bought, Locked, NotEnoughMoney, NoRoom }

    // Regla de compra: nivel, luego dinero, luego espacio. Nunca cobra si no entrega. Con red, la valida el host.
    public static class StorePurchase
    {
        public static PurchaseResult TryBuy(StoreEntry entry, IBandAccount account, UnlockProgress unlocks, Inventory inventory, Action<StoreEntry> giveAmmo)
        {
            if (entry == null || entry.Item == null) return PurchaseResult.NoRoom;
            if (!unlocks.Allows(entry.Tier)) return PurchaseResult.Locked;
            if (account.Balance < entry.Price) return PurchaseResult.NotEnoughMoney;
            if (!entry.Ammo && inventory.RoomFor(entry.Item) < entry.Count) return PurchaseResult.NoRoom;
            if (!account.TrySpend(entry.Price) && entry.Price > 0) return PurchaseResult.NotEnoughMoney;
            if (entry.Ammo) giveAmmo?.Invoke(entry);
            // Lo comprado va a la mochila; el jugador lo arrastra al número de la barra rápida que quiera (Tab).
            else inventory.Add(entry.Item, entry.Count);
            return PurchaseResult.Bought;
        }

        public static string Describe(PurchaseResult result, StoreEntry entry) => result switch
        {
            PurchaseResult.Bought => "Comprado: " + entry.Label,
            PurchaseResult.Locked => entry.Tier == ItemTier.Mid ? "Se desbloquea al vender el botín de un local" : "Se desbloquea al vender el botín de la joyería o el banco",
            PurchaseResult.NotEnoughMoney => "No alcanza el dinero de la banda",
            _ => "La mochila está llena",
        };
    }
}
