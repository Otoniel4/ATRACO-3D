using UnityEngine;
using UnityEngine.UI;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Tarjeta a la derecha de la mira con lo que se está mirando: nombre, qué hace y qué herramienta sirve. Aparece y
    // se desvanece suave; crece con el texto. Solo dibuja: qué mostrar lo decide quien la llama.
    public sealed class TargetInfoView : MonoBehaviour
    {
        private const float Width = 360f, FadeSeconds = .18f;
        private RectTransform card;
        private Text title, body;
        private CanvasGroup group;
        private bool wanted, visible = true;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Información del objetivo", transform, 35);
            var middleRight = new Vector2(1f, .5f);
            card = MapUi.Place(MapUi.Rect("Tarjeta", canvas.transform), middleRight, middleRight, new Vector2(-Width - 40f, -60f), new Vector2(-40f, 60f));
            group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            group.alpha = 0f;
            MapUi.Place(MapUi.Panel("Fondo", card, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .85f)).rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            MapUi.Place(MapUi.Panel("Franja", card, MapUi.Accent).rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(4, 0));
            title = MapUi.Label("Nombre", card, "", 20, MapUi.Accent, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            MapUi.Place(title.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(16, -36), new Vector2(-12, -8));
            body = MapUi.Label("Texto", card, "", 16, MapUi.Paper, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.supportRichText = true;
            MapUi.Place(body.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 8), new Vector2(-12, -38));
        }

        private string shown;

        public void Show(string heading, string text)
        {
            if (card == null) return;
            wanted = true;
            if (title.text == heading && shown == text) return;
            title.text = heading;
            shown = text;
            InlineKeys.Write(body, text); // [E], [X]...: teclas como botones
            var settings = body.GetGenerationSettings(new Vector2(Width - 28f, 0f));
            float height = 48f + body.cachedTextGeneratorForLayout.GetPreferredHeight(body.text, settings) / body.pixelsPerUnit + 12f;
            card.offsetMin = new Vector2(card.offsetMin.x, -height / 2f);
            card.offsetMax = new Vector2(card.offsetMax.x, height / 2f);
        }

        public void Hide() => wanted = false;

        public void SetVisible(bool show) => visible = show;

        private void Update()
        {
            if (group == null) return;
            float target = wanted && visible ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime / FadeSeconds);
        }
    }
}
