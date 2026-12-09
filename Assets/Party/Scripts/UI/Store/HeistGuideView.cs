using UnityEngine;
using UnityEngine.UI;
using Alarma.Economy;
using Alarma.UI.Hud;
using Alarma.UI.Map;

namespace Alarma.UI.Store
{
    // Cuaderno de atracos de la mesa de la guarida: una hoja de papel por etapa (del minimarket al banco) con cuántas
    // estrellas da, cómo se roba, qué hace la policía y qué conviene comprar. Se pasa de hoja con los botones.
    // Solo muestra la guía (HeistGuide); la pantalla de la tienda la aloja y decide cuándo se ve.
    public sealed class HeistGuideView
    {
        private const float Width = 860, Height = 640, Margin = 46;
        private static readonly Color Paper = new Color32(244, 236, 214, 255), InkColor = new Color32(40, 38, 44, 255),
            Pencil = new Color32(120, 104, 88, 255), Red = new Color32(176, 46, 40, 255);
        private readonly HeistGuide guide;
        private readonly RectTransform page;
        private readonly Text title, stars, howTo, police, items, number;
        private readonly System.Func<string, string> nameOf;
        private int index;

        // «itemName»: nombre visible de un objeto por su id (lo da la tienda, que conoce el catálogo).
        public HeistGuideView(HeistGuide heistGuide, RectTransform parent, System.Func<string, string> itemName)
        {
            guide = heistGuide;
            nameOf = itemName;
            var cover = MapUi.Panel("Cuaderno", parent, new Color32(52, 40, 34, 255)).rectTransform;
            cover.anchorMin = cover.anchorMax = new Vector2(.5f, .5f);
            cover.sizeDelta = new Vector2(Width + 28, Height + 28);
            page = cover;
            var sheet = MapUi.Panel("Hoja", cover, Paper).rectTransform;
            MapUi.Place(sheet, Vector2.zero, Vector2.one, new Vector2(14, 14), new Vector2(-14, -14));
            // Renglones y margen rojo, como un cuaderno escolar.
            for (float y = 120; y < Height - 30; y += 32)
                MapUi.Place(MapUi.Panel("Renglón", sheet, new Color(.55f, .65f, .8f, .25f)).rectTransform, Vector2.up, Vector2.one,
                    new Vector2(0, -y - 1), new Vector2(0, -y));
            MapUi.Place(MapUi.Panel("Margen", sheet, new Color(Red.r, Red.g, Red.b, .45f)).rectTransform, Vector2.zero, Vector2.up,
                new Vector2(Margin - 14, 0), new Vector2(Margin - 12, 0));

            var head = Label(sheet, "CUADERNO DE ATRACOS", 16, Pencil, TextAnchor.UpperLeft, Margin, -40, -Margin, -16);
            head.fontStyle = FontStyle.Bold;
            InlineKeys.Write(Label(sheet, "", 16, Pencil, TextAnchor.UpperRight, Margin, -40, -Margin, -16), "[Esc] Cerrar");
            title = Label(sheet, "", 34, InkColor, TextAnchor.UpperLeft, Margin, -88, -Margin, -44);
            title.fontStyle = FontStyle.Bold;
            stars = Label(sheet, "", 19, Red, TextAnchor.UpperLeft, Margin, -118, -Margin, -90);
            stars.fontStyle = FontStyle.Bold;
            howTo = Label(sheet, "", 20, InkColor, TextAnchor.UpperLeft, Margin, -360, -Margin, -128);
            police = Label(sheet, "", 19, Red, TextAnchor.UpperLeft, Margin, -450, -Margin, -368);
            items = Label(sheet, "", 18, Pencil, TextAnchor.UpperLeft, Margin, -560, -Margin, -458);
            number = Label(sheet, "", 16, Pencil, TextAnchor.LowerCenter, Margin, 18, -Margin, 50, true);
            Button(sheet, "‹ Anterior", new Vector2(Margin, 16), () => Turn(-1));
            Button(sheet, "Siguiente ›", new Vector2(Width - Margin - 170, 16), () => Turn(1));
            Show();
            SetVisible(false);
        }

        public void SetVisible(bool visible) { page.gameObject.SetActive(visible); if (visible) Show(); }

        private void Turn(int step)
        {
            int count = guide.Stages.Count + 1; // la última hoja: consejos generales
            index = (index + step + count) % count;
            Show();
        }

        private void Show()
        {
            int count = guide.Stages.Count;
            number.text = $"Hoja {index + 1} de {count + 1}";
            if (index >= count)
            {
                title.text = "Antes de salir";
                stars.text = "";
                InlineKeys.Write(howTo, guide.Footer);
                police.text = items.text = "";
                return;
            }
            var stage = guide.Stages[index];
            title.text = $"{index + 1}. {stage.Title}";
            stars.text = $"Dificultad: {stage.Stars} de 5 estrellas · se compra con nivel {(stage.Tier == Player.Items.ItemTier.Starter ? "inicial" : stage.Tier == Player.Items.ItemTier.Mid ? "medio" : "avanzado")}";
            InlineKeys.Write(howTo, stage.HowTo);
            police.text = string.IsNullOrEmpty(stage.Police) ? "" : "Policía: " + stage.Police;
            items.text = stage.Items.Length == 0 ? "" : "En la tienda (tablero EL GOLPE): " + Names(stage.Items);
        }

        private string Names(string[] ids)
        {
            var names = new string[ids.Length];
            for (int i = 0; i < ids.Length; i++) names[i] = nameOf != null ? nameOf(ids[i]) : ids[i];
            return string.Join(", ", names);
        }

        private static Text Label(RectTransform parent, string value, int size, Color color, TextAnchor alignment,
            float left, float top, float right, float bottom, bool fromBottom = false)
        {
            var label = MapUi.Label(value, parent, value, size, color, alignment);
            label.supportRichText = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (fromBottom) MapUi.Place(label.rectTransform, Vector2.zero, Vector2.right, new Vector2(left, top), new Vector2(right, bottom));
            else MapUi.Place(label.rectTransform, Vector2.up, Vector2.one, new Vector2(left, top), new Vector2(right, bottom));
            return label;
        }

        private static void Button(RectTransform parent, string text, Vector2 corner, System.Action click)
        {
            var r = MapUi.Place(MapUi.Rect(text, parent), Vector2.zero, Vector2.zero, corner, corner + new Vector2(170, 40));
            var image = r.gameObject.AddComponent<Image>();
            image.color = new Color32(52, 40, 34, 255);
            var button = r.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var label = MapUi.Label("Texto", r, text, 19, Paper, TextAnchor.MiddleCenter);
            MapUi.Place(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            button.onClick.AddListener(() => click());
        }
    }
}
