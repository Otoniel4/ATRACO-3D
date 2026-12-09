using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Alarma.Player.Health;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Pantalla del arresto (tiempo real, no le afecta la cámara lenta): entran franjas negras de cine arriba y abajo, aparece
    // «TE HAN ARRESTADO» despacio, la imagen se funde a negro y en el negro avisa «Blackout» (ahí el jugador pasa a la
    // celda); después vuelve la imagen y queda abajo «EN LA CÁRCEL · sales en N s» hasta quedar libre. Solo escucha a
    // PlayerHealth y avisa con un evento: no mueve al jugador.
    public sealed class ArrestScreen : MonoBehaviour
    {
        private const float TitleIn = 1.4f, FadeOutAt = 3.2f, FadeSeconds = 1f, BlackHold = .7f, BarHeight = 120f;
        private static readonly Color Title = new Color32(240, 80, 70, 255);
        [SerializeField] private PlayerHealth health;
        [SerializeField, Min(0)] private int bail;
        private Text title, subtitle, jail;
        private Image black;
        private RectTransform topBar, bottomBar;
        private CanvasGroup titleGroup;
        private float started = -1f;
        private bool blackedOut;

        // Pantalla completamente en negro: momento de llevar al jugador a la celda (oyente guardado en la escena).
        [SerializeField] private UnityEvent blackout = new UnityEvent();
        public UnityEvent Blackout => blackout;

        public void Configure(PlayerHealth playerHealth, int bailAmount) { health = playerHealth; bail = bailAmount; }

        private void Awake()
        {
            var canvas = MapUi.Canvas("Arresto", transform, 70, MapUi.ScreenScale);
            topBar = MapUi.Panel("Franja superior", canvas.transform, Color.black).rectTransform;
            MapUi.Place(topBar, new Vector2(0, 1), Vector2.one, Vector2.zero, Vector2.zero);
            bottomBar = MapUi.Panel("Franja inferior", canvas.transform, Color.black).rectTransform;
            MapUi.Place(bottomBar, Vector2.zero, new Vector2(1, 0), Vector2.zero, Vector2.zero);

            var group = MapUi.Rect("Título", canvas.transform);
            MapUi.Place(group, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, -70), new Vector2(0, 90));
            titleGroup = group.gameObject.AddComponent<CanvasGroup>();
            titleGroup.blocksRaycasts = titleGroup.interactable = false;
            title = MapUi.Label("Texto", group, "TE HAN ARRESTADO", 96, Title, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;
            title.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .9f);
            MapUi.Place(title.rectTransform, new Vector2(0, .35f), Vector2.one, Vector2.zero, Vector2.zero);
            subtitle = MapUi.Label("Detalle", group, $"Pagas ${bail} de fianza con el botín de tu bolsa", 24, MapUi.Paper, TextAnchor.UpperCenter);
            MapUi.Place(subtitle.rectTransform, Vector2.zero, new Vector2(1, .35f), Vector2.zero, Vector2.zero);

            black = MapUi.Panel("Negro", canvas.transform, Color.black);
            MapUi.Place(black.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            jail = MapUi.Label("Cárcel", canvas.transform, "", 26, MapUi.Paper, TextAnchor.MiddleCenter);
            jail.fontStyle = FontStyle.Bold;
            MapUi.Place(jail.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 150), new Vector2(0, 200));
            Hide();
        }

        private void OnEnable() { if (health != null) health.StateChanged += OnState; }
        private void OnDisable() { if (health != null) health.StateChanged -= OnState; }

        private void OnState(LifeState previous, LifeState next)
        {
            if (next == LifeState.Arrested) { started = Time.unscaledTime; blackedOut = false; }
            else if (previous == LifeState.Arrested) { started = -1f; Hide(); }
        }

        private void Update()
        {
            if (started < 0f) return;
            float t = Time.unscaledTime - started;
            float fadeIn = FadeOutAt + FadeSeconds + BlackHold;
            // Franjas de cine y título mientras dura la cámara lenta.
            float bars = t < fadeIn ? Mathf.SmoothStep(0f, 1f, t / .6f) : 0f;
            topBar.offsetMin = new Vector2(0, -BarHeight * bars);
            bottomBar.offsetMax = new Vector2(0, BarHeight * bars);
            titleGroup.alpha = t < fadeIn ? Mathf.SmoothStep(0f, 1f, (t - .3f) / TitleIn) : 0f;
            title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, Mathf.Clamp01(t / (TitleIn + .6f)));
            // Negro: entra, se mantiene (ahí pasa a la celda) y sale.
            float dark = t < FadeOutAt ? 0f : t < FadeOutAt + FadeSeconds ? (t - FadeOutAt) / FadeSeconds
                : t < fadeIn ? 1f : 1f - Mathf.Clamp01((t - fadeIn) / FadeSeconds);
            black.color = new Color(0f, 0f, 0f, dark);
            if (!blackedOut && t >= FadeOutAt + FadeSeconds) { blackedOut = true; blackout.Invoke(); }
            jail.text = t >= fadeIn && health != null ? "EN LA CÁRCEL · sales en " + Mathf.CeilToInt(health.SecondsLeft) + " s" : "";
        }

        private void Hide()
        {
            topBar.offsetMin = Vector2.zero;
            bottomBar.offsetMax = Vector2.zero;
            titleGroup.alpha = 0f;
            black.color = Color.clear;
            jail.text = "";
        }
    }
}
