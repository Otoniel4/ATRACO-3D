using Alarma.Core.Contracts;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Vitrina de joyería. El cortavidrios la abre en silencio; la palanca o un disparo rompen el vidrio con ruido y
    // hacen saltar la alarma del local. Abierta, las joyas se toman con E y la bolsa de botín en la mano.
    public sealed class DisplayCase : MonoBehaviour, IInteractable, IItemTarget, IDamageable, IGrabSource, IRestockable
    {
        private const string GlassCutter = "cortavidrios", Crowbar = "palanca";
        [SerializeField] private LootSettings settings;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private GameObject[] glass = System.Array.Empty<GameObject>();
        [SerializeField] private GameObject[] jewels = System.Array.Empty<GameObject>();
        private bool open, empty;
        private PieceHome home;

        private void Awake() => home = new PieceHome(System.Array.ConvertAll(jewels, j => j != null ? j.transform : null));

        public void Configure(LootSettings lootSettings, NoiseChannel noiseChannel, CrimeReportChannel reportChannel, GameObject[] glassParts, GameObject[] jewelSets)
        {
            settings = lootSettings; noise = noiseChannel; reports = reportChannel; glass = glassParts; jewels = jewelSets;
        }

        public bool NeedsRestock => open || empty;

        // Vidrio nuevo y joyas en su lugar.
        public void Restock()
        {
            open = empty = false;
            foreach (var part in glass) if (part != null) part.SetActive(true);
            home.ReturnAll();
        }

        public int PieceCount => open && !empty ? home.Count : 0;
        public Transform Piece(int index) => home[index];
        public void BeginGrab() { }
        public void CancelGrab() { if (!empty) home.ReturnAll(); }

        public float InteractionDuration => settings.JewelSeconds;
        public Vector3 PromptPoint => transform.position + Vector3.up * .25f;
        // Hacia las joyas que quedan; sin joyas, al centro de la vitrina.
        public Vector3 HandPoint
        {
            get
            {
                foreach (var set in jewels) if (set != null && set.activeInHierarchy) return set.transform.position + Vector3.up * .05f;
                return transform.position;
            }
        }

        public string PromptFor(GameObject interactor)
            => empty ? "" : !open ? "Vitrina cerrada: cortavidrios o palanca" : LootBag.ReadyOn(interactor) ? "Tomar las joyas" : LootBag.NeedBag;
        public bool CanInteract(GameObject interactor) => open && !empty && LootBag.ReadyOn(interactor);

        public string Interact(GameObject interactor)
        {
            var bag = interactor.GetComponent<LootBag>();
            if (!open || empty || !LootBag.ReadyOn(interactor)) return "";
            empty = true;
            int value = settings.JewelValue * Mathf.Max(1, jewels.Length);
            home.HideAll();
            bag.Add(value, GetComponentInParent<HeistPlace>());
            return "Joyas: +$" + value.ToString("N0");
        }

        public bool Accepts(string itemId) => !open && (itemId == GlassCutter || itemId == Crowbar);

        public string UseItem(string itemId, GameObject user)
        {
            if (open) return "";
            if (itemId == GlassCutter) { Open(); return "Vidrio cortado sin ruido"; }
            Smash(user);
            return "¡Vidrio roto! Saltó la alarma";
        }

        public void TakeDamage(float amount, GameObject instigator) { if (!open) Smash(instigator); }

        private void Smash(GameObject culprit)
        {
            Open();
            noise?.Raise(transform.position, settings.BreakNoise, NoiseKind.Breakage, culprit);
            reports?.Raise(transform.position, gameObject, CrimeReportSource.Alarm);
        }

        private void Open()
        {
            open = true;
            foreach (var part in glass) if (part != null) part.SetActive(false);
        }
    }
}
