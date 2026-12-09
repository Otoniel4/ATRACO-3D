using Alarma.AI.CityLife;
using Alarma.Player.Items;
using UnityEngine;

namespace Alarma.AI.Reactions
{
    public enum ReactionPose { Quieto = 0, Correr = 1, Caminar = 2, Suplicar = 3, Rendido = 4, Amarrado = 5, LevantarseEspalda = 6, LevantarseBoca = 7, Grabar = 8, Llamar = 9, Sorprendido = 10, GrabarAgachado = 11, Arrodillarse = 12,
        Golpeado = 13, GolpeadoCabeza = 14, Guardia = 15, PunoJab = 16, PunoCross = 17 }

    // Resuelve la pose antes de que el ragdoll mezcle su recuperación.
    [DefaultExecutionOrder(180)]
    public sealed class NpcReactionAnimator : MonoBehaviour
    {
        public const string Parameter = "Reaccion";
        private static readonly int ParameterId = Animator.StringToHash(Parameter);
        [SerializeField] private Animator animator;
        [SerializeField] private CivilianLocomotion locomotion;
        [SerializeField] private NativeReactionLibrary reactions;
        [SerializeField] private NpcRagdoll ragdoll;
        [SerializeField] private HandPose runningFist;
        [SerializeField] private float getUpSeconds;
        private ReactionPose current;
        private HumanoidFace face;
        private WitnessPhone phone;
        private Transform head, hips;
        private Arm leftArm, rightArm;
        private float elapsed, reactionStart, leftClosure, rightClosure;
        private Vector3 previousPosition;

        public Animator Body => animator;

        internal void SettleReleasedPhoneArm()
        {
            if (current is ReactionPose.Correr or ReactionPose.Caminar)
                KeepArmOutsideTorso(rightArm, leftArm, transform.right, shapeSwing: false);
        }

        public void Configure(Animator body) => animator = body;

        public void ConfigureNative(Animator body, CivilianLocomotion legs, NativeReactionLibrary library, NpcRagdoll fall,
            float recovery, HandPose fist)
        {
            Configure(body);
            locomotion = legs;
            reactions = library;
            ragdoll = fall;
            getUpSeconds = recovery;
            runningFist = fist;
        }

        private void Awake()
        {
            face = animator != null ? animator.GetComponentInParent<HumanoidFace>() : null;
            phone = GetComponent<WitnessPhone>();
            if (!phone || !animator || !animator.isHuman) return;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            leftArm = Arm.Bind(animator, true);
            rightArm = Arm.Bind(animator, false);
        }

        private void OnEnable() => previousPosition = transform.position;
        private void Update() => RestoreFingers();

        private void OnDisable()
        {
            RestoreFingers();
            leftClosure = rightClosure = 0f;
        }

        private void RestoreFingers()
        {
            leftArm?.Fingers.Restore();
            rightArm?.Fingers.Restore();
        }

        // Tiene esa pose en su biblioteca (los civiles hechos antes de las poses de pelea no las traen).
        public bool CanShow(ReactionPose pose) => locomotion ? reactions != null && reactions.TryGet(pose, out _) : false;

        // Golpes dados y recibidos: pedirlos otra vez los vuelve a empezar.
        private static bool Repeats(ReactionPose pose)
            => pose is ReactionPose.Golpeado or ReactionPose.GolpeadoCabeza or ReactionPose.PunoJab or ReactionPose.PunoCross;

        public void Show(ReactionPose pose)
        {
            if (locomotion)
            {
                if (pose == current && !Repeats(pose)) return;
                reactionStart = 0f;
                if (pose == ReactionPose.Rendido && reactions.TryGet(ReactionPose.Arrodillarse, out var descent))
                {
                    reactionStart = current switch
                    {
                        ReactionPose.Amarrado => descent.Duration,
                        ReactionPose.Suplicar => .60f * descent.Duration,
                        _ => 0f
                    };
                }
                current = pose;
                elapsed = 0f;
                locomotion.CaptureTransition();
                return;
            }
            if (animator != null && animator.isActiveAndEnabled) animator.SetInteger(ParameterId, (int)pose);
        }

        // Al volver de la caída: el Animator se reactiva directo en la postura, sin transición (la mezcla la hace NpcRagdoll).
        public void Resume(ReactionPose pose)
        {
            if (locomotion)
            {
                current = pose;
                elapsed = reactionStart = 0f;
                previousPosition = transform.position;
                return;
            }
            var controller = animator != null ? animator.runtimeAnimatorController : null;
            if (controller == null || controller.animationClips.Length == 0) return;
            animator.enabled = true;
            animator.SetInteger(ParameterId, (int)pose);
            animator.Play(pose.ToString(), 0, 0f);
        }

