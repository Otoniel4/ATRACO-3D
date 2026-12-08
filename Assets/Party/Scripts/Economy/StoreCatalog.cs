using System;
using System.Collections.Generic;
using UnityEngine;
using Alarma.Player.Items;

namespace Alarma.Economy
{
    // Un producto de la tienda de la guarida. «Ammo»: en vez del arma, suma «Count» balas a su reserva.
    [Serializable]
    public sealed class StoreEntry
    {
        public ItemDefinition Item;
        [Min(1)] public int Count = 1;
        [Min(0)] public int Price;
        public ItemTier Tier;
        public bool Ammo;

        public string Label => Item == null ? "" : Ammo ? $"Munición {Item.DisplayName} ×{Count}" : Count > 1 ? $"{Item.DisplayName} ×{Count}" : Item.DisplayName;
    }

    // Catálogo por niveles (GDD 7.1). Agregar productos es agregar filas al asset, sin tocar código.
    [CreateAssetMenu(menuName = "Alarma/Economía/Catálogo de la tienda", fileName = "CatalogoTienda")]
    public sealed class StoreCatalog : ScriptableObject
    {
        [SerializeField] private List<StoreEntry> entries = new List<StoreEntry>();

        public IReadOnlyList<StoreEntry> Entries => entries;

        public void Configure(IEnumerable<StoreEntry> products) => entries = new List<StoreEntry>(products);
    }
}
