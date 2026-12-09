using System;
using UnityEngine;
using UnityEngine.UI;
using Alarma.UI.Map;

namespace Alarma.UI.MainMenu
{
    // Fondo animado del menú de inicio: mueve la cámara del juego por planos lentos de la ciudad (FlyoverTimeline),
    // con fundido a negro entre uno y otro. Mientras corre, apaga el control normal de la cámara; al parar lo devuelve.
    public sealed class MenuFlyover : MonoBehaviour
    {
        [SerializeField] private FlyoverShot[] shots = Array.Empty<FlyoverShot>();
        [SerializeField, Min(1f)] private float shotSeconds = 9f;
        [SerializeField, Min(0f)] private float fadeSeconds = 1.2f;
        [SerializeField, Tooltip("Control normal de la cámara, apagado durante el menú.")] private Behaviour gameplayCamera;
        private Image black;
        private float started;

        public bool Playing => enabled;

        public void Configure(FlyoverShot[] menuShots, Behaviour cameraControl)
        {
            shots = menuShots;
            gameplayCamera = cameraControl;
        }

        private void Awake()
        {
            var canvas = MapUi.Canvas("Fundido del menú", transform, 59, MapUi.ScreenScale);
            black = MapUi.Panel("Negro", canvas.transform, Color.black);
            MapUi.Place(black.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            black.raycastTarget = false;
            enabled = false;
            black.enabled = false;
        }

        public void Play()
        {
            if (shots.Length == 0) return;
            if (gameplayCamera != null) gameplayCamera.enabled = false;
            started = Time.unscaledTime;
            black.enabled = true;
            enabled = true;
            LateUpdate();
        }

        public void Stop()
        {
            enabled = false;
            if (black != null) black.enabled = false;
            if (gameplayCamera != null) gameplayCamera.enabled = true;
        }

        private void LateUpdate()
        {
            var frame = FlyoverTimeline.Sample(Time.unscaledTime - started, shots.Length, shotSeconds, fadeSeconds);
            var pose = shots[frame.Shot].Pose(frame.Progress);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            black.color = new Color(0f, 0f, 0f, frame.Black);
        }
    }
}
