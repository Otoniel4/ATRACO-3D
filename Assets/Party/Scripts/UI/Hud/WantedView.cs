using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Estrellas de búsqueda arriba a la derecha, bajo el dinero (HudLayout): cinco estrellas alineadas a la derecha; las
    // del nivel actual encendidas y las demás apagadas. Al subir, las nuevas laten y crecen un momento; sin búsqueda el
    // panel se oculta. Mientras la policía te busca sin verte, las estrellas parpadean despacio y una barra muestra cuánto
    // falta para perderlos (PoliceSearchChannel). Solo escucha canales.
    public sealed class WantedView : MonoBehaviour
    {
        private const float Size = 30f, Gap = 6f, PulseSeconds = 2.2f;
        private static readonly Color Lit = new Color32(255, 255, 255, 255), Dim = new Color(1f, 1f, 1f, .16f);
        private static readonly Color Flash = new Color32(255, 214, 92, 255);
        [SerializeField] private WantedLevelChannel wanted;
        [SerializeField] private PoliceSearchChannel search;
        private Image escapeBar;
        private Text escapeText;
        private readonly RawImage[] stars = new RawImage[WantedLevelChannel.MaxStars];
        private GameObject root;
        private int shown, previous;
        private float raisedAt = -10f;

        public void Configure(WantedLevelChannel level) => wanted = level;
        public void UseSearch(PoliceSearchChannel zone) => search = zone;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Estrellas", transform, 34);
            var corner = Vector2.one;
            var row = MapUi.Rect("Estrellas", canvas.transform);
            root = row.gameObject;
            MapUi.Place(row, corner, corner, new Vector2(-HudLayout.Right - HudLayout.Width, HudLayout.StarsBottom),
                new Vector2(-HudLayout.Right, HudLayout.StarsTop));
            for (int i = 0; i < stars.Length; i++)
            {
                // De derecha a izquierda: la primera estrella queda pegada al borde, como el dinero.
                var star = MapUi.Raw("Estrella " + (i + 1), row, MapUi.Star, Size);
                float right = -(stars.Length - 1 - i) * (Size + Gap);
                star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(1f, .5f);
                star.rectTransform.pivot = new Vector2(1f, .5f);
                star.rectTransform.anchoredPosition = new Vector2(right, 0f);
                star.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .8f);
                stars[i] = star;
            }
            // Barra fina bajo las estrellas: avance de la huida.
            var track = MapUi.Panel("Huida", row, new Color(0f, 0f, 0f, .55f));
            MapUi.Place(track.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, -9), new Vector2(0, -5));
            escapeBar = MapUi.Panel("Avance", track.rectTransform, new Color32(120, 220, 130, 255));
            // Estado a la izquierda de las estrellas (abajo está el aviso de la policía).
            escapeText = MapUi.Label("Estado", row, "", 16, MapUi.Paper, TextAnchor.MiddleRight);
            escapeText.fontStyle = FontStyle.Bold;
            MapUi.Place(escapeText.rectTransform, Vector2.zero, Vector2.one, new Vector2(-60, 0), new Vector2(-stars.Length * (Size + Gap) - 4, 0));
            root.SetActive(false);
        }

        private void OnEnable() { if (wanted != null) { wanted.Changed += OnStars; OnStars(wanted.Stars); } }
        private void OnDisable() { if (wanted != null) wanted.Changed -= OnStars; }

        private void OnStars(int level)
        {
            previous = shown;
            shown = level;
            if (shown > previous) raisedAt = Time.unscaledTime;
            if (root != null) root.SetActive(shown > 0);
        }

        private void Update()
        {
            if (!root.activeSelf) return;
            float since = Time.unscaledTime - raisedAt;
            bool pulsing = since < PulseSeconds;
            bool on = Mathf.Repeat(since * 4f, 1f) < .5f;
            bool searching = search != null && search.Active && !search.Seen;
            float blink = searching ? (Mathf.Repeat(Time.unscaledTime * 1.6f, 1f) < .5f ? 1f : .35f) : 1f;
            escapeBar.transform.parent.gameObject.SetActive(searching);
            escapeText.enabled = search != null && search.Active;
            if (search != null && search.Active)
            {
                MapUi.Place(escapeBar.rectTransform, Vector2.zero, new Vector2(search.Progress, 1f), Vector2.zero, Vector2.zero);
                escapeText.text = search.Seen ? "<color=#FF6B5E>TE ESTÁN VIENDO</color>"
                    : search.Outside ? $"PERDIÉNDOLOS · {Mathf.CeilToInt(search.SecondsLeft)} s" : "SAL DE LA ZONA ROJA";
                escapeText.supportRichText = true;
            }
            for (int i = 0; i < stars.Length; i++)
            {
                bool lit = i < shown;
                bool fresh = pulsing && lit && i >= previous;
                stars[i].color = !lit ? Dim : fresh ? (on ? Flash : Lit) : new Color(1f, 1f, 1f, blink);
                float scale = fresh ? 1f + .25f * Mathf.Sin(Mathf.Clamp01(since / .35f) * Mathf.PI) : 1f;
                stars[i].rectTransform.localScale = Vector3.one * scale;
            }
        }
    }
}
