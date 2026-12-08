using System;
using System.Collections.Generic;
using UnityEngine;
using Alarma.AI.CityLife;

namespace Alarma.City.Playtest
{
    // Mezcla las acciones del rol antes de que los objetos y las puertas ajusten las manos visibles.
    [DefaultExecutionOrder(70)]
    internal sealed class ReviewHumanoidVisual : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int PlaybackId = Animator.StringToHash(ReviewCc5NativeMotion.PlaybackParameter);
        private readonly List<(Transform source, Transform target, Quaternion offset, bool fullBody)> bones = new();
        private readonly List<AnimatorClipInfo> locomotionClips = new(2);
        private Quaternion[] locomotionRotations;
        private Animator sourceAnimator, visualAnimator;
        private ReviewPlayerMotor motor;
        private ReviewCc5NativeMotion nativeMotion;
        private CivilianLocomotion bakedLocomotion;
        private float bakedSpeed;
        private int torsoLayer, bodyLayer, vehicleLayer;
        private bool nativeLocomotion;
        private ReviewFootPlant footPlant;
        private Quaternion previousFootHeading;
        private Transform frame, sourceHip, targetHip;
        private Transform sourceLeftFoot, sourceRightFoot, targetLeftFoot, targetRightFoot;
        private Vector3 sourceHipRest, targetHipRest;
        private float sourceFloor, targetFloor, legScale;

        public bool Bind(Animator source, Animator avatar, ReviewPlayerMotor movement)
        {
            if (source == null || avatar == null || avatar.avatar == null || !avatar.avatar.isValid || !avatar.isHuman)
                return false;
            sourceAnimator = source;
            visualAnimator = avatar;
            motor = movement;
            nativeMotion = GetComponent<ReviewCc5NativeMotion>();
            bakedLocomotion = GetComponent<CivilianLocomotion>();
            nativeLocomotion = bakedLocomotion != null || avatar.runtimeAnimatorController != null;
            torsoLayer = source.GetLayerIndex("Acciones torso");
            bodyLayer = source.GetLayerIndex("Acciones cuerpo");
            vehicleLayer = source.GetLayerIndex(Alarma.Core.Contracts.CarRideAnimation.Layer);
            frame = transform.parent;
            var nodes = source.GetComponentsInChildren<Transform>(true);
            Transform Old(string name) => Array.Find(nodes, bone => bone.name == name);
            Transform Human(HumanBodyBones bone) => avatar.GetBoneTransform(bone);
            sourceHip = Old("Body");
            targetHip = Human(HumanBodyBones.Hips);
            sourceLeftFoot = Old("Foot.L");
            sourceRightFoot = Old("Foot.R");
            targetLeftFoot = Human(HumanBodyBones.LeftFoot);
            targetRightFoot = Human(HumanBodyBones.RightFoot);
            if (sourceHip == null || targetHip == null || sourceLeftFoot == null || sourceRightFoot == null
                || targetLeftFoot == null || targetRightFoot == null) return false;

            sourceHipRest = frame.InverseTransformPoint(sourceHip.position);
            targetHipRest = frame.InverseTransformPoint(targetHip.position);
            sourceFloor = FootHeight(frame, sourceLeftFoot, sourceRightFoot);
            targetFloor = FootHeight(frame, targetLeftFoot, targetRightFoot);
            legScale = (targetHipRest.y - targetFloor) / Mathf.Max(.1f, sourceHipRest.y - sourceFloor);

            Link(Old("Hips") ?? sourceHip, targetHip, fullBody: true);
            Link(Old("Abdomen"), Human(HumanBodyBones.Spine));
            Link(Old("Torso"), Human(HumanBodyBones.Chest));
            Link(Old("Chest"), Human(HumanBodyBones.UpperChest) ?? FindInAvatar("CC_Base_Spine02"));
            Link(Old("Neck"), Human(HumanBodyBones.Neck));
            Link(Old("Head"), Human(HumanBodyBones.Head));
            BindSide(false, "R", HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                HumanBodyBones.RightHand, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, targetRightFoot);
            BindSide(true, "L", HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                HumanBodyBones.LeftHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, targetLeftFoot);
            if (bones.Count < 18) return false;
            locomotionRotations = new Quaternion[bones.Count];
            if (bakedLocomotion != null)
            {
                bakedLocomotion.SampleIdle();
                if (motor != null)
                {
                    footPlant = new ReviewFootPlant(avatar, calibratedWalk: true);
                    previousFootHeading = motor.transform.rotation;
                }
            }
            else if (nativeLocomotion) visualAnimator.Update(0f);
            if (movement != null && nativeMotion != null && nativeMotion.AnimatorSprint != null)
            {
                if (!nativeMotion.HasAuthoredSprint) footPlant = new ReviewFootPlant(avatar);
                gameObject.AddComponent<ReviewCc5SprintTrace>().Bind(avatar, movement, nativeMotion, source, torsoLayer, bodyLayer);
            }
            return true;

            Transform FindInAvatar(string name) => Array.Find(avatar.GetComponentsInChildren<Transform>(true), bone => bone.name == name);

            void BindSide(bool left, string side, HumanBodyBones shoulder, HumanBodyBones upperArm, HumanBodyBones elbow,
                HumanBodyBones hand, HumanBodyBones thigh, HumanBodyBones shin, Transform foot)
            {
                Transform oldWrist = Old("Wrist." + side), wrist = Human(hand);
                Transform oldArm = Old("UpperArm." + side), arm = Human(upperArm);
                Transform oldElbow = Old("LowerArm." + side), forearm = Human(elbow);
                Transform oldShin = Old("LowerLeg." + side), calf = Human(shin);
                Transform oldFoot = Old("Foot." + side);
                Link(Old("Shoulder." + side), Human(shoulder));
                Link(oldArm, arm, oldElbow, forearm);
                Link(oldElbow, forearm, oldWrist, wrist);
                if (oldWrist != null && wrist != null)
                {
                    var oldJoint = RigBones.HandJoints(oldWrist, left);
                    var newJoint = RigBones.HandJoints(wrist, left);
                    Link(oldWrist, wrist, oldJoint(2, 0), newJoint(2, 0));
                    for (int finger = 0; finger < 5; finger++)
                        for (int joint = 0; joint < 3; joint++)
                            Link(oldJoint(finger, joint), newJoint(finger, joint));
                }
                Link(Old("UpperLeg." + side), Human(thigh), oldShin, calf, fullBody: true);
                Link(oldShin, calf, oldFoot, foot, fullBody: true);
                Link(oldFoot, foot, fullBody: true);
            }
        }

