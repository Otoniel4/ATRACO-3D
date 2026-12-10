using System;
using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Settings;
using Alarma.Player.Items;
using Alarma.Player.Masks;

namespace Alarma.Economy
{
    // Economía de la banda en la escena: la cuenta, el nivel de la tienda y su guardado. Carga al empezar y guarda cuando
    // se lo piden (venta, compra, entrar a la guarida). Con red, vive solo en el host.
    [DefaultExecutionOrder(-50)]
    public sealed class BandEconomy : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField, Tooltip("Objetos que se pueden guardar (por Id).")] private ItemDefinition[] knownItems = Array.Empty<ItemDefinition>();
        [SerializeField, Tooltip("Notoriedad que se carga y se guarda con la banda.")] private Notoriety notoriety;
        [SerializeField, Min(0), Tooltip("Dinero de una banda nueva (sin guardado).")] private int startingMoney = 1000;
        [SerializeField, Tooltip("Máscaras compradas, que se cargan y se guardan con la banda.")] private MaskWardrobe masks;
        private IProgressStore store;
        private BandAccount account;
        // Equipo guardado: se agrega en Start, después de que el inventario se arma, sin duplicar el inicial.
        private List<(ItemDefinition item, int count)> pendingItems;
        private List<int> pendingSlots;

        public IBandAccount Account => account;
        public UnlockProgress Unlocks { get; private set; }

        public void Configure(PlayerInventory playerInventory, IEnumerable<ItemDefinition> items)
        {
            inventory = playerInventory;
            knownItems = new List<ItemDefinition>(items).ToArray();
        }

        // Para usar otro guardado (pruebas, Cloud Save más adelante); por defecto, archivo local.
        public void UseStore(IProgressStore progressStore) => store = progressStore;

        public void UseNotoriety(Notoriety bandNotoriety) => notoriety = bandNotoriety;

        public void UseMasks(MaskWardrobe wardrobe) => masks = wardrobe;

        public MaskWardrobe Masks => masks;

        public void UseStartingMoney(int amount) => startingMoney = Mathf.Max(0, amount);

        private void Awake()
        {
            store ??= new JsonFileProgressStore();
            bool saved = store.TryLoad(out var json);
            var loaded = BandSave.Read(saved ? json : null, Find);
            // Banda nueva: empieza sin equipo y con el dinero justo para comprar la bolsa y la pistola.
            account = new BandAccount(saved ? loaded.Money : startingMoney);
            Unlocks = new UnlockProgress();
            Unlocks.Unlock(loaded.Tier);
            pendingItems = loaded.Items;
            pendingSlots = loaded.Slots;
            if (notoriety != null) notoriety.Restore(loaded.Heists);
            if (masks != null) masks.Restore(loaded.Masks, loaded.Mask);
        }

        private void Start()
        {
            if (inventory == null || inventory.Inventory == null || pendingItems == null) return;
            // Cada objeto vuelve a donde lo dejó el jugador: su número de la barra rápida o la mochila.
            for (int i = 0; i < pendingItems.Count; i++)
            {
                var (item, count) = pendingItems[i];
                int missing = count - inventory.Inventory.CountOf(item);
                if (missing > 0) inventory.Inventory.Place(item, missing, i < pendingSlots.Count ? pendingSlots[i] : -1);
            }
            pendingItems = null;
        }

        public void SaveNow()
        {
            if (account == null || store == null) return;
            var stacks = inventory != null && inventory.Inventory != null ? inventory.Inventory.Layout() : Array.Empty<(ItemStack, int)>();
            store.Save(BandSave.Write(account, Unlocks, stacks, notoriety != null ? notoriety.Heists : 0,
                masks != null ? masks.OwnedIds : null, masks != null && masks.Selected != null ? masks.Selected.Id : null));
        }

        // «Nueva partida»: borra el guardado; el estado de la escena se reinicia al recargar.
        public void ResetProgress() => store?.Delete();

        private ItemDefinition Find(string id) => Array.Find(knownItems, item => item != null && item.Id == id);
    }
}
