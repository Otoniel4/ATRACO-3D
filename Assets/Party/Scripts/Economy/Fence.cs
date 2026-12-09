using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Core.Settings;
using Alarma.Heist.Loot;

namespace Alarma.Economy
{
    // Reducidor de la banda (GDD 3), en la guarida: el atraco termina con éxito cuando un jugador entra a la casa con
    // botín y sin estrellas de búsqueda. Compra todo el botín, paga a la cuenta de la banda (vender abre niveles de la
    // tienda), guarda y avisa por HeistCompletedChannel. Hasta llegar, el botín no está asegurado: un arresto lo pierde.
    // Con estrellas no cobra: primero hay que perder a la policía. Con red, la venta la decide el host.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class Fence : MonoBehaviour
    {
        private const int PlayerLayer = 30;
        [SerializeField] private BandEconomy band;
        [SerializeField] private EconomySettings settings;
        [SerializeField] private WantedLevelChannel wanted;
        [SerializeField] private HeistCompletedChannel completed;
        [SerializeField] private DifficultySelection difficulty;
        [SerializeField] private Notoriety notoriety;

        // En Difícil el reducidor paga más (riesgo mayor, premio mayor).
        public void UseDifficulty(DifficultySelection selection) => difficulty = selection;

        // Con más notoriedad paga más, y cada cobro la sube: el próximo atraco es un reto mayor.
        public void UseNotoriety(Notoriety bandNotoriety) => notoriety = bandNotoriety;

        public void Configure(BandEconomy bandEconomy, EconomySettings economy, WantedLevelChannel wantedLevel, HeistCompletedChannel heistCompleted)
        {
            band = bandEconomy; settings = economy; wanted = wantedLevel; completed = heistCompleted;
        }

        // Mientras está adentro: si al entrar todavía lo buscaban, cobra apenas pierde las estrellas.
        private void OnTriggerStay(Collider other)
        {
            if (other.gameObject.layer == PlayerLayer) Complete(other.GetComponentInParent<LootBag>());
        }

        private bool Hunted => wanted != null && wanted.Stars > 0;

        public bool Complete(LootBag bag)
        {
            if (bag == null || !bag.Owned || bag.Value <= 0 || Hunted || band == null) return false;
            var lots = bag.TakeAll();
            int bonus = HeistPayout.Bonus(lots, settings);
            float scale = (difficulty != null ? difficulty.RewardScale : 1f) * (notoriety != null ? notoriety.RewardScale : 1f);
            int total = Sell(lots, band.Account, band.Unlocks, settings, scale);
            if (total <= 0) return false;
            if (notoriety != null) notoriety.RecordHeist();
            band.SaveNow();
            GameSounds.Play(SoundCue.Sold);
            if (completed != null) completed.Raise(total, bonus);
            return true;
        }

        public static int Sell(IEnumerable<LootLot> lots, IBandAccount account, UnlockProgress unlocks, EconomySettings settings, float scale = 1f)
        {
            var sold = new List<LootLot>(lots);
            int total = Mathf.RoundToInt(HeistPayout.Total(sold, settings) * Mathf.Max(.1f, scale));
            account.Deposit(total);
            foreach (var lot in sold) unlocks.Unlock(settings.TierUnlockedBy(lot.PlaceKind));
            return total;
        }
    }
}