        private void LateUpdate()
        {
            if (!locomotion) return;
            Vector3 position = transform.position;
            Vector3 delta = position - previousPosition;
            previousPosition = position;
            if (ragdoll.Fallen)
            {
                if (face) face.SetMood(FaceMood.Calm);
                return;
            }
            if (face) face.SetMood(current switch
            {
                ReactionPose.Sorprendido => FaceMood.Startled,
                ReactionPose.Rendido => FaceMood.Pleading,
                ReactionPose.Suplicar or ReactionPose.Amarrado or ReactionPose.Correr
                    or ReactionPose.Grabar or ReactionPose.GrabarAgachado => FaceMood.Afraid,
                ReactionPose.Llamar => phone != null && phone.AtEar ? FaceMood.Speaking : FaceMood.Afraid,
                _ => FaceMood.Calm
            }, reactionStart);
            elapsed += Time.deltaTime;
            bool recovering = current is ReactionPose.LevantarseEspalda or ReactionPose.LevantarseBoca;
            delta.y = 0f;
            float moved = Time.deltaTime > 0f && delta.sqrMagnitude <= .36f ? Mathf.Min(delta.magnitude / Time.deltaTime, 5.5f) : 0f;
            // En guardia y moviéndose: las piernas caminan y arriba se mantiene la guardia (no se desliza quieto).
            bool guardWalk = current == ReactionPose.Guardia && moved > .2f && reactions.TryGet(ReactionPose.Guardia, out _);
            bool travelling = current is ReactionPose.Correr or ReactionPose.Caminar;
            float speed = 0f;
            if (travelling || guardWalk)
            {
                speed = moved;
                locomotion.Travel(speed, current == ReactionPose.Correr);
                if (guardWalk) { var guardClip = reactions.Get(ReactionPose.Guardia); locomotion.SampleUpper(guardClip, Mathf.Repeat(elapsed / Mathf.Max(.1f, guardClip.Duration), 1f)); }
            }
            else if (current == ReactionPose.Quieto) locomotion.SampleIdle();
            else
            {
                SampleReaction(recovering);
            }
            if (!recovering) locomotion.BlendTransition(Mathf.SmoothStep(0f, 1f, elapsed / .18f));
            if (current == ReactionPose.Llamar && phone != null && phone.TryGetCallGesture(out var gesture, out float weight))
                ApplyCallGesture(gesture, weight);
            if (travelling || current is ReactionPose.Grabar or ReactionPose.GrabarAgachado or ReactionPose.Llamar)
                KeepArmOutsideTorso(leftArm, rightArm, -transform.right);
            bool rightHandFree = phone == null || !phone.RightHandBusy;
            if (travelling && rightHandFree) KeepArmOutsideTorso(rightArm, leftArm, transform.right);
            AnimateRunningHands(travelling, rightHandFree, speed);
            if (current == ReactionPose.Correr && head && phone)
            {
                float glance = phone.HangUpGlance;
                head.rotation = Quaternion.AngleAxis(14f * glance, transform.up)
                    * Quaternion.AngleAxis(19f * glance, transform.right) * head.rotation;
            }
        }

        private void SampleReaction(bool recovering)
        {
            var clip = reactions.Get(current);
            float clipTime = elapsed + reactionStart;
            if (current == ReactionPose.Rendido && reactions.TryGet(ReactionPose.Arrodillarse, out var descent))
            {
                if (clipTime < descent.Duration)
                {
                    locomotion.Sample(descent, clipTime / descent.Duration);
                    return;
                }
                clipTime -= descent.Duration;
            }
            float duration = recovering ? Mathf.Max(.01f, getUpSeconds) : clip.Duration;
            float phase = clipTime / duration;
            // Los que pasan una vez (sorpresa, golpe recibido, puñetazo) se quedan en el último cuadro; el resto se repite.
            bool once = recovering || current is ReactionPose.Sorprendido or ReactionPose.Golpeado or ReactionPose.GolpeadoCabeza
                or ReactionPose.PunoJab or ReactionPose.PunoCross;
            locomotion.Sample(clip, once ? Mathf.Clamp01(phase) : Mathf.Repeat(phase, 1f));
        }

