using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Alarma.UI.Map;
using Alarma.UI.Pause;
using Alarma.Core.Settings;

namespace Alarma.UI.MainMenu
{
    // Menú de inicio sobre la ciudad: título, Jugar, Jugar online, Opciones y Salir, en una columna a la izquierda para
    // que el fondo animado (MenuFlyover) se vea. «Jugar online» abre crear sala o unirse con código; la conexión la hará
    // quien escuche HostRequested / JoinRequested. Solo muestra y avisa: no sabe de cámaras, controles ni red.
    public sealed class MainMenuScreen : MonoBehaviour
    {
        private const float Column = 560f, FadeSeconds = .7f;
        [SerializeField] private string subtitle = "Villa Alarma · atracos en banda";
        private RectTransform root, main, online;
        private CanvasGroup group;
        private InputField codeField;
        [SerializeField] private DifficultySelection difficulty;
        private Text onlineMessage, difficultyButton, difficultyText;
        private float openedAt;

        public event Action<bool> Toggled;
        public event Action PlayRequested, OptionsRequested, QuitRequested, HostRequested, TutorialRequested;
        public event Action<string> JoinRequested;
        public bool IsOpen => root != null && root.gameObject.activeSelf;

        private void Awake()
        {
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            Build();
            root.gameObject.SetActive(false);
        }

        public void Open()
        {
            if (IsOpen) return;
            root.gameObject.SetActive(true);
            Show(main);
            openedAt = Time.unscaledTime;
            group.alpha = 0f;
            Toggled?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            root.gameObject.SetActive(false);
            Toggled?.Invoke(false);
        }

        // Botón de dificultad: cambia de nivel con cada clic y explica qué cambia.
        public void UseDifficulty(DifficultySelection selection) => difficulty = selection;

        private void OnEnable() { if (difficulty != null) difficulty.Changed += OnDifficulty; }
        private void OnDisable() { if (difficulty != null) difficulty.Changed -= OnDifficulty; }

        private void OnDifficulty(DifficultyLevel level)
        {
            if (difficultyButton == null) return;
            difficultyButton.transform.parent.gameObject.SetActive(level != null);
            difficultyText.gameObject.SetActive(level != null);
            if (level == null) return;
            difficultyButton.text = "Dificultad: " + level.DisplayName + "  ›";
            difficultyText.text = level.Description;
        }

        // Respuesta de la parte online (por ahora, que todavía no está disponible).
        public void ShowOnlineMessage(string message) { if (onlineMessage != null) onlineMessage.text = message; }

        private void Update()
        {
            if (IsOpen && group.alpha < 1f) group.alpha = Mathf.Clamp01((Time.unscaledTime - openedAt) / FadeSeconds);
        }

        private void Build()
        {
            var canvas = MapUi.Canvas("Menú de inicio", transform, 60, MapUi.ScreenScale);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            root = MapUi.Place(MapUi.Rect("Menú", canvas.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            group = root.gameObject.AddComponent<CanvasGroup>();
            // Franja oscura a la izquierda para leer los botones sin tapar el fondo.
            var side = MapUi.Panel("Franja", root, new Color(.03f, .04f, .06f, .9f));
            side.raycastTarget = true;
            MapUi.Place(side.rectTransform, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(Column, 0));
            var edge = MapUi.Panel("Borde", root, MenuUi.Accent);
            MapUi.Place(edge.rectTransform, Vector2.zero, new Vector2(0, 1), new Vector2(Column, 0), new Vector2(Column + 4, 0));
            var title = MapUi.Label("Título", side.rectTransform, "ALARMA", 104, MenuUi.Accent, TextAnchor.LowerLeft);
            title.fontStyle = FontStyle.Bold;
            MapUi.Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(64, -250), new Vector2(-32, -110));
            var sub = MapUi.Label("Subtítulo", side.rectTransform, subtitle, 24, MapUi.Paper, TextAnchor.UpperLeft);
            MapUi.Place(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(68, -296), new Vector2(-32, -256));

            main = Page(side.rectTransform, "Inicio");
            MenuUi.Button(main, "Jugar", 340, () => PlayRequested?.Invoke());
            MenuUi.Button(main, "Cómo jugar (tutorial)", 340 + MenuUi.Row, () => TutorialRequested?.Invoke());
            MenuUi.Button(main, "", 340 + MenuUi.Row * 2, () => difficulty?.Cycle(), out difficultyButton);
            MenuUi.Button(main, "Jugar online", 340 + MenuUi.Row * 3, () => { ShowOnlineMessage(""); Show(online); });
            MenuUi.Button(main, "Opciones", 340 + MenuUi.Row * 4, () => OptionsRequested?.Invoke());
            MenuUi.Button(main, "Salir", 340 + MenuUi.Row * 5, () => QuitRequested?.Invoke());
            difficultyText = MapUi.Label("Dificultad", MenuUi.RowAt(main, "Explicación de la dificultad", 340 + MenuUi.Row * 6 + 6, 96), "", 19, MapUi.Muted, TextAnchor.UpperLeft);
            MapUi.Place(difficultyText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            difficultyText.horizontalOverflow = HorizontalWrapMode.Wrap;
            OnDifficulty(difficulty != null ? difficulty.Current : null);

            online = Page(side.rectTransform, "Online");
            var heading = MapUi.Label("Encabezado", MenuUi.RowAt(online, "Encabezado", 330, 50), "JUGAR ONLINE", 34, MenuUi.Accent, TextAnchor.MiddleLeft);
            MapUi.Place(heading.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            MenuUi.Button(online, "Crear sala", 400, () => HostRequested?.Invoke());
            codeField = CodeField(MenuUi.RowAt(online, "Código", 400 + MenuUi.Row));
            MenuUi.Button(online, "Unirse con código", 400 + MenuUi.Row * 2, Join);
            onlineMessage = MapUi.Label("Aviso", MenuUi.RowAt(online, "Aviso", 400 + MenuUi.Row * 3, 70), "", 21, new Color32(255, 160, 131, 255), TextAnchor.UpperLeft);
            MapUi.Place(onlineMessage.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            onlineMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            MenuUi.Button(online, "Volver", 400 + MenuUi.Row * 4 + 20, () => Show(main));
        }

        private void Join()
        {
            if (JoinCode.TryNormalize(codeField.text, out var code)) { codeField.text = code; JoinRequested?.Invoke(code); }
            else ShowOnlineMessage($"El código tiene {JoinCode.Length} letras o números.");
        }

        private static RectTransform Page(RectTransform parent, string name)
            => MapUi.Place(MapUi.Rect("Página " + name, parent), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        private void Show(RectTransform page)
        {
            main.gameObject.SetActive(page == main);
            online.gameObject.SetActive(page == online);
        }

        // Casilla para escribir el código de la sala.
        private static InputField CodeField(RectTransform row)
        {
            var back = row.gameObject.AddComponent<Image>();
            back.color = new Color(.06f, .07f, .09f);
            var field = row.gameObject.AddComponent<InputField>();
            field.targetGraphic = back;
            field.characterLimit = JoinCode.Length;
            var text = MapUi.Label("Texto", row, "", 30, Color.white, TextAnchor.MiddleCenter);
            MapUi.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-16, 0));
            text.supportRichText = false;
            var hint = MapUi.Label("Indicación", row, "Código de la sala", 26, MapUi.Muted, TextAnchor.MiddleCenter);
            MapUi.Place(hint.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-16, 0));
            hint.fontStyle = FontStyle.Italic;
            field.textComponent = text;
            field.placeholder = hint;
            return field;
        }
    }
}
