using UnityEngine;
using Alarma.Core.Contracts;
using Alarma.Core.Events;
using System.Linq;
using Alarma.Heist.Loot;
using Alarma.Heist.Vault;
using Alarma.Player.Items;
using Alarma.Player.Health;
using Alarma.UI.Hud;

namespace Alarma.City.Playtest
{
    // Decide la misión que se muestra (ObjectiveView) según cómo está el jugador: sin botín, robar; con policía, escapar;
    // con botín y sin estrellas, llevarlo a la guarida (ahí se cobra: atraco exitoso); recién cobrado, comprar equipo;
    // derribado o preso, qué esperar. Es una pequeña
    // máquina de estados que se recalcula cada cuadro a partir de los eventos y estados que ya existen (no cambia nada).
    public sealed class ReviewHeistObjectives : MonoBehaviour
    {
        private const float SoldSeconds = 14f, EscapedSeconds = 9f;
        private static readonly Color Calm = new Color32(255, 225, 164, 255), Danger = new Color32(255, 92, 80, 255), Money = new Color32(120, 220, 130, 255);
        [SerializeField] private ObjectiveView view;
        [SerializeField] private LootBag loot;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private WantedLevelChannel wanted;
        [SerializeField] private PoliceSearchChannel search;
        private float escapedAt = -100f;
        private int escapedWith;
        [SerializeField, Tooltip("Cuenta de la banda (la venta se nota cuando sube el saldo).")] private Alarma.Economy.BandEconomy band;
        private IBandAccount account;
        private int lastBalance, lastSale;
        private float soldAt = -100f;

        public void Configure(ObjectiveView objectiveView, LootBag bag, PlayerHealth life, WantedLevelChannel wantedLevel)
        {
            view = objectiveView; loot = bag; health = life; wanted = wantedLevel;
        }

        public void UseBand(Alarma.Economy.BandEconomy economy) => band = economy;

        public void UseSearch(PoliceSearchChannel zone) => search = zone;

        // Con la notoriedad la misión propone el reto siguiente: un local más grande en cada nivel.
        public void UseNotoriety(Alarma.Core.Settings.Notoriety bandNotoriety) => notoriety = bandNotoriety;
        [SerializeField] private Alarma.Core.Settings.Notoriety notoriety;
        private static readonly string[] Challenges =
        {
            "un minimarket (1 estrella)", "un supermercado (2 estrellas)", "una joyería (3 estrellas)", "el banco (4 estrellas)",
        };

        // Equipo del jugador: con el banco como reto, la misión dice qué le falta para la bóveda.
        public void UseGear(PlayerInventory playerInventory, AccessKeyring accessKeyring) { inventory = playerInventory; keyring = accessKeyring; }
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private AccessKeyring keyring;
        private const int BankChallenge = 3;
        private const string VaultKey = "banco_boveda";

        private bool Carries(string itemId) => inventory != null && inventory.Inventory != null
            && inventory.Inventory.Layout().Any(entry => entry.stack.Item != null && entry.stack.Item.Id == itemId);

        // Lista de lo que pide la bóveda, marcando lo que ya tiene.
        private string BankPlan()
        {
            bool thermite = Carries("termita");
            bool access = Carries("hackeo") || (keyring != null && keyring.Has(VaultKey));
            string Mark(bool ok) => ok ? "<color=#78DC82>listo</color>" : "<color=#FF5C50>falta</color>";
            return "La bóveda está detrás de las ventanillas (puerta «Solo personal»). No encañones a los cajeros: botón de pánico, 4 estrellas.\n"
                + $"1. Reja: tarjeta del gerente (su escritorio) o dispositivo de hackeo: {Mark(access)}\n"
                + $"2. Puerta blindada: termita (tablero, nivel Avanzado): {Mark(thermite)}\n"
                + "3. Bolsa en la mano y [E] en cada estante.";
        }

        private string NextChallenge()
        {
            int level = notoriety != null ? notoriety.Level : 0;
            string target = Challenges[Mathf.Min(level, Challenges.Length - 1)];
            return level >= Challenges.Length ? $"Reto: {target} con notoriedad {level}: llegan más patrullas y más rápido."
                : $"Reto: {target}.";
        }

        private void OnEnable() { if (search != null) search.Evaded += OnEvaded; }
        private void OnDisable() { if (search != null) search.Evaded -= OnEvaded; }