        private void Link(Transform source, Transform target, Transform sourceEnd = null, Transform targetEnd = null, bool fullBody = false)
        {
            if (source == null || target == null) return;
            Quaternion offset = Quaternion.Inverse(source.rotation) * target.rotation;
            if (sourceEnd != null && targetEnd != null)
            {
                // Alinea la dirección del miembro aunque el rol salga en T y el CC5 en A.
                Vector3 sourceDirection = sourceEnd.position - source.position;
                Vector3 targetDirection = targetEnd.position - target.position;
                if (sourceDirection.sqrMagnitude > .000001f && targetDirection.sqrMagnitude > .000001f)
                {
                    Quaternion sourceFrame = Quaternion.LookRotation(sourceDirection, frame.forward);
                    Quaternion targetFrame = Quaternion.LookRotation(targetDirection, frame.forward);
                    offset = Quaternion.Inverse(source.rotation) * sourceFrame * Quaternion.Inverse(targetFrame) * target.rotation;
                }
            }
            bones.Add((source, target, offset, fullBody));
        }

        public void Animate(float speed)
        {
            if (!nativeLocomotion) return;
            if (bakedLocomotion != null)
            {
                bakedSpeed = speed;
                return;
            }
            if (nativeMotion != null && nativeMotion.AnimatorSprint != null)
            {
                float gait = nativeMotion.GaitSpeed(speed, motor != null && motor.SprintRequested);
                visualAnimator.SetFloat(SpeedId, gait, .05f, Time.deltaTime);
                visualAnimator.SetFloat(PlaybackId, nativeMotion.WalkRate(speed, visualAnimator.GetFloat(SpeedId)));
            }
            else if (nativeMotion != null)
                visualAnimator.SetFloat(SpeedId, nativeMotion.WalkRate(speed));
            else
                visualAnimator.SetFloat(SpeedId, speed, .08f, Time.deltaTime);
        }

