using Alarma.UI.Map;
using UnityEngine;

namespace Alarma.UI.Hud
{
    public sealed class DoorKeyPrompt
    {
        private const float PressSeconds = .28f;
        private readonly RectTransform key;
        private readonly RectTransform canvasRect;
        private readonly CanvasGroup opacity;
        private readonly DoorKeyCircle circle;
        private float visibility, reveal, pressTime;
        private Vector3? lastWorldPoint;

        public DoorKeyPrompt(Transform parent)
        {
            var canvas = MapUi.Canvas("Tecla de acceso", parent, 36);
            canvasRect = (RectTransform)canvas.transform;
            key = MapUi.Rect("Tecla E", canvas.transform);
            key.anchorMin = key.anchorMax = new Vector2(.5f, .5f);
            key.sizeDelta = new Vector2(54f, 54f);
            opacity = key.gameObject.AddComponent<CanvasGroup>();
            opacity.blocksRaycasts = false;
            opacity.interactable = false;
            circle = new DoorKeyCircle(key);
            var label = MapUi.Label("Letra", key, "E", 25, MapUi.Paper, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            MapUi.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, 1), new Vector2(0, 1));
            Hide();
        }

        public void Show(Camera camera, Vector3? worldPoint, bool pressed, float deltaTime)
        {
            bool available = worldPoint.HasValue;
            if (available) lastWorldPoint = worldPoint;
            if (camera == null || !lastWorldPoint.HasValue) { Hide(); return; }
            Vector3 screen = camera.WorldToScreenPoint(lastWorldPoint.Value);
            if (screen.z <= camera.nearClipPlane || !camera.pixelRect.Contains(new Vector2(screen.x, screen.y))
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local))
            {
                Hide();
                return;
            }
            key.anchoredPosition = local;
            if (available && pressed) pressTime = PressSeconds;
            visibility = Mathf.MoveTowards(visibility, available || pressTime > 0f ? 1f : 0f, deltaTime * 10f);
            if (visibility <= 0f) { Hide(); return; }
            reveal = Mathf.MoveTowards(reveal, 1f, deltaTime / .24f);
            key.gameObject.SetActive(true);
            opacity.alpha = Mathf.SmoothStep(0f, 1f, visibility);
            float progress = pressTime > 0f ? 1f - pressTime / PressSeconds : -1f;
            circle.Animate(Mathf.SmoothStep(0f, 1f, reveal), progress);
            float scale = Mathf.Lerp(.84f, 1f, visibility) - .10f * (pressTime / PressSeconds);
            key.localScale = Vector3.one * scale;
            pressTime = Mathf.Max(0f, pressTime - deltaTime);
        }

        public void Hide()
        {
            visibility = reveal = pressTime = opacity.alpha = 0f;
            lastWorldPoint = null;
            key.gameObject.SetActive(false);
        }
    }
}
