using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.Core.Sets;
using Alarma.UI.Hud;

namespace Alarma.UI.Map
{
    // Mapa grande (M). Conserva las coordenadas del plano al navegar. Pasar el ratón sobre un lugar muestra su ficha; un clic
    // la deja fija (con la misión, el riesgo, las estrellas y lo que hace falta si es un local que se roba). Doble clic en un
    // lugar o en cualquier punto marca el destino y la guía traza el recorrido por las calles (RouteChannel); doble clic en el
    // mismo destino o clic derecho lo quita.
    public sealed class CityMapScreen : MonoBehaviour
    {
        private const float MinZoom = 1, MaxZoom = 6, IconSize = 34, ArrowSize = 37, DoubleClick = .5f, CardWidth = 440;
        [SerializeField] private CityMapDefinition map;
        [SerializeField] private Transform tracked;
        private readonly List<(MapPlace place, RectTransform icon)> icons = new List<(MapPlace, RectTransform)>();
        private RectTransform root, viewport, content, arrow, scaleBar, placeCard;
        [SerializeField] private RadarContactSet radar;
        private RadarBlips police;
        [SerializeField] private PoliceSearchChannel search;
        [SerializeField] private RouteChannel route;
        private RouteLine routeLine;
        private RawImage[] cardStars;
        private Text placeMission, placeAction;
        private MapPlace selected, lastClickedPlace;
        private float lastClickTime = -1;
        private Vector2 lastClickPoint;
        private RawImage zone;
        private RawImage placeIcon;
        private Text scaleLabel, placeName, placeDetail;
        private float zoom = 1;
        private int scaleMeters;
        private Vector2 pan, pressPoint, lastMouse;
        private bool dragging, pointerDown;
        private MapPlace pressed, highlighted;
        public event Action<bool> Toggled;
        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Configure(CityMapDefinition definition, Transform subject, RadarContactSet contacts)
        {
            map = definition;
            tracked = subject;
            radar = contacts;
        }

        // Zona donde la policía te busca sin verte: el mismo círculo rojo del minimapa.
        public void UseSearch(PoliceSearchChannel zoneChannel) => search = zoneChannel;

        // Destino y recorrido de la guía (doble clic).
        public void UseRoute(RouteChannel routeChannel) => route = routeChannel;

        private void Start()
        {
            if (map == null) return;
            Build();
            root.gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (root == null || IsOpen) return;
            root.gameObject.SetActive(true);
            zoom = MinZoom;
            pan = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            Layout();
            Toggled?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            pointerDown = dragging = false;
            pressed = null;
            selected = null;
            ShowPlace(null);
            root.gameObject.SetActive(false);
            Toggled?.Invoke(false);
        }

