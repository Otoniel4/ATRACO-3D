using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.Core.Sets;

namespace Alarma.UI.Map
{
    // Minimapa en la esquina: muestra el entorno del jugador con el norte arriba y la flecha girando hacia donde va.
    // La policía en servicio aparece como puntos rojo y azul (RadarContactSet); la que está lejos, pegada al borde.
    // Mientras la policía busca sin verte, el círculo rojo marca la zona de búsqueda (PoliceSearchChannel).
    public sealed class CityMinimap : MonoBehaviour
    {
        private const float IconSize = 25, ArrowSize = 32;
        [SerializeField] private CityMapDefinition map;
        [SerializeField] private Transform tracked;
        [SerializeField, Min(50), Tooltip("Metros visibles desde el jugador hasta el borde horizontal.")] private float radius = 145;
        [SerializeField] private RadarContactSet radar;
        [SerializeField] private PoliceSearchChannel search;
        private RadarBlips police;
        private RawImage zone;
        private static Texture2D ring;
        private readonly List<(MapPlace place, RectTransform icon)> icons = new List<(MapPlace, RectTransform)>();
        private RectTransform view, arrow;
        private RawImage ground;
        private GameObject root;

        public void Configure(CityMapDefinition definition, Transform subject, RadarContactSet contacts)
        {
            map = definition;
            tracked = subject;
            radar = contacts;
        }

        public void UseSearch(PoliceSearchChannel zoneChannel) => search = zoneChannel;

        public void SetVisible(bool visible)
        {
            if (root != null) root.SetActive(visible);
        }

        private void Start()
        {
            if (map == null) return;
            var canvas = MapUi.Canvas("Minimapa", transform, 40);
            root = canvas.gameObject;
            var frame = MapUi.Panel("Marco", canvas.transform, MapUi.Border).rectTransform;
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.zero;
            frame.anchoredPosition = new Vector2(MapUi.RadarMargin, MapUi.RadarMargin + 15);
            frame.sizeDelta = new Vector2(MapUi.RadarWidth, MapUi.RadarHeight);
            view = MapUi.Place(MapUi.Panel("Vista", frame, MapUi.Ink).rectTransform,
                Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            view.gameObject.AddComponent<RectMask2D>();
            ground = MapUi.Raw("Plano", view, map.Background, 0);
            Vector2 centerAnchor = Vector2.one * .5f;
            ground.rectTransform.anchorMin = ground.rectTransform.anchorMax = centerAnchor;
            foreach (var place in map.Places)
            {
                var category = map.Category(place.Category);
                if (category?.Icon == null) continue;
                var icon = MapUi.Raw(place.Name, view, category.Icon, IconSize).rectTransform;
                icon.anchorMin = icon.anchorMax = centerAnchor;
                icons.Add((place, icon));
            }
            zone = MapUi.Raw("Zona de búsqueda", view, Ring, 0);
            zone.rectTransform.anchorMin = zone.rectTransform.anchorMax = centerAnchor;
            zone.enabled = false;
            police = new RadarBlips(radar, view);
            arrow = MapUi.Raw("Tú", view, map.PlayerIcon, ArrowSize).rectTransform;
            arrow.anchorMin = arrow.anchorMax = centerAnchor;
            var corner = Vector2.one;
            var compass = MapUi.Place(MapUi.Panel("Brújula", view, MapUi.Ink).rectTransform,
                corner, corner, new Vector2(-33, -32), new Vector2(-7, -6));
            MapUi.Place(MapUi.Label("Norte", compass, "N", 16, MapUi.Accent, TextAnchor.MiddleCenter).rectTransform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private void LateUpdate()
        {
            if (tracked == null || ground == null || !root.activeSelf) return;
            Vector2 center = map.Normalized(tracked.position);
            float side = view.rect.width * map.WorldSize / (2 * radius);
            Vector2 halfView = view.rect.size * .5f;
            ground.rectTransform.sizeDelta = new Vector2(side, side);
            ground.rectTransform.anchoredPosition = (Vector2.one * .5f - center) * side;
            foreach (var (place, icon) in icons)
            {
                Vector2 local = (map.Normalized(place.Position) - center) * side;
                bool inside = Mathf.Abs(local.x) <= halfView.x - IconSize * .5f
                    && Mathf.Abs(local.y) <= halfView.y - IconSize * .5f;
                if (icon.gameObject.activeSelf != inside) icon.gameObject.SetActive(inside);
                if (inside) icon.anchoredPosition = local;
            }
            bool searching = search != null && search.Active && !search.Seen;
            zone.enabled = searching;
            if (searching)
            {
                float diameter = 2f * search.Radius * side / map.WorldSize;
                zone.rectTransform.sizeDelta = new Vector2(diameter, diameter);
                zone.rectTransform.anchoredPosition = (map.Normalized(search.Center) - center) * side;
                // Late despacio: se lee aunque el minimapa esté lleno de íconos.
                zone.color = new Color(1f, 1f, 1f, .75f + .25f * Mathf.Sin(Time.unscaledTime * 3f));
            }
            police.Refresh(position => (map.Normalized(position) - center) * side, halfView);
            arrow.SetAsLastSibling();
            arrow.localEulerAngles = new Vector3(0, 0, -tracked.eulerAngles.y);
        }

        // Círculo rojo translúcido con borde marcado, generado una vez.
        private static Texture2D Ring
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
