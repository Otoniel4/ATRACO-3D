using Alarma.Heist.Loot;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Une la bolsa de botín con el inventario. Desde el inicio está en la barra rápida, junto a la pistola; elegida
    // (tecla de su espacio o rueda), queda en la mano lista para robar (LootBag.Ready). Al lanzarla con G sale del
    // inventario y al recogerla del piso vuelve a la barra.
    public sealed class ReviewLootBagItem : MonoBehaviour
    {
        [SerializeField] private LootBag bag;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private ItemDefinition bagItem;

        public void Configure(LootBag lootBag, PlayerInventory items, ItemDefinition item) { bag = lootBag; inventory = items; bagItem = item; }

        private void OnEnable() { if (bag != null) bag.Changed += Sync; }
        private void OnDisable() { if (bag != null) bag.Changed -= Sync; }

        private void Start() => Sync(0);

        // En la mano = elegida en la barra y sin guardar (Holster).
        private void Update()
        {
            var items = inventory != null ? inventory.Inventory : null;
            if (bag != null) bag.Ready = bag.Owned && items != null && bagItem != null && items.ActiveStack.Item == bagItem;
        }

        private void Sync(int value)
        {
            var items = inventory != null ? inventory.Inventory : null;
            if (items == null || bagItem == null || bag == null) return;
            bool listed = items.Contains(bagItem);
            if (bag.Owned && !listed) items.AddToHotbar(bagItem);
            else if (!bag.Owned && listed) items.RemoveAll(bagItem);
        }
    }
}
