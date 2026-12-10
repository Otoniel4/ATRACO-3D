using Alarma.Core.Settings;
using Alarma.Economy;
using Alarma.UI.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Hud
{
    // Dinero de la banda (lo ya cobrado en la guarida) y su notoriedad, bajo el indicador de la policía (HudLayout).
    // Solo escucha a la cuenta y a la notoriedad.
    public sealed class BandMoneyView : MonoBehaviour
    {
        [SerializeField] private BandEconomy band;
        [SerializeField] private Notoriety notoriety;
        private Text label;
        private Image chip;

        public void Configure(BandEconomy economy, Notoriety bandNotoriety = null) { band = economy; notoriety = bandNotoriety; }

        private void Awake()
        {
            var canvas = MapUi.Canvas("Banda", transform, 34);
            var corner = Vector2.one;
            // Fondo translúcido: sobre el cielo claro el texto suelto no se leía.
            chip = MapUi.Panel("Fondo", canvas.transform, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .72f));
            MapUi.Place(chip.rectTransform, corner, corner, new Vector2(-HudLayout.Right - HudLayout.Width, HudLayout.BandBottom - 4f),
                new Vector2(-HudLayout.Right, HudLayout.BandTop + 2f));
            label = MapUi.Label("Banda", chip.transform, "", 20, MapUi.Paper, TextAnchor.MiddleRight);
            label.fontStyle = FontStyle.Bold;
            label.supportRichText = true;
            MapUi.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-14f, 0f));
        }

        // La cuenta nace en el Awake de BandEconomy; por eso la suscripción va en Start.
        private void Start()
        {
            if (band == null || band.Account == null) { label.text = ""; return; }
            band.Account.Changed += Show;
            if (notoriety != null) notoriety.LevelChanged += OnLevel;
            Show(band.Account.Balance);
        }

        private void OnDestroy()
        {
            if (band != null && band.Account != null) band.Account.Changed -= Show;
            if (notoriety != null) notoriety.LevelChanged -= OnLevel;
        }

        private void OnLevel(int level) { if (band != null && band.Account != null) Show(band.Account.Balance); }

        public void SetVisible(bool visible) => chip.gameObject.SetActive(visible);

        private void Show(int balance)
        {
            string money = "<color=#A3B7C1>BANDA</color>  $" + balance.ToString("N0");
            if (notoriety == null) { label.text = money; return; }
            label.text = "<color=#A3B7C1>NOTORIEDAD</color> <color=#F2C14E>" + notoriety.Level + "/" + Notoriety.MaxLevel + "</color>    " + money;
        }
    }
}
