using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Panel del tutorial abajo al centro. Pensado para leerse de un vistazo: progreso por segmentos, título que dice la
    // acción, una frase corta con lo importante resaltado (*así*) y las teclas dibujadas como teclas reales. Al cumplir un
    // paso muestra «¡Bien hecho!». Solo dibuja: los pasos y cuándo se cumplen los decide ReviewTutorial.
    public sealed class TutorialPanel : MonoBehaviour
    {
        private const float Width = 860f, Height = 236f, Bottom = 140f, DoneSeconds = 1.1f, KeyHeight = 40f, FootHeight = 30f;
        private static readonly Color Done = new Color32(110, 220, 130, 255);
        private RectTransform card, segments, keyRow, footRow;
        private Text step, title, body, badge;
        private Image border;
        private float doneAt = -10f;
        private bool visible = true, active;
        private int shownTotal = -1;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Tutorial", transform, 45);
            card = MapUi.Place(MapUi.Rect("Tarjeta", canvas.transform), new Vector2(.5f, 0f), new Vector2(.5f, 0f),
                new Vector2(-Width / 2f, Bottom), new Vector2(Width / 2f, Bottom + Height));
            var back = MapUi.Panel("Fondo", card, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .94f));
            MapUi.Place(back.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            border = MapUi.Panel("Franja", card, MapUi.Accent);
            MapUi.Place(border.rectTransform, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(6, 0));

            segments = MapUi.Place(MapUi.Rect("Progreso", card), new Vector2(0, 1), Vector2.one, new Vector2(30, -22), new Vector2(-30, -16));
            step = MapUi.Label("Paso", card, "", 15, MapUi.Accent, TextAnchor.UpperLeft);
            step.fontStyle = FontStyle.Bold;
            MapUi.Place(step.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(30, -50), new Vector2(-30, -30));
            badge = MapUi.Label("Bien", card, "¡BIEN HECHO!", 18, Done, TextAnchor.UpperRight);
            badge.fontStyle = FontStyle.Bold;
            MapUi.Place(badge.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(30, -52), new Vector2(-30, -30));
            badge.enabled = false;
            title = MapUi.Label("Título", card, "", 34, MapUi.Paper, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            MapUi.Place(title.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(30, -94), new Vector2(-30, -52));
            body = MapUi.Label("Explicación", card, "", 21, new Color32(214, 224, 228, 255), TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.supportRichText = true;
            MapUi.Place(body.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(30, -152), new Vector2(-30, -100));

            keyRow = MapUi.Place(MapUi.Rect("Teclas", card), Vector2.zero, Vector2.right, new Vector2(30, 46), new Vector2(-30, 46 + KeyHeight));
            var line = MapUi.Panel("Separador", card, MapUi.Border);
            MapUi.Place(line.rectTransform, Vector2.zero, Vector2.right, new Vector2(30, 38), new Vector2(-30, 39));
            footRow = MapUi.Place(MapUi.Rect("Pie", card), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-480, 4), new Vector2(-30, 4 + FootHeight));
            card.gameObject.SetActive(false);
        }

        // keyHint usa el formato de KeyCaps ("[E] robar"); text resalta lo que va entre asteriscos.
        public void Show(int index, int total, string heading, string text, string keyHint)
        {
            if (card == null) return;
            active = true;
            card.gameObject.SetActive(visible);
            step.text = $"TUTORIAL   {index + 1} / {total}";
            title.text = heading;
            body.text = KeyCaps.Highlight(text);
            KeyCaps.Clear(keyRow);
            KeyCaps.Row(keyRow, keyHint, KeyHeight, MapUi.Paper);
            if (shownTotal != total) BuildSegments(total);
            for (int i = 0; i < segments.childCount; i++)
                segments.GetChild(i).GetComponent<Image>().color = i <= index ? MapUi.Accent : MapUi.Border;
            BuildFooter();
        }

        private void BuildSegments(int total)
        {
            shownTotal = total;
            KeyCaps.Clear(segments);
            const float gap = 4f;
            for (int i = 0; i < total; i++)
            {
                var piece = MapUi.Panel("Segmento", segments, MapUi.Border);
                MapUi.Place(piece.rectTransform, new Vector2(i / (float)total, 0), new Vector2((i + 1f) / total, 1),
                    new Vector2(i == 0 ? 0 : gap / 2, 0), new Vector2(i == total - 1 ? 0 : -gap / 2, 0));
            }
        }

        // Pie fijo, alineado a la derecha: cómo seguir y cómo salir.
        private void BuildFooter()
        {
            if (footRow.childCount > 0) return;
            var holder = MapUi.Rect("Fila", footRow);
            holder.anchorMin = holder.anchorMax = new Vector2(1, .5f);
            holder.pivot = new Vector2(1, .5f);
            float width = KeyCaps.Row(holder, "[Enter] siguiente  [Retroceso] salir  [H] controles", FootHeight, MapUi.Muted);
            holder.sizeDelta = new Vector2(width, FootHeight);
            holder.anchoredPosition = Vector2.zero;
        }

        // Paso cumplido: aviso verde y sonido.
        public void Complete()
        {
            doneAt = Time.unscaledTime;
            GameSounds.Play(SoundCue.UiConfirm);
        }

        public void Hide()
        {
            active = false;
            if (card != null) card.gameObject.SetActive(false);
        }

        public void SetVisible(bool show)
        {
            visible = show;
            if (card != null) card.gameObject.SetActive(show && active);
        }

        private void Update()
        {
            if (card == null || !card.gameObject.activeSelf) return;
            float t = (Time.unscaledTime - doneAt) / DoneSeconds;
            badge.enabled = t < 1f;
            border.color = t < 1f ? Color.Lerp(Done, MapUi.Accent, t) : MapUi.Accent;
        }
    }
}
