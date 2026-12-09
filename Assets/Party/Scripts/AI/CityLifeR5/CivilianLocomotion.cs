using System;
using UnityEngine;

namespace Alarma.AI.CityLife
{
    [DisallowMultipleComponent]
    public sealed class CivilianLocomotion : MonoBehaviour
    {
        private const float WalkGait = 1.3f;
        private const float SprintGait = 3.5f;
        private const float StopSpeed = .08f;

        [Serializable]
        public sealed class Clip
        {
            [SerializeField] private float duration, stride;
            [SerializeField] private float phaseOffset;
            [SerializeField] private Quaternion[] rotations;
            [SerializeField] private Vector3[] hips;
            [SerializeField] private Vector2[] footSupport;
            [SerializeField] private Vector2 compactPasses;

            public Clip(float duration, float stride, Quaternion[] rotations, Vector3[] hips, float phaseOffset = 0f)
                : this(duration, stride, rotations, hips, phaseOffset, null) { }

            public Clip(float duration, float stride, Quaternion[] rotations, Vector3[] hips, float phaseOffset,
                Vector2[] footSupport, Vector2 compactPasses = default)
            {
                this.duration = duration;
                this.stride = stride;
                this.phaseOffset = phaseOffset;
                this.footSupport = footSupport;
                this.compactPasses = compactPasses;
                this.rotations = rotations;
                this.hips = hips;
            }

            public float Duration => duration;
            internal float Stride => stride;
            public int FrameCount => hips.Length;
            internal Vector3 Hip(int frame) => hips[frame];
            internal Quaternion Rotation(int frame, int bone, int boneCount) => rotations[frame * boneCount + bone];
            internal float MovementPhase(float phase) => Mathf.Repeat(phase + phaseOffset, 1f);
            internal bool HasFootSupport => footSupport != null && footSupport.Length == FrameCount && FrameCount > 1;
            internal bool HasCompactPasses => compactPasses.y > compactPasses.x;
            internal float StartPhase => compactPasses.x;

            internal float NextCompactPass(float phase)
            {
                float first = Mathf.Repeat(compactPasses.x - phase, 1f);
                float second = Mathf.Repeat(compactPasses.y - phase, 1f);
                return first > .987f || second > .987f ? 0f : Mathf.Min(first, second);
            }

            internal float ClosestCompactPass(float phase)
            {
                float first = Mathf.Abs(Mathf.DeltaAngle(phase * 360f, compactPasses.x * 360f));
                float second = Mathf.Abs(Mathf.DeltaAngle(phase * 360f, compactPasses.y * 360f));
                return first <= second ? compactPasses.x : compactPasses.y;
            }

            internal Vector2 SupportAt(float phase)
            {
                if (!HasFootSupport) return Vector2.zero;
                float frame = phase * (footSupport.Length - 1);
                int current = Mathf.FloorToInt(frame);
                return Vector2.Lerp(footSupport[current], footSupport[Mathf.Min(current + 1, footSupport.Length - 1)],
                    frame - current);
            }
        }

        [SerializeField] private Transform[] bones;
        [SerializeField] private int hip;
        [SerializeField] private CivilianLocomotionClips clips;
        private float idlePhase, movementPhase, gait, gaitVelocity;
        private bool playerPhaseInitialized;
        private float phaseDirection = 1f;
        private bool[] upper;
        private int lastFrame = -1;
        private Quaternion[] fromRotations;
        private Vector3 fromHips;
        public int BoneCount => bones.Length;
        public float SprintWeight => Mathf.InverseLerp(WalkGait, SprintGait, gait);
        public Vector2 WalkSupport { get; private set; }

        public void Configure(Transform[] bones, int hip, CivilianLocomotionClips clips)
        {
            this.bones = bones;
            this.hip = hip;
            this.clips = clips;
        }

        private void OnEnable()
        {
            idlePhase = movementPhase = gait = gaitVelocity = 0f;
            playerPhaseInitialized = false;
            WalkSupport = Vector2.zero;
            lastFrame = -1;
        }

        public void Advance(float requestedGait, float groundSpeed) { phaseDirection = 1f; Advance(requestedGait, groundSpeed, fluidWalk: false); }

