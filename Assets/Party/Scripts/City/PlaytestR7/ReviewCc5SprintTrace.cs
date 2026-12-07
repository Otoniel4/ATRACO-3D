using System.Collections.Generic;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.City.Playtest
{
    [DefaultExecutionOrder(95)]
    internal sealed class ReviewCc5SprintTrace : MonoBehaviour
    {
        private const float StandDelay = .30f;
        private Animator animator, actions;
        private ReviewPlayerMotor motor;
        private ReviewCc5NativeMotion motion;
        private HeldItemView itemView;
        private int torsoLayer, bodyLayer;
        private readonly List<AnimatorClipInfo> clips = new(2);
        private Transform leftToe, rightToe;
        private Transform leftShoulder, rightShoulder, leftHand, rightHand;
        private Transform leftHip, leftKnee, leftAnkle, rightHip, rightKnee, rightAnkle;
        private Vector3 lastForward;
        private FootTrack left, right;
        private bool ran;
        private int leftSupports, rightSupports;
        private int authoredSamples;
        private float maximumDrift, stillTime;
        private float minimumKneeFlexion = 180f;

        private struct FootTrack
        {
            private Vector3 anchor;
            private float drift;
            private int samples;

            public void Sample(Vector3 position)
            {
                if (samples++ == 0)
                {
                    anchor = position;
                    return;
                }
                Vector3 delta = position - anchor;
                delta.y = 0f;
                drift = Mathf.Max(drift, delta.magnitude);
            }

            public void End(ref int supports, ref float maximum)
            {
                if (samples >= 2)
                {
                    supports++;
                    maximum = Mathf.Max(drift, maximum);
                }
                this = default;
            }
        }

        public void Bind(Animator animator, ReviewPlayerMotor motor, ReviewCc5NativeMotion motion, Animator actions,
            int torsoLayer, int bodyLayer)
        {
            this.animator = animator;
            this.motor = motor;
            this.motion = motion;
            this.actions = actions;
            this.torsoLayer = torsoLayer;
            this.bodyLayer = bodyLayer;
            itemView = motor.GetComponent<HeldItemView>();
            leftToe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            rightToe = animator.GetBoneTransform(HumanBodyBones.RightToes);
            leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            leftHip = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            leftKnee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            leftAnkle = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightHip = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            rightKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            rightAnkle = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            lastForward = motor.transform.forward;
        }

        private void LateUpdate()
        {
            if (motor == null || animator == null) return;
            Vector3 forward = motor.transform.forward;
            bool straight = Vector3.Angle(lastForward, forward) <= 80f * Time.deltaTime;
            lastForward = forward;
            bool neutral = !motor.Blocked && !motor.HoldStill && !motor.FaceView && !motor.DoorHandBusy
                && (torsoLayer < 0 || actions.GetLayerWeight(torsoLayer) < .01f)
                && (bodyLayer < 0 || actions.GetLayerWeight(bodyLayer) < .01f);
            if (!neutral)
            {
                left = right = default;
                stillTime = 0f;
                return;
            }

            if ((motor.Speed >= motion.SprintProbeSpeed || motion.AuthoredSprintWeight >= 1f) && IsMixamoSprint())
            {
                if (!ran)
                    Debug.Log("[Civil CC5 mapa] Sprint Mixamo en reproducción: " + motion.AnimatorSprint.name, animator);
                if (motion.AuthoredSprintWeight >= 1f)
                {
                    if (authoredSamples++ == 0)
                        Debug.Log("[Civil CC5 mapa] Carrera original de Mixamo aplicada a peso completo en el CC5.", animator);
                    float moreBent = Mathf.Max(KneeFlexion(leftHip, leftKnee, leftAnkle),
                        KneeFlexion(rightHip, rightKnee, rightAnkle));
                    minimumKneeFlexion = Mathf.Min(minimumKneeFlexion, moreBent);
                }
                ran = true;
                stillTime = 0f;
                if (!straight || !motor.HasGroundContact)
                {
                    left = right = default;
                    return;
                }
                var contact = motion.SprintSupport(animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                if (contact.left >= .75f && leftToe != null) left.Sample(leftToe.position);
                else left.End(ref leftSupports, ref maximumDrift);
                if (contact.right >= .75f && rightToe != null) right.Sample(rightToe.position);
                else right.End(ref rightSupports, ref maximumDrift);
                return;
            }

            left.End(ref leftSupports, ref maximumDrift);
            right.End(ref rightSupports, ref maximumDrift);
            var item = itemView != null ? itemView.HeldItem : null;
            if (!ran || motor.Speed > .08f || (item != null && !itemView.Ready))
            {
                stillTime = 0f;
                return;
            }

            stillTime += Time.deltaTime;
            if (stillTime < StandDelay) return;
            float leftDrop = Vector3.Dot(leftShoulder.position - leftHand.position, motor.transform.up);
            float rightDrop = Vector3.Dot(rightShoulder.position - rightHand.position, motor.transform.up);
            string feet = leftSupports + rightSupports > 0
                ? $"deslizamiento máximo de punta {maximumDrift * 100f:F1} cm en recta, apoyos izq./der. {leftSupports}/{rightSupports}"
                : "sin apoyos medidos en recta";
            string carried = item != null ? "con " + item.DisplayName : "con manos libres";
            string knees = authoredSamples > 0
                ? $" En {authoredSamples} muestras de carrera a peso completo, la rodilla más flexionada mantuvo al menos {minimumKneeFlexion:F1}°."
                : "";
            Debug.Log($"[Civil CC5 mapa] Fin de sprint Mixamo: {feet}. "
                + $"A los {stillTime:F2} s quieto {carried}, muñecas a {leftDrop * 100f:F1}/{rightDrop * 100f:F1} cm por debajo de sus hombros."
                + knees, animator);
            ran = false;
            authoredSamples = 0;
            minimumKneeFlexion = 180f;
            leftSupports = rightSupports = 0;
            maximumDrift = stillTime = 0f;
        }

        private static float KneeFlexion(Transform thigh, Transform knee, Transform ankle)
            => 180f - Vector3.Angle(thigh.position - knee.position, ankle.position - knee.position);

        private bool IsMixamoSprint()
        {
            animator.GetCurrentAnimatorClipInfo(0, clips);
            foreach (var entry in clips)
                if (entry.clip == motion.AnimatorSprint && entry.weight >= .9f) return true;
            return false;
        }
    }
}
