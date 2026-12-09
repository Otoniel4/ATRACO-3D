using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Avisos de la partida como tarjetas arriba a la derecha (estilo de los avisos de un juego de mundo abierto): franja
    // de color, título corto y mensaje. Entran deslizándose, se apilan (la más nueva arriba), duran unos segundos y se
    // desvanecen. Un aviso con la misma clave reemplaza al anterior (la cuenta regresiva de la policía no se repite).
    // Solo dibuja: quién avisa y por qué lo deciden las vistas que escuchan los canales (CrimeAlertView, PoliceAlertView).
    public sealed class NotificationFeed : MonoBehaviour
    {
        private const float Width = 400f, Height = 76f, Gap = 8f, Margin = 28f, SlideSeconds = .25f, FadeSeconds = .5f;
        private const int MaxCards = 4;

        private sealed class Card
        {
            public string Key;
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Stripe;
            public Text Title, Body;
            public float Born, Until, Y, Size;
        }

        private readonly List<Card> cards = new List<Card>();
        private readonly Stack<Card> spare = new Stack<Card>();
        private Transform layer;

        private void Awake() => layer = MapUi.Canvas("Avisos", transform, 38).transform;

        // Muestra un aviso. «key» vacío: siempre una tarjeta nueva.
        public void Post(string key, string title, string body, Color tint, float seconds)
        {
            var card = string.IsNullOrEmpty(key) ? null : cards.Find(c => c.Key == key);
            if (card == null)
            {
                card = spare.Count > 0 ? spare.Pop() : Build();
                card.Key = key;
                card.Born = Time.unscaledTime;
                card.Y = 0f;
                card.Root.gameObject.SetActive(true);
                cards.Insert(0, card);
                while (cards.Count > MaxCards) Recycle(cards[cards.Count - 1]);
            }
            card.Title.text = title.ToUpperInvariant();
            InlineKeys.Write(card.Body, body); // [X], [Esc]...: teclas como botones
            // Crece con el mensaje: dos líneas ya no tapan el título.
            var settings = card.Body.GetGenerationSettings(new Vector2(Width - 34f, 0f));
            float lines = card.Body.cachedTextGeneratorForLayout.GetPreferredHeight(card.Body.text, settings) / card.Body.pixelsPerUnit;
            card.Size = Mathf.Max(Height, 40f + lines + 10f);
            card.Root.sizeDelta = new Vector2(Width, card.Size);
            card.Stripe.color = tint;
            card.Title.color = tint;
            card.Until = Time.unscaledTime + seconds;
        }

        private Card Build()
        {
            var root = MapUi.Rect("Aviso", layer);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one;
            root.sizeDelta = new Vector2(Width, Height);
            var card = new Card { Root = root, Group = root.gameObject.AddComponent<CanvasGroup>() };
            card.Group.blocksRaycasts = card.Group.interactable = false;
            var back = MapUi.Panel("Fondo", root, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .9f));
            MapUi.Place(back.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var edge = MapUi.Panel("Borde", root, new Color(MapUi.Border.r, MapUi.Border.g, MapUi.Border.b, .8f));
            MapUi.Place(edge.rectTransform, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 2));
            card.Stripe = MapUi.Panel("Franja", root, Color.white);
            MapUi.Place(card.Stripe.rectTransform, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(6, 0));
            card.Title = MapUi.Label("Título", root, "", 17, Color.white, TextAnchor.UpperLeft);
            card.Title.fontStyle = FontStyle.Bold;
            MapUi.Place(card.Title.rectTransform, Vector2.zero, Vector2.one, new Vector2(20, 10), new Vector2(-14, -10));
            card.Body = MapUi.Label("Mensaje", root, "", 21, MapUi.Paper, TextAnchor.LowerLeft);
            card.Body.horizontalOverflow = HorizontalWrapMode.Wrap;
            MapUi.Place(card.Body.rectTransform, Vector2.zero, Vector2.one, new Vector2(20, 10), new Vector2(-14, -10));
            return card;
        }

        private void Recycle(Card card)
        {
            cards.Remove(card);
            card.Root.gameObject.SetActive(false);
            spare.Push(card);
        }

        private void Update()
        {
            float now = Time.unscaledTime, step = Mathf.Clamp01(Time.unscaledDeltaTime * 12f);
            for (int i = cards.Count - 1; i >= 0; i--)
                if (now >= cards[i].Until) Recycle(cards[i]);
            float top = 0f;
            for (int i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                // Las de abajo se corren con suavidad cuando llega una nueva o se va otra.
                card.Y = Mathf.Lerp(card.Y, top, card.Born == now ? 1f : step);
                top += card.Size + Gap;
                float slide = 1f - Mathf.SmoothStep(0f, 1f, (now - card.Born) / SlideSeconds);
                card.Root.anchoredPosition = new Vector2(-Margin + slide * (Width + Margin), -HudLayout.FeedTop - card.Y); // bajo dinero y vida
                card.Group.alpha = Mathf.Clamp01((card.Until - now) / FadeSeconds) * (1f - slide * .6f);
            }
        }
    }
}
