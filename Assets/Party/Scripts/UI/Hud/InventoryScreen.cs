using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.Player.Items;
using Alarma.Player.Masks;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Inventario completo (Tab, GDD 8.2): la mochila en cuadrícula, la barra rápida debajo y la ficha del objeto elegido
    // (nombre, tipo, descripción y para qué sirve). Se arrastra cualquier objeto a cualquier espacio (barra o mochila);
    // doble clic en la mochila lo equipa; clic en un objeto y luego en un espacio lo pone ahí; clic en un espacio de la
    // barra sin nada elegido lo devuelve a la mochila. Fila «Accesorios»: una casilla con la máscara elegida; las flechas
    // (botones o teclado) pasan por las compradas y clic o Q la pone o la quita. Quien lo abre decide qué hacer con los controles.
    public sealed class InventoryScreen : MonoBehaviour
    {
        private const int Columns = 5;
        private const float Cell = 90, Gap = 10, Margin = 32, DoubleClick = .35f;
        private static readonly string[] Categories = { "Arma", "Herramienta", "Consumible", "Equipo" };
        [SerializeField] private PlayerInventory owner;
        [SerializeField] private MaskWearer wearer;
        [SerializeField] private MaskWardrobe masks;
        private const float ArrowWidth = 40;
        private ItemSlotWidget face;
        private Button previousMask, nextMask;
        private Text accessoriesTitle, accessoryInfo, empty;
        private MaskDefinition shownMask;
        private Inventory inventory;
        private ItemSlotWidget[] backpack, hotbar;
        private Text itemName, details, message, capacity, about, help;
        private RawImage preview, ghost;
        private ItemDragCell dragging;
        private RectTransform root;
        private int picked = -1, lastClicked = -1;
        private float lastClickTime;

        public event Action<bool> Toggled;
        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Configure(PlayerInventory playerInventory) => owner = playerInventory;

        // Fila de accesorios (máscaras). Sin esto, el inventario se ve como antes.
        public void UseMasks(MaskWearer maskWearer, MaskWardrobe wardrobe) { wearer = maskWearer; masks = wardrobe; }

        private bool HasClothes => wearer != null && masks != null && masks.Catalog != null;

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Open()
        {
            if (root == null || IsOpen) return;
            picked = -1;
            shownMask = null;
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
            if (owner == null || owner.Inventory == null) { enabled = false; return; }
            inventory = owner.Inventory;
            var canvas = MapUi.Canvas("Inventario", transform, 60, MapUi.ScreenScale);
            canvas.gameObject.AddComponent<GraphicRaycaster>(); // sin esto el ratón no alcanza las celdas: ni clic ni arrastre
            root = MapUi.Place(MapUi.Rect("Pantalla", canvas.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = MapUi.Panel("Oscurecer", root, new Color(0, 0, 0, .6f));
            dim.raycastTarget = true;
            MapUi.Place(dim.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            int rows = Mathf.CeilToInt(inventory.BackpackSize / (float)Columns);
            float gridWidth = Columns * Cell + (Columns - 1) * Gap, gridHeight = rows * Cell + (rows - 1) * Gap;
            var card = MapUi.Panel("Tarjeta", root, MapUi.Ink).rectTransform;
            card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
            card.sizeDelta = new Vector2(gridWidth + 350, gridHeight + 300 + (HasClothes ? Cell + 50 : 0));
            MapUi.Place(MapUi.Panel("Acento", card, MapUi.Accent).rectTransform, Vector2.up, Vector2.up,
                new Vector2(Margin, -65), new Vector2(Margin + 4, -28));
            Label("Inventario", card, "Inventario", 34, MapUi.Paper, TextAnchor.MiddleLeft, new Vector2(49, -68), new Vector2(345, -23));
            var tab = MapUi.Label("Cerrar", card, "", 17, MapUi.Muted, TextAnchor.MiddleRight);
            InlineKeys.Write(tab, "[Tab] Cerrar");
            MapUi.Place(tab.rectTransform, Vector2.one, Vector2.one, new Vector2(-103, -65), new Vector2(-Margin, -23));
            Label("Equipo", card, "Equipo", 18, MapUi.Muted, TextAnchor.MiddleLeft, new Vector2(Margin, -103), new Vector2(150, -83));
            capacity = Label("Ocupación", card, "", 17, MapUi.Muted, TextAnchor.MiddleRight, new Vector2(gridWidth - 55, -103), new Vector2(gridWidth + Margin, -83));
            backpack = new ItemSlotWidget[inventory.BackpackSize];
            for (int i = 0; i < backpack.Length; i++)
            {
                int index = i;
                backpack[i] = CreateCell(card, "Mochila " + (i + 1), null, () => PickBackpack(index), false, index);
                backpack[i].Rect.anchoredPosition = new Vector2(Margin + Cell / 2 + (i % Columns) * (Cell + Gap), -110 - Cell / 2 - (i / Columns) * (Cell + Gap));
            }
            var bar = MapUi.Label("Barra", card, "Barra rápida", 19, MapUi.Muted, TextAnchor.MiddleLeft);
            MapUi.Place(bar.rectTransform, Vector2.zero, Vector2.right, new Vector2(Margin, Cell + 46), new Vector2(-Margin, Cell + 70));
            hotbar = new ItemSlotWidget[inventory.HotbarSize];
            for (int i = 0; i < hotbar.Length; i++)
            {
                int slot = i;
                hotbar[i] = CreateCell(card, "Barra " + (i + 1), (i + 1).ToString(), () => PickHotbar(slot), true, slot);
                hotbar[i].Rect.anchorMin = hotbar[i].Rect.anchorMax = Vector2.zero;
                hotbar[i].Rect.anchoredPosition = new Vector2(Margin + Cell / 2 + i * (Cell + Gap), 40 + Cell / 2);
            }
            if (HasClothes) BuildClothes(card);
            float right = gridWidth + 55;
            var itemCard = MapUi.Place(MapUi.Panel("Ficha", card, MapUi.Surface).rectTransform, Vector2.up, Vector2.up,
                new Vector2(right, -110 - gridHeight), new Vector2(right + 263, -110));
            preview = MapUi.Raw("Vista del equipo", itemCard, null, 204);
            preview.rectTransform.sizeDelta = new Vector2(150, 150);
            preview.rectTransform.anchorMin = preview.rectTransform.anchorMax = new Vector2(.5f, .78f);
            itemName = Label("Nombre", itemCard, "", 24, MapUi.Paper, TextAnchor.MiddleLeft,
                new Vector2(22, 150 - gridHeight), new Vector2(245, 186 - gridHeight));
            itemName.horizontalOverflow = HorizontalWrapMode.Wrap;
            details = Label("Tipo", itemCard, "", 17, MapUi.Accent, TextAnchor.MiddleLeft,
                new Vector2(22, 124 - gridHeight), new Vector2(245, 150 - gridHeight));
            // Descripción y para qué sirve: así se entiende cada herramienta sin salir del juego.
            about = Label("Descripción", itemCard, "", 17, new Color(.8f, .83f, .87f), TextAnchor.UpperLeft,
                new Vector2(22, 10 - gridHeight), new Vector2(245, 122 - gridHeight));
            about.horizontalOverflow = HorizontalWrapMode.Wrap;
            about.verticalOverflow = VerticalWrapMode.Truncate;
            // Textos largos se achican lo justo para entrar completos (nunca menos de 14).
            about.resizeTextForBestFit = true;
            about.resizeTextMinSize = 14;
            about.resizeTextMaxSize = 17;
            help = MapUi.Label("Ayuda", card, "<b>Arrastra</b> un objeto a cualquier espacio  ·  <b>Doble clic</b>: a la barra  ·  <b>Clic</b> en la barra: a la mochila", 16, MapUi.Muted, TextAnchor.MiddleLeft);
            help.supportRichText = true;
            MapUi.Place(help.rectTransform, Vector2.zero, Vector2.right, new Vector2(Margin, 4), new Vector2(-Margin, 28));
            message = MapUi.Label("Aviso", card, "", 17, new Color32(255, 160, 131, 255), TextAnchor.MiddleRight);
            MapUi.Place(message.rectTransform, Vector2.zero, Vector2.right, new Vector2(right, 37), new Vector2(-Margin, 70));
            // Ícono que sigue al puntero mientras se arrastra; no tapa los clics para que el espacio de abajo reciba el soltar.
            ghost = MapUi.Raw("Arrastre", root, null, Cell);
            ghost.rectTransform.sizeDelta = new Vector2(Cell * .8f, Cell * .8f);
            ghost.raycastTarget = false;
            ghost.color = new Color(1, 1, 1, .85f);
            ghost.enabled = false;
            root.gameObject.SetActive(false);
            inventory.Changed += Refresh;
            if (HasClothes) { masks.Changed += Refresh; wearer.Toggled += OnMaskToggled; }
        }

        // Fila «Accesorios» sobre la barra rápida: una sola casilla con la máscara elegida y flechas para cambiarla
        // (solo las compradas, de la más barata a la más cara). Sin máscaras compradas, solo un aviso.
        private void BuildClothes(RectTransform card)
        {
            accessoriesTitle = MapUi.Label("Accesorios", card, "Accesorios", 19, MapUi.Muted, TextAnchor.MiddleLeft);
            accessoriesTitle.supportRichText = true;
            MapUi.Place(accessoriesTitle.rectTransform, Vector2.zero, Vector2.right, new Vector2(Margin, 2 * Cell + 86), new Vector2(-Margin, 2 * Cell + 110));
            float y = Cell + 80 + Cell / 2;
            previousMask = Arrow(card, "‹", Margin + ArrowWidth / 2, y, () => CycleMask(-1));
            face = new ItemSlotWidget(card, "Accesorio", Cell, "Q", ClickFace);
            face.Rect.anchorMin = face.Rect.anchorMax = Vector2.zero;
            face.Rect.anchoredPosition = new Vector2(Margin + ArrowWidth + Gap + Cell / 2, y);
            nextMask = Arrow(card, "›", Margin + ArrowWidth + Gap + Cell + Gap + ArrowWidth / 2, y, () => CycleMask(1));
            accessoryInfo = MapUi.Label("Accesorio elegido", card, "", 18, MapUi.Paper, TextAnchor.MiddleLeft);
            accessoryInfo.supportRichText = true;
            MapUi.Place(accessoryInfo.rectTransform, Vector2.zero, Vector2.zero,
                new Vector2(Margin + 2 * ArrowWidth + 3 * Gap + Cell, Cell + 80), new Vector2(Margin + Columns * (Cell + Gap), 2 * Cell + 80));
            accessoryInfo.horizontalOverflow = HorizontalWrapMode.Wrap;
            empty = MapUi.Label("Sin accesorios", card, "Aún no tienes accesorios. Las máscaras se compran en la tienda de la guarida.", 17, MapUi.Muted, TextAnchor.MiddleLeft);
            MapUi.Place(empty.rectTransform, Vector2.zero, Vector2.zero, new Vector2(Margin, Cell + 80), new Vector2(Margin + Columns * (Cell + Gap), 2 * Cell + 80));
            empty.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private static Button Arrow(RectTransform card, string glyph, float x, float y, Action click)
        {
            var rect = MapUi.Rect("Flecha " + glyph, card);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.sizeDelta = new Vector2(ArrowWidth, Cell);
            rect.anchoredPosition = new Vector2(x, y);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = MapUi.Surface;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => click());
            var text = MapUi.Label("Texto", rect, glyph, 40, MapUi.Paper, TextAnchor.MiddleCenter);
            MapUi.Place(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return button;
        }

        private void Update()
        {
            if (!IsOpen || !HasClothes || Keyboard.current == null) return;
            if (Keyboard.current.leftArrowKey.wasPressedThisFrame) CycleMask(-1);
            else if (Keyboard.current.rightArrowKey.wasPressedThisFrame) CycleMask(1);
        }

        private void CycleMask(int step)
        {
            if (masks.Owned.Count < 2) return;
            GameSounds.Play(SoundCue.UiClick);
            masks.Cycle(step);
            shownMask = masks.Selected;
            Refresh();
        }

        private void ClickFace()
        {
            if (masks.Selected == null) return;
            GameSounds.Play(SoundCue.UiClick);
            wearer.SetWorn(!wearer.Masked);
            shownMask = masks.Selected;
            Refresh();
        }

        private void OnMaskToggled(bool _) => Refresh();

        private static Text Label(string name, Transform parent, string value, int size, Color color, TextAnchor alignment, Vector2 min, Vector2 max)
        {
            var label = MapUi.Label(name, parent, value, size, color, alignment);
            MapUi.Place(label.rectTransform, Vector2.up, Vector2.up, min, max);
            return label;
        }

        private void OnDestroy()
        {
            if (inventory != null) inventory.Changed -= Refresh;
            if (masks != null) masks.Changed -= Refresh;
            if (wearer != null) wearer.Toggled -= OnMaskToggled;
        }

        private ItemSlotWidget CreateCell(RectTransform card, string name, string key, Action click, bool isHotbar, int index)
        {
            var widget = new ItemSlotWidget(card, name, Cell, key, click);
            widget.Rect.anchorMin = widget.Rect.anchorMax = new Vector2(0, 1);
            widget.Rect.gameObject.AddComponent<ItemDragCell>().Configure(this, isHotbar, index);
            return widget;
        }

        private ItemStack StackAt(ItemDragCell cell) => cell.Hotbar ? inventory.Hotbar(cell.Index) : inventory.Backpack(cell.Index);

        internal void BeginDrag(ItemDragCell cell, PointerEventData eventData)
        {
            var stack = StackAt(cell);
            if (stack.IsEmpty) return;
            dragging = cell;
            picked = -1;
            message.text = "";
            ghost.texture = stack.Item.Icon;
            ghost.enabled = ghost.texture != null;
            ghost.transform.SetAsLastSibling();
            Drag(eventData);
        }

        internal void Drag(PointerEventData eventData)
        {
            if (dragging == null) return;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(root, eventData.position, eventData.pressEventCamera, out var point))
                ghost.rectTransform.position = point;
        }

        // Soltar fuera de un espacio no mueve nada.
        internal void EndDrag()
        {
            dragging = null;
            ghost.enabled = false;
        }

        internal void Drop(ItemDragCell target)
        {
            if (dragging == null || target == dragging) return;
            var item = StackAt(dragging).Item;
            if (inventory.Move(dragging.Hotbar, dragging.Index, target.Hotbar, target.Index)) GameSounds.Play(SoundCue.UiClick);
            else
            {
                message.text = item != null && item.Category == ItemCategory.Equipment ? NoSlotFor(item) : "No se puede poner ahí.";
                GameSounds.Play(SoundCue.UiError);
            }
            Refresh();
        }

        private void PickBackpack(int index)
        {
            message.text = "";
            GameSounds.Play(SoundCue.UiClick);
            bool twice = index == lastClicked && Time.unscaledTime - lastClickTime < DoubleClick;
            lastClicked = index; lastClickTime = Time.unscaledTime;
            var stack = inventory.Backpack(index);
            if (twice && !stack.IsEmpty)
            {
                if (inventory.QuickEquip(index)) { picked = -1; message.text = stack.Item.DisplayName + " equipado"; }
                else message.text = NoSlotFor(stack.Item);
                lastClicked = -1;
                Refresh();
                return;
            }
            picked = stack.IsEmpty ? -1 : index;
            shownMask = null;
            Refresh();
        }

        private void PickHotbar(int slot)
        {
            if (picked >= 0)
            {
                var item = inventory.Backpack(picked).Item;
                if (inventory.Equip(picked, slot)) { picked = -1; message.text = ""; }
                else
                {
                    message.text = item != null && item.Category == ItemCategory.Equipment ? NoSlotFor(item) : "No se puede poner ahí.";
                    GameSounds.Play(SoundCue.UiError);
                }
            }
            else if (!inventory.Hotbar(slot).IsEmpty && !inventory.Unequip(slot)) message.text = "La mochila está llena.";
            Refresh();
        }

        private static string NoSlotFor(ItemDefinition item)
            => item.Category == ItemCategory.Equipment ? item.DisplayName + " se usa desde la mochila" : "No hay espacio para " + item.DisplayName;

        private void Refresh()
        {
            if (root == null || !IsOpen) return;
            int used = 0;
            for (int i = 0; i < backpack.Length; i++)
            {
                var stack = inventory.Backpack(i);
                if (!stack.IsEmpty) used++;
                backpack[i].Show(stack, "", i == picked);
            }
            for (int i = 0; i < hotbar.Length; i++) hotbar[i].Show(inventory.Hotbar(i), inventory.SlotLabel(i), false);
            capacity.text = $"{used} / {backpack.Length}";
            var selected = picked >= 0 ? inventory.Backpack(picked) : inventory.SelectedStack;
            preview.texture = selected.IsEmpty ? null : selected.Item.Icon;
            preview.enabled = preview.texture != null;
            itemName.text = selected.IsEmpty ? "" : selected.Item.DisplayName;
            details.text = selected.IsEmpty ? "" : Categories[(int)selected.Item.Category] + (selected.Count > 1 ? $" · ×{selected.Count}" : "");
            about.text = selected.IsEmpty ? "Elige un objeto para ver qué hace." : ItemGuide.Describe(selected.Item);
            if (HasClothes) RefreshClothes();
        }

        private void RefreshClothes()
        {
            var owned = masks.Owned;
            bool any = owned.Count > 0;
            empty.gameObject.SetActive(!any);
            accessoriesTitle.text = !any ? "Accesorios"
                : "Accesorios   <size=15>" + (owned.Count > 1 ? "flechas: elegir · " : "") + "clic o Q: ponértela o quitártela</size>";
            face.Rect.gameObject.SetActive(any);
            accessoryInfo.gameObject.SetActive(any);
            previousMask.gameObject.SetActive(any && owned.Count > 1);
            nextMask.gameObject.SetActive(any && owned.Count > 1);
            var chosen = masks.Selected;
            if (any && chosen != null)
            {
                bool on = wearer.Masked;
                face.ShowIcon(chosen.Icon, chosen.Icon != null ? "" : chosen.DisplayName, on);
                int index = 0;
                for (int i = 0; i < owned.Count; i++) if (owned[i] == chosen) index = i;
                accessoryInfo.text = $"<b>{chosen.DisplayName}</b>   <color=#A3B7C1>{index + 1} de {owned.Count}</color>\n"
                                     + (on ? "<color=#F2C14E>Puesta</color>" : "<color=#A3B7C1>Guardada</color>");
            }
            if (shownMask == null) return;
            // Ficha de la máscara elegida en la fila de accesorios.
            preview.texture = shownMask.Icon;
            preview.enabled = preview.texture != null;
            itemName.text = shownMask.DisplayName;
            details.text = "Accesorio · máscara" + (masks.Owns(shownMask) ? "" : $" · ${shownMask.Price:N0}");
            about.text = "Tapa tu cara. En la calle, la policía sospecha de alguien enmascarado. Si solo te vieron con ella, "
                         + "quitártela a escondidas hace que te pierdan el rastro más rápido. Q la pone o la quita.";
        }
    }
}