        // direction: 1 avanza; -1 retrocede (la misma marcha al revés, mirando al frente en guardia o apuntando).
        public void AdvancePlayer(float speed, float walkSpeed, bool sprintRequested, float direction = 1f)
        {
            phaseDirection = direction < 0f ? -1f : 1f;
            if (!clips.Walk.HasCompactPasses)
            {
                Advance(speed, speed);
                return;
            }
            float walkRatio = Mathf.InverseLerp(0f, walkSpeed, speed);
            float rush = sprintRequested ? Mathf.Max(0f, speed - walkSpeed) : 0f;
            Advance(WalkGait * walkRatio + rush, speed, fluidWalk: true);
        }

        private void Advance(float requestedGait, float groundSpeed, bool fluidWalk)
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            float dt = Time.deltaTime;
            var idle = clips.Idle;
            var walk = clips.Walk;
            var sprint = clips.Sprint;
            bool withSupport = walk.HasFootSupport;
            fluidWalk &= walk.HasCompactPasses;
            if (fluidWalk && dt <= 0f) return;
            if (fluidWalk)
            {
                if (!playerPhaseInitialized)
                {
                    movementPhase = walk.StartPhase;
                    playerPhaseInitialized = true;
                }
                if (groundSpeed <= StopSpeed) requestedGait = 0f;
                float response = requestedGait > gait ? .10f : .15f;
                gait = Mathf.SmoothDamp(gait, requestedGait, ref gaitVelocity, response, Mathf.Infinity, dt);
            }
            else
            {
                float transitionRate = withSupport && requestedGait <= WalkGait && gait <= WalkGait ? 6.5f : 17f;
                gait = Mathf.MoveTowards(gait, requestedGait, transitionRate * dt);
            }
            float runWeight = SprintWeight;
            float walkWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.05f, WalkGait, gait));
            idlePhase = Mathf.Repeat(idlePhase + dt / idle.Duration, 1f);
            float stride = Mathf.Lerp(walk.Stride, sprint.Stride, runWeight);
            float phaseStep = groundSpeed * dt / stride * phaseDirection;
            if (fluidWalk && groundSpeed <= StopSpeed && phaseDirection > 0f)
            {
                // El pie libre avanza hasta pasar cerca del otro mientras la pose vuelve a reposo.
                float remaining = walk.NextCompactPass(movementPhase);
                phaseStep += remaining * (1f - Mathf.Exp(-8f * dt)) * walkWeight * (1f - runWeight);
            }
            movementPhase = Mathf.Repeat(movementPhase + phaseStep, 1f);
            if (withSupport && gait <= .05f) movementPhase = fluidWalk ? walk.ClosestCompactPass(movementPhase) : 0f;
            float walkPhase = walk.MovementPhase(movementPhase);
            WalkSupport = withSupport
                ? walk.SupportAt(walkPhase) * (walkWeight * (1f - Mathf.SmoothStep(0f, 1f, runWeight / .22f)))
                : Vector2.zero;

            if (walkWeight < 1f)
                Apply(idle, idlePhase, walk, walkPhase, walkWeight);
            else
                Apply(walk, walkPhase, sprint, sprint.MovementPhase(movementPhase), runWeight);
        }

        public void Sample(Clip clip, float phase) => Apply(clip, phase, clip, phase, 0f);
        public void SampleIdle()
        {
            gait = gaitVelocity = 0f;
            WalkSupport = Vector2.zero;
            Sample(clips.Idle, 0f);
        }

        public void ReadPose(Quaternion[] rotations, int offset, out Vector3 pelvis)
        {
            pelvis = bones[hip].localPosition;
            for (int i = 0; i < bones.Length; i++) rotations[offset + i] = bones[i].localRotation;
        }

        public void CaptureTransition()
        {
            fromRotations ??= new Quaternion[bones.Length];
            ReadPose(fromRotations, 0, out fromHips);
        }

        public void BlendTransition(float weight)
        {
            if (fromRotations == null || weight >= 1f) return;
            bones[hip].localPosition = Vector3.Lerp(fromHips, bones[hip].localPosition, weight);
            for (int i = 0; i < bones.Length; i++)
                bones[i].localRotation = Quaternion.Slerp(fromRotations[i], bones[i].localRotation, weight);
        }

        public void Travel(float speed, bool running)
        {
            float movement = speed > StopSpeed ? speed : 0f;
            Advance(Mathf.Min(movement, running ? SprintGait : WalkGait), movement);
        }

        public bool AdvanceWalk(float speed)
        {
            bool moving = speed > StopSpeed;
            if (gait <= 0f && !moving) return false;
            gait = Mathf.MoveTowards(gait, moving ? WalkGait : 0f, 7f * WalkGait * Time.deltaTime);
            var walk = clips.Walk;
            if (moving) movementPhase = Mathf.Repeat(movementPhase + speed * Time.deltaTime / walk.Stride, 1f);
            Apply(clips.Idle, 0f, walk, walk.MovementPhase(movementPhase), Mathf.SmoothStep(0f, 1f, gait / WalkGait));
            return gait > 0f;
        }

        // Pone la parte de arriba del cuerpo (columna, brazos y cabeza) de un clip sobre lo que ya hay: guardia caminando.
        public void SampleUpper(Clip clip, float phase)
        {
            upper ??= UpperBones();
            var frame = new Frame(clip, phase);
            int count = bones.Length;
            // La columna conserva su orientación respecto del cuerpo como en el clip, no respecto de la cadera que camina:
            // la cadera de la guardia va inclinada y copiarla tal cual encorva el torso sobre la marcha.
            Quaternion clipHip = frame.Rotation(hip, count), walkHip = bones[hip].localRotation;
            for (int i = 0; i < count; i++)
            {
                if (!upper[i]) continue;
                Quaternion local = frame.Rotation(i, count);
                bones[i].localRotation = bones[i].parent == bones[hip] ? Quaternion.Inverse(walkHip) * clipHip * local : local;
            }
        }

        // La columna es el hijo de la cadera con más huesos debajo; las piernas son los otros.
        private bool[] UpperBones()
        {
            var mask = new bool[bones.Length];
            Transform spine = null;
            int most = -1;
            foreach (Transform child in bones[hip])
            {
                int count = Array.FindAll(bones, b => b != null && b.IsChildOf(child)).Length;
                if (count > most) { most = count; spine = child; }
            }
            for (int i = 0; i < bones.Length; i++) mask[i] = spine != null && i != hip && bones[i] != null && bones[i].IsChildOf(spine);
            return mask;
        }

        private void Apply(Clip first, float firstPhase, Clip second, float secondPhase, float weight)
        {
            int count = bones.Length;
            if (weight <= .001f || weight >= .999f)
            {
                var frame = weight <= .001f ? new Frame(first, firstPhase) : new Frame(second, secondPhase);
                bones[hip].localPosition = frame.Hips;
                for (int i = 0; i < count; i++) bones[i].localRotation = frame.Rotation(i, count);
                return;
            }
            var a = new Frame(first, firstPhase);
            var b = new Frame(second, secondPhase);
            bones[hip].localPosition = Vector3.Lerp(a.Hips, b.Hips, weight);
            for (int i = 0; i < count; i++)
                bones[i].localRotation = Quaternion.Slerp(a.Rotation(i, count), b.Rotation(i, count), weight);
        }

        private readonly struct Frame
        {
            private readonly Clip clip;
            private readonly int current, next;
            private readonly float fraction;

            internal Frame(Clip clip, float phase)
            {
                this.clip = clip;
                float frame = Mathf.Clamp01(phase) * (clip.FrameCount - 1);
                current = Mathf.FloorToInt(frame);
                next = Mathf.Min(current + 1, clip.FrameCount - 1);
                fraction = frame - current;
            }

            internal Vector3 Hips => Vector3.Lerp(clip.Hip(current), clip.Hip(next), fraction);
            internal Quaternion Rotation(int bone, int count) =>
                Quaternion.Slerp(clip.Rotation(current, bone, count), clip.Rotation(next, bone, count), fraction);
        }
    }
}
