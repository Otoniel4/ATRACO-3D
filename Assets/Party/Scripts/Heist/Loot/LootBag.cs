using System;
using System.Collections.Generic;
using Alarma.Core.Contracts;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // La bolsa de botín del jugador. Es parte de su equipo desde el inicio («Owned») y solo sirve para robar si está en
    // la mano («Ready»: elegida en la barra rápida; lo decide quien conoce el inventario). Suma lo robado, lo frena con
    // botín adentro (ISpeedModifier) y, llena, lo delata ante cámaras y guardias (IConspicuous). Con G, si está en la
    // mano, sale lanzada con todo lo que lleva y queda en el piso para recogerla. Dónde se ve lo decide otra pieza que
    // escucha «Changed».
    public sealed class LootBag : MonoBehaviour, ISpeedModifier, IConspicuous
    {
        [SerializeField] private LootSettings settings;
        [SerializeField, Tooltip("Modelo de la bolsa (Prop_LootBag), para la que queda en el piso al lanzarla.")] private GameObject model;

        private readonly LootLedger ledger = new LootLedger();
        public int Value => ledger.Value;
        // La tiene (en el inventario). La pierde al lanzarla y la recupera al recogerla.
        public bool Owned { get; private set; } = true;
        // La tiene en la mano, lista para meter botín.
        public bool Ready { get; set; }
        public bool HasLoot => Owned && Value > 0;
        public float SpeedMultiplier => HasLoot ? settings.BagSpeed : 1f;
        public bool Conspicuous => HasLoot;
        // El último aumento vino de recoger una bolsa del piso (no es botín nuevo).
        public bool LastWasPickup { get; private set; }
        // Cambió lo que lleva o si la tiene. Lo oyen el HUD, el inventario y la vista de la bolsa.
        public event Action<int> Changed;

        public void Configure(LootSettings lootSettings, GameObject bagModel) { settings = lootSettings; model = bagModel; }

        // ¿Quien interactúa tiene la bolsa en la mano? Lo preguntan la caja, la vitrina y la caja fuerte.
        public static bool ReadyOn(GameObject who) => who != null && who.TryGetComponent(out LootBag bag) && bag.Owned && bag.Ready;

        public const string NeedBag = "Equipa la bolsa de botín (inventario) para robar";

        // Botín robado en «origin» (null: local sin registro, cuenta como chico y limpio).
        public void Add(int amount, HeistPlace origin)
        {
            if (amount <= 0 || !Owned) return;
            LastWasPickup = false;
            ledger.Add(origin != null ? origin.Kind : "minimarket", amount, origin != null ? origin.Probe() : null);
            Changed?.Invoke(Value);
        }

        // El reducidor se lleva todo el botín: devuelve cada parte con su local y si fue limpio.
        public IReadOnlyList<LootLot> TakeAll()
        {
            var lots = ledger.TakeAll();
            if (lots.Count > 0) Changed?.Invoke(0);
            return lots;
        }

        // Arrestado: la policía decomisa el botín.
        public void Confiscate()
        {
            if (Value == 0) return;
            ledger.Clear();
            Changed?.Invoke(0);
        }

        // Recoger una bolsa lanzada: vuelve a tenerla y el botín vuelve a la bolsa, sin contarse como robado otra vez.
        public void PickUp(IEnumerable<LootLedger.Entry> lots)
        {
            Owned = true;
            LastWasPickup = true;
            ledger.AddEntries(lots);
            Changed?.Invoke(Value);
        }


        // Lanza la bolsa que tiene en la mano, con todo lo que lleva. Devuelve false si no la tiene en la mano.
        public bool Throw(Vector3 direction)
        {
            if (!Owned || !Ready) return false;
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (flat.sqrMagnitude < .01f) flat = transform.forward;
            Vector3 start = transform.position + Vector3.up * 1.2f + flat * .55f;
            DroppedLootBag.Spawn(model, start, (flat + Vector3.up * .35f).normalized * settings.ThrowSpeed, ledger.TakeEntries());
            Owned = false;
            Ready = false;
            Changed?.Invoke(0);
            return true;
        }
    }
}
