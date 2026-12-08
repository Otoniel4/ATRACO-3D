using Alarma.Economy;
using Alarma.UI.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Hud
{
    // Dinero de la banda (lo ya vendido al reducidor) bajo el indicador de la policía (HudLayout). Solo escucha a la cuenta.
    public sealed class BandMoneyView : MonoBehaviour
    {
        [SerializeField] private BandEconomy band;
        private Text label;

        public void Configure(BandEconomy economy) => band = economy;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Banda", transform, 34);
            var corner = Vector2.one;
            label = MapUi.Label("Banda", canvas.transform, "", 22, MapUi.Paper, TextAnchor.MiddleRight);
            label.fontStyle = FontStyle.Bold;
            label.supportRichText = true;
            label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .8f);
            MapUi.Place(label.rectTransform, corner, corner, new Vector2(-HudLayout.Right - HudLayout.Width, HudLayout.BandBottom),
                new Vector2(-HudLayout.Right, HudLayout.BandTop));
        }

        // La cuenta nace en el Awake de BandEconomy; por eso la suscripción va en Start.
        private void Start()
        {
            if (band == null || band.Account == null) { label.text = ""; return; }
            band.Account.Changed += Show;
            Show(band.Account.Balance);
        }

        private void OnDestroy() { if (band != null && band.Account != null) band.Account.Changed -= Show; }

        public void SetVisible(bool visible) => label.gameObject.SetActive(visible);

        private void Show(int balance) => label.text = "<color=#A3B7C1>BANDA</color>  $" + balance.ToString("N0");
    }
}
