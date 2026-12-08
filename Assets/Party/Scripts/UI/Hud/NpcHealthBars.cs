using System.Collections.Generic;
using Alarma.Core.Sets;
using Alarma.UI.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Hud
{
    // Barras de vida sobre la cabeza de guardias y policías heridos. Recorre el conjunto de vidas visibles y reutiliza
    // las barras (un pequeño pool): no crea nada por cuadro.
    public sealed class NpcHealthBars : MonoBehaviour
    {
        private const float Width = 70f, Height = 8f, MaxDistance = 45f;
        [SerializeField] private HealthBarSet bars;
        private readonly List<(RectTransform Root, RectTransform Fill, Image Color)> pool = new List<(RectTransform, RectTransform, Image)>();
        private RectTransform canvasRect;
        private Camera view;

        public void Configure(HealthBarSet set) => bars = set;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Vida de guardias y policías", transform, 30);
            canvasRect = (RectTransform)canvas.transform;
        }

        private void LateUpdate()
        {
            if (view == null) view = Camera.main;
            int used = 0;
            if (bars != null && view != null)
                foreach (var readout in bars.Items)
                {
                    if (readout == null || readout is Object unity && unity == null || !readout.ShowBar) continue;
                    Vector3 world = readout.BarPoint;
                    if ((world - view.transform.position).sqrMagnitude > MaxDistance * MaxDistance) continue;
                    Vector3 screen = view.WorldToScreenPoint(world);
                    if (screen.z <= view.nearClipPlane
                        || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local)) continue;
                    var bar = Bar(used++);
                    bar.Root.gameObject.SetActive(true);
                    bar.Root.anchoredPosition = local;
                    float health = Mathf.Clamp01(readout.Normalized);
                    bar.Fill.offsetMax = new Vector2(-1 - (Width - 2) * (1f - health), -1);
                    bar.Color.color = health > .35f ? new Color32(115, 209, 145, 255) : new Color32(230, 103, 88, 255);
                }
            for (int i = used; i < pool.Count; i++) pool[i].Root.gameObject.SetActive(false);
        }

        private (RectTransform Root, RectTransform Fill, Image Color) Bar(int index)
        {
            while (pool.Count <= index)
            {
                var back = MapUi.Panel("Barra", canvasRect, MapUi.Ink);
                var root = back.rectTransform;
                root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
                root.sizeDelta = new Vector2(Width, Height);
                var fill = MapUi.Panel("Vida", root, Color.white);
                MapUi.Place(fill.rectTransform, Vector2.zero, Vector2.one, new Vector2(1, 1), new Vector2(-1, -1));
                pool.Add((root, fill.rectTransform, fill));
            }
            return pool[index];
        }
    }
}
