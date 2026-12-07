using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Alarma.City.Editor
{
    internal sealed class CityWalkLanding
    {
        private const float ContactHeight = .0018f;
        private readonly SkinnedMeshRenderer skin;
        private readonly Transform frame;
        private readonly CityPlayerWalkFeet feet;
        private readonly List<int>[] soles = { new List<int>(), new List<int>() };

        internal CityWalkLanding(Animator avatar, Transform frame, SkinnedMeshRenderer skin, CityPlayerWalkFeet feet)
        {
            this.frame = frame;
            this.skin = skin;
            this.feet = feet;
            Transform left = avatar.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform right = avatar.GetBoneTransform(HumanBodyBones.RightFoot);
            int[] sideOfBone = skin.bones.Select(bone => bone == left || bone.IsChildOf(left) ? 0
                : bone == right || bone.IsChildOf(right) ? 1 : -1).ToArray();
            var weights = skin.sharedMesh.boneWeights;
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                float a = Weight(0), b = Weight(1);
                if (Mathf.Max(a, b) >= .5f) soles[a > b ? 0 : 1].Add(i);

                float Weight(int side) =>
                    (sideOfBone[w.boneIndex0] == side ? w.weight0 : 0f) +
                    (sideOfBone[w.boneIndex1] == side ? w.weight1 : 0f) +
                    (sideOfBone[w.boneIndex2] == side ? w.weight2 : 0f) +
                    (sideOfBone[w.boneIndex3] == side ? w.weight3 : 0f);
            }
            if (soles.Any(indices => indices.Count == 0))
                throw new InvalidOperationException($"{avatar.name}: faltan vértices para medir el apoyo de ambos zapatos.");
        }

        internal void Refine(Transform[] bones, int hipSlot, Quaternion[] rotations, Vector3[] hips,
            float duration, float floor, Mesh baked, List<Vector3> vertices)
        {
            int count = hips.Length - 1;
            if (count < 12) return;
            float rate = count / duration;
            int landingWindow = Mathf.Clamp(Mathf.RoundToInt(rate * .133f), 3, count / 4);
            int bodyWindow = Mathf.Clamp(Mathf.RoundToInt(rate * .083f), 2, count / 4);
            Vector3 up = frame.up;
            Transform pelvis = bones[hipSlot];
            var clearance = new Vector2[count];
            var heights = new float[count];
            for (int i = 0; i < count; i++)
            {
                ReadPose(i);
                heights[i] = Vector3.Dot(pelvis.position, up);
                clearance[i] = ReadSoles(baked, vertices) - Vector2.one * floor;
            }

            var contacts = EaseContacts(clearance, landingWindow);
            var smoothHeights = new float[count];
            var limits = new float[count];
            for (int i = 0; i < count; i++)
            {
                ReadPose(i);
                limits[i] = heights[i] + feet.PelvisClearance(contacts[i] - clearance[i]);
                smoothHeights[i] = FilterHeight(heights, i, bodyWindow);
            }
            ConstrainHeights(smoothHeights, limits, bodyWindow);

            for (int i = 0; i < count; i++)
            {
                ReadPose(i);
                Vector3 bodyOffset = up * (smoothHeights[i] - heights[i]);
                feet.MovePelvisAndFeet(pelvis, bodyOffset, contacts[i] - clearance[i]);
                hips[i] = pelvis.localPosition;
                for (int bone = 0; bone < bones.Length; bone++)
                    rotations[i * bones.Length + bone] = bones[bone].localRotation;
            }

            void ReadPose(int sample)
            {
                pelvis.localPosition = hips[sample];
                for (int bone = 0; bone < bones.Length; bone++)
                    bones[bone].localRotation = rotations[sample * bones.Length + bone];
            }
        }

        private Vector2 ReadSoles(Mesh baked, List<Vector3> vertices)
        {
            skin.BakeMesh(baked);
            baked.GetVertices(vertices);
            Matrix4x4 toFrame = frame.worldToLocalMatrix * skin.localToWorldMatrix;
            return new Vector2(Height(0), Height(1));

            float Height(int side)
            {
                float min = float.PositiveInfinity;
                foreach (int vertex in soles[side])
                    min = Mathf.Min(min, toFrame.MultiplyPoint3x4(vertices[vertex]).y);
                return min;
            }
        }

        private static Vector2[] EaseContacts(Vector2[] clearance, int window)
        {
            int count = clearance.Length;
            var target = clearance.Select(sole => Vector2.Max(sole, Vector2.zero)).ToArray();
            for (int side = 0; side < 2; side++)
            {
                Shape(1);
                Shape(-1);

                void Shape(int direction)
                {
                    for (int contact = 0; contact < count; contact++)
                    {
                        if (Height(contact) > ContactHeight || Height(contact - direction) <= ContactHeight
                            || Height(contact + direction) > .004f || Height(contact + 2 * direction) > .004f)
                            continue;
                        int start = contact - window * direction;
                        float height = Height(start);
                        if (height < .013f) continue;
                        float peak = 0f;
                        for (int i = 1; i <= window + 1; i++)
                            peak = Mathf.Max(peak, Height(contact - i * direction));
                        if (peak < .022f) continue;

                        // Hermite iguala la pendiente en el aire y mantiene velocidad vertical cero en el apoyo.
                        float slope = (Height(start + direction) - Height(start - direction)) * .5f * window;
                        slope = Mathf.Clamp(slope, -2f * height, 1.5f * height);
                        for (int i = 1; i <= window; i++)
                        {
                            float t = i / (float)window;
                            float remaining = 1f - t;
                            target[Wrap(start + i * direction, count)][side] =
                                remaining * remaining * (height * (1f + 2f * t) + slope * t);
                        }
                    }
                }

                float Height(int i) => Mathf.Max(0f, clearance[Wrap(i, count)][side]);
            }
            return target;
        }

        private static float FilterHeight(float[] values, int sample, int radius)
        {
            float sum = 0f, total = 0f;
            for (int i = -radius; i <= radius; i++)
            {
                float weight = radius + 1 - Mathf.Abs(i);
                sum += values[Wrap(sample + i, values.Length)] * weight;
                total += weight;
            }
            return sum / total;
        }

        private static void ConstrainHeights(float[] heights, float[] limits, int window)
        {
            // Reparte las correcciones de alcance entre cuadros vecinos para que la cadera no salte.
            var samples = Enumerable.Range(0, heights.Length)
                .OrderByDescending(i => heights[i] - limits[i]).ToArray();
            foreach (int index in samples)
            {
                float excess = heights[index] - limits[index];
                if (excess <= 0f) continue;
                for (int offset = -window; offset <= window; offset++)
                {
                    float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(offset) / (window + 1f));
                    heights[Wrap(index + offset, heights.Length)] -= excess * weight;
                }
            }
        }

        private static int Wrap(int sample, int count) => (sample + count) % count;
    }
}