        private void Build()
        {
            var canvas = MapUi.Canvas("Mapa de la ciudad", transform, 60, MapUi.ScreenScale);
            root = MapUi.Place(MapUi.Rect("Pantalla", canvas.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            MapUi.Place(MapUi.Panel("Fondo", root, MapUi.Ink).rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var topLeft = new Vector2(0, 1);
            var bottomRight = new Vector2(1, 0);
            MapUi.Place(MapUi.Panel("Acento", root, MapUi.Accent).rectTransform,
                topLeft, topLeft, new Vector2(30, -53), new Vector2(34, -24));
            PlaceLabel("Título", root, map.Title.Split('·')[0].Trim().ToUpperInvariant(), 32, MapUi.Paper, TextAnchor.MiddleLeft,
                topLeft, topLeft, new Vector2(49, -62), new Vector2(390, -15));
            InlineKeys.Write(PlaceLabel("Cerrar", root, "", 17, MapUi.Paper, TextAnchor.MiddleRight,
                Vector2.one, Vector2.one, new Vector2(-190, -62), new Vector2(-34, -15)), "[M] Cerrar");

            var frame = MapUi.Place(MapUi.Panel("Marco", root, MapUi.Border).rectTransform, Vector2.zero, Vector2.one,
                new Vector2(28, 54), new Vector2(-28, -72));
            viewport = MapUi.Place(MapUi.Panel("Vista", frame, MapUi.Surface).rectTransform, Vector2.zero, Vector2.one,
                new Vector2(1, 1), new Vector2(-1, -1));
            viewport.gameObject.AddComponent<RectMask2D>();
            BuildGrid();
            content = MapUi.Rect("Plano", viewport);
            content.anchorMin = content.anchorMax = new Vector2(.5f, .5f);
            MapUi.Place(MapUi.Raw("Calles", content, map.Background, 0).rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            foreach (var place in map.Places)
            {
                var category = map.Category(place.Category);
                if (category?.Icon == null) continue;
                var icon = MapUi.Raw(place.Name, content, category.Icon, IconSize).rectTransform;
                icon.anchorMin = icon.anchorMax = map.Normalized(place.Position);
                icons.Add((place, icon));
            }
            routeLine = new RouteLine(content, 5, 18);
            routeLine.Holder.SetSiblingIndex(1); // sobre las calles y bajo los íconos
            zone = MapUi.Raw("Zona de búsqueda", content, MapUi.SearchRing, 0);
            zone.rectTransform.anchorMin = zone.rectTransform.anchorMax = new Vector2(.5f, .5f);
            zone.enabled = false;
            police = new RadarBlips(radar, content); // policía en servicio, rojo y azul
            arrow = MapUi.Raw("Tú", content, map.PlayerIcon, ArrowSize).rectTransform;
            PlaceLabel("Norte", viewport, "N", 18, MapUi.Accent, TextAnchor.MiddleCenter,
                Vector2.one, Vector2.one, new Vector2(-54, -46), new Vector2(-12, -8));

            if (map.Background == null)
                PlaceLabel("Estado del plano", viewport, "Plano no disponible", 20, MapUi.Paper, TextAnchor.MiddleCenter,
                    new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(-132, -56), new Vector2(132, -12));

            InlineKeys.Write(PlaceLabel("Controles", root, "", 16, MapUi.Muted, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.zero, new Vector2(34, 12), new Vector2(900, 44)), "[Rueda] Zoom     [Arrastrar] Mover     [Doble clic] Marcar ruta     [Clic der.] Quitar ruta");
            scaleBar = MapUi.Panel("Escala", root, MapUi.Muted).rectTransform;
            scaleBar.anchorMin = scaleBar.anchorMax = scaleBar.pivot = bottomRight;
            scaleBar.anchoredPosition = new Vector2(-34, 17);
            scaleLabel = PlaceLabel("Metros", root, "", 15, MapUi.Muted, TextAnchor.MiddleRight,
                bottomRight, bottomRight, new Vector2(-160, 22), new Vector2(-34, 44));
            BuildPlaceCard();
            BuildLegend();
        }

        // Leyenda a la derecha: cada símbolo que aparece en el plano, qué es y qué se hace ahí.
        private void BuildLegend()
        {
            var shown = new List<MapCategory>();
            foreach (var category in map.Categories)
                if (category.Icon != null && !shown.Exists(c => c.Id == category.Id) && System.Array.Exists(map.Places, p => p.Category == category.Id)) shown.Add(category);
            if (shown.Count == 0) return;
            const float RowHeight = 47f, Width = 420f;
            var right = new Vector2(1, 1);
            var panel = MapUi.Place(MapUi.Panel("Leyenda", root, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .9f)).rectTransform,
                right, right, new Vector2(-Width - 44, -100 - 40 - shown.Count * RowHeight), new Vector2(-44, -100));
            PlaceLabel("Título", panel, "LEYENDA", 15, MapUi.Accent, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(14, -34), new Vector2(-10, -6));
            for (int i = 0; i < shown.Count; i++)
            {
                float top = -40 - i * RowHeight;
                var icon = MapUi.Raw("Símbolo", panel, shown[i].Icon, 28).rectTransform;
                icon.anchorMin = icon.anchorMax = new Vector2(0, 1);
                icon.anchoredPosition = new Vector2(28, top - RowHeight / 2f);
                string hint = string.IsNullOrEmpty(shown[i].Hint) ? "" : "\n<size=15><color=#B4BCC6>" + shown[i].Hint + "</color></size>";
                var text = PlaceLabel("Texto", panel, "<b>" + shown[i].Label + "</b>" + hint, 17, MapUi.Paper, TextAnchor.MiddleLeft,
                    new Vector2(0, 1), Vector2.one, new Vector2(50, top - RowHeight), new Vector2(-8, top));
                text.supportRichText = true;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }

        private void BuildGrid()
        {
            var grid = new Color(MapUi.Border.r, MapUi.Border.g, MapUi.Border.b, .42f);
            for (int i = 1; i < 12; i++)
            {
                float a = i / 12f;
                MapUi.Place(MapUi.Panel("Cuadrícula", viewport, grid).rectTransform,
                    new Vector2(a, 0), new Vector2(a, 1), Vector2.zero, new Vector2(1, 0));
                if (i < 8)
                {
                    float b = i / 8f;
                    MapUi.Place(MapUi.Panel("Cuadrícula", viewport, grid).rectTransform,
                        new Vector2(0, b), new Vector2(1, b), Vector2.zero, new Vector2(0, 1));
                }
            }
        }

        private void BuildPlaceCard()
        {
            placeCard = MapUi.Panel("Lugar", root, MapUi.Ink).rectTransform;
            placeCard.anchorMin = placeCard.anchorMax = placeCard.pivot = Vector2.zero;
            placeCard.anchoredPosition = new Vector2(44, 72);
            placeCard.sizeDelta = new Vector2(CardWidth, 150);
            MapUi.Place(MapUi.Panel("Acento", placeCard, MapUi.Accent).rectTransform,
                Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(3, 0));
            var top = new Vector2(0, 1);
            placeIcon = MapUi.Raw("Símbolo", placeCard, null, 49);
            placeIcon.rectTransform.anchorMin = placeIcon.rectTransform.anchorMax = top;
            placeIcon.rectTransform.anchoredPosition = new Vector2(41, -42);
            placeName = PlaceLabel("Nombre", placeCard, "", 22, MapUi.Paper, TextAnchor.MiddleLeft,
                top, Vector2.one, new Vector2(77, -44), new Vector2(-12, -12));
            placeDetail = PlaceLabel("Distancia", placeCard, "", 16, MapUi.Muted, TextAnchor.MiddleLeft,
                top, Vector2.one, new Vector2(77, -68), new Vector2(-12, -44));
            cardStars = new RawImage[WantedLevelChannel.MaxStars];
            for (int i = 0; i < cardStars.Length; i++)
            {
                cardStars[i] = MapUi.Raw("Estrella " + (i + 1), placeCard, MapUi.Star, 20);
                cardStars[i].rectTransform.anchorMin = cardStars[i].rectTransform.anchorMax = top;
                cardStars[i].rectTransform.anchoredPosition = new Vector2(CardWidth - 120 + i * 22, -96);
            }
            placeMission = PlaceLabel("Misión", placeCard, "", 16, MapUi.Paper, TextAnchor.UpperLeft,
                top, Vector2.one, new Vector2(18, -600), new Vector2(-14, -84));
            placeMission.supportRichText = true;
            placeMission.horizontalOverflow = HorizontalWrapMode.Wrap;
            placeMission.verticalOverflow = VerticalWrapMode.Overflow;
            placeAction = PlaceLabel("Acción", placeCard, "", 15, MapUi.Accent, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.right, new Vector2(18, 8), new Vector2(-12, 32));
            placeCard.gameObject.SetActive(false);
        }

        private static Text PlaceLabel(string name, Transform parent, string value, int size, Color color, TextAnchor alignment,
            Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var label = MapUi.Label(name, parent, value, size, color, alignment);
            MapUi.Place(label.rectTransform, min, max, offsetMin, offsetMax);
            return label;
        }

        private void Update()
        {
            if (!IsOpen) return;
            var mouse = Mouse.current;
            if (mouse != null) HandleMouse(mouse);
            if (!IsOpen) return;
            Layout();
            ShowPlace(selected ?? (mouse != null && !dragging ? PlaceAt(mouse.position.ReadValue()) : null));
        }

        private void HandleMouse(Mouse mouse)
        {
            Vector2 point = mouse.position.ReadValue();
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > .01f && RectTransformUtility.RectangleContainsScreenPoint(viewport, point, null)) ZoomAt(point, scroll > 0 ? 1.2f : 1 / 1.2f);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                pointerDown = RectTransformUtility.RectangleContainsScreenPoint(viewport, point, null);
                pressPoint = lastMouse = point;
                dragging = false;
                pressed = pointerDown ? PlaceAt(point) : null;
            }
            if (pointerDown && mouse.leftButton.isPressed)
            {
                if ((point - pressPoint).sqrMagnitude > 64) dragging = true;
                if (dragging) pan += (point - lastMouse) / root.lossyScale.x;
            }
            if (mouse.leftButton.wasReleasedThisFrame)
            {
                if (pointerDown && !dragging) Click(point);
                pointerDown = dragging = false;
                pressed = null;
            }
            if (mouse.rightButton.wasPressedThisFrame && route != null && route.Active
                && RectTransformUtility.RectangleContainsScreenPoint(viewport, point, null)) route.Clear();
            lastMouse = point;
        }

        // Un clic fija la ficha del lugar (o la quita en un punto vacío); el segundo clic seguido marca o quita el destino.
        private void Click(Vector2 point)
        {
            var place = PlaceAt(point);
            bool twice = Time.unscaledTime - lastClickTime < DoubleClick && place == lastClickedPlace
                         && (place != null || (point - lastClickPoint).sqrMagnitude < 100);
            lastClickTime = twice ? -1 : Time.unscaledTime;
            lastClickedPlace = place;
            lastClickPoint = point;
            selected = place;
            highlighted = null; // vuelve a dibujar la ficha
            if (!twice || route == null) return;
            Vector3 target = place != null ? place.Position : WorldAt(point);
            bool same = route.Active && (route.Destination - target).sqrMagnitude < 4;
            if (same) route.Clear();
            else route.Mark(target, place != null ? place.Name : "Punto marcado");
            GameSounds.Play(SoundCue.UiClick);
        }

        private Vector3 WorldAt(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(content, screen, null, out Vector2 local);
            Vector2 n = local / Mathf.Max(Side(), 1f) + Vector2.one * .5f;
            return new Vector3(Mathf.Lerp(map.WorldMin.x, map.WorldMax.x, n.x), 0, Mathf.Lerp(map.WorldMin.y, map.WorldMax.y, n.y));
        }

        private void ZoomAt(Vector2 screen, float factor)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, screen, null, out Vector2 local);
            float before = Side();
            if (before <= 0f) return;
            zoom = Mathf.Clamp(zoom * factor, MinZoom, MaxZoom);
            // El punto bajo el cursor se queda donde estaba.
            pan = local - (local - pan) * (Side() / before);
        }

