using System;
using UnityEngine;
using UnityEngine.UI;
using Alarma.Player.Items;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Un espacio de inventario dibujado por código: marco, ícono, cantidad, número de tecla y el tipo que acepta si está vacío.
    // Lo usan la barra rápida y la pantalla de la mochila, así ambos se ven iguales.
    internal sealed class ItemSlotWidget
    {
        public static readonly Color Accent = MapUi.Accent;
        private static readonly Color Stowed = new Color32(142, 123, 89, 255);
        private static readonly Color Fill = new Color32(28, 39, 50, 246);
        private readonly Image frame;
        private readonly Image line;
        private readonly RawImage icon;
        private readonly Text count, hint;

        public RectTransform Rect { get; }

        public ItemSlotWidget(Transform parent, string name, float size, string key, Action onClick)
        {
            Rect = MapUi.Rect(name, parent);
            Rect.sizeDelta = new Vector2(size, size);
            frame = Rect.gameObject.AddComponent<Image>();
            frame.color = MapUi.Border;
            frame.raycastTarget = onClick != null;
            var inside = MapUi.Panel("Fondo", Rect, Fill).rectTransform;
            MapUi.Place(inside, Vector2.zero, Vector2.one, new Vector2(1, 1), new Vector2(-1, -1));
            icon = MapUi.Raw("Ícono", Rect, null, size);
            MapUi.Place(icon.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 7), new Vector2(-8, -9));
            line = MapUi.Panel("Selección", Rect, Accent);
            MapUi.Place(line.rectTransform, Vector2.zero, Vector2.right, new Vector2(8, 0), new Vector2(-8, 3));
            line.enabled = false;
            hint = MapUi.Label("Tipo", Rect, "", Mathf.RoundToInt(size * .15f), new Color(1, 1, 1, .45f), TextAnchor.MiddleCenter);
            MapUi.Place(hint.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            count = MapUi.Label("Cantidad", Rect, "", Mathf.RoundToInt(size * .22f), Color.white, TextAnchor.LowerRight);
            MapUi.Place(count.rectTransform, Vector2.zero, Vector2.one, new Vector2(6, 4), new Vector2(-8, -4));
            if (!string.IsNullOrEmpty(key))
            {
                var number = MapUi.Label("Tecla", Rect, key, Mathf.RoundToInt(size * .2f), Accent, TextAnchor.UpperLeft);
                MapUi.Place(number.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 4), new Vector2(-4, -4));
            }
            if (onClick != null)
            {
                var button = Rect.gameObject.AddComponent<Button>();
                button.targetGraphic = frame;
                button.onClick.AddListener(() => onClick());
            }
        }

        // Espacio que no guarda objetos del inventario (la ropa): ícono, texto si no hay ícono, resaltado y apagado.
        public void ShowIcon(Texture2D picture, string label, bool highlighted, bool dimmed = false)
        {
            icon.texture = picture;
            icon.enabled = picture != null;
            count.text = "";
            hint.text = label;
            line.enabled = highlighted;
            frame.color = highlighted ? Accent : MapUi.Border;
            icon.color = dimmed ? new Color(1, 1, 1, .3f) : Color.white;
        }

        // emptyLabel: lo que acepta el espacio cuando no tiene nada (en la barra rápida).
        // stowed: es el espacio elegido pero su objeto está guardado (se ve apagado).
        // «amount»: texto de la esquina en lugar de la cantidad (las balas de un arma, «12/36»).
        public void Show(ItemStack stack, string emptyLabel, bool highlighted, bool stowed = false, string amount = null)
        {
            icon.texture = stack.IsEmpty ? null : stack.Item.Icon;
            icon.enabled = icon.texture != null;
            count.text = amount ?? (stack.Count > 1 ? "x" + stack.Count : "");
            hint.text = stack.IsEmpty ? emptyLabel : (icon.enabled ? "" : stack.Item.DisplayName);
            line.enabled = highlighted && !stowed;
            frame.color = highlighted ? (stowed ? Stowed : Accent) : MapUi.Border;
            icon.color = stowed ? new Color(1, 1, 1, .62f) : Color.white;
        }
    }
}
