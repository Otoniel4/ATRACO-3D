using UnityEngine;

namespace Alarma.City.Playtest
{
    // Cámara del jugador agachado: baja con él según ReviewPlayerMotor.CrouchBlend. El cuerpo ya no se dobla por código:
    // lo agacha la capa «Agachado» del Animator con clips reales (CrouchAnimator, Universal Animation Library CC0).
    public sealed class ReviewCrouchPose : MonoBehaviour
    {
        private const float CameraDrop = .55f;
        [SerializeField] private ReviewPlayerMotor motor;
        [SerializeField] private ReviewCamera view;

        public void Configure(ReviewPlayerMotor movement, ReviewCamera camera) { motor = movement; view = camera; }

        private void OnDisable() { if (view != null) view.Lower = 0f; }

        private void LateUpdate()
        {
            if (view == null) return;
            float blend = motor != null ? Mathf.SmoothStep(0f, 1f, motor.CrouchBlend) : 0f;
            // Derribado, arrestado o en una acción de cuerpo completo: la cámara vuelve a su altura.
            if (motor != null && (motor.Blocked || motor.HoldStill)) blend = 0f;
            view.Lower = CameraDrop * blend;
        }
    }
}