        private float Side() => Mathf.Max(0, Mathf.Min(viewport.rect.width, viewport.rect.height) - 24f) * zoom;

        private void Layout()
        {
            float side = Side();
            Vector2 slack = new Vector2(Mathf.Max(0, (side - viewport.rect.width) * .5f), Mathf.Max(0, (side - viewport.rect.height) * .5f));
            pan = new Vector2(Mathf.Clamp(pan.x, -slack.x, slack.x), Mathf.Clamp(pan.y, -slack.y, slack.y));
            content.sizeDelta = new Vector2(side, side);
            content.anchoredPosition = pan;
            float pixelsPerMeter = side / Mathf.Max(map.WorldSize, 1f);
            int meters = 100 * pixelsPerMeter <= 125 ? 100 : 50 * pixelsPerMeter <= 125 ? 50 : 25;
            if (meters != scaleMeters)
            {
                scaleMeters = meters;
                scaleLabel.text = $"{meters} m";
            }
            scaleBar.sizeDelta = new Vector2(pixelsPerMeter * meters, 2f);
            bool searching = search != null && search.Active && !search.Seen;
            zone.enabled = searching;
            if (searching)
            {
                // Mínimo 40 px: con el mapa entero a la vista la zona se sigue viendo.
                float diameter = Mathf.Max(40f, 2f * search.Radius * side / map.WorldSize);
                zone.rectTransform.sizeDelta = new Vector2(diameter, diameter);
                zone.rectTransform.anchoredPosition = (map.Normalized(search.Center) - Vector2.one * .5f) * side;
                zone.color = new Color(1f, 1f, 1f, .75f + .25f * Mathf.Sin(Time.unscaledTime * 3f));
            }
            police.Refresh(position => (map.Normalized(position) - Vector2.one * .5f) * side, Vector2.zero);
            if (route != null)
                routeLine.Draw(route.Points, route.Active, route.Destination, position => (map.Normalized(position) - Vector2.one * .5f) * side, Vector2.zero);
            if (tracked == null) return;
            arrow.SetAsLastSibling();
            arrow.anchorMin = arrow.anchorMax = map.Normalized(tracked.position);
            arrow.localEulerAngles = new Vector3(0, 0, -tracked.eulerAngles.y);
        }

