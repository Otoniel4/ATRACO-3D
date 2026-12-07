using UnityEngine;

namespace Alarma.AI.CityLife
{
    public sealed class HumanoidIdleArms
    {
        private const float MinDownwardAlignment = .6f;
        private readonly Transform frame;
        private readonly Arm left;
        private readonly Arm right;

        private readonly struct Arm
        {
            internal readonly Transform Shoulder, Elbow, Wrist, Middle;

            internal Arm(Animator animator, HumanBodyBones shoulder, HumanBodyBones elbow, HumanBodyBones wrist, HumanBodyBones middle)
            {
                Shoulder = animator.GetBoneTransform(shoulder);
                Elbow = animator.GetBoneTransform(elbow);
                Wrist = animator.GetBoneTransform(wrist);
                Middle = animator.GetBoneTransform(middle);
            }

            internal float Alignment(Vector3 up) => Vector3.Dot((Shoulder.position - Wrist.position).normalized, up);
        }

        public HumanoidIdleArms(Animator animator)
        {
            frame = animator.transform;
            left = new Arm(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal);
            right = new Arm(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal);
        }

        public bool IsRelaxed => Mathf.Min(Alignment.x, Alignment.y) >= MinDownwardAlignment;
        public Vector2 Alignment => new Vector2(left.Alignment(frame.up), right.Alignment(frame.up));

        public void RelaxRaisedArms(float weight = 1f)
        {
            if (weight <= 0f) return;
            Vector3 outwardLeft = Vector3.ProjectOnPlane(left.Shoulder.position - right.Shoulder.position, frame.up).normalized;
            Relax(left, outwardLeft, weight);
            Relax(right, -outwardLeft, weight);
        }

        private void Relax(Arm arm, Vector3 outward, float weight)
        {
            if (arm.Alignment(frame.up) >= MinDownwardAlignment) return;
            // El codo queda separado del torso y la muñeca descansa frente a la costura del pantalón.
            Vector3 down = -frame.up;
            Aim(arm.Shoulder, arm.Elbow, down + outward * .17f + frame.forward * .04f, weight);
            Aim(arm.Elbow, arm.Wrist, down - outward * .045f + frame.forward * .18f, weight);
            if (arm.Middle)
                Aim(arm.Wrist, arm.Middle, down + frame.forward * .12f, weight);
        }

        private static void Aim(Transform joint, Transform child, Vector3 direction, float weight)
        {
            Quaternion adjustment = Quaternion.FromToRotation(child.position - joint.position, direction);
            joint.rotation = Quaternion.Slerp(Quaternion.identity, adjustment, weight) * joint.rotation;
        }
    }
}
