using System;
using System.Collections.Generic;
using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using Alarma.Heist.Loot;

namespace Alarma.Economy
{
    // Reducidor (GDD 3): compra el botín y paga a la cuenta de la banda; vender abre los niveles de la tienda. No compra
    // mientras la policía te busca. Con red, la venta la decide el host.
    public sealed class Fence : MonoBehaviour, IInteractable
    {
        private const float SellSeconds = 1.5f;
        [SerializeField] private BandEconomy band;
        [SerializeField] private EconomySettings settings;
        [SerializeField] private WantedLevelChannel wanted;

        // Total pagado y la parte que fue bono por golpe limpio.
        public event Action<int, int> Sold;

        public void Configure(BandEconomy bandEconomy, EconomySettings economy, WantedLevelChannel wantedLevel)
        {
            band = bandEconomy; settings = economy; wanted = wantedLevel;
        }

        public float InteractionDuration => SellSeconds;
        public Vector3 PromptPoint => transform.position + Vector3.up * 1.9f;

        public string PromptFor(GameObject interactor)
        {
            var bag = interactor != null ? interactor.GetComponent<LootBag>() : null;
            if (bag == null || band == null) return "";
            return Prompt(bag.Value, Hunted);
        }

        // Sin botín dice qué hace (la tecla queda apagada); con estrellas, que primero hay que perderlas.
        public static string Prompt(int value, bool hunted)
            => value <= 0 ? "Reducidor: tráeme botín" : hunted ? "Piérdele el rastro a la policía primero" : $"Vender botín (${value:N0})";

        public bool CanInteract(GameObject interactor)
        {
            var bag = interactor != null ? interactor.GetComponent<LootBag>() : null;
            return band != null && !Hunted && bag != null && bag.Value > 0;
        }

        public string Interact(GameObject interactor)
        {
            var bag = interactor.GetComponent<LootBag>();
            if (bag == null || Hunted) return "";
            var lots = bag.TakeAll();
            int bonus = HeistPayout.Bonus(lots, settings);
            int total = Sell(lots, band.Account, band.Unlocks, settings);
            if (total <= 0) return "";
            band.SaveNow();
            Sold?.Invoke(total, bonus);
            return bonus > 0 ? $"Vendido: ${total:N0} (bono golpe limpio ${bonus:N0})" : $"Vendido: ${total:N0}";
        }

        private bool Hunted => wanted != null && wanted.Stars > 0;

        public static int Sell(IEnumerable<LootLot> lots, IBandAccount account, UnlockProgress unlocks, EconomySettings settings)
        {
            var sold = new List<LootLot>(lots);
            int total = HeistPayout.Total(sold, settings);
            account.Deposit(total);
            foreach (var lot in sold) unlocks.Unlock(settings.TierUnlockedBy(lot.PlaceKind));
            return total;
        }
    }
}
