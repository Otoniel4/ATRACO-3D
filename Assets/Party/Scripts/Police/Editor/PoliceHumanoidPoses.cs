using System;
using Alarma.AI.CityLife;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.Police.Editor
{
    internal sealed class PoliceHumanoidPoses
    {
        private const int Samples = 41;
        private readonly Transform frame, pelvis, spine;
        private readonly Limb leftArm, rightArm, leftLeg, rightLeg;
        private readonly Pose leftFoot, rightFoot;
        private readonly float rightSide;

        private PoliceHumanoidPoses(Animator animator)
        {
            frame = animator.transform;
            Transform Bone(HumanBodyBones name) => animator.GetBoneTransform(name)
                ?? throw new InvalidOperationException($"{animator.name}: falta {name} en el uniforme.");

            pelvis = Bone(HumanBodyBones.Hips);
            spine = Bone(HumanBodyBones.Spine);
            leftArm = new Limb(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand));
            rightArm = new Limb(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand));
            leftLeg = new Limb(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot));
            rightLeg = new Limb(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot));
            leftFoot = new Pose(leftLeg.End.position, leftLeg.End.rotation);
            rightFoot = new Pose(rightLeg.End.position, rightLeg.End.rotation);
            rightSide = Mathf.Sign(Vector3.Dot(rightArm.Start.position - leftArm.Start.position, frame.right));
        }

        internal static CivilianLocomotion.Clip[] Bake(Animator animator, CivilianLocomotion movement)
        {
            movement.SampleIdle();
            var rig = new PoliceHumanoidPoses(animator);
            var poses = new CivilianLocomotion.Clip[Enum.GetValues(typeof(PolicePose)).Length];
            foreach (PolicePose action in new[] { PolicePose.Apuntar, PolicePose.Empujar, PolicePose.Esposar,
                         PolicePose.LevantarseEspalda, PolicePose.LevantarseBoca })
            {
                var hips = new Vector3[Samples];
                var rotations = new Quaternion[Samples * movement.BoneCount];
                for (int i = 0; i < Samples; i++)
                {
                    movement.SampleIdle();
                    float t = (float)i / (Samples - 1);
                    rig.Sample(action, t);
                    rig.Validate(action);
                    movement.ReadPose(rotations, i * movement.BoneCount, out hips[i]);
                }
                poses[(int)action] = new CivilianLocomotion.Clip(1f, 1f, rotations, hips);
            }
            movement.SampleIdle();
            return poses;
        }

        private void Sample(PolicePose action, float phase)
        {
            switch (action)
            {
                case PolicePose.Apuntar:
                    Stance(.045f, 6f);
                    Hands(new Vector3(-.38f, -.13f, .81f), new Vector3(-.36f, -.07f, .86f), 1f);
                    break;
                case PolicePose.Empujar:
                    float hit = phase < PoliceSettings.CloseContact
                        ? Ease(.2f, PoliceSettings.CloseContact, phase)
                        : 1f - Ease(PoliceSettings.CloseContact, .93f, phase);
                    float raise = Ease(0f, .21f, phase) * (1f - Ease(.66f, 1f, phase));
                    Stance(.025f * raise, 5f * hit);
                    Vector3 target = Vector3.Lerp(new Vector3(-.2f, -.37f, .36f), new Vector3(-.16f, -.13f, .89f), hit);
                    Hands(target, target, raise, uprightPalms: true);
                    break;
                case PolicePose.Esposar:
                    float kneel = Ease(0f, .32f, phase) * (1f - Ease(.77f, 1f, phase));
                    float adjust = Mathf.Sin(Ease(.3f, .74f, phase) * Mathf.PI * 2f) * .07f;
                    Stance(.43f * kneel, 40f * kneel);
                    Hands(new Vector3(-.25f, -.70f, .48f), new Vector3(-.28f, -.66f + adjust, .54f), kneel);
                    break;
                default:
                    float support = 1f - Ease(.12f, .94f, phase);
                    Stance(.49f * support, (action == PolicePose.LevantarseBoca ? 44f : 32f) * support);
                    Hands(new Vector3(.09f, -.85f, .42f), new Vector3(.09f, -.83f, .43f), support);
                    break;
            }
        }

        private void Hands(Vector3 left, Vector3 right, float weight, bool uprightPalms = false)
        {
            Place(leftArm, left, -rightSide, true);
            Place(rightArm, right, rightSide, false);

            void Place(Limb arm, Vector3 target, float side, bool isLeft)
            {
                Vector3 outward = frame.right * side;
                Vector3 point = arm.Start.position + arm.Length *
                    (outward * target.x + frame.up * target.y + frame.forward * target.z);
                arm.Solve(point, outward - frame.up * .78f, weight);
                if (!uprightPalms) return;
                var palm = RigBones.PalmPose(arm.End, isLeft);
                Quaternion change = Quaternion.LookRotation(frame.up, frame.forward) * Quaternion.Inverse(palm.rotation);
                arm.End.rotation = Quaternion.Slerp(arm.End.rotation, change * arm.End.rotation, weight);
            }
        }

        private void Stance(float drop, float lean)
        {
            pelvis.position -= (frame.up + .17f * frame.forward) * drop;
            leftLeg.Solve(leftFoot.position, frame.forward, 1f);
            rightLeg.Solve(rightFoot.position, frame.forward, 1f);
            leftLeg.End.rotation = leftFoot.rotation;
            rightLeg.End.rotation = rightFoot.rotation;
            spine.rotation = Quaternion.AngleAxis(lean, frame.right) * spine.rotation;
        }

        private void Validate(PolicePose action)
        {
            if (!leftArm.PreservesLength || !rightArm.PreservesLength || !leftLeg.PreservesLength || !rightLeg.PreservesLength ||
                Vector3.Distance(leftLeg.End.position, leftFoot.position) > .025f ||
                Vector3.Distance(rightLeg.End.position, rightFoot.position) > .025f)
                throw new InvalidOperationException($"{frame.name}: revisa las articulaciones de {action}.");
        }

        private static float Ease(float from, float to, float phase) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, phase));

        private readonly struct Limb
        {
            internal readonly Transform Start, End;
            private readonly Transform middle;
            private readonly float upper, lower;
            internal float Length => upper + lower;
            internal bool PreservesLength => Mathf.Abs(Vector3.Distance(Start.position, middle.position) - upper) < .002f &&
                                             Mathf.Abs(Vector3.Distance(middle.position, End.position) - lower) < .002f;

            internal Limb(Transform start, Transform joint, Transform end)
            {
                Start = start;
                middle = joint;
                End = end;
                upper = Vector3.Distance(start.position, joint.position);
                lower = Vector3.Distance(joint.position, end.position);
            }

            internal void Solve(Vector3 point, Vector3 bend, float weight) => TwoBoneIk.Solve(Start, middle, End, point, bend, weight);
        }
    }
}
