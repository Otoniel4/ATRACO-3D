using UnityEngine;
using UnityEngine.UI;
using Alarma.Core.Events;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Respuesta policial: un indicador fijo bajo la vida (HudLayout) con luces rojo y azul que parpadean como una sirena
    // y la cuenta regresiva mientras viene; «en la zona» al llegar, y se apaga al retirarse. Además, una tarjeta en el
    // panel de avisos en cada cambio. Solo escucha el canal: no conoce a la central ni a los agentes.
    public sealed class PoliceAlertView : MonoBehaviour
    {
        private const string Key = "policia";
        private static readonly Color Siren = new Color(.45f, .7f, 1f), Calm = new Color(.45f, .9f, .55f);
        private static readonly Color Red = new Color32(235, 64, 64, 255), Blue = new Color32(70, 140, 255, 255);
        [SerializeField] private PoliceResponseChannel response;
        [SerializeField] private NotificationFeed feed;
        [SerializeField] private PoliceSearchChannel search;
        private GameObject badge;
        private Image left, right;
        private Text label;

        public void Configure(PoliceResponseChannel channel, NotificationFeed notifications) { response = channel; feed = notifications; }
        public void UseSearch(PoliceSearchChannel zone) => search = zone;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Policía", transform, 34);
            var corner = Vector2.one;
            var back = MapUi.Panel("Indicador", canvas.transform, new Color(0f, 0f, 0f, .6f));
            badge = back.gameObject;
            MapUi.Place(back.rectTransform, corner, corner, new Vector2(-HudLayout.Right - HudLayout.Width, HudLayout.PoliceBottom),
                new Vector2(-HudLayout.Right, HudLayout.PoliceTop));
            left = MapUi.Panel("Luz roja", back.transform, Red);
            MapUi.Place(left.rectTransform, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(6, 0));
            right = MapUi.Panel("Luz azul", back.transform, Blue);
            MapUi.Place(right.rectTransform, new Vector2(1, 0), Vector2.one, new Vector2(-6, 0), Vector2.zero);
            label = MapUi.Label("Texto", back.transform, "", 16, MapUi.Paper, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            MapUi.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 0), new Vector2(-14, 0));
            badge.SetActive(false);
        }

        private void OnEnable() { if (response != null) response.Raised += OnResponse; if (search != null) search.Evaded += OnEvaded; }
        private void OnDisable() { if (response != null) response.Raised -= OnResponse; if (search != null) search.Evaded -= OnEvaded; }

        // Perdió a la policía: reemplaza el aviso de retirada (misma clave).
        private void OnEvaded()
        {
            badge.SetActive(false);
            feed?.Post(Key, "¡Perdiste a la policía!", "Ya no te buscan. Si llevas botín, llévalo a tu guarida para cobrarlo.", Calm, 6f);
        }

        private void Update()
        {
            if (!badge.activeSelf) return;
            bool on = Mathf.Repeat(Time.unscaledTime * 3f, 1f) < .5f;
            left.color = on ? Red : new Color(Red.r, Red.g, Red.b, .2f);
            right.color = on ? new Color(Blue.r, Blue.g, Blue.b, .2f) : Blue;
        }

        private void OnResponse(PoliceResponse state)
        {
            if (state.Phase == PoliceResponsePhase.Warning)
            {
                // El grito del agente: qué opciones hay (rendirse o huir) dichas en pantalla.
                feed?.Post("policia-alto", "¡Alto, policía!", "Guarda el arma y pulsa [X] para rendirte, o huye. Arrestado pierdes el botín.", Siren, 5f);
                return;
            }
            badge.SetActive(state.Phase != PoliceResponsePhase.Withdrawn);
            if (state.Phase == PoliceResponsePhase.OnTheWay)
            {
                label.text = state.SecondsToArrive > 0 ? "POLICÍA EN CAMINO · " + state.SecondsToArrive + " s" : "POLICÍA LLEGANDO";
                feed?.Post(Key, "Policía en camino",
                    state.SecondsToArrive > 0 ? "Llega en " + state.SecondsToArrive + " s. Míralos en el minimapa." : "Ya casi llega.", Siren, 2f);
            }
            else if (state.Phase == PoliceResponsePhase.OnScene)
            {
                label.text = "POLICÍA EN LA ZONA";
                feed?.Post(Key, "¡Llegó la policía!", "Te buscan armados: escóndete o huye.", Siren, 5f);
            }
            else feed?.Post(Key, "La policía se retiró", "Por ahora estás a salvo.", Calm, 5f);
        }
    }
}
