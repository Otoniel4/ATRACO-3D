using UnityEngine;
using UnityEngine.UI;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Teclas dibujadas como botones de teclado (cara clara, letra oscura, sombra abajo) para que el jugador las reconozca
    // de un vistazo. Lo usan el tutorial y la tarjeta de controles, así todas las teclas del juego se ven iguales.
    // Formato: "[W] [A] [S] [D] caminar   [Shift] correr": lo que va entre corchetes es tecla, el resto es texto.
    public static class KeyCaps
    {
        private static readonly Color Face = new Color32(236, 240, 241, 255);
        private static readonly Color Edge = new Color32(120, 132, 140, 255);
        private static readonly Color Letter = new Color32(20, 28, 36, 255);

        // Arma la fila desde el borde izquierdo de «parent», centrada en altura. Devuelve el ancho usado.
        public static float Row(RectTransform parent, string spec, float height, Color textColor)
        {
            float x = 0f;
            int fontSize = Mathf.RoundToInt(height * .5f);
            int i = 0;
            while (i < spec.Length)
            {
                if (spec[i] == '[')
                {
                    int end = spec.IndexOf(']', i);
                    if (end < 0) end = spec.Length;
                    x += Cap(parent, spec.Substring(i + 1, end - i - 1), x, height, fontSize) + 6f;
                    i = end + 1;
                    continue;
                }
                int next = spec.IndexOf('[', i);
                if (next < 0) next = spec.Length;
                string words = spec.Substring(i, next - i);
                i = next;
                if (words.Trim().Length == 0) { x += words.Length > 1 ? 14f : 0f; continue; }
                var label = MapUi.Label("Texto", parent, words.Trim(), fontSize, textColor, TextAnchor.MiddleLeft);
                float width = label.preferredWidth + 2f;
                Pin(label.rectTransform, x + 2f, width, height);
                x += width + 16f;
            }
            return x;
        }

        private static float Cap(RectTransform parent, string key, float x, float height, int fontSize)
        {
            var probe = MapUi.Label("Tecla " + key, parent, key, fontSize, Letter, TextAnchor.MiddleCenter);
            probe.fontStyle = FontStyle.Bold;
            probe.GetComponent<Shadow>().enabled = false; // la sombra negra ensucia la letra sobre la cara clara
            float width = Mathf.Max(height, probe.preferredWidth + height * .55f);
            var shadow = MapUi.Panel("Sombra", parent, Edge);
            Pin(shadow.rectTransform, x, width, height);
            var face = MapUi.Panel("Cara", parent, Face);
            Pin(face.rectTransform, x, width, height - 4f);
            face.rectTransform.anchoredPosition += new Vector2(0f, 2f);
            probe.transform.SetAsLastSibling();
            Pin(probe.rectTransform, x, width, height - 4f);
            probe.rectTransform.anchoredPosition += new Vector2(0f, 2f);
            return width;
        }

        private static void Pin(RectTransform rect, float x, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, .5f);
            rect.pivot = new Vector2(0f, .5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, 0f);
        }

        // «*palabra*» se ve resaltada en el color de acento: lo importante salta a la vista sin leer todo.
        public static string Highlight(string text)
        {
            var result = new System.Text.StringBuilder(text.Length + 32);
            bool open = false;
            foreach (char c in text)
            {
                if (c != '*') { result.Append(c); continue; }
                result.Append(open ? "</b></color>" : "<color=#FFD36B><b>");
                open = !open;
            }
            if (open) result.Append("</b></color>");
            return result.ToString();
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) Object.Destroy(parent.GetChild(i).gameObject);
        }
    }
}
