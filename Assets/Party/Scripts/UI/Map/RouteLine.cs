using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Map
{
    // Dibuja el recorrido de la guía como tramos rectos (imágenes giradas) y un rombo en el destino.
    // Lo comparten el minimapa y el mapa grande; cada uno dice cómo pasar del mundo a su plano.
    internal sealed class RouteLine
    {
        public static readonly Color Color = new Color32(196, 120, 255, 255);
        private readonly RectTransform holder;
        private readonly float width;
        private readonly List<Image> segments = new List<Image>();
        private readonly RectTransform marker;

        public RouteLine(Transform parent, float lineWidth, float markerSize)
        {
            width = lineWidth;
            holder = MapUi.Rect("Ruta", parent);
            holder.anchorMin = holder.anchorMax = Vector2.one * .5f;
            holder.sizeDelta = Vector2.zero;
            var image = MapUi.Panel("Destino", holder, Color);
            image.sprite = null;
            marker = image.rectTransform;
            marker.sizeDelta = Vector2.one * markerSize;
            marker.localEulerAngles = new Vector3(0, 0, 45);
            var dot = MapUi.Panel("Centro", marker, MapUi.Ink);
            dot.sprite = null;
            MapUi.Place(dot.rectTransform, Vector2.one * .3f, Vector2.one * .7f, Vector2.zero, Vector2.zero);
            marker.gameObject.SetActive(false);
        }

        public RectTransform Holder => holder;

        // «toLocal»: del mundo a la posición en el plano (centro del padre = 0,0). «clamp»: medio tamaño de la vista para
        // dejar el rombo pegado al borde cuando el destino queda fuera (cero: sin límite).
        public void Draw(IReadOnlyList<Vector3> points, bool active, Vector3 destination, Func<Vector3, Vector2> toLocal, Vector2 clamp)
        {
            int used = 0;
            if (active)
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    Vector2 a = toLocal(points[i]), b = toLocal(points[i + 1]), d = b - a;
                    float length = d.magnitude;
                    if (length < .5f) continue;
                    if (used == segments.Count)
                    {
                        var piece = MapUi.Panel("Tramo", holder, Color);
                        piece.sprite = null;
                        piece.rectTransform.SetSiblingIndex(0);
                        segments.Add(piece);
                    }
                    var rect = segments[used++].rectTransform;
                    rect.gameObject.SetActive(true);
                    rect.anchoredPosition = (a + b) * .5f;
                    rect.sizeDelta = new Vector2(length + width, width);
                    rect.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                }
            for (int i = used; i < segments.Count; i++) if (segments[i].gameObject.activeSelf) segments[i].gameObject.SetActive(false);
            marker.gameObject.SetActive(active);
            if (!active) return;
            Vector2 spot = toLocal(destination);
            if (clamp != Vector2.zero)
            {
                float edge = marker.sizeDelta.x;
                spot = new Vector2(Mathf.Clamp(spot.x, -clamp.x + edge, clamp.x - edge), Mathf.Clamp(spot.y, -clamp.y + edge, clamp.y - edge));
            }
            marker.anchoredPosition = spot;
            marker.SetAsLastSibling();
        }
    }
}
