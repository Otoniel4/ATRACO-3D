using System;
using UnityEngine;

namespace Alarma.Player.Items
{
    // Reglas de la barra rápida y tamaño de la mochila. El GDD 8.2 fijaba un tipo por espacio; Alain pidió espacios libres.
    // Cambiar las reglas es editar este asset, no el código.
    [CreateAssetMenu(menuName = "Alarma/Inventario/Reglas", fileName = "InventoryRules")]
    public sealed class InventoryRules : ScriptableObject
    {
        [Serializable]
        public struct SlotRule
        {
            [Tooltip("Acepta cualquier tipo de objeto.")] public bool any;
            public ItemCategory category;
            [Tooltip("Lo que se muestra en el espacio vacío.")] public string label;
        }

        // Alain (2026-12-08): los 5 espacios son libres; el jugador arrastra cada objeto adonde quiera.
        [SerializeField] private SlotRule[] hotbar =
        {
            new SlotRule { any = true }, new SlotRule { any = true }, new SlotRule { any = true },
            new SlotRule { any = true }, new SlotRule { any = true },
        };
        [SerializeField, Min(1)] private int backpackSize = 20;

        public int HotbarSize => hotbar.Length;
        public int BackpackSize => backpackSize;
        public string Label(int slot) => hotbar[slot].label;
        public bool Accepts(int slot, ItemCategory category)
            => category != ItemCategory.Equipment && (hotbar[slot].any || hotbar[slot].category == category);
    }
}
