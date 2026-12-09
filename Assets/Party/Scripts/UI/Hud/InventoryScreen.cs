using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.Player.Items;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Inventario completo (Tab, GDD 8.2): la mochila en cuadrícula, la barra rápida debajo y la ficha del objeto elegido
    // (nombre, tipo, descripción y para qué sirve). Se arrastra cualquier objeto a cualquier espacio (barra o mochila);
    // doble clic en la mochila lo equipa; clic en un objeto y luego en un espacio lo pone ahí; clic en un espacio de la
    // barra sin nada elegido lo devuelve a la mochila. Quien lo abre decide qué hacer con los controles (evento Toggled).
    public sealed class InventoryScreen : MonoBehaviour
    {
        private const int Columns = 5;
        private const float Cell = 90, Gap = 10, Margin = 32, DoubleClick = .35f;
        private static readonly string[] Categories = { "Arma", "Herramienta", "Consumible", "Equipo" };
        [SerializeField] private PlayerInventory owner;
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

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public void Open()
        {
            if (root == null || IsOpen) return;
            picked = -1;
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
            card.sizeDelta = new Vector2(gridWidth + 350, gridHeight + 300);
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
        }

        private static Text Label(string name, Transform parent, string value, int size, Color color, TextAnchor alignment, Vector2 min, Vector2 max)
        {
            var label = MapUi.Label(name, parent, value, size, color, alignment);
            MapUi.Place(label.rectTransform, Vector2.up, Vector2.up, min, max);
            return label;
        }

        private void OnDestroy()
        {
            if (inventory != null) inventory.Changed -= Refresh;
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
        }
    }
}
