using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Alarma.Economy;
using Alarma.Player.Items;
using Alarma.UI.Map;

namespace Alarma.UI.Store
{
    // Tienda de la banda (GDD 7.1): catálogo por niveles con precio, candado si el nivel no está abierto y botón
    // Comprar. Solo muestra y pide la compra (StorePurchase decide). Quien la abre decide qué pasa con los controles.
    public sealed class StoreScreen : MonoBehaviour
    {
        private const float Width = 920, RowHeight = 31, Margin = 32;
        private static readonly string[] TierNames = { "Inicial", "Medio", "Avanzado" };
        [SerializeField] private StoreCatalog catalog;
        [SerializeField] private BandEconomy band;
        [SerializeField] private PlayerInventory owner;
        [SerializeField] private ItemUser user;
        [SerializeField] private StoreTerminal[] terminals = Array.Empty<StoreTerminal>();
        private readonly List<(StoreEntry entry, Text price, Text state, Button buy)> rows = new List<(StoreEntry, Text, Text, Button)>();
        private RectTransform root;
        private Text money, message;

        public event Action<bool> Toggled;
        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Configure(StoreCatalog products, BandEconomy bandEconomy, PlayerInventory playerInventory, ItemUser itemUser, StoreTerminal[] boards)
        {
            catalog = products; band = bandEconomy; owner = playerInventory; user = itemUser; terminals = boards;
        }

        public void Open()
        {
            if (root == null || IsOpen) return;
            message.text = "";
            root.gameObject.SetActive(true);
            Refresh();
            Toggled?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            root.gameObject.SetActive(false);
            Toggled?.Invoke(false);
        }

        private void Start()
        {
            if (catalog == null || band == null || owner == null) { enabled = false; return; }
            Build();
            foreach (var terminal in terminals) if (terminal != null) terminal.Opened += OnTerminal;
            band.Account.Changed += OnMoney;
            band.Unlocks.Changed += Refresh;
        }

        private void OnDestroy()
        {
            foreach (var terminal in terminals) if (terminal != null) terminal.Opened -= OnTerminal;
            if (band != null && band.Account != null) band.Account.Changed -= OnMoney;
            if (band != null && band.Unlocks != null) band.Unlocks.Changed -= Refresh;
        }

        private void OnTerminal(GameObject _) => Open();
        private void OnMoney(int _) => Refresh();

        private void Build()
        {
            var canvas = MapUi.Canvas("Tienda de la banda", transform, 61);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var shade = MapUi.Panel("Oscurecer", canvas.transform, new Color(0, 0, 0, .6f));
            shade.raycastTarget = true;
            root = MapUi.Place(shade.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            int headers = 3;
            float height = 150 + (catalog.Entries.Count + headers) * RowHeight + 60;
            var card = MapUi.Panel("Tarjeta", root, MapUi.Ink).rectTransform;
            card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
            card.sizeDelta = new Vector2(Width, height);
            MapUi.Place(MapUi.Panel("Acento", card, MapUi.Accent).rectTransform, Vector2.up, Vector2.up, new Vector2(Margin, -65), new Vector2(Margin + 4, -28));
            Label(card, "Tienda de la banda", 34, MapUi.Paper, TextAnchor.MiddleLeft, 49, -68, 500, -23);
            money = Label(card, "", 26, new Color32(120, 220, 120, 255), TextAnchor.MiddleRight, Width - 330, -68, Width - Margin, -23);
            Label(card, "Esc para salir", 17, MapUi.Muted, TextAnchor.MiddleRight, Width - 330, -100, Width - Margin, -76);
            float y = -120;
            for (int tier = 0; tier < TierNames.Length; tier++)
            {
                Label(card, TierNames[tier], 20, MapUi.Accent, TextAnchor.MiddleLeft, Margin, y - RowHeight, 300, y);
                y -= RowHeight;
                foreach (var entry in catalog.Entries)
                    if ((int)entry.Tier == tier) { AddRow(card, entry, y); y -= RowHeight; }
            }
            message = MapUi.Label("Aviso", card, "", 19, new Color32(255, 160, 131, 255), TextAnchor.MiddleCenter);
            MapUi.Place(message.rectTransform, Vector2.zero, Vector2.right, new Vector2(Margin, 18), new Vector2(-Margin, 52));
            root.gameObject.SetActive(false);
        }

        private void AddRow(RectTransform card, StoreEntry entry, float y)
        {
            var icon = MapUi.Raw("Ícono", card, entry.Item != null ? entry.Item.Icon : null, RowHeight - 4);
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = Vector2.up;
            icon.rectTransform.anchoredPosition = new Vector2(Margin + 30, y - RowHeight / 2);
            Label(card, entry.Label, 20, MapUi.Paper, TextAnchor.MiddleLeft, Margin + 54, y - RowHeight, 430, y);
            var price = Label(card, $"${entry.Price:N0}", 20, MapUi.Paper, TextAnchor.MiddleRight, 430, y - RowHeight, 540, y);
            var state = Label(card, "", 17, MapUi.Muted, TextAnchor.MiddleRight, 556, y - RowHeight, Width - Margin, y);
            var buy = BuyButton(card, y, () => Buy(entry));
            rows.Add((entry, price, state, buy));
        }

        private Button BuyButton(RectTransform card, float y, Action click)
        {
            var r = MapUi.Place(MapUi.Rect("Comprar", card), Vector2.up, Vector2.up, new Vector2(Width - Margin - 130, y - RowHeight + 3), new Vector2(Width - Margin, y - 3));
            var image = r.gameObject.AddComponent<Image>();
            image.color = MapUi.Surface;
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var text = MapUi.Label("Texto", r, "Comprar", 18, MapUi.Paper, TextAnchor.MiddleCenter);
            MapUi.Place(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            button.onClick.AddListener(() => click());
            return button;
        }

        private void Buy(StoreEntry entry)
        {
            var result = StorePurchase.TryBuy(entry, band.Account, band.Unlocks, owner.Inventory, GiveAmmo);
            message.text = StorePurchase.Describe(result, entry);
            message.color = result == PurchaseResult.Bought ? new Color32(120, 220, 120, 255) : new Color32(255, 160, 131, 255);
            if (result == PurchaseResult.Bought) band.SaveNow();
            Refresh();
        }

        private void GiveAmmo(StoreEntry entry)
        {
            if (user != null && entry.Item.Action is IMagazine gun) user.Ammo.AddReserve(entry.Item, gun, entry.Count);
        }

        private void Refresh()
        {
            if (root == null || !IsOpen) return;
            money.text = $"Banda: ${band.Account.Balance:N0}";
            foreach (var (entry, price, state, buy) in rows)
            {
                bool open = band.Unlocks.Allows(entry.Tier);
                buy.gameObject.SetActive(open);
                state.text = open ? "" : entry.Tier == ItemTier.Mid ? "Vende botín de un local" : "Vende botín de joyería o banco";
                price.color = open && band.Account.Balance >= entry.Price ? MapUi.Paper : MapUi.Muted;
            }
        }

        private static Text Label(RectTransform parent, string value, int size, Color color, TextAnchor alignment, float x0, float y0, float x1, float y1)
        {
            var label = MapUi.Label(value, parent, value, size, color, alignment);
            MapUi.Place(label.rectTransform, Vector2.up, Vector2.up, new Vector2(x0, y0), new Vector2(x1, y1));
            return label;
        }
    }
}
