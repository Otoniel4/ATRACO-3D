using System;
using UnityEngine;
using Alarma.Player.Items;

namespace Alarma.Economy
{
    // Bono por golpe limpio según el local y qué nivel de la tienda abre venderle su botín (GDD 3 y 7.1).
    [CreateAssetMenu(menuName = "Alarma/Economía/Ajustes", fileName = "Economia")]
    public sealed class EconomySettings : ScriptableObject
    {
        [Serializable]
        private struct PlaceRule
        {
            public string kind;
            [Range(0f, 1f)] public float cleanBonus;
            public ItemTier unlocks;
        }

        [SerializeField, Tooltip("Locales chicos sin regla propia (minimarket, comida, ropa…).")] private float defaultBonus = .25f;
        [SerializeField] private PlaceRule[] rules =
        {
            new PlaceRule { kind = "supermercado", cleanBonus = .30f, unlocks = ItemTier.Mid },
            new PlaceRule { kind = "joyeria", cleanBonus = .40f, unlocks = ItemTier.Advanced },
            new PlaceRule { kind = "banco", cleanBonus = .60f, unlocks = ItemTier.Advanced },
        };

        public float BonusFor(string placeKind) => Find(placeKind, out var rule) ? rule.cleanBonus : defaultBonus;

        // Vender botín de cualquier local abre al menos el nivel medio.
        public ItemTier TierUnlockedBy(string placeKind) => Find(placeKind, out var rule) ? rule.unlocks : ItemTier.Mid;

        private bool Find(string kind, out PlaceRule found)
        {
            foreach (var rule in rules)
                if (rule.kind == kind) { found = rule; return true; }
            found = default;
            return false;
        }
    }
}
