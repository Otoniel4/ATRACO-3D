using System;
using UnityEngine;

namespace Alarma.City.Playtest
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(65)]
    public sealed class ReviewCc5NativeMotion : MonoBehaviour
    {
        public const string PlaybackParameter = "Playback";
        private const float BlendSeconds = .18f;
        [Serializable]
        public sealed class PoseClip
        {
            [SerializeField] private float duration;
            [SerializeField] private Quaternion[] rotations;
            [SerializeField] private Vector3[] hips;
            public float Duration => duration;
            internal bool HasSamples => duration > 0f && hips != null && hips.Length > 1 && rotations != null
                && rotations.Length >= hips.Length;

            public PoseClip(float duration, Quaternion[] rotations, Vector3[] hips)
            {
                this.duration = duration;
                this.rotations = rotations;
                this.hips = hips;
            }

            public void Apply(Transform[] bones, int hip, float phase, float weight)
            {
                float frame = Mathf.Clamp01(phase) * (hips.Length - 1);
                int first = Mathf.FloorToInt(frame);
                int next = Mathf.Min(first + 1, hips.Length - 1);
                float fraction = frame - first;
                int begin = first * bones.Length, end = next * bones.Length;
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i] != null)
                    {
                        Quaternion rotation = Quaternion.Slerp(rotations[begin + i], rotations[end + i], fraction);
                        bones[i].localRotation = Quaternion.Slerp(bones[i].localRotation, rotation, weight);
                    }

                bones[hip].localPosition = Vector3.Lerp(bones[hip].localPosition, Vector3.Lerp(hips[first], hips[next], fraction), weight);
            }
        }

        [SerializeField] private PoseClip rest;
        [SerializeField] private PoseClip sprint;
        [SerializeField] private PoseClip authoredSprint;
        [SerializeField] private AnimationClip animatorSprint;
        [SerializeField] private string[] paths;
        [SerializeField] private int hipIndex;
        [SerializeField] private float walkSpeed;
        [SerializeField] private float sprintSpeed;
        [SerializeField] private float authoredSprintFullSpeed;
        [SerializeField] private Vector3[] sprintBindPositions;
        [SerializeField] private float walkDuration;
        [SerializeField] private float walkPlayback;
        [SerializeField] private float walkContactOffset;
        [SerializeField] private float sprintContactOffset;
        [SerializeField] private Vector2 leftSprintContact;
        [SerializeField] private Vector2 rightSprintContact;
        private Transform[] bones;
        private Vector3 baseHip;
        private Quaternion[] baseRotations;
        private Vector3[] basePositions;
        private float blend = -1f, restTime;
        private bool posed;
        private int sampledFrame = -1;

        public AnimationClip AnimatorSprint => animatorSprint;
        internal bool HasAuthoredSprint => authoredSprint != null && authoredSprint.HasSamples;
        internal float AuthoredSprintWeight { get; private set; }
        internal float SprintProbeSpeed => HasAuthoredSprint ? authoredSprintFullSpeed * .97f : sprintSpeed > 0f ? sprintSpeed * .97f : 2f;

        public void ConfigureRest(PoseClip restClip, string[] bonePaths, int hip, float walk, AnimationClip run)
        {
            rest = restClip;
            paths = bonePaths;
            hipIndex = hip;
            walkSpeed = walk;
            animatorSprint = run;
        }

        public void ConfigureSprintSupport(float speed, float phaseOffset, Vector2 left, Vector2 right)
        {
            sprintSpeed = speed;
            sprintContactOffset = phaseOffset;
            leftSprintContact = left;
            rightSprintContact = right;
        }

        public void ConfigureAuthoredSprint(PoseClip clip, float fullSpeed, Vector3[] bindPositions)
        {
            authoredSprint = clip;
            authoredSprintFullSpeed = fullSpeed;
            sprintBindPositions = bindPositions;
        }

        internal (float left, float right) SprintSupport(float phase)
        {
            float clipPhase = phase + sprintContactOffset;
            return (SupportWeight(clipPhase, leftSprintContact), SupportWeight(clipPhase, rightSprintContact));
        }

        private static float SupportWeight(float phase, Vector2 window)
        {
            float elapsed = Mathf.Repeat(phase - window.x, 1f);
            if (elapsed >= window.y) return 0f;
            return Mathf.SmoothStep(0f, 1f, Mathf.Min(elapsed, window.y - elapsed) / .027f);
        }

        private void Awake()
        {
            if (paths == null || (uint)hipIndex >= (uint)paths.Length || rest == null
                || (animatorSprint == null && sprint == null)) return;
            bones = new Transform[paths.Length];
            baseRotations = new Quaternion[paths.Length];
            if (HasAuthoredSprint && sprintBindPositions?.Length == paths.Length)
                basePositions = new Vector3[paths.Length];
            for (int i = 0; i < paths.Length; i++)
                bones[i] = transform.Find(paths[i]);
            if (bones[hipIndex] == null) bones = null;
        }

        internal float GaitSpeed(float speed, bool sprintRequested)
        {
            if (!HasAuthoredSprint || !sprintRequested || speed <= walkSpeed) return speed;
            float turningSprint = sprintSpeed * ReviewPlayerMotor.TightTurnSpeedRatio;
            float progress = Mathf.InverseLerp(walkSpeed, turningSprint, speed);
            return Mathf.Max(speed, Mathf.Lerp(walkSpeed, authoredSprintFullSpeed, progress));
        }

        public float WalkRate(float speed) => WalkRate(speed, speed);

        internal float WalkRate(float speed, float gait)
        {
            if (HasAuthoredSprint)
            {
                float blendToSprint = Mathf.InverseLerp(walkSpeed, authoredSprintFullSpeed, gait);
                return Mathf.Lerp(Mathf.Clamp01(speed / walkSpeed), Mathf.Clamp01(speed / sprintSpeed), blendToSprint);
            }
            if (animatorSprint != null) return Mathf.Clamp01(speed / walkSpeed);
            if (walkPlayback <= 0f) return Mathf.Clamp01(speed / walkSpeed);
            float walkStride = walkSpeed * walkDuration / walkPlayback;
            float runStride = sprintSpeed * sprint.Duration;
            float stride = Mathf.Lerp(walkStride, runStride, SprintWeight(speed));
            return speed * walkDuration / (stride * walkPlayback);
        }

        private float SprintWeight(float speed)
            => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(walkSpeed + .24f, sprintSpeed * .89f, speed));

        public void Apply(float speed, float walkPhase, float animatorSprintWeight = 0f)
        {
            if (bones == null || sampledFrame == Time.frameCount) return;
            sampledFrame = Time.frameCount;
            float dt = Time.deltaTime;
            float desired = speed < walkSpeed
                ? -1f + Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, walkSpeed * .84f, speed))
                : animatorSprint != null ? 0f : SprintWeight(speed);
            blend = Mathf.MoveTowards(blend, desired, dt / BlendSeconds);
            // El Blend Tree ya interpola marcha y carrera. Recupera la pose horneada al cerrar la transición.
            AuthoredSprintWeight = HasAuthoredSprint ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.8f, .995f, animatorSprintWeight)) : 0f;
            if (Mathf.Abs(blend) < .001f && AuthoredSprintWeight < .001f) return;

            baseHip = bones[hipIndex].localPosition;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null)
                {
                    baseRotations[i] = bones[i].localRotation;
                    if (basePositions != null) basePositions[i] = bones[i].localPosition;
                }

            if (blend > 0f)
            {
                // La marcha conserva el mismo pie de apoyo al entrar o salir del sprint.
                sprint.Apply(bones, hipIndex, Mathf.Repeat(walkPhase + walkContactOffset, 1f), blend);
            }
            else if (blend < -.001f)
            {
                restTime = Mathf.Repeat(restTime + dt, rest.Duration);
                rest.Apply(bones, hipIndex, restTime / rest.Duration, -blend);
            }
            if (AuthoredSprintWeight >= .001f)
            {
                if (basePositions != null)
                    for (int i = 0; i < bones.Length; i++)
                        if (bones[i] != null && i != hipIndex)
                            bones[i].localPosition = Vector3.Lerp(basePositions[i], sprintBindPositions[i], AuthoredSprintWeight);
                authoredSprint.Apply(bones, hipIndex, Mathf.Repeat(walkPhase + sprintContactOffset, 1f), AuthoredSprintWeight);
            }
            posed = true;
        }

        private void Update() => RestoreBase();
        private void OnDisable() => RestoreBase();

        private void RestoreBase()
        {
            if (!posed) return;
            posed = false;
            bones[hipIndex].localPosition = baseHip;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null)
                {
                    bones[i].localRotation = baseRotations[i];
                    if (basePositions != null) bones[i].localPosition = basePositions[i];
                }
        }
    }
}
