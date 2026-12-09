using Alarma.Core.Contracts;
using Alarma.Core.Settings;
using NUnit.Framework;
using UnityEngine;

namespace Alarma.Economy.Tests
{
    // Notoriedad: cada atraco exitoso la sube, el reto crece y se guarda con la banda. Aguante a los puñetazos.
    public sealed class NotorietyTests
    {
        private Notoriety notoriety;

        [SetUp] public void SetUp() => notoriety = ScriptableObject.CreateInstance<Notoriety>();
        [TearDown] public void TearDown() => Object.DestroyImmediate(notoriety);

        [Test]
        public void EachHeistMakesTheNextHarderAndBetterPaid()
        {
            Assert.AreEqual(0, notoriety.Level);
            Assert.AreEqual(1f, notoriety.OfficerScale);
            Assert.IsTrue(notoriety.RecordHeist(), "el primer atraco sube a nivel 1");
            Assert.AreEqual(1, notoriety.Level);
            Assert.Greater(notoriety.OfficerScale, 1f);
            Assert.Greater(notoriety.RewardScale, 1f);
            notoriety.RecordHeist(); notoriety.RecordHeist(); notoriety.RecordHeist();
            Assert.AreEqual(3, notoriety.Level);
            Assert.AreEqual(1, notoriety.ExtraStars, "desde el nivel 2 cada golpe da una estrella más");
        }

        [Test]
        public void LevelStopsAtMaximum()
        {
            notoriety.Restore(50);
            Assert.AreEqual(Notoriety.MaxLevel, notoriety.Level);
            Assert.AreEqual(0, notoriety.HeistsToNext);
            Assert.IsFalse(notoriety.RecordHeist());
        }

        [Test]
        public void HeistsAreSavedWithTheBand()
        {
            string json = BandSave.Write(new BandAccount(10), new UnlockProgress(), new Player.Items.ItemStack[0], 4);
            Assert.AreEqual(4, BandSave.Read(json, _ => null).Heists);
            Assert.AreEqual(0, BandSave.Read("{\"money\":5}", _ => null).Heists, "un guardado viejo empieza sin notoriedad");
        }

        [Test]
        public void PunchesKnockOutOnlyWhenTheyAddUp()
        {
            var tally = new StrikeTally();
            Assert.IsFalse(tally.Hit(1f, 3f));
            Assert.IsFalse(tally.Hit(1f, 3f));
            Assert.IsTrue(tally.Hit(1.15f, 3f), "el tercer golpe seguido noquea");
            Assert.IsFalse(tally.Hit(1f, 3f), "después del nocaut el conteo vuelve a cero");
        }
    }
}
