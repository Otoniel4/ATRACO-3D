using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Alarma.Core.Settings;
using Alarma.UI.Map;
using Alarma.UI.Hud;

namespace Alarma.UI.Pause
{
    // Menú de ESC: continuar, opciones, controles y salir. No congela el juego (será online): solo cubre la pantalla.
    // Quien lo abre decide qué hacer con los controles y el cursor a través del evento Toggled.
    public sealed class PauseMenuScreen : MonoBehaviour
    {
        private const float CardHeight = 640f;
        private static readonly (string key, string action)[] Controls =
        {
            ("[W] [A] [S] [D]", "Moverse"), ("[Shift]", "Correr"), ("[Ratón]", "Mirar alrededor"), ("[E]", "Usar, abrir y robar"), ("[Clic izq.] sin equipo", "Golpe (combo) · [Clic der.] guardia"), ("[X]", "Rendirse"), ("[Tab]", "Inventario"), ("[M]", "Mapa de la ciudad"), ("[Esc]", "Este menú")
        };

        [SerializeField] private GameSettings settings;
        [SerializeField] private string artCredit;
        private RectTransform root, main, options, controls, characters, restart;
        private Slider volume, sensitivity;
        private Text fullscreen, quality;

        public event Action<bool> Toggled;
        public event Action QuitRequested;
        // «Nueva partida» confirmada: quien escucha borra el guardado de la banda y recarga.
        public event Action NewGameRequested;
        private bool optionsOnly;
        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public void Configure(GameSettings gameSettings, string credit = null)
        {
            settings = gameSettings;
            artCredit = credit;
        }

        private void Awake()
        {
            EnsureEventSystem();
            Build();
            root.gameObject.SetActive(false);
        }

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        // Solo la página de opciones (desde el menú de inicio): «Volver» cierra en vez de ir a la pausa.
        public void OpenOptions()
        {
            Open();
            optionsOnly = true;
            Refresh();
            Show(options);
        }

        public void Open()
        {
            if (IsOpen) return;
            optionsOnly = false;
            root.gameObject.SetActive(true);
            Show(main);
            Toggled?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            root.gameObject.SetActive(false);
            Toggled?.Invoke(false);
        }

        public void AddCharacterPage(string[] labels, Predicate<int> isAvailable, Action<int> select)
        {
            if (characters != null) return;
            int row = 0;
            for (int i = 0; i < labels.Length; i++)
            {
                if (!isAvailable(i)) continue;
                characters ??= Page((RectTransform)main.parent, "PERSONAJES");
                int role = i;
                MenuUi.Button(characters, labels[role], 120 + MenuUi.Row * row++, () =>
                {
                    select(role);
                    Close();
                }, out var text);
                InlineKeys.Write(text, labels[role]); // «[F1] Ladrón»: la tecla como botón
            }

            if (characters == null) return;
            characters.gameObject.SetActive(false);
            MenuUi.Button(characters, "Volver", CardHeight - 100, () => Show(main));
            MenuUi.Button(main, "Personajes", 120 + MenuUi.Row * 3, () => Show(characters));
        }

