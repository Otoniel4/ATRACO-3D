using UnityEngine;
using UnityEngine.UI;
using Alarma.Player.Health;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Vida del jugador en una tarjeta arriba a la izquierda (lejos del dinero y las estrellas de la derecha): corazón y
    // franja del color de la vida, número grande, y una barra con brillo, marcas cada 10 % y una franja clara que baja
    // despacio y muestra cuánto se acaba de perder. El color pasa de verde a ámbar y a rojo. Al recibir daño los bordes
    // de la pantalla destellan en rojo; con poca vida laten. Al centro, el aviso de derribado. Solo escucha a PlayerHealth.
    // La barra baja suave (no salta), destella en blanco y la tarjeta se sacude con cada golpe, y el corazón late: más
    // rápido y más grande cuanto menos vida queda.
    public sealed class HealthView : MonoBehaviour
    {
        private const float Left = 32f, Top = 28f, CardWidth = 380f, CardHeight = 74f, BarHeight = 18f;
        private const float LowHealth = .3f, MidHealth = .6f, TrailDelay = .45f, TrailSpeed = .6f, FlashSeconds = .5f;
        private const float FillSpeed = 3.5f, ShakeSeconds = .3f, ShakePixels = 7f;
        private static readonly Color Healthy = new Color32(96, 220, 132, 255), Warning = new Color32(244, 190, 72, 255),
            Hurt = new Color32(236, 78, 66, 255), Trail = new Color32(255, 236, 200, 210);
        private static Texture2D gloss;
        [SerializeField] private PlayerHealth health;
        private RectTransform fill, trail, cardFrame;
        private Graphic hitFlash;
        private Vector2 cardHome;
        private float target = 1f, shake;
        private Graphic fillImage, stripe;
        private Text heart;
        private RawImage vignette;
        private Text status, amount;
        private float shown = 1f, trailValue = 1f, trailWait, flash;

        public void Configure(PlayerHealth playerHealth) => health = playerHealth;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Vida", transform, 34);
            vignette = MapUi.Raw("Daño", canvas.transform, MapUi.Vignette, 0);
            MapUi.Place(vignette.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vignette.color = new Color(Hurt.r, Hurt.g, Hurt.b, 0f);

            // Tarjeta: borde fino, fondo oscuro translúcido y franja de color a la izquierda.
            var corner = new Vector2(0f, 1f);
            var border = MapUi.Panel("Borde", canvas.transform, new Color(MapUi.Border.r, MapUi.Border.g, MapUi.Border.b, .9f));
            MapUi.Place(border.rectTransform, corner, corner, new Vector2(Left - 1, -Top - CardHeight - 1), new Vector2(Left + CardWidth + 1, -Top + 1));
            cardFrame = border.rectTransform;
            cardHome = cardFrame.anchoredPosition;
            var card = MapUi.Panel("Tarjeta", border.transform, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .82f)).rectTransform;
            MapUi.Place(card, Vector2.zero, Vector2.one, new Vector2(1, 1), new Vector2(-1, -1));
            stripe = MapUi.Panel("Franja", card, Healthy);
            MapUi.Place(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5, 0));

            heart = MapUi.Label("Corazón", card, "\u2665", 34, Healthy, TextAnchor.MiddleCenter);
            MapUi.Place(heart.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(10, 0), new Vector2(58, 0));
            var label = MapUi.Label("Título", card, "VIDA", 15, MapUi.Muted, TextAnchor.UpperLeft);
            label.fontStyle = FontStyle.Bold;
            MapUi.Place(label.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(64, -30), new Vector2(-90, -9));
            amount = MapUi.Label("Número", card, "", 26, MapUi.Paper, TextAnchor.UpperRight);
            amount.fontStyle = FontStyle.Bold;
            MapUi.Place(amount.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(64, -38), new Vector2(-16, -4));

            // Barra: fondo hundido, franja de lo perdido, vida con brillo y marcas.
            var back = MapUi.Panel("Fondo", card, new Color(0f, 0f, 0f, .6f)).rectTransform;
            MapUi.Place(back, Vector2.zero, new Vector2(1f, 0f), new Vector2(64, 13), new Vector2(-16, 13 + BarHeight));
            trail = MapUi.Panel("Pérdida", back, Trail).rectTransform;
            MapUi.Place(trail, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            var fillRaw = MapUi.Raw("Vida", back, Gloss, 0);
            fillRaw.color = Healthy;
            fillImage = fillRaw;
            fill = fillRaw.rectTransform;
            MapUi.Place(fill, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            hitFlash = MapUi.Panel("Destello", back, new Color(1f, 1f, 1f, 0f));
            MapUi.Place(hitFlash.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            for (int i = 1; i < 10; i++)
            {
                var tick = MapUi.Panel("Marca", back, new Color(0f, 0f, 0f, i == 5 ? .5f : .3f)).rectTransform;
                MapUi.Place(tick, new Vector2(i / 10f, 0), new Vector2(i / 10f, 1), new Vector2(-1, 2), new Vector2(1, -2));
            }

            status = MapUi.Label("Estado", canvas.transform, "", 40, new Color(1f, .35f, .3f), TextAnchor.MiddleCenter);
            MapUi.Place(status.rectTransform, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, 60), new Vector2(0, 130));
        }

        // Degradado vertical (claro arriba, más oscuro abajo) que la barra tiñe con el color de la vida.
        private static Texture2D Gloss
        {
            get
            {
                if (gloss != null) return gloss;
                const int size = 32;
                gloss = new Texture2D(1, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Brillo de la barra" };
                for (int y = 0; y < size; y++)
                {
                    float t = y / (size - 1f);
                    float shade = t > .55f ? Mathf.Lerp(1f, 1.15f, (t - .55f) / .45f) : Mathf.Lerp(.72f, 1f, t / .55f);
                    gloss.SetPixel(0, y, new Color(Mathf.Min(1f, shade), Mathf.Min(1f, shade), Mathf.Min(1f, shade), 1f));
                }
                gloss.Apply();
                return gloss;
            }
        }

        private static Color ColorFor(float normalized)
            => normalized <= LowHealth ? Hurt
                : normalized < MidHealth ? Color.Lerp(Warning, Healthy, (normalized - LowHealth) / (MidHealth - LowHealth)) : Healthy;

        private void OnEnable() { if (health != null) health.HealthChanged += Show; }
        private void OnDisable() { if (health != null) health.HealthChanged -= Show; }

        private void Start()
        {
            if (health == null) return;
            shown = trailValue = target = health.Normalized;
            amount.supportRichText = true;
            Show(shown);
            fill.anchorMax = new Vector2(shown, 1f);
        }

        private void Show(float normalized)
        {
            normalized = Mathf.Clamp01(normalized);
            if (normalized < target) { flash = 1f; shake = ShakeSeconds; trailWait = TrailDelay; trailValue = Mathf.Max(trailValue, shown); }
            else trailValue = Mathf.Max(trailValue, normalized);
            target = normalized;
            Color tone = ColorFor(normalized);
            stripe.color = tone;
            heart.color = tone;
            amount.text = Mathf.CeilToInt(normalized * 100f) + "<size=16><color=#A3B7C1>/100</color></size>";
        }

        private void Update()
        {
            if (health == null) return;
            // La vida se desliza hasta el valor nuevo; su color sigue a lo que se ve.
            shown = Mathf.MoveTowards(shown, target, FillSpeed * Time.deltaTime);
            fill.anchorMax = new Vector2(shown, 1f);
            fillImage.color = ColorFor(shown);
            hitFlash.color = new Color(1f, 1f, 1f, flash * .45f);
            // Sacudida de la tarjeta con el golpe.
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime);
            float jolt = shake / ShakeSeconds * ShakePixels;
            cardFrame.anchoredPosition = cardHome + new Vector2(Mathf.Sin(Time.time * 70f), Mathf.Cos(Time.time * 53f) * .5f) * jolt;
            // Latido del corazón: 1 por segundo con la vida llena, hasta 3 con muy poca.
            float rate = Mathf.Lerp(3f, 1f, shown), beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * rate * Mathf.PI * 2f)), 6f);
            heart.rectTransform.localScale = Vector3.one * (1f + beat * Mathf.Lerp(.28f, .1f, shown));
            // La franja de lo perdido espera un momento y baja hasta la vida actual.
            trailWait -= Time.deltaTime;
            if (trailWait <= 0f) trailValue = Mathf.MoveTowards(trailValue, shown, TrailSpeed * Time.deltaTime);
            trail.anchorMax = new Vector2(trailValue, 1f);
            // Destello al recibir daño y latido con poca vida.
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime / FlashSeconds);
            float pulse = health.State == LifeState.Alive && shown <= LowHealth ? .18f + .12f * Mathf.Sin(Time.time * 6f) : 0f;
            vignette.color = new Color(Hurt.r, Hurt.g, Hurt.b, Mathf.Max(flash * .55f, pulse));

            int seconds = Mathf.CeilToInt(health.SecondsLeft);
            // El arresto lo anuncia ArrestScreen.
            status.text = health.State == LifeState.Downed ? "DERRIBADO — te levantas en " + seconds + " s" : "";
        }
    }
}
