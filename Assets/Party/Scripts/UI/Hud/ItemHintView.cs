using UnityEngine;
using UnityEngine.UI;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Aviso corto sobre la barra de objetos al sacar algo: nombre y sobre qué sirve, unos segundos y se va.
    // Así el jugador recuerda qué herramienta tiene en la mano sin abrir el inventario. Queda entre la barra y el
    // panel del tutorial para no taparlo.
    public sealed class ItemHintView : MonoBehaviour
    {
        private const float Width = 700f, Bottom = 112f, ShowSeconds = 4.5f, FadeSeconds = .35f;
        private RectTransform card;
        private Text line;
        private CanvasGroup group;
        private float shownAt = -100f;
        private bool visible = true;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Ayuda del objeto", transform, 34);
            var bottom = new Vector2(.5f, 0f);
            card = MapUi.Place(MapUi.Rect("Tarjeta", canvas.transform), bottom, bottom, new Vector2(-Width / 2f, Bottom), new Vector2(Width / 2f, Bottom + 30f));
            group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            group.alpha = 0f;
            MapUi.Place(MapUi.Panel("Fondo", card, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .8f)).rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            line = MapUi.Label("Texto", card, "", 16, MapUi.Paper, TextAnchor.MiddleCenter);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.supportRichText = true;
            MapUi.Place(line.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 4), new Vector2(-12, -4));
        }

        public void Show(string name, string worksOn)
        {
            if (card == null) return;
            string accent = ColorUtility.ToHtmlStringRGB(MapUi.Accent);
            line.text = $"<b><color=#{accent}>{name}</color></b>" + (string.IsNullOrEmpty(worksOn) ? "" : "  ·  Sirve con: " + worksOn);
            var settings = line.GetGenerationSettings(new Vector2(Width - 24f, 0f));
            float height = line.cachedTextGeneratorForLayout.GetPreferredHeight(line.text, settings) / line.pixelsPerUnit + 12f;
            card.offsetMax = new Vector2(card.offsetMax.x, Bottom + Mathf.Max(30f, height));
            shownAt = Time.unscaledTime;
        }

        public void SetVisible(bool show) => visible = show;

        private void Update()
        {
            if (group == null) return;
            float age = Time.unscaledTime - shownAt;
            float alpha = age < ShowSeconds ? 1f : 1f - (age - ShowSeconds) / FadeSeconds;
            group.alpha = visible ? Mathf.Clamp01(alpha) : 0f;
        }
    }
}
