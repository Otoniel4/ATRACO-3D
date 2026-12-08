using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Sets;

namespace Alarma.UI.Map
{
    // Puntos de la policía sobre un plano (minimapa o mapa grande): parpadean rojo y azul como una sirena; las patrullas
    // son más grandes. En el minimapa, el que está fuera de la vista queda pegado al borde, en su dirección.
    // Lo usan CityMinimap y CityMapScreen: cada uno dice cómo pasar una posición del mundo a su plano.
    public sealed class RadarBlips
    {
        private const float OfficerSize = 13f, PatrolSize = 19f, FlashRate = 3f;
        private static readonly Color Red = new Color32(235, 64, 64, 255), Blue = new Color32(70, 140, 255, 255);
        private readonly RadarContactSet contacts;
        private readonly RectTransform layer;
        private readonly List<RawImage> dots = new List<RawImage>();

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
                }
            }
            for (int i = shown; i < dots.Count; i++) if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);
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