        private void ApplyCallGesture(PhoneCapture.Sample gesture, float weight)
        {
            if (head)
            {
                var angles = new Vector3(Mathf.Clamp(.40f * gesture.headMotion.x, -7f, 7f),
                    Mathf.Clamp(.24f * gesture.headMotion.y, -11f, 11f),
                    Mathf.Clamp(.42f * gesture.headMotion.z, -6f, 6f));
                Quaternion axes = transform.rotation;
                head.rotation = axes * Quaternion.Euler(angles * weight) * Quaternion.Inverse(axes) * head.rotation;
            }
            if (leftArm == null) return;
            Vector3 bend = leftArm.Forearm.position - leftArm.Upper.position;
            Vector3 before = leftArm.Hand.position - leftArm.Forearm.position;
            float armLength = bend.magnitude + before.magnitude;
            Vector3 displacement = transform.TransformDirection(Vector3.ClampMagnitude(gesture.freeHand, .30f));
            Quaternion handRotation = leftArm.Hand.rotation;
            Vector3 target = leftArm.Hand.position + displacement * (armLength * weight);
            TwoBoneIk.Solve(leftArm.Upper, leftArm.Forearm, leftArm.Hand, target, bend, 1f);
            // La muñeca acompaña al antebrazo, incluso cuando el gesto acaba con el brazo levantado.
            leftArm.FollowForearm(before, handRotation, 24f);
            leftArm.Fingers.Apply(weight, .38f);
        }

        private void AnimateRunningHands(bool travelling, bool rightHandFree, float speed)
        {
            if (!travelling || !runningFist)
            {
                leftClosure = rightClosure = 0f;
                return;
            }
            float goal = current == ReactionPose.Correr ? Mathf.InverseLerp(1.75f, 3.2f, speed) : 0f;
            float step = Time.deltaTime * 6f;
            leftClosure = Mathf.MoveTowards(leftClosure, goal, step);
            rightClosure = rightHandFree ? Mathf.MoveTowards(rightClosure, goal, step) : 0f;
            if (leftClosure > 0f) leftArm?.Fingers.ApplyAuthored(1f, runningFist, leftClosure);
            if (rightClosure > 0f) rightArm?.Fingers.ApplyAuthored(1f, runningFist, rightClosure);
        }

        private void KeepArmOutsideTorso(Arm arm, Arm opposite, Vector3 outside, bool shapeSwing = true)
        {
            if (arm == null || opposite == null || !hips) return;
            Vector3 up = transform.up;
            Vector3 shoulders = (arm.Upper.position + opposite.Upper.position) * .5f;
            Vector3 pelvis = hips.position;
            float height = Mathf.Max(.08f, Vector3.Dot(shoulders - pelvis, up));
            float shoulderHalfWidth = Vector3.ProjectOnPlane(arm.Upper.position - shoulders, up).magnitude;
            Vector3 wrist = arm.Hand.position, elbow = arm.Forearm.position;
            Vector3 before = wrist - elbow;
            Quaternion handRotation = arm.Hand.rotation;

            if (current is ReactionPose.Correr or ReactionPose.Caminar)
            {
                PoseTravelArm(arm, outside, pelvis, shoulders, height, shoulderHalfWidth, shapeSwing);
                arm.FollowForearm(before, handRotation, 22f);
                return;
            }

            Vector3 wristCenter = Vector3.Lerp(pelvis, shoulders, Vector3.Dot(wrist - pelvis, up) / height);
            Vector3 elbowCenter = Vector3.Lerp(pelvis, shoulders, Vector3.Dot(elbow - pelvis, up) / height);
            float swing = Mathf.Abs(Vector3.Dot(wrist - wristCenter, transform.forward));
            float wristMargin = .098f - .016f * Mathf.SmoothStep(0f, 1f, (swing - .14f) / .20f);
            float wristCorrection = Mathf.Max(0f, shoulderHalfWidth + wristMargin - Vector3.Dot(wrist - wristCenter, outside));
            float elbowCorrection = Mathf.Max(0f, shoulderHalfWidth + .065f - Vector3.Dot(elbow - elbowCenter, outside));
            if (wristCorrection > .00001f || elbowCorrection > .00001f)
            {
                Vector3 bend = elbow - arm.Upper.position + outside * (2.6f * elbowCorrection);
                TwoBoneIk.Solve(arm.Upper, arm.Forearm, arm.Hand, wrist + outside * wristCorrection, bend, 1f);
            }
            arm.FollowForearm(before, handRotation, 22f);
        }

