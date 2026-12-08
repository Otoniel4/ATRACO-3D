using System;
using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Economy
{
    // Economía de la banda en la escena: la cuenta, el nivel de la tienda y su guardado. Carga al empezar y guarda cuando
    // se lo piden (venta, compra, entrar a la guarida). Con red, vive solo en el host.
    [DefaultExecutionOrder(-50)]
    public sealed class BandEconomy : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField, Tooltip("Objetos que se pueden guardar (por Id).")] private ItemDefinition[] knownItems = Array.Empty<ItemDefinition>();
        private IProgressStore store;
        private BandAccount account;
        // Equipo guardado: se agrega en Start, después de que el inventario se arma, sin duplicar el inicial.
        private List<(ItemDefinition item, int count)> pendingItems;

        public IBandAccount Account => account;
        public UnlockProgress Unlocks { get; private set; }

        public void Configure(PlayerInventory playerInventory, IEnumerable<ItemDefinition> items)
        {
            inventory = playerInventory;
            knownItems = new List<ItemDefinition>(items).ToArray();
        }

        // Para usar otro guardado (pruebas, Cloud Save más adelante); por defecto, archivo local.
        public void UseStore(IProgressStore progressStore) => store = progressStore;

        private void Awake()
        {
            store ??= new JsonFileProgressStore();
            var loaded = BandSave.Read(store.TryLoad(out var json) ? json : null, Find);
            account = new BandAccount(loaded.Money);
            Unlocks = new UnlockProgress();
            Unlocks.Unlock(loaded.Tier);
            pendingItems = loaded.Items;
        }

        private void Start()
        {
            if (inventory == null || inventory.Inventory == null || pendingItems == null) return;
            foreach (var (item, count) in pendingItems)
            {
                int missing = count - inventory.Inventory.CountOf(item);
                if (missing > 0) inventory.Inventory.Add(item, missing);
            }
            pendingItems = null;
        }

        public void SaveNow()
        {
            if (account == null || store == null) return;
            var stacks = inventory != null && inventory.Inventory != null ? inventory.Inventory.AllStacks() : Array.Empty<ItemStack>();
            store.Save(BandSave.Write(account, Unlocks, stacks));
        }

        // «Nueva partida»: borra el guardado; el estado de la escena se reinicia al recargar.
        public void ResetProgress() => store?.Delete();

        private ItemDefinition Find(string id) => Array.Find(knownItems, item => item != null && item.Id == id);
    }
}
