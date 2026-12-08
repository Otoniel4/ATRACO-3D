using System.Linq;
using Alarma.Heist.Loot;
using NUnit.Framework;

namespace Alarma.Economy.Tests
{
    // El botín recuerda de qué local salió y si ese golpe hizo sonar la alarma (bono por golpe limpio).
    public sealed class LootLedgerTests
    {
        [Test]
        public void KeepsOriginPerLot()
        {
            var ledger = new LootLedger();
            ledger.Add("joyeria", 650, () => false);
            ledger.Add("minimarket", 200, null);
            var lots = ledger.Snapshot();
            Assert.AreEqual(850, ledger.Value);
            Assert.AreEqual("joyeria", lots[0].PlaceKind);
            Assert.IsTrue(lots.All(l => l.Clean));
        }

        [Test]
        public void AlarmAfterRobberyMakesLotDirty()
        {
            bool alarm = false;
            var ledger = new LootLedger();
            ledger.Add("banco", 3000, () => alarm);
            alarm = true;
            Assert.IsFalse(ledger.Snapshot()[0].Clean);
        }

        [Test]
        public void RestockDoesNotCleanOldLoot()
        {
            // El sondeo queda atado al golpe del robo: la reposición abre otro golpe y no lo limpia.
            var place = new HeistRecord();
            var ledger = new LootLedger();
            ledger.Add("joyeria", 650, place.Probe());
            place.MarkAlarm();
            place.BeginNextHeist();
            Assert.IsFalse(ledger.Snapshot()[0].Clean);
            Assert.IsFalse(place.Probe()(), "El golpe nuevo empieza limpio.");
        }

        [Test]
        public void TakeAllEmpties()
        {
            var ledger = new LootLedger();
            ledger.Add("minimarket", 300, null);
            Assert.AreEqual(1, ledger.TakeAll().Count);
            Assert.AreEqual(0, ledger.TakeAll().Count);
            Assert.AreEqual(0, ledger.Value);
        }

        [Test]
        public void ThrowAndPickUpKeepsLots()
        {
            bool alarm = false;
            var bag = new LootLedger();
            bag.Add("joyeria", 650, () => alarm);
            var dropped = bag.TakeEntries();
            Assert.AreEqual(0, bag.Value);
            alarm = true;
            var picked = new LootLedger();
            picked.AddEntries(dropped);
            Assert.AreEqual(650, picked.Value);
            Assert.AreEqual("joyeria", picked.Snapshot()[0].PlaceKind);
            Assert.IsFalse(picked.Snapshot()[0].Clean);
        }
    }
}
