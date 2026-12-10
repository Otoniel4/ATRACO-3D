using Alarma.Core.Contracts;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Vitrina de joyería. Mientras alguien del personal esté tranquilo y mirando, no se puede abrir ni vaciar: primero hay
    // que amenazarlo (apuntarle). Después, el cortavidrios o la ganzúa la abren en silencio; la palanca o un disparo rompen
    // el vidrio con ruido y hacen saltar la alarma del local. Abierta, las joyas se toman con E y la bolsa de botín en la mano.
    public sealed class DisplayCase : MonoBehaviour, IInteractable, IItemTarget, IDamageable, IGrabSource, IRestockable, IDescribable
    {
        private const string GlassCutter = "cortavidrios", Crowbar = "palanca", Lockpick = "ganzua";
        [SerializeField] private LootSettings settings;
        [SerializeField] private NoiseChannel noise;
        [SerializeField] private CrimeReportChannel reports;
        [SerializeField] private GameObject[] glass = System.Array.Empty<GameObject>();
        [SerializeField] private GameObject[] jewels = System.Array.Empty<GameObject>();
        [SerializeField, Tooltip("Solo se roba con el personal amenazado (joyería).")] private bool needsThreat = true;
        private bool open, empty;
        private PieceHome home;

        private void Awake()
        {
            home = new PieceHome(System.Array.ConvertAll(jewels, j => j != null ? j.transform : null));
            place = GetComponentInParent<HeistPlace>();
        }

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

        public string DescribeTitle => "Vitrina";

        public string Describe(GameObject viewer)
        {
            if (empty) return "Vacía.";
            if (open) return "Abierta: mantén [E] con la bolsa para llevarte lo que hay.";
            return "Joyas y objetos caros.\n<b>Primero:</b> amenaza al personal (apúntale con clic derecho).\n"
                + "<b>Sin ruido:</b> cortavidrios o ganzúa.\n<b>Con ruido:</b> palanca o romper el vidrio (salta la alarma).";
        }

        public string PromptFor(GameObject interactor)
            => empty ? "" : Guarded ? Watched : !open ? "Vitrina cerrada: cortavidrios, ganzúa o palanca (clic izq.)"
                : LootBag.ReadyOn(interactor) ? "Tomar las joyas" : LootBag.Missing(interactor);
        public bool CanInteract(GameObject interactor) => open && !empty && !Guarded && LootBag.ReadyOn(interactor);

        private const string Watched = "El personal te ve: amenázalo (apunta con clic derecho) para poder robar";

        // ¿Alguien del personal sigue tranquilo y mirando? Entonces la vitrina no se toca.
        private bool Guarded
        {
            get
            {
                if (!needsThreat || place == null) return false;
                return place.StaffWatching(transform.position.y - .9f);
            }
        }

        private HeistPlace place;

        public string Interact(GameObject interactor)
        {
            var bag = interactor.GetComponent<LootBag>();
            if (!open || empty || Guarded || !LootBag.ReadyOn(interactor)) return "";
            empty = true;
            int value = settings.JewelValue * Mathf.Max(1, jewels.Length);
            home.HideAll();
            bag.Add(value, place);
            return "Joyas: +$" + value.ToString("N0");
        }

        public bool Accepts(string itemId) => !open && (itemId == GlassCutter || itemId == Crowbar || itemId == Lockpick);

        public string UseItem(string itemId, GameObject user)
        {
            if (open) return "";
            if (Guarded) return Watched;
            if (itemId == GlassCutter) { Open(); return "Vidrio cortado sin ruido"; }
            if (itemId == Lockpick) { Open(); return "Cerradura de la vitrina abierta sin ruido"; }
            Smash(user);
            return "¡Vidrio roto! Saltó la alarma";
        }

        public void TakeDamage(float amount, GameObject instigator) { if (!open) Smash(instigator); }

        private void Smash(GameObject culprit)
        {
            Open();
            Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.GlassBreak, transform.position);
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