        private void PoseTravelArm(Arm arm, Vector3 outside, Vector3 pelvis, Vector3 shoulders, float torsoHeight,
            float shoulderHalfWidth, bool shapeSwing)
        {
            Vector3 up = transform.up, forward = transform.forward;
            Vector3 shoulder = arm.Upper.position, elbow = arm.Forearm.position;
            Vector3 upper = elbow - shoulder, lower = arm.Hand.position - elbow;
            float upperLength = upper.magnitude, lowerLength = lower.magnitude;
            if (upperLength < .001f || lowerLength < .001f) return;

            float sprint = locomotion.SprintWeight;
            // Reduce el arco de la captura una vez; al soltar el teléfono se reaplican solo los límites.
            float style = shapeSwing ? sprint : 0f;
            float sampledPitch = Pitch(upper);
            float shoulderPitch = Mathf.Clamp(sampledPitch * Mathf.Lerp(1f, sampledPitch < 0f ? .43f : .82f, style), -35f, 44f);
            float bend = Mathf.DeltaAngle(sampledPitch, Pitch(lower)) * Mathf.Lerp(1f, .83f, style);
            float forearmPitch = shoulderPitch + Mathf.Clamp(bend, 18f * sprint, 106f);

            // Separa codo y mano dentro de sus propios arcos para evitar levantar el hombro.
            float lateralSwing = Mathf.Lerp(1f, .38f, style);
            Vector3 desiredElbow = shoulder + Direction(shoulderPitch, 0f) * upperLength;
            float elbowSide = Lateral(upper, shoulder, desiredElbow, upperLength,
                Mathf.Lerp(.081f, .059f, sprint), .055f, Mathf.Lerp(.33f, .265f, sprint));
            Vector3 upperAxis = Direction(shoulderPitch, elbowSide);
            desiredElbow = shoulder + upperAxis * upperLength;
            Vector3 desiredWrist = desiredElbow + Direction(forearmPitch, 0f) * lowerLength;
            float wristSide = Lateral(lower, desiredElbow, desiredWrist, lowerLength,
                Mathf.Lerp(.129f, .095f, sprint), -.17f, Mathf.Lerp(.52f, .35f, sprint));
            Vector3 lowerAxis = Direction(forearmPitch, wristSide);

            Quaternion swing = Quaternion.FromToRotation(upper, upperAxis);
            Vector3 oldPlane = swing * Vector3.Cross(upper, lower);
            Vector3 newPlane = Vector3.Cross(upperAxis, lowerAxis);
            float roll = Mathf.Clamp(Vector3.SignedAngle(oldPlane, newPlane, upperAxis), -25f, 25f);
            arm.Upper.rotation = Quaternion.AngleAxis(roll, upperAxis) * swing * arm.Upper.rotation;
            arm.Forearm.rotation = Quaternion.FromToRotation(arm.Hand.position - arm.Forearm.position, lowerAxis)
                * arm.Forearm.rotation;

            float Pitch(Vector3 bone) => Mathf.Atan2(Vector3.Dot(bone, forward), -Vector3.Dot(bone, up)) * Mathf.Rad2Deg;

            Vector3 Direction(float pitch, float lateral)
            {
                float angle = pitch * Mathf.Deg2Rad;
                Vector3 sagittal = forward * Mathf.Sin(angle) - up * Mathf.Cos(angle);
                return sagittal * Mathf.Sqrt(1f - lateral * lateral) + outside * lateral;
            }

            float Lateral(Vector3 segment, Vector3 origin, Vector3 end, float length, float margin, float min, float max)
            {
                Vector3 center = Vector3.Lerp(pelvis, shoulders, Vector3.Dot(end - pelvis, up) / torsoHeight);
                float space = shoulderHalfWidth + margin - Vector3.Dot(origin - center, outside);
                return Mathf.Clamp(Mathf.Max(Vector3.Dot(segment, outside) * lateralSwing, space) / length, min, max);
            }
        }

        private sealed class Arm
        {
            internal readonly Transform Upper, Forearm, Hand;
            internal readonly CommerceFingerPose Fingers;
            private readonly Vector3 fingerAxis;

            private Arm(Transform upper, Transform forearm, Transform hand, bool left)
            {
                Upper = upper;
                Forearm = forearm;
                Hand = hand;
                var palm = RigBones.PalmPose(hand, left);
                fingerAxis = hand.InverseTransformDirection(palm.rotation * Vector3.forward);
                Fingers = new CommerceFingerPose(hand, left);
            }

            internal static Arm Bind(Animator body, bool left)
            {
                var upper = body.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var forearm = body.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = body.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                return upper && forearm && hand ? new Arm(upper, forearm, hand, left) : null;
            }

            internal void FollowForearm(Vector3 before, Quaternion handRotation, float bendLimit)
            {
                Vector3 along = (Hand.position - Forearm.position).normalized;
                handRotation = Quaternion.FromToRotation(before, along) * handRotation;
                Vector3 digits = handRotation * fingerAxis;
                Vector3 relaxed = Vector3.RotateTowards(along, digits, bendLimit * Mathf.Deg2Rad, 0f);
                Hand.rotation = Quaternion.FromToRotation(digits, relaxed) * handRotation;
            }
        }
    }
}
