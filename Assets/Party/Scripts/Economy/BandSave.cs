using System;
using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Player.Items;

namespace Alarma.Economy
{
    // Formato del guardado de la banda: dinero, nivel de la tienda y equipo. Leer nunca falla: lo ilegible empieza de cero.
    public static class BandSave
    {
        [Serializable]
        private sealed class Data
        {
            public int money;
            public int tier;
            public List<string> items = new List<string>();
            public List<int> counts = new List<int>();
        }

        public sealed class Loaded
        {
            public int Money;
            public ItemTier Tier = ItemTier.Starter;
            public readonly List<(ItemDefinition item, int count)> Items = new List<(ItemDefinition, int)>();
        }

        public static string Write(IBandAccount account, UnlockProgress unlocks, IEnumerable<ItemStack> stacks)
        {
            var data = new Data { money = account.Balance, tier = (int)unlocks.Highest };
            foreach (var stack in stacks)
            {
                if (stack.IsEmpty || string.IsNullOrEmpty(stack.Item.Id)) continue;
                data.items.Add(stack.Item.Id);
                data.counts.Add(stack.Count);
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
            loaded.Tier = (ItemTier)Mathf.Clamp(data.tier, (int)ItemTier.Starter, (int)ItemTier.Advanced);
            for (int i = 0; i < data.items.Count && i < data.counts.Count; i++)
            {
                var item = findItem(data.items[i]);
                if (item != null && data.counts[i] > 0) loaded.Items.Add((item, data.counts[i]));
            }
            return loaded;
        }
    }
}
