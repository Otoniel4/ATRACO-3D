using Alarma.Core.Contracts;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Caja fuerte. Su código cambia en cada partida y está escrito en una nota del local (SafeCodeNote). Sin el código,
    // el taladro la abre en varias pasadas ruidosas. Abierta, el efectivo se toma con E y la bolsa de botín en la mano.
    public sealed class Safe : MonoBehaviour, IInteractable, IItemTarget, IGrabSource, IRestockable, IDescribable
    {
        private const string Drill = "taladro", Thermite = "termita";
        [SerializeField] private LootSettings settings;
        [SerializeField] private NoiseChannel noise;
        [SerializeField, Tooltip("Bisagra de la puerta (DoorPivot), si el modelo la trae.")] private Transform door;
        [SerializeField, Tooltip("Fajos dentro de la caja (se ven al abrirla).")] private Transform bills;
        [SerializeField] private Transform[] stacks = System.Array.Empty<Transform>();
        private PieceHome home;
        private int cash, drilled;
        private bool open, empty;
        private Quaternion doorClosed;

        public string Code { get; private set; }

        public void Configure(LootSettings lootSettings, NoiseChannel noiseChannel, Transform doorPivot, Transform billHolder, Transform[] billStacks)
        {
            settings = lootSettings; noise = noiseChannel; door = doorPivot; bills = billHolder; stacks = billStacks;
        }

        private void Awake()
        {
            Code = Random.Range(1000, 10000).ToString();
            cash = settings.SafeCash();
            if (door != null) doorClosed = door.localRotation;
            home = new PieceHome(stacks);
            if (bills != null) bills.gameObject.SetActive(false);
        }

        public int PieceCount => open && !empty ? home.Count : 0;
        public Transform Piece(int index) => home[index];
        public void BeginGrab() { }
        public void CancelGrab() { if (open && !empty) home.ReturnAll(); }

        public bool NeedsRestock => open || empty || drilled > 0;

        // Cerrada, con la cerradura sana y efectivo nuevo; el código es el mismo de la nota.
        public void Restock()
        {
            open = empty = false;
            drilled = 0;
            cash = settings.SafeCash();
            if (door != null) door.localRotation = doorClosed;
            home.ReturnAll();
            if (bills != null) bills.gameObject.SetActive(false);
        }

        public float InteractionDuration => open ? settings.EmptySafeSeconds : settings.CodeSeconds;
        public Vector3 PromptPoint => transform.position + Vector3.up * 1.2f;
        public Vector3 HandPoint => transform.position + Vector3.up * .15f;

        public string DescribeTitle => "Caja fuerte";

        public string Describe(GameObject viewer)
        {
            if (empty) return "Vacía.";
            if (open) return "Abierta: mantén [E] con la bolsa para tomar el efectivo.";
            return "El botín más grande del local.\n<b>Código:</b> busca la nota en el local y márcalo con E.\n"
                + "<b>Taladro:</b> varias pasadas, ruidoso. <b>Termita:</b> de una vez, muy ruidosa.";
        }

        public string PromptFor(GameObject interactor)
        {
            if (empty) return "";
            if (open) return LootBag.ReadyOn(interactor) ? "Tomar el efectivo" : LootBag.Missing(interactor);
            return KnowsCode(interactor) ? "Marcar el código " + Code : "Necesitas el código (busca la nota) o el taladro";
        }

        public bool CanInteract(GameObject interactor) => !empty && (open ? LootBag.ReadyOn(interactor) : KnowsCode(interactor));

        public string Interact(GameObject interactor)
        {
            if (empty) return "";
            if (!open)
            {
                if (!KnowsCode(interactor)) return "";
                Open();
                return "Caja fuerte abierta";
            }
            var bag = interactor.GetComponent<LootBag>();
            if (!LootBag.ReadyOn(interactor)) return "";
            empty = true;
            home.HideAll();
            bag.Add(cash, GetComponentInParent<HeistPlace>());
            return "Efectivo: +$" + cash.ToString("N0");
        }

        public bool Accepts(string itemId) => (itemId == Drill || itemId == Thermite) && !open;

        // Cada pasada del taladro avanza un poco y se oye lejos.
        public string UseItem(string itemId, GameObject user)
        {
            if (open) return "";
            if (itemId == Thermite)
            {
                // La termita derrite la cerradura de una vez, pero se oye en toda la cuadra.
                noise?.Raise(transform.position, settings.DrillNoise * 2f, NoiseKind.Breakage, user);
                Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.Explosion, transform.position);
                Open();
                return "¡La termita derritió la cerradura! Caja fuerte abierta";
            }
            noise?.Raise(transform.position, settings.DrillNoise, NoiseKind.Breakage, user);
            drilled++;
            if (drilled < settings.DrillPasses) return $"Taladrando: {100 * drilled / settings.DrillPasses} %";
            Open();
            return "¡Cerradura perforada! Caja fuerte abierta";
        }

        private bool KnowsCode(GameObject interactor)
        {
            var book = interactor.GetComponent<SafeCodeBook>();
            return book != null && book.Knows(this);
        }

        private void Open()
        {
            open = true;
            if (bills != null) bills.gameObject.SetActive(true);
            if (door != null) door.rotation = Quaternion.AngleAxis(-105f, Vector3.up) * door.rotation; // gira sobre la bisagra vertical
        }
    }
}
