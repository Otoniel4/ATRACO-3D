using System;
using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Economy
{
    // Formato del guardado de la banda: dinero, nivel de la tienda, atracos exitosos (notoriedad) y equipo. Leer nunca falla: lo ilegible empieza de cero.
    public static class BandSave
    {
        [Serializable]
        private sealed class Data
        {
            public int money;
            public int tier;
            public int heists;
            public List<string> items = new List<string>();
            public List<int> counts = new List<int>();
            public List<int> slots = new List<int>(); // espacio de la barra rápida (0 a 4) o -1 en la mochila
            public List<string> masks = new List<string>(); // máscaras compradas (Id)
            public string mask;                             // la elegida
        }

        public sealed class Loaded
        {
            public int Money;
            public ItemTier Tier = ItemTier.Starter;
            public int Heists;
            public readonly List<(ItemDefinition item, int count)> Items = new List<(ItemDefinition, int)>();
            // Dónde estaba cada objeto de Items: espacio de la barra o -1 (mochila, y los guardados viejos).
            public readonly List<int> Slots = new List<int>();
            public readonly List<string> Masks = new List<string>();
            public string Mask;
        }

        public static string Write(IBandAccount account, UnlockProgress unlocks, IEnumerable<ItemStack> stacks, int heists = 0)
        {
            var placed = new List<(ItemStack, int)>();
            foreach (var stack in stacks) placed.Add((stack, -1));
            return Write(account, unlocks, placed, heists);
        }

        // Con el espacio de cada objeto: al volver, lo que estaba en la barra rápida vuelve al mismo número.
        public static string Write(IBandAccount account, UnlockProgress unlocks, IEnumerable<(ItemStack stack, int slot)> stacks, int heists = 0,
            IEnumerable<string> masks = null, string mask = null)
        {
            var data = new Data { money = account.Balance, tier = (int)unlocks.Highest, heists = Mathf.Max(0, heists), mask = mask };
            if (masks != null) data.masks.AddRange(masks);
            foreach (var (stack, slot) in stacks)
            {
                if (stack.IsEmpty || string.IsNullOrEmpty(stack.Item.Id)) continue;
                data.items.Add(stack.Item.Id);
                data.counts.Add(stack.Count);
                data.slots.Add(slot);
            }
            return JsonUtility.ToJson(data);
        }

        public static Loaded Read(string json, Func<string, ItemDefinition> findItem)
        {
            var loaded = new Loaded();
            if (string.IsNullOrWhiteSpace(json)) return loaded;
            Data data;
            try { data = JsonUtility.FromJson<Data>(json); }
            catch (ArgumentException) { return loaded; }
            if (data == null) return loaded;
            loaded.Money = Mathf.Max(0, data.money);
            loaded.Heists = Mathf.Max(0, data.heists);
            loaded.Tier = (ItemTier)Mathf.Clamp(data.tier, (int)ItemTier.Starter, (int)ItemTier.Advanced);
            if (data.masks != null) loaded.Masks.AddRange(data.masks);
            loaded.Mask = data.mask;
            for (int i = 0; i < data.items.Count && i < data.counts.Count; i++)
            {
                var item = findItem(data.items[i]);
                if (item == null || data.counts[i] <= 0) continue;
                loaded.Items.Add((item, data.counts[i]));
                loaded.Slots.Add(data.slots != null && i < data.slots.Count ? data.slots[i] : -1);
            }
            return loaded;
        }
    }
}
