using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Estrellas de búsqueda arriba a la derecha, bajo el dinero (HudLayout): cinco estrellas alineadas a la derecha; las
    // del nivel actual encendidas y las demás apagadas. Al subir, las nuevas laten y crecen un momento; sin búsqueda el
    // panel se oculta. Solo escucha WantedLevelChannel.
    public sealed class WantedView : MonoBehaviour
    {
        private const float Size = 30f, Gap = 6f, PulseSeconds = 2.2f;
        private static readonly Color Lit = new Color32(255, 255, 255, 255), Dim = new Color(1f, 1f, 1f, .16f);
        private static readonly Color Flash = new Color32(255, 214, 92, 255);
        [SerializeField] private WantedLevelChannel wanted;
        private readonly RawImage[] stars = new RawImage[WantedLevelChannel.MaxStars];
        private GameObject root;
        private int shown, previous;
        private float raisedAt = -10f;

        public void Configure(WantedLevelChannel level) => wanted = level;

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
            for (int i = 0; i < stars.Length; i++)
            {
                bool lit = i < shown;
                bool fresh = pulsing && lit && i >= previous;
                stars[i].color = !lit ? Dim : fresh ? (on ? Flash : Lit) : Lit;
                float scale = fresh ? 1f + .25f * Mathf.Sin(Mathf.Clamp01(since / .35f) * Mathf.PI) : 1f;
                stars[i].rectTransform.localScale = Vector3.one * scale;
            }
        }
    }
}
