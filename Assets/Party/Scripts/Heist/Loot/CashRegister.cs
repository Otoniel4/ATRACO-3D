using Alarma.Core.Contracts;
using Alarma.Core.Events;
using UnityEngine;

namespace Alarma.Heist.Loot
{
    // Cajón de efectivo de un mostrador. Se vacía con E y la bolsa de botín en la mano, si el personal no lo está mirando
    // (hay que intimidar a la cajera antes: asustada o rendida ya no vigila). La palanca lo fuerza con ruido y lo deja
    // abierto aunque la cajera mire; el dinero igual se saca con la bolsa. Al empezar a vaciarlo el cajón se desliza
    // afuera y se ven los fajos; la mano del jugador los toma de a uno (IGrabSource).
    public sealed class CashRegister : MonoBehaviour, IInteractable, IItemTarget, IGrabSource, IRestockable, IDescribable
    {
        private const string Crowbar = "palanca", Lockpick = "ganzua";
        private const float Travel = .16f, SlideSeconds = .25f; // recorrido del cajón y lo que tarda en abrirse
        private static readonly Collider[] Near = new Collider[24];
        [SerializeField] private LootSettings settings;
        [SerializeField] private NoiseChannel noise;
        [SerializeField, Tooltip("Pieza que se desliza al abrirse.")] private Transform drawer;
        [SerializeField, Tooltip("Fajos de billetes sobre el cajón (se ven solo con el cajón abierto).")] private Transform bills;
        [SerializeField] private Transform[] stacks = System.Array.Empty<Transform>();
        private PieceHome home;
        private Vector3 drawerClosed, billsClosed, slide;
        private float opened, wanted; // 0 cerrado, 1 abierto
        private int cash;
        private bool empty, forced;

        public void Configure(LootSettings lootSettings, NoiseChannel noiseChannel, Transform drawerModel, Transform billHolder, Transform[] billStacks)
        {
            settings = lootSettings; noise = noiseChannel; drawer = drawerModel; bills = billHolder; stacks = billStacks;
        }

        private void Awake()
        {
            cash = settings.RegisterCash();
            home = new PieceHome(stacks);
            if (drawer != null)
            {
                drawerClosed = drawer.localPosition;
                slide = drawer.parent != null ? drawer.parent.InverseTransformVector(-drawer.forward * Travel) : -drawer.forward * Travel;
            }
            if (bills != null) { billsClosed = bills.localPosition; bills.gameObject.SetActive(false); }
        }

        // El cajón se desliza hasta donde se pidió; cerrado, los billetes dejan de verse.
        private void Update()
        {
            if (Mathf.Approximately(opened, wanted)) return;
            opened = Mathf.MoveTowards(opened, wanted, Time.deltaTime / SlideSeconds);
            Place();
            if (opened <= 0f && bills != null) bills.gameObject.SetActive(false);
        }

        private void Place()
        {
            if (drawer != null) drawer.localPosition = drawerClosed + slide * opened;
            if (bills != null) bills.localPosition = billsClosed + slide * opened;
        }

        public float InteractionDuration => settings.RegisterSeconds;
        public Vector3 PromptPoint => transform.position + Vector3.up * .12f;
        public Vector3 HandPoint => (drawer != null ? drawer.position : transform.position) + Vector3.up * .04f;
        public int PieceCount => empty ? 0 : home.Count;
        public Transform Piece(int index) => home[index];

        public void BeginGrab()
        {
            if (empty) return;
            wanted = 1f;
            if (bills != null) bills.gameObject.SetActive(true);
        }

        public void CancelGrab()
        {
            if (empty) return;
            home.ReturnAll();
            if (!forced) wanted = 0f; // forzado, el cajón queda abierto
        }

        public string DescribeTitle => "Caja registradora";

        public string Describe(GameObject viewer)
        {
            if (empty) return "Vacía: ya se llevaron el efectivo.";
            return "Efectivo del local.\n<b>Con el cajero:</b> apúntale (clic derecho) hasta que levante las manos y mantén [E] con la bolsa.\n"
                + "<b>Sin nadie mirando:</b> ganzúa (sin ruido) o palanca (hace ruido).";
        }

        public string PromptFor(GameObject interactor)
        {
            if (empty) return "";
            if (!forced && StaffWatching()) return "La cajera te ve: intimídala, o fuerza la caja con palanca o ganzúa";
            return LootBag.ReadyOn(interactor) ? "Vaciar la caja" : LootBag.Missing(interactor);
        }

        public bool CanInteract(GameObject interactor) => !empty && LootBag.ReadyOn(interactor) && (forced || !StaffWatching());

        public string Interact(GameObject interactor) => Empty(interactor);

        public bool Accepts(string itemId) => (itemId == Crowbar || itemId == Lockpick) && !empty && !forced;

        // La palanca abre el cajón a la fuerza (con ruido); la ganzúa lo abre en silencio (tarda más, según su acción).
        // En los dos casos el dinero queda a la vista para sacarlo con la bolsa.
        public string UseItem(string itemId, GameObject user)
        {
            if (empty || forced) return "";
            bool quiet = itemId == Lockpick;
            if (!quiet) noise?.Raise(transform.position, settings.BreakNoise, NoiseKind.Breakage, user);
            forced = true;
            BeginGrab();
            return quiet ? "Cerradura abierta sin ruido: saca el dinero con la bolsa [E]" : "Caja forzada: saca el dinero con la bolsa [E]";
        }

        public bool NeedsRestock => empty;

        // Dinero nuevo, fajos en su lugar y el cajón cerrado.
        public void Restock()
        {
            empty = forced = false;
            cash = settings.RegisterCash();
            home.ReturnAll();
            opened = wanted = 0f;
            Place();
            if (bills != null) bills.gameObject.SetActive(false);
        }

        private string Empty(GameObject robber)
        {
            var bag = robber.GetComponent<LootBag>();
            if (empty || !LootBag.ReadyOn(robber)) return "";
            empty = true;
            bag.Add(cash, GetComponentInParent<HeistPlace>());
            home.HideAll(); // el cajón queda abierto y vacío
            wanted = 1f;
            if (bills != null) bills.gameObject.SetActive(true);
            return "Caja vaciada: +$" + cash.ToString("N0");
        }

        // ¿La persona de esta caja (la más cercana) está tranquila y mirando? Las cajeras de otras cajas no cuentan, y
        // una cajera asustada la reemplaza su doble de reacción, que ya no vigila.
        private bool StaffWatching()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, settings.StaffSight, Near, ~0, QueryTriggerInteraction.Collide);
            IVigilant nearest = null;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var person = Near[i].GetComponentInParent<IVigilant>();
                if (person == null) continue;
                float distance = (Near[i].transform.position - transform.position).sqrMagnitude;
                if (distance < best) { best = distance; nearest = person; }
            }
            return nearest != null && nearest.Watching;
        }
    }
}
