using System.Collections.Generic;
using Alarma.Player.Items;
using NUnit.Framework;
using UnityEngine;

namespace Alarma.Economy.Tests
{
    // Guardado de la banda: dinero, nivel de la tienda y equipo; un archivo ausente o roto empieza de cero.
    public sealed class ProgressStoreTests
    {
        private readonly List<ScriptableObject> created = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in created) Object.DestroyImmediate(asset);
            created.Clear();
        }

        [Test]
        public void RoundTrip()
        {
            var crowbar = Item("palanca");
            var ties = Item("bridas");
            var account = new BandAccount(1234);
            var unlocks = new UnlockProgress();
            unlocks.Unlock(ItemTier.Mid);
            string json = BandSave.Write(account, unlocks, new[] { new ItemStack(crowbar, 1), new ItemStack(ties, 5) });
            var loaded = BandSave.Read(json, id => id == "palanca" ? crowbar : id == "bridas" ? ties : null);
            Assert.AreEqual(1234, loaded.Money);
            Assert.AreEqual(ItemTier.Mid, loaded.Tier);
            Assert.AreEqual(2, loaded.Items.Count);
            Assert.AreEqual(ties, loaded.Items[1].item);
            Assert.AreEqual(5, loaded.Items[1].count);
        }

        [Test]
        public void MissingSaveStartsFresh()
        {
            var loaded = BandSave.Read(null, _ => null);
            Assert.AreEqual(0, loaded.Money);
            Assert.AreEqual(ItemTier.Starter, loaded.Tier);
            Assert.AreEqual(0, loaded.Items.Count);
        }

        [Test]
        public void CorruptSaveStartsFresh()
        {
            var loaded = BandSave.Read("{no json", _ => null);
            Assert.AreEqual(0, loaded.Money);
            Assert.AreEqual(ItemTier.Starter, loaded.Tier);
        }

        [Test]
        public void UnknownItemsAreSkipped()
        {
            var crowbar = Item("palanca");
            string json = BandSave.Write(new BandAccount(10), new UnlockProgress(), new[] { new ItemStack(crowbar, 1) });
            Assert.AreEqual(0, BandSave.Read(json, _ => null).Items.Count);
        }

        private ItemDefinition Item(string id)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Configure(id, id, "", ItemCategory.Tool, ItemTier.Starter, 10, null, null, HoldStyle.OneHandUpright);
            created.Add(item);
            return item;
        }

        [Test]
        public void HotbarSlotsSurviveTheSave()
        {
            var crowbar = Item("palanca");
            string json = BandSave.Write(new BandAccount(10), new UnlockProgress(), new[] { (new ItemStack(crowbar, 1), 3) });
            var loaded = BandSave.Read(json, id => id == "palanca" ? crowbar : null);
            Assert.AreEqual(3, loaded.Slots[0], "vuelve al mismo número de la barra rápida");
            Assert.AreEqual(-1, BandSave.Read("{\"items\":[\"palanca\"],\"counts\":[1]}", id => crowbar).Slots[0], "un guardado viejo va a la mochila");
        }
    }
}
