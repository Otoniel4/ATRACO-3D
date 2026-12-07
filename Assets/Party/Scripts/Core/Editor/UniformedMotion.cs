using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Alarma.Core.Editor
{
    public static class UniformedMotion
    {
        private const int Fps = 60;

        public static (AnimationClip clip, float rate) Pursuit(Animator animator, Transform root, AnimationClip stride,
            string path, float speed, bool carriesBaton)
        {
            var frame = animator.transform;
            var left = new Arm(root, frame, "L");
            var right = new Arm(root, frame, "R");
            var chest = Joint(root, "Chest");
            var leftKnee = Joint(root, "LowerLeg.L");
            var rightKnee = Joint(root, "LowerLeg.R");
            var feet = new[] { Joint(root, "Foot.L"), Joint(root, "Foot.R") };
            var samples = feet.Select(_ => new List<Vector3>()).ToArray();
            var bones = carriesBaton ? right.Bones.Append(chest).ToArray()
                : left.Bones.Concat(right.Bones).Append(chest).ToArray();
            var clip = UnityEngine.Object.Instantiate(stride);
            clip.name = "Carrera de persecución";
            Bake(animator, clip, stride, bones, stride.length, phase =>
            {
                for (int i = 0; i < feet.Length; i++)
                {
                    Vector3 foot = feet[i].position - frame.position;
                    samples[i].Add(new Vector3(Vector3.Dot(foot, frame.forward), Vector3.Dot(foot, frame.up), phase * stride.length));
                }
                float swing = Mathf.Clamp(Vector3.Dot(leftKnee.position - rightKnee.position, frame.forward) / .48f, -1f, 1f);
                chest.rotation = Quaternion.AngleAxis(swing * (carriesBaton ? 2f : 4f), frame.up) * chest.rotation;
                if (carriesBaton)
                {
                    right.Aim(frame, new Vector3(.26f, -.98f, -.23f + .32f * swing),
                        new Vector3(.05f, -.05f, .98f));
                    return;
                }
                left.Aim(frame, new Vector3(.09f, -.93f, -.19f - .57f * swing), new Vector3(-.08f, .38f - .2f * swing, .93f));
                right.Aim(frame, new Vector3(.09f, -.93f, -.19f + .57f * swing), new Vector3(-.08f, .38f + .2f * swing, .93f));
            }, loop: true);
            var planted = new List<float>();
            foreach (var foot in samples)
            {
                float floor = foot.Min(sample => sample.y);
                for (int i = 1; i < foot.Count; i++)
                {
                    Vector3 from = foot[i - 1], to = foot[i];
                    float backwardSpeed = (from.x - to.x) / (to.z - from.z);
                    if (Mathf.Max(from.y, to.y) < floor + .075f && backwardSpeed > 1f) planted.Add(backwardSpeed);
                }
            }
            planted.Sort();
            float rate = planted.Count > 4 ? Mathf.Clamp(speed / planted[planted.Count / 2], .78f, 1.24f) : 1f;
            return (ClipRemapper.Save(clip, path), rate);
        }

        public static AnimationClip Contact(Animator animator, Transform root, AnimationClip idle, string path,
            float seconds, float contactAt, bool carriesBaton)
        {
            var frame = animator.transform;
            var chest = Joint(root, "Chest");
            var left = new Arm(root, frame, "L");
            var right = new Arm(root, frame, "R");
            var clip = new AnimationClip { name = carriesBaton ? "Golpe de porra" : "Empuje del agente", frameRate = Fps };
            var bones = root.GetComponentsInChildren<Transform>(true);
            float start = Mathf.Clamp(contactAt, .18f, .82f);
            Vector3 windup = Vector3.zero, impact = Vector3.zero;
            Bake(animator, clip, idle, bones, seconds, phase =>
            {
                float wind = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, start * .57f, phase))
                    * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start * .57f, start, phase)));
                float hit = phase <= start
                    ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start * .63f, start, phase))
                    : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, .95f, phase));
                chest.rotation = Quaternion.AngleAxis((carriesBaton ? 19f : 5f) * wind - 13f * hit, frame.up) * chest.rotation;
                chest.rotation = Quaternion.AngleAxis(8f * hit, frame.right) * chest.rotation;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Min(phase * 12f, (1f - phase) * 12f));
                if (carriesBaton)
                {
                    right.Aim(frame, Reach(new Vector3(.52f, -.18f, -.63f), new Vector3(.08f, -.15f, .97f)),
                        Reach(new Vector3(.04f, .97f, .23f), new Vector3(-.09f, -.17f, .98f)), blend);
                    left.Aim(frame, Reach(new Vector3(.21f, -.73f, -.02f), new Vector3(.19f, -.65f, -.32f)),
                        Reach(new Vector3(.02f, .11f, .92f), new Vector3(.02f, -.24f, .72f)), blend);
                }
                else
                {
                    var prepare = new Vector3(.14f, -.88f, -.37f);
                    var extend = new Vector3(.01f, -.34f, .93f);
                    var raise = new Vector3(-.12f, .80f, .56f);
                    var push = new Vector3(-.23f, .04f, .97f);
                    left.Aim(frame, Reach(prepare, extend), Reach(raise, push), blend);
                    right.Aim(frame, Reach(prepare, extend), Reach(raise, push), blend);
                }
                if (wind > .96f) windup = frame.InverseTransformPoint(right.Hand.position);
                if (hit > .995f) impact = frame.InverseTransformPoint(right.Hand.position);

                Vector3 Reach(Vector3 preparation, Vector3 contact) =>
                    Vector3.Lerp(Vector3.Lerp(Vector3.down, preparation, wind), contact, hit);
            }, loop: false, staticPositions: new[] { Joint(root, "Body"), Joint(root, "Foot.L"), Joint(root, "Foot.R") },
                contactAt: start);
            if (impact.z - windup.z < .12f)
                throw new InvalidOperationException($"La mano no avanza hacia el contacto en {clip.name}.");
            return ClipRemapper.Save(clip, path);
        }

        private static void Bake(Animator animator, AnimationClip destination, AnimationClip source, Transform[] bones,
            float seconds, Action<float> pose, bool loop,
            Transform[] staticPositions = null, float contactAt = -1f)
        {
            var hierarchy = animator.GetComponentsInChildren<Transform>(true);
            var original = hierarchy.Select(t => (t.localPosition, t.localRotation)).ToArray();
            var axes = new[] { "x", "y", "z", "w" };
            var paths = bones.Select(b => AnimationUtility.CalculateTransformPath(b, animator.transform)).ToArray();
            var curves = bones.Select(_ => axes.Select(_ => new AnimationCurve()).ToArray()).ToArray();
            var positions = staticPositions ?? Array.Empty<Transform>();
            var fixedPoints = new Vector3[positions.Length];
            int frames = Mathf.Max(2, Mathf.CeilToInt(seconds * Fps));
            var samplePhases = Enumerable.Range(0, frames + 1).Select(i => (float)i / frames);
            if (contactAt > 0f) samplePhases = samplePhases.Append(contactAt).Distinct().OrderBy(x => x);
            try
            {
                foreach (float phase in samplePhases)
                {
                    float time = phase * seconds;
                    for (int i = 0; i < hierarchy.Length; i++)
                        hierarchy[i].SetLocalPositionAndRotation(original[i].localPosition, original[i].localRotation);
                    source.SampleAnimation(animator.gameObject, loop && phase < 1f ? time : 0f);
                    for (int i = 0; i < positions.Length; i++) fixedPoints[i] = positions[i].localPosition;
                    pose(phase);
                    for (int i = 0; i < bones.Length; i++)
                    {
                        Quaternion value = bones[i].localRotation;
                        for (int axis = 0; axis < axes.Length; axis++) curves[i][axis].AddKey(time, value[axis]);
                    }
                }
            }
            finally
            {
                for (int i = 0; i < hierarchy.Length; i++) hierarchy[i].SetLocalPositionAndRotation(original[i].localPosition, original[i].localRotation);
            }

            var bindings = new List<EditorCurveBinding>();
            var values = new List<AnimationCurve>();
            var replaced = new HashSet<string>(paths);
            foreach (var binding in AnimationUtility.GetCurveBindings(destination))
                if (replaced.Contains(binding.path) && binding.propertyName.StartsWith("localEulerAngles", StringComparison.Ordinal))
                {
                    bindings.Add(binding);
                    values.Add(null);
                }
            for (int i = 0; i < bones.Length; i++)
                for (int axis = 0; axis < axes.Length; axis++) Add(paths[i], "m_LocalRotation." + axes[axis], curves[i][axis]);
            for (int i = 0; i < positions.Length; i++)
                for (int axis = 0; axis < 3; axis++)
                    Add(AnimationUtility.CalculateTransformPath(positions[i], animator.transform), "m_LocalPosition." + axes[axis],
                        AnimationCurve.Constant(0f, seconds, fixedPoints[i][axis]));
            AnimationUtility.SetEditorCurves(destination, bindings.ToArray(), values.ToArray());
            destination.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(destination);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(destination, settings);

            void Add(string path, string property, AnimationCurve curve)
            {
                bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), property));
                values.Add(curve);
            }
        }

        private static Transform Joint(Transform root, string name)
            => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name)
               ?? throw new InvalidOperationException($"Falta el hueso {name} en {root.name}.");

        private readonly struct Arm
        {
            private readonly Transform upper, forearm;
            private readonly float side;
            internal Transform Hand { get; }
            internal Transform[] Bones => new[] { upper, forearm };

            internal Arm(Transform root, Transform frame, string suffix)
            {
                upper = Joint(root, "UpperArm." + suffix);
                forearm = Joint(root, "LowerArm." + suffix);
                Hand = Joint(root, "Wrist." + suffix);
                var other = Joint(root, suffix == "L" ? "UpperArm.R" : "UpperArm.L");
                side = Mathf.Sign(Vector3.Dot(upper.position - other.position, frame.right));
            }

            internal void Aim(Transform frame, Vector3 upperDirection, Vector3 lowerDirection, float blend = 1f)
            {
                upperDirection.x *= side;
                lowerDirection.x *= side;
                upper.rotation = Quaternion.Slerp(upper.rotation, Turn(upper, forearm, upperDirection), blend);
                forearm.rotation = Quaternion.Slerp(forearm.rotation, Turn(forearm, Hand, lowerDirection), blend);

                Quaternion Turn(Transform joint, Transform end, Vector3 direction) =>
                    Quaternion.FromToRotation(end.position - joint.position, frame.TransformDirection(direction)) * joint.rotation;
            }
        }
    }
}
