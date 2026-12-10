using System;
using System.Threading.Tasks;
using Alarma.Core.Contracts;
using Alarma.UI.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Lobby
{
    // Menú de la escena Boot: Crear sala (muestra el código para compartir) o Unirse escribiendo el código. Dentro de
    // la sala muestra el código, cuántos hay y Salir. Solo conoce ISessionService: no sabe que hay Relay detrás.
    public sealed class SessionMenu : MonoBehaviour, ISessionClient
    {
        private const int MaxPlayers = 4;
        private const float Width = 460f, Side = 40f, ButtonHeight = 54f;
        private static readonly Color Back = new Color(.07f, .09f, .12f, .9f), Accent = new Color32(255, 196, 92, 255),
            ButtonColor = new Color(.2f, .24f, .3f, 1f), Light = new Color(.92f, .94f, .97f), Muted = new Color(.62f, .66f, .72f),
            Ink = new Color(.1f, .08f, .05f), Error = new Color32(255, 110, 96, 255);
        private ISessionService sessions;
        private RectTransform card;
        private GameObject outside, inside;
        private InputField codeField;
        private Text status, codeLabel, players;
        private bool busy;

        public void Bind(ISessionService sessionService)
        {
            if (sessions != null) sessions.Changed -= Refresh;
            sessions = sessionService;
            sessions.Changed += Refresh;
            Refresh();
        }

        private void Awake() => Build();

        private void OnDestroy() { if (sessions != null) sessions.Changed -= Refresh; }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            gameObject.AddComponent<GraphicRaycaster>();
            card = MapUi.Panel("Tarjeta", transform, Back).rectTransform;

            // Fuera de la sala: título, crear, separador, código y unirse; cada bloque con su propio espacio.
            outside = Group("Fuera");
            Line(outside.transform, "ALARMA", 40, Accent, 34, 82);
            Line(outside.transform, "Roba con tu banda: de 2 a 4 jugadores", 18, Muted, 88, 112);
            Button("Crear sala", outside.transform, 142, Accent, Ink, () => Run(() => sessions.CreateAsync(MaxPlayers)));
            Line(outside.transform, "— o únete con un código —", 16, Muted, 218, 240);
            codeField = Field(outside.transform, 252);
            Button("Unirse", outside.transform, 322, ButtonColor, Light, () => Run(() => sessions.JoinAsync(codeField.text)));

            // Dentro de la sala: el código grande para compartir, cuántos hay y salir.
            inside = Group("Dentro");
            Line(inside.transform, "CÓDIGO DE LA SALA", 16, Muted, 24, 46);
            codeLabel = Line(inside.transform, "", 44, Accent, 50, 104);
            players = Line(inside.transform, "", 18, Light, 110, 134);
            Button("Salir de la sala", inside.transform, 152, ButtonColor, Light, () => Run(() => sessions.LeaveAsync()));

            status = MapUi.Label("Estado", card, "", 16, Light, TextAnchor.MiddleCenter);
            MapUi.Place(status.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Side, 14), new Vector2(-Side, 40));
            Refresh();
        }

        private async void Run(Func<Task> action)
        {
            if (busy || sessions == null) return;
            busy = true;
            Show("Conectando…", Light);
            try { await action(); Show("", Light); }
            catch (Exception error) { Show("No se pudo: " + error.Message, Error); Debug.LogException(error); }
            finally { busy = false; Refresh(); }
        }

        private void Refresh()
        {
            if (outside == null) return;
            bool inSession = sessions != null && sessions.InSession;
            outside.SetActive(!inSession);
            inside.SetActive(inSession);
            // Dentro de la sala, la tarjeta sube y se achica para dejar ver a los jugadores.
            if (inSession) MapUi.Place(card, new Vector2(.5f, 1f), new Vector2(.5f, 1f), new Vector2(-Width / 2, -270), new Vector2(Width / 2, -24));
            else MapUi.Place(card, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-Width / 2, -235), new Vector2(Width / 2, 235));
            if (!inSession) return;
            codeLabel.text = sessions.Code;
            players.text = $"{sessions.PlayerCount} de {sessions.MaxPlayers} jugadores · compártelo con tu banda";
        }

        private void Show(string message, Color color) { status.text = message; status.color = color; }

        private GameObject Group(string name)
        {
            var r = MapUi.Rect(name, card);
            MapUi.Place(r, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return r.gameObject;
        }

        // Ocupa el ancho de la tarjeta (con margen) entre dos distancias medidas desde arriba.
        private static void Stretch(RectTransform r, float top, float bottom)
            => MapUi.Place(r, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Side, -bottom), new Vector2(-Side, -top));

        private static Text Line(Transform parent, string value, int size, Color color, float top, float bottom)
        {
            var text = MapUi.Label("Texto", parent, value, size, color, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform, top, bottom);
            return text;
        }

        private static void Button(string label, Transform parent, float top, Color fill, Color ink, Action onClick)
        {
            var image = MapUi.Panel(label, parent, fill);
            image.raycastTarget = true;
            Stretch(image.rectTransform, top, top + ButtonHeight);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
            var text = MapUi.Label("Texto", image.transform, label, 22, ink, TextAnchor.MiddleCenter);
            MapUi.Place(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            if (ink == Ink) text.GetComponent<Shadow>().enabled = false; // texto oscuro sobre botón claro: sin sombra
        }

        private static InputField Field(Transform parent, float top)
        {
            var image = MapUi.Panel("Campo de código", parent, new Color(.95f, .96f, .98f, 1f));
            image.raycastTarget = true;
            Stretch(image.rectTransform, top, top + ButtonHeight);
            var text = MapUi.Label("Texto", image.transform, "", 26, new Color(.1f, .12f, .15f), TextAnchor.MiddleCenter);
            MapUi.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-12, 0));
            text.GetComponent<Shadow>().enabled = false;
            var hint = MapUi.Label("Ayuda", image.transform, "Ej.: RKC7C8", 20, new Color(.55f, .58f, .62f), TextAnchor.MiddleCenter);
            MapUi.Place(hint.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            hint.GetComponent<Shadow>().enabled = false;
            var field = image.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = 12;
            return field;
        }
    }
}
