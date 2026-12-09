using UnityEngine;
using Alarma.Player.Items;

namespace Alarma.AI.Security
{
    public enum GuardHands { Free, Raised, Tied }

    // Brazos del guardia que se rinde: manos arriba de la cabeza con los codos afuera (le apuntan) o atrás de la
    // cintura (amarrado con bridas). Sube y baja con una transición corta, sobre la pose que dejó la animación.
    // Corre después de GuardBody (80), que vuelve a escribir la pose en cada cuadro, y antes del ragdoll (200).
    [DefaultExecutionOrder(190)]
    public sealed class GuardHandsUp : MonoBehaviour
    {
        private const float BlendSeconds = .3f, AboveHead = .2f, Apart = .19f;
        [SerializeField] private Animator animator;
        private Transform head, hips, leftUpper, leftLower, leftHand, rightUpper, rightLower, rightHand;
        private GuardHands target, shown;
        private float blend;

        public GuardHands Hands => target;

        public void Configure(Animator body) { animator = body; Bind(); }

        private void Awake() => Bind();

        private void Bind()
        {
            if (animator == null || !animator.isHuman) return;
            Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
            head = Bone(HumanBodyBones.Head); hips = Bone(HumanBodyBones.Hips);
            leftUpper = Bone(HumanBodyBones.LeftUpperArm); leftLower = Bone(HumanBodyBones.LeftLowerArm); leftHand = Bone(HumanBodyBones.LeftHand);
            rightUpper = Bone(HumanBodyBones.RightUpperArm); rightLower = Bone(HumanBodyBones.RightLowerArm); rightHand = Bone(HumanBodyBones.RightHand);
        }

        public void Show(GuardHands hands) => target = hands;

        private void LateUpdate()
        {
            // Para cambiar de pose (de manos arriba a amarrado) primero baja los brazos.
            if (target != shown && blend <= .001f) shown = target;
            bool toward = target == shown && shown != GuardHands.Free;
            blend = Mathf.MoveTowards(blend, toward ? 1f : 0f, Time.deltaTime / BlendSeconds);
            if (blend <= .001f || head == null || hips == null) return;
            float weight = Mathf.SmoothStep(0f, 1f, blend);
            Vector3 up = transform.up, right = transform.right, forward = transform.forward;
            if (shown == GuardHands.Raised)
            {
                Vector3 top = head.position + up * AboveHead + forward * .05f;
                TwoBoneIk.Solve(leftUpper, leftLower, leftHand, top - right * Apart, -right - up * .3f, weight);
                TwoBoneIk.Solve(rightUpper, rightLower, rightHand, top + right * Apart, right - up * .3f, weight);
                return;
            }
            // Amarrado: muñecas juntas detrás de la cintura, codos hacia atrás.
            Vector3 wrists = hips.position - forward * .2f + up * .05f;
            TwoBoneIk.Solve(leftUpper, leftLower, leftHand, wrists - right * .04f, -forward - right * .4f, weight);
            TwoBoneIk.Solve(rightUpper, rightLower, rightHand, wrists + right * .04f, -forward + right * .4f, weight);
        }
    }
}
