using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Misión actual arriba a la izquierda, bajo la vida: qué hacer ahora («Roba un local», «¡Escapa!», «Vende el botín»)
    // y cómo hacerlo con sus teclas. Al cambiar, la tarjeta late y suena un aviso. Solo dibuja: qué misión toca lo decide
    // quien la llama (ReviewHeistObjectives).
    public sealed class ObjectiveView : MonoBehaviour
    {
        private const float Left = 32f, Top = 116f, Width = 380f, Height = 90f, PulseSeconds = .8f;
        private RectTransform card;
        private Image stripe;
        private Text title, hint;
        private CanvasGroup group;
        private float changedAt = -10f;
        private bool visible = true;
        private string shownHow;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Misión", transform, 36);
            card = MapUi.Place(MapUi.Rect("Tarjeta", canvas.transform), Vector2.up, Vector2.up, new Vector2(Left, -Top - Height), new Vector2(Left + Width, -Top));
            group = card.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            var back = MapUi.Panel("Fondo", card, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .82f));
            MapUi.Place(back.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            stripe = MapUi.Panel("Franja", card, MapUi.Accent);
            MapUi.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5, 0));
            var caption = MapUi.Label("Encabezado", card, "MISIÓN", 15, MapUi.Accent, TextAnchor.UpperLeft);
            MapUi.Place(caption.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(18, -24), new Vector2(-12, -6));
            title = MapUi.Label("Objetivo", card, "", 24, MapUi.Paper, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            MapUi.Place(title.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(18, -54), new Vector2(-12, -24));
            hint = MapUi.Label("Cómo", card, "", 18, new Color(.84f, .87f, .9f), TextAnchor.UpperLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            MapUi.Place(hint.rectTransform, Vector2.zero, Vector2.one, new Vector2(18, 4), new Vector2(-12, -54));
            card.gameObject.SetActive(false);
        }

        // Muestra una misión; si es otra distinta de la anterior, avisa con un latido y un sonido.
        public void Show(string objective, string how, Color tint)
        {
            if (card == null) return;
            card.gameObject.SetActive(visible);
            stripe.color = tint;
            if (title.text == objective && shownHow == how) return;
            bool isNew = title.text != objective && !string.IsNullOrEmpty(title.text);
            title.text = objective;
            shownHow = how;
            InlineKeys.Write(hint, how); // [M], [E], [X]...: teclas como botones
            Fit();
            if (!isNew) return;
            changedAt = Time.unscaledTime;
            GameSounds.Play(SoundCue.Objective);
        }

        // La tarjeta crece con el texto: el «cómo» largo no se sale por abajo.
        private void Fit()
        {
            var settings = hint.GetGenerationSettings(new Vector2(Width - 30f, 0f));
            float lines = hint.cachedTextGeneratorForLayout.GetPreferredHeight(hint.text, settings) / hint.pixelsPerUnit;
            float height = Mathf.Max(Height, 58f + lines + 10f);
            card.offsetMin = new Vector2(card.offsetMin.x, -Top - height);
        }

        public void SetVisible(bool show)
        {
            visible = show;
            if (card != null && !string.IsNullOrEmpty(title.text)) card.gameObject.SetActive(show);
        }

        private void Update()
        {
            if (card == null || !card.gameObject.activeSelf) return;
            float t = (Time.unscaledTime - changedAt) / PulseSeconds;
            float pulse = t < 1f ? Mathf.Sin(t * Mathf.PI) : 0f;
            card.localScale = Vector3.one * (1f + .05f * pulse);
            group.alpha = 1f;
        }
    }
}
