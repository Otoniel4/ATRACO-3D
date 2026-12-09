using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Contracts;
using Alarma.Player.Items;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // El borde indica el objeto en mano; las armas muestran sus balas (cargador/reserva). Las teclas 1–5 las procesa el
    // controlador de entrada.
    public sealed class HotbarView : MonoBehaviour
    {
        private const float SlotSize = 76, Gap = 8, NoticeSeconds = 2.2f;
        [SerializeField] private PlayerInventory owner;
        [SerializeField, Tooltip("Muestra los avisos de las herramientas (por ejemplo, «No hay nada que forzar»).")] private ItemUser user;
        [SerializeField, Tooltip("Otro origen de avisos (IFeedbackSource), por ejemplo la tecla E sobre objetos.")] private MonoBehaviour moreFeedback;
        private IFeedbackSource extra;
        private Inventory inventory;
        private ItemSlotWidget[] slots;
        private Text notice;
        private GameObject root;
        private float noticeUntil;

        public void Configure(PlayerInventory playerInventory, ItemUser itemUser, IFeedbackSource interaction = null)
        {
            owner = playerInventory; user = itemUser; moreFeedback = interaction as MonoBehaviour;
        }

        public void SetVisible(bool visible)
        {
            if (root != null) root.SetActive(visible);
        }

        private void Start()
        {
            if (owner == null || owner.Inventory == null) { enabled = false; return; }
            inventory = owner.Inventory;
            var canvas = MapUi.Canvas("Barra rápida", transform, 35);
            root = canvas.gameObject;
            int count = inventory.HotbarSize;
            float width = count * SlotSize + (count - 1) * Gap;
            var bar = MapUi.Rect("Espacios", canvas.transform);
            bar.anchorMin = bar.anchorMax = new Vector2(.5f, 0);
            bar.pivot = new Vector2(.5f, 0);
            bar.anchoredPosition = new Vector2(0, 26);
            bar.sizeDelta = new Vector2(width, SlotSize);
            slots = new ItemSlotWidget[count];
            for (int i = 0; i < count; i++)
            {
                slots[i] = new ItemSlotWidget(bar, "Espacio " + (i + 1), SlotSize, (i + 1).ToString(), null);
                slots[i].Rect.anchorMin = slots[i].Rect.anchorMax = new Vector2(0, .5f);
                slots[i].Rect.anchoredPosition = new Vector2(SlotSize / 2 + i * (SlotSize + Gap), 0);
            }
            notice = MapUi.Label("Aviso", bar, "", 18, MapUi.Paper, TextAnchor.LowerCenter);
            MapUi.Place(notice.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 10), new Vector2(0, 44));
            inventory.Changed += Refresh;
            inventory.SelectionChanged += OnSelected;
            if (user != null) { user.Feedback += ShowMessage; user.Ammo.Changed += Refresh; }
            extra = moreFeedback as IFeedbackSource;
            if (extra != null) extra.Feedback += ShowMessage;
            Refresh();
        }

        private void ShowMessage(string message)
        {
            InlineKeys.Write(notice, message); // [E]: tecla como botón
            noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        private void OnDestroy()
        {
            if (inventory == null) return;
            inventory.Changed -= Refresh;
            inventory.SelectionChanged -= OnSelected;
            if (user != null) { user.Feedback -= ShowMessage; user.Ammo.Changed -= Refresh; }
            if (extra != null) extra.Feedback -= ShowMessage;
        }

        private void OnSelected(int _) => Refresh();

        private void Refresh()
        {
            for (int i = 0; i < slots.Length; i++)
                slots[i].Show(inventory.Hotbar(i), "", i == inventory.Selected, i == inventory.Selected && inventory.Holstered, Rounds(inventory.Hotbar(i)));
        }

        private string Rounds(ItemStack stack)
        {
            if (user == null || stack.IsEmpty || !(stack.Item.Action is IMagazine gun)) return null;
            return user.Ammo.Loaded(stack.Item, gun) + "/" + user.Ammo.Reserve(stack.Item, gun);
        }

        private void Update()
        {
            if (notice == null || string.IsNullOrEmpty(notice.text)) return;
            float left = noticeUntil - Time.unscaledTime;
            if (left <= 0f) notice.text = "";
            else notice.color = new Color(MapUi.Paper.r, MapUi.Paper.g, MapUi.Paper.b, Mathf.Clamp01(left / .35f));
        }
    }
}
