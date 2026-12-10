using Alarma.Core.Contracts;
using Alarma.Player.Masks;

namespace Alarma.Economy
{
    public enum MaskPurchaseResult { Bought, Owned, NotEnoughMoney }

    // Regla de compra de una máscara: una sola vez cada una, con el dinero de la banda. Nunca cobra si no entrega.
    // Con red, la valida el host.
    public static class MaskPurchase
    {
        public static MaskPurchaseResult TryBuy(MaskDefinition mask, IBandAccount account, MaskWardrobe wardrobe)
        {
            if (wardrobe.Owns(mask)) return MaskPurchaseResult.Owned;
            if (!account.TrySpend(mask.Price)) return MaskPurchaseResult.NotEnoughMoney;
            wardrobe.Add(mask);
            wardrobe.Select(mask);
            return MaskPurchaseResult.Bought;
        }

        public static string Describe(MaskPurchaseResult result, MaskDefinition mask) => result switch
        {
            MaskPurchaseResult.Bought => $"Compraste: {mask.DisplayName}. Pulsa Q para ponértela o quitártela.",
            MaskPurchaseResult.Owned => $"Ya tienes {mask.DisplayName}.",
            _ => $"No alcanza el dinero de la banda para {mask.DisplayName}.",
        };
    }
}
