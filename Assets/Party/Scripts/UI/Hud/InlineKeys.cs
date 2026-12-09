using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Teclas dentro de un párrafo: en «Pulsa [X] para rendirte», la X se ve como un botón de teclado (igual que KeyCaps)
    // aunque el texto se parta en varias líneas. La letra va oscura en el texto y, detrás, se dibujan la cara clara y su
    // sombra donde Unity puso esas letras (se leen las posiciones del generador de texto después de armarlo).
    // Uso: InlineKeys.Write(etiqueta, "Pulsa [E] para entrar"). Lo usan la misión, los avisos, las fichas y los menús.
    [RequireComponent(typeof(Text))]
    public sealed class InlineKeys : MonoBehaviour
    {
        private const string Open = "<color=#141C24><b>", Close = "</b></color>";
        private static readonly Color Face = new Color32(236, 240, 241, 255);
        private static readonly Color Edge = new Color32(120, 132, 140, 255);
        private readonly List<(int first, int count)> keys = new List<(int, int)>();
        private readonly List<Image> panels = new List<Image>();
        private Text text;
        private RectTransform layer;
        private string built;
        private int builtVertices = -1;
        private Vector2 builtSize;

        // Escribe «spec» en la etiqueta; lo que va entre corchetes se dibuja como tecla.
        public static void Write(Text label, string spec)
        {
            if (label == null) return;
            if (!label.TryGetComponent<InlineKeys>(out _)) label.gameObject.AddComponent<InlineKeys>();
            label.supportRichText = true;
            label.text = Format(spec);
        }

        // «[Esc] salir» → letra oscura y en negrita, con espacio a cada lado para que la cara clara no tape lo vecino.
        public static string Format(string spec)
        {
            if (string.IsNullOrEmpty(spec) || spec.IndexOf('[') < 0) return spec ?? "";
            var result = new StringBuilder(spec.Length + 32);
            int i = 0;
            while (i < spec.Length)
            {
                int end = spec[i] == '[' ? spec.IndexOf(']', i) : -1;
                if (end < 0) { result.Append(spec[i++]); continue; }
                // Dos espacios a cada lado: uno solo queda tapado por el borde de la tecla.
                if (result.Length > 0 && result[result.Length - 1] != '\n')
                {
                    while (result.Length > 0 && result[result.Length - 1] == ' ') result.Length--;
                    if (result.Length > 0 && result[result.Length - 1] != '\n') result.Append("  ");
                }
                result.Append(Open).Append(spec, i + 1, end - i - 1).Append(Close);
                i = end + 1;
                while (i < spec.Length && spec[i] == ' ') i++;
                // Antes de un punto o una coma basta uno; al final de la línea, ninguno.
                if (i < spec.Length && spec[i] != '\n') result.Append(spec[i] is '.' or ',' or ':' or ';' ? " " : "  ");
            }
            return result.ToString();
        }

        private void Awake() => text = GetComponent<Text>();

        private void OnEnable() { if (layer != null) layer.gameObject.SetActive(true); builtVertices = -1; }
        private void OnDisable() { if (layer != null) layer.gameObject.SetActive(false); }
        private void OnDestroy() { if (layer != null) Destroy(layer.gameObject); }

        // Después de que Unity armó el texto (el cuadro anterior): rehace las teclas si cambió el texto o su tamaño.
        private void LateUpdate()
        {
            var generator = text.cachedTextGenerator;
            Vector2 size = text.rectTransform.rect.size;
            if (built == text.text && builtVertices == generator.vertexCount && builtSize == size) return;
            built = text.text;
            builtVertices = generator.vertexCount;
            builtSize = size;
            Rebuild(generator);
        }

        private void Rebuild(TextGenerator generator)
        {
            Find(text.text);
            EnsureLayer();
            foreach (var panel in panels) Destroy(panel.gameObject);
            panels.Clear();
            if (keys.Count == 0) return;
            var vertices = generator.verts;
            int quads = vertices.Count / 4;
            float unit = 1f / text.pixelsPerUnit;
            int size = text.resizeTextForBestFit && generator.fontSizeUsedForBestFit > 0 ? generator.fontSizeUsedForBestFit : text.fontSize;
            float height = size * 1.3f, pad = size * .3f;
            foreach (var (first, count) in keys)
            {
                if (first + count > quads) continue; // cortado por el borde: esa tecla no se ve
                float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
                for (int q = first; q < first + count; q++)
                    for (int v = 0; v < 4; v++)
                    {
                        Vector3 p = vertices[q * 4 + v].position * unit;
                        left = Mathf.Min(left, p.x); right = Mathf.Max(right, p.x);
                        bottom = Mathf.Min(bottom, p.y); top = Mathf.Max(top, p.y);
                    }
                // Centrada en la línea (no en la letra: una «g» bajaría la tecla).
                float middle = (top + bottom) * .5f;
                var rect = new Rect(left - pad, middle - height * .5f, right - left + pad * 2f, height);
                panels.Add(Cap("Sombra", rect, Edge, -2f));
                panels.Add(Cap("Cara", new Rect(rect.x, rect.y + 2f, rect.width, rect.height - 2f), Face, 0f));
            }
        }

        // Dónde caen las teclas contadas en letras visibles (Unity no arma vértices para espacios ni etiquetas).
        private void Find(string value)
        {
            keys.Clear();
            int visible = 0, i = 0;
            while (i < value.Length)
            {
                if (string.CompareOrdinal(value, i, Open, 0, Open.Length) == 0)
                {
                    int end = value.IndexOf(Close, i, System.StringComparison.Ordinal);
                    if (end < 0) break;
                    int count = 0;
                    for (int c = i + Open.Length; c < end; c++) if (!char.IsWhiteSpace(value[c])) count++;
                    keys.Add((visible, count));
                    visible += count;
                    i = end + Close.Length;
                    continue;
                }
                if (value[i] == '<' && text.supportRichText)
                {
                    int end = value.IndexOf('>', i);
                    if (end > i) { i = end + 1; continue; }
                }
                if (!char.IsWhiteSpace(value[i])) visible++;
                i++;
            }
        }

        // La capa va justo antes del texto entre sus hermanos (se dibuja detrás) y con su mismo rectángulo.
        private void EnsureLayer()
        {
            var own = text.rectTransform;
            if (layer == null)
            {
                layer = new GameObject("Teclas", typeof(RectTransform)).GetComponent<RectTransform>();
                layer.SetParent(own.parent, false);
            }
            // Mover la capa a la posición del texto lo deja a él justo después: la capa siempre queda detrás.
            if (layer.GetSiblingIndex() > own.GetSiblingIndex()) layer.SetSiblingIndex(own.GetSiblingIndex());
            layer.anchorMin = own.anchorMin; layer.anchorMax = own.anchorMax; layer.pivot = own.pivot;
            layer.anchoredPosition = own.anchoredPosition; layer.sizeDelta = own.sizeDelta;
            layer.localRotation = own.localRotation; layer.localScale = own.localScale;
        }

        private Image Cap(string name, Rect rect, Color color, float drop)
        {
            var image = MapUi.Panel(name, layer, color);
            var r = image.rectTransform;
            // Las posiciones del generador son relativas al pivote del texto.
            r.anchorMin = r.anchorMax = layer.pivot;
            r.pivot = Vector2.zero;
            r.sizeDelta = rect.size;
            r.anchoredPosition = new Vector2(rect.x, rect.y + drop);
            return image;
        }
    }
}
