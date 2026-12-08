using Alarma.UI.Map;
using UnityEngine;
using UnityEngine.UI;

namespace Alarma.UI.Hud
{
    // Tecla E sobre un objeto: el texto de lo que se puede hacer y, en acciones largas, un aro alrededor de la tecla que
    // se llena mientras se mantiene. Apagada (gris) cuando todavía no se puede (por ejemplo, «La cajera te ve»).
    public sealed class InteractionPrompt
    {
        private readonly RectTransform root, canvasRect;
        private readonly DoorKeyCircle circle;
        private readonly Text key, label;
        private readonly CanvasGroup group;

        public InteractionPrompt(Transform parent)
        {
            var canvas = MapUi.Canvas("Tecla de objeto", parent, 37);
            canvasRect = (RectTransform)canvas.transform;
            root = MapUi.Rect("Tecla E", canvas.transform);
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.sizeDelta = new Vector2(54f, 54f);
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            circle = new DoorKeyCircle(root);
            circle.Animate(1f, -1f);
            key = MapUi.Label("Letra", root, "E", 25, MapUi.Paper, TextAnchor.MiddleCenter);
            key.fontStyle = FontStyle.Bold;
            MapUi.Place(key.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, 1), new Vector2(0, 1));
            label = MapUi.Label("Texto", root, "", 19, MapUi.Paper, TextAnchor.MiddleLeft);
            MapUi.Place(label.rectTransform, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(10, -14), new Vector2(420, 14));
            Hide();
        }

        public void Show(Camera camera, Vector3 worldPoint, string text, bool ready, float progress)
        {
            if (camera == null || string.IsNullOrEmpty(text)) { Hide(); return; }
            Vector3 screen = camera.WorldToScreenPoint(worldPoint);
            if (screen.z <= camera.nearClipPlane
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local)) { Hide(); return; }
            root.gameObject.SetActive(true);
            root.anchoredPosition = local;
            label.text = text;
            group.alpha = ready ? 1f : .65f;
            key.color = ready ? MapUi.Paper : MapUi.Muted;
            circle.ShowProgress(progress);
        }

        public void Hide() => root.gameObject.SetActive(false);
    }
}
