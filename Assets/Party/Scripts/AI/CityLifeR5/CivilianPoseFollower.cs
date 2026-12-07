using System;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    // El motor y el IK del negocio conducen los giros; el cuerpo CC mantiene sus longitudes y pesos.
    [DefaultExecutionOrder(950)]
    public sealed class CivilianPoseFollower : MonoBehaviour
    {
        [Serializable]
        public struct Joint
        {
            public Transform driver, bone;
            public Quaternion offset;
            public Quaternion walkOffset, standingRotation;
            public float walkAngleLimit;
        }

        [Serializable]
        public struct StandingJoint
        {
            public Transform bone;
            public Vector3 localPosition;
            public Quaternion localRotation;
        }

        [SerializeField] private Joint[] chain;
        [SerializeField] private StandingJoint[] standingPose = Array.Empty<StandingJoint>();
        [SerializeField] private Transform pelvis, driverPelvis;
        [SerializeField] private Vector3 pelvisOrigin, driverOrigin;
        [SerializeField] private Vector3 walkingDriverOrigin;
        [SerializeField] private bool hasWalkReference;
        [SerializeField] private Animator driverAnimator, nativeAnimator;
        [SerializeField] private Renderer visibleSkin;
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int Playback = Animator.StringToHash("Playback");
        private static readonly int Locomotion = Animator.StringToHash("Locomotion");
        private static readonly int CarryWalk = Animator.StringToHash("CarryWalk");
        private static readonly int Idle = Animator.StringToHash("Quieto");
        private static readonly int Walk = Animator.StringToHash("Caminar");
        private static readonly int Run = Animator.StringToHash("Correr");
        private const float PedestrianWalkThreshold = 1.6f, PedestrianRunThreshold = 3.6f;
        private const float NativeWalkGait = 1.3f, NativeSprintGait = 3.5f, NativeSprintSpeed = 4.45f;
        private bool nativeLocomotion;
        private bool useRelativeWalk;
        private float standingWeight = 1f;
        private Vector3 previousPosition;
        private PedestrianReach reach;
        private Transform rightArm, rightForearm, rightWrist;
        private SurfaceHandPose nativePalm, driverPalm;
        private CivilianLocomotion bakedLocomotion;
        private float bakedGait, groundSpeed;

        public void Configure(Joint[] joints, Transform hip, Transform sourceHip, Vector3 sourceRest,
            Animator driver, Animator native, StandingJoint[] rest, Vector3? walkingReference, Renderer skin = null)
        {
            chain = joints;
            pelvis = hip;
            driverPelvis = sourceHip;
            pelvisOrigin = transform.InverseTransformPoint(hip.position);
            driverOrigin = sourceRest;
            driverAnimator = driver;
            nativeAnimator = native;
            visibleSkin = skin;
            standingPose = rest;
            hasWalkReference = walkingReference.HasValue;
            walkingDriverOrigin = walkingReference.GetValueOrDefault();
        }

        private void Start() => reach = GetComponentInChildren<PedestrianReach>(true);
        private void OnEnable()
        {
            standingWeight = 1f;
            nativeLocomotion = standingPose.Length > 0;
            useRelativeWalk = hasWalkReference;
            previousPosition = transform.position;
        }

        private void Update()
        {
            Vector3 position = transform.position;
            float distance = Vector3.ProjectOnPlane(position - previousPosition, Vector3.up).magnitude;
            previousPosition = position;
            if (visibleSkin && !visibleSkin.isVisible) return;
            if (!driverAnimator || !nativeAnimator || !driverAnimator.isActiveAndEnabled)
            {
                nativeLocomotion = false;
                return;
            }
            var state = driverAnimator.IsInTransition(0)
                ? driverAnimator.GetNextAnimatorStateInfo(0)
                : driverAnimator.GetCurrentAnimatorStateInfo(0);
            int active = state.shortNameHash;
            bool blendTree = active == Locomotion || active == CarryWalk;
            float speed = blendTree ? driverAnimator.GetFloat(Speed)
                : active == Walk ? PedestrianWalkThreshold : active == Run ? NativeSprintSpeed : 0f;
            useRelativeWalk = hasWalkReference && active != Run && (speed < 3.4f || active == CarryWalk);
            nativeLocomotion = (speed > .08f && (blendTree || active == Walk || active == Run))
                || (standingPose.Length > 0 && (blendTree || active == Idle || active == 0));
            float movement = Mathf.Min(speed, distance / Mathf.Max(.001f, Time.deltaTime));
            float rest = 1f - Mathf.InverseLerp(.08f, .65f, useRelativeWalk ? movement : speed);
            standingWeight = nativeLocomotion ? Mathf.MoveTowards(standingWeight, rest, Time.deltaTime / .16f) : 0f;
            // El Speed peatonal de 1,6 identifica la marcha, aunque por la acera avance a 1,4 m/s.
            // El controlador CC5 usa umbrales distintos. La distancia recorrida regula la cadencia.
            float runWeight = active == CarryWalk ? 0f : Mathf.InverseLerp(PedestrianWalkThreshold, PedestrianRunThreshold, speed);
            float gait = Mathf.Lerp(NativeWalkGait, NativeSprintGait, runWeight);
            float gaitSpeed = Mathf.Lerp(NativeWalkGait, NativeSprintSpeed, runWeight);
            if (bakedLocomotion != null)
            {
                bakedGait = movement <= .06f ? 0f : gait;
                groundSpeed = movement;
            }
            else
            {
                nativeAnimator.SetFloat(Speed, gait);
                nativeAnimator.SetFloat(Playback, Mathf.Clamp(movement / gaitSpeed, 0f, 1.4f), .08f, Time.deltaTime);
            }
        }

        private void LateUpdate()
        {
            if (visibleSkin && !visibleSkin.isVisible) return;
            if (!nativeLocomotion) ApplyActionPose();
            else
            {
                if (bakedLocomotion != null) bakedLocomotion.Advance(bakedGait, groundSpeed);
                else if (useRelativeWalk) ApplyRelativeWalk(1f - standingWeight);
                else if (standingWeight > .001f) TryApplyStandingPose(standingWeight);
                if (reach && reach.DrivingHand && rightArm)
                    foreach (var joint in chain)
                        if (joint.bone.IsChildOf(rightArm)) joint.bone.rotation = joint.driver.rotation * joint.offset;
            }
            if (reach && reach.DrivingHand && driverPalm != null)
            {
                var frame = driverPalm.Frame;
                var wristRotation = nativePalm.ObjectRotation(frame * Vector3.forward, frame * Vector3.up);
                var target = nativePalm.WristTarget(driverPalm.Position, wristRotation);
                reach.AlignVisualWrist(rightArm, rightForearm, rightWrist, target);
                rightWrist.rotation = wristRotation;
            }
        }

        private void Awake()
        {
            if (!nativeAnimator || !nativeAnimator.isHuman) return;
            bakedLocomotion = nativeAnimator.GetComponentInParent<CivilianLocomotion>();
            rightArm = nativeAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rightForearm = nativeAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rightWrist = nativeAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            if (!rightArm || !rightForearm || !rightWrist) return;
            foreach (var joint in chain)
            {
                if (joint.bone != rightWrist) continue;
                nativePalm = new SurfaceHandPose(rightWrist, rightWrist);
                driverPalm = new SurfaceHandPose(joint.driver, joint.driver);
                break;
            }
        }

        public bool TryApplyStandingPose(float weight = 1f)
        {
            if (standingPose.Length == 0) return false;
            foreach (var joint in standingPose)
                joint.bone.SetLocalPositionAndRotation(
                    Vector3.Lerp(joint.bone.localPosition, joint.localPosition, weight),
                    Quaternion.Slerp(joint.bone.localRotation, joint.localRotation, weight));
            return true;
        }

        private void ApplyActionPose()
        {
            pelvis.position = transform.TransformPoint(pelvisOrigin) + driverPelvis.position - transform.TransformPoint(driverOrigin);
            foreach (var joint in chain)
                joint.bone.rotation = joint.driver.rotation * joint.offset;
        }

        private void ApplyRelativeWalk(float weight)
        {
            TryApplyStandingPose();
            if (weight < .001f) return;
            Vector3 hipStep = driverPelvis.position - transform.TransformPoint(walkingDriverOrigin);
            pelvis.position += Vector3.ClampMagnitude(hipStep, .065f) * weight;
            Quaternion facing = transform.rotation;
            foreach (var joint in chain)
            {
                Quaternion neutral = facing * joint.standingRotation;
                Quaternion motion = joint.driver.rotation * joint.walkOffset;
                if (joint.walkAngleLimit > 0f)
                    motion = Quaternion.RotateTowards(neutral, motion, joint.walkAngleLimit);
                joint.bone.rotation = Quaternion.Slerp(neutral, motion, weight);
            }
        }
    }
}