        private void OnEvaded()
        {
            escapedAt = Time.time;
            escapedWith = loot != null && loot.Owned ? loot.Value : 0;
        }

        // La cuenta existe recién en el Awake de BandEconomy: se toma al empezar.
        private void Start() { if (band != null) UseAccount(band.Account); }

        // La cuenta de la banda: cuando sube, es que se vendió un botín.
        private void UseAccount(IBandAccount bandAccount)
        {
            if (account != null) account.Changed -= OnBalance;
            account = bandAccount;
            if (account == null) return;
            lastBalance = account.Balance;
            account.Changed += OnBalance;
        }

        private void OnDestroy() { if (account != null) account.Changed -= OnBalance; }

        private void OnBalance(int balance)
        {
            if (balance > lastBalance && loot != null && loot.Value == 0) { lastSale = balance - lastBalance; soldAt = Time.time; }
            lastBalance = balance;
        }

        private void Update()
        {
            if (view == null) return;
            int stars = wanted != null ? wanted.Stars : 0;
            int value = loot != null && loot.Owned ? loot.Value : 0;
            var state = health != null ? health.State : LifeState.Alive;
            if (state == LifeState.Downed) view.Show("¡Estás derribado!", "No puedes moverte. Si la policía llega, te arresta; si no, te levantas solo.", Danger);
            else if (state == LifeState.Arrested) view.Show("Arrestado", "Cumple la condena en la celda. Perdiste el botín y la banda pagó la fianza.", Danger);
            else if (state == LifeState.Surrendered) view.Show("Te rendiste", "La policía viene a arrestarte. [X] o moverte para seguir huyendo.", Danger);
            else if (stars > 0 && search != null && search.Active && search.Seen)
                view.Show("¡Te están viendo!", "Rompe la vista: dobla esquinas, métete entre edificios o escapa en auto. [X] rendirte si te gritan «¡Alto!».", Danger);
            else if (stars > 0 && search != null && search.Active && search.Outside)
                view.Show(value > 0 ? $"¡Escapa con ${value:N0}!" : "¡Los estás perdiendo!", $"Fuera de la zona roja: que no te vean {Mathf.CeilToInt(search.SecondsLeft)} s más.", Danger);
            else if (stars > 0)
                view.Show(value > 0 ? $"¡Escapa con ${value:N0}!" : "La policía te busca", (value > 0 ? "Si te arrestan pierdes el botín. " : "") + "Revisan el círculo rojo del minimapa: sal de él sin que te vean. Escondido adentro también sirve, pero tarda más.", Danger);
            else if (Time.time - escapedAt < EscapedSeconds && escapedWith > 0)
                view.Show("¡Perdiste a la policía!", $"Lleva los ${escapedWith:N0} a tu guarida (casa en el mapa [M]) para completar el atraco.", Money);
            else if (Time.time - escapedAt < EscapedSeconds)
                view.Show("¡Perdiste a la policía!", "Ya no te buscan.", Calm);
            else if (loot != null && !loot.Owned && !loot.Thrown) view.Show("Equípate para el primer golpe", "Con el dinero de la banda, en el tablero EL GOLPE [E] compra la bolsa de botín y la pistola. El cuaderno de la mesa [E] explica cómo robar cada local.", Calm);
            else if (loot != null && !loot.Owned) view.Show("Recupera la bolsa", "Lanzaste la bolsa con el botín: vuelve a buscarla y pulsa [E] para recogerla.", Calm);
            else if (value > 0) view.Show($"Lleva el botín a la guarida (${value:N0})", "Entra a tu casa (búscala con [M]) para cobrarlo. Si te arrestan antes, lo pierdes todo.", Money);
            else if (Time.time - soldAt < SoldSeconds) view.Show($"¡Atraco exitoso! +${lastSale:N0}", "Compra mejores herramientas en el tablero EL GOLPE de tu guarida con [E].", Money);
            else if (notoriety != null && notoriety.Level >= BankChallenge) view.Show("Roba el banco", BankPlan(), Calm);
            else view.Show("Roba un local", NextChallenge() + " Búscalo en el mapa [M]. Frente a la caja, [E] saca la bolsa y mantener [E] roba.", Calm);
        }
    }
}
