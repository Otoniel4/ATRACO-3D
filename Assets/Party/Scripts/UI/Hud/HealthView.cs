using UnityEngine;
using UnityEngine.UI;
using Alarma.Player.Health;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Barra de vida abajo a la izquierda y aviso al centro cuando el jugador está derribado o arrestado. Solo escucha
    // a PlayerHealth: no decide nada.
    public sealed class HealthView : MonoBehaviour
    {
        private const float Width = MapUi.RadarWidth - 4f;
        [SerializeField] private PlayerHealth health;
        private RectTransform fill;
        private Image fillImage;
        private Text status;

        public void Configure(PlayerHealth playerHealth) => health = playerHealth;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Vida", transform, 34);
            var back = MapUi.Panel("Fondo", canvas.transform, MapUi.Ink);
            var origin = new Vector2(MapUi.RadarMargin, MapUi.RadarMargin);
            MapUi.Place(back.rectTransform, Vector2.zero, Vector2.zero, origin,
                origin + new Vector2(MapUi.RadarWidth, 9));
            fillImage = MapUi.Panel("Vida", back.transform, new Color32(115, 209, 145, 255));
            fill = fillImage.rectTransform;
            MapUi.Place(fill, Vector2.zero, new Vector2(0, 1), new Vector2(2, 2), new Vector2(2 + Width, -2));
            status = MapUi.Label("Estado", canvas.transform, "", 40, new Color(1f, .35f, .3f), TextAnchor.MiddleCenter);
            MapUi.Place(status.rectTransform, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, 60), new Vector2(0, 130));
        }

        private void OnEnable() { if (health != null) health.HealthChanged += Show; }
        private void OnDisable() { if (health != null) health.HealthChanged -= Show; }
        private void Start() { if (health != null) Show(health.Normalized); }

        private void Show(float normalized)
        {
            fill.offsetMax = new Vector2(2 + Width * Mathf.Clamp01(normalized), -2);
            fillImage.color = normalized > .35f ? new Color32(115, 209, 145, 255) : new Color32(230, 103, 88, 255);
        }

        private void Update()
        {
            if (health == null) return;
            int seconds = Mathf.CeilToInt(health.SecondsLeft);
            status.text = health.State == LifeState.Downed ? "DERRIBADO — te levantas en " + seconds + " s"
                        : health.State == LifeState.Arrested ? "ARRESTADO — vuelves al escondite en " + seconds + " s" : "";
        }
    }
}
