using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Alarma.Economy;
using Alarma.Player.Items;
using Alarma.Player.Masks;
using Alarma.UI.Map;
using Alarma.UI.Hud;

namespace Alarma.UI.Store
{
    // Tienda de la banda (GDD 7.1): productos agrupados por etapa de robo (HeistGuide), del minimarket al banco, con
    // precio, candado si el nivel no está abierto y botón Comprar. Al empezar no se tiene nada: la bolsa y la pistola se
    // compran aquí. Una segunda página es el cuaderno de atracos (HeistGuideView), que abre el cuaderno de la mesa.
    // Solo muestra y pide la compra (StorePurchase decide). Quien la abre decide qué pasa con los controles.
    public sealed class StoreScreen : MonoBehaviour
    {
        private const float Width = 980, RowHeight = 30, HeaderHeight = 34, Margin = 32;
        private static readonly string[] TierNames = { "Inicial", "Medio", "Avanzado" };
        [SerializeField] private StoreCatalog catalog;
        [SerializeField] private BandEconomy band;
        [SerializeField] private PlayerInventory owner;
        [SerializeField] private ItemUser user;
        [SerializeField] private StoreTerminal[] terminals = Array.Empty<StoreTerminal>();
        [SerializeField] private HeistGuide guide;
        [SerializeField] private MaskWardrobe masks;
        private RectTransform shopCard;
        private HeistGuideView guideView;
        private readonly List<(StoreEntry entry, Text price, Text state, Button buy)> rows = new List<(StoreEntry, Text, Text, Button)>();
        private readonly List<(MaskDefinition mask, Text price, Text state, Button buy, Text label)> maskRows = new List<(MaskDefinition, Text, Text, Button, Text)>();
        private RectTransform root;
        private Text money, message;

        public event Action<bool> Toggled;
        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Configure(StoreCatalog products, BandEconomy bandEconomy, PlayerInventory playerInventory, ItemUser itemUser, StoreTerminal[] boards)
        {
            catalog = products; band = bandEconomy; owner = playerInventory; user = itemUser; terminals = boards;
        }

        public void UseGuide(HeistGuide heistGuide) => guide = heistGuide;

        // Sección de máscaras (se compran una vez y se elige cuál ponerse con Q).
        public void UseMasks(MaskWardrobe wardrobe) => masks = wardrobe;

        private IReadOnlyList<MaskDefinition> MaskList => masks != null && masks.Catalog != null ? masks.Catalog.Masks : Array.Empty<MaskDefinition>();

        public void Open() => Open(false);

        // «showGuide»: abre en el cuaderno de atracos en vez de la tienda.
        public void Open(bool showGuide)
        {
            if (root == null) return;
            ShowGuide(showGuide);
            if (IsOpen) return;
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
            foreach (var terminal in terminals) if (terminal != null) terminal.Opened += terminal.OpensGuide ? OnGuide : OnTerminal;
            band.Account.Changed += OnMoney;
            band.Unlocks.Changed += Refresh;
            if (masks != null) masks.Changed += Refresh;
        }

        private void OnDestroy()
        {
            foreach (var terminal in terminals) if (terminal != null) { terminal.Opened -= OnTerminal; terminal.Opened -= OnGuide; }
            if (band != null && band.Account != null) band.Account.Changed -= OnMoney;
            if (band != null && band.Unlocks != null) band.Unlocks.Changed -= Refresh;
            if (masks != null) masks.Changed -= Refresh;
        }

        private void OnTerminal(GameObject _) => Open(false);
        private void OnGuide(GameObject _) => Open(true);

        private void ShowGuide(bool show)
        {
            if (shopCard != null) shopCard.gameObject.SetActive(!show || guideView == null);
            guideView?.SetVisible(show);
        }
        private void OnMoney(int _) => Refresh();

