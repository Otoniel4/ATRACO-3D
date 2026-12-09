using Alarma.Heist.Loot;
using Alarma.UI.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Hud
{
    // Dinero en pantalla. Arriba a la derecha, siempre a la vista, lo que lleva la bolsa (HudLayout), con el signo en verde;
    // al sumar, el número sube contando. Al costado derecho, cada robo muestra «+$350» y el total robado durante unos
    // segundos, y se desvanece. Solo escucha a LootBag.
    public sealed class LootView : MonoBehaviour
    {
        private const float GainSeconds = 5f, FadeSeconds = .8f, CountSeconds = .6f;
        private static readonly Color Gain = new Color32(114, 214, 120, 255);
        [SerializeField] private LootBag bag;
        private Text value, caption, gain, total;
        private GameObject panel;
        private CanvasGroup gainGroup;
        private int last, robbed;
        private float gainUntil, counted, countFrom, countTo, countTime = 1f;

        public void Configure(LootBag lootBag) => bag = lootBag;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Botín", transform, 34);
            var corner = Vector2.one;
            var money = MapUi.Rect("Dinero", canvas.transform);
            panel = money.gameObject;
            MapUi.Place(money, corner, corner, new Vector2(-HudLayout.Right - HudLayout.Width, HudLayout.CaptionBottom),
                new Vector2(-HudLayout.Right, HudLayout.MoneyTop));
            value = MapUi.Label("Monto", money, "", 50, MapUi.Paper, TextAnchor.UpperRight);
            value.fontStyle = FontStyle.Bold;
            value.supportRichText = true;
            MapUi.Place(value.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            value.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .8f);
            caption = MapUi.Label("Detalle", money, "", 15, MapUi.Muted, TextAnchor.LowerRight);
            caption.fontStyle = FontStyle.Bold;
            MapUi.Place(caption.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Aviso de ganancia al costado derecho, como en los juegos de mundo abierto.
            var side = MapUi.Rect("Ganancia", canvas.transform);
            MapUi.Place(side, new Vector2(1, .62f), new Vector2(1, .62f), new Vector2(-420, -40), new Vector2(-34, 40));
            gainGroup = side.gameObject.AddComponent<CanvasGroup>();
            gainGroup.blocksRaycasts = gainGroup.interactable = false;
            gain = MapUi.Label("Monto", side, "", 44, Gain, TextAnchor.UpperRight);
            gain.fontStyle = FontStyle.Bold;
            MapUi.Place(gain.rectTransform, new Vector2(0, .5f), Vector2.one, Vector2.zero, Vector2.zero);
            total = MapUi.Label("Total", side, "", 20, MapUi.Paper, TextAnchor.LowerRight);
            MapUi.Place(total.rectTransform, Vector2.zero, new Vector2(1, .5f), Vector2.zero, Vector2.zero);
            gainGroup.alpha = 0f;
            Show(0);
            Write(0);
        }

        private void OnEnable() { if (bag != null) bag.Changed += Show; }
        private void OnDisable() { if (bag != null) bag.Changed -= Show; }
        private void Start() { if (bag != null) { last = bag.Value; Show(bag.Value); } }

        public void SetVisible(bool visible)
        {
            if (panel != null) panel.SetActive(visible);
            if (gainGroup != null) gainGroup.gameObject.SetActive(visible);
        }

        private void Show(int amount)
        {
            // El número cuenta desde lo que mostraba hasta el nuevo valor.
            countFrom = counted; countTo = amount; countTime = 0f;
            caption.text = bag != null && !bag.Owned ? (bag.Thrown ? "SIN BOLSA · RECÓGELA" : "SIN BOLSA · CÓMPRALA EN EL TABLERO") : amount > 0 ? "EN LA BOLSA · G LANZA" : "BOLSA VACÍA";
            // Solo cuenta como robo lo que sube y no viene de recoger una bolsa lanzada (eso ya se había robado).
            int added = amount - last;
            if (added > 0 && !bag.LastWasPickup)
            {
                robbed += added;
                gain.text = "+$" + added.ToString("N0");
                total.text = "Total robado: $" + robbed.ToString("N0");
                gainUntil = Time.unscaledTime + GainSeconds;
            }
            last = amount;
        }

        private void Update()
        {
            float left = gainUntil - Time.unscaledTime;
            gainGroup.alpha = left <= 0f ? 0f : Mathf.Clamp01(left / FadeSeconds);
            if (countTime >= 1f) return;
            countTime = Mathf.Min(1f, countTime + Time.unscaledDeltaTime / CountSeconds);
            Write(Mathf.Lerp(countFrom, countTo, Mathf.SmoothStep(0f, 1f, countTime)));
        }

        private void Write(float amount)
        {
            counted = amount;
            value.text = "<color=#72D678>$</color>" + Mathf.RoundToInt(amount).ToString("N0");
        }
    }
}
