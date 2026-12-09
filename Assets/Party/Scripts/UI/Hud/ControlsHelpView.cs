using UnityEngine;
using UnityEngine.UI;
using Alarma.UI.Map;

namespace Alarma.UI.Hud
{
    // Tarjeta de controles (H): todas las teclas del juego y en qué consiste, en dos columnas. Se abre y cierra con H
    // sin pausar. La lista vive aquí porque es texto de la interfaz; las teclas las lee ReviewInput.
    public sealed class ControlsHelpView : MonoBehaviour
    {
        private static readonly (string key, string what)[] OnFoot =
        {
            ("[W] [A] [S] [D]", "Caminar"), ("[Shift]", "Correr"), ("[Ratón]", "Mirar"), ("[C]", "Agacharse (te ven menos)"),
            ("[E]", "Usar / abrir / robar (mantener)"), ("[1] a [5]", "Sacar o guardar equipo"), ("[Rueda]", "Cambiar de equipo"),
            ("[Clic der.]", "Apuntar (intimida) · sin nada en la mano: guardia"), ("[Clic izq.]", "Disparar o usar · sin nada en la mano: golpe (combo)"), ("[R]", "Recargar"), ("[G]", "Lanzar la bolsa de botín"), ("[X]", "Rendirse ante la policía"),
        };
        private static readonly (string key, string what)[] Other =
        {
            ("[Tab]", "Inventario (arrastra objetos)"), ("[M]", "Mapa (clic en un lugar: viajar)"), ("[Esc]", "Pausa y opciones"), ("[H]", "Esta ayuda"),
            ("[E] junto a un auto", "Robarlo o subir"), ("[W] / [S]", "Acelerar / frenar"), ("[A] / [D]", "Girar"), ("[Espacio]", "Freno de mano"),
            ("[E] al volante", "Bajarse"),
        };
        private const string Goal = "Roba locales con tu banda, escapa de la policía y lleva el botín a tu guarida: ahí se cobra. Si te arrestan antes, lo pierdes. " +
                                    "Con el dinero compra mejores herramientas en el tablero EL GOLPE de la guarida.";
        private GameObject root;

        public bool IsOpen => root != null && root.activeSelf;

        private void Awake()
        {
            var canvas = MapUi.Canvas("Controles", transform, 55, MapUi.ScreenScale);
            var card = MapUi.Place(MapUi.Rect("Tarjeta", canvas.transform), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-560, -330), new Vector2(560, 330));
            root = card.gameObject;
            var back = MapUi.Panel("Fondo", card, new Color(MapUi.Ink.r, MapUi.Ink.g, MapUi.Ink.b, .96f));
            MapUi.Place(back.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var accent = MapUi.Panel("Acento", card, MapUi.Accent);
            MapUi.Place(accent.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(0, -6), Vector2.zero);
            var title = MapUi.Label("Título", card, "CONTROLES", 36, MapUi.Accent, TextAnchor.UpperLeft);
            title.fontStyle = FontStyle.Bold;
            MapUi.Place(title.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(36, -64), new Vector2(-36, -18));
            var close = MapUi.Label("Cerrar", card, "", 17, MapUi.Muted, TextAnchor.UpperRight);
            InlineKeys.Write(close, "[H] Cerrar");
            MapUi.Place(close.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(36, -54), new Vector2(-36, -24));
            var goal = MapUi.Label("Objetivo", card, Goal, 19, MapUi.Paper, TextAnchor.UpperLeft);
            goal.horizontalOverflow = HorizontalWrapMode.Wrap;
            MapUi.Place(goal.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(36, -128), new Vector2(-36, -72));
            Column(card, "A PIE", OnFoot, 36);
            Column(card, "MENÚS Y AUTOS", Other, 580);
            root.SetActive(false);
        }

        private static void Column(RectTransform card, string heading, (string key, string what)[] rows, float x)
        {
            var label = MapUi.Label(heading, card, heading, 17, MapUi.Accent, TextAnchor.UpperLeft);
            MapUi.Place(label.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -166), new Vector2(x + 500, -142));
            for (int i = 0; i < rows.Length; i++)
            {
                float y = -176 - i * 36;
                var keys = MapUi.Place(MapUi.Rect("Teclas", card), new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y - 30), new Vector2(x + 190, y));
                KeyCaps.Row(keys, rows[i].key, 32f, MapUi.Muted);
                var what = MapUi.Label("Acción", card, rows[i].what, 19, new Color(.86f, .89f, .92f), TextAnchor.MiddleLeft);
                MapUi.Place(what.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x + 196, y - 30), new Vector2(x + 520, y));
            }
        }

        public void Toggle() { if (root != null) root.SetActive(!root.activeSelf); }
        public void Close() { if (root != null) root.SetActive(false); }
    }
}
