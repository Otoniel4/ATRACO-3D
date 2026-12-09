using Alarma.Heist.Loot;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Une la bolsa de botín con el inventario. Se compra en la tienda: cuando aparece en el inventario la bolsa pasa a
    // ser del jugador (LootBag.Acquire) y va a la barra rápida; elegida
    // (tecla de su espacio o rueda), queda en la mano lista para robar (LootBag.Ready). Al pulsar E frente a una caja,
    // vitrina o caja fuerte sin la bolsa en la mano, se saca sola (aunque esté en la mochila). Al lanzarla con G sale
    // del inventario y al recogerla del piso vuelve a la barra.
    public sealed class ReviewLootBagItem : MonoBehaviour
    {
        [SerializeField] private LootBag bag;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private ItemDefinition bagItem;

        public void Configure(LootBag lootBag, PlayerInventory items, ItemDefinition item) { bag = lootBag; inventory = items; bagItem = item; }

        private ReviewInteraction interaction;
        private Inventory watched;

        private void OnEnable()
        {
            if (bag != null) bag.Changed += Sync;
            interaction = GetComponent<ReviewInteraction>();
            if (interaction != null) interaction.RefusedPress += DrawForLoot;
        }

        private void OnDisable()
        {
            if (bag != null) bag.Changed -= Sync;
            if (interaction != null) interaction.RefusedPress -= DrawForLoot;
            if (watched != null) watched.Changed -= OnInventory;
            watched = null;
        }

        // Compró la bolsa (o volvió del guardado): ahora es suya.
        private void OnInventory()
        {
            if (bag != null && !bag.Owned && watched != null && bagItem != null && watched.Contains(bagItem)) bag.Acquire();
        }

        // E sobre algo de donde se saca botín: la bolsa pasa a la mano; la siguiente E (mantenida) ya roba.
        private void DrawForLoot(Alarma.Core.Contracts.IInteractable target)
        {
            var items = inventory != null ? inventory.Inventory : null;
            if (!(target is Alarma.Core.Contracts.IGrabSource) || bag == null || !bag.Owned || bag.Ready || items == null) return;
            items.Draw(bagItem);
        }

        private void Start() => Sync(0);

        // En la mano = elegida en la barra y sin guardar (Holster).
        private void Update()
        {
            var items = inventory != null ? inventory.Inventory : null;
            if (items != null && watched != items)
            {
                if (watched != null) watched.Changed -= OnInventory;
                watched = items;
                watched.Changed += OnInventory;
                OnInventory();
            }
            if (bag != null) bag.Ready = bag.Owned && items != null && bagItem != null && items.ActiveStack.Item == bagItem;
        }

        private void Sync(int value)
        {
            var items = inventory != null ? inventory.Inventory : null;
            if (items == null || bagItem == null || bag == null) return;
            bool listed = items.Contains(bagItem);
            // En el inventario sin ser suya todavía: la compró o vino del guardado (no la lanzó).
            if (!bag.Owned && listed && !bag.Thrown) { bag.Acquire(); return; }
            if (bag.Owned && !listed) items.AddToHotbar(bagItem);
            else if (!bag.Owned && listed) items.RemoveAll(bagItem);
        }
    }
}
