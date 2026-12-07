using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.City.Playtest
{
    internal sealed class ReviewFootPlant
    {
        private const float MaxCorrection = .085f;
        private readonly bool calibratedWalk;
        private Foot left, right;

        private struct Foot
        {
            private readonly Transform thigh, knee, ankle, toe;
            private Vector3 anchor, offset, offsetVelocity;
            private bool planted;

            public Foot(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot, HumanBodyBones toes)
            {
                thigh = animator.GetBoneTransform(upper);
                knee = animator.GetBoneTransform(lower);
                ankle = animator.GetBoneTransform(foot);
                toe = animator.GetBoneTransform(toes);
                anchor = offset = offsetVelocity = default;
                planted = false;
            }

            public void Clear()
            {
                planted = false;
                offset = offsetVelocity = Vector3.zero;
            }

            public void Apply(float weight, Vector3 up, bool calibratedWalk, float turnWeight)
            {
                if (toe == null) return;
                if (calibratedWalk)
                {
                    ApplyWalk(weight, up, turnWeight);
                    return;
                }
                if (weight <= .001f)
                {
                    Clear();
                    return;
                }
                Vector3 sole = toe.position;
                if (!planted || (anchor - sole).sqrMagnitude > .24f * .24f)
                {
                    anchor = sole;
                    planted = true;
                    return;
                }
                SolveOffset(Vector3.ClampMagnitude(Vector3.ProjectOnPlane(anchor - sole, up), MaxCorrection) * weight);
            }

            private void ApplyWalk(float weight, Vector3 up, float turnWeight)
            {
                const float release = .19f;
                Vector3 sole = toe.position;
                if (weight <= release || turnWeight <= .05f || (anchor - sole).sqrMagnitude > .20f * .20f)
                    planted = false;
                if (!planted && weight >= .52f && turnWeight > .45f)
                {
                    anchor = sole;
                    planted = true;
                }
                float influence = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(release, .92f, weight)) * turnWeight;
                Vector3 desired = planted
                    ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane(anchor - sole, up), .070f) * influence
                    : Vector3.zero;
                offset = Vector3.SmoothDamp(offset, desired, ref offsetVelocity, planted ? .042f : .034f,
                    1.65f, Time.deltaTime);
                SolveOffset(offset);
            }

            private void SolveOffset(Vector3 correction)
            {
                if (correction.sqrMagnitude < .000001f) return;
                Quaternion rotation = ankle.rotation;
                TwoBoneIk.Solve(thigh, knee, ankle, ankle.position + correction, knee.position - thigh.position, 1f);
                ankle.rotation = rotation;
            }
        }

        public ReviewFootPlant(Animator animator, bool calibratedWalk = false)
        {
            this.calibratedWalk = calibratedWalk;
            left = new Foot(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
                HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
            right = new Foot(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
                HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
        }

        public void Apply((float left, float right) contact, float stride, Vector3 up, float turnWeight = 1f)
        {
            if (calibratedWalk && stride <= .001f)
            {
                left.Clear();
                right.Clear();
                return;
            }
            left.Apply(contact.left * stride, up, calibratedWalk, turnWeight);
            right.Apply(contact.right * stride, up, calibratedWalk, turnWeight);
        }
    }
}
