using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Medidor de sospecha arriba al centro (Task 15): un panel oscuro con el nivel de alerta del local y una barra que se
    // llena mientras una cámara ve al jugador sospechoso; con la alarma, el borde late en rojo. Solo escucha AlertChannel; si varios locales avisan, muestra el más grave.
    public sealed class AlertView : MonoBehaviour
    {
        private const float Width = 320f;
        private static readonly Color Wary = new Color(1f, .85f, .25f), Danger = new Color(1f, .3f, .25f), Police = new Color(.45f, .7f, 1f);
        [SerializeField] private AlertChannel alerts;
        private readonly Dictionary<GameObject, AlertStatus> places = new Dictionary<GameObject, AlertStatus>();
        private Canvas canvas;
        private RectTransform fill;
        private Image fillImage, glow;
        private Text label;
        private bool alarm;

        public void Configure(AlertChannel channel) => alerts = channel;

        private void Awake()
        {
            canvas = MapUi.Canvas("Alerta del local", transform, 35);
            float half = Width / 2f + 18f;
            glow = MapUi.Panel("Borde", canvas.transform, Danger);
            MapUi.Place(glow.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(-half - 3, -95), new Vector2(half + 3, -19));
            var panel = MapUi.Panel("Panel", canvas.transform, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .9f));
            MapUi.Place(panel.rectTransform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(-half, -92), new Vector2(half, -22));
            label = MapUi.Label("Nivel", panel.transform, "", 24, Wary, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            MapUi.Place(label.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(0, -42), new Vector2(0, -6));
            var back = MapUi.Panel("Fondo", panel.transform, new Color(1f, 1f, 1f, .12f));
            MapUi.Place(back.rectTransform, Vector2.zero, new Vector2(1, 0), new Vector2(18, 14), new Vector2(-18, 24));
            fillImage = MapUi.Panel("Sospecha", back.transform, Wary);
            fill = fillImage.rectTransform;
            MapUi.Place(fill, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            canvas.enabled = false;
        }

        private void OnEnable() { if (alerts != null) alerts.Raised += OnAlert; }
        private void OnDisable() { if (alerts != null) alerts.Raised -= OnAlert; }

        private void OnAlert(AlertStatus status)
        {
            if (status.Level == AlertLevel.Stealth && status.Suspicion <= 0f) places.Remove(status.Place);
            else places[status.Place] = status;
            Show();
        }

        private void Show()
        {
            canvas.enabled = places.Count > 0;
            if (places.Count == 0) return;
            var worst = default(AlertStatus);
            foreach (var status in places.Values)
                if (status.Level > worst.Level || (status.Level == worst.Level && status.Suspicion >= worst.Suspicion)) worst = status;
            fill.offsetMax = new Vector2(Width * Mathf.Clamp01(worst.Suspicion), 0);
            alarm = worst.Level == AlertLevel.Alarm;
            Color color = worst.Level >= AlertLevel.PoliceOnTheWay ? Police : worst.Level == AlertLevel.Alarm ? Danger : Color.Lerp(Wary, Danger, worst.Suspicion);
            fillImage.color = color;
            label.color = color;
            label.text = worst.Level == AlertLevel.Alarm ? "¡ALARMA!"
                       : worst.Level == AlertLevel.PoliceOnTheWay ? "POLICÍA EN CAMINO"
                       : worst.Level == AlertLevel.Assault ? "ASALTO POLICIAL" : "TE ESTÁN OBSERVANDO";
        }

        // Con la alarma, el borde del panel late; si no, queda apagado.
        private void Update()
        {
            if (!canvas.enabled) return;
            var color = glow.color;
            color.a = alarm ? .35f + .45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 0f;
            glow.color = color;
        }
    }
}
