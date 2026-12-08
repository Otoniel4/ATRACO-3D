using System;
using Alarma.UI.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Hud
{
    internal sealed class DoorKeyCircle
    {
        private const int TextureSize = 128;
        private const float CanvasSize = 54f;
        private const float Radius = CanvasSize * .39f;
        private static Sprite discSprite, ringSprite, bandSprite;

        private readonly Image arc, pulse, track, progress;
        private float reveal = -1f, lastPress = -2f;

        public DoorKeyCircle(RectTransform key)
        {
            // Los sprites se generan una vez. Image dibuja la cara, el recorte radial y el pulso.
            if (discSprite == null) discSprite = CreateSprite("Disco de puerta", DiscPixel);
            if (ringSprite == null) ringSprite = CreateSprite("Aro de puerta", RingPixel);
            if (bandSprite == null) bandSprite = CreateSprite("Aro de avance", BandPixel);

            MakeImage("Disco", key, discSprite);
            arc = MakeImage("Aro", key, ringSprite);
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Bottom;
            arc.fillClockwise = false;
            pulse = MakeImage("Pulso", key, ringSprite);
            // Avance de una acción larga: un aro grueso que se llena desde arriba en el sentido del reloj.
            track = MakeImage("Aro de avance (fondo)", key, bandSprite);
            track.color = new Color(0f, 0f, 0f, .45f);
            progress = MakeImage("Aro de avance", key, bandSprite);
            progress.type = Image.Type.Filled;
            progress.fillMethod = Image.FillMethod.Radial360;
            progress.fillOrigin = (int)Image.Origin360.Top;
            progress.fillClockwise = true;
            progress.color = MapUi.Accent;
            ShowProgress(-1f);
            Animate(0f, -1f);
        }

        public void Animate(float ringReveal, float pressProgress)
        {
            if (Mathf.Approximately(reveal, ringReveal) && Mathf.Approximately(lastPress, pressProgress)) return;
            reveal = ringReveal;
            lastPress = pressProgress;
            float press = pressProgress < 0f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, pressProgress);
            arc.fillAmount = Mathf.Lerp(320f / 360f, 1f, press) * reveal;
            arc.color = Color.Lerp(MapUi.Accent, MapUi.Paper, press * .25f);
            arc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 20f * (1f - press));
            pulse.enabled = press > 0f;
            if (!pulse.enabled) return;
            pulse.rectTransform.localScale = Vector3.one
                * (1f + Mathf.Lerp(1.7f, 5f, Mathf.SmoothStep(0f, 1f, pressProgress)) / Radius);
            var tint = MapUi.Accent;
            tint.a = press * .55f;
            pulse.color = tint;
        }

        // 0–1 llena el aro de avance alrededor de la tecla; negativo lo oculta.
        public void ShowProgress(float amount)
        {
            bool shown = amount >= 0f;
            track.enabled = progress.enabled = shown;
            if (shown) progress.fillAmount = Mathf.Clamp01(amount);
        }

        private static Image MakeImage(string name, Transform parent, Sprite sprite)
        {
            var image = MapUi.Panel(name, parent, Color.white);
            image.sprite = sprite;
            image.preserveAspect = true;
            MapUi.Place(image.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return image;
        }

        private static Sprite CreateSprite(string name, Func<Vector2, Color> sample)
        {
            var pixels = new Color32[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
                for (int x = 0; x < TextureSize; x++)
                {
                    Vector2 point = new Vector2(x + .5f, y + .5f) * (CanvasSize / TextureSize) - Vector2.one * (CanvasSize * .5f);
                    pixels[y * TextureSize + x] = sample(point);
                }
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, TextureSize, TextureSize), Vector2.one * .5f,
                TextureSize, 0, SpriteMeshType.FullRect);
        }

        private static Color DiscPixel(Vector2 point)
        {
            float radius = point.magnitude;
            float shadow = Feather((point + Vector2.up * 1.5f).magnitude, Radius, Radius + 2.8f);
            var underneath = new Color(0f, 0f, 0f, .47f * shadow);
            var face = Color.Lerp(MapUi.Surface, MapUi.Ink, radius / Radius);
            face.a = Feather(radius, Radius - .55f, Radius + .1f);
            var border = Color.Lerp(MapUi.Border, MapUi.Muted, .32f);
            border.a = Mathf.InverseLerp(Radius - .9f, Radius - .7f, radius)
                * Feather(radius, Radius + .65f, Radius + 1.45f);
            return Over(Over(underneath, face), border);
        }

        private static Color RingPixel(Vector2 point)
        {
            float radius = point.magnitude;
            return new Color(1f, 1f, 1f, Mathf.InverseLerp(Radius - 1.75f, Radius - 1.45f, radius)
                * Feather(radius, Radius + .25f, Radius + 1.05f));
        }

        // Banda de 4 px por fuera del disco: más visible que el aro fino de la tecla.
        private static Color BandPixel(Vector2 point)
        {
            float radius = point.magnitude;
            return new Color(1f, 1f, 1f, Mathf.InverseLerp(Radius + .6f, Radius + 1.1f, radius)
                * Feather(radius, Radius + 4.4f, Radius + 5f));
        }

        private static float Feather(float value, float inner, float outer) => 1f - Mathf.InverseLerp(inner, outer, value);

        private static Color Over(Color background, Color foreground)
        {
            float behind = background.a * (1f - foreground.a);
            float alpha = foreground.a + behind;
            if (alpha <= 0f) return Color.clear;
            Color mixed = Color.Lerp(background, foreground, foreground.a / alpha);
            mixed.a = alpha;
            return mixed;
        }
    }
}
