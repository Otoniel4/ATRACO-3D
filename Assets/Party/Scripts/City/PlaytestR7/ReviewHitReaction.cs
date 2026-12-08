using Alarma.Player.Health;
using UnityEngine;

namespace Alarma.City.Playtest
{
    // Reacción del cuerpo del jugador a un golpe o un disparo (PlayerHealth.Hurt): la columna, el pecho y la cabeza se
    // doblan de golpe hacia el lado contrario a quien pegó, el torso gira por el impacto y la cabeza latiga; después vuelve
    // de a poco. Más daño, más fuerte. Corre después de copiar la pose (70) y antes de la inclinación del torso (95) y de
    // las manos. La cámara se sacude (ReviewCamera.Jolt) y la pantalla destella en rojo por su cuenta (HealthView).
    [DefaultExecutionOrder(94)]
    public sealed class ReviewHitReaction : MonoBehaviour
    {
        private const float PeakSeconds = .08f, RecoverSeconds = .7f, MaxAngle = 38f, MaxTwist = 22f, FullDamage = 25f;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private ReviewCharacterView rig;
        [SerializeField] private ReviewCamera view;
        private Transform spine, chest, head;
        private Quaternion spinePose, chestPose, headPose;
        private Vector3 axis; // eje del doblez, en el espacio del jugador
        private float strength, twist, time = float.PositiveInfinity; // twist: −1 golpe desde la izquierda, +1 desde la derecha

        public void Configure(PlayerHealth playerHealth, ReviewCharacterView character, ReviewCamera camera) { health = playerHealth; rig = character; view = camera; }

        private void OnEnable() { if (health != null) health.Hurt += OnHurt; }
        private void OnDisable() { if (health != null) health.Hurt -= OnHurt; Restore(); }

        private void OnHurt(float amount, GameObject instigator)
        {
            Vector3 from = instigator != null ? instigator.transform.position - transform.position : transform.forward;
            from.y = 0f;
            if (from.sqrMagnitude < .0001f) from = transform.forward;
            // Se dobla alejándose del golpe: gira sobre el eje horizontal perpendicular a la dirección del golpe.
            axis = transform.InverseTransformDirection(Vector3.Cross(from.normalized, Vector3.up));
            strength = Mathf.Clamp(amount / FullDamage, .55f, 1f);
            twist = Vector3.Dot(from.normalized, transform.right);
            time = 0f;
            if (view != null) view.Jolt(strength, twist);
        }

        private void Update() => Restore();

        private void LateUpdate()
        {
            time += Time.deltaTime;
            if (time >= PeakSeconds + RecoverSeconds || rig == null || rig.Spine == null) return;
            float weight = time < PeakSeconds
                ? Mathf.Sin(time / PeakSeconds * Mathf.PI * .5f)
                : 1f - Mathf.SmoothStep(0f, 1f, (time - PeakSeconds) / RecoverSeconds);
            float angle = MaxAngle * strength * weight;
            Vector3 bend = transform.TransformDirection(axis);
            // El impacto de un lado hace girar el torso hacia el otro (golpe desde la derecha: el hombro derecho va atrás).
            Quaternion turn = Quaternion.AngleAxis(twist * MaxTwist * strength * weight, Vector3.up);
            Bend(ref spine, ref spinePose, rig.Spine, bend, angle * .4f, turn);
            Bend(ref chest, ref chestPose, rig.Chest != rig.Spine ? rig.Chest : null, bend, angle * .35f, Quaternion.identity);
            // La cabeza llega al máximo un poco después (latigazo).
            float lag = Mathf.Clamp01((time - PeakSeconds * .5f) / RecoverSeconds);
            Bend(ref head, ref headPose, HeadOf(), bend, MaxAngle * strength * .55f * Mathf.Sin(Mathf.Min(1f, lag * 2.2f) * Mathf.PI), Quaternion.identity);
        }

        private static void Bend(ref Transform posed, ref Quaternion pose, Transform bone, Vector3 axis, float angle, Quaternion turn)
        {
            posed = bone;
            if (bone == null) return;
            pose = bone.localRotation;
            bone.rotation = turn * Quaternion.AngleAxis(angle, axis) * bone.rotation;
        }

        private Transform HeadOf()
        {
            var animator = rig.CurrentAnimator;
            return animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        }

        // Devuelve la pose antes de que la animación del cuadro siguiente la vuelva a escribir.
        private void Restore()
        {
            if (head != null) head.localRotation = headPose;
            if (chest != null) chest.localRotation = chestPose;
            if (spine != null) spine.localRotation = spinePose;
            head = chest = spine = null;
        }
    }
}