        // Los botones y barras necesitan un EventSystem con el módulo del Input System.
        private void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.transform.SetParent(transform, false);
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void Build()
        {
            var canvas = MapUi.Canvas("Menú de pausa", transform, 50, MapUi.ScreenScale);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var shade = MapUi.Panel("Fondo", canvas.transform, new Color(0, 0, 0, .55f));
            shade.raycastTarget = true; // el juego de detrás no recibe clics
            root = MapUi.Place(shade.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var card = MapUi.Panel("Tarjeta", root, MenuUi.Card).rectTransform;
            MapUi.Place(card, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-330, -CardHeight / 2), new Vector2(330, CardHeight / 2));
            var accent = MapUi.Panel("Franja", card, MenuUi.Accent).rectTransform;
            MapUi.Place(accent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -6), Vector2.zero);
            main = Page(card, "PAUSA");
            MenuUi.Button(main, "Continuar", 120, Close);
            MenuUi.Button(main, "Opciones", 120 + MenuUi.Row, () => { Refresh(); Show(options); });
            MenuUi.Button(main, "Controles", 120 + MenuUi.Row * 2, () => Show(controls));
            MenuUi.Button(main, "Salir del juego", 120 + MenuUi.Row * 4, () => QuitRequested?.Invoke());
            MenuUi.Button(main, "Nueva partida", 120 + MenuUi.Row * 5, () => Show(restart));
            if (!string.IsNullOrEmpty(artCredit))
            {
                var row = MenuUi.RowAt(main, "Crédito de arte", CardHeight - 62f, 32f);
                var credit = MapUi.Label("Crédito", row, artCredit, 19, Color.white, TextAnchor.MiddleCenter);
                MapUi.Place(credit.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }
            options = Page(card, "OPCIONES");
            volume = MenuUi.Slider(options, "Volumen", 120, 0f, 1f, v => settings.SetVolume(v), v => Mathf.RoundToInt(v * 100) + " %");
            sensitivity = MenuUi.Slider(options, "Sensibilidad", 120 + MenuUi.Row, GameSettings.MinSensitivity, GameSettings.MaxSensitivity, v => settings.SetMouseSensitivity(v), v => v.ToString("0.0") + "×");
            MenuUi.Button(options, "", 120 + MenuUi.Row * 2, () => { settings.SetFullscreen(!settings.Fullscreen); Refresh(); }, out fullscreen);
            MenuUi.Button(options, "", 120 + MenuUi.Row * 3, () => { settings.SetQuality(settings.Quality + 1); Refresh(); }, out quality);
            MenuUi.Button(options, "Volver", CardHeight - 100, () => { if (optionsOnly) Close(); else Show(main); });
            controls = Page(card, "CONTROLES");
            for (int i = 0; i < Controls.Length; i++)
            {
                var row = MenuUi.RowAt(controls, "Control " + Controls[i].key, 110 + i * 46, 42);
                var key = MapUi.Label("Tecla", row, "", 24, MenuUi.Accent, TextAnchor.MiddleLeft);
                InlineKeys.Write(key, Controls[i].key); // como botones de teclado
                MapUi.Place(key.rectTransform, Vector2.zero, new Vector2(.4f, 1), new Vector2(8f, 0f), Vector2.zero);
                MapUi.Place(MapUi.Label("Acción", row, Controls[i].action, 24, Color.white, TextAnchor.MiddleLeft).rectTransform, new Vector2(.4f, 0), Vector2.one, Vector2.zero, Vector2.zero);
            }
            MenuUi.Button(controls, "Volver", CardHeight - 100, () => Show(main));
            restart = Page(card, "NUEVA PARTIDA");
            var warning = MapUi.Label("Aviso", MenuUi.RowAt(restart, "Aviso", 130, 110), "Se borran el dinero de la banda,\nel equipo comprado y lo desbloqueado.", 26, Color.white, TextAnchor.MiddleCenter);
            MapUi.Place(warning.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            MenuUi.Button(restart, "Sí, empezar de cero", 120 + MenuUi.Row * 3, () => { Close(); NewGameRequested?.Invoke(); });
            MenuUi.Button(restart, "Volver", CardHeight - 100, () => Show(main));
        }

        private static RectTransform Page(RectTransform card, string title)
        {
            var page = MapUi.Place(MapUi.Rect("Página " + title, card), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var label = MapUi.Label("Título", page, title, 44, MenuUi.Accent, TextAnchor.MiddleCenter);
            MapUi.Place(label.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -96), new Vector2(0, -26));
            return page;
        }

        private void Show(RectTransform page)
        {
            main.gameObject.SetActive(page == main);
            options.gameObject.SetActive(page == options);
            controls.gameObject.SetActive(page == controls);
            if (characters != null) characters.gameObject.SetActive(page == characters);
            restart.gameObject.SetActive(page == restart);
        }

        private void Refresh()
        {
            settings.EnsureLoaded();
            // Se fuerza el aviso para que el número junto a cada barra siempre se vea.
            volume.SetValueWithoutNotify(settings.Volume); volume.onValueChanged.Invoke(settings.Volume);
            sensitivity.SetValueWithoutNotify(settings.MouseSensitivity); sensitivity.onValueChanged.Invoke(settings.MouseSensitivity);
            fullscreen.text = "Pantalla completa: " + (settings.Fullscreen ? "sí" : "no");
            quality.text = "Calidad: " + QualitySettings.names[settings.Quality];
        }
    }
}
