using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal sealed class CityPlayerWalkFeet
    {
        private readonly Foot left, right;
        private readonly Vector3 up, forward, across;

        internal CityPlayerWalkFeet(Animator avatar, Vector3 up, Vector3 forward, Vector3 across)
        {
            this.up = up;
            this.forward = forward;
            this.across = across;
            left = new Foot(avatar, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
                HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, up, forward);
            right = new Foot(avatar, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
                HumanBodyBones.RightFoot, HumanBodyBones.RightToes, up, forward);
        }

        internal void ShapeStep()
        {
            left.Shape(up, forward, across);
            right.Shape(up, forward, across);
        }

        internal float ShiftOntoSupport(Transform pelvis)
        {
            float imbalance = 18f * Vector3.Dot(right.ToePosition - left.ToePosition, up);
            float towardLeft = imbalance / Mathf.Sqrt(1f + imbalance * imbalance);
            MovePelvisAndFeet(pelvis, -across * (.012f * towardLeft), Vector2.zero);
            return towardLeft;
        }

        internal float PelvisClearance(Vector2 soleOffsets) =>
            Mathf.Min(left.PelvisClearance(up, soleOffsets.x), right.PelvisClearance(up, soleOffsets.y));

        internal void MovePelvisAndFeet(Transform pelvis, Vector3 pelvisOffset, Vector2 soleOffsets)
        {
            var leftAnchor = left.Capture(up * soleOffsets.x);
            var rightAnchor = right.Capture(up * soleOffsets.y);
            pelvis.position += pelvisOffset;
            left.Restore(leftAnchor);
            right.Restore(rightAnchor);
        }

        private readonly struct Foot
        {
            private readonly Transform thigh, knee, ankle, toe;
            private readonly float restPitch, restHeight;
            private readonly Quaternion toeRest;
            internal Vector3 ToePosition => toe.position;

            internal Foot(Animator avatar, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones foot,
                HumanBodyBones toes, Vector3 up, Vector3 forward)
            {
                thigh = avatar.GetBoneTransform(upper);
                knee = avatar.GetBoneTransform(lower);
                ankle = avatar.GetBoneTransform(foot);
                toe = avatar.GetBoneTransform(toes);
                restPitch = Pitch(toe.position - ankle.position, up, forward);
                restHeight = Vector3.Dot(toe.position, up);
                toeRest = toe.localRotation;
            }

            internal void Shape(Vector3 up, Vector3 forward, Vector3 across)
            {
                Vector3 shoe = toe.position - ankle.position;
                float capturedPitch = Pitch(shoe, up, forward);
                float angle = Mathf.DeltaAngle(restPitch, capturedPitch) * .78f;
                float roll = SmoothLimit(angle, angle < 0f ? 26f : 31f);
                Quaternion correction = Quaternion.AngleAxis(Mathf.DeltaAngle(restPitch + roll, capturedPitch), across);
                Quaternion footRotation = correction * ankle.rotation;

                // Mantiene la punta baja durante el apoyo y suaviza su altura cuando el pie pasa por el aire.
                float lift = Mathf.Max(0f, Vector3.Dot(toe.position, up) - restHeight);
                float liftCut = lift * (.49f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.013f, .085f, lift)));
                float pitchShift = Vector3.Dot(correction * shoe - shoe, up);
                Vector3 target = ankle.position - up * (liftCut + pitchShift);
                TwoBoneIk.Solve(thigh, knee, ankle, target, knee.position - thigh.position, 1f);
                ankle.rotation = footRotation;
                toe.localRotation = Quaternion.Slerp(toe.localRotation, toeRest, .24f);
            }

            private static float Pitch(Vector3 shoe, Vector3 up, Vector3 forward) =>
                Mathf.Atan2(Vector3.Dot(shoe, up), Vector3.Dot(shoe, forward)) * Mathf.Rad2Deg;

            private static float SmoothLimit(float angle, float limit)
            {
                float magnitude = Mathf.Abs(angle);
                float knee = limit * .55f;
                if (magnitude <= knee) return angle;
                float remaining = limit - knee;
                return Mathf.Sign(angle) * (knee + remaining * (1f - Mathf.Exp((knee - magnitude) / remaining)));
            }

            internal (Pose pose, Vector3 bend) Capture(Vector3 offset) =>
                (new Pose(ankle.position + offset, ankle.rotation), knee.position - thigh.position);

            internal float PelvisClearance(Vector3 up, float soleOffset)
            {
                Vector3 hipToTarget = thigh.position - ankle.position - up * soleOffset;
                float horizontal = Vector3.ProjectOnPlane(hipToTarget, up).sqrMagnitude;
                float reach = Vector3.Distance(thigh.position, knee.position)
                    + Vector3.Distance(knee.position, ankle.position) - .001f;
                return Mathf.Sqrt(Mathf.Max(0f, reach * reach - horizontal)) - Vector3.Dot(hipToTarget, up);
            }

            internal void Restore((Pose pose, Vector3 bend) anchor)
            {
                TwoBoneIk.Solve(thigh, knee, ankle, anchor.pose.position, anchor.bend, 1f);
                ankle.rotation = anchor.pose.rotation;
            }
        }
    }
}