        private void Build()
        {
            var canvas = MapUi.Canvas("Tienda de la banda", transform, 61, MapUi.ScreenScale);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var shade = MapUi.Panel("Oscurecer", canvas.transform, new Color(0, 0, 0, .6f));
            shade.raycastTarget = true;
            root = MapUi.Place(shade.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var groups = Groups();
            int maskCount = MaskList.Count;
            float height = 150 + catalog.Entries.Count * RowHeight + groups.Count * HeaderHeight + 60
                           + (maskCount > 0 ? HeaderHeight + maskCount * RowHeight : 0);
            var card = MapUi.Panel("Tarjeta", root, MapUi.Ink).rectTransform;
            card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
            card.sizeDelta = new Vector2(Width, height);
            shopCard = card;
            MapUi.Place(MapUi.Panel("Acento", card, MapUi.Accent).rectTransform, Vector2.up, Vector2.up, new Vector2(Margin, -65), new Vector2(Margin + 4, -28));
            Label(card, "Tienda de la banda", 34, MapUi.Paper, TextAnchor.MiddleLeft, 49, -68, 500, -23);
            money = Label(card, "", 26, new Color32(120, 220, 120, 255), TextAnchor.MiddleRight, Width - 330, -68, Width - Margin, -23);
            InlineKeys.Write(Label(card, "Salir", 17, MapUi.Muted, TextAnchor.MiddleRight, Width - 420, -100, Width - Margin, -76),
                guide != null ? "Cómo se roba cada local: el cuaderno de la mesa.   [Esc] Salir" : "[Esc] Salir");
            float y = -112;
            foreach (var (title, entries) in groups)
            {
                Label(card, title, 20, MapUi.Accent, TextAnchor.MiddleLeft, Margin, y - HeaderHeight, Width - Margin, y - 4).supportRichText = true;
                y -= HeaderHeight;
                foreach (var entry in entries) { AddRow(card, entry, y); y -= RowHeight; }
            }
            if (maskCount > 0)
            {
                Label(card, "Máscaras   <size=16><color=#A3B7C1>Q para ponértela o quitártela. Si la policía solo vio la máscara, quitártela a escondidas despista.</color></size>",
                    20, MapUi.Accent, TextAnchor.MiddleLeft, Margin, y - HeaderHeight, Width - Margin, y - 4).supportRichText = true;
                y -= HeaderHeight;
                foreach (var mask in MaskList) { if (mask != null) AddMaskRow(card, mask, y); y -= RowHeight; }
            }
            message = MapUi.Label("Aviso", card, "", 19, new Color32(255, 160, 131, 255), TextAnchor.MiddleCenter);
            MapUi.Place(message.rectTransform, Vector2.zero, Vector2.right, new Vector2(Margin, 18), new Vector2(-Margin, 52));
            if (guide != null) guideView = new HeistGuideView(guide, root, id => catalog.Entries.FirstOrDefault(e => e.Item != null && e.Item.Id == id && !e.Ammo)?.Item.DisplayName ?? id);
            root.gameObject.SetActive(false);
        }

        // Grupos de la tienda: una sección por etapa de la guía (en orden de dificultad) y lo que no esté en ninguna al
        // final; sin guía, por nivel como antes.
        private List<(string title, List<StoreEntry> entries)> Groups()
        {
            var groups = new List<(string, List<StoreEntry>)>();
            if (guide == null || guide.Stages.Count == 0)
            {
                for (int tier = 0; tier < TierNames.Length; tier++)
                    groups.Add((TierNames[tier], catalog.Entries.Where(e => (int)e.Tier == tier).ToList()));
                return groups;
            }
            for (int i = 0; i < guide.Stages.Count; i++)
            {
                var stage = guide.Stages[i];
                var entries = catalog.Entries.Where(e => e.Item != null && guide.StageOf(e.Item.Id) == i).ToList();
                if (entries.Count == 0) continue;
                groups.Add(($"{i + 1}. {stage.Title}   <size=16><color=#F2C14E>{stage.Stars} estrella{(stage.Stars > 1 ? "s" : "")}</color><color=#A3B7C1> · nivel {TierNames[(int)stage.Tier]}</color></size>", entries));
            }
            var rest = catalog.Entries.Where(e => e.Item == null || guide.StageOf(e.Item.Id) < 0).ToList();
            if (rest.Count > 0) groups.Add(("Otros", rest));
            return groups;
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

        private void AddMaskRow(RectTransform card, MaskDefinition mask, float y)
        {
            Label(card, mask.DisplayName, 20, MapUi.Paper, TextAnchor.MiddleLeft, Margin + 54, y - RowHeight, 430, y);
            var price = Label(card, $"${mask.Price:N0}", 20, MapUi.Paper, TextAnchor.MiddleRight, 430, y - RowHeight, 540, y);
            var state = Label(card, "", 17, MapUi.Muted, TextAnchor.MiddleRight, 556, y - RowHeight, Width - Margin - 140, y);
            var buy = BuyButton(card, y, () => BuyMask(mask));
            maskRows.Add((mask, price, state, buy, buy.GetComponentInChildren<Text>()));
        }

        private void BuyMask(MaskDefinition mask)
        {
            if (masks.Owns(mask))
            {
                masks.Select(mask);
                message.text = $"Elegiste {mask.DisplayName}. Pulsa Q para ponértela.";
                message.color = new Color32(120, 220, 120, 255);
                band.SaveNow();
                Alarma.Core.Events.GameSounds.Play(Alarma.Core.Events.SoundCue.UiConfirm);
                Refresh();
                return;
            }
            var result = MaskPurchase.TryBuy(mask, band.Account, masks);
            message.text = MaskPurchase.Describe(result, mask);
            message.color = result == MaskPurchaseResult.Bought ? new Color32(120, 220, 120, 255) : new Color32(255, 160, 131, 255);
            if (result == MaskPurchaseResult.Bought) band.SaveNow();
            Alarma.Core.Events.GameSounds.Play(result == MaskPurchaseResult.Bought ? Alarma.Core.Events.SoundCue.UiConfirm : Alarma.Core.Events.SoundCue.UiError);
            Refresh();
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
            Alarma.Core.Events.GameSounds.Play(result == PurchaseResult.Bought ? Alarma.Core.Events.SoundCue.UiConfirm : Alarma.Core.Events.SoundCue.UiError);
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
            foreach (var (mask, price, state, buy, label) in maskRows)
            {
                bool owned = masks.Owns(mask), chosen = owned && masks.Selected == mask;
                state.text = chosen ? "Elegida" : owned ? "Tuya" : "";
                if (label != null) label.text = owned ? "Elegir" : "Comprar";
                buy.gameObject.SetActive(!chosen);
                price.color = owned || band.Account.Balance >= mask.Price ? MapUi.Paper : MapUi.Muted;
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
