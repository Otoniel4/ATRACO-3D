using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Contracts;
using Alarma.Core.Sets;

namespace Alarma.UI.Map
{
    // Puntos de la policía sobre un plano (minimapa o mapa grande): parpadean rojo y azul como una sirena; las patrullas
    // son más grandes. En el minimapa, el que está fuera de la vista queda pegado al borde, en su dirección.
    // Lo usan CityMinimap y CityMapScreen: cada uno dice cómo pasar una posición del mundo a su plano.
    // Delante de cada uno, su cono de visión (IVisionCone, como en los juegos de mundo abierto): claro mientras busca y
    // rojo cuando te está viendo. Si te ve, te sigue; fuera del cono se le puede escapar.
    public sealed class RadarBlips
    {
        private const float OfficerSize = 13f, PatrolSize = 19f, FlashRate = 3f;
        private static readonly Color Red = new Color32(235, 64, 64, 255), Blue = new Color32(70, 140, 255, 255);
        private readonly RadarContactSet contacts;
        private readonly RectTransform layer;
        private readonly List<RawImage> dots = new List<RawImage>();
        private readonly List<RawImage> cones = new List<RawImage>();
        private readonly Dictionary<Transform, IVisionCone> sight = new Dictionary<Transform, IVisionCone>();
        private static readonly Color Searching = new Color(1f, 1f, 1f, .32f), Spotted = new Color(1f, .16f, .12f, .62f);
        private const float MinConePixels = 10f, MaxConePixels = 90f;
        private static Texture2D fan;

        public RadarBlips(RadarContactSet set, RectTransform parent) { contacts = set; layer = parent; }

        // «toLocal»: posición en el plano, medida desde su centro. «clampHalf»: medio tamaño de la vista para pegar al
        // borde lo que queda afuera (cero: sin límite).
        public void Refresh(Func<Vector3, Vector2> toLocal, Vector2 clampHalf)
        {
            int shown = 0;
            if (contacts != null)
            {
                var items = contacts.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    var (target, kind) = items[i];
                    if (target == null || !target.gameObject.activeInHierarchy) continue;
                    var dot = Dot(shown++);
                    // La patrulla late para leerse en movimiento aunque esté lejos.
                    float size = kind == RadarContactKind.Patrol ? PatrolSize * (1f + .18f * Mathf.Sin(Time.unscaledTime * 9f)) : OfficerSize;
                    Vector2 point = toLocal(target.position);
                    if (clampHalf != Vector2.zero)
                    {
                        Vector2 limit = clampHalf - Vector2.one * (size * .5f + 2f);
                        point = new Vector2(Mathf.Clamp(point.x, -limit.x, limit.x), Mathf.Clamp(point.y, -limit.y, limit.y));
                    }
                    dot.rectTransform.sizeDelta = new Vector2(size, size);
                    dot.rectTransform.anchoredPosition = point;
                    dot.color = Mathf.Repeat(Time.unscaledTime * FlashRate + i * .5f, 1f) < .5f ? Red : Blue;
                    dot.rectTransform.SetAsLastSibling();
                    Cone(shown - 1, target, point, toLocal, clampHalf != Vector2.zero && point != toLocal(target.position));
                }
            }
            for (int i = shown; i < dots.Count; i++) if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);
            for (int i = shown; i < cones.Count; i++) if (cones[i].gameObject.activeSelf) cones[i].gameObject.SetActive(false);
        }

        // Abanico desde el punto hacia donde mira: largo = alcance en el plano, ancho según el ángulo.
        private void Cone(int index, Transform target, Vector2 point, Func<Vector3, Vector2> toLocal, bool offView)
        {
            while (cones.Count <= index)
            {
                var made = MapUi.Raw("Visión", layer, Fan, 10);
                made.rectTransform.anchorMin = made.rectTransform.anchorMax = new Vector2(.5f, .5f);
                made.rectTransform.pivot = new Vector2(.5f, 0f);
                made.raycastTarget = false;
                cones.Add(made);
            }
            var cone = cones[index];
            if (!sight.TryGetValue(target, out var eye)) sight[target] = eye = target.GetComponent<IVisionCone>();
            Vector3 flat = Vector3.ProjectOnPlane(target.forward, Vector3.up);
            if (eye == null || offView || eye.ViewRange <= 0f || flat.sqrMagnitude < .001f)
            {
                if (cone.gameObject.activeSelf) cone.gameObject.SetActive(false);
                return;
            }
            Vector2 tip = toLocal(target.position + flat.normalized * eye.ViewRange) - toLocal(target.position);
            float length = Mathf.Clamp(tip.magnitude, MinConePixels, MaxConePixels);
            float width = 2f * length * Mathf.Tan(Mathf.Min(eye.ViewAngle, 170f) * .5f * Mathf.Deg2Rad);
            if (!cone.gameObject.activeSelf) cone.gameObject.SetActive(true);
            cone.rectTransform.sizeDelta = new Vector2(width, length);
            cone.rectTransform.anchoredPosition = point;
            cone.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Vector2.SignedAngle(tip, Vector2.up));
            cone.color = eye.SeesTarget ? Spotted : Searching;
            cone.rectTransform.SetSiblingIndex(Mathf.Max(0, dots[index].rectTransform.GetSiblingIndex()));
        }

        // Triángulo con la punta abajo (en el punto) que se desvanece hacia el fondo.
        private static Texture2D Fan
        {
            get
            {
                if (fan != null) return fan;
                const int size = 64;
                fan = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Cono de visión" };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float v = (y + .5f) / size, u = Mathf.Abs((x + .5f) / size - .5f) * 2f;
                        float inside = Mathf.Clamp01((v - u) * size * .5f); // borde suave del triángulo
                        float alpha = inside * Mathf.Lerp(1f, .25f, v) * Mathf.Clamp01(v * 6f);
                        fan.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                fan.Apply();
                return fan;
            }
        }

        private RawImage Dot(int index)
        {
            while (dots.Count <= index)
            {
                var dot = MapUi.Raw("Policía", layer, MapUi.Dot, OfficerSize);
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(.5f, .5f);
                dot.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, .85f);
                dots.Add(dot);
            }
            var found = dots[index];
            if (!found.gameObject.activeSelf) found.gameObject.SetActive(true);
            return found;
        }
    }
}