        private MapPlace PlaceAt(Vector2 screen)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, screen, null)) return null;
            MapPlace closest = null;
            float best = float.PositiveInfinity;
            foreach (var (place, icon) in icons)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(icon, screen, null)) continue;
                float distance = (RectTransformUtility.WorldToScreenPoint(null, icon.position) - screen).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closest = place;
            }
            return closest;
        }

        private void ShowPlace(MapPlace place)
        {
            if (highlighted == place && place != null) { placeAction.text = ActionFor(place); return; }
            foreach (var (candidate, icon) in icons)
                icon.localScale = candidate == place ? Vector3.one * 1.17f : Vector3.one;
            highlighted = place;
            placeCard.gameObject.SetActive(place != null);
            if (place == null) return;
            var category = map.Category(place.Category);
            placeIcon.texture = category.Icon;
            placeIcon.enabled = category.Icon != null;
            placeName.text = place.Name;
            Vector3 delta = tracked != null ? tracked.position - place.Position : Vector3.zero;
            placeDetail.text = tracked != null ? $"{category.Label} · {Mathf.RoundToInt(new Vector2(delta.x, delta.z).magnitude)} m" : category.Label;
            var heist = category.Heist;
            bool robbable = heist != null && heist.Robbable;
            for (int i = 0; i < cardStars.Length; i++)
            {
                cardStars[i].enabled = robbable;
                cardStars[i].color = robbable && i < heist.Stars ? MapUi.Accent : new Color(1, 1, 1, .18f);
            }
            placeMission.text = robbable
                ? $"<b><color=#FFE1A4>MISIÓN · ROBO</color></b>   <color={RiskColor(heist.Stars)}>{heist.Risk}</color>\n"
                  + $"<color=#A3B7C1>Botín:</color> {heist.Loot}\n<color=#A3B7C1>Necesitas:</color> {heist.Needs}"
                : $"<color=#A3B7C1>{category.Hint}</color>";
            placeAction.text = ActionFor(place);
            // La ficha crece con el texto de la misión.
            float height = 84 + placeMission.preferredHeight + 44;
            placeCard.sizeDelta = new Vector2(CardWidth, Mathf.Max(150, height));
        }

        private string ActionFor(MapPlace place)
        {
            if (route == null) return "";
            bool marked = route.Active && (route.Destination - place.Position).sqrMagnitude < 4;
            return marked ? "Ruta marcada  ·  doble clic: quitar ruta" : "Doble clic: marcar ruta en el GPS";
        }

        private static string RiskColor(int stars) => stars >= 4 ? "#FF6B5E" : stars == 3 ? "#FF9A57" : stars == 2 ? "#FFD15C" : "#7FD98A";
    }
}
