using System;
using UnityEngine;
using UnityEngine.UI;
using Alarma.Player.Items;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Inventario completo (Tab, GDD 8.2): la mochila en cuadrícula, la barra rápida debajo y la ficha del objeto elegido.
    // Clic en un objeto de la mochila y luego en un espacio de la barra para equiparlo; clic en un espacio de la barra
    // sin nada elegido lo devuelve a la mochila. Quien lo abre decide qué hacer con los controles (evento Toggled).
    public sealed class InventoryScreen : MonoBehaviour
    {
        private const int Columns = 5;
        private const float Cell = 90, Gap = 10, Margin = 32;
        private static readonly string[] Categories = { "Arma", "Herramienta", "Consumible", "Equipo" };
        [SerializeField] private PlayerInventory owner;
        private Inventory inventory;
        private ItemSlotWidget[] backpack, hotbar;
        private Text itemName, details, message, capacity;
        private RawImage preview;
        private RectTransform root;
        private int picked = -1;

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
            var canvas = MapUi.Canvas("Inventario", transform, 60);
            root = MapUi.Place(MapUi.Rect("Pantalla", canvas.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = MapUi.Panel("Oscurecer", root, new Color(0, 0, 0, .6f));
            dim.raycastTarget = true;
            MapUi.Place(dim.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            int rows = Mathf.CeilToInt(inventory.BackpackSize / (float)Columns);
            float gridWidth = Columns * Cell + (Columns - 1) * Gap, gridHeight = rows * Cell + (rows - 1) * Gap;
            var card = MapUi.Panel("Tarjeta", root, MapUi.Ink).rectTransform;
            card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
            card.sizeDelta = new Vector2(gridWidth + 350, gridHeight + 266);
            MapUi.Place(MapUi.Panel("Acento", card, MapUi.Accent).rectTransform, Vector2.up, Vector2.up,
                new Vector2(Margin, -65), new Vector2(Margin + 4, -28));
            Label("Inventario", card, "Inventario", 34, MapUi.Paper, TextAnchor.MiddleLeft, new Vector2(49, -68), new Vector2(345, -23));
            var tab = MapUi.Label("Cerrar", card, "Tab", 17, MapUi.Muted, TextAnchor.MiddleRight);
            MapUi.Place(tab.rectTransform, Vector2.one, Vector2.one, new Vector2(-103, -65), new Vector2(-Margin, -23));
            Label("Equipo", card, "Equipo", 18, MapUi.Muted, TextAnchor.MiddleLeft, new Vector2(Margin, -103), new Vector2(150, -83));
            capacity = Label("Ocupación", card, "", 17, MapUi.Muted, TextAnchor.MiddleRight, new Vector2(gridWidth - 55, -103), new Vector2(gridWidth + Margin, -83));
            backpack = new ItemSlotWidget[inventory.BackpackSize];
            for (int i = 0; i < backpack.Length; i++)
            {
                int index = i;
                backpack[i] = CreateCell(card, "Mochila " + (i + 1), null, () => PickBackpack(index));
                backpack[i].Rect.anchoredPosition = new Vector2(Margin + Cell / 2 + (i % Columns) * (Cell + Gap), -110 - Cell / 2 - (i / Columns) * (Cell + Gap));
            }
            var bar = MapUi.Label("Barra", card, "Barra rápida", 19, MapUi.Muted, TextAnchor.MiddleLeft);
            MapUi.Place(bar.rectTransform, Vector2.zero, Vector2.right, new Vector2(Margin, Cell + 38), new Vector2(-Margin, Cell + 62));
            hotbar = new ItemSlotWidget[inventory.HotbarSize];
            for (int i = 0; i < hotbar.Length; i++)
            {
                int slot = i;
                hotbar[i] = CreateCell(card, "Barra " + (i + 1), (i + 1).ToString(), () => PickHotbar(slot));
                hotbar[i].Rect.anchorMin = hotbar[i].Rect.anchorMax = Vector2.zero;
                hotbar[i].Rect.anchoredPosition = new Vector2(Margin + Cell / 2 + i * (Cell + Gap), 32 + Cell / 2);
            }
            float right = gridWidth + 55;
            var itemCard = MapUi.Place(MapUi.Panel("Ficha", card, MapUi.Surface).rectTransform, Vector2.up, Vector2.up,
                new Vector2(right, -110 - gridHeight), new Vector2(right + 263, -110));
            preview = MapUi.Raw("Vista del equipo", itemCard, null, 204);
            preview.rectTransform.anchorMin = preview.rectTransform.anchorMax = new Vector2(.5f, .62f);
            itemName = Label("Nombre", itemCard, "", 24, MapUi.Paper, TextAnchor.MiddleLeft,
                new Vector2(22, 56 - gridHeight), new Vector2(245, 92 - gridHeight));
            itemName.horizontalOverflow = HorizontalWrapMode.Wrap;
            details = Label("Tipo", itemCard, "", 17, MapUi.Muted, TextAnchor.MiddleLeft,
                new Vector2(22, 28 - gridHeight), new Vector2(245, 55 - gridHeight));
            message = MapUi.Label("Aviso", card, "", 17, new Color32(255, 160, 131, 255), TextAnchor.MiddleRight);
            MapUi.Place(message.rectTransform, Vector2.zero, Vector2.right, new Vector2(right, 37), new Vector2(-Margin, 70));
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

        private static ItemSlotWidget CreateCell(RectTransform card, string name, string key, Action click)
        {
            var widget = new ItemSlotWidget(card, name, Cell, key, click);
            widget.Rect.anchorMin = widget.Rect.anchorMax = new Vector2(0, 1);
            return widget;
        }

        private void PickBackpack(int index)
        {
            message.text = "";
            picked = inventory.Backpack(index).IsEmpty ? -1 : index;
            Refresh();
        }

        private void PickHotbar(int slot)
        {
            if (picked >= 0)
            {
                if (inventory.Equip(picked, slot)) { picked = -1; message.text = ""; }
                else message.text = "Ranura incompatible";
            }
            else if (!inventory.Hotbar(slot).IsEmpty && !inventory.Unequip(slot)) message.text = "La mochila está llena.";
            Refresh();
        }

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
        }
    }
}
