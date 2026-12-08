using Alarma.Heist.Loot;
using Alarma.Player.Items;
using NUnit.Framework;
using UnityEngine;

namespace Alarma.Economy.Tests
{
    // Cuenta de la banda, pago con bono por golpe limpio y niveles de la tienda (GDD 3 y 7).
    public sealed class EconomyTests
    {
        private EconomySettings settings;

        [SetUp] public void SetUp() => settings = ScriptableObject.CreateInstance<EconomySettings>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(settings);

        [Test]
        public void DepositAndSpend()
        {
            var account = new BandAccount();
            account.Deposit(1000);
            Assert.IsTrue(account.TrySpend(600));
            Assert.AreEqual(400, account.Balance);
            Assert.IsFalse(account.TrySpend(500));
            Assert.AreEqual(400, account.Balance);
        }

        [Test]
        public void PayUpToNeverGoesNegative()
        {
            var account = new BandAccount(300);
            Assert.AreEqual(300, account.PayUpTo(500));
            Assert.AreEqual(0, account.Balance);
        }

        [Test]
        public void NegativeAmountsIgnored()
        {
            var account = new BandAccount(100);
            account.Deposit(-5);
            Assert.IsFalse(account.TrySpend(-5));
            Assert.AreEqual(100, account.Balance);
        }

        [Test]
        public void CleanBonusOnlyOnCleanLots()
        {
            var lots = new[] { new LootLot("joyeria", 1000, true), new LootLot("minimarket", 400, false) };
            Assert.AreEqual(1800, HeistPayout.Total(lots, settings));
            Assert.AreEqual(400, HeistPayout.Bonus(lots, settings));
        }

        [Test]
        public void BonusTable()
        {
            Assert.AreEqual(.25f, settings.BonusFor("minimarket"), 1e-4f);
            Assert.AreEqual(.30f, settings.BonusFor("supermercado"), 1e-4f);
            Assert.AreEqual(.40f, settings.BonusFor("joyeria"), 1e-4f);
            Assert.AreEqual(.60f, settings.BonusFor("banco"), 1e-4f);
            Assert.AreEqual(.25f, settings.BonusFor("comida"), 1e-4f);
        }

        [Test]
        public void UnlockNeverLowers()
        {
            var unlocks = new UnlockProgress();
            Assert.IsTrue(unlocks.Allows(ItemTier.Starter));
            Assert.IsFalse(unlocks.Allows(ItemTier.Mid));
            unlocks.Unlock(ItemTier.Advanced);
            unlocks.Unlock(ItemTier.Mid);
            Assert.AreEqual(ItemTier.Advanced, unlocks.Highest);
            Assert.IsTrue(unlocks.Allows(ItemTier.Mid));
        }

        [Test]
        public void SellDepositsAndUnlocks()
        {
            var account = new BandAccount(0);
            var unlocks = new UnlockProgress();
            int paid = Fence.Sell(new[] { new LootLot("joyeria", 1000, true) }, account, unlocks, settings);
            Assert.AreEqual(1400, paid);
            Assert.AreEqual(1400, account.Balance);
            Assert.AreEqual(ItemTier.Advanced, unlocks.Highest);
        }

        [Test]
        public void SellSmallShopUnlocksMid()
        {
            var unlocks = new UnlockProgress();
            Fence.Sell(new[] { new LootLot("minimarket", 300, false) }, new BandAccount(), unlocks, settings);
            Assert.AreEqual(ItemTier.Mid, unlocks.Highest);
        }

        [Test]
        public void SellNothingPaysZero()
        {
            var account = new BandAccount(50);
            var unlocks = new UnlockProgress();
            Assert.AreEqual(0, Fence.Sell(new LootLot[0], account, unlocks, settings));
            Assert.AreEqual(50, account.Balance);
            Assert.AreEqual(ItemTier.Starter, unlocks.Highest);
        }

        [Test]
        public void FencePromptSaysWhatToDo()
        {
            Assert.AreEqual("Reducidor: tráeme botín", Fence.Prompt(0, false));
            Assert.AreEqual("Vender botín ($1,250)", Fence.Prompt(1250, false));
            Assert.AreEqual("Piérdele el rastro a la policía primero", Fence.Prompt(1250, true));
        }
    }
}
