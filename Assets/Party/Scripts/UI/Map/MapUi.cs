using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Map
{
    // Piezas de interfaz creadas por código: el mapa no necesita prefabs ni escenas preparadas a mano.
    internal static class MapUi
    {
        public const float RadarWidth = 308, RadarHeight = 176, RadarMargin = 26;
        public static readonly Color Ink = new Color32(18, 27, 35, 255);
        public static readonly Color Surface = new Color32(27, 38, 47, 255);
        public static readonly Color Border = new Color32(63, 83, 94, 255);
        public static readonly Color Accent = new Color32(255, 225, 164, 255);
        public static readonly Color Muted = new Color32(163, 183, 193, 255);
        public static readonly Color Paper = new Color32(238, 243, 242, 255);

        // Inter (OFL, Art/UI/Resources/Fuentes): más legible y moderna que la fuente por defecto. Si faltara, se usa la de Unity.
        private static Font font;
        public static Font Font => font != null ? font : font = Resources.Load<Font>("Fuentes/Inter-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        // Panel blanco con esquinas redondeadas en 9 cortes (Art/UI/Resources/Interfaz): se tiñe con el color del panel.
        private static Sprite rounded;
        public static Sprite Rounded => rounded != null ? rounded : rounded = Resources.Load<Sprite>("Interfaz/PanelRedondo");
        // Radio de las esquinas: 16 px del sprite se ven como ~9 px en pantalla.
        private const float CornerScale = 1.8f;

        private static Texture2D dot, vignette, star;

        // Estrella blanca de cinco puntas (se tiñe con el color de la imagen): nivel de búsqueda.
        public static Texture2D Star
        {
            get
            {
                if (star != null) return star;
                const int size = 64, samples = 4;
                var corners = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float angle = Mathf.PI * .5f + i * Mathf.PI / 5f;
                    float radius = (i % 2 == 0 ? .48f : .2f) * size;
                    corners[i] = new Vector2(size * .5f + Mathf.Cos(angle) * radius, size * .52f + Mathf.Sin(angle) * radius);
                }
                star = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Estrella" };
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int inside = 0; // bordes suaves: varias muestras por píxel
                    for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                        if (Inside(corners, new Vector2(x + (sx + .5f) / samples, y + (sy + .5f) / samples))) inside++;
                    star.SetPixel(x, y, new Color(1f, 1f, 1f, inside / (float)(samples * samples)));
                }
                star.Apply();
                return star;
            }
        }

        private static bool Inside(Vector2[] polygon, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if ((polygon[i].y > point.y) != (polygon[j].y > point.y)
                    && point.x < (polygon[j].x - polygon[i].x) * (point.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
                    inside = !inside;
            return inside;
        }

        // Bordes de la pantalla: transparente en el centro y opaco hacia las orillas (destello de daño).
        public static Texture2D Vignette
        {
            get
            {
                if (vignette != null) return vignette;
                const int size = 128;
                vignette = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Viñeta" };
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + .5f, y + .5f) / size * 2f - Vector2.one;
                    vignette.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, 1.25f, p.magnitude))));
                }
                vignette.Apply();
                return vignette;
            }
        }
        // Círculo blanco de borde suave (se tiñe con el color de la imagen): puntos del radar.
        public static Texture2D Dot
        {
            get
            {
                if (dot != null) return dot;
                const int size = 64;
                dot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Punto" };
                float radius = size * .5f - 1f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * (size * .5f));
                    dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance)));
                }
                dot.Apply();
                return dot;
            }
        }

        // Escala de lectura: a 1920 × 1080 el HUD se ve 20 % más grande que su diseño (letras legibles a distancia de
        // sofá, como en GTA V) y las pantallas completas (mapa, inventario, tienda, menús) un 10 % más.
        public const float HudScale = 1.2f, ScreenScale = 1.1f;

        public static Canvas Canvas(string name, Transform parent, int order, float scale = HudScale)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f) / scale;
            scaler.matchWidthOrHeight = .5f;
            return canvas;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(RectTransform r, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            r.anchorMin = anchorMin;
            r.anchorMax = anchorMax;
            r.offsetMin = offsetMin;
            r.offsetMax = offsetMax;
            return r;
        }

        public static Image Panel(string name, Transform parent, Color color)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            Round(image);
            return image;
        }

        // Esquinas redondeadas; quien necesite una barra que se llena cambia luego el tipo de imagen y conserva el sprite.
        public static void Round(Image image)
        {
            if (Rounded == null) return;
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = CornerScale;
        }

        public static RawImage Raw(string name, Transform parent, Texture texture, float size)
        {
            var r = Rect(name, parent);
            r.sizeDelta = new Vector2(size, size);
            var image = r.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.enabled = texture != null;
            image.raycastTarget = false;
            return image;
        }

        public static Text Label(string name, Transform parent, string value, int size, Color color, TextAnchor anchor)
        {
            var text = Rect(name, parent).gameObject.AddComponent<Text>();
            text.font = Font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .55f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        private static Texture2D ring;
        // Zona de búsqueda: círculo rojo translúcido con borde marcado, generado una vez (minimapa y mapa).
        public static Texture2D SearchRing
        {
            get
            {
                if (ring != null) return ring;
                const int size = 256;
                ring = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Zona de búsqueda" };
                var red = new Color32(235, 60, 55, 0);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                    float edge = Mathf.Clamp01(1f - Mathf.Abs(d - .975f) / .025f);
                    float alpha = d > 1f ? 0f : Mathf.Max(.2f, edge * .95f);
                    red.a = (byte)(alpha * 255f);
                    ring.SetPixel(x, y, red);
                }
                ring.Apply();
                return ring;
            }
        }
    }
}
