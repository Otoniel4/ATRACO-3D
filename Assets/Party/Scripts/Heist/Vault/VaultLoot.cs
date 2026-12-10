using Alarma.Core.Contracts;
using Alarma.Heist.Loot;
using UnityEngine;

namespace Alarma.Heist.Vault
{
    // Un estante de la bóveda (fajos o lingotes): con la bóveda abierta y la bolsa en la mano, mantener E lo vacía.
    // Cada estante vale mucho más que una caja fuerte: es la razón de comprar la termita.
    public sealed class VaultLoot : MonoBehaviour, IInteractable, IGrabSource, IRestockable, IDescribable
    {
        [SerializeField] private LootSettings settings;
        [SerializeField] private VaultDoor door;
        [SerializeField] private string label = "Fajos de billetes";
        [SerializeField] private Transform[] pieces = System.Array.Empty<Transform>();
        private PieceHome home;
        private int cash;
        private bool empty;

        public void Configure(LootSettings lootSettings, VaultDoor vaultDoor, string title, Transform[] items)
        {
            settings = lootSettings; door = vaultDoor; label = title; pieces = items;
        }

        private void Awake()
        {
            home = new PieceHome(pieces);
            cash = settings.VaultCash();
        }

        private bool Reachable => door != null && door.IsOpen && !empty;

        public int PieceCount => Reachable ? home.Count : 0;
        public Transform Piece(int index) => home[index];
        public Vector3 HandPoint => transform.position + Vector3.up * .5f;
        public void BeginGrab() { }
        public void CancelGrab() { if (Reachable) home.ReturnAll(); }

        public float InteractionDuration => settings.VaultSeconds;
        public Vector3 PromptPoint => transform.position + Vector3.up * .9f;

        public string PromptFor(GameObject interactor)
        {
            if (!Reachable) return "";
            return LootBag.ReadyOn(interactor) ? "Tomar " + label.ToLowerInvariant() : LootBag.Missing(interactor);
        }

        public bool CanInteract(GameObject interactor) => Reachable && LootBag.ReadyOn(interactor);

        public string Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return "";
            var bag = interactor.GetComponent<LootBag>();
            empty = true;
            home.HideAll();
            bag.Add(cash, GetComponentInParent<HeistPlace>());
            return label + ": +$" + cash.ToString("N0");
        }

        public string DescribeTitle => label;
        public string Describe(GameObject viewer) => empty ? "Vacío." : door != null && door.IsOpen
            ? "Mantén [E] con la bolsa en la mano." : "Dentro de la bóveda cerrada.";

        public bool NeedsRestock => empty;

        public void Restock()
        {
            empty = false;
            cash = settings.VaultCash();
            home.ReturnAll();
        }
    }
}