        public void CopyPose()
        {
            if (locomotionRotations == null) return;
            if (bakedLocomotion != null)
            {
                if (motor != null)
                    bakedLocomotion.AdvancePlayer(bakedSpeed, motor.AppearanceWalkSpeed, motor.SprintRequested);
                else bakedLocomotion.Advance(bakedSpeed, bakedSpeed);
            }
            if (nativeMotion != null)
                nativeMotion.Apply(motor != null ? motor.Speed : 0f,
                    visualAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime, AuthoredSprintBlend());
            // Los clips de cuerpo entero (uso de objetos y autos) pasan del esqueleto del pack al cuerpo que se ve.
            float fullWeight = !nativeLocomotion || (motor != null && motor.Blocked) ? 1f : Mathf.Max(LayerWeight(bodyLayer), LayerWeight(vehicleLayer));
            float upperWeight = Mathf.Max(fullWeight, LayerWeight(torsoLayer));
            if (upperWeight <= .001f) return;
            for (int i = 0; i < bones.Count; i++) locomotionRotations[i] = bones[i].target.rotation;
            if (fullWeight > .001f)
            {
                Vector3 displacement = frame.InverseTransformPoint(sourceHip.position) - sourceHipRest;
                Vector3 actionHip = frame.TransformPoint(targetHipRest + displacement * legScale);
                targetHip.position = Vector3.Lerp(targetHip.position, actionHip, fullWeight);
            }
            for (int i = 0; i < bones.Count; i++)
            {
                var bone = bones[i];
                float weight = bone.fullBody ? fullWeight : upperWeight;
                if (weight > .001f)
                    bone.target.rotation = Quaternion.Slerp(locomotionRotations[i], bone.source.rotation * bone.offset, weight);
            }

            if (fullWeight <= .001f) return;
            float sourceStep = FootHeight(frame, sourceLeftFoot, sourceRightFoot) - sourceFloor;
            float targetStep = FootHeight(frame, targetLeftFoot, targetRightFoot) - targetFloor;
            targetHip.position += frame.up * (Mathf.Clamp(sourceStep * legScale - targetStep, -.15f, .15f) * fullWeight);
        }

        private float LayerWeight(int layer) => layer >= 0 ? sourceAnimator.GetLayerWeight(layer) : 0f;

        private float AuthoredSprintBlend()
        {
            if (!nativeMotion.HasAuthoredSprint) return 0f;
            visualAnimator.GetCurrentAnimatorClipInfo(0, locomotionClips);
            foreach (var clip in locomotionClips)
                if (clip.clip == nativeMotion.AnimatorSprint) return clip.weight;
            return 0f;
        }

        private static float FootHeight(Transform rig, Transform left, Transform right)
            => Mathf.Min(rig.InverseTransformPoint(left.position).y, rig.InverseTransformPoint(right.position).y);

        private void LateUpdate()
        {
            CopyPose();
            if (footPlant == null) return;
            bool grounded = motor.HasGroundContact && !motor.Blocked && !motor.HoldStill && !motor.FaceView
                && !motor.DoorHandBusy && LayerWeight(bodyLayer) < .01f && LayerWeight(vehicleLayer) < .01f;
            if (bakedLocomotion != null)
            {
                Vector2 contact = bakedLocomotion.WalkSupport;
                Quaternion heading = motor.transform.rotation;
                float turnRate = Quaternion.Angle(previousFootHeading, heading) / Mathf.Max(Time.deltaTime, .001f);
                previousFootHeading = heading;
                float turnWeight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(62f, 225f, turnRate));
                footPlant.Apply((contact.x, contact.y), grounded ? 1f : 0f, motor.transform.up, turnWeight);
                return;
            }
            float stride = grounded
                ? Mathf.InverseLerp(3.45f, Mathf.Max(3.9f, nativeMotion.SprintProbeSpeed), visualAnimator.GetFloat(SpeedId)) : 0f;
            footPlant.Apply(nativeMotion.SprintSupport(visualAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime), stride, motor.transform.up);
        }
    }
}
