using System.Collections.Generic;
using Alarma.Player.Items;
using NUnit.Framework;
using UnityEngine;

namespace Alarma.Economy.Tests
{
    // Tienda de la guarida (GDD 7.1): nivel, luego dinero, luego espacio; nunca cobra si no entrega.
    public sealed class StoreTests
    {
        private readonly List<ScriptableObject> created = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in created) Object.DestroyImmediate(asset);
            created.Clear();
        }

        [Test]
        public void LockedTierRefuses()
        {
            var account = new BandAccount(5000);
            var entry = Entry("escopeta", ItemCategory.Weapon, 2500, ItemTier.Mid);
            Assert.AreEqual(PurchaseResult.Locked, StorePurchase.TryBuy(entry, account, new UnlockProgress(), Inventory(), null));
            Assert.AreEqual(5000, account.Balance);
        }

        [Test]
        public void NotEnoughMoneyRefuses()
        {
            var account = new BandAccount(100);
            var entry = Entry("palanca", ItemCategory.Tool, 300, ItemTier.Starter);
            Assert.AreEqual(PurchaseResult.NotEnoughMoney, StorePurchase.TryBuy(entry, account, new UnlockProgress(), Inventory(), null));
            Assert.AreEqual(100, account.Balance);
        }

        [Test]
        public void BuyChargesAndGives()
        {
            var account = new BandAccount(500);
            var inventory = Inventory();
            var entry = Entry("palanca", ItemCategory.Tool, 300, ItemTier.Starter);
            Assert.AreEqual(PurchaseResult.Bought, StorePurchase.TryBuy(entry, account, new UnlockProgress(), inventory, null));
            Assert.AreEqual(200, account.Balance);
            Assert.IsTrue(inventory.Contains(entry.Item));
        }

        [Test]
        public void NewToolGoesToBackpack()
        {
            var inventory = Inventory();
            var entry = Entry("palanca", ItemCategory.Tool, 300, ItemTier.Starter);
            StorePurchase.TryBuy(entry, new BandAccount(500), new UnlockProgress(), inventory, null);
            for (int slot = 0; slot < inventory.HotbarSize; slot++)
                Assert.AreNotEqual(entry.Item, inventory.Hotbar(slot).Item, "lo comprado no se coloca solo en la barra");
            Assert.AreEqual(entry.Item, inventory.Backpack(0).Item, "va a la mochila para arrastrarlo a la barra");
        }

        [Test]
        public void GuideFindsStageOfItem()
        {
            var guide = ScriptableObject.CreateInstance<HeistGuide>();
            created.Add(guide);
            guide.Configure(new[]
            {
                new HeistStage { Title = "Minimarket", Items = new[] { "bolsa_botin", "pistola" } },
                new HeistStage { Title = "Joyería", Stars = 3, Items = new[] { "cortavidrios" } },
            }, "");
            Assert.AreEqual(0, guide.StageOf("pistola"));
            Assert.AreEqual(1, guide.StageOf("cortavidrios"));
            Assert.AreEqual(-1, guide.StageOf("termita"));
        }

        [Test]
        public void NoRoomDoesNotCharge()
        {
            var account = new BandAccount(10000);
            var inventory = Inventory();
            var filler = Entry("piedra", ItemCategory.Tool, 0, ItemTier.Starter).Item;
            inventory.Add(filler, 1000); // llena toda la mochila
            var entry = Entry("palanca", ItemCategory.Tool, 300, ItemTier.Starter);
            Assert.AreEqual(PurchaseResult.NoRoom, StorePurchase.TryBuy(entry, account, new UnlockProgress(), inventory, null));
            Assert.AreEqual(10000, account.Balance);
        }

        [Test]
        public void AmmoGoesToThePouchNotTheBackpack()
        {
            var account = new BandAccount(500);
            var inventory = Inventory();
            var entry = Entry("pistola", ItemCategory.Weapon, 100, ItemTier.Starter);
            entry.Ammo = true;
            entry.Count = 10;
            StoreEntry given = null;
            Assert.AreEqual(PurchaseResult.Bought, StorePurchase.TryBuy(entry, account, new UnlockProgress(), inventory, e => given = e));
            Assert.AreSame(entry, given);
            Assert.IsFalse(inventory.Contains(entry.Item));
            Assert.AreEqual(400, account.Balance);
        }

        private Inventory Inventory()
        {
            var rules = ScriptableObject.CreateInstance<InventoryRules>();
            created.Add(rules);
            return new Inventory(rules);
        }

        private StoreEntry Entry(string id, ItemCategory category, int price, ItemTier tier)
        {
            var item = ScriptableObject.CreateInstance<ItemDefinition>();
            item.Configure(id, id, "", category, tier, 1, null, null, HoldStyle.OneHandUpright);
            created.Add(item);
            return new StoreEntry { Item = item, Count = 1, Price = price, Tier = tier };
        }
    }
}
